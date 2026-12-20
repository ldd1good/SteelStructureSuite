using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

using System.Windows;
using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Core;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Ribbon;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Modeling;

using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Templates;
using SteelStructureSuite.Services.Takeoff;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;
using Polyline = Autodesk.AutoCAD.DatabaseServices.Polyline;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.ModelingCommands))]

namespace SteelStructureSuite.Commands
{
    public class ModelingCommands
    {
        private static int _tagSeq = 101;

        private sealed class ConvertedLinearSegment
        {
            public SteelStructureParams Params { get; set; }
            public Point3d Start { get; set; }
            public Point3d End { get; set; }
            public int SourceId { get; set; }
            public bool FromPolyline { get; set; }
            public bool SourceClosed { get; set; }
        }

        private sealed class ConvertedLinearChain
        {
            public List<SteelStructureParams> Segments { get; } = new List<SteelStructureParams>();
            public bool IsClosed { get; set; }
        }

        private static void RunCommandSafely(string commandName, Action action)
        {
            try
            {
                action?.Invoke();
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException($"ModelingCommands.{commandName}", ex);
                try
                {
                    Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                        $"\n[SteelStructureSuite] 命令 {commandName} 执行异常：{ex.Message}\n");
                }
                catch { }
            }
        }

        [CommandMethod("SS_RIBBON", CommandFlags.Modal)]
        public void ShowSteelRibbon()
        {
            try
            {
                SteelRibbonBuilder.BuildOrShowRibbon(activateTab: true);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    "\n[SteelStructureSuite] 顶部 [参数化钢结构] 选项卡已激活。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_RIBBON", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_RIBBON 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_OVERRULE_ON", CommandFlags.Modal)]
        public void TurnOverruleOn()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                PluginApplication.EnableOverrules();
                doc.Editor.Regen();
                doc.Editor.WriteMessage("\n[SteelStructureSuite] 参数化三维夹点复写已【开启】(SS_OVERRULE_ON)。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_OVERRULE_ON", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_OVERRULE_ON 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_OVERRULE_OFF", CommandFlags.Modal)]
        public void TurnOverruleOff()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                PluginApplication.DisableOverrules();
                doc.Editor.Regen();
                doc.Editor.WriteMessage("\n[SteelStructureSuite] 参数化三维夹点复写已【关闭】(SS_OVERRULE_OFF)。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_OVERRULE_OFF", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_OVERRULE_OFF 执行异常：{ex.Message}\n");
            }
        }


        [CommandMethod("SS_RESETSETTINGS", CommandFlags.Modal)]
        public void ResetUserSettings()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                MessageBoxResult answer = MessageBox.Show(
                    "将清除界面记忆，包括窗口位置、各构件上次使用的截面、出图选项和图纸工具选项。\n各构件恢复自己的初始预设。截面库不会改动。\n\n是否继续？",
                    "重置设置",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (answer != MessageBoxResult.Yes) return;
                UserSettings.Reset();
                doc?.Editor.WriteMessage("\n[SteelStructureSuite] 界面设置已初始化。下次打开对话框时使用各构件的初始预设。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_RESETSETTINGS", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_RESETSETTINGS 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_SECTIONS", CommandFlags.Modal)]
        public void OpenSectionCatalogWindow()
        {
            try
            {
                var win = new SectionCatalogWindow();
                UserSettings.ShowModalWindowOnAutoCad(win);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SECTIONS", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SECTIONS 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_MANAGER", CommandFlags.Modal)]
        public void OpenStructureManagerWindow()
        {
            try
            {
                var win = new StructureManagerWindow();
                UserSettings.ShowModalWindowOnAutoCad(win);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_MANAGER", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_MANAGER 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_RENUMBER", CommandFlags.Modal)]
        public void OpenStructureRenumberWindow()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                var records = new List<StructureRecordItem>();
                Database db = doc.Database;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams p))
                        {
                            records.Add(new StructureRecordItem
                            {
                                EntityId = id,
                                Params = p
                            });
                        }
                    }
                    tr.Commit();
                }

                records = records
                    .OrderBy(r => r.Params.CategoryOrder)
                    .ThenBy(r => r.Params.StructureType)
                    .ThenBy(r => r.Tag)
                    .ToList();

                var win = new StructureRenumberWindow(records);
                if (UserSettings.ShowModalWindowOnAutoCad(win) == true)
                {
                    doc.Editor.WriteMessage($"\n[SteelStructureSuite] 位号顺号完成，共更新 {win.UpdatedCount} 座构件位号。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_RENUMBER", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_RENUMBER 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_HELP", CommandFlags.Modal)]
        public void OpenHelpManualWindow()
        {
            try
            {
                string manualPath = ResolveUserManualHtmlPath();
                if (!string.IsNullOrWhiteSpace(manualPath) && File.Exists(manualPath))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(manualPath)
                    {
                        UseShellExecute = true
                    });
                    Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                        $"\n[SteelStructureSuite] 已在浏览器打开用户手册：{manualPath}\n");
                    return;
                }

                // 找不到离线手册时退回内置命令速查窗口，避免帮助入口失效。
                var win = new HelpManualWindow();
                UserSettings.ShowModalWindowOnAutoCad(win);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_HELP", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_HELP 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>
        /// 查找随包发布的 2.1 版离线用户手册（单文件 HTML）。
        /// Bundle 布局：Contents\Help\UserManual.html；开发目录：docs\UserManual.html。
        /// </summary>
        private static string ResolveUserManualHtmlPath()
        {
            string asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            var candidates = new List<string>
            {
                Path.Combine(asmDir, "Help", "UserManual.html"),
                Path.GetFullPath(Path.Combine(asmDir, "..", "Help", "UserManual.html")),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "Help", "UserManual.html")),
                Path.Combine(asmDir, "docs", "UserManual.html")
            };

            string probe = asmDir;
            for (int i = 0; i < 6 && !string.IsNullOrWhiteSpace(probe); i++)
            {
                candidates.Add(Path.Combine(probe, "docs", "UserManual.html"));
                DirectoryInfo parent = Directory.GetParent(probe);
                probe = parent?.FullName;
            }

            foreach (string candidate in candidates)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                        return Path.GetFullPath(candidate);
                }
                catch { }
            }
            return null;
        }

        [CommandMethod("SS_ABOUT", CommandFlags.Modal)]
        public void OpenAboutWindow()
        {
            try
            {
                var win = new AboutWindow();
                UserSettings.ShowModalWindowOnAutoCad(win);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_ABOUT", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_ABOUT 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_PANEL", CommandFlags.Modal)]
        public void OpenParametricWorkbench()
        {
            try
            {
                CreateStructureInteractive(ParametricStructureType.PortalFrame, lockType: false);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_PANEL", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_PANEL 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_PORTAL", CommandFlags.Modal)]
        public void CreatePortalFrame() => RunCommandSafely("SS_PORTAL", () => CreateStructureInteractive(ParametricStructureType.PortalFrame));

        [CommandMethod("SS_MULTIPORTAL", CommandFlags.Modal)]
        public void CreateMultiSpanPortalFrame() => RunCommandSafely("SS_MULTIPORTAL", () => CreateStructureInteractive(ParametricStructureType.MultiSpanPortalFrame));

        [CommandMethod("SS_BRACED", CommandFlags.Modal)]
        public void CreateBracedFrame() => RunCommandSafely("SS_BRACED", () => CreateStructureInteractive(ParametricStructureType.BracedFrame));

        [CommandMethod("SS_DOUBLE", CommandFlags.Modal)]
        public void CreateDoubleTierRack() => RunCommandSafely("SS_DOUBLE", () => CreateStructureInteractive(ParametricStructureType.DoubleTierFrame));

        [CommandMethod("SS_SPACEFRAME", CommandFlags.Modal)]
        public void CreateMultiBaySpaceFrame() => RunCommandSafely("SS_SPACEFRAME", () => CreateStructureInteractive(ParametricStructureType.MultiBaySpaceFrame));

        [CommandMethod("SS_BRACKET", CommandFlags.Modal)]
        public void CreateCantileverBracket() => RunCommandSafely("SS_BRACKET", () => CreateStructureInteractive(ParametricStructureType.CantileverBracket));

        [CommandMethod("SS_PLATFORM", CommandFlags.Modal)]
        public void CreateSpacePlatform() => RunCommandSafely("SS_PLATFORM", () => CreateStructureInteractive(ParametricStructureType.SpacePlatform));

        [CommandMethod("SS_WALKWAY", CommandFlags.Modal)]
        public void CreateCantileverWalkway() => RunCommandSafely("SS_WALKWAY", () => CreateStructureInteractive(ParametricStructureType.CantileverWalkway));

        [CommandMethod("SS_TRUSS", CommandFlags.Modal)]
        public void CreateRoofTruss() => RunCommandSafely("SS_TRUSS", () => CreateStructureInteractive(ParametricStructureType.RoofTruss));

        [CommandMethod("SS_PIPEBRIDGE", CommandFlags.Modal)]
        public void CreatePipeBridgeTruss() => RunCommandSafely("SS_PIPEBRIDGE", () => CreateStructureInteractive(ParametricStructureType.PipeBridgeTruss));

        [CommandMethod("SS_STAIR", CommandFlags.Modal)]
        public void CreateSpiralStair() => RunCommandSafely("SS_STAIR", () => CreateStructureInteractive(ParametricStructureType.SpiralStair));

        [CommandMethod("SS_STAIR_STRAIGHT", CommandFlags.Modal)]
        public void CreateStraightStair() => RunCommandSafely("SS_STAIR_STRAIGHT", () => CreateStructureInteractive(ParametricStructureType.StraightStair));

        [CommandMethod("SS_LADDER", CommandFlags.Modal)]
        public void CreateSafetyCagedLadder() => RunCommandSafely("SS_LADDER", () => CreateStructureInteractive(ParametricStructureType.SafetyCagedLadder));

        [CommandMethod("SS_HANDRAIL", CommandFlags.Modal)]
        public void CreateHandrailGuardrail() => RunCommandSafely("SS_HANDRAIL", () => CreateStructureInteractive(ParametricStructureType.HandrailGuardrail));

        [CommandMethod("SS_MEMBER", CommandFlags.Modal)]
        public void CreateLinearSteelMember()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                SteelStructureParams init = CreateDefaultParamsForType(ParametricStructureType.LinearSteelMember);
                var win = new StructureEditWindow(init, isEditMode: false, lockStructureType: true);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                SteelStructureParams templateData = win.Data;
                if (win.UseCurvePick || templateData.RequiresPickedCurve)
                {
                    if (!PromptAndBindCurve(ed, templateData)) return;
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, templateData);
                        ReportBuildWarnings(ed);
                    }
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 [{templateData.Tag}] ({templateData.BuildSpecSummary()})。\n");
                    return;
                }

                bool useLinearDraw = win.UseTwoPointLinearDraw && templateData.SupportsTwoPointDraw;
                int count = 0;
                while (true)
                {
                    SteelStructureParams placed;
                    if (useLinearDraw)
                    {
                        PromptPointResult pprStart = ed.GetPoint(templateData.TwoPointStartPrompt);
                        if (pprStart.Status != PromptStatus.OK) break;

                        var linearJig = new SteelTwoPointLinearJig(templateData, pprStart.Value);
                        PromptResult jigRes = DragWithKeywords(ed, linearJig);
                        if (jigRes.Status != PromptStatus.OK) break;

                        placed = linearJig.UpdatedParams.Clone();
                    }
                    else
                    {
                        var singleJig = new SteelSinglePointPlacementJig(templateData);
                        PromptResult jigRes = DragWithKeywords(ed, singleJig);
                        if (jigRes.Status != PromptStatus.OK) break;

                        placed = singleJig.UpdatedParams.Clone();
                        placed.Origin = singleJig.PickedPoint;
                    }

                    placed.Tag = count == 0 ? templateData.Tag : GetNextAutoTag(ParametricStructureType.LinearSteelMember);
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                        ReportBuildWarnings(ed);
                    }
                    count++;
                    _tagSeq++;
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 [{placed.Tag}] ({placed.BuildSpecSummary()})。继续绘制下一根，按 ESC 退出。\n");
                    templateData = placed;
                }

                if (count > 0)
                    ed.WriteMessage($"\n[SteelStructureSuite] 共放置 {count} 根直线型钢。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_MEMBER", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_MEMBER 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_PLATE_WEIR", CommandFlags.Modal)]
        public void CreateTriangularWeirPlate() => CreateSteelPlateWithPreset(SteelPlateShapeMode.TriangularWeir);

        [CommandMethod("SS_PLATE_TROUGH", CommandFlags.Modal)]
        public void CreateRectangularTroughPlate() => CreateSteelPlateWithPreset(SteelPlateShapeMode.RectangularTrough);

        [CommandMethod("SS_PLATE_HOPPER", CommandFlags.Modal)]
        public void CreateConicalSludgeHopperPlate() => CreateSteelPlateWithPreset(SteelPlateShapeMode.ConicalSludgeHopper);

        [CommandMethod("SS_PLATE_WAVE", CommandFlags.Modal)]
        public void CreateWaveCorrugatedPlate() => CreateSteelPlateWithPreset(SteelPlateShapeMode.PathExtruded);

        [CommandMethod("SS_PLATE", CommandFlags.Modal)]
        public void CreateSteelPlate() => CreateSteelPlateWithPreset(null);

        private void CreateSteelPlateWithPreset(SteelPlateShapeMode? presetMode)
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                SteelStructureParams init = CreateDefaultParamsForType(ParametricStructureType.SteelPlate);
                if (presetMode.HasValue)
                {
                    init.PlateShapeMode = presetMode.Value;
                    if (presetMode.Value == SteelPlateShapeMode.TriangularWeir)
                    {
                        init.Span = 1200.0;
                        init.Height = 400.0;
                    }
                    else if (presetMode.Value == SteelPlateShapeMode.RectangularTrough)
                    {
                        init.Span = 2000.0;
                        init.Length = 600.0;
                        init.Height = 450.0;
                    }
                    else if (presetMode.Value == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        init.Span = 1600.0;
                        init.Length = 1600.0;
                        init.Height = 1200.0;
                        init.PlateBottomWidth = 400.0;
                        init.PlateBottomLength = 400.0;
                    }
                    else if (presetMode.Value == SteelPlateShapeMode.PathExtruded)
                    {
                        init.Span = 2000.0;
                        init.Height = 800.0;
                        init.PlateWaveHeight = 40.0;
                        init.PlateWaveLength = 160.0;
                        init.SetPlateContourPoints(new[]
                        {
                            new Point2d(0.0, 0.0),
                            new Point2d(2000.0, 0.0)
                        });
                    }
                }
                var win = new StructureEditWindow(init, isEditMode: false, lockStructureType: true);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                SteelStructureParams templateData = win.Data;
                if (win.UsePolylinePick)
                {
                    var peo = new PromptEntityOptions("\n请选择用于生成三维钢板的闭合多段线 (Polyline): ");
                    peo.SetRejectMessage("\n请选择闭合多段线 (Polyline)。");
                    peo.AddAllowedClass(typeof(Autodesk.AutoCAD.DatabaseServices.Polyline), exactMatch: false);
                    PromptEntityResult per = ed.GetEntity(peo);
                    if (per.Status != PromptStatus.OK) return;

                    var ptsWorld = new List<Point3d>();
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        if (tr.GetObject(per.ObjectId, OpenMode.ForRead) is Autodesk.AutoCAD.DatabaseServices.Polyline pl &&
                            pl.NumberOfVertices >= 3)
                        {
                            for (int i = 0; i < pl.NumberOfVertices; i++)
                            {
                                ptsWorld.Add(pl.GetPoint3dAt(i));
                            }
                        }
                        tr.Commit();
                    }

                    if (ptsWorld.Count < 3)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 所选多段线顶点数不足 3 个，已取消。\n");
                        return;
                    }

                    SteelStructureParams placed = BuildPolygonPlateParamsFromWorldPoints(templateData, ptsWorld);
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                        ReportBuildWarnings(ed);
                    }
                    _tagSeq++;
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 [{placed.Tag}] ({placed.BuildSpecSummary()})。\n");
                    return;
                }

                if (win.UsePolygonDraw)
                {
                    PromptPointResult pprFirst = ed.GetPoint("\n请指定异形钢板第 1 个轮廓点: ");
                    if (pprFirst.Status != PromptStatus.OK) return;

                    bool isVertical = templateData.PlateOrientation == SteelPlateOrientation.Vertical;
                    var polyJig = new SteelPlatePolygonJig(pprFirst.Value, isVertical);
                    while (true)
                    {
                        PromptResult jr = DragWithKeywords(ed, polyJig);
                        if (jr.Status == PromptStatus.OK)
                        {
                            polyJig.CommitCurrentPoint();
                            continue;
                        }
                        break;
                    }

                    if (polyJig.Points.Count < 3)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 轮廓点少于 3 个，已取消生成。\n");
                        return;
                    }

                    SteelStructureParams placed = BuildPolygonPlateParamsFromWorldPoints(templateData, polyJig.Points);
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                        ReportBuildWarnings(ed);
                    }
                    _tagSeq++;
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 [{placed.Tag}] ({placed.BuildSpecSummary()})。\n");
                    return;
                }

                bool useLinearDraw = win.UseTwoPointLinearDraw && templateData.SupportsTwoPointDraw;
                int count = 0;
                while (true)
                {
                    SteelStructureParams placed;
                    if (useLinearDraw)
                    {
                        PromptPointResult pprStart = ed.GetPoint(templateData.TwoPointStartPrompt);
                        if (pprStart.Status != PromptStatus.OK) break;

                        var linearJig = new SteelTwoPointLinearJig(templateData, pprStart.Value);
                        PromptResult jigRes = DragWithKeywords(ed, linearJig);
                        if (jigRes.Status != PromptStatus.OK) break;

                        placed = linearJig.UpdatedParams.Clone();
                    }
                    else
                    {
                        var singleJig = new SteelSinglePointPlacementJig(templateData);
                        PromptResult jigRes = DragWithKeywords(ed, singleJig);
                        if (jigRes.Status != PromptStatus.OK) break;

                        placed = singleJig.UpdatedParams.Clone();
                        placed.Origin = singleJig.PickedPoint;
                    }

                    placed.Tag = count == 0 ? templateData.Tag : GetNextAutoTag(ParametricStructureType.SteelPlate);
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                        ReportBuildWarnings(ed);
                    }
                    count++;
                    _tagSeq++;
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 [{placed.Tag}] ({placed.BuildSpecSummary()})。继续绘制下一块，按 ESC 退出。\n");
                    templateData = placed;
                }

                if (count > 0)
                    ed.WriteMessage($"\n[SteelStructureSuite] 共放置 {count} 块参数化钢板。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_PLATE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_PLATE 执行异常：{ex.Message}\n");
            }
        }

        private static SteelStructureParams BuildPolygonPlateParamsFromWorldPoints(
            SteelStructureParams templateData,
            IReadOnlyList<Point3d> ptsWorld)
        {
            SteelStructureParams placed = templateData.Clone();
            placed.PlateShapeMode = SteelPlateShapeMode.Polygon;

            if (placed.PlateOrientation == SteelPlateOrientation.Vertical)
            {
                // 取水平投影跨度最大的方向作为竖向板局部 X 轴，世界 +Z 为局部 Y 轴
                Point3d first = ptsWorld[0];
                Point3d farthest = first;
                double maxHoriz = 0.0;
                foreach (Point3d pt in ptsWorld)
                {
                    double hd = Math.Sqrt(Math.Pow(pt.X - first.X, 2) + Math.Pow(pt.Y - first.Y, 2));
                    if (hd > maxHoriz)
                    {
                        maxHoriz = hd;
                        farthest = pt;
                    }
                }
                double angle = maxHoriz > 1e-3 ? Math.Atan2(farthest.Y - first.Y, farthest.X - first.X) : 0.0;
                Vector3d dirX = new Vector3d(Math.Cos(angle), Math.Sin(angle), 0.0);
                double minZ = double.MaxValue, maxZ = double.MinValue;
                double minU = double.MaxValue, maxU = double.MinValue;
                foreach (Point3d pt in ptsWorld)
                {
                    double u = (pt.X - first.X) * dirX.X + (pt.Y - first.Y) * dirX.Y;
                    if (u < minU) minU = u;
                    if (u > maxU) maxU = u;
                    if (pt.Z < minZ) minZ = pt.Z;
                    if (pt.Z > maxZ) maxZ = pt.Z;
                }
                Point3d origin = new Point3d(first.X + dirX.X * minU, first.Y + dirX.Y * minU, minZ);
                placed.Origin = origin;
                placed.RotationRad = angle;
                placed.Span = Math.Max(10.0, Math.Round(maxU - minU, 1));
                placed.Height = Math.Max(10.0, Math.Round(maxZ - minZ, 1));

                var localPts = new List<Point2d>(ptsWorld.Count);
                foreach (Point3d pt in ptsWorld)
                {
                    double u = (pt.X - origin.X) * dirX.X + (pt.Y - origin.Y) * dirX.Y;
                    double v = pt.Z - origin.Z;
                    localPts.Add(new Point2d(u, v));
                }
                placed.SetPlateContourPoints(localPts);
            }
            else
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double sumZ = 0.0;
                foreach (Point3d pt in ptsWorld)
                {
                    if (pt.X < minX) minX = pt.X;
                    if (pt.X > maxX) maxX = pt.X;
                    if (pt.Y < minY) minY = pt.Y;
                    if (pt.Y > maxY) maxY = pt.Y;
                    sumZ += pt.Z;
                }
                Point3d center = new Point3d((minX + maxX) * 0.5, (minY + maxY) * 0.5, sumZ / ptsWorld.Count);
                placed.Origin = center;
                placed.RotationRad = 0.0;
                placed.Span = Math.Max(10.0, Math.Round(maxX - minX, 1));
                placed.Length = Math.Max(10.0, Math.Round(maxY - minY, 1));

                var localPts = new List<Point2d>(ptsWorld.Count);
                foreach (Point3d pt in ptsWorld)
                {
                    localPts.Add(new Point2d(pt.X - center.X, pt.Y - center.Y));
                }
                placed.SetPlateContourPoints(localPts);
            }

            return placed;
        }

        [CommandMethod("SS_COLUMN", CommandFlags.Modal)]
        public void CreateSteelColumn()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                SteelStructureParams init = CreateDefaultParamsForType(ParametricStructureType.SteelColumn);
                var win = new StructureEditWindow(init, isEditMode: false, lockStructureType: true);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                SteelStructureParams data = win.Data;
                int count = 0;
                while (true)
                {
                    var jig = new SteelSinglePointPlacementJig(data);
                    PromptResult jr = DragWithKeywords(ed, jig);
                    if (jr.Status != PromptStatus.OK) break;

                    SteelStructureParams placed = jig.UpdatedParams.Clone();
                    placed.Tag = count == 0 ? data.Tag : GetNextAutoTag(ParametricStructureType.SteelColumn);
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                        ReportBuildWarnings(ed);
                    }
                    count++;
                    _tagSeq++;
                    ed.WriteMessage($"\n[SteelStructureSuite] 已放置 [{placed.Tag}]。继续放置下一根立柱，按 ESC 退出。\n");
                    data = placed;
                }

                if (count > 0)
                    ed.WriteMessage($"\n[SteelStructureSuite] 已放置 {count} 根型钢立柱。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_COLUMN", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_COLUMN 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_ADDBASE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void AddOrEditColumnBase()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                var ids = new List<ObjectId>();
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null)
                    ids.AddRange(implied.Value.GetObjectIds());

                if (ids.Count == 0)
                {
                    PromptSelectionOptions pso = new PromptSelectionOptions
                    {
                        MessageForAdding = "\n请选择要添加/修改柱脚基础的型钢立柱或直线型钢: "
                    };
                    PromptSelectionResult psr = ed.GetSelection(pso);
                    if (psr.Status != PromptStatus.OK || psr.Value == null) return;
                    ids.AddRange(psr.Value.GetObjectIds());
                }

                var targets = new List<ObjectId>();
                SteelStructureParams seed = null;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in ids)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                        if (!SteelDataStorage.TryReadParams(ent, out SteelStructureParams prm) || prm == null) continue;
                        if (prm.StructureType != ParametricStructureType.SteelColumn &&
                            prm.StructureType != ParametricStructureType.LinearSteelMember)
                            continue;
                        targets.Add(id);
                        if (seed == null) seed = prm.Clone();
                    }
                    tr.Commit();
                }

                if (seed == null)
                {
                    ed.WriteMessage("\n所选对象中没有可添加柱脚基础的型钢立柱/直线型钢。\n");
                    return;
                }

                SectionProfile profile = SectionCatalogService.GetByName(seed.ColumnSection);
                var win = new ColumnBaseEditWindow(seed, profile);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (ObjectId id in targets)
                    {
                        SteelStructureParams current = null;
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            if (tr.GetObject(id, OpenMode.ForRead) is Entity ent)
                                SteelDataStorage.TryReadParams(ent, out current);
                            tr.Commit();
                        }
                        if (current == null) continue;

                        current.BaseType = win.Data.BaseType;
                        current.BasePlateThickness = win.Data.BasePlateThickness;
                        current.BasePlateMargin = win.Data.BasePlateMargin;
                        current.BaseStiffenerHeight = win.Data.BaseStiffenerHeight;
                        current.AnchorBoltDia = win.Data.AnchorBoltDia;
                        current.AnchorBoltCount = win.Data.AnchorBoltCount;
                        current.PedestalWidth = win.Data.PedestalWidth;
                        current.PedestalLength = win.Data.PedestalLength;
                        current.PedestalDepth = win.Data.PedestalDepth;
                        SteelStructureBuilder.UpdateStructureInDatabase(db, id, current);
                    }
                }

                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite] 已更新 {targets.Count} 个构件的柱脚基础。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_ADDBASE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_ADDBASE 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_BRACE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void CreateElevationBrace()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                var dlg = new Views.BracePlacementWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(dlg) != true)
                    return;

                // 方式 B：三维两点动态直绘立面斜撑
                if (!dlg.UseColumnSelection)
                {
                    SteelStructureParams tmpl = CreateDefaultParamsForType(ParametricStructureType.LinearSteelMember);
                    tmpl.ColumnSection = dlg.SectionName;
                    tmpl.Material = dlg.MaterialName;
                    tmpl.LockBaseElevation = false;

                    int drawn = 0;
                    while (true)
                    {
                        PromptPointResult pprStart = ed.GetPoint("\n请拾取立面斜撑起点（支持 3D 对象捕捉）: ");
                        if (pprStart.Status != PromptStatus.OK) break;

                        var jig = new SteelTwoPointLinearJig(tmpl, pprStart.Value);
                        PromptResult jr = DragWithKeywords(ed, jig);
                        if (jr.Status != PromptStatus.OK) break;

                        SteelStructureParams placed = jig.UpdatedParams.Clone();
                        placed.Tag = GetNextAutoTag(ParametricStructureType.LinearSteelMember);
                        using (DocumentLock dl = doc.LockDocument())
                        {
                            SteelStructureBuilder.AppendToCurrentDatabase(db, placed);
                            ReportBuildWarnings(ed);
                        }
                        drawn++;
                    }

                    if (drawn > 0)
                        ed.WriteMessage($"\n[SteelStructureSuite] 已绘制 {drawn} 根立面斜撑（{dlg.SectionName}）。\n");
                    return;
                }

                // 方式 A：选柱自动布置标准立面斜撑
                List<ObjectId> pickedIds = CollectParametricObjectIds(ed, db, "\n请选择 2 根立柱以布置柱间立面斜撑: ");
                var columns = new List<(ObjectId Id, SteelStructureParams Params)>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in pickedIds)
                    {
                        if (tr.GetObject(id, OpenMode.ForRead) is Solid3d solid &&
                            SteelDataStorage.TryReadParams(solid, out SteelStructureParams p) &&
                            p != null && p.StructureType == ParametricStructureType.SteelColumn)
                        {
                            columns.Add((id, p));
                        }
                    }
                    tr.Commit();
                }

                if (columns.Count < 2)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 请至少选择 2 根参数化立柱（SS_COLUMN）。\n");
                    return;
                }

                var colA = columns[0];
                var colB = columns[1];
                Point3d pA = colA.Params.Origin;
                Point3d pB = colB.Params.Origin;
                double colHoriz = new Vector2d(pB.X - pA.X, pB.Y - pA.Y).Length;
                if (colHoriz < 200.0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 两根立柱平面距离过近，无法布置柱间斜撑。\n");
                    return;
                }

                double zBot = Math.Max(pA.Z, pB.Z) + dlg.BottomOffsetMm;
                double zTop = Math.Min(pA.Z + Math.Max(colA.Params.Height, 200.0),
                                       pB.Z + Math.Max(colB.Params.Height, 200.0)) - dlg.TopOffsetMm;
                if (zTop - zBot < 200.0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 柱间有效净高不足（请检查立柱高度与上下端偏移）。\n");
                    return;
                }

                Point3d aBot = new Point3d(pA.X, pA.Y, zBot);
                Point3d aTop = new Point3d(pA.X, pA.Y, zTop);
                Point3d bBot = new Point3d(pB.X, pB.Y, zBot);
                Point3d bTop = new Point3d(pB.X, pB.Y, zTop);
                Point3d midTop = new Point3d((pA.X + pB.X) * 0.5, (pA.Y + pB.Y) * 0.5, zTop);
                Point3d midBot = new Point3d((pA.X + pB.X) * 0.5, (pA.Y + pB.Y) * 0.5, zBot);

                var segments = new List<(Point3d S, Point3d E)>();
                switch (dlg.SelectedPattern)
                {
                    case Views.BracePattern.SingleForward:
                        segments.Add((aBot, bTop));
                        break;
                    case Views.BracePattern.SingleBackward:
                        segments.Add((aTop, bBot));
                        break;
                    case Views.BracePattern.ChevronUp:
                        segments.Add((aBot, midTop));
                        segments.Add((bBot, midTop));
                        break;
                    case Views.BracePattern.ChevronDown:
                        segments.Add((aTop, midBot));
                        segments.Add((bTop, midBot));
                        break;
                    case Views.BracePattern.CrossX:
                        segments.Add((aBot, bTop));
                        segments.Add((aTop, bBot));
                        break;
                    case Views.BracePattern.KneeBraces:
                    {
                        double leg = Math.Min(colHoriz * 0.35, (zTop - zBot) * 0.45);
                        Vector3d dirAB = new Vector3d(pB.X - pA.X, pB.Y - pA.Y, 0).GetNormal();
                        Point3d topStartA = new Point3d(pA.X, pA.Y, zTop - leg);
                        Point3d topEndA = new Point3d(pA.X, pA.Y, zTop) + dirAB * leg;
                        Point3d topStartB = new Point3d(pB.X, pB.Y, zTop - leg);
                        Point3d topEndB = new Point3d(pB.X, pB.Y, zTop) - dirAB * leg;
                        segments.Add((topStartA, topEndA));
                        segments.Add((topStartB, topEndB));
                        break;
                    }
                }

                // 解析/创建组合编组
                string grpId = colA.Params.HasAssemblyGroup ? colA.Params.AssemblyGroupId
                             : (colB.Params.HasAssemblyGroup ? colB.Params.AssemblyGroupId : null);
                string grpName = colA.Params.HasAssemblyGroup ? colA.Params.AssemblyGroupName
                               : (colB.Params.HasAssemblyGroup ? colB.Params.AssemblyGroupName : null);
                if (dlg.AutoGroupAssembly && string.IsNullOrWhiteSpace(grpId))
                {
                    grpName = AssemblyGroupService.SuggestNextGroupName(db);
                    grpId = Guid.NewGuid().ToString("N");
                }

                var secObj = Services.Catalog.SectionCatalogService.GetByName(dlg.SectionName);
                var colPartA = new SteelStructureBuilder.SolidMemberPart
                {
                    RoleName = "立柱",
                    Section = Services.Catalog.SectionCatalogService.GetByName(colA.Params.ColumnSection),
                    StartPt = colA.Params.Origin,
                    EndPt = colA.Params.Origin + new Vector3d(0, 0, Math.Max(colA.Params.Height, 200.0))
                };
                var colPartB = new SteelStructureBuilder.SolidMemberPart
                {
                    RoleName = "立柱",
                    Section = Services.Catalog.SectionCatalogService.GetByName(colB.Params.ColumnSection),
                    StartPt = colB.Params.Origin,
                    EndPt = colB.Params.Origin + new Vector3d(0, 0, Math.Max(colB.Params.Height, 200.0))
                };

                int createdCount = 0;
                var braceIds = new List<ObjectId>();
                string colAHandle = string.Empty;
                string colBHandle = string.Empty;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (!colA.Id.IsNull) colAHandle = tr.GetObject(colA.Id, OpenMode.ForRead).Handle.ToString();
                    if (!colB.Id.IsNull) colBHandle = tr.GetObject(colB.Id, OpenMode.ForRead).Handle.ToString();
                    tr.Commit();
                }

                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (var seg in segments)
                    {
                        double dx = seg.E.X - seg.S.X;
                        double dy = seg.E.Y - seg.S.Y;
                        double dz = seg.E.Z - seg.S.Z;
                        double horiz = Math.Sqrt(dx * dx + dy * dy);
                        if (horiz < 20.0) continue;

                        SteelStructureParams bp = CreateDefaultParamsForType(ParametricStructureType.LinearSteelMember);
                        bp.Tag = GetNextAutoTag(ParametricStructureType.LinearSteelMember);
                        bp.ColumnSection = dlg.SectionName;
                        bp.Material = dlg.MaterialName;
                        bp.Origin = seg.S;
                        bp.Span = Math.Round(horiz, 1);
                        bp.RotationRad = Math.Atan2(dy, dx);
                        bp.EndPointOffsetZ = Math.Round(dz, 1);
                        bp.LockBaseElevation = false;
                        if (dlg.AutoGroupAssembly && !string.IsNullOrWhiteSpace(grpId))
                        {
                            bp.AssemblyGroupId = grpId;
                            bp.AssemblyGroupName = grpName;
                        }

                        ObjectId newId = SteelStructureBuilder.AppendToCurrentDatabase(db, bp);
                        if (!newId.IsNull)
                        {
                            if (dlg.AutoTrimToColumns)
                            {
                                using (Transaction tr = db.TransactionManager.StartTransaction())
                                {
                                    if (tr.GetObject(newId, OpenMode.ForWrite, false) is Solid3d braceSolid)
                                    {
                                        var proxy = new SteelStructureBuilder.SolidMemberPart
                                        {
                                            Solid = braceSolid.Clone() as Solid3d,
                                            RoleName = "斜撑",
                                            Section = secObj,
                                            StartPt = seg.S,
                                            EndPt = seg.E
                                        };
                                        if (proxy.Solid != null)
                                        {
                                            bool cutA = SteelJointService.TrimSecondaryToPrimary(proxy, colPartA, embedMm: 0.0);
                                            bool cutB = SteelJointService.TrimSecondaryToPrimary(proxy, colPartB, embedMm: 0.0);
                                            if (cutA || cutB)
                                            {
                                                SteelStructureBuilder.CopySolidKeepingLook(braceSolid, proxy.Solid);
                                                SteelDataStorage.WriteParams(tr, braceSolid, bp);
                                            }
                                            proxy.Solid?.Dispose();
                                        }
                                    }
                                    tr.Commit();
                                }
                            }
                            braceIds.Add(newId);
                        }
                        createdCount++;
                    }

                    // 将斜撑各杆件编入整体斜撑 Group 并关联两根立柱句柄，支持双击整体修改形式
                    if (braceIds.Count > 0)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            var braceRec = new StoredBraceRecord
                            {
                                Pattern = (int)dlg.SelectedPattern,
                                SectionName = dlg.SectionName,
                                MaterialName = dlg.MaterialName,
                                BottomOffsetMm = dlg.BottomOffsetMm,
                                TopOffsetMm = dlg.TopOffsetMm,
                                AutoTrimToColumns = dlg.AutoTrimToColumns,
                                ColumnAHandle = colAHandle,
                                ColumnBHandle = colBHandle,
                                CachedColAOrigin = colA.Params.Origin,
                                CachedColAHeight = Math.Max(colA.Params.Height, 200.0),
                                CachedColASection = colA.Params.ColumnSection,
                                CachedColBOrigin = colB.Params.Origin,
                                CachedColBHeight = Math.Max(colB.Params.Height, 200.0),
                                CachedColBSection = colB.Params.ColumnSection,
                                MemberEntityIds = braceIds
                            };
                            BraceDataStorage.SaveBraceGroupAndData(db, tr, braceIds, braceRec);
                            tr.Commit();
                        }
                    }

                    // 若新建了组合编组，同步把两根立柱也写入该组
                    if (dlg.AutoGroupAssembly && !string.IsNullOrWhiteSpace(grpId))
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            foreach (var c in new[] { colA, colB })
                            {
                                if (!c.Params.HasAssemblyGroup &&
                                    tr.GetObject(c.Id, OpenMode.ForWrite, false) is Solid3d cSolid)
                                {
                                    c.Params.AssemblyGroupId = grpId;
                                    c.Params.AssemblyGroupName = grpName;
                                    SteelDataStorage.WriteParams(tr, cSolid, c.Params);
                                }
                            }
                            tr.Commit();
                        }
                    }
                }

                ReportBuildWarnings(ed);
                ed.Regen();
                string grpMsg = dlg.AutoGroupAssembly && !string.IsNullOrEmpty(grpName) ? $"，已归入组合体 [{grpName}]" : "";
                ed.WriteMessage($"\n[SteelStructureSuite] 已生成 {createdCount} 根立面斜撑（{dlg.SectionName}）{grpMsg}。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BRACE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_BRACE 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_ARC", CommandFlags.Modal)]
        public void CreateArcSteelMember() => RunCommandSafely("SS_ARC", () => CreateStructureInteractive(ParametricStructureType.ArcSteelMember));

        [CommandMethod("SS_SPIRAL", CommandFlags.Modal)]
        public void CreateSpiralSteelMember() => RunCommandSafely("SS_SPIRAL", () => CreateStructureInteractive(ParametricStructureType.SpiralSteelMember));

        [CommandMethod("SS_SADDLE", CommandFlags.Modal)]
        public void CreateVesselSupport() => RunCommandSafely("SS_SADDLE", () => CreateStructureInteractive(ParametricStructureType.VesselSupport));

        // ==================== 化工、电力、冶金行业标准组件命令 ====================
        [CommandMethod("SS_TOWER_PLAT", CommandFlags.Modal)]
        public void CreateTowerCircularPlatform() => RunCommandSafely("SS_TOWER_PLAT", () => CreateStructureInteractive(ParametricStructureType.TowerCircularPlatform));

        [CommandMethod("SS_SKIRT", CommandFlags.Modal)]
        public void CreateVerticalVesselSkirt() => RunCommandSafely("SS_SKIRT", () => CreateStructureInteractive(ParametricStructureType.VerticalVesselSkirt));

        [CommandMethod("SS_PIPESHOE", CommandFlags.Modal)]
        public void CreatePipeShoeSupport() => RunCommandSafely("SS_PIPESHOE", () => CreateStructureInteractive(ParametricStructureType.PipeShoeSupport));

        [CommandMethod("SS_TANK_RAIL", CommandFlags.Modal)]
        public void CreateTankRoofHandrail() => RunCommandSafely("SS_TANK_RAIL", () => CreateStructureInteractive(ParametricStructureType.TankRoofHandrail));

        [CommandMethod("SS_GANTRY", CommandFlags.Modal)]
        public void CreateSubstationGantryFrame() => RunCommandSafely("SS_GANTRY", () => CreateStructureInteractive(ParametricStructureType.SubstationGantryFrame));

        [CommandMethod("SS_CABLE_RACK", CommandFlags.Modal)]
        public void CreateCableTrenchSupport() => RunCommandSafely("SS_CABLE_RACK", () => CreateStructureInteractive(ParametricStructureType.CableTrenchSupport));

        [CommandMethod("SS_CRANE_BEAM", CommandFlags.Modal)]
        public void CreateCraneRunwayGirder() => RunCommandSafely("SS_CRANE_BEAM", () => CreateStructureInteractive(ParametricStructureType.CraneRunwayGirder));

        [CommandMethod("SS_XBRACE", CommandFlags.Modal)]
        public void CreateCrossBracingFrame() => RunCommandSafely("SS_XBRACE", () => CreateStructureInteractive(ParametricStructureType.CrossBracingFrame));

        [CommandMethod("SS_LIGHTNING_MAST", CommandFlags.Modal)]
        public void CreateSubstationLightningMast() => RunCommandSafely("SS_LIGHTNING_MAST", () => CreateStructureInteractive(ParametricStructureType.SubstationLightningMast));

        [CommandMethod("SS_EQUIP_SUPPORT", CommandFlags.Modal)]
        public void CreateSubstationEquipmentSupport() => RunCommandSafely("SS_EQUIP_SUPPORT", () => CreateStructureInteractive(ParametricStructureType.SubstationEquipmentSupport));

        [CommandMethod("SS_BUSBAR_SUPPORT", CommandFlags.Modal)]
        public void CreateSubstationBusbarBridge() => RunCommandSafely("SS_BUSBAR_SUPPORT", () => CreateStructureInteractive(ParametricStructureType.SubstationBusbarBridge));

        [CommandMethod("SS_FIREWALL_FRAME", CommandFlags.Modal)]
        public void CreateSubstationTransformerFirewallFrame() => RunCommandSafely("SS_FIREWALL_FRAME", () => CreateStructureInteractive(ParametricStructureType.SubstationTransformerFirewallFrame));

        [CommandMethod("SS_GIS_PLATFORM", CommandFlags.Modal)]
        public void CreateSubstationGISPlatform() => RunCommandSafely("SS_GIS_PLATFORM", () => CreateStructureInteractive(ParametricStructureType.SubstationGISPlatform));

        [CommandMethod("SS_XFMR_GANTRY", CommandFlags.Modal)]
        public void CreateSubstationTransformerGantry() => RunCommandSafely("SS_XFMR_GANTRY", () => CreateStructureInteractive(ParametricStructureType.SubstationTransformerGantry));

        [CommandMethod("SS_CAPACITOR_RACK", CommandFlags.Modal)]
        public void CreateSubstationCapacitorRack() => RunCommandSafely("SS_CAPACITOR_RACK", () => CreateStructureInteractive(ParametricStructureType.SubstationCapacitorRack));

        [CommandMethod("SS_CABLE_BRIDGE", CommandFlags.Modal)]
        public void CreateSubstationCableBridge() => RunCommandSafely("SS_CABLE_BRIDGE", () => CreateStructureInteractive(ParametricStructureType.SubstationCableBridge));

        // ==================== 扩展行业构件与区域组合命令 (69..78) ====================
        [CommandMethod("SS_WIND_COLUMN", CommandFlags.Modal)]
        public void CreateGableEndWindColumnFrame() => RunCommandSafely("SS_WIND_COLUMN", () => CreateStructureInteractive(ParametricStructureType.GableEndWindColumnFrame));

        [CommandMethod("SS_MEZZANINE", CommandFlags.Modal)]
        public void CreateMezzanineCompositeFrame() => RunCommandSafely("SS_MEZZANINE", () => CreateStructureInteractive(ParametricStructureType.MezzanineCompositeFrame));

        [CommandMethod("SS_CROSSOVER_BRIDGE", CommandFlags.Modal)]
        public void CreateCrossoverStairBridge() => RunCommandSafely("SS_CROSSOVER_BRIDGE", () => CreateStructureInteractive(ParametricStructureType.CrossoverStairBridge));

        [CommandMethod("SS_CANTILEVER_PLAT", CommandFlags.Modal)]
        public void CreateCantileverInspectionPlatform() => RunCommandSafely("SS_CANTILEVER_PLAT", () => CreateStructureInteractive(ParametricStructureType.CantileverInspectionPlatform));

        [CommandMethod("SS_EXCHANGER_RACK", CommandFlags.Modal)]
        public void CreateHeatExchangerRackFrame() => RunCommandSafely("SS_EXCHANGER_RACK", () => CreateStructureInteractive(ParametricStructureType.HeatExchangerRackFrame));

        [CommandMethod("SS_FLARE_TOWER", CommandFlags.Modal)]
        public void CreateFlareStackGuyedTower() => RunCommandSafely("SS_FLARE_TOWER", () => CreateStructureInteractive(ParametricStructureType.FlareStackGuyedTower));

        [CommandMethod("SS_CONVEYOR_TRUSS", CommandFlags.Modal)]
        public void CreateConveyorGalleryTruss() => RunCommandSafely("SS_CONVEYOR_TRUSS", () => CreateStructureInteractive(ParametricStructureType.ConveyorGalleryTruss));

        [CommandMethod("SS_BARREL_VAULT", CommandFlags.Modal)]
        public void CreateSpaceBarrelVaultTruss() => RunCommandSafely("SS_BARREL_VAULT", () => CreateStructureInteractive(ParametricStructureType.SpaceBarrelVaultTruss));

        [CommandMethod("SS_ZONE_SWITCHYARD", CommandFlags.Modal)]
        public void CreateSubstationSwitchyardAssembly() => RunCommandSafely("SS_ZONE_SWITCHYARD", () => CreateStructureInteractive(ParametricStructureType.SubstationSwitchyardAssembly));

        [CommandMethod("SS_ZONE_CORRIDOR", CommandFlags.Modal)]
        public void CreateIndustrialCorridorAssembly() => RunCommandSafely("SS_ZONE_CORRIDOR", () => CreateStructureInteractive(ParametricStructureType.IndustrialCorridorAssembly));

        // ---- Round 3 扩展 37 类行业参数化构件命令 (IDs 79..115) ----
        [CommandMethod("SS_SINGLE_SLOPE_PORTAL", CommandFlags.Modal)]
        public void CreateSingleSlopePortalFrame() => RunCommandSafely("SS_SINGLE_SLOPE_PORTAL", () => CreateStructureInteractive(ParametricStructureType.SingleSlopePortalFrame));

        [CommandMethod("SS_HIGHLOW_PORTAL", CommandFlags.Modal)]
        public void CreateHighLowSpanPortalFrame() => RunCommandSafely("SS_HIGHLOW_PORTAL", () => CreateStructureInteractive(ParametricStructureType.HighLowSpanPortalFrame));

        [CommandMethod("SS_CRANE_PORTAL", CommandFlags.Modal)]
        public void CreateCranePortalFrame() => RunCommandSafely("SS_CRANE_PORTAL", () => CreateStructureInteractive(ParametricStructureType.CranePortalFrame));

        [CommandMethod("SS_SKYLIGHT_PORTAL", CommandFlags.Modal)]
        public void CreateSkylightPortalFrame() => RunCommandSafely("SS_SKYLIGHT_PORTAL", () => CreateStructureInteractive(ParametricStructureType.SkylightPortalFrame));

        [CommandMethod("SS_GABLE_COLUMN", CommandFlags.Modal)]
        public void CreateGableEndColumn() => RunCommandSafely("SS_GABLE_COLUMN", () => CreateStructureInteractive(ParametricStructureType.GableEndColumn));

        [CommandMethod("SS_WALL_GIRT", CommandFlags.Modal)]
        public void CreateWallGirtBeam() => RunCommandSafely("SS_WALL_GIRT", () => CreateStructureInteractive(ParametricStructureType.WallGirtBeam));

        [CommandMethod("SS_ROOF_BRACING", CommandFlags.Modal)]
        public void CreateRoofHorizontalBracing() => RunCommandSafely("SS_ROOF_BRACING", () => CreateStructureInteractive(ParametricStructureType.RoofHorizontalBracing));

        [CommandMethod("SS_TIE_STRUT", CommandFlags.Modal)]
        public void CreateLongitudinalTieStrut() => RunCommandSafely("SS_TIE_STRUT", () => CreateStructureInteractive(ParametricStructureType.LongitudinalTieStrut));

        [CommandMethod("SS_KNEE_BRACE", CommandFlags.Modal)]
        public void CreateKneeBraceStrut() => RunCommandSafely("SS_KNEE_BRACE", () => CreateStructureInteractive(ParametricStructureType.KneeBraceStrut));

        [CommandMethod("SS_SAG_ROD", CommandFlags.Modal)]
        public void CreateSagRodBracing() => RunCommandSafely("SS_SAG_ROD", () => CreateStructureInteractive(ParametricStructureType.SagRodBracing));

        [CommandMethod("SS_STEEL_GUTTER", CommandFlags.Modal)]
        public void CreateRoofSteelGutter() => RunCommandSafely("SS_STEEL_GUTTER", () => CreateStructureInteractive(ParametricStructureType.RoofSteelGutter));

        [CommandMethod("SS_EBF_FRAME", CommandFlags.Modal)]
        public void CreateEccentricBracedFrame() => RunCommandSafely("SS_EBF_FRAME", () => CreateStructureInteractive(ParametricStructureType.EccentricBracedFrame));

        [CommandMethod("SS_BRB_FRAME", CommandFlags.Modal)]
        public void CreateBucklingRestrainedBraceFrame() => RunCommandSafely("SS_BRB_FRAME", () => CreateStructureInteractive(ParametricStructureType.BucklingRestrainedBraceFrame));

        [CommandMethod("SS_COMPOSITE_BEAM", CommandFlags.Modal)]
        public void CreateCompositeFloorBeam() => RunCommandSafely("SS_COMPOSITE_BEAM", () => CreateStructureInteractive(ParametricStructureType.CompositeFloorBeam));

        [CommandMethod("SS_OUTRIGGER_TRUSS", CommandFlags.Modal)]
        public void CreateOutriggerTruss() => RunCommandSafely("SS_OUTRIGGER_TRUSS", () => CreateStructureInteractive(ParametricStructureType.OutriggerTruss));

        [CommandMethod("SS_BELT_TRUSS", CommandFlags.Modal)]
        public void CreateBeltTruss() => RunCommandSafely("SS_BELT_TRUSS", () => CreateStructureInteractive(ParametricStructureType.BeltTruss));

        [CommandMethod("SS_TRANSFER_TRUSS", CommandFlags.Modal)]
        public void CreateTransferTruss() => RunCommandSafely("SS_TRANSFER_TRUSS", () => CreateStructureInteractive(ParametricStructureType.TransferTruss));

        [CommandMethod("SS_DIAG_GRID", CommandFlags.Modal)]
        public void CreateDiagonalSquarePyramidGrid() => RunCommandSafely("SS_DIAG_GRID", () => CreateStructureInteractive(ParametricStructureType.DiagonalSquarePyramidGrid));

        [CommandMethod("SS_TRI_GRID", CommandFlags.Modal)]
        public void CreateTriangularPyramidGrid() => RunCommandSafely("SS_TRI_GRID", () => CreateStructureInteractive(ParametricStructureType.TriangularPyramidGrid));

        [CommandMethod("SS_HONEYCOMB_GRID", CommandFlags.Modal)]
        public void CreateHoneycombSpaceGrid() => RunCommandSafely("SS_HONEYCOMB_GRID", () => CreateStructureInteractive(ParametricStructureType.HoneycombSpaceGrid));

        [CommandMethod("SS_SPHERICAL_DOME", CommandFlags.Modal)]
        public void CreateSphericalDomeShell() => RunCommandSafely("SS_SPHERICAL_DOME", () => CreateStructureInteractive(ParametricStructureType.SphericalDomeShell));

        [CommandMethod("SS_BEAM_STRING", CommandFlags.Modal)]
        public void CreateBeamStringStructure() => RunCommandSafely("SS_BEAM_STRING", () => CreateStructureInteractive(ParametricStructureType.BeamStringStructure));

        [CommandMethod("SS_TRI_PIPE_TRUSS", CommandFlags.Modal)]
        public void CreateTriangularPipeTruss() => RunCommandSafely("SS_TRI_PIPE_TRUSS", () => CreateStructureInteractive(ParametricStructureType.TriangularPipeTruss));

        [CommandMethod("SS_TRAP_PIPE_TRUSS", CommandFlags.Modal)]
        public void CreateTrapezoidalPipeTruss() => RunCommandSafely("SS_TRAP_PIPE_TRUSS", () => CreateStructureInteractive(ParametricStructureType.TrapezoidalPipeTruss));

        [CommandMethod("SS_MULTI_PIPERACK", CommandFlags.Modal)]
        public void CreateMultiTierPipeRack() => RunCommandSafely("SS_MULTI_PIPERACK", () => CreateStructureInteractive(ParametricStructureType.MultiTierPipeRack));

        [CommandMethod("SS_FURNACE_FRAME", CommandFlags.Modal)]
        public void CreateFurnaceSteelFrame() => RunCommandSafely("SS_FURNACE_FRAME", () => CreateStructureInteractive(ParametricStructureType.FurnaceSteelFrame));

        [CommandMethod("SS_STORAGE_TANK", CommandFlags.Modal)]
        public void CreateStorageTankShell() => RunCommandSafely("SS_STORAGE_TANK", () => CreateStructureInteractive(ParametricStructureType.StorageTankShell));

        [CommandMethod("SS_PIPE_SADDLE", CommandFlags.Modal)]
        public void CreatePipeSaddleSupport() => RunCommandSafely("SS_PIPE_SADDLE", () => CreateStructureInteractive(ParametricStructureType.PipeSaddleSupport));

        [CommandMethod("SS_COLDBOX_FRAME", CommandFlags.Modal)]
        public void CreateColdBoxSteelFrame() => RunCommandSafely("SS_COLDBOX_FRAME", () => CreateStructureInteractive(ParametricStructureType.ColdBoxSteelFrame));

        [CommandMethod("SS_AFRAME_GANTRY", CommandFlags.Modal)]
        public void CreateAFrameSubstationGantry() => RunCommandSafely("SS_AFRAME_GANTRY", () => CreateStructureInteractive(ParametricStructureType.AFrameSubstationGantry));

        [CommandMethod("SS_PV_FIXED", CommandFlags.Modal)]
        public void CreateFixedPvMountingRack() => RunCommandSafely("SS_PV_FIXED", () => CreateStructureInteractive(ParametricStructureType.FixedPvMountingRack));

        [CommandMethod("SS_PV_TRACKER", CommandFlags.Modal)]
        public void CreateTrackingPvMountingRack() => RunCommandSafely("SS_PV_TRACKER", () => CreateStructureInteractive(ParametricStructureType.TrackingPvMountingRack));

        [CommandMethod("SS_WIND_TOWER", CommandFlags.Modal)]
        public void CreateWindTurbineTower() => RunCommandSafely("SS_WIND_TOWER", () => CreateStructureInteractive(ParametricStructureType.WindTurbineTower));

        [CommandMethod("SS_ESS_PLATFORM", CommandFlags.Modal)]
        public void CreateEnergyStoragePlatform() => RunCommandSafely("SS_ESS_PLATFORM", () => CreateStructureInteractive(ParametricStructureType.EnergyStoragePlatform));

        [CommandMethod("SS_FOOTBRIDGE", CommandFlags.Modal)]
        public void CreatePedestrianOverpassBridge() => RunCommandSafely("SS_FOOTBRIDGE", () => CreateStructureInteractive(ParametricStructureType.PedestrianOverpassBridge));

        [CommandMethod("SS_CURTAIN_WALL", CommandFlags.Modal)]
        public void CreateCurtainWallMullionFrame() => RunCommandSafely("SS_CURTAIN_WALL", () => CreateStructureInteractive(ParametricStructureType.CurtainWallMullionFrame));

        [CommandMethod("SS_SIGN_GANTRY", CommandFlags.Modal)]
        public void CreateBillboardTrafficPole() => RunCommandSafely("SS_SIGN_GANTRY", () => CreateStructureInteractive(ParametricStructureType.BillboardTrafficPole));

        // ---- 2.4.0~2.5.0 钢桥工程命令 (6 类钢桥) ----

        [CommandMethod("SS_BRIDGE_BOXGIRDER_SINGLE", CommandFlags.Modal)]
        public void CreateSteelBoxGirderBridgeSingleCell() => RunCommandSafely("SS_BRIDGE_BOXGIRDER_SINGLE", () => CreateStructureInteractive(ParametricStructureType.SteelBoxGirderBridgeSingleCell));

        [CommandMethod("SS_BRIDGE_BOXGIRDER", CommandFlags.Modal)]
        public void CreateSteelBoxGirderBridge() => RunCommandSafely("SS_BRIDGE_BOXGIRDER", () => CreateStructureInteractive(ParametricStructureType.SteelBoxGirderBridge));

        [CommandMethod("SS_BRIDGE_BOXGIRDER_MULTI", CommandFlags.Modal)]
        public void CreateSteelBoxGirderBridgeMultiCell() => RunCommandSafely("SS_BRIDGE_BOXGIRDER_MULTI", () => CreateStructureInteractive(ParametricStructureType.SteelBoxGirderBridgeMultiCell));

        [CommandMethod("SS_BRIDGE_BOXGIRDER_STREAM", CommandFlags.Modal)]
        public void CreateSteelBoxGirderBridgeStreamlined() => RunCommandSafely("SS_BRIDGE_BOXGIRDER_STREAM", () => CreateStructureInteractive(ParametricStructureType.SteelBoxGirderBridgeStreamlined));

        [CommandMethod("SS_BRIDGE_TIEDARCH", CommandFlags.Modal)]
        public void CreateSteelTiedArchBridge() => RunCommandSafely("SS_BRIDGE_TIEDARCH", () => CreateStructureInteractive(ParametricStructureType.SteelTiedArchBridge));

        [CommandMethod("SS_BRIDGE_TRUSSGIRDER", CommandFlags.Modal)]
        public void CreateSteelTrussGirderBridge() => RunCommandSafely("SS_BRIDGE_TRUSSGIRDER", () => CreateStructureInteractive(ParametricStructureType.SteelTrussGirderBridge));

        // ---- 2.6.0 扩展 15 类参数化构件 ----

        [CommandMethod("SS_SLAB_SPIRAL_STAIR", CommandFlags.Modal)]
        public void CreateSlabSpiralStair() => RunCommandSafely("SS_SLAB_SPIRAL_STAIR", () => CreateStructureInteractive(ParametricStructureType.SlabSpiralStair));

        [CommandMethod("SS_GRATING_LAYOUT", CommandFlags.Modal)]
        public void CreateGratingPlateLayout() => RunCommandSafely("SS_GRATING_LAYOUT", () => CreateStructureInteractive(ParametricStructureType.GratingPlateLayout));

        [CommandMethod("SS_ROOF_LADDER", CommandFlags.Modal)]
        public void CreateRoofAccessLadder() => RunCommandSafely("SS_ROOF_LADDER", () => CreateStructureInteractive(ParametricStructureType.RoofAccessLadder));

        [CommandMethod("SS_ANGLE_ROOF_TRUSS", CommandFlags.Modal)]
        public void CreateAngleSteelRoofTruss() => RunCommandSafely("SS_ANGLE_ROOF_TRUSS", () => CreateStructureInteractive(ParametricStructureType.AngleSteelRoofTruss));

        [CommandMethod("SS_TRANSFER_GIRDER", CommandFlags.Modal)]
        public void CreateSteelTransferGirderTruss() => RunCommandSafely("SS_TRANSFER_GIRDER", () => CreateStructureInteractive(ParametricStructureType.SteelTransferGirderTruss));

        [CommandMethod("SS_ROOF_SKYLIGHT", CommandFlags.Modal)]
        public void CreateRoofSkylightFrame() => RunCommandSafely("SS_ROOF_SKYLIGHT", () => CreateStructureInteractive(ParametricStructureType.RoofSkylightFrame));

        [CommandMethod("SS_STEPPED_LATTICE_COL", CommandFlags.Modal)]
        public void CreateSteppedLatticeColumn() => RunCommandSafely("SS_STEPPED_LATTICE_COL", () => CreateStructureInteractive(ParametricStructureType.SteppedLatticeColumn));

        [CommandMethod("SS_CRANE_TRUSS_BRAKE", CommandFlags.Modal)]
        public void CreateCraneTrussGirderBrake() => RunCommandSafely("SS_CRANE_TRUSS_BRAKE", () => CreateStructureInteractive(ParametricStructureType.CraneTrussGirderBrake));

        [CommandMethod("SS_SPHERICAL_TANK_LEG", CommandFlags.Modal)]
        public void CreateSphericalTankLegSupport() => RunCommandSafely("SS_SPHERICAL_TANK_LEG", () => CreateStructureInteractive(ParametricStructureType.SphericalTankLegSupport));

        [CommandMethod("SS_TRANSMISSION_TOWER", CommandFlags.Modal)]
        public void CreateTransmissionLineTower() => RunCommandSafely("SS_TRANSMISSION_TOWER", () => CreateStructureInteractive(ParametricStructureType.TransmissionLineTower));

        [CommandMethod("SS_COMPOSITE_GIRDER_BRIDGE", CommandFlags.Modal)]
        public void CreateSteelConcreteCompositeGirderBridge() => RunCommandSafely("SS_COMPOSITE_GIRDER_BRIDGE", () => CreateStructureInteractive(ParametricStructureType.SteelConcreteCompositeGirderBridge));

        [CommandMethod("SS_BRIDGE_PIER_CAP", CommandFlags.Modal)]
        public void CreateSteelBridgePierCapBeam() => RunCommandSafely("SS_BRIDGE_PIER_CAP", () => CreateStructureInteractive(ParametricStructureType.SteelBridgePierCapBeam));

        [CommandMethod("SS_BULK_TRANSFER_FRAME", CommandFlags.Modal)]
        public void CreateBulkTransferStationFrame() => RunCommandSafely("SS_BULK_TRANSFER_FRAME", () => CreateStructureInteractive(ParametricStructureType.BulkTransferStationFrame));

        [CommandMethod("SS_BOILER_STEEL_FRAME", CommandFlags.Modal)]
        public void CreateBoilerSteelFrame() => RunCommandSafely("SS_BOILER_STEEL_FRAME", () => CreateStructureInteractive(ParametricStructureType.BoilerSteelFrame));

        [CommandMethod("SS_OFFSHORE_JACKET", CommandFlags.Modal)]
        public void CreateOffshoreJacketFoundation() => RunCommandSafely("SS_OFFSHORE_JACKET", () => CreateStructureInteractive(ParametricStructureType.OffshoreJacketFoundation));

        [CommandMethod("SS_TOWER_500KV", CommandFlags.Modal)]
        public void CreateTubularTransmissionTower500kV() => RunCommandSafely("SS_TOWER_500KV", () => CreateStructureInteractive(ParametricStructureType.TubularTransmissionTower500kV));

        [CommandMethod("SS_GANTRY_500KV", CommandFlags.Modal)]
        public void CreateSubstationGantry500kV() => RunCommandSafely("SS_GANTRY_500KV", () => CreateStructureInteractive(ParametricStructureType.SubstationGantry500kV));

        [CommandMethod("SS_GANTRY_GZ1", CommandFlags.Modal)]
        public void CreateGantryEndColumn500kV() => RunCommandSafely("SS_GANTRY_GZ1", () => CreateStructureInteractive(ParametricStructureType.GantryEndColumn500kV));

        [CommandMethod("SS_GANTRY_GZ2", CommandFlags.Modal)]
        public void CreateGantryMidColumn500kV() => RunCommandSafely("SS_GANTRY_GZ2", () => CreateStructureInteractive(ParametricStructureType.GantryMidColumn500kV));

        [CommandMethod("SS_GANTRY_GL1", CommandFlags.Modal)]
        public void CreateGantryLatticeBeam500kV() => RunCommandSafely("SS_GANTRY_GL1", () => CreateStructureInteractive(ParametricStructureType.GantryLatticeBeam500kV));

        [CommandMethod("SS_GANTRY_GDB", CommandFlags.Modal)]
        public void CreateGantryBeamWalkway500kV() => RunCommandSafely("SS_GANTRY_GDB", () => CreateStructureInteractive(ParametricStructureType.GantryBeamWalkway500kV));

        [CommandMethod("SS_GANTRY_DZ1", CommandFlags.Modal)]
        public void CreateGantryGroundWirePost500kV() => RunCommandSafely("SS_GANTRY_DZ1", () => CreateStructureInteractive(ParametricStructureType.GantryGroundWirePost500kV));

        [CommandMethod("SS_GANTRY_BLZ1", CommandFlags.Modal)]
        public void CreateTaperedLightningRod500kV() => RunCommandSafely("SS_GANTRY_BLZ1", () => CreateStructureInteractive(ParametricStructureType.TaperedLightningRod500kV));

        [CommandMethod("SS_GANTRY_GT", CommandFlags.Modal)]
        public void CreateGantryAccessLadder500kV() => RunCommandSafely("SS_GANTRY_GT", () => CreateStructureInteractive(ParametricStructureType.GantryAccessLadder500kV));

        [CommandMethod("SS_ACC_PLATFORM", CommandFlags.Modal)]
        public void CreateDirectAirCoolingPlatform() => RunCommandSafely("SS_ACC_PLATFORM", () => CreateStructureInteractive(ParametricStructureType.DirectAirCoolingPlatform));

        [CommandMethod("SS_COAL_BUNKER", CommandFlags.Modal)]
        public void CreateCoalBunkerSteelHopper() => RunCommandSafely("SS_COAL_BUNKER", () => CreateStructureInteractive(ParametricStructureType.CoalBunkerSteelHopper));

        [CommandMethod("SS_LOADING_RACK", CommandFlags.Modal)]
        public void CreateLoadingRackPlatform() => RunCommandSafely("SS_LOADING_RACK", () => CreateStructureInteractive(ParametricStructureType.LoadingRackPlatform));

        [CommandMethod("SS_BLAST_FURNACE", CommandFlags.Modal)]
        public void CreateBlastFurnaceSteelFrame() => RunCommandSafely("SS_BLAST_FURNACE", () => CreateStructureInteractive(ParametricStructureType.BlastFurnaceSteelFrame));

        [CommandMethod("SS_ESP_SCR_FRAME", CommandFlags.Modal)]
        public void CreateEspScrReactorSteelFrame() => RunCommandSafely("SS_ESP_SCR_FRAME", () => CreateStructureInteractive(ParametricStructureType.EspScrReactorSteelFrame));

        [CommandMethod("SS_CABLE_PYLON", CommandFlags.Modal)]
        public void CreateCableStayedBridgePylonAnchor() => RunCommandSafely("SS_CABLE_PYLON", () => CreateStructureInteractive(ParametricStructureType.CableStayedBridgePylonAnchor));

        [CommandMethod("SS_ETC_GANTRY", CommandFlags.Modal)]
        public void CreateHighwaySignGantry() => RunCommandSafely("SS_ETC_GANTRY", () => CreateStructureInteractive(ParametricStructureType.HighwaySignGantry));

        [CommandMethod("SS_REBAR_DECK", CommandFlags.Modal)]
        public void CreateRebarTrussDeckUnit() => RunCommandSafely("SS_REBAR_DECK", () => CreateStructureInteractive(ParametricStructureType.RebarTrussDeckUnit));

        [CommandMethod("SS_RIDGE_VENT", CommandFlags.Modal)]
        public void CreateRidgeVentilatorFrame() => RunCommandSafely("SS_RIDGE_VENT", () => CreateStructureInteractive(ParametricStructureType.RidgeVentilatorFrame));

        [CommandMethod("SS_FLEX_PV", CommandFlags.Modal)]
        public void CreateFlexibleCablePvSupport() => RunCommandSafely("SS_FLEX_PV", () => CreateStructureInteractive(ParametricStructureType.FlexibleCablePvSupport));

        [CommandMethod("SS_DSTV_EXPORT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ExportDstvNc1()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                var pso = new PromptSelectionOptions { MessageForAdding = "\n选择要导出 DSTV (.nc1) 数控下料文件的参数化构件: " };
                PromptSelectionResult psr = ed.GetSelection(pso);
                if (psr.Status != PromptStatus.OK) return;

                string outDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "SteelStructureSuite_DSTV");
                Directory.CreateDirectory(outDir);

                int exported = 0;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (SelectedObject so in psr.Value)
                    {
                        if (so == null || so.ObjectId.IsNull) continue;
                        Entity ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                        if (ent == null || !SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) || p == null) continue;

                        string secName = string.IsNullOrWhiteSpace(p.BeamSection) ? p.ColumnSection : p.BeamSection;
                        SectionProfile sec = SectionCatalogService.GetByName(secName);
                        double lenMm = p.StructureType == ParametricStructureType.SteelColumn ? p.Height : Math.Max(p.Span, 200.0);
                        string mark = string.IsNullOrWhiteSpace(p.Tag) ? $"GJ-{exported + 1}" : p.Tag;
                        string nc1 = Services.Export.DstvNcExportService.BuildNc1Content(mark, p.Material, sec, lenMm);
                        string safeName = string.Join("_", mark.Split(Path.GetInvalidFileNameChars()));
                        string filePath = Path.Combine(outDir, $"{safeName}.nc1");
                        File.WriteAllText(filePath, nc1, System.Text.Encoding.ASCII);
                        exported++;
                    }
                    tr.Commit();
                }

                ed.WriteMessage($"\n[SteelStructureSuite] 已导出 {exported} 个 DSTV (.nc1) 数控下料文件至: {outDir}\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_DSTV_EXPORT", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] SS_DSTV_EXPORT 异常：{ex.Message}\n");
            }
        }

        // ---- Round 3 第五部分：批量操作命令 (SS_BATCH_SECTION / SS_BATCH_MATERIAL / SS_BATCH_TAKEOFF) ----

        [CommandMethod("SS_BATCH_SECTION", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void BatchModifySection()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                PromptSelectionOptions pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请框选需要批量修改截面的参数化钢结构构件: "
                };
                PromptSelectionResult psr = ed.GetSelection(pso);
                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择任何构件，已取消批量修改截面。\n");
                    return;
                }

                PromptKeywordOptions pko = new PromptKeywordOptions("\n选择要批量修改的截面部位 [柱主截面(C)/梁截面(B)/斜撑截面(R)] <C>: ");
                pko.Keywords.Add("C", "C", "柱主截面(C)");
                pko.Keywords.Add("B", "B", "梁截面(B)");
                pko.Keywords.Add("R", "R", "斜撑截面(R)");
                pko.Keywords.Default = "C";
                pko.AllowNone = true;
                PromptResult pkr = ed.GetKeywords(pko);
                if (pkr.Status == PromptStatus.Cancel) return;
                string slot = string.IsNullOrEmpty(pkr.StringResult) ? "C" : pkr.StringResult.ToUpperInvariant();

                PromptStringOptions pstr = new PromptStringOptions("\n请输入新截面规格名称 (例如 HW250x250x9x14 / HN350x175x7x11 / L90x90x8): ")
                {
                    AllowSpaces = false,
                    DefaultValue = slot == "B" ? "HN350x175x7x11" : (slot == "R" ? "L90x90x8" : "HW250x250x9x14")
                };
                PromptResult psrName = ed.GetString(pstr);
                if (psrName.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(psrName.StringResult)) return;
                string newSection = psrName.StringResult.Trim();

                if (SectionCatalogService.GetByName(newSection) == null)
                {
                    ed.WriteMessage($"\n[SteelStructureSuite] 警告：截面库中未找到精确匹配 [{newSection}]，将尝试按规格解析应用。\n");
                }

                int updated = 0;
                int totalBraces = 0;
                int totalConns = 0;

                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (ObjectId id in psr.Value.GetObjectIds())
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        SteelStructureParams current = null;
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            if (tr.GetObject(id, OpenMode.ForRead) is Entity ent)
                            {
                                SteelDataStorage.TryReadParams(ent, out current);
                            }
                            tr.Commit();
                        }
                        if (current == null) continue;

                        if (slot == "B") current.BeamSection = newSection;
                        else if (slot == "R") current.BraceSection = newSection;
                        else current.ColumnSection = newSection;

                        SteelStructureBuilder.UpdateStructureInDatabase(db, id, current);
                        var (braces, conns) = LinkageReconcileService.ReconcileAfterMemberUpdated(db, id);
                        totalBraces += braces;
                        totalConns += conns;
                        updated++;
                    }
                }

                ed.Regen();
                string slotLabel = slot == "B" ? "梁截面" : (slot == "R" ? "斜撑截面" : "柱/主截面");
                string linkSummary = (totalBraces > 0 || totalConns > 0)
                    ? $"，并联动刷新 {totalBraces} 组斜撑、{totalConns} 个节点"
                    : string.Empty;
                ed.WriteMessage($"\n[SteelStructureSuite] 批量修改截面完成：共更新 {updated} 个构件的{slotLabel}为 [{newSection}]{linkSummary}。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BATCH_SECTION", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_BATCH_SECTION 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_BATCH_MATERIAL", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void BatchModifyMaterial()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                PromptSelectionOptions pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请框选需要批量修改钢材材质的参数化钢结构构件: "
                };
                PromptSelectionResult psr = ed.GetSelection(pso);
                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择任何构件，已取消批量修改材质。\n");
                    return;
                }

                PromptStringOptions pstr = new PromptStringOptions("\n请输入目标钢材材质牌号 (如 Q355B / Q235B / Q390B / Q420B) <Q355B>: ")
                {
                    AllowSpaces = false,
                    DefaultValue = "Q355B",
                    UseDefaultValue = true
                };
                PromptResult prMat = ed.GetString(pstr);
                if (prMat.Status != PromptStatus.OK) return;
                string newMaterial = string.IsNullOrWhiteSpace(prMat.StringResult) ? "Q355B" : prMat.StringResult.Trim().ToUpperInvariant();

                int updated = 0;
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in psr.Value.GetObjectIds())
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForWrite) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams p))
                        {
                            p.Material = newMaterial;
                            SteelDataStorage.WriteParams(tr, ent, p);
                            updated++;
                        }
                    }
                    tr.Commit();
                }

                ed.WriteMessage($"\n[SteelStructureSuite] 批量修改材质完成：已将 {updated} 个参数化构件材质更新为 [{newMaterial}] 并回写 XData。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BATCH_MATERIAL", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_BATCH_MATERIAL 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_BATCH_TAKEOFF", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void BatchQuickTakeoff()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                IEnumerable<ObjectId> filterIds = null;
                string scopeLabel = "全图模型空间";

                PromptSelectionOptions pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n请框选要快速算量的参数化构件（直接回车统计全图）: "
                };
                PromptSelectionResult psr = ed.GetSelection(pso);
                if (psr.Status == PromptStatus.Cancel) return;
                if (psr.Status == PromptStatus.OK && psr.Value != null && psr.Value.Count > 0)
                {
                    filterIds = psr.Value.GetObjectIds();
                    scopeLabel = $"框选 {psr.Value.Count} 个对象";
                }

                var snapshot = MaterialTakeoffService.BuildTakeoffSnapshot(db, filterIds);
                var summaryRows = snapshot.SummaryRows;

                if (summaryRows == null || summaryRows.Count == 0)
                {
                    ed.WriteMessage($"\n[SteelStructureSuite] 在{scopeLabel}中未检测到参数化钢结构构件。\n");
                    return;
                }

                double totalWeightKg = summaryRows.Sum(r => r.TotalWeightKg);
                int totalPieces = summaryRows.Sum(r => r.TotalCount);

                ed.WriteMessage($"\n================ SteelStructureSuite 快速工程量汇总 ({scopeLabel}) ================\n");
                ed.WriteMessage($"{"规格型号",-22} {"材质",-8} {"数量",6} {"总长(m)",10} {"总重(kg)",12}\n");
                foreach (var row in summaryRows)
                {
                    ed.WriteMessage($"{(row.SectionName ?? "-"),-22} {(row.Material ?? "Q355B"),-8} {row.TotalCount,6} {row.TotalLengthM,10:F2} {row.TotalWeightKg,12:F2}\n");
                }
                ed.WriteMessage($"--------------------------------------------------------------------------------\n");
                ed.WriteMessage($"合计：{summaryRows.Count} 种规格，共 {totalPieces} 件，总重 {totalWeightKg:F2} kg（{totalWeightKg / 1000.0:F3} t）\n");

                PromptPointOptions ppo = new PromptPointOptions("\n请在图面拾取 BOM 汇总表插入点（直接回车或按 Esc 跳过插表）: ")
                {
                    AllowNone = true
                };
                PromptPointResult ppr = ed.GetPoint(ppo);
                if (ppr.Status == PromptStatus.OK)
                {
                    using (DocumentLock dl = doc.LockDocument())
                    {
                        MaterialTakeoffService.CreateCadBomTableInModelSpace(db, ppr.Value, summaryRows);
                    }
                    ed.WriteMessage("\n[SteelStructureSuite] 已在模型空间插入批量工程量 BOM 汇总表。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BATCH_TAKEOFF", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_BATCH_TAKEOFF 执行异常：{ex.Message}\n");
            }
        }

        // ==================== 管道支吊架标准组件命令 (HG/T 21629, 25S402) ====================
        [CommandMethod("SS_PS_CANTILEVER", CommandFlags.Modal)]
        public void CreatePipeCantileverSupport() => RunCommandSafely("SS_PS_CANTILEVER", () => CreateStructureInteractive(ParametricStructureType.PipeCantileverSupport));

        [CommandMethod("SS_PS_TRIANGLE", CommandFlags.Modal)]
        public void CreatePipeTriangularSupport() => RunCommandSafely("SS_PS_TRIANGLE", () => CreateStructureInteractive(ParametricStructureType.PipeTriangularSupport));

        [CommandMethod("SS_PS_LFRAME", CommandFlags.Modal)]
        public void CreatePipeLFrameSupport() => RunCommandSafely("SS_PS_LFRAME", () => CreateStructureInteractive(ParametricStructureType.PipeLFrameSupport));

        [CommandMethod("SS_PS_TFRAME", CommandFlags.Modal)]
        public void CreatePipeTFrameSupport() => RunCommandSafely("SS_PS_TFRAME", () => CreateStructureInteractive(ParametricStructureType.PipeTFrameSupport));

        [CommandMethod("SS_PS_PORTAL", CommandFlags.Modal)]
        public void CreatePipePortalSupport() => RunCommandSafely("SS_PS_PORTAL", () => CreateStructureInteractive(ParametricStructureType.PipePortalSupport));

        [CommandMethod("SS_PS_RODHANGER", CommandFlags.Modal)]
        public void CreatePipeSingleRodHanger() => RunCommandSafely("SS_PS_RODHANGER", () => CreateStructureInteractive(ParametricStructureType.PipeSingleRodHanger));

        [CommandMethod("SS_PS_DOUBLEROD", CommandFlags.Modal)]
        public void CreatePipeDoubleRodHanger() => RunCommandSafely("SS_PS_DOUBLEROD", () => CreateStructureInteractive(ParametricStructureType.PipeDoubleRodHanger));

        [CommandMethod("SS_PS_TRUNNION", CommandFlags.Modal)]
        public void CreatePipeTrunnionSupport() => RunCommandSafely("SS_PS_TRUNNION", () => CreateStructureInteractive(ParametricStructureType.PipeTrunnionSupport));

        [CommandMethod("SS_PS_ADJUSTABLE", CommandFlags.Modal)]
        public void CreatePipeAdjustableSupport() => RunCommandSafely("SS_PS_ADJUSTABLE", () => CreateStructureInteractive(ParametricStructureType.PipeAdjustableSupport));

        [CommandMethod("SS_LINEAR_CHAIN", CommandFlags.Modal)]
        public void DrawContinuousLinearChain()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                ParametricStructureType lastChainType = ParametricStructureType.HandrailGuardrail;
                string savedChainType = UserSettings.GetString("ChainDraw.StructureType", string.Empty);
                if (!string.IsNullOrWhiteSpace(savedChainType) &&
                    Enum.TryParse(savedChainType, true, out ParametricStructureType parsedChainType))
                {
                    var probe = CreateDefaultParamsForType(parsedChainType);
                    if (probe.SupportsChainDraw)
                        lastChainType = parsedChainType;
                }

                var initParams = CreateDefaultParamsForType(lastChainType);
                string savedCol = UserSettings.GetString("ChainDraw.ColumnSection", string.Empty);
                string savedBeam = UserSettings.GetString("ChainDraw.BeamSection", string.Empty);
                string savedBrace = UserSettings.GetString("ChainDraw.BraceSection", string.Empty);
                string savedMat = UserSettings.GetString("ChainDraw.Material", string.Empty);
                if (!string.IsNullOrWhiteSpace(savedCol)) initParams.ColumnSection = savedCol;
                if (!string.IsNullOrWhiteSpace(savedBeam)) initParams.BeamSection = savedBeam;
                if (!string.IsNullOrWhiteSpace(savedBrace)) initParams.BraceSection = savedBrace;
                if (!string.IsNullOrWhiteSpace(savedMat))
                    initParams.Material = MaterialCatalogService.ResolveOrDefault(savedMat).Name;

                string savedOrient = UserSettings.GetString("ChainDraw.SectionOrientation", string.Empty);
                if (Enum.TryParse(savedOrient, true, out SectionPlacementOrientation parsedOrient))
                    initParams.SectionOrientation = parsedOrient;
                string savedSecAlign = UserSettings.GetString("ChainDraw.SectionAlign", string.Empty);
                if (Enum.TryParse(savedSecAlign, true, out SectionAlignment parsedSecAlign))
                    initParams.SectionAlign = parsedSecAlign;
                string savedPlanAlign = UserSettings.GetString("ChainDraw.PlanAlign", string.Empty);
                if (Enum.TryParse(savedPlanAlign, true, out PlanBaselineAlignment parsedPlanAlign))
                    initParams.PlanAlign = parsedPlanAlign;

                var win = new StructureEditWindow(initParams, isEditMode: false, lockStructureType: false, chainPlacementMode: true);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;
                if (!win.Data.SupportsChainDraw)
                {
                    ed.WriteMessage("\n当前构件类型不支持连续折线绘制，请改用两点线性绘制或单点放置。\n");
                    return;
                }

                // 记忆本次连续绘制的构件类型、截面、材质与朝向/对齐设置
                UserSettings.SetString("ChainDraw.StructureType", win.Data.StructureType.ToString());
                UserSettings.SetString("ChainDraw.ColumnSection", win.Data.ColumnSection ?? string.Empty);
                UserSettings.SetString("ChainDraw.BeamSection", win.Data.BeamSection ?? string.Empty);
                UserSettings.SetString("ChainDraw.BraceSection", win.Data.BraceSection ?? string.Empty);
                UserSettings.SetString("ChainDraw.Material", win.Data.Material ?? MaterialCatalogService.DefaultMaterialName);
                UserSettings.SetString("ChainDraw.SectionOrientation", win.Data.SectionOrientation.ToString());
                UserSettings.SetString("ChainDraw.SectionAlign", win.Data.SectionAlign.ToString());
                UserSettings.SetString("ChainDraw.PlanAlign", win.Data.PlanAlign.ToString());

                PromptPointResult pprStart = ed.GetPoint($"\n请拾取连续绘制 [{win.Data.StructureTypeDisplayName}] 的起点: ");
                if (pprStart.Status != PromptStatus.OK) return;

                Point3d initialStart = pprStart.Value;
                Point3d currentStart = initialStart;
                var pendingSegments = new List<SteelStructureParams>();
                var pendingStarts = new List<Point3d>();
                var pendingPathLines = new List<Tuple<Point3d, Point3d>>();
                var pendingWireframes = new List<List<Tuple<Point3d, Point3d>>>();
                bool isClosedLoop = false;
                bool confirmed = false;

                while (true)
                {
                    bool isChainedSegment = pendingSegments.Count > 0;
                    SteelStructureParams jigBaseParams = win.Data.Clone();
                    jigBaseParams.SkipStartPost = isChainedSegment &&
                        HandrailChainMath.IsHandrailChainDedupeType(jigBaseParams.StructureType);

                    SteelTwoPointLinearJig jig = new SteelTwoPointLinearJig(jigBaseParams, currentStart)
                    {
                        AllowUndoKeyword = pendingSegments.Count > 0,
                        AllowCloseKeyword = pendingSegments.Count >= 2 && currentStart.DistanceTo(initialStart) > 50.0,
                        AcceptNullToFinish = pendingSegments.Count > 0,
                        PrecedingPathLines = pendingPathLines,
                        PrecedingWireframes = pendingWireframes
                    };
                    PromptResult jr = DragWithKeywords(ed, jig);

                    if (jig.RequestedUndo)
                    {
                        if (pendingSegments.Count > 0)
                        {
                            int lastIdx = pendingSegments.Count - 1;
                            currentStart = pendingStarts[lastIdx];
                            pendingSegments.RemoveAt(lastIdx);
                            pendingStarts.RemoveAt(lastIdx);
                            pendingPathLines.RemoveAt(lastIdx);
                            pendingWireframes.RemoveAt(lastIdx);
                        }
                        continue;
                    }

                    if (jig.RequestedClose)
                    {
                        Vector3d closeVec = initialStart - currentStart;
                        double closeHoriz = Math.Sqrt(closeVec.X * closeVec.X + closeVec.Y * closeVec.Y);
                        if (closeHoriz >= 10.0)
                        {
                            SteelStructureParams closeParams = win.Data.Clone();
                            closeParams.Origin = currentStart;
                            closeParams.Span = Math.Round(closeHoriz, 1);
                            closeParams.RotationRad = Math.Atan2(closeVec.Y, closeVec.X);
                            closeParams.EndPointOffsetZ = closeParams.LockBaseElevation ? 0.0 : Math.Round(closeVec.Z, 1);
                            bool dedupeCloseStart = isChainedSegment &&
                                HandrailChainMath.IsHandrailChainDedupeType(closeParams.StructureType);
                            closeParams.SkipStartPost = dedupeCloseStart;
                            if (dedupeCloseStart)
                            {
                                ed.WriteMessage("\n[SteelStructureSuite] 本段已合并交点立柱。\n");
                            }
                            pendingSegments.Add(closeParams);
                            pendingStarts.Add(currentStart);
                            pendingPathLines.Add(Tuple.Create(currentStart, initialStart));
                            pendingWireframes.Add(SteelStructureBuilder.BuildFastPreviewWireframeLines(closeParams));
                            isClosedLoop = true;
                        }
                        confirmed = pendingSegments.Count > 0;
                        break;
                    }

                    if (jig.RequestedFinish)
                    {
                        confirmed = pendingSegments.Count > 0;
                        break;
                    }

                    if (jr.Status != PromptStatus.OK)
                    {
                        confirmed = false;
                        break;
                    }

                    SteelStructureParams segParams = jig.UpdatedParams.Clone();
                    // 法向兜底：零长/非有限线段直接丢弃，防止退化法向进入建模与连接计算
                    double segDz = segParams.EndPointOffsetZ;
                    if (double.IsNaN(segParams.Span) || double.IsInfinity(segParams.Span) ||
                        double.IsNaN(segDz) || double.IsInfinity(segDz) ||
                        (segParams.Span < 1.0 && Math.Abs(segDz) < 1.0))
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 线段长度过小或无效，已忽略，请重新指定下一点。\n");
                        continue;
                    }
                    bool dedupeSegStart = isChainedSegment &&
                        HandrailChainMath.IsHandrailChainDedupeType(segParams.StructureType);
                    segParams.SkipStartPost = dedupeSegStart;
                    if (dedupeSegStart)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 本段已合并交点立柱。\n");
                    }
                    Vector3d dir = new Vector3d(Math.Cos(segParams.RotationRad), Math.Sin(segParams.RotationRad), 0);
                    Point3d segEnd = segParams.Origin + dir * segParams.Span + new Vector3d(0, 0, segParams.EndPointOffsetZ);

                    pendingSegments.Add(segParams);
                    pendingStarts.Add(currentStart);
                    pendingPathLines.Add(Tuple.Create(currentStart, segEnd));
                    pendingWireframes.Add(SteelStructureBuilder.BuildFastPreviewWireframeLines(segParams));
                    currentStart = segEnd;
                }

                if (confirmed && pendingSegments.Count > 0)
                {
                    CornerJointSettings cornerCfg = UserSettings.GetCornerJointSettings();
                    List<SteelStructureParams> cornerJoints = win.Data.StructureType == ParametricStructureType.LinearSteelMember
                        ? SteelJointService.ApplyChainCornerJoints(pendingSegments, isClosedLoop, cornerCfg)
                        : new List<SteelStructureParams>();

                    using (DocumentLock dl = doc.LockDocument())
                    {
                        foreach (SteelStructureParams seg in pendingSegments)
                        {
                            seg.Tag = GetNextAutoTag(seg.StructureType);
                            SteelStructureBuilder.AppendToCurrentDatabase(db, seg);
                        }
                        foreach (SteelStructureParams jointSeg in cornerJoints)
                        {
                            jointSeg.Tag = GetNextAutoTag(jointSeg.StructureType);
                            SteelStructureBuilder.AppendToCurrentDatabase(db, jointSeg);
                        }
                    }

                    ReportBuildWarnings(ed);
                    string cornerMsg = string.Empty;
                    if (win.Data.StructureType == ParametricStructureType.LinearSteelMember && pendingSegments.Count >= 2)
                    {
                        if (cornerCfg.Mode == CornerJointMode.RightAngle)
                            cornerMsg = "（转角模式：直角对接）";
                        else if (cornerCfg.Mode == CornerJointMode.AutoSplit && cornerJoints.Count > 0)
                            cornerMsg = $"，转角自动切分生成 {cornerJoints.Count} 段折线连接实体";
                        else if (cornerJoints.Count > 0)
                            cornerMsg = $"，自动生成 {cornerJoints.Count} 处转角圆弧连接实体";
                    }
                    ed.WriteMessage($"\n[SteelStructureSuite] 已一次性生成 {pendingSegments.Count} 段 [{win.Data.StructureTypeDisplayName}]{cornerMsg}。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_LINEAR_CHAIN", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_LINEAR_CHAIN 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_CORNER_JOINT", CommandFlags.Modal)]
        public void CreateCornerArcJoint()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                CornerJointSettings cornerCfg = UserSettings.GetCornerJointSettings();
                ObjectId id1 = ObjectId.Null;

                while (id1.IsNull)
                {
                    string modeLabel = cornerCfg.Mode == CornerJointMode.Arc ? "圆弧"
                        : (cornerCfg.Mode == CornerJointMode.AutoSplit ? "自动切分" : "直角");
                    var peo1 = new PromptEntityOptions($"\n选择转角第 1 根直线型钢（当前：{modeLabel}，R={(cornerCfg.ArcRadiusMm <= 0 ? "自动" : cornerCfg.ArcRadiusMm.ToString("0.#"))}）[模式(M)/半径(R)/切分(S)]: ");
                    peo1.SetRejectMessage("\n请选择参数化直线型钢实体。");
                    peo1.AddAllowedClass(typeof(Solid3d), false);
                    peo1.AddAllowedClass(typeof(BlockReference), false);
                    peo1.Keywords.Add("M", "M", "模式(M)");
                    peo1.Keywords.Add("R", "R", "半径(R)");
                    peo1.Keywords.Add("S", "S", "切分(S)");
                    PromptEntityResult per1 = ed.GetEntity(peo1);
                    if (per1.Status == PromptStatus.Keyword)
                    {
                        if (string.Equals(per1.StringResult, "M", StringComparison.OrdinalIgnoreCase))
                        {
                            var pko = new PromptKeywordOptions("\n选择转角连接模式 [圆弧(A)/自动切分(S)/直角(R)]: ");
                            pko.Keywords.Add("A", "A", "圆弧(A)");
                            pko.Keywords.Add("S", "S", "自动切分(S)");
                            pko.Keywords.Add("R", "R", "直角(R)");
                            pko.Keywords.Default = cornerCfg.Mode == CornerJointMode.Arc ? "A"
                                : (cornerCfg.Mode == CornerJointMode.AutoSplit ? "S" : "R");
                            PromptResult pkr = ed.GetKeywords(pko);
                            if (pkr.Status == PromptStatus.OK)
                            {
                                if (pkr.StringResult == "A") cornerCfg.Mode = CornerJointMode.Arc;
                                else if (pkr.StringResult == "S") cornerCfg.Mode = CornerJointMode.AutoSplit;
                                else if (pkr.StringResult == "R") cornerCfg.Mode = CornerJointMode.RightAngle;
                                UserSettings.SaveCornerJointSettings(cornerCfg);
                            }
                        }
                        else if (string.Equals(per1.StringResult, "R", StringComparison.OrdinalIgnoreCase))
                        {
                            var pdo = new PromptDoubleOptions("\n输入转角圆弧中心线半径 R (mm，0 表示自动按 1.5 倍截面尺寸): ")
                            {
                                AllowZero = true,
                                AllowNegative = false,
                                DefaultValue = cornerCfg.ArcRadiusMm
                            };
                            PromptDoubleResult pdr = ed.GetDouble(pdo);
                            if (pdr.Status == PromptStatus.OK)
                            {
                                cornerCfg.ArcRadiusMm = pdr.Value;
                                UserSettings.SaveCornerJointSettings(cornerCfg);
                            }
                        }
                        else if (string.Equals(per1.StringResult, "S", StringComparison.OrdinalIgnoreCase))
                        {
                            var pko = new PromptKeywordOptions("\n选择自动切分方式 [等分(E)/按最大弦长(C)/按转角角度(A)]: ");
                            pko.Keywords.Add("E", "E", "等分(E)");
                            pko.Keywords.Add("C", "C", "按最大弦长(C)");
                            pko.Keywords.Add("A", "A", "按转角角度(A)");
                            pko.Keywords.Default = cornerCfg.SplitMethod == CornerSplitMethod.EqualSegments ? "E"
                                : (cornerCfg.SplitMethod == CornerSplitMethod.MaxChordLength ? "C" : "A");
                            PromptResult pkr = ed.GetKeywords(pko);
                            if (pkr.Status == PromptStatus.OK)
                            {
                                if (pkr.StringResult == "E")
                                {
                                    cornerCfg.SplitMethod = CornerSplitMethod.EqualSegments;
                                    var pio = new PromptIntegerOptions("\n输入等分段数 (2~32): ") { LowerLimit = 2, UpperLimit = 32, DefaultValue = cornerCfg.SplitSegments };
                                    var pir = ed.GetInteger(pio);
                                    if (pir.Status == PromptStatus.OK) cornerCfg.SplitSegments = pir.Value;
                                }
                                else if (pkr.StringResult == "C")
                                {
                                    cornerCfg.SplitMethod = CornerSplitMethod.MaxChordLength;
                                    var pdo = new PromptDoubleOptions("\n输入最大弦长 (mm): ") { AllowZero = false, AllowNegative = false, DefaultValue = cornerCfg.MaxChordLengthMm };
                                    var pdr = ed.GetDouble(pdo);
                                    if (pdr.Status == PromptStatus.OK) cornerCfg.MaxChordLengthMm = pdr.Value;
                                }
                                else if (pkr.StringResult == "A")
                                {
                                    cornerCfg.SplitMethod = CornerSplitMethod.TurnAngle;
                                    var pdo = new PromptDoubleOptions("\n输入单段最大转角 (°): ") { AllowZero = false, AllowNegative = false, DefaultValue = cornerCfg.TurnAngleDeg };
                                    var pdr = ed.GetDouble(pdo);
                                    if (pdr.Status == PromptStatus.OK) cornerCfg.TurnAngleDeg = pdr.Value;
                                }
                                UserSettings.SaveCornerJointSettings(cornerCfg);
                            }
                        }
                        continue;
                    }
                    if (per1.Status != PromptStatus.OK) return;
                    id1 = per1.ObjectId;
                }

                var peo2 = new PromptEntityOptions("\n选择转角第 2 根直线型钢: ");
                peo2.SetRejectMessage("\n请选择参数化直线型钢实体。");
                peo2.AddAllowedClass(typeof(Solid3d), false);
                peo2.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult per2 = ed.GetEntity(peo2);
                if (per2.Status != PromptStatus.OK) return;
                ObjectId id2 = per2.ObjectId;

                if (id1 == id2)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 请选择两根不同的直线型钢构件。\n");
                    return;
                }

                SteelStructureParams p1 = null;
                SteelStructureParams p2 = null;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    Entity e1 = tr.GetObject(id1, OpenMode.ForRead) as Entity;
                    Entity e2 = tr.GetObject(id2, OpenMode.ForRead) as Entity;
                    if (e1 == null || e2 == null ||
                        !SteelDataStorage.TryReadParams(e1, out p1) ||
                        !SteelDataStorage.TryReadParams(e2, out p2))
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 所选对象不是有效的参数化型钢构件。\n");
                        return;
                    }
                    tr.Commit();
                }

                if (!SteelJointService.TryComputeCornerJoint(p1, p2, cornerCfg, out SteelJointService.CornerArcJointResult corner, out string reason))
                {
                    ed.WriteMessage($"\n[SteelStructureSuite] 无法生成转角连接：{reason}\n");
                    return;
                }

                using (DocumentLock dl = doc.LockDocument())
                {
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        RebuildMemberEntityInPlace(tr, id1, corner.UpdatedFirst);
                        RebuildMemberEntityInPlace(tr, id2, corner.UpdatedSecond);
                        tr.Commit();
                    }

                    if (corner.InsertedSegments != null)
                    {
                        foreach (SteelStructureParams ins in corner.InsertedSegments)
                        {
                            ins.Tag = GetNextAutoTag(ins.StructureType);
                            SteelStructureBuilder.AppendToCurrentDatabase(db, ins);
                        }
                    }
                }

                ReportBuildWarnings(ed);
                ed.Regen();
                if (corner.Mode == CornerJointMode.RightAngle)
                    ed.WriteMessage("\n[SteelStructureSuite] 已按直角模式将两根直线型钢中心线精确对接至转角交点。\n");
                else if (corner.Mode == CornerJointMode.AutoSplit)
                    ed.WriteMessage($"\n[SteelStructureSuite] 已按自动切分模式生成 {corner.SplitSegmentCount} 段转角过渡型钢（R={corner.Radius:0.#} mm，包角 {corner.SweepDegrees:0.#}°）。\n");
                else
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成转角圆弧连接实体（R={corner.Radius:0.#} mm，包角 {corner.SweepDegrees:0.#}°，直段退让 {corner.SetbackLength:0.#} mm）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_CORNER_JOINT", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_CORNER_JOINT 执行异常：{ex.Message}\n");
            }
        }

        private static void RebuildMemberEntityInPlace(Transaction tr, ObjectId id, SteelStructureParams updated)
        {
            if (tr == null || id.IsNull || updated == null) return;
            Entity ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity;
            if (ent == null || ent.IsErased) return;

            if (ent is Solid3d solid)
            {
                using (Solid3d rebuilt = SteelStructureBuilder.BuildCombinedSolid(updated))
                {
                    if (rebuilt != null)
                        SteelStructureBuilder.CopySolidKeepingLook(solid, rebuilt);
                }
            }
            else if (ent is BlockReference br)
            {
                SteelStructureBuilder.RewriteWireframe(br, updated);
            }
            SteelDataStorage.WriteParams(tr, ent, updated);
            SteelDataStorage.CacheParamsByHandle(ent, updated);
        }

        [CommandMethod("SS_MATCH", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void MatchMemberProperties()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                ObjectId sourceId = PickParametricStructure(ed, db, "\n请点选源参数化钢结构构件（参数格式刷）: ");
                if (sourceId.IsNull) return;

                SteelStructureParams srcParams = null;
                string srcLayer = null;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (tr.GetObject(sourceId, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null)
                    {
                        srcParams = p.Clone();
                        srcLayer = ent.Layer;
                    }
                    tr.Commit();
                }

                if (srcParams == null)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未读取到有效的源构件参数。\n");
                    return;
                }

                ed.WriteMessage($"\n[SteelStructureSuite] 源构件 [{srcParams.Tag}]：主截面={srcParams.ColumnSection}，次梁={srcParams.BeamSection}，材质={srcParams.Material}，图层={srcLayer}\n");

                var modeOpts = new PromptKeywordOptions("\n选择格式刷同步范围 [截面和材质(B)/仅截面(S)/仅材质(M)/截面材质和图层(A)] <B>: ");
                modeOpts.Keywords.Add("B", "B", "截面和材质(B)");
                modeOpts.Keywords.Add("S", "S", "仅截面(S)");
                modeOpts.Keywords.Add("M", "M", "仅材质(M)");
                modeOpts.Keywords.Add("A", "A", "截面材质和图层(A)");
                modeOpts.Keywords.Default = "B";
                modeOpts.AllowNone = true;

                PromptResult modeRes = ed.GetKeywords(modeOpts);
                if (modeRes.Status == PromptStatus.Cancel) return;
                string mode = string.IsNullOrEmpty(modeRes.StringResult) ? "B" : modeRes.StringResult.ToUpperInvariant();

                bool copySection = mode == "B" || mode == "S" || mode == "A";
                bool copyMaterial = mode == "B" || mode == "M" || mode == "A";
                bool copyLayer = mode == "A";

                List<ObjectId> targetIds = CollectParametricObjectIds(ed, db, "\n请框选要应用参数格式刷的目标构件: ");
                if (targetIds.Count == 0) return;

                int updated = 0;
                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (ObjectId targetId in targetIds)
                    {
                        if (targetId == sourceId || targetId.IsNull || targetId.IsErased) continue;

                        SteelStructureParams targetParams = null;
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            if (tr.GetObject(targetId, OpenMode.ForRead) is Entity ent &&
                                SteelDataStorage.TryReadParams(ent, out SteelStructureParams tp) &&
                                tp != null)
                            {
                                targetParams = tp.Clone();
                            }
                            tr.Commit();
                        }

                        if (targetParams == null) continue;

                        if (copySection)
                        {
                            targetParams.ColumnSection = srcParams.ColumnSection;
                            targetParams.BeamSection = srcParams.BeamSection;
                        }
                        if (copyMaterial)
                        {
                            targetParams.Material = srcParams.Material;
                        }

                        SteelStructureBuilder.UpdateStructureInDatabase(db, targetId, targetParams);

                        if (copyLayer && !string.IsNullOrWhiteSpace(srcLayer))
                        {
                            using (Transaction tr = db.TransactionManager.StartTransaction())
                            {
                                if (tr.GetObject(targetId, OpenMode.ForWrite, false) is Entity ent && !ent.IsErased)
                                {
                                    try { ent.Layer = srcLayer; } catch { }
                                }
                                tr.Commit();
                            }
                        }

                        updated++;
                    }
                }

                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite] 参数格式刷完成：已同步更新 {updated} 个目标构件。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_MATCH", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_MATCH 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_EDIT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void EditExistingStructure()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                ObjectId targetId = PickParametricStructure(ed, db, "\n请选择要修改参数的三维钢结构实体、斜撑或节点: ");
                if (targetId.IsNull) return;

                if (ConnectionDetailingCommands.EditConnectionEntity(db, ed, targetId))
                    return;

                if (EditBraceSystemEntity(db, ed, targetId))
                    return;

                SteelStructureParams currentParams = null;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (tr.GetObject(targetId, OpenMode.ForRead) is Entity ent)
                    {
                        SteelDataStorage.TryReadParams(ent, out currentParams);
                    }
                    tr.Commit();
                }

                if (currentParams == null)
                {
                    ed.WriteMessage("\n所选实体不包含参数化钢结构数据。\n");
                    return;
                }

                var win = new StructureEditWindow(currentParams, isEditMode: true, lockStructureType: true);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                (int updatedBraces, int updatedConns) = (0, 0);
                using (DocumentLock dl = doc.LockDocument())
                {
                    SteelStructureBuilder.UpdateStructureInDatabase(db, targetId, win.Data);
                    (updatedBraces, updatedConns) = LinkageReconcileService.ReconcileAfterMemberUpdated(db, targetId);
                }

                ed.Regen();
                string linkMsg = (updatedBraces > 0 || updatedConns > 0)
                    ? $"（已联动刷新 {updatedBraces} 组斜撑、{updatedConns} 个节点）"
                    : string.Empty;
                ed.WriteMessage($"\n[SteelStructureSuite] 已更新钢结构 [{win.Data.Tag}] ({win.Data.BuildSpecSummary()}){linkMsg}。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_EDIT", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_EDIT 执行异常：{ex.Message}\n");
            }
        }

        private static bool EditBraceSystemEntity(Database db, Editor ed, ObjectId pickedId)
        {
            if (db == null || ed == null || pickedId.IsNull) return false;

            StoredBraceRecord record = null;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(pickedId, OpenMode.ForRead) is Entity ent)
                {
                    BraceDataStorage.TryReadBraceData(tr, ent, out record);
                }
                tr.Commit();
            }

            if (record == null) return false;

            bool isDetached = !BraceDataStorage.TryResolveHandleObjectId(db, record.ColumnAHandle, out _) ||
                              !BraceDataStorage.TryResolveHandleObjectId(db, record.ColumnBHandle, out _);

            var dlg = new Views.BracePlacementWindow();
            dlg.LoadForEdit(
                record.Pattern,
                record.SectionName,
                record.MaterialName,
                record.BottomOffsetMm,
                record.TopOffsetMm,
                record.AutoTrimToColumns,
                isDetached);
            if (UserSettings.ShowModalWindowOnAutoCad(dlg) != true) return true;

            record.Pattern = (int)dlg.SelectedPattern;
            record.SectionName = dlg.SectionName;
            record.MaterialName = dlg.MaterialName;
            record.BottomOffsetMm = dlg.BottomOffsetMm;
            record.TopOffsetMm = dlg.TopOffsetMm;
            record.AutoTrimToColumns = dlg.AutoTrimToColumns;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            using (DocumentLock dl = doc?.LockDocument())
            {
                LinkageReconcileService.RebuildBraceGroup(db, record, out bool detachedNow);
                ed.Regen();
                string detachNote = detachedNow ? "（原关联立柱已删除，已按缓存位置独立更新）" : "";
                ed.WriteMessage($"\n[SteelStructureSuite] 已更新立面斜撑形式与截面 ({record.SectionName}){detachNote}。\n");
            }
            return true;
        }

        [CommandMethod("SS_BOM", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void OpenMaterialTakeoffWindow()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                IEnumerable<ObjectId> preselectedIds = null;
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                {
                    preselectedIds = implied.Value.GetObjectIds();
                }

                var win = new MaterialTakeoffWindow(db, preselectedIds);
                bool? res = UserSettings.ShowModalWindowOnAutoCad(win);

                if (res == true && win.RequestInsertCadTable &&
                    (win.RequestInsertTableType == "detail" ? win.ResultDetailedItems.Count > 0 : win.ResultSummaryRows.Count > 0))
                {
                    PromptPointResult ppr = ed.GetPoint("\n请在图面拾取钢结构材料统计表插入点: ");
                    if (ppr.Status != PromptStatus.OK) return;

                    using (DocumentLock dl = doc.LockDocument())
                    {
                        if (win.RequestInsertTableType == "detail")
                        {
                            MaterialTakeoffService.CreateCadDetailedTableInModelSpace(db, ppr.Value, win.ResultDetailedItems);
                            ed.WriteMessage("\n[SteelStructureSuite] 已在模型空间生成构件零件明细表。\n");
                        }
                        else
                        {
                            MaterialTakeoffService.CreateCadBomTableInModelSpace(db, ppr.Value, win.ResultSummaryRows);
                            ed.WriteMessage("\n[SteelStructureSuite] 已在模型空间生成钢结构材料统计汇总表。\n");
                        }
                    }
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BOM", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_BOM 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_DRAWING", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GenerateHlrDetailDrawing()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                // 单个出图：点选单个构件（若属于节点直接导出节点详图；若属于组合体则自动展开整组出图）
                ObjectId pickedId = PickParametricStructure(
                    ed, db, "\n请点选一个钢结构构件、节点或组合体成员（单个出图）: ");
                if (pickedId.IsNull)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，单个出图已取消。\n");
                    return;
                }

                if (ConnectionDetailingCommands.ExportConnectionDxfForPickedEntity(db, ed, pickedId))
                    return;

                List<SteelStructureParams> targets = ExpandStructuresWithAssemblyGroups(
                    db, new List<ObjectId> { pickedId }, out string groupName, out _);
                if (targets.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，单个出图已取消。\n");
                    return;
                }

                if (targets.Count > 1 && !string.IsNullOrWhiteSpace(groupName))
                {
                    ed.WriteMessage($"\n[SteelStructureSuite] 已识别组合体 [{groupName}]（共 {targets.Count} 根构件），将按组合体整体出单张详图。\n");
                }

                var cfgWin = new DrawingConfigWindow(targets, groupName);
                if (UserSettings.ShowModalWindowOnAutoCad(cfgWin) != true) return;
                DrawingGenerationOptions options = cfgWin.Options;

                if (options.OutputToNewDwgFile)
                {
                    string savePath = options.NewDwgFilePath;
                    try
                    {
                        SteelHlrDrawingService.GenerateDetailDrawingToNewDwgFile(targets, savePath, options);
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage($"\n[SteelStructureSuite] 创建新 DWG 文件失败: {ex.Message}\n");
                        return;
                    }

                    string savedPath = SteelHlrDrawingService.NormalizeDwgPath(savePath);
                    ed.WriteMessage($"\n[SteelStructureSuite] 详图已写入：{savedPath}\n");

                    if (options.OpenNewDwgAfterSave && File.Exists(savedPath))
                    {
                        try
                        {
                            Application.DocumentManager.Open(savedPath, false);
                        }
                        catch (System.Exception ex)
                        {
                            ed.WriteMessage($"\n[SteelStructureSuite] 详图已保存，但打开新 DWG 失败: {ex.Message}\n");
                        }
                    }
                }
                else
                {
                    PromptPointResult ppr = ed.GetPoint("\n请在当前图面空白区域拾取标准图框左下角插入点: ");
                    if (ppr.Status != PromptStatus.OK) return;
                    Point3d insertPt = ppr.Value;

                    try
                    {
                        using (DocumentLock dl = doc.LockDocument())
                        {
                            string caption = targets.Count > 1 && !string.IsNullOrWhiteSpace(groupName)
                                ? $"图名: {groupName} 组合详图 ({targets.Count}件)"
                                : null;
                            SteelHlrDrawingService.GenerateDetailDrawingSheet(db, targets, insertPt, options, caption);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 详图生成失败: " + ex.Message + "\n");
                        return;
                    }

                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 {options.SheetSizeName} 详图（图框左下角 {insertPt.X:0.##},{insertPt.Y:0.##}）。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_DRAWING", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_DRAWING 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_GROUP", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GroupAssemblyStructures()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                List<ObjectId> selectedIds = CollectParametricObjectIds(
                    ed, db, "\n请框选要编组为组合体的钢结构构件（立柱、横杆、斜撑等）: ");
                if (selectedIds.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，编组已取消。\n");
                    return;
                }

                string defaultName = AssemblyGroupService.SuggestNextGroupName(db);
                PromptStringOptions pso = new PromptStringOptions($"\n请输入组合体编号/名称（输入已有编号可追加成员） <{defaultName}>: ")
                {
                    AllowSpaces = true,
                    DefaultValue = defaultName,
                    UseDefaultValue = true
                };
                PromptResult pr = ed.GetString(pso);
                if (pr.Status != PromptStatus.OK) return;

                string targetName = string.IsNullOrWhiteSpace(pr.StringResult) ? defaultName : pr.StringResult.Trim();
                AssemblyGroupService.GroupInfo existing = AssemblyGroupService.FindGroupByName(db, targetName);
                string groupId = existing != null ? existing.GroupId : Guid.NewGuid().ToString("N");

                int count;
                using (DocumentLock dl = doc.LockDocument())
                {
                    count = AssemblyGroupService.AssignGroup(db, selectedIds, groupId, targetName);
                }

                if (existing != null)
                    ed.WriteMessage($"\n[SteelStructureSuite] 已将 {count} 根构件追加至组合体 [{targetName}]。\n");
                else
                    ed.WriteMessage($"\n[SteelStructureSuite] 已将 {count} 根构件编组为组合体 [{targetName}]，单根位号保持不变；执行 SS_DRAWING 点选任意成员即可整体出详图。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_GROUP", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_GROUP 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_UNGROUP", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void UngroupAssemblyStructures()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                List<ObjectId> selectedIds = CollectParametricObjectIds(
                    ed, db, "\n请选择要取消编组的钢结构构件: ");
                if (selectedIds.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，操作已取消。\n");
                    return;
                }

                PromptKeywordOptions pko = new PromptKeywordOptions("\n请选择取消编组方式 [解散整组(A)/仅移出所选(R)] <解散整组>: ")
                {
                    AllowNone = true
                };
                pko.Keywords.Add("A", "A", "解散整组(A)");
                pko.Keywords.Add("R", "R", "仅移出所选(R)");
                pko.Keywords.Default = "A";

                PromptResult pkr = ed.GetKeywords(pko);
                if (pkr.Status == PromptStatus.Cancel) return;
                bool dissolveAll = !string.Equals(pkr.StringResult, "R", StringComparison.OrdinalIgnoreCase);

                int cleared;
                using (DocumentLock dl = doc.LockDocument())
                {
                    cleared = AssemblyGroupService.ClearGroup(db, selectedIds, dissolveAll);
                }

                    ed.WriteMessage(cleared > 0
                        ? $"\n[SteelStructureSuite] 已取消 {cleared} 根构件的组合体编组。\n"
                        : "\n[SteelStructureSuite] 所选构件均未编组。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_UNGROUP", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_UNGROUP 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_EXPLODE_ZONE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ExplodeZoneAssemblyCommand()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                List<ObjectId> selectedIds = CollectExplodableObjectIds(
                    ed, db, "\n请选择要拆为单件的区域组合或参数化构件: ");
                if (selectedIds.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到可拆为单件的参数化钢结构，操作已取消。\n");
                    return;
                }

                // 区分普通参数化构件（SteelStructureParams）与扩展三维组件（STEEL_EXT_COMP）
                var paramIds = new List<ObjectId>();
                var extSeedIds = new List<ObjectId>();
                var seenExtCompIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    foreach (ObjectId id in selectedIds)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead, false) is Entity ent)
                        {
                            if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams data) && data != null)
                            {
                                paramIds.Add(id);
                            }
                            else if (Extended3DSolidBuilders.TryReadExtendedComponentMeta(ent, out string compId, out _, out _))
                            {
                                string dedupKey = string.IsNullOrWhiteSpace(compId) ? id.Handle.ToString() : compId;
                                if (seenExtCompIds.Add(dedupKey))
                                {
                                    extSeedIds.Add(id);
                                }
                            }
                        }
                    }
                    tr.Commit();
                }

                bool allowIrreversibleExtExplode = true;
                if (extSeedIds.Count > 0)
                {
                    var pko = new PromptKeywordOptions("\n打散后不可恢复，是否继续? [是/否] <否>: ");
                    pko.Keywords.Add("Y", "Y", "是(Y)");
                    pko.Keywords.Add("N", "N", "否(N)");
                    pko.Keywords.Default = "N";
                    pko.AllowNone = true;
                    PromptResult pkr = ed.GetKeywords(pko);
                    allowIrreversibleExtExplode = pkr.Status == PromptStatus.OK
                        && string.Equals(pkr.StringResult, "Y", StringComparison.OrdinalIgnoreCase);

                    if (!allowIrreversibleExtExplode)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 已取消扩展参数化组件的不可逆打散操作。\n");
                    }
                }

                int totalCreated = 0;
                int totalExploded = 0;
                int totalExtReleased = 0;
                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (ObjectId id in paramIds)
                    {
                        var created = SteelStructureBuilder.ExplodeZoneAssemblyEntity(db, id, out string msg);
                        if (!string.IsNullOrEmpty(msg))
                            ed.WriteMessage($"\n[SteelStructureSuite] {msg}\n");
                        if (created.Count > 0)
                        {
                            totalExploded++;
                            totalCreated += created.Count;
                        }
                    }

                    if (allowIrreversibleExtExplode)
                    {
                        foreach (ObjectId seedId in extSeedIds)
                        {
                            var released = SteelStructureBuilder.ExplodeExtendedComponentEntities(db, seedId, out string msg);
                            if (!string.IsNullOrEmpty(msg))
                                ed.WriteMessage($"\n[SteelStructureSuite] {msg}\n");
                            if (released.Count > 0)
                            {
                                totalExtReleased += released.Count;
                            }
                        }
                    }
                }

                if (totalExploded > 0)
                    ed.WriteMessage($"\n[SteelStructureSuite] 共拆为单件 {totalExploded} 个组合实体，生成 {totalCreated} 个可独立编辑、切分与连接的参数化构件。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_EXPLODE_ZONE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_EXPLODE_ZONE 执行异常：{ex.Message}\n");
            }
        }


        [CommandMethod("SS_LINE_TO_PLATE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertLinesToSteelPlates()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                PromptSelectionResult selRes = ed.SelectImplied();
                if (selRes.Status != PromptStatus.OK || selRes.Value.Count == 0)
                {
                    TypedValue[] filter =
                    {
                        new TypedValue((int)DxfCode.Operator, "<or"),
                        new TypedValue((int)DxfCode.Start, "LINE"),
                        new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
                        new TypedValue((int)DxfCode.Start, "POLYLINE"),
                        new TypedValue((int)DxfCode.Start, "ARC"),
                        new TypedValue((int)DxfCode.Operator, "or>")
                    };
                    var pso = new PromptSelectionOptions
                    {
                        MessageForAdding = "\n选择平面直线、多段线或圆弧以生成参数化钢板: "
                    };
                    selRes = ed.GetSelection(pso, new SelectionFilter(filter));
                    if (selRes.Status != PromptStatus.OK || selRes.Value.Count == 0) return;
                }

                var extractedPaths = new List<(List<Point2d> LocalPts, Point3d OriginXY, double SourceZ)>();
                var sourceIds = new List<ObjectId>();
                int lineCount = 0, polyCount = 0, arcCount = 0;
                double detectedZ = 0.0;
                bool hasDetectedZ = false;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (SelectedObject so in selRes.Value)
                    {
                        if (so == null || so.ObjectId.IsNull) continue;
                        Entity ent = tr.GetObject(so.ObjectId, OpenMode.ForRead, false) as Entity;
                        if (ent == null) continue;

                        var worldPts = new List<Point3d>();
                        if (ent is Line ln)
                        {
                            worldPts.Add(ln.StartPoint);
                            worldPts.Add(ln.EndPoint);
                            lineCount++;
                        }
                        else if (ent is Polyline pl && pl.NumberOfVertices >= 2)
                        {
                            for (int i = 0; i < pl.NumberOfVertices; i++)
                            {
                                Point3d pCur = pl.GetPoint3dAt(i);
                                if (worldPts.Count == 0 || pCur.DistanceTo(worldPts[worldPts.Count - 1]) > 0.5)
                                    worldPts.Add(pCur);

                                bool hasNext = i < pl.NumberOfVertices - 1 || pl.Closed;
                                if (hasNext && Math.Abs(pl.GetBulgeAt(i)) > 1e-4)
                                {
                                    CircularArc2d arc2d = pl.GetArcSegment2dAt(i);
                                    if (arc2d != null)
                                    {
                                        double angSpan = Math.Abs(arc2d.EndAngle - arc2d.StartAngle);
                                        int steps = Math.Max(6, (int)Math.Ceiling(angSpan / (Math.PI / 12.0)));
                                        Point2d[] arcPts = arc2d.GetSamplePoints(steps);
                                        for (int k = 1; k < arcPts.Length; k++)
                                            worldPts.Add(new Point3d(arcPts[k].X, arcPts[k].Y, pCur.Z));
                                    }
                                }
                            }
                            if (pl.Closed && worldPts.Count >= 3 && worldPts[0].DistanceTo(worldPts[worldPts.Count - 1]) > 0.5)
                                worldPts.Add(worldPts[0]);
                            polyCount++;
                        }
                        else if (ent is Arc arc)
                        {
                            double sp = arc.StartParam;
                            double ep = arc.EndParam;
                            double spanAng = Math.Abs(ep - sp);
                            int steps = Math.Max(8, (int)Math.Ceiling(spanAng / (Math.PI / 18.0)));
                            for (int i = 0; i <= steps; i++)
                                worldPts.Add(arc.GetPointAtParameter(sp + (ep - sp) * i / steps));
                            arcCount++;
                        }
                        else if (ent is Curve cv && (ent is Polyline2d || ent is Polyline3d))
                        {
                            double sp = cv.StartParam;
                            double ep = cv.EndParam;
                            int steps = 24;
                            for (int i = 0; i <= steps; i++)
                                worldPts.Add(cv.GetPointAtParameter(sp + (ep - sp) * i / steps));
                            polyCount++;
                        }

                        if (worldPts.Count >= 2)
                        {
                            Point3d p0 = worldPts[0];
                            if (!hasDetectedZ) { detectedZ = p0.Z; hasDetectedZ = true; }
                            var localPts = new List<Point2d>(worldPts.Count);
                            foreach (Point3d wp in worldPts)
                                localPts.Add(new Point2d(wp.X - p0.X, wp.Y - p0.Y));
                            extractedPaths.Add((localPts, new Point3d(p0.X, p0.Y, 0.0), p0.Z));
                            sourceIds.Add(so.ObjectId);
                        }
                    }
                    tr.Commit();
                }

                if (extractedPaths.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未识别到有效的直线、多段线或圆弧路径。\n");
                    return;
                }

                var win = new LineToPlateWindow(extractedPaths.Count, lineCount, polyCount, arcCount, detectedZ);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                string groupId = (win.AutoGroupAsAssembly && extractedPaths.Count > 1) ? Guid.NewGuid().ToString("N") : string.Empty;
                string groupName = !string.IsNullOrEmpty(groupId) ? AssemblyGroupService.SuggestNextGroupName(db) : string.Empty;
                int createdCount = 0;

                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (var item in extractedPaths)
                    {
                        SteelStructureParams p = CreateDefaultParamsForType(ParametricStructureType.SteelPlate);
                        p.Tag = GetNextAutoTag(ParametricStructureType.SteelPlate);
                        p.PlateShapeMode = SteelPlateShapeMode.PathExtruded;
                        p.PlateOrientation = SteelPlateOrientation.Vertical;
                        p.Material = win.Material;
                        p.PlateThickness = win.PlateThickness;
                        p.Height = win.PlateHeight;
                        p.Origin = new Point3d(item.OriginXY.X, item.OriginXY.Y, win.BaseElevation);
                        p.RotationRad = 0.0;
                        p.PlanAlign = win.PlanAlign;
                        p.PlateWaveHeight = win.WaveHeight;
                        p.PlateWaveLength = win.WaveLength;
                        p.SetPlateContourPoints(item.LocalPts);
                        p.AssemblyGroupId = groupId;
                        p.AssemblyGroupName = groupName;

                        ObjectId id = SteelStructureBuilder.AppendToCurrentDatabase(db, p);
                        if (!id.IsNull) createdCount++;
                    }

                    if (win.DeleteSourceLines && createdCount > 0)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            foreach (ObjectId sid in sourceIds)
                            {
                                if (tr.GetObject(sid, OpenMode.ForWrite, false) is Entity src && !src.IsErased)
                                    src.Erase(true);
                            }
                            tr.Commit();
                        }
                    }
                }

                ReportBuildWarnings(ed);
                ed.Regen();
                string waveDesc = win.EnableCorrugation ? $"（瓦楞波高 {win.WaveHeight:0.#} / 波长 {win.WaveLength:0.#} mm）" : "";
                ed.WriteMessage($"\n[SteelStructureSuite] 已生成 {createdCount} 块参数化钢板 PL{win.PlateThickness:0.#}（高 {win.PlateHeight:0.#} mm，底标高 {win.BaseElevation:0.#} mm）{waveDesc}。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_LINE_TO_PLATE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_LINE_TO_PLATE 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_SECTION_DRAW", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GenerateSectionCutDrawingCommand()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                List<ObjectId> ids = SelectSectionCutEntities(ed);
                if (ids.Count == 0) return;

                if (!SteelHlrDrawingService.ComputeSelectionBounds(db, ids, out _, out _, out Point3d bboxCenter))
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 无法计算所选实体的三维包围盒，已取消。\n");
                    return;
                }

                SectionCutPlaneKind planeKind = (SectionCutPlaneKind)Math.Max(0, Math.Min(2, UserSettings.GetInt("SectionCut.LastPlane", (int)SectionCutPlaneKind.XOZ)));
                bool positiveDir = UserSettings.GetBool("SectionCut.LastPositive", true);
                double offsetMm = 0.0;
                string sectionLabel = "A";
                Point3d? directInsertPt = null;

                // 命令行快速路径 + 弹窗设置（默认直接回车进入设置弹窗，或直接输入 XOY/YOZ/XOZ/D/P/L 或点选放置点）
                while (true)
                {
                    string dirText = SectionCutPlaneHelper.GetDirectionDisplayName(planeKind, positiveDir);
                    var ppo = new PromptPointOptions(
                        $"\n[标准剖面: {planeKind} {dirText}, 偏移 {offsetMm:0.#}mm] 指定图纸放置点或 [弹窗设置(W)/XOY水平剖(XOY)/YOZ法向X(YOZ)/XOZ法向Y(XOZ)/方向(D)/位置(P)/两点模式(L)] <弹窗设置>: ")
                    {
                        AllowNone = true
                    };
                    ppo.Keywords.Add("W", "W", "弹窗设置(W)");
                    ppo.Keywords.Add("XOY", "XOY", "XOY水平剖(XOY)");
                    ppo.Keywords.Add("YOZ", "YOZ", "YOZ法向X(YOZ)");
                    ppo.Keywords.Add("XOZ", "XOZ", "XOZ法向Y(XOZ)");
                    ppo.Keywords.Add("D", "D", "方向(D)");
                    ppo.Keywords.Add("P", "P", "位置(P)");
                    ppo.Keywords.Add("L", "L", "两点模式(L)");

                    PromptPointResult pr = ed.GetPoint(ppo);
                    if (pr.Status == PromptStatus.Cancel) return;

                    if (pr.Status == PromptStatus.OK)
                    {
                        directInsertPt = pr.Value;
                        break;
                    }

                    if (pr.Status == PromptStatus.None ||
                        (pr.Status == PromptStatus.Keyword && string.Equals(pr.StringResult, "W", StringComparison.OrdinalIgnoreCase)))
                    {
                        bool dialogConfirmed = false;
                        while (true)
                        {
                            var win = new SectionCutWindow(ids.Count, bboxCenter, planeKind, positiveDir, offsetMm, sectionLabel);
                            if (UserSettings.ShowModalWindowOnAutoCad(win) != true)
                                return;

                            planeKind = win.SelectedPlane;
                            positiveDir = win.PositiveDirection;
                            offsetMm = win.OffsetMm;
                            sectionLabel = win.SectionLabel;

                            if (win.UseLegacyLineMode)
                            {
                                ExecuteLegacyTwoPointSectionCut(doc, ids, sectionLabel);
                                return;
                            }

                            if (win.RequestPickPosition)
                            {
                                PromptPointResult pickRes = ed.GetPoint("\n在图上拾取剖切面经过的参考点: ");
                                if (pickRes.Status == PromptStatus.OK)
                                {
                                    offsetMm = ComputeOffsetFromPickedPoint(planeKind, bboxCenter, pickRes.Value);
                                }
                                continue;
                            }

                            dialogConfirmed = true;
                            break;
                        }

                        if (dialogConfirmed) break;
                    }

                    if (pr.Status == PromptStatus.Keyword)
                    {
                        string kw = pr.StringResult.ToUpperInvariant();
                        if (kw == "XOY") planeKind = SectionCutPlaneKind.XOY;
                        else if (kw == "YOZ") planeKind = SectionCutPlaneKind.YOZ;
                        else if (kw == "XOZ") planeKind = SectionCutPlaneKind.XOZ;
                        else if (kw == "D") positiveDir = !positiveDir;
                        else if (kw == "L")
                        {
                            ExecuteLegacyTwoPointSectionCut(doc, ids, sectionLabel);
                            return;
                        }
                        else if (kw == "P")
                        {
                            var pPos = new PromptDoubleOptions($"\n输入相对选区中心的法向偏移 mm，或 [拾取点(K)] <{offsetMm:0.#}>: ")
                            {
                                AllowNone = true,
                                DefaultValue = offsetMm,
                                UseDefaultValue = true
                            };
                            pPos.Keywords.Add("K", "K", "拾取点(K)");
                            PromptDoubleResult pPosRes = ed.GetDouble(pPos);
                            if (pPosRes.Status == PromptStatus.OK)
                            {
                                offsetMm = pPosRes.Value;
                            }
                            else if (pPosRes.Status == PromptStatus.Keyword)
                            {
                                PromptPointResult pickRes = ed.GetPoint("\n在图上拾取剖切面经过的参考点: ");
                                if (pickRes.Status == PromptStatus.OK)
                                    offsetMm = ComputeOffsetFromPickedPoint(planeKind, bboxCenter, pickRes.Value);
                            }
                        }
                    }
                }

                Point3d insertPt;
                if (directInsertPt.HasValue)
                {
                    insertPt = directInsertPt.Value;
                }
                else
                {
                    PromptPointResult insRes = ed.GetPoint("\n指定剖面二维图纸放置点: ");
                    if (insRes.Status != PromptStatus.OK) return;
                    insertPt = insRes.Value;
                }

                UserSettings.SetInt("SectionCut.LastPlane", (int)planeKind);
                UserSettings.SetBool("SectionCut.LastPositive", positiveDir);

                int segCount;
                using (DocumentLock dl = doc.LockDocument())
                {
                    segCount = SteelHlrDrawingService.GenerateStandardSectionCutDrawing(
                        db, ids, planeKind, positiveDir, offsetMm, insertPt, sectionLabel);
                }

                ed.Regen();
                if (segCount > 0)
                    ed.WriteMessage($"\n[SteelStructureSuite] 已生成 {sectionLabel}-{sectionLabel} 剖面图（{planeKind} {SectionCutPlaneHelper.GetDirectionDisplayName(planeKind, positiveDir)}，剖切符号块 SS_SECTION_MARK，提取 {segCount} 组真实轮廓）。\n");
                else
                    ed.WriteMessage("\n[SteelStructureSuite] 当前剖切平面未与所选三维实体相交，请调整偏移位置或剖切平面。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SECTION_DRAW", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SECTION_DRAW 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_SECTION_DRAW_LINE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void GenerateSectionCutLineDrawingCommand()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                List<ObjectId> ids = SelectSectionCutEntities(doc.Editor);
                if (ids.Count == 0) return;
                ExecuteLegacyTwoPointSectionCut(doc, ids, "A");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SECTION_DRAW_LINE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SECTION_DRAW_LINE 执行异常：{ex.Message}\n");
            }
        }

        private static List<ObjectId> SelectSectionCutEntities(Editor ed)
        {
            var ids = new List<ObjectId>();
            PromptSelectionResult selRes = ed.SelectImplied();
            if (selRes.Status != PromptStatus.OK || selRes.Value.Count == 0)
            {
                TypedValue[] filter =
                {
                    new TypedValue((int)DxfCode.Operator, "<or"),
                    new TypedValue((int)DxfCode.Start, "3DSOLID"),
                    new TypedValue((int)DxfCode.Start, "INSERT"),
                    new TypedValue((int)DxfCode.Operator, "or>")
                };
                var pso = new PromptSelectionOptions
                {
                    MessageForAdding = "\n选择要参与剖面出图的三维钢板或参数化钢结构构件: "
                };
                selRes = ed.GetSelection(pso, new SelectionFilter(filter));
                if (selRes.Status != PromptStatus.OK || selRes.Value.Count == 0) return ids;
            }

            foreach (SelectedObject so in selRes.Value)
            {
                if (so != null && !so.ObjectId.IsNull)
                    ids.Add(so.ObjectId);
            }
            return ids;
        }

        private static double ComputeOffsetFromPickedPoint(SectionCutPlaneKind planeKind, Point3d bboxCenter, Point3d picked)
        {
            switch (planeKind)
            {
                case SectionCutPlaneKind.XOY: return picked.Z - bboxCenter.Z;
                case SectionCutPlaneKind.YOZ: return picked.X - bboxCenter.X;
                case SectionCutPlaneKind.XOZ:
                default: return picked.Y - bboxCenter.Y;
            }
        }

        private static void ExecuteLegacyTwoPointSectionCut(Document doc, List<ObjectId> ids, string sectionLabel)
        {
            Editor ed = doc.Editor;
            Database db = doc.Database;

            PromptPointResult p1Res = ed.GetPoint("\n指定剖切线起点: ");
            if (p1Res.Status != PromptStatus.OK) return;

            PromptPointResult p2Res = ed.GetPoint(new PromptPointOptions("\n指定剖切线终点: ")
            {
                UseBasePoint = true,
                BasePoint = p1Res.Value
            });
            if (p2Res.Status != PromptStatus.OK) return;

            if (p1Res.Value.DistanceTo(p2Res.Value) < 10.0)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 剖切线过短，请重新指定两点。\n");
                return;
            }

            PromptPointResult insRes = ed.GetPoint("\n指定切面二维图纸放置点: ");
            if (insRes.Status != PromptStatus.OK) return;

            int segCount;
            using (DocumentLock dl = doc.LockDocument())
            {
                segCount = SteelHlrDrawingService.GenerateSectionCutDrawing(
                    db, ids, p1Res.Value, p2Res.Value, insRes.Value, sectionLabel);
            }

            ed.Regen();
            if (segCount > 0)
                ed.WriteMessage($"\n[SteelStructureSuite] 已生成 {sectionLabel}-{sectionLabel} 两点切面二维图纸（剖切符号块 SS_SECTION_MARK，提取 {segCount} 组真实剖切轮廓）。\n");
            else
                ed.WriteMessage("\n[SteelStructureSuite] 所选剖切线未与选定三维实体相交，未生成剖面轮廓。\n");
        }

        [CommandMethod("SS_LINE2STEEL", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertLinesToSteelMembers()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                var candidateIds = new List<ObjectId>();
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                {
                    candidateIds.AddRange(implied.Value.GetObjectIds());
                }
                else
                {
                    PromptSelectionOptions pso = new PromptSelectionOptions
                    {
                        MessageForAdding = "\n请框选要转换为参数化型钢的 CAD 直线/多段线（其余图元自动过滤）: "
                    };
                    TypedValue[] filterVals =
                    {
                        new TypedValue((int)DxfCode.Operator, "<OR"),
                        new TypedValue((int)DxfCode.Start, "LINE"),
                        new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
                        new TypedValue((int)DxfCode.Operator, "OR>")
                    };
                    PromptSelectionResult psr = ed.GetSelection(pso, new SelectionFilter(filterVals));
                    if (psr.Status != PromptStatus.OK || psr.Value == null) return;
                    candidateIds.AddRange(psr.Value.GetObjectIds());
                }

                var segments = new List<ConvertedLinearSegment>();
                var sourceLineIds = new List<ObjectId>();
                int skippedCount = 0;
                int sourceId = 0;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in candidateIds.Distinct())
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;

                        int beforeCount = segments.Count;
                        int currentSourceId = sourceId++;
                        if (ent is Line line)
                        {
                            if (line.StartPoint.DistanceTo(line.EndPoint) >= 10.0)
                            {
                                segments.Add(new ConvertedLinearSegment
                                {
                                    Start = line.StartPoint,
                                    End = line.EndPoint,
                                    SourceId = currentSourceId
                                });
                            }
                        }
                        else if (ent is Polyline polyline && polyline.NumberOfVertices >= 2)
                        {
                            int vertexCount = polyline.NumberOfVertices;
                            int segmentCount = polyline.Closed ? vertexCount : vertexCount - 1;
                            bool hasGapOrArc = false;
                            var polyRuns = new List<List<ConvertedLinearSegment>>();
                            List<ConvertedLinearSegment> currentRun = null;

                            for (int i = 0; i < segmentCount; i++)
                            {
                                if (Math.Abs(polyline.GetBulgeAt(i)) > 1e-4)
                                {
                                    // 含圆弧 bulge 的子段不强行拉直为弦，并在此处断开子链避免跨弧误补转角
                                    hasGapOrArc = true;
                                    skippedCount++;
                                    currentRun = null;
                                    continue;
                                }

                                Point2d a = polyline.GetPoint2dAt(i);
                                Point2d b = polyline.GetPoint2dAt((i + 1) % vertexCount);
                                Point3d pa = new Point3d(a.X, a.Y, polyline.Elevation);
                                Point3d pb = new Point3d(b.X, b.Y, polyline.Elevation);
                                if (pa.DistanceTo(pb) < 10.0)
                                {
                                    hasGapOrArc = true;
                                    currentRun = null;
                                    continue;
                                }

                                if (currentRun == null)
                                {
                                    currentRun = new List<ConvertedLinearSegment>();
                                    polyRuns.Add(currentRun);
                                }
                                currentRun.Add(new ConvertedLinearSegment
                                {
                                    Start = pa,
                                    End = pb,
                                    SourceId = currentSourceId,
                                    FromPolyline = true,
                                    SourceClosed = false
                                });
                            }

                            for (int r = 0; r < polyRuns.Count; r++)
                            {
                                int runSourceId = r == 0 ? currentSourceId : sourceId++;
                                bool runClosed = polyline.Closed && !hasGapOrArc && polyRuns.Count == 1 && polyRuns[r].Count >= 3;
                                foreach (ConvertedLinearSegment sItem in polyRuns[r])
                                {
                                    sItem.SourceId = runSourceId;
                                    sItem.SourceClosed = runClosed;
                                    segments.Add(sItem);
                                }
                            }
                        }
                        else
                        {
                            skippedCount++;
                        }

                        if (segments.Count > beforeCount)
                            sourceLineIds.Add(id);
                    }
                    tr.Commit();
                }

                if (segments.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未识别到有效直线/多段线（单段长度需 >= 10mm）；圆弧与圆已过滤。\n");
                    return;
                }

                int colCount = 0, beamCount = 0, braceCount = 0;
                foreach (var seg in segments)
                {
                    double dx = seg.End.X - seg.Start.X;
                    double dy = seg.End.Y - seg.Start.Y;
                    double dz = seg.End.Z - seg.Start.Z;
                    double horiz = Math.Sqrt(dx * dx + dy * dy);
                    if (horiz < 20.0 && Math.Abs(dz) >= 50.0) colCount++;
                    else if (Math.Abs(dz) <= 20.0) beamCount++;
                    else braceCount++;
                }

                var win = new LineToSteelWindow(segments.Count, colCount, beamCount, braceCount, 0);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                string groupId = win.AutoGroupAsAssembly ? Guid.NewGuid().ToString("N") : string.Empty;
                string groupName = win.AutoGroupAsAssembly ? AssemblyGroupService.SuggestNextGroupName(db) : string.Empty;

                int createdCount = 0;
                using (DocumentLock dl = doc.LockDocument())
                {
                    var createdColumns = new List<SteelStructureParams>();
                    var polylineChains = new SortedDictionary<int, ConvertedLinearChain>();
                    var freeLinearSegments = new List<ConvertedLinearSegment>();

                    foreach (var seg in segments)
                    {
                        Point3d p0 = seg.Start;
                        Point3d p1 = seg.End;
                        double dx = p1.X - p0.X;
                        double dy = p1.Y - p0.Y;
                        double dz = p1.Z - p0.Z;
                        double horiz = Math.Sqrt(dx * dx + dy * dy);

                        SteelStructureParams item;
                        if (horiz < 20.0 && Math.Abs(dz) >= 50.0)
                        {
                            // 竖向直线 -> 型钢立柱（从较低端向上）
                            Point3d bottomPt = p0.Z <= p1.Z ? p0 : p1;
                            item = CreateDefaultParamsForType(ParametricStructureType.SteelColumn);
                            item.Origin = bottomPt;
                            item.Height = Math.Round(Math.Max(200.0, Math.Abs(dz)), 1);
                            item.ColumnSection = win.ColumnSection;
                            item.BeamSection = win.ColumnSection;
                            item.Material = win.Material;
                            item.SectionOrientation = win.SectionOrientation;
                            // 竖向立柱不适用水平梁的左/右基线偏置，统一保持中心对齐以防写入误导性 XData
                            item.PlanAlign = PlanBaselineAlignment.Center;
                            createdColumns.Add(item);
                        }
                        else
                        {
                            // 水平横杆或斜向支撑 -> 直线型钢
                            bool isBeam = Math.Abs(dz) <= 20.0;
                            string sec = isBeam ? win.BeamSection : win.BraceSection;
                            item = CreateDefaultParamsForType(ParametricStructureType.LinearSteelMember);
                            item.Origin = p0;
                            item.Span = Math.Round(Math.Max(50.0, horiz), 1);
                            item.RotationRad = Math.Atan2(dy, dx);
                            item.EndPointOffsetZ = Math.Round(dz, 1);
                            item.ColumnSection = sec;
                            item.BeamSection = sec;
                            item.Material = win.Material;
                            item.SectionAlign = win.SectionAlign;
                            item.SectionOrientation = win.SectionOrientation;
                            item.PlanAlign = win.PlanAlign;

                            if (seg.FromPolyline)
                            {
                                if (!polylineChains.TryGetValue(seg.SourceId, out ConvertedLinearChain chain))
                                {
                                    chain = new ConvertedLinearChain();
                                    polylineChains[seg.SourceId] = chain;
                                }
                                chain.Segments.Add(item);
                                chain.IsClosed = seg.SourceClosed;
                            }
                            else
                            {
                                seg.Params = item;
                                freeLinearSegments.Add(seg);
                            }
                        }

                        if (win.AutoGroupAsAssembly)
                        {
                            item.AssemblyGroupId = groupId;
                            item.AssemblyGroupName = groupName;
                        }
                    }

                    var columnEndpoints = new List<Point3d>(createdColumns.Count * 2);
                    foreach (SteelStructureParams col in createdColumns)
                    {
                        columnEndpoints.Add(col.Origin);
                        columnEndpoints.Add(new Point3d(col.Origin.X, col.Origin.Y, col.Origin.Z + col.Height));
                    }

                    var linearChains = new List<ConvertedLinearChain>(polylineChains.Values);
                    linearChains.AddRange(BuildConnectedLinearChains(freeLinearSegments, columnEndpoints));

                    CornerJointSettings cornerCfg = UserSettings.GetCornerJointSettings();
                    var cornerArcs = new List<SteelStructureParams>();
                    foreach (ConvertedLinearChain chain in linearChains)
                    {
                        cornerArcs.AddRange(SteelJointService.ApplyChainCornerJoints(
                            chain.Segments, chain.IsClosed, cornerCfg, blockedVertices: columnEndpoints));
                    }

                    var finalItems = new List<SteelStructureParams>();
                    finalItems.AddRange(createdColumns);
                    foreach (ConvertedLinearChain chain in linearChains)
                        finalItems.AddRange(chain.Segments);
                    finalItems.AddRange(cornerArcs);

                    foreach (SteelStructureParams item in finalItems)
                    {
                        item.Tag = GetNextAutoTag(item.StructureType);
                        SteelStructureBuilder.AppendToCurrentDatabase(db, item);
                    }
                    createdCount = finalItems.Count;

                    if (win.DeleteSourceLines && sourceLineIds.Count > 0)
                    {
                        using (Transaction tr = db.TransactionManager.StartTransaction())
                        {
                            foreach (ObjectId id in sourceLineIds)
                            {
                                if (id.IsValid && !id.IsErased &&
                                    tr.GetObject(id, OpenMode.ForWrite, false) is Entity ent)
                                {
                                    ent.Erase(true);
                                }
                            }
                            tr.Commit();
                        }
                    }
                }

                ed.Regen();
                string grpNote = win.AutoGroupAsAssembly ? $"，并已自动编组为 [{groupName}]" : string.Empty;
                string skipNote = skippedCount > 0 ? $"；已过滤 {skippedCount} 个非直线图元" : string.Empty;
                int arcCount = Math.Max(0, createdCount - segments.Count);
                string arcNote = arcCount > 0 ? $"，自动生成 {arcCount} 处转角圆弧连接实体" : string.Empty;
                ed.WriteMessage($"\n[SteelStructureSuite] 已将 {segments.Count} 段直线/多段线转换为参数化型钢（立柱 {colCount} / 横杆 {beamCount} / 斜撑 {braceCount}）{arcNote}{grpNote}{skipNote}。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_LINE2STEEL", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_LINE2STEEL 执行异常：{ex.Message}\n");
            }
        }

        private static List<ConvertedLinearChain> BuildConnectedLinearChains(
            List<ConvertedLinearSegment> segments,
            IReadOnlyList<Point3d> blockedVertices = null)
        {
            var result = new List<ConvertedLinearChain>();
            if (segments == null || segments.Count == 0) return result;

            const double joinTolerance = 12.0;

            bool IsCleanCornerVertex(Point3d pt)
            {
                if (blockedVertices != null)
                {
                    for (int b = 0; b < blockedVertices.Count; b++)
                    {
                        if (pt.DistanceTo(blockedVertices[b]) <= joinTolerance)
                            return false;
                    }
                }

                int degree = 0;
                for (int s = 0; s < segments.Count; s++)
                {
                    if (pt.DistanceTo(segments[s].Start) <= joinTolerance) degree++;
                    if (pt.DistanceTo(segments[s].End) <= joinTolerance) degree++;
                    if (degree > 2) return false;
                }
                return degree == 2;
            }

            var pending = new List<ConvertedLinearSegment>(segments);
            while (pending.Count > 0)
            {
                var ordered = new List<ConvertedLinearSegment> { pending[0] };
                pending.RemoveAt(0);
                Point3d head = ordered[0].Start;
                Point3d tail = ordered[0].End;

                bool extended = true;
                while (extended && IsCleanCornerVertex(tail))
                {
                    extended = false;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        ConvertedLinearSegment candidate = pending[i];
                        if (tail.DistanceTo(candidate.Start) <= joinTolerance)
                        {
                            ordered.Add(candidate);
                            tail = candidate.End;
                        }
                        else if (tail.DistanceTo(candidate.End) <= joinTolerance)
                        {
                            ordered.Add(candidate);
                            tail = candidate.Start;
                        }
                        else
                        {
                            continue;
                        }
                        pending.RemoveAt(i);
                        extended = true;
                        break;
                    }
                }

                extended = true;
                while (extended && IsCleanCornerVertex(head))
                {
                    extended = false;
                    for (int i = 0; i < pending.Count; i++)
                    {
                        ConvertedLinearSegment candidate = pending[i];
                        if (head.DistanceTo(candidate.End) <= joinTolerance)
                        {
                            ordered.Insert(0, candidate);
                            head = candidate.Start;
                        }
                        else if (head.DistanceTo(candidate.Start) <= joinTolerance)
                        {
                            ordered.Insert(0, candidate);
                            head = candidate.End;
                        }
                        else
                        {
                            continue;
                        }
                        pending.RemoveAt(i);
                        extended = true;
                        break;
                    }
                }

                var chain = new ConvertedLinearChain
                {
                    IsClosed = ordered.Count >= 3 && head.DistanceTo(tail) <= joinTolerance && IsCleanCornerVertex(head)
                };
                foreach (ConvertedLinearSegment item in ordered)
                {
                    if (item.Params != null)
                        chain.Segments.Add(item.Params);
                }
                if (chain.Segments.Count > 0)
                    result.Add(chain);
            }
            return result;
        }

        [CommandMethod("SS_TRIM_MEMBER", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void TrimIntersectingMembers()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                var dlg = new Views.JointTrimWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(dlg) != true)
                    return;

                JointTrimMode mode = dlg.SelectedMode;
                string promptMsg = (mode == JointTrimMode.BevelEnd || mode == JointTrimMode.HorizontalLevel || mode == JointTrimMode.RestoreFlat)
                    ? "\n请选择需要处理端头的参数化型钢构件（立柱、横杆、斜撑）: "
                    : "\n请框选需要节点切平的参数化构件（至少 2 根相交构件）: ";

                List<ObjectId> selectedIds = CollectParametricObjectIds(ed, db, promptMsg);
                if (selectedIds.Count == 0) return;

                if (mode != JointTrimMode.BevelEnd && mode != JointTrimMode.HorizontalLevel && mode != JointTrimMode.RestoreFlat && selectedIds.Count < 2)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 贴面平切 / 对角斜切 / 自动判定需要至少选择 2 根相交构件。\n");
                    return;
                }

                Point3d bevelRefPt = Point3d.Origin;
                if (mode == JointTrimMode.BevelEnd)
                {
                    PromptPointResult ppr = ed.GetPoint("\n请拾取靠近待斜切端头的参考点: ");
                    if (ppr.Status != PromptStatus.OK) return;
                    bevelRefPt = ppr.Value;
                }

                var items = new List<(ObjectId Id, SteelStructureParams Params, SteelStructureBuilder.SolidMemberPart Part, bool IsPrimary)>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in selectedIds)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Solid3d solid) ||
                            !SteelDataStorage.TryReadParams(solid, out SteelStructureParams p) ||
                            p == null)
                            continue;

                        Matrix3d xf = SteelStructureBuilder.GetPlacementMatrix(p);
                        if (p.StructureType == ParametricStructureType.SteelColumn)
                        {
                            var sec = Services.Catalog.SectionCatalogService.GetByName(p.ColumnSection);
                            double h = Math.Max(p.Height, 200.0);
                            items.Add((id, p, new SteelStructureBuilder.SolidMemberPart
                            {
                                RoleName = "立柱",
                                Section = sec,
                                StartPt = Point3d.Origin.TransformBy(xf),
                                EndPt = new Point3d(0, 0, h).TransformBy(xf)
                            }, true));
                        }
                        else if (p.StructureType == ParametricStructureType.LinearSteelMember)
                        {
                            var sec = Services.Catalog.SectionCatalogService.GetByName(p.ColumnSection);
                            double span = Math.Max(p.Span, 50.0);
                            bool isHorizontalBeam = Math.Abs(p.EndPointOffsetZ) <= 20.0;
                            items.Add((id, p, new SteelStructureBuilder.SolidMemberPart
                            {
                                RoleName = isHorizontalBeam ? "横杆" : "斜撑",
                                Section = sec,
                                StartPt = Point3d.Origin.TransformBy(xf),
                                EndPt = new Point3d(span, 0, p.EndPointOffsetZ).TransformBy(xf)
                            }, isHorizontalBeam));
                        }
                    }
                    tr.Commit();
                }

                if (items.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到可切平的立柱或直线型钢构件。\n");
                    return;
                }

                int trimmedMembers = 0;
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 为所有候选构件克隆工作实体
                    var proxies = new List<SteelStructureBuilder.SolidMemberPart>(items.Count);
                    var targetSolids = new List<Solid3d>(items.Count);
                    var modifiedFlags = new bool[items.Count];

                    for (int i = 0; i < items.Count; i++)
                    {
                        var targetSolid = tr.GetObject(items[i].Id, OpenMode.ForWrite, false) as Solid3d;
                        targetSolids.Add(targetSolid);
                        proxies.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = targetSolid?.Clone() as Solid3d,
                            RoleName = items[i].Part.RoleName,
                            Section = items[i].Part.Section,
                            StartPt = items[i].Part.StartPt,
                            EndPt = items[i].Part.EndPt
                        });
                    }

                    try
                    {
                        if (mode == JointTrimMode.RestoreFlat)
                        {
                            for (int i = 0; i < items.Count; i++)
                            {
                                if (targetSolids[i] == null) continue;
                                if (items[i].Params.TrimRecords == null)
                                    items[i].Params.TrimRecords = new List<MemberTrimRecord>();
                                items[i].Params.TrimRecords.Clear();
                                using (Solid3d flatSolid = SteelStructureBuilder.BuildCombinedSolid(items[i].Params))
                                {
                                    if (flatSolid != null)
                                    {
                                        SteelStructureBuilder.CopySolidKeepingLook(targetSolids[i], flatSolid);
                                        SteelDataStorage.WriteParams(tr, targetSolids[i], items[i].Params);
                                        trimmedMembers++;
                                    }
                                }
                            }
                        }
                        else
                        {
                            var handleHexes = new string[items.Count];
                            for (int i = 0; i < items.Count; i++)
                                handleHexes[i] = targetSolids[i]?.Handle.ToString() ?? string.Empty;

                            void RecordFlush(int secIdx, int priIdx, double embedMm)
                            {
                                if (SteelJointService.TryPlanFlushTrim(proxies[secIdx], proxies[priIdx], embedMm,
                                    out bool trimStart, out Point3d pt, out Vector3d norm, out double extMm))
                                {
                                    items[secIdx].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                    {
                                        ModeInt = (int)JointTrimMode.FlushToPrimary,
                                        TrimStartEnd = trimStart,
                                        TargetHandle = handleHexes[priIdx],
                                        PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                        KeepNormalX = norm.X, KeepNormalY = norm.Y, KeepNormalZ = norm.Z,
                                        WeldGapMm = -embedMm,
                                        ExtendMm = extMm
                                    });
                                    modifiedFlags[secIdx] = true;
                                }
                            }

                            if (mode == JointTrimMode.BevelEnd)
                            {
                                for (int i = 0; i < items.Count; i++)
                                {
                                    if (proxies[i].Solid != null &&
                                        SteelJointService.TryPlanBevelEnd(proxies[i], bevelRefPt, dlg.BevelAngleDeg, dlg.BevelInWebPlane,
                                            out bool trimStart, out Point3d pt, out Vector3d norm, out double extMm))
                                    {
                                        items[i].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                        {
                                            ModeInt = (int)JointTrimMode.BevelEnd,
                                            TrimStartEnd = trimStart,
                                            PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                            KeepNormalX = norm.X, KeepNormalY = norm.Y, KeepNormalZ = norm.Z,
                                            BevelAngleDeg = dlg.BevelAngleDeg,
                                            BevelInWebPlane = dlg.BevelInWebPlane,
                                            ExtendMm = extMm
                                        });
                                        modifiedFlags[i] = true;
                                    }
                                }
                            }
                            else if (mode == JointTrimMode.HorizontalLevel)
                            {
                                for (int i = 0; i < items.Count; i++)
                                {
                                    if (proxies[i].Solid != null &&
                                        SteelJointService.TryPlanHorizontalEnd(proxies[i], dlg.HorizontalBottomEnd, dlg.CustomTargetZ,
                                            out bool trimStart, out Point3d pt, out Vector3d norm, out double extMm))
                                    {
                                        items[i].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                        {
                                            ModeInt = (int)JointTrimMode.HorizontalLevel,
                                            TrimStartEnd = trimStart,
                                            PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                            KeepNormalX = norm.X, KeepNormalY = norm.Y, KeepNormalZ = norm.Z,
                                            TargetZ = dlg.CustomTargetZ,
                                            ExtendMm = extMm
                                        });
                                        modifiedFlags[i] = true;
                                    }
                                }
                            }
                            else if (mode == JointTrimMode.MiterBisector)
                            {
                                for (int i = 0; i < items.Count; i++)
                                {
                                    for (int j = i + 1; j < items.Count; j++)
                                    {
                                        if (proxies[i].Solid == null || proxies[j].Solid == null) continue;
                                        if (SteelJointService.TryPlanMiterPair(proxies[i], proxies[j],
                                            out bool trimStartA, out bool trimStartB, out Point3d pt,
                                            out Vector3d normA, out Vector3d normB, out double extA, out double extB))
                                        {
                                            items[i].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                            {
                                                ModeInt = (int)JointTrimMode.MiterBisector,
                                                TrimStartEnd = trimStartA,
                                                TargetHandle = handleHexes[j],
                                                PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                                KeepNormalX = normA.X, KeepNormalY = normA.Y, KeepNormalZ = normA.Z,
                                                ExtendMm = extA
                                            });
                                            items[j].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                            {
                                                ModeInt = (int)JointTrimMode.MiterBisector,
                                                TrimStartEnd = trimStartB,
                                                TargetHandle = handleHexes[i],
                                                PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                                KeepNormalX = normB.X, KeepNormalY = normB.Y, KeepNormalZ = normB.Z,
                                                ExtendMm = extB
                                            });
                                            modifiedFlags[i] = true;
                                            modifiedFlags[j] = true;
                                        }
                                    }
                                }
                            }
                            else if (mode == JointTrimMode.FlushToPrimary)
                            {
                                double embedMm = -dlg.WeldGapMm;
                                for (int i = 0; i < items.Count; i++)
                                {
                                    if (proxies[i].Solid == null || items[i].Part.RoleName == "立柱") continue;
                                    for (int pIdx = 0; pIdx < items.Count; pIdx++)
                                    {
                                        if (pIdx == i || !items[pIdx].IsPrimary) continue;
                                        if (items[i].Part.RoleName == "横杆" && items[pIdx].Part.RoleName == "横杆")
                                        {
                                            if (pIdx > i && SteelJointService.TryResolveBeamTJointRoles(proxies[i], proxies[pIdx], out int priLocal, out int secLocal))
                                            {
                                                RecordFlush(secLocal == 0 ? i : pIdx, priLocal == 0 ? i : pIdx, embedMm);
                                            }
                                            continue;
                                        }
                                        RecordFlush(i, pIdx, embedMm);
                                    }
                                }
                            }
                            else // JointTrimMode.Auto
                            {
                                // 1) 主从贴面平切（含主次梁 T 型）
                                for (int i = 0; i < items.Count; i++)
                                {
                                    if (proxies[i].Solid == null || items[i].Part.RoleName == "立柱") continue;
                                    for (int pIdx = 0; pIdx < items.Count; pIdx++)
                                    {
                                        if (pIdx == i || !items[pIdx].IsPrimary) continue;
                                        if (items[i].Part.RoleName == "横杆" && items[pIdx].Part.RoleName == "横杆")
                                        {
                                            if (pIdx > i && SteelJointService.TryResolveBeamTJointRoles(proxies[i], proxies[pIdx], out int priLocal, out int secLocal))
                                            {
                                                RecordFlush(secLocal == 0 ? i : pIdx, priLocal == 0 ? i : pIdx, 0.0);
                                            }
                                            continue;
                                        }
                                        RecordFlush(i, pIdx, 0.0);
                                    }
                                }
                                // 2) 同级构件转角/斜交对角斜切（跳过已做 T 型贴面平切的横杆）
                                for (int i = 0; i < items.Count; i++)
                                {
                                    for (int j = i + 1; j < items.Count; j++)
                                    {
                                        if (proxies[i].Solid == null || proxies[j].Solid == null) continue;
                                        if (items[i].Part.RoleName != items[j].Part.RoleName) continue;
                                        if (items[i].Part.RoleName == "立柱") continue;
                                        if (items[i].Part.RoleName == "横杆" &&
                                            SteelJointService.TryResolveBeamTJointRoles(proxies[i], proxies[j], out _, out _))
                                            continue;

                                        if (SteelJointService.TryPlanMiterPair(proxies[i], proxies[j],
                                            out bool trimStartA, out bool trimStartB, out Point3d pt,
                                            out Vector3d normA, out Vector3d normB, out double extA, out double extB))
                                        {
                                            items[i].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                            {
                                                ModeInt = (int)JointTrimMode.MiterBisector,
                                                TrimStartEnd = trimStartA,
                                                TargetHandle = handleHexes[j],
                                                PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                                KeepNormalX = normA.X, KeepNormalY = normA.Y, KeepNormalZ = normA.Z,
                                                ExtendMm = extA
                                            });
                                            items[j].Params.SetTrimRecordForEnd(new MemberTrimRecord
                                            {
                                                ModeInt = (int)JointTrimMode.MiterBisector,
                                                TrimStartEnd = trimStartB,
                                                TargetHandle = handleHexes[i],
                                                PlanePointX = pt.X, PlanePointY = pt.Y, PlanePointZ = pt.Z,
                                                KeepNormalX = normB.X, KeepNormalY = normB.Y, KeepNormalZ = normB.Z,
                                                ExtendMm = extB
                                            });
                                            modifiedFlags[i] = true;
                                            modifiedFlags[j] = true;
                                        }
                                    }
                                }
                            }

                            for (int i = 0; i < items.Count; i++)
                            {
                                if (modifiedFlags[i] && targetSolids[i] != null)
                                {
                                    if (SteelJointService.ApplyPersistedTrims(db, targetSolids[i], items[i].Params, tr))
                                    {
                                        SteelDataStorage.WriteParams(tr, targetSolids[i], items[i].Params);
                                        trimmedMembers++;
                                    }
                                }
                            }
                        }
                    }
                    finally
                    {
                        foreach (var p in proxies)
                            p.Solid?.Dispose();
                    }

                    tr.Commit();
                }

                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite] 节点切平完成（模式：{mode}）：共修剪 {trimmedMembers} 根构件。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_TRIM_MEMBER", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_TRIM_MEMBER 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_BATCHDRAW", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void BatchGenerateDetailDrawings()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;

                List<SteelStructureParams> picked = CollectParametricStructures(
                    ed, doc.Database, promptSelection: true,
                    promptMessage: "\n请框选多个要批量出图的钢结构构件或组合体: ");
                if (picked == null || picked.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，批量出图已取消。\n");
                    return;
                }

                var plan = BatchDrawingPlan.Build(picked, reuseIdentical: true);
                ed.WriteMessage($"\n[SteelStructureSuite] 已选 {plan.TotalStructureCount} 个构件，" +
                                $"{plan.SheetCount} 种规格" +
                                (plan.SavedSheetCount > 0 ? $"（复用省下 {plan.SavedSheetCount} 张图）" : string.Empty) + "\n");

                var win = new BatchDrawingWindow(picked);
                UserSettings.ShowModalWindowOnAutoCad(win);

                if (win.Result != null)
                {
                    ed.WriteMessage($"\n[SteelStructureSuite] 批量出图结束：{win.Result.SheetCount} 张图" +
                                    (win.Result.Cancelled ? "（已取消）" : string.Empty) + "\n");
                    if (!string.IsNullOrEmpty(win.Result.OutputPath))
                        ed.WriteMessage($"  输出：{win.Result.OutputPath}\n");
                    foreach (string w in win.Result.Warnings)
                        ed.WriteMessage("  警告：" + w + "\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_BATCHDRAW", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_BATCHDRAW 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_SETTINGS", CommandFlags.Modal)]
        public void OpenCadDisplaySettings()
        {
            try
            {
                var win = new CadSettingsWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(win) == true)
                {
                    Document doc = Application.DocumentManager.MdiActiveDocument;
                    doc?.Editor.WriteMessage("\n[SteelStructureSuite] 图层、文字与标注样式设置已保存，新建构件或出图时生效。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SETTINGS", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SETTINGS 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_CONNECT_SETTINGS", CommandFlags.Modal)]
        public void OpenConnectionSettings()
        {
            try
            {
                var win = new ConnectionSettingsWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(win) == true)
                {
                    Document doc = Application.DocumentManager.MdiActiveDocument;
                    doc?.Editor.WriteMessage("\n[SteelStructureSuite] 自动连接设置已保存，连续绘制与转角连接时立即生效。\n");
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_CONNECT_SETTINGS", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_CONNECT_SETTINGS 执行异常：{ex.Message}\n");
            }
        }

        // ==================== 区域组合构件 ====================

        [CommandMethod("SS_ZONE_PLATFORM", CommandFlags.Modal)]
        public void CreateZonePlatformAssembly() => RunCommandSafely("SS_ZONE_PLATFORM", () => CreateStructureInteractive(ParametricStructureType.PlatformAssembly, lockType: true));

        [CommandMethod("SS_ZONE_COLROW", CommandFlags.Modal)]
        public void CreateZoneColumnRowAssembly() => RunCommandSafely("SS_ZONE_COLROW", () => CreateStructureInteractive(ParametricStructureType.ColumnRowAssembly, lockType: true));

        [CommandMethod("SS_ZONE_PIPERACK", CommandFlags.Modal)]
        public void CreateZonePipeRackAssembly() => RunCommandSafely("SS_ZONE_PIPERACK", () => CreateStructureInteractive(ParametricStructureType.PipeRackAssembly, lockType: true));

        [CommandMethod("SS_ZONE_STAIR", CommandFlags.Modal)]
        public void CreateZoneStairAssembly() => RunCommandSafely("SS_ZONE_STAIR", () => CreateStructureInteractive(ParametricStructureType.StairAssembly, lockType: true));

        [CommandMethod("SS_ZONE_HALL", CommandFlags.Modal)]
        public void CreateZonePortalHallAssembly() => RunCommandSafely("SS_ZONE_HALL", () => CreateStructureInteractive(ParametricStructureType.PortalHallAssembly, lockType: true));

        [CommandMethod("SS_ZONE_WALKWAY", CommandFlags.Modal)]
        public void CreateZoneWalkwayBridgeAssembly() => RunCommandSafely("SS_ZONE_WALKWAY", () => CreateStructureInteractive(ParametricStructureType.WalkwayBridgeAssembly, lockType: true));

        [CommandMethod("SS_ZONE_EQFRAME", CommandFlags.Modal)]
        public void CreateZoneEquipmentFrameAssembly() => RunCommandSafely("SS_ZONE_EQFRAME", () => CreateStructureInteractive(ParametricStructureType.EquipmentFrameAssembly, lockType: true));

        [CommandMethod("SS_ZONE_CANOPY", CommandFlags.Modal)]
        public void CreateZoneCanopyAssembly() => RunCommandSafely("SS_ZONE_CANOPY", () => CreateStructureInteractive(ParametricStructureType.CanopyAssembly, lockType: true));

        // ==================== 参数模板 ====================

        [CommandMethod("SS_TEMPLATES", CommandFlags.Modal)]
        public void OpenTemplateManager()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                var win = new TemplateManagerWindow();
                UserSettings.ShowModalWindowOnAutoCad(win);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_TEMPLATES", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_TEMPLATES 执行异常：{ex.Message}\n");
            }
        }

        [CommandMethod("SS_ASSEMBLY_LIBRARY", CommandFlags.Modal)]
        public void OpenAssemblyLibrary()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                var win = new AssemblyLibraryWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(win) == true && win.SelectedAssemblyTemplateToPlace != null)
                {
                    PlaceAssemblyTemplateInteractive(doc, win.SelectedAssemblyTemplateToPlace);
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_ASSEMBLY_LIBRARY", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_ASSEMBLY_LIBRARY 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>
        /// 执行 Jig 拖拽并持续响应关键字输入（如 R 旋转 90°、E/H/Z/A/L/U 等），
        /// 避免 AutoCAD 在收到 PromptStatus.Keyword 后直接结束拖拽。
        /// </summary>
        private static PromptResult DragWithKeywords(Editor ed, Jig jig)
        {
            while (true)
            {
                PromptResult res = ed.Drag(jig);
                if (res.Status != PromptStatus.Keyword)
                    return res;
            }
        }

        private static void PlaceAssemblyTemplateInteractive(Document doc, AssemblyTemplate tpl)
        {
            if (doc == null || tpl == null || tpl.Members == null || tpl.Members.Count == 0) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            var jig = new AssemblyPlacementJig(tpl);
            PromptResult jr = DragWithKeywords(ed, jig);
            if (jr.Status != PromptStatus.OK) return;

            List<SteelStructureParams> placedList = jig.BuildPlacedMembers();
            if (placedList.Count == 0) return;

            string newGroupId = Guid.NewGuid().ToString("N");
            string newGroupName = AssemblyGroupService.SuggestNextGroupName(db);

            using (DocumentLock dl = doc.LockDocument())
            {
                foreach (SteelStructureParams m in placedList)
                {
                    m.Tag = GetNextAutoTag(m.StructureType);
                    m.AssemblyGroupId = newGroupId;
                    m.AssemblyGroupName = newGroupName;
                    SteelStructureBuilder.AppendToCurrentDatabase(db, m);
                    _tagSeq++;
                }
            }

            ed.Regen();
            ed.WriteMessage($"\n[SteelStructureSuite] 已放置组合体模板 [{tpl.Name}]，生成组合体 [{newGroupName}]（共 {placedList.Count} 根构件）。\n");
        }

        [CommandMethod("SS_SAVETEMPLATE", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void SaveSelectedAsTemplate()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;
                Editor ed = doc.Editor;
                Database db = doc.Database;

                SteelStructureParams picked = PickSingleStructure(ed, db);
                if (picked == null)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未选择到有效的参数化钢结构，已取消。\n");
                    return;
                }

                if (picked.HasAssemblyGroup)
                {
                    List<SteelStructureParams> members = AssemblyGroupService.CollectGroupMembers(db, picked.AssemblyGroupId);
                    if (members.Count > 0)
                    {
                        PromptStringOptions pso = new PromptStringOptions($"\n检测到组合体 [{picked.AssemblyGroupName}]（{members.Count}件），请输入组合名称 <{picked.AssemblyGroupName}>: ")
                        {
                            AllowSpaces = true,
                            DefaultValue = picked.AssemblyGroupName,
                            UseDefaultValue = true
                        };
                        PromptResult pr = ed.GetString(pso);
                        if (pr.Status != PromptStatus.OK) return;

                        string tplName = string.IsNullOrWhiteSpace(pr.StringResult) ? picked.AssemblyGroupName : pr.StringResult.Trim();
                        AssemblyTemplate tpl = AssemblyTemplate.CreateFromStructures(tplName, $"源自组合体 {picked.AssemblyGroupName}", members);
                        if (tpl != null)
                        {
                            AssemblyTemplateStore.SaveOrUpdate(tpl);
                            ed.WriteMessage($"\n[SteelStructureSuite] 已存入组合库：[{tpl.Name}]（共 {members.Count} 件），可在「组合库」（SS_ASSEMBLY_LIBRARY）中查看与跨图放置。\n");
                        }
                        return;
                    }
                }

                // 单根模式：直接进编辑窗口，模板名称/备注在窗口内就地填
                var win = new StructureEditWindow(picked, isEditMode: true, lockStructureType: true)
                {
                    StartInTemplateSaveMode = true
                };
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

                ed.WriteMessage("\n[SteelStructureSuite] 模板操作完成。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SAVETEMPLATE", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SAVETEMPLATE 执行异常：{ex.Message}\n");
            }
        }

        /// <summary>拾取单个参数化钢结构（优先用预选集中的唯一构件）。</summary>
        private static SteelStructureParams PickSingleStructure(Editor ed, Database db)
        {
            List<SteelStructureParams> implied = CollectParametricStructures(ed, db, promptSelection: false);
            if (implied.Count == 1) return implied[0];
            if (implied.Count > 1)
                ed.WriteMessage("\n[SteelStructureSuite] 已忽略多选，请只选一个构件。\n");

            for (int attempt = 0; attempt < 3; attempt++)
            {
                string prompt = attempt == 0
                    ? "\n请单击一个参数化钢结构: "
                    : "\n该对象不是带参数的钢结构，请重新单击: ";
                PromptEntityResult per = ed.GetEntity(prompt);
                if (per.Status != PromptStatus.OK) return null;

                SteelStructureParams found = ReadStructureParams(db, per.ObjectId);
                if (found != null) return found;
            }
            return null;
        }

        [CommandMethod("SS_DRAWCFG", CommandFlags.Modal)]
        public void ConfigureDrawingSettings()
        {
            try
            {
                Document doc = Application.DocumentManager.MdiActiveDocument;
                if (doc == null) return;

                List<SteelStructureParams> picked = CollectParametricStructures(doc.Editor, doc.Database, promptSelection: false);
                SteelStructureParams header = picked.Count > 0 ? picked[0].Clone() : new SteelStructureParams();
                var cfgWin = new DrawingConfigWindow(header);
                UserSettings.ShowModalWindowOnAutoCad(cfgWin);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_DRAWCFG", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_DRAWCFG 执行异常：{ex.Message}\n");
            }
        }

        private static SteelStructureParams ReadStructureParams(Database db, ObjectId id)
        {
            if (!id.IsValid || id.IsErased) return null;
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams data))
                    {
                        return data;
                    }
                    tr.Commit();
                }
            }
            catch
            {
            }
            return null;
        }

        private static List<SteelStructureParams> CollectParametricStructures(
            Editor ed,
            Database db,
            bool promptSelection = true,
            string promptMessage = "\n请框选要批量出图的钢结构构件或组合体: ")
        {
            var ids = new List<ObjectId>();
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                ids.AddRange(implied.Value.GetObjectIds());

            List<SteelStructureParams> Read(IEnumerable<ObjectId> source)
            {
                var found = new List<SteelStructureParams>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in source)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams data))
                        {
                            found.Add(data);
                        }
                    }
                    tr.Commit();
                }
                return found;
            }

            List<SteelStructureParams> picked = Read(ids);
            if (picked.Count > 0) return picked;
            if (!promptSelection) return picked;

            PromptSelectionOptions pso = new PromptSelectionOptions
            {
                MessageForAdding = promptMessage
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status != PromptStatus.OK || psr.Value == null) return picked;
            return Read(psr.Value.GetObjectIds());
        }


        private static List<ObjectId> CollectExplodableObjectIds(Editor ed, Database db, string promptMessage)
        {
            var candidateIds = new List<ObjectId>();

            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                candidateIds.AddRange(implied.Value.GetObjectIds());

            List<ObjectId> FilterExplodable(IEnumerable<ObjectId> source)
            {
                var filtered = new List<ObjectId>();
                var seen = new HashSet<ObjectId>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in source)
                    {
                        if (!id.IsValid || id.IsErased || !seen.Add(id)) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent)
                        {
                            if ((SteelDataStorage.TryReadParams(ent, out SteelStructureParams data) && data != null) ||
                                Extended3DSolidBuilders.TryReadExtendedComponentMeta(ent, out _, out _, out _))
                            {
                                filtered.Add(id);
                            }
                        }
                    }
                    tr.Commit();
                }
                return filtered;
            }

            List<ObjectId> validIds = FilterExplodable(candidateIds);
            if (validIds.Count > 0) return validIds;

            PromptSelectionOptions pso = new PromptSelectionOptions
            {
                MessageForAdding = promptMessage
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status != PromptStatus.OK || psr.Value == null) return validIds;
            return FilterExplodable(psr.Value.GetObjectIds());
        }

        private static List<ObjectId> CollectParametricObjectIds(Editor ed, Database db, string promptMessage)
        {
            var validIds = new List<ObjectId>();
            var candidateIds = new List<ObjectId>();

            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                candidateIds.AddRange(implied.Value.GetObjectIds());

            List<ObjectId> FilterParametric(IEnumerable<ObjectId> source)
            {
                var filtered = new List<ObjectId>();
                var seen = new HashSet<ObjectId>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in source)
                    {
                        if (!id.IsValid || id.IsErased || !seen.Add(id)) continue;
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams data) &&
                            data != null)
                        {
                            filtered.Add(id);
                        }
                    }
                    tr.Commit();
                }
                return filtered;
            }

            validIds = FilterParametric(candidateIds);
            if (validIds.Count > 0) return validIds;

            PromptSelectionOptions pso = new PromptSelectionOptions
            {
                MessageForAdding = promptMessage
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status != PromptStatus.OK || psr.Value == null) return validIds;
            return FilterParametric(psr.Value.GetObjectIds());
        }

        private static List<SteelStructureParams> ExpandStructuresWithAssemblyGroups(
            Database db,
            IList<ObjectId> selectedIds,
            out string groupName,
            out int explicitSelectedCount)
        {
            groupName = null;
            explicitSelectedCount = selectedIds?.Count ?? 0;
            var result = new List<SteelStructureParams>();
            if (db == null || selectedIds == null || selectedIds.Count == 0) return result;

            var selectedSet = new HashSet<ObjectId>(selectedIds.Where(id => id.IsValid && !id.IsErased));
            var groupIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var groupNames = new List<string>();

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in selectedSet)
                {
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null &&
                        !string.IsNullOrWhiteSpace(p.AssemblyGroupId))
                    {
                        if (groupIds.Add(p.AssemblyGroupId))
                        {
                            string gn = string.IsNullOrWhiteSpace(p.AssemblyGroupName) ? "ZH-001" : p.AssemblyGroupName.Trim();
                            groupNames.Add(gn);
                        }
                    }
                }

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);

                foreach (ObjectId id in ms)
                {
                    if (!id.IsValid || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                        SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) &&
                        p != null)
                    {
                        bool inSelected = selectedSet.Contains(id);
                        bool inMatchedGroup = !string.IsNullOrWhiteSpace(p.AssemblyGroupId) &&
                                              groupIds.Contains(p.AssemblyGroupId);
                        if (inSelected || inMatchedGroup)
                        {
                            result.Add(p);
                        }
                    }
                }
                tr.Commit();
            }

            if (groupNames.Count == 1 && result.Count > 1 &&
                result.All(x => !string.IsNullOrWhiteSpace(x.AssemblyGroupId) &&
                                string.Equals(x.AssemblyGroupId, groupIds.First(), StringComparison.OrdinalIgnoreCase)))
            {
                groupName = groupNames[0];
            }

            return result;
        }

        /// <summary>统一参数化构件库：树形行业分类 + 常用收藏 + 真实三维预览，选定后进入参数面板。</summary>
        [CommandMethod("SS_PARAM_CATALOG", CommandFlags.Modal)]
        public void OpenParametricCatalog() => RunCommandSafely("SS_PARAM_CATALOG", () => OpenCatalogForGroup(null));

        [CommandMethod("SS_CAT_STEEL", CommandFlags.Modal)]
        public void OpenCatalogSteel() => RunCommandSafely("SS_CAT_STEEL", () => OpenCatalogForGroup("GRP_STEEL_DRAW"));

        [CommandMethod("SS_CAT_FRAME", CommandFlags.Modal)]
        public void OpenCatalogFrame() => RunCommandSafely("SS_CAT_FRAME", () => OpenCatalogForGroup("GRP_FRAMES_TRUSSES"));

        [CommandMethod("SS_CAT_PLATFORM", CommandFlags.Modal)]
        public void OpenCatalogPlatform() => RunCommandSafely("SS_CAT_PLATFORM", () => OpenCatalogForGroup("GRP_PLATFORMS_STAIRS"));

        [CommandMethod("SS_CAT_PIPE", CommandFlags.Modal)]
        public void OpenCatalogPipe() => RunCommandSafely("SS_CAT_PIPE", () => OpenCatalogForGroup("GRP_PIPE_SUPPORTS"));

        [CommandMethod("SS_CAT_CHEM", CommandFlags.Modal)]
        public void OpenCatalogChem() => RunCommandSafely("SS_CAT_CHEM", () => OpenCatalogForGroup("GRP_CHEMICAL_EQUIP"));

        [CommandMethod("SS_CAT_POWER", CommandFlags.Modal)]
        public void OpenCatalogPower() => RunCommandSafely("SS_CAT_POWER", () => OpenCatalogForGroup("GRP_POWER_METALLURGY"));

        [CommandMethod("SS_CAT_SPECIAL", CommandFlags.Modal)]
        public void OpenCatalogSpecial() => RunCommandSafely("SS_CAT_SPECIAL", () => OpenCatalogForGroup("GRP_SPECIAL_INDUSTRIAL"));

        [CommandMethod("SS_CAT_ZONE", CommandFlags.Modal)]
        public void OpenCatalogZone() => RunCommandSafely("SS_CAT_ZONE", () => OpenCatalogForGroup("GRP_ZONE_ASSEMBLIES"));

        [CommandMethod("SS_CATALOG_MODAL", CommandFlags.Modal)]
        public void OpenParametricCatalogModal()
        {
            try
            {
                var catalog = new ParametricCatalogWindow(null);
                if (UserSettings.ShowModalWindowOnAutoCad(catalog) != true) return;

                if (catalog.SelectedStructureType.HasValue)
                {
                    CreateStructureInteractive(catalog.SelectedStructureType.Value, lockType: true);
                }
                else if (!string.IsNullOrWhiteSpace(catalog.SelectedCommandName))
                {
                    Document doc = Application.DocumentManager.MdiActiveDocument;
                    doc?.SendStringToExecute(catalog.SelectedCommandName.Trim() + " ", true, false, true);
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_CATALOG_MODAL", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage($"\n[SteelStructureSuite] 命令 SS_CATALOG_MODAL 执行异常：{ex.Message}\n");
            }
        }

        private static void OpenCatalogForGroup(string groupId)
        {
            var catalog = new ParametricCatalogWindow(groupId);
            if (UserSettings.ShowModalWindowOnAutoCad(catalog) != true) return;

            if (catalog.SelectedStructureType.HasValue)
            {
                // 已在构件库中选定具体构件，进入参数面板时隐藏左侧冗余类型列表
                CreateStructureInteractive(catalog.SelectedStructureType.Value, lockType: true);
            }
            else if (!string.IsNullOrWhiteSpace(catalog.SelectedCommandName))
            {
                Application.DocumentManager.MdiActiveDocument?.SendStringToExecute(
                    catalog.SelectedCommandName + " ", true, false, true);
            }
        }

        /// <summary>零弹窗重复上次放置的构件类型与参数，直接进入连续放置循环。</summary>
        [CommandMethod("SS_REPEAT_LAST", CommandFlags.Modal)]
        public void RepeatLastStructurePlacement() => RunCommandSafely("SS_REPEAT_LAST", ExecuteRepeatLastPlacement);

        private static void ExecuteRepeatLastPlacement()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            string lastTypeName = PlacementMemoryStore.LastTypeName;
            if (string.IsNullOrWhiteSpace(lastTypeName))
                lastTypeName = UserSettings.GetLastPlacementType();

            if (string.IsNullOrWhiteSpace(lastTypeName) ||
                !Enum.TryParse(lastTypeName, true, out ParametricStructureType lastType) ||
                !Enum.IsDefined(typeof(ParametricStructureType), lastType))
            {
                ed.WriteMessage("\n[SteelStructureSuite] 尚未放置过构件，请先使用任意建模命令。\n");
                return;
            }

            SteelStructureParams initParams = CreateDefaultParamsForType(lastType);
            ApplySavedPlacementMemory(initParams, out bool savedUseTwoPoint, out bool savedPlaceZoneAsIndependent);

            bool useCurvePick = initParams.RequiresPickedCurve;
            bool useLinearDraw = !useCurvePick && savedUseTwoPoint && initParams.SupportsTwoPointDraw;
            bool placeZoneAsIndependent = savedPlaceZoneAsIndependent && initParams.IsZoneAssembly;

            ed.WriteMessage($"\n[SteelStructureSuite] 重复上次构件 [{initParams.StructureTypeDisplayName}]，已加载记忆参数，直接进入连续放置（S 设置 / U 撤销 / ESC 退出）。\n");
            RunContinuousPlacementLoop(
                doc,
                initParams,
                lockType: false,
                continuousMode: true,
                useLinearDraw: useLinearDraw,
                useCurvePick: useCurvePick,
                placeZoneAsIndependent: placeZoneAsIndependent);
        }

        private static void CreateStructureInteractive(ParametricStructureType defaultType, bool lockType = true)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            ParametricStructureType effectiveType = defaultType;
            if (!lockType)
            {
                string rememberedType = PlacementMemoryStore.LastTypeName;
                if (string.IsNullOrWhiteSpace(rememberedType))
                    rememberedType = UserSettings.GetLastPlacementType();

                if (!string.IsNullOrWhiteSpace(rememberedType) &&
                    Enum.TryParse(rememberedType, true, out ParametricStructureType parsedType) &&
                    Enum.IsDefined(typeof(ParametricStructureType), parsedType))
                {
                    effectiveType = parsedType;
                }
            }

            SteelStructureParams initParams = CreateDefaultParamsForType(effectiveType);
            ApplySavedPlacementMemory(initParams, out _, out _);

            var win = new StructureEditWindow(initParams, isEditMode: false, lockStructureType: lockType);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return;

            SteelStructureParams templateParams = win.Data.Clone();
            bool continuousMode = win.ContinuousPlacementEnabled;
            bool useCurvePick = win.UseCurvePick || templateParams.RequiresPickedCurve;
            bool useLinearDraw = !useCurvePick && win.UseTwoPointLinearDraw && templateParams.SupportsTwoPointDraw;
            bool placeZoneAsIndependent = win.PlaceZoneAsIndependentMembers && templateParams.IsZoneAssembly;

            SavePlacementMemorySnapshot(templateParams, useLinearDraw, placeZoneAsIndependent);

            RunContinuousPlacementLoop(
                doc,
                templateParams,
                lockType,
                continuousMode,
                useLinearDraw,
                useCurvePick,
                placeZoneAsIndependent);
        }

        private static void RunContinuousPlacementLoop(
            Document doc,
            SteelStructureParams templateParams,
            bool lockType,
            bool continuousMode,
            bool useLinearDraw,
            bool useCurvePick,
            bool placeZoneAsIndependent)
        {
            Editor ed = doc.Editor;
            Database db = doc.Database;

            var placedBatches = new Stack<List<ObjectId>>();
            var previousEndPoints = new Stack<Point3d?>();
            int placedCount = 0;
            Point3d? lastEndPoint = null;

            while (true)
            {
                SteelStructureParams placed = null;
                Point3d? nextEndPoint = null;

                if (useCurvePick)
                {
                    bool helix = templateParams.StructureType == ParametricStructureType.SpiralSteelMember;
                    string curvePrompt = placedCount == 0
                        ? (helix ? "\n选择作为路径的螺旋线: " : "\n选择作为路径的圆弧、圆或圆弧多段线: ")
                        : (helix
                            ? $"\n已放置 {placedCount} 件，选择下一条螺旋线路径: "
                            : $"\n已放置 {placedCount} 件，选择下一条圆弧、圆或圆弧多段线路径: ");

                    var peo = new PromptEntityOptions(curvePrompt)
                    {
                        AllowNone = true
                    };
                    peo.SetRejectMessage(helix ? "\n请选择螺旋线。" : "\n请选择圆弧、圆或圆弧多段线。");
                    if (helix)
                    {
                        peo.AddAllowedClass(typeof(Helix), false);
                    }
                    else
                    {
                        peo.AddAllowedClass(typeof(Arc), false);
                        peo.AddAllowedClass(typeof(Circle), false);
                        peo.AddAllowedClass(typeof(Polyline), false);
                    }

                    if (placedBatches.Count > 0)
                        peo.Keywords.Add("U", "U", "撤销(U)");
                    peo.Keywords.Add("S", "S", "设置(S)");
                    peo.Keywords.Add("R", "R", "旋转90°(R)");
                    peo.Keywords.Add("M", "M", "镜像(M)");

                    PromptEntityResult per = ed.GetEntity(peo);
                    if (per.Status == PromptStatus.Keyword)
                    {
                        string kw = (per.StringResult ?? string.Empty).ToUpperInvariant();
                        if (kw == "U")
                        {
                            TryUndoLastBatch(doc, placedBatches, previousEndPoints, ref placedCount, ref lastEndPoint);
                        }
                        else if (kw == "S")
                        {
                            if (OpenSettingsDuringPlacement(
                                ref templateParams,
                                lockType,
                                ref continuousMode,
                                ref useLinearDraw,
                                ref useCurvePick,
                                ref placeZoneAsIndependent))
                            {
                                lastEndPoint = null;
                            }
                        }
                        else if (kw == "R")
                        {
                            templateParams.RotationRad = NormalizePlacementAngleRad(templateParams.RotationRad + Math.PI * 0.5);
                            ed.WriteMessage($"\n[SteelStructureSuite] 已旋转至 {Math.Round(templateParams.RotationRad * 180.0 / Math.PI, 1)}°。\n");
                        }
                        else if (kw == "M")
                        {
                            ApplyMirrorToggle(templateParams, ed);
                        }
                        continue;
                    }

                    if (per.Status != PromptStatus.OK)
                        break;

                    SteelStructureParams candidate = templateParams.Clone();
                    bool boundOk;
                    string bindError = null;
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        Curve curve = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Curve;
                        boundOk = curve != null && CurveSweepService.TryBindPickedCurve(candidate, curve, out bindError);
                        tr.Commit();
                    }

                    if (!boundOk)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] " + (string.IsNullOrEmpty(bindError) ? "无法使用这条曲线。" : bindError) + "\n");
                        if (!continuousMode) break;
                        continue;
                    }

                    placed = candidate;
                }
                else if (useLinearDraw)
                {
                    Point3d startPt;
                    if (!lastEndPoint.HasValue)
                    {
                        string startPrompt = placedCount == 0
                            ? templateParams.TwoPointStartPrompt
                            : $"\n已放置 {placedCount} 件，请指定 [{templateParams.Tag}] 起点: ";
                        var ppo = new PromptPointOptions(startPrompt);
                        if (placedBatches.Count > 0)
                            ppo.Keywords.Add("U", "U", "撤销(U)");
                        ppo.Keywords.Add("S", "S", "设置(S)");
                        ppo.Keywords.Add("R", "R", "旋转90°(R)");
                        ppo.Keywords.Add("M", "M", "镜像(M)");

                        PromptPointResult pprStart = ed.GetPoint(ppo);
                        if (pprStart.Status == PromptStatus.Keyword)
                        {
                            string kw = (pprStart.StringResult ?? string.Empty).ToUpperInvariant();
                            if (kw == "U")
                            {
                                TryUndoLastBatch(doc, placedBatches, previousEndPoints, ref placedCount, ref lastEndPoint);
                            }
                            else if (kw == "S")
                            {
                                if (OpenSettingsDuringPlacement(
                                    ref templateParams,
                                    lockType,
                                    ref continuousMode,
                                    ref useLinearDraw,
                                    ref useCurvePick,
                                    ref placeZoneAsIndependent))
                                {
                                    lastEndPoint = null;
                                }
                            }
                            else if (kw == "R")
                            {
                                templateParams.RotationRad = NormalizePlacementAngleRad(templateParams.RotationRad + Math.PI * 0.5);
                                ed.WriteMessage($"\n[SteelStructureSuite] 已旋转至 {Math.Round(templateParams.RotationRad * 180.0 / Math.PI, 1)}°。\n");
                            }
                            else if (kw == "M")
                            {
                                ApplyMirrorToggle(templateParams, ed);
                            }
                            continue;
                        }

                        if (pprStart.Status != PromptStatus.OK)
                            break;

                        startPt = pprStart.Value;
                    }
                    else
                    {
                        startPt = lastEndPoint.Value;
                    }

                    bool isChainedSegment = lastEndPoint.HasValue;
                    SteelStructureParams jigTemplateParams = templateParams.Clone();
                    jigTemplateParams.SkipStartPost = isChainedSegment &&
                        HandrailChainMath.IsHandrailChainDedupeType(jigTemplateParams.StructureType);

                    var linearJig = new ContinuousTwoPointLinearJig(
                        jigTemplateParams,
                        startPt,
                        placedCount,
                        allowUndo: placedBatches.Count > 0,
                        allowNewStart: lastEndPoint.HasValue);

                    PromptResult jigRes = DragWithKeywords(ed, linearJig);
                    if (!string.IsNullOrEmpty(linearJig.RequestedAction))
                    {
                        string act = linearJig.RequestedAction;
                        if (act == "U")
                        {
                            TryUndoLastBatch(doc, placedBatches, previousEndPoints, ref placedCount, ref lastEndPoint);
                        }
                        else if (act == "N")
                        {
                            lastEndPoint = null;
                            ed.WriteMessage("\n[SteelStructureSuite] 已切换为重新指定起点。\n");
                        }
                        else if (act == "S")
                        {
                            if (OpenSettingsDuringPlacement(
                                ref templateParams,
                                lockType,
                                ref continuousMode,
                                ref useLinearDraw,
                                ref useCurvePick,
                                ref placeZoneAsIndependent))
                            {
                                lastEndPoint = null;
                            }
                        }
                        else if (act == "R")
                        {
                            templateParams.RotationRad = NormalizePlacementAngleRad(templateParams.RotationRad + Math.PI * 0.5);
                            ed.WriteMessage($"\n[SteelStructureSuite] 已旋转至 {Math.Round(templateParams.RotationRad * 180.0 / Math.PI, 1)}°。\n");
                        }
                        else if (act == "M")
                        {
                            ApplyMirrorToggle(templateParams, ed);
                        }
                        continue;
                    }

                    if (jigRes.Status != PromptStatus.OK)
                        break;

                    placed = linearJig.UpdatedParams.Clone();
                    bool dedupeChainedStart = isChainedSegment &&
                        HandrailChainMath.IsHandrailChainDedupeType(placed.StructureType);
                    placed.SkipStartPost = dedupeChainedStart;
                    if (dedupeChainedStart)
                    {
                        ed.WriteMessage("\n[SteelStructureSuite] 本段已合并交点立柱。\n");
                    }
                    nextEndPoint = linearJig.PickedEndPoint;
                }
                else
                {
                    var singleJig = new ContinuousSinglePointPlacementJig(
                        templateParams,
                        placedCount,
                        allowUndo: placedBatches.Count > 0);

                    PromptResult jigRes = DragWithKeywords(ed, singleJig);
                    if (!string.IsNullOrEmpty(singleJig.RequestedAction))
                    {
                        string act = singleJig.RequestedAction;
                        if (act == "U")
                        {
                            TryUndoLastBatch(doc, placedBatches, previousEndPoints, ref placedCount, ref lastEndPoint);
                        }
                        else if (act == "S")
                        {
                            if (OpenSettingsDuringPlacement(
                                ref templateParams,
                                lockType,
                                ref continuousMode,
                                ref useLinearDraw,
                                ref useCurvePick,
                                ref placeZoneAsIndependent))
                            {
                                lastEndPoint = null;
                            }
                        }
                        continue;
                    }

                    if (jigRes.Status != PromptStatus.OK)
                        break;

                    placed = singleJig.UpdatedParams.Clone();
                    placed.Origin = singleJig.PickedPoint;

                    // 将在 Jig 中通过 R/M/E/H 调整后的实时姿态同步回模板，供下一件延续
                    templateParams.RotationRad = placed.RotationRad;
                    templateParams.PlanAlign = placed.PlanAlign;
                    templateParams.SupportInverted = placed.SupportInverted;
                    templateParams.OriginZ = placed.OriginZ;
                    templateParams.LockBaseElevation = placed.LockBaseElevation;
                    templateParams.Height = placed.Height;
                }

                if (placed == null)
                    break;

                List<ObjectId> batchIds = CommitPlacedStructure(doc, placed, placeZoneAsIndependent);
                if (batchIds.Count > 0)
                {
                    placedBatches.Push(batchIds);
                    previousEndPoints.Push(lastEndPoint);
                    placedCount++;
                    _tagSeq++;

                    if (useLinearDraw && nextEndPoint.HasValue)
                        lastEndPoint = nextEndPoint;

                    templateParams.Tag = GetNextAutoTag(templateParams.StructureType);
                }

                if (!continuousMode)
                    break;
            }

            if (continuousMode)
            {
                ed.WriteMessage($"\n[SteelStructureSuite] 本次连续放置共完成 {placedCount} 件。\n");
            }
        }

        private static List<ObjectId> CommitPlacedStructure(
            Document doc,
            SteelStructureParams placedParams,
            bool placeZoneAsIndependent)
        {
            Editor ed = doc.Editor;
            Database db = doc.Database;
            var batchIds = new List<ObjectId>();

            if (placeZoneAsIndependent && placedParams.IsZoneAssembly)
            {
                List<ObjectId> createdIds;
                using (DocumentLock dl = doc.LockDocument())
                {
                    createdIds = SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers(db, placedParams);
                    ReportBuildWarnings(ed);
                }

                if (createdIds != null)
                {
                    foreach (ObjectId id in createdIds)
                    {
                        if (!id.IsNull) batchIds.Add(id);
                    }
                }

                ed.WriteMessage($"\n[SteelStructureSuite] 已按独立参数化构件生成 [{placedParams.Tag}] ({placedParams.StructureTypeDisplayName})，共 {batchIds.Count} 个可独立编辑构件。\n");
                return batchIds;
            }

            ObjectId createdId;
            using (DocumentLock dl = doc.LockDocument())
            {
                createdId = SteelStructureBuilder.AppendToCurrentDatabase(db, placedParams);
                ReportBuildWarnings(ed);
            }

            if (!createdId.IsNull)
                batchIds.Add(createdId);

            ed.WriteMessage($"\n[SteelStructureSuite] 已生成三维钢结构 [{placedParams.Tag}] ({placedParams.BuildSpecSummary()})。\n");
            return batchIds;
        }

        private static void TryUndoLastBatch(
            Document doc,
            Stack<List<ObjectId>> placedBatches,
            Stack<Point3d?> previousEndPoints,
            ref int placedCount,
            ref Point3d? lastEndPoint)
        {
            Editor ed = doc.Editor;
            Database db = doc.Database;

            if (placedBatches.Count == 0)
            {
                ed.WriteMessage("\n[SteelStructureSuite] 当前没有可撤销的已放置构件。\n");
                return;
            }

            List<ObjectId> batch = placedBatches.Pop();
            lastEndPoint = previousEndPoints.Count > 0 ? previousEndPoints.Pop() : null;

            int erasedCount = 0;
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in batch)
                {
                    if (id.IsNull || id.IsErased) continue;
                    if (tr.GetObject(id, OpenMode.ForWrite, false) is Entity ent && !ent.IsErased)
                    {
                        ent.Erase();
                        erasedCount++;
                    }
                }
                tr.Commit();
            }

            placedCount = Math.Max(0, placedCount - 1);
            ed.Regen();
            ed.WriteMessage($"\n[SteelStructureSuite] 已撤销上一批构件（删除 {erasedCount} 个图元），当前剩余 {placedCount} 件。\n");
        }

        private static bool OpenSettingsDuringPlacement(
            ref SteelStructureParams templateParams,
            bool lockType,
            ref bool continuousMode,
            ref bool useLinearDraw,
            ref bool useCurvePick,
            ref bool placeZoneAsIndependent)
        {
            var win = new StructureEditWindow(templateParams, isEditMode: false, lockStructureType: lockType);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true)
                return false;

            templateParams = win.Data.Clone();
            continuousMode = win.ContinuousPlacementEnabled;
            useCurvePick = win.UseCurvePick || templateParams.RequiresPickedCurve;
            useLinearDraw = !useCurvePick && win.UseTwoPointLinearDraw && templateParams.SupportsTwoPointDraw;
            placeZoneAsIndependent = win.PlaceZoneAsIndependentMembers && templateParams.IsZoneAssembly;

            SavePlacementMemorySnapshot(templateParams, useLinearDraw, placeZoneAsIndependent);
            return true;
        }

        private static void ApplyMirrorToggle(SteelStructureParams p, Editor ed = null)
        {
            if (p == null) return;

            if (p.PlanAlign == PlanBaselineAlignment.Left)
                p.PlanAlign = PlanBaselineAlignment.Right;
            else if (p.PlanAlign == PlanBaselineAlignment.Right)
                p.PlanAlign = PlanBaselineAlignment.Left;
            else if (p.IsPipeSupport)
                p.SupportInverted = !p.SupportInverted;
            else
                p.RotationRad = NormalizePlacementAngleRad(p.RotationRad + Math.PI);

            if (ed != null)
                ed.WriteMessage($"\n[SteelStructureSuite] 已切换水平镜像/对齐状态（对齐: {p.PlanAlign}，转角: {Math.Round(p.RotationRad * 180.0 / Math.PI, 1)}°）。\n");
        }

        private static double NormalizePlacementAngleRad(double rad)
        {
            double twoPi = Math.PI * 2.0;
            double v = rad % twoPi;
            return v < 0.0 ? v + twoPi : v;
        }

        private static void SavePlacementMemorySnapshot(
            SteelStructureParams p,
            bool useTwoPointLinearDraw,
            bool placeZoneAsIndependentMembers)
        {
            if (p == null) return;

            var inv = CultureInfo.InvariantCulture;
            double rotDeg = Math.Round(NormalizePlacementAngleRad(p.RotationRad) * 180.0 / Math.PI, 4);
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Span"] = p.Span.ToString("R", inv),
                ["Length"] = p.Length.ToString("R", inv),
                ["Height"] = p.Height.ToString("R", inv),
                ["SubHeight"] = p.SubHeight.ToString("R", inv),
                ["BayCount"] = p.BayCount.ToString(inv),
                ["Material"] = p.Material ?? string.Empty,
                ["ColumnSection"] = p.ColumnSection ?? string.Empty,
                ["BeamSection"] = p.BeamSection ?? string.Empty,
                ["BraceSection"] = p.BraceSection ?? string.Empty,
                ["PipeNominalDia"] = p.PipeNominalDia.ToString("R", inv),
                ["PlateThickness"] = p.PlateThickness.ToString("R", inv),
                ["SectionOrientation"] = p.SectionOrientation.ToString(),
                ["SectionAlign"] = p.SectionAlign.ToString(),
                ["PlanAlign"] = p.PlanAlign.ToString(),
                ["RotationDeg"] = rotDeg.ToString("R", inv),
                ["PlaceZoneAsIndependentMembers"] = placeZoneAsIndependentMembers ? "true" : "false",
                ["UseTwoPointLinearDraw"] = useTwoPointLinearDraw ? "true" : "false",
                ["SupportRoot"] = p.SupportRoot.ToString(),
                ["SupportInverted"] = p.SupportInverted ? "true" : "false",
                ["PipeClamp"] = p.PipeClamp.ToString(),
                ["PipeCount"] = p.PipeCount.ToString(inv),
                ["PipeSpacing"] = p.PipeSpacing.ToString("R", inv),
                ["EndPointOffsetZ"] = p.EndPointOffsetZ.ToString("R", inv),
                ["LockBaseElevation"] = p.LockBaseElevation ? "true" : "false",
                ["BaseType"] = p.BaseType.ToString(),
                ["BasePlateThickness"] = p.BasePlateThickness.ToString("R", inv),
                ["BasePlateMargin"] = p.BasePlateMargin.ToString("R", inv),
                ["BaseStiffenerHeight"] = p.BaseStiffenerHeight.ToString("R", inv),
                ["AnchorBoltDia"] = p.AnchorBoltDia.ToString("R", inv),
                ["AnchorBoltCount"] = p.AnchorBoltCount.ToString(inv),
                ["PedestalWidth"] = p.PedestalWidth.ToString("R", inv),
                ["PedestalLength"] = p.PedestalLength.ToString("R", inv),
                ["PedestalDepth"] = p.PedestalDepth.ToString("R", inv),
                ["PlateShapeMode"] = p.PlateShapeMode.ToString(),
                ["PlateOrientation"] = p.PlateOrientation.ToString(),
                ["PlateSurfaceType"] = p.PlateSurfaceType.ToString(),
                ["PlateWaveHeight"] = p.PlateWaveHeight.ToString("R", inv),
                ["PlateWaveLength"] = p.PlateWaveLength.ToString("R", inv),
                ["PlateWeirNotchWidth"] = p.PlateWeirNotchWidth.ToString("R", inv),
                ["PlateWeirNotchDepth"] = p.PlateWeirNotchDepth.ToString("R", inv),
                ["PlateWeirNotchCount"] = p.PlateWeirNotchCount.ToString(inv),
                ["PlateBottomWidth"] = p.PlateBottomWidth.ToString("R", inv),
                ["PlateBottomLength"] = p.PlateBottomLength.ToString("R", inv),
                ["PlateBoltEnabled"] = p.PlateBoltEnabled ? "true" : "false",
                ["PlateBoltDiameter"] = p.PlateBoltDiameter.ToString("R", inv),
                ["PlateBoltDesignation"] = p.PlateBoltDesignation ?? string.Empty,
                ["PlateBoltGrade"] = p.PlateBoltGrade ?? string.Empty,
                ["PlateBoltRows"] = p.PlateBoltRows.ToString(inv),
                ["PlateBoltColumns"] = p.PlateBoltColumns.ToString(inv),
                ["PlateBoltEdgeMargin"] = p.PlateBoltEdgeMargin.ToString("R", inv),
                ["PlateBoltLength"] = p.PlateBoltLength.ToString("R", inv),
                ["HelixCounterClockwise"] = p.HelixCounterClockwise ? "true" : "false",
                ["TopRadius"] = p.TopRadius.ToString("R", inv)
            };

            PlacementMemoryStore.Save(p.StructureType, dict);
            PlacementMemoryStore.SetLastType(p.StructureType);

            string typeName = p.StructureType.ToString();
            UserSettings.SetLastPlacementType(typeName);
            UserSettings.RecordRecentPlacementType(typeName);
        }

        private static void ApplySavedPlacementMemory(
            SteelStructureParams target,
            out bool useTwoPointLinearDraw,
            out bool placeZoneAsIndependentMembers)
        {
            useTwoPointLinearDraw = false;
            placeZoneAsIndependentMembers = false;
            if (target == null) return;

            if (!PlacementMemoryStore.TryLoad(target.StructureType, out Dictionary<string, string> saved) || saved == null)
                return;

            // 严禁覆盖 Tag 与 Origin/OriginX/OriginY/OriginZ，仅回填经范围校验的几何与工程参数
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "Span", 10.0, 200000.0, out double span))
                target.Span = span;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "Length", 10.0, 200000.0, out double length))
                target.Length = length;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "Height", 10.0, 200000.0, out double height))
                target.Height = height;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "SubHeight", 0.0, 200000.0, out double subHeight))
                target.SubHeight = subHeight;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "BayCount", 0, 100, out int bayCount))
                target.BayCount = bayCount;

            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "Material", out string material))
                target.Material = material;
            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "ColumnSection", out string colSec))
                target.ColumnSection = colSec;
            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "BeamSection", out string beamSec))
                target.BeamSection = beamSec;
            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "BraceSection", out string braceSec))
                target.BraceSection = braceSec;

            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PipeNominalDia", 10.0, 4000.0, out double pipeDia))
                target.PipeNominalDia = pipeDia;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "PipeCount", 1, 12, out int pipeCount))
                target.PipeCount = pipeCount;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PipeSpacing", 0.0, 20000.0, out double pipeSpacing))
                target.PipeSpacing = pipeSpacing;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateThickness", 1.0, 500.0, out double plateThk))
                target.PlateThickness = plateThk;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "RotationDeg", -360.0, 360.0, out double rotDeg))
                target.RotationRad = NormalizePlacementAngleRad(rotDeg * Math.PI / 180.0);
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "EndPointOffsetZ", -50000.0, 50000.0, out double endOffsetZ))
                target.EndPointOffsetZ = endOffsetZ;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "TopRadius", 0.0, 50000.0, out double topRadius))
                target.TopRadius = topRadius;

            if (PlacementMemoryStore.TryParseEnum(saved, "SectionOrientation", out SectionPlacementOrientation secOrient))
                target.SectionOrientation = secOrient;
            if (PlacementMemoryStore.TryParseEnum(saved, "SectionAlign", out SectionAlignment secAlign))
                target.SectionAlign = secAlign;
            if (PlacementMemoryStore.TryParseEnum(saved, "PlanAlign", out PlanBaselineAlignment planAlign))
                target.PlanAlign = planAlign;
            if (PlacementMemoryStore.TryParseEnum(saved, "SupportRoot", out SupportRootType supportRoot))
                target.SupportRoot = supportRoot;
            if (PlacementMemoryStore.TryParseBool(saved, "SupportInverted", out bool supportInverted))
                target.SupportInverted = supportInverted;
            if (PlacementMemoryStore.TryParseEnum(saved, "PipeClamp", out PipeClampType pipeClamp))
                target.PipeClamp = pipeClamp;

            if (PlacementMemoryStore.TryParseBool(saved, "LockBaseElevation", out bool lockBaseElev))
                target.LockBaseElevation = lockBaseElev;
            if (PlacementMemoryStore.TryParseBool(saved, "HelixCounterClockwise", out bool helixCcw))
                target.HelixCounterClockwise = helixCcw;

            if (PlacementMemoryStore.TryParseEnum(saved, "BaseType", out ColumnBaseType baseType))
                target.BaseType = baseType;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "BasePlateThickness", 2.0, 200.0, out double bpThk))
                target.BasePlateThickness = bpThk;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "BasePlateMargin", 0.0, 2000.0, out double bpMargin))
                target.BasePlateMargin = bpMargin;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "BaseStiffenerHeight", 0.0, 2000.0, out double bpStiff))
                target.BaseStiffenerHeight = bpStiff;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "AnchorBoltDia", 6.0, 120.0, out double abDia))
                target.AnchorBoltDia = abDia;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "AnchorBoltCount", 2, 24, out int abCnt))
                target.AnchorBoltCount = abCnt;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PedestalWidth", 50.0, 10000.0, out double pedW))
                target.PedestalWidth = pedW;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PedestalLength", 50.0, 10000.0, out double pedL))
                target.PedestalLength = pedL;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PedestalDepth", 50.0, 10000.0, out double pedD))
                target.PedestalDepth = pedD;

            if (PlacementMemoryStore.TryParseEnum(saved, "PlateShapeMode", out SteelPlateShapeMode plateShape))
                target.PlateShapeMode = plateShape;
            if (PlacementMemoryStore.TryParseEnum(saved, "PlateOrientation", out SteelPlateOrientation plateOrient))
                target.PlateOrientation = plateOrient;
            if (PlacementMemoryStore.TryParseEnum(saved, "PlateSurfaceType", out SteelPlateSurfaceType plateSurf))
                target.PlateSurfaceType = plateSurf;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateWaveHeight", 0.0, 2000.0, out double waveH))
                target.PlateWaveHeight = waveH;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateWaveLength", 0.0, 10000.0, out double waveL))
                target.PlateWaveLength = waveL;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateWeirNotchWidth", 10.0, 2000.0, out double weirW))
                target.PlateWeirNotchWidth = weirW;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateWeirNotchDepth", 10.0, 2000.0, out double weirD))
                target.PlateWeirNotchDepth = weirD;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "PlateWeirNotchCount", 1, 100, out int weirCnt))
                target.PlateWeirNotchCount = weirCnt;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateBottomWidth", 10.0, 50000.0, out double botW))
                target.PlateBottomWidth = botW;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateBottomLength", 10.0, 50000.0, out double botL))
                target.PlateBottomLength = botL;

            if (PlacementMemoryStore.TryParseBool(saved, "PlateBoltEnabled", out bool boltEn))
                target.PlateBoltEnabled = boltEn;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateBoltDiameter", 6.0, 100.0, out double boltDia))
                target.PlateBoltDiameter = boltDia;
            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "PlateBoltDesignation", out string boltDesig))
                target.PlateBoltDesignation = boltDesig;
            if (PlacementMemoryStore.TryGetNonEmptyString(saved, "PlateBoltGrade", out string boltGrade))
                target.PlateBoltGrade = boltGrade;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "PlateBoltRows", 1, 50, out int boltRows))
                target.PlateBoltRows = boltRows;
            if (PlacementMemoryStore.TryParseBoundedInt(saved, "PlateBoltColumns", 1, 50, out int boltCols))
                target.PlateBoltColumns = boltCols;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateBoltEdgeMargin", 5.0, 1000.0, out double boltMargin))
                target.PlateBoltEdgeMargin = boltMargin;
            if (PlacementMemoryStore.TryParseBoundedDouble(saved, "PlateBoltLength", 0.0, 2000.0, out double boltLen))
                target.PlateBoltLength = boltLen;

            if (PlacementMemoryStore.TryParseBool(saved, "UseTwoPointLinearDraw", out bool savedLinear))
                useTwoPointLinearDraw = savedLinear;
            if (PlacementMemoryStore.TryParseBool(saved, "PlaceZoneAsIndependentMembers", out bool savedZoneIndep))
                placeZoneAsIndependentMembers = savedZoneIndep;
        }

        /// <summary>
        /// 通用连续单点放置 Jig：实时三维预览 + 支持 U(撤销)/S(设置)/R(旋转90°)/M(镜像) 关键字。
        /// </summary>
        private sealed class ContinuousSinglePointPlacementJig : DrawJig
        {
            private readonly SteelStructureParams _params;
            private readonly int _placedCount;
            private readonly bool _allowUndo;
            private Point3d _currentPt;
            private JigPromptPointOptions _cachedPromptOpts;
            private List<Tuple<Point3d, Point3d>> _cachedWireframe;
            private bool _wireframeDirty = true;

            public Point3d PickedPoint => _currentPt;
            public SteelStructureParams UpdatedParams => _params;
            public string RequestedAction { get; private set; }

            public ContinuousSinglePointPlacementJig(SteelStructureParams p, int placedCount, bool allowUndo)
            {
                _params = p.Clone();
                _placedCount = placedCount;
                _allowUndo = allowUndo;
                _currentPt = p.Origin;
            }

            private JigPromptPointOptions GetPromptOptions()
            {
                if (_cachedPromptOpts == null)
                {
                    string prompt = _placedCount == 0
                        ? $"\n请拾取 [{_params.Tag}] {_params.StructureTypeDisplayName} 插入点: "
                        : $"\n已放置 {_placedCount} 件，请拾取下一 [{_params.Tag}] 插入点: ";
                    _cachedPromptOpts = new JigPromptPointOptions(prompt)
                    {
                        UserInputControls = UserInputControls.Accept3dCoordinates
                                          | UserInputControls.GovernedByOrthoMode
                                          | UserInputControls.GovernedByUCSDetect
                    };
                    if (_allowUndo)
                        _cachedPromptOpts.Keywords.Add("U", "U", "撤销(U)");
                    _cachedPromptOpts.Keywords.Add("S", "S", "设置(S)");
                    _cachedPromptOpts.Keywords.Add("R", "R", "旋转90°(R)");
                    _cachedPromptOpts.Keywords.Add("M", "M", "镜像(M)");
                    if (_params.StructureType == ParametricStructureType.SteelColumn)
                    {
                        _cachedPromptOpts.Keywords.Add("E", "E", "修改标高(E)");
                        _cachedPromptOpts.Keywords.Add("H", "H", "修改柱高(H)");
                    }
                }
                return _cachedPromptOpts;
            }

            protected override SamplerStatus Sampler(JigPrompts prompts)
            {
                RequestedAction = null;
                PromptPointResult res = prompts.AcquirePoint(GetPromptOptions());
                if (res.Status == PromptStatus.Keyword)
                {
                    string kw = (res.StringResult ?? string.Empty).ToUpperInvariant();
                    switch (kw)
                    {
                        case "U":
                        case "S":
                            RequestedAction = kw;
                            return SamplerStatus.Cancel;
                        case "R":
                            _params.RotationRad = NormalizePlacementAngleRad(_params.RotationRad + Math.PI * 0.5);
                            _wireframeDirty = true;
                            return SamplerStatus.OK;
                        case "M":
                            ApplyMirrorToggle(_params);
                            _wireframeDirty = true;
                            return SamplerStatus.OK;
                        case "E":
                        {
                            var zOpts = new JigPromptDistanceOptions("\n输入新的初始标高 Z (mm): ")
                            {
                                UseBasePoint = false,
                                DefaultValue = _params.OriginZ
                            };
                            PromptDoubleResult zr = prompts.AcquireDistance(zOpts);
                            if (zr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                            _params.OriginZ = zr.Value;
                            _params.LockBaseElevation = true;
                            _currentPt = new Point3d(_currentPt.X, _currentPt.Y, _params.OriginZ);
                            _params.Origin = _currentPt;
                            _wireframeDirty = true;
                            return SamplerStatus.OK;
                        }
                        case "H":
                        {
                            var hOpts = new JigPromptDistanceOptions("\n输入新的柱高 H (mm): ")
                            {
                                UseBasePoint = false,
                                DefaultValue = _params.Height
                            };
                            PromptDoubleResult hr = prompts.AcquireDistance(hOpts);
                            if (hr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                            _params.Height = Math.Max(200.0, hr.Value);
                            _wireframeDirty = true;
                            return SamplerStatus.OK;
                        }
                    }
                    return SamplerStatus.NoChange;
                }

                if (res.Status != PromptStatus.OK)
                    return SamplerStatus.Cancel;

                Point3d picked = res.Value;
                if (_params.LockBaseElevation)
                    picked = new Point3d(picked.X, picked.Y, _params.OriginZ);

                if (picked.DistanceTo(_currentPt) < 1e-2)
                    return SamplerStatus.NoChange;

                _currentPt = picked;
                _params.Origin = _currentPt;
                _wireframeDirty = true;
                return SamplerStatus.OK;
            }

            protected override bool WorldDraw(WorldDraw draw)
            {
                if (_wireframeDirty || _cachedWireframe == null)
                {
                    _cachedWireframe = SteelStructureBuilder.BuildFastPreviewWireframeLines(_params);
                    _wireframeDirty = false;
                }

                short oldColor = draw.SubEntityTraits.Color;
                if (Math.Abs(_params.Origin.Z) > 1.0)
                {
                    draw.SubEntityTraits.Color = 2;
                    Point3d groundPt = new Point3d(_params.Origin.X, _params.Origin.Y, 0.0);
                    draw.Geometry.WorldLine(groundPt, _params.Origin);
                    double mk = 80.0;
                    draw.Geometry.WorldLine(groundPt + new Vector3d(-mk, 0, 0), groundPt + new Vector3d(mk, 0, 0));
                    draw.Geometry.WorldLine(groundPt + new Vector3d(0, -mk, 0), groundPt + new Vector3d(0, mk, 0));
                }

                draw.SubEntityTraits.Color = 3;
                for (int i = 0; i < _cachedWireframe.Count; i++)
                {
                    var seg = _cachedWireframe[i];
                    draw.Geometry.WorldLine(seg.Item1, seg.Item2);
                }

                draw.SubEntityTraits.Color = oldColor;
                return true;
            }
        }

        /// <summary>
        /// 通用连续两点线性绘制 Jig：支持首尾续接（N 重选起点）以及 U(撤销)/S(设置)/R(旋转)/M(镜像)。
        /// </summary>
        private sealed class ContinuousTwoPointLinearJig : DrawJig
        {
            private readonly SteelStructureParams _params;
            private readonly int _placedCount;
            private readonly bool _allowUndo;
            private readonly bool _allowNewStart;
            private Point3d _startPt;
            private Point3d _endPt;
            private JigPromptPointOptions _cachedOpts;
            private List<Tuple<Point3d, Point3d>> _cachedWireframe;
            private bool _wireframeDirty = true;

            public SteelStructureParams UpdatedParams => _params;
            public Point3d PickedEndPoint => _endPt;
            public string RequestedAction { get; private set; }

            public ContinuousTwoPointLinearJig(
                SteelStructureParams baseParams,
                Point3d startPt,
                int placedCount,
                bool allowUndo,
                bool allowNewStart)
            {
                _params = baseParams.Clone();
                _placedCount = placedCount;
                _allowUndo = allowUndo;
                _allowNewStart = allowNewStart;
                if (_params.LockBaseElevation)
                    startPt = new Point3d(startPt.X, startPt.Y, _params.OriginZ);
                _startPt = startPt;
                _endPt = startPt + new Vector3d(_params.Span, 0.0, _params.EndPointOffsetZ);
                _params.Origin = startPt;
            }

            private JigPromptPointOptions GetPromptOptions()
            {
                if (_cachedOpts == null)
                {
                    string prompt = _allowNewStart
                        ? $"\n已放置 {_placedCount} 件，从上次终点续接绘制 [{_params.Tag}]，请拾取终点: "
                        : (_placedCount == 0
                            ? _params.TwoPointEndPrompt
                            : $"\n已放置 {_placedCount} 件，请拾取 [{_params.Tag}] 终点: ");

                    _cachedOpts = new JigPromptPointOptions(prompt)
                    {
                        UseBasePoint = true,
                        BasePoint = _startPt,
                        Cursor = CursorType.RubberBand,
                        UserInputControls = UserInputControls.Accept3dCoordinates
                                          | UserInputControls.GovernedByOrthoMode
                                          | UserInputControls.GovernedByUCSDetect
                    };

                    if (_allowNewStart)
                        _cachedOpts.Keywords.Add("N", "N", "重新指定起点(N)");
                    if (_allowUndo)
                        _cachedOpts.Keywords.Add("U", "U", "撤销(U)");
                    _cachedOpts.Keywords.Add("S", "S", "设置(S)");
                    _cachedOpts.Keywords.Add("R", "R", "旋转90°(R)");
                    _cachedOpts.Keywords.Add("M", "M", "镜像(M)");
                }
                return _cachedOpts;
            }

            protected override SamplerStatus Sampler(JigPrompts prompts)
            {
                RequestedAction = null;
                PromptPointResult res = prompts.AcquirePoint(GetPromptOptions());
                if (res.Status == PromptStatus.Keyword)
                {
                    string kw = (res.StringResult ?? string.Empty).ToUpperInvariant();
                    switch (kw)
                    {
                        case "N":
                        case "U":
                        case "S":
                        case "R":
                        case "M":
                            RequestedAction = kw;
                            return SamplerStatus.Cancel;
                    }
                    return SamplerStatus.NoChange;
                }

                if (res.Status != PromptStatus.OK)
                    return SamplerStatus.Cancel;

                Point3d picked = res.Value;
                if (_params.LockBaseElevation)
                    picked = new Point3d(picked.X, picked.Y, _startPt.Z + _params.EndPointOffsetZ);

                if (picked.DistanceTo(_endPt) < 1e-2)
                    return SamplerStatus.NoChange;

                _endPt = picked;
                double dx = _endPt.X - _startPt.X;
                double dy = _endPt.Y - _startPt.Y;
                double dz = _endPt.Z - _startPt.Z;
                double horizDist = Math.Sqrt(dx * dx + dy * dy);

                if (_params.StructureType == ParametricStructureType.SteelPlate &&
                    _params.PlateOrientation == SteelPlateOrientation.Horizontal)
                {
                    _params.Origin = new Point3d(
                        (_startPt.X + _endPt.X) * 0.5,
                        (_startPt.Y + _endPt.Y) * 0.5,
                        _startPt.Z);
                    _params.Span = Math.Max(10.0, Math.Round(Math.Abs(dx), 1));
                    _params.Length = Math.Max(10.0, Math.Round(Math.Abs(dy), 1));
                    _params.RotationRad = 0.0;
                    _wireframeDirty = true;
                    return SamplerStatus.OK;
                }

                if (horizDist >= 1.0)
                {
                    _params.Span = Math.Round(horizDist, 1);
                    _params.RotationRad = Math.Atan2(dy, dx);
                }

                if (_params.StructureType == ParametricStructureType.ArcSteelMember)
                {
                    if (horizDist > 80.0)
                    {
                        _params.Span = Math.Round(horizDist, 0);
                        _params.RotationRad = Math.Atan2(dy, dx);
                    }
                }
                else if (_params.StructureType == ParametricStructureType.LinearSteelMember ||
                         _params.StructureType == ParametricStructureType.SpiralSteelMember)
                {
                    if (!_params.LockBaseElevation)
                        _params.EndPointOffsetZ = Math.Round(dz, 1);
                    if (horizDist < 1.0 && Math.Abs(dz) > 10.0)
                        _params.Span = 1.0;
                }
                else if (_params.StructureType == ParametricStructureType.StraightStair && Math.Abs(dz) > 300.0)
                {
                    _params.Height = Math.Round(Math.Abs(dz), 0);
                }

                _wireframeDirty = true;
                return SamplerStatus.OK;
            }

            protected override bool WorldDraw(WorldDraw draw)
            {
                short oldColor = draw.SubEntityTraits.Color;
                draw.SubEntityTraits.Color = 2;
                draw.Geometry.WorldLine(_startPt, _endPt);

                draw.SubEntityTraits.Color = 3;
                if (_wireframeDirty || _cachedWireframe == null)
                {
                    _cachedWireframe = SteelStructureBuilder.BuildFastPreviewWireframeLines(_params);
                    _wireframeDirty = false;
                }

                for (int i = 0; i < _cachedWireframe.Count; i++)
                {
                    var seg = _cachedWireframe[i];
                    draw.Geometry.WorldLine(seg.Item1, seg.Item2);
                }

                draw.SubEntityTraits.Color = oldColor;
                return true;
            }
        }

        private static readonly Dictionary<ParametricStructureType, int> _typeTagSeqMap =
            new Dictionary<ParametricStructureType, int>();

        public static string GetNextAutoTag(ParametricStructureType type)
        {
            int nextSeq = 1;
            if (_typeTagSeqMap.TryGetValue(type, out int last))
            {
                nextSeq = last + 1;
            }
            else
            {
                // 首次按类型编号时，尝试扫描当前图纸已有同类型构件的最大编号，避免重号
                try
                {
                    Document doc = Application.DocumentManager.MdiActiveDocument;
                    if (doc != null)
                    {
                        var existing = MaterialTakeoffService.CollectStructures(doc.Database);
                        int maxNum = 0;
                        foreach (var item in existing)
                        {
                            if (item.StructureType != type || string.IsNullOrEmpty(item.Tag)) continue;
                            int idx = item.Tag.Length;
                            while (idx > 0 && char.IsDigit(item.Tag[idx - 1])) idx--;
                            if (idx < item.Tag.Length && int.TryParse(item.Tag.Substring(idx), out int n) && n > maxNum)
                                maxNum = n;
                        }
                        nextSeq = maxNum + 1;
                    }
                }
                catch { }
            }

            _typeTagSeqMap[type] = nextSeq;
            return UserSettings.FormatTag(type, nextSeq);
        }

        public static SteelStructureParams CreateDefaultParamsForType(
            ParametricStructureType type,
            bool queryExistingTags = true)
        {
            var p = new SteelStructureParams
            {
                Tag = queryExistingTags ? GetNextAutoTag(type) : "ST-101",
                StructureType = type,
                Material = "Q355B"
            };

            switch (type)
            {
                case ParametricStructureType.PortalFrame:
                    p.Span = 3000; p.Length = 1500; p.Height = 3600; p.SubHeight = 1800;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.MultiSpanPortalFrame:
                    p.Span = 7200; p.Length = 1500; p.Height = 4000; p.SubHeight = 2000; p.BayCount = 2;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.BracedFrame:
                    p.Span = 3200; p.Length = 1500; p.Height = 4200; p.SubHeight = 2100;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.DoubleTierFrame:
                    p.Span = 2800; p.Length = 1500; p.Height = 4800; p.SubHeight = 2600;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "C16a";
                    break;
                case ParametricStructureType.MultiBaySpaceFrame:
                    p.Span = 3600; p.Length = 3600; p.Height = 5200; p.SubHeight = 2600;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "C16a";
                    break;
                case ParametricStructureType.CantileverBracket:
                    p.Span = 1400; p.Length = 1000; p.Height = 2600; p.SubHeight = 900;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HM194x150x6x9"; p.BraceSection = "C14a";
                    break;
                case ParametricStructureType.SpacePlatform:
                    p.Span = 3200; p.Length = 4200; p.Height = 3400; p.SubHeight = 1050;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "C16a";
                    break;
                case ParametricStructureType.CantileverWalkway:
                    p.Span = 4500; p.Length = 1000; p.Height = 3000; p.SubHeight = 1050;
                    p.ColumnSection = "C16a"; p.BeamSection = "C16a"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.RoofTruss:
                    p.Span = 6000; p.Length = 3000; p.Height = 3800; p.SubHeight = 1200;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "F120x120x6"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.PipeBridgeTruss:
                    p.Span = 8000; p.Length = 2200; p.Height = 1800; p.SubHeight = 4200;
                    p.ColumnSection = "HW150x150x7x10"; p.BeamSection = "HM194x150x6x9"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.SpiralStair:
                    p.Span = 2600; p.Length = 850; p.Height = 4200; p.SubHeight = 270;
                    p.ColumnSection = "C20a"; p.BeamSection = "P48x3.5"; p.BraceSection = "C12.6";
                    break;
                case ParametricStructureType.StraightStair:
                    p.Span = 3200; p.Length = 900; p.Height = 2800; p.SubHeight = 1050;
                    p.ColumnSection = "C20a"; p.BeamSection = "P42x3.5"; p.BraceSection = "C14a";
                    break;
                case ParametricStructureType.SafetyCagedLadder:
                    p.Span = 600; p.Length = 750; p.Height = 4800; p.SubHeight = 2200;
                    p.ColumnSection = "P48x3.5"; p.BeamSection = "P32x3.2"; p.BraceSection = "P32x3.2";
                    break;
                case ParametricStructureType.HandrailGuardrail:
                    p.Span = 4000; p.Length = 120; p.Height = 1050; p.SubHeight = 1000;
                    p.ColumnSection = "P48x3.5"; p.BeamSection = "P42x3.5"; p.BraceSection = "P32x3.2";
                    break;
                case ParametricStructureType.LinearSteelMember:
                    p.Span = 3600; p.Length = 200; p.Height = 200; p.SubHeight = 100;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.SteelColumn:
                    p.Span = 300; p.Length = 300; p.Height = 3600; p.SubHeight = 100;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HW200x200x8x12"; p.BraceSection = "L100x100x8";
                    p.OriginZ = 0.0;
                    p.LockBaseElevation = true;
                    break;
                case ParametricStructureType.SteelPlate:
                    p.Span = 1000; p.Length = 600; p.Height = 500; p.SubHeight = 100;
                    p.PlateShapeMode = SteelPlateShapeMode.Rectangle;
                    p.PlateOrientation = SteelPlateOrientation.Horizontal;
                    p.PlateSurfaceType = SteelPlateSurfaceType.Plain;
                    p.PlateThickness = 12.0;
                    p.PlateBoltEnabled = false;
                    p.PlateBoltDiameter = 20.0;
                    p.PlateBoltRows = 2;
                    p.PlateBoltColumns = 2;
                    p.PlateBoltEdgeMargin = 50.0;
                    p.PlateBoltLength = 0.0;
                    break;
                case ParametricStructureType.PipeCantileverSupport:
                    p.Span = 600; p.Length = 200; p.Height = 300; p.SubHeight = 100;
                    p.ColumnSection = "C10"; p.BeamSection = "C10"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 100; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeTriangularSupport:
                    p.Span = 800; p.Length = 200; p.Height = 600; p.SubHeight = 100;
                    p.ColumnSection = "C10"; p.BeamSection = "C10"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 150; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeLFrameSupport:
                    p.Span = 600; p.Length = 200; p.Height = 900; p.SubHeight = 100;
                    p.ColumnSection = "C10"; p.BeamSection = "C10"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 100; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeTFrameSupport:
                    p.Span = 1000; p.Length = 200; p.Height = 1000; p.SubHeight = 100;
                    p.ColumnSection = "C12.6"; p.BeamSection = "C10"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 150; p.PipeCount = 2;
                    break;
                case ParametricStructureType.PipePortalSupport:
                    p.Span = 1200; p.Length = 200; p.Height = 1200; p.SubHeight = 100;
                    p.ColumnSection = "C12.6"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 150; p.PipeCount = 2;
                    break;
                case ParametricStructureType.PipeSingleRodHanger:
                    p.Span = 300; p.Length = 200; p.Height = 1000; p.SubHeight = 100;
                    p.ColumnSection = "P48x3.5"; p.BeamSection = "C10"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 150; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeDoubleRodHanger:
                    p.Span = 1000; p.Length = 200; p.Height = 1200; p.SubHeight = 100;
                    p.ColumnSection = "C10"; p.BeamSection = "C10"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.UBolt;
                    p.PipeNominalDia = 150; p.PipeCount = 2;
                    break;
                case ParametricStructureType.PipeTrunnionSupport:
                    p.Span = 300; p.Length = 200; p.Height = 600; p.SubHeight = 100;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P114x6"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.None;
                    p.PipeNominalDia = 200; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeAdjustableSupport:
                    p.Span = 300; p.Length = 200; p.Height = 500; p.SubHeight = 100;
                    p.ColumnSection = "P89x5"; p.BeamSection = "P89x5"; p.BraceSection = "L50x50x5";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.None;
                    p.PipeNominalDia = 200; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeSpringHanger:
                    p.Span = 500; p.Length = 320; p.Height = 1400; p.SubHeight = 250;
                    p.ColumnSection = "P140x5"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 200; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeConstantSpringHanger:
                    p.Span = 650; p.Length = 420; p.Height = 1800; p.SubHeight = 320;
                    p.ColumnSection = "P168x6"; p.BeamSection = "C16a"; p.BraceSection = "L75x75x6";
                    p.SupportRoot = SupportRootType.WallChemicalPlate;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 300; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeGuideStopSupport:
                    p.Span = 540; p.Length = 380; p.Height = 200; p.SubHeight = 16;
                    p.ColumnSection = "L90x90x7"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WeldedToSteel;
                    p.PipeClamp = PipeClampType.None;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeAnchorFixedSupport:
                    p.Span = 560; p.Length = 420; p.Height = 260; p.SubHeight = 20;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C16a"; p.BraceSection = "L75x75x6";
                    p.SupportRoot = SupportRootType.GroundAnchorPlate;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    p.Span = 420; p.Length = 450; p.Height = 180; p.SubHeight = 14;
                    p.ColumnSection = "C12.6"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WeldedToSteel;
                    p.PipeClamp = PipeClampType.None;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    p.Span = 480; p.Length = 460; p.Height = 240; p.SubHeight = 120;
                    p.ColumnSection = "C12.6"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WeldedToSteel;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeRiserClampSupport:
                    p.Span = 720; p.Length = 320; p.Height = 150; p.SubHeight = 16;
                    p.ColumnSection = "C12.6"; p.BeamSection = "C12.6"; p.BraceSection = "L63x63x6";
                    p.SupportRoot = SupportRootType.WeldedToSteel;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.PipeSwayBraceSnubber:
                    p.Span = 1600; p.Length = 320; p.Height = 360; p.SubHeight = 20;
                    p.ColumnSection = "P89x5"; p.BeamSection = "C12.6"; p.BraceSection = "P89x5";
                    p.SupportRoot = SupportRootType.WallExpansionPlate;
                    p.PipeClamp = PipeClampType.DoubleBoltClamp;
                    p.PipeNominalDia = 250; p.PipeCount = 1;
                    break;
                case ParametricStructureType.ArcSteelMember:
                    p.Span = 1500; p.Length = 200; p.Height = 200; p.SubHeight = 90;
                    p.ColumnSection = "P89x5"; p.BeamSection = "P89x5"; p.BraceSection = "P48x3.5";
                    break;
                case ParametricStructureType.SpiralSteelMember:
                    p.Span = 4000; p.Length = 280; p.Height = 200; p.SubHeight = 3;
                    p.ColumnSection = "P48x3.5"; p.BeamSection = "P48x3.5"; p.BraceSection = "P32x3.2";
                    break;
                case ParametricStructureType.VesselSupport:
                    p.Span = 2200; p.Length = 450; p.Height = 1350; p.SubHeight = 120;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C20a"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.TowerCircularPlatform:
                    p.Span = 2400; p.Length = 1050; p.Height = 950; p.SubHeight = 210;
                    p.ColumnSection = "C20a"; p.BeamSection = "C16a"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.VerticalVesselSkirt:
                    p.Span = 2200; p.Length = 300; p.Height = 3600; p.SubHeight = 550; p.BayCount = 12;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C20a"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.PipeShoeSupport:
                    p.Span = 630; p.Length = 500; p.Height = 480; p.SubHeight = 420;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C16a"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.TankRoofHandrail:
                    p.Span = 4800; p.Length = 120; p.Height = 1050; p.SubHeight = 270;
                    p.ColumnSection = "P48x3.5"; p.BeamSection = "P42x3.5"; p.BraceSection = "P32x3.2";
                    break;
                case ParametricStructureType.SubstationGantryFrame:
                    p.Span = 9000; p.Length = 2200; p.Height = 11000; p.SubHeight = 2500;
                    p.ColumnSection = "P219x8"; p.BeamSection = "L100x100x8"; p.BraceSection = "L63x63x6";
                    break;
                case ParametricStructureType.CableTrenchSupport:
                    p.Span = 4500; p.Length = 500; p.Height = 1500; p.SubHeight = 300; p.BayCount = 4;
                    p.ColumnSection = "C10"; p.BeamSection = "L50x50x5"; p.BraceSection = "L50x50x5";
                    break;
                case ParametricStructureType.CraneRunwayGirder:
                    p.Span = 6000; p.Length = 650; p.Height = 800; p.SubHeight = 1000;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "C20a"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.CrossBracingFrame:
                    p.Span = 6000; p.Length = 250; p.Height = 7200; p.SubHeight = 4800;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "F150x150x8"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.SubstationLightningMast:
                    p.Span = 2400; p.Length = 800; p.Height = 14000; p.SubHeight = 4500; p.BayCount = 6;
                    p.ColumnSection = "L100x100x8"; p.BeamSection = "P140x6"; p.BraceSection = "L63x63x6";
                    break;
                case ParametricStructureType.SubstationEquipmentSupport:
                    p.Span = 1600; p.Length = 600; p.Height = 2500; p.SubHeight = 300;
                    p.ColumnSection = "HW175x175x7.5x11"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "L63x63x6";
                    break;
                case ParametricStructureType.SubstationBusbarBridge:
                    p.Span = 12000; p.Length = 3200; p.Height = 5500; p.SubHeight = 1200; p.BayCount = 3;
                    p.ColumnSection = "P219x8"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "P114x6";
                    break;
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                    p.Span = 10000; p.Length = 350; p.Height = 7500; p.SubHeight = 1500; p.BayCount = 4;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.SubstationGISPlatform:
                    p.Span = 8000; p.Length = 1800; p.Height = 2800; p.SubHeight = 1100; p.BayCount = 3;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "P48x3.5";
                    break;
                case ParametricStructureType.SubstationTransformerGantry:
                    p.Span = 12000; p.Length = 1200; p.Height = 12500; p.SubHeight = 3000; p.BayCount = 6;
                    p.ColumnSection = "L125x125x10"; p.BeamSection = "L100x100x8"; p.BraceSection = "L63x63x6";
                    break;
                case ParametricStructureType.SubstationCapacitorRack:
                    p.Span = 4800; p.Length = 2200; p.Height = 3600; p.SubHeight = 1000; p.BayCount = 3;
                    p.ColumnSection = "HW175x175x7.5x11"; p.BeamSection = "C14a"; p.BraceSection = "L63x63x6";
                    break;
                case ParametricStructureType.SubstationCableBridge:
                    p.Span = 12000; p.Length = 1400; p.Height = 4200; p.SubHeight = 450; p.BayCount = 2;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C12.6"; p.BraceSection = "C10";
                    break;

                // ---- 扩展行业构件与区域组合 (69..78) ----
                case ParametricStructureType.GableEndWindColumnFrame:
                    p.Span = 18000; p.Length = 6000; p.Height = 6500; p.SubHeight = 1500; p.BayCount = 3;
                    p.ColumnSection = "HN300x150x6.5x9"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "C160x60x20x2.5";
                    break;
                case ParametricStructureType.MezzanineCompositeFrame:
                    p.Span = 9000; p.Length = 12000; p.Height = 4200; p.SubHeight = 1200; p.BayCount = 3;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "HN250x125x6x9";
                    break;
                case ParametricStructureType.CrossoverStairBridge:
                    p.Span = 2400; p.Length = 900; p.Height = 2200; p.SubHeight = 1050; p.BayCount = 2;
                    p.ColumnSection = "HW150x150x7x10"; p.BeamSection = "C200x70x20x2.5"; p.BraceSection = "L50x50x5";
                    break;
                case ParametricStructureType.CantileverInspectionPlatform:
                    p.Span = 2000; p.Length = 3000; p.Height = 4500; p.SubHeight = 1050; p.BayCount = 1;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "L90x90x8";
                    break;
                case ParametricStructureType.HeatExchangerRackFrame:
                    p.Span = 4200; p.Length = 9000; p.Height = 7200; p.SubHeight = 3200; p.BayCount = 2;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "L90x90x8";
                    break;
                case ParametricStructureType.FlareStackGuyedTower:
                    p.Span = 4200; p.Length = 4200; p.Height = 18000; p.SubHeight = 1800; p.BayCount = 8;
                    p.ColumnSection = "P219x8"; p.BeamSection = "L90x90x8"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.ConveyorGalleryTruss:
                    p.Span = 18000; p.Length = 2600; p.Height = 2600; p.SubHeight = 4500; p.BayCount = 6;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "L90x90x8";
                    break;
                case ParametricStructureType.SpaceBarrelVaultTruss:
                    p.Span = 18000; p.Length = 24000; p.Height = 5000; p.SubHeight = 3200; p.BayCount = 6;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "P140x6"; p.BraceSection = "P89x5";
                    break;
                case ParametricStructureType.SubstationSwitchyardAssembly:
                    p.Span = 16000; p.Length = 12000; p.Height = 9500; p.SubHeight = 4800; p.BayCount = 2;
                    p.ColumnSection = "P273x8"; p.BeamSection = "P159x6"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.IndustrialCorridorAssembly:
                    p.Span = 20000; p.Length = 4000; p.Height = 7600; p.SubHeight = 3800; p.BayCount = 4;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "C16a";
                    break;

                // ---- 区域组合构件 ----
                case ParametricStructureType.PlatformAssembly:
                    p.Span = 6000; p.Length = 4500; p.Height = 3000; p.SubHeight = 1050; p.BayCount = 3;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L75x75x6";
                    break;
                case ParametricStructureType.ColumnRowAssembly:
                    p.Span = 7500; p.Length = 30000; p.Height = 9000; p.SubHeight = 6000; p.BayCount = 5;
                    p.ColumnSection = "HW400x400x13x21"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "L125x125x10";
                    break;
                case ParametricStructureType.PipeRackAssembly:
                    p.Span = 6000; p.Length = 24000; p.Height = 8000; p.SubHeight = 3000; p.BayCount = 4;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "HW250x250x9x14"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.StairAssembly:
                    p.Span = 3600; p.Length = 900; p.Height = 3000; p.SubHeight = 1050; p.BayCount = 0;
                    p.ColumnSection = "C200x70x20x2.5"; p.BeamSection = "C200x70x20x2.5"; p.BraceSection = "L50x50x5";
                    break;
                case ParametricStructureType.PortalHallAssembly:
                    p.Span = 12000; p.Length = 24000; p.Height = 6000; p.SubHeight = 1200; p.BayCount = 4;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "L90x90x8";
                    break;
                case ParametricStructureType.WalkwayBridgeAssembly:
                    p.Span = 18000; p.Length = 2000; p.Height = 5000; p.SubHeight = 1050; p.BayCount = 3;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L90x90x8";
                    break;
                case ParametricStructureType.EquipmentFrameAssembly:
                    p.Span = 9000; p.Length = 6000; p.Height = 9000; p.SubHeight = 3000; p.BayCount = 3;
                    p.ColumnSection = "HW250x250x9x14"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L100x100x8";
                    break;
                case ParametricStructureType.CanopyAssembly:
                    p.Span = 15000; p.Length = 4500; p.Height = 4000; p.SubHeight = 600; p.BayCount = 4;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "C160x60x20x2.5";
                    break;

                // ---- Round 3 新增 37 类扩展构件默认参数 (IDs 79..115) ----
                case ParametricStructureType.SingleSlopePortalFrame:
                    p.Span = 18000; p.Length = 6000; p.Height = 7200; p.SubHeight = 1400; p.BayCount = 1;
                    p.ColumnSection = "HN500x200x10x16"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "DPGJ-101";
                    break;
                case ParametricStructureType.HighLowSpanPortalFrame:
                    p.Span = 24000; p.Length = 6000; p.Height = 9000; p.SubHeight = 1500; p.BayCount = 2;
                    p.ColumnSection = "HN600x200x11x17"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "GDGJ-101";
                    break;
                case ParametricStructureType.CranePortalFrame:
                    p.Span = 21000; p.Length = 6000; p.Height = 9500; p.SubHeight = 1600; p.BayCount = 1;
                    p.ColumnSection = "HN600x200x11x17"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "DCGJ-101";
                    break;
                case ParametricStructureType.SkylightPortalFrame:
                    p.Span = 21000; p.Length = 6000; p.Height = 7800; p.SubHeight = 1600; p.BayCount = 1;
                    p.ColumnSection = "HN500x200x10x16"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "HN250x125x6x9";
                    if (!queryExistingTags) p.Tag = "TCGJ-101";
                    break;
                case ParametricStructureType.GableEndColumn:
                    p.Span = 300; p.Length = 300; p.Height = 7500; p.SubHeight = 1500; p.BayCount = 1;
                    p.ColumnSection = "HN300x150x6.5x9"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L63x63x6";
                    if (!queryExistingTags) p.Tag = "SQZ-101";
                    break;
                case ParametricStructureType.WallGirtBeam:
                    p.Span = 6000; p.Length = 200; p.Height = 200; p.SubHeight = 1500; p.BayCount = 1;
                    p.ColumnSection = "C200x70x20x2.5"; p.BeamSection = "C200x70x20x2.5"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "QL-101";
                    break;
                case ParametricStructureType.RoofHorizontalBracing:
                    p.Span = 6000; p.Length = 6000; p.Height = 200; p.SubHeight = 200; p.BayCount = 1;
                    p.ColumnSection = "L75x75x6"; p.BeamSection = "L75x75x6"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "SC-101";
                    break;
                case ParametricStructureType.LongitudinalTieStrut:
                    p.Span = 6000; p.Length = 150; p.Height = 150; p.SubHeight = 150; p.BayCount = 1;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P114x6"; p.BraceSection = "P114x6";
                    if (!queryExistingTags) p.Tag = "XG-101";
                    break;
                case ParametricStructureType.KneeBraceStrut:
                    p.Span = 1600; p.Length = 120; p.Height = 120; p.SubHeight = 120; p.BayCount = 1;
                    p.ColumnSection = "L63x63x6"; p.BeamSection = "L63x63x6"; p.BraceSection = "L63x63x6";
                    if (!queryExistingTags) p.Tag = "YC-101";
                    break;
                case ParametricStructureType.SagRodBracing:
                    p.Span = 1500; p.Length = 100; p.Height = 100; p.SubHeight = 100; p.BayCount = 1;
                    p.ColumnSection = "P32x3.2"; p.BeamSection = "P32x3.2"; p.BraceSection = "P32x3.2";
                    if (!queryExistingTags) p.Tag = "LTJ-101";
                    break;
                case ParametricStructureType.RoofSteelGutter:
                    p.Span = 6000; p.Length = 450; p.Height = 260; p.SubHeight = 1500; p.BayCount = 1;
                    p.ColumnSection = "C20a"; p.BeamSection = "C20a"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "TG-101";
                    break;
                case ParametricStructureType.EccentricBracedFrame:
                    p.Span = 8000; p.Length = 6000; p.Height = 4200; p.SubHeight = 900; p.BayCount = 1;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "F200x200x10";
                    if (!queryExistingTags) p.Tag = "EBF-101";
                    break;
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                    p.Span = 8000; p.Length = 6000; p.Height = 4200; p.SubHeight = 900; p.BayCount = 1;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HN400x200x8x13"; p.BraceSection = "F200x200x10";
                    if (!queryExistingTags) p.Tag = "BRBF-101";
                    break;
                case ParametricStructureType.CompositeFloorBeam:
                    p.Span = 9000; p.Length = 3000; p.Height = 520; p.SubHeight = 120; p.BayCount = 1;
                    p.ColumnSection = "HN400x200x8x13"; p.BeamSection = "HN400x200x8x13"; p.BraceSection = "L63x63x6";
                    if (!queryExistingTags) p.Tag = "ZHL-101";
                    break;
                case ParametricStructureType.OutriggerTruss:
                    p.Span = 12000; p.Length = 1200; p.Height = 4200; p.SubHeight = 3000; p.BayCount = 4;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HW400x400x13x21"; p.BraceSection = "HW300x300x10x15";
                    if (!queryExistingTags) p.Tag = "SBHJ-101";
                    break;
                case ParametricStructureType.BeltTruss:
                    p.Span = 18000; p.Length = 1000; p.Height = 4200; p.SubHeight = 3000; p.BayCount = 6;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "HW350x350x12x19"; p.BraceSection = "HW250x250x9x14";
                    if (!queryExistingTags) p.Tag = "YHJ-101";
                    break;
                case ParametricStructureType.TransferTruss:
                    p.Span = 16000; p.Length = 1200; p.Height = 3800; p.SubHeight = 3000; p.BayCount = 4;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HW400x400x13x21"; p.BraceSection = "HW300x300x10x15";
                    if (!queryExistingTags) p.Tag = "ZHHJ-101";
                    break;
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                    p.Span = 24000; p.Length = 18000; p.Height = 1600; p.SubHeight = 1600; p.BayCount = 6;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P114x6"; p.BraceSection = "P89x5";
                    if (!queryExistingTags) p.Tag = "XFWJ-101";
                    break;
                case ParametricStructureType.TriangularPyramidGrid:
                    p.Span = 24000; p.Length = 20000; p.Height = 1800; p.SubHeight = 1800; p.BayCount = 6;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P114x6"; p.BraceSection = "P89x5";
                    if (!queryExistingTags) p.Tag = "SJZWJ-101";
                    break;
                case ParametricStructureType.HoneycombSpaceGrid:
                    p.Span = 22000; p.Length = 18000; p.Height = 1600; p.SubHeight = 1600; p.BayCount = 6;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P114x6"; p.BraceSection = "P89x5";
                    if (!queryExistingTags) p.Tag = "FWWJ-101";
                    break;
                case ParametricStructureType.SphericalDomeShell:
                    p.Span = 30000; p.Length = 30000; p.Height = 6000; p.SubHeight = 3000; p.BayCount = 8;
                    p.ColumnSection = "P140x6"; p.BeamSection = "P140x6"; p.BraceSection = "P114x6";
                    if (!queryExistingTags) p.Tag = "QMWK-101";
                    break;
                case ParametricStructureType.BeamStringStructure:
                    p.Span = 30000; p.Length = 6000; p.Height = 2800; p.SubHeight = 1400; p.BayCount = 6;
                    p.ColumnSection = "P114x6"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "P48x3.5";
                    if (!queryExistingTags) p.Tag = "ZXL-101";
                    break;
                case ParametricStructureType.TriangularPipeTruss:
                    p.Span = 24000; p.Length = 1800; p.Height = 1800; p.SubHeight = 1800; p.BayCount = 8;
                    p.ColumnSection = "P159x6"; p.BeamSection = "P159x6"; p.BraceSection = "P89x5";
                    if (!queryExistingTags) p.Tag = "SJGHJ-101";
                    break;
                case ParametricStructureType.TrapezoidalPipeTruss:
                    p.Span = 24000; p.Length = 2200; p.Height = 2000; p.SubHeight = 2000; p.BayCount = 8;
                    p.ColumnSection = "P159x6"; p.BeamSection = "P159x6"; p.BraceSection = "P114x6";
                    if (!queryExistingTags) p.Tag = "TXGHJ-101";
                    break;
                case ParametricStructureType.MultiTierPipeRack:
                    p.Span = 6000; p.Length = 18000; p.Height = 9000; p.SubHeight = 3000; p.BayCount = 3;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "DCGL-101";
                    break;
                case ParametricStructureType.FurnaceSteelFrame:
                    p.Span = 8000; p.Length = 6000; p.Height = 12000; p.SubHeight = 4000; p.BayCount = 3;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "LTKJ-101";
                    break;
                case ParametricStructureType.StorageTankShell:
                    p.Span = 12000; p.Length = 12000; p.Height = 12000; p.SubHeight = 2000; p.BayCount = 6;
                    p.ColumnSection = "L100x100x8"; p.BeamSection = "L100x100x8"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "LSCG-101";
                    break;
                case ParametricStructureType.PipeSaddleSupport:
                    p.Span = 1200; p.Length = 400; p.Height = 700; p.SubHeight = 350; p.BayCount = 1;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "C16a"; p.BraceSection = "L63x63x6";
                    if (!queryExistingTags) p.Tag = "GDAZ-101";
                    break;
                case ParametricStructureType.ColdBoxSteelFrame:
                    p.Span = 6000; p.Length = 6000; p.Height = 24000; p.SubHeight = 4000; p.BayCount = 6;
                    p.ColumnSection = "F300x300x12"; p.BeamSection = "C20a"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "LXKJ-101";
                    break;
                case ParametricStructureType.AFrameSubstationGantry:
                    p.Span = 14000; p.Length = 2600; p.Height = 13000; p.SubHeight = 3000; p.BayCount = 6;
                    p.ColumnSection = "P273x8"; p.BeamSection = "L100x100x8"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "RZJG-101";
                    break;
                case ParametricStructureType.FixedPvMountingRack:
                    p.Span = 6000; p.Length = 3200; p.Height = 2200; p.SubHeight = 1100; p.BayCount = 2;
                    p.ColumnSection = "C120x60x20x2.5"; p.BeamSection = "C120x60x20x2.5"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "GFGD-101";
                    break;
                case ParametricStructureType.TrackingPvMountingRack:
                    p.Span = 8000; p.Length = 3400; p.Height = 2000; p.SubHeight = 1000; p.BayCount = 3;
                    p.ColumnSection = "HW150x150x7x10"; p.BeamSection = "F120x120x6"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "GFGZ-101";
                    break;
                case ParametricStructureType.WindTurbineTower:
                    p.Span = 4200; p.Length = 4200; p.Height = 60000; p.SubHeight = 15000; p.BayCount = 4;
                    p.ColumnSection = "P273x8"; p.BeamSection = "P219x8"; p.BraceSection = "L100x100x8";
                    if (!queryExistingTags) p.Tag = "FJTT-101";
                    break;
                case ParametricStructureType.EnergyStoragePlatform:
                    p.Span = 6400; p.Length = 3000; p.Height = 1200; p.SubHeight = 600; p.BayCount = 3;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "C16a";
                    if (!queryExistingTags) p.Tag = "CNPT-101";
                    break;
                case ParametricStructureType.PedestrianOverpassBridge:
                    p.Span = 24000; p.Length = 4000; p.Height = 5500; p.SubHeight = 1200; p.BayCount = 8;
                    p.ColumnSection = "P273x8"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "P48x3.5";
                    if (!queryExistingTags) p.Tag = "RXTQ-101";
                    break;
                case ParametricStructureType.CurtainWallMullionFrame:
                    p.Span = 3600; p.Length = 300; p.Height = 4500; p.SubHeight = 1500; p.BayCount = 3;
                    p.ColumnSection = "F150x150x8"; p.BeamSection = "F100x100x6"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "MQLG-101";
                    break;
                case ParametricStructureType.BillboardTrafficPole:
                    p.Span = 6500; p.Length = 2400; p.Height = 7500; p.SubHeight = 6200; p.BayCount = 1;
                    p.ColumnSection = "P273x8"; p.BeamSection = "P219x8"; p.BraceSection = "P114x6";
                    if (!queryExistingTags) p.Tag = "XHDG-101";
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    p.Span = 30000; p.Length = 10000; p.Height = 1400; p.SubHeight = 2000; p.BayCount = 15;
                    p.ColumnSection = "HN350x175x7x11"; p.BeamSection = "HN600x250x12x20"; p.BraceSection = "HN250x125x6x9";
                    if (!queryExistingTags) p.Tag = "GXLS-101";
                    break;
                case ParametricStructureType.SteelBoxGirderBridge:
                    p.Span = 30000; p.Length = 12000; p.Height = 1800; p.SubHeight = 2500; p.BayCount = 12;
                    p.ColumnSection = "HN400x200x8x13"; p.BeamSection = "HN700x300x13x24"; p.BraceSection = "HN300x150x6.5x9";
                    if (!queryExistingTags) p.Tag = "GXL-101";
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    p.Span = 45000; p.Length = 22000; p.Height = 2000; p.SubHeight = 2500; p.BayCount = 18;
                    p.ColumnSection = "HN450x200x9x14"; p.BeamSection = "HN800x300x14x26"; p.BraceSection = "HN350x175x7x11";
                    if (!queryExistingTags) p.Tag = "GXLM-101";
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    p.Span = 90000; p.Length = 28000; p.Height = 3000; p.SubHeight = 2500; p.BayCount = 36;
                    p.ColumnSection = "HN500x200x10x16"; p.BeamSection = "HN900x300x16x28"; p.BraceSection = "HN400x200x8x13";
                    if (!queryExistingTags) p.Tag = "GXLX-101";
                    break;
                case ParametricStructureType.SteelTiedArchBridge:
                    p.Span = 80000; p.Length = 12000; p.Height = 16000; p.SubHeight = 1200; p.BayCount = 17;
                    p.ColumnSection = "P114x6"; p.BeamSection = "P273x10"; p.BraceSection = "P219x8";
                    if (!queryExistingTags) p.Tag = "XGG-101";
                    break;
                case ParametricStructureType.SteelTrussGirderBridge:
                    p.Span = 60000; p.Length = 10000; p.Height = 8000; p.SubHeight = 600; p.BayCount = 8;
                    p.ColumnSection = "HW400x400x13x21"; p.BeamSection = "HN600x300x12x20"; p.BraceSection = "HW300x300x10x15";
                    if (!queryExistingTags) p.Tag = "GHL-101";
                    break;
                case ParametricStructureType.SlabSpiralStair:
                    p.Span = 3600; p.Length = 1100; p.Height = 4500; p.BayCount = 6;
                    p.ColumnSection = "HN200x100x5.5x8"; p.BeamSection = "HN200x100x5.5x8"; p.BraceSection = "P32x3.2";
                    if (!queryExistingTags) p.Tag = "BLT-101";
                    break;
                case ParametricStructureType.GratingPlateLayout:
                    p.Span = 6000; p.Length = 3000; p.Height = 3500; p.BayCount = 6;
                    p.ColumnSection = "HN250x125x6x9"; p.BeamSection = "HN200x100x5.5x8"; p.BraceSection = "L50x50x5";
                    if (!queryExistingTags) p.Tag = "GSB-101";
                    break;
                case ParametricStructureType.RoofAccessLadder:
                    p.Span = 1200; p.Length = 600; p.Height = 6500; p.BayCount = 4;
                    p.ColumnSection = "L63x63x6"; p.BeamSection = "L50x50x5"; p.BraceSection = "P32x3.2";
                    if (!queryExistingTags) p.Tag = "SDT-101";
                    break;
                case ParametricStructureType.AngleSteelRoofTruss:
                    p.Span = 24000; p.Length = 1500; p.Height = 2800; p.BayCount = 8;
                    p.ColumnSection = "2L100x100x8"; p.BeamSection = "2L90x90x8"; p.BraceSection = "2L75x75x6";
                    if (!queryExistingTags) p.Tag = "JGWJ-101";
                    break;
                case ParametricStructureType.SteelTransferGirderTruss:
                    p.Span = 18000; p.Length = 1200; p.Height = 2400; p.BayCount = 6;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HW300x300x10x15"; p.BraceSection = "HW250x250x9x14";
                    if (!queryExistingTags) p.Tag = "GTJ-101";
                    break;
                case ParametricStructureType.RoofSkylightFrame:
                    p.Span = 12000; p.Length = 3000; p.Height = 2200; p.BayCount = 4;
                    p.ColumnSection = "HN250x125x6x9"; p.BeamSection = "HN200x100x5.5x8"; p.BraceSection = "L63x63x6";
                    if (!queryExistingTags) p.Tag = "TCJ-101";
                    break;
                case ParametricStructureType.SteppedLatticeColumn:
                    p.Span = 3000; p.Length = 1400; p.Height = 14500; p.BayCount = 6;
                    p.ColumnSection = "HW400x400x13x21"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "L90x90x8";
                    if (!queryExistingTags) p.Tag = "GGJ-101";
                    break;
                case ParametricStructureType.CraneTrussGirderBrake:
                    p.Span = 18000; p.Length = 1800; p.Height = 2200; p.BayCount = 6;
                    p.ColumnSection = "HN450x200x9x14"; p.BeamSection = "HN350x175x7x11"; p.BraceSection = "L100x100x8";
                    if (!queryExistingTags) p.Tag = "DCLH-101";
                    break;
                case ParametricStructureType.SphericalTankLegSupport:
                    p.Span = 12000; p.Length = 12000; p.Height = 7500; p.BayCount = 5;
                    p.ColumnSection = "P426x12"; p.BeamSection = "P219x8"; p.BraceSection = "P114x6";
                    if (!queryExistingTags) p.Tag = "QGZZ-101";
                    break;
                case ParametricStructureType.TransmissionLineTower:
                    p.Span = 6000; p.Length = 6000; p.Height = 28000; p.BayCount = 6;
                    p.ColumnSection = "L160x160x12"; p.BeamSection = "L125x125x10"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "SDTT-101";
                    break;
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                    p.Span = 40000; p.Length = 12000; p.Height = 2200; p.BayCount = 10;
                    p.ColumnSection = "HN500x200x10x16"; p.BeamSection = "HN400x200x8x13"; p.BraceSection = "HN300x150x6.5x9";
                    if (!queryExistingTags) p.Tag = "ZHLQ-101";
                    break;
                case ParametricStructureType.SteelBridgePierCapBeam:
                    p.Span = 4000; p.Length = 11000; p.Height = 9500; p.BayCount = 2;
                    p.ColumnSection = "BOX600x400x18x24"; p.BeamSection = "BOX600x400x18x24"; p.BraceSection = "HN500x200x10x16";
                    if (!queryExistingTags) p.Tag = "GQD-101";
                    break;
                case ParametricStructureType.BulkTransferStationFrame:
                    p.Span = 9000; p.Length = 8000; p.Height = 16000; p.BayCount = 4;
                    p.ColumnSection = "HW350x350x12x19"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "F200x200x10";
                    if (!queryExistingTags) p.Tag = "ZYZ-101";
                    break;
                case ParametricStructureType.BoilerSteelFrame:
                    p.Span = 16000; p.Length = 14000; p.Height = 36000; p.BayCount = 5;
                    p.ColumnSection = "BOX500x300x14x20"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "HW300x300x10x15";
                    if (!queryExistingTags) p.Tag = "GLGJ-101";
                    break;
                case ParametricStructureType.OffshoreJacketFoundation:
                    p.Span = 14000; p.Length = 14000; p.Height = 26000; p.BayCount = 4;
                    p.ColumnSection = "P426x12"; p.BeamSection = "P325x10"; p.BraceSection = "P273x8";
                    if (!queryExistingTags) p.Tag = "DGJ-101";
                    break;
                case ParametricStructureType.TubularTransmissionTower500kV:
                    p.Span = 10000; p.Length = 9500; p.Height = 48000; p.BayCount = 6;
                    p.ColumnSection = "P480x12"; p.BeamSection = "P219x8"; p.BraceSection = "P140x6";
                    if (!queryExistingTags) p.Tag = "ZG500-101";
                    break;
                case ParametricStructureType.SubstationGantry500kV:
                    p.Span = 26000; p.Length = 5200; p.Height = 24200; p.BayCount = 2;
                    p.ColumnSection = "P426x12"; p.BeamSection = "P273x8"; p.BraceSection = "P114x5";
                    if (!queryExistingTags) p.Tag = "GJ500-101";
                    break;
                case ParametricStructureType.GantryEndColumn500kV:
                    p.Span = 5200; p.Length = 2400; p.Height = 24200; p.BayCount = 6;
                    p.ColumnSection = "P480x12"; p.BeamSection = "P159x6"; p.BraceSection = "P114x5";
                    if (!queryExistingTags) p.Tag = "GZ1-101";
                    break;
                case ParametricStructureType.GantryMidColumn500kV:
                    p.Span = 5050; p.Length = 1500; p.Height = 24200; p.BayCount = 6;
                    p.ColumnSection = "P480x12"; p.BeamSection = "P159x6"; p.BraceSection = "P114x5";
                    if (!queryExistingTags) p.Tag = "GZ2-101";
                    break;
                case ParametricStructureType.GantryLatticeBeam500kV:
                    p.Span = 26000; p.Length = 1550; p.Height = 2100; p.BayCount = 12;
                    p.ColumnSection = "P273x8"; p.BeamSection = "P219x8"; p.BraceSection = "P114x5";
                    if (!queryExistingTags) p.Tag = "GL1-101";
                    break;
                case ParametricStructureType.GantryBeamWalkway500kV:
                    p.Span = 6982; p.Length = 400; p.Height = 120; p.BayCount = 7;
                    p.ColumnSection = "L50x50x5"; p.BeamSection = "L50x50x5"; p.BraceSection = "P32x3.2";
                    if (!queryExistingTags) p.Tag = "GDB-101";
                    break;
                case ParametricStructureType.GantryGroundWirePost500kV:
                    p.Span = 1000; p.Length = 1000; p.Height = 7800; p.BayCount = 1;
                    p.ColumnSection = "P480x12"; p.BeamSection = "P114x5"; p.BraceSection = "P89x4";
                    if (!queryExistingTags) p.Tag = "DZ1-101";
                    break;
                case ParametricStructureType.TaperedLightningRod500kV:
                    p.Span = 1200; p.Length = 1200; p.Height = 25800; p.BayCount = 6;
                    p.ColumnSection = "P480x12"; p.BeamSection = "P299x10"; p.BraceSection = "P127x5";
                    if (!queryExistingTags) p.Tag = "BLZ1-101";
                    break;
                case ParametricStructureType.GantryAccessLadder500kV:
                    p.Span = 800; p.Length = 440; p.Height = 12000; p.BayCount = 5;
                    p.ColumnSection = "L70x70x6"; p.BeamSection = "P42x3.5"; p.BraceSection = "P25x2.5";
                    if (!queryExistingTags) p.Tag = "GT-101";
                    break;
                case ParametricStructureType.DirectAirCoolingPlatform:
                    p.Span = 24000; p.Length = 20000; p.Height = 18000; p.BayCount = 3;
                    p.ColumnSection = "BOX500x300x14x20"; p.BeamSection = "HN500x200x10x16"; p.BraceSection = "HW200x200x8x12";
                    if (!queryExistingTags) p.Tag = "ACC-101";
                    break;
                case ParametricStructureType.CoalBunkerSteelHopper:
                    p.Span = 6000; p.Length = 6000; p.Height = 8500; p.BayCount = 4;
                    p.ColumnSection = "HN400x200x8x13"; p.BeamSection = "HN250x125x6x9"; p.BraceSection = "L100x100x8";
                    if (!queryExistingTags) p.Tag = "YMD-101";
                    break;
                case ParametricStructureType.LoadingRackPlatform:
                    p.Span = 18000; p.Length = 3200; p.Height = 7600; p.BayCount = 3;
                    p.ColumnSection = "HW300x300x10x15"; p.BeamSection = "HN300x150x6.5x9"; p.BraceSection = "L75x75x6";
                    if (!queryExistingTags) p.Tag = "ZT-101";
                    break;
                case ParametricStructureType.BlastFurnaceSteelFrame:
                    p.Span = 14000; p.Length = 14000; p.Height = 32000; p.BayCount = 5;
                    p.ColumnSection = "BOX500x300x14x20"; p.BeamSection = "HN600x200x11x17"; p.BraceSection = "HW250x250x9x14";
                    if (!queryExistingTags) p.Tag = "GLK-101";
                    break;
                case ParametricStructureType.EspScrReactorSteelFrame:
                    p.Span = 16000; p.Length = 12000; p.Height = 22000; p.BayCount = 3;
                    p.ColumnSection = "BOX500x300x14x20"; p.BeamSection = "HN450x200x9x14"; p.BraceSection = "HW200x200x8x12";
                    if (!queryExistingTags) p.Tag = "SCR-101";
                    break;
                case ParametricStructureType.CableStayedBridgePylonAnchor:
                    p.Span = 6000; p.Length = 18000; p.Height = 45000; p.BayCount = 6;
                    p.ColumnSection = "BOX800x500x20x28"; p.BeamSection = "BOX800x500x20x28"; p.BraceSection = "P273x8";
                    if (!queryExistingTags) p.Tag = "XLT-101";
                    break;
                case ParametricStructureType.HighwaySignGantry:
                    p.Span = 24000; p.Length = 1200; p.Height = 6200; p.BayCount = 10;
                    p.ColumnSection = "P325x10"; p.BeamSection = "P219x8"; p.BraceSection = "P89x4";
                    if (!queryExistingTags) p.Tag = "ETC-101";
                    break;
                case ParametricStructureType.RebarTrussDeckUnit:
                    p.Span = 3600; p.Length = 600; p.Height = 120; p.BayCount = 3;
                    p.ColumnSection = "P25x2.5"; p.BeamSection = "P25x2.5"; p.BraceSection = "P25x2.5";
                    if (!queryExistingTags) p.Tag = "TD-101";
                    break;
                case ParametricStructureType.RidgeVentilatorFrame:
                    p.Span = 18000; p.Length = 4500; p.Height = 2800; p.BayCount = 6;
                    p.ColumnSection = "HN200x100x5.5x8"; p.BeamSection = "HN200x100x5.5x8"; p.BraceSection = "L63x63x5";
                    if (!queryExistingTags) p.Tag = "QL-101";
                    break;
                case ParametricStructureType.FlexibleCablePvSupport:
                    p.Span = 24000; p.Length = 3400; p.Height = 3200; p.BayCount = 6;
                    p.ColumnSection = "HW200x200x8x12"; p.BeamSection = "P32x3.2"; p.BraceSection = "C120x50x20x2.0";
                    if (!queryExistingTags) p.Tag = "RXPV-101";
                    break;
            }

            return p;
        }

        private static bool PromptAndBindCurve(Editor ed, SteelStructureParams p)
        {
            bool helix = p.StructureType == ParametricStructureType.SpiralSteelMember;
            PromptEntityOptions peo = new PromptEntityOptions(
                helix
                    ? "\n选择作为路径的螺旋线: "
                    : "\n选择作为路径的圆弧、圆或圆弧多段线: ");
            peo.SetRejectMessage(helix ? "\n请选择螺旋线。" : "\n请选择圆弧、圆或圆弧多段线。");
            if (helix)
            {
                peo.AddAllowedClass(typeof(Helix), false);
            }
            else
            {
                peo.AddAllowedClass(typeof(Arc), false);
                peo.AddAllowedClass(typeof(Circle), false);
                peo.AddAllowedClass(typeof(Polyline), false);
            }
            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status != PromptStatus.OK) return false;

            using (Transaction tr = ed.Document.Database.TransactionManager.StartTransaction())
            {
                Curve curve = tr.GetObject(per.ObjectId, OpenMode.ForRead) as Curve;
                string error = null;
                bool ok = curve != null && CurveSweepService.TryBindPickedCurve(p, curve, out error);
                tr.Commit();
                if (!ok)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] " + (string.IsNullOrEmpty(error) ? "无法使用这条曲线。" : error));
                    return false;
                }
            }
            return true;
        }

        /// <summary>把建模过程中的告警（例如布尔合并失败导致构件缺失）回显给用户。</summary>
        private static void ReportBuildWarnings(Editor ed)
        {
            if (ed == null) return;
            if (SteelStructureBuilder.LastBuildWarnings == null) return;
            foreach (string warning in SteelStructureBuilder.LastBuildWarnings)
            {
                ed.WriteMessage($"\n[SteelStructureSuite] 建模告警：{warning}");
            }
        }

        private static ObjectId PickParametricStructure(Editor ed, Database db, string prompt)
        {
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                foreach (ObjectId id in implied.Value.GetObjectIds())
                {
                    if (IsParametricSolid(db, id)) return id;
                }
            }

            PromptEntityOptions peo = new PromptEntityOptions(prompt);
            peo.SetRejectMessage("\n请选择参数化钢结构构件。");
            peo.AddAllowedClass(typeof(Solid3d), false);
            peo.AddAllowedClass(typeof(BlockReference), false);
            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status == PromptStatus.OK && IsParametricSolid(db, per.ObjectId))
            {
                return per.ObjectId;
            }
            return ObjectId.Null;
        }

        [CommandMethod("SS_SUPPORT_TO_2D", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void ConvertPipeSupportTo2DPlan()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var supportItems = new List<Tuple<ObjectId, SteelStructureParams>>();

                // 优先读取预选集，否则交互框选三维管道支吊架
                PromptSelectionResult psr = ed.SelectImplied();
                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                {
                    var pso = new PromptSelectionOptions
                    {
                        MessageForAdding = "\n请选择需要原位转俯视二维图的三维管道支吊架: "
                    };
                    var filter = new SelectionFilter(new[]
                    {
                        new TypedValue((int)DxfCode.Operator, "<or"),
                        new TypedValue((int)DxfCode.Start, "3DSOLID"),
                        new TypedValue((int)DxfCode.Start, "INSERT"),
                        new TypedValue((int)DxfCode.Operator, "or>")
                    });
                    psr = ed.GetSelection(pso, filter);
                }

                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                    return;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in psr.Value.GetObjectIds())
                    {
                        if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                            SteelDataStorage.TryReadParams(ent, out SteelStructureParams prm) &&
                            PipeSupportBuilder.IsPipeSupportType(prm.StructureType))
                        {
                            supportItems.Add(Tuple.Create(id, prm));
                        }
                    }
                    tr.Commit();
                }

                if (supportItems.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite] 未识别到有效的参数化三维管道支吊架对象。\n");
                    return;
                }

                var pko = new PromptKeywordOptions("\n是否保留原三维管道支吊架? [保留(K)/删除(D)] <保留>: ");
                pko.Keywords.Add("Keep", "K", "保留(K)");
                pko.Keywords.Add("Delete", "D", "删除(D)");
                pko.Keywords.Default = "Keep";
                pko.AllowNone = true;
                PromptResult pkr = ed.GetKeywords(pko);
                if (pkr.Status == PromptStatus.Cancel) return;
                bool delete3d = pkr.Status == PromptStatus.OK &&
                                string.Equals(pkr.StringResult, "Delete", StringComparison.OrdinalIgnoreCase);

                int convertedCount = 0;
                int total2dEntities = 0;
                using (DocumentLock dl = doc.LockDocument())
                {
                    foreach (var item in supportItems)
                    {
                        ObjectId solidId = item.Item1;
                        SteelStructureParams prm = item.Item2;
                        List<ObjectId> created = SteelHlrDrawingService.GenerateSupportInPlacePlan2D(
                            db, prm, out ObjectId primaryAnchorId);
                        if (created.Count == 0) continue;

                        convertedCount++;
                        total2dEntities += created.Count;

                        if (delete3d)
                        {
                            // 删除原三维实体时，将完整参数 XData 无损迁移到俯视二维主图元，保持 XData 关联不断裂
                            using (Transaction tr = db.TransactionManager.StartTransaction())
                            {
                                if (!primaryAnchorId.IsNull &&
                                    tr.GetObject(primaryAnchorId, OpenMode.ForWrite) is Entity anchorEnt)
                                {
                                    SteelDataStorage.WriteParams(tr, anchorEnt, prm);
                                }
                                if (tr.GetObject(solidId, OpenMode.ForWrite) is Entity srcEnt && !srcEnt.IsErased)
                                {
                                    srcEnt.Erase();
                                }
                                tr.Commit();
                            }
                        }
                    }
                }

                ed.Regen();
                string modeDesc = delete3d ? "已删除原三维对象并将 XData 迁移至二维主图元" : "已保留原三维对象及 XData 关联";
                ed.WriteMessage($"\n[SteelStructureSuite] 已为 {convertedCount} 个管道支吊架原位生成俯视二维图（共 {total2dEntities} 个图元，{modeDesc}）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ModelingCommands.SS_SUPPORT_TO_2D", ex);
                ed.WriteMessage($"\n[SteelStructureSuite] 命令 SS_SUPPORT_TO_2D 执行异常：{ex.Message}\n");
            }
        }

        private static bool IsParametricSolid(Database db, ObjectId id)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Entity ent &&
                    SteelDataStorage.TryReadParams(ent, out SteelStructureParams _))
                {
                    tr.Commit();
                    return true;
                }
                tr.Commit();
            }
            return false;
        }
    }
}
