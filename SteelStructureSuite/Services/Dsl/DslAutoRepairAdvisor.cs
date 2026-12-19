using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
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

    /// <summary>
    /// AI 自修复建议引擎（无头）：
    /// 消费 DslValidationReport 中的 Fail 诊断与 ReviewFinding，结合 SectionCatalogService 给出可机读修复建议。
    /// </summary>
    public static class DslAutoRepairAdvisor
    {
        public static List<DslRepairSuggestion> SuggestRepairs(DslValidationReport report, DslDocument doc = null)
        {
            var suggestions = new List<DslRepairSuggestion>();
            if (report == null) return suggestions;

            // 1. 语义诊断自动修复（如 DSL-SEC-001 截面名不在库中 -> 建议相近标准规格）
            for (int i = 0; i < report.Diagnostics.Count; i++)
            {
                var d = report.Diagnostics[i];
                if (d == null || d.Severity != CheckSeverity.Fail) continue;

                if (string.Equals(d.Code, "DSL-SEC-001", StringComparison.OrdinalIgnoreCase))
                {
                    string candidate = ExtractFirstCandidate(d.Suggestion);
                    suggestions.Add(new DslRepairSuggestion
                    {
                        NodeId = d.NodeId,
                        SourceCode = d.Code,
                        TargetPath = d.Path,
                        RecommendedValue = candidate,
                        Rationale = string.IsNullOrEmpty(candidate)
                            ? d.Suggestion
                            : $"替换为标准型钢库相邻规格 {candidate}。"
                    });
                }
                else if (!string.IsNullOrWhiteSpace(d.Suggestion))
                {
                    suggestions.Add(new DslRepairSuggestion
                    {
                        NodeId = d.NodeId,
                        SourceCode = d.Code,
                        TargetPath = d.Path,
                        RecommendedValue = string.Empty,
                        Rationale = d.Suggestion
                    });
                }
            }

            // 2. 工程门禁 ReviewFinding 自动修复（如 KK 节点 β > 0.78 -> 推荐满足 β <= 0.78 的最大标准圆管规格）
            for (int i = 0; i < report.NodeResults.Count; i++)
            {
                var nr = report.NodeResults[i];
                if (nr == null) continue;
                for (int f = 0; f < nr.Findings.Count; f++)
                {
                    var finding = nr.Findings[f];
                    if (finding == null || finding.Severity != CheckSeverity.Fail) continue;

                    if (string.Equals(finding.FindingId, "KK-3D-BETA", StringComparison.OrdinalIgnoreCase))
                    {
                        string recommendedBranch = SuggestSmallerPipeForBeta(doc, nr.NodeId, 0.78);
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = finding.FindingId,
                            TargetPath = "members.secondarySection",
                            RecommendedValue = recommendedBranch,
                            Rationale = string.IsNullOrEmpty(recommendedBranch)
                                ? finding.Recommendation
                                : $"将支管截面调整为 {recommendedBranch} 以满足 β ≤ 0.78。"
                        });
                    }
                    else
                    {
                        suggestions.Add(new DslRepairSuggestion
                        {
                            NodeId = nr.NodeId,
                            SourceCode = finding.FindingId,
                            TargetPath = finding.Domain ?? string.Empty,
                            RecommendedValue = finding.RequiredValue ?? string.Empty,
                            Rationale = finding.Recommendation ?? finding.Title
                        });
                    }
                }
            }

            return suggestions;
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

        private static string ExtractFirstCandidate(string suggestion)
        {
            if (string.IsNullOrWhiteSpace(suggestion)) return string.Empty;
            int colon = suggestion.IndexOf('：');
            if (colon < 0) colon = suggestion.IndexOf(':');
            if (colon < 0 || colon + 1 >= suggestion.Length) return string.Empty;
            string tail = suggestion.Substring(colon + 1).Trim();
            int comma = tail.IndexOf(',');
            return comma > 0 ? tail.Substring(0, comma).Trim() : tail;
        }
    }
}
