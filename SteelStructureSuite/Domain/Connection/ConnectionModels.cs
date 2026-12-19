using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>二维平面点（mm）</summary>
    public sealed class Point2D
    {
        public double X { get; set; }
        public double Y { get; set; }

        public Point2D() { }
        public Point2D(double x, double y) { X = x; Y = y; }
    }

    /// <summary>钢板零件上的螺栓孔位（局部坐标，mm）</summary>
    public sealed class BoltHole2D
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double DiameterMm { get; set; }
        public string Tag { get; set; } = string.Empty;

        public BoltHole2D() { }
        public BoltHole2D(double x, double y, double diameterMm, string tag = "")
        {
            X = x;
            Y = y;
            DiameterMm = diameterMm;
            Tag = tag;
        }
    }

    /// <summary>节点深化设计完整输入参数</summary>
    public sealed class ConnectionDesignInput
    {
        // --- 工程与节点标识 ---
        public string ConnectionId { get; set; } = "JD-01";
        public string NodeLabel { get; set; } = "梁柱端板刚接节点";
        public string ProjectName { get; set; } = "工业厂房钢结构深化工程";
        public string Designer { get; set; } = "SteelStructureSuite";
        public string Reviewer { get; set; } = "规范复核引擎";
        public ConnectionType ConnectionType { get; set; } = ConnectionType.BeamColumnEndPlateMoment;

        // --- 主次构件截面与材料 ---
        public SectionProfile MainSection { get; set; } = new SectionProfile
        {
            Name = "HW300x300x10x15",
            H = 300,
            B = 300,
            Tw = 10,
            Tf = 15
        };

        public SectionProfile SecondarySection { get; set; } = new SectionProfile
        {
            Name = "HN400x200x8x13",
            H = 400,
            B = 200,
            Tw = 8,
            Tf = 13
        };

        public SteelGrade MainSteelGrade { get; set; } = SteelGrade.Q355;
        public SteelGrade SecondarySteelGrade { get; set; } = SteelGrade.Q355;
        public SteelGrade PlateSteelGrade { get; set; } = SteelGrade.Q355;

        /// <summary>主次构件轴线夹角（度，梁柱正交为 90°，斜撑常为 35°~60°）</summary>
        public double IntersectionAngleDeg { get; set; } = 90.0;

        /// <summary>抗震设防烈度（0=非抗震，6/7/8/9=对应设防烈度）</summary>
        public int SeismicIntensity { get; set; } = 7;

        /// <summary>结构重要性系数 γ0（GB 50017-2017 第 3.2.1 条）</summary>
        public double ImportanceFactorGamma0 { get; set; } = 1.0;

        /// <summary>承载力抗震调整系数 γRE（非抗震为 1.0，抗震连接常取 0.85 或 0.90）</summary>
        public double SeismicFactorGammaRE { get; set; } = 1.0;

        // --- 设计内力（基本组合设计值） ---
        /// <summary>剪力设计值 V (kN)</summary>
        public double ShearKn { get; set; } = 180.0;

        /// <summary>弯矩设计值 M (kN·m)</summary>
        public double MomentKnM { get; set; } = 160.0;

        /// <summary>轴力设计值 N (kN，正为受拉，负为受压)</summary>
        public double AxialKn { get; set; } = 0.0;

        // --- 连接板件构造参数 (mm) ---
        /// <summary>主连接板厚度（端板 / 剪力板 / 节点板 / 柱脚底板）</summary>
        public double PlateThicknessMm { get; set; } = 20.0;

        /// <summary>主连接板宽度</summary>
        public double PlateWidthMm { get; set; } = 220.0;

        /// <summary>主连接板高度 / 长度</summary>
        public double PlateHeightMm { get; set; } = 560.0;

        /// <summary>端板是否外伸（梁柱端板刚接）</summary>
        public bool IsExtendedEndPlate { get; set; } = true;

        /// <summary>外伸端板上伸出高度 (mm)</summary>
        public double EndPlateTopExtensionMm { get; set; } = 80.0;

        /// <summary>外伸端板下伸出高度 (mm)</summary>
        public double EndPlateBottomExtensionMm { get; set; } = 80.0;

        /// <summary>主次梁/剪力板端部安装间隙 (mm)</summary>
        public double EndClearanceMm { get; set; } = 10.0;

        // --- 加劲肋与抗剪键 ---
        public bool HasColumnWebStiffener { get; set; } = true;
        public double ColumnStiffenerThicknessMm { get; set; } = 14.0;
        public bool HasEndPlateStiffener { get; set; } = true;
        public double EndPlateStiffenerThicknessMm { get; set; } = 10.0;
        public bool HasShearKey { get; set; } = false;
        public double ShearKeyHeightMm { get; set; } = 120.0;
        public double ShearKeyThicknessMm { get; set; } = 16.0;

        // --- 螺栓群参数 ---
        public BoltConnectionKind BoltKind { get; set; } = BoltConnectionKind.HighStrengthFriction;
        public BoltGrade BoltGrade { get; set; } = BoltGrade.Grade10_9S;
        public int BoltDiameterMm { get; set; } = 20;
        public int BoltRows { get; set; } = 6;
        public int BoltColumns { get; set; } = 2;

        /// <summary>螺栓沿受力/竖向间距 p (mm)</summary>
        public double BoltPitchMm { get; set; } = 75.0;

        /// <summary>螺栓横向距 g (mm，如端板左右两列间距)</summary>
        public double BoltGaugeMm { get; set; } = 110.0;

        /// <summary>螺栓边距 e1（垂直受力方向至板边，mm）</summary>
        public double EdgeDistanceMm { get; set; } = 45.0;

        /// <summary>螺栓端距 e2（沿受力方向至板端，mm）</summary>
        public double EndDistanceMm { get; set; } = 45.0;

        /// <summary>是否剪切边（影响最小端距 2d0 vs 1.5d0）</summary>
        public bool IsShearedEdge { get; set; } = false;

        public SurfaceTreatment SurfaceTreatment { get; set; } = SurfaceTreatment.Sandblasted;

        /// <summary>传力摩擦面数 nf（单剪面=1，双剪面=2）</summary>
        public int FrictionFacesCount { get; set; } = 1;

        // --- 焊缝参数 ---
        public WeldElectrode WeldElectrode { get; set; } = WeldElectrode.E50;
        public WeldQualityGrade WeldQualityGrade { get; set; } = WeldQualityGrade.Grade2;
        public bool IsFlangeFullPenetrationWeld { get; set; } = true;
        public double FlangeFilletLegMm { get; set; } = 8.0;
        public double WebFilletLegMm { get; set; } = 6.0;
        public double StiffenerFilletLegMm { get; set; } = 8.0;
        public double WeldAccessHoleRadiusMm { get; set; } = 25.0;

        // --- 次梁翼缘切角（Cope） ---
        public bool HasTopCope { get; set; } = false;
        public double TopCopeLengthMm { get; set; } = 120.0;
        public double TopCopeDepthMm { get; set; } = 25.0;
        public bool HasBottomCope { get; set; } = false;
        public double BottomCopeLengthMm { get; set; } = 0.0;
        public double BottomCopeDepthMm { get; set; } = 0.0;
        public double CopeFilletRadiusMm { get; set; } = 15.0;

        // --- 梁拼接翼缘板参数（BeamSpliceBolted） ---
        public double FlangeSplicePlateThicknessMm { get; set; } = 14.0;
        public double FlangeSplicePlateWidthMm { get; set; } = 180.0;
        public double FlangeSplicePlateLengthMm { get; set; } = 560.0;
        public int FlangeBoltRowsPerSide { get; set; } = 3;
        public int FlangeBoltColumns { get; set; } = 2;

        // --- 柱脚混凝土与锚栓参数（ColumnBasePlate） ---
        public string ConcreteGrade { get; set; } = "C30";
        public double FoundationWidthMm { get; set; } = 800.0;
        public double FoundationLengthMm { get; set; } = 800.0;
        public int AnchorBoltDiameterMm { get; set; } = 24;
        public int AnchorBoltCount { get; set; } = 4;
        public BoltGrade AnchorBoltGrade { get; set; } = BoltGrade.AnchorQ355;
        public double AnchorEmbedDepthMm { get; set; } = 600.0;

        // --- 扩展 6 类节点专用参数（双角钢/柱拼接/门刚屋脊/牛腿/相贯管节点/埋入式柱脚） ---
        /// <summary>双角钢肢宽 (mm，用于 BeamColumnDoubleAngleShear)</summary>
        public double DoubleAngleLegMm { get; set; } = 100.0;

        /// <summary>双角钢肢厚 (mm，用于 BeamColumnDoubleAngleShear)</summary>
        public double DoubleAngleThicknessMm { get; set; } = 10.0;

        /// <summary>柱拼接变截面填板厚度 (mm，用于 ColumnSpliceBolted)</summary>
        public double ColumnSpliceFillerThicknessMm { get; set; } = 0.0;

        /// <summary>门式刚架屋面坡度（如 0.10 表示 1:10，用于 PortalFrameRidgeEndPlate）</summary>
        public double RoofSlopeRatio { get; set; } = 0.10;

        /// <summary>悬臂牛腿伸出长度 (mm，用于 CantileverCorbelBracket)</summary>
        public double CorbelCantileverLengthMm { get; set; } = 600.0;

        /// <summary>牛腿根部截面高度 (mm)</summary>
        public double CorbelRootDepthMm { get; set; } = 500.0;

        /// <summary>牛腿端部截面高度 (mm)</summary>
        public double CorbelTipDepthMm { get; set; } = 280.0;

        /// <summary>相贯管节点支管间隙 g (mm，用于 TubularKTJointWelded，GB 50017 第 13 章)</summary>
        public double TubularGapMm { get; set; } = 40.0;

        /// <summary>相贯管节点是否方/矩形管（false=圆管 CHS，true=方管 RHS）</summary>
        public bool IsRectangularTubularJoint { get; set; } = false;

        /// <summary>埋入式柱脚埋入混凝土基础深度 h_e (mm，用于 ColumnBaseEmbedded)</summary>
        public double EmbeddedDepthMm { get; set; } = 900.0;

        /// <summary>埋入式柱脚柱底距基础底面净距/混凝土保护层厚 c (mm)</summary>
        public double EmbeddedConcreteCoverMm { get; set; } = 250.0;

        // --- 扩展 14 类节点专用参数（16G519 / 23G518-1 / JGJ 7 / GB 50017） ---
        /// <summary>贯通/内隔板厚度 (mm)</summary>
        public double DiaphragmThicknessMm { get; set; } = 20.0;

        /// <summary>隔板外伸长度 (mm，贯通式 >=25mm)</summary>
        public double DiaphragmExtensionMm { get; set; } = 35.0;

        /// <summary>电渣焊浇筑/焊接孔径 (mm)</summary>
        public double EswHoleDiameterMm { get; set; } = 35.0;

        /// <summary>H 柱弱轴横向加劲肋伸出柱翼缘长度 (mm)</summary>
        public double WeakAxisStiffenerOutreachMm { get; set; } = 60.0;

        /// <summary>梁端加腋模式（下加腋/上加腋/双侧加腋）</summary>
        public HaunchMode HaunchMode { get; set; } = HaunchMode.Bottom;

        /// <summary>梁端加腋长度 (mm)</summary>
        public double HaunchLengthMm { get; set; } = 450.0;

        /// <summary>梁端加腋高度 (mm)</summary>
        public double HaunchDepthMm { get; set; } = 250.0;

        /// <summary>梁端加腋板厚 (mm)</summary>
        public double HaunchPlateThicknessMm { get; set; } = 14.0;

        /// <summary>梁腹板开洞形状（圆/矩形）</summary>
        public WebOpeningShape OpeningShape { get; set; } = WebOpeningShape.Circular;

        /// <summary>开洞宽度或圆洞直径 (mm)</summary>
        public double OpeningWidthMm { get; set; } = 180.0;

        /// <summary>开洞高度 (mm，矩形洞用)</summary>
        public double OpeningHeightMm { get; set; } = 160.0;

        /// <summary>洞口中心距梁端距离 (mm)</summary>
        public double OpeningDistFromEndMm { get; set; } = 650.0;

        /// <summary>开洞补强板厚度 (mm)</summary>
        public double OpeningReinforceThicknessMm { get; set; } = 10.0;

        /// <summary>钢管混凝土柱节点形式（外环板/内环板/穿心牛腿）</summary>
        public CfstRingMode CfstRingMode { get; set; } = CfstRingMode.ExternalRing;

        /// <summary>环板外伸宽度 (mm)</summary>
        public double RingPlateOutreachMm { get; set; } = 120.0;

        /// <summary>穿心牛腿单侧贯穿伸出长度 (mm)</summary>
        public double ThroughCorbelLengthMm { get; set; } = 450.0;

        /// <summary>柱截面转换拼接类型</summary>
        public ColumnTransitionKind TransitionKind { get; set; } = ColumnTransitionKind.BoxToH;

        /// <summary>柱截面转换过渡段长度 (mm)</summary>
        public double TransitionZoneLengthMm { get; set; } = 600.0;

        /// <summary>方钢管相贯节点布置（间隙/搭接）</summary>
        public RhsJointLayout RhsLayout { get; set; } = RhsJointLayout.Gap;

        /// <summary>焊接空心球是否带肋</summary>
        public bool SphereWithRib { get; set; } = true;

        /// <summary>网架球体直径 D (mm)</summary>
        public double SphereDiameterMm { get; set; } = 300.0;

        /// <summary>网架球体壁厚 t (mm)</summary>
        public double SphereWallThicknessMm { get; set; } = 12.0;

        /// <summary>主次梁高差支托高度 (mm)</summary>
        public double BeamCopeDropMm { get; set; } = 80.0;

        /// <summary>偏心支撑耗能梁段长度 e (mm)</summary>
        public double EccentricLinkLengthMm { get; set; } = 900.0;

        /// <summary>耗能梁段加劲肋间距 (mm)</summary>
        public double LinkStiffenerSpacingMm { get; set; } = 220.0;

        /// <summary>钢支座类型</summary>
        public BearingSupportKind BearingKind { get; set; } = BearingSupportKind.Spherical;

        /// <summary>檩托板是否带加劲肋</summary>
        public bool PurlinBracketWithStiffener { get; set; } = true;

        // ==================== 2.4.0 新增 5 类高阶节点驱动参数 ====================

        /// <summary>铸钢多肢汇交节点汇交肢数（2~8）</summary>
        public int CastLegCount { get; set; } = 4;

        /// <summary>铸钢多肢汇交节点过渡倒角半径 R (mm)</summary>
        public double CastTransitionRadiusMm { get; set; } = 80.0;

        /// <summary>铸钢本体壁厚 (mm)</summary>
        public double CastWallThicknessMm { get; set; } = 24.0;

        /// <summary>铸钢等壁厚焊接坡口段长度 (mm)</summary>
        public double CastBevelNeckLengthMm { get; set; } = 160.0;

        /// <summary>粘滞阻尼器双耳板销轴直径 d (mm)</summary>
        public double DamperPinDiameterMm { get; set; } = 70.0;

        /// <summary>粘滞阻尼器双耳板销孔直径 d0 (mm，与销轴间隙 0.5~1.0 mm)</summary>
        public double DamperPinHoleDiameterMm { get; set; } = 70.8;

        /// <summary>粘滞阻尼器单侧耳板厚度 t (mm)</summary>
        public double DamperEarThicknessMm { get; set; } = 28.0;

        /// <summary>粘滞阻尼器耳板销孔端距 a (mm，要求 a ≥ 1.35 d0)</summary>
        public double DamperEarEndDistMm { get; set; } = 110.0;

        /// <summary>粘滞阻尼器耳板销孔边距 c (mm，要求 c ≥ 1.0 d0)</summary>
        public double DamperEarEdgeDistMm { get; set; } = 85.0;

        /// <summary>粘滞阻尼器孔周补强环板厚度 (mm)</summary>
        public double DamperHoleReinforceThicknessMm { get; set; } = 12.0;

        /// <summary>圆管空间 KK 型节点面间夹角 φ (deg)</summary>
        public double KkOutOfPlaneAngleDeg { get; set; } = 60.0;

        /// <summary>圆管空间 KK 型节点纵向间隙 g1 (mm)</summary>
        public double KkLongitudinalGapMm { get; set; } = 50.0;

        /// <summary>圆管空间 KK 型节点两平面支管横向净距 g2 (mm，要求 ≥ 20~30 mm)</summary>
        public double KkTransverseGapMm { get; set; } = 35.0;

        /// <summary>钢桥 U 肋过横隔板切口型式（苹果形 / 钥匙孔形）</summary>
        public URibCutoutKind URibCutoutKind { get; set; } = URibCutoutKind.Apple;

        /// <summary>正交异性钢桥面板顶板厚度 (mm)</summary>
        public double DeckPlateThicknessMm { get; set; } = 16.0;

        /// <summary>闭口 U 肋高度 (mm)</summary>
        public double URibHeightMm { get; set; } = 280.0;

        /// <summary>闭口 U 肋上口宽度 (mm)</summary>
        public double URibTopWidthMm { get; set; } = 300.0;

        /// <summary>闭口 U 肋下口宽度 (mm)</summary>
        public double URibBottomWidthMm { get; set; } = 170.0;

        /// <summary>闭口 U 肋壁厚 (mm)</summary>
        public double URibWallThicknessMm { get; set; } = 8.0;

        /// <summary>U 肋过横隔板弧形切口半径 R (mm，要求 25~35 mm)</summary>
        public double URibCutoutRadiusMm { get; set; } = 30.0;

        /// <summary>X 形交叉支撑上下错层过板净距 (mm)</summary>
        public double XBraceCrossingClearanceMm { get; set; } = 20.0;

        /// <summary>X 形交叉支撑斜撑夹角 (deg)</summary>
        public double XBraceCrossingAngleDeg { get; set; } = 45.0;
    }

    /// <summary>单步规范验算明细</summary>
    public sealed class CalculationStep
    {
        public string StepId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string ClauseReference { get; set; } = string.Empty;
        public string Formula { get; set; } = string.Empty;
        public string Substitution { get; set; } = string.Empty;
        public double DemandValue { get; set; }
        public double CapacityValue { get; set; }
        public string Unit { get; set; } = string.Empty;
        public double UtilizationRatio { get; set; }
        public CheckSeverity Status { get; set; } = CheckSeverity.Pass;
        public string Remark { get; set; } = string.Empty;
    }

    /// <summary>节点钢板零件清单项（用于 BOM 与零件加工详图）</summary>
    public sealed class ConnectionPlatePart
    {
        public string PartMark { get; set; } = "PL-1";
        public string Role { get; set; } = string.Empty;
        public SteelGrade SteelGrade { get; set; } = SteelGrade.Q355;
        public double ThicknessMm { get; set; }
        public double WidthMm { get; set; }
        public double LengthMm { get; set; }
        public int Quantity { get; set; } = 1;
        public double NetAreaMm2 { get; set; }
        public double GrossWeightKg { get; set; }
        public double NetWeightKg { get; set; }
        public List<BoltHole2D> Holes { get; set; } = new List<BoltHole2D>();
        public List<Point2D> OutlinePolygon { get; set; } = new List<Point2D>();

        /// <summary>零件板形类别（Rect / Polygon / CircularFlange / SlottedEndPlate / PinEarPlate / SphereNode，空值按多边形或矩形自动识别）</summary>
        public string ShapeKind { get; set; } = string.Empty;

        /// <summary>圆形法兰或空心球外径 (mm，仅环形/圆形零件使用)</summary>
        public double OuterDiameterMm { get; set; }

        /// <summary>圆形法兰或加劲环内孔直径 (mm，>0 时在 SVG 中绘制内圆)</summary>
        public double InnerDiameterMm { get; set; }

        /// <summary>圆周螺栓分布圆直径 PCD (mm，>0 时在 SVG 中绘制点划线分布圆)</summary>
        public double BoltCircleDiameterMm { get; set; }

        /// <summary>内切槽或开孔多边形轮廓（如带切槽端板/工艺开孔，局部坐标 mm）</summary>
        public List<Point2D> CutoutPolygon { get; set; } = new List<Point2D>();
    }

    /// <summary>节点螺栓清单项（用于 BOM 与采购汇总）</summary>
    public sealed class ConnectionBoltBillItem
    {
        public string Specification { get; set; } = string.Empty;
        public string Standard { get; set; } = string.Empty;
        public BoltGrade Grade { get; set; } = BoltGrade.Grade10_9S;
        public int DiameterMm { get; set; }
        public double HoleDiameterMm { get; set; }
        public int LengthMm { get; set; }
        public double GripThicknessMm { get; set; }
        public int Quantity { get; set; }
        public double UnitWeightKg { get; set; }
        public double TotalWeightKg { get; set; }
    }

    /// <summary>节点深化完整计算结果</summary>
    public sealed class ConnectionCalculationResult
    {
        public ConnectionDesignInput Input { get; set; }
        public DateTime CalculatedAtUtc { get; set; } = DateTime.UtcNow;
        public Dictionary<string, string> MaterialSummary { get; set; } = new Dictionary<string, string>();
        public List<CalculationStep> Steps { get; set; } = new List<CalculationStep>();
        public double MaxUtilizationRatio { get; set; }
        public bool IsStrengthSafe { get; set; }
        public string SummaryConclusion { get; set; } = string.Empty;
        public int RecommendedBoltLengthMm { get; set; }
        public double TotalPlateWeightKg { get; set; }
        public double TotalBoltWeightKg { get; set; }
        public List<ConnectionPlatePart> PlateParts { get; set; } = new List<ConnectionPlatePart>();
        public List<ConnectionBoltBillItem> BoltBillItems { get; set; } = new List<ConnectionBoltBillItem>();
    }

    /// <summary>规范复核单条审查意见</summary>
    public sealed class ReviewFinding
    {
        public string FindingId { get; set; } = string.Empty;
        public string Domain { get; set; } = string.Empty;
        public string CodeClause { get; set; } = string.Empty;
        public CheckSeverity Severity { get; set; } = CheckSeverity.Pass;
        public string Title { get; set; } = string.Empty;
        public string ActualValue { get; set; } = string.Empty;
        public string RequiredValue { get; set; } = string.Empty;
        public string Recommendation { get; set; } = string.Empty;
    }

    /// <summary>节点深化规范复核总结果</summary>
    public sealed class ConnectionReviewResult
    {
        public string ConnectionId { get; set; } = string.Empty;
        public DateTime ReviewedAtUtc { get; set; } = DateTime.UtcNow;
        public CheckSeverity OverallStatus { get; set; } = CheckSeverity.Pass;
        public int PassCount { get; set; }
        public int WarningCount { get; set; }
        public int FailCount { get; set; }
        public List<ReviewFinding> Findings { get; set; } = new List<ReviewFinding>();
        public string ExecutiveSummary { get; set; } = string.Empty;
    }
}
