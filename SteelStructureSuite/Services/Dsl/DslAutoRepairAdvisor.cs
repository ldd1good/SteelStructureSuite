using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>AI 自修复闭环建议条目（基于既有 ReviewFinding / Diagnostic 自动生成）。</summary>
    [DataContract]
    public sealed class DslRepairSuggestion
    {
        [DataMember(Name = "nodeId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("nodeId")]
#endif
        public string NodeId { get; set; } = string.Empty;

        [DataMember(Name = "sourceCode")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sourceCode")]
#endif
        public string SourceCode { get; set; } = string.Empty;

        [DataMember(Name = "targetPath")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("targetPath")]
#endif
        public string TargetPath { get; set; } = string.Empty;

        [DataMember(Name = "recommendedValue")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("recommendedValue")]
#endif
        public string RecommendedValue { get; set; } = string.Empty;

        [DataMember(Name = "rationale")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rationale")]
#endif
        public string Rationale { get; set; } = string.Empty;
    }

    /// <summary>单次应用修复建议的结果（保证不修改原 DslDocument）。</summary>
    public sealed class DslRepairApplyResult
    {
        public DslDocument RepairedDocument { get; set; }
        public int AppliedCount { get; set; }
        public List<string> AppliedLogs { get; } = new List<string>();
        public List<string> NoOpLogs { get; } = new List<string>();
        public List<string> UnappliedLogs { get; } = new List<string>();
    }

    /// <summary>自修复闭环单轮日志。</summary>
    public sealed class DslRepairRoundLog
    {
        public int RoundIndex { get; set; }
        public int InitialFailCount { get; set; }
        public int PostFailCount { get; set; }
        public List<DslRepairSuggestion> Suggestions { get; } = new List<DslRepairSuggestion>();
        public List<string> AppliedLogs { get; } = new List<string>();
        public List<string> NoOpLogs { get; } = new List<string>();
    }

    /// <summary>自修复闭环验证循环结果（validate → apply → re-validate，默认最多 2 轮）。</summary>
    public sealed class DslRepairLoopResult
    {
        public bool Converged { get; set; }
        public bool Stagnated { get; set; }
        public int RoundsExecuted { get; set; }
        public string FinalDslJson { get; set; } = string.Empty;
        public DslDocument FinalDocument { get; set; }
        public DslValidationReport FinalReport { get; set; }
        public ModelingExecutionPlan FinalPlan { get; set; }
        public List<DslRepairRoundLog> Rounds { get; } = new List<DslRepairRoundLog>();
    }

    /// <summary>
    /// AI 自修复闭环引擎（无头，net48 + net8.0 双框架兼容）：
    /// 1. SuggestRepairs：消费 DslValidationReport 中的 Fail 诊断与 ReviewFinding，结合真实型钢/螺栓目录生成可机读修复建议；
    /// 2. ApplyRepairs：将修复建议落地到深拷贝后的新 DslDocument（不 mutate 原文档）并输出修复日志；
    /// 3. RepairLoop：执行 validate → apply repairs → re-validate 闭环（默认最多 2 轮）。
    /// </summary>
    public static class DslAutoRepairAdvisor
    {
        private static readonly Regex NumRegex = new Regex(@"[-+]?\d+(?:\.\d+)?", RegexOptions.Compiled);

        public static List<DslRepairSuggestion> SuggestRepairs(DslValidationReport report, DslDocument doc = null)
        {
            var suggestions = new List<DslRepairSuggestion>();
            if (report == null) return suggestions;

            // 1. 语义诊断自动修复（如 DSL-SEC-001 截面名不在库中 / DSL-BOLT-001 螺栓规格不在库中）
            for (int i = 0; i < report.Diagnostics.Count; i++)
            {
                var d = report.Diagnostics[i];
                if (d == null || d.Severity != CheckSeverity.Fail) continue;

                if (string.Equals(d.Code, "DSL-SEC-001", StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = ExtractFirstCandidate(d.Suggestion);
                    if (string.IsNullOrWhiteSpace(candidate))
                        candidate = PickNearestCatalogSection(d.Message);

                    suggestions.Add(new DslRepairSuggestion
                    {
                        NodeId = d.NodeId ?? string.Empty,
                        SourceCode = d.Code,
                        TargetPath = NormalizeDiagnosticTargetPath(d.Path),
                        RecommendedValue = candidate,
                        Rationale = string.IsNullOrEmpty(candidate)
                            ? d.Suggestion
                            : $"替换为标准型钢库真实规格 {candidate}。"
                    });
                }
                else if (string.Equals(d.Code, "DSL-BOLT-001", StringComparison.OrdinalIgnoreCase))
                {
                    string boltCand = PickNearestCatalogBolt(d.Message);
                    suggestions.Add(new DslRepairSuggestion
                    {
                        NodeId = d.NodeId ?? string.Empty,
                        SourceCode = d.Code,
                        TargetPath = NormalizeDiagnosticTargetPath(d.Path),
                        RecommendedValue = boltCand,
                        Rationale = $"替换为标准螺栓库真实规格 {boltCand}。"
                    });
                }
                else if (!string.IsNullOrWhiteSpace(d.Suggestion))
                {
                    suggestions.Add(new DslRepairSuggestion
                    {
                        NodeId = d.NodeId ?? string.Empty,
                        SourceCode = d.Code,
                        TargetPath = NormalizeDiagnosticTargetPath(d.Path),
                        RecommendedValue = string.Empty,
                        Rationale = d.Suggestion
                    });
                }
            }

            // 2. 工程门禁 ReviewFinding 自动修复
            for (int i = 0; i < report.NodeResults.Count; i++)
            {
                var nr = report.NodeResults[i];
                if (nr == null) continue;
                for (int f = 0; f < nr.Findings.Count; f++)
                {
                    var finding = nr.Findings[f];
                    if (finding == null || finding.Severity != CheckSeverity.Fail) continue;

                    string fid = finding.FindingId ?? string.Empty;

                    if (string.Equals(fid, "KK-3D-BETA", StringComparison.OrdinalIgnoreCase))
                    {
                        string recommendedBranch = SuggestSmallerPipeForBeta(doc, nr.NodeId, 0.78);
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = "members.secondarySection",
                            RecommendedValue = recommendedBranch,
                            Rationale = string.IsNullOrEmpty(recommendedBranch)
                                ? finding.Recommendation
                                : $"将支管截面调整为标准圆管 {recommendedBranch} 以满足 β ≤ 0.78。"
                        });
                    }
                    else if (string.Equals(fid, "DET-07", StringComparison.OrdinalIgnoreCase))
                    {
                        double targetHf = ComputeCompliantFilletLeg(finding.RequiredValue, 8.0);
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = "detailing.webFilletLegMm",
                            RecommendedValue = targetHf.ToString("0.#", CultureInfo.InvariantCulture),
                            Rationale = $"增大腹板角焊缝焊脚尺寸 hf 至 {targetHf.ToString("0.#", CultureInfo.InvariantCulture)} mm 以满足 GB 50017 焊脚限值。"
                        });
                    }
                    else if (string.Equals(fid, "DET-08", StringComparison.OrdinalIgnoreCase))
                    {
                        double targetHf = ComputeCompliantFilletLeg(finding.RequiredValue, 8.0);
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = "detailing.flangeFilletLegMm",
                            RecommendedValue = targetHf.ToString("0.#", CultureInfo.InvariantCulture),
                            Rationale = $"增大翼缘角焊缝焊脚尺寸 hf 至 {targetHf.ToString("0.#", CultureInfo.InvariantCulture)} mm。"
                        });
                    }
                    else if (string.Equals(fid, "STR-04", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(fid, "DET-10", StringComparison.OrdinalIgnoreCase))
                    {
                        double curTp = GetConnectionPlateThickness(doc, nr.NodeId);
                        double nextTp = Math.Max(curTp + 8.0, 28.0);
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = "detailing.plateThicknessMm",
                            RecommendedValue = nextTp.ToString("0.#", CultureInfo.InvariantCulture),
                            Rationale = $"将连接端板厚度由 {curTp:0.#} mm 增加至 {nextTp:0.#} mm 以满足受弯承载力与构造要求。"
                        });
                    }
                    else if (fid.StartsWith("CHK-", StringComparison.OrdinalIgnoreCase))
                    {
                        // DslIrCompiler 将 sections.columnSection 映射至工程复核主控截面，故优先升级主控截面
                        string currentSec = GetStructureSection(doc, nr.NodeId, true);
                        string upgradedSec = SuggestStrongerCatalogSection(currentSec, 3);
                        if (string.Equals(upgradedSec, currentSec, StringComparison.OrdinalIgnoreCase))
                            upgradedSec = SuggestStrongerCatalogSection(currentSec, 6);

                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = "sections.columnSection",
                            RecommendedValue = upgradedSec,
                            Rationale = string.IsNullOrEmpty(upgradedSec)
                                ? (finding.Recommendation ?? finding.Title)
                                : $"将主控截面由 {currentSec} 升级为标准型钢库相邻较大规格 {upgradedSec}。"
                        });
                    }
                    else
                    {
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = fid,
                            TargetPath = finding.Domain ?? string.Empty,
                            RecommendedValue = finding.RequiredValue ?? string.Empty,
                            Rationale = finding.Recommendation ?? finding.Title
                        });
                    }
                }
            }

            return DeduplicateAndFilterNoOpSuggestions(suggestions, doc);
        }

        private static List<DslRepairSuggestion> DeduplicateAndFilterNoOpSuggestions(
            List<DslRepairSuggestion> raw,
            DslDocument doc)
        {
            var result = new List<DslRepairSuggestion>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < raw.Count; i++)
            {
                DslRepairSuggestion item = raw[i];
                if (item == null) continue;

                string nodeId = (item.NodeId ?? string.Empty).Trim();
                string targetPath = (item.TargetPath ?? string.Empty).Trim();
                string recVal = (item.RecommendedValue ?? string.Empty).Trim();

                // 若推荐值与当前文档对应字段值相同，不再产生同值无效建议，改为输出 KnownLimit 说明
                if (doc != null &&
                    !string.IsNullOrEmpty(recVal) &&
                    TryGetCurrentFieldValue(doc, nodeId, targetPath, out string currentVal) &&
                    AreRepairValuesEqual(currentVal, recVal, targetPath))
                {
                    string klKey = $"{nodeId}|KnownLimit|{targetPath}";
                    if (seen.Add(klKey))
                    {
                        result.Add(new DslRepairSuggestion
                        {
                            NodeId = nodeId,
                            SourceCode = "KnownLimit",
                            TargetPath = targetPath,
                            RecommendedValue = string.Empty,
                            Rationale = $"[{item.SourceCode}] 推荐值 {recVal} 与当前值相同，该失败项需人工调整几何/荷载，当前自动修复不适用。"
                        });
                    }
                    continue;
                }

                // 同一节点 + 同一 TargetPath + 同一 RecommendedValue 在单轮内只保留一条
                string dedupKey = $"{nodeId}|{targetPath}|{recVal}";
                if (seen.Add(dedupKey))
                {
                    result.Add(item);
                }
            }

            return result;
        }

        /// <summary>
        /// 将修复建议实际应用到 DslDocument 的深拷贝副本上（绝不修改原文档），返回新文档与修复日志。
        /// </summary>
        public static DslRepairApplyResult ApplyRepairs(DslDocument doc, List<DslRepairSuggestion> repairs)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));

            // 深拷贝原文档，确保原文档零突变
            string snapshot = DslJsonCodec.SerializeDocument(doc);
            DslParseResult parsed = DslDocumentParser.Parse(snapshot);
            DslDocument cloned = parsed.IsSuccess && parsed.Document != null ? parsed.Document : new DslDocument();

            var result = new DslRepairApplyResult { RepairedDocument = cloned };
            if (repairs == null || repairs.Count == 0)
                return result;

            for (int i = 0; i < repairs.Count; i++)
            {
                DslRepairSuggestion s = repairs[i];
                if (s == null || string.IsNullOrWhiteSpace(s.RecommendedValue))
                {
                    if (s != null)
                        result.UnappliedLogs.Add($"[{s.SourceCode}] 节点 {s.NodeId}: 缺少可落地推荐值，已跳过。");
                    continue;
                }

                string log;
                bool isNoOp;
                if (TryApplySingleRepair(cloned, s, out log, out isNoOp))
                {
                    result.AppliedCount++;
                    result.AppliedLogs.Add(log);
                }
                else if (isNoOp)
                {
                    result.NoOpLogs.Add(log);
                }
                else
                {
                    result.UnappliedLogs.Add(log);
                }
            }

            return result;
        }

        /// <summary>
        /// 端到端自修复闭环：validate → suggest → apply → re-validate，最多执行 maxRounds 轮（默认 2 轮）。
        /// </summary>
        public static DslRepairLoopResult RepairLoop(string dslJson, int maxRounds = 2)
        {
            if (maxRounds < 0) maxRounds = 0;

            string currentJson = dslJson ?? string.Empty;
            DslValidationReport currentReport = DslEngineeringGate.DryRun(currentJson, out ModelingExecutionPlan currentPlan);
            DslParseResult currentParse = DslDocumentParser.Parse(currentJson);
            DslDocument currentDoc = currentParse.IsSuccess ? currentParse.Document : null;

            var loop = new DslRepairLoopResult
            {
                FinalDslJson = currentJson,
                FinalDocument = currentDoc,
                FinalReport = currentReport,
                FinalPlan = currentPlan,
                Converged = currentReport != null && currentReport.CanExecute
            };

            if (loop.Converged || currentDoc == null || maxRounds == 0)
                return loop;

            for (int round = 1; round <= maxRounds; round++)
            {
                var roundLog = new DslRepairRoundLog
                {
                    RoundIndex = round,
                    InitialFailCount = currentReport.FailCount
                };

                List<DslRepairSuggestion> suggestions = SuggestRepairs(currentReport, currentDoc);
                roundLog.Suggestions.AddRange(suggestions);

                if (suggestions.Count == 0)
                {
                    roundLog.PostFailCount = currentReport.FailCount;
                    loop.Rounds.Add(roundLog);
                    loop.RoundsExecuted = round;
                    if (roundLog.PostFailCount >= roundLog.InitialFailCount)
                        loop.Stagnated = true;
                    break;
                }

                DslRepairApplyResult applied = ApplyRepairs(currentDoc, suggestions);
                roundLog.AppliedLogs.AddRange(applied.AppliedLogs);
                roundLog.NoOpLogs.AddRange(applied.NoOpLogs);

                if (applied.AppliedCount == 0 || applied.RepairedDocument == null)
                {
                    roundLog.PostFailCount = currentReport.FailCount;
                    loop.Rounds.Add(roundLog);
                    loop.RoundsExecuted = round;
                    if (roundLog.PostFailCount >= roundLog.InitialFailCount)
                        loop.Stagnated = true;
                    break;
                }

                currentDoc = applied.RepairedDocument;
                currentJson = DslJsonCodec.SerializeDocument(currentDoc);
                currentReport = DslEngineeringGate.DryRun(currentJson, out currentPlan);

                roundLog.PostFailCount = currentReport.FailCount;
                loop.Rounds.Add(roundLog);
                loop.RoundsExecuted = round;
                loop.FinalDocument = currentDoc;
                loop.FinalDslJson = currentJson;
                loop.FinalReport = currentReport;
                loop.FinalPlan = currentPlan;
                loop.Converged = currentReport.CanExecute;

                if (loop.Converged)
                    break;
            }

            return loop;
        }

        private static bool TryApplySingleRepair(DslDocument doc, DslRepairSuggestion s, out string log, out bool isNoOp)
        {
            isNoOp = false;
            string path = (s.TargetPath ?? string.Empty).Trim();
            string val = (s.RecommendedValue ?? string.Empty).Trim();
            string nodeId = (s.NodeId ?? string.Empty).Trim();

            // 1. 构件级修复（sections.*）
            DslStructureSpec st = FindStructure(doc, nodeId, path);
            if (st != null)
            {
                if (st.Sections == null) st.Sections = new DslStructureSectionsSpec();

                if (path.EndsWith("columnSection", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (st.Sections.ColumnSection ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 构件 {st.Id}.sections.columnSection 与现值相同（{val}），跳过。";
                        return false;
                    }
                    st.Sections.ColumnSection = val;
                    log = $"[{s.SourceCode}] 构件 {st.Id}.sections.columnSection: {oldVal} -> {val}";
                    return true;
                }
                if (path.EndsWith("beamSection", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (st.Sections.BeamSection ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 构件 {st.Id}.sections.beamSection 与现值相同（{val}），跳过。";
                        return false;
                    }
                    st.Sections.BeamSection = val;
                    log = $"[{s.SourceCode}] 构件 {st.Id}.sections.beamSection: {oldVal} -> {val}";
                    return true;
                }
                if (path.EndsWith("braceSection", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (st.Sections.BraceSection ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 构件 {st.Id}.sections.braceSection 与现值相同（{val}），跳过。";
                        return false;
                    }
                    st.Sections.BraceSection = val;
                    log = $"[{s.SourceCode}] 构件 {st.Id}.sections.braceSection: {oldVal} -> {val}";
                    return true;
                }
            }

            // 2. 深化节点级修复（members.* / detailing.*）
            DslConnectionSpec cn = FindConnection(doc, nodeId, path);
            if (cn != null)
            {
                if (cn.Members == null) cn.Members = new DslConnectionMembersSpec();
                if (cn.Detailing == null) cn.Detailing = new DslConnectionDetailingSpec();

                if (path.EndsWith("mainSection", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (cn.Members.MainSection ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.members.mainSection 与现值相同（{val}），跳过。";
                        return false;
                    }
                    cn.Members.MainSection = val;
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.members.mainSection: {oldVal} -> {val}";
                    return true;
                }
                if (path.EndsWith("secondarySection", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (cn.Members.SecondarySection ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.members.secondarySection 与现值相同（{val}），跳过。";
                        return false;
                    }
                    cn.Members.SecondarySection = val;
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.members.secondarySection: {oldVal} -> {val}";
                    return true;
                }
                if (path.EndsWith("boltDesignation", StringComparison.OrdinalIgnoreCase))
                {
                    string oldVal = (cn.Detailing.BoltDesignation ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.detailing.boltDesignation 与现值相同（{val}），跳过。";
                        return false;
                    }
                    cn.Detailing.BoltDesignation = val;
                    if (val.StartsWith("M", StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(val.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int dia))
                    {
                        cn.Detailing.BoltDiameterMm = dia;
                    }
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.detailing.boltDesignation: {oldVal} -> {val}";
                    return true;
                }
                if (path.EndsWith("webFilletLegMm", StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double webHf))
                {
                    double oldVal = cn.Detailing.WebFilletLegMm ?? 6.0;
                    if (Math.Abs(oldVal - webHf) < 1e-6)
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.detailing.webFilletLegMm 与现值相同（{webHf:0.#}），跳过。";
                        return false;
                    }
                    cn.Detailing.WebFilletLegMm = webHf;
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.detailing.webFilletLegMm: {oldVal:0.#} -> {webHf:0.#}";
                    return true;
                }
                if (path.EndsWith("flangeFilletLegMm", StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double flangeHf))
                {
                    double oldVal = cn.Detailing.FlangeFilletLegMm ?? 6.0;
                    if (Math.Abs(oldVal - flangeHf) < 1e-6)
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.detailing.flangeFilletLegMm 与现值相同（{flangeHf:0.#}），跳过。";
                        return false;
                    }
                    cn.Detailing.FlangeFilletLegMm = flangeHf;
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.detailing.flangeFilletLegMm: {oldVal:0.#} -> {flangeHf:0.#}";
                    return true;
                }
                if (path.EndsWith("plateThicknessMm", StringComparison.OrdinalIgnoreCase) &&
                    double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double tp))
                {
                    double oldVal = cn.Detailing.PlateThicknessMm ?? 16.0;
                    if (Math.Abs(oldVal - tp) < 1e-6)
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 节点 {cn.Id}.detailing.plateThicknessMm 与现值相同（{tp:0.#}），跳过。";
                        return false;
                    }
                    cn.Detailing.PlateThicknessMm = tp;
                    log = $"[{s.SourceCode}] 节点 {cn.Id}.detailing.plateThicknessMm: {oldVal:0.#} -> {tp:0.#}";
                    return true;
                }
            }

            // 3. 轴网联动建模截面修复
            if (doc.GridModelings != null && path.EndsWith("sectionName", StringComparison.OrdinalIgnoreCase))
            {
                var gm = doc.GridModelings.FirstOrDefault(
                    x => x != null && string.Equals(x.Id, nodeId, StringComparison.OrdinalIgnoreCase));
                if (gm != null)
                {
                    if (gm.Options == null) gm.Options = new DslGridModelingOptionsSpec();
                    string oldVal = (gm.Options.SectionName ?? string.Empty).Trim();
                    if (string.Equals(oldVal, val, StringComparison.OrdinalIgnoreCase))
                    {
                        isNoOp = true;
                        log = $"[no-op][{s.SourceCode}] 轴网联动 {gm.Id}.options.sectionName 与现值相同（{val}），跳过。";
                        return false;
                    }
                    gm.Options.SectionName = val;
                    log = $"[{s.SourceCode}] 轴网联动 {gm.Id}.options.sectionName: {oldVal} -> {val}";
                    return true;
                }
            }

            log = $"[{s.SourceCode}] 未匹配到可写字段（NodeId={nodeId}, Path={path}, Value={val}）。";
            return false;
        }

        private static bool TryGetCurrentFieldValue(DslDocument doc, string nodeId, string targetPath, out string currentValue)
        {
            currentValue = string.Empty;
            if (doc == null || string.IsNullOrWhiteSpace(targetPath)) return false;

            string path = targetPath.Trim();

            DslStructureSpec st = FindStructure(doc, nodeId, path);
            if (st?.Sections != null)
            {
                if (path.EndsWith("columnSection", StringComparison.OrdinalIgnoreCase))
                {
                    currentValue = st.Sections.ColumnSection ?? string.Empty;
                    return true;
                }
                if (path.EndsWith("beamSection", StringComparison.OrdinalIgnoreCase))
                {
                    currentValue = st.Sections.BeamSection ?? string.Empty;
                    return true;
                }
                if (path.EndsWith("braceSection", StringComparison.OrdinalIgnoreCase))
                {
                    currentValue = st.Sections.BraceSection ?? string.Empty;
                    return true;
                }
            }

            DslConnectionSpec cn = FindConnection(doc, nodeId, path);
            if (cn != null)
            {
                if (cn.Members != null)
                {
                    if (path.EndsWith("mainSection", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = cn.Members.MainSection ?? string.Empty;
                        return true;
                    }
                    if (path.EndsWith("secondarySection", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = cn.Members.SecondarySection ?? string.Empty;
                        return true;
                    }
                }
                if (cn.Detailing != null)
                {
                    if (path.EndsWith("boltDesignation", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = cn.Detailing.BoltDesignation ?? string.Empty;
                        return true;
                    }
                    if (path.EndsWith("webFilletLegMm", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = (cn.Detailing.WebFilletLegMm ?? 6.0).ToString("0.###", CultureInfo.InvariantCulture);
                        return true;
                    }
                    if (path.EndsWith("flangeFilletLegMm", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = (cn.Detailing.FlangeFilletLegMm ?? 6.0).ToString("0.###", CultureInfo.InvariantCulture);
                        return true;
                    }
                    if (path.EndsWith("plateThicknessMm", StringComparison.OrdinalIgnoreCase))
                    {
                        currentValue = (cn.Detailing.PlateThicknessMm ?? 16.0).ToString("0.###", CultureInfo.InvariantCulture);
                        return true;
                    }
                }
            }

            if (doc.GridModelings != null && path.EndsWith("sectionName", StringComparison.OrdinalIgnoreCase))
            {
                var gm = doc.GridModelings.FirstOrDefault(
                    x => x != null && string.Equals(x.Id, nodeId, StringComparison.OrdinalIgnoreCase));
                if (gm?.Options != null)
                {
                    currentValue = gm.Options.SectionName ?? string.Empty;
                    return true;
                }
            }

            return false;
        }

        private static bool AreRepairValuesEqual(string currentVal, string recommendedVal, string targetPath)
        {
            string cur = (currentVal ?? string.Empty).Trim();
            string rec = (recommendedVal ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(targetPath) &&
                (targetPath.EndsWith("webFilletLegMm", StringComparison.OrdinalIgnoreCase) ||
                 targetPath.EndsWith("flangeFilletLegMm", StringComparison.OrdinalIgnoreCase) ||
                 targetPath.EndsWith("plateThicknessMm", StringComparison.OrdinalIgnoreCase)))
            {
                if (double.TryParse(cur, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) &&
                    double.TryParse(rec, NumberStyles.Float, CultureInfo.InvariantCulture, out double b))
                {
                    return Math.Abs(a - b) < 1e-6;
                }
            }

            return string.Equals(cur, rec, StringComparison.OrdinalIgnoreCase);
        }

        private static DslStructureSpec FindStructure(DslDocument doc, string nodeId, string path)
        {
            if (doc?.Structures == null || doc.Structures.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(nodeId))
            {
                var byId = doc.Structures.FirstOrDefault(
                    x => x != null && string.Equals(x.Id, nodeId, StringComparison.OrdinalIgnoreCase));
                if (byId != null) return byId;
            }
            int idx = ExtractCollectionIndex(path, "structures");
            if (idx >= 0 && idx < doc.Structures.Count) return doc.Structures[idx];
            return null;
        }

        private static DslConnectionSpec FindConnection(DslDocument doc, string nodeId, string path)
        {
            if (doc?.Connections == null || doc.Connections.Count == 0) return null;
            if (!string.IsNullOrWhiteSpace(nodeId))
            {
                var byId = doc.Connections.FirstOrDefault(
                    x => x != null && string.Equals(x.Id, nodeId, StringComparison.OrdinalIgnoreCase));
                if (byId != null) return byId;
            }
            int idx = ExtractCollectionIndex(path, "connections");
            if (idx >= 0 && idx < doc.Connections.Count) return doc.Connections[idx];
            return null;
        }

        private static int ExtractCollectionIndex(string path, string collectionName)
        {
            if (string.IsNullOrWhiteSpace(path)) return -1;
            Match m = Regex.Match(path, collectionName + @"\[(\d+)\]", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx))
                return idx;
            return -1;
        }

        private static string NormalizeDiagnosticTargetPath(string rawPath)
        {
            return string.IsNullOrWhiteSpace(rawPath) ? string.Empty : rawPath.Trim();
        }

        private static string GetStructureSection(DslDocument doc, string nodeId, bool isColumn)
        {
            if (doc?.Structures == null) return string.Empty;
            var st = doc.Structures.FirstOrDefault(
                s => s != null && string.Equals(s.Id, nodeId, StringComparison.OrdinalIgnoreCase));
            if (st?.Sections == null) return string.Empty;
            return isColumn ? (st.Sections.ColumnSection ?? string.Empty) : (st.Sections.BeamSection ?? string.Empty);
        }

        private static double GetConnectionPlateThickness(DslDocument doc, string nodeId)
        {
            if (doc?.Connections == null) return 20.0;
            var cn = doc.Connections.FirstOrDefault(
                c => c != null && string.Equals(c.Id, nodeId, StringComparison.OrdinalIgnoreCase));
            return cn?.Detailing?.PlateThicknessMm ?? 20.0;
        }

        /// <summary>在真实型钢库中按同截面族向上升级 step 档标准规格（绝不编造规格）。</summary>
        private static string SuggestStrongerCatalogSection(string currentSectionName, int step)
        {
            SectionProfile cur = SectionCatalogService.TryFindByName(currentSectionName ?? string.Empty);
            IReadOnlyList<SectionProfile> all = SectionCatalogService.GetAllSections();
            if (all == null || all.Count == 0) return string.Empty;

            if (cur == null)
            {
                var fallback = all.FirstOrDefault(s => s.ShapeType == SectionShapeType.HBeam && s.H >= 400);
                return fallback != null ? fallback.Name : all[0].Name;
            }

            // 优先匹配相同前缀家族（如 HN/HW/HM/BOX/P），否则匹配同 ShapeType
            string prefix = ExtractLettersPrefix(cur.Name);
            List<SectionProfile> sameFamily = all
                .Where(s => s.ShapeType == cur.ShapeType &&
                            (string.IsNullOrEmpty(prefix) || s.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                .OrderBy(s => s.H * s.H * (s.Tf > 0 ? s.Tf : 1.0))
                .ThenBy(s => s.H)
                .ToList();

            if (sameFamily.Count <= 1)
            {
                sameFamily = all
                    .Where(s => s.ShapeType == cur.ShapeType)
                    .OrderBy(s => s.H * s.H * (s.Tf > 0 ? s.Tf : 1.0))
                    .ThenBy(s => s.H)
                    .ToList();
            }

            int curIdx = sameFamily.FindIndex(s => string.Equals(s.Name, cur.Name, StringComparison.OrdinalIgnoreCase));
            if (curIdx < 0)
            {
                var bigger = sameFamily.FirstOrDefault(s => s.H > cur.H);
                return bigger != null ? bigger.Name : sameFamily[sameFamily.Count - 1].Name;
            }

            int targetIdx = Math.Min(sameFamily.Count - 1, curIdx + Math.Max(1, step));
            return sameFamily[targetIdx].Name;
        }

        private static string PickNearestCatalogSection(string diagnosticMessage)
        {
            IReadOnlyList<SectionProfile> all = SectionCatalogService.GetAllSections();
            if (all == null || all.Count == 0) return string.Empty;

            string prefix = "HW";
            if (!string.IsNullOrWhiteSpace(diagnosticMessage))
            {
                if (diagnosticMessage.IndexOf("HN", StringComparison.OrdinalIgnoreCase) >= 0) prefix = "HN";
                else if (diagnosticMessage.IndexOf("BOX", StringComparison.OrdinalIgnoreCase) >= 0) prefix = "BOX";
                else if (diagnosticMessage.IndexOf("P", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         diagnosticMessage.IndexOf("HW", StringComparison.OrdinalIgnoreCase) < 0) prefix = "P";
                else if (diagnosticMessage.IndexOf("L", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         diagnosticMessage.IndexOf("HW", StringComparison.OrdinalIgnoreCase) < 0) prefix = "L";
            }

            var match = all.FirstOrDefault(s => s.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
            return match != null ? match.Name : all[0].Name;
        }

        private static string PickNearestCatalogBolt(string diagnosticMessage)
        {
            var allBolts = BoltCatalogService.GetAll();
            if (allBolts == null || allBolts.Count == 0) return "M20";

            var m20 = allBolts.FirstOrDefault(b => string.Equals(b.Designation, "M20", StringComparison.OrdinalIgnoreCase));
            return m20 != null ? m20.Designation : allBolts[0].Designation;
        }

        private static double ComputeCompliantFilletLeg(string requiredValue, double fallback)
        {
            if (string.IsNullOrWhiteSpace(requiredValue)) return fallback;

            // 从 "下限 hf,min = 1.5√tmax = 6.7 mm；上限 hf,max = 1.2tmin = 7.8 mm" 提取下限与上限
            double minVal = 0;
            double maxVal = 0;
            Match minMatch = Regex.Match(requiredValue, @"hf,min\s*=\s*[^=]*=\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);
            Match maxMatch = Regex.Match(requiredValue, @"hf,max\s*=\s*[^=]*=\s*(\d+(?:\.\d+)?)", RegexOptions.IgnoreCase);

            if (minMatch.Success)
                double.TryParse(minMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out minVal);
            if (maxMatch.Success)
                double.TryParse(maxMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out maxVal);

            if (minVal > 0)
            {
                double ceilMin = Math.Ceiling(minVal);
                if (maxVal > 0 && ceilMin > maxVal)
                    return Math.Round((minVal + maxVal) * 0.5, 1);
                return ceilMin;
            }

            MatchCollection nums = NumRegex.Matches(requiredValue);
            if (nums.Count > 0 && double.TryParse(nums[0].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= 4 && v <= 20)
                return Math.Ceiling(v);

            return fallback;
        }

        private static string SuggestSmallerPipeForBeta(DslDocument doc, string connectionNodeId, double maxBeta)
        {
            if (doc?.Connections == null) return string.Empty;
            var cn = doc.Connections.FirstOrDefault(
                c => c != null && string.Equals(c.Id, connectionNodeId, StringComparison.OrdinalIgnoreCase));
            if (cn?.Members == null || string.IsNullOrWhiteSpace(cn.Members.MainSection)) return string.Empty;

            var mainSec = SectionCatalogService.TryFindByName(cn.Members.MainSection.Trim());
            if (mainSec == null || mainSec.H <= 1e-6) return string.Empty;

            double maxBranchDia = mainSec.H * maxBeta;
            var pipes = SectionCatalogService.GetAllSections()
                .Where(s => s.ShapeType == SectionShapeType.PipeTube && s.H > 0 && s.H <= maxBranchDia)
                .OrderByDescending(s => s.H)
                .ToList();

            return pipes.Count > 0 ? pipes[0].Name : string.Empty;
        }

        private static string ExtractLettersPrefix(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            int len = 0;
            while (len < name.Length && char.IsLetter(name[len])) len++;
            return name.Substring(0, len);
        }

        private static string ExtractFirstCandidate(string suggestion)
        {
            if (string.IsNullOrWhiteSpace(suggestion)) return string.Empty;
            int colon = suggestion.IndexOf('：');
            if (colon < 0) colon = suggestion.IndexOf(':');
            if (colon < 0 || colon + 1 >= suggestion.Length) return string.Empty;
            string tail = suggestion.Substring(colon + 1).Trim();
            int comma = tail.IndexOf(',');
            string first = comma > 0 ? tail.Substring(0, comma).Trim() : tail;
            return first.TrimEnd('。', '.', '；', ';');
        }
    }
}
