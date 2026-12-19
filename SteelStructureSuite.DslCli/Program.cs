using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.DslCli
{
    /// <summary>
    /// SteelStructureDSL 无头命令行工具（AI 自修复闭环底座，纯 net8.0 零第三方依赖）：
    /// - catalog [--out &lt;dir&gt;]                     导出或输出能力清单与 JSON Schema
    /// - validate &lt;file&gt; [--repair] [--out &lt;out&gt;] 执行语义与工程门禁，可选执行 2 轮自修复闭环并写盘
    /// - apply &lt;file&gt; [--out &lt;file&gt;]              无头编译 ModelingExecutionPlan 并输出可执行计划 JSON
    /// - diff &lt;old&gt; &lt;new&gt;                          执行字段级差分并输出增量执行计划（不重建未变更节点）
    /// </summary>
    public static class Program
    {
        private static readonly JsonSerializerOptions JsonOpts = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args == null || args.Length == 0 || IsHelp(args[0]))
            {
                PrintUsage();
                return 0;
            }

            string cmd = args[0].Trim().ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "catalog":
                        return RunCatalog(args);
                    case "validate":
                        return RunValidate(args);
                    case "apply":
                        return RunApply(args);
                    case "diff":
                        return RunDiff(args);
                    default:
                        Console.Error.WriteLine($"未知子命令：{args[0]}");
                        PrintUsage();
                        return 1;
                }
            }
            catch (Exception ex)
            {
                WriteJson(new { ok = false, command = cmd, error = ex.Message });
                return 1;
            }
        }

        private static int RunCatalog(string[] args)
        {
            string outDir = GetOptionValue(args, "--out");
            if (!string.IsNullOrWhiteSpace(outDir))
            {
                DslCatalogExportSummary summary = DslCapabilityCatalogExporter.ExportAllToDirectory(outDir);
                WriteJson(new
                {
                    ok = true,
                    command = "catalog",
                    outputDir = Path.GetFullPath(outDir),
                    structureCount = summary.StructureCount,
                    connectionCount = summary.ConnectionCount,
                    sectionCount = summary.SectionCount,
                    boltCount = summary.BoltCount,
                    files = new[]
                    {
                        "capability-index.json",
                        "catalog-sections.compact.json",
                        "catalog-bolts.compact.json",
                        "dsl-v1.0.schema.json"
                    }
                });
                return 0;
            }

            Console.WriteLine(DslCapabilityCatalogExporter.ExportIndexJson());
            return 0;
        }

        private static int RunValidate(string[] args)
        {
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
            {
                Console.Error.WriteLine("用法：validate <dsl.json> [--repair] [--out <fixed.json>]");
                return 1;
            }

            string filePath = args[1];
            bool withRepair = args.Any(a => string.Equals(a, "--repair", StringComparison.OrdinalIgnoreCase));
            string outFixedPath = GetOptionValue(args, "--out");
            string json = File.ReadAllText(filePath, Encoding.UTF8);

            DslValidationReport report;
            ModelingExecutionPlan plan;
            List<DslRepairSuggestion> repairs = new List<DslRepairSuggestion>();
            DslRepairLoopResult loopResult = null;
            string writtenFixedFile = null;

            if (withRepair)
            {
                loopResult = DslAutoRepairAdvisor.RepairLoop(json, 2);
                report = loopResult.FinalReport;
                plan = loopResult.FinalPlan;
                repairs = loopResult.Rounds.SelectMany(r => r.Suggestions).ToList();

                if (!string.IsNullOrWhiteSpace(outFixedPath) &&
                    loopResult.Converged &&
                    !string.IsNullOrWhiteSpace(loopResult.FinalDslJson))
                {
                    string fullOut = Path.GetFullPath(outFixedPath);
                    string dir = Path.GetDirectoryName(fullOut);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(fullOut, loopResult.FinalDslJson, new UTF8Encoding(false));
                    writtenFixedFile = fullOut;
                }
            }
            else
            {
                report = DslEngineeringGate.DryRun(json, out plan);
            }

            WriteJson(new
            {
                ok = report.CanExecute,
                command = "validate",
                file = Path.GetFullPath(filePath),
                policyMode = report.PolicyMode,
                canExecute = report.CanExecute,
                passCount = report.PassCount,
                warningCount = report.WarningCount,
                failCount = report.FailCount,
                irOpCount = plan?.Operations.Count ?? 0,
                repairLoopExecuted = withRepair,
                repairConverged = loopResult?.Converged ?? report.CanExecute,
                repairStagnated = loopResult?.Stagnated ?? false,
                repairRoundsExecuted = loopResult?.RoundsExecuted ?? 0,
                repairedOutputFile = writtenFixedFile,
                repairRounds = loopResult != null
                    ? loopResult.Rounds.Select(r => new
                    {
                        round = r.RoundIndex,
                        initialFailCount = r.InitialFailCount,
                        postFailCount = r.PostFailCount,
                        appliedLogs = r.AppliedLogs,
                        noOpLogs = r.NoOpLogs
                    }).ToList()
                    : null,
                diagnostics = report.Diagnostics.Select(d => new
                {
                    severity = d.Severity.ToString(),
                    code = d.Code,
                    path = d.Path,
                    message = d.Message
                }).ToList(),
                nodeResults = report.NodeResults.Select(n => new
                {
                    nodeId = n.NodeId,
                    kind = n.Kind,
                    typeName = n.TypeName,
                    status = n.Status.ToString(),
                    findings = n.Findings.Select(f => new
                    {
                        findingId = f.FindingId,
                        severity = f.Severity.ToString(),
                        title = f.Title,
                        actualValue = f.ActualValue,
                        requiredValue = f.RequiredValue,
                        codeClause = f.CodeClause
                    }).ToList()
                }).ToList(),
                repairSuggestions = repairs.Select(r => new
                {
                    nodeId = r.NodeId,
                    sourceCode = r.SourceCode,
                    targetPath = r.TargetPath,
                    recommendedValue = r.RecommendedValue,
                    rationale = r.Rationale
                }).ToList()
            });

            return report.CanExecute ? 0 : 2;
        }

        private static int RunApply(string[] args)
        {
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]))
            {
                Console.Error.WriteLine("用法：apply <dsl.json> [--out <plan.json>]");
                return 1;
            }

            string filePath = args[1];
            string outFile = GetOptionValue(args, "--out");
            string json = File.ReadAllText(filePath, Encoding.UTF8);

            DslParseResult parsed = DslDocumentParser.Parse(json);
            DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
            if (!report.CanExecute || plan == null)
            {
                List<DslRepairSuggestion> repairs = DslAutoRepairAdvisor.SuggestRepairs(report, parsed?.Document);
                WriteJson(new
                {
                    ok = false,
                    command = "apply",
                    blocked = true,
                    failCount = report.FailCount,
                    repairSuggestions = repairs
                });
                return 2;
            }

            var payload = new
            {
                ok = true,
                command = "apply",
                mode = "headless-plan",
                planId = plan.PlanId,
                dslVersion = plan.DslVersion,
                dslSha256 = DslTraceSerializer.ComputeSha256Hex(json),
                opCount = plan.Operations.Count,
                operations = plan.Operations.Select(op => new
                {
                    opId = op.OpId,
                    kind = op.Kind.ToString(),
                    sourceNodeId = op.SourceNodeId
                }).ToList()
            };

            string outputJson = JsonSerializer.Serialize(payload, JsonOpts);
            if (!string.IsNullOrWhiteSpace(outFile))
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(outFile));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(outFile, outputJson, new UTF8Encoding(false));
            }

            Console.WriteLine(outputJson);
            return 0;
        }

        private static int RunDiff(string[] args)
        {
            if (args.Length < 3 || string.IsNullOrWhiteSpace(args[1]) || string.IsNullOrWhiteSpace(args[2]))
            {
                Console.Error.WriteLine("用法：diff <old.dsl.json> <new.dsl.json>");
                return 1;
            }

            string oldJson = File.ReadAllText(args[1], Encoding.UTF8);
            string newJson = File.ReadAllText(args[2], Encoding.UTF8);

            var oldParse = DslDocumentParser.Parse(oldJson);
            var newParse = DslDocumentParser.Parse(newJson);
            if (!oldParse.IsSuccess || oldParse.Document == null || !newParse.IsSuccess || newParse.Document == null)
            {
                WriteJson(new
                {
                    ok = false,
                    command = "diff",
                    error = "输入的旧版或新版 DSL JSON 解析失败。"
                });
                return 1;
            }

            DslDiffResult diff = DslDocumentDiffer.Diff(oldParse.Document, newParse.Document);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            var syntheticTrace = new DslTraceRecord();
            int h = 0x1000;
            foreach (var g in oldParse.Document.AxisGrids)
            {
                if (g != null && !string.IsNullOrWhiteSpace(g.Id))
                    syntheticTrace.Mappings.Add(new DslTraceMappingItem { NodeId = g.Id, Kind = "AxisGrid", GridId = g.Id });
            }
            foreach (var s in oldParse.Document.Structures)
            {
                if (s != null && !string.IsNullOrWhiteSpace(s.Id))
                    syntheticTrace.Mappings.Add(new DslTraceMappingItem { NodeId = s.Id, Kind = "Structure", PrimaryHandle = (h++).ToString("X") });
            }
            foreach (var c in oldParse.Document.Connections)
            {
                if (c != null && !string.IsNullOrWhiteSpace(c.Id))
                    syntheticTrace.Mappings.Add(new DslTraceMappingItem { NodeId = c.Id, Kind = "Connection", PrimaryHandle = (h++).ToString("X") });
            }

            DslIncrementalPlan incPlan = targetPlan != null
                ? DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, syntheticTrace)
                : new DslIncrementalPlan();

            WriteJson(new
            {
                ok = true,
                command = "diff",
                hasChanges = diff.HasChanges,
                unchangedNodeIds = diff.UnchangedNodeIds.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(),
                summary = new
                {
                    preserved = incPlan.PreservedCount,
                    inPlaceUpdated = incPlan.InPlaceUpdatedCount,
                    syncedGrids = incPlan.SyncedGridCount,
                    recreated = incPlan.RecreatedCount,
                    added = incPlan.AddedCount,
                    deleted = incPlan.DeletedCount
                },
                changes = diff.Changes.Select(c => new
                {
                    nodeId = c.NodeId,
                    category = c.Category,
                    changeKind = c.ChangeKind.ToString(),
                    requiresRecreate = c.RequiresRecreate,
                    changedFields = c.ChangedFields
                }).ToList(),
                incrementalActions = incPlan.Actions.Select(a => new
                {
                    nodeId = a.NodeId,
                    category = a.Category,
                    actionKind = a.ActionKind.ToString(),
                    changedFields = a.ChangedFields
                }).ToList()
            });

            return 0;
        }

        private static bool IsHelp(string arg)
        {
            return string.Equals(arg, "-h", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(arg, "--help", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(arg, "help", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetOptionValue(string[] args, string optionName)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], optionName, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            }
            return null;
        }

        private static void WriteJson(object obj)
        {
            Console.WriteLine(JsonSerializer.Serialize(obj, JsonOpts));
        }

        private static void PrintUsage()
        {
            Console.WriteLine("SteelStructureSuite.DslCli (SteelStructureDSL v1.0 无头命令行工具)");
            Console.WriteLine("用法：");
            Console.WriteLine("  catalog [--out <dir>]                        导出能力清单、型钢/螺栓目录与 JSON Schema");
            Console.WriteLine("  validate <dsl.json> [--repair] [--out <out>] 执行校验，可选 2 轮自修复闭环并写盘");
            Console.WriteLine("  apply <dsl.json> [--out <out>]               编译无头 ModelingExecutionPlan 并输出执行计划 JSON");
            Console.WriteLine("  diff <old.json> <new.json>                   字段级差分并生成增量更新计划");
        }
    }
}
