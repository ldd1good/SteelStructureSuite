using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>示意几何元素角色分类（用于等轴测控件着色与分层渲染）。</summary>
    public enum SchematicRole
    {
        MainMember = 0,
        SecondaryMember = 1,
        Plate = 2,
        Bolt = 3,
        Stiffener = 4,
        Weld = 5,
        Axis = 6
    }

    /// <summary>纯三维点结构（无 AutoCAD/WPF 依赖，单位 mm）。</summary>
    public struct SchematicPoint3
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }

        public SchematicPoint3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>示意三维线段（带角色与方向判定辅助属性）。</summary>
    public sealed class SchematicSegment
    {
        public SchematicPoint3 Start { get; set; }
        public SchematicPoint3 End { get; set; }
        public SchematicRole Role { get; set; }
        public bool IsDashed { get; set; }
        public double StrokeWeight { get; set; } = 1.0;

        public double Length
        {
            get
            {
                double dx = End.X - Start.X;
                double dy = End.Y - Start.Y;
                double dz = End.Z - Start.Z;
                return Math.Sqrt(dx * dx + dy * dy + dz * dz);
            }
        }

        /// <summary>是否竖直线段（沿 Z 轴方向，|dz|/L &gt;= 0.95）。</summary>
        public bool IsVertical
        {
            get
            {
                double len = Length;
                if (len <= 1e-6) return false;
                return Math.Abs(End.Z - Start.Z) / len >= 0.95;
            }
        }

        /// <summary>是否水平线段（位于 XY 平面或平行 XY 平面，|dz|/L &lt;= 0.05）。</summary>
        public bool IsHorizontal
        {
            get
            {
                double len = Length;
                if (len <= 1e-6) return false;
                return Math.Abs(End.Z - Start.Z) / len <= 0.05;
            }
        }

        /// <summary>是否斜向线段（既非纯竖直也非纯水平）。</summary>
        public bool IsInclined
        {
            get
            {
                double len = Length;
                if (len <= 1e-6) return false;
                double rz = Math.Abs(End.Z - Start.Z) / len;
                return rz > 0.05 && rz < 0.95;
            }
        }
    }

    /// <summary>示意三维多边形面片（带法向量与水平/竖直判定）。</summary>
    public sealed class SchematicPolygon
    {
        public List<SchematicPoint3> Vertices { get; set; } = new List<SchematicPoint3>();
        public double NormalX { get; set; }
        public double NormalY { get; set; }
        public double NormalZ { get; set; }
        public SchematicRole Role { get; set; }

        /// <summary>是否水平板面（法向近似平行 ±Z）。</summary>
        public bool IsHorizontal => Math.Abs(NormalZ) >= 0.95;

        /// <summary>是否竖直板面（法向近似位于 XY 平面）。</summary>
        public bool IsVertical => Math.Abs(NormalZ) <= 0.10 && (NormalX * NormalX + NormalY * NormalY) >= 0.25;
    }

    /// <summary>节点选型与使用边界说明（供节点编辑窗与节点库共用）。</summary>
    public sealed class ConnectionUsageGuidance
    {
        public ConnectionType Type { get; set; }
        public string ApplicableMembers { get; set; } = string.Empty;
        public string OrientationRule { get; set; } = string.Empty;
        public string CodeBasis { get; set; } = string.Empty;
        public string ForbiddenUsage { get; set; } = string.Empty;
    }

    /// <summary>三维等轴测构造示意完整场景数据。</summary>
    public sealed class ConnectionSchematicScene
    {
        public ConnectionType Type { get; set; }
        public List<SchematicSegment> Segments { get; set; } = new List<SchematicSegment>();
        public List<SchematicPolygon> Polygons { get; set; } = new List<SchematicPolygon>();
        public string SummaryText { get; set; } = string.Empty;
        public string ApplicableMembers { get; set; } = string.Empty;
        public string OrientationRule { get; set; } = string.Empty;
        public string CodeBasis { get; set; } = string.Empty;
        public string ForbiddenUsage { get; set; } = string.Empty;
    }

    /// <summary>
    /// 零 AutoCAD/WPF 依赖的 32 类钢结构节点等轴测构造几何与选型说明生成器。
    /// 与 Connection3DSolidBuilder 三维装配坐标系保持一致：
    /// - 柱脚类：水平底板法向 +Z、竖柱沿 +Z、锚栓/抗剪键沿 -Z；
    /// - 梁柱类：竖柱沿 +Z、横梁沿 +X、竖直端板法向 +X、水平螺栓；
    /// - 梁梁类：双水平梁正交或共线、竖直剪力板/端板、水平螺栓；
    /// - 支撑类：斜杆 + 共面竖直节点板/耳板；
    /// - 柱拼接：上下竖柱沿 +Z + 竖直拼接板 + 水平螺栓；
    /// - 管相贯/球节点/法兰及檩条/吊车梁构造轴向准确。
    /// </summary>
    public static class ConnectionSchematicGeometry
    {
        public static ConnectionSchematicScene BuildScene(ConnectionType type, ConnectionDesignInput input)
        {
            ConnectionDesignInput cfg = input ?? new ConnectionDesignInput { ConnectionType = type };
            ConnectionUsageGuidance guidance = GetUsageGuidance(type);

            var scene = new ConnectionSchematicScene
            {
                Type = type,
                ApplicableMembers = guidance.ApplicableMembers,
                OrientationRule = guidance.OrientationRule,
                CodeBasis = guidance.CodeBasis,
                ForbiddenUsage = guidance.ForbiddenUsage
            };

            double mainH = Clamp(cfg.MainSection?.H ?? 300.0, 140.0, 900.0);
            double mainB = Clamp(cfg.MainSection?.B ?? 300.0, 100.0, 650.0);
            double secH = Clamp(cfg.SecondarySection?.H ?? 400.0, 140.0, 900.0);
            double secB = Clamp(cfg.SecondarySection?.B ?? 200.0, 100.0, 500.0);
            double plateT = Clamp(cfg.PlateThicknessMm > 0 ? cfg.PlateThicknessMm : 20.0, 8.0, 60.0);
            double plateW = Clamp(cfg.PlateWidthMm > 0 ? cfg.PlateWidthMm : Math.Max(secB + 40.0, 220.0), 120.0, 1200.0);
            double plateH = Clamp(cfg.PlateHeightMm > 0 ? cfg.PlateHeightMm : Math.Max(secH + 140.0, 420.0), 160.0, 1400.0);
            int boltRows = ClampInt(cfg.BoltRows, 2, 8);
            int boltCols = ClampInt(cfg.BoltColumns, 1, 4);
            int boltDia = ClampInt(cfg.BoltDiameterMm, 12, 42);
            int anchorCount = ClampInt(cfg.AnchorBoltCount, 2, 8);
            double slope = Clamp(cfg.RoofSlopeRatio > 0 ? cfg.RoofSlopeRatio : 0.10, 0.03, 0.45);
            double angleDeg = Clamp(cfg.IntersectionAngleDeg > 0 ? cfg.IntersectionAngleDeg : 45.0, 25.0, 75.0);

            switch (type)
            {
                // ==================== 一、柱脚与预埋锚固（7 类） ====================
                case ConnectionType.ColumnBasePlate:
                    BuildColumnBaseRigidExposed(scene, mainH, mainB, plateW, plateH, plateT, anchorCount, withShearKey: false);
                    scene.SummaryText = FormatSummary("外露式刚接柱脚", plateT, boltDia, anchorCount, "水平底板+加劲肋+锚栓");
                    break;

                case ConnectionType.ColumnBasePinned:
                    BuildColumnBasePinned(scene, mainH, mainB, plateW, plateH, plateT, Math.Min(anchorCount, 4));
                    scene.SummaryText = FormatSummary("铰接平板柱脚", plateT, boltDia, Math.Min(anchorCount, 4), "水平底板+近轴锚栓");
                    break;

                case ConnectionType.ColumnBaseShearKey:
                    BuildColumnBaseRigidExposed(scene, mainH, mainB, plateW, plateH, plateT, anchorCount, withShearKey: true);
                    scene.SummaryText = FormatSummary("抗剪键柱脚", plateT, boltDia, anchorCount, "水平底板+底部抗剪键+锚栓");
                    break;

                case ConnectionType.ColumnBaseEmbedded:
                    BuildColumnBaseEmbedded(scene, mainH, mainB, plateW, plateH, plateT, Clamp(cfg.EmbeddedDepthMm, 450.0, 1200.0));
                    scene.SummaryText = FormatSummary("埋入/插入式柱脚", plateT, boltDia, 4, "深埋柱段+基础底板+栓钉");
                    break;

                case ConnectionType.ColumnBaseEncased:
                    BuildColumnBaseEncased(scene, mainH, mainB, plateW, plateH, plateT, anchorCount);
                    scene.SummaryText = FormatSummary("外包式钢柱脚", plateT, boltDia, anchorCount, "水平底板+外包混凝土短柱");
                    break;

                case ConnectionType.ColumnBaseSocket:
                    BuildColumnBaseSocket(scene, mainH, mainB, plateW, plateH, plateT);
                    scene.SummaryText = FormatSummary("杯口式钢柱脚", plateT, boltDia, 4, "杯口基础+杯底垫板+二次灌浆");
                    break;

                case ConnectionType.EmbeddedAnchorPlate:
                    BuildEmbeddedAnchorPlate(scene, plateW, plateH, plateT, anchorCount);
                    scene.SummaryText = FormatSummary("预埋件锚栓节点", plateT, boltDia, anchorCount, "水平锚板+后扩底/直锚筋");
                    break;

                // ==================== 二、梁柱节点（7 类） ====================
                case ConnectionType.BeamColumnEndPlateMoment:
                    BuildBeamColumnEndPlate(scene, mainH, mainB, secH, secB, plateT, boltRows, boltCols, extended: true, cfg.HasColumnWebStiffener);
                    scene.SummaryText = FormatSummary("外伸端板刚接", plateT, boltDia, boltRows * boltCols, "竖直外伸端板+水平高强螺栓");
                    break;

                case ConnectionType.BeamColumnFlushEndPlate:
                    BuildBeamColumnEndPlate(scene, mainH, mainB, secH, secB, plateT, Math.Max(2, boltRows - 1), boltCols, extended: false, cfg.HasColumnWebStiffener);
                    scene.SummaryText = FormatSummary("平齐端板节点", plateT, boltDia, Math.Max(2, boltRows - 1) * boltCols, "竖直平齐端板+水平高强螺栓");
                    break;

                case ConnectionType.BeamColumnWeldedBoltedMoment:
                    BuildBeamColumnWeldedBolted(scene, mainH, mainB, secH, secB, plateT, boltRows, cfg.HasColumnWebStiffener);
                    scene.SummaryText = FormatSummary("梁柱栓焊刚接", plateT, boltDia, boltRows, "翼缘全熔透焊+腹板剪力板");
                    break;

                case ConnectionType.BeamColumnFlangePlateMoment:
                    BuildBeamColumnFlangePlate(scene, mainH, mainB, secH, secB, plateT, boltRows, cfg.HasColumnWebStiffener);
                    scene.SummaryText = FormatSummary("翼缘盖板刚接", plateT, boltDia, boltRows * 2, "上下翼缘盖板+腹板剪力板");
                    break;

                case ConnectionType.BeamColumnRbsDogbone:
                    BuildBeamColumnRbsDogbone(scene, mainH, mainB, secH, secB, plateT, boltRows, cfg.HasColumnWebStiffener);
                    scene.SummaryText = FormatSummary("狗骨式削弱节点", plateT, boltDia, boltRows, "梁翼缘削弱段+栓焊连接");
                    break;

                case ConnectionType.BeamColumnDoubleAngleShear:
                    BuildBeamColumnDoubleAngle(scene, mainH, mainB, secH, secB, Clamp(cfg.DoubleAngleLegMm, 70.0, 160.0), boltRows);
                    scene.SummaryText = FormatSummary("双角钢铰接", plateT, boltDia, boltRows * 2, "双侧竖直角钢+水平螺栓");
                    break;

                case ConnectionType.CantileverCorbelBracket:
                    BuildCantileverCorbelBracket(scene, mainH, mainB, Clamp(cfg.CorbelCantileverLengthMm, 350.0, 900.0),
                        Clamp(cfg.CorbelRootDepthMm, 300.0, 700.0), Clamp(cfg.CorbelTipDepthMm, 180.0, 450.0), plateT, boltRows);
                    scene.SummaryText = FormatSummary("钢柱悬臂牛腿", plateT, boltDia, boltRows * 2, "变截面牛腿+竖直端板");
                    break;

                case ConnectionType.BoxColumnThroughDiaphragm:
                    BuildBeamColumnWeldedBolted(scene, mainH, mainB, secH, secB, Math.Max(plateT, cfg.DiaphragmThicknessMm), boltRows, true);
                    scene.SummaryText = FormatSummary("箱柱隔板贯通刚接", Math.Max(plateT, cfg.DiaphragmThicknessMm), boltDia, boltRows, "贯通水平隔板+翼缘全熔透+腹板剪力板");
                    break;

                case ConnectionType.BoxColumnInternalDiaphragmESW:
                    BuildBeamColumnWeldedBolted(scene, mainH, mainB, secH, secB, Math.Max(plateT, cfg.DiaphragmThicknessMm), boltRows, true);
                    scene.SummaryText = FormatSummary("箱柱内隔板电渣焊", Math.Max(plateT, cfg.DiaphragmThicknessMm), boltDia, boltRows, "内隔板电渣焊+衬板+腹板剪力板");
                    break;

                case ConnectionType.BeamColumnWeakAxisMoment:
                    BuildBeamColumnWeldedBolted(scene, mainH, mainB, secH, secB, plateT, boltRows, true);
                    scene.SummaryText = FormatSummary("H柱弱轴刚接", plateT, boltDia, boltRows, "伸出加劲肋+腹板剪力板高强螺栓");
                    break;

                case ConnectionType.BeamColumnHaunchedMoment:
                    BuildBeamColumnEndPlate(scene, mainH, mainB, secH + Clamp(cfg.HaunchDepthMm, 120.0, 450.0), secB, plateT, boltRows + 1, boltCols, extended: true, true);
                    scene.SummaryText = FormatSummary("梁端加腋刚接", plateT, boltDia, (boltRows + 1) * boltCols, "楔形腋板+加厚端板+横向加劲肋");
                    break;

                case ConnectionType.CfstColumnRingPlate:
                    BuildBeamColumnWeldedBolted(scene, mainH, mainB, secH, secB, Math.Max(plateT, cfg.DiaphragmThicknessMm), boltRows, true);
                    scene.SummaryText = FormatSummary("钢管混凝土环板", Math.Max(plateT, cfg.DiaphragmThicknessMm), boltDia, boltRows, "外/内加强环板或穿心牛腿+腹板栓接");
                    break;

                case ConnectionType.BeamWebOpeningReinforced:
                    BuildWebStiffenerRibDetail(scene, mainH, mainB, Math.Max(plateT, cfg.OpeningReinforceThicknessMm));
                    scene.SummaryText = FormatSummary("梁腹板开洞补强", Math.Max(plateT, cfg.OpeningReinforceThicknessMm), 0, 0, "开洞环形/纵横向加劲补强");
                    break;

                case ConnectionType.BeamToBeamCopeSupport:
                    BuildBeamToBeamShearPlate(scene, mainH, mainB, secH, secB, plateT, boltRows, true);
                    scene.SummaryText = FormatSummary("主次梁切角支托", plateT, boltDia, boltRows, "翼缘切角圆角+高差支托+剪力板");
                    break;

                case ConnectionType.PurlinGirtBracketPlate:
                    BuildPurlinCzLapConnection(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("檩托板/墙梁托板", plateT, boltDia, 4, "竖向托板+加劲肋+双排螺栓孔");
                    break;

                case ConnectionType.CastSteelMultiLegJoint:
                    BuildSpaceGridSphereNode(scene, Math.Max(320.0, mainH * 1.15));
                    scene.SummaryText = FormatSummary("铸钢多肢汇交", Math.Max(16.0, cfg.CastWallThicknessMm), 0, 0, $"{cfg.CastLegCount}肢渐变铸钢本体+坡口对接段");
                    break;

                case ConnectionType.ViscousDamperDoubleEarPlate:
                    BuildBraceGussetPlate(scene, mainH, mainB, secH, secB, Math.Max(18.0, cfg.DamperEarThicknessMm), angleDeg, Math.Max(4, boltRows), isBrb: true);
                    scene.SummaryText = FormatSummary("阻尼器双耳板销轴", Math.Max(18.0, cfg.DamperEarThicknessMm), (int)Math.Round(cfg.DamperPinDiameterMm), boltRows * 2, "上下双耳板+孔周补强环+销轴叉耳");
                    break;

                case ConnectionType.TubularKKJointWelded:
                    BuildTubularKTJoint(scene, Math.Max(260.0, mainH), Math.Max(130.0, secH), angleDeg, Clamp(cfg.KkLongitudinalGapMm, 25.0, 120.0));
                    scene.SummaryText = FormatSummary("圆管空间KK相贯", plateT, 0, 0, $"双平面4支管马鞍口焊+净距g2={cfg.KkTransverseGapMm:F0}mm");
                    break;

                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    BuildWebStiffenerRibDetail(scene, Math.Max(280.0, cfg.URibHeightMm), Math.Max(260.0, cfg.URibTopWidthMm), Math.Max(12.0, cfg.DeckPlateThicknessMm));
                    scene.SummaryText = FormatSummary("桥面板U肋切口", Math.Max(12.0, cfg.DeckPlateThicknessMm), 0, 0, $"闭口U肋+横隔板{cfg.URibCutoutKind}弧形切口R={cfg.URibCutoutRadiusMm:F0}mm");
                    break;

                case ConnectionType.XBraceCrossingGussetNode:
                    BuildBraceGussetPlate(scene, mainH, mainB, secH, secB, plateT, Clamp(cfg.XBraceCrossingAngleDeg, 30.0, 65.0), Math.Max(4, boltRows), isBrb: false);
                    scene.SummaryText = FormatSummary("X支撑中心过板", plateT, boltDia, Math.Max(4, boltRows * boltCols), $"上下错层过板+净距{cfg.XBraceCrossingClearanceMm:F0}mm+高强螺栓");
                    break;

                case ConnectionType.ColumnSectionTransitionSplice:
                    BuildColumnSpliceBolted(scene, mainH, mainB, plateT, boltRows);
                    scene.SummaryText = FormatSummary("柱截面转换拼接", plateT, boltDia, boltRows * 4, "过渡斜板/隔板+双面拼接板");
                    break;

                case ConnectionType.EccentricBraceLinkStiffener:
                    BuildBraceGussetPlate(scene, mainH, mainB, secH, secB, plateT, angleDeg, boltRows, isBrb: false);
                    scene.SummaryText = FormatSummary("偏心支撑耗能段", plateT, boltDia, boltRows * 2, "耗能梁段加劲肋+斜撑节点板");
                    break;

                case ConnectionType.SteelBearingPlateSupport:
                    BuildColumnBaseRigidExposed(scene, mainH, mainB, plateW, plateH, plateT * 1.4, anchorCount, withShearKey: true);
                    scene.SummaryText = FormatSummary("钢支座节点", plateT * 1.4, Math.Max(24, boltDia), anchorCount, "上下支座板+球冠/盆式芯体+锚栓");
                    break;

                // ==================== 三、梁梁/拼接/屋脊/檩条/吊车/加劲肋（10 类） ====================
                case ConnectionType.BeamToBeamShearPlate:
                    BuildBeamToBeamShearPlate(scene, mainH, mainB, secH, secB, plateT, boltRows, cfg.HasTopCope || true);
                    scene.SummaryText = FormatSummary("主次梁剪力板铰接", plateT, boltDia, boltRows, "次梁切角+竖直剪力板");
                    break;

                case ConnectionType.BeamSpliceBolted:
                    BuildBeamSpliceBolted(scene, secH, secB, plateT, boltRows);
                    scene.SummaryText = FormatSummary("钢梁螺栓拼接", plateT, boltDia, boltRows * 4, "翼缘+腹板双面拼接板");
                    break;

                case ConnectionType.BeamSpliceEndPlate:
                    BuildBeamSpliceEndPlate(scene, secH, secB, plateT, boltRows, boltCols);
                    scene.SummaryText = FormatSummary("钢梁端板拼接", plateT, boltDia, boltRows * boltCols, "对接竖直端板+水平螺栓");
                    break;

                case ConnectionType.BeamCantileverSplice:
                    BuildBeamCantileverSplice(scene, mainH, mainB, secH, secB, plateT, boltRows);
                    scene.SummaryText = FormatSummary("悬挑梁刚接", plateT, boltDia, boltRows * 2, "根部竖直端板+抗弯拼接");
                    break;

                case ConnectionType.PortalFrameRidgeEndPlate:
                    BuildPortalFrameRidgeEndPlate(scene, secH, secB, plateT, slope, boltRows, boltCols);
                    scene.SummaryText = FormatSummary("门刚屋脊端板", plateT, boltDia, boltRows * boltCols, "双坡斜梁+屋脊竖直端板");
                    break;

                case ConnectionType.PurlinCzLapConnection:
                    BuildPurlinCzLapConnection(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("C/Z檩条搭接", plateT, boltDia, 4, "竖直檩托板+双檩搭接螺栓");
                    break;

                case ConnectionType.PurlinKneeBraceConnection:
                    BuildPurlinKneeBraceConnection(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("檩条隅撑节点", plateT, boltDia, 2, "主梁+檩条+斜向角钢隅撑");
                    break;

                case ConnectionType.CraneBrakePlateConnection:
                    BuildCraneBrakePlateConnection(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("吊车梁制动板", plateT, boltDia, 6, "水平制动板+竖向加劲肋");
                    break;

                case ConnectionType.CraneRailClampStop:
                    BuildCraneRailClampStop(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("轨道压板与车挡", plateT, boltDia, 4, "吊车钢轨+压板+端部车挡");
                    break;

                case ConnectionType.WebStiffenerRibDetail:
                    BuildWebStiffenerRibDetail(scene, mainH, mainB, plateT);
                    scene.SummaryText = FormatSummary("腹板加劲肋深化", plateT, 0, 0, "成对竖向加劲肋+纵向肋");
                    break;

                // ==================== 四、柱拼接（1 类） ====================
                case ConnectionType.ColumnSpliceBolted:
                    BuildColumnSpliceBolted(scene, mainH, mainB, plateT, boltRows);
                    scene.SummaryText = FormatSummary("钢柱螺栓拼接", plateT, boltDia, boltRows * 4, "上下竖柱+翼缘/腹板拼接板");
                    break;

                // ==================== 五、支撑节点（3 类） ====================
                case ConnectionType.BraceGussetPlate:
                    BuildBraceGussetPlate(scene, mainH, mainB, secH, secB, plateT, angleDeg, boltRows, isBrb: false);
                    scene.SummaryText = FormatSummary("支撑节点板", plateT, boltDia, boltRows * 2, "斜支撑+共面竖直节点板");
                    break;

                case ConnectionType.BracePinConnection:
                    BuildBracePinConnection(scene, mainH, mainB, plateT, angleDeg);
                    scene.SummaryText = FormatSummary("支撑销轴连接", plateT, Math.Max(boltDia, 40), 1, "竖直耳板+斜撑叉耳+销轴");
                    break;

                case ConnectionType.BraceBrbConnection:
                    BuildBraceGussetPlate(scene, mainH, mainB, secH, secB, plateT, angleDeg, boltRows, isBrb: true);
                    scene.SummaryText = FormatSummary("BRB支撑节点", plateT, boltDia, boltRows * 2, "屈曲约束套筒+加厚节点板");
                    break;

                // ==================== 六、管相贯 / 网架球 / 圆管法兰（4 类） ====================
                case ConnectionType.TubularKTJointWelded:
                    BuildTubularKTJoint(scene, mainH, secH * 0.55, angleDeg, Clamp(cfg.TubularGapMm, 25.0, 120.0));
                    scene.SummaryText = FormatSummary("管相贯K/T/Y节点", plateT, 0, 0, "主管+双斜支管相贯全熔透焊");
                    break;

                case ConnectionType.TubularYXJointWelded:
                    BuildTubularYXJoint(scene, mainH, secH * 0.52, angleDeg);
                    scene.SummaryText = FormatSummary("管桁架Y/X相贯", plateT, 0, 0, "主管+对穿斜支管相贯焊");
                    break;

                case ConnectionType.SpaceGridSphereNode:
                    BuildSpaceGridSphereNode(scene, Math.Max(180.0, mainH * 0.65));
                    scene.SummaryText = FormatSummary("网架球节点", plateT, boltDia, 6, "中心球体+多向空间管杆件");
                    break;

                case ConnectionType.PipeFlangeBolted:
                    BuildPipeFlangeBolted(scene, Math.Max(160.0, mainH * 0.72), plateT, Math.Max(6, boltRows * 2));
                    scene.SummaryText = FormatSummary("圆管法兰螺栓", plateT, boltDia, Math.Max(6, boltRows * 2), "同轴圆管+双圆法兰+环向螺栓");
                    break;

                case ConnectionType.RhsDirectWeldedJoint:
                    BuildTubularKTJoint(scene, mainH, secH * 0.55, angleDeg, Clamp(cfg.TubularGapMm, 25.0, 120.0));
                    scene.SummaryText = FormatSummary("方管直接相贯焊", plateT, 0, 0, "方矩形主管+相贯支管全周坡口焊");
                    break;

                case ConnectionType.SpaceGridWeldedHollowSphere:
                    BuildSpaceGridSphereNode(scene, Clamp(cfg.SphereDiameterMm, 200.0, 600.0));
                    scene.SummaryText = FormatSummary("焊接空心球节点", cfg.SphereWallThicknessMm, 0, 0, "空心球体+加劲肋+汇交圆管");
                    break;

                case ConnectionType.SpaceGridBoltedSphere:
                    BuildSpaceGridSphereNode(scene, Clamp(cfg.SphereDiameterMm, 160.0, 450.0));
                    scene.SummaryText = FormatSummary("螺栓球网架节点", cfg.SphereWallThicknessMm, Math.Max(20, boltDia), 6, "实心螺栓球+六角套筒+锥头+高强螺栓");
                    break;

                default:
                    BuildBeamColumnEndPlate(scene, mainH, mainB, secH, secB, plateT, boltRows, boltCols, extended: true, true);
                    scene.SummaryText = FormatSummary("钢结构节点", plateT, boltDia, boltRows * boltCols, "标准装配示意");
                    break;
            }

            return scene;
        }

        /// <summary>返回全部 32 类节点的适用构件、方向要求、规范依据与禁止用法（编辑窗与节点库共用）。</summary>
        public static ConnectionUsageGuidance GetUsageGuidance(ConnectionType type)
        {
            switch (type)
            {
                // --- 柱脚与预埋（7 类） ---
                case ConnectionType.ColumnBasePlate:
                    return Guidance(type,
                        "主构件：竖向钢柱（H型钢/箱形/圆管）；次构件：混凝土基础顶面（无水平次梁）",
                        "柱轴线必须竖直向上（+Z），底板严格水平（法向 +Z），锚栓竖直向下（-Z）埋入基础",
                        "GB 50017-2017 第 12.7.2 条 / GB 51022-2015 第 10.2.12 条",
                        "严禁用于水平梁端头、斜撑或屋面斜梁连接；严禁底板竖放替代梁柱端板");

                case ConnectionType.ColumnBasePinned:
                    return Guidance(type,
                        "主构件：竖向铰接钢柱；次构件：混凝土基础顶面",
                        "柱轴线竖直（+Z），平板底板水平（法向 +Z），锚栓靠近柱弱轴对称布置并竖直向下（-Z）",
                        "GB 50017-2017 第 12.7.1 条 / GB 51022-2015 第 10.2.11 条",
                        "严禁用于水平梁或承受大弯矩的刚接柱脚，严禁擅自加焊高靴板破坏铰接假定");

                case ConnectionType.ColumnBaseShearKey:
                    return Guidance(type,
                        "主构件：竖向大剪力钢柱；次构件：带抗剪键预留槽口的混凝土基础",
                        "柱轴线竖直（+Z），底板水平（法向 +Z），抗剪键与锚栓均竖直向下（-Z）伸入基础槽口",
                        "GB 50017-2017 第 12.7.3 条",
                        "严禁用于水平梁连接；柱底剪力超过底板摩擦力时不可省略抗剪键直接由锚栓抗剪");

                case ConnectionType.ColumnBaseEmbedded:
                    return Guidance(type,
                        "主构件：多高层或重型竖向钢柱；次构件：钢筋混凝土基础或地下室顶板",
                        "钢柱竖直（+Z）深埋入基础，埋入段底端设水平承压底板（法向 +Z），柱身设水平栓钉",
                        "GB 50017-2017 第 12.7.4 条 / JGJ 99-2015 第 8.6.2 条",
                        "严禁用于水平梁端部或浅基础（埋深不足 2~3 倍柱截面高度时禁止采用）");

                case ConnectionType.ColumnBaseEncased:
                    return Guidance(type,
                        "主构件：框架竖向钢柱；次构件：基础顶面外包钢筋混凝土短柱",
                        "柱轴线竖直（+Z），钢柱底板水平（法向 +Z）并向下设锚栓（-Z），柱根外包混凝土高度不小于 2 倍柱高",
                        "JGJ 99-2015 第 8.6.3 条 / GB 50017-2017 第 12.7 节",
                        "严禁用于水平梁连接或无箍筋约束的素混凝土外包层");

                case ConnectionType.ColumnBaseSocket:
                    return Guidance(type,
                        "主构件：工业厂房竖向钢柱；次构件：预制或现浇钢筋混凝土杯口基础",
                        "柱轴线竖直（+Z）插入杯口，杯底垫板水平（法向 +Z），杯壁四周留二次细石混凝土灌浆缝",
                        "GB 50017-2017 第 12.7.5 条",
                        "严禁用于水平梁连接；杯口插入深度不足规范最小锚固深度时禁止采用");

                case ConnectionType.EmbeddedAnchorPlate:
                    return Guidance(type,
                        "主构件：混凝土基层/基础表面；次构件：后装钢柱脚、支座或设备底座",
                        "锚板紧贴混凝土面（默认水平法向 +Z），锚筋或化学/后扩底锚栓垂直锚板向混凝土内（-Z）锚固",
                        "JGJ 145-2013《混凝土结构后锚固技术规程》/ GB 50010",
                        "严禁直接替代水平梁端头拼接节点，严禁在开裂混凝土受拉区混用非抗震膨胀螺栓");

                // --- 梁柱节点（7 类） ---
                case ConnectionType.BeamColumnEndPlateMoment:
                    return Guidance(type,
                        "主构件：竖向 H 型钢柱（强轴翼缘）；次构件：水平或微坡 H 型钢梁",
                        "柱竖直（+Z），梁水平（+X），外伸端板竖直贴合柱翼缘（法向 +X），高强螺栓水平穿入",
                        "GB 50017-2017 第 12.3 节 / GB 51022-2015 / 16G519",
                        "严禁用于柱脚接地或仅承受纯轴力的支撑杆件，避免连接到柱弱轴无加劲腹板");

                case ConnectionType.BeamColumnFlushEndPlate:
                    return Guidance(type,
                        "主构件：竖向 H 型钢柱；次构件：建筑净空受限的水平 H 型钢梁",
                        "柱竖直（+Z），梁水平（+X），平齐端板竖直（法向 +X）不超出梁上下翼缘，螺栓水平布置",
                        "GB 50017-2017 第 12.3 节 / GB 51022-2015",
                        "严禁用于强抗震高延性框架塑性铰区全强刚接，严禁替代柱脚底板");

                case ConnectionType.BeamColumnWeldedBoltedMoment:
                    return Guidance(type,
                        "主构件：竖向 H 型钢柱；次构件：水平框架 H 型钢梁",
                        "柱竖直（+Z），梁水平（+X），梁翼缘与柱翼缘全熔透坡口焊，腹板竖直剪力板配水平高强螺栓",
                        "GB 50017-2017 第 12.3.3 条 / JGJ 99-2015 / 16G519",
                        "严禁用于冷弯薄壁檩条或非可焊镀锌构件，严禁省略过焊孔与柱腹板水平加劲肋");

                case ConnectionType.BeamColumnFlangePlateMoment:
                    return Guidance(type,
                        "主构件：竖向 H 型/箱形钢柱；次构件：现场全螺栓装配水平钢梁",
                        "柱竖直（+Z），梁水平（+X），上下翼缘盖板水平贴合翼缘（法向 +Z），腹板竖直剪力板配水平螺栓",
                        "GB 50017-2017 第 12.3 节 / 16G519",
                        "严禁用于翼缘宽度相差过大且未设填板的梁柱，严禁用于柱脚底板");

                case ConnectionType.BeamColumnRbsDogbone:
                    return Guidance(type,
                        "主构件：抗震框架竖向钢柱；次构件：高烈度区耗能水平 H 型钢梁",
                        "柱竖直（+Z），梁水平（+X），梁上下翼缘距柱面设定距离处对称圆弧削弱，腹板栓接+翼缘全熔透焊",
                        "GB 50011-2010 第 8.2.8 条 / GB 50017-2017 第 17.2 节",
                        "严禁用于受集中静荷载的吊车梁或非抗震次梁，严禁在削弱段翼缘开孔或施焊附件");

                case ConnectionType.BeamColumnDoubleAngleShear:
                    return Guidance(type,
                        "主构件：竖向钢柱（翼缘或腹板）；次构件：水平铰接钢梁",
                        "柱竖直（+Z），梁水平（+X），双角钢竖直夹持梁腹板并贴合柱面，螺栓分沿 X/Y 水平穿设",
                        "GB 50017-2017 第 11.4 节 / 16G519",
                        "严禁用于需要传递大弯矩的刚接框架节点，严禁用于悬挑梁根部");

                case ConnectionType.CantileverCorbelBracket:
                    return Guidance(type,
                        "主构件：竖向钢柱；次构件：吊车梁支座或悬臂外伸钢梁",
                        "柱竖直（+Z），变截面牛腿水平悬伸（+X），根部高于端部，端部配竖直连接板及柱腹板加劲肋",
                        "GB 50017-2017 第 12.3 节 / 16G519",
                        "严禁用于无柱腹板横向加劲肋的薄壁钢柱，严禁反向安装（窄端贴柱）");

                // --- 梁梁 / 拼接 / 屋脊 / 檩条 / 吊车 / 加劲肋（10 类） ---
                case ConnectionType.BeamToBeamShearPlate:
                    return Guidance(type,
                        "主构件：水平主梁（H 型钢）；次构件：正交或斜交水平次梁",
                        "主次梁均水平布置，剪力板竖直焊于主梁腹板，次梁顶翼缘按需切角（Cope），螺栓水平穿设",
                        "GB 50017-2017 第 11.4 节 / 16G519",
                        "严禁用于悬挑次梁或刚接抗弯节点，严禁未验算切角处净截面抗剪即大深度切角");

                case ConnectionType.BeamSpliceBolted:
                    return Guidance(type,
                        "主构件：左段水平 H 型钢梁；次构件：右段同轴水平 H 型钢梁",
                        "两段梁共线水平（沿 X），拼接缝居中，上下翼缘设水平双面拼接板，腹板设竖直双面拼接板",
                        "GB 50017-2017 第 12.2 节 / 16G519",
                        "严禁用于梁柱正交转角节点，严禁布置在塑性铰高弯矩区而未按等强设计");

                case ConnectionType.BeamSpliceEndPlate:
                    return Guidance(type,
                        "主构件：左段水平钢梁；次构件：右段共线水平钢梁",
                        "两段梁共线水平（沿 X），双块竖直端板（法向 +X）面对面贴合，高强螺栓水平对穿紧固",
                        "GB 50017-2017 第 12.2 节 / GB 51022-2015",
                        "严禁用于承受反复动力冲击的吊车梁拼接，严禁端板贴合面存在翘曲间隙");

                case ConnectionType.BeamCantileverSplice:
                    return Guidance(type,
                        "主构件：竖向支座柱或主梁侧面；次构件：单侧水平悬挑钢梁",
                        "悬挑梁水平外伸（+X），根部竖直端板/拼接板可靠传递负弯矩与剪力，螺栓水平穿设",
                        "GB 50017-2017 第 12.3 节 / 16G519",
                        "严禁按单剪铰接构造处理悬挑梁根部，严禁缺少受拉翼缘连续传力路径");

                case ConnectionType.PortalFrameRidgeEndPlate:
                    return Guidance(type,
                        "主构件：左侧坡屋面刚架梁；次构件：右侧对称坡屋面刚架梁",
                        "两侧刚架梁按屋面坡度向上汇交于屋脊，中央设双块竖直外伸端板（法向 +X）与水平高强螺栓",
                        "GB 51022-2015 第 10.2.6 条",
                        "严禁用于平梁-竖柱直角节点，严禁在屋脊端板下伸区漏设加劲肋");

                case ConnectionType.PurlinCzLapConnection:
                    return Guidance(type,
                        "主构件：刚架斜梁顶面与竖直檩托板；次构件：连续冷弯薄壁 C/Z 型檩条",
                        "檩条沿屋面纵向水平连续布置，在支座处相互搭接并通过竖直檩托板与水平螺栓固定",
                        "GB 51022-2015 第 9.1 节 / GB 50018",
                        "严禁用于重型热轧主梁拼接，严禁搭接长度小于规范连续梁反弯点要求");

                case ConnectionType.PurlinKneeBraceConnection:
                    return Guidance(type,
                        "主构件：刚架钢梁下翼缘；次构件：屋面檩条或墙梁及斜向角钢隅撑",
                        "主梁与檩条空间正交，斜向隅撑按 35°~55° 斜接于檩条与主梁下翼缘加劲肋之间",
                        "GB 51022-2015 第 7.1.6 条",
                        "严禁作为主要竖向承重斜撑使用，严禁直接焊于薄壁檩条无加劲卷边上");

                case ConnectionType.CraneBrakePlateConnection:
                    return Guidance(type,
                        "主构件：水平吊车梁上翼缘；次构件：侧向水平制动桁架或走道辅助梁",
                        "制动板严格水平（法向 +Z）连接吊车梁上翼缘与辅助梁，下部配竖直腹板加劲肋传递横向刹车力",
                        "GB 50017-2017 第 12.6 节 / 05G525",
                        "严禁用于轻钢屋面檩条，重级工作制吊车梁严禁仅靠单排普通螺栓连接制动板");

                case ConnectionType.CraneRailClampStop:
                    return Guidance(type,
                        "主构件：水平吊车梁上翼缘；次构件：吊车钢轨、轨道压板与端部车挡",
                        "钢轨沿吊车梁纵向水平居中敷设，两侧压板竖向螺栓紧固，梁端设竖直钢板车挡",
                        "GB 50017-2017 第 12.6 节 / 05G525",
                        "严禁将吊车钢轨直接满焊于吊车梁上翼缘，严禁在无端头加劲肋处设置车挡");

                case ConnectionType.WebStiffenerRibDetail:
                    return Guidance(type,
                        "主构件：高厚比超限或受集中荷载的焊接 H 型钢梁/柱腹板；次构件：横/纵向加劲肋板",
                        "横向加劲肋竖直垂直于腹板（法向沿梁轴），必要时加设水平纵向加劲肋，肋端切角避开主焊缝",
                        "GB 50017-2017 第 6.3 / 6.4 节",
                        "严禁用于替代梁柱抗弯连接板，严禁加劲肋焊缝与翼缘腹板角焊缝三向重叠交叉");

                // --- 柱拼接（1 类） ---
                case ConnectionType.ColumnSpliceBolted:
                    return Guidance(type,
                        "主构件：下节竖向 H 型/箱形钢柱；次构件：上节同轴竖向钢柱",
                        "上下柱同轴竖直（+Z），翼缘与腹板外侧设竖直双面拼接板与水平高强螺栓，变截面处加设填板",
                        "GB 50017-2017 第 12.2 节 / 16G519",
                        "严禁用于水平梁拼接或柱脚基础锚固，严禁拼接位置落在楼面梁柱核心区");

                // --- 支撑节点（3 类） ---
                case ConnectionType.BraceGussetPlate:
                    return Guidance(type,
                        "主构件：竖柱与水平框架梁交角；次构件：斜向中心支撑（H 型/角钢/方管）",
                        "节点板竖直共面于支撑平面（法向 +Y），斜撑轴线、梁轴线与柱轴线应尽量汇交于同一点",
                        "GB 50017-2017 第 12.4 节 / 16G519",
                        "严禁用于柱脚底板或受纯弯的梁柱刚接，严禁斜撑偏心过大而未计入附加弯矩");

                case ConnectionType.BracePinConnection:
                    return Guidance(type,
                        "主构件：支座耳板/节点板；次构件：拉杆、张弦梁或大跨度铰接斜支撑",
                        "耳板竖直共面于杆件受力平面，销轴水平垂直穿过耳板与斜撑叉耳孔，确保轴心受拉/压转动自由",
                        "GB 50017-2017 第 11.4.4 条",
                        "严禁用于需要传递节点弯矩的刚接框架，严禁销轴孔间隙超标或无轴向防脱挡板");

                case ConnectionType.BraceBrbConnection:
                    return Guidance(type,
                        "主构件：框架竖柱与水平梁交角；次构件：屈曲约束支撑（BRB）斜杆",
                        "加厚竖直节点板（法向 +Y）带自由边加劲肋，斜向 BRB 连接段与节点板共面对中并通过双面螺栓拼接",
                        "GB 50011-2010 / JGJ 99-2015 / JGJ 297",
                        "严禁用于普通非耗能水平次梁，严禁忽略节点板自由边防屈曲加劲肋");

                // --- 管相贯 / 网架球 / 法兰（4 类） ---
                case ConnectionType.TubularKTJointWelded:
                    return Guidance(type,
                        "主构件：圆管（CHS）或方管（RHS）桁架弦杆；次构件：同平面相交 K/T/Y 型支管腹杆",
                        "主管贯通连续，斜向支管端头相贯线切割后直接焊于主管壁，K 型节点保留规定间隙 g 或搭接率",
                        "GB 50017-2017 第 13 章",
                        "严禁用于开口 H 型钢梁柱连接，严禁支管径厚比或夹角超出规范有效范围直接相贯");

                case ConnectionType.TubularYXJointWelded:
                    return Guidance(type,
                        "主构件：管桁架主管；次构件：单侧 Y 型或双侧对穿 X 型圆管/方管支管",
                        "主管沿主轴连续，支管按夹角斜交于主管两侧并沿相贯线全周坡口焊接",
                        "GB 50017-2017 第 13.3 节",
                        "严禁用于 H 型钢或槽钢构件，严禁主管径厚比过大未设内加劲环即承受大集中径向压力");

                case ConnectionType.SpaceGridSphereNode:
                    return Guidance(type,
                        "主构件：网架中心螺栓球或焊接空心球；次构件：多向空间汇交圆管杆件",
                        "所有空间汇交杆件轴线必须精确交于球心，螺栓球通过锥头/套筒/高强螺栓拧入，空心球全熔透焊",
                        "JGJ 7-2010《空间网格结构技术规程》第 5.2 / 5.3 节",
                        "严禁用于平面框架梁柱抗弯节点，严禁杆件偏离球心造成附加弯矩或相邻套筒碰撞");

                case ConnectionType.PipeFlangeBolted:
                    return Guidance(type,
                        "主构件：同轴圆钢管（塔桅/桁架主管）；次构件：对接圆钢管段",
                        "两段圆管共轴对接，双块竖直圆形法兰盘（法向沿管轴）贴合，环向均布高强螺栓平行管轴穿设",
                        "GB 50017-2017 第 12.2 节 / JGJ 82-2011",
                        "严禁用于开口 H 型钢截面拼接，严禁未设法兰径向加劲肋时用于大弯矩受拉薄壁法兰");

                case ConnectionType.BoxColumnThroughDiaphragm:
                    return Guidance(type, "主构件：箱形截面钢柱；次构件：水平 H 型钢梁",
                        "柱在梁翼缘标高断开，贯通隔板水平外伸 ≥25mm 与梁翼缘全熔透对接，腹板设竖直剪力板高强螺栓",
                        "16G519 / JGJ 99-2015 / GB 50017-2017",
                        "严禁用于开口 H 型钢柱，严禁隔板厚度小于梁翼缘厚度或外伸不足");

                case ConnectionType.BoxColumnInternalDiaphragmESW:
                    return Guidance(type, "主构件：连续箱形钢柱；次构件：水平 H 型钢梁",
                        "箱柱连续贯通，内部对应梁上下翼缘设水平内隔板（留电渣焊孔），梁翼缘与柱壁全熔透对接焊",
                        "16G519 / JGJ 99-2015",
                        "严禁漏留电渣焊孔及引弧衬板，严禁用于壁厚过薄无法满足焊透的冷弯薄壁管");

                case ConnectionType.BeamColumnWeakAxisMoment:
                    return Guidance(type, "主构件：H 型钢柱（弱轴侧）；次构件：水平 H 型钢梁",
                        "柱翼缘间水平加劲肋伸出柱翼缘 ≥50mm 与梁翼缘对接全熔透焊，腹板双/单剪力板高强螺栓连接",
                        "16G519 / GB 50017-2017 第 12 章",
                        "严禁直接将梁翼缘焊于未加劲的 H 柱薄腹板上造成局部屈曲");

                case ConnectionType.BeamColumnHaunchedMoment:
                    return Guidance(type, "主构件：竖向 H/箱形钢柱；次构件：水平/斜向框架梁",
                        "梁端上/下/双侧设置楔形腋板增大塑性铰外移承载力，端板竖直与柱翼缘高强螺栓连接",
                        "16G519 / GB 50011-2010 第 8 章",
                        "严禁在腋板根部省略柱腹板水平加劲肋，严禁加腋坡度过陡导致应力集中");

                case ConnectionType.BeamWebOpeningReinforced:
                    return Guidance(type, "主构件：开洞 H 型钢梁；次构件：环形/纵横向补强板及套管",
                        "洞口中心距梁端不小于梁高，洞高不大于 0.5h，洞周焊补强环板或上下水平加劲肋",
                        "GB 50017-2017 第 6.5 节 / 16G519",
                        "严禁在梁端塑性铰区或集中荷载处无补强直接大面积开洞");

                case ConnectionType.CfstColumnRingPlate:
                    return Guidance(type, "主构件：圆/方钢管混凝土柱；次构件：水平 H 型钢梁",
                        "柱外设水平外加强环板（或内环板/穿心牛腿），环板与梁翼缘全熔透焊，腹板螺栓连接",
                        "GB 50017-2017 第 14 章 / 16G519",
                        "严禁将大跨框架梁翼缘直接点焊于无环板加强的薄壁钢管壁");

                case ConnectionType.ColumnSectionTransitionSplice:
                    return Guidance(type, "主构件：下节箱形/大截面柱；次构件：上节 H/十字/变截面柱",
                        "上下柱同轴对接，设过渡隔板与斜坡过渡板及双面高强螺栓拼接板，避免截面突变",
                        "16G519 / GB 50017-2017 第 12.2 节",
                        "严禁截面突变处不设过渡板或隔板直接错台对接");

                case ConnectionType.RhsDirectWeldedJoint:
                    return Guidance(type, "主构件：方/矩形钢管弦杆；次构件：方/矩形钢管腹杆",
                        "支管按 T/Y/K/X 角度相贯切割并留规定间隙或搭接率，全周坡口焊接于主管壁",
                        "GB 50017-2017 第 13.3 节",
                        "严禁支管与主管宽度比或主管宽厚比超限而未加贴板直接相贯");

                case ConnectionType.SpaceGridWeldedHollowSphere:
                    return Guidance(type, "主构件：焊接空心球；次构件：多向汇交圆管杆件",
                        "所有汇交钢管轴线交于球心，管端坡口全熔透焊于空心球表面，大直径球内设加劲肋",
                        "JGJ 7-2010 第 5.3 节",
                        "严禁管壁与球壁厚度比过大或未设内肋承受大集中压力");

                case ConnectionType.SpaceGridBoltedSphere:
                    return Guidance(type, "主构件：螺栓球；次构件：圆管+锥头/封板+六角套筒+高强螺栓",
                        "高强螺栓穿过锥头并经六角套筒拧入螺栓球螺孔，销钉锁紧防松",
                        "JGJ 7-2010 第 5.2 节",
                        "严禁螺栓拧入深度不足 1.1d 或相邻套筒相互碰撞");

                case ConnectionType.BeamToBeamCopeSupport:
                    return Guidance(type, "主构件：水平主梁；次构件：平顶切角次梁或高差支托梁",
                        "次梁上/下翼缘切角处做圆弧过渡减小应力集中，高差处设支托板+加劲肋+螺栓",
                        "16G519 / GB 50017-2017",
                        "严禁切角直角尖角切割，严禁长切角未做腹板局部稳定验算");

                case ConnectionType.EccentricBraceLinkStiffener:
                    return Guidance(type, "主构件：偏心支撑耗能梁段；次构件：斜向支撑与节点板",
                        "耗能梁段腹板按间距设双侧竖向加劲肋，斜撑通过加劲节点板与梁段连接",
                        "GB 50011-2010 / 16G519 / 23G518-1",
                        "严禁省略耗能梁段腹板加劲肋导致提前剪切屈曲");

                case ConnectionType.SteelBearingPlateSupport:
                    return Guidance(type, "主构件：桥梁/大跨桁架支座墩柱；次构件：支座垫石与锚栓",
                        "上下支座板水平对中，中间设置弧形/球冠/橡胶盆承压芯体与限位锚栓",
                        "GB 50017-2017 第 12.6 节 / JTG D64",
                        "严禁支座承压面未刨平或无抗剪限位构造");

                case ConnectionType.PurlinGirtBracketPlate:
                    return Guidance(type, "主构件：刚架斜梁/边柱；次构件：C/Z 型冷弯檩条或墙梁",
                        "竖直檩托板（带或不带加劲肋）焊于主梁顶面/柱外侧，双排螺栓固定檩条腹板",
                        "23G518-1 / GB 51022-2015",
                        "严禁单螺栓固定大跨连续檩条，严禁漏设斜拉条安装孔");

                case ConnectionType.CastSteelMultiLegJoint:
                    return Guidance(type, "主构件：大跨空间结构汇交中心；次构件：2~8 肢圆钢管杆件",
                        "铸钢汇交本体采用大圆弧渐变过渡，各肢端口留等壁厚无缝钢管坡口对接段全熔透焊",
                        "JGJ 7-2010 / 《钢结构连接节点设计手册》（第四版）",
                        "严禁汇交肢数超出 2~8 肢或倒角过渡半径过小引发铸造缺陷与应力集中");

                case ConnectionType.ViscousDamperDoubleEarPlate:
                    return Guidance(type, "主构件：结构支座端板/梁柱节点；次构件：粘滞阻尼器叉耳与销轴",
                        "上下双耳板贴焊孔周补强环板，销轴配两端挡板与阻尼器叉耳铰接并满足 0.5~1.0mm 配合间隙",
                        "JGJ 297-2013 / GB 50017-2017 第 12.5 节",
                        "严禁端距 a<1.35d0、边距 c<1.0d0 或销轴间隙超出 0.5~1.0mm 导致冲击松动");

                case ConnectionType.TubularKKJointWelded:
                    return Guidance(type, "主构件：空间桁架圆钢管主管；次构件：双平面 4 根斜向圆管支管",
                        "两平面支管端面按马鞍形空间相贯线切割并全周坡口焊接于主管，主管设环向加劲环板",
                        "GB 50017-2017 第 13.2 节",
                        "严禁两平面支管横向净距 g2<20mm 或面内夹角 θ<30° 导致无法施焊与焊缝叠加开裂");

                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    return Guidance(type, "主构件：正交异性钢桥面顶板与闭口 U 肋；次构件：带弧形切口横隔板",
                        "横隔板在 U 肋底角处开设 R=25~35mm 苹果形或钥匙孔形弧形切口释放焊接残余应力",
                        "JTG D64-2015 第 7 章 / TB 10091-2017",
                        "严禁切口弧形半径超出 25~35mm 范围或尖角切割引发疲劳裂纹");

                case ConnectionType.XBraceCrossingGussetNode:
                    return Guidance(type, "主构件：贯通斜撑；次构件：交叉断开斜撑与上下错层中心过板",
                        "交叉中心设置上下错层两块过板并保持规定净距，采用高强螺栓组与填板可靠传力",
                        "GB 50017-2017 / 16G519",
                        "严禁上下过板净距不足导致安装干涉或单螺栓连接交叉斜撑");

                default:
                    return Guidance(type,
                        "主构件：钢结构主受力构件；次构件：相连次构件",
                        "按三维装配局部坐标系对齐主/次构件轴线与连接板法向",
                        "GB 50017-2017《钢结构设计标准》",
                        "严禁脱离构件截面与受力性质随意套用非匹配节点类型");
            }
        }

        private static ConnectionUsageGuidance Guidance(
            ConnectionType type, string members, string orientation, string code, string forbidden)
        {
            return new ConnectionUsageGuidance
            {
                Type = type,
                ApplicableMembers = members,
                OrientationRule = orientation,
                CodeBasis = code,
                ForbiddenUsage = forbidden
            };
        }

        private static string FormatSummary(string name, double plateT, int boltDia, int boltCount, string feature)
        {
            if (boltDia > 0 && boltCount > 0)
                return string.Format(CultureInfo.InvariantCulture, "{0} | 板厚 t={1:F0}mm | {2}×M{3} | {4}", name, plateT, boltCount, boltDia, feature);
            return string.Format(CultureInfo.InvariantCulture, "{0} | 板厚 t={1:F0}mm | {2}", name, plateT, feature);
        }

        // =========================================================================
        // 一、柱脚与预埋锚固（7 类）：底板水平法向 +Z，柱沿 +Z，锚栓沿 -Z
        // =========================================================================

        private static void BuildColumnBaseRigidExposed(
            ConnectionSchematicScene s, double colH, double colB, double pW, double pH, double pT, int anchorCount, bool withShearKey)
        {
            double bw = Math.Max(colB + 180.0, Math.Min(pW, 760.0));
            double bd = Math.Max(colH + 180.0, Math.Min(pH, 760.0));
            double colLen = Math.Max(480.0, colH * 1.6);

            // 基础混凝土轮廓（Z=-260..0）
            AddBoxWire(s, -bw * 0.72, -bd * 0.72, -260.0, bw * 1.44, bd * 1.44, 260.0, SchematicRole.Axis, dashed: true);
            // 水平底板（Z=0..pT，法向 +Z）
            AddHorizontalPlate(s, -bw * 0.5, -bd * 0.5, 0.0, bw, bd, pT, SchematicRole.Plate);
            // 竖向 H 型钢柱（Z=pT..pT+colLen）
            AddVerticalHColumn(s, 0.0, 0.0, pT, pT + colLen, colH, colB, SchematicRole.MainMember);

            // 四周加劲肋板（竖直面）
            double ribH = Math.Min(200.0, colLen * 0.36);
            AddVerticalQuadX(s, -colB * 0.5, -bd * 0.45, pT, -colH * 0.5, pT + ribH, SchematicRole.Stiffener);
            AddVerticalQuadX(s, colB * 0.5, -bd * 0.45, pT, -colH * 0.5, pT + ribH, SchematicRole.Stiffener);
            AddVerticalQuadX(s, -colB * 0.5, colH * 0.5, pT, bd * 0.45, pT + ribH, SchematicRole.Stiffener);
            AddVerticalQuadX(s, colB * 0.5, colH * 0.5, pT, bd * 0.45, pT + ribH, SchematicRole.Stiffener);

            // 竖向锚栓（沿 -Z 深入基础，顶部出露螺母段）
            AddAnchorBoltsGrid(s, bw * 0.38, bd * 0.38, anchorCount, pT + 45.0, -230.0);

            if (withShearKey)
            {
                // 底板下方十字抗剪键（沿 -Z）
                AddVerticalQuadY(s, -colH * 0.28, colH * 0.28, 0.0, -160.0, 0.0, SchematicRole.Stiffener);
                AddVerticalQuadX(s, 0.0, -colB * 0.28, -160.0, colB * 0.28, 0.0, SchematicRole.Stiffener);
            }
        }

        private static void BuildColumnBasePinned(
            ConnectionSchematicScene s, double colH, double colB, double pW, double pH, double pT, int anchorCount)
        {
            double bw = Math.Max(colB + 120.0, Math.Min(pW, 600.0));
            double bd = Math.Max(colH + 120.0, Math.Min(pH, 600.0));
            double colLen = Math.Max(460.0, colH * 1.5);

            AddBoxWire(s, -bw * 0.70, -bd * 0.70, -220.0, bw * 1.40, bd * 1.40, 220.0, SchematicRole.Axis, dashed: true);
            AddHorizontalPlate(s, -bw * 0.5, -bd * 0.5, 0.0, bw, bd, pT, SchematicRole.Plate);
            AddVerticalHColumn(s, 0.0, 0.0, pT, pT + colLen, colH, colB, SchematicRole.MainMember);
            // 铰接柱脚：锚栓贴近柱腹板弱轴对称布置（无靴板）
            double ax = Math.Max(colB * 0.28, 55.0);
            double ay = anchorCount >= 4 ? colH * 0.22 : 0.0;
            if (anchorCount <= 2)
            {
                AddSegment(s, new SchematicPoint3(-ax, 0.0, pT + 40.0), new SchematicPoint3(-ax, 0.0, -200.0), SchematicRole.Bolt, false, 1.8);
                AddSegment(s, new SchematicPoint3(ax, 0.0, pT + 40.0), new SchematicPoint3(ax, 0.0, -200.0), SchematicRole.Bolt, false, 1.8);
            }
            else
            {
                AddAnchorBoltsGrid(s, ax, ay, 4, pT + 40.0, -200.0);
            }
        }

        private static void BuildColumnBaseEmbedded(
            ConnectionSchematicScene s, double colH, double colB, double pW, double pH, double pT, double embedDepth)
        {
            double he = Clamp(embedDepth * 0.55, 280.0, 520.0);
            double bw = Math.Max(colB + 140.0, 420.0);
            double bd = Math.Max(colH + 140.0, 420.0);

            // 混凝土基础外框（Z=-he..0）
            AddBoxWire(s, -bw * 0.85, -bd * 0.85, -he - 60.0, bw * 1.70, bd * 1.70, he + 60.0, SchematicRole.Axis, dashed: true);
            AddHorizontalPlate(s, -bw * 0.85, -bd * 0.85, 0.0, bw * 1.70, bd * 1.70, 4.0, SchematicRole.Axis);
            // 埋入底端水平底板（Z=-he）
            AddHorizontalPlate(s, -bw * 0.5, -bd * 0.5, -he, bw, bd, pT, SchematicRole.Plate);
            // 竖向钢柱贯穿基础（Z=-he+pT .. +420）
            AddVerticalHColumn(s, 0.0, 0.0, -he + pT, 420.0, colH, colB, SchematicRole.MainMember);
            // 埋入段栓钉与底部构造锚栓
            AddAnchorBoltsGrid(s, bw * 0.36, bd * 0.36, 4, -he + pT + 30.0, -he - 90.0);
            for (int i = 0; i < 3; i++)
            {
                double z = -he * 0.25 - i * (he * 0.25);
                AddSegment(s, new SchematicPoint3(-colB * 0.5, 0.0, z), new SchematicPoint3(-colB * 0.5 - 65.0, 0.0, z), SchematicRole.Bolt, false, 1.3);
                AddSegment(s, new SchematicPoint3(colB * 0.5, 0.0, z), new SchematicPoint3(colB * 0.5 + 65.0, 0.0, z), SchematicRole.Bolt, false, 1.3);
            }
        }

        private static void BuildColumnBaseEncased(
            ConnectionSchematicScene s, double colH, double colB, double pW, double pH, double pT, int anchorCount)
        {
            double bw = Math.Max(colB + 180.0, 460.0);
            double bd = Math.Max(colH + 180.0, 460.0);
            double encaseH = Math.Max(320.0, colH * 1.15);

            // 外包混凝土短柱套筒（Z=0..encaseH）
            AddBoxWire(s, -bw * 0.62, -bd * 0.62, 0.0, bw * 1.24, bd * 1.24, encaseH, SchematicRole.SecondaryMember, dashed: true);
            // 水平钢柱底板（Z=0）
            AddHorizontalPlate(s, -bw * 0.5, -bd * 0.5, 0.0, bw, bd, pT, SchematicRole.Plate);
            // 竖向钢柱（Z=pT..encaseH+340）
            AddVerticalHColumn(s, 0.0, 0.0, pT, encaseH + 340.0, colH, colB, SchematicRole.MainMember);
            // 竖向锚栓（-Z）
            AddAnchorBoltsGrid(s, bw * 0.38, bd * 0.38, anchorCount, pT + 40.0, -190.0);
        }

        private static void BuildColumnBaseSocket(
            ConnectionSchematicScene s, double colH, double colB, double pW, double pH, double pT)
        {
            double sockW = colB + 260.0;
            double sockD = colH + 260.0;
            double sockH = Math.Max(340.0, colH * 1.1);

            // 预制混凝土杯口外框与内壁
            AddBoxWire(s, -sockW * 0.68, -sockD * 0.68, -sockH, sockW * 1.36, sockD * 1.36, sockH, SchematicRole.SecondaryMember, dashed: false);
            AddBoxWire(s, -sockW * 0.45, -sockD * 0.45, -sockH + 60.0, sockW * 0.90, sockD * 0.90, sockH - 60.0, SchematicRole.Axis, dashed: true);
            // 杯底水平承压垫板
            AddHorizontalPlate(s, -sockW * 0.40, -sockD * 0.40, -sockH + 60.0, sockW * 0.80, sockD * 0.80, pT, SchematicRole.Plate);
            // 竖向钢柱插入杯口并向上延伸
            AddVerticalHColumn(s, 0.0, 0.0, -sockH + 60.0 + pT, 380.0, colH, colB, SchematicRole.MainMember);
            // 竖向临时固定定位螺栓
            AddAnchorBoltsGrid(s, sockW * 0.30, sockD * 0.30, 4, -sockH + 60.0 + pT + 35.0, -sockH - 40.0);
        }

        private static void BuildEmbeddedAnchorPlate(
            ConnectionSchematicScene s, double pW, double pH, double pT, int anchorCount)
        {
            double bw = Clamp(pW, 240.0, 620.0);
            double bd = Clamp(pH, 240.0, 620.0);

            // 混凝土基层体块
            AddBoxWire(s, -bw * 0.72, -bd * 0.72, -260.0, bw * 1.44, bd * 1.44, 260.0, SchematicRole.Axis, dashed: true);
            // 水平预埋钢板（Z=0..pT，法向 +Z）
            AddHorizontalPlate(s, -bw * 0.5, -bd * 0.5, 0.0, bw, bd, pT, SchematicRole.Plate);
            // 竖向后扩底/直锚筋（-Z）
            AddAnchorBoltsGrid(s, bw * 0.35, bd * 0.35, Math.Max(4, anchorCount), pT + 25.0, -230.0);
            // 顶部短立柱/连接耳板示意（+Z）
            AddVerticalQuadY(s, -bw * 0.22, bw * 0.22, 0.0, pT, pT + 140.0, SchematicRole.MainMember);
            AddSegment(s, new SchematicPoint3(0.0, 0.0, pT), new SchematicPoint3(0.0, 0.0, pT + 180.0), SchematicRole.MainMember, false, 1.8);
        }

        // =========================================================================
        // 二、梁柱节点（7 类）：竖柱 +Z，横梁 +X，竖直端板法向 +X，水平螺栓
        // =========================================================================

        private static void BuildBeamColumnEndPlate(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double pT, int boltRows, int boltCols, bool extended, bool hasColStiff)
        {
            double colLen = Math.Max(780.0, beamH * 2.1);
            double beamLen = Math.Max(520.0, beamH * 1.45);
            double colFaceX = colH * 0.5;
            double epExt = extended ? Math.Max(85.0, beamH * 0.22) : 12.0;
            double epH = beamH + 2.0 * epExt;
            double epW = Math.Max(beamB + 36.0, colB * 0.88);

            // 1. 竖向 H 型钢柱（沿 Z）
            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            // 2. 竖直端板（法向 +X）
            AddVerticalPlateX(s, colFaceX, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);
            // 3. 水平 H 型钢梁（沿 +X）
            AddHorizontalHBeamX(s, colFaceX + pT, colFaceX + pT + beamLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);
            // 4. 水平高强螺栓群（沿 X 穿过柱翼缘与端板）
            int rows = Math.Max(2, boltRows);
            int cols = Math.Max(2, Math.Min(boltCols, 2));
            double gy = Math.Min(epW * 0.34, beamB * 0.42);
            for (int r = 0; r < rows; r++)
            {
                double t = rows == 1 ? 0.5 : (double)r / (rows - 1);
                double z = -epH * 0.40 + t * (epH * 0.80);
                for (int c = 0; c < cols; c++)
                {
                    double y = cols == 1 ? 0.0 : (c == 0 ? -gy : gy);
                    AddSegment(s, new SchematicPoint3(colFaceX - 42.0, y, z), new SchematicPoint3(colFaceX + pT + 42.0, y, z), SchematicRole.Bolt, false, 1.8);
                }
            }
            // 5. 柱腹板水平加劲肋 & 外伸端板三角加劲肋
            if (hasColStiff)
            {
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, -beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
            }
            if (extended)
            {
                AddTriangleXZ(s, colFaceX + pT, beamH * 0.5, colFaceX + pT + 90.0, beamH * 0.5, colFaceX + pT, epH * 0.5, 0.0, SchematicRole.Stiffener);
                AddTriangleXZ(s, colFaceX + pT, -beamH * 0.5, colFaceX + pT + 90.0, -beamH * 0.5, colFaceX + pT, -epH * 0.5, 0.0, SchematicRole.Stiffener);
            }
        }

        private static void BuildBeamColumnWeldedBolted(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double pT, int boltRows, bool hasColStiff)
        {
            double colLen = Math.Max(760.0, beamH * 2.0);
            double beamLen = Math.Max(520.0, beamH * 1.4);
            double colFaceX = colH * 0.5;

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, colFaceX, colFaceX + beamLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);

            // 翼缘全熔透焊缝（上下翼缘与柱翼缘交线）
            AddSegment(s, new SchematicPoint3(colFaceX, -beamB * 0.5, beamH * 0.5), new SchematicPoint3(colFaceX, beamB * 0.5, beamH * 0.5), SchematicRole.Weld, false, 2.6);
            AddSegment(s, new SchematicPoint3(colFaceX, -beamB * 0.5, -beamH * 0.5), new SchematicPoint3(colFaceX, beamB * 0.5, -beamH * 0.5), SchematicRole.Weld, false, 2.6);

            // 腹板竖直剪力板（法向 +Y）
            double spW = 120.0;
            double spH = beamH * 0.68;
            AddVerticalPlateY(s, colFaceX, 10.0, -spH * 0.5, spW, pT, spH, SchematicRole.Plate);

            // 腹板水平高强螺栓（沿 Y 穿过剪力板与梁腹板）
            int rows = ClampInt(boltRows, 3, 6);
            for (int i = 0; i < rows; i++)
            {
                double t = rows == 1 ? 0.5 : (double)i / (rows - 1);
                double z = -spH * 0.38 + t * (spH * 0.76);
                AddSegment(s, new SchematicPoint3(colFaceX + spW * 0.55, -35.0, z), new SchematicPoint3(colFaceX + spW * 0.55, 35.0 + pT, z), SchematicRole.Bolt, false, 1.8);
            }

            if (hasColStiff)
            {
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, -beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
            }
        }

        private static void BuildBeamColumnFlangePlate(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double pT, int boltRows, bool hasColStiff)
        {
            double colLen = Math.Max(760.0, beamH * 2.0);
            double beamLen = Math.Max(540.0, beamH * 1.45);
            double colFaceX = colH * 0.5;
            double fpLen = 220.0;

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, colFaceX + 12.0, colFaceX + beamLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);

            // 上下水平翼缘连接盖板（法向 +Z）
            AddHorizontalPlate(s, colFaceX, -beamB * 0.46, beamH * 0.5 + 2.0, fpLen, beamB * 0.92, pT, SchematicRole.Plate);
            AddHorizontalPlate(s, colFaceX, -beamB * 0.46, -beamH * 0.5 - pT - 2.0, fpLen, beamB * 0.92, pT, SchematicRole.Plate);

            // 竖直腹板剪力板（法向 +Y）
            double spH = beamH * 0.65;
            AddVerticalPlateY(s, colFaceX, 10.0, -spH * 0.5, 130.0, pT, spH, SchematicRole.Plate);

            // 翼缘竖向螺栓 + 腹板水平螺栓
            for (int i = 0; i < 3; i++)
            {
                double x = colFaceX + 45.0 + i * 65.0;
                AddSegment(s, new SchematicPoint3(x, -beamB * 0.28, beamH * 0.5 - 24.0), new SchematicPoint3(x, -beamB * 0.28, beamH * 0.5 + pT + 26.0), SchematicRole.Bolt, false, 1.6);
                AddSegment(s, new SchematicPoint3(x, beamB * 0.28, beamH * 0.5 - 24.0), new SchematicPoint3(x, beamB * 0.28, beamH * 0.5 + pT + 26.0), SchematicRole.Bolt, false, 1.6);
            }
            int rows = ClampInt(boltRows, 3, 5);
            for (int i = 0; i < rows; i++)
            {
                double t = (double)i / (rows - 1);
                double z = -spH * 0.36 + t * (spH * 0.72);
                AddSegment(s, new SchematicPoint3(colFaceX + 75.0, -32.0, z), new SchematicPoint3(colFaceX + 75.0, 32.0 + pT, z), SchematicRole.Bolt, false, 1.7);
            }
            if (hasColStiff)
            {
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
                AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, -beamH * 0.5 - 6.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
            }
        }

        private static void BuildBeamColumnRbsDogbone(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double pT, int boltRows, bool hasColStiff)
        {
            BuildBeamColumnWeldedBolted(s, colH, colB, beamH, beamB, pT, boltRows, hasColStiff);
            // 在梁翼缘距柱面处增加狗骨削弱段轮廓线（突出抗震耗能削弱特征）
            double x0 = colH * 0.5 + 140.0;
            double xMid = x0 + 110.0;
            double x1 = x0 + 220.0;
            double cutY = beamB * 0.24;
            foreach (double zSign in new[] { 1.0, -1.0 })
            {
                double z = zSign * beamH * 0.5;
                foreach (double ySign in new[] { 1.0, -1.0 })
                {
                    double yOut = ySign * beamB * 0.5;
                    double yIn = ySign * (beamB * 0.5 - cutY);
                    AddSegment(s, new SchematicPoint3(x0, yOut, z), new SchematicPoint3(xMid, yIn, z), SchematicRole.Weld, false, 2.0);
                    AddSegment(s, new SchematicPoint3(xMid, yIn, z), new SchematicPoint3(x1, yOut, z), SchematicRole.Weld, false, 2.0);
                }
            }
        }

        private static void BuildBeamColumnDoubleAngle(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double legMm, int boltRows)
        {
            double colLen = Math.Max(740.0, beamH * 2.0);
            double beamLen = Math.Max(500.0, beamH * 1.4);
            double colFaceX = colH * 0.5;
            double angH = beamH * 0.68;

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, colFaceX + 12.0, colFaceX + beamLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);

            // 两侧竖直双角钢（柱侧翼肢法向 +X，梁侧翼肢法向 ±Y）
            AddVerticalPlateX(s, colFaceX, -legMm - 8.0, -angH * 0.5, 12.0, legMm, angH, SchematicRole.Plate);
            AddVerticalPlateX(s, colFaceX, 8.0, -angH * 0.5, 12.0, legMm, angH, SchematicRole.Plate);
            AddVerticalPlateY(s, colFaceX, -18.0, -angH * 0.5, legMm, 12.0, angH, SchematicRole.Plate);
            AddVerticalPlateY(s, colFaceX, 8.0, -angH * 0.5, legMm, 12.0, angH, SchematicRole.Plate);

            int rows = ClampInt(boltRows, 3, 6);
            for (int i = 0; i < rows; i++)
            {
                double t = (double)i / (rows - 1);
                double z = -angH * 0.36 + t * (angH * 0.72);
                // 沿 X 穿柱翼缘螺栓
                AddSegment(s, new SchematicPoint3(colFaceX - 30.0, -legMm * 0.55, z), new SchematicPoint3(colFaceX + 35.0, -legMm * 0.55, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(colFaceX - 30.0, legMm * 0.55, z), new SchematicPoint3(colFaceX + 35.0, legMm * 0.55, z), SchematicRole.Bolt, false, 1.7);
                // 沿 Y 穿梁腹板螺栓
                AddSegment(s, new SchematicPoint3(colFaceX + legMm * 0.58, -36.0, z), new SchematicPoint3(colFaceX + legMm * 0.58, 36.0, z), SchematicRole.Bolt, false, 1.7);
            }
        }

        private static void BuildCantileverCorbelBracket(
            ConnectionSchematicScene s, double colH, double colB, double corbelLen,
            double rootDepth, double tipDepth, double pT, int boltRows)
        {
            double colLen = Math.Max(820.0, rootDepth * 1.9);
            double colFaceX = colH * 0.5;
            double xTip = colFaceX + corbelLen;
            double zTop = rootDepth * 0.5;
            double zBotRoot = -rootDepth * 0.5;
            double zBotTip = zTop - tipDepth;

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            // 变截面悬臂牛腿（顶水平、底斜升）
            AddHorizontalPlate(s, colFaceX, -colB * 0.42, zTop - 14.0, corbelLen, colB * 0.84, 14.0, SchematicRole.SecondaryMember);
            AddQuad3D(s,
                new SchematicPoint3(colFaceX, 0.0, zTop),
                new SchematicPoint3(xTip, 0.0, zTop),
                new SchematicPoint3(xTip, 0.0, zBotTip),
                new SchematicPoint3(colFaceX, 0.0, zBotRoot),
                0.0, 1.0, 0.0, SchematicRole.SecondaryMember);
            AddSegment(s, new SchematicPoint3(colFaceX, -colB * 0.42, zBotRoot), new SchematicPoint3(xTip, -colB * 0.42, zBotTip), SchematicRole.SecondaryMember, false, 1.8);
            AddSegment(s, new SchematicPoint3(colFaceX, colB * 0.42, zBotRoot), new SchematicPoint3(xTip, colB * 0.42, zBotTip), SchematicRole.SecondaryMember, false, 1.8);

            // 端部竖直连接端板（法向 +X）与水平螺栓
            AddVerticalPlateX(s, xTip, -colB * 0.45, zBotTip - 10.0, pT, colB * 0.90, tipDepth + 20.0, SchematicRole.Plate);
            int rows = ClampInt(boltRows, 2, 4);
            for (int i = 0; i < rows; i++)
            {
                double t = rows == 1 ? 0.5 : (double)i / (rows - 1);
                double z = zBotTip + 30.0 + t * (tipDepth - 60.0);
                AddSegment(s, new SchematicPoint3(xTip - 28.0, -colB * 0.25, z), new SchematicPoint3(xTip + pT + 38.0, -colB * 0.25, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(xTip - 28.0, colB * 0.25, z), new SchematicPoint3(xTip + pT + 38.0, colB * 0.25, z), SchematicRole.Bolt, false, 1.7);
            }
            // 柱腹板加劲肋
            AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, zTop - 12.0, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
            AddHorizontalPlate(s, -colH * 0.46, -colB * 0.45, zBotRoot, colH * 0.92, colB * 0.90, 12.0, SchematicRole.Stiffener);
        }

        // =========================================================================
        // 三、梁梁 / 拼接 / 屋脊 / 檩条 / 吊车 / 加劲肋（10 类）
        // =========================================================================

        private static void BuildBeamToBeamShearPlate(
            ConnectionSchematicScene s, double mainH, double mainB, double secH, double secB,
            double pT, int boltRows, bool hasCope)
        {
            double mainLen = Math.Max(740.0, mainH * 1.9);
            double secLen = Math.Max(500.0, secH * 1.4);
            double secZOff = (mainH - secH) * 0.5; // 顶平齐

            // 主梁沿 Y 水平
            AddHorizontalHBeamY(s, -mainLen * 0.5, mainLen * 0.5, 0.0, 0.0, mainH, mainB, SchematicRole.MainMember);
            // 次梁沿 +X 水平（带顶翼缘切角间隙）
            double xStart = hasCope ? mainB * 0.5 + 16.0 : mainB * 0.5 + 24.0;
            AddHorizontalHBeamX(s, xStart, xStart + secLen, 0.0, secZOff, secH, secB, SchematicRole.SecondaryMember);

            // 竖直剪力板（法向 +Y）从主梁腹板伸向次梁腹板
            double spH = secH * 0.68;
            double spW = mainB * 0.5 + 120.0;
            AddVerticalPlateY(s, 8.0, 10.0, secZOff - spH * 0.5, spW, pT, spH, SchematicRole.Plate);

            int rows = ClampInt(boltRows, 2, 5);
            for (int i = 0; i < rows; i++)
            {
                double t = rows == 1 ? 0.5 : (double)i / (rows - 1);
                double z = secZOff - spH * 0.35 + t * (spH * 0.70);
                AddSegment(s, new SchematicPoint3(xStart + 52.0, -34.0, z), new SchematicPoint3(xStart + 52.0, 34.0 + pT, z), SchematicRole.Bolt, false, 1.8);
            }
        }

        private static void BuildBeamSpliceBolted(
            ConnectionSchematicScene s, double beamH, double beamB, double pT, int boltRows)
        {
            double halfLen = Math.Max(420.0, beamH * 1.2);
            double gap = 12.0;

            AddHorizontalHBeamX(s, -halfLen, -gap * 0.5, 0.0, 0.0, beamH, beamB, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, gap * 0.5, halfLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);

            double fLen = 300.0;
            double wLen = 260.0;
            double wH = beamH * 0.68;
            // 上下水平翼缘拼接板
            AddHorizontalPlate(s, -fLen * 0.5, -beamB * 0.45, beamH * 0.5 + 2.0, fLen, beamB * 0.90, pT, SchematicRole.Plate);
            AddHorizontalPlate(s, -fLen * 0.5, -beamB * 0.45, -beamH * 0.5 - pT - 2.0, fLen, beamB * 0.90, pT, SchematicRole.Plate);
            // 两侧竖直腹板拼接板（法向 +Y）
            AddVerticalPlateY(s, -wLen * 0.5, 10.0, -wH * 0.5, wLen, pT, wH, SchematicRole.Plate);
            AddVerticalPlateY(s, -wLen * 0.5, -10.0 - pT, -wH * 0.5, wLen, pT, wH, SchematicRole.Plate);

            // 翼缘竖向螺栓 + 腹板水平螺栓
            foreach (double sx in new[] { -105.0, -45.0, 45.0, 105.0 })
            {
                AddSegment(s, new SchematicPoint3(sx, -beamB * 0.28, beamH * 0.5 - 24.0), new SchematicPoint3(sx, -beamB * 0.28, beamH * 0.5 + pT + 24.0), SchematicRole.Bolt, false, 1.5);
                AddSegment(s, new SchematicPoint3(sx, beamB * 0.28, beamH * 0.5 - 24.0), new SchematicPoint3(sx, beamB * 0.28, beamH * 0.5 + pT + 24.0), SchematicRole.Bolt, false, 1.5);
            }
            int rows = ClampInt(boltRows, 3, 5);
            for (int r = 0; r < rows; r++)
            {
                double t = (double)r / (rows - 1);
                double z = -wH * 0.35 + t * (wH * 0.70);
                foreach (double sx in new[] { -75.0, 75.0 })
                    AddSegment(s, new SchematicPoint3(sx, -35.0 - pT, z), new SchematicPoint3(sx, 35.0 + pT, z), SchematicRole.Bolt, false, 1.6);
            }
        }

        private static void BuildBeamSpliceEndPlate(
            ConnectionSchematicScene s, double beamH, double beamB, double pT, int boltRows, int boltCols)
        {
            double halfLen = Math.Max(400.0, beamH * 1.15);
            double epH = beamH + 140.0;
            double epW = beamB + 40.0;

            AddHorizontalHBeamX(s, -halfLen, -pT, 0.0, 0.0, beamH, beamB, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, pT, halfLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);
            // 双块对接竖直端板（法向 +X）
            AddVerticalPlateX(s, -pT, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);
            AddVerticalPlateX(s, 0.0, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);

            int rows = ClampInt(boltRows, 3, 6);
            double gy = epW * 0.32;
            for (int r = 0; r < rows; r++)
            {
                double t = (double)r / (rows - 1);
                double z = -epH * 0.40 + t * (epH * 0.80);
                AddSegment(s, new SchematicPoint3(-pT - 38.0, -gy, z), new SchematicPoint3(pT + 38.0, -gy, z), SchematicRole.Bolt, false, 1.8);
                AddSegment(s, new SchematicPoint3(-pT - 38.0, gy, z), new SchematicPoint3(pT + 38.0, gy, z), SchematicRole.Bolt, false, 1.8);
            }
        }

        private static void BuildBeamCantileverSplice(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB, double pT, int boltRows)
        {
            double colLen = Math.Max(700.0, beamH * 1.9);
            double cantLen = Math.Max(580.0, beamH * 1.6);
            double colFaceX = colH * 0.5;
            double epH = beamH + 130.0;
            double epW = Math.Max(beamB + 36.0, 220.0);

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.5, colLen * 0.5, colB, colH, SchematicRole.MainMember);
            AddVerticalPlateX(s, colFaceX, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);
            // 悬挑梁（端部略收窄体现悬臂）
            AddHorizontalHBeamX(s, colFaceX + pT, colFaceX + pT + cantLen, 0.0, 0.0, beamH, beamB, SchematicRole.SecondaryMember);
            // 顶翼缘受拉加厚盖板
            AddHorizontalPlate(s, colFaceX - colH * 0.4, -beamB * 0.44, beamH * 0.5 + 2.0, colH * 0.4 + pT + 200.0, beamB * 0.88, pT, SchematicRole.Stiffener);

            int rows = ClampInt(boltRows, 3, 6);
            for (int r = 0; r < rows; r++)
            {
                double t = (double)r / (rows - 1);
                double z = -epH * 0.38 + t * (epH * 0.76);
                AddSegment(s, new SchematicPoint3(colFaceX - 36.0, -epW * 0.30, z), new SchematicPoint3(colFaceX + pT + 38.0, -epW * 0.30, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(colFaceX - 36.0, epW * 0.30, z), new SchematicPoint3(colFaceX + pT + 38.0, epW * 0.30, z), SchematicRole.Bolt, false, 1.7);
            }
        }

        private static void BuildPortalFrameRidgeEndPlate(
            ConnectionSchematicScene s, double beamH, double beamB, double pT, double slope, int boltRows, int boltCols)
        {
            double spanHalf = Math.Max(460.0, beamH * 1.35);
            double drop = spanHalf * slope;
            double epH = beamH + 150.0;
            double epW = beamB + 40.0;

            // 左右双坡斜梁（向屋脊中央升高）
            AddSlopedBeamX(s, -spanHalf, -pT, -drop, 0.0, beamH, beamB, SchematicRole.MainMember);
            AddSlopedBeamX(s, pT, spanHalf, 0.0, -drop, beamH, beamB, SchematicRole.SecondaryMember);

            // 屋脊双块竖直端板（法向 +X）
            AddVerticalPlateX(s, -pT, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);
            AddVerticalPlateX(s, 0.0, -epW * 0.5, -epH * 0.5, pT, epW, epH, SchematicRole.Plate);

            int rows = ClampInt(boltRows, 4, 6);
            double gy = epW * 0.32;
            for (int r = 0; r < rows; r++)
            {
                double t = (double)r / (rows - 1);
                double z = -epH * 0.42 + t * (epH * 0.84);
                AddSegment(s, new SchematicPoint3(-pT - 36.0, -gy, z), new SchematicPoint3(pT + 36.0, -gy, z), SchematicRole.Bolt, false, 1.8);
                AddSegment(s, new SchematicPoint3(-pT - 36.0, gy, z), new SchematicPoint3(pT + 36.0, gy, z), SchematicRole.Bolt, false, 1.8);
            }
            // 下外伸端板加劲肋
            AddTriangleXZ(s, pT, -beamH * 0.5, pT + 90.0, -beamH * 0.5 - 90.0 * slope, pT, -epH * 0.5, 0.0, SchematicRole.Stiffener);
            AddTriangleXZ(s, -pT, -beamH * 0.5, -pT - 90.0, -beamH * 0.5 - 90.0 * slope, -pT, -epH * 0.5, 0.0, SchematicRole.Stiffener);
        }

        private static void BuildPurlinCzLapConnection(ConnectionSchematicScene s, double mainH, double mainB, double pT)
        {
            // 主刚架梁沿 Y
            AddHorizontalHBeamY(s, -260.0, 260.0, 0.0, -mainH * 0.5, mainH * 0.75, mainB * 0.75, SchematicRole.MainMember);
            double topZ = -mainH * 0.5 + mainH * 0.375;

            // 竖直檩托板（法向 +Y）
            AddVerticalPlateY(s, -70.0, 0.0, topZ, 140.0, pT, 160.0, SchematicRole.Plate);
            AddTriangleYZ(s, 0.0, topZ, 75.0, topZ, 0.0, topZ + 120.0, 0.0, SchematicRole.Stiffener);

            // 左右搭接冷弯 C/Z 檩条（沿 X，重叠区 -140..140）
            AddBoxWire(s, -360.0, -68.0, topZ + 10.0, 500.0, 62.0, 150.0, SchematicRole.SecondaryMember, false);
            AddBoxWire(s, -140.0, -4.0, topZ + 10.0, 500.0, 62.0, 150.0, SchematicRole.SecondaryMember, false);

            // 搭接区水平螺栓（沿 Y）
            foreach (double x in new[] { -95.0, 0.0, 95.0 })
            {
                AddSegment(s, new SchematicPoint3(x, -38.0, topZ + 55.0), new SchematicPoint3(x, 38.0, topZ + 55.0), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(x, -38.0, topZ + 120.0), new SchematicPoint3(x, 38.0, topZ + 120.0), SchematicRole.Bolt, false, 1.7);
            }
        }

        private static void BuildPurlinKneeBraceConnection(ConnectionSchematicScene s, double mainH, double mainB, double pT)
        {
            // 主刚架梁沿 Y
            AddHorizontalHBeamY(s, -340.0, 340.0, 0.0, 0.0, mainH, mainB, SchematicRole.MainMember);
            // 顶部檩条沿 X
            double purlinZ = mainH * 0.5 + 80.0;
            AddBoxWire(s, -320.0, -35.0, mainH * 0.5 + 10.0, 640.0, 70.0, 140.0, SchematicRole.SecondaryMember, false);

            // 竖直主梁加劲连接板
            AddVerticalPlateX(s, mainB * 0.5, -60.0, -mainH * 0.5, pT, 120.0, mainH, SchematicRole.Plate);

            // 45°斜向角钢隅撑（主梁下翼缘到檩条腹板）
            var p0 = new SchematicPoint3(mainB * 0.5 + 10.0, 0.0, -mainH * 0.42);
            var p1 = new SchematicPoint3(mainB * 0.5 + 240.0, 0.0, purlinZ);
            AddSegment(s, p0, p1, SchematicRole.SecondaryMember, false, 2.4);
            AddSegment(s, new SchematicPoint3(p0.X, 18.0, p0.Z), new SchematicPoint3(p1.X, 18.0, p1.Z), SchematicRole.SecondaryMember, false, 1.6);
            // 两端连接螺栓
            AddSegment(s, new SchematicPoint3(p0.X + 18.0, -28.0, p0.Z + 18.0), new SchematicPoint3(p0.X + 18.0, 32.0, p0.Z + 18.0), SchematicRole.Bolt, false, 1.7);
            AddSegment(s, new SchematicPoint3(p1.X - 18.0, -28.0, p1.Z - 18.0), new SchematicPoint3(p1.X - 18.0, 32.0, p1.Z - 18.0), SchematicRole.Bolt, false, 1.7);
        }

        private static void BuildCraneBrakePlateConnection(ConnectionSchematicScene s, double mainH, double mainB, double pT)
        {
            double len = 640.0;
            // 吊车梁沿 X
            AddHorizontalHBeamX(s, -len * 0.5, len * 0.5, 0.0, 0.0, mainH, mainB, SchematicRole.MainMember);
            // 侧向制动辅助梁沿 X（偏移 Y=+360）
            AddHorizontalHBeamX(s, -len * 0.5, len * 0.5, 360.0, mainH * 0.25, mainH * 0.5, mainB * 0.65, SchematicRole.SecondaryMember);
            // 水平制动钢板（Z=mainH*0.5，法向 +Z）
            AddHorizontalPlate(s, -len * 0.48, -mainB * 0.45, mainH * 0.5 + 2.0, len * 0.96, 360.0 + mainB * 0.65, pT, SchematicRole.Plate);
            // 竖直腹板加劲肋
            AddVerticalPlateX(s, -160.0, -mainB * 0.46, -mainH * 0.48, 12.0, mainB * 0.92, mainH * 0.96, SchematicRole.Stiffener);
            AddVerticalPlateX(s, 160.0, -mainB * 0.46, -mainH * 0.48, 12.0, mainB * 0.92, mainH * 0.96, SchematicRole.Stiffener);
            // 制动板竖向高强螺栓
            for (int i = -2; i <= 2; i++)
            {
                double x = i * 110.0;
                AddSegment(s, new SchematicPoint3(x, mainB * 0.25, mainH * 0.5 - 24.0), new SchematicPoint3(x, mainB * 0.25, mainH * 0.5 + pT + 22.0), SchematicRole.Bolt, false, 1.6);
                AddSegment(s, new SchematicPoint3(x, 340.0, mainH * 0.5 - 24.0), new SchematicPoint3(x, 340.0, mainH * 0.5 + pT + 22.0), SchematicRole.Bolt, false, 1.6);
            }
        }

        private static void BuildCraneRailClampStop(ConnectionSchematicScene s, double mainH, double mainB, double pT)
        {
            double len = 620.0;
            // 吊车梁沿 X
            AddHorizontalHBeamX(s, -len * 0.5, len * 0.5, 0.0, 0.0, mainH, mainB, SchematicRole.MainMember);
            double zTop = mainH * 0.5;
            // 顶部吊车钢轨（沿 X）
            AddBoxWire(s, -len * 0.48, -32.0, zTop + 4.0, len * 0.96, 64.0, 95.0, SchematicRole.SecondaryMember, false);
            // 两侧轨道压板（水平板）与竖向紧固螺栓
            foreach (double x in new[] { -180.0, 0.0, 140.0 })
            {
                AddHorizontalPlate(s, x - 35.0, -95.0, zTop + 4.0, 70.0, 58.0, pT, SchematicRole.Plate);
                AddHorizontalPlate(s, x - 35.0, 37.0, zTop + 4.0, 70.0, 58.0, pT, SchematicRole.Plate);
                AddSegment(s, new SchematicPoint3(x, -72.0, zTop - 25.0), new SchematicPoint3(x, -72.0, zTop + pT + 30.0), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(x, 72.0, zTop - 25.0), new SchematicPoint3(x, 72.0, zTop + pT + 30.0), SchematicRole.Bolt, false, 1.7);
            }
            // 端部竖直钢板车挡（法向 +X）+ 斜撑
            AddVerticalPlateX(s, len * 0.34, -85.0, zTop + 4.0, pT, 170.0, 185.0, SchematicRole.Plate);
            AddTriangleXZ(s, len * 0.34 + pT, zTop + 4.0, len * 0.46, zTop + 4.0, len * 0.34 + pT, zTop + 170.0, -45.0, SchematicRole.Stiffener);
            AddTriangleXZ(s, len * 0.34 + pT, zTop + 4.0, len * 0.46, zTop + 4.0, len * 0.34 + pT, zTop + 170.0, 45.0, SchematicRole.Stiffener);
        }

        private static void BuildWebStiffenerRibDetail(ConnectionSchematicScene s, double mainH, double mainB, double pT)
        {
            double len = 660.0;
            AddHorizontalHBeamX(s, -len * 0.5, len * 0.5, 0.0, 0.0, mainH, mainB, SchematicRole.MainMember);
            // 成对竖直横向加劲肋（法向 +X）
            foreach (double x in new[] { -160.0, 160.0 })
            {
                AddVerticalPlateX(s, x - pT * 0.5, -mainB * 0.46, -mainH * 0.48, pT, mainB * 0.92, mainH * 0.96, SchematicRole.Plate);
                AddSegment(s, new SchematicPoint3(x, -mainB * 0.45, mainH * 0.48), new SchematicPoint3(x, mainB * 0.45, mainH * 0.48), SchematicRole.Weld, false, 2.0);
                AddSegment(s, new SchematicPoint3(x, -mainB * 0.45, -mainH * 0.48), new SchematicPoint3(x, mainB * 0.45, -mainH * 0.48), SchematicRole.Weld, false, 2.0);
            }
            // 水平纵向加劲肋
            AddHorizontalPlate(s, -150.0, 10.0, mainH * 0.20, 300.0, mainB * 0.38, 12.0, SchematicRole.Stiffener);
            AddHorizontalPlate(s, -150.0, -mainB * 0.38 - 10.0, mainH * 0.20, 300.0, mainB * 0.38, 12.0, SchematicRole.Stiffener);
        }

        // =========================================================================
        // 四、柱拼接（1 类）：上下竖柱 + 竖直拼接板 + 水平螺栓
        // =========================================================================

        private static void BuildColumnSpliceBolted(
            ConnectionSchematicScene s, double colH, double colB, double pT, int boltRows)
        {
            double halfLen = Math.Max(420.0, colH * 1.45);
            double gap = 10.0;

            AddVerticalHColumn(s, 0.0, 0.0, -halfLen, -gap * 0.5, colB, colH, SchematicRole.MainMember);
            AddVerticalHColumn(s, 0.0, 0.0, gap * 0.5, halfLen, colB, colH, SchematicRole.SecondaryMember);

            double spH = 340.0;
            // 左右两侧竖直翼缘拼接板（法向 +X）
            AddVerticalPlateX(s, colH * 0.5 + 2.0, -colB * 0.46, -spH * 0.5, pT, colB * 0.92, spH, SchematicRole.Plate);
            AddVerticalPlateX(s, -colH * 0.5 - pT - 2.0, -colB * 0.46, -spH * 0.5, pT, colB * 0.92, spH, SchematicRole.Plate);
            // 腹板竖直拼接板（法向 +Y）
            AddVerticalPlateY(s, -colH * 0.34, 10.0, -spH * 0.42, colH * 0.68, pT, spH * 0.84, SchematicRole.Stiffener);

            int rows = ClampInt(boltRows, 4, 6);
            for (int r = 0; r < rows; r++)
            {
                double t = (double)r / (rows - 1);
                double z = -spH * 0.40 + t * (spH * 0.80);
                if (Math.Abs(z) < 22.0) continue;
                AddSegment(s, new SchematicPoint3(colH * 0.5 - 28.0, -colB * 0.28, z), new SchematicPoint3(colH * 0.5 + pT + 28.0, -colB * 0.28, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(colH * 0.5 - 28.0, colB * 0.28, z), new SchematicPoint3(colH * 0.5 + pT + 28.0, colB * 0.28, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(-colH * 0.5 - pT - 28.0, -colB * 0.28, z), new SchematicPoint3(-colH * 0.5 + 28.0, -colB * 0.28, z), SchematicRole.Bolt, false, 1.7);
                AddSegment(s, new SchematicPoint3(-colH * 0.5 - pT - 28.0, colB * 0.28, z), new SchematicPoint3(-colH * 0.5 + 28.0, colB * 0.28, z), SchematicRole.Bolt, false, 1.7);
            }
        }

        // =========================================================================
        // 五、支撑节点（3 类）：斜杆 + 共面竖直节点板/耳板
        // =========================================================================

        private static void BuildBraceGussetPlate(
            ConnectionSchematicScene s, double colH, double colB, double beamH, double beamB,
            double pT, double angleDeg, int boltRows, bool isBrb)
        {
            double colLen = 740.0;
            double beamLen = 580.0;
            double colFaceX = colH * 0.5;
            double beamTopZ = beamH * 0.5;

            AddVerticalHColumn(s, 0.0, 0.0, -colLen * 0.35, colLen * 0.65, colB, colH, SchematicRole.MainMember);
            AddHorizontalHBeamX(s, colFaceX, colFaceX + beamLen, 0.0, 0.0, beamH, beamB, SchematicRole.MainMember);

            // 共面多边形竖直节点板（XZ 平面，法向 +Y）
            double gpW = 300.0;
            double gpH = 290.0;
            var gpPts = new List<SchematicPoint3>
            {
                new SchematicPoint3(colFaceX, 0.0, beamTopZ),
                new SchematicPoint3(colFaceX + gpW, 0.0, beamTopZ),
                new SchematicPoint3(colFaceX + gpW, 0.0, beamTopZ + 90.0),
                new SchematicPoint3(colFaceX + 110.0, 0.0, beamTopZ + gpH),
                new SchematicPoint3(colFaceX, 0.0, beamTopZ + gpH)
            };
            AddPolygon(s, gpPts, 0.0, 1.0, 0.0, SchematicRole.Plate);

            // 斜向支撑杆件（沿 angleDeg）
            double rad = angleDeg * Math.PI / 180.0;
            double dx = Math.Cos(rad);
            double dz = Math.Sin(rad);
            double nx = -dz;
            double nz = dx;
            double halfW = isBrb ? 55.0 : 38.0;
            double bx0 = colFaceX + 95.0;
            double bz0 = beamTopZ + 95.0;
            double bLen = 430.0;

            AddSegment(s, new SchematicPoint3(bx0, 0.0, bz0), new SchematicPoint3(bx0 + dx * bLen, 0.0, bz0 + dz * bLen), SchematicRole.Axis, true, 1.0);
            foreach (double off in new[] { -halfW, halfW })
            {
                AddSegment(s,
                    new SchematicPoint3(bx0 + nx * off, -20.0, bz0 + nz * off),
                    new SchematicPoint3(bx0 + dx * bLen + nx * off, -20.0, bz0 + dz * bLen + nz * off),
                    SchematicRole.SecondaryMember, false, 2.0);
                AddSegment(s,
                    new SchematicPoint3(bx0 + nx * off, 20.0, bz0 + nz * off),
                    new SchematicPoint3(bx0 + dx * bLen + nx * off, 20.0, bz0 + dz * bLen + nz * off),
                    SchematicRole.SecondaryMember, false, 2.0);
            }
            if (isBrb)
            {
                // BRB 外约束套筒段（在斜撑中后段加粗套筒框）
                double s0 = 180.0;
                double s1 = bLen;
                double sw = halfW + 24.0;
                AddQuad3D(s,
                    new SchematicPoint3(bx0 + dx * s0 + nx * sw, 26.0, bz0 + dz * s0 + nz * sw),
                    new SchematicPoint3(bx0 + dx * s1 + nx * sw, 26.0, bz0 + dz * s1 + nz * sw),
                    new SchematicPoint3(bx0 + dx * s1 - nx * sw, 26.0, bz0 + dz * s1 - nz * sw),
                    new SchematicPoint3(bx0 + dx * s0 - nx * sw, 26.0, bz0 + dz * s0 - nz * sw),
                    0.0, 1.0, 0.0, SchematicRole.Stiffener);
            }

            // 沿 Y 穿过节点板与斜撑的水平螺栓群
            int rows = ClampInt(boltRows, 3, 5);
            for (int i = 0; i < rows; i++)
            {
                double dist = 25.0 + i * 44.0;
                double cx = bx0 + dx * dist;
                double cz = bz0 + dz * dist;
                AddSegment(s, new SchematicPoint3(cx, -42.0, cz), new SchematicPoint3(cx, 42.0, cz), SchematicRole.Bolt, false, 1.8);
            }
        }

        private static void BuildBracePinConnection(
            ConnectionSchematicScene s, double colH, double colB, double pT, double angleDeg)
        {
            double colFaceX = colH * 0.5;
            AddVerticalHColumn(s, 0.0, 0.0, -280.0, 400.0, colB, colH, SchematicRole.MainMember);

            // 竖直耳板（法向 +Y，带半圆耳头轮廓）
            double cx = colFaceX + 150.0;
            double cz = 90.0;
            double r = 72.0;
            var ear = new List<SchematicPoint3>
            {
                new SchematicPoint3(colFaceX, 0.0, cz - r),
                new SchematicPoint3(cx, 0.0, cz - r),
                new SchematicPoint3(cx + r * 0.75, 0.0, cz - r * 0.5),
                new SchematicPoint3(cx + r, 0.0, cz),
                new SchematicPoint3(cx + r * 0.75, 0.0, cz + r * 0.5),
                new SchematicPoint3(cx, 0.0, cz + r),
                new SchematicPoint3(colFaceX, 0.0, cz + r)
            };
            AddPolygon(s, ear, 0.0, 1.0, 0.0, SchematicRole.Plate);

            // 斜向支撑双叉耳杆
            double rad = angleDeg * Math.PI / 180.0;
            double dx = Math.Cos(rad);
            double dz = Math.Sin(rad);
            double nx = -dz;
            double nz = dx;
            double len = 360.0;
            foreach (double yOff in new[] { -28.0, 28.0 })
            {
                AddSegment(s, new SchematicPoint3(cx + nx * 36.0, yOff, cz + nz * 36.0), new SchematicPoint3(cx + dx * len + nx * 36.0, yOff, cz + dz * len + nz * 36.0), SchematicRole.SecondaryMember, false, 2.0);
                AddSegment(s, new SchematicPoint3(cx - nx * 36.0, yOff, cz - nz * 36.0), new SchematicPoint3(cx + dx * len - nx * 36.0, yOff, cz + dz * len - nz * 36.0), SchematicRole.SecondaryMember, false, 2.0);
            }
            // 水平大直径销轴（沿 Y）
            AddSegment(s, new SchematicPoint3(cx, -72.0, cz), new SchematicPoint3(cx, 72.0, cz), SchematicRole.Bolt, false, 3.0);
        }

        // =========================================================================
        // 六、管相贯 / 网架球 / 圆管法兰（4 类）
        // =========================================================================

        private static void BuildTubularKTJoint(
            ConnectionSchematicScene s, double mainD, double branchD, double angleDeg, double gap)
        {
            double rMain = Clamp(mainD * 0.38, 65.0, 140.0);
            double rBr = Clamp(branchD * 0.34, 42.0, rMain * 0.78);
            double rad = angleDeg * Math.PI / 180.0;

            // 水平圆管主管（沿 X）
            AddCylinderX(s, -420.0, 420.0, 0.0, 0.0, rMain, SchematicRole.MainMember);

            // K 型左右对称斜支管（留间隙 gap）
            double off = gap * 0.5 + rBr * 0.85;
            AddSlopedTubeXZ(s, -off, rMain * 0.72, -Math.Cos(rad), Math.Sin(rad), 340.0, rBr, SchematicRole.SecondaryMember);
            AddSlopedTubeXZ(s, off, rMain * 0.72, Math.Cos(rad), Math.Sin(rad), 340.0, rBr, SchematicRole.SecondaryMember);

            // 相贯线环向焊缝示意
            AddCircleXY(s, -off, 0.0, rMain * 0.92, rBr, SchematicRole.Weld);
            AddCircleXY(s, off, 0.0, rMain * 0.92, rBr, SchematicRole.Weld);
        }

        private static void BuildTubularYXJoint(
            ConnectionSchematicScene s, double mainD, double branchD, double angleDeg)
        {
            double rMain = Clamp(mainD * 0.38, 65.0, 140.0);
            double rBr = Clamp(branchD * 0.34, 42.0, rMain * 0.78);
            double rad = angleDeg * Math.PI / 180.0;

            AddCylinderX(s, -400.0, 400.0, 0.0, 0.0, rMain, SchematicRole.MainMember);
            // X 型上下对穿斜支管
            AddSlopedTubeXZ(s, 0.0, rMain * 0.70, Math.Cos(rad), Math.Sin(rad), 330.0, rBr, SchematicRole.SecondaryMember);
            AddSlopedTubeXZ(s, 0.0, -rMain * 0.70, -Math.Cos(rad), -Math.Sin(rad), 330.0, rBr, SchematicRole.SecondaryMember);

            AddCircleXY(s, 0.0, 0.0, rMain * 0.92, rBr, SchematicRole.Weld);
            AddCircleXY(s, 0.0, 0.0, -rMain * 0.92, rBr, SchematicRole.Weld);
        }

        private static void BuildSpaceGridSphereNode(ConnectionSchematicScene s, double sphereD)
        {
            double r = Clamp(sphereD * 0.5, 80.0, 150.0);
            // 中心球体三正交大圆 + 多边形切面
            AddCircleXY(s, 0.0, 0.0, 0.0, r, SchematicRole.Plate, addPolygon: true);
            AddCircleXZ(s, 0.0, 0.0, 0.0, r, SchematicRole.Plate);
            AddCircleYZ(s, 0.0, 0.0, 0.0, r, SchematicRole.Plate);

            // 6 根空间汇交管杆件（4 根水平弦杆 + 2 根斜腹杆）
            double len = r + 240.0;
            var dirs = new[]
            {
                new SchematicPoint3(1, 0, 0),
                new SchematicPoint3(-1, 0, 0),
                new SchematicPoint3(0, 1, 0),
                new SchematicPoint3(0, -1, 0),
                new SchematicPoint3(0.62, 0.45, 0.64),
                new SchematicPoint3(-0.62, -0.45, 0.64)
            };
            foreach (SchematicPoint3 d in dirs)
            {
                var p0 = new SchematicPoint3(d.X * r, d.Y * r, d.Z * r);
                var p1 = new SchematicPoint3(d.X * len, d.Y * len, d.Z * len);
                AddSegment(s, p0, p1, Math.Abs(d.Z) > 0.1 ? SchematicRole.SecondaryMember : SchematicRole.MainMember, false, 2.4);
                // 锥头/套筒螺栓段
                var pBolt = new SchematicPoint3(d.X * (r + 50.0), d.Y * (r + 50.0), d.Z * (r + 50.0));
                AddSegment(s, p0, pBolt, SchematicRole.Bolt, false, 3.0);
            }
        }

        private static void BuildPipeFlangeBolted(ConnectionSchematicScene s, double pipeD, double pT, int boltCount)
        {
            double rPipe = Clamp(pipeD * 0.45, 70.0, 140.0);
            double rFlange = rPipe + 72.0;
            double rPcd = rPipe + 42.0;

            AddCylinderX(s, -360.0, -pT, 0.0, 0.0, rPipe, SchematicRole.MainMember);
            AddCylinderX(s, pT, 360.0, 0.0, 0.0, rPipe, SchematicRole.SecondaryMember);

            // 双块对接竖直圆形法兰盘（法向 +X）
            AddCircleYZ(s, -pT * 0.5, 0.0, 0.0, rFlange, SchematicRole.Plate, addPolygon: true);
            AddCircleYZ(s, pT * 0.5, 0.0, 0.0, rFlange, SchematicRole.Plate, addPolygon: true);

            // 环向均布水平螺栓（沿 X）
            int n = ClampInt(boltCount, 6, 12);
            for (int i = 0; i < n; i++)
            {
                double a = 2.0 * Math.PI * i / n;
                double y = rPcd * Math.Cos(a);
                double z = rPcd * Math.Sin(a);
                AddSegment(s, new SchematicPoint3(-pT - 34.0, y, z), new SchematicPoint3(pT + 34.0, y, z), SchematicRole.Bolt, false, 1.8);
            }
        }

        // =========================================================================
        // 基础三维图元构建助手
        // =========================================================================

        private static void AddSegment(
            ConnectionSchematicScene s, SchematicPoint3 a, SchematicPoint3 b,
            SchematicRole role, bool isDashed = false, double weight = 1.4)
        {
            s.Segments.Add(new SchematicSegment
            {
                Start = a,
                End = b,
                Role = role,
                IsDashed = isDashed,
                StrokeWeight = weight
            });
        }

        private static void AddPolygon(
            ConnectionSchematicScene s, List<SchematicPoint3> pts,
            double nx, double ny, double nz, SchematicRole role)
        {
            s.Polygons.Add(new SchematicPolygon
            {
                Vertices = pts,
                NormalX = nx,
                NormalY = ny,
                NormalZ = nz,
                Role = role
            });
            for (int i = 0; i < pts.Count; i++)
            {
                AddSegment(s, pts[i], pts[(i + 1) % pts.Count], role, false, 1.3);
            }
        }

        private static void AddQuad3D(
            ConnectionSchematicScene s, SchematicPoint3 p0, SchematicPoint3 p1, SchematicPoint3 p2, SchematicPoint3 p3,
            double nx, double ny, double nz, SchematicRole role)
        {
            AddPolygon(s, new List<SchematicPoint3> { p0, p1, p2, p3 }, nx, ny, nz, role);
        }

        private static void AddHorizontalPlate(
            ConnectionSchematicScene s, double x0, double y0, double z0, double dx, double dy, double t, SchematicRole role)
        {
            double x1 = x0 + dx, y1 = y0 + dy, z1 = z0 + t;
            AddQuad3D(s,
                new SchematicPoint3(x0, y0, z1),
                new SchematicPoint3(x1, y0, z1),
                new SchematicPoint3(x1, y1, z1),
                new SchematicPoint3(x0, y1, z1),
                0.0, 0.0, 1.0, role);
            AddBoxWire(s, x0, y0, z0, dx, dy, t, role, false);
        }

        private static void AddVerticalPlateX(
            ConnectionSchematicScene s, double x0, double y0, double z0, double t, double dy, double dz, SchematicRole role)
        {
            double x1 = x0 + t, y1 = y0 + dy, z1 = z0 + dz;
            AddQuad3D(s,
                new SchematicPoint3(x1, y0, z0),
                new SchematicPoint3(x1, y1, z0),
                new SchematicPoint3(x1, y1, z1),
                new SchematicPoint3(x1, y0, z1),
                1.0, 0.0, 0.0, role);
            AddBoxWire(s, x0, y0, z0, t, dy, dz, role, false);
        }

        private static void AddVerticalPlateY(
            ConnectionSchematicScene s, double x0, double y0, double z0, double dx, double t, double dz, SchematicRole role)
        {
            double x1 = x0 + dx, y1 = y0 + t, z1 = z0 + dz;
            AddQuad3D(s,
                new SchematicPoint3(x0, y1, z0),
                new SchematicPoint3(x1, y1, z0),
                new SchematicPoint3(x1, y1, z1),
                new SchematicPoint3(x0, y1, z1),
                0.0, 1.0, 0.0, role);
            AddBoxWire(s, x0, y0, z0, dx, t, dz, role, false);
        }

        private static void AddVerticalQuadX(
            ConnectionSchematicScene s, double x, double y0, double z0, double y1, double z1, SchematicRole role)
        {
            AddQuad3D(s,
                new SchematicPoint3(x, y0, z0),
                new SchematicPoint3(x, y1, z0),
                new SchematicPoint3(x, y1, z1),
                new SchematicPoint3(x, y0, z1),
                1.0, 0.0, 0.0, role);
        }

        private static void AddVerticalQuadY(
            ConnectionSchematicScene s, double x0, double x1, double y, double z0, double z1, SchematicRole role)
        {
            AddQuad3D(s,
                new SchematicPoint3(x0, y, z0),
                new SchematicPoint3(x1, y, z0),
                new SchematicPoint3(x1, y, z1),
                new SchematicPoint3(x0, y, z1),
                0.0, 1.0, 0.0, role);
        }

        private static void AddTriangleXZ(
            ConnectionSchematicScene s, double x0, double z0, double x1, double z1, double x2, double z2, double y, SchematicRole role)
        {
            AddPolygon(s, new List<SchematicPoint3>
            {
                new SchematicPoint3(x0, y, z0),
                new SchematicPoint3(x1, y, z1),
                new SchematicPoint3(x2, y, z2)
            }, 0.0, 1.0, 0.0, role);
        }

        private static void AddTriangleYZ(
            ConnectionSchematicScene s, double y0, double z0, double y1, double z1, double y2, double z2, double x, SchematicRole role)
        {
            AddPolygon(s, new List<SchematicPoint3>
            {
                new SchematicPoint3(x, y0, z0),
                new SchematicPoint3(x, y1, z1),
                new SchematicPoint3(x, y2, z2)
            }, 1.0, 0.0, 0.0, role);
        }

        private static void AddBoxWire(
            ConnectionSchematicScene s, double x0, double y0, double z0, double dx, double dy, double dz,
            SchematicRole role, bool dashed)
        {
            double x1 = x0 + dx, y1 = y0 + dy, z1 = z0 + dz;
            double w = dashed ? 1.0 : 1.3;
            AddSegment(s, new SchematicPoint3(x0, y0, z0), new SchematicPoint3(x1, y0, z0), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y0, z0), new SchematicPoint3(x1, y1, z0), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y1, z0), new SchematicPoint3(x0, y1, z0), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x0, y1, z0), new SchematicPoint3(x0, y0, z0), role, dashed, w);

            AddSegment(s, new SchematicPoint3(x0, y0, z1), new SchematicPoint3(x1, y0, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y0, z1), new SchematicPoint3(x1, y1, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y1, z1), new SchematicPoint3(x0, y1, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x0, y1, z1), new SchematicPoint3(x0, y0, z1), role, dashed, w);

            AddSegment(s, new SchematicPoint3(x0, y0, z0), new SchematicPoint3(x0, y0, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y0, z0), new SchematicPoint3(x1, y0, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x1, y1, z0), new SchematicPoint3(x1, y1, z1), role, dashed, w);
            AddSegment(s, new SchematicPoint3(x0, y1, z0), new SchematicPoint3(x0, y1, z1), role, dashed, w);
        }

        /// <summary>沿 Z 轴竖直 H 型钢柱（翼缘位于 ±xHalf，腹板沿 X）。</summary>
        private static void AddVerticalHColumn(
            ConnectionSchematicScene s, double cx, double cy, double z0, double z1,
            double bFlangeY, double hWebX, SchematicRole role)
        {
            double hx = hWebX * 0.5;
            double hy = bFlangeY * 0.5;
            // 翼缘外轮廓线（4 条竖线 + 上下封口）
            AddQuad3D(s, new SchematicPoint3(cx + hx, cy - hy, z0), new SchematicPoint3(cx + hx, cy + hy, z0),
                new SchematicPoint3(cx + hx, cy + hy, z1), new SchematicPoint3(cx + hx, cy - hy, z1), 1.0, 0.0, 0.0, role);
            AddQuad3D(s, new SchematicPoint3(cx - hx, cy - hy, z0), new SchematicPoint3(cx - hx, cy + hy, z0),
                new SchematicPoint3(cx - hx, cy + hy, z1), new SchematicPoint3(cx - hx, cy - hy, z1), -1.0, 0.0, 0.0, role);
            // 腹板中面
            AddQuad3D(s, new SchematicPoint3(cx - hx, cy, z0), new SchematicPoint3(cx + hx, cy, z0),
                new SchematicPoint3(cx + hx, cy, z1), new SchematicPoint3(cx - hx, cy, z1), 0.0, 1.0, 0.0, role);
        }

        /// <summary>沿 X 轴水平 H 型钢梁。</summary>
        private static void AddHorizontalHBeamX(
            ConnectionSchematicScene s, double x0, double x1, double cy, double cz,
            double h, double b, SchematicRole role)
        {
            double hz = h * 0.5;
            double hy = b * 0.5;
            // 上翼缘
            AddQuad3D(s, new SchematicPoint3(x0, cy - hy, cz + hz), new SchematicPoint3(x1, cy - hy, cz + hz),
                new SchematicPoint3(x1, cy + hy, cz + hz), new SchematicPoint3(x0, cy + hy, cz + hz), 0.0, 0.0, 1.0, role);
            // 下翼缘
            AddQuad3D(s, new SchematicPoint3(x0, cy - hy, cz - hz), new SchematicPoint3(x1, cy - hy, cz - hz),
                new SchematicPoint3(x1, cy + hy, cz - hz), new SchematicPoint3(x0, cy + hy, cz - hz), 0.0, 0.0, -1.0, role);
            // 腹板
            AddQuad3D(s, new SchematicPoint3(x0, cy, cz - hz), new SchematicPoint3(x1, cy, cz - hz),
                new SchematicPoint3(x1, cy, cz + hz), new SchematicPoint3(x0, cy, cz + hz), 0.0, 1.0, 0.0, role);
        }

        /// <summary>沿 Y 轴水平 H 型钢梁。</summary>
        private static void AddHorizontalHBeamY(
            ConnectionSchematicScene s, double y0, double y1, double cx, double cz,
            double h, double b, SchematicRole role)
        {
            double hz = h * 0.5;
            double hx = b * 0.5;
            AddQuad3D(s, new SchematicPoint3(cx - hx, y0, cz + hz), new SchematicPoint3(cx + hx, y0, cz + hz),
                new SchematicPoint3(cx + hx, y1, cz + hz), new SchematicPoint3(cx - hx, y1, cz + hz), 0.0, 0.0, 1.0, role);
            AddQuad3D(s, new SchematicPoint3(cx - hx, y0, cz - hz), new SchematicPoint3(cx + hx, y0, cz - hz),
                new SchematicPoint3(cx + hx, y1, cz - hz), new SchematicPoint3(cx - hx, y1, cz - hz), 0.0, 0.0, -1.0, role);
            AddQuad3D(s, new SchematicPoint3(cx, y0, cz - hz), new SchematicPoint3(cx, y1, cz - hz),
                new SchematicPoint3(cx, y1, cz + hz), new SchematicPoint3(cx, y0, cz + hz), 1.0, 0.0, 0.0, role);
        }

        /// <summary>沿 X 方向带屋面坡度的 H 型钢梁。</summary>
        private static void AddSlopedBeamX(
            ConnectionSchematicScene s, double x0, double x1, double z0, double z1,
            double h, double b, SchematicRole role)
        {
            double hz = h * 0.5;
            double hy = b * 0.5;
            AddQuad3D(s, new SchematicPoint3(x0, -hy, z0 + hz), new SchematicPoint3(x1, -hy, z1 + hz),
                new SchematicPoint3(x1, hy, z1 + hz), new SchematicPoint3(x0, hy, z0 + hz), 0.0, 0.0, 1.0, role);
            AddQuad3D(s, new SchematicPoint3(x0, -hy, z0 - hz), new SchematicPoint3(x1, -hy, z1 - hz),
                new SchematicPoint3(x1, hy, z1 - hz), new SchematicPoint3(x0, hy, z0 - hz), 0.0, 0.0, -1.0, role);
            AddQuad3D(s, new SchematicPoint3(x0, 0.0, z0 - hz), new SchematicPoint3(x1, 0.0, z1 - hz),
                new SchematicPoint3(x1, 0.0, z1 + hz), new SchematicPoint3(x0, 0.0, z0 + hz), 0.0, 1.0, 0.0, role);
        }

        private static void AddAnchorBoltsGrid(
            ConnectionSchematicScene s, double rx, double ry, int count, double zTop, double zBot)
        {
            var pts = new List<SchematicPoint3>
            {
                new SchematicPoint3(-rx, -ry, 0.0),
                new SchematicPoint3(rx, -ry, 0.0),
                new SchematicPoint3(rx, ry, 0.0),
                new SchematicPoint3(-rx, ry, 0.0)
            };
            if (count >= 6)
            {
                pts.Add(new SchematicPoint3(0.0, -ry, 0.0));
                pts.Add(new SchematicPoint3(0.0, ry, 0.0));
            }
            if (count >= 8)
            {
                pts.Add(new SchematicPoint3(-rx, 0.0, 0.0));
                pts.Add(new SchematicPoint3(rx, 0.0, 0.0));
            }
            foreach (SchematicPoint3 p in pts)
            {
                AddSegment(s, new SchematicPoint3(p.X, p.Y, zTop), new SchematicPoint3(p.X, p.Y, zBot), SchematicRole.Bolt, false, 1.8);
                // 弯钩示意
                AddSegment(s, new SchematicPoint3(p.X, p.Y, zBot), new SchematicPoint3(p.X + (p.X >= 0 ? -24.0 : 24.0), p.Y, zBot), SchematicRole.Bolt, false, 1.6);
            }
        }

        private static void AddCylinderX(
            ConnectionSchematicScene s, double x0, double x1, double cy, double cz, double r, SchematicRole role)
        {
            AddCircleYZ(s, x0, cy, cz, r, role, addPolygon: true);
            AddCircleYZ(s, x1, cy, cz, r, role, addPolygon: false);
            for (int i = 0; i < 8; i++)
            {
                double a = 2.0 * Math.PI * i / 8.0;
                double y = cy + r * Math.Cos(a);
                double z = cz + r * Math.Sin(a);
                AddSegment(s, new SchematicPoint3(x0, y, z), new SchematicPoint3(x1, y, z), role, false, 1.3);
            }
        }

        private static void AddSlopedTubeXZ(
            ConnectionSchematicScene s, double x0, double z0, double dx, double dz, double len, double r, SchematicRole role)
        {
            double nx = -dz;
            double nz = dx;
            double x1 = x0 + dx * len;
            double z1 = z0 + dz * len;
            AddSegment(s, new SchematicPoint3(x0 + nx * r, 0.0, z0 + nz * r), new SchematicPoint3(x1 + nx * r, 0.0, z1 + nz * r), role, false, 1.8);
            AddSegment(s, new SchematicPoint3(x0 - nx * r, 0.0, z0 - nz * r), new SchematicPoint3(x1 - nx * r, 0.0, z1 - nz * r), role, false, 1.8);
            AddSegment(s, new SchematicPoint3(x0, r, z0), new SchematicPoint3(x1, r, z1), role, false, 1.5);
            AddSegment(s, new SchematicPoint3(x0, -r, z0), new SchematicPoint3(x1, -r, z1), role, false, 1.5);
            // 端面多边形
            var cap = new List<SchematicPoint3>();
            for (int i = 0; i < 10; i++)
            {
                double a = 2.0 * Math.PI * i / 10.0;
                double ca = Math.Cos(a);
                double sa = Math.Sin(a);
                cap.Add(new SchematicPoint3(x1 + nx * r * ca, r * sa, z1 + nz * r * ca));
            }
            AddPolygon(s, cap, dx, 0.0, dz, role);
        }

        private static void AddCircleXY(
            ConnectionSchematicScene s, double cx, double cy, double cz, double r, SchematicRole role, bool addPolygon = false)
        {
            var pts = new List<SchematicPoint3>();
            const int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                double a = 2.0 * Math.PI * i / segs;
                pts.Add(new SchematicPoint3(cx + r * Math.Cos(a), cy + r * Math.Sin(a), cz));
            }
            if (addPolygon) AddPolygon(s, pts, 0.0, 0.0, 1.0, role);
            else
            {
                for (int i = 0; i < segs; i++)
                    AddSegment(s, pts[i], pts[(i + 1) % segs], role, false, 1.4);
            }
        }

        private static void AddCircleXZ(
            ConnectionSchematicScene s, double cx, double cy, double cz, double r, SchematicRole role)
        {
            const int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                double a0 = 2.0 * Math.PI * i / segs;
                double a1 = 2.0 * Math.PI * (i + 1) / segs;
                AddSegment(s,
                    new SchematicPoint3(cx + r * Math.Cos(a0), cy, cz + r * Math.Sin(a0)),
                    new SchematicPoint3(cx + r * Math.Cos(a1), cy, cz + r * Math.Sin(a1)),
                    role, false, 1.3);
            }
        }

        private static void AddCircleYZ(
            ConnectionSchematicScene s, double cx, double cy, double cz, double r, SchematicRole role, bool addPolygon = false)
        {
            var pts = new List<SchematicPoint3>();
            const int segs = 16;
            for (int i = 0; i < segs; i++)
            {
                double a = 2.0 * Math.PI * i / segs;
                pts.Add(new SchematicPoint3(cx, cy + r * Math.Cos(a), cz + r * Math.Sin(a)));
            }
            if (addPolygon) AddPolygon(s, pts, 1.0, 0.0, 0.0, role);
            else
            {
                for (int i = 0; i < segs; i++)
                    AddSegment(s, pts[i], pts[(i + 1) % segs], role, false, 1.4);
            }
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static int ClampInt(int value, int min, int max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }
    }
}
