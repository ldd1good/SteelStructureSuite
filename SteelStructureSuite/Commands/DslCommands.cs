using System;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DslCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// AI 建模 DSL 命令入口（Phase 2）：
    /// - SS_DSL_APPLY：选择 DSL JSON 文件 → 解析与工程门禁 → 原子事务执行建模
    /// - SS_DSL_DRYRUN：仅执行解析、语义校验与工程规范门禁，不修改图形
    /// - SS_DSL_EXPORT_CAP：导出最新能力清单与 JSON Schema 到用户选定目录
    /// </summary>
    public class DslCommands
    {
        [CommandMethod(DslCommandNames.Apply, CommandFlags.Modal)]
        public void ApplyDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string filePath = PickOpenDslFile("选择要执行的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                PrintValidationSummary(ed, filePath, report, plan);

                if (!report.CanExecute || plan == null)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 工程门禁未通过（strict 模式存在 Fail 项），已阻止建模。\n");
                    return;
                }

                DslExecutionResult exec = DslCadExecutor.Execute(doc, plan, json);
                if (exec.Success)
                {
                    ed.WriteMessage(
                        $"\n[SteelStructureSuite] DSL 建模完成：执行指令 {exec.ExecutedOpCount} 条，" +
                        $"轴网 {exec.CreatedGridCount} 套、轴网联动构件 {exec.CreatedGridMemberCount} 个、" +
                        $"参数化构件 {exec.CreatedStructureCount} 个、深化节点 {exec.CreatedConnectionCount} 个、" +
                        $"编组 {exec.AssignedGroupCount} 组（共生成图元 {exec.CreatedEntityCount} 个）。\n" +
                        $"[SteelStructureSuite] 溯源已写入 NOD/{DslCommandNames.NodTraceDictionaryName}（PlanId={exec.PlanId}，SHA256={exec.DslSha256.Substring(0, 12)}...）。\n");
                }
                else
                {
                    ed.WriteMessage(
                        $"\n[SteelStructureSuite] DSL 建模失败（Op={exec.FailedOpId}）：{exec.ErrorMessage}\n" +
                        $"[SteelStructureSuite] 原子回滚状态：{(exec.RolledBack ? "已完整回滚" : "回滚存在异常")}。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.Apply, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.Apply} 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod(DslCommandNames.DryRun, CommandFlags.Modal)]
        public void DryRunDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string filePath = PickOpenDslFile("选择要预检（Dry-Run）的 SteelStructureDSL JSON 文件");
                if (string.IsNullOrWhiteSpace(filePath)) return;

                string json = File.ReadAllText(filePath, Encoding.UTF8);
                DslValidationReport report = DslEngineeringGate.DryRun(json, out ModelingExecutionPlan plan);
                PrintValidationSummary(ed, filePath, report, plan);
                ed.WriteMessage("\n[SteelStructureSuite] Dry-Run 预检完成（未修改当前图形）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.DryRun, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.DryRun} 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod(DslCommandNames.ExportCapability, CommandFlags.Modal)]
        public void ExportDslCapabilityCatalog()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                string outputDir = PickExportDirectory();
                if (string.IsNullOrWhiteSpace(outputDir)) return;

                DslCatalogExportSummary summary = DslCapabilityCatalogExporter.ExportAllToDirectory(outputDir);
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] DSL 能力清单导出完成：{outputDir}\n" +
                    $"  - capability-index.json（构件 {summary.StructureCount} 类 / 节点 {summary.ConnectionCount} 类）\n" +
                    $"  - catalog-sections.compact.json（型钢截面 {summary.SectionCount} 条）\n" +
                    $"  - catalog-bolts.compact.json（标准螺栓 {summary.BoltCount} 条）\n" +
                    $"  - dsl-v1.0.schema.json（JSON Schema Draft 2020-12）\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslCommands." + DslCommandNames.ExportCapability, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {DslCommandNames.ExportCapability} 执行异常：{ex.Message}\n");
            }
        }

        private static string PickOpenDslFile(string title)
        {
            var dlg = new OpenFileDialog
            {
                Title = title,
                Filter = "SteelStructureDSL JSON (*.json)|*.json|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        private static string PickExportDirectory()
        {
            var dlg = new SaveFileDialog
            {
                Title = "选择能力清单导出目录（保存至所选文件夹）",
                Filter = "DSL 能力索引 (capability-index.json)|*.json",
                FileName = "capability-index.json",
                OverwritePrompt = false
            };
            return dlg.ShowDialog() == true ? Path.GetDirectoryName(dlg.FileName) : null;
        }

        private static void PrintValidationSummary(
            Editor ed,
            string filePath,
            DslValidationReport report,
            ModelingExecutionPlan plan)
        {
            ed.WriteMessage(
                $"\n[SteelStructureSuite] DSL 文件：{filePath}\n" +
                $"  策略模式：{report.PolicyMode} | 可执行：{(report.CanExecute ? "是" : "否")} | " +
                $"Pass={report.PassCount}, Warning={report.WarningCount}, Fail={report.FailCount} | " +
                $"IR 指令数={(plan?.Operations.Count ?? 0)}\n");

            for (int i = 0; i < report.Diagnostics.Count; i++)
            {
                var d = report.Diagnostics[i];
                ed.WriteMessage($"  [{d.Severity}] {d.Code} ({d.Path}): {d.Message}\n");
            }

            foreach (var nr in report.NodeResults)
            {
                var nonPass = nr.Findings.Where(f => f.Severity != CheckSeverity.Pass).ToList();
                if (nonPass.Count == 0) continue;
                ed.WriteMessage($"  节点 {nr.NodeId}（{nr.TypeName}）状态={nr.Status}：\n");
                for (int i = 0; i < nonPass.Count; i++)
                {
                    var f = nonPass[i];
                    ed.WriteMessage($"    - [{f.Severity}] {f.FindingId} {f.Title}：{f.ActualValue}（要求：{f.RequiredValue}）\n");
                }
            }
        }
    }
}
