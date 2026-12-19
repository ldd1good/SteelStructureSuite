using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>节点三维实体 XData 持久化元数据（供后续拾取、双击编辑与联动刷新使用）</summary>
    public sealed class ConnectionXDataInfo
    {
        public string ConnectionId { get; set; } = string.Empty;
        public ConnectionType ConnectionType { get; set; } = ConnectionType.BeamColumnEndPlateMoment;
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public double MaxEta { get; set; }
    }

    /// <summary>
    /// AutoCAD Solid3d 32 类钢结构节点三维装配实体构造器：
    /// 1. 为全部 32 类节点构造包含主/次构件短段、连接板/法兰/节点球/轨道/压板/车挡、高强螺栓/锚栓与焊缝的真实三维装配体。
    /// 2. 所有钢板/构件实体置于图层 SS_PLATE，高强螺栓/锚栓置于图层 SS_BOLT。
    /// 3. 为所有生成实体写入 AppName = "STEEL_CONN" 的 XData 元数据，保持 100% 向后兼容。
    /// </summary>
    public static class Connection3DSolidBuilder
    {
        public const string XDataAppName = "STEEL_CONN";
        public const string PlateLayerName = "SS_PLATE";
        public const string BoltLayerName = "SS_BOLT";

        private const short PlateLayerColorIndex = 4;  // Cyan（钢板与构件高对比色）
        private const short BoltLayerColorIndex = 2;   // Yellow（高强螺栓/锚栓醒目色）

        private struct PlatePlacement
        {
            public Point3d Origin;
            public Vector3d UAxis;
            public Vector3d VAxis;
            public Vector3d NormalAxis;
            public bool PlaceBolts;
        }

        private sealed class AssemblyContext
        {
            public BlockTableRecord Ms;
            public Transaction Tr;
            public ConnectionXDataInfo XData;
            public List<ObjectId> CreatedIds;
            public Point3d Origin;
            public Vector3d MainDir;
            public Vector3d SecDir;
            public Vector3d OutDir;
            public ConnectionDesignInput Input;
            public ConnectionCalculationResult CalcResult;
            public double MainH;
            public double MainB;
            public double MainTw;
            public double MainTf;
            public double SecH;
            public double SecB;
            public double SecTw;
            public double SecTf;
            public double PlateT;
            public double BoltDia;
            public double BoltLen;
        }

        /// <summary>
        /// 在模型空间中将节点的全部三维构件、钢板、焊缝与螺栓实体封装为单一块参照（BlockReference），
        /// 确保单击任意零件即选中整个节点，双击直接进入参数/类型修改，并写入完整参数 XRecord。
        /// </summary>
        public static StoredConnectionRecord BuildAndPersistConnectionGroup(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            string mainHandle,
            string secondaryHandle,
            string preferredGroupName = "")
        {
            string safeId = new string((input?.ConnectionId ?? "JD").Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-').ToArray());
            if (string.IsNullOrEmpty(safeId)) safeId = "JD";
            string blockName = $"SS_CONN_{safeId}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";

            BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            while (bt.Has(blockName))
            {
                blockName = $"SS_CONN_{safeId}_{Guid.NewGuid().ToString("N").Substring(0, 8)}";
            }

            BlockTableRecord btr = new BlockTableRecord
            {
                Name = blockName,
                Origin = Point3d.Origin
            };
            ObjectId btrId = bt.Add(btr);
            tr.AddNewlyCreatedDBObject(btr, true);

            BuildConnectionSolids(
                db, tr, btr, Point3d.Origin, mainAxis, secondaryAxis,
                input, calcResult, mainHandle, secondaryHandle);

            BlockReference blkRef = new BlockReference(origin, btrId)
            {
                Layer = PlateLayerName
            };
            ObjectId blkRefId = ms.AppendEntity(blkRef);
            tr.AddNewlyCreatedDBObject(blkRef, true);

            var record = new StoredConnectionRecord
            {
                Input = input,
                Origin = origin,
                MainAxis = mainAxis.Length > 1e-6 ? mainAxis.GetNormal() : Vector3d.ZAxis,
                SecondaryAxis = secondaryAxis.Length > 1e-6 ? secondaryAxis.GetNormal() : Vector3d.XAxis,
                MainHandle = mainHandle ?? string.Empty,
                SecondaryHandle = secondaryHandle ?? string.Empty,
                GroupName = blockName,
                MemberEntityIds = new List<ObjectId> { blkRefId }
            };

            ConnectionDataStorage.SaveConnectionBlockData(tr, blkRefId, record);
            return record;
        }

        /// <summary>
        /// 在模型空间中构建指定节点的全部三维实体，并写入 STEEL_CONN 扩展数据。
        /// </summary>
        public static List<ObjectId> BuildConnectionSolids(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            return BuildConnectionSolids(
                db, tr, ms, origin, mainAxis, secondaryAxis,
                input, calcResult, string.Empty, string.Empty);
        }

        /// <summary>
        /// 在模型空间中构建指定节点的全部三维装配实体（主次构件短段 + 连接板/法兰/球/轨道 + 螺栓 + 焊缝），
        /// 并附带主/次构件句柄写入 STEEL_CONN 扩展数据。
        /// </summary>
        public static List<ObjectId> BuildConnectionSolids(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            string mainHandle,
            string secondaryHandle)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (tr == null) throw new ArgumentNullException(nameof(tr));
            if (ms == null) throw new ArgumentNullException(nameof(ms));
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (calcResult == null) throw new ArgumentNullException(nameof(calcResult));

            EnsureLayerExists(db, tr, PlateLayerName, PlateLayerColorIndex);
            EnsureLayerExists(db, tr, BoltLayerName, BoltLayerColorIndex);
            EnsureRegAppExists(db, tr, XDataAppName);

            ResolveConnectionFrame(
                input.ConnectionType,
                mainAxis,
                secondaryAxis,
                out Vector3d mainDir,
                out Vector3d secDir,
                out Vector3d outDir);
            ResolveBoltGeometry(input, calcResult, out double defaultBoltDia, out double defaultBoltLen);

            var ctx = new AssemblyContext
            {
                Ms = ms,
                Tr = tr,
                CreatedIds = new List<ObjectId>(),
                XData = new ConnectionXDataInfo
                {
                    ConnectionId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-01" : input.ConnectionId.Trim(),
                    ConnectionType = input.ConnectionType,
                    MainHandle = mainHandle ?? string.Empty,
                    SecondaryHandle = secondaryHandle ?? string.Empty,
                    MaxEta = calcResult.MaxUtilizationRatio
                },
                Origin = origin,
                MainDir = mainDir,
                SecDir = secDir,
                OutDir = outDir,
                Input = input,
                CalcResult = calcResult,
                MainH = Clamp(input.MainSection?.H ?? 300.0, 120.0, 1200.0),
                MainB = Clamp(input.MainSection?.B ?? 300.0, 100.0, 800.0),
                MainTw = Clamp(input.MainSection?.Tw ?? 10.0, 6.0, 40.0),
                MainTf = Clamp(input.MainSection?.Tf ?? 14.0, 8.0, 50.0),
                SecH = Clamp(input.SecondarySection?.H ?? 400.0, 120.0, 1200.0),
                SecB = Clamp(input.SecondarySection?.B ?? 200.0, 100.0, 600.0),
                SecTw = Clamp(input.SecondarySection?.Tw ?? 8.0, 6.0, 36.0),
                SecTf = Clamp(input.SecondarySection?.Tf ?? 12.0, 8.0, 46.0),
                PlateT = Clamp(input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 16.0, 8.0, 60.0),
                BoltDia = Clamp(defaultBoltDia, 12.0, 48.0),
                BoltLen = Clamp(defaultBoltLen, 50.0, 500.0)
            };

            BuildTypedConnectionAssembly(ctx);
            return ctx.CreatedIds;
        }

        /// <summary>
        /// 从已生成的节点三维实体读取 STEEL_CONN XData 元数据（供双击编辑与联动刷新调用）。
        /// </summary>
        public static bool TryReadConnectionXData(Entity entity, out ConnectionXDataInfo info)
        {
            info = null;
            if (entity == null) return false;

            ResultBuffer rb = entity.GetXDataForApplication(XDataAppName);
            if (rb == null) return false;

            using (rb)
            {
                var result = new ConnectionXDataInfo();
                bool hasAny = false;

                foreach (TypedValue tv in rb)
                {
                    if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString && tv.Value is string text)
                    {
                        if (text.StartsWith("ConnectionId=", StringComparison.Ordinal))
                        {
                            result.ConnectionId = text.Substring("ConnectionId=".Length);
                            hasAny = true;
                        }
                        else if (text.StartsWith("ConnectionType=", StringComparison.Ordinal))
                        {
                            string rawType = text.Substring("ConnectionType=".Length);
                            if (Enum.TryParse(rawType, true, out ConnectionType parsedType))
                                result.ConnectionType = parsedType;
                            hasAny = true;
                        }
                        else if (text.StartsWith("MainHandle=", StringComparison.Ordinal))
                        {
                            result.MainHandle = text.Substring("MainHandle=".Length);
                        }
                        else if (text.StartsWith("SecondaryHandle=", StringComparison.Ordinal))
                        {
                            result.SecondaryHandle = text.Substring("SecondaryHandle=".Length);
                        }
                    }
                    else if (tv.TypeCode == (int)DxfCode.ExtendedDataReal && tv.Value is double eta)
                    {
                        result.MaxEta = eta;
                    }
                }

                if (!hasAny) return false;
                info = result;
                return true;
            }
        }

        /// <summary>
        /// 构造单颗高强螺栓/锚栓三维实体（圆柱螺杆 + 六角螺头 + 六角螺帽布尔合并）。
        /// </summary>
        public static Solid3d CreateStandaloneBoltSolid(
            Point3d origin,
            Vector3d normalAxis,
            double boltDiameterMm,
            double boltLengthMm,
            double gripThicknessMm)
        {
            Vector3d normal = normalAxis.Length > 1e-6 ? normalAxis.GetNormal() : Vector3d.ZAxis;
            Vector3d uAxis = normal.GetPerpendicularVector().GetNormal();
            Vector3d vAxis = normal.CrossProduct(uAxis).GetNormal();
            var placement = new PlatePlacement
            {
                Origin = origin,
                UAxis = uAxis,
                VAxis = vAxis,
                NormalAxis = normal,
                PlaceBolts = true
            };
            return CreateBoltAssemblySolid(placement, 0.0, 0.0, boltDiameterMm, boltLengthMm, gripThicknessMm);
        }

        #region 32 类节点真实三维装配路由

        private static void BuildTypedConnectionAssembly(AssemblyContext ctx)
        {
            switch (ctx.Input.ConnectionType)
            {
                // ==================== 一、梁柱节点（6 类） ====================
                case ConnectionType.BeamColumnEndPlateMoment:
                    BuildBeamColumnEndPlate(ctx, extended: true);
                    break;
                case ConnectionType.BeamColumnFlushEndPlate:
                    BuildBeamColumnEndPlate(ctx, extended: false);
                    break;
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                    BuildBeamColumnWeldedBolted(ctx);
                    break;
                case ConnectionType.BeamColumnFlangePlateMoment:
                    BuildBeamColumnFlangePlate(ctx);
                    break;
                case ConnectionType.BeamColumnRbsDogbone:
                    BuildBeamColumnRbsDogbone(ctx);
                    break;
                case ConnectionType.BeamColumnDoubleAngleShear:
                    BuildBeamColumnDoubleAngle(ctx);
                    break;

                // ==================== 二、柱脚与预埋锚固节点（7 类） ====================
                case ConnectionType.ColumnBasePlate:
                    BuildColumnBaseRigidExposed(ctx, withShearKey: false);
                    break;
                case ConnectionType.ColumnBasePinned:
                    BuildColumnBasePinned(ctx);
                    break;
                case ConnectionType.ColumnBaseShearKey:
                    BuildColumnBaseRigidExposed(ctx, withShearKey: true);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    BuildColumnBaseEmbedded(ctx);
                    break;
                case ConnectionType.ColumnBaseEncased:
                    BuildColumnBaseEncased(ctx);
                    break;
                case ConnectionType.ColumnBaseSocket:
                    BuildColumnBaseSocket(ctx);
                    break;
                case ConnectionType.EmbeddedAnchorPlate:
                    BuildEmbeddedAnchorPlate(ctx);
                    break;

                // ==================== 三、梁梁拼接、悬挑与屋脊（6 类） ====================
                case ConnectionType.BeamToBeamShearPlate:
                    BuildBeamToBeamShearPlate(ctx);
                    break;
                case ConnectionType.BeamSpliceBolted:
                    BuildBeamSpliceBolted(ctx);
                    break;
                case ConnectionType.BeamSpliceEndPlate:
                    BuildBeamSpliceEndPlate(ctx);
                    break;
                case ConnectionType.BeamCantileverSplice:
                    BuildBeamCantileverSplice(ctx);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    BuildColumnSpliceBolted(ctx);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    BuildPortalFrameRidgeEndPlate(ctx);
                    break;

                // ==================== 四、牛腿、支撑与加劲肋（4 类） ====================
                case ConnectionType.CantileverCorbelBracket:
                    BuildCantileverCorbelBracket(ctx);
                    break;
                case ConnectionType.BraceGussetPlate:
                    BuildBraceGussetPlate(ctx, isBrb: false);
                    break;
                case ConnectionType.BraceBrbConnection:
                    BuildBraceGussetPlate(ctx, isBrb: true);
                    break;
                case ConnectionType.BracePinConnection:
                    BuildBracePinConnection(ctx);
                    break;
                case ConnectionType.WebStiffenerRibDetail:
                    BuildWebStiffenerRibDetail(ctx);
                    break;

                // ==================== 五、檩条与吊车梁节点（4 类） ====================
                case ConnectionType.PurlinCzLapConnection:
                    BuildPurlinCzLapConnection(ctx);
                    break;
                case ConnectionType.PurlinKneeBraceConnection:
                    BuildPurlinKneeBraceConnection(ctx);
                    break;
                case ConnectionType.CraneBrakePlateConnection:
                    BuildCraneBrakePlateConnection(ctx);
                    break;
                case ConnectionType.CraneRailClampStop:
                    BuildCraneRailClampStop(ctx);
                    break;

                // ==================== 六、空间网架与管结构节点（4 类） ====================
                case ConnectionType.TubularKTJointWelded:
                    BuildTubularKTJoint(ctx);
                    break;
                case ConnectionType.TubularYXJointWelded:
                    BuildTubularYXJoint(ctx);
                    break;
                case ConnectionType.SpaceGridSphereNode:
                    BuildSpaceGridSphereNode(ctx);
                    break;
                case ConnectionType.PipeFlangeBolted:
                    BuildPipeFlangeBolted(ctx);
                    break;

                // ==================== 七、扩展 14 类深化节点（16G519 / 23G518-1 / JGJ 7） ====================
                case ConnectionType.BoxColumnThroughDiaphragm:
                    BuildBoxColumnDiaphragm(ctx, throughDiaphragm: true);
                    break;
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                    BuildBoxColumnDiaphragm(ctx, throughDiaphragm: false);
                    break;
                case ConnectionType.BeamColumnWeakAxisMoment:
                    BuildBeamColumnWeakAxisMoment(ctx);
                    break;
                case ConnectionType.BeamColumnHaunchedMoment:
                    BuildBeamColumnHaunchedMoment(ctx);
                    break;
                case ConnectionType.BeamWebOpeningReinforced:
                    BuildBeamWebOpeningReinforced(ctx);
                    break;
                case ConnectionType.CfstColumnRingPlate:
                    BuildCfstColumnRingPlate(ctx);
                    break;
                case ConnectionType.ColumnSectionTransitionSplice:
                    BuildColumnSectionTransitionSplice(ctx);
                    break;
                case ConnectionType.RhsDirectWeldedJoint:
                    BuildRhsDirectWeldedJoint(ctx);
                    break;
                case ConnectionType.SpaceGridWeldedHollowSphere:
                    BuildSpaceGridWeldedHollowSphere(ctx);
                    break;
                case ConnectionType.SpaceGridBoltedSphere:
                    BuildSpaceGridSphereNode(ctx);
                    break;
                case ConnectionType.BeamToBeamCopeSupport:
                    BuildBeamToBeamCopeSupport(ctx);
                    break;
                case ConnectionType.EccentricBraceLinkStiffener:
                    BuildEccentricBraceLinkStiffener(ctx);
                    break;
                case ConnectionType.SteelBearingPlateSupport:
                    BuildSteelBearingPlateSupport(ctx);
                    break;
                case ConnectionType.PurlinGirtBracketPlate:
                    BuildPurlinGirtBracketPlate(ctx);
                    break;

                // ==================== 八、2.4.0 新增 5 类高阶深化节点 ====================
                case ConnectionType.CastSteelMultiLegJoint:
                    BuildCastSteelMultiLegJoint(ctx);
                    break;
                case ConnectionType.ViscousDamperDoubleEarPlate:
                    BuildViscousDamperDoubleEarPlate(ctx);
                    break;
                case ConnectionType.TubularKKJointWelded:
                    BuildTubularKKJointWelded(ctx);
                    break;
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    BuildOrthotropicDeckURibDiaphragmCutout(ctx);
                    break;
                case ConnectionType.XBraceCrossingGussetNode:
                    BuildXBraceCrossingGussetNode(ctx);
                    break;

                default:
                    BuildBeamColumnEndPlate(ctx, extended: true);
                    break;
            }
        }

        #endregion

        #region 一、梁柱节点（6 类）

        private static void BuildBeamColumnEndPlate(AssemblyContext ctx, bool extended)
        {
            double colLen = Math.Max(900.0, ctx.SecH * 2.2);
            double beamLen = Math.Max(650.0, ctx.SecH * 1.6);
            double epT = Math.Max(16.0, ctx.PlateT);
            double epW = Math.Max(ctx.SecB + 30.0, ctx.MainB * 0.92);
            double epExt = extended ? Math.Max(95.0, ctx.BoltDia * 4.5) : 12.0;
            double epH = ctx.SecH + 2.0 * epExt;

            // 1. 竖向 H 型钢柱段
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 2. 端板（紧贴柱翼缘外皮）
            Point3d epCenter = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5 + epT * 0.5);
            AddBox(ctx, epCenter, ctx.OutDir, ctx.MainDir, ctx.SecDir, epW, epH, epT);

            // 3. 水平 H 型钢梁段（从端板外侧伸出）
            Point3d beamStart = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5 + epT);
            AddHSection(ctx, beamStart, beamStart + ctx.SecDir * beamLen,
                ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 4. 端板与梁翼缘/腹板角焊缝
            AddWeldBead(ctx, beamStart + ctx.MainDir * (ctx.SecH * 0.5 + 3.0) - ctx.OutDir * (ctx.SecB * 0.48),
                beamStart + ctx.MainDir * (ctx.SecH * 0.5 + 3.0) + ctx.OutDir * (ctx.SecB * 0.48), 10.0);
            AddWeldBead(ctx, beamStart - ctx.MainDir * (ctx.SecH * 0.5 + 3.0) - ctx.OutDir * (ctx.SecB * 0.48),
                beamStart - ctx.MainDir * (ctx.SecH * 0.5 + 3.0) + ctx.OutDir * (ctx.SecB * 0.48), 10.0);

            // 5. 柱腹板横向加劲肋（两侧各上下 2 块）
            AddColumnWebContinuityStiffeners(ctx, ctx.SecH, ctx.SecTf, Math.Max(10.0, ctx.SecTf));

            // 6. 外伸端板专属：上下三角加劲肋
            if (extended)
            {
                double ribL = epExt * 0.88;
                double ribW = Math.Max(110.0, epExt * 1.15);
                double ribT = Math.Max(10.0, ctx.SecTw);
                AddRightTrianglePlate(ctx, beamStart + ctx.MainDir * (ctx.SecH * 0.5),
                    ctx.SecDir, ctx.MainDir, ctx.OutDir, ribW, ribL, ribT);
                AddRightTrianglePlate(ctx, beamStart - ctx.MainDir * (ctx.SecH * 0.5),
                    ctx.SecDir, -ctx.MainDir, -ctx.OutDir, ribW, ribL, ribT);
            }

            // 7. 高强螺栓群（穿过柱翼缘 + 端板）
            double gage = Math.Max(90.0, Math.Min(epW - 60.0, ctx.SecB * 0.55));
            double[] xs = { -gage * 0.5, gage * 0.5 };
            double[] ys = extended
                ? new[]
                {
                    ctx.SecH * 0.5 + epExt * 0.52,
                    ctx.SecH * 0.5 - ctx.SecTf - 55.0,
                    -(ctx.SecH * 0.5 - ctx.SecTf - 55.0),
                    -(ctx.SecH * 0.5 + epExt * 0.52)
                }
                : new[]
                {
                    ctx.SecH * 0.5 - ctx.SecTf - 50.0,
                    0.0,
                    -(ctx.SecH * 0.5 - ctx.SecTf - 50.0)
                };
            Point3d boltPlane = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5 + epT * 0.5 - ctx.MainTf * 0.5);
            AddBoltGrid(ctx, boltPlane, ctx.OutDir, ctx.MainDir, ctx.SecDir, xs, ys,
                ctx.BoltDia, epT + ctx.MainTf + ctx.BoltDia * 2.4, epT + ctx.MainTf);
        }

        private static void BuildBeamColumnWeldedBolted(AssemblyContext ctx)
        {
            double colLen = Math.Max(900.0, ctx.SecH * 2.2);
            double beamLen = Math.Max(680.0, ctx.SecH * 1.65);
            double tabT = Math.Max(12.0, ctx.PlateT);
            double tabW = Math.Max(120.0, ctx.BoltDia * 5.5);
            double tabH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            // 1. 柱段 + 梁段（梁翼缘直接顶贴柱翼缘全熔透坡口焊）
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            AddHSection(ctx, colFace + ctx.SecDir * 4.0, colFace + ctx.SecDir * beamLen,
                ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 梁上下翼缘全熔透焊缝 + 衬垫板
            double backingT = 8.0;
            AddBox(ctx, colFace + ctx.SecDir * 14.0 + ctx.MainDir * (ctx.SecH * 0.5 - ctx.SecTf - backingT * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, 24.0, ctx.SecB * 0.96, backingT);
            AddBox(ctx, colFace + ctx.SecDir * 14.0 - ctx.MainDir * (ctx.SecH * 0.5 - ctx.SecTf - backingT * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, 24.0, ctx.SecB * 0.96, backingT);
            AddWeldBead(ctx, colFace + ctx.MainDir * (ctx.SecH * 0.5 + 4.0) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace + ctx.MainDir * (ctx.SecH * 0.5 + 4.0) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);
            AddWeldBead(ctx, colFace - ctx.MainDir * (ctx.SecH * 0.5 + 4.0) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace - ctx.MainDir * (ctx.SecH * 0.5 + 4.0) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);

            // 3. 腹板单侧高强螺栓剪力板 + 柱腹板加劲肋
            Point3d tabCenter = colFace + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5);
            AddBox(ctx, tabCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            AddColumnWebContinuityStiffeners(ctx, ctx.SecH, ctx.SecTf, Math.Max(10.0, ctx.SecTf));

            // 4. 剪力板高强螺栓（4 颗竖向单列）
            double pitch = Math.Max(60.0, (tabH - 80.0) / 3.0);
            double[] ys = { 1.5 * pitch, 0.5 * pitch, -0.5 * pitch, -1.5 * pitch };
            AddBoltGrid(ctx, colFace + ctx.SecDir * (tabW * 0.65) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, ys,
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.2, tabT + ctx.SecTw);
        }

        private static void BuildBoxColumnDiaphragm(AssemblyContext ctx, bool throughDiaphragm)
        {
            double colLen = Math.Max(960.0, ctx.SecH * 2.3);
            double beamLen = Math.Max(680.0, ctx.SecH * 1.65);
            double colH = Math.Max(260.0, ctx.MainH);
            double colB = Math.Max(260.0, ctx.MainB);
            double td = Math.Max(18.0, ctx.Input.DiaphragmThicknessMm > 0 ? ctx.Input.DiaphragmThicknessMm : 20.0);
            double ext = throughDiaphragm ? Math.Max(25.0, ctx.Input.DiaphragmExtensionMm) : 0.0;
            double tabT = Math.Max(10.0, ctx.PlateT);
            double tabW = Math.Max(110.0, ctx.BoltDia * 5.2);
            double tabH = Math.Max(150.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            // 1. 箱形柱（4 块板围成箱形短段；贯通隔板时在梁翼缘标高插入隔板）
            double halfCol = colLen * 0.5;
            AddBox(ctx, ctx.Origin, ctx.SecDir, ctx.OutDir, ctx.MainDir, colH, colB, colLen);
            // 2. 上下贯通/内隔板（+Z 方向对应梁上下翼缘）
            double diaW = colH + 2.0 * ext;
            double diaB = colB + 2.0 * ext;
            double zTop = ctx.SecH * 0.5 - ctx.SecTf * 0.5;
            AddBox(ctx, ctx.Origin + ctx.MainDir * zTop, ctx.SecDir, ctx.OutDir, ctx.MainDir, diaW, diaB, td);
            AddBox(ctx, ctx.Origin - ctx.MainDir * zTop, ctx.SecDir, ctx.OutDir, ctx.MainDir, diaW, diaB, td);

            // 3. 水平 H 型钢梁 + 全熔透对接焊缝
            Point3d colFace = ctx.Origin + ctx.SecDir * (colH * 0.5 + ext);
            AddHSection(ctx, colFace, colFace + ctx.SecDir * beamLen, ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            AddWeldBead(ctx, colFace + ctx.MainDir * (ctx.SecH * 0.5) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace + ctx.MainDir * (ctx.SecH * 0.5) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);
            AddWeldBead(ctx, colFace - ctx.MainDir * (ctx.SecH * 0.5) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace - ctx.MainDir * (ctx.SecH * 0.5) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);

            // 4. 腹板竖直剪力板 + 4 颗高强螺栓
            Point3d tabCenter = colFace + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5);
            AddBox(ctx, tabCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            double pitch = Math.Max(60.0, (tabH - 60.0) / 3.0);
            double[] ys = { 1.5 * pitch, 0.5 * pitch, -0.5 * pitch, -1.5 * pitch };
            AddBoltGrid(ctx, colFace + ctx.SecDir * (tabW * 0.6) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, ys,
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.2, tabT + ctx.SecTw);
        }

        private static void BuildBeamColumnWeakAxisMoment(AssemblyContext ctx)
        {
            double colLen = Math.Max(920.0, ctx.SecH * 2.2);
            double beamLen = Math.Max(680.0, ctx.SecH * 1.65);
            double outreach = Math.Max(40.0, ctx.Input.WeakAxisStiffenerOutreachMm);
            double stfT = Math.Max(14.0, ctx.SecTf);
            double tabT = Math.Max(10.0, ctx.PlateT);
            double tabW = Math.Max(120.0, ctx.BoltDia * 5.2);
            double tabH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            // 1. H 柱（弱轴朝向 SecDir）
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.OutDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            // 2. 伸出柱翼缘的横向加劲肋
            double stfLen = ctx.MainB * 0.5 + outreach;
            double zTop = ctx.SecH * 0.5 - ctx.SecTf * 0.5;
            AddBox(ctx, ctx.Origin + ctx.SecDir * (stfLen * 0.5) + ctx.MainDir * zTop, ctx.SecDir, ctx.OutDir, ctx.MainDir, stfLen, ctx.SecB, stfT);
            AddBox(ctx, ctx.Origin + ctx.SecDir * (stfLen * 0.5) - ctx.MainDir * zTop, ctx.SecDir, ctx.OutDir, ctx.MainDir, stfLen, ctx.SecB, stfT);

            // 3. 梁段 + 腹板剪力板 + 螺栓
            Point3d beamStart = ctx.Origin + ctx.SecDir * stfLen;
            AddHSection(ctx, beamStart, beamStart + ctx.SecDir * beamLen, ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            Point3d tabCenter = beamStart + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5);
            AddBox(ctx, tabCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            double pitch = Math.Max(60.0, (tabH - 60.0) / 3.0);
            double[] ys = { 1.5 * pitch, 0.5 * pitch, -0.5 * pitch, -1.5 * pitch };
            AddBoltGrid(ctx, beamStart + ctx.SecDir * (tabW * 0.6) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, ys,
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.2, tabT + ctx.SecTw);
        }

        private static void BuildBeamColumnHaunchedMoment(AssemblyContext ctx)
        {
            double colLen = Math.Max(1050.0, ctx.SecH * 2.5);
            double beamLen = Math.Max(750.0, ctx.SecH * 1.8);
            double epT = Math.Max(20.0, ctx.PlateT);
            double hLen = Math.Max(220.0, ctx.Input.HaunchLengthMm);
            double hDep = Math.Max(120.0, ctx.Input.HaunchDepthMm);
            double hThk = Math.Max(10.0, ctx.Input.HaunchPlateThicknessMm);

            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            Point3d epCenter = colFace + ctx.SecDir * (epT * 0.5);
            double epH = ctx.SecH + (ctx.Input.HaunchMode == HaunchMode.Both ? 2.0 * hDep : hDep) + 120.0;
            double epW = Math.Max(ctx.SecB + 40.0, ctx.MainB);
            AddBox(ctx, epCenter, ctx.OutDir, ctx.MainDir, ctx.SecDir, epW, epH, epT);

            Point3d beamStart = colFace + ctx.SecDir * epT;
            AddHSection(ctx, beamStart, beamStart + ctx.SecDir * beamLen, ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 楔形腋板（下加腋 / 上加腋 / 双侧）
            if (ctx.Input.HaunchMode != HaunchMode.Top)
            {
                Point3d root = beamStart - ctx.MainDir * (ctx.SecH * 0.5);
                AddRightTrianglePlate(ctx, root, ctx.SecDir, -ctx.MainDir, ctx.OutDir, hLen, hDep, hThk);
            }
            if (ctx.Input.HaunchMode != HaunchMode.Bottom)
            {
                Point3d root = beamStart + ctx.MainDir * (ctx.SecH * 0.5);
                AddRightTrianglePlate(ctx, root, ctx.SecDir, ctx.MainDir, ctx.OutDir, hLen, hDep, hThk);
            }
            AddColumnWebContinuityStiffeners(ctx, ctx.SecH + hDep, ctx.SecTf, Math.Max(12.0, ctx.SecTf));
            double[] xs = { -epW * 0.28, epW * 0.28 };
            double[] ys = { ctx.SecH * 0.5 + 45.0, ctx.SecH * 0.5 - 55.0, -ctx.SecH * 0.5 + 55.0, -ctx.SecH * 0.5 - 45.0 };
            AddBoltGrid(ctx, colFace + ctx.SecDir * (epT * 0.5), ctx.OutDir, ctx.MainDir, ctx.SecDir, xs, ys,
                ctx.BoltDia, epT + ctx.MainTf + ctx.BoltDia * 2.2, epT + ctx.MainTf);
        }

        private static void BuildBeamWebOpeningReinforced(AssemblyContext ctx)
        {
            double beamLen = Math.Max(1100.0, ctx.MainH * 2.1);
            double openW = Math.Max(80.0, ctx.Input.OpeningWidthMm);
            double openH = ctx.Input.OpeningShape == WebOpeningShape.Circular ? openW : Math.Max(80.0, ctx.Input.OpeningHeightMm);
            double tr = Math.Max(8.0, ctx.Input.OpeningReinforceThicknessMm);

            AddHSection(ctx, ctx.Origin - ctx.MainDir * (beamLen * 0.5), ctx.Origin + ctx.MainDir * (beamLen * 0.5),
                ctx.OutDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            double ringR = Math.Max(openW, openH) * 0.5 + 45.0;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Point3d p = ctx.Origin + ctx.SecDir * (side * (ctx.MainTw * 0.5 + tr * 0.5));
                if (ctx.Input.OpeningShape == WebOpeningShape.Circular)
                    AddHollowTube(ctx, p - ctx.SecDir * (tr * 0.5), p + ctx.SecDir * (tr * 0.5), ringR, openW * 0.5);
                else
                    AddBox(ctx, p, ctx.MainDir, ctx.OutDir, ctx.SecDir, openW + 80.0, openH + 80.0, tr);
            }
            AddWeldBead(ctx, ctx.Origin - ctx.MainDir * ringR + ctx.OutDir * (openH * 0.5 + 35.0),
                ctx.Origin + ctx.MainDir * ringR + ctx.OutDir * (openH * 0.5 + 35.0), 8.0);
        }

        private static void BuildCfstColumnRingPlate(AssemblyContext ctx)
        {
            double colLen = Math.Max(960.0, ctx.SecH * 2.3);
            double beamLen = Math.Max(680.0, ctx.SecH * 1.65);
            double colR = Math.Max(140.0, ctx.MainH * 0.5);
            double outreach = Math.Max(60.0, ctx.Input.RingPlateOutreachMm);
            double tr = Math.Max(16.0, ctx.Input.DiaphragmThicknessMm > 0 ? ctx.Input.DiaphragmThicknessMm : 20.0);
            double tabT = Math.Max(10.0, ctx.PlateT);
            double tabW = Math.Max(110.0, ctx.BoltDia * 5.0);
            double tabH = Math.Max(150.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            AddHollowTube(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5), colR, Math.Max(20.0, colR - 14.0));
            double zTop = ctx.SecH * 0.5 - ctx.SecTf * 0.5;
            AddHollowTube(ctx, ctx.Origin + ctx.MainDir * (zTop - tr * 0.5), ctx.Origin + ctx.MainDir * (zTop + tr * 0.5), colR + outreach, colR);
            AddHollowTube(ctx, ctx.Origin - ctx.MainDir * (zTop + tr * 0.5), ctx.Origin - ctx.MainDir * (zTop - tr * 0.5), colR + outreach, colR);

            Point3d face = ctx.Origin + ctx.SecDir * (colR + outreach);
            AddHSection(ctx, face, face + ctx.SecDir * beamLen, ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            Point3d tabCenter = face + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5);
            AddBox(ctx, tabCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            double pitch = Math.Max(60.0, (tabH - 60.0) / 3.0);
            AddBoltGrid(ctx, face + ctx.SecDir * (tabW * 0.6) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, new[] { 1.5 * pitch, 0.5 * pitch, -0.5 * pitch, -1.5 * pitch },
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.2, tabT + ctx.SecTw);
        }

        private static void BuildColumnSectionTransitionSplice(AssemblyContext ctx)
        {
            double segLen = Math.Max(480.0, ctx.Input.TransitionZoneLengthMm);
            double botH = Math.Max(260.0, ctx.MainH);
            double botB = Math.Max(260.0, ctx.MainB);
            double tp = Math.Max(14.0, ctx.PlateT);

            AddBox(ctx, ctx.Origin - ctx.MainDir * (segLen * 0.55), ctx.SecDir, ctx.OutDir, ctx.MainDir, botH, botB, segLen);
            AddBox(ctx, ctx.Origin, ctx.SecDir, ctx.OutDir, ctx.MainDir, botH + 20.0, botB + 20.0, 20.0);
            AddHSection(ctx, ctx.Origin + ctx.MainDir * 10.0, ctx.Origin + ctx.MainDir * (segLen + 10.0),
                ctx.SecDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            foreach (double s in new[] { -1.0, 1.0 })
            {
                Point3d spPt = ctx.Origin + ctx.SecDir * (s * (ctx.SecH * 0.5 + tp * 0.5));
                AddBox(ctx, spPt, ctx.OutDir, ctx.MainDir, ctx.SecDir, ctx.SecB * 0.85, segLen * 0.7, tp);
                AddBoltGrid(ctx, spPt, ctx.OutDir, ctx.MainDir, ctx.SecDir,
                    new[] { -ctx.SecB * 0.25, ctx.SecB * 0.25 }, new[] { -120.0, -40.0, 40.0, 120.0 },
                    ctx.BoltDia, tp + ctx.SecTf + ctx.BoltDia * 2.2, tp + ctx.SecTf);
            }
        }

        private static void BuildRhsDirectWeldedJoint(AssemblyContext ctx)
        {
            double chordL = Math.Max(1100.0, ctx.MainH * 4.0);
            double brL = Math.Max(550.0, ctx.MainH * 2.2);
            double theta = Clamp(ctx.Input.IntersectionAngleDeg, 35.0, 85.0) * Math.PI / 180.0;
            AddBox(ctx, ctx.Origin, ctx.MainDir, ctx.OutDir, ctx.SecDir, chordL, ctx.MainB, ctx.MainH);
            Vector3d brDir = (ctx.MainDir * Math.Cos(theta) + ctx.SecDir * Math.Sin(theta)).GetNormal();
            Vector3d brUp = ctx.OutDir.CrossProduct(brDir).GetNormal();
            Point3d brStart = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.45);
            AddBox(ctx, brStart + brDir * (brL * 0.5), brDir, ctx.OutDir, brUp, brL, ctx.SecB, ctx.SecH);
            AddWeldBead(ctx, brStart - ctx.OutDir * (ctx.SecB * 0.5), brStart + ctx.OutDir * (ctx.SecB * 0.5), 10.0);
        }

        private static void BuildSpaceGridWeldedHollowSphere(AssemblyContext ctx)
        {
            double sphereR = Clamp(ctx.Input.SphereDiameterMm > 0 ? ctx.Input.SphereDiameterMm * 0.5 : ctx.MainH * 0.45, 95.0, 260.0);
            double strutR = Math.Max(36.0, sphereR * 0.34);
            double strutLen = Math.Max(380.0, sphereR * 3.0);
            AddSphere(ctx, ctx.Origin, sphereR);
            if (ctx.Input.SphereWithRib)
                AddBox(ctx, ctx.Origin, ctx.MainDir, ctx.SecDir, ctx.OutDir, sphereR * 1.9, sphereR * 1.9, 12.0);
            foreach (Vector3d d in new[] { ctx.MainDir, -ctx.MainDir, ctx.SecDir, -ctx.SecDir })
            {
                Point3d p0 = ctx.Origin + d * (sphereR * 0.88);
                AddHollowTube(ctx, p0, p0 + d * strutLen, strutR, Math.Max(24.0, strutR - 7.0));
                AddWeldBead(ctx, p0 - ctx.OutDir * strutR, p0 + ctx.OutDir * strutR, 8.0);
            }
        }

        private static void BuildBeamToBeamCopeSupport(AssemblyContext ctx)
        {
            double priLen = Math.Max(900.0, ctx.MainH * 2.0);
            double secLen = Math.Max(680.0, ctx.SecH * 1.7);
            double tabT = Math.Max(10.0, ctx.PlateT);
            double tabW = Math.Max(120.0, ctx.BoltDia * 5.2);
            double tabH = Math.Max(150.0, ctx.SecH * 0.72);
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (priLen * 0.5), ctx.Origin + ctx.MainDir * (priLen * 0.5),
                ctx.OutDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d priFace = ctx.Origin + ctx.SecDir * (ctx.MainB * 0.5);
            AddHSection(ctx, priFace + ctx.SecDir * 15.0, priFace + ctx.SecDir * secLen,
                ctx.OutDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            Point3d tabCenter = priFace + ctx.SecDir * (tabW * 0.5) + ctx.MainDir * (ctx.SecTw * 0.5 + tabT * 0.5);
            AddBox(ctx, tabCenter, ctx.SecDir, ctx.OutDir, ctx.MainDir, tabW, tabH, tabT);
            AddBox(ctx, priFace + ctx.SecDir * 55.0 - ctx.OutDir * (ctx.SecH * 0.5 + 12.0), ctx.SecDir, ctx.MainDir, ctx.OutDir, 110.0, 140.0, 14.0);
            double pitch = Math.Max(60.0, (tabH - 60.0) / 2.0);
            AddBoltGrid(ctx, priFace + ctx.SecDir * (tabW * 0.6) + ctx.MainDir * (tabT * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, new[] { 0.0 }, new[] { pitch, 0.0, -pitch },
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.2, tabT + ctx.SecTw);
        }

        private static void BuildEccentricBraceLinkStiffener(AssemblyContext ctx)
        {
            double linkLen = Math.Max(950.0, ctx.Input.EccentricLinkLengthMm);
            double gpT = Math.Max(14.0, ctx.PlateT);
            double theta = Clamp(ctx.Input.IntersectionAngleDeg, 35.0, 65.0) * Math.PI / 180.0;
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (linkLen * 0.5), ctx.Origin + ctx.MainDir * (linkLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            // 耗能梁段双侧加劲肋
            for (int i = -1; i <= 1; i++)
            {
                double x = i * Math.Max(180.0, ctx.Input.LinkStiffenerSpacingMm);
                AddBox(ctx, ctx.Origin + ctx.MainDir * x, ctx.MainDir, ctx.OutDir, ctx.SecDir, 10.0, ctx.MainB * 0.92, ctx.MainH - 2.0 * ctx.MainTf);
            }
            // 斜撑节点板 + 斜撑 + 螺栓
            Vector3d brDir = (ctx.MainDir * Math.Cos(theta) - ctx.SecDir * Math.Sin(theta)).GetNormal();
            Vector3d brPerp = ctx.OutDir.CrossProduct(brDir).GetNormal();
            Point3d gpCenter = ctx.Origin + ctx.MainDir * 120.0 - ctx.SecDir * (ctx.MainH * 0.5 + 140.0);
            AddBox(ctx, gpCenter, ctx.MainDir, ctx.SecDir, ctx.OutDir, 360.0, 320.0, gpT);
            AddBox(ctx, gpCenter + brDir * 320.0, brDir, brPerp, ctx.OutDir, 560.0, ctx.SecH, ctx.SecB);
            AddBoltGrid(ctx, gpCenter + brDir * 80.0, brDir, brPerp, ctx.OutDir,
                new[] { -60.0, 0.0, 60.0 }, new[] { -45.0, 45.0 },
                ctx.BoltDia, gpT + ctx.SecB + ctx.BoltDia * 2.2, gpT + ctx.SecB);
        }

        private static void BuildSteelBearingPlateSupport(AssemblyContext ctx)
        {
            double bp = Math.Max(340.0, ctx.Input.PlateWidthMm > 0 ? ctx.Input.PlateWidthMm : 520.0);
            double lp = Math.Max(340.0, ctx.Input.PlateHeightMm > 0 ? ctx.Input.PlateHeightMm : 520.0);
            double tp = Math.Max(22.0, ctx.PlateT);
            // 1. 下部混凝土垫石 + 锚栓
            AddBox(ctx, ctx.Origin - ctx.MainDir * 120.0, ctx.SecDir, ctx.OutDir, ctx.MainDir, bp + 220.0, lp + 220.0, 220.0, PlateLayerName);
            // 2. 下支座板 + 承压芯体 + 上支座板
            AddBox(ctx, ctx.Origin + ctx.MainDir * (tp * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, bp, lp, tp);
            AddCylinder(ctx, ctx.Origin + ctx.MainDir * tp, ctx.Origin + ctx.MainDir * (tp + 45.0), Math.Min(bp, lp) * 0.34);
            AddBox(ctx, ctx.Origin + ctx.MainDir * (tp * 1.5 + 45.0), ctx.SecDir, ctx.OutDir, ctx.MainDir, bp * 0.9, lp * 0.9, tp);
            double off = bp * 0.38;
            AddBoltGrid(ctx, ctx.Origin + ctx.MainDir * tp, ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { -off, off }, new[] { -off, off }, Math.Max(24.0, ctx.Input.AnchorBoltDiameterMm), 360.0, 60.0);
        }

        private static void BuildPurlinGirtBracketPlate(AssemblyContext ctx)
        {
            double beamLen = Math.Max(700.0, ctx.MainH * 1.6);
            double tp = Math.Max(6.0, ctx.PlateT);
            double pw = Math.Max(90.0, ctx.Input.PlateWidthMm > 0 ? ctx.Input.PlateWidthMm : 140.0);
            double ph = Math.Max(140.0, ctx.Input.PlateHeightMm > 0 ? ctx.Input.PlateHeightMm : 180.0);
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (beamLen * 0.5), ctx.Origin + ctx.MainDir * (beamLen * 0.5),
                ctx.OutDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d topFace = ctx.Origin + ctx.OutDir * (ctx.MainH * 0.5);
            AddBox(ctx, topFace + ctx.OutDir * (ph * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, pw, ph, tp);
            if (ctx.Input.PurlinBracketWithStiffener)
                AddRightTrianglePlate(ctx, topFace + ctx.MainDir * (tp * 0.5), ctx.MainDir, ctx.OutDir, ctx.SecDir, pw * 0.5, ph * 0.85, tp);
            AddCSection(ctx, topFace + ctx.OutDir * (ph * 0.55) - ctx.SecDir * 240.0, topFace + ctx.OutDir * (ph * 0.55) + ctx.SecDir * 240.0,
                ctx.OutDir, ctx.MainDir, ctx.SecH, ctx.SecB, 15.0, 3.0);
            AddBoltGrid(ctx, topFace + ctx.OutDir * (ph * 0.55), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { 0.0 }, new[] { -40.0, 40.0 }, Math.Max(12.0, ctx.BoltDia), tp + 28.0, tp + 6.0);
        }

        // ==================== 八、2.4.0 新增 5 类高阶深化节点三维装配 ====================

        private static void BuildCastSteelMultiLegJoint(AssemblyContext ctx)
        {
            int legCount = Math.Max(2, Math.Min(8, ctx.Input.CastLegCount));
            double mainD = Math.Max(240.0, ctx.MainH);
            double branchD = Math.Max(140.0, ctx.SecH);
            double neckLen = Math.Max(80.0, ctx.Input.CastBevelNeckLengthMm);
            double transR = Math.Max(30.0, ctx.Input.CastTransitionRadiusMm);
            double hubR = Math.Max(mainD * 0.62, branchD * 0.78);

            // 1. 铸钢核心汇交本体（主管汇交段 + 渐变过渡环板）
            AddCylinder(ctx, ctx.Origin - ctx.MainDir * (hubR * 1.1), ctx.Origin + ctx.MainDir * (hubR * 1.1), hubR);
            AddCylinder(ctx, ctx.Origin - ctx.MainDir * (hubR * 0.25), ctx.Origin + ctx.MainDir * (hubR * 0.25), hubR + Math.Min(45.0, transR * 0.45), PlateLayerName);

            // 2. 按汇交肢数生成空间多肢渐变铸钢套筒 + 等壁厚无缝钢管焊接坡口段
            for (int i = 0; i < legCount; i++)
            {
                double az = 2.0 * Math.PI * i / legCount;
                double elev = (i % 2 == 0) ? 0.55 : -0.45;
                Vector3d dir = (ctx.SecDir * Math.Cos(az) + ctx.OutDir * Math.Sin(az) + ctx.MainDir * elev).GetNormal();
                Point3d pRoot = ctx.Origin + dir * (hubR * 0.65);
                Point3d pNeckStart = ctx.Origin + dir * (hubR + transR * 0.9);
                Point3d pNeckEnd = pNeckStart + dir * neckLen;
                Point3d pPipeEnd = pNeckEnd + dir * Math.Max(220.0, branchD * 1.1);

                // 渐变铸钢分支套筒（大径过渡）
                AddCylinder(ctx, pRoot, pNeckStart, branchD * 0.58, PlateLayerName);
                // 等壁厚焊接坡口对接段
                AddCylinder(ctx, pNeckStart, pNeckEnd, branchD * 0.50);
                // 环向对接焊缝环
                AddCylinder(ctx, pNeckEnd - dir * 10.0, pNeckEnd + dir * 10.0, branchD * 0.53, PlateLayerName);
                // 无缝钢管接入段
                AddCylinder(ctx, pNeckEnd, pPipeEnd, branchD * 0.50);
            }
        }

        private static void BuildViscousDamperDoubleEarPlate(AssemblyContext ctx)
        {
            double pinD = Math.Max(30.0, ctx.Input.DamperPinDiameterMm);
            double holeD0 = Math.Max(pinD + 0.5, ctx.Input.DamperPinHoleDiameterMm);
            double earT = Math.Max(14.0, ctx.Input.DamperEarThicknessMm);
            double endA = Math.Max(1.35 * holeD0, ctx.Input.DamperEarEndDistMm);
            double edgeC = Math.Max(1.0 * holeD0, ctx.Input.DamperEarEdgeDistMm);
            double reinfT = Math.Max(6.0, ctx.Input.DamperHoleReinforceThicknessMm);
            double earW = Math.Max(2.0 * edgeC + holeD0, 220.0);
            double earL = Math.Max(endA + holeD0 * 0.5 + 150.0, 320.0);
            double earGap = Math.Max(earT * 1.4, 52.0);
            double baseT = Math.Max(22.0, earT);
            double baseW = earW + 140.0;

            // 1. 支座端板 + 侧向加劲肋 + 连接高强螺栓组
            AddBox(ctx, ctx.Origin, ctx.SecDir, ctx.OutDir, ctx.MainDir, baseT, baseW, baseW);
            double bOff = baseW * 0.34;
            AddBoltGrid(ctx, ctx.Origin, ctx.OutDir, ctx.MainDir, ctx.SecDir,
                new[] { -bOff, bOff }, new[] { -bOff, bOff }, Math.Max(20.0, ctx.BoltDia), baseT + 60.0, baseT + 20.0);

            // 2. 上下双耳板 + 孔周贴焊补强环板 + 侧向三角加劲肋
            Point3d pinCenter = ctx.Origin + ctx.SecDir * (baseT * 0.5 + earL - endA);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                double offset = side * (earGap * 0.5 + earT * 0.5);
                Point3d earCenter = ctx.Origin + ctx.SecDir * (baseT * 0.5 + earL * 0.5) + ctx.OutDir * offset;
                AddBox(ctx, earCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, earL, earW, earT);

                // 孔周贴焊补强环板
                Point3d ringStart = pinCenter + ctx.OutDir * (side * (earGap * 0.5 + earT));
                Point3d ringEnd = ringStart + ctx.OutDir * (side * reinfT);
                AddCylinder(ctx, ringStart, ringEnd, holeD0 * 0.88, PlateLayerName);

                // 耳板根部加劲肋
                Point3d stfCenter = ctx.Origin + ctx.SecDir * (baseT * 0.5 + 75.0) + ctx.OutDir * (side * (earGap * 0.5 + earT + 45.0));
                AddBox(ctx, stfCenter, ctx.SecDir, ctx.OutDir, ctx.MainDir, 150.0, 90.0, 14.0);
            }

            // 3. 实心销轴 + 两端挡板
            double pinHalf = earGap * 0.5 + earT + reinfT + 28.0;
            AddCylinder(ctx, pinCenter - ctx.OutDir * pinHalf, pinCenter + ctx.OutDir * pinHalf, pinD * 0.5);
            AddCylinder(ctx, pinCenter - ctx.OutDir * (pinHalf + 12.0), pinCenter - ctx.OutDir * pinHalf, pinD * 0.72, PlateLayerName);
            AddCylinder(ctx, pinCenter + ctx.OutDir * pinHalf, pinCenter + ctx.OutDir * (pinHalf + 12.0), pinD * 0.72, PlateLayerName);

            // 4. 阻尼器端部叉耳 + 阻尼器缸筒接头
            AddBox(ctx, pinCenter + ctx.SecDir * 110.0, ctx.SecDir, ctx.MainDir, ctx.OutDir, 220.0, earW * 0.75, earGap * 0.82);
            AddCylinder(ctx, pinCenter + ctx.SecDir * 210.0, pinCenter + ctx.SecDir * 560.0, Math.Max(75.0, earW * 0.36));
        }

        private static void BuildTubularKKJointWelded(AssemblyContext ctx)
        {
            double chordD = Math.Max(356.0, ctx.MainH);
            double rawBraceD = Math.Max(114.0, ctx.SecH);
            double braceD = rawBraceD <= chordD * 0.78 ? rawBraceD : chordD * 0.58;
            double thetaDeg = (ctx.Input.IntersectionAngleDeg >= 30.0 && ctx.Input.IntersectionAngleDeg <= 72.0)
                ? ctx.Input.IntersectionAngleDeg
                : 55.0;
            double theta = thetaDeg * Math.PI / 180.0;
            double phi = Clamp(ctx.Input.KkOutOfPlaneAngleDeg, 30.0, 120.0) * Math.PI / 180.0;
            double g1 = Math.Max(20.0, ctx.Input.KkLongitudinalGapMm);
            double chordLen = Math.Max(1600.0, chordD * 4.5);
            double braceLen = Math.Max(560.0, braceD * 3.0);

            // 1. 连续圆管主管 + 主管两侧环向加劲环板
            AddCylinder(ctx, ctx.Origin - ctx.MainDir * (chordLen * 0.5), ctx.Origin + ctx.MainDir * (chordLen * 0.5), chordD * 0.5);
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                Point3d rc = ctx.Origin + ctx.MainDir * (sx * (g1 + braceD * 0.95));
                AddCylinder(ctx, rc - ctx.MainDir * 8.0, rc + ctx.MainDir * 8.0, chordD * 0.5 + 32.0, PlateLayerName);
            }

            // 2. 双平面共 4 根斜向圆管支管 + 马鞍形相贯焊缝环
            double halfPhi = phi * 0.5;
            foreach (double planeSign in new[] { -1.0, 1.0 })
            {
                Vector3d planeNormalRadial = (ctx.SecDir * Math.Cos(halfPhi) + ctx.OutDir * (planeSign * Math.Sin(halfPhi))).GetNormal();
                foreach (double longSign in new[] { -1.0, 1.0 })
                {
                    Vector3d brDir = (ctx.MainDir * (longSign * Math.Cos(theta)) + planeNormalRadial * Math.Sin(theta)).GetNormal();
                    Point3d pStart = ctx.Origin + ctx.MainDir * (longSign * (g1 * 0.5 + braceD * 0.35)) + planeNormalRadial * (chordD * 0.32);
                    Point3d pEnd = pStart + brDir * braceLen;
                    AddCylinder(ctx, pStart, pEnd, braceD * 0.5);
                    // 马鞍口相贯焊缝环
                    Point3d pWeld = ctx.Origin + ctx.MainDir * (longSign * (g1 * 0.5 + braceD * 0.42)) + planeNormalRadial * (chordD * 0.48);
                    AddCylinder(ctx, pWeld - brDir * 14.0, pWeld + brDir * 14.0, braceD * 0.56, PlateLayerName);
                }
            }
        }

        private static void BuildOrthotropicDeckURibDiaphragmCutout(AssemblyContext ctx)
        {
            double deckT = Math.Max(12.0, ctx.Input.DeckPlateThicknessMm);
            double uH = Math.Max(180.0, ctx.Input.URibHeightMm);
            double uTopW = Math.Max(220.0, ctx.Input.URibTopWidthMm);
            double uBotW = Math.Max(120.0, ctx.Input.URibBottomWidthMm);
            double uT = Math.Max(6.0, ctx.Input.URibWallThicknessMm);
            double cutR = Clamp(ctx.Input.URibCutoutRadiusMm, 20.0, 45.0);
            double diaT = Math.Max(10.0, ctx.PlateT);
            double segLen = 900.0;
            double deckW = Math.Max(uTopW + 360.0, 680.0);
            double diaH = uH + 260.0;

            // 1. 正交异性钢桥面顶板
            AddBox(ctx, ctx.Origin + ctx.OutDir * (deckT * 0.5), ctx.MainDir, ctx.SecDir, ctx.OutDir, segLen, deckW, deckT);

            // 2. 闭口梯形 U 肋（左右斜腹板 + 底板 + 顶板角焊缝条）
            double slopeDx = (uTopW - uBotW) * 0.5;
            double webLen = Math.Sqrt(uH * uH + slopeDx * slopeDx);
            foreach (double side in new[] { -1.0, 1.0 })
            {
                Vector3d webDown = (ctx.SecDir * (-side * slopeDx) - ctx.OutDir * uH).GetNormal();
                Vector3d webNormal = ctx.MainDir.CrossProduct(webDown).GetNormal();
                Point3d webMid = ctx.Origin + ctx.SecDir * (side * (uTopW + uBotW) * 0.25) - ctx.OutDir * (uH * 0.5);
                AddBox(ctx, webMid, ctx.MainDir, webDown, webNormal, segLen, webLen, uT);
                // 顶板与 U 肋角焊缝条
                AddBox(ctx, ctx.Origin + ctx.SecDir * (side * uTopW * 0.5) - ctx.OutDir * 5.0, ctx.MainDir, ctx.SecDir, ctx.OutDir, segLen, 10.0, 10.0, PlateLayerName);
            }
            AddBox(ctx, ctx.Origin - ctx.OutDir * (uH - uT * 0.5), ctx.MainDir, ctx.SecDir, ctx.OutDir, segLen, uBotW, uT);

            // 3. 带局部弧形切口的连续横隔板（左右全高侧翼连续贯通 + U 肋斜边过渡填充 + 切口下方中部腹板）
            double sideWingW = (deckW - uTopW) * 0.5;
            double botDiaH = Math.Max(140.0, diaH - uH - cutR);
            double totalDiaH = uH + cutR + botDiaH;
            foreach (double side in new[] { -1.0, 1.0 })
            {
                // 左右侧翼从顶板底面连续延伸至横隔板底缘，不再出现通长横向断缝
                Point3d wingCenter = ctx.Origin + ctx.SecDir * (side * (uTopW * 0.5 + sideWingW * 0.5)) - ctx.OutDir * (totalDiaH * 0.5);
                AddBox(ctx, wingCenter, ctx.MainDir, ctx.SecDir, ctx.OutDir, diaT, sideWingW, totalDiaH);

                // U 肋斜腹板外侧阶梯过渡填充，使开孔仅局部贴合 U 肋底缘弧形切口
                const int slopeSlices = 3;
                double sliceH = (uH - 12.0) / slopeSlices;
                for (int sl = 0; sl < slopeSlices; sl++)
                {
                    double zTop = sl * sliceH;
                    double zMid = zTop + sliceH * 0.5;
                    double ribHalfAtTop = uTopW * 0.5 - slopeDx * (zTop / uH);
                    double fillW = (uTopW * 0.5) - ribHalfAtTop;
                    if (fillW > 2.0)
                    {
                        Point3d fillCenter = ctx.Origin + ctx.SecDir * (side * (ribHalfAtTop + fillW * 0.5)) - ctx.OutDir * zMid;
                        AddBox(ctx, fillCenter, ctx.MainDir, ctx.SecDir, ctx.OutDir, diaT, fillW, sliceH);
                    }
                }

                // 横隔板竖向加劲肋
                Point3d stfCenter = ctx.Origin + ctx.MainDir * (diaT * 0.5 + 45.0) + ctx.SecDir * (side * (uTopW * 0.5 + sideWingW * 0.6)) - ctx.OutDir * (totalDiaH * 0.5);
                AddBox(ctx, stfCenter, ctx.MainDir, ctx.SecDir, ctx.OutDir, 90.0, 12.0, totalDiaH - 20.0);
            }
            // 横隔板 U 肋局部弧形切口下方中部腹板段（宽度 uTopW，与左右全高侧翼齐平衔接）
            AddBox(ctx, ctx.Origin - ctx.OutDir * (uH + cutR + botDiaH * 0.5), ctx.MainDir, ctx.SecDir, ctx.OutDir, diaT, uTopW, botDiaH);
        }

        private static void BuildXBraceCrossingGussetNode(AssemblyContext ctx)
        {
            double angle = Clamp(ctx.Input.XBraceCrossingAngleDeg, 30.0, 65.0) * Math.PI / 180.0;
            double tp = Math.Max(10.0, ctx.PlateT);
            double clearance = Math.Max(10.0, ctx.Input.XBraceCrossingClearanceMm);
            double plateW = Math.Max(280.0, ctx.Input.PlateWidthMm > 0 ? ctx.Input.PlateWidthMm : 360.0);
            double plateH = Math.Max(280.0, ctx.Input.PlateHeightMm > 0 ? ctx.Input.PlateHeightMm : 360.0);
            double braceLen = Math.Max(780.0, plateW * 2.2);

            Vector3d d1 = (ctx.MainDir * Math.Cos(angle) + ctx.SecDir * Math.Sin(angle)).GetNormal();
            Vector3d d2 = (ctx.MainDir * Math.Cos(angle) - ctx.SecDir * Math.Sin(angle)).GetNormal();
            Vector3d p1 = ctx.OutDir.CrossProduct(d1).GetNormal();
            Vector3d p2 = ctx.OutDir.CrossProduct(d2).GetNormal();

            // 1. 贯通斜撑（连续通过中心）
            AddBox(ctx, ctx.Origin, d1, p1, ctx.OutDir, braceLen, ctx.MainH * 0.45, Math.Max(16.0, clearance));

            // 2. 交叉断开斜撑（在中心过板处断开为左右两段）
            double splitGap = Math.Max(120.0, ctx.MainH * 0.4);
            double segHalfLen = (braceLen - splitGap) * 0.5;
            AddBox(ctx, ctx.Origin + d2 * (splitGap * 0.5 + segHalfLen * 0.5), d2, p2, ctx.OutDir, segHalfLen, ctx.SecH * 0.45, Math.Max(16.0, clearance));
            AddBox(ctx, ctx.Origin - d2 * (splitGap * 0.5 + segHalfLen * 0.5), d2, p2, ctx.OutDir, segHalfLen, ctx.SecH * 0.45, Math.Max(16.0, clearance));

            // 3. 上、下错层布置的两块中心交叉过板 + 填板加劲肋
            double halfClr = clearance * 0.5 + tp * 0.5;
            AddBox(ctx, ctx.Origin + ctx.OutDir * halfClr, ctx.MainDir, ctx.SecDir, ctx.OutDir, plateW, plateH, tp);
            AddBox(ctx, ctx.Origin - ctx.OutDir * halfClr, ctx.MainDir, ctx.SecDir, ctx.OutDir, plateW, plateH, tp);
            AddBox(ctx, ctx.Origin + d2 * (plateW * 0.25), d2, p2, ctx.OutDir, plateW * 0.35, plateH * 0.28, clearance * 0.85, PlateLayerName);
            AddBox(ctx, ctx.Origin - d2 * (plateW * 0.25), d2, p2, ctx.OutDir, plateW * 0.35, plateH * 0.28, clearance * 0.85, PlateLayerName);

            // 4. 中心高强螺栓组（穿透上下两块过板与斜撑）
            double pX = Math.Max(60.0, ctx.Input.BoltPitchMm);
            double pY = Math.Max(60.0, ctx.Input.BoltGaugeMm);
            AddBoltGrid(ctx, ctx.Origin, d2, p2, ctx.OutDir,
                new[] { -pX * 1.5, -pX * 0.5, pX * 0.5, pX * 1.5 }, new[] { -pY * 0.5, pY * 0.5 },
                ctx.BoltDia, clearance + 2.0 * tp + ctx.BoltDia * 2.2, clearance + 2.0 * tp);
        }


        private static void BuildBeamColumnFlangePlate(AssemblyContext ctx)
        {
            double colLen = Math.Max(920.0, ctx.SecH * 2.25);
            double beamLen = Math.Max(780.0, ctx.SecH * 1.9);
            double fpT = Math.Max(16.0, ctx.PlateT);
            double fpLen = Math.Max(320.0, ctx.BoltDia * 15.0);
            double fpW = Math.Max(ctx.SecB + 20.0, ctx.SecB * 1.08);
            double gap = 15.0;

            // 1. 柱段 + 梁段
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            AddHSection(ctx, colFace + ctx.SecDir * gap, colFace + ctx.SecDir * beamLen,
                ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 上下翼缘盖板（焊接于柱翼缘，高强螺栓栓接于梁翼缘）
            Point3d topPlate = colFace + ctx.SecDir * (fpLen * 0.5) + ctx.MainDir * (ctx.SecH * 0.5 + fpT * 0.5);
            Point3d botPlate = colFace + ctx.SecDir * (fpLen * 0.5) - ctx.MainDir * (ctx.SecH * 0.5 + fpT * 0.5);
            AddBox(ctx, topPlate, ctx.SecDir, ctx.OutDir, ctx.MainDir, fpLen, fpW, fpT);
            AddBox(ctx, botPlate, ctx.SecDir, ctx.OutDir, ctx.MainDir, fpLen, fpW, fpT);

            // 盖板与柱翼缘根部焊缝
            AddWeldBead(ctx, colFace + ctx.MainDir * (ctx.SecH * 0.5 + fpT + 2.0) - ctx.OutDir * (fpW * 0.48),
                colFace + ctx.MainDir * (ctx.SecH * 0.5 + fpT + 2.0) + ctx.OutDir * (fpW * 0.48), 12.0);
            AddWeldBead(ctx, colFace - ctx.MainDir * (ctx.SecH * 0.5 + fpT + 2.0) - ctx.OutDir * (fpW * 0.48),
                colFace - ctx.MainDir * (ctx.SecH * 0.5 + fpT + 2.0) + ctx.OutDir * (fpW * 0.48), 12.0);

            // 3. 翼缘盖板竖向高强螺栓群（2列×3排）
            double pitchX = Math.Max(70.0, (fpLen - 110.0) / 2.0);
            double startX = gap + 65.0;
            double[] flangeXs = { startX - fpLen * 0.5, startX + pitchX - fpLen * 0.5, startX + 2.0 * pitchX - fpLen * 0.5 };
            double[] flangeYs = { -ctx.SecB * 0.30, ctx.SecB * 0.30 };
            AddBoltGrid(ctx, topPlate - ctx.MainDir * (ctx.SecTf * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                flangeXs, flangeYs, ctx.BoltDia, fpT + ctx.SecTf + ctx.BoltDia * 2.2, fpT + ctx.SecTf);
            AddBoltGrid(ctx, botPlate + ctx.MainDir * (ctx.SecTf * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                flangeXs, flangeYs, ctx.BoltDia, fpT + ctx.SecTf + ctx.BoltDia * 2.2, fpT + ctx.SecTf);

            // 4. 腹板剪力板 + 螺栓 + 柱腹板加劲肋
            double tabW = Math.Max(120.0, ctx.BoltDia * 5.5);
            double tabH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 55.0);
            double tabT = Math.Max(10.0, ctx.SecTw + 2.0);
            AddBox(ctx, colFace + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            AddBoltGrid(ctx, colFace + ctx.SecDir * (tabW * 0.65) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, new[] { -tabH * 0.28, 0.0, tabH * 0.28 },
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.0, tabT + ctx.SecTw);
            AddColumnWebContinuityStiffeners(ctx, ctx.SecH, ctx.SecTf, fpT);
        }

        private static void BuildBeamColumnRbsDogbone(AssemblyContext ctx)
        {
            double colLen = Math.Max(920.0, ctx.SecH * 2.25);
            double beamLen = Math.Max(820.0, ctx.SecH * 2.0);

            // 1. 柱段
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 2. 梁段（上下翼缘带真实狗骨式圆弧削弱 RBS）
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            double webH = Math.Max(60.0, ctx.SecH - 2.0 * ctx.SecTf);
            AddBox(ctx, colFace + ctx.SecDir * (beamLen * 0.5), ctx.SecDir, ctx.MainDir, ctx.OutDir, beamLen, webH, ctx.SecTw);

            double rbsA = Math.Max(100.0, ctx.SecB * 0.65);
            double rbsB = Math.Max(260.0, ctx.SecH * 0.72);
            double rbsC = Math.Max(32.0, ctx.SecB * 0.22);
            AddDogboneFlangePlate(ctx, colFace + ctx.MainDir * (ctx.SecH * 0.5 - ctx.SecTf * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, beamLen, ctx.SecB, ctx.SecTf, rbsA, rbsB, rbsC);
            AddDogboneFlangePlate(ctx, colFace - ctx.MainDir * (ctx.SecH * 0.5 - ctx.SecTf * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, beamLen, ctx.SecB, ctx.SecTf, rbsA, rbsB, rbsC);

            // 3. 翼缘坡口焊缝 + 腹板剪力板 + 螺栓 + 柱腹板加劲肋
            AddWeldBead(ctx, colFace + ctx.MainDir * (ctx.SecH * 0.5 + 3.0) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace + ctx.MainDir * (ctx.SecH * 0.5 + 3.0) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);
            AddWeldBead(ctx, colFace - ctx.MainDir * (ctx.SecH * 0.5 + 3.0) - ctx.OutDir * (ctx.SecB * 0.5),
                colFace - ctx.MainDir * (ctx.SecH * 0.5 + 3.0) + ctx.OutDir * (ctx.SecB * 0.5), 14.0);

            double tabW = Math.Max(110.0, ctx.BoltDia * 5.0);
            double tabH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);
            double tabT = Math.Max(10.0, ctx.SecTw + 2.0);
            AddBox(ctx, colFace + ctx.SecDir * (tabW * 0.5) + ctx.OutDir * (ctx.SecTw * 0.5 + tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, tabW, tabH, tabT);
            AddBoltGrid(ctx, colFace + ctx.SecDir * (tabW * 0.62) + ctx.OutDir * (tabT * 0.5),
                ctx.SecDir, ctx.MainDir, ctx.OutDir, new[] { 0.0 }, new[] { -tabH * 0.30, 0.0, tabH * 0.30 },
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.0, tabT + ctx.SecTw);
            AddColumnWebContinuityStiffeners(ctx, ctx.SecH, ctx.SecTf, Math.Max(12.0, ctx.SecTf));
        }

        private static void BuildBeamColumnDoubleAngle(AssemblyContext ctx)
        {
            double colLen = Math.Max(860.0, ctx.SecH * 2.1);
            double beamLen = Math.Max(650.0, ctx.SecH * 1.6);
            double gap = 12.0;
            double leg = Math.Max(90.0, ctx.BoltDia * 4.5);
            double angT = Math.Max(10.0, ctx.PlateT * 0.75);
            double angH = Math.Max(180.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            // 1. 柱段 + 梁段
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            AddHSection(ctx, colFace + ctx.SecDir * gap, colFace + ctx.SecDir * beamLen,
                ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 梁腹板两侧双角钢（L 形肢分别紧贴梁腹板与柱翼缘）
            foreach (double sign in new[] { 1.0, -1.0 })
            {
                Point3d corner = colFace + ctx.OutDir * (sign * ctx.SecTw * 0.5);
                // 贴梁腹板肢
                AddBox(ctx, corner + ctx.SecDir * (leg * 0.5) + ctx.OutDir * (sign * angT * 0.5),
                    ctx.SecDir, ctx.MainDir, ctx.OutDir, leg, angH, angT);
                // 贴柱翼缘肢
                AddBox(ctx, corner + ctx.SecDir * (angT * 0.5) + ctx.OutDir * (sign * leg * 0.5),
                    ctx.OutDir, ctx.MainDir, ctx.SecDir, leg, angH, angT);
            }

            // 3. 两组正交高强螺栓（梁腹板双剪螺栓 + 柱翼缘抗剪螺栓）
            double[] ys = { -angH * 0.30, 0.0, angH * 0.30 };
            AddBoltGrid(ctx, colFace + ctx.SecDir * (leg * 0.62), ctx.SecDir, ctx.MainDir, ctx.OutDir,
                new[] { 0.0 }, ys, ctx.BoltDia, ctx.SecTw + 2.0 * angT + ctx.BoltDia * 2.2, ctx.SecTw + 2.0 * angT);
            double colBoltY = ctx.SecTw * 0.5 + leg * 0.58;
            AddBoltGrid(ctx, colFace + ctx.SecDir * (angT * 0.5 - ctx.MainTf * 0.5), ctx.OutDir, ctx.MainDir, ctx.SecDir,
                new[] { -colBoltY, colBoltY }, ys, ctx.BoltDia, angT + ctx.MainTf + ctx.BoltDia * 2.2, angT + ctx.MainTf);
        }

        #endregion

        #region 二、柱脚与预埋锚固节点（7 类）

        private static void BuildColumnBaseRigidExposed(AssemblyContext ctx, bool withShearKey)
        {
            double bpT = Math.Max(24.0, ctx.PlateT);
            double bpW = Math.Max(ctx.MainH + 220.0, 520.0);
            double bpL = Math.Max(ctx.MainB + 220.0, 520.0);
            double colLen = Math.Max(700.0, ctx.MainH * 2.2);

            // 1. 柱脚底板
            AddBox(ctx, ctx.Origin + ctx.MainDir * (bpT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, bpW, bpL, bpT);

            // 2. H 型钢柱脚短段（从底板顶面向上延伸）
            Point3d colBase = ctx.Origin + ctx.MainDir * bpT;
            AddHSection(ctx, colBase, colBase + ctx.MainDir * colLen,
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 3. 柱脚靴梁/加劲肋（四周加劲板）
            double ribH = Math.Max(220.0, ctx.MainH * 0.65);
            double ribT = Math.Max(12.0, ctx.MainTw);
            // 翼缘外侧双靴板
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, colBase + ctx.MainDir * (ribH * 0.5) + ctx.OutDir * (ys * (ctx.MainB * 0.5 + ribT * 0.5)),
                    ctx.SecDir, ctx.MainDir, ctx.OutDir, bpW * 0.88, ribH, ribT);
            }
            // 翼缘外侧三角加劲肋
            double triW = (bpW - ctx.MainH) * 0.45;
            foreach (double xs in new[] { -1.0, 1.0 })
            {
                // uAxis 指向外侧 (SecDir * xs)，vAxis 指向 +Z (MainDir)，法向按右手系 u × v = -OutDir * xs
                Vector3d uTri = ctx.SecDir * xs;
                Vector3d nTri = uTri.CrossProduct(ctx.MainDir).GetNormal();
                AddRightTrianglePlate(ctx, colBase + ctx.SecDir * (xs * ctx.MainH * 0.5),
                    uTri, ctx.MainDir, nTri, triW, ribH * 0.85, ribT);
            }

            // 4. 四角 4~8 颗外露锚栓（带螺帽与底板下方锚固杆）
            double ax = bpW * 0.38;
            double ay = bpL * 0.36;
            double anchorDia = Math.Max(24.0, ctx.BoltDia);
            double anchorLen = Math.Max(340.0, anchorDia * 13.0);
            AddBoltGrid(ctx, ctx.Origin - ctx.MainDir * (anchorLen * 0.32), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { -ax, ax }, new[] { -ay, ay }, anchorDia, anchorLen, bpT + 40.0);

            // 5. 柱脚围焊焊缝
            AddWeldBead(ctx, colBase + ctx.SecDir * (ctx.MainH * 0.5 + 3.0) - ctx.OutDir * (ctx.MainB * 0.5),
                colBase + ctx.SecDir * (ctx.MainH * 0.5 + 3.0) + ctx.OutDir * (ctx.MainB * 0.5), 12.0);
            AddWeldBead(ctx, colBase - ctx.SecDir * (ctx.MainH * 0.5 + 3.0) - ctx.OutDir * (ctx.MainB * 0.5),
                colBase - ctx.SecDir * (ctx.MainH * 0.5 + 3.0) + ctx.OutDir * (ctx.MainB * 0.5), 12.0);

            // 6. 抗剪键柱脚专属：底板下方突出十字型钢抗剪键
            if (withShearKey)
            {
                double skDepth = Math.Max(220.0, ctx.MainH * 0.68);
                double skW = Math.Max(180.0, ctx.MainH * 0.55);
                double skT = Math.Max(18.0, bpT * 0.75);
                Point3d skCenter = ctx.Origin - ctx.MainDir * (skDepth * 0.5);
                AddBox(ctx, skCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, skW, skDepth, skT);
                AddBox(ctx, skCenter, ctx.OutDir, ctx.MainDir, ctx.SecDir, skW, skDepth, skT);
            }
        }

        private static void BuildColumnBasePinned(AssemblyContext ctx)
        {
            double bpT = Math.Max(20.0, ctx.PlateT);
            double bpW = Math.Max(ctx.MainH + 100.0, 380.0);
            double bpL = Math.Max(ctx.MainB + 120.0, 400.0);
            double colLen = Math.Max(680.0, ctx.MainH * 2.1);

            // 1. 紧凑型铰接平板底板（无高大靴梁加劲肋）
            AddBox(ctx, ctx.Origin + ctx.MainDir * (bpT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, bpW, bpL, bpT);

            // 2. H 型钢柱脚短段
            Point3d colBase = ctx.Origin + ctx.MainDir * bpT;
            AddHSection(ctx, colBase, colBase + ctx.MainDir * colLen,
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 3. 靠近柱腹板中心区的 4 颗铰接锚栓（布置在翼缘内侧，明显区别于外露刚接柱脚）
            double ax = Math.Max(55.0, ctx.MainH * 0.22);
            double ay = Math.Max(75.0, ctx.MainB * 0.30);
            double anchorDia = Math.Max(20.0, ctx.BoltDia);
            double anchorLen = Math.Max(300.0, anchorDia * 12.0);
            AddBoltGrid(ctx, ctx.Origin - ctx.MainDir * (anchorLen * 0.30), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { -ax, ax }, new[] { -ay, ay }, anchorDia, anchorLen, bpT + 30.0);

            // 4. 柱底连续角焊缝
            AddWeldBead(ctx, colBase + ctx.SecDir * (ctx.MainH * 0.5 + 3.0) - ctx.OutDir * (ctx.MainB * 0.5),
                colBase + ctx.SecDir * (ctx.MainH * 0.5 + 3.0) + ctx.OutDir * (ctx.MainB * 0.5), 10.0);
            AddWeldBead(ctx, colBase - ctx.SecDir * (ctx.MainH * 0.5 + 3.0) - ctx.OutDir * (ctx.MainB * 0.5),
                colBase - ctx.SecDir * (ctx.MainH * 0.5 + 3.0) + ctx.OutDir * (ctx.MainB * 0.5), 10.0);
        }

        private static void BuildColumnBaseEmbedded(AssemblyContext ctx)
        {
            // 统一基准：Origin 为基础顶面/柱底工作点 (Z=0)，+Z 向上为地上柱段，-Z 向下为混凝土埋入段
            double embedD = Clamp(ctx.Input.EmbeddedDepthMm > 0 ? ctx.Input.EmbeddedDepthMm : ctx.MainH * 2.2, 480.0, 1200.0);
            double aboveH = Math.Max(480.0, ctx.MainH * 1.4);
            double bpT = Math.Max(20.0, ctx.PlateT);
            double bpW = ctx.MainH + 160.0;
            double bpL = ctx.MainB + 160.0;
            Point3d embedBottom = ctx.Origin - ctx.MainDir * embedD;

            // 1. 贯穿埋入段（-embedD+bpT ~ 0）与地上段（0 ~ +aboveH）的 H 型钢柱
            AddHSection(ctx, embedBottom + ctx.MainDir * bpT, ctx.Origin + ctx.MainDir * aboveH,
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 2. 埋入底部定位底板 + 4 颗定位锚栓（位于基础埋深底部）
            AddBox(ctx, embedBottom + ctx.MainDir * (bpT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, bpW, bpL, bpT);
            AddBoltGrid(ctx, embedBottom - ctx.MainDir * 60.0, ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { -bpW * 0.36, bpW * 0.36 }, new[] { -bpL * 0.36, bpL * 0.36 },
                Math.Max(20.0, ctx.BoltDia), 220.0, bpT + 25.0);

            // 3. 混凝土顶面工作点标高（Z=0）处的水平防裂加劲环板（双侧水平加劲肋）
            AddBox(ctx, ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5 + 35.0),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, 70.0, ctx.MainB + 80.0, 14.0);
            AddBox(ctx, ctx.Origin - ctx.SecDir * (ctx.MainH * 0.5 + 35.0),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, 70.0, ctx.MainB + 80.0, 14.0);

            // 4. 埋入段（-embedD ~ 0）两侧翼缘抗剪栓钉（3 层 × 2 列）
            for (int r = 1; r <= 3; r++)
            {
                double z = -embedD * (1.0 - r / 4.0);
                foreach (double xs in new[] { -1.0, 1.0 })
                {
                    foreach (double ys in new[] { -ctx.MainB * 0.25, ctx.MainB * 0.25 })
                    {
                        Point3d studBase = ctx.Origin + ctx.MainDir * z
                            + ctx.SecDir * (xs * ctx.MainH * 0.5)
                            + ctx.OutDir * ys;
                        AddCylinder(ctx, studBase, studBase + ctx.SecDir * (xs * 90.0), 10.0, BoltLayerName);
                        AddCylinder(ctx, studBase + ctx.SecDir * (xs * 80.0), studBase + ctx.SecDir * (xs * 96.0), 16.0, BoltLayerName);
                    }
                }
            }
        }

        private static void BuildColumnBaseEncased(AssemblyContext ctx)
        {
            double bpT = Math.Max(22.0, ctx.PlateT);
            double bpW = ctx.MainH + 180.0;
            double bpL = ctx.MainB + 180.0;
            double encaseH = Math.Max(460.0, ctx.MainH * 1.5);
            double colLen = encaseH + Math.Max(460.0, ctx.MainH * 1.3);
            double cuffOutW = ctx.MainH + 280.0;
            double cuffOutL = ctx.MainB + 280.0;
            double wallT = 65.0;

            // 1. 底板 + 锚栓 + H 型钢柱
            AddBox(ctx, ctx.Origin + ctx.MainDir * (bpT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, bpW, bpL, bpT);
            AddHSection(ctx, ctx.Origin + ctx.MainDir * bpT, ctx.Origin + ctx.MainDir * (bpT + colLen),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            AddBoltGrid(ctx, ctx.Origin - ctx.MainDir * 85.0, ctx.SecDir, ctx.OutDir, ctx.MainDir,
                new[] { -bpW * 0.36, bpW * 0.36 }, new[] { -bpL * 0.36, bpL * 0.36 },
                Math.Max(22.0, ctx.BoltDia), 260.0, bpT + 30.0);

            // 2. 外包式钢筋混凝土外包箍笼（四面阶梯围框 + 竖向纵筋 + 水平箍筋环，清晰呈现外包式特征）
            Point3d cuffMid = ctx.Origin + ctx.MainDir * (bpT + encaseH * 0.5);
            AddBox(ctx, cuffMid + ctx.SecDir * ((cuffOutW - wallT) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, wallT, cuffOutL, encaseH);
            AddBox(ctx, cuffMid - ctx.SecDir * ((cuffOutW - wallT) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, wallT, cuffOutL, encaseH);
            AddBox(ctx, cuffMid + ctx.OutDir * ((cuffOutL - wallT) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, cuffOutW - 2.0 * wallT, wallT, encaseH);
            AddBox(ctx, cuffMid - ctx.OutDir * ((cuffOutL - wallT) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, cuffOutW - 2.0 * wallT, wallT, encaseH);

            // 外包顶面抗剪栓钉/纵筋出头
            foreach (double xs in new[] { -1.0, 1.0 })
            {
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    Point3d barBot = ctx.Origin + ctx.MainDir * bpT
                        + ctx.SecDir * (xs * (cuffOutW * 0.5 - 24.0))
                        + ctx.OutDir * (ys * (cuffOutL * 0.5 - 24.0));
                    AddCylinder(ctx, barBot, barBot + ctx.MainDir * (encaseH + 60.0), 11.0, BoltLayerName);
                }
            }
        }

        private static void BuildColumnBaseSocket(AssemblyContext ctx)
        {
            // 统一基准：Origin 为杯口基础顶面/柱底工作点 (Z=0)，杯口深槽向下 (-Z)，地上柱段向上 (+Z)
            double cupDepth = Math.Max(460.0, ctx.MainH * 1.45);
            double aboveH = Math.Max(480.0, ctx.MainH * 1.4);
            double cupWall = 95.0;
            double gap = 45.0;
            double innerW = ctx.MainH + 2.0 * gap;
            double innerL = ctx.MainB + 2.0 * gap;
            double outerW = innerW + 2.0 * cupWall;
            double outerL = innerL + 2.0 * cupWall;
            double baseSlabT = 90.0;
            Point3d cupBottom = ctx.Origin - ctx.MainDir * cupDepth;

            // 1. 杯口基础底板 + 扩大底座（位于杯口底面之下 -cupDepth - baseSlabT ~ -cupDepth）
            AddBox(ctx, cupBottom - ctx.MainDir * (baseSlabT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir,
                outerW + 120.0, outerL + 120.0, baseSlabT);

            // 2. 四壁杯口（中空杯槽，位于 -cupDepth ~ 0，顶沿平齐工作点 Z=0）
            Point3d wallMid = ctx.Origin - ctx.MainDir * (cupDepth * 0.5);
            AddBox(ctx, wallMid + ctx.SecDir * ((outerW - cupWall) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, cupWall, outerL, cupDepth);
            AddBox(ctx, wallMid - ctx.SecDir * ((outerW - cupWall) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, cupWall, outerL, cupDepth);
            AddBox(ctx, wallMid + ctx.OutDir * ((outerL - cupWall) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, innerW, cupWall, cupDepth);
            AddBox(ctx, wallMid - ctx.OutDir * ((outerL - cupWall) * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, innerW, cupWall, cupDepth);

            // 3. 插入杯口内的柱底定位垫板 + 向上伸出的 H 型钢柱
            AddBox(ctx, cupBottom + ctx.MainDir * 12.0, ctx.SecDir, ctx.OutDir, ctx.MainDir,
                ctx.MainH + 50.0, ctx.MainB + 50.0, 24.0);
            AddHSection(ctx, cupBottom + ctx.MainDir * 24.0, ctx.Origin + ctx.MainDir * aboveH,
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
        }

        private static void BuildEmbeddedAnchorPlate(AssemblyContext ctx)
        {
            double epT = Math.Max(18.0, ctx.PlateT);
            double epW = Math.Max(360.0, ctx.MainH + 140.0);
            double epL = Math.Max(360.0, ctx.MainB + 140.0);
            double stubLen = Math.Max(360.0, ctx.MainH * 1.15);
            double anchorLen = Math.Max(260.0, ctx.BoltDia * 11.0);

            // 1. 水平预埋钢板（PlateNormal = +Z，底面位于 Origin，厚度沿 +MainDir）
            AddBox(ctx, ctx.Origin + ctx.MainDir * (epT * 0.5), ctx.SecDir, ctx.OutDir, ctx.MainDir, epW, epL, epT);

            // 2. 顶面焊出的竖向 H 型钢短柱段（沿 +MainDir = +Z）+ 围焊焊缝
            Point3d topFace = ctx.Origin + ctx.MainDir * epT;
            double stubH = ctx.MainH * 0.72;
            double stubB = ctx.MainB * 0.72;
            AddHSection(ctx, topFace, topFace + ctx.MainDir * stubLen,
                ctx.SecDir, stubH, stubB, ctx.MainTw, ctx.MainTf);
            AddWeldBead(ctx, topFace + ctx.SecDir * (stubH * 0.5 + 3.0) - ctx.OutDir * (stubB * 0.5),
                topFace + ctx.SecDir * (stubH * 0.5 + 3.0) + ctx.OutDir * (stubB * 0.5), 10.0);
            AddWeldBead(ctx, topFace - ctx.SecDir * (stubH * 0.5 + 3.0) - ctx.OutDir * (stubB * 0.5),
                topFace - ctx.SecDir * (stubH * 0.5 + 3.0) + ctx.OutDir * (stubB * 0.5), 10.0);

            // 3. 底面 4 根竖直向下化学/后扩底锚栓（BoltAxis = -MainDir = -Z，带底部扩底锚头与顶面锁紧螺帽）
            double ax = epW * 0.34;
            double ay = epL * 0.34;
            double r = Math.Max(10.0, ctx.BoltDia * 0.5);
            foreach (double sx in new[] { -ax, ax })
            {
                foreach (double sy in new[] { -ay, ay })
                {
                    Point3d botBase = ctx.Origin + ctx.SecDir * sx + ctx.OutDir * sy;
                    Point3d botTip = botBase - ctx.MainDir * anchorLen;
                    AddCylinder(ctx, botBase, botTip, r, BoltLayerName);
                    // 底部扩底锚盘/锚头
                    AddCylinder(ctx, botTip, botTip + ctx.MainDir * 22.0, r * 1.9, BoltLayerName);
                    // 顶面高强螺帽
                    Point3d nutBase = topFace + ctx.SecDir * sx + ctx.OutDir * sy;
                    AddCylinder(ctx, nutBase, nutBase + ctx.MainDir * 22.0, r * 1.65, BoltLayerName);
                }
            }
        }

        #endregion

        #region 三、梁梁拼接、悬挑与屋脊（6 类）

        private static void BuildBeamToBeamShearPlate(AssemblyContext ctx)
        {
            // 统一局部系：MainDir=主梁水平轴，SecDir=次梁水平轴（指向次梁侧），OutDir=+Z（竖直向上）
            Vector3d mainBeamDir = ctx.MainDir;
            Vector3d secBeamDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double mainLen = Math.Max(900.0, ctx.MainH * 2.4);
            double secLen = Math.Max(680.0, ctx.SecH * 1.7);
            double tabT = Math.Max(10.0, ctx.PlateT);
            double tabW = Math.Max(120.0, ctx.BoltDia * 5.2);
            double tabH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 40.0);

            // 1. 水平主梁（沿 MainDir 延伸，腹板竖直沿 OutDir=+Z）
            double mainHUsed = Math.Max(ctx.MainH, ctx.SecH + 60.0);
            AddHSection(ctx, ctx.Origin - mainBeamDir * (mainLen * 0.5), ctx.Origin + mainBeamDir * (mainLen * 0.5),
                upDir, mainHUsed, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 2. 正交次梁（沿 SecDir 伸出，顶面平齐主梁且上翼缘主梁侧切角）
            double topShift = (mainHUsed - ctx.SecH) * 0.5;
            Point3d secStart = ctx.Origin + secBeamDir * (ctx.MainTw * 0.5 + 15.0) + upDir * topShift;
            double copeLen = ctx.MainB * 0.5 + 10.0;
            // 次梁腹板 + 下翼缘全长，上翼缘从主梁翼缘外侧起
            AddBox(ctx, secStart + secBeamDir * (secLen * 0.5), secBeamDir, upDir, mainBeamDir, secLen, ctx.SecH - 2.0 * ctx.SecTf, ctx.SecTw);
            AddBox(ctx, secStart + secBeamDir * (secLen * 0.5) - upDir * (ctx.SecH * 0.5 - ctx.SecTf * 0.5),
                secBeamDir, mainBeamDir, upDir, secLen, ctx.SecB, ctx.SecTf);
            double topFlgLen = Math.Max(120.0, secLen - copeLen);
            AddBox(ctx, secStart + secBeamDir * (copeLen + topFlgLen * 0.5) + upDir * (ctx.SecH * 0.5 - ctx.SecTf * 0.5),
                secBeamDir, mainBeamDir, upDir, topFlgLen, ctx.SecB, ctx.SecTf);

            // 3. 单侧竖向剪力板（PlateNormal = MainDir）+ 竖向角焊缝 + 水平高强螺栓（BoltAxis = MainDir）
            Point3d tabCenter = ctx.Origin + secBeamDir * (ctx.MainTw * 0.5 + tabW * 0.5)
                + mainBeamDir * (ctx.SecTw * 0.5 + tabT * 0.5) + upDir * topShift;
            AddBox(ctx, tabCenter, secBeamDir, upDir, mainBeamDir, tabW, tabH, tabT);
            AddWeldBead(ctx, ctx.Origin + secBeamDir * (ctx.MainTw * 0.5 + 3.0) + mainBeamDir * (ctx.SecTw * 0.5 + tabT + 2.0) + upDir * (topShift - tabH * 0.48),
                ctx.Origin + secBeamDir * (ctx.MainTw * 0.5 + 3.0) + mainBeamDir * (ctx.SecTw * 0.5 + tabT + 2.0) + upDir * (topShift + tabH * 0.48), 9.0);

            AddBoltGrid(ctx, ctx.Origin + secBeamDir * (ctx.MainTw * 0.5 + tabW * 0.65) + mainBeamDir * (tabT * 0.5) + upDir * topShift,
                secBeamDir, upDir, mainBeamDir, new[] { 0.0 }, new[] { -tabH * 0.30, 0.0, tabH * 0.30 },
                ctx.BoltDia, tabT + ctx.SecTw + ctx.BoltDia * 2.0, tabT + ctx.SecTw);
        }

        private static void BuildBeamSpliceBolted(AssemblyContext ctx)
        {
            // 统一局部系：beamDir=MainDir（梁轴水平），latDir=SecDir（水平侧向），upDir=OutDir（+Z 竖直向上）
            Vector3d beamDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double halfLen = Math.Max(480.0, ctx.SecH * 1.25);
            double gap = 10.0;
            double fpT = Math.Max(14.0, ctx.SecTf);
            double fpLen = Math.Max(420.0, ctx.BoltDia * 18.0);
            double wpT = Math.Max(10.0, ctx.SecTw);
            double wpLen = Math.Max(280.0, ctx.BoltDia * 12.0);
            double wpH = Math.Max(160.0, ctx.SecH - 2.0 * ctx.SecTf - 50.0);

            // 1. 左右两段对接 H 型钢梁（沿 beamDir 水平对接，腹板竖直沿 upDir）
            AddHSection(ctx, ctx.Origin - beamDir * halfLen, ctx.Origin - beamDir * (gap * 0.5),
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            AddHSection(ctx, ctx.Origin + beamDir * (gap * 0.5), ctx.Origin + beamDir * halfLen,
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 上下翼缘水平拼接板（法向 +Z）+ 双侧竖向腹板拼接板（法向 latDir）
            foreach (double zs in new[] { -1.0, 1.0 })
            {
                Point3d fpCenter = ctx.Origin + upDir * (zs * (ctx.SecH * 0.5 + fpT * 0.5));
                AddBox(ctx, fpCenter, beamDir, latDir, upDir, fpLen, ctx.SecB * 0.96, fpT);
                AddBoltGrid(ctx, fpCenter - upDir * (zs * ctx.SecTf * 0.5), beamDir, latDir, upDir,
                    new[] { -fpLen * 0.35, -fpLen * 0.14, fpLen * 0.14, fpLen * 0.35 },
                    new[] { -ctx.SecB * 0.28, ctx.SecB * 0.28 },
                    ctx.BoltDia, fpT + ctx.SecTf + ctx.BoltDia * 2.2, fpT + ctx.SecTf);
            }

            foreach (double ys in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, ctx.Origin + latDir * (ys * (ctx.SecTw * 0.5 + wpT * 0.5)),
                    beamDir, upDir, latDir, wpLen, wpH, wpT);
            }
            AddBoltGrid(ctx, ctx.Origin, beamDir, upDir, latDir,
                new[] { -wpLen * 0.32, -wpLen * 0.12, wpLen * 0.12, wpLen * 0.32 },
                new[] { -wpH * 0.28, 0.0, wpH * 0.28 },
                ctx.BoltDia, ctx.SecTw + 2.0 * wpT + ctx.BoltDia * 2.2, ctx.SecTw + 2.0 * wpT);
        }

        private static void BuildBeamSpliceEndPlate(AssemblyContext ctx)
        {
            Vector3d beamDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double halfLen = Math.Max(460.0, ctx.SecH * 1.2);
            double epT = Math.Max(18.0, ctx.PlateT);
            double epExt = Math.Max(80.0, ctx.BoltDia * 3.8);
            double epH = ctx.SecH + 2.0 * epExt;
            double epW = ctx.SecB + 30.0;

            // 1. 两片竖向贴合外伸端板（法向沿 beamDir = MainDir）
            AddBox(ctx, ctx.Origin - beamDir * (epT * 0.5 + 1.0), latDir, upDir, beamDir, epW, epH, epT);
            AddBox(ctx, ctx.Origin + beamDir * (epT * 0.5 + 1.0), latDir, upDir, beamDir, epW, epH, epT);

            // 2. 左右两段 H 型钢梁（沿 beamDir）
            AddHSection(ctx, ctx.Origin - beamDir * halfLen, ctx.Origin - beamDir * (epT + 1.0),
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            AddHSection(ctx, ctx.Origin + beamDir * (epT + 1.0), ctx.Origin + beamDir * halfLen,
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 3. 两侧外伸端板三角加劲肋
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                Point3d basePt = ctx.Origin + beamDir * (sx * (epT + 1.0));
                AddRightTrianglePlate(ctx, basePt + upDir * (ctx.SecH * 0.5), beamDir * sx, upDir, latDir * sx, epExt, epExt * 0.85, ctx.SecTw);
                AddRightTrianglePlate(ctx, basePt - upDir * (ctx.SecH * 0.5), beamDir * sx, -upDir, -latDir * sx, epExt, epExt * 0.85, ctx.SecTw);
            }

            // 4. 水平对拉高强螺栓群（沿 beamDir 贯穿两片端板）
            double gage = ctx.SecB * 0.56;
            double[] ys = { ctx.SecH * 0.5 + epExt * 0.5, ctx.SecH * 0.5 - ctx.SecTf - 50.0, -(ctx.SecH * 0.5 - ctx.SecTf - 50.0), -(ctx.SecH * 0.5 + epExt * 0.5) };
            AddBoltGrid(ctx, ctx.Origin, latDir, upDir, beamDir,
                new[] { -gage * 0.5, gage * 0.5 }, ys, ctx.BoltDia, 2.0 * epT + ctx.BoltDia * 2.4, 2.0 * epT);
        }

        private static void BuildBeamCantileverSplice(AssemblyContext ctx)
        {
            Vector3d beamDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double colLen = Math.Max(900.0, ctx.SecH * 2.2);
            double mainSpanLen = Math.Max(520.0, ctx.SecH * 1.3);
            double cantLen = Math.Max(560.0, ctx.SecH * 1.4);
            double fpT = Math.Max(18.0, ctx.SecTf + 4.0);
            double topPlateLen = ctx.MainH + 380.0;

            // 1. 竖向支座柱段（沿 upDir=+Z）+ 左侧主梁 + 右侧悬挑梁（沿 beamDir）
            AddHSection(ctx, ctx.Origin - upDir * (colLen * 0.5), ctx.Origin + upDir * (colLen * 0.5),
                beamDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            AddHSection(ctx, ctx.Origin - beamDir * (ctx.MainH * 0.5 + mainSpanLen), ctx.Origin - beamDir * (ctx.MainH * 0.5 + 8.0),
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            AddHSection(ctx, ctx.Origin + beamDir * (ctx.MainH * 0.5 + 8.0), ctx.Origin + beamDir * (ctx.MainH * 0.5 + cantLen),
                upDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 贯通柱顶的连续受拉水平上翼缘盖板（法向 +Z）+ 竖直螺栓
            Point3d topPlate = ctx.Origin + upDir * (ctx.SecH * 0.5 + fpT * 0.5);
            AddBox(ctx, topPlate, beamDir, latDir, upDir, topPlateLen, ctx.SecB + 20.0, fpT);
            double bx1 = ctx.MainH * 0.5 + 70.0;
            double bx2 = ctx.MainH * 0.5 + 145.0;
            AddBoltGrid(ctx, topPlate - upDir * (ctx.SecTf * 0.5), beamDir, latDir, upDir,
                new[] { -bx2, -bx1, bx1, bx2 }, new[] { -ctx.SecB * 0.28, ctx.SecB * 0.28 },
                ctx.BoltDia, fpT + ctx.SecTf + ctx.BoltDia * 2.2, fpT + ctx.SecTf);

            // 3. 下翼缘传压盖板 + 双侧竖向腹板拼接剪力板 + 柱腹板横向加劲肋
            AddBox(ctx, ctx.Origin - upDir * (ctx.SecH * 0.5 + fpT * 0.5), beamDir, latDir, upDir, topPlateLen * 0.85, ctx.SecB + 10.0, fpT);
            AddColumnWebContinuityStiffeners(ctx, upDir, beamDir, latDir, ctx.SecH, ctx.SecTf, fpT);
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                Point3d tab = ctx.Origin + beamDir * (sx * (ctx.MainH * 0.5 + 65.0)) + latDir * (ctx.SecTw * 0.5 + 6.0);
                double tabH = ctx.SecH - 2.0 * ctx.SecTf - 50.0;
                AddBox(ctx, tab, beamDir, upDir, latDir, 120.0, tabH, 12.0);
                AddBoltGrid(ctx, tab - latDir * 6.0, beamDir, upDir, latDir,
                    new[] { 0.0 }, new[] { -tabH * 0.28, 0.0, tabH * 0.28 }, ctx.BoltDia, ctx.SecTw + 12.0 + ctx.BoltDia * 2.0, ctx.SecTw + 12.0);
            }
        }

        private static void BuildColumnSpliceBolted(AssemblyContext ctx)
        {
            double halfLen = Math.Max(480.0, ctx.MainH * 1.45);
            double gap = 10.0;
            double upperH = Math.Max(140.0, ctx.MainH - 24.0);
            double fillT = (ctx.MainH - upperH) * 0.5;
            double fpT = Math.Max(14.0, ctx.MainTf);
            double fpLen = Math.Max(420.0, ctx.BoltDia * 18.0);
            double wpT = Math.Max(10.0, ctx.MainTw);
            double wpLen = Math.Max(300.0, ctx.BoltDia * 13.0);
            double wpW = Math.Max(140.0, upperH - 2.0 * ctx.MainTf - 50.0);

            // 1. 下段重柱 + 上段略窄柱（体现变截面柱拼接特征）
            AddHSection(ctx, ctx.Origin - ctx.MainDir * halfLen, ctx.Origin - ctx.MainDir * (gap * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            AddHSection(ctx, ctx.Origin + ctx.MainDir * (gap * 0.5), ctx.Origin + ctx.MainDir * halfLen,
                ctx.SecDir, upperH, ctx.MainB, ctx.MainTw, ctx.MainTf);

            // 2. 上柱填板 + 双侧翼缘外拼接板 + 螺栓
            foreach (double xs in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, ctx.Origin + ctx.MainDir * (fpLen * 0.25) + ctx.SecDir * (xs * (upperH * 0.5 + fillT * 0.5)),
                    ctx.OutDir, ctx.MainDir, ctx.SecDir, ctx.MainB * 0.92, fpLen * 0.48, fillT);

                Point3d fpCenter = ctx.Origin + ctx.SecDir * (xs * (ctx.MainH * 0.5 + fpT * 0.5));
                AddBox(ctx, fpCenter, ctx.OutDir, ctx.MainDir, ctx.SecDir, ctx.MainB * 0.96, fpLen, fpT);
                AddBoltGrid(ctx, fpCenter - ctx.SecDir * (xs * ctx.MainTf * 0.5), ctx.OutDir, ctx.MainDir, ctx.SecDir,
                    new[] { -ctx.MainB * 0.28, ctx.MainB * 0.28 },
                    new[] { -fpLen * 0.35, -fpLen * 0.14, fpLen * 0.14, fpLen * 0.35 },
                    ctx.BoltDia, fpT + fillT + ctx.MainTf + ctx.BoltDia * 2.2, fpT + ctx.MainTf);
            }

            // 3. 腹板双侧拼接板 + 螺栓
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, ctx.Origin + ctx.OutDir * (ys * (ctx.MainTw * 0.5 + wpT * 0.5)),
                    ctx.SecDir, ctx.MainDir, ctx.OutDir, wpW, wpLen, wpT);
            }
            AddBoltGrid(ctx, ctx.Origin, ctx.SecDir, ctx.MainDir, ctx.OutDir,
                new[] { -wpW * 0.24, wpW * 0.24 },
                new[] { -wpLen * 0.30, -wpLen * 0.10, wpLen * 0.10, wpLen * 0.30 },
                ctx.BoltDia, ctx.MainTw + 2.0 * wpT + ctx.BoltDia * 2.2, ctx.MainTw + 2.0 * wpT);
        }

        private static void BuildPortalFrameRidgeEndPlate(AssemblyContext ctx)
        {
            Vector3d spanDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double slope = Math.Max(0.14, Math.Abs(ctx.Input.RoofSlopeRatio) > 0.05 ? Math.Abs(ctx.Input.RoofSlopeRatio) : 0.16);
            double rafterLen = Math.Max(600.0, ctx.SecH * 1.55);
            double epT = Math.Max(18.0, ctx.PlateT);
            double epExt = Math.Max(90.0, ctx.BoltDia * 4.0);
            double epH = ctx.SecH + 2.0 * epExt;
            double epW = ctx.SecB + 30.0;

            // 1. 屋脊处两片竖向贴合外伸端板（法向沿 spanDir = MainDir）
            AddBox(ctx, ctx.Origin - spanDir * (epT * 0.5 + 1.0), latDir, upDir, spanDir, epW, epH, epT);
            AddBox(ctx, ctx.Origin + spanDir * (epT * 0.5 + 1.0), latDir, upDir, spanDir, epW, epH, epT);

            // 2. 左右双坡斜梁（向下倾斜形成人字屋脊）
            Vector3d leftAxis = (-spanDir - upDir * slope).GetNormal();
            Vector3d rightAxis = (spanDir - upDir * slope).GetNormal();
            Vector3d leftWebDir = leftAxis.CrossProduct(latDir).GetNormal();
            Vector3d rightWebDir = latDir.CrossProduct(rightAxis).GetNormal();

            Point3d leftStart = ctx.Origin - spanDir * (epT + 1.0);
            Point3d rightStart = ctx.Origin + spanDir * (epT + 1.0);
            AddHSection(ctx, leftStart, leftStart + leftAxis * rafterLen, leftWebDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);
            AddHSection(ctx, rightStart, rightStart + rightAxis * rafterLen, rightWebDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 3. 屋脊下部加劲肋 + 水平对拉高强螺栓
            AddRightTrianglePlate(ctx, rightStart - upDir * (ctx.SecH * 0.5), spanDir, -upDir, -latDir, epExt, epExt * 0.9, ctx.SecTw);
            AddRightTrianglePlate(ctx, leftStart - upDir * (ctx.SecH * 0.5), -spanDir, -upDir, latDir, epExt, epExt * 0.9, ctx.SecTw);

            double gage = ctx.SecB * 0.56;
            double[] ys = { ctx.SecH * 0.5 + epExt * 0.45, ctx.SecH * 0.22, -ctx.SecH * 0.22, -(ctx.SecH * 0.5 + epExt * 0.45) };
            AddBoltGrid(ctx, ctx.Origin, latDir, upDir, spanDir,
                new[] { -gage * 0.5, gage * 0.5 }, ys, ctx.BoltDia, 2.0 * epT + ctx.BoltDia * 2.4, 2.0 * epT);
        }

        #endregion

        #region 四、牛腿、支撑与加劲肋（5 类）

        private static void BuildCantileverCorbelBracket(AssemblyContext ctx)
        {
            double colLen = Math.Max(950.0, ctx.MainH * 2.8);
            double cLen = Clamp(ctx.Input.CorbelCantileverLengthMm > 0 ? ctx.Input.CorbelCantileverLengthMm : 550.0, 320.0, 900.0);
            double rootH = Clamp(ctx.Input.CorbelRootDepthMm > 0 ? ctx.Input.CorbelRootDepthMm : 480.0, 260.0, 800.0);
            double tipH = Clamp(ctx.Input.CorbelTipDepthMm > 0 ? ctx.Input.CorbelTipDepthMm : rootH * 0.52, 140.0, rootH * 0.8);
            double flgT = Math.Max(16.0, ctx.PlateT);
            double webT = Math.Max(12.0, ctx.MainTw);
            double flgW = Math.Max(ctx.MainB * 0.92, 220.0);

            // 1. 竖向 H 型钢柱段 + 柱腹板加劲肋
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.5), ctx.Origin + ctx.MainDir * (colLen * 0.5),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            AddColumnWebContinuityStiffeners(ctx, rootH, flgT, flgT);

            // 2. 悬臂变截面牛腿（梯形腹板 + 水平上翼缘 + 斜下翼缘 + 端部承压加劲肋）
            Point3d face = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            double topZ = rootH * 0.5;
            AddTrapezoidPlate(ctx, face, ctx.SecDir, ctx.MainDir, ctx.OutDir,
                new[] { new Point2d(0, -rootH * 0.5), new Point2d(cLen, topZ - tipH), new Point2d(cLen, topZ), new Point2d(0, topZ) }, webT);
            // 水平上翼缘
            AddBox(ctx, face + ctx.SecDir * (cLen * 0.5) + ctx.MainDir * (topZ + flgT * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, cLen, flgW, flgT);
            // 倾斜下翼缘
            Point3d botStart = face - ctx.MainDir * (rootH * 0.5);
            Point3d botEnd = face + ctx.SecDir * cLen + ctx.MainDir * (topZ - tipH);
            Vector3d slopeDir = (botEnd - botStart).GetNormal();
            Vector3d slopeNorm = ctx.OutDir.CrossProduct(slopeDir).GetNormal();
            double slopeLen = botStart.DistanceTo(botEnd);
            AddBox(ctx, botStart + slopeDir * (slopeLen * 0.5) - slopeNorm * (flgT * 0.5),
                slopeDir, ctx.OutDir, slopeNorm, slopeLen, flgW, flgT);
            // 端部双侧竖向加劲肋
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, face + ctx.SecDir * (cLen - 25.0) + ctx.MainDir * (topZ - tipH * 0.5) + ctx.OutDir * (ys * (webT * 0.5 + (flgW - webT) * 0.24)),
                    ctx.OutDir, ctx.MainDir, ctx.SecDir, (flgW - webT) * 0.45, tipH, 12.0);
            }
            // 上翼缘支座固定螺栓
            AddBoltGrid(ctx, face + ctx.SecDir * (cLen * 0.65) + ctx.MainDir * (topZ + flgT * 0.5),
                ctx.SecDir, ctx.OutDir, ctx.MainDir, new[] { -45.0, 45.0 }, new[] { -flgW * 0.28, flgW * 0.28 },
                ctx.BoltDia, flgT + ctx.BoltDia * 2.5, flgT);
        }

        private static void BuildBraceGussetPlate(AssemblyContext ctx, bool isBrb)
        {
            double colLen = Math.Max(880.0, ctx.MainH * 2.4);
            double beamLen = Math.Max(780.0, ctx.SecH * 2.0);
            double gpT = Math.Max(16.0, ctx.PlateT);
            double gpW = Math.Max(420.0, ctx.MainH * 1.35);
            double gpH = Math.Max(420.0, ctx.SecH * 1.15);

            // 1. 梁柱角部主构件
            AddHSection(ctx, ctx.Origin - ctx.MainDir * (colLen * 0.4), ctx.Origin + ctx.MainDir * (colLen * 0.6),
                ctx.SecDir, ctx.MainH, ctx.MainB, ctx.MainTw, ctx.MainTf);
            Point3d colFace = ctx.Origin + ctx.SecDir * (ctx.MainH * 0.5);
            AddHSection(ctx, colFace, colFace + ctx.SecDir * beamLen,
                ctx.MainDir, ctx.SecH, ctx.SecB, ctx.SecTw, ctx.SecTf);

            // 2. 切角五边形节点板（紧贴柱翼缘与梁上翼缘）
            Point3d corner = colFace + ctx.MainDir * (ctx.SecH * 0.5);
            AddTrapezoidPlate(ctx, corner, ctx.SecDir, ctx.MainDir, ctx.OutDir,
                new[]
                {
                    new Point2d(0, 0),
                    new Point2d(gpW, 0),
                    new Point2d(gpW, gpH * 0.35),
                    new Point2d(gpW * 0.42, gpH),
                    new Point2d(0, gpH)
                }, gpT);
            // 节点板双边焊缝
            AddWeldBead(ctx, corner + ctx.SecDir * 5.0, corner + ctx.SecDir * (gpW - 5.0), 11.0);
            AddWeldBead(ctx, corner + ctx.MainDir * 5.0, corner + ctx.MainDir * (gpH - 5.0), 11.0);

            Vector3d braceDir = (ctx.SecDir + ctx.MainDir).GetNormal();
            Vector3d bracePerp = ctx.OutDir.CrossProduct(braceDir).GetNormal();
            Point3d braceEntry = corner + braceDir * 170.0;

            if (isBrb)
            {
                // BRB 专属：节点板自由边防屈曲加劲肋 + 矩形套筒耗能段 + 十字双拼接板与高强螺栓群
                Point3d edgeP1 = corner + ctx.SecDir * gpW + ctx.MainDir * (gpH * 0.35);
                Point3d edgeP2 = corner + ctx.SecDir * (gpW * 0.42) + ctx.MainDir * gpH;
                Vector3d edgeDir = (edgeP2 - edgeP1).GetNormal();
                AddBox(ctx, edgeP1 + edgeDir * (edgeP1.DistanceTo(edgeP2) * 0.5),
                    edgeDir, ctx.OutDir, edgeDir.CrossProduct(ctx.OutDir).GetNormal(),
                    edgeP1.DistanceTo(edgeP2), gpT * 4.5, 12.0);

                // BRB 拼接双盖板 + 8 颗高强螺栓
                double spLen = 260.0;
                double spW = 190.0;
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    AddBox(ctx, braceEntry + braceDir * (spLen * 0.45) + ctx.OutDir * (ys * (gpT * 0.5 + 8.0)),
                        braceDir, bracePerp, ctx.OutDir, spLen, spW, 14.0);
                }
                AddBoltGrid(ctx, braceEntry + braceDir * (spLen * 0.45), braceDir, bracePerp, ctx.OutDir,
                    new[] { -80.0, -25.0, 30.0, 85.0 }, new[] { -48.0, 48.0 },
                    ctx.BoltDia, gpT + 28.0 + ctx.BoltDia * 2.2, gpT + 28.0);

                // BRB 外部方形套筒（明显粗于连接板段，一眼识别屈曲约束支撑）
                Point3d casingStart = braceEntry + braceDir * (spLen * 0.95);
                double casingLen = 460.0;
                AddBox(ctx, casingStart + braceDir * (casingLen * 0.5), braceDir, bracePerp, ctx.OutDir,
                    casingLen, 210.0, 210.0);
                // 套筒端部封板
                AddBox(ctx, casingStart, bracePerp, ctx.OutDir, braceDir, 230.0, 230.0, 16.0);
            }
            else
            {
                // 常规支撑：斜向 H 型钢支撑杆 + 双侧螺栓连接
                double braceLen = 620.0;
                AddHSection(ctx, braceEntry, braceEntry + braceDir * braceLen,
                    bracePerp, 180.0, 150.0, 8.0, 12.0);
                AddBoltGrid(ctx, braceEntry + braceDir * 110.0, braceDir, bracePerp, ctx.OutDir,
                    new[] { -60.0, 0.0, 60.0 }, new[] { -38.0, 38.0 },
                    ctx.BoltDia, gpT + 24.0 + ctx.BoltDia * 2.2, gpT + 24.0);
            }
        }

        private static void BuildBracePinConnection(AssemblyContext ctx)
        {
            double beamLen = Math.Max(680.0, ctx.SecH * 1.7);
            double earT = Math.Max(22.0, ctx.PlateT);
            double earW = 210.0;
            double earH = 230.0;
            double pinR = Math.Max(34.0, ctx.BoltDia * 1.5);
            double tongueT = Math.Max(28.0, earT * 1.25);

            // 1. 底部水平承力梁段
            AddHSection(ctx, ctx.Origin - ctx.SecDir * (beamLen * 0.5), ctx.Origin + ctx.SecDir * (beamLen * 0.5),
                ctx.MainDir, ctx.SecH * 0.75, ctx.SecB, ctx.SecTw, ctx.SecTf);

            Point3d topFace = ctx.Origin + ctx.MainDir * (ctx.SecH * 0.375);
            Vector3d braceDir = (ctx.SecDir * 0.707 + ctx.MainDir * 0.707).GetNormal();
            Vector3d bracePerp = ctx.OutDir.CrossProduct(braceDir).GetNormal();
            Point3d pinCenter = topFace + ctx.MainDir * (earH * 0.62);

            // 2. 双叉耳板（带顶部圆弧轮廓）
            double earGap = tongueT * 0.5 + earT * 0.5 + 4.0;
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                Point3d earCenter = topFace + ctx.MainDir * (earH * 0.35) + ctx.OutDir * (ys * earGap);
                AddBox(ctx, earCenter, ctx.SecDir, ctx.MainDir, ctx.OutDir, earW, earH * 0.7, earT);
                AddCylinder(ctx, pinCenter + ctx.OutDir * (ys * (earGap - earT * 0.5)),
                    pinCenter + ctx.OutDir * (ys * (earGap + earT * 0.5)), earW * 0.46, PlateLayerName);
            }

            // 3. 中央斜撑舌板（插在双耳板之间）+ 45° 圆管拉杆
            Point3d tongueCenter = pinCenter + braceDir * 110.0;
            AddBox(ctx, tongueCenter, braceDir, bracePerp, ctx.OutDir, 220.0, earW * 0.75, tongueT);
            AddCylinder(ctx, pinCenter - ctx.OutDir * (tongueT * 0.5), pinCenter + ctx.OutDir * (tongueT * 0.5),
                earW * 0.38, PlateLayerName);
            Point3d tubeStart = pinCenter + braceDir * 210.0;
            AddHollowTube(ctx, tubeStart, tubeStart + braceDir * 440.0, 72.0, 60.0);

            // 4. 贯通销轴 + 两侧限位端盖螺母
            double pinHalf = earGap + earT * 0.5 + 36.0;
            AddCylinder(ctx, pinCenter - ctx.OutDir * pinHalf, pinCenter + ctx.OutDir * pinHalf, pinR, BoltLayerName);
            AddCylinder(ctx, pinCenter - ctx.OutDir * (pinHalf + 18.0), pinCenter - ctx.OutDir * (pinHalf - 4.0), pinR * 1.38, BoltLayerName);
            AddCylinder(ctx, pinCenter + ctx.OutDir * (pinHalf - 4.0), pinCenter + ctx.OutDir * (pinHalf + 18.0), pinR * 1.38, BoltLayerName);
        }

        private static void BuildWebStiffenerRibDetail(AssemblyContext ctx)
        {
            Vector3d beamDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double segLen = Math.Max(840.0, ctx.MainH * 2.1);
            double H = Math.Max(ctx.MainH, 420.0);
            double B = Math.Max(ctx.MainB, 240.0);
            double Tw = Math.Max(ctx.MainTw, 10.0);
            double Tf = Math.Max(ctx.MainTf, 16.0);
            double ribT = Math.Max(14.0, ctx.PlateT);
            double ribW = (B - Tw) * 0.46;
            double ribH = H - 2.0 * Tf - 4.0;

            // 1. 水平 H 型钢梁主体段（沿 beamDir = MainDir，腹板竖直沿 upDir = +Z）
            AddHSection(ctx, ctx.Origin - beamDir * (segLen * 0.5), ctx.Origin + beamDir * (segLen * 0.5),
                upDir, H, B, Tw, Tf);

            // 2. 两侧各 2 对竖向横向加劲肋（垂直于梁轴与腹板，法向沿 beamDir）+ 连续角焊缝
            foreach (double xs in new[] { -segLen * 0.20, segLen * 0.20 })
            {
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    Point3d ribPt = ctx.Origin + beamDir * xs + latDir * (ys * (Tw * 0.5 + ribW * 0.5));
                    AddBox(ctx, ribPt, latDir, upDir, beamDir, ribW, ribH, ribT);
                    // 加劲肋与腹板竖向角焊缝
                    AddWeldBead(ctx, ctx.Origin + beamDir * (xs + ribT * 0.5 + 3.0) + latDir * (ys * (Tw * 0.5 + 3.0)) - upDir * (ribH * 0.48),
                        ctx.Origin + beamDir * (xs + ribT * 0.5 + 3.0) + latDir * (ys * (Tw * 0.5 + 3.0)) + upDir * (ribH * 0.48), 8.0);
                    // 加劲肋与上翼缘水平角焊缝
                    AddWeldBead(ctx, ctx.Origin + beamDir * (xs + ribT * 0.5 + 3.0) + upDir * (ribH * 0.5 - 3.0) + latDir * (ys * (Tw * 0.5 + 10.0)),
                        ctx.Origin + beamDir * (xs + ribT * 0.5 + 3.0) + upDir * (ribH * 0.5 - 3.0) + latDir * (ys * (Tw * 0.5 + ribW - 6.0)), 8.0);
                }
            }

            // 3. 中部双侧水平纵向加劲肋
            double longLen = segLen * 0.40 - ribT;
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                AddBox(ctx, ctx.Origin + upDir * (H * 0.14) + latDir * (ys * (Tw * 0.5 + ribW * 0.42)),
                    beamDir, latDir, upDir, longLen, ribW * 0.80, ribT * 0.85);
            }
        }

        #endregion

        #region 五、檩条与吊车梁节点（4 类）

        private static void BuildPurlinCzLapConnection(AssemblyContext ctx)
        {
            Vector3d rafterDir = ctx.MainDir;
            Vector3d purlinDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double rafterLen = 520.0;
            double purlinH = 200.0;
            double purlinB = 75.0;
            double purlinLip = 22.0;
            double purlinT = 4.0;
            double halfSpan = 520.0;
            double lapHalf = 180.0;

            // 1. 下方屋面刚架斜梁短段（沿 rafterDir = MainDir，檩条沿 purlinDir = SecDir 垂直跨过）
            AddHSection(ctx, ctx.Origin - rafterDir * (rafterLen * 0.5) - upDir * 180.0,
                ctx.Origin + rafterDir * (rafterLen * 0.5) - upDir * 180.0,
                upDir, 360.0, 200.0, 8.0, 12.0);

            // 2. 竖向檩托板（带加劲肋焊接于刚架梁上翼缘，法向沿 rafterDir）
            double cleatT = 10.0;
            Point3d cleatBase = ctx.Origin;
            AddBox(ctx, cleatBase + upDir * (purlinH * 0.42) - rafterDir * (cleatT * 0.5),
                purlinDir, upDir, rafterDir, 150.0, purlinH * 0.84, cleatT);
            AddRightTrianglePlate(ctx, cleatBase - rafterDir * cleatT, -rafterDir, upDir, -purlinDir, 75.0, purlinH * 0.65, 8.0);

            // 3. 左右两根冷弯 C 型檩条在支座处背靠背/嵌套搭接
            AddCSection(ctx, cleatBase - purlinDir * halfSpan + rafterDir * 2.0,
                cleatBase + purlinDir * lapHalf + rafterDir * 2.0,
                upDir, rafterDir, purlinH, purlinB, purlinLip, purlinT);
            AddCSection(ctx, cleatBase - purlinDir * lapHalf + rafterDir * (purlinT + 4.0),
                cleatBase + purlinDir * halfSpan + rafterDir * (purlinT + 4.0),
                upDir, rafterDir, purlinH - 8.0, purlinB - 6.0, purlinLip - 2.0, purlinT);

            // 4. 水平搭接高强/普通螺栓群（穿过两根檩条腹板与檩托板）
            double bDia = Math.Min(16.0, ctx.BoltDia);
            AddBoltGrid(ctx, cleatBase + upDir * (purlinH * 0.5) + rafterDir * 2.0,
                purlinDir, upDir, rafterDir,
                new[] { -lapHalf * 0.72, -35.0, 35.0, lapHalf * 0.72 },
                new[] { -purlinH * 0.26, purlinH * 0.26 },
                bDia, 48.0, 20.0);
        }

        private static void BuildPurlinKneeBraceConnection(AssemblyContext ctx)
        {
            Vector3d rafterDir = ctx.MainDir;
            Vector3d purlinDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double rafterLen = 780.0;
            double rafterH = 380.0;
            double rafterB = 200.0;
            double purlinLen = 760.0;
            double purlinH = 180.0;
            double purlinB = 70.0;

            // 1. 刚架主梁段（沿 rafterDir 水平）
            AddHSection(ctx, ctx.Origin - rafterDir * (rafterLen * 0.5), ctx.Origin + rafterDir * (rafterLen * 0.5),
                upDir, rafterH, rafterB, 8.0, 12.0);

            // 2. 顶部正交冷弯 C 型檩条（沿 purlinDir 跨过主梁顶面）
            Point3d purlinCenter = ctx.Origin + upDir * (rafterH * 0.5);
            AddCSection(ctx, purlinCenter - purlinDir * (purlinLen * 0.5), purlinCenter + purlinDir * (purlinLen * 0.5),
                upDir, rafterDir, purlinH, purlinB, 20.0, 4.0);

            // 3. 竖向檩托板
            AddBox(ctx, purlinCenter + upDir * (purlinH * 0.42) - rafterDir * 6.0,
                purlinDir, upDir, rafterDir, 120.0, purlinH * 0.84, 10.0);

            // 4. 双侧 45° 角钢隅撑（连接刚架梁下翼缘与檩条腹板）
            double bDia = Math.Min(16.0, ctx.BoltDia);
            foreach (double ys in new[] { -1.0, 1.0 })
            {
                Point3d botPt = ctx.Origin - upDir * (rafterH * 0.5 - 20.0) + purlinDir * (ys * (rafterB * 0.32));
                Point3d topPt = purlinCenter + upDir * (purlinH * 0.48) + purlinDir * (ys * (purlinLen * 0.42));
                AddAngleBetween(ctx, botPt, topPt, rafterDir, 56.0, 56.0, 6.0);

                // 下端耳板 + 螺栓
                AddBox(ctx, botPt + upDir * 12.0, purlinDir, upDir, rafterDir, 80.0, 70.0, 10.0);
                AddBoltGrid(ctx, botPt + upDir * 12.0, purlinDir, upDir, rafterDir,
                    new[] { 0.0 }, new[] { 0.0 }, bDia, 46.0, 18.0);
                // 上端檩条连接螺栓
                AddBoltGrid(ctx, topPt, purlinDir, upDir, rafterDir,
                    new[] { 0.0 }, new[] { 0.0 }, bDia, 44.0, 16.0);
            }
        }

        private static void BuildCraneBrakePlateConnection(AssemblyContext ctx)
        {
            Vector3d girderDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double girderLen = Math.Max(980.0, ctx.MainH * 2.2);
            double girderH = Math.Max(ctx.MainH, 520.0);
            double girderB = Math.Max(ctx.MainB, 280.0);
            double brakeW = Math.Max(520.0, girderB * 1.8);
            double brakeT = Math.Max(12.0, ctx.PlateT);

            // 1. 重型吊车梁段（沿 girderDir = MainDir，腹板竖直沿 upDir = +Z）+ 竖向加劲肋
            AddHSection(ctx, ctx.Origin - girderDir * (girderLen * 0.5), ctx.Origin + girderDir * (girderLen * 0.5),
                upDir, girderH, girderB, 12.0, 18.0);
            foreach (double xs in new[] { -girderLen * 0.28, girderLen * 0.28 })
            {
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    AddBox(ctx, ctx.Origin + girderDir * xs + latDir * (ys * (6.0 + (girderB - 12.0) * 0.23)),
                        latDir, upDir, girderDir, (girderB - 12.0) * 0.45, girderH - 40.0, 12.0);
                }
            }

            // 2. 上翼缘侧向宽水平制动钢板（PlateNormal = +Z）
            Point3d topFlange = ctx.Origin + upDir * (girderH * 0.5);
            Point3d bpCenter = topFlange + upDir * (brakeT * 0.5) + latDir * (brakeW * 0.5 - girderB * 0.28);
            AddBox(ctx, bpCenter, girderDir, latDir, upDir, girderLen * 0.94, brakeW, brakeT);

            // 3. 制动板外边缘槽钢/角钢边弦杆
            Point3d edgeChord = topFlange + latDir * (brakeW - girderB * 0.28 - 40.0) - upDir * 60.0;
            AddCSection(ctx, edgeChord - girderDir * (girderLen * 0.47), edgeChord + girderDir * (girderLen * 0.47),
                upDir, -latDir, 120.0, 58.0, 14.0, 8.0);

            // 4. 制动板与吊车梁上翼缘竖直高强螺栓排（BoltAxis = +Z）
            AddBoltGrid(ctx, topFlange + latDir * (girderB * 0.28), girderDir, latDir, upDir,
                new[] { -girderLen * 0.36, -girderLen * 0.18, 0.0, girderLen * 0.18, girderLen * 0.36 },
                new[] { 0.0 }, ctx.BoltDia, brakeT + 18.0 + ctx.BoltDia * 2.2, brakeT + 18.0);

            // 5. 制动板上表面轨道（示意位置）
            AddCraneRail(ctx, topFlange - girderDir * (girderLen * 0.46), topFlange + girderDir * (girderLen * 0.46),
                upDir, 100.0, 110.0, 65.0, 22.0);
        }

        private static void BuildCraneRailClampStop(AssemblyContext ctx)
        {
            Vector3d girderDir = ctx.MainDir;
            Vector3d latDir = ctx.SecDir;
            Vector3d upDir = ctx.OutDir;

            double girderLen = Math.Max(920.0, ctx.MainH * 2.1);
            double girderH = Math.Max(ctx.MainH, 460.0);
            double girderB = Math.Max(ctx.MainB, 280.0);
            double railH = 120.0;
            double railBaseW = 120.0;

            // 1. 吊车梁端部短段（沿 girderDir = MainDir，竖向 upDir = +Z）
            AddHSection(ctx, ctx.Origin - girderDir * (girderLen * 0.5), ctx.Origin + girderDir * (girderLen * 0.5),
                upDir, girderH, girderB, 12.0, 18.0);

            // 2. QU 型吊车钢轨（延伸至车挡前）
            Point3d topFace = ctx.Origin + upDir * (girderH * 0.5);
            AddCraneRail(ctx, topFace - girderDir * (girderLen * 0.46), topFace + girderDir * (girderLen * 0.12),
                upDir, railH, railBaseW, 72.0, 24.0);

            // 3. 两侧水平轨道压板组（PlateNormal = +Z）+ 竖直固定螺栓（BoltAxis = +Z）
            foreach (double xs in new[] { -girderLen * 0.30, -girderLen * 0.06 })
            {
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    Point3d clampPt = topFace + girderDir * xs + latDir * (ys * (railBaseW * 0.5 + 24.0)) + upDir * 16.0;
                    AddBox(ctx, clampPt, girderDir, latDir, upDir, 76.0, 62.0, 24.0);
                    AddBoltGrid(ctx, clampPt + latDir * (ys * 10.0) - upDir * 16.0, girderDir, latDir, upDir,
                        new[] { 0.0 }, new[] { 0.0 }, ctx.BoltDia, 78.0, 42.0);
                }
            }

            // 4. 梁端重型焊接车挡（三角斜撑框架 + 撞击竖板 + 橡胶缓冲块）
            Point3d stopFront = topFace + girderDir * (girderLen * 0.14);
            double stopH = railH + 170.0;
            double stopLen = girderLen * 0.30;
            double stopW = girderB * 0.78;
            // 车挡水平底板
            AddBox(ctx, stopFront + girderDir * (stopLen * 0.5) + upDir * 10.0, girderDir, latDir, upDir, stopLen + 20.0, stopW, 20.0);
            // 正面迎撞厚钢板 + 缓冲垫块
            AddBox(ctx, stopFront + upDir * (stopH * 0.5), latDir, upDir, girderDir, stopW * 0.92, stopH, 24.0);
            AddBox(ctx, stopFront - girderDir * 22.0 + upDir * (stopH * 0.68), latDir, upDir, girderDir, stopW * 0.68, stopH * 0.34, 24.0);
            // 背面两片直角三角支撑肋板
            foreach (double ys in new[] { -stopW * 0.30, stopW * 0.30 })
            {
                AddRightTrianglePlate(ctx, stopFront + girderDir * 12.0 + upDir * 20.0 + latDir * ys,
                    girderDir, upDir, latDir, stopLen - 16.0, stopH - 22.0, 16.0);
            }
        }

        #endregion

        #region 六、空间网架与管结构节点（4 类）

        private static void BuildTubularKTJoint(AssemblyContext ctx)
        {
            double chordR = Clamp(ctx.MainH * 0.38, 85.0, 180.0);
            double chordInnerR = Math.Max(chordR - 14.0, chordR * 0.84);
            double branchR = Clamp(chordR * 0.56, 48.0, chordR * 0.78);
            double branchInnerR = Math.Max(branchR - 10.0, branchR * 0.82);
            double chordLen = Math.Max(1100.0, chordR * 9.5);
            double branchLen = Math.Max(560.0, chordR * 5.0);

            // 1. 连续圆管主管（严格沿 MainDir）
            AddHollowTube(ctx, ctx.Origin - ctx.MainDir * (chordLen * 0.5), ctx.Origin + ctx.MainDir * (chordLen * 0.5),
                chordR, chordInnerR);

            // 2. K 形对称双斜支管（位于 (MainDir, SecDir) 平面内，向 +SecDir 侧汇交，留有规范间隙 g）
            double gapHalf = Math.Max(30.0, branchR * 0.65);
            double angRad = 52.0 * Math.PI / 180.0;
            Vector3d leftDir = (-ctx.MainDir * Math.Cos(angRad) + ctx.SecDir * Math.Sin(angRad)).GetNormal();
            Vector3d rightDir = (ctx.MainDir * Math.Cos(angRad) + ctx.SecDir * Math.Sin(angRad)).GetNormal();

            Point3d leftFoot = ctx.Origin - ctx.MainDir * gapHalf + ctx.SecDir * (chordR * 0.45);
            Point3d rightFoot = ctx.Origin + ctx.MainDir * gapHalf + ctx.SecDir * (chordR * 0.45);
            AddHollowTube(ctx, leftFoot, leftFoot + leftDir * branchLen, branchR, branchInnerR);
            AddHollowTube(ctx, rightFoot, rightFoot + rightDir * branchLen, branchR, branchInnerR);

            // 3. 相贯口加厚焊缝环领
            AddCylinder(ctx, leftFoot + leftDir * (chordR * 0.48), leftFoot + leftDir * (chordR * 0.66), branchR + 8.0, PlateLayerName);
            AddCylinder(ctx, rightFoot + rightDir * (chordR * 0.48), rightFoot + rightDir * (chordR * 0.66), branchR + 8.0, PlateLayerName);
        }

        private static void BuildTubularYXJoint(AssemblyContext ctx)
        {
            double chordR = Clamp(ctx.MainH * 0.40, 90.0, 185.0);
            double chordInnerR = Math.Max(chordR - 14.0, chordR * 0.84);
            double branchR = Clamp(chordR * 0.58, 52.0, chordR * 0.80);
            double branchInnerR = Math.Max(branchR - 10.0, branchR * 0.82);
            double chordLen = Math.Max(1100.0, chordR * 9.5);
            double branchLen = Math.Max(540.0, chordR * 4.8);

            // 1. 连续圆管主管（严格沿 MainDir）
            AddHollowTube(ctx, ctx.Origin - ctx.MainDir * (chordLen * 0.5), ctx.Origin + ctx.MainDir * (chordLen * 0.5),
                chordR, chordInnerR);

            // 2. X/Y 型正反双侧斜交相贯支管（位于 (MainDir, SecDir) 平面内）
            double angRad = 58.0 * Math.PI / 180.0;
            Vector3d upDir = (ctx.MainDir * Math.Cos(angRad) + ctx.SecDir * Math.Sin(angRad)).GetNormal();
            Vector3d downDir = (-ctx.MainDir * Math.Cos(angRad) - ctx.SecDir * Math.Sin(angRad)).GetNormal();

            Point3d upStart = ctx.Origin + upDir * (chordR * 0.35);
            Point3d downStart = ctx.Origin + downDir * (chordR * 0.35);
            AddHollowTube(ctx, upStart, upStart + upDir * branchLen, branchR, branchInnerR);
            AddHollowTube(ctx, downStart, downStart + downDir * branchLen, branchR, branchInnerR);

            // 3. 上下相贯焊缝环领
            AddCylinder(ctx, ctx.Origin + upDir * (chordR * 0.90), ctx.Origin + upDir * (chordR * 1.08), branchR + 9.0, PlateLayerName);
            AddCylinder(ctx, ctx.Origin + downDir * (chordR * 0.90), ctx.Origin + downDir * (chordR * 1.08), branchR + 9.0, PlateLayerName);
        }

        private static void BuildSpaceGridSphereNode(AssemblyContext ctx)
        {
            double sphereR = Clamp(ctx.MainH * 0.42, 95.0, 175.0);
            double strutR = Math.Max(32.0, sphereR * 0.32);
            double strutInnerR = Math.Max(24.0, strutR - 7.0);
            double strutLen = Math.Max(360.0, sphereR * 3.1);
            double sleeveLen = Math.Max(46.0, sphereR * 0.40);
            double coneLen = Math.Max(68.0, sphereR * 0.56);

            // 1. 中心实心/空心网架钢球
            AddSphere(ctx, ctx.Origin, sphereR);

            // 2. 8 根放射杆件（4 根正交主次弦杆严格对齐 ±MainDir 与 ±SecDir + 4 根斜腹杆）+ 套筒 + 锥头 + 高强螺栓
            Vector3d[] dirs =
            {
                ctx.MainDir,
                -ctx.MainDir,
                ctx.SecDir,
                -ctx.SecDir,
                (ctx.MainDir * 0.65 + ctx.SecDir * 0.40 + ctx.OutDir * 0.65).GetNormal(),
                (-ctx.MainDir * 0.65 - ctx.SecDir * 0.40 + ctx.OutDir * 0.65).GetNormal(),
                (-ctx.MainDir * 0.65 + ctx.SecDir * 0.40 + ctx.OutDir * 0.65).GetNormal(),
                (ctx.MainDir * 0.65 - ctx.SecDir * 0.40 + ctx.OutDir * 0.65).GetNormal()
            };

            foreach (Vector3d dir in dirs)
            {
                Point3d pBoltStart = ctx.Origin + dir * (sphereR * 0.72);
                Point3d pSleeveStart = ctx.Origin + dir * (sphereR * 0.94);
                Point3d pSleeveEnd = pSleeveStart + dir * sleeveLen;
                Point3d pConeEnd = pSleeveEnd + dir * coneLen;
                Point3d pStrutEnd = pConeEnd + dir * strutLen;

                // 高强连接螺栓杆
                AddCylinder(ctx, pBoltStart, pSleeveEnd + dir * 20.0, Math.Max(12.0, ctx.BoltDia * 0.55), BoltLayerName);
                // 六角套筒
                AddHexPrismBetween(ctx, pSleeveStart, pSleeveEnd, Math.Max(22.0, strutR * 0.72), BoltLayerName);
                // 锥头过渡段
                AddCone(ctx, pSleeveEnd, pConeEnd, strutR * 0.55, strutR);
                // 圆管杆件短段
                AddHollowTube(ctx, pConeEnd, pStrutEnd, strutR, strutInnerR);
            }
        }

        private static void BuildPipeFlangeBolted(AssemblyContext ctx)
        {
            double pipeOuterR = Clamp(ctx.MainH * 0.42, 95.0, 210.0);
            double pipeInnerR = Math.Max(pipeOuterR - 14.0, pipeOuterR * 0.85);
            double flangeOuterR = pipeOuterR + Math.Max(85.0, ctx.BoltDia * 3.8);
            double flangeT = Math.Max(22.0, ctx.PlateT);
            double pipeStubLen = Math.Max(340.0, pipeOuterR * 2.4);
            double pcdR = pipeOuterR + (flangeOuterR - pipeOuterR) * 0.55;

            // 1. 左右两片带中心通孔的环形法兰盘（法向严格沿管轴 MainDir）
            Point3d leftFlangeStart = ctx.Origin - ctx.MainDir * (flangeT + 2.0);
            Point3d leftFlangeEnd = ctx.Origin - ctx.MainDir * 2.0;
            Point3d rightFlangeStart = ctx.Origin + ctx.MainDir * 2.0;
            Point3d rightFlangeEnd = ctx.Origin + ctx.MainDir * (flangeT + 2.0);

            AddHollowTube(ctx, leftFlangeStart, leftFlangeEnd, flangeOuterR, pipeInnerR);
            AddHollowTube(ctx, rightFlangeStart, rightFlangeEnd, flangeOuterR, pipeInnerR);

            // 2. 两侧短圆管段（沿 MainDir）
            AddHollowTube(ctx, leftFlangeStart - ctx.MainDir * pipeStubLen, leftFlangeStart, pipeOuterR, pipeInnerR);
            AddHollowTube(ctx, rightFlangeEnd, rightFlangeEnd + ctx.MainDir * pipeStubLen, pipeOuterR, pipeInnerR);

            // 3. 环向 8 颗高强螺栓（BoltAxis = MainDir 贯穿两片法兰盘）
            const int boltCount = 8;
            double gripT = 2.0 * flangeT + 4.0;
            double boltLen = gripT + ctx.BoltDia * 2.5;
            for (int i = 0; i < boltCount; i++)
            {
                double ang = (2.0 * Math.PI * i / boltCount) + Math.PI / boltCount;
                Point3d bp = ctx.Origin
                    + ctx.SecDir * (pcdR * Math.Cos(ang))
                    + ctx.OutDir * (pcdR * Math.Sin(ang));
                var placement = new PlatePlacement
                {
                    Origin = bp,
                    UAxis = ctx.SecDir,
                    VAxis = ctx.OutDir,
                    NormalAxis = ctx.MainDir,
                    PlaceBolts = true
                };
                Solid3d bolt = CreateBoltAssemblySolid(placement, 0.0, 0.0, ctx.BoltDia, boltLen, gripT);
                AddSolid(ctx, bolt, BoltLayerName);
            }

            // 4. 两侧各 8 块径向三角加劲肋（夹在相邻螺栓之间）
            double ribW = (flangeOuterR - pipeOuterR) * 0.90;
            double ribL = Math.Max(110.0, ribW * 1.35);
            double ribT = Math.Max(10.0, flangeT * 0.45);
            for (int i = 0; i < boltCount; i++)
            {
                double ang = 2.0 * Math.PI * i / boltCount;
                Vector3d radDir = (ctx.SecDir * Math.Cos(ang) + ctx.OutDir * Math.Sin(ang)).GetNormal();
                Vector3d tanDir = ctx.MainDir.CrossProduct(radDir).GetNormal();
                AddRightTrianglePlate(ctx, rightFlangeEnd + radDir * pipeOuterR, ctx.MainDir, radDir, tanDir, ribL, ribW, ribT);
                AddRightTrianglePlate(ctx, leftFlangeStart + radDir * pipeOuterR, -ctx.MainDir, radDir, -tanDir, ribL, ribW, ribT);
            }
        }

        #endregion

        #region 几何构建基础原语（安全、防越界、全版本兼容）

        private static void AddColumnWebContinuityStiffeners(AssemblyContext ctx, double beamH, double beamTf, double stiffT)
        {
            AddColumnWebContinuityStiffeners(ctx, ctx.MainDir, ctx.SecDir, ctx.OutDir, beamH, beamTf, stiffT);
        }

        private static void AddColumnWebContinuityStiffeners(
            AssemblyContext ctx,
            Vector3d colDir,
            Vector3d beamDir,
            Vector3d latDir,
            double beamH,
            double beamTf,
            double stiffT)
        {
            double zOff = Math.Max(25.0, beamH * 0.5 - beamTf * 0.5);
            double stiffW = Math.Max(20.0, (ctx.MainB - ctx.MainTw) * 0.46);
            double stiffL = Math.Max(40.0, ctx.MainH - 2.0 * ctx.MainTf - 4.0);
            foreach (double zs in new[] { -1.0, 1.0 })
            {
                foreach (double ys in new[] { -1.0, 1.0 })
                {
                    Point3d pt = ctx.Origin
                        + colDir * (zs * zOff)
                        + latDir * (ys * (ctx.MainTw * 0.5 + stiffW * 0.5));
                    AddBox(ctx, pt, beamDir, latDir, colDir, stiffL, stiffW, stiffT);
                }
            }
        }

        private static void AddHSection(
            AssemblyContext ctx,
            Point3d pStart,
            Point3d pEnd,
            Vector3d webDir,
            double H,
            double B,
            double Tw,
            double Tf)
        {
            Vector3d span = pEnd - pStart;
            double len = span.Length;
            if (len < 2.0) return;

            Vector3d axis = span.GetNormal();
            Vector3d wDir = webDir - axis * webDir.DotProduct(axis);
            if (wDir.Length < 1e-6) wDir = axis.GetPerpendicularVector();
            wDir = wDir.GetNormal();
            Vector3d fDir = axis.CrossProduct(wDir).GetNormal();

            Point3d mid = pStart + axis * (len * 0.5);
            double webH = Math.Max(10.0, H - 2.0 * Tf);

            AddBox(ctx, mid, axis, wDir, fDir, len, webH, Tw);
            AddBox(ctx, mid + wDir * (H * 0.5 - Tf * 0.5), axis, fDir, wDir, len, B, Tf);
            AddBox(ctx, mid - wDir * (H * 0.5 - Tf * 0.5), axis, fDir, wDir, len, B, Tf);
        }

        private static void AddCSection(
            AssemblyContext ctx,
            Point3d pStart,
            Point3d pEnd,
            Vector3d webDir,
            Vector3d flangeDir,
            double H,
            double B,
            double lip,
            double t)
        {
            Vector3d span = pEnd - pStart;
            double len = span.Length;
            if (len < 2.0) return;

            Vector3d axis = span.GetNormal();
            Vector3d wDir = webDir.GetNormal();
            Vector3d fDir = flangeDir.GetNormal();
            Point3d mid = pStart + axis * (len * 0.5) + wDir * (H * 0.5);

            // 腹板
            AddBox(ctx, mid, axis, wDir, fDir, len, H, t);
            // 上下翼缘
            AddBox(ctx, mid + wDir * (H * 0.5 - t * 0.5) + fDir * (B * 0.5), axis, fDir, wDir, len, B, t);
            AddBox(ctx, mid - wDir * (H * 0.5 - t * 0.5) + fDir * (B * 0.5), axis, fDir, wDir, len, B, t);
            // 卷边
            if (lip > t + 2.0)
            {
                AddBox(ctx, mid + wDir * (H * 0.5 - lip * 0.5) + fDir * (B - t * 0.5), axis, wDir, fDir, len, lip, t);
                AddBox(ctx, mid - wDir * (H * 0.5 - lip * 0.5) + fDir * (B - t * 0.5), axis, wDir, fDir, len, lip, t);
            }
        }

        private static void AddAngleBetween(
            AssemblyContext ctx,
            Point3d pStart,
            Point3d pEnd,
            Vector3d refLegDir,
            double leg1,
            double leg2,
            double t)
        {
            Vector3d span = pEnd - pStart;
            double len = span.Length;
            if (len < 2.0) return;

            Vector3d axis = span.GetNormal();
            Vector3d l1 = refLegDir - axis * refLegDir.DotProduct(axis);
            if (l1.Length < 1e-6) l1 = axis.GetPerpendicularVector();
            l1 = l1.GetNormal();
            Vector3d l2 = axis.CrossProduct(l1).GetNormal();
            Point3d mid = pStart + axis * (len * 0.5);

            AddBox(ctx, mid + l1 * (leg1 * 0.5) + l2 * (t * 0.5), axis, l1, l2, len, leg1, t);
            AddBox(ctx, mid + l1 * (t * 0.5) + l2 * (leg2 * 0.5), axis, l2, l1, len, leg2, t);
        }

        private static void AddCraneRail(
            AssemblyContext ctx,
            Point3d pStart,
            Point3d pEnd,
            Vector3d upDir,
            double railH,
            double baseW,
            double headW,
            double webT)
        {
            Vector3d span = pEnd - pStart;
            double len = span.Length;
            if (len < 2.0) return;

            Vector3d axis = span.GetNormal();
            Vector3d up = upDir.GetNormal();
            Vector3d side = axis.CrossProduct(up).GetNormal();
            Point3d mid = pStart + axis * (len * 0.5);

            double baseT = Math.Max(14.0, railH * 0.16);
            double headH = Math.Max(26.0, railH * 0.30);
            double webH = Math.Max(20.0, railH - baseT - headH);

            AddBox(ctx, mid + up * (baseT * 0.5), axis, side, up, len, baseW, baseT);
            AddBox(ctx, mid + up * (baseT + webH * 0.5), axis, up, side, len, webH, webT);
            AddBox(ctx, mid + up * (baseT + webH + headH * 0.5), axis, side, up, len, headW, headH);
        }

        private static void AddDogboneFlangePlate(
            AssemblyContext ctx,
            Point3d startCenter,
            Vector3d lenDir,
            Vector3d widthDir,
            Vector3d thickDir,
            double length,
            double width,
            double thickness,
            double rbsA,
            double rbsB,
            double rbsC)
        {
            double hw = width * 0.5;
            double cut = Math.Min(rbsC, hw * 0.48);
            const int arcSegs = 8;

            var pts = new List<Point2d> { new Point2d(0.0, -hw), new Point2d(rbsA, -hw) };
            for (int i = 1; i <= arcSegs; i++)
            {
                double t = (double)i / arcSegs;
                double x = rbsA + rbsB * t;
                double y = -hw + cut * Math.Sin(Math.PI * t);
                pts.Add(new Point2d(x, y));
            }
            pts.Add(new Point2d(length, -hw));
            pts.Add(new Point2d(length, hw));
            pts.Add(new Point2d(rbsA + rbsB, hw));
            for (int i = arcSegs - 1; i >= 0; i--)
            {
                double t = (double)i / arcSegs;
                double x = rbsA + rbsB * t;
                double y = hw - cut * Math.Sin(Math.PI * t);
                pts.Add(new Point2d(x, y));
            }
            pts.Add(new Point2d(0.0, hw));

            AddTrapezoidPlate(ctx, startCenter, lenDir, widthDir, thickDir, pts, thickness);
        }

        private static void AddRightTrianglePlate(
            AssemblyContext ctx,
            Point3d corner,
            Vector3d uAxis,
            Vector3d vAxis,
            Vector3d normalAxis,
            double lenU,
            double lenV,
            double thickness)
        {
            if (lenU < 2.0 || lenV < 2.0 || thickness < 2.0) return;
            AddTrapezoidPlate(ctx, corner, uAxis, vAxis, normalAxis,
                new[] { new Point2d(0.0, 0.0), new Point2d(lenU, 0.0), new Point2d(0.0, lenV) },
                thickness);
        }

        private static void AddTrapezoidPlate(
            AssemblyContext ctx,
            Point3d origin,
            Vector3d uAxis,
            Vector3d vAxis,
            Vector3d normalAxis,
            IList<Point2d> pts,
            double thickness)
        {
            if (pts == null || pts.Count < 3 || thickness < 1.0) return;
            using (Polyline pl = new Polyline(pts.Count))
            {
                pl.SetDatabaseDefaults();
                pl.Normal = Vector3d.ZAxis;
                for (int i = 0; i < pts.Count; i++)
                    pl.AddVertexAt(i, pts[i], 0.0, 0.0, 0.0);
                pl.Closed = true;

                using (Region reg = CreateRegionFromCurve(pl))
                {
                    if (reg == null) return;
                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.Extrude(reg, thickness, 0.0);
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -thickness * 0.5)));

                    Vector3d u = uAxis.GetNormal();
                    Vector3d v = vAxis.GetNormal();
                    Vector3d n = u.CrossProduct(v);
                    if (n.Length < 1e-6)
                    {
                        solid.Dispose();
                        return;
                    }
                    n = n.GetNormal();
                    solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                        Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                        origin, u, v, n));
                    AddSolid(ctx, solid, PlateLayerName);
                }
            }
        }

        private static void AddBox(
            AssemblyContext ctx,
            Point3d center,
            Vector3d uAxis,
            Vector3d vAxis,
            Vector3d wAxis,
            double lenU,
            double lenV,
            double lenW,
            string layerName = PlateLayerName)
        {
            if (lenU < 1.0 || lenV < 1.0 || lenW < 1.0) return;
            Vector3d u = uAxis.GetNormal();
            Vector3d v = vAxis - u * vAxis.DotProduct(u);
            if (v.Length < 1e-6) v = u.GetPerpendicularVector();
            v = v.GetNormal();
            Vector3d w = u.CrossProduct(v).GetNormal();

            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(lenU, lenV, lenW);
            box.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                center, u, v, w));
            AddSolid(ctx, box, layerName);
        }

        private static void AddWeldBead(AssemblyContext ctx, Point3d p1, Point3d p2, double legSize)
        {
            double len = p1.DistanceTo(p2);
            if (len < 4.0) return;
            AddCylinder(ctx, p1, p2, Math.Max(3.5, legSize * 0.45), PlateLayerName);
        }

        private static void AddSphere(AssemblyContext ctx, Point3d center, double radius, string layerName = PlateLayerName)
        {
            if (radius < 2.0) return;
            Solid3d s = new Solid3d();
            s.SetDatabaseDefaults();
            s.CreateSphere(radius);
            s.TransformBy(Matrix3d.Displacement(center.GetAsVector()));
            AddSolid(ctx, s, layerName);
        }

        private static void AddCylinder(AssemblyContext ctx, Point3d p1, Point3d p2, double radius, string layerName = PlateLayerName)
        {
            double len = p1.DistanceTo(p2);
            if (len < 1.0 || radius < 1.0) return;
            Vector3d z = (p2 - p1).GetNormal();
            Vector3d x = z.GetPerpendicularVector().GetNormal();
            Vector3d y = z.CrossProduct(x).GetNormal();
            Point3d mid = p1 + z * (len * 0.5);

            Solid3d cyl = new Solid3d();
            cyl.SetDatabaseDefaults();
            cyl.CreateFrustum(len, radius, radius, radius);
            cyl.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, x, y, z));
            AddSolid(ctx, cyl, layerName);
        }

        private static void AddCone(AssemblyContext ctx, Point3d p1, Point3d p2, double r1, double r2, string layerName = PlateLayerName)
        {
            double len = p1.DistanceTo(p2);
            if (len < 1.0 || r1 < 1.0 || r2 < 1.0) return;
            Vector3d z = (p2 - p1).GetNormal();
            Vector3d x = z.GetPerpendicularVector().GetNormal();
            Vector3d y = z.CrossProduct(x).GetNormal();
            Point3d mid = p1 + z * (len * 0.5);

            Solid3d cone = new Solid3d();
            cone.SetDatabaseDefaults();
            cone.CreateFrustum(len, r1, r1, r2);
            cone.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, x, y, z));
            AddSolid(ctx, cone, layerName);
        }

        private static void AddHollowTube(AssemblyContext ctx, Point3d p1, Point3d p2, double outerR, double innerR, string layerName = PlateLayerName)
        {
            double len = p1.DistanceTo(p2);
            if (len < 1.0 || outerR < 2.0) return;
            Vector3d z = (p2 - p1).GetNormal();
            Vector3d x = z.GetPerpendicularVector().GetNormal();
            Vector3d y = z.CrossProduct(x).GetNormal();
            Point3d mid = p1 + z * (len * 0.5);

            Solid3d outer = new Solid3d();
            outer.SetDatabaseDefaults();
            outer.CreateFrustum(len, outerR, outerR, outerR);

            if (innerR >= 2.0 && innerR < outerR - 2.0)
            {
                Solid3d inner = new Solid3d();
                inner.SetDatabaseDefaults();
                inner.CreateFrustum(len + 4.0, innerR, innerR, innerR);
                try
                {
                    outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                }
                catch { }
                finally
                {
                    inner.Dispose();
                }
            }

            outer.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, x, y, z));
            AddSolid(ctx, outer, layerName);
        }

        private static void AddHexPrismBetween(AssemblyContext ctx, Point3d p1, Point3d p2, double circumRadius, string layerName)
        {
            double len = p1.DistanceTo(p2);
            if (len < 1.0 || circumRadius < 2.0) return;
            Solid3d hex = CreateHexPrismSolid(circumRadius, len);
            if (hex == null) return;

            Vector3d z = (p2 - p1).GetNormal();
            Vector3d x = z.GetPerpendicularVector().GetNormal();
            Vector3d y = z.CrossProduct(x).GetNormal();
            Point3d mid = p1 + z * (len * 0.5);

            hex.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, x, y, z));
            AddSolid(ctx, hex, layerName);
        }

        private static void AddBoltGrid(
            AssemblyContext ctx,
            Point3d center,
            Vector3d uAxis,
            Vector3d vAxis,
            Vector3d normalAxis,
            double[] xs,
            double[] ys,
            double boltDia,
            double boltLen,
            double gripThickness)
        {
            var placement = new PlatePlacement
            {
                Origin = center,
                UAxis = uAxis.GetNormal(),
                VAxis = vAxis.GetNormal(),
                NormalAxis = normalAxis.GetNormal(),
                PlaceBolts = true
            };

            foreach (double x in xs)
            {
                foreach (double y in ys)
                {
                    Solid3d bolt = CreateBoltAssemblySolid(placement, x, y, boltDia, boltLen, gripThickness);
                    AddSolid(ctx, bolt, BoltLayerName);
                }
            }
        }

        private static void AddSolid(AssemblyContext ctx, Solid3d solid, string layerName)
        {
            if (solid == null) return;
            solid.Layer = layerName;
            solid.ColorIndex = 256; // ByLayer
            ObjectId id = AppendEntityWithXData(ctx.Ms, ctx.Tr, solid, ctx.XData);
            if (!id.IsNull)
                ctx.CreatedIds.Add(id);
        }

        private static Solid3d CreateBoltAssemblySolid(
            PlatePlacement placement,
            double localX,
            double localY,
            double boltDiameterMm,
            double boltLengthMm,
            double plateThicknessMm)
        {
            double d = Math.Max(8.0, boltDiameterMm);
            double r = d * 0.5;
            double len = Math.Max(plateThicknessMm + 2.0 * d, boltLengthMm);
            double headHeight = Math.Max(6.0, 0.65 * d);
            double nutHeight = Math.Max(8.0, 0.80 * d);
            double hexAcrossFlats = 1.60 * d;
            double hexCircumRadius = hexAcrossFlats / Math.Sqrt(3.0);

            Solid3d shank = new Solid3d();
            shank.SetDatabaseDefaults();
            shank.CreateFrustum(len, r, r, r);

            Solid3d head = CreateHexPrismSolid(hexCircumRadius, headHeight);
            if (head != null)
            {
                head.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -len * 0.5)));
                try { shank.BooleanOperation(BooleanOperationType.BoolUnite, head); }
                catch { }
                finally { head.Dispose(); }
            }

            Solid3d nut = CreateHexPrismSolid(hexCircumRadius, nutHeight);
            if (nut != null)
            {
                double nutZ = Math.Min(len * 0.5 - nutHeight * 0.5, plateThicknessMm * 0.5 + nutHeight * 0.6);
                nut.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, nutZ)));
                try { shank.BooleanOperation(BooleanOperationType.BoolUnite, nut); }
                catch { }
                finally { nut.Dispose(); }
            }

            Point3d holeWorldOrigin = placement.Origin
                + placement.UAxis * localX
                + placement.VAxis * localY;

            shank.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                holeWorldOrigin, placement.UAxis, placement.VAxis, placement.NormalAxis));

            return shank;
        }

        private static Solid3d CreateHexPrismSolid(double circumRadius, double height)
        {
            using (Polyline hex = new Polyline(6))
            {
                hex.SetDatabaseDefaults();
                hex.Normal = Vector3d.ZAxis;
                for (int i = 0; i < 6; i++)
                {
                    double ang = i * Math.PI / 3.0;
                    hex.AddVertexAt(i, new Point2d(circumRadius * Math.Cos(ang), circumRadius * Math.Sin(ang)), 0.0, 0.0, 0.0);
                }
                hex.Closed = true;

                using (Region reg = CreateRegionFromCurve(hex))
                {
                    if (reg == null) return null;
                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.Extrude(reg, height, 0.0);
                    solid.TransformBy(Matrix3d.Displacement(new Vector3d(0.0, 0.0, -height * 0.5)));
                    return solid;
                }
            }
        }

        private static Region CreateRegionFromCurve(Curve curve)
        {
            if (curve == null) return null;
            using (var input = new DBObjectCollection())
            {
                input.Add(curve);
                DBObjectCollection output = null;
                try
                {
                    output = Region.CreateFromCurves(input);
                    if (output == null || output.Count == 0) return null;
                    Region primary = output[0] as Region;
                    for (int i = 1; i < output.Count; i++)
                        output[i]?.Dispose();
                    return primary;
                }
                catch
                {
                    return null;
                }
                finally
                {
                    output?.Dispose();
                }
            }
        }

        private static double Clamp(double val, double min, double max)
        {
            if (double.IsNaN(val) || double.IsInfinity(val)) return min;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        /// <summary>
        /// 统一解析全部 32 类节点的局部右手正交坐标系（委托给零 AutoCAD 依赖的 ConnectionFrameMath.ResolveFrame）。
        /// </summary>
        public static void ResolveConnectionFrame(
            ConnectionType type,
            Vector3d mainAxis,
            Vector3d secondaryAxis,
            out Vector3d mainDir,
            out Vector3d secDir,
            out Vector3d outDir)
        {
            ConnectionFrameResult resolved = ConnectionFrameMath.ResolveFrame(
                type,
                new ConnectionVec3(mainAxis.X, mainAxis.Y, mainAxis.Z),
                new ConnectionVec3(secondaryAxis.X, secondaryAxis.Y, secondaryAxis.Z));

            mainDir = new Vector3d(resolved.MainDir.X, resolved.MainDir.Y, resolved.MainDir.Z);
            secDir = new Vector3d(resolved.SecDir.X, resolved.SecDir.Y, resolved.SecDir.Z);
            outDir = new Vector3d(resolved.OutDir.X, resolved.OutDir.Y, resolved.OutDir.Z);
        }

        /// <summary>判断是否为 7 类柱脚与预埋锚固节点。</summary>
        public static bool IsColumnBaseConnection(ConnectionType type)
        {
            return ConnectionFrameMath.IsColumnBaseCategory(type);
        }

        /// <summary>
        /// 统一柱脚节点的局部右手坐标系（保留既有签名，内部委托给 ResolveConnectionFrame）：
        /// MainDir 恒定世界 +Z 向上；SecDir 为构件强轴/翼缘法向在 XY 水平面的归一化投影（退化时取 +X）；
        /// OutDir = MainDir × SecDir（翼缘宽度方向）。
        /// </summary>
        public static void NormalizeColumnBaseFrame(
            Vector3d secondaryAxis,
            out Vector3d mainDir,
            out Vector3d secDir,
            out Vector3d outDir)
        {
            ResolveConnectionFrame(
                ConnectionType.ColumnBasePlate,
                Vector3d.ZAxis,
                secondaryAxis,
                out mainDir,
                out secDir,
                out outDir);
        }

        private static void ResolveBoltGeometry(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            out double boltDia,
            out double boltLen)
        {
            var firstBolt = calcResult.BoltBillItems?.FirstOrDefault();
            boltDia = firstBolt != null && firstBolt.DiameterMm > 0
                ? firstBolt.DiameterMm
                : Math.Max(12, input.BoltDiameterMm);

            boltLen = firstBolt != null && firstBolt.LengthMm > 0
                ? firstBolt.LengthMm
                : (calcResult.RecommendedBoltLengthMm > 0 ? calcResult.RecommendedBoltLengthMm : Math.Max(60.0, boltDia * 3.5));
        }

        private static ObjectId AppendEntityWithXData(
            BlockTableRecord ms,
            Transaction tr,
            Entity entity,
            ConnectionXDataInfo xdata)
        {
            ObjectId id = ms.AppendEntity(entity);
            tr.AddNewlyCreatedDBObject(entity, true);
            AttachConnectionXData(entity, xdata);
            return id;
        }

        private static void AttachConnectionXData(Entity entity, ConnectionXDataInfo xdata)
        {
            if (entity == null || xdata == null) return;
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, XDataAppName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ConnectionId={xdata.ConnectionId}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ConnectionType={xdata.ConnectionType}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"MainHandle={xdata.MainHandle}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"SecondaryHandle={xdata.SecondaryHandle}"),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(xdata.MaxEta, 4))))
            {
                entity.XData = rb;
            }
        }

        private static void EnsureLayerExists(Database db, Transaction tr, string layerName, short colorIndex)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(layerName)) return;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = layerName,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static void EnsureRegAppExists(Database db, Transaction tr, string appName)
        {
            RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(appName)) return;

            rat.UpgradeOpen();
            var ratr = new RegAppTableRecord { Name = appName };
            rat.Add(ratr);
            tr.AddNewlyCreatedDBObject(ratr, true);
        }

        #endregion
    }
}
