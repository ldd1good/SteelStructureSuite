using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Views;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.ConnectionDetailingCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// 节点深化、工业管道支吊架、特种参数化构件与工程协同命令入口（兼容 AutoCAD / ZWCAD）：
    /// 1. 12 类深化节点：SS_CONN_DETAIL 总入口 + 12 类直达命令（WPF 实时调参 → 三维 Solid3d 建模 → 联动登记 → DWG 详图/计算书导出）
    /// 2. 8 类新增工业管道支吊架：SS_PS_SPRING/CONSTSPRING/GUIDE/ANCHOR/PTFE/CRYO/RISER/SWAY(SS_PS_SWAYBRACE)（三维 Solid3d + DWG + 计算书）
    /// 3. 8 类新增特种参数化构件：SS_COMP_GRID/BOXBEAM/LATTICE/PURLIN/MONORAIL/CHIMNEY/SKID/SILO（三维 Solid3d + DWG + 计算书）
    /// 4. 联动、编号、批量报告/出图与规范速查：SS_CONN_SYNC / SS_CONN_RENUMBER / SS_CONN_REPORT / SS_CONN_DXF / SS_STANDARDS
    /// </summary>
    public class ConnectionDetailingCommands
    {
        private static int _nodeSeq = 1;
        private static int _pipeSupportSeq = 1;
        private static int _componentSeq = 1;
        private static bool _calcExportHintShown;

        private static readonly ConnectionLinkageManager LinkageManager = new ConnectionLinkageManager();
        private static readonly Dictionary<string, MemberSnapshot> SessionMemberSnapshots =
            new Dictionary<string, MemberSnapshot>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<ConnectionDetailingPackage> SessionConnectionPackages =
            new List<ConnectionDetailingPackage>();
        private static readonly List<PipeSupportEngineeringResult> SessionPipeSupports =
            new List<PipeSupportEngineeringResult>();
        private static readonly List<ParametricComponentResult> SessionComponents =
            new List<ParametricComponentResult>();

        private static string RootExportDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "SteelStructureSuite_Engineering");

        /// <summary>节点库：按 5 大分类浏览 32 类节点的真实图片，选定后执行对应节点命令。</summary>
        [CommandMethod("SS_CONN_CATALOG", CommandFlags.Modal)]
        public void OpenConnectionCatalog()
        {
            try
            {
                var catalog = new ConnectionCatalogWindow();
                if (UserSettings.ShowModalWindowOnAutoCad(catalog) != true) return;
                if (string.IsNullOrWhiteSpace(catalog.SelectedCommandName)) return;

                Application.DocumentManager.MdiActiveDocument?.SendStringToExecute(
                    catalog.SelectedCommandName.Trim() + " ", true, false, true);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_CATALOG", ex);
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 命令 SS_CONN_CATALOG 执行异常：{ex.Message}\n");
            }
        }

        // =====================================================================
        // 一、12 类深化节点命令（总入口 + 12 类直达命令，兼容简写与 Ribbon 菜单名）
        // =====================================================================

        private static readonly Tuple<string, string>[] CoreConnectionTypes =
        {
            Tuple.Create("EP", "梁柱端板连接"),
            Tuple.Create("WB", "梁柱栓焊混合连接"),
            Tuple.Create("SP", "单剪板铰接连接"),
            Tuple.Create("GP", "支撑节点板连接"),
            Tuple.Create("BS", "主梁等强拼接"),
            Tuple.Create("CB", "外露式柱脚节点"),
            Tuple.Create("DA", "双角钢连接"),
            Tuple.Create("CS", "柱身对接拼接"),
            Tuple.Create("RG", "门刚屋脊节点"),
            Tuple.Create("CR", "柱牛腿节点"),
            Tuple.Create("KT", "管桁架KT相贯节点"),
            Tuple.Create("EB", "埋入式柱脚节点")
        };

        private static string GetConnectionTypeLabel(string key)
        {
            foreach (var item in CoreConnectionTypes)
            {
                if (string.Equals(item.Item1, key, StringComparison.OrdinalIgnoreCase))
                    return item.Item2;
            }
            return key;
        }

        private static string InferConnectionKeyFromMembers(PickedMemberInfo mainInfo, PickedMemberInfo secInfo)
        {
            if (mainInfo == null) return "EP";
            bool mainVertical = mainInfo.IsColumn;
            bool mainTubular = mainInfo.IsTubular || ConnectionSelectionRules.IsTubularSectionName(mainInfo.Section?.Name);

            if (secInfo == null)
                return mainVertical ? "CB" : "BS";

            bool secVertical = secInfo.IsColumn;
            bool secHorizontal = secInfo.IsHorizontal;
            bool secInclined = secInfo.IsInclined;
            bool secTubular = secInfo.IsTubular || ConnectionSelectionRules.IsTubularSectionName(secInfo.Section?.Name);

            if (mainTubular && secTubular) return "KT";
            if (mainVertical && secVertical) return "CS";
            if (mainVertical && secInclined) return "GP";
            if (mainVertical && secHorizontal) return "EP";

            if (!mainVertical && secHorizontal)
            {
                double dot = Math.Abs(mainInfo.Axis.GetNormal().DotProduct(secInfo.Axis.GetNormal()));
                return dot >= 0.85 ? "BS" : "SP";
            }
            if (secInclined) return "GP";
            return "EP";
        }

        [CommandMethod("SS_CONN_DETAIL", CommandFlags.Modal)]
        public void RunConnectionDetailing()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            var pko = new PromptKeywordOptions(
                "\n请选择节点类型或自动推断 [自动推断(Auto)/端板(EP)/栓焊(WB)/单剪板(SP)/节点板(GP)/梁拼接(BS)/柱脚(CB)/双角钢(DA)/柱拼接(CS)/屋脊(RG)/牛腿(CR)/管桁架(KT)/埋入柱脚(EB)] <Auto>: ");
            pko.Keywords.Add("Auto", "A", "自动推断(Auto)");
            foreach (var item in CoreConnectionTypes)
                pko.Keywords.Add(item.Item1, item.Item1, $"{item.Item2}({item.Item1})");
            pko.Keywords.Default = "Auto";
            pko.AllowNone = true;

            PromptResult pkr = ed.GetKeywords(pko);
            if (pkr.Status == PromptStatus.Cancel)
            {
                ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消操作。\n");
                return;
            }

            string selectedKey = (pkr.Status == PromptStatus.OK && !string.IsNullOrWhiteSpace(pkr.StringResult))
                ? pkr.StringResult.Trim().ToUpperInvariant()
                : "AUTO";

            if (!string.Equals(selectedKey, "AUTO", StringComparison.OrdinalIgnoreCase))
            {
                ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 已选择节点类型: {selectedKey}（{GetConnectionTypeLabel(selectedKey)}）。\n");
                ExecuteConnectionCommand(selectedKey);
                return;
            }

            // 自动推断模式：先拾取主构件与可选次构件，自动推断节点类型并允许二次确认或切换
            PickedMemberInfo preMain = null;
            PickedMemberInfo preSec = null;
            if (TryPickMemberWithGeometry(db, ed, "\n请选择主构件（立柱/主梁，回车跳过直接选择类型）: ", out PickedMemberInfo pickedMain))
            {
                preMain = pickedMain;
                if (TryPickMemberWithGeometry(db, ed, "\n请选择次构件（横梁/斜撑，回车按单构件自动推断）: ", out PickedMemberInfo pickedSec))
                {
                    preSec = pickedSec;
                }
            }

            string inferredKey = InferConnectionKeyFromMembers(preMain, preSec);
            string inferredLabel = GetConnectionTypeLabel(inferredKey);
            ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 自动推断节点类型: {inferredKey}（{inferredLabel}）。\n");

            var confirmPko = new PromptKeywordOptions(
                $"\n确认节点类型 {inferredKey}({inferredLabel}) 或改选 [确认(Y)/EP/WB/SP/GP/BS/CB/DA/CS/RG/CR/KT/EB] <Y>: ");
            confirmPko.Keywords.Add("Y", "Y", "确认(Y)");
            foreach (var item in CoreConnectionTypes)
                confirmPko.Keywords.Add(item.Item1, item.Item1, $"{item.Item2}({item.Item1})");
            confirmPko.Keywords.Default = "Y";
            confirmPko.AllowNone = true;

            PromptResult confirmRes = ed.GetKeywords(confirmPko);
            if (confirmRes.Status == PromptStatus.Cancel)
            {
                ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消节点深化操作。\n");
                return;
            }

            string finalKey = (confirmRes.Status == PromptStatus.OK &&
                               !string.IsNullOrWhiteSpace(confirmRes.StringResult) &&
                               !string.Equals(confirmRes.StringResult, "Y", StringComparison.OrdinalIgnoreCase))
                ? confirmRes.StringResult.Trim().ToUpperInvariant()
                : inferredKey;

            ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 执行节点类型: {finalKey}（{GetConnectionTypeLabel(finalKey)}）。\n");
            ExecuteConnectionCommand(finalKey, preMain, preSec);
        }

        [CommandMethod("SS_CONN_EDIT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void RunEditConnection()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var peo = new PromptEntityOptions("\n请选择图面中要修改的参数化节点（任意钢板或螺栓）: ")
                {
                    AllowNone = false
                };
                PromptEntityResult per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK || per.ObjectId.IsNull) return;

                EditConnectionEntity(db, ed, per.ObjectId);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_EDIT", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 节点修改] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>原位修改图面已放置的参数化节点（供 SS_CONN_EDIT 与 SS_EDIT 统一调用）。</summary>
        public static bool EditConnectionEntity(Database db, Editor ed, ObjectId pickedId)
        {
            if (db == null || ed == null || pickedId.IsNull) return false;

            StoredConnectionRecord record = null;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(pickedId, OpenMode.ForRead) is Entity ent)
                {
                    ConnectionDataStorage.TryReadConnectionData(tr, ent, out record);
                }
                tr.Commit();
            }

            if (record == null) return false;

            bool mainAlive = string.IsNullOrWhiteSpace(record.MainHandle) ||
                             record.MainHandle.StartsWith("M-", StringComparison.OrdinalIgnoreCase) ||
                             BraceDataStorage.TryResolveHandleObjectId(db, record.MainHandle, out _);
            bool secAlive = string.IsNullOrWhiteSpace(record.SecondaryHandle) ||
                            record.SecondaryHandle.StartsWith("S-", StringComparison.OrdinalIgnoreCase) ||
                            BraceDataStorage.TryResolveHandleObjectId(db, record.SecondaryHandle, out _);
            string linkNote = (!mainAlive || !secAlive)
                ? "⚠ 原关联主/次构件已从图面删除，当前按缓存截面与坐标独立编辑"
                : string.Empty;

            var win = new ConnectionDetailEditWindow(record.Input, isEditMode: true, linkageStatusNote: linkNote);
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true) return true;

            ConnectionDesignInput updatedInput = win.DesignInput;
            ConnectionCalculationResult calc = win.LatestCalculation ?? ConnectionCalculationService.Calculate(updatedInput);

            Document doc = Application.DocumentManager.MdiActiveDocument;
            using (DocumentLock dl = doc?.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                ConnectionDataStorage.DeleteConnectionGroup(db, tr, record);

                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                StoredConnectionRecord rebuilt = Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                    db,
                    tr,
                    ms,
                    record.Origin,
                    record.MainAxis,
                    record.SecondaryAxis,
                    updatedInput,
                    calc,
                    record.MainHandle,
                    record.SecondaryHandle,
                    record.GroupName);

                tr.Commit();
                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite 节点修改] 已更新节点 {updatedInput.ConnectionId} ({updatedInput.NodeLabel})，共 {rebuilt.MemberEntityIds.Count} 个实体。\n");
            }

            return true;
        }

        [CommandMethod("SS_CONN_EP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_ENDPLATE", CommandFlags.Modal)]
        public void RunConnEndPlate() => ExecuteConnectionCommand("EP");

        [CommandMethod("SS_CONN_WB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_WELDBOLT", CommandFlags.Modal)]
        public void RunConnWeldedBolted() => ExecuteConnectionCommand("WB");

        [CommandMethod("SS_CONN_SP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_SHEARPLATE", CommandFlags.Modal)]
        public void RunConnShearPlate() => ExecuteConnectionCommand("SP");

        [CommandMethod("SS_CONN_GP", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_GUSSET", CommandFlags.Modal)]
        public void RunConnGussetPlate() => ExecuteConnectionCommand("GP");

        [CommandMethod("SS_CONN_BS", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_BEAMSPLICE", CommandFlags.Modal)]
        public void RunConnBeamSplice() => ExecuteConnectionCommand("BS");

        [CommandMethod("SS_CONN_CB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_BASEPLATE", CommandFlags.Modal)]
        public void RunConnColumnBase() => ExecuteConnectionCommand("CB");

        [CommandMethod("SS_CONN_DA", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_DBLANGLE", CommandFlags.Modal)]
        public void RunConnDoubleAngle() => ExecuteConnectionCommand("DA");

        [CommandMethod("SS_CONN_CS", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_COLSPLICE", CommandFlags.Modal)]
        public void RunConnColumnSplice() => ExecuteConnectionCommand("CS");

        [CommandMethod("SS_CONN_RG", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_RIDGE", CommandFlags.Modal)]
        public void RunConnPortalRidge() => ExecuteConnectionCommand("RG");

        [CommandMethod("SS_CONN_CR", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_CORBEL", CommandFlags.Modal)]
        public void RunConnCorbel() => ExecuteConnectionCommand("CR");

        [CommandMethod("SS_CONN_KT", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_KTJOINT", CommandFlags.Modal)]
        public void RunConnTubularKT() => ExecuteConnectionCommand("KT");

        [CommandMethod("SS_CONN_EB", CommandFlags.Modal)]
        [CommandMethod("SS_CONN_EMBEDBASE", CommandFlags.Modal)]
        public void RunConnEmbeddedBase() => ExecuteConnectionCommand("EB");

        [CommandMethod("SS_CONN_FLUSH_EP", CommandFlags.Modal)]
        public void RunConnFlushEndPlate() => ExecuteConnectionCommand("FLUSH_EP");

        [CommandMethod("SS_CONN_FLANGE_PL", CommandFlags.Modal)]
        public void RunConnFlangePlateMoment() => ExecuteConnectionCommand("FLANGE_PL");

        [CommandMethod("SS_CONN_RBS_DOGBONE", CommandFlags.Modal)]
        public void RunConnRbsDogbone() => ExecuteConnectionCommand("RBS_DOGBONE");

        [CommandMethod("SS_CONN_BASE_PIN", CommandFlags.Modal)]
        public void RunConnColumnBasePinned() => ExecuteConnectionCommand("BASE_PIN");

        [CommandMethod("SS_CONN_BASE_ENCASED", CommandFlags.Modal)]
        public void RunConnColumnBaseEncased() => ExecuteConnectionCommand("BASE_ENCASED");

        [CommandMethod("SS_CONN_BASE_SOCKET", CommandFlags.Modal)]
        public void RunConnColumnBaseSocket() => ExecuteConnectionCommand("BASE_SOCKET");

        [CommandMethod("SS_CONN_BASE_SKEY", CommandFlags.Modal)]
        public void RunConnColumnBaseShearKey() => ExecuteConnectionCommand("BASE_SKEY");

        [CommandMethod("SS_CONN_BEAM_EP_SPL", CommandFlags.Modal)]
        public void RunConnBeamSpliceEndPlate() => ExecuteConnectionCommand("BEAM_EP_SPL");

        [CommandMethod("SS_CONN_CANTILEVER", CommandFlags.Modal)]
        public void RunConnBeamCantileverSplice() => ExecuteConnectionCommand("CANTILEVER");

        [CommandMethod("SS_CONN_BRACE_PIN", CommandFlags.Modal)]
        public void RunConnBracePin() => ExecuteConnectionCommand("BRACE_PIN");

        [CommandMethod("SS_CONN_BRACE_BRB", CommandFlags.Modal)]
        public void RunConnBraceBrb() => ExecuteConnectionCommand("BRACE_BRB");

        [CommandMethod("SS_CONN_PURLIN_LAP", CommandFlags.Modal)]
        public void RunConnPurlinCzLap() => ExecuteConnectionCommand("PURLIN_LAP");

        [CommandMethod("SS_CONN_KNEE_BRACE", CommandFlags.Modal)]
        public void RunConnPurlinKneeBrace() => ExecuteConnectionCommand("KNEE_BRACE");

        [CommandMethod("SS_CONN_CRANE_BRAKE", CommandFlags.Modal)]
        public void RunConnCraneBrakePlate() => ExecuteConnectionCommand("CRANE_BRAKE");

        [CommandMethod("SS_CONN_CRANE_CLAMP", CommandFlags.Modal)]
        public void RunConnCraneRailClampStop() => ExecuteConnectionCommand("CRANE_CLAMP");

        [CommandMethod("SS_CONN_TUBE_YX", CommandFlags.Modal)]
        public void RunConnTubularYXJoint() => ExecuteConnectionCommand("TUBE_YX");

        [CommandMethod("SS_CONN_SPHERE_NODE", CommandFlags.Modal)]
        public void RunConnSpaceGridSphereNode() => ExecuteConnectionCommand("SPHERE_NODE");

        [CommandMethod("SS_CONN_PIPE_FLANGE", CommandFlags.Modal)]
        public void RunConnPipeFlangeBolted() => ExecuteConnectionCommand("PIPE_FLANGE");

        [CommandMethod("SS_CONN_STIFFENER", CommandFlags.Modal)]
        public void RunConnWebStiffenerRib() => ExecuteConnectionCommand("STIFFENER");

        [CommandMethod("SS_CONN_EMBED_ANCHOR", CommandFlags.Modal)]
        public void RunConnEmbeddedAnchorPlate() => ExecuteConnectionCommand("EMBED_ANCHOR");

        [CommandMethod("SS_CONN_BOX_THRU_DIA", CommandFlags.Modal)]
        public void RunConnBoxThruDiaphragm() => ExecuteConnectionCommand("BOX_THRU_DIA");

        [CommandMethod("SS_CONN_BOX_INT_DIA", CommandFlags.Modal)]
        public void RunConnBoxIntDiaphragm() => ExecuteConnectionCommand("BOX_INT_DIA");

        [CommandMethod("SS_CONN_H_WEAK_AXIS", CommandFlags.Modal)]
        public void RunConnHWeakAxis() => ExecuteConnectionCommand("H_WEAK_AXIS");

        [CommandMethod("SS_CONN_BEAM_HAUNCH", CommandFlags.Modal)]
        public void RunConnBeamHaunch() => ExecuteConnectionCommand("BEAM_HAUNCH");

        [CommandMethod("SS_CONN_WEB_OPENING", CommandFlags.Modal)]
        public void RunConnWebOpening() => ExecuteConnectionCommand("WEB_OPENING");

        [CommandMethod("SS_CONN_CFST_RING", CommandFlags.Modal)]
        public void RunConnCfstRing() => ExecuteConnectionCommand("CFST_RING");

        [CommandMethod("SS_CONN_COL_TRANSITION", CommandFlags.Modal)]
        public void RunConnColTransition() => ExecuteConnectionCommand("COL_TRANSITION");

        [CommandMethod("SS_CONN_RHS_JOINT", CommandFlags.Modal)]
        public void RunConnRhsJoint() => ExecuteConnectionCommand("RHS_JOINT");

        [CommandMethod("SS_CONN_WELDED_SPHERE", CommandFlags.Modal)]
        public void RunConnWeldedSphere() => ExecuteConnectionCommand("WELDED_SPHERE");

        [CommandMethod("SS_CONN_BOLTED_SPHERE", CommandFlags.Modal)]
        public void RunConnBoltedSphere() => ExecuteConnectionCommand("BOLTED_SPHERE");

        [CommandMethod("SS_CONN_BEAM_COPE", CommandFlags.Modal)]
        public void RunConnBeamCope() => ExecuteConnectionCommand("BEAM_COPE");

        [CommandMethod("SS_CONN_ECC_LINK", CommandFlags.Modal)]
        public void RunConnEccLink() => ExecuteConnectionCommand("ECC_LINK");

        [CommandMethod("SS_CONN_BEARING", CommandFlags.Modal)]
        public void RunConnBearing() => ExecuteConnectionCommand("BEARING");

        [CommandMethod("SS_CONN_PURLIN_BRACKET", CommandFlags.Modal)]
        public void RunConnPurlinBracket() => ExecuteConnectionCommand("PURLIN_BRACKET");

        [CommandMethod("SS_CONN_CAST_HUB", CommandFlags.Modal)]
        public void RunConnCastHub() => ExecuteConnectionCommand("CAST_HUB");

        [CommandMethod("SS_CONN_DAMPER_EAR", CommandFlags.Modal)]
        public void RunConnDamperEar() => ExecuteConnectionCommand("DAMPER_EAR");

        [CommandMethod("SS_CONN_TUBE_KK", CommandFlags.Modal)]
        public void RunConnTubeKK() => ExecuteConnectionCommand("TUBE_KK");

        [CommandMethod("SS_CONN_URIB_CUTOUT", CommandFlags.Modal)]
        public void RunConnURibCutout() => ExecuteConnectionCommand("URIB_CUTOUT");

        [CommandMethod("SS_CONN_XBRACE_CROSS", CommandFlags.Modal)]
        public void RunConnXBraceCross() => ExecuteConnectionCommand("XBRACE_CROSS");

        private void ExecuteConnectionCommand(string key, PickedMemberInfo prePickedMain = null, PickedMemberInfo prePickedSec = null)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                // 1. 构建默认输入并先在图面拾取主/次构件，或输入 B 框选一堆构件批量生成
                ConnectionDesignInput defaultInput = CreateDefaultConnectionInput(key, assignSequenceId: true);
                ConnectionType connType = defaultInput.ConnectionType;
                bool isBasePlate = ConnectionSelectionRules.IsColumnBaseType(connType);
                bool isColSplice = connType == ConnectionType.ColumnSpliceBolted;

                Point3d origin = Point3d.Origin;
                Vector3d mainAxis = Vector3d.ZAxis;
                Vector3d secAxis = Vector3d.XAxis;
                string mainHandle = string.Empty;
                string secHandle = string.Empty;
                bool hasOrigin = false;

                string firstPrompt = isBasePlate
                    ? "\n请选择柱脚所在的竖向立柱构件，或输入 B 批量框选 [批量框选(B)] <单点放置>: "
                    : "\n请选择主构件（立柱/主梁），或输入 B 批量框选 [批量框选(B)] <单点放置>: ";

                // 1.1 主构件拾取与交互式校验重选循环
                PickedMemberInfo firstInfo = null;
                bool isBatchMode = false;
                if (prePickedMain != null)
                {
                    SelectionValidationResult preVal = ConnectionSelectionRules.ValidateSingleMember(connType, prePickedMain.ToSummary());
                    if (preVal.IsValid)
                    {
                        firstInfo = prePickedMain;
                    }
                    else
                    {
                        ed.WriteMessage($"\n[SteelStructureSuite 节点校验] {preVal.Message}\n");
                    }
                }

                if (firstInfo == null)
                {
                    while (true)
                    {
                        PickMemberOutcome pickOutcome = TryPickMemberOrBatchKeyword(
                            db, ed, firstPrompt, out PickedMemberInfo candidate, out isBatchMode);

                        if (pickOutcome == PickMemberOutcome.Cancelled)
                        {
                            ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消节点深化操作。\n");
                            return;
                        }

                        if (pickOutcome == PickMemberOutcome.BatchKeyword)
                        {
                            ExecuteBatchConnectionCreation(doc, ed, db, key, defaultInput, isBasePlate);
                            return;
                        }

                        if (pickOutcome == PickMemberOutcome.Skipped)
                        {
                            break;
                        }

                        if (pickOutcome == PickMemberOutcome.InvalidEntity || candidate == null)
                        {
                            ed.WriteMessage("\n[SteelStructureSuite 节点校验] 所选实体不是有效的钢结构构件，请重新选择。\n");
                            continue;
                        }

                        SelectionValidationResult singleVal = ConnectionSelectionRules.ValidateSingleMember(connType, candidate.ToSummary());
                        if (!singleVal.IsValid)
                        {
                            ed.WriteMessage($"\n[SteelStructureSuite 节点校验] {singleVal.Message}\n");
                            continue;
                        }

                        firstInfo = candidate;
                        break;
                    }
                }

                if (firstInfo != null)
                {
                    if (isBasePlate)
                    {
                        mainHandle = firstInfo.Handle;
                        if (firstInfo.Section != null) defaultInput.MainSection = firstInfo.Section;
                        defaultInput.MainSteelGrade = firstInfo.Grade;

                        ConnectionSelectionRules.ComputeColumnBaseOrigin(
                            firstInfo.ToSummary(), out double ox, out double oy, out double oz);
                        origin = new Point3d(ox, oy, oz);

                        Vector3d webHoriz = new Vector3d(firstInfo.WebAxis.X, firstInfo.WebAxis.Y, 0.0);
                        Vector3d rawSecAxis = webHoriz.Length > 1e-6 ? webHoriz.GetNormal() : Vector3d.XAxis;
                        Connection3DSolidBuilder.ResolveConnectionFrame(
                            connType, Vector3d.ZAxis, rawSecAxis,
                            out mainAxis, out secAxis, out _);

                        hasOrigin = true;
                        AutoTuneInputForSections(defaultInput);

                        double headingDeg = Math.Atan2(secAxis.Y, secAxis.X) * 180.0 / Math.PI;
                        string colTag = !string.IsNullOrWhiteSpace(firstInfo.Tag)
                            ? firstInfo.Tag
                            : (!string.IsNullOrWhiteSpace(firstInfo.RoleName) ? firstInfo.RoleName : "立柱");
                        string secLabel = firstInfo.Section?.Name ?? defaultInput.MainSection?.Name ?? "未识别";
                        ed.WriteMessage(
                            $"\n柱脚定位: 立柱[{colTag}/{mainHandle}] 柱底({origin.X:F1},{origin.Y:F1},{origin.Z:F1}) 截面{secLabel} 朝向{headingDeg:F1}°\n");
                    }
                    else
                    {
                        mainHandle = firstInfo.Handle;
                        if (firstInfo.Section != null) defaultInput.MainSection = firstInfo.Section;
                        defaultInput.MainSteelGrade = firstInfo.Grade;

                        // 1.2 次构件拾取与交互式配对校验重选循环
                        PickedMemberInfo secInfo = null;
                        if (prePickedSec != null)
                        {
                            SelectionValidationResult prePairVal = ConnectionSelectionRules.ValidatePairMembers(
                                connType, firstInfo.ToSummary(), prePickedSec.ToSummary());
                            if (prePairVal.IsValid)
                            {
                                secInfo = prePickedSec;
                            }
                            else
                            {
                                ed.WriteMessage($"\n[SteelStructureSuite 节点校验] {prePairVal.Message}\n");
                            }
                        }

                        if (secInfo == null)
                        {
                            string secPrompt = isColSplice
                                ? "\n请选择对接的另一段竖向立柱（回车跳过按单构件放置）: "
                                : (ConnectionSelectionRules.IsBraceType(connType)
                                    ? "\n请选择斜撑构件（回车跳过按单构件放置）: "
                                    : "\n请选择次构件（横梁/斜撑/管件，回车跳过）: ");

                            while (true)
                            {
                                PickMemberOutcome secOutcome = PickMemberWithGeometry(
                                    db, ed, secPrompt, out PickedMemberInfo secCandidate);

                                if (secOutcome == PickMemberOutcome.Cancelled)
                                {
                                    ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消节点深化操作。\n");
                                    return;
                                }

                                if (secOutcome == PickMemberOutcome.Skipped)
                                {
                                    break;
                                }

                                if (secOutcome == PickMemberOutcome.InvalidEntity || secCandidate == null)
                                {
                                    ed.WriteMessage("\n[SteelStructureSuite 节点校验] 所选次构件实体无效，请重新选择。\n");
                                    continue;
                                }

                                SelectionValidationResult pairVal = ConnectionSelectionRules.ValidatePairMembers(
                                    connType, firstInfo.ToSummary(), secCandidate.ToSummary());
                                if (!pairVal.IsValid)
                                {
                                    ed.WriteMessage($"\n[SteelStructureSuite 节点校验] {pairVal.Message}\n");
                                    continue;
                                }

                                secInfo = secCandidate;
                                break;
                            }
                        }

                        if (secInfo != null)
                        {
                            secHandle = secInfo.Handle;
                            if (secInfo.Section != null) defaultInput.SecondarySection = secInfo.Section;
                            defaultInput.SecondarySteelGrade = secInfo.Grade;

                            if (isColSplice)
                            {
                                Point3d refPick = secInfo.PickedPoint ?? firstInfo.PickedPoint ?? secInfo.MidPoint;
                                ConnectionSelectionRules.ProjectPointOntoAxis(
                                    firstInfo.ToSummary(), refPick.X, refPick.Y, refPick.Z,
                                    out double ox, out double oy, out double oz);
                                origin = new Point3d(ox, oy, oz);

                                Vector3d webHoriz = new Vector3d(firstInfo.WebAxis.X, firstInfo.WebAxis.Y, 0.0);
                                Vector3d rawSecAxis = webHoriz.Length > 1e-6 ? webHoriz.GetNormal() : Vector3d.XAxis;
                                Connection3DSolidBuilder.ResolveConnectionFrame(
                                    connType, firstInfo.Axis, rawSecAxis,
                                    out mainAxis, out secAxis, out _);
                            }
                            else
                            {
                                ConnectionSelectionRules.ComputeSegmentClosestPoint(
                                    firstInfo.ToSummary(), secInfo.ToSummary(),
                                    out double ox, out double oy, out double oz);
                                origin = new Point3d(ox, oy, oz);

                                Vector3d rawSecAxis = OrientSecondaryAwayFromMain(firstInfo, secInfo, origin);
                                Connection3DSolidBuilder.ResolveConnectionFrame(
                                    connType, firstInfo.Axis, rawSecAxis,
                                    out mainAxis, out secAxis, out _);
                            }

                            hasOrigin = true;
                        }
                        else
                        {
                            origin = firstInfo.MidPoint;
                            Vector3d rawSecAxis = firstInfo.WebAxis.Length > 1e-6 ? firstInfo.WebAxis.GetNormal() : Vector3d.XAxis;
                            Connection3DSolidBuilder.ResolveConnectionFrame(
                                connType, firstInfo.Axis, rawSecAxis,
                                out mainAxis, out secAxis, out _);
                            hasOrigin = true;
                        }

                        AutoTuneInputForSections(defaultInput);
                    }
                }

                if (!hasOrigin)
                {
                    if (!TryPickInsertionPoint(ed, "\n请拾取深化节点插入点（回车默认原点 0,0,0）: ", out origin))
                        return;

                    Connection3DSolidBuilder.ResolveConnectionFrame(
                        connType, mainAxis, secAxis,
                        out mainAxis, out secAxis, out _);
                }

                // 1.3 重复生成保护（±5mm 检重，单点交互提示覆盖/跳过，默认跳过）
                StoredConnectionRecord duplicateToOverwrite = null;
                List<StoredConnectionRecord> existingRecords = ConnectionDataStorage.CollectConnections(db, null);
                if (existingRecords.Count > 0)
                {
                    List<ExistingConnectionSignature> existingSigs = BuildExistingSignatures(existingRecords);
                    ExistingConnectionSignature hit = ConnectionSelectionRules.FindDuplicateConnection(
                        connType, mainHandle, secHandle, origin.X, origin.Y, origin.Z, existingSigs, 5.0);
                    if (hit != null)
                    {
                        var dupPko = new PromptKeywordOptions("\n该位置已有同类节点，是否覆盖? [覆盖(O)/跳过(S)] <跳过>: ");
                        dupPko.Keywords.Add("O", "O", "覆盖(O)");
                        dupPko.Keywords.Add("S", "S", "跳过(S)");
                        dupPko.Keywords.Default = "S";
                        dupPko.AllowNone = true;

                        PromptResult dupRes = ed.GetKeywords(dupPko);
                        bool overwrite = dupRes.Status == PromptStatus.OK &&
                                         string.Equals(dupRes.StringResult, "O", StringComparison.OrdinalIgnoreCase);
                        if (!overwrite)
                        {
                            ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已跳过重复位置节点。\n");
                            return;
                        }

                        duplicateToOverwrite = FindMatchingStoredRecord(existingRecords, hit);
                    }
                }

                // 2. 打开精简构造参数确认窗口（不再在参数面板内生成报告）
                var win = new ConnectionDetailEditWindow(defaultInput, isEditMode: false);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true)
                {
                    ed.WriteMessage("\n[SteelStructureSuite 节点深化] 已取消节点深化操作。\n");
                    return;
                }

                ConnectionDesignInput input = win.DesignInput ?? defaultInput;
                ConnectionCalculationResult calc = win.LatestCalculation ?? ConnectionCalculationService.Calculate(input);
                if (string.IsNullOrWhiteSpace(mainHandle)) mainHandle = $"M-{input.ConnectionId}";
                if (string.IsNullOrWhiteSpace(secHandle)) secHandle = $"S-{input.ConnectionId}";

                // 3. 在模型空间生成整体编组的三维节点实体并持久化 XRecord（不自动生成报告）
                StoredConnectionRecord stored;
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (duplicateToOverwrite != null)
                    {
                        ConnectionDataStorage.DeleteConnectionGroup(db, tr, duplicateToOverwrite);
                    }

                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    stored = Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                        db, tr, ms, origin, mainAxis, secAxis, input, calc, mainHandle, secHandle);

                    tr.Commit();
                }

                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 已放置整体节点 {input.ConnectionId} ({input.NodeLabel})，共 {stored.MemberEntityIds.Count} 个实体。");
                ed.WriteMessage("\n  提示：可用 SS_EDIT / SS_CONN_EDIT 修改节点，或点击「一键报告」(SS_CONN_REPORT) 生成计算复核报告。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException($"SS_CONN({key})", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 节点深化] 执行失败 ({key}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 二、8 类新增工业管道支吊架命令（HG/T 21629 / GB/T 17116 / SH/T 3073）
        // =====================================================================

        [CommandMethod("SS_PS_SPRING", CommandFlags.Modal)]
        public void RunPipeSupportSpring() => ExecutePipeSupportCommand(ParametricStructureType.PipeSpringHanger);

        [CommandMethod("SS_PS_CONSTSPRING", CommandFlags.Modal)]
        public void RunPipeSupportConstSpring() => ExecutePipeSupportCommand(ParametricStructureType.PipeConstantSpringHanger);

        [CommandMethod("SS_PS_GUIDE", CommandFlags.Modal)]
        public void RunPipeSupportGuide() => ExecutePipeSupportCommand(ParametricStructureType.PipeGuideStopSupport);

        [CommandMethod("SS_PS_ANCHOR", CommandFlags.Modal)]
        public void RunPipeSupportAnchor() => ExecutePipeSupportCommand(ParametricStructureType.PipeAnchorFixedSupport);

        [CommandMethod("SS_PS_PTFE", CommandFlags.Modal)]
        public void RunPipeSupportPtfe() => ExecutePipeSupportCommand(ParametricStructureType.PipeSlidingPtfeShoe);

        [CommandMethod("SS_PS_CRYO", CommandFlags.Modal)]
        public void RunPipeSupportCryo() => ExecutePipeSupportCommand(ParametricStructureType.PipeCryogenicInsulatedSupport);

        [CommandMethod("SS_PS_RISER", CommandFlags.Modal)]
        public void RunPipeSupportRiser() => ExecutePipeSupportCommand(ParametricStructureType.PipeRiserClampSupport);

        [CommandMethod("SS_PS_SWAY", CommandFlags.Modal)]
        [CommandMethod("SS_PS_SWAYBRACE", CommandFlags.Modal)]
        public void RunPipeSupportSway() => ExecutePipeSupportCommand(ParametricStructureType.PipeSwayBraceSnubber);

        private void ExecutePipeSupportCommand(ParametricStructureType supportType)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                if (!TryPickInsertionPoint(ed, "\n请拾取管道支吊架插入点（回车默认原点 0,0,0）: ", out Point3d origin))
                    return;

                PipeSupportDesignInput input = CreateDefaultPipeSupportInput(supportType, assignSequenceId: true);
                PipeSupportEngineeringResult result = PipeSupportEngineeringService.Execute(input);

                // 开启事务，在模型空间中同步生成三维管道支吊架 Solid3d 实体
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    Extended3DSolidBuilders.BuildPipeSupport3D(db, tr, ms, origin, input, result);

                    tr.Commit();
                }

                bool autoExport = UserSettings.GetAutoExportCalcAfterModeling();
                if (autoExport)
                {
                    string outDir = Path.Combine(RootExportDir, "PipeSupports");
                    var (detailPath, htmlPath) = ExportPipeSupportPackage(result, outDir);
                    if (string.IsNullOrWhiteSpace(detailPath))
                        ed.WriteMessage("\n  DWG 详图写入失败（请检查同名文件是否被占用），HTML 报告已正常输出；详见插件日志。");
                    else
                        ed.WriteMessage($"\n  已输出详图（DWG）: {detailPath}");
                    ed.WriteMessage($"\n  已输出 HTML 报告: {htmlPath}");
                }

                SessionPipeSupports.Add(result);

                ed.WriteMessage($"\n[SteelStructureSuite 管道支吊架] {input.SupportId} ({result.SupportTypeName}) 完成：");
                ed.WriteMessage($"\n  插入点坐标: ({origin.X:F1}, {origin.Y:F1}, {origin.Z:F1}) mm | 已在模型空间生成三维 Solid3d 实体 | 手册选型代号: {result.SelectedModelCode}");
                ed.WriteMessage($"\n  最大应力比 η_max = {result.MaxUtilizationRatio:F3} | 综合安全: {(result.IsSafe ? "合格" : "不合格")}");
                ed.WriteMessage($"\n  规范复核: 通过 {result.Review.PassCount} 项 / 警告 {result.Review.WarningCount} 项 / 不通过 {result.Review.FailCount} 项 ({result.Review.OverallStatus})");
                ed.WriteMessage($"\n  适用规范: {result.ApplicableStandardsSummary}");
                ed.WriteMessage($"\n  BOM 项数: {result.Parts.Count} 项 | 组件总重: {result.TotalWeightKg:F2} kg");
                if (!autoExport && !_calcExportHintShown)
                {
                    _calcExportHintShown = true;
                    ed.WriteMessage("\n  如需计算书，请点击「算量出图 → 工程计算中心」(SS_CALC_CENTER)。");
                }
                ed.WriteMessage("\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException($"SS_PS({supportType})", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 管道支吊架] 执行失败 ({supportType}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 三、8 类新增特种与工业参数化构件命令（兼容 SS_COMP_* 与 Ribbon 命令名）
        // =====================================================================

        [CommandMethod("SS_COMP_GRID", CommandFlags.Modal)]
        [CommandMethod("SS_SPACEGRID", CommandFlags.Modal)]
        public void RunCompSpaceGrid() => ExecuteParametricComponentCommand(ParametricStructureType.SpaceGridTruss);

        [CommandMethod("SS_COMP_BOXBEAM", CommandFlags.Modal)]
        [CommandMethod("SS_BOXGIRDER", CommandFlags.Modal)]
        public void RunCompBoxBeam() => ExecuteParametricComponentCommand(ParametricStructureType.BoxGirderBeam);

        [CommandMethod("SS_COMP_LATTICE", CommandFlags.Modal)]
        [CommandMethod("SS_LATTICECOL", CommandFlags.Modal)]
        public void RunCompLatticeColumn() => ExecuteParametricComponentCommand(ParametricStructureType.LatticeLacedColumn);

        [CommandMethod("SS_COMP_PURLIN", CommandFlags.Modal)]
        [CommandMethod("SS_PURLIN", CommandFlags.Modal)]
        public void RunCompPurlinGirt() => ExecuteParametricComponentCommand(ParametricStructureType.PurlinGirtSystem);

        [CommandMethod("SS_COMP_MONORAIL", CommandFlags.Modal)]
        [CommandMethod("SS_MONORAIL", CommandFlags.Modal)]
        public void RunCompMonorailHoist() => ExecuteParametricComponentCommand(ParametricStructureType.MonorailHoistBeam);

        [CommandMethod("SS_COMP_CHIMNEY", CommandFlags.Modal)]
        [CommandMethod("SS_CHIMNEY", CommandFlags.Modal)]
        public void RunCompChimneyStack() => ExecuteParametricComponentCommand(ParametricStructureType.SteelChimneyStack);

        [CommandMethod("SS_COMP_SKID", CommandFlags.Modal)]
        [CommandMethod("SS_SKID", CommandFlags.Modal)]
        public void RunCompEquipmentSkid() => ExecuteParametricComponentCommand(ParametricStructureType.EquipmentSkidBase);

        [CommandMethod("SS_COMP_SILO", CommandFlags.Modal)]
        [CommandMethod("SS_SILO", CommandFlags.Modal)]
        public void RunCompSteelSilo() => ExecuteParametricComponentCommand(ParametricStructureType.SteelSiloHopper);

        private void ExecuteParametricComponentCommand(ParametricStructureType componentType)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                if (!TryPickInsertionPoint(ed, "\n请拾取参数化构件插入点（回车默认原点 0,0,0）: ", out Point3d origin))
                    return;

                ParametricComponentDesignInput input = CreateDefaultComponentInput(componentType, assignSequenceId: true);
                ParametricComponentResult result = ParametricComponentEngineeringService.Execute(input);

                // 开启事务，在模型空间中同步生成特种参数化构件三维 Solid3d 实体
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    Extended3DSolidBuilders.BuildParametricComponent3D(db, tr, ms, origin, input, result);

                    tr.Commit();
                }

                bool autoExport = UserSettings.GetAutoExportCalcAfterModeling();
                if (autoExport)
                {
                    string outDir = Path.Combine(RootExportDir, "ParametricComponents");
                    var (detailPath, htmlPath) = ExportComponentPackage(result, outDir);
                    if (string.IsNullOrWhiteSpace(detailPath))
                        ed.WriteMessage("\n  DWG 详图写入失败（请检查同名文件是否被占用），HTML 报告已正常输出；详见插件日志。");
                    else
                        ed.WriteMessage($"\n  已输出详图（DWG）: {detailPath}");
                    ed.WriteMessage($"\n  已输出 HTML 报告: {htmlPath}");
                }

                SessionComponents.Add(result);

                ed.WriteMessage($"\n[SteelStructureSuite 特种参数化构件] {input.ComponentId} ({result.ComponentTypeName}) 完成：");
                ed.WriteMessage($"\n  插入点坐标: ({origin.X:F1}, {origin.Y:F1}, {origin.Z:F1}) mm | 已在模型空间生成三维 Solid3d 实体");
                ed.WriteMessage($"\n  最大应力比 η_max = {result.MaxUtilizationRatio:F3} | 综合安全: {(result.IsSafe ? "通过" : "不通过")}");
                ed.WriteMessage($"\n  规范复核: 通过 {result.Review.PassCount} 项 / 警告 {result.Review.WarningCount} 项 / 不通过 {result.Review.FailCount} 项 ({result.Review.OverallStatus})");
                ed.WriteMessage($"\n  执行规范: {result.GoverningCode}");
                ed.WriteMessage($"\n  BOM 项数: {result.BomItems.Count} 项 | 钢材总重: {result.TotalWeightKg:F2} kg");
                if (!autoExport && !_calcExportHintShown)
                {
                    _calcExportHintShown = true;
                    ed.WriteMessage("\n  如需计算书，请点击「算量出图 → 工程计算中心」(SS_CALC_CENTER)。");
                }
                ed.WriteMessage("\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException($"SS_COMP({componentType})", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 特种参数化构件] 执行失败 ({componentType}): {ex.Message}\n");
            }
        }

        // =====================================================================
        // 四、联动刷新、统一归并编号、批量报告、节点出图与规范速查命令
        // =====================================================================

        /// <summary>节点主次构件联动检测与一键刷新（暂不入库）</summary>
        [CommandMethod("SS_CONN_SYNC", CommandFlags.Modal)]
        public void RunConnectionLinkageSync()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                EnsureSessionConnectionsInitialized();

                var win = new ConnectionLinkageSyncWindow(LinkageManager, SessionMemberSnapshots);
                Application.ShowModalWindow(win);

                SyncSessionPackagesFromLinkageManager();

                LinkageSyncReport statusReport = LinkageManager.DetectChanges(SessionMemberSnapshots);
                double maxEta = SessionConnectionPackages.Count > 0
                    ? SessionConnectionPackages.Max(p => p.Calculation?.MaxUtilizationRatio ?? 0.0)
                    : 0.0;

                ed.WriteMessage("\n[SteelStructureSuite 节点联动] 联动监测与刷新窗口已关闭：");
                ed.WriteMessage($"\n  当前追踪节点: {statusReport.TotalTracked} 个 | 已同步(Synced): {statusReport.SyncedCount} 个 | 待刷新(Stale): {statusReport.StaleCount} 个 | 孤立(Orphaned): {statusReport.OrphanedCount} 个 | 全项目 η_max = {maxEta:F3}\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_SYNC", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 节点联动] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>节点与钢板零件同规格归并统一顺号（暂不入库）</summary>
        [CommandMethod("SS_CONN_RENUMBER", CommandFlags.Modal)]
        public void RunConnectionUnifiedRenumber()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            try
            {
                EnsureSessionConnectionsInitialized();

                var win = new ConnectionLinkageSyncWindow(LinkageManager, SessionMemberSnapshots, initialTabIndex: 1);
                Application.ShowModalWindow(win);

                SyncSessionPackagesFromLinkageManager();

                ed.WriteMessage($"\n[SteelStructureSuite 统一归并编号] 联动与归并编号窗口已关闭（当前会话共 {SessionConnectionPackages.Count} 个节点记录）。\n");
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_RENUMBER", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 统一归并编号] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>放置完成后生成节点计算与规范复核报告（独立 UI：支持按编号范围勾选或图面拾取，纯 HTML + 可选图面验算表）</summary>
        [CommandMethod("SS_CONN_REPORT", CommandFlags.Modal)]
        public void RunBatchEngineeringReports()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                List<StoredConnectionRecord> allConnections = ConnectionDataStorage.CollectConnections(db, null);
                if (allConnections.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite 节点报告] 当前图面未找到已放置的参数化节点，请先使用 SS_CONN_DETAIL 放置节点。\n");
                    return;
                }

                var win = new ConnectionReportWindow(allConnections);
                if (UserSettings.ShowModalWindowOnAutoCad(win) != true)
                    return;

                List<StoredConnectionRecord> selectedConnections = win.SelectedRecords;
                if (selectedConnections.Count == 0) return;

                if (win.ExportHtml)
                {
                    List<ConnectionDesignInput> connInputs = selectedConnections.Select(c => c.Input).ToList();
                    ed.WriteMessage($"\n[SteelStructureSuite 节点报告] 正在计算 {connInputs.Count} 个节点，请稍候…\n");
                    var pm = new ProgressMeter();
                    pm.SetLimit(Math.Max(1, connInputs.Count));
                    pm.Start($"正在计算 {connInputs.Count} 个节点...");
                    string htmlPath;
                    try
                    {
                        htmlPath = ConnectionDetailingPipeline.ExportBatchHtmlToFile(
                            "SteelStructureSuite 钢结构节点计算与规范复核报告",
                            connInputs,
                            win.HtmlFilePath);
                        for (int i = 0; i < connInputs.Count; i++)
                        {
                            pm.MeterProgress();
                            ed.WriteMessage($"\n  [{i + 1}/{connInputs.Count}] {connInputs[i].ConnectionId} 完成");
                        }
                    }
                    finally
                    {
                        pm.Stop();
                    }
                    ed.WriteMessage($"\n[SteelStructureSuite 节点报告] 已基于 {connInputs.Count} 个节点生成纯 HTML 报告（不含图纸；节点详图请用 SS_CONN_DXF 生成）: {htmlPath}\n");
                    if (win.OpenHtmlAfterExport)
                    {
                        try
                        {
                            Process.Start(new ProcessStartInfo(htmlPath) { UseShellExecute = true });
                        }
                        catch { }
                    }
                }

                if (win.InsertCadTable)
                {
                    PromptPointResult ppr = ed.GetPoint("\n请在图面拾取「节点验算汇总表」插入点: ");
                    if (ppr.Status == PromptStatus.OK)
                    {
                        InsertConnectionVerificationTable(db, ppr.Value, selectedConnections);
                        ed.Regen();
                        ed.WriteMessage($"\n[SteelStructureSuite 节点报告] 已在图面生成「节点验算汇总表」({selectedConnections.Count} 个节点)。\n");
                    }
                }
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_REPORT", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 节点报告] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>批量生成图面参数化构件工程计算书（支持先选构件，空选则扫描全图）</summary>
        [CommandMethod("SS_COMP_BATCH_REPORT", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void RunBatchComponentEngineeringReports()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                var targetIds = new List<ObjectId>();
                var seen = new HashSet<ObjectId>();

                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                {
                    foreach (ObjectId id in implied.Value.GetObjectIds())
                    {
                        if (seen.Add(id))
                            targetIds.Add(id);
                    }
                }

                var paramList = new List<SteelStructureParams>();
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    if (targetIds.Count == 0)
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                        foreach (ObjectId id in ms)
                        {
                            if (seen.Add(id))
                                targetIds.Add(id);
                        }
                    }

                    foreach (ObjectId id in targetIds)
                    {
                        if (id.IsNull || id.IsErased) continue;
                        DBObject obj = tr.GetObject(id, OpenMode.ForRead, false);
                        if (obj != null && SteelDataStorage.TryReadParams(obj, out SteelStructureParams p) && p != null)
                        {
                            paramList.Add(p);
                        }
                    }
                    tr.Commit();
                }

                if (paramList.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite 构件批量计算书] 未在所选对象或当前图面中找到可读的参数化构件。\n");
                    return;
                }

                ed.WriteMessage($"\n[SteelStructureSuite 构件批量计算书] 正在计算 {paramList.Count} 个构件，请稍候…\n");
                var results = new List<ParametricComponentResult>(paramList.Count);
                var pm = new ProgressMeter();
                pm.SetLimit(Math.Max(1, paramList.Count));
                pm.Start($"正在计算 {paramList.Count} 个构件...");
                try
                {
                    for (int i = 0; i < paramList.Count; i++)
                    {
                        ParametricComponentDesignInput inp = StructureEditWindow.BuildDesignInputFromParams(paramList[i]);
                        ParametricComponentResult r = ParametricComponentEngineeringService.Execute(inp);
                        results.Add(r);
                        pm.MeterProgress();
                        ed.WriteMessage($"\n  [{i + 1}/{paramList.Count}] {inp.ComponentId ?? ("GJ-" + (i + 1))} 完成");
                    }
                }
                finally
                {
                    pm.Stop();
                }

                string projectName = string.IsNullOrWhiteSpace(doc.Name)
                    ? "SteelStructureSuite 参数化构件批量计算汇总"
                    : Path.GetFileNameWithoutExtension(doc.Name);
                string html = ParametricComponentEngineeringService.GenerateBatchHtmlReport(results, projectName);

                string outDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "SteelStructureSuite_Engineering",
                    "CalcReports");
                Directory.CreateDirectory(outDir);

                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff", System.Globalization.CultureInfo.InvariantCulture);
                string htmlPath = Path.Combine(outDir, "BatchCalcReport_" + stamp + ".html");
                File.WriteAllText(htmlPath, html ?? string.Empty, new UTF8Encoding(false));

                int passCount = results.Count(r => r.IsSafe);
                int failCount = results.Count - passCount;
                ed.WriteMessage(string.Format(
                    "\n[SteelStructureSuite 构件批量计算书] 共计算 {0} 件：通过 {1} 件，不通过 {2} 件。\n  HTML: {3}\n",
                    results.Count, passCount, failCount, htmlPath));
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_COMP_BATCH_REPORT", ex);
                ed.WriteMessage("\n[SteelStructureSuite 构件批量计算书] 执行失败: " + ex.Message + "\n");
            }
        }

        /// <summary>
        /// 工程计算中心（统一计算入口）：全部构件 / 选择构件 / 节点计算 / 自动导出开关 / 打开报告目录。
        /// 统一收敛各类计算书入口，默认不在建模后自动生成，由本中心按需触发；不改动 XData 与旧图。
        /// </summary>
        [CommandMethod("SS_CALC_CENTER", CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void RunEngineeringCalculationCenter()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;

            // 关键字提示会消费先选集，先捕获 PickFirst 供首次「选择构件」使用
            ObjectId[] initialPickSet = null;
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
                initialPickSet = implied.Value.GetObjectIds();

            while (true)
            {
                bool autoExport = UserSettings.GetAutoExportCalcAfterModeling();
                var pko = new PromptKeywordOptions("\n[SteelStructureSuite 工程计算中心] 请选择操作");
                // localName 必须是可键入的 ASCII 单字母；displayName 保留中文说明
                pko.Keywords.Add("All", "A", "全部构件(A)");
                pko.Keywords.Add("Select", "S", "选择构件(S)");
                pko.Keywords.Add("Node", "N", "节点计算与汇总 HTML(N)");
                pko.Keywords.Add("Toggle", "T", autoExport ? "自动导出:开(T)" : "自动导出:关(T)");
                pko.Keywords.Add("Open", "O", "打开报告目录(O)");
                pko.Keywords.Add("Exit", "X", "退出(X)");
                pko.AllowNone = false;

                PromptResult pr = ed.GetKeywords(pko);
                if (pr.Status != PromptStatus.OK) return;

                switch (pr.StringResult)
                {
                    case "All":
                        GenerateComponentCalcReport(ed, doc, useSelection: false, preselectedIds: null);
                        break;
                    case "Select":
                        GenerateComponentCalcReport(ed, doc, useSelection: true, preselectedIds: initialPickSet);
                        initialPickSet = null;
                        break;
                    case "Node":
                        RunBatchEngineeringReports();
                        break;
                    case "Toggle":
                    {
                        UserSettings.SetAutoExportCalcAfterModeling(!autoExport);
                        ed.WriteMessage($"\n[计算中心] 建模后自动导出计算书：{(!autoExport ? "已开启" : "已关闭")}（默认关闭）\n");
                        break;
                    }
                    case "Open":
                        OpenCalcReportsRoot(ed);
                        break;
                    default:
                        return;
                }
            }
        }

        private void GenerateComponentCalcReport(Editor ed, Document doc, bool useSelection, ObjectId[] preselectedIds = null)
        {
            Database db = doc.Database;
            var ids = new List<ObjectId>();

            if (useSelection)
            {
                if (preselectedIds != null && preselectedIds.Length > 0)
                {
                    ids.AddRange(preselectedIds);
                }
                else
                {
                    PromptSelectionResult sel = ed.GetSelection();
                    if (sel.Status != PromptStatus.OK || sel.Value == null || sel.Value.Count == 0)
                    {
                        ed.WriteMessage("\n[计算中心] 未选择任何对象。\n");
                        return;
                    }
                    ids.AddRange(sel.Value.GetObjectIds());
                }
            }

            var paramList = new List<SteelStructureParams>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                IEnumerable<ObjectId> scan = ids.Count > 0 ? (IEnumerable<ObjectId>)ids : GetModelSpaceIds(tr, db);
                var seen = new HashSet<ObjectId>();
                foreach (ObjectId id in scan)
                {
                    if (id.IsNull || id.IsErased) continue;
                    if (!seen.Add(id)) continue;
                    DBObject obj;
                    try { obj = tr.GetObject(id, OpenMode.ForRead, false); }
                    catch { continue; }
                    if (obj != null && SteelDataStorage.TryReadParams(obj, out SteelStructureParams p) && p != null)
                        paramList.Add(p);
                }
                tr.Commit();
            }

            if (paramList.Count == 0)
            {
                ed.WriteMessage("\n[计算中心] 未在所选对象或当前图面中找到参数化构件。\n");
                return;
            }

            ed.WriteMessage($"\n[计算中心] 正在计算 {paramList.Count} 个构件，请稍候…\n");
            var results = new List<ParametricComponentResult>(paramList.Count);
            var pm = new ProgressMeter();
            pm.SetLimit(Math.Max(1, paramList.Count));
            pm.Start($"正在计算 {paramList.Count} 个构件...");
            try
            {
                for (int i = 0; i < paramList.Count; i++)
                {
                    ParametricComponentDesignInput inp = StructureEditWindow.BuildDesignInputFromParams(paramList[i]);
                    ParametricComponentResult r = ParametricComponentEngineeringService.Execute(inp);
                    results.Add(r);
                    pm.MeterProgress();
                    ed.WriteMessage($"\n  [{i + 1}/{paramList.Count}] {inp.ComponentId ?? ("GJ-" + (i + 1))} 完成");
                }
            }
            finally
            {
                pm.Stop();
            }

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string outRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "SteelStructureSuite_Engineering", "CalcReports");
            string outDir = Path.Combine(outRoot, stamp);
            Directory.CreateDirectory(outDir);

            // 计算中心仅输出单构件 HTML 计算书与批量汇总 HTML（不再重复导出 DWG/DXF 图纸）
            int written = 0;
            var idCounters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (ParametricComponentResult r in results)
            {
                try
                {
                    string rawId = SanitizeFileName(r.Input?.ComponentId ?? "GJ-01");
                    idCounters.TryGetValue(rawId, out int seq);
                    idCounters[rawId] = ++seq;
                    string uniquePrefix = seq == 1 ? rawId : $"{rawId}_{seq:D2}";

                    ExportComponentCalcHtmlOnly(r, outDir, uniquePrefix);
                    written++;
                }
                catch (System.Exception ex) { PluginDiagnosticsLog.LogException("SS_CALC_CENTER.Export", ex); }
            }

            string projectName = string.IsNullOrWhiteSpace(doc.Name)
                ? "工程计算中心"
                : Path.GetFileNameWithoutExtension(doc.Name);
            string batchHtml = ParametricComponentEngineeringService.GenerateBatchHtmlReport(results, projectName);
            string batchPath = Path.Combine(outDir, "计算汇总_" + stamp + ".html");
            File.WriteAllText(batchPath, batchHtml ?? string.Empty, new UTF8Encoding(true));

            int pass = results.Count(x => x.IsSafe);
            ed.WriteMessage($"\n[计算中心] 共 {results.Count} 个构件：通过 {pass}，不通过 {results.Count - pass}；已输出 {written} 份 HTML 计算书（不含图纸；详图请用 SS_DRAWING / 构件详图命令生成）。");
            ed.WriteMessage($"\n  汇总报告: {batchPath}");
            ed.WriteMessage($"\n  输出目录: {outDir}\n");
            try { Process.Start(new ProcessStartInfo(batchPath) { UseShellExecute = true }); } catch { }
        }

        private static IEnumerable<ObjectId> GetModelSpaceIds(Transaction tr, Database db)
        {
            var list = new List<ObjectId>();
            BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in ms) list.Add(id);
            return list;
        }

        private void OpenCalcReportsRoot(Editor ed)
        {
            string outRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "SteelStructureSuite_Engineering", "CalcReports");
            Directory.CreateDirectory(outRoot);
            try
            {
                Process.Start(new ProcessStartInfo(outRoot) { UseShellExecute = true });
                ed.WriteMessage($"\n[计算中心] 报告根目录: {outRoot}\n");
            }
            catch (System.Exception ex)
            {
                ed.WriteMessage("\n[计算中心] 打开报告目录失败: " + ex.Message + "\n");
            }
        }

        /// <summary>放置完成后导出图面节点 DWG 施工详图（命令名保留旧入口 SS_CONN_DXF）</summary>
        [CommandMethod("SS_CONN_DXF", CommandFlags.Modal)]
        public void RunBatchExportDxf()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;

            try
            {
                List<StoredConnectionRecord> selectedConnections = PickOrCollectPlacedConnections(ed, db);
                if (selectedConnections.Count == 0)
                {
                    ed.WriteMessage("\n[SteelStructureSuite 节点详图] 未在图面中找到已放置的参数化节点，请先使用 SS_CONN_DETAIL 放置节点。\n");
                    return;
                }

                OutputConnectionsToDwg(doc, ed, db, selectedConnections);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_CONN_DXF", ex);
                ed.WriteMessage($"\n[SteelStructureSuite 节点详图] 执行失败: {ex.Message}\n");
            }
        }

        /// <summary>供 SS_DRAWING 调用：若点选的是参数化节点，直接走原生 DWG 详图流程。</summary>
        public static bool ExportConnectionDxfForPickedEntity(Database db, Editor ed, ObjectId pickedId)
        {
            if (db == null || ed == null || pickedId.IsNull) return false;
            StoredConnectionRecord record = null;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(pickedId, OpenMode.ForRead) is Entity ent)
                {
                    ConnectionDataStorage.TryReadConnectionData(tr, ent, out record);
                }
                tr.Commit();
            }

            if (record == null) return false;

            Document doc = Application.DocumentManager.MdiActiveDocument;
            OutputConnectionsToDwg(doc, ed, db, new List<StoredConnectionRecord> { record });
            return true;
        }

        private static void OutputConnectionsToDwg(
            Document doc,
            Editor ed,
            Database db,
            List<StoredConnectionRecord> records)
        {
            if (records == null || records.Count == 0) return;

            var dummyTargets = new List<SteelStructureParams>
            {
                new SteelStructureParams
                {
                    Tag = records.Count == 1 ? records[0].Input.ConnectionId : $"JD({records.Count}个)",
                    ColumnSection = records[0].Input.MainSection?.Name ?? "HW300x300"
                }
            };
            var cfgWin = new DrawingConfigWindow(dummyTargets, records.Count > 1 ? "深化节点汇总" : null);
            if (UserSettings.ShowModalWindowOnAutoCad(cfgWin) != true) return;

            var sheets = new List<ConnectionDrawingSheet>();
            var inputs = new List<ConnectionDesignInput>();
            foreach (var rec in records)
            {
                var pkg = ConnectionDetailingPipeline.Execute(rec.Input);
                sheets.Add(pkg.DrawingSheet);
                inputs.Add(pkg.Input);
            }

            DrawingGenerationOptions options = cfgWin.Options;
            if (options.OutputToNewDwgFile)
            {
                string savePath = SteelHlrDrawingService.NormalizeDwgPath(options.NewDwgFilePath);
                string saved = ConnectionDwgDrawingService.ExportSheetsToNewDwgFile(savePath, sheets, inputs, options);
                ed.WriteMessage($"\n[SteelStructureSuite 节点详图] 已输出原生 DWG 详图（{options.SheetSizeName}）: {saved}\n");
                if (options.OpenNewDwgAfterSave && File.Exists(saved))
                    Application.DocumentManager.Open(saved, false);
            }
            else
            {
                PromptPointResult ppr = ed.GetPoint("\n请拾取节点详图图框插入点: ");
                if (ppr.Status != PromptStatus.OK) return;
                ConnectionDwgDrawingService.InsertSheetsIntoCurrentDwg(db, ppr.Value, sheets, inputs, options);
                ed.Regen();
                ed.WriteMessage($"\n[SteelStructureSuite 节点详图] 已将 {sheets.Count} 张节点详图（{options.SheetSizeName}）写入当前图纸。\n");
            }
        }

        private static void InsertConnectionVerificationTable(
            Database db,
            Point3d insertPt,
            List<StoredConnectionRecord> records)
        {
            if (db == null || records == null || records.Count == 0) return;
            Document doc = Application.DocumentManager.MdiActiveDocument;
            using (DocumentLock dl = doc?.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                int colCount = 7;
                int rowCount = records.Count + 2;
                double textH = 180.0;

                Table tb = new Table();
                tb.SetDatabaseDefaults(db);
                tb.TableStyle = db.Tablestyle;
                tb.Position = insertPt;
                tb.SetSize(rowCount, colCount);
                tb.SetRowHeight(textH * 2.2);

                double[] widths = { 1800, 3200, 4200, 3800, 2000, 2800, 1800 };
                for (int c = 0; c < colCount; c++)
                    tb.Columns[c].Width = widths[c];

                tb.Cells[0, 0].TextString = "钢结构节点验算汇总表";
                tb.Cells[0, 0].TextHeight = textH * 1.15;
                tb.Cells[0, 0].Alignment = CellAlignment.MiddleCenter;

                string[] headers = { "节点编号", "节点类型", "主 / 次构件截面", "连接板与螺栓", "最大应力比 η", "规范依据", "验算结论" };
                for (int c = 0; c < colCount; c++)
                {
                    tb.Cells[1, c].TextString = headers[c];
                    tb.Cells[1, c].TextHeight = textH;
                    tb.Cells[1, c].Alignment = CellAlignment.MiddleCenter;
                }

                for (int i = 0; i < records.Count; i++)
                {
                    var rec = records[i];
                    var pkg = ConnectionDetailingPipeline.Execute(rec.Input);
                    var std = ComponentStandardRegistry.GetByConnectionType(rec.Input.ConnectionType);
                    int r = i + 2;

                    string mainSec = rec.Input.MainSection?.Name ?? "-";
                    string secSec = rec.Input.SecondarySection?.Name ?? "-";
                    string plateBolt = $"t={rec.Input.PlateThicknessMm:F0} / {rec.Input.BoltRows}x{rec.Input.BoltColumns} M{rec.Input.BoltDiameterMm}";
                    string eta = pkg.Calculation.MaxUtilizationRatio.ToString("F3");
                    string code = std?.PrimaryStandardCode ?? "GB 50017-2017";
                    string verdict = pkg.Review.FailCount == 0 ? "通过 (PASS)" : $"不通过 ({pkg.Review.FailCount}项)";

                    string[] vals =
                    {
                        rec.Input.ConnectionId,
                        rec.Input.NodeLabel,
                        $"{mainSec} / {secSec}",
                        plateBolt,
                        eta,
                        code,
                        verdict
                    };

                    for (int c = 0; c < colCount; c++)
                    {
                        tb.Cells[r, c].TextString = vals[c];
                        tb.Cells[r, c].TextHeight = textH * 0.9;
                        tb.Cells[r, c].Alignment = CellAlignment.MiddleCenter;
                    }
                }

                tb.GenerateLayout();
                ms.AppendEntity(tb);
                tr.AddNewlyCreatedDBObject(tb, true);
                tr.Commit();
            }
        }

        /// <summary>打开帮助与规范速查窗口（HTML 目录视图；窗口内可阅读、默认浏览器打开与导出 HTML）</summary>
        [CommandMethod("SS_STANDARDS", CommandFlags.Modal)]
        public void RunOpenStandardsHandbook()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                Application.ShowModalWindow(new HelpManualWindow());
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("SS_STANDARDS", ex);
                doc.Editor.WriteMessage($"\n[SteelStructureSuite 用户帮助] 执行失败: {ex.Message}\n");
            }
        }

        // =====================================================================
        // 五、交互、台账注册与输出辅助方法
        // =====================================================================

        private enum PickMemberOutcome
        {
            Picked = 0,
            BatchKeyword = 1,
            Skipped = 2,
            Cancelled = 3,
            InvalidEntity = 4
        }

        private sealed class PickedMemberInfo
        {
            public string Handle { get; set; } = string.Empty;
            public bool IsColumn { get; set; }
            public bool IsHorizontal { get; set; }
            public bool IsInclined { get; set; }
            public bool IsTubular { get; set; }
            public string RoleName { get; set; } = string.Empty;
            public string Tag { get; set; } = string.Empty;
            public SectionProfile Section { get; set; }
            public SteelGrade Grade { get; set; } = SteelGrade.Q355;
            public Point3d StartPoint { get; set; }
            public Point3d EndPoint { get; set; }
            public Point3d? PickedPoint { get; set; }
            /// <summary>立柱/构件截面强轴（H 腹板平面）方向，供柱脚节点底板与加劲肋对齐翼缘朝向。</summary>
            public Vector3d WebAxis { get; set; } = Vector3d.XAxis;
            public Point3d MidPoint => new Point3d(
                (StartPoint.X + EndPoint.X) * 0.5,
                (StartPoint.Y + EndPoint.Y) * 0.5,
                (StartPoint.Z + EndPoint.Z) * 0.5);
            public Vector3d Axis
            {
                get
                {
                    Vector3d v = EndPoint - StartPoint;
                    return v.Length > 1e-6 ? v.GetNormal() : Vector3d.ZAxis;
                }
            }

            public MemberGeometrySummary ToSummary()
            {
                Vector3d axis = Axis;
                Vector3d web = WebAxis.Length > 1e-6 ? WebAxis.GetNormal() : Vector3d.XAxis;
                return new MemberGeometrySummary
                {
                    StartX = StartPoint.X,
                    StartY = StartPoint.Y,
                    StartZ = StartPoint.Z,
                    EndX = EndPoint.X,
                    EndY = EndPoint.Y,
                    EndZ = EndPoint.Z,
                    AxisX = axis.X,
                    AxisY = axis.Y,
                    AxisZ = axis.Z,
                    WebDirX = web.X,
                    WebDirY = web.Y,
                    WebDirZ = web.Z,
                    SectionName = Section?.Name ?? string.Empty,
                    RoleName = RoleName ?? string.Empty,
                    Tag = Tag ?? string.Empty,
                    Handle = Handle ?? string.Empty,
                    IsColumn = IsColumn,
                    IsHorizontal = IsHorizontal,
                    IsInclined = IsInclined,
                    IsTubular = IsTubular || ConnectionSelectionRules.IsTubularSectionName(Section?.Name)
                };
            }
        }

        private static void ConfigureMemberPromptOptions(PromptEntityOptions peo)
        {
            peo.SetRejectMessage("\n不支持该实体类型（拒绝块参照、标注、文字、填充或面域），请重新选择钢结构三维实体或杆件曲线。");
            peo.AddAllowedClass(typeof(Solid3d), false);
            peo.AddAllowedClass(typeof(Curve), false);
        }

        private static bool IsRejectedNonMemberEntity(Entity ent)
        {
            return ent == null
                || ent is BlockReference
                || ent is Dimension
                || ent is DBText
                || ent is MText
                || ent is Hatch
                || ent is Region;
        }

        private static List<ExistingConnectionSignature> BuildExistingSignatures(IList<StoredConnectionRecord> records)
        {
            var list = new List<ExistingConnectionSignature>();
            if (records == null) return list;
            foreach (StoredConnectionRecord rec in records)
            {
                if (rec?.Input == null) continue;
                list.Add(new ExistingConnectionSignature
                {
                    ConnectionType = rec.Input.ConnectionType,
                    MainHandle = rec.MainHandle ?? string.Empty,
                    SecondaryHandle = rec.SecondaryHandle ?? string.Empty,
                    OriginX = rec.Origin.X,
                    OriginY = rec.Origin.Y,
                    OriginZ = rec.Origin.Z,
                    GroupName = rec.GroupName ?? string.Empty
                });
            }
            return list;
        }

        private static StoredConnectionRecord FindMatchingStoredRecord(
            IList<StoredConnectionRecord> records,
            ExistingConnectionSignature sig)
        {
            if (records == null || sig == null) return null;
            foreach (StoredConnectionRecord rec in records)
            {
                if (rec?.Input == null) continue;
                if (!string.IsNullOrWhiteSpace(sig.GroupName) &&
                    string.Equals(rec.GroupName, sig.GroupName, StringComparison.OrdinalIgnoreCase))
                {
                    return rec;
                }
                if (rec.Input.ConnectionType == sig.ConnectionType &&
                    rec.Origin.DistanceTo(new Point3d(sig.OriginX, sig.OriginY, sig.OriginZ)) <= 5.0 + 1e-6)
                {
                    return rec;
                }
            }
            return null;
        }

        private static PickMemberOutcome TryPickMemberOrBatchKeyword(
            Database db,
            Editor ed,
            string prompt,
            out PickedMemberInfo info,
            out bool isBatchMode)
        {
            info = null;
            isBatchMode = false;
            var peo = new PromptEntityOptions(prompt) { AllowNone = true };
            ConfigureMemberPromptOptions(peo);
            peo.Keywords.Add("B", "B", "批量框选(B)");
            PromptEntityResult per = ed.GetEntity(peo);

            if (per.Status == PromptStatus.Cancel)
                return PickMemberOutcome.Cancelled;

            if (per.Status == PromptStatus.Keyword &&
                string.Equals(per.StringResult, "B", StringComparison.OrdinalIgnoreCase))
            {
                isBatchMode = true;
                return PickMemberOutcome.BatchKeyword;
            }

            if (per.Status == PromptStatus.None)
                return PickMemberOutcome.Skipped;

            if (per.Status != PromptStatus.OK || per.ObjectId.IsNull)
                return PickMemberOutcome.InvalidEntity;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                info = ExtractMemberInfo(tr, per.ObjectId, per.PickedPoint);
                tr.Commit();
            }
            return info != null ? PickMemberOutcome.Picked : PickMemberOutcome.InvalidEntity;
        }

        private static void ExecuteBatchConnectionCreation(
            Document doc,
            Editor ed,
            Database db,
            string key,
            ConnectionDesignInput templateInput,
            bool isBasePlate)
        {
            var pso = new PromptSelectionOptions
            {
                MessageForAdding = "\n请框选要批量生成节点的钢结构构件（立柱/横梁/斜撑）: ",
                AllowDuplicates = false
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                return;

            ConnectionType connType = templateInput.ConnectionType;
            bool isColSplice = connType == ConnectionType.ColumnSpliceBolted;
            int skippedInvalidEntity = 0;
            int skippedInvalidType = 0;
            int skippedDuplicate = 0;

            var members = new List<PickedMemberInfo>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in psr.Value.GetObjectIds())
                {
                    List<PickedMemberInfo> extracted = ExtractAllMembersFromEntity(tr, id);
                    if (extracted.Count == 0)
                    {
                        skippedInvalidEntity++;
                        continue;
                    }
                    members.AddRange(extracted);
                }
                tr.Commit();
            }

            if (members.Count == 0)
            {
                ed.WriteMessage(
                    $"\n批量节点生成完成：成功 0 / 跳过 {skippedInvalidEntity}（非钢构件或无效实体 {skippedInvalidEntity}）\n");
                return;
            }

            List<StoredConnectionRecord> existingRecords = ConnectionDataStorage.CollectConnections(db, null);
            List<ExistingConnectionSignature> existingSigs = BuildExistingSignatures(existingRecords);

            var candidates = new List<(PickedMemberInfo Main, PickedMemberInfo Sec, Point3d Origin, Vector3d MainAxis, Vector3d SecAxis)>();
            if (isBasePlate)
            {
                foreach (PickedMemberInfo m in members)
                {
                    SelectionValidationResult val = ConnectionSelectionRules.ValidateSingleMember(connType, m.ToSummary());
                    if (!val.IsValid)
                    {
                        skippedInvalidType++;
                        continue;
                    }

                    ConnectionSelectionRules.ComputeColumnBaseOrigin(
                        m.ToSummary(), out double ox, out double oy, out double oz);
                    Point3d basePt = new Point3d(ox, oy, oz);

                    if (ConnectionSelectionRules.IsDuplicateConnectionLocation(
                        connType, m.Handle, string.Empty, basePt.X, basePt.Y, basePt.Z, existingSigs, 5.0))
                    {
                        skippedDuplicate++;
                        continue;
                    }

                    Vector3d webHoriz = new Vector3d(m.WebAxis.X, m.WebAxis.Y, 0.0);
                    Vector3d rawSecAxis = webHoriz.Length > 1e-6 ? webHoriz.GetNormal() : Vector3d.XAxis;
                    Connection3DSolidBuilder.ResolveConnectionFrame(
                        connType, Vector3d.ZAxis, rawSecAxis,
                        out Vector3d resolvedMain, out Vector3d resolvedSec, out _);

                    candidates.Add((m, null, basePt, resolvedMain, resolvedSec));
                    existingSigs.Add(new ExistingConnectionSignature
                    {
                        ConnectionType = connType,
                        MainHandle = m.Handle,
                        SecondaryHandle = string.Empty,
                        OriginX = basePt.X,
                        OriginY = basePt.Y,
                        OriginZ = basePt.Z
                    });
                }
            }
            else
            {
                for (int i = 0; i < members.Count; i++)
                {
                    for (int j = i + 1; j < members.Count; j++)
                    {
                        PickedMemberInfo a = members[i];
                        PickedMemberInfo b = members[j];
                        MemberGeometrySummary sumA = a.ToSummary();
                        MemberGeometrySummary sumB = b.ToSummary();

                        double dist = ConnectionSelectionRules.ComputeSegmentDistance(sumA, sumB);
                        double tol = Math.Max(a.Section?.H ?? 300.0, b.Section?.H ?? 300.0) * 0.75 + 150.0;
                        if (dist > tol) continue;

                        PickedMemberInfo main = a.IsColumn && !b.IsColumn ? a : (b.IsColumn && !a.IsColumn ? b : a);
                        PickedMemberInfo sec = ReferenceEquals(main, a) ? b : a;

                        SelectionValidationResult pairVal = ConnectionSelectionRules.ValidatePairMembers(
                            connType, main.ToSummary(), sec.ToSummary());
                        if (!pairVal.IsValid)
                        {
                            // 若换序合法则自动交换主次（如支撑/梁柱框选顺序不定）
                            SelectionValidationResult swappedVal = ConnectionSelectionRules.ValidatePairMembers(
                                connType, sec.ToSummary(), main.ToSummary());
                            if (swappedVal.IsValid)
                            {
                                PickedMemberInfo tmp = main;
                                main = sec;
                                sec = tmp;
                            }
                            else
                            {
                                skippedInvalidType++;
                                continue;
                            }
                        }

                        Point3d pt;
                        Vector3d resolvedMain;
                        Vector3d resolvedSec;
                        if (isColSplice)
                        {
                            ConnectionSelectionRules.ComputeSegmentClosestPoint(
                                main.ToSummary(), sec.ToSummary(), out double ox, out double oy, out double oz);
                            pt = new Point3d(ox, oy, oz);
                            Vector3d webHoriz = new Vector3d(main.WebAxis.X, main.WebAxis.Y, 0.0);
                            Vector3d rawSecAxis = webHoriz.Length > 1e-6 ? webHoriz.GetNormal() : Vector3d.XAxis;
                            Connection3DSolidBuilder.ResolveConnectionFrame(
                                connType, main.Axis, rawSecAxis,
                                out resolvedMain, out resolvedSec, out _);
                        }
                        else
                        {
                            ConnectionSelectionRules.ComputeSegmentClosestPoint(
                                main.ToSummary(), sec.ToSummary(), out double ox, out double oy, out double oz);
                            pt = new Point3d(ox, oy, oz);
                            Vector3d rawSecAxis = OrientSecondaryAwayFromMain(main, sec, pt);
                            Connection3DSolidBuilder.ResolveConnectionFrame(
                                connType, main.Axis, rawSecAxis,
                                out resolvedMain, out resolvedSec, out _);
                        }

                        if (ConnectionSelectionRules.IsDuplicateConnectionLocation(
                            connType, main.Handle, sec.Handle, pt.X, pt.Y, pt.Z, existingSigs, 5.0))
                        {
                            skippedDuplicate++;
                            continue;
                        }

                        candidates.Add((main, sec, pt, resolvedMain, resolvedSec));
                        existingSigs.Add(new ExistingConnectionSignature
                        {
                            ConnectionType = connType,
                            MainHandle = main.Handle,
                            SecondaryHandle = sec.Handle,
                            OriginX = pt.X,
                            OriginY = pt.Y,
                            OriginZ = pt.Z
                        });
                    }
                }
            }

            int totalSkipped = skippedInvalidEntity + skippedInvalidType + skippedDuplicate;
            string skipDetails = FormatBatchSkipReasons(skippedInvalidEntity, skippedInvalidType, skippedDuplicate);

            if (candidates.Count == 0)
            {
                ed.WriteMessage(
                    $"\n批量节点生成完成：成功 0 / 跳过 {totalSkipped}（{skipDetails}）\n");
                return;
            }

            if (candidates[0].Main?.Section != null) templateInput.MainSection = candidates[0].Main.Section;
            if (candidates[0].Sec?.Section != null) templateInput.SecondarySection = candidates[0].Sec.Section;
            AutoTuneInputForSections(templateInput);

            var win = new ConnectionDetailEditWindow(
                templateInput,
                isEditMode: false,
                linkageStatusNote: $"批量模式：已检测到 {candidates.Count} 处有效节点，自动跳过 {totalSkipped} 处（{skipDetails}）");
            if (UserSettings.ShowModalWindowOnAutoCad(win) != true)
                return;

            ConnectionDesignInput baseInput = win.DesignInput ?? templateInput;
            string prefix = string.IsNullOrWhiteSpace(baseInput.ConnectionId) ? $"JD-{key}" : baseInput.ConnectionId;
            if (prefix.Length > 2 && char.IsDigit(prefix[prefix.Length - 1]))
                prefix = prefix.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');

            int created = 0;
            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                for (int idx = 0; idx < candidates.Count; idx++)
                {
                    var c = candidates[idx];
                    ConnectionDesignInput itemInput = CloneInput(baseInput);
                    itemInput.ConnectionId = $"{prefix}{idx + 1:D2}";
                    if (c.Main?.Section != null) itemInput.MainSection = c.Main.Section;
                    if (c.Sec?.Section != null) itemInput.SecondarySection = c.Sec.Section;
                    if (c.Main != null) itemInput.MainSteelGrade = c.Main.Grade;
                    if (c.Sec != null) itemInput.SecondarySteelGrade = c.Sec.Grade;
                    AutoTuneInputForSections(itemInput);

                    var calc = ConnectionCalculationService.Calculate(itemInput);
                    string mHandle = c.Main?.Handle ?? $"M-{itemInput.ConnectionId}";
                    string sHandle = c.Sec?.Handle ?? $"S-{itemInput.ConnectionId}";

                    Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                        db, tr, ms, c.Origin, c.MainAxis, c.SecAxis, itemInput, calc, mHandle, sHandle);
                    created++;
                }

                tr.Commit();
            }

            ed.Regen();
            ed.WriteMessage(
                $"\n批量节点生成完成：成功 {created} / 跳过 {totalSkipped}（{skipDetails}）\n");
        }

        private static string FormatBatchSkipReasons(int invalidEntity, int invalidType, int duplicate)
        {
            var reasons = new List<string>();
            if (duplicate > 0) reasons.Add($"重复节点 {duplicate}");
            if (invalidType > 0) reasons.Add($"类型不匹配 {invalidType}");
            if (invalidEntity > 0) reasons.Add($"非钢构件实体 {invalidEntity}");
            return reasons.Count > 0 ? string.Join("，", reasons) : "无跳过项";
        }

        private static ConnectionDesignInput CloneInput(ConnectionDesignInput src)
        {
            return new ConnectionDesignInput
            {
                ConnectionId = src.ConnectionId,
                NodeLabel = src.NodeLabel,
                ProjectName = src.ProjectName,
                ConnectionType = src.ConnectionType,
                MainSection = src.MainSection,
                SecondarySection = src.SecondarySection,
                MainSteelGrade = src.MainSteelGrade,
                SecondarySteelGrade = src.SecondarySteelGrade,
                PlateSteelGrade = src.PlateSteelGrade,
                SeismicIntensity = src.SeismicIntensity,
                ShearKn = src.ShearKn,
                MomentKnM = src.MomentKnM,
                AxialKn = src.AxialKn,
                PlateThicknessMm = src.PlateThicknessMm,
                PlateWidthMm = src.PlateWidthMm,
                PlateHeightMm = src.PlateHeightMm,
                IsExtendedEndPlate = src.IsExtendedEndPlate,
                HasColumnWebStiffener = src.HasColumnWebStiffener,
                HasEndPlateStiffener = src.HasEndPlateStiffener,
                BoltDiameterMm = src.BoltDiameterMm,
                BoltRows = src.BoltRows,
                BoltColumns = src.BoltColumns,
                BoltPitchMm = src.BoltPitchMm,
                BoltGaugeMm = src.BoltGaugeMm,
                EdgeDistanceMm = src.EdgeDistanceMm,
                EndDistanceMm = src.EndDistanceMm,
                WebFilletLegMm = src.WebFilletLegMm,
                IsFlangeFullPenetrationWeld = src.IsFlangeFullPenetrationWeld,
                AnchorBoltDiameterMm = src.AnchorBoltDiameterMm,
                AnchorBoltCount = src.AnchorBoltCount,
                AnchorEmbedDepthMm = src.AnchorEmbedDepthMm,
                EmbeddedDepthMm = src.EmbeddedDepthMm,
                RoofSlopeRatio = src.RoofSlopeRatio,
                CorbelCantileverLengthMm = src.CorbelCantileverLengthMm,
                CorbelRootDepthMm = src.CorbelRootDepthMm,
                CorbelTipDepthMm = src.CorbelTipDepthMm
            };
        }

        private static bool TryPickMemberWithGeometry(Database db, Editor ed, string prompt, out PickedMemberInfo info)
        {
            return PickMemberWithGeometry(db, ed, prompt, out info, allowLoopOnInvalid: false) == PickMemberOutcome.Picked;
        }

        private static PickMemberOutcome PickMemberWithGeometry(
            Database db,
            Editor ed,
            string prompt,
            out PickedMemberInfo info,
            bool allowLoopOnInvalid = false)
        {
            info = null;
            while (true)
            {
                var peo = new PromptEntityOptions(prompt) { AllowNone = true };
                ConfigureMemberPromptOptions(peo);
                PromptEntityResult per = ed.GetEntity(peo);

                if (per.Status == PromptStatus.Cancel)
                    return PickMemberOutcome.Cancelled;
                if (per.Status == PromptStatus.None)
                    return PickMemberOutcome.Skipped;
                if (per.Status != PromptStatus.OK || per.ObjectId.IsNull)
                {
                    if (!allowLoopOnInvalid) return PickMemberOutcome.InvalidEntity;
                    continue;
                }

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    info = ExtractMemberInfo(tr, per.ObjectId, per.PickedPoint);
                    tr.Commit();
                }

                if (info != null)
                    return PickMemberOutcome.Picked;

                if (!allowLoopOnInvalid)
                    return PickMemberOutcome.InvalidEntity;

                ed.WriteMessage("\n[SteelStructureSuite 节点校验] 所选实体不是有效的钢结构构件，请重新选择。\n");
            }
        }

        private static PickedMemberInfo ExtractMemberInfo(Transaction tr, ObjectId id)
        {
            return ExtractMemberInfo(tr, id, null);
        }

        private static PickedMemberInfo ExtractMemberInfo(Transaction tr, ObjectId id, Point3d? pickPoint)
        {
            List<PickedMemberInfo> allParts = ExtractAllMembersFromEntity(tr, id);
            if (allParts.Count == 0) return null;

            PickedMemberInfo chosen;
            if (allParts.Count == 1 || !pickPoint.HasValue)
            {
                chosen = allParts[0];
            }
            else
            {
                var summaries = new List<MemberGeometrySummary>(allParts.Count);
                for (int i = 0; i < allParts.Count; i++)
                    summaries.Add(allParts[i].ToSummary());

                int idx = ConnectionSelectionRules.FindNearestPartIndex(
                    summaries, pickPoint.Value.X, pickPoint.Value.Y, pickPoint.Value.Z);
                chosen = (idx >= 0 && idx < allParts.Count) ? allParts[idx] : allParts[0];
            }

            chosen.PickedPoint = pickPoint;
            return chosen;
        }

        private static List<PickedMemberInfo> ExtractAllMembersFromEntity(Transaction tr, ObjectId id)
        {
            var results = new List<PickedMemberInfo>();
            if (tr == null || id.IsNull || id.IsErased) return results;

            Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (IsRejectedNonMemberEntity(ent)) return results;

            string handle = ent.Handle.ToString();

            // 1. 参数化钢结构实体（含多杆件门架/框架/桁架等组合体）：用 BuildDetailedParts 还原全部真实杆件 part
            if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams p) && p != null)
            {
                SteelGrade grade = (!string.IsNullOrWhiteSpace(p.Material) &&
                                    p.Material.StartsWith("Q235", StringComparison.OrdinalIgnoreCase))
                    ? SteelGrade.Q235
                    : SteelGrade.Q355;

                List<SteelStructureBuilder.SolidMemberPart> parts = null;
                try
                {
                    parts = SteelStructureBuilder.BuildDetailedParts(p);
                    if (parts != null && parts.Count > 0)
                    {
                        Matrix3d worldMat = SteelStructureBuilder.GetPlacementMatrix(p);

                        // 优先取真实杆件（非钢板、非混凝土、长度 > 1mm）
                        var structuralParts = new List<SteelStructureBuilder.SolidMemberPart>();
                        var fallbackParts = new List<SteelStructureBuilder.SolidMemberPart>();
                        foreach (SteelStructureBuilder.SolidMemberPart part in parts)
                        {
                            if (part == null) continue;
                            if (part.StartPt.DistanceTo(part.EndPt) <= 1.0) continue;
                            fallbackParts.Add(part);
                            if (!part.IsPlate && !part.IsConcrete)
                                structuralParts.Add(part);
                        }

                        List<SteelStructureBuilder.SolidMemberPart> activeParts =
                            structuralParts.Count > 0 ? structuralParts : fallbackParts;

                        foreach (SteelStructureBuilder.SolidMemberPart part in activeParts)
                        {
                            Point3d worldStart = part.StartPt.TransformBy(worldMat);
                            Point3d worldEnd = part.EndPt.TransformBy(worldMat);
                            Vector3d worldVec = worldEnd - worldStart;
                            if (worldVec.Length <= 1.0) continue;

                            Vector3d worldAxis = worldVec.GetNormal();
                            ConnectionSelectionRules.ClassifyAxis(
                                worldAxis.X, worldAxis.Y, worldAxis.Z,
                                out bool isCol, out bool isHoriz, out bool isIncl);

                            SectionProfile sec = part.Section;
                            if (sec == null && !string.IsNullOrWhiteSpace(part.SectionName))
                                sec = SectionCatalogService.TryFindByName(part.SectionName);
                            if (sec == null)
                            {
                                string fallbackSecName = isCol
                                    ? p.ColumnSection
                                    : (isIncl ? (!string.IsNullOrWhiteSpace(p.BraceSection) ? p.BraceSection : p.BeamSection)
                                              : (!string.IsNullOrWhiteSpace(p.BeamSection) ? p.BeamSection : p.ColumnSection));
                                sec = SectionCatalogService.TryFindByName(fallbackSecName);
                            }

                            Vector3d webAxis = ResolvePartWebAxis(part, p, worldMat, worldAxis, isCol);
                            string secName = sec?.Name ?? part.SectionName ?? string.Empty;

                            results.Add(new PickedMemberInfo
                            {
                                Handle = handle,
                                Tag = p.Tag ?? string.Empty,
                                RoleName = part.RoleName ?? string.Empty,
                                Section = sec,
                                Grade = grade,
                                StartPoint = worldStart,
                                EndPoint = worldEnd,
                                WebAxis = webAxis,
                                IsColumn = isCol,
                                IsHorizontal = isHoriz,
                                IsInclined = isIncl,
                                IsTubular = ConnectionSelectionRules.IsTubularSectionName(secName)
                            });
                        }
                    }
                }
                catch
                {
                    // BuildDetailedParts 失败时安全回退到参数化单杆推导
                }
                finally
                {
                    if (parts != null)
                    {
                        foreach (SteelStructureBuilder.SolidMemberPart part in parts)
                        {
                            try { part?.Solid?.Dispose(); } catch { }
                        }
                    }
                    SectionSolidBuilder.ClearTemplateCache();
                }

                if (results.Count > 0)
                    return results;

                // 回退：基于 SteelStructureParams 的单杆轴线推导
                results.Add(BuildFallbackMemberFromParams(handle, p, grade));
                return results;
            }

            // 2. STEEL_EXT_COMP 扩展参数化实体：读取 ComponentType / ComponentName，按 GeometricExtents 主轴长细方向判定轴线
            if (Extended3DSolidBuilders.TryReadExtendedComponentMeta(
                ent, out string compId, out string compType, out string compName))
            {
                PickedMemberInfo extMember = BuildMemberFromExtents(ent, handle);
                if (extMember != null)
                {
                    extMember.Tag = compId ?? string.Empty;
                    extMember.RoleName = !string.IsNullOrWhiteSpace(compName) ? compName : (compType ?? string.Empty);
                    bool extTubular =
                        (!string.IsNullOrWhiteSpace(compType) &&
                         (compType.IndexOf("Grid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          compType.IndexOf("Chimney", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          compType.IndexOf("Pipe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                          compType.IndexOf("Tube", StringComparison.OrdinalIgnoreCase) >= 0)) ||
                        (!string.IsNullOrWhiteSpace(compName) &&
                         (compName.IndexOf("网架", StringComparison.Ordinal) >= 0 ||
                          compName.IndexOf("管", StringComparison.Ordinal) >= 0 ||
                          compName.IndexOf("烟囱", StringComparison.Ordinal) >= 0));
                    extMember.IsTubular = extTubular;
                    results.Add(extMember);
                }
                return results;
            }

            // 3. 无参数实体兜底：Curve 直接取起终点，其他实体按 GeometricExtents 最长边判定轴线（绝不把水平梁当柱）
            if (ent is Curve curve)
            {
                try
                {
                    Point3d p0 = curve.StartPoint;
                    Point3d p1 = curve.EndPoint;
                    Vector3d v = p1 - p0;
                    if (v.Length > 1e-3)
                    {
                        Vector3d axis = v.GetNormal();
                        ConnectionSelectionRules.ClassifyAxis(
                            axis.X, axis.Y, axis.Z,
                            out bool isCol, out bool isHoriz, out bool isIncl);
                        Vector3d web = isCol
                            ? Vector3d.XAxis
                            : Vector3d.ZAxis;
                        results.Add(new PickedMemberInfo
                        {
                            Handle = handle,
                            StartPoint = p0,
                            EndPoint = p1,
                            WebAxis = web,
                            IsColumn = isCol,
                            IsHorizontal = isHoriz,
                            IsInclined = isIncl
                        });
                        return results;
                    }
                }
                catch { }
            }

            PickedMemberInfo fallback = BuildMemberFromExtents(ent, handle);
            if (fallback != null)
                results.Add(fallback);

            return results;
        }

        private static Vector3d ResolvePartWebAxis(
            SteelStructureBuilder.SolidMemberPart part,
            SteelStructureParams p,
            Matrix3d worldMat,
            Vector3d worldAxis,
            bool isCol)
        {
            if (part?.PreferredXDir != null && part.PreferredXDir.Value.Length > 1e-6)
            {
                Vector3d prefWorld = part.PreferredXDir.Value.TransformBy(worldMat);
                if (prefWorld.Length > 1e-6)
                    return prefWorld.GetNormal();
            }

            if (isCol)
            {
                double totalRot = (p.RotationDeg * Math.PI / 180.0) + SectionSolidBuilder.GetOrientationRollRad(p.SectionOrientation);
                return new Vector3d(Math.Cos(totalRot), Math.Sin(totalRot), 0.0).GetNormal();
            }

            Vector3d localVec = part != null ? (part.EndPt - part.StartPt) : Vector3d.XAxis;
            if (localVec.Length > 1e-6)
            {
                SectionSolidBuilder.GetMemberAxes(
                    localVec.GetNormal(), p.SectionOrientation,
                    out Vector3d localX, out _, out _);
                Vector3d worldX = localX.TransformBy(worldMat);
                if (worldX.Length > 1e-6)
                    return worldX.GetNormal();
            }

            SectionSolidBuilder.GetMemberAxes(worldAxis, p.SectionOrientation, out Vector3d fallbackX, out _, out _);
            return fallbackX.Length > 1e-6 ? fallbackX.GetNormal() : Vector3d.XAxis;
        }

        private static PickedMemberInfo BuildFallbackMemberFromParams(
            string handle,
            SteelStructureParams p,
            SteelGrade grade)
        {
            var info = new PickedMemberInfo
            {
                Handle = handle,
                Tag = p.Tag ?? string.Empty,
                Grade = grade
            };

            string secName = p.StructureType == ParametricStructureType.SteelColumn
                ? p.ColumnSection
                : (!string.IsNullOrWhiteSpace(p.BeamSection) ? p.BeamSection : p.BraceSection);
            info.Section = SectionCatalogService.TryFindByName(secName);
            info.IsTubular = ConnectionSelectionRules.IsTubularSectionName(info.Section?.Name ?? secName);

            double rad = p.RotationDeg * Math.PI / 180.0;
            double totalRot = rad + SectionSolidBuilder.GetOrientationRollRad(p.SectionOrientation);

            if (p.StructureType == ParametricStructureType.SteelColumn)
            {
                info.StartPoint = new Point3d(p.OriginX, p.OriginY, p.OriginZ);
                info.EndPoint = new Point3d(p.OriginX, p.OriginY, p.OriginZ + Math.Max(100.0, p.Height));
                info.WebAxis = new Vector3d(Math.Cos(totalRot), Math.Sin(totalRot), 0.0).GetNormal();
            }
            else
            {
                double span = Math.Max(100.0, p.Span);
                info.StartPoint = new Point3d(p.OriginX, p.OriginY, p.OriginZ);
                info.EndPoint = new Point3d(
                    p.OriginX + span * Math.Cos(rad),
                    p.OriginY + span * Math.Sin(rad),
                    p.OriginZ + p.EndPointOffsetZ);
                info.WebAxis = new Vector3d(Math.Cos(totalRot), Math.Sin(totalRot), 0.0).GetNormal();
            }

            Vector3d axis = info.Axis;
            ConnectionSelectionRules.ClassifyAxis(
                axis.X, axis.Y, axis.Z,
                out bool isCol, out bool isHoriz, out bool isIncl);
            info.IsColumn = isCol;
            info.IsHorizontal = isHoriz;
            info.IsInclined = isIncl;
            return info;
        }

        private static PickedMemberInfo BuildMemberFromExtents(Entity ent, string handle)
        {
            try
            {
                Extents3d ext = ent.GeometricExtents;
                Vector3d diag = ext.MaxPoint - ext.MinPoint;
                double cx = (ext.MinPoint.X + ext.MaxPoint.X) * 0.5;
                double cy = (ext.MinPoint.Y + ext.MaxPoint.Y) * 0.5;
                double cz = (ext.MinPoint.Z + ext.MaxPoint.Z) * 0.5;

                Point3d p0;
                Point3d p1;
                Vector3d webAxis;
                if (diag.Z >= diag.X && diag.Z >= diag.Y)
                {
                    p0 = new Point3d(cx, cy, ext.MinPoint.Z);
                    p1 = new Point3d(cx, cy, ext.MaxPoint.Z);
                    webAxis = diag.X >= diag.Y ? Vector3d.XAxis : Vector3d.YAxis;
                }
                else if (diag.X >= diag.Y)
                {
                    p0 = new Point3d(ext.MinPoint.X, cy, cz);
                    p1 = new Point3d(ext.MaxPoint.X, cy, cz);
                    webAxis = Vector3d.ZAxis;
                }
                else
                {
                    p0 = new Point3d(cx, ext.MinPoint.Y, cz);
                    p1 = new Point3d(cx, ext.MaxPoint.Y, cz);
                    webAxis = Vector3d.ZAxis;
                }

                Vector3d v = p1 - p0;
                if (v.Length <= 1e-6) return null;

                Vector3d axis = v.GetNormal();
                ConnectionSelectionRules.ClassifyAxis(
                    axis.X, axis.Y, axis.Z,
                    out bool isCol, out bool isHoriz, out bool isIncl);

                return new PickedMemberInfo
                {
                    Handle = handle,
                    StartPoint = p0,
                    EndPoint = p1,
                    WebAxis = webAxis,
                    IsColumn = isCol,
                    IsHorizontal = isHoriz,
                    IsInclined = isIncl
                };
            }
            catch
            {
                return null;
            }
        }

        private static Vector3d OrientSecondaryAwayFromMain(PickedMemberInfo mainInfo, PickedMemberInfo secInfo, Point3d? knownOrigin = null)
        {
            Point3d origin = knownOrigin ?? ComputeConnectionOrigin(mainInfo, secInfo);
            double dStart = origin.DistanceTo(secInfo.StartPoint);
            double dEnd = origin.DistanceTo(secInfo.EndPoint);
            Vector3d dir = dEnd >= dStart
                ? (secInfo.EndPoint - secInfo.StartPoint)
                : (secInfo.StartPoint - secInfo.EndPoint);
            return dir.Length > 1e-6 ? dir.GetNormal() : Vector3d.XAxis;
        }

        private static Point3d ComputeConnectionOrigin(PickedMemberInfo mainInfo, PickedMemberInfo secInfo)
        {
            ConnectionSelectionRules.ComputeSegmentClosestPoint(
                mainInfo.ToSummary(), secInfo.ToSummary(),
                out double ox, out double oy, out double oz);
            return new Point3d(ox, oy, oz);
        }

        private static void AutoTuneInputForSections(ConnectionDesignInput input)
        {
            if (input == null) return;
            double secH = Math.Max(100.0, input.SecondarySection?.H ?? 400.0);
            double secB = Math.Max(100.0, input.SecondarySection?.B ?? 200.0);
            double mainB = Math.Max(100.0, input.MainSection?.B ?? 300.0);

            if (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment ||
                input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate)
            {
                input.PlateWidthMm = Math.Max(secB + 30.0, 200.0);
                input.PlateHeightMm = secH + (input.IsExtendedEndPlate ? 160.0 : 40.0);
                input.BoltGaugeMm = Math.Round(Math.Min(input.PlateWidthMm - 80.0, Math.Max(90.0, secB * 0.55)));
            }
            else if (input.ConnectionType == ConnectionType.ColumnBasePlate ||
                     input.ConnectionType == ConnectionType.ColumnBaseEmbedded)
            {
                double mainH = Math.Max(100.0, input.MainSection?.H ?? 300.0);
                input.PlateWidthMm = mainB + 160.0;
                input.PlateHeightMm = mainH + 160.0;
            }
        }

        private static List<StoredConnectionRecord> PickOrCollectPlacedConnections(Editor ed, Database db)
        {
            var pso = new PromptSelectionOptions
            {
                MessageForAdding = "\n请框选要生成报告/详图的已放置节点（直接回车则自动汇总全图全部节点）: ",
                AllowDuplicates = false
            };
            PromptSelectionResult psr = ed.GetSelection(pso);
            if (psr.Status == PromptStatus.OK && psr.Value != null && psr.Value.Count > 0)
            {
                return ConnectionDataStorage.CollectConnections(db, psr.Value.GetObjectIds());
            }

            return ConnectionDataStorage.CollectConnections(db, null);
        }

        private static bool TryPickInsertionPoint(Editor ed, string prompt, out Point3d point)
        {
            point = Point3d.Origin;
            var ppo = new PromptPointOptions(prompt)
            {
                AllowNone = true
            };
            PromptPointResult ppr = ed.GetPoint(ppo);
            if (ppr.Status == PromptStatus.Cancel)
                return false;
            if (ppr.Status == PromptStatus.OK)
                point = ppr.Value;
            return true;
        }

        private static string TryPickOptionalMemberHandle(Editor ed, string prompt)
        {
            var peo = new PromptEntityOptions(prompt)
            {
                AllowNone = true
            };
            PromptEntityResult per = ed.GetEntity(peo);
            if (per.Status == PromptStatus.OK && !per.ObjectId.IsNull)
                return per.ObjectId.Handle.ToString();
            return string.Empty;
        }

        private static void RegisterConnectionIntoSession(
            ConnectionDesignInput input,
            ConnectionDetailingPackage pkg,
            Point3d insertPt,
            string mainHandle = null,
            string secondaryHandle = null)
        {
            string resolvedMainHandle = string.IsNullOrWhiteSpace(mainHandle) ? $"M-{input.ConnectionId}" : mainHandle;
            string resolvedSecHandle = string.IsNullOrWhiteSpace(secondaryHandle) ? $"S-{input.ConnectionId}" : secondaryHandle;

            MemberSnapshot mainSnap = CreateMemberSnapshot(resolvedMainHandle, input.MainSection, input.MainSteelGrade, insertPt.Z);
            MemberSnapshot secSnap = CreateMemberSnapshot(resolvedSecHandle, input.SecondarySection, input.SecondarySteelGrade, insertPt.Z);

            SessionMemberSnapshots[resolvedMainHandle] = mainSnap;
            SessionMemberSnapshots[resolvedSecHandle] = secSnap;

            LinkageManager.RegisterConnection(input, mainSnap, secSnap, pkg);
            SyncSessionPackagesFromLinkageManager();
        }

        private static void SyncSessionPackagesFromLinkageManager()
        {
            SessionConnectionPackages.Clear();
            foreach (ConnectionLinkRecord rec in LinkageManager.Records)
            {
                if (rec.LatestPackage != null)
                    SessionConnectionPackages.Add(rec.LatestPackage);
            }
        }

        private static MemberSnapshot CreateMemberSnapshot(string handle, SectionProfile section, SteelGrade grade, double elevationMm)
        {
            return new MemberSnapshot
            {
                Handle = handle,
                SectionName = section?.Name ?? "HW300x300x10x15",
                H = section?.H ?? 300,
                B = section?.B ?? 300,
                Tw = section?.Tw ?? 10,
                Tf = section?.Tf ?? 15,
                SteelGrade = grade,
                ElevationMm = elevationMm
            };
        }

        private static void EnsureSessionConnectionsInitialized()
        {
            if (LinkageManager.Records.Count > 0)
            {
                SyncSessionPackagesFromLinkageManager();
                return;
            }

            foreach (ConnectionDesignInput input in BuildAllTwelveDefaultConnectionInputs())
            {
                ConnectionDetailingPackage pkg = ConnectionDetailingPipeline.Execute(input);
                RegisterConnectionIntoSession(input, pkg, Point3d.Origin);
            }
        }

        private static (string DetailPath, string HtmlPath) ExportPipeSupportPackage(
            PipeSupportEngineeringResult result,
            string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            string safeId = SanitizeFileName(result.Input?.SupportId ?? "PS-01");
            string dwgPath = Path.Combine(outputDirectory, $"{safeId}_支吊架施工详图.dwg");
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");

            string detailPath = ExportDetailDwg(dwgPath, result.DrawingSheet);
            File.WriteAllText(htmlPath, result.HtmlReport, new UTF8Encoding(true));
            return (detailPath, htmlPath);
        }

        /// <summary>
        /// 仅输出单构件 HTML 计算书与复核报告（供工程计算中心 SS_CALC_CENTER 调用，不读取 DrawingSheet，不生成 DWG/DXF）。
        /// </summary>
        internal static string ExportComponentCalcHtmlOnly(
            ParametricComponentResult result,
            string outputDirectory,
            string filePrefixOverride = null)
        {
            Directory.CreateDirectory(outputDirectory);
            string safeId = string.IsNullOrWhiteSpace(filePrefixOverride)
                ? SanitizeFileName(result?.Input?.ComponentId ?? "GJ-01")
                : filePrefixOverride;
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");
            File.WriteAllText(htmlPath, result?.HtmlReport ?? string.Empty, new UTF8Encoding(true));
            return htmlPath;
        }

        private static (string DetailPath, string HtmlPath) ExportComponentPackage(
            ParametricComponentResult result,
            string outputDirectory,
            string filePrefixOverride = null)
        {
            Directory.CreateDirectory(outputDirectory);
            string safeId = string.IsNullOrWhiteSpace(filePrefixOverride)
                ? SanitizeFileName(result.Input?.ComponentId ?? "GJ-01")
                : filePrefixOverride;
            string dwgPath = Path.Combine(outputDirectory, $"{safeId}_构件施工详图.dwg");
            string htmlPath = Path.Combine(outputDirectory, $"{safeId}_计算书与复核报告.html");

            string detailPath = ExportDetailDwg(dwgPath, result.DrawingSheet);
            File.WriteAllText(htmlPath, result.HtmlReport, new UTF8Encoding(true));
            return (detailPath, htmlPath);
        }

        /// <summary>
        /// 输出原生 DWG 详图（Unicode 文本，无代码页乱码）。写入失败时记录日志并返回 null，
        /// 不生成 DXF 替代文件；HTML 计算书仍照常输出。
        /// </summary>
        private static string ExportDetailDwg(string dwgPath, ConnectionDrawingSheet sheet)
        {
            try
            {
                if (sheet != null)
                    return ConnectionDwgDrawingService.ExportComposedSheetToDwgFile(dwgPath, sheet);
            }
            catch (System.Exception ex)
            {
                PluginDiagnosticsLog.LogException("ExportDetailDwg", ex);
            }

            return null;
        }

        private static string SummarizeClauseReferences(IEnumerable<CalculationStep> steps)
        {
            if (steps == null) return "GB 50017-2017";
            List<string> refs = steps
                .Select(s => s?.ClauseReference)
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => r.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .ToList();
            return refs.Count > 0 ? string.Join("；", refs) : "GB 50017-2017 / 16G519";
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "ITEM-01";
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name.Trim();
        }

        // =====================================================================
        // 六、12 类深化节点 / 8 类管道支吊架 / 8 类参数化构件典型工程默认输入
        // =====================================================================

        private static List<ConnectionDesignInput> BuildAllTwelveDefaultConnectionInputs()
        {
            string[] keys = { "EP", "WB", "SP", "GP", "BS", "CB", "DA", "CS", "RG", "CR", "KT", "EB" };
            return keys.Select(k => CreateDefaultConnectionInput(k, assignSequenceId: false)).ToList();
        }

        private static ConnectionDesignInput CreateDefaultConnectionInput(string key, bool assignSequenceId)
        {
            string k = (key ?? "EP").Trim().ToUpperInvariant();
            string seqSuffix = assignSequenceId ? $"{_nodeSeq++:D2}" : "01";

            switch (k)
            {
                case "WB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-WB{seqSuffix}",
                        NodeLabel = "梁柱栓焊混合刚接节点",
                        ConnectionType = ConnectionType.BeamColumnWeldedBoltedMoment,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 220,
                        MomentKnM = 240,
                        AxialKn = 0,
                        PlateThicknessMm = 12,
                        PlateWidthMm = 120,
                        PlateHeightMm = 310,
                        EndClearanceMm = 10,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 16,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 0,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 42,
                        WeldQualityGrade = WeldQualityGrade.Grade1,
                        IsFlangeFullPenetrationWeld = true,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8,
                        WeldAccessHoleRadiusMm = 25
                    };

                case "SP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-SP{seqSuffix}",
                        NodeLabel = "主次梁剪力板高强螺栓铰接节点",
                        ConnectionType = ConnectionType.BeamToBeamShearPlate,
                        MainSection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN350x175x7x11", Shape = SectionShapeType.HBeam, H = 350, B = 175, Tw = 7, Tf = 11 },
                        SeismicIntensity = 0,
                        SeismicFactorGammaRE = 1.0,
                        ShearKn = 135,
                        MomentKnM = 0,
                        AxialKn = 0,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 120,
                        PlateHeightMm = 300,
                        EndClearanceMm = 10,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 70,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        WebFilletLegMm = 6,
                        HasTopCope = true,
                        TopCopeLengthMm = 120,
                        TopCopeDepthMm = 25,
                        CopeFilletRadiusMm = 15
                    };

                case "GP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-GP{seqSuffix}",
                        NodeLabel = "支撑节点板高强螺栓连接节点",
                        ConnectionType = ConnectionType.BraceGussetPlate,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HM150x150x7x10", Shape = SectionShapeType.HBeam, H = 150, B = 150, Tw = 7, Tf = 10 },
                        IntersectionAngleDeg = 45.0,
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = 360,
                        ShearKn = 0,
                        MomentKnM = 0,
                        PlateThicknessMm = 14,
                        PlateWidthMm = 360,
                        PlateHeightMm = 420,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 80,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        WebFilletLegMm = 8
                    };

                case "BS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BS{seqSuffix}",
                        NodeLabel = "钢梁现场高强螺栓拼接节点",
                        ConnectionType = ConnectionType.BeamSpliceBolted,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 180,
                        MomentKnM = 190,
                        AxialKn = 30,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 220,
                        PlateHeightMm = 320,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 70,
                        BoltGaugeMm = 75,
                        FrictionFacesCount = 2
                    };

                case "CB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CB{seqSuffix}",
                        NodeLabel = "外露式钢柱脚深化节点",
                        ConnectionType = ConnectionType.ColumnBasePlate,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        AxialKn = -1200,
                        ShearKn = 120,
                        MomentKnM = 90,
                        PlateThicknessMm = 28,
                        PlateWidthMm = 500,
                        PlateHeightMm = 500,
                        HasShearKey = true,
                        ConcreteGrade = "C30",
                        AnchorBoltDiameterMm = 24,
                        AnchorBoltCount = 4
                    };

                case "DA":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-DA{seqSuffix}",
                        NodeLabel = "梁柱双角钢高强螺栓铰接节点",
                        ConnectionType = ConnectionType.BeamColumnDoubleAngleShear,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 180,
                        MomentKnM = 0,
                        AxialKn = 0,
                        DoubleAngleLegMm = 100,
                        DoubleAngleThicknessMm = 10,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 100,
                        PlateHeightMm = 290,
                        EndClearanceMm = 10,
                        BoltRows = 4,
                        BoltColumns = 1,
                        BoltPitchMm = 70,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 40,
                        FrictionFacesCount = 2
                    };

                case "CS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CS{seqSuffix}",
                        NodeLabel = "钢柱现场翼缘+腹板高强螺栓拼接节点",
                        ConnectionType = ConnectionType.ColumnSpliceBolted,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = -1200,
                        ShearKn = 120,
                        MomentKnM = 140,
                        PlateThicknessMm = 10,
                        PlateWidthMm = 240,
                        PlateHeightMm = 440,
                        ColumnSpliceFillerThicknessMm = 0,
                        FlangeSplicePlateThicknessMm = 16,
                        FlangeSplicePlateWidthMm = 320,
                        FlangeSplicePlateLengthMm = 920,
                        FlangeBoltRowsPerSide = 5,
                        FlangeBoltColumns = 2,
                        BoltRows = 4,
                        BoltColumns = 2,
                        BoltPitchMm = 75,
                        BoltGaugeMm = 120,
                        EdgeDistanceMm = 45,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 2
                    };

                case "RG":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-RG{seqSuffix}",
                        NodeLabel = "门式刚架屋脊双坡外伸端板拼接节点",
                        ConnectionType = ConnectionType.PortalFrameRidgeEndPlate,
                        MainSection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x8x12", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 8, Tf = 12 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        RoofSlopeRatio = 0.10,
                        MomentKnM = 150,
                        ShearKn = 85,
                        AxialKn = -60,
                        PlateThicknessMm = 22,
                        PlateWidthMm = 220,
                        PlateHeightMm = 610,
                        IsExtendedEndPlate = true,
                        EndPlateTopExtensionMm = 80,
                        EndPlateBottomExtensionMm = 80,
                        HasEndPlateStiffener = true,
                        EndPlateStiffenerThicknessMm = 10,
                        BoltRows = 6,
                        BoltColumns = 2,
                        BoltPitchMm = 80,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 55,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 8,
                        WebFilletLegMm = 8
                    };

                case "CR":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CR{seqSuffix}",
                        NodeLabel = "钢柱悬臂牛腿托座深化节点",
                        ConnectionType = ConnectionType.CantileverCorbelBracket,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 320,
                        MomentKnM = 0,
                        AxialKn = 0,
                        CorbelCantileverLengthMm = 550,
                        CorbelRootDepthMm = 500,
                        CorbelTipDepthMm = 300,
                        PlateThicknessMm = 14,
                        PlateWidthMm = 220,
                        PlateHeightMm = 500,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 16,
                        WeldQualityGrade = WeldQualityGrade.Grade1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 10,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8
                    };

                case "KT":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-KT{seqSuffix}",
                        NodeLabel = "圆管直接相贯焊接K/T型管节点",
                        ConnectionType = ConnectionType.TubularKTJointWelded,
                        MainSection = new SectionProfile { Name = "P299x12", Shape = SectionShapeType.PipeTube, H = 299, B = 299, Tw = 12, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "P168x8", Shape = SectionShapeType.PipeTube, H = 168, B = 168, Tw = 8, Tf = 8 },
                        IntersectionAngleDeg = 45.0,
                        TubularGapMm = 45.0,
                        IsRectangularTubularJoint = false,
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = 260,
                        ShearKn = 0,
                        MomentKnM = 0,
                        WebFilletLegMm = 8
                    };

                case "EB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-EB{seqSuffix}",
                        NodeLabel = "埋入式钢柱脚深化节点",
                        ConnectionType = ConnectionType.ColumnBaseEmbedded,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        AxialKn = -1600,
                        ShearKn = 180,
                        MomentKnM = 220,
                        PlateThicknessMm = 26,
                        PlateWidthMm = 500,
                        PlateHeightMm = 500,
                        EmbeddedDepthMm = 950,
                        EmbeddedConcreteCoverMm = 300,
                        ConcreteGrade = "C35",
                        FoundationWidthMm = 1200,
                        FoundationLengthMm = 1200,
                        FlangeFilletLegMm = 10,
                        WebFilletLegMm = 10
                    };

                case "FLUSH_EP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-FEP{seqSuffix}",
                        NodeLabel = "梁柱平齐端板节点",
                        ConnectionType = ConnectionType.BeamColumnFlushEndPlate,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        MomentKnM = 120, ShearKn = 140, AxialKn = 0,
                        PlateThicknessMm = 20, PlateWidthMm = 220, PlateHeightMm = 400,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 75, BoltGaugeMm = 110
                    };

                case "FLANGE_PL":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-FPL{seqSuffix}",
                        NodeLabel = "梁柱翼缘盖板刚接节点",
                        ConnectionType = ConnectionType.BeamColumnFlangePlateMoment,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        MomentKnM = 210, ShearKn = 180, AxialKn = 0,
                        PlateThicknessMm = 18, PlateWidthMm = 220, PlateHeightMm = 360,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 3, BoltPitchMm = 75, BoltGaugeMm = 110
                    };

                case "RBS_DOGBONE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-RBS{seqSuffix}",
                        NodeLabel = "梁柱狗骨式削弱节点",
                        ConnectionType = ConnectionType.BeamColumnRbsDogbone,
                        MainSection = new SectionProfile { Name = "HW400x400x13x21", Shape = SectionShapeType.HBeam, H = 400, B = 400, Tw = 13, Tf = 21 },
                        SecondarySection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SeismicIntensity = 8, SeismicFactorGammaRE = 0.85,
                        MomentKnM = 260, ShearKn = 210, AxialKn = 0,
                        PlateThicknessMm = 14, PlateWidthMm = 130, PlateHeightMm = 360,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 1, BoltPitchMm = 75
                    };

                case "BASE_PIN":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BPN{seqSuffix}",
                        NodeLabel = "铰接平板柱脚节点",
                        ConnectionType = ConnectionType.ColumnBasePinned,
                        MainSection = new SectionProfile { Name = "HW250x250x9x14", Shape = SectionShapeType.HBeam, H = 250, B = 250, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HW250x250x9x14", Shape = SectionShapeType.HBeam, H = 250, B = 250, Tw = 9, Tf = 14 },
                        AxialKn = -650, ShearKn = 60, MomentKnM = 0,
                        PlateThicknessMm = 22, PlateWidthMm = 400, PlateHeightMm = 400,
                        ConcreteGrade = "C30", AnchorBoltDiameterMm = 24, AnchorBoltCount = 4
                    };

                case "BASE_ENCASED":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BEN{seqSuffix}",
                        NodeLabel = "外包式钢柱脚节点",
                        ConnectionType = ConnectionType.ColumnBaseEncased,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        AxialKn = -1500, ShearKn = 180, MomentKnM = 220,
                        PlateThicknessMm = 26, PlateWidthMm = 520, PlateHeightMm = 520,
                        EmbeddedDepthMm = 900, ConcreteGrade = "C35", AnchorBoltDiameterMm = 24, AnchorBoltCount = 4
                    };

                case "BASE_SOCKET":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BSK{seqSuffix}",
                        NodeLabel = "杯口式钢柱脚节点",
                        ConnectionType = ConnectionType.ColumnBaseSocket,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        AxialKn = -1400, ShearKn = 160, MomentKnM = 190,
                        PlateThicknessMm = 24, PlateWidthMm = 500, PlateHeightMm = 500,
                        EmbeddedDepthMm = 850, ConcreteGrade = "C30", AnchorBoltDiameterMm = 24, AnchorBoltCount = 4
                    };

                case "BASE_SKEY":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BKY{seqSuffix}",
                        NodeLabel = "锚栓+抗剪键柱脚节点",
                        ConnectionType = ConnectionType.ColumnBaseShearKey,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        AxialKn = -1100, ShearKn = 240, MomentKnM = 130,
                        PlateThicknessMm = 28, PlateWidthMm = 500, PlateHeightMm = 500,
                        HasShearKey = true, ConcreteGrade = "C30", AnchorBoltDiameterMm = 27, AnchorBoltCount = 4
                    };

                case "BEAM_EP_SPL":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BES{seqSuffix}",
                        NodeLabel = "钢梁端板拼接节点",
                        ConnectionType = ConnectionType.BeamSpliceEndPlate,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        MomentKnM = 180, ShearKn = 150, AxialKn = 20,
                        PlateThicknessMm = 22, PlateWidthMm = 220, PlateHeightMm = 590,
                        BoltDiameterMm = 20, BoltRows = 6, BoltColumns = 2, BoltPitchMm = 80, BoltGaugeMm = 110
                    };

                case "CANTILEVER":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CTL{seqSuffix}",
                        NodeLabel = "悬挑梁刚接节点",
                        ConnectionType = ConnectionType.BeamCantileverSplice,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        MomentKnM = 210, ShearKn = 170, AxialKn = 0,
                        PlateThicknessMm = 16, PlateWidthMm = 220, PlateHeightMm = 340,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 75, BoltGaugeMm = 110
                    };

                case "BRACE_PIN":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BPN2{seqSuffix}",
                        NodeLabel = "支撑销轴连接节点",
                        ConnectionType = ConnectionType.BracePinConnection,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "P168x8", Shape = SectionShapeType.PipeTube, H = 168, B = 168, Tw = 8, Tf = 8 },
                        IntersectionAngleDeg = 45.0, AxialKn = 420, ShearKn = 0, MomentKnM = 0,
                        PlateThicknessMm = 24, PlateWidthMm = 380, PlateHeightMm = 420, BoltDiameterMm = 24
                    };

                case "BRACE_BRB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BRB{seqSuffix}",
                        NodeLabel = "BRB屈曲约束支撑节点",
                        ConnectionType = ConnectionType.BraceBrbConnection,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HM200x200x8x12", Shape = SectionShapeType.HBeam, H = 200, B = 200, Tw = 8, Tf = 12 },
                        IntersectionAngleDeg = 45.0, SeismicIntensity = 8, AxialKn = 650, ShearKn = 0, MomentKnM = 0,
                        PlateThicknessMm = 20, PlateWidthMm = 460, PlateHeightMm = 480,
                        BoltDiameterMm = 22, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 75, BoltGaugeMm = 90
                    };

                case "PURLIN_LAP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-PLP{seqSuffix}",
                        NodeLabel = "C/Z型檩条搭接节点",
                        ConnectionType = ConnectionType.PurlinCzLapConnection,
                        MainSection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        SecondarySection = new SectionProfile { Name = "Z200x70x20x2.5", Shape = SectionShapeType.Channel, H = 200, B = 70, Tw = 2.5, Tf = 2.5 },
                        MomentKnM = 12, ShearKn = 18, AxialKn = 0,
                        PlateThicknessMm = 8, PlateWidthMm = 420, PlateHeightMm = 180,
                        BoltDiameterMm = 12, BoltRows = 2, BoltColumns = 2, BoltPitchMm = 90, BoltGaugeMm = 100
                    };

                case "KNEE_BRACE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-KBR{seqSuffix}",
                        NodeLabel = "檩条/墙梁隅撑节点",
                        ConnectionType = ConnectionType.PurlinKneeBraceConnection,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "L50x5", Shape = SectionShapeType.Angle, H = 50, B = 50, Tw = 5, Tf = 5 },
                        IntersectionAngleDeg = 45.0, AxialKn = 22, ShearKn = 0, MomentKnM = 0,
                        PlateThicknessMm = 8, PlateWidthMm = 120, PlateHeightMm = 140,
                        BoltDiameterMm = 12, BoltRows = 2, BoltColumns = 1, BoltPitchMm = 50
                    };

                case "CRANE_BRAKE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CBK{seqSuffix}",
                        NodeLabel = "吊车梁制动板节点",
                        ConnectionType = ConnectionType.CraneBrakePlateConnection,
                        MainSection = new SectionProfile { Name = "HN600x280x12x18", Shape = SectionShapeType.HBeam, H = 600, B = 280, Tw = 12, Tf = 18 },
                        SecondarySection = new SectionProfile { Name = "HN300x150x6.5x9", Shape = SectionShapeType.HBeam, H = 300, B = 150, Tw = 6.5, Tf = 9 },
                        ShearKn = 95, MomentKnM = 0, AxialKn = 60,
                        PlateThicknessMm = 12, PlateWidthMm = 520, PlateHeightMm = 600,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 100, BoltGaugeMm = 100
                    };

                case "CRANE_CLAMP":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CCL{seqSuffix}",
                        NodeLabel = "吊车轨道压板与车挡节点",
                        ConnectionType = ConnectionType.CraneRailClampStop,
                        MainSection = new SectionProfile { Name = "HN600x280x12x18", Shape = SectionShapeType.HBeam, H = 600, B = 280, Tw = 12, Tf = 18 },
                        SecondarySection = new SectionProfile { Name = "QU70", Shape = SectionShapeType.HBeam, H = 120, B = 120, Tw = 28, Tf = 20 },
                        ShearKn = 80, AxialKn = 55, MomentKnM = 0,
                        PlateThicknessMm = 20, PlateWidthMm = 180, PlateHeightMm = 260,
                        BoltDiameterMm = 20, BoltRows = 2, BoltColumns = 2, BoltPitchMm = 90, BoltGaugeMm = 90
                    };

                case "TUBE_YX":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-TYX{seqSuffix}",
                        NodeLabel = "管桁架Y/X相贯节点",
                        ConnectionType = ConnectionType.TubularYXJointWelded,
                        MainSection = new SectionProfile { Name = "P273x10", Shape = SectionShapeType.PipeTube, H = 273, B = 273, Tw = 10, Tf = 10 },
                        SecondarySection = new SectionProfile { Name = "P159x8", Shape = SectionShapeType.PipeTube, H = 159, B = 159, Tw = 8, Tf = 8 },
                        IntersectionAngleDeg = 55.0, AxialKn = 240, ShearKn = 0, MomentKnM = 0,
                        WebFilletLegMm = 8
                    };

                case "SPHERE_NODE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-SPH{seqSuffix}",
                        NodeLabel = "网架螺栓球/焊接空心球节点",
                        ConnectionType = ConnectionType.SpaceGridSphereNode,
                        MainSection = new SectionProfile { Name = "WS300x10", Shape = SectionShapeType.PipeTube, H = 300, B = 300, Tw = 10, Tf = 10 },
                        SecondarySection = new SectionProfile { Name = "P114x4.5", Shape = SectionShapeType.PipeTube, H = 114, B = 114, Tw = 4.5, Tf = 4.5 },
                        AxialKn = 220, ShearKn = 0, MomentKnM = 0,
                        PlateThicknessMm = 12, PlateWidthMm = 300, PlateHeightMm = 300, BoltDiameterMm = 24
                    };

                case "PIPE_FLANGE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-PFL{seqSuffix}",
                        NodeLabel = "圆管法兰螺栓节点",
                        ConnectionType = ConnectionType.PipeFlangeBolted,
                        MainSection = new SectionProfile { Name = "P219x8", Shape = SectionShapeType.PipeTube, H = 219, B = 219, Tw = 8, Tf = 8 },
                        SecondarySection = new SectionProfile { Name = "P219x8", Shape = SectionShapeType.PipeTube, H = 219, B = 219, Tw = 8, Tf = 8 },
                        AxialKn = 280, MomentKnM = 35, ShearKn = 45,
                        PlateThicknessMm = 22, PlateWidthMm = 380, PlateHeightMm = 380,
                        BoltDiameterMm = 20, BoltRows = 8, BoltColumns = 1
                    };

                case "STIFFENER":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-STF{seqSuffix}",
                        NodeLabel = "腹板加劲肋深化节点",
                        ConnectionType = ConnectionType.WebStiffenerRibDetail,
                        MainSection = new SectionProfile { Name = "HN550x220x10x16", Shape = SectionShapeType.HBeam, H = 550, B = 220, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN550x220x10x16", Shape = SectionShapeType.HBeam, H = 550, B = 220, Tw = 10, Tf = 16 },
                        ShearKn = 360, AxialKn = 0, MomentKnM = 0,
                        PlateThicknessMm = 12, PlateWidthMm = 100, PlateHeightMm = 518, WebFilletLegMm = 8
                    };

                case "EMBED_ANCHOR":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-EMA{seqSuffix}",
                        NodeLabel = "预埋件/化学及后扩底锚栓节点",
                        ConnectionType = ConnectionType.EmbeddedAnchorPlate,
                        MainSection = new SectionProfile { Name = "HW250x250x9x14", Shape = SectionShapeType.HBeam, H = 250, B = 250, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN250x125x6x9", Shape = SectionShapeType.HBeam, H = 250, B = 125, Tw = 6, Tf = 9 },
                        ShearKn = 85, AxialKn = 45, MomentKnM = 25,
                        PlateThicknessMm = 16, PlateWidthMm = 300, PlateHeightMm = 320,
                        ConcreteGrade = "C30", AnchorBoltDiameterMm = 16, AnchorBoltCount = 4
                    };

                case "BOX_THRU_DIA":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BTD{seqSuffix}",
                        NodeLabel = "箱形柱隔板贯通式梁柱刚接节点",
                        ConnectionType = ConnectionType.BoxColumnThroughDiaphragm,
                        MainSection = new SectionProfile { Name = "B400x400x16", Shape = SectionShapeType.WeldedBox, H = 400, B = 400, Tw = 16, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        ShearKn = 220, MomentKnM = 240, AxialKn = 0,
                        PlateThicknessMm = 12, PlateWidthMm = 120, PlateHeightMm = 360,
                        DiaphragmThicknessMm = 20, DiaphragmExtensionMm = 35,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 1, BoltPitchMm = 70
                    };

                case "BOX_INT_DIA":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BID{seqSuffix}",
                        NodeLabel = "箱形柱内隔板(电渣焊)梁柱刚接节点",
                        ConnectionType = ConnectionType.BoxColumnInternalDiaphragmESW,
                        MainSection = new SectionProfile { Name = "B400x400x16", Shape = SectionShapeType.WeldedBox, H = 400, B = 400, Tw = 16, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        ShearKn = 210, MomentKnM = 220, AxialKn = 0,
                        PlateThicknessMm = 12, PlateWidthMm = 120, PlateHeightMm = 360,
                        DiaphragmThicknessMm = 20, EswHoleDiameterMm = 35,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 1, BoltPitchMm = 70
                    };

                case "H_WEAK_AXIS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-HWA{seqSuffix}",
                        NodeLabel = "H形柱弱轴梁柱刚接节点",
                        ConnectionType = ConnectionType.BeamColumnWeakAxisMoment,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        ShearKn = 180, MomentKnM = 185, AxialKn = 0,
                        PlateThicknessMm = 12, PlateWidthMm = 130, PlateHeightMm = 320,
                        WeakAxisStiffenerOutreachMm = 60,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 1, BoltPitchMm = 70
                    };

                case "BEAM_HAUNCH":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BHN{seqSuffix}",
                        NodeLabel = "梁端加腋加强型刚接节点",
                        ConnectionType = ConnectionType.BeamColumnHaunchedMoment,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        ShearKn = 240, MomentKnM = 280, AxialKn = 0,
                        HaunchMode = HaunchMode.Bottom, HaunchLengthMm = 450, HaunchDepthMm = 250, HaunchPlateThicknessMm = 14,
                        PlateThicknessMm = 24, PlateWidthMm = 240, PlateHeightMm = 780,
                        BoltDiameterMm = 24, BoltRows = 6, BoltColumns = 2, BoltPitchMm = 90, BoltGaugeMm = 110
                    };

                case "WEB_OPENING":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-WOP{seqSuffix}",
                        NodeLabel = "梁腹板开洞补强节点",
                        ConnectionType = ConnectionType.BeamWebOpeningReinforced,
                        MainSection = new SectionProfile { Name = "HN550x220x10x16", Shape = SectionShapeType.HBeam, H = 550, B = 220, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN550x220x10x16", Shape = SectionShapeType.HBeam, H = 550, B = 220, Tw = 10, Tf = 16 },
                        ShearKn = 210, MomentKnM = 120, AxialKn = 0,
                        OpeningShape = WebOpeningShape.Circular, OpeningWidthMm = 180, OpeningHeightMm = 160,
                        OpeningDistFromEndMm = 650, OpeningReinforceThicknessMm = 10,
                        PlateThicknessMm = 10, PlateWidthMm = 260, PlateHeightMm = 260
                    };

                case "CFST_RING":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CFR{seqSuffix}",
                        NodeLabel = "钢管混凝土柱加强环板与穿心牛腿节点",
                        ConnectionType = ConnectionType.CfstColumnRingPlate,
                        MainSection = new SectionProfile { Name = "P450x14", Shape = SectionShapeType.PipeTube, H = 450, B = 450, Tw = 14, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        ShearKn = 230, MomentKnM = 250, AxialKn = 0,
                        CfstRingMode = CfstRingMode.ExternalRing, RingPlateOutreachMm = 120, ThroughCorbelLengthMm = 450,
                        DiaphragmThicknessMm = 20, PlateThicknessMm = 12, PlateWidthMm = 120, PlateHeightMm = 350,
                        BoltDiameterMm = 20, BoltRows = 4, BoltColumns = 1, BoltPitchMm = 70
                    };

                case "COL_TRANSITION":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CTR{seqSuffix}",
                        NodeLabel = "柱截面转换拼接节点",
                        ConnectionType = ConnectionType.ColumnSectionTransitionSplice,
                        MainSection = new SectionProfile { Name = "B400x400x16", Shape = SectionShapeType.WeldedBox, H = 400, B = 400, Tw = 16, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        AxialKn = 1200, ShearKn = 95, MomentKnM = 110,
                        TransitionKind = ColumnTransitionKind.BoxToH, TransitionZoneLengthMm = 600,
                        PlateThicknessMm = 16, PlateWidthMm = 320, PlateHeightMm = 460,
                        BoltDiameterMm = 22, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 80, BoltGaugeMm = 120
                    };

                case "RHS_JOINT":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-RHS{seqSuffix}",
                        NodeLabel = "矩形/方钢管直接相贯焊接节点",
                        ConnectionType = ConnectionType.RhsDirectWeldedJoint,
                        MainSection = new SectionProfile { Name = "B250x250x10", Shape = SectionShapeType.SquareTube, H = 250, B = 250, Tw = 10, Tf = 10 },
                        SecondarySection = new SectionProfile { Name = "B150x150x8", Shape = SectionShapeType.SquareTube, H = 150, B = 150, Tw = 8, Tf = 8 },
                        IntersectionAngleDeg = 55.0, AxialKn = 260, ShearKn = 20, MomentKnM = 0,
                        RhsLayout = RhsJointLayout.Gap, TubularGapMm = 40, WebFilletLegMm = 8
                    };

                case "WELDED_SPHERE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-WSP{seqSuffix}",
                        NodeLabel = "焊接空心球网架节点",
                        ConnectionType = ConnectionType.SpaceGridWeldedHollowSphere,
                        MainSection = new SectionProfile { Name = "WS320x12", Shape = SectionShapeType.PipeTube, H = 320, B = 320, Tw = 12, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "P140x5", Shape = SectionShapeType.PipeTube, H = 140, B = 140, Tw = 5, Tf = 5 },
                        AxialKn = 260, ShearKn = 0, MomentKnM = 0,
                        SphereWithRib = true, SphereDiameterMm = 320, SphereWallThicknessMm = 12, WebFilletLegMm = 8
                    };

                case "BOLTED_SPHERE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BSP{seqSuffix}",
                        NodeLabel = "螺栓球网架节点",
                        ConnectionType = ConnectionType.SpaceGridBoltedSphere,
                        MainSection = new SectionProfile { Name = "BS200", Shape = SectionShapeType.PipeTube, H = 200, B = 200, Tw = 200, Tf = 200 },
                        SecondarySection = new SectionProfile { Name = "P114x4.5", Shape = SectionShapeType.PipeTube, H = 114, B = 114, Tw = 4.5, Tf = 4.5 },
                        AxialKn = 195, ShearKn = 0, MomentKnM = 0,
                        SphereDiameterMm = 200, SphereWallThicknessMm = 200, BoltDiameterMm = 27
                    };

                case "BEAM_COPE":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BCP{seqSuffix}",
                        NodeLabel = "主次梁切角与高差支托节点",
                        ConnectionType = ConnectionType.BeamToBeamCopeSupport,
                        MainSection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN350x175x7x11", Shape = SectionShapeType.HBeam, H = 350, B = 175, Tw = 7, Tf = 11 },
                        ShearKn = 145, AxialKn = 0, MomentKnM = 0,
                        HasTopCope = true, TopCopeLengthMm = 130, TopCopeDepthMm = 25, CopeFilletRadiusMm = 15, BeamCopeDropMm = 80,
                        PlateThicknessMm = 10, PlateWidthMm = 120, PlateHeightMm = 250,
                        BoltDiameterMm = 20, BoltRows = 3, BoltColumns = 1, BoltPitchMm = 70
                    };

                case "ECC_LINK":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-ECL{seqSuffix}",
                        NodeLabel = "偏心支撑耗能梁段加劲肋与斜撑节点",
                        ConnectionType = ConnectionType.EccentricBraceLinkStiffener,
                        MainSection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "B200x200x10", Shape = SectionShapeType.SquareTube, H = 200, B = 200, Tw = 10, Tf = 10 },
                        IntersectionAngleDeg = 48.0, AxialKn = 420, ShearKn = 320, MomentKnM = 95,
                        EccentricLinkLengthMm = 900, LinkStiffenerSpacingMm = 220,
                        PlateThicknessMm = 16, PlateWidthMm = 360, PlateHeightMm = 420,
                        BoltDiameterMm = 22, BoltRows = 4, BoltColumns = 2, BoltPitchMm = 75, BoltGaugeMm = 90
                    };

                case "BEARING":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-BRG{seqSuffix}",
                        NodeLabel = "钢支座节点(平板/弧形/球型/盆式)",
                        ConnectionType = ConnectionType.SteelBearingPlateSupport,
                        MainSection = new SectionProfile { Name = "B500x500x20", Shape = SectionShapeType.WeldedBox, H = 500, B = 500, Tw = 20, Tf = 20 },
                        SecondarySection = new SectionProfile { Name = "HN600x250x12x18", Shape = SectionShapeType.HBeam, H = 600, B = 250, Tw = 12, Tf = 18 },
                        AxialKn = 1800, ShearKn = 180, MomentKnM = 40,
                        BearingKind = BearingSupportKind.Spherical,
                        PlateThicknessMm = 35, PlateWidthMm = 520, PlateHeightMm = 520,
                        ConcreteGrade = "C40", AnchorBoltDiameterMm = 27, AnchorBoltCount = 4
                    };

                case "PURLIN_BRACKET":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-PBR{seqSuffix}",
                        NodeLabel = "檩托板与墙梁托板节点",
                        ConnectionType = ConnectionType.PurlinGirtBracketPlate,
                        MainSection = new SectionProfile { Name = "HN400x180x8x12", Shape = SectionShapeType.HBeam, H = 400, B = 180, Tw = 8, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "C200x70x20x2.5", Shape = SectionShapeType.ColdFormedC, H = 200, B = 70, Tw = 2.5, Tf = 2.5 },
                        ShearKn = 25, AxialKn = 8, MomentKnM = 0,
                        PurlinBracketWithStiffener = true,
                        PlateThicknessMm = 8, PlateWidthMm = 140, PlateHeightMm = 180,
                        BoltDiameterMm = 12, BoltRows = 2, BoltColumns = 1, BoltPitchMm = 80
                    };

                case "CAST_HUB":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-CSH{seqSuffix}",
                        NodeLabel = "铸钢多肢汇交节点",
                        ConnectionType = ConnectionType.CastSteelMultiLegJoint,
                        MainSection = new SectionProfile { Name = "P426x16", Shape = SectionShapeType.PipeTube, H = 426, B = 426, Tw = 16, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "P273x12", Shape = SectionShapeType.PipeTube, H = 273, B = 273, Tw = 12, Tf = 12 },
                        AxialKn = 680, ShearKn = 140, MomentKnM = 120,
                        CastLegCount = 4, CastTransitionRadiusMm = 80, CastWallThicknessMm = 24, CastBevelNeckLengthMm = 160,
                        PlateThicknessMm = 24
                    };

                case "DAMPER_EAR":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-VDE{seqSuffix}",
                        NodeLabel = "粘滞阻尼器双耳板销轴连接节点",
                        ConnectionType = ConnectionType.ViscousDamperDoubleEarPlate,
                        MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                        SecondarySection = new SectionProfile { Name = "P219x10", Shape = SectionShapeType.PipeTube, H = 219, B = 219, Tw = 10, Tf = 10 },
                        AxialKn = 450, ShearKn = 80, MomentKnM = 20,
                        DamperPinDiameterMm = 70, DamperPinHoleDiameterMm = 70.8, DamperEarThicknessMm = 28,
                        DamperEarEndDistMm = 110, DamperEarEdgeDistMm = 85, DamperHoleReinforceThicknessMm = 12,
                        PlateThicknessMm = 28, BoltDiameterMm = 22, BoltRows = 2, BoltColumns = 2, BoltPitchMm = 90, BoltGaugeMm = 140
                    };

                case "TUBE_KK":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-TKK{seqSuffix}",
                        NodeLabel = "圆管空间KK型多平面相贯焊接节点",
                        ConnectionType = ConnectionType.TubularKKJointWelded,
                        MainSection = new SectionProfile { Name = "P356x14", Shape = SectionShapeType.PipeTube, H = 356, B = 356, Tw = 14, Tf = 14 },
                        SecondarySection = new SectionProfile { Name = "P168x8", Shape = SectionShapeType.PipeTube, H = 168, B = 168, Tw = 8, Tf = 8 },
                        AxialKn = 320, ShearKn = 65, MomentKnM = 35,
                        IntersectionAngleDeg = 55.0, KkOutOfPlaneAngleDeg = 60.0, KkLongitudinalGapMm = 50.0, KkTransverseGapMm = 35.0,
                        PlateThicknessMm = 14
                    };

                case "URIB_CUTOUT":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-URC{seqSuffix}",
                        NodeLabel = "钢桥正交异性桥面板U肋过横隔板切口节点",
                        ConnectionType = ConnectionType.OrthotropicDeckURibDiaphragmCutout,
                        MainSection = new SectionProfile { Name = "HN500x200x10x16", Shape = SectionShapeType.HBeam, H = 500, B = 200, Tw = 10, Tf = 16 },
                        SecondarySection = new SectionProfile { Name = "HN300x150x6.5x9", Shape = SectionShapeType.HBeam, H = 300, B = 150, Tw = 6.5, Tf = 9 },
                        ShearKn = 140, AxialKn = 40, MomentKnM = 30,
                        URibCutoutKind = URibCutoutKind.Apple, DeckPlateThicknessMm = 16, URibHeightMm = 280,
                        URibTopWidthMm = 300, URibBottomWidthMm = 170, URibWallThicknessMm = 8, URibCutoutRadiusMm = 30,
                        PlateThicknessMm = 14
                    };

                case "XBRACE_CROSS":
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-XBC{seqSuffix}",
                        NodeLabel = "X形交叉支撑中心过板节点",
                        ConnectionType = ConnectionType.XBraceCrossingGussetNode,
                        MainSection = new SectionProfile { Name = "L140x140x12", Shape = SectionShapeType.Angle, H = 140, B = 140, Tw = 12, Tf = 12 },
                        SecondarySection = new SectionProfile { Name = "L140x140x12", Shape = SectionShapeType.Angle, H = 140, B = 140, Tw = 12, Tf = 12 },
                        AxialKn = 260, ShearKn = 40, MomentKnM = 0,
                        XBraceCrossingClearanceMm = 20.0, XBraceCrossingAngleDeg = 45.0,
                        PlateThicknessMm = 14, PlateWidthMm = 360, PlateHeightMm = 360,
                        BoltDiameterMm = 20, BoltRows = 2, BoltColumns = 2, BoltPitchMm = 70, BoltGaugeMm = 80
                    };

                default: // "EP"
                    return new ConnectionDesignInput
                    {
                        ConnectionId = $"JD-EP{seqSuffix}",
                        NodeLabel = "梁柱外伸端板高强螺栓刚接节点",
                        ConnectionType = ConnectionType.BeamColumnEndPlateMoment,
                        MainSection = new SectionProfile { Name = "HW300x300x10x15", Shape = SectionShapeType.HBeam, H = 300, B = 300, Tw = 10, Tf = 15 },
                        SecondarySection = new SectionProfile { Name = "HN400x200x8x13", Shape = SectionShapeType.HBeam, H = 400, B = 200, Tw = 8, Tf = 13 },
                        SeismicIntensity = 7,
                        SeismicFactorGammaRE = 0.85,
                        ShearKn = 160,
                        MomentKnM = 150,
                        AxialKn = 20,
                        PlateThicknessMm = 24,
                        PlateWidthMm = 220,
                        PlateHeightMm = 560,
                        IsExtendedEndPlate = true,
                        EndPlateTopExtensionMm = 80,
                        EndPlateBottomExtensionMm = 80,
                        HasColumnWebStiffener = true,
                        ColumnStiffenerThicknessMm = 14,
                        HasEndPlateStiffener = true,
                        EndPlateStiffenerThicknessMm = 10,
                        BoltRows = 6,
                        BoltColumns = 2,
                        BoltPitchMm = 80,
                        BoltGaugeMm = 110,
                        EdgeDistanceMm = 55,
                        EndDistanceMm = 45,
                        FrictionFacesCount = 1,
                        IsFlangeFullPenetrationWeld = true,
                        FlangeFilletLegMm = 8,
                        WebFilletLegMm = 8,
                        StiffenerFilletLegMm = 8
                    };
            }
        }

        private static List<PipeSupportDesignInput> BuildAllEightDefaultPipeSupportInputs()
        {
            ParametricStructureType[] types =
            {
                ParametricStructureType.PipeSpringHanger,
                ParametricStructureType.PipeConstantSpringHanger,
                ParametricStructureType.PipeGuideStopSupport,
                ParametricStructureType.PipeAnchorFixedSupport,
                ParametricStructureType.PipeSlidingPtfeShoe,
                ParametricStructureType.PipeCryogenicInsulatedSupport,
                ParametricStructureType.PipeRiserClampSupport,
                ParametricStructureType.PipeSwayBraceSnubber
            };
            return types.Select(t => CreateDefaultPipeSupportInput(t, assignSequenceId: false)).ToList();
        }

        private static PipeSupportDesignInput CreateDefaultPipeSupportInput(ParametricStructureType supportType, bool assignSequenceId)
        {
            string seq = assignSequenceId ? $"{_pipeSupportSeq++:D2}" : "01";
            switch (supportType)
            {
                case ParametricStructureType.PipeSpringHanger:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-VS{seq}",
                        SupportType = ParametricStructureType.PipeSpringHanger,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        VerticalLoadKn = 22.0,
                        ThermalDispZMm = -18.0,
                        SpringRateNPerMm = 140.0,
                        RodDiameterMm = 20,
                        SpanOrCantileverMm = 1400
                    };
                case ParametricStructureType.PipeConstantSpringHanger:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-PH{seq}",
                        SupportType = ParametricStructureType.PipeConstantSpringHanger,
                        PipeDnMm = 300,
                        PipeOuterDiaMm = 323.9,
                        VerticalLoadKn = 38.0,
                        ThermalDispZMm = -65.0,
                        RodDiameterMm = 24,
                        SpanOrCantileverMm = 1800
                    };
                case ParametricStructureType.PipeGuideStopSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-GD{seq}",
                        SupportType = ParametricStructureType.PipeGuideStopSupport,
                        PipeDnMm = 250,
                        PipeOuterDiaMm = 273.0,
                        VerticalLoadKn = 26.0,
                        LateralForceKn = 14.0,
                        AxialForceKn = 8.0,
                        ThermalDispXMm = 45.0,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeAnchorFixedSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-AN{seq}",
                        SupportType = ParametricStructureType.PipeAnchorFixedSupport,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        VerticalLoadKn = 30.0,
                        AxialForceKn = 45.0,
                        LateralForceKn = 18.0,
                        MomentKnM = 6.5,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-PT{seq}",
                        SupportType = ParametricStructureType.PipeSlidingPtfeShoe,
                        PipeDnMm = 300,
                        PipeOuterDiaMm = 323.9,
                        VerticalLoadKn = 42.0,
                        ThermalDispXMm = 60.0,
                        ThermalDispYMm = 5.0,
                        FrictionCoeff = 0.08,
                        SupportHeightMm = 150,
                        ShoeLengthMm = 400,
                        PlateThicknessMm = 14
                    };
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-CR{seq}",
                        SupportType = ParametricStructureType.PipeCryogenicInsulatedSupport,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        OperatingTempC = -104.0,
                        InsulationThicknessMm = 140.0,
                        VerticalLoadKn = 18.0,
                        CryoBlockAllowableMpa = 1.2,
                        SupportHeightMm = 200,
                        ShoeLengthMm = 350
                    };
                case ParametricStructureType.PipeRiserClampSupport:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-RS{seq}",
                        SupportType = ParametricStructureType.PipeRiserClampSupport,
                        PipeDnMm = 250,
                        PipeOuterDiaMm = 273.0,
                        VerticalLoadKn = 34.0,
                        MomentKnM = 1.5,
                        SupportHeightMm = 150
                    };
                case ParametricStructureType.PipeSwayBraceSnubber:
                default:
                    return new PipeSupportDesignInput
                    {
                        SupportId = $"PS-SW{seq}",
                        SupportType = ParametricStructureType.PipeSwayBraceSnubber,
                        PipeDnMm = 200,
                        PipeOuterDiaMm = 219.1,
                        AxialForceKn = 24.0,
                        LateralForceKn = 18.0,
                        RodDiameterMm = 24,
                        SpanOrCantileverMm = 1500
                    };
            }
        }

        private static List<ParametricComponentDesignInput> BuildAllEightDefaultComponentInputs()
        {
            ParametricStructureType[] types =
            {
                ParametricStructureType.SpaceGridTruss,
                ParametricStructureType.BoxGirderBeam,
                ParametricStructureType.LatticeLacedColumn,
                ParametricStructureType.PurlinGirtSystem,
                ParametricStructureType.MonorailHoistBeam,
                ParametricStructureType.SteelChimneyStack,
                ParametricStructureType.EquipmentSkidBase,
                ParametricStructureType.SteelSiloHopper
            };
            return types.Select(t => CreateDefaultComponentInput(t, assignSequenceId: false)).ToList();
        }

        private static ParametricComponentDesignInput CreateDefaultComponentInput(ParametricStructureType type, bool assignSequenceId)
        {
            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(type);
            if (assignSequenceId)
            {
                string prefix = input.ComponentId;
                int dashIdx = prefix.IndexOf('-');
                if (dashIdx > 0) prefix = prefix.Substring(0, dashIdx);
                input.ComponentId = $"{prefix}-{_componentSeq++:D2}";
            }
            return input;
        }
    }
}
