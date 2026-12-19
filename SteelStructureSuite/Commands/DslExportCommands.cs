using System;
using System.IO;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Dsl;
using SteelStructureSuite.Services.Dsl.Cad;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.DslExportCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// AI 建模 DSL Phase 3 反向导出命令入口：
    /// - SS_DSL_EXPORT_SELECTION：在 CAD 中框选既有轴网、参数化构件与深化节点，
    ///   仅读取既有 XData（零图元修改），导出为标准 SteelStructureDSL v1.0 JSON 文件，
    ///   并自动运行无头 Round-Trip 参数一致性自检。
    /// </summary>
    public class DslExportCommands
    {
        public const string ExportSelectionCommandName = "SS_DSL_EXPORT_SELECTION";

        [CommandMethod(ExportSelectionCommandName, CommandFlags.Modal)]
        public void ExportSelectionToDsl()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请选择要反向导出为 SteelStructureDSL JSON 的轴网/构件/深化节点图元: "
                };

                PromptSelectionResult selRes = ed.GetSelection(pso);
                if (selRes.Status != PromptStatus.OK || selRes.Value == null || selRes.Value.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择任何图元，已取消导出。\n");
                    return;
                }

                string savePath = PickSaveDslFile();
                if (string.IsNullOrWhiteSpace(savePath)) return;

                ObjectId[] ids = selRes.Value.GetObjectIds();
                DslSelectionExportResult exportRes = DslSelectionExporter.ExportEntities(
                    doc.Database,
                    ids,
                    Path.GetFileNameWithoutExtension(savePath));

                File.WriteAllText(savePath, exportRes.Json, new UTF8Encoding(false));

                DslRoundTripReport rt = DslRoundTripVerifier.Verify(exportRes.Document);
                ed.WriteMessage(
                    $"\n[SteelStructureSuite] DSL 反向导出完成：{savePath}\n" +
                    $"  - 轴网 {exportRes.ExportedAxisGridCount} 套、参数化构件 {exportRes.ExportedStructureCount} 个、" +
                    $"深化节点 {exportRes.ExportedConnectionCount} 个（忽略非受管图元 {exportRes.SkippedEntityCount} 个）\n" +
                    $"  - Round-Trip 一致性校验：{(rt.IsLossless ? "通过（零参数丢失）" : $"发现 {rt.DifferenceCount} 处差异")}\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("DslExportCommands." + ExportSelectionCommandName, ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 {ExportSelectionCommandName} 执行异常：{ex.Message}\n");
            }
        }

        private static string PickSaveDslFile()
        {
            var dlg = new SaveFileDialog
            {
                Title = "保存反向导出的 SteelStructureDSL JSON 文件",
                Filter = "SteelStructureDSL JSON (*.json)|*.json|所有文件 (*.*)|*.*",
                FileName = "exported_model.dsl.json",
                OverwritePrompt = true
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }
    }
}
