using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Models
{
    public class StructurePresetItem
    {
        public string Name { get; set; }
        public double Span { get; set; }
        public double Length { get; set; }
        public double Height { get; set; }
        public double SubHeight { get; set; }
        public int BayCount { get; set; } = 2;
        public string ColSec { get; set; }
        public string BeamSec { get; set; }
        public string BraceSec { get; set; }
        public SupportRootType? SupportRoot { get; set; }
        public bool? SupportInverted { get; set; }
        public PipeClampType? PipeClamp { get; set; }
        public double? PipeNominalDia { get; set; }
        public int? PipeCount { get; set; }
    }

    [Serializable]
    public class SteelStructureParams
    {
        public string Tag { get; set; } = "ST-101";
        public ParametricStructureType StructureType { get; set; } = ParametricStructureType.PortalFrame;

        [XmlIgnore]
        public Point3d Origin { get; set; } = Point3d.Origin;

        public double OriginX
        {
            get => Origin.X;
            set => Origin = new Point3d(value, Origin.Y, Origin.Z);
        }

        public double OriginY
        {
            get => Origin.Y;
            set => Origin = new Point3d(Origin.X, value, Origin.Z);
        }

        public double OriginZ
        {
            get => Origin.Z;
            set => Origin = new Point3d(Origin.X, Origin.Y, value);
        }

        public double Span { get; set; } = 3000.0;
        public double Length { get; set; } = 1500.0;
        public double Height { get; set; } = 3600.0;
        public double SubHeight { get; set; } = 1800.0;
        public string ColumnSection { get; set; } = "HW200x200x8x12";
        public string BeamSection { get; set; } = "HW200x200x8x12";
        public string BraceSection { get; set; } = "L100x100x8";
        public string Material { get; set; } = "Q355B";
        public double RotationRad { get; set; } = 0.0;
        public double EndPointOffsetZ { get; set; } = 0.0;
        public int BayCount { get; set; } = 2;
        public bool UseCurveFrame { get; set; }
        public bool HelixCounterClockwise { get; set; } = true;
        public double TopRadius { get; set; }
        /// <summary>锁定拾取点标高：Jig 拾取时只采用 XY，Z 强制使用 OriginZ。</summary>
        public bool LockBaseElevation { get; set; }
        /// <summary>截面相对目标标高的对齐基准。</summary>
        public SectionAlignment SectionAlign { get; set; } = SectionAlignment.Center;
        /// <summary>型钢绕纵轴的放置方向（侧立/平放）。</summary>
        public SectionPlacementOrientation SectionOrientation { get; set; } = SectionPlacementOrientation.Vertical;
        /// <summary>平面基线横向对齐方式（中心/左侧/右侧）。</summary>
        public PlanBaselineAlignment PlanAlign { get; set; } = PlanBaselineAlignment.Center;

        /// <summary>
        /// 连续绘制栏杆第 2 段及以后跳过起始立柱与起始底板（仅运行时生效，不写入 XData）。
        /// </summary>
        [XmlIgnore]
        public bool SkipStartPost { get; set; }

        // ---- 单根型钢底部基础/柱脚 ----
        public ColumnBaseType BaseType { get; set; } = ColumnBaseType.None;
        public double BasePlateThickness { get; set; } = 20.0;
        public double BasePlateMargin { get; set; } = 120.0;
        public double BaseStiffenerHeight { get; set; } = 180.0;
        public double AnchorBoltDia { get; set; } = 24.0;
        public int AnchorBoltCount { get; set; } = 4;
        public double PedestalWidth { get; set; } = 600.0;
        public double PedestalLength { get; set; } = 600.0;
        public double PedestalDepth { get; set; } = 600.0;

        // ---- 管道支吊架专属参数（HG/T 21629, 25S402） ----
        /// <summary>支吊架生根形式（钢结构焊接 / 膨胀螺栓锚板 / 化学螺栓锚板 / 地面底板 / 预埋板）。</summary>
        public SupportRootType SupportRoot { get; set; } = SupportRootType.WallExpansionPlate;
        /// <summary>是否倒装/吊装（倒L、倒T、倒门、上斜撑三角架）。</summary>
        public bool SupportInverted { get; set; }
        /// <summary>配套管卡/管部附件形式。</summary>
        public PipeClampType PipeClamp { get; set; } = PipeClampType.UBolt;
        /// <summary>所托管道公称管径 DN (mm)。</summary>
        public double PipeNominalDia { get; set; } = 100.0;
        /// <summary>并排管道数量（1~6）。</summary>
        public int PipeCount { get; set; } = 1;
        /// <summary>并排管道中心距 (mm)；为 0 时按横梁净长自动均布。</summary>
        public double PipeSpacing { get; set; } = 0.0;
        /// <summary>各管卡沿横杆的自定义局部 X 坐标序列化串（逗号分隔，空串表示自动均布）。</summary>
        public string PipeClampPositionsSerialized { get; set; } = string.Empty;

        // ---- 自由组合体逻辑编组信息 ----
        /// <summary>所属组合体唯一标识（空字符串表示未编组）。</summary>
        public string AssemblyGroupId { get; set; } = string.Empty;
        /// <summary>所属组合体独立编号/名称（如 ZH-001）。</summary>
        public string AssemblyGroupName { get; set; } = string.Empty;

        /// <summary>楼梯成套布置形式（单跑 / 一字单跑带中间平台 / 双跑平行折返 / 双跑L形转角）。</summary>
        public StairLayoutMode StairLayout { get; set; } = StairLayoutMode.SingleFlight;
        /// <summary>双跑楼梯折返/转角方向：false=向右(顺时针)，true=向左(逆时针镜像)。</summary>
        public bool StairTurnLeft { get; set; } = false;
        /// <summary>双跑平行折返楼梯梯井净距 (mm)，0 表示按梯宽×0.18自动取值(150~300mm)。</summary>
        public double StairWellGap { get; set; } = 0.0;

        // ---- 参数化钢板专属属性 ----
        /// <summary>钢板轮廓形态（矩形 / 异形多边形）。</summary>
        public SteelPlateShapeMode PlateShapeMode { get; set; } = SteelPlateShapeMode.Rectangle;
        /// <summary>钢板空间放置姿态（水平板 / 竖向板）。</summary>
        public SteelPlateOrientation PlateOrientation { get; set; } = SteelPlateOrientation.Horizontal;
        /// <summary>钢板表面型式（普通光面钢板 / 花纹钢板）。</summary>
        public SteelPlateSurfaceType PlateSurfaceType { get; set; } = SteelPlateSurfaceType.Plain;
        /// <summary>钢板厚度 (mm)。</summary>
        public double PlateThickness { get; set; } = 12.0;
        /// <summary>瓦楞/折板波高 (mm)，0 表示平直钢板。</summary>
        public double PlateWaveHeight { get; set; } = 0.0;
        /// <summary>瓦楞/折板波长 (mm)，0 表示平直钢板。</summary>
        public double PlateWaveLength { get; set; } = 0.0;
        /// <summary>三角堰单个 V 型缺口顶宽 (mm)。</summary>
        public double PlateWeirNotchWidth { get; set; } = 120.0;
        /// <summary>三角堰单个 V 型缺口深度 (mm)。</summary>
        public double PlateWeirNotchDepth { get; set; } = 60.0;
        /// <summary>三角堰 V 型缺口数量（均布于堰板顶边）。</summary>
        public int PlateWeirNotchCount { get; set; } = 4;
        /// <summary>锥形泥斗底口长 (mm)。</summary>
        public double PlateBottomWidth { get; set; } = 300.0;
        /// <summary>锥形泥斗底口宽 (mm)。</summary>
        public double PlateBottomLength { get; set; } = 300.0;
        /// <summary>异形多边形钢板相对 Origin 局部二维轮廓点序列化字符串（格式: x1,y1;x2,y2;...）。</summary>
        public string PlateContourSerialized { get; set; } = string.Empty;

        // ---- 参数化钢板附属螺栓 ----
        private double _plateBoltDiameter = 20.0;
        private string _plateBoltDesignation = "M20";

        /// <summary>是否在钢板上附加参数化螺栓组。</summary>
        public bool PlateBoltEnabled { get; set; }
        /// <summary>螺栓公称直径 (mm)，如 16/20/24；修改时自动同步标准规格代号。</summary>
        public double PlateBoltDiameter
        {
            get => _plateBoltDiameter;
            set
            {
                double dia = value > 0 ? value : 20.0;
                _plateBoltDiameter = dia;
                if (string.IsNullOrWhiteSpace(_plateBoltDesignation) ||
                    TryParseNominalDiameterFromDesignation(_plateBoltDesignation) != (int)Math.Round(dia))
                {
                    _plateBoltDesignation = $"M{(int)Math.Round(dia)}";
                }
            }
        }
        /// <summary>标准螺栓规格代号（如 M20 / M24 / M16C / M20T / M24A）；修改时自动同步公称直径。</summary>
        public string PlateBoltDesignation
        {
            get => string.IsNullOrWhiteSpace(_plateBoltDesignation)
                ? $"M{(int)Math.Round(Math.Max(8.0, _plateBoltDiameter))}"
                : _plateBoltDesignation;
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    _plateBoltDesignation = $"M{(int)Math.Round(Math.Max(8.0, _plateBoltDiameter))}";
                    return;
                }
                string trimmed = value.Trim();
                _plateBoltDesignation = trimmed;
                int parsedDia = TryParseNominalDiameterFromDesignation(trimmed);
                if (parsedDia > 0)
                {
                    _plateBoltDiameter = parsedDia;
                }
            }
        }
        /// <summary>螺栓性能等级（如 4.8 / 8.8S / 10.9S / Q235B锚栓）。</summary>
        public string PlateBoltGrade { get; set; } = "10.9S";
        /// <summary>螺栓行数（沿板宽/板高方向）。</summary>
        public int PlateBoltRows { get; set; } = 2;
        /// <summary>螺栓列数（沿板长方向）。</summary>
        public int PlateBoltColumns { get; set; } = 2;
        /// <summary>螺栓中心距板边的最小边距 (mm)。</summary>
        public double PlateBoltEdgeMargin { get; set; } = 50.0;
        /// <summary>螺栓长度 (mm)；0 表示按板厚与规格自动计算。</summary>
        public double PlateBoltLength { get; set; }

        [XmlIgnore]
        public bool HasAssemblyGroup => !string.IsNullOrWhiteSpace(AssemblyGroupId);

        [XmlIgnore]
        public bool IsPipeSupport =>
            StructureType == ParametricStructureType.PipeCantileverSupport ||
            StructureType == ParametricStructureType.PipeTriangularSupport ||
            StructureType == ParametricStructureType.PipeLFrameSupport ||
            StructureType == ParametricStructureType.PipeTFrameSupport ||
            StructureType == ParametricStructureType.PipePortalSupport ||
            StructureType == ParametricStructureType.PipeSingleRodHanger ||
            StructureType == ParametricStructureType.PipeDoubleRodHanger ||
            StructureType == ParametricStructureType.PipeTrunnionSupport ||
            StructureType == ParametricStructureType.PipeAdjustableSupport ||
            StructureType == ParametricStructureType.PipeSpringHanger ||
            StructureType == ParametricStructureType.PipeConstantSpringHanger ||
            StructureType == ParametricStructureType.PipeGuideStopSupport ||
            StructureType == ParametricStructureType.PipeAnchorFixedSupport ||
            StructureType == ParametricStructureType.PipeSlidingPtfeShoe ||
            StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport ||
            StructureType == ParametricStructureType.PipeRiserClampSupport ||
            StructureType == ParametricStructureType.PipeSwayBraceSnubber;
        public double FrameXx { get; set; } = 1.0;
        public double FrameXy { get; set; }
        public double FrameXz { get; set; }
        public double FrameYx { get; set; }
        public double FrameYy { get; set; } = 1.0;
        public double FrameYz { get; set; }
        public double FrameZx { get; set; }
        public double FrameZy { get; set; }
        public double FrameZz { get; set; } = 1.0;

        [XmlIgnore]
        public Vector3d FrameX
        {
            get => new Vector3d(FrameXx, FrameXy, FrameXz);
            set
            {
                FrameXx = value.X;
                FrameXy = value.Y;
                FrameXz = value.Z;
            }
        }

        [XmlIgnore]
        public Vector3d FrameY
        {
            get => new Vector3d(FrameYx, FrameYy, FrameYz);
            set
            {
                FrameYx = value.X;
                FrameYy = value.Y;
                FrameYz = value.Z;
            }
        }

        [XmlIgnore]
        public Vector3d FrameZ
        {
            get => new Vector3d(FrameZx, FrameZy, FrameZz);
            set
            {
                FrameZx = value.X;
                FrameZy = value.Y;
                FrameZz = value.Z;
            }
        }

        /// <summary>节点切平持久化记录（仅记录端头裁剪参数，绝不改动构件原始轴线与 BOM 长度）。</summary>
        public List<MemberTrimRecord> TrimRecords { get; set; } = new List<MemberTrimRecord>();

        [XmlIgnore]
        public double RotationDeg
        {
            get => Math.Round(RotationRad * 180.0 / Math.PI, 1);
            set => RotationRad = value * Math.PI / 180.0;
        }

        public string StructureTypeDisplayName
        {
            get
            {
                switch (StructureType)
                {
                    case ParametricStructureType.PortalFrame: return "单跨门式刚架";
                    case ParametricStructureType.MultiSpanPortalFrame: return "多跨连续门式刚架";
                    case ParametricStructureType.BracedFrame: return "带人字斜撑框架";
                    case ParametricStructureType.DoubleTierFrame: return "双层管廊支架";
                    case ParametricStructureType.MultiBaySpaceFrame: return "多层空间装置钢框架";
                    case ParametricStructureType.CantileverBracket: return "悬臂三角托架";
                    case ParametricStructureType.SpacePlatform: return "四柱空间检修钢平台";
                    case ParametricStructureType.CantileverWalkway: return "悬挑走道平台(带护栏)";
                    case ParametricStructureType.RoofTruss: return "双坡屋面钢桁架";
                    case ParametricStructureType.PipeBridgeTruss: return "空间管廊桁架桥";
                    case ParametricStructureType.SpiralStair: return "储罐连续螺旋盘梯";
                    case ParametricStructureType.StraightStair: return "直跑钢斜梯(带双侧扶手)";
                    case ParametricStructureType.SafetyCagedLadder: return "带安全护笼钢直梯";
                    case ParametricStructureType.HandrailGuardrail: return "平台安全栏杆扶手";
                    case ParametricStructureType.LinearSteelMember: return "直线型钢(梁/柱/撑)";
                    case ParametricStructureType.ArcSteelMember: return "弧形型钢";
                    case ParametricStructureType.SpiralSteelMember: return "螺旋型钢";
                    case ParametricStructureType.SteelColumn: return "型钢立柱";
                    case ParametricStructureType.SteelPlate: return "参数化钢板";
                    case ParametricStructureType.PipeCantileverSupport: return "悬臂管架 (D2/D3/G11)";
                    case ParametricStructureType.PipeTriangularSupport: return "三角管架 (D5/D6/G12)";
                    case ParametricStructureType.PipeLFrameSupport: return "L形/倒L形管架 (D7/G13)";
                    case ParametricStructureType.PipeTFrameSupport: return "T形/倒T形管架 (D12/G4)";
                    case ParametricStructureType.PipePortalSupport: return "门形/倒门形管架 (D8/D13/G5)";
                    case ParametricStructureType.PipeSingleRodHanger: return "单杆管道吊架 (25S402)";
                    case ParametricStructureType.PipeDoubleRodHanger: return "双杆管道吊架 (25S402)";
                    case ParametricStructureType.PipeTrunnionSupport: return "管道耳轴支腿 (F2/F3)";
                    case ParametricStructureType.PipeAdjustableSupport: return "可调管道支架 (H1/H2)";
                    case ParametricStructureType.PipeSpringHanger: return "可变弹簧支吊架 (VS/TD)";
                    case ParametricStructureType.PipeConstantSpringHanger: return "恒力弹簧支吊架 (PH/LH)";
                    case ParametricStructureType.PipeGuideStopSupport: return "导向限位管架 (J1/J2/J3)";
                    case ParametricStructureType.PipeAnchorFixedSupport: return "刚性固定管架 (G1/G2/J8)";
                    case ParametricStructureType.PipeSlidingPtfeShoe: return "PTFE滑动管托 (E1/E2)";
                    case ParametricStructureType.PipeCryogenicInsulatedSupport: return "保冷隔热管托 (E6/E7)";
                    case ParametricStructureType.PipeRiserClampSupport: return "垂直立管管夹 (F1/F4)";
                    case ParametricStructureType.PipeSwayBraceSnubber: return "刚性拉撑防振架 (A6/B4)";
                    case ParametricStructureType.VesselSupport: return "卧式容器鞍式支座";
                    case ParametricStructureType.TowerCircularPlatform: return "塔器环形检修平台(HG/T)";
                    case ParametricStructureType.VerticalVesselSkirt: return "立式塔器钢裙座(NB/T)";
                    case ParametricStructureType.PipeShoeSupport: return "化工管道加劲管托(HG/T)";
                    case ParametricStructureType.TankRoofHandrail: return "储罐拱顶环形栏杆(SH/T)";
                    case ParametricStructureType.SubstationGantryFrame: return "变电站A字龙门构架(DL/T)";
                    case ParametricStructureType.CableTrenchSupport: return "电力电缆沟多层支架(DL/T)";
                    case ParametricStructureType.CraneRunwayGirder: return "冶金重型吊车梁(16G519)";
                    case ParametricStructureType.CrossBracingFrame: return "冶金柱间交叉支撑(19G518)";
                    case ParametricStructureType.SubstationLightningMast: return "变电站独立避雷针塔(DL/T)";
                    case ParametricStructureType.SubstationEquipmentSupport: return "变电站一次设备支架(DL/T)";
                    case ParametricStructureType.SubstationBusbarBridge: return "变电站管母线支撑架(DL/T)";
                    case ParametricStructureType.SubstationTransformerFirewallFrame: return "主变防火墙钢骨架(DL/T)";
                    case ParametricStructureType.SubstationGISPlatform: return "GIS室检修钢平台(DL/T)";
                    case ParametricStructureType.SubstationTransformerGantry: return "主变门型出线构架(DL/T)";
                    case ParametricStructureType.SubstationCapacitorRack: return "电容器组钢构架(DL/T)";
                    case ParametricStructureType.SubstationCableBridge: return "变电站架空电缆桥架柱(DL/T)";
                    case ParametricStructureType.GableEndWindColumnFrame: return "山墙抗风柱框架(GB 51022)";
                    case ParametricStructureType.MezzanineCompositeFrame: return "厂房钢夹层楼盖框架(GB 50017)";
                    case ParametricStructureType.CrossoverStairBridge: return "跨线过桥双侧钢梯(GB 4053)";
                    case ParametricStructureType.CantileverInspectionPlatform: return "设备高空悬挑检修平台(GB 4053)";
                    case ParametricStructureType.HeatExchangerRackFrame: return "换热器抽芯钢框架(SH/T 3070)";
                    case ParametricStructureType.FlareStackGuyedTower: return "化工格构火炬塔架(SH/T 3070)";
                    case ParametricStructureType.ConveyorGalleryTruss: return "皮带机通廊钢桁架(GB 50017)";
                    case ParametricStructureType.SpaceBarrelVaultTruss: return "柱面网壳拱形屋盖(JGJ 7)";
                    case ParametricStructureType.SubstationSwitchyardAssembly: return "变电站配电区成套构架组合";
                    case ParametricStructureType.IndustrialCorridorAssembly: return "装置管廊+走道+梯道成套组合";
                    case ParametricStructureType.PlatformAssembly: return "钢平台成套(柱+梁+板+栏杆+梯)";
                    case ParametricStructureType.ColumnRowAssembly: return "厂房柱列(柱+支撑+吊车梁+系杆)";
                    case ParametricStructureType.PipeRackAssembly: return "管廊成套区段(多层按跨数)";
                    case ParametricStructureType.StairAssembly: return "楼梯成套(梯梁+踏步+扶手+平台)";
                    case ParametricStructureType.PortalHallAssembly: return "轻钢厂房成套(多榀门架+檩条+支撑)";
                    case ParametricStructureType.WalkwayBridgeAssembly: return "连廊通廊成套(支墩+主梁+板+双侧栏杆)";
                    case ParametricStructureType.EquipmentFrameAssembly: return "设备框架成套(多层多跨+平台+护栏)";
                    case ParametricStructureType.CanopyAssembly: return "钢雨棚成套(多榀立柱+悬挑梁+檩条)";
                    case ParametricStructureType.SteelBoxGirderBridge: return "单箱双室钢箱梁桥";
                    case ParametricStructureType.SteelTiedArchBridge: return "系杆拱桥（钢管拱）";
                    case ParametricStructureType.SteelTrussGirderBridge: return "钢桁梁桥";
                    case ParametricStructureType.SteelBoxGirderBridgeSingleCell: return "单箱单室钢箱梁桥";
                    case ParametricStructureType.SteelBoxGirderBridgeMultiCell: return "单箱多室钢箱梁桥";
                    case ParametricStructureType.SteelBoxGirderBridgeStreamlined: return "扁平流线型钢箱梁桥";
                    case ParametricStructureType.SlabSpiralStair: return "无中柱板式钢螺旋梯";
                    case ParametricStructureType.GratingPlateLayout: return "平台钢格栅板排板";
                    case ParametricStructureType.RoofAccessLadder: return "屋面/上吊车钢直梯与斜梯";
                    case ParametricStructureType.AngleSteelRoofTruss: return "双角钢钢屋架";
                    case ParametricStructureType.SteelTransferGirderTruss: return "抽柱大跨钢托架";
                    case ParametricStructureType.RoofSkylightFrame: return "纵向/横向钢天窗架";
                    case ParametricStructureType.SteppedLatticeColumn: return "冶金格构式阶形柱";
                    case ParametricStructureType.CraneTrussGirderBrake: return "桁架式钢吊车梁与制动桁架";
                    case ParametricStructureType.SphericalTankLegSupport: return "球形储罐支柱与拉杆体系";
                    case ParametricStructureType.TransmissionLineTower: return "架空输电线路铁塔";
                    case ParametricStructureType.SteelConcreteCompositeGirderBridge: return "钢混叠合梁桥";
                    case ParametricStructureType.SteelBridgePierCapBeam: return "独柱/门式钢桥墩与钢盖梁";
                    case ParametricStructureType.BulkTransferStationFrame: return "散料输送转运站钢结构框架";
                    case ParametricStructureType.BoilerSteelFrame: return "火电大型锅炉钢架";
                    case ParametricStructureType.OffshoreJacketFoundation: return "海上风电导管架基础与过渡段";
                    case ParametricStructureType.TubularTransmissionTower500kV: return "500kV双回路直线钢管塔";
                    case ParametricStructureType.SubstationGantry500kV: return "500kV变电站多跨联合构架";
                    case ParametricStructureType.GantryEndColumn500kV: return "500kV构架三肢钢管端柱(GZ-1)";
                    case ParametricStructureType.GantryMidColumn500kV: return "500kV构架双肢人字中柱(GZ-2)";
                    case ParametricStructureType.GantryLatticeBeam500kV: return "500kV三角形格构挂线横梁(GL-1)";
                    case ParametricStructureType.GantryBeamWalkway500kV: return "构架梁上格栅检修走道(GDB)";
                    case ParametricStructureType.GantryGroundWirePost500kV: return "500kV构架柱顶避雷线柱(DZ-1)";
                    case ParametricStructureType.TaperedLightningRod500kV: return "500kV多段变径法兰避雷针(BLZ-1)";
                    case ParametricStructureType.GantryAccessLadder500kV: return "500kV构架爬梯与防坠落装置(GT)";
                    case ParametricStructureType.DirectAirCoolingPlatform: return "直接空冷岛ACC A型钢平台";
                    case ParametricStructureType.CoalBunkerSteelHopper: return "火电厂原煤斗(上方下圆钢煤斗)";
                    case ParametricStructureType.LoadingRackPlatform: return "汽车/火车鹤管装卸栈台";
                    case ParametricStructureType.BlastFurnaceSteelFrame: return "高炉炉体框架与热风炉平台";
                    case ParametricStructureType.EspScrReactorSteelFrame: return "除尘器/脱硫脱硝反应器钢架";
                    case ParametricStructureType.CableStayedBridgePylonAnchor: return "斜拉桥钢索塔与钢锚箱";
                    case ParametricStructureType.HighwaySignGantry: return "高速跨线门架(ETC/情报板)";
                    case ParametricStructureType.RebarTrussDeckUnit: return "钢筋桁架楼承板单元";
                    case ParametricStructureType.RidgeVentilatorFrame: return "屋脊/顺坡自然通风气楼骨架";
                    case ParametricStructureType.FlexibleCablePvSupport: return "柔性索光伏支架";
                    default: return "参数化钢结构";
                }
            }
        }

        /// <summary>功能区与模型树使用的工业大类</summary>
        public string CategoryName
        {
            get
            {
                switch (StructureType)
                {
                    case ParametricStructureType.PortalFrame:
                    case ParametricStructureType.MultiSpanPortalFrame:
                    case ParametricStructureType.BracedFrame:
                    case ParametricStructureType.DoubleTierFrame:
                    case ParametricStructureType.MultiBaySpaceFrame:
                    case ParametricStructureType.RoofTruss:
                    case ParametricStructureType.GableEndWindColumnFrame:
                    case ParametricStructureType.MezzanineCompositeFrame:
                        return "厂房与装置框架";
                    case ParametricStructureType.SpacePlatform:
                    case ParametricStructureType.CantileverBracket:
                    case ParametricStructureType.CantileverWalkway:
                    case ParametricStructureType.PipeBridgeTruss:
                    case ParametricStructureType.SpiralStair:
                    case ParametricStructureType.StraightStair:
                    case ParametricStructureType.SafetyCagedLadder:
                    case ParametricStructureType.HandrailGuardrail:
                    case ParametricStructureType.CrossoverStairBridge:
                    case ParametricStructureType.CantileverInspectionPlatform:
                        return "平台梯道与栏杆";
                    case ParametricStructureType.VesselSupport:
                    case ParametricStructureType.TowerCircularPlatform:
                    case ParametricStructureType.VerticalVesselSkirt:
                    case ParametricStructureType.PipeShoeSupport:
                    case ParametricStructureType.TankRoofHandrail:
                    case ParametricStructureType.HeatExchangerRackFrame:
                    case ParametricStructureType.FlareStackGuyedTower:
                        return "化工设备标准件";
                    case ParametricStructureType.SubstationGantryFrame:
                    case ParametricStructureType.CableTrenchSupport:
                    case ParametricStructureType.CraneRunwayGirder:
                    case ParametricStructureType.CrossBracingFrame:
                    case ParametricStructureType.SubstationLightningMast:
                    case ParametricStructureType.SubstationEquipmentSupport:
                    case ParametricStructureType.SubstationBusbarBridge:
                    case ParametricStructureType.SubstationTransformerFirewallFrame:
                    case ParametricStructureType.SubstationGISPlatform:
                    case ParametricStructureType.SubstationTransformerGantry:
                    case ParametricStructureType.SubstationCapacitorRack:
                    case ParametricStructureType.SubstationCableBridge:
                        return "电力与冶金标准件";
                    case ParametricStructureType.LinearSteelMember:
                    case ParametricStructureType.ArcSteelMember:
                    case ParametricStructureType.SpiralSteelMember:
                    case ParametricStructureType.SteelColumn:
                    case ParametricStructureType.SteelPlate:
                        return "单根型钢构件";
                    case ParametricStructureType.PipeCantileverSupport:
                    case ParametricStructureType.PipeTriangularSupport:
                    case ParametricStructureType.PipeLFrameSupport:
                    case ParametricStructureType.PipeTFrameSupport:
                    case ParametricStructureType.PipePortalSupport:
                    case ParametricStructureType.PipeSingleRodHanger:
                    case ParametricStructureType.PipeDoubleRodHanger:
                    case ParametricStructureType.PipeTrunnionSupport:
                    case ParametricStructureType.PipeAdjustableSupport:
                    case ParametricStructureType.PipeSpringHanger:
                    case ParametricStructureType.PipeConstantSpringHanger:
                    case ParametricStructureType.PipeGuideStopSupport:
                    case ParametricStructureType.PipeAnchorFixedSupport:
                    case ParametricStructureType.PipeSlidingPtfeShoe:
                    case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    case ParametricStructureType.PipeRiserClampSupport:
                    case ParametricStructureType.PipeSwayBraceSnubber:
                        return "管道支吊架";
                    case ParametricStructureType.PlatformAssembly:
                    case ParametricStructureType.ColumnRowAssembly:
                    case ParametricStructureType.PipeRackAssembly:
                    case ParametricStructureType.StairAssembly:
                    case ParametricStructureType.PortalHallAssembly:
                    case ParametricStructureType.WalkwayBridgeAssembly:
                    case ParametricStructureType.EquipmentFrameAssembly:
                    case ParametricStructureType.CanopyAssembly:
                    case ParametricStructureType.SubstationSwitchyardAssembly:
                    case ParametricStructureType.IndustrialCorridorAssembly:
                        return "区域组合构件";
                    case ParametricStructureType.SpaceGridTruss:
                    case ParametricStructureType.BoxGirderBeam:
                    case ParametricStructureType.LatticeLacedColumn:
                    case ParametricStructureType.PurlinGirtSystem:
                    case ParametricStructureType.MonorailHoistBeam:
                    case ParametricStructureType.SteelChimneyStack:
                    case ParametricStructureType.EquipmentSkidBase:
                    case ParametricStructureType.SteelSiloHopper:
                    case ParametricStructureType.ConveyorGalleryTruss:
                    case ParametricStructureType.SpaceBarrelVaultTruss:
                        return "特种工业构件";
                    case ParametricStructureType.SteelBoxGirderBridge:
                    case ParametricStructureType.SteelTiedArchBridge:
                    case ParametricStructureType.SteelTrussGirderBridge:
                    case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                    case ParametricStructureType.SteelBridgePierCapBeam:
                    case ParametricStructureType.CableStayedBridgePylonAnchor:
                    case ParametricStructureType.HighwaySignGantry:
                        return "钢桥工程";
                    case ParametricStructureType.SlabSpiralStair:
                    case ParametricStructureType.GratingPlateLayout:
                    case ParametricStructureType.RoofAccessLadder:
                        return "平台梯道与栏杆";
                    case ParametricStructureType.AngleSteelRoofTruss:
                    case ParametricStructureType.SteelTransferGirderTruss:
                    case ParametricStructureType.RoofSkylightFrame:
                    case ParametricStructureType.SteppedLatticeColumn:
                    case ParametricStructureType.CraneTrussGirderBrake:
                    case ParametricStructureType.RebarTrussDeckUnit:
                    case ParametricStructureType.RidgeVentilatorFrame:
                        return "厂房框架与屋盖";
                    case ParametricStructureType.SphericalTankLegSupport:
                    case ParametricStructureType.LoadingRackPlatform:
                        return "化工设备标准件";
                    case ParametricStructureType.TransmissionLineTower:
                    case ParametricStructureType.BulkTransferStationFrame:
                    case ParametricStructureType.BoilerSteelFrame:
                    case ParametricStructureType.OffshoreJacketFoundation:
                    case ParametricStructureType.TubularTransmissionTower500kV:
                    case ParametricStructureType.SubstationGantry500kV:
                    case ParametricStructureType.GantryEndColumn500kV:
                    case ParametricStructureType.GantryMidColumn500kV:
                    case ParametricStructureType.GantryLatticeBeam500kV:
                    case ParametricStructureType.GantryBeamWalkway500kV:
                    case ParametricStructureType.GantryGroundWirePost500kV:
                    case ParametricStructureType.TaperedLightningRod500kV:
                    case ParametricStructureType.GantryAccessLadder500kV:
                    case ParametricStructureType.DirectAirCoolingPlatform:
                    case ParametricStructureType.CoalBunkerSteelHopper:
                    case ParametricStructureType.BlastFurnaceSteelFrame:
                    case ParametricStructureType.EspScrReactorSteelFrame:
                    case ParametricStructureType.FlexibleCablePvSupport:
                        return "电力冶金与新能源";
                    default:
                        return "其他结构";
                }
            }
        }

        public bool IsZoneAssembly => CategoryName == "区域组合构件";

        public int CategoryOrder
        {
            get
            {
                switch (CategoryName)
                {
                    case "厂房与装置框架": return 1;
                    case "平台梯道与栏杆": return 2;
                    case "化工设备标准件": return 3;
                    case "电力与冶金标准件": return 4;
                    case "单根型钢构件": return 5;
                    case "管道支吊架": return 6;
                    case "区域组合构件": return 7;
                    default: return 9;
                }
            }
        }

        public bool PrefersLinearTwoPointDraw
        {
            get
            {
                return StructureType == ParametricStructureType.HandrailGuardrail ||
                       StructureType == ParametricStructureType.StraightStair ||
                       StructureType == ParametricStructureType.LinearSteelMember ||
                       StructureType == ParametricStructureType.CantileverWalkway ||
                       StructureType == ParametricStructureType.PipeBridgeTruss ||
                       StructureType == ParametricStructureType.CableTrenchSupport ||
                       StructureType == ParametricStructureType.CraneRunwayGirder ||
                       StructureType == ParametricStructureType.CrossBracingFrame ||
                       StructureType == ParametricStructureType.SubstationBusbarBridge ||
                       StructureType == ParametricStructureType.SubstationTransformerFirewallFrame ||
                       StructureType == ParametricStructureType.SubstationCableBridge ||
                       StructureType == ParametricStructureType.GableEndWindColumnFrame ||
                       StructureType == ParametricStructureType.ConveyorGalleryTruss ||
                       (StructureType == ParametricStructureType.SteelPlate &&
                        (PlateShapeMode == SteelPlateShapeMode.Rectangle ||
                         PlateShapeMode == SteelPlateShapeMode.TriangularWeir ||
                         PlateShapeMode == SteelPlateShapeMode.RectangularTrough));
            }
        }

        public bool SupportsTwoPointDraw
        {
            get
            {
                return PrefersLinearTwoPointDraw ||
                       StructureType == ParametricStructureType.PortalFrame ||
                       StructureType == ParametricStructureType.MultiSpanPortalFrame ||
                       StructureType == ParametricStructureType.BracedFrame ||
                       StructureType == ParametricStructureType.DoubleTierFrame ||
                       StructureType == ParametricStructureType.MultiBaySpaceFrame ||
                       StructureType == ParametricStructureType.CantileverBracket ||
                       StructureType == ParametricStructureType.SpacePlatform ||
                       StructureType == ParametricStructureType.RoofTruss ||
                       StructureType == ParametricStructureType.SubstationGantryFrame ||
                       StructureType == ParametricStructureType.PipeShoeSupport;
            }
        }

        public bool RequiresPickedCurve =>
            StructureType == ParametricStructureType.ArcSteelMember ||
            StructureType == ParametricStructureType.SpiralSteelMember;

        public string PickedCurveButtonText =>
            StructureType == ParametricStructureType.SpiralSteelMember ? "选择螺旋线" : "选择圆弧";

        public string TwoPointButtonText
        {
            get
            {
                switch (StructureType)
                {
                    case ParametricStructureType.ArcSteelMember: return "两点定半径";
                    case ParametricStructureType.LinearSteelMember:
                    case ParametricStructureType.SpiralSteelMember: return "两点绘轴线";
                    case ParametricStructureType.SteelPlate:
                        if (PlateShapeMode == SteelPlateShapeMode.TriangularWeir) return "两点定堰长";
                        if (PlateShapeMode == SteelPlateShapeMode.RectangularTrough) return "两点定槽长";
                        return PlateOrientation == SteelPlateOrientation.Vertical ? "两点定板长" : "两点定长宽";
                    case ParametricStructureType.StraightStair: return "两点绘梯段";
                    default: return PrefersLinearTwoPointDraw ? "两点绘制" : "两点定跨向";
                }
            }
        }

        public string TwoPointStartPrompt
        {
            get
            {
                switch (StructureType)
                {
                    case ParametricStructureType.ArcSteelMember:
                        return $"\n请拾取 [{Tag}] 弧形型钢的圆心: ";
                    case ParametricStructureType.LinearSteelMember:
                    case ParametricStructureType.SpiralSteelMember:
                        return $"\n请拾取 [{Tag}] 的轴线起点: ";
                    case ParametricStructureType.SteelPlate:
                        return PlateOrientation == SteelPlateOrientation.Vertical
                            ? $"\n请拾取 [{Tag}] 竖向钢板的起点: "
                            : $"\n请拾取 [{Tag}] 水平钢板的角点或起点: ";
                    default:
                        return $"\n请拾取 [{Tag}] {StructureTypeDisplayName} 的起点: ";
                }
            }
        }

        public string TwoPointEndPrompt
        {
            get
            {
                switch (StructureType)
                {
                    case ParametricStructureType.ArcSteelMember:
                        return $"\n指定 [{StructureTypeDisplayName}] 的半径与起始方向（扫掠角取对话框）: ";
                    case ParametricStructureType.SpiralSteelMember:
                        return $"\n指定 [{StructureTypeDisplayName}] 的轴线终点（半径与圈数取对话框）: ";
                    case ParametricStructureType.LinearSteelMember:
                        return $"\n指定 [{StructureTypeDisplayName}] 的轴线终点: ";
                    case ParametricStructureType.SteelPlate:
                        return PlateOrientation == SteelPlateOrientation.Vertical
                            ? $"\n指定 [{StructureTypeDisplayName}] 竖向钢板的终点（定长度与方向）: "
                            : $"\n指定 [{StructureTypeDisplayName}] 水平钢板的对角点: ";
                    case ParametricStructureType.StraightStair:
                        return $"\n指定 [{StructureTypeDisplayName}] 的梯段终点（平距为投影长，高差较大时作为层高）: ";
                    default:
                        return PrefersLinearTwoPointDraw
                            ? $"\n指定 [{StructureTypeDisplayName}] 的终点（长度与方向）: "
                            : $"\n指定 [{StructureTypeDisplayName}] 的跨度终点（只改跨度与方向，其余尺寸用对话框）: ";
                }
            }
        }

        public bool SupportsChainDraw
        {
            get
            {
                return StructureType == ParametricStructureType.HandrailGuardrail ||
                       StructureType == ParametricStructureType.LinearSteelMember ||
                       StructureType == ParametricStructureType.CantileverWalkway ||
                       StructureType == ParametricStructureType.PipeBridgeTruss ||
                       StructureType == ParametricStructureType.CableTrenchSupport ||
                       StructureType == ParametricStructureType.CraneRunwayGirder ||
                       StructureType == ParametricStructureType.CrossBracingFrame ||
                       StructureType == ParametricStructureType.SubstationBusbarBridge ||
                       StructureType == ParametricStructureType.SubstationTransformerFirewallFrame ||
                       StructureType == ParametricStructureType.SubstationCableBridge ||
                       StructureType == ParametricStructureType.GableEndWindColumnFrame ||
                       StructureType == ParametricStructureType.ConveyorGalleryTruss ||
                       (StructureType == ParametricStructureType.SteelPlate && PlateShapeMode == SteelPlateShapeMode.Rectangle);
            }
        }

        /// <summary>
        /// 用于模型管理器、模板列表与预览角标的主规格标识：参数化钢板统一为 PL{厚度}，其余构件返回主截面名。
        /// </summary>
        public string PrimarySectionDisplayName
        {
            get
            {
                if (StructureType == ParametricStructureType.SteelPlate)
                {
                    double t = Math.Max(2.0, PlateThickness);
                    return $"PL{t:0.#}";
                }
                return ColumnSection ?? string.Empty;
            }
        }

        public string BuildSpecSummary()
        {
            switch (StructureType)
            {
                case ParametricStructureType.HandrailGuardrail:
                    return $"{StructureTypeDisplayName} L={Span:0.#}xH={Height:0.#} ({BeamSection}/{ColumnSection})";
                case ParametricStructureType.StraightStair:
                    return $"{StructureTypeDisplayName} L={Span:0.#}xB={Length:0.#}xH={Height:0.#} ({ColumnSection})";
                case ParametricStructureType.SafetyCagedLadder:
                    return $"{StructureTypeDisplayName} W={Span:0.#}xH={Height:0.#}";
                case ParametricStructureType.LinearSteelMember:
                    return $"{StructureTypeDisplayName} L={Span:0.#} ({ColumnSection})";
                case ParametricStructureType.SteelColumn:
                    return $"{StructureTypeDisplayName} H={Height:0.#} Z={OriginZ:0.#} ({ColumnSection})";
                case ParametricStructureType.SteelPlate:
                {
                    string prefix = PlateSurfaceType == SteelPlateSurfaceType.Checkered ? "花纹钢板" : "PL";
                    double t = Math.Max(2.0, PlateThickness);
                    string boltSpec = !string.IsNullOrWhiteSpace(PlateBoltDesignation)
                        ? PlateBoltDesignation
                        : $"M{Math.Max(8, PlateBoltDiameter):0}";
                    string boltGradeText = !string.IsNullOrWhiteSpace(PlateBoltGrade)
                        ? $"({PlateBoltGrade})"
                        : string.Empty;
                    string boltText = PlateBoltEnabled
                        ? $" + {boltSpec}{boltGradeText}×{Math.Max(1, PlateBoltRows) * Math.Max(1, PlateBoltColumns)}螺栓"
                        : string.Empty;
                    if (PlateShapeMode == SteelPlateShapeMode.Polygon)
                    {
                        double areaM2 = ComputePolygonPlateAreaMm2() / 1e6;
                        return $"{prefix}{t:0.#} 异形板 (A={areaM2:0.###}m²){boltText}";
                    }
                    if (PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                    {
                        int nc = Math.Max(1, PlateWeirNotchCount);
                        return $"{prefix}{t:0.#} 三角堰 L{Span:0.#}xH{Height:0.#} ({nc}缺口){boltText}";
                    }
                    if (PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                    {
                        return $"{prefix}{t:0.#} 矩形水槽 {Span:0.#}x{Length:0.#}x{Height:0.#}{boltText}";
                    }
                    if (PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        return $"{prefix}{t:0.#} 锥形泥斗 上{Span:0.#}x{Length:0.#}/下{PlateBottomWidth:0.#}x{PlateBottomLength:0.#} H{Height:0.#}{boltText}";
                    }
                    double w = PlateOrientation == SteelPlateOrientation.Vertical ? Height : Length;
                    return $"{prefix}{t:0.#}x{w:0.#}x{Span:0.#}{boltText}";
                }
                case ParametricStructureType.PipeCantileverSupport:
                case ParametricStructureType.PipeTriangularSupport:
                case ParametricStructureType.PipeLFrameSupport:
                case ParametricStructureType.PipeTFrameSupport:
                case ParametricStructureType.PipePortalSupport:
                case ParametricStructureType.PipeSingleRodHanger:
                case ParametricStructureType.PipeDoubleRodHanger:
                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    string clampTxt = PipeNominalDia > 0
                        ? $" DN{PipeNominalDia:0}×{Math.Max(1, PipeCount)}"
                        : string.Empty;
                    return $"{StructureTypeDisplayName} L={Span:0.#}×H={Height:0.#}{clampTxt} ({BeamSection})";
                }
                case ParametricStructureType.ArcSteelMember:
                    return $"{StructureTypeDisplayName} R={Span:0.#} ∠{SubHeight:0.#}° ({ColumnSection})";
                case ParametricStructureType.SpiralSteelMember:
                    return $"{StructureTypeDisplayName} H={Span:0.#} R={Length:0.#} ×{SubHeight:0.#}圈 ({ColumnSection})";
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.MultiBaySpaceFrame:
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.PipeBridgeTruss:
                    return $"{StructureTypeDisplayName} {Span:0.#}x{Length:0.#}x{Height:0.#} ({ColumnSection}/{BeamSection})";
                case ParametricStructureType.SpiralStair:
                    return $"{StructureTypeDisplayName} D={Span:0.#}xH={Height:0.#}";
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.TankRoofHandrail:
                    return $"{StructureTypeDisplayName} DN={Span:0.#}xH={Height:0.#}";
                case ParametricStructureType.SubstationGantryFrame:
                case ParametricStructureType.CableTrenchSupport:
                case ParametricStructureType.CraneRunwayGirder:
                case ParametricStructureType.CrossBracingFrame:
                    return $"{StructureTypeDisplayName} L={Span:0.#}xH={Height:0.#} ({ColumnSection})";
                default:
                    return $"{StructureTypeDisplayName} B={Span:0.#}xH={Height:0.#} ({ColumnSection}/{BeamSection})";
            }
        }

        public static List<StructurePresetItem> GetPresetsForType(ParametricStructureType type)
        {
            switch (type)
            {
                case ParametricStructureType.PortalFrame:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型门架 (B=3000, H=3600)", Span = 3000, Length = 1500, Height = 3600, SubHeight = 1800, ColSec = "HW200x200x8x12", BeamSec = "HW200x200x8x12", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "中型门架 (B=6000, H=4800)", Span = 6000, Length = 1500, Height = 4800, SubHeight = 2400, ColSec = "HW250x250x9x14", BeamSec = "HN300x150x6.5x9", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "重型门架 (B=9000, H=6500)", Span = 9000, Length = 1500, Height = 6500, SubHeight = 3200, ColSec = "HW300x300x10x15", BeamSec = "HW300x300x10x15", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.TowerCircularPlatform:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "HG/T DN1600 塔环形平台 (180°)", Span = 1600, Length = 1000, Height = 900, SubHeight = 180, BayCount = 5, ColSec = "C16a", BeamSec = "C14a", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "HG/T DN2400 塔环形平台 (270°)", Span = 2400, Length = 1100, Height = 1000, SubHeight = 270, BayCount = 7, ColSec = "C20a", BeamSec = "C16a", BraceSec = "L90x90x8" },
                        new StructurePresetItem { Name = "HG/T DN3600 塔全周平台 (360°)", Span = 3600, Length = 1200, Height = 1100, SubHeight = 360, BayCount = 10, ColSec = "HW200x200x8x12", BeamSec = "C20a", BraceSec = "L100x100x8" }
                    };
                case ParametricStructureType.VerticalVesselSkirt:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "NB/T DN1800 塔器裙座 (H=3000)", Span = 1800, Length = 260, Height = 3000, SubHeight = 500, BayCount = 12, ColSec = "HW200x200x8x12", BeamSec = "C20a", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "NB/T DN2600 塔器裙座 (H=4200)", Span = 2600, Length = 320, Height = 4200, SubHeight = 600, BayCount = 16, ColSec = "HW250x250x9x14", BeamSec = "C25a", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "NB/T DN3600 重型裙座 (H=5500)", Span = 3600, Length = 380, Height = 5500, SubHeight = 700, BayCount = 20, ColSec = "HW300x300x10x15", BeamSec = "C25a", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.PipeShoeSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "HG/T 21629 DN300 加劲管托", Span = 325, Length = 400, Height = 300, SubHeight = 260, ColSec = "HW150x150x7x10", BeamSec = "C14a", BraceSec = "L63x63x6" },
                        new StructurePresetItem { Name = "HG/T 21629 DN600 加劲管托", Span = 630, Length = 500, Height = 480, SubHeight = 420, ColSec = "HW200x200x8x12", BeamSec = "C16a", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "HG/T 21629 DN1000 重型管托", Span = 1020, Length = 600, Height = 720, SubHeight = 650, ColSec = "HW250x250x9x14", BeamSec = "C20a", BraceSec = "L100x100x8" }
                    };
                case ParametricStructureType.SubstationGantryFrame:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "110kV 变电A字构架 (B=9000, H=11000)", Span = 9000, Length = 2200, Height = 11000, SubHeight = 2500, ColSec = "P219x8", BeamSec = "L100x100x8", BraceSec = "L63x63x6" },
                        new StructurePresetItem { Name = "220kV 变电A字构架 (B=14000, H=15000)", Span = 14000, Length = 3000, Height = 15000, SubHeight = 3500, ColSec = "P219x8", BeamSec = "L125x125x10", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "500kV 重型A字构架 (B=18000, H=18000)", Span = 18000, Length = 3600, Height = 18000, SubHeight = 4500, ColSec = "P273x10", BeamSec = "L140x140x12", BraceSec = "L90x90x8" }
                    };
                case ParametricStructureType.CableTrenchSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "DL/T 2层电缆沟支架 (L=3000, W=400)", Span = 3000, Length = 400, Height = 900, SubHeight = 280, BayCount = 2, ColSec = "C10", BeamSec = "L50x50x5", BraceSec = "L50x50x5" },
                        new StructurePresetItem { Name = "DL/T 3层电缆沟支架 (L=4000, W=450)", Span = 4000, Length = 450, Height = 1200, SubHeight = 300, BayCount = 3, ColSec = "C10", BeamSec = "L50x50x5", BraceSec = "L50x50x5" },
                        new StructurePresetItem { Name = "DL/T 5层电缆隧道支架 (L=6000, W=600)", Span = 6000, Length = 600, Height = 1850, SubHeight = 320, BayCount = 5, ColSec = "C12.6", BeamSec = "L63x63x6", BraceSec = "L50x50x5" }
                    };
                case ParametricStructureType.CraneRunwayGirder:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "16G519 6m跨度吊车梁 (L=6000, H=800)", Span = 6000, Length = 650, Height = 800, SubHeight = 1000, ColSec = "HW300x300x10x15", BeamSec = "C20a", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "16G519 7.5m重型吊车梁 (L=7500, H=1000)", Span = 7500, Length = 800, Height = 1000, SubHeight = 1250, ColSec = "HW300x300x10x15", BeamSec = "C25a", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "16G519 9m冶金吊车梁 (L=9000, H=1200)", Span = 9000, Length = 950, Height = 1200, SubHeight = 1500, ColSec = "HW300x300x10x15", BeamSec = "C25a", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.CrossBracingFrame:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "19G518 6m柱距轻型交叉支撑 (H=6000)", Span = 6000, Length = 220, Height = 6000, SubHeight = 4000, ColSec = "HW200x200x8x12", BeamSec = "F120x120x6", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "19G518 6m柱距双层交叉支撑 (H=7200)", Span = 6000, Length = 250, Height = 7200, SubHeight = 4800, ColSec = "HW250x250x9x14", BeamSec = "F150x150x8", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "19G518 7.5m柱距重型柱间支撑 (H=9600)", Span = 7500, Length = 300, Height = 9600, SubHeight = 6500, ColSec = "HW300x300x10x15", BeamSec = "F200x200x10", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.PortalHallAssembly:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型厂房 (12m×24m, 4跨)", Span = 12000, Length = 24000, Height = 6000, SubHeight = 1200, BayCount = 4, ColSec = "HW250x250x9x14", BeamSec = "HN350x175x7x11", BraceSec = "L90x90x8" },
                        new StructurePresetItem { Name = "标准厂房 (18m×36m, 6跨)", Span = 18000, Length = 36000, Height = 7500, SubHeight = 1800, BayCount = 6, ColSec = "HW300x300x10x15", BeamSec = "HN450x200x9x14", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "重型厂房 (24m×48m, 6跨)", Span = 24000, Length = 48000, Height = 9000, SubHeight = 2400, BayCount = 6, ColSec = "HW400x400x13x21", BeamSec = "HN600x200x11x17", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.WalkwayBridgeAssembly:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型通廊 (L=12m, W=1.5m, H=4m)", Span = 12000, Length = 1500, Height = 4000, SubHeight = 1050, BayCount = 3, ColSec = "HW200x200x8x12", BeamSec = "HN250x125x6x9", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "标准通廊 (L=18m, W=2.0m, H=5m)", Span = 18000, Length = 2000, Height = 5000, SubHeight = 1050, BayCount = 3, ColSec = "HW250x250x9x14", BeamSec = "HN300x150x6.5x9", BraceSec = "L90x90x8" },
                        new StructurePresetItem { Name = "重型通廊 (L=24m, W=2.5m, H=6m)", Span = 24000, Length = 2500, Height = 6000, SubHeight = 1200, BayCount = 4, ColSec = "HW300x300x10x15", BeamSec = "HN400x200x8x13", BraceSec = "L100x100x8" }
                    };
                case ParametricStructureType.EquipmentFrameAssembly:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "二层设备框架 (6m×4m×6m)", Span = 6000, Length = 4000, Height = 6000, SubHeight = 3000, BayCount = 2, ColSec = "HW200x200x8x12", BeamSec = "HN250x125x6x9", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "三层设备框架 (9m×6m×9m)", Span = 9000, Length = 6000, Height = 9000, SubHeight = 3000, BayCount = 3, ColSec = "HW250x250x9x14", BeamSec = "HN300x150x6.5x9", BraceSec = "L100x100x8" },
                        new StructurePresetItem { Name = "重型装置框架 (12m×8m×12m)", Span = 12000, Length = 8000, Height = 12000, SubHeight = 4000, BayCount = 3, ColSec = "HW300x300x10x15", BeamSec = "HN400x200x8x13", BraceSec = "L125x125x10" }
                    };
                case ParametricStructureType.CanopyAssembly:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型雨棚 (L=9m, 挑宽3m)", Span = 9000, Length = 3000, Height = 3600, SubHeight = 450, BayCount = 3, ColSec = "F150x150x6", BeamSec = "HN200x100x5.5x8", BraceSec = "C140x50x20x2.5" },
                        new StructurePresetItem { Name = "标准车棚 (L=15m, 挑宽4.5m)", Span = 15000, Length = 4500, Height = 4000, SubHeight = 600, BayCount = 4, ColSec = "HW200x200x8x12", BeamSec = "HN250x125x6x9", BraceSec = "C160x60x20x2.5" },
                        new StructurePresetItem { Name = "重型装卸雨棚 (L=24m, 挑宽6m)", Span = 24000, Length = 6000, Height = 5000, SubHeight = 800, BayCount = 5, ColSec = "HW250x250x9x14", BeamSec = "HN350x175x7x11", BraceSec = "C180x70x20x2.5" }
                    };
                case ParametricStructureType.PipeCantileverSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN50~DN80 单管悬臂 (C8, L=450)", Span = 450, Length = 200, Height = 300, SubHeight = 100, ColSec = "C8", BeamSec = "C8", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 80, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN100~DN150 单管悬臂 (C10, L=600)", Span = 600, Length = 200, Height = 300, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "重型 DN200~DN300 悬臂 (C12.6, L=800)", Span = 800, Length = 200, Height = 300, SubHeight = 100, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 250, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeTriangularSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN80~DN100 三角架 (L50, L=600×H=450)", Span = 600, Length = 200, Height = 450, SubHeight = 100, ColSec = "L50x50x5", BeamSec = "L50x50x5", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 100, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN150~DN200 三角架 (C10, L=800×H=600)", Span = 800, Length = 200, Height = 600, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallExpansionPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "重型 DN250~DN300 双管三角架 (C12.6, L=1100×H=800)", Span = 1100, Length = 200, Height = 800, SubHeight = 100, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WallChemicalPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 250, PipeCount = 2 }
                    };
                case ParametricStructureType.PipeLFrameSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN80~DN100 L形架 (L50, L=500×H=700)", Span = 500, Length = 200, Height = 700, SubHeight = 100, ColSec = "L50x50x5", BeamSec = "L50x50x5", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 100, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN150 落地L形架 (C10, L=650×H=900)", Span = 650, Length = 200, Height = 900, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "顶挂倒L形吊架 DN150 (C10, L=650×H=1000)", Span = 650, Length = 200, Height = 1000, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallExpansionPlate, SupportInverted = true, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeTFrameSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN100×2 落地T形架 (C10, B=800×H=800)", Span = 800, Length = 200, Height = 800, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 100, PipeCount = 2 },
                        new StructurePresetItem { Name = "标准 DN150×2 落地T形架 (C12.6, B=1000×H=1000)", Span = 1000, Length = 200, Height = 1000, SubHeight = 100, ColSec = "C12.6", BeamSec = "C10", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 2 },
                        new StructurePresetItem { Name = "重型 DN200×2 倒T形吊架 (HW150+C12.6, B=1200×H=1200)", Span = 1200, Length = 200, Height = 1200, SubHeight = 100, ColSec = "HW150x150x7x10", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallChemicalPlate, SupportInverted = true, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 200, PipeCount = 2 }
                    };
                case ParametricStructureType.PipePortalSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN100×2 门形架 (C10, B=1000×H=1000)", Span = 1000, Length = 200, Height = 1000, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 100, PipeCount = 2 },
                        new StructurePresetItem { Name = "标准 DN150×3 门形架 (C12.6, B=1400×H=1200)", Span = 1400, Length = 200, Height = 1200, SubHeight = 100, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, SupportInverted = false, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 3 },
                        new StructurePresetItem { Name = "重型 DN250×2 倒门形吊架 (HW150+C14a, B=1600×H=1400)", Span = 1600, Length = 200, Height = 1400, SubHeight = 100, ColSec = "HW150x150x7x10", BeamSec = "C14a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WallChemicalPlate, SupportInverted = true, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 250, PipeCount = 2 }
                    };
                case ParametricStructureType.PipeSingleRodHanger:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN50~DN80 单杆吊架 (H=800)", Span = 300, Length = 200, Height = 800, SubHeight = 100, ColSec = "P48x3.5", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 80, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN100~DN150 单杆吊架 (H=1000)", Span = 300, Length = 200, Height = 1000, SubHeight = 100, ColSec = "P48x3.5", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "重型 DN200~DN300 单杆吊架 (H=1400)", Span = 300, Length = 200, Height = 1400, SubHeight = 100, ColSec = "P48x3.5", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 250, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeDoubleRodHanger:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN80×2 双杆吊架 (C8, B=800×H=1000)", Span = 800, Length = 200, Height = 1000, SubHeight = 100, ColSec = "C8", BeamSec = "C8", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 80, PipeCount = 2 },
                        new StructurePresetItem { Name = "标准 DN150×2 双杆吊架 (C10, B=1000×H=1200)", Span = 1000, Length = 200, Height = 1200, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 150, PipeCount = 2 },
                        new StructurePresetItem { Name = "重型 DN200×3 双杆吊架 (C12.6, B=1400×H=1500)", Span = 1400, Length = 200, Height = 1500, SubHeight = 100, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.UBolt, PipeNominalDia = 200, PipeCount = 3 }
                    };
                case ParametricStructureType.PipeTrunnionSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "标准 DN150 管耳轴支腿 (P89x4, H=500)", Span = 300, Length = 200, Height = 500, SubHeight = 100, ColSec = "P89x4", BeamSec = "P89x4", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN200 管耳轴支腿 (P114x4.5, H=650)", Span = 300, Length = 200, Height = 650, SubHeight = 100, ColSec = "P114x4.5", BeamSec = "P114x4.5", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 200, PipeCount = 1 },
                        new StructurePresetItem { Name = "重型 DN300 管耳轴支腿 (P168x6, H=850)", Span = 300, Length = 200, Height = 850, SubHeight = 100, ColSec = "P168x6", BeamSec = "P168x6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 300, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeAdjustableSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "轻型 DN100~DN150 可调支架 (P76x4, H=400)", Span = 300, Length = 200, Height = 400, SubHeight = 100, ColSec = "P76x4", BeamSec = "P76x4", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "标准 DN200 可调支架 (P89x4, H=500)", Span = 300, Length = 200, Height = 500, SubHeight = 100, ColSec = "P89x4", BeamSec = "P89x4", BraceSec = "L50x50x5", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 200, PipeCount = 1 },
                        new StructurePresetItem { Name = "重型 DN300 可调支架 (P114x4.5, H=650)", Span = 300, Length = 200, Height = 650, SubHeight = 100, ColSec = "P114x4.5", BeamSec = "P114x4.5", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 300, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeSpringHanger:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "VS30/TD30 轻型 DN150 可变弹簧 (H=1200)", Span = 450, Length = 280, Height = 1200, SubHeight = 200, ColSec = "P114x4.5", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "VS60/TD60 标准 DN200 可变弹簧 (H=1400)", Span = 500, Length = 320, Height = 1400, SubHeight = 250, ColSec = "P140x5", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 200, PipeCount = 1 },
                        new StructurePresetItem { Name = "VS90/TD90 重型 DN300 可变弹簧 (H=1800)", Span = 600, Length = 380, Height = 1800, SubHeight = 300, ColSec = "P168x6", BeamSec = "C14a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 300, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeConstantSpringHanger:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "PH/LH 轻型 DN200 恒力弹簧 (H=1500)", Span = 550, Length = 360, Height = 1500, SubHeight = 260, ColSec = "P140x5", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 200, PipeCount = 1 },
                        new StructurePresetItem { Name = "PH/LH 标准 DN300 恒力弹簧 (H=1800)", Span = 650, Length = 420, Height = 1800, SubHeight = 320, ColSec = "P168x6", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 300, PipeCount = 1 },
                        new StructurePresetItem { Name = "PH/LH 重型 DN450 恒力弹簧 (H=2200)", Span = 800, Length = 500, Height = 2200, SubHeight = 400, ColSec = "P219x7", BeamSec = "C20a", BraceSec = "L90x90x7", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 450, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeGuideStopSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "J1/J2 标准 DN150 导向限位管架 (B=420×L=320)", Span = 420, Length = 320, Height = 160, SubHeight = 14, ColSec = "L75x75x6", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.None, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "J2/J3 中型 DN250 双向导向管架 (B=540×L=380)", Span = 540, Length = 380, Height = 200, SubHeight = 16, ColSec = "L90x90x7", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.None, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "J3 重型 DN400 限位挡块管架 (B=720×L=450)", Span = 720, Length = 450, Height = 240, SubHeight = 20, ColSec = "L100x100x8", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.None, PipeNominalDia = 400, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeAnchorFixedSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "G1/G2 轻型 DN150 固定管架 (B=450×L=360)", Span = 450, Length = 360, Height = 220, SubHeight = 16, ColSec = "HW150x150x7x10", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "G2/J8 标准 DN250 刚性固定管架 (B=560×L=420)", Span = 560, Length = 420, Height = 260, SubHeight = 20, ColSec = "HW200x200x8x12", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "J8 重型 DN400 强固定支座 (B=760×L=520)", Span = 760, Length = 520, Height = 320, SubHeight = 24, ColSec = "HW250x250x9x14", BeamSec = "C20a", BraceSec = "L90x90x7", SupportRoot = SupportRootType.GroundAnchorPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 400, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "E1/E2 轻型 DN150 PTFE滑动管托 (L=360×H=150)", Span = 320, Length = 360, Height = 150, SubHeight = 12, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.None, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "E1/E2 标准 DN250 PTFE滑动管托 (L=450×H=180)", Span = 420, Length = 450, Height = 180, SubHeight = 14, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.None, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "E2 重型 DN400 PTFE低摩擦管托 (L=560×H=220)", Span = 560, Length = 560, Height = 220, SubHeight = 18, ColSec = "C16a", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.None, PipeNominalDia = 400, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "E6/E7 轻型 DN150 PIR保冷管托 (隔热100mm)", Span = 360, Length = 380, Height = 200, SubHeight = 100, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "E6/E7 标准 DN250 深冷保冷管托 (隔热120mm)", Span = 480, Length = 460, Height = 240, SubHeight = 120, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "E7 重型 DN400 LNG保冷管托 (隔热150mm)", Span = 640, Length = 560, Height = 280, SubHeight = 150, ColSec = "C16a", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 400, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeRiserClampSupport:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "F1/F4 轻型 DN150 立管承重管夹 (B=560)", Span = 560, Length = 260, Height = 120, SubHeight = 14, ColSec = "C10", BeamSec = "C10", BraceSec = "L50x50x5", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "F1/F4 标准 DN250 立管承重管夹 (B=720)", Span = 720, Length = 320, Height = 150, SubHeight = 16, ColSec = "C12.6", BeamSec = "C12.6", BraceSec = "L63x63x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "F4 重型 DN400 双耳立管支架 (B=920)", Span = 920, Length = 420, Height = 180, SubHeight = 20, ColSec = "C16a", BeamSec = "C16a", BraceSec = "L75x75x6", SupportRoot = SupportRootType.WeldedToSteel, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 400, PipeCount = 1 }
                    };
                case ParametricStructureType.PipeSwayBraceSnubber:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "A6/B4 轻型 DN150 刚性拉撑 (L=1200)", Span = 1200, Length = 260, Height = 300, SubHeight = 16, ColSec = "P60x4", BeamSec = "C10", BraceSec = "P60x4", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 150, PipeCount = 1 },
                        new StructurePresetItem { Name = "A6/B4 标准 DN250 刚性防振拉撑 (L=1600)", Span = 1600, Length = 320, Height = 360, SubHeight = 20, ColSec = "P89x5", BeamSec = "C12.6", BraceSec = "P89x5", SupportRoot = SupportRootType.WallExpansionPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 250, PipeCount = 1 },
                        new StructurePresetItem { Name = "A6/B4 重型 DN400 阻尼拉撑架 (L=2000)", Span = 2000, Length = 400, Height = 420, SubHeight = 24, ColSec = "P114x6", BeamSec = "C16a", BraceSec = "P114x6", SupportRoot = SupportRootType.WallChemicalPlate, PipeClamp = PipeClampType.DoubleBoltClamp, PipeNominalDia = 400, PipeCount = 1 }
                    };
                default:
                    return new List<StructurePresetItem>
                    {
                        new StructurePresetItem { Name = "标准工况 1 (轻型)", Span = 2400, Length = 1200, Height = 3000, SubHeight = 1050, ColSec = "HW150x150x7x10", BeamSec = "HM194x150x6x9", BraceSec = "L63x63x6" },
                        new StructurePresetItem { Name = "标准工况 2 (中型推荐)", Span = 3600, Length = 1800, Height = 4200, SubHeight = 1800, ColSec = "HW200x200x8x12", BeamSec = "HW200x200x8x12", BraceSec = "L75x75x6" },
                        new StructurePresetItem { Name = "标准工况 3 (重型)", Span = 5400, Length = 2400, Height = 5600, SubHeight = 2600, ColSec = "HW250x250x9x14", BeamSec = "HN300x150x6.5x9", BraceSec = "L100x100x8" }
                    };
            }
        }

        public void SaveToXmlFile(string filePath)
        {
            XmlSerializer serializer = new XmlSerializer(typeof(SteelStructureParams));
            using (StreamWriter sw = new StreamWriter(filePath, false, System.Text.Encoding.UTF8))
            {
                serializer.Serialize(sw, this);
            }
        }

        public static SteelStructureParams LoadFromXmlFile(string filePath)
        {
            XmlSerializer serializer = new XmlSerializer(typeof(SteelStructureParams));
            using (StreamReader sr = new StreamReader(filePath, System.Text.Encoding.UTF8))
            {
                return (SteelStructureParams)serializer.Deserialize(sr);
            }
        }

        /// <summary>
        /// 从另一份参数整体复制（含位号、插入点、坐标系）。
        /// 供模板套用与预设应用使用，避免各处重复写字段。
        /// </summary>
        public void CopyFrom(SteelStructureParams source)
        {
            if (source == null || ReferenceEquals(source, this)) return;

            Tag = source.Tag;
            StructureType = source.StructureType;
            Origin = source.Origin;
            Span = source.Span;
            Length = source.Length;
            Height = source.Height;
            SubHeight = source.SubHeight;
            ColumnSection = source.ColumnSection;
            BeamSection = source.BeamSection;
            BraceSection = source.BraceSection;
            Material = source.Material;
            RotationRad = source.RotationRad;
            EndPointOffsetZ = source.EndPointOffsetZ;
            BayCount = source.BayCount;
            UseCurveFrame = source.UseCurveFrame;
            HelixCounterClockwise = source.HelixCounterClockwise;
            TopRadius = source.TopRadius;
            LockBaseElevation = source.LockBaseElevation;
            SectionAlign = source.SectionAlign;
            SectionOrientation = source.SectionOrientation;
            PlanAlign = source.PlanAlign;
            SkipStartPost = source.SkipStartPost;
            StairLayout = source.StairLayout;
            StairTurnLeft = source.StairTurnLeft;
            StairWellGap = source.StairWellGap;
            BaseType = source.BaseType;
            BasePlateThickness = source.BasePlateThickness;
            BasePlateMargin = source.BasePlateMargin;
            BaseStiffenerHeight = source.BaseStiffenerHeight;
            AnchorBoltDia = source.AnchorBoltDia;
            AnchorBoltCount = source.AnchorBoltCount;
            PedestalWidth = source.PedestalWidth;
            PedestalLength = source.PedestalLength;
            PedestalDepth = source.PedestalDepth;
            SupportRoot = source.SupportRoot;
            SupportInverted = source.SupportInverted;
            PipeClamp = source.PipeClamp;
            PipeNominalDia = source.PipeNominalDia;
            PipeCount = source.PipeCount;
            PipeSpacing = source.PipeSpacing;
            PipeClampPositionsSerialized = source.PipeClampPositionsSerialized ?? string.Empty;
            AssemblyGroupId = source.AssemblyGroupId ?? string.Empty;
            AssemblyGroupName = source.AssemblyGroupName ?? string.Empty;
            PlateShapeMode = source.PlateShapeMode;
            PlateOrientation = source.PlateOrientation;
            PlateSurfaceType = source.PlateSurfaceType;
            PlateThickness = source.PlateThickness;
            PlateWaveHeight = source.PlateWaveHeight;
            PlateWaveLength = source.PlateWaveLength;
            PlateWeirNotchWidth = source.PlateWeirNotchWidth;
            PlateWeirNotchDepth = source.PlateWeirNotchDepth;
            PlateWeirNotchCount = source.PlateWeirNotchCount;
            PlateBottomWidth = source.PlateBottomWidth;
            PlateBottomLength = source.PlateBottomLength;
            PlateContourSerialized = source.PlateContourSerialized ?? string.Empty;
            PlateBoltEnabled = source.PlateBoltEnabled;
            PlateBoltDiameter = source.PlateBoltDiameter;
            PlateBoltDesignation = source.PlateBoltDesignation;
            PlateBoltGrade = string.IsNullOrWhiteSpace(source.PlateBoltGrade) ? "10.9S" : source.PlateBoltGrade;
            PlateBoltRows = source.PlateBoltRows;
            PlateBoltColumns = source.PlateBoltColumns;
            PlateBoltEdgeMargin = source.PlateBoltEdgeMargin;
            PlateBoltLength = source.PlateBoltLength;
            FrameXx = source.FrameXx;
            FrameXy = source.FrameXy;
            FrameXz = source.FrameXz;
            FrameYx = source.FrameYx;
            FrameYy = source.FrameYy;
            FrameYz = source.FrameYz;
            FrameZx = source.FrameZx;
            FrameZy = source.FrameZy;
            FrameZz = source.FrameZz;
            TrimRecords = source.TrimRecords != null
                ? source.TrimRecords.ConvertAll(r => r?.Clone()).FindAll(r => r != null)
                : new List<MemberTrimRecord>();
        }

        public SteelStructureParams Clone()
        {
            return new SteelStructureParams
            {
                Tag = Tag,
                StructureType = StructureType,
                Origin = Origin,
                Span = Span,
                Length = Length,
                Height = Height,
                SubHeight = SubHeight,
                ColumnSection = ColumnSection,
                BeamSection = BeamSection,
                BraceSection = BraceSection,
                Material = Material,
                RotationRad = RotationRad,
                EndPointOffsetZ = EndPointOffsetZ,
                BayCount = BayCount,
                UseCurveFrame = UseCurveFrame,
                HelixCounterClockwise = HelixCounterClockwise,
                TopRadius = TopRadius,
                LockBaseElevation = LockBaseElevation,
                SectionAlign = SectionAlign,
                SectionOrientation = SectionOrientation,
                PlanAlign = PlanAlign,
                SkipStartPost = SkipStartPost,
                StairLayout = StairLayout,
                StairTurnLeft = StairTurnLeft,
                StairWellGap = StairWellGap,
                BaseType = BaseType,
                BasePlateThickness = BasePlateThickness,
                BasePlateMargin = BasePlateMargin,
                BaseStiffenerHeight = BaseStiffenerHeight,
                AnchorBoltDia = AnchorBoltDia,
                AnchorBoltCount = AnchorBoltCount,
                PedestalWidth = PedestalWidth,
                PedestalLength = PedestalLength,
                PedestalDepth = PedestalDepth,
                SupportRoot = SupportRoot,
                SupportInverted = SupportInverted,
                PipeClamp = PipeClamp,
                PipeNominalDia = PipeNominalDia,
                PipeCount = PipeCount,
                PipeSpacing = PipeSpacing,
                PipeClampPositionsSerialized = PipeClampPositionsSerialized ?? string.Empty,
                AssemblyGroupId = AssemblyGroupId ?? string.Empty,
                AssemblyGroupName = AssemblyGroupName ?? string.Empty,
                PlateShapeMode = PlateShapeMode,
                PlateOrientation = PlateOrientation,
                PlateSurfaceType = PlateSurfaceType,
                PlateThickness = PlateThickness,
                PlateWaveHeight = PlateWaveHeight,
                PlateWaveLength = PlateWaveLength,
                PlateWeirNotchWidth = PlateWeirNotchWidth,
                PlateWeirNotchDepth = PlateWeirNotchDepth,
                PlateWeirNotchCount = PlateWeirNotchCount,
                PlateBottomWidth = PlateBottomWidth,
                PlateBottomLength = PlateBottomLength,
                PlateContourSerialized = PlateContourSerialized ?? string.Empty,
                PlateBoltEnabled = PlateBoltEnabled,
                PlateBoltDiameter = PlateBoltDiameter,
                PlateBoltDesignation = PlateBoltDesignation,
                PlateBoltGrade = string.IsNullOrWhiteSpace(PlateBoltGrade) ? "10.9S" : PlateBoltGrade,
                PlateBoltRows = PlateBoltRows,
                PlateBoltColumns = PlateBoltColumns,
                PlateBoltEdgeMargin = PlateBoltEdgeMargin,
                PlateBoltLength = PlateBoltLength,
                FrameXx = FrameXx,
                FrameXy = FrameXy,
                FrameXz = FrameXz,
                FrameYx = FrameYx,
                FrameYy = FrameYy,
                FrameYz = FrameYz,
                FrameZx = FrameZx,
                FrameZy = FrameZy,
                FrameZz = FrameZz,
                TrimRecords = TrimRecords != null
                    ? TrimRecords.ConvertAll(r => r?.Clone()).FindAll(r => r != null)
                    : new List<MemberTrimRecord>()
            };
        }

        /// <summary>按端头替换切平记录：清除同一端头的旧剪切，保留另一端头已有剪切。</summary>
        public void SetTrimRecordForEnd(MemberTrimRecord record)
        {
            if (record == null) return;
            if (TrimRecords == null) TrimRecords = new List<MemberTrimRecord>();
            TrimRecords.RemoveAll(r => r == null || r.TrimStartEnd == record.TrimStartEnd);
            TrimRecords.Add(record.Clone());
        }

        public string SerializeTrimRecords()
        {
            if (TrimRecords == null || TrimRecords.Count == 0) return string.Empty;
            var items = new List<string>(TrimRecords.Count);
            foreach (var r in TrimRecords)
            {
                if (r == null) continue;
                items.Add(r.Serialize());
            }
            return string.Join(";", items);
        }

        public void LoadTrimRecordsFromSerialized(string text)
        {
            TrimRecords = new List<MemberTrimRecord>();
            if (string.IsNullOrWhiteSpace(text)) return;
            foreach (string token in text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var rec = MemberTrimRecord.Deserialize(token);
                if (rec != null) SetTrimRecordForEnd(rec);
            }
        }

        /// <summary>解析异形多边形钢板局部二维轮廓顶点。</summary>
        public List<Point2d> GetPlateContourPoints()
        {
            var pts = new List<Point2d>();
            if (string.IsNullOrWhiteSpace(PlateContourSerialized)) return pts;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            foreach (string seg in PlateContourSerialized.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] xy = seg.Split(',');
                if (xy.Length >= 2 &&
                    double.TryParse(xy[0], System.Globalization.NumberStyles.Float, inv, out double x) &&
                    double.TryParse(xy[1], System.Globalization.NumberStyles.Float, inv, out double y))
                {
                    pts.Add(new Point2d(x, y));
                }
            }
            return pts;
        }

        /// <summary>序列化异形多边形钢板局部二维轮廓顶点。</summary>
        public void SetPlateContourPoints(IEnumerable<Point2d> points)
        {
            if (points == null)
            {
                PlateContourSerialized = string.Empty;
                return;
            }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var tokens = new List<string>();
            foreach (Point2d pt in points)
            {
                tokens.Add(string.Concat(pt.X.ToString("G17", inv), ",", pt.Y.ToString("G17", inv)));
            }
            PlateContourSerialized = string.Join(";", tokens);
        }

        /// <summary>按鞋带公式计算异形多边形钢板投影净面积（mm²）。</summary>
        public double ComputePolygonPlateAreaMm2()
        {
            List<Point2d> pts = GetPlateContourPoints();
            if (pts.Count < 3) return Math.Max(10.0, Span) * Math.Max(10.0, Length);
            double sum = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                Point2d a = pts[i];
                Point2d b = pts[(i + 1) % pts.Count];
                sum += a.X * b.Y - b.X * a.Y;
            }
            double area = Math.Abs(sum) * 0.5;
            return area > 1.0 ? area : Math.Max(10.0, Span) * Math.Max(10.0, Length);
        }

        private static int TryParseNominalDiameterFromDesignation(string designation)
        {
            if (string.IsNullOrWhiteSpace(designation)) return 0;
            string s = designation.Trim();
            int start = 0;
            while (start < s.Length && !char.IsDigit(s[start])) start++;
            int end = start;
            while (end < s.Length && char.IsDigit(s[end])) end++;
            if (end > start && int.TryParse(s.Substring(start, end - start), out int dia) && dia > 0)
                return dia;
            return 0;
        }
    }

    /// <summary>单次端头切平持久化记录（供修改截面、拖拽夹点或主杆联动时自动延长重切）。</summary>
    public sealed class MemberTrimRecord
    {
        public int ModeInt { get; set; }
        public bool TrimStartEnd { get; set; }
        public string TargetHandle { get; set; } = string.Empty;
        public double PlanePointX { get; set; }
        public double PlanePointY { get; set; }
        public double PlanePointZ { get; set; }
        public double KeepNormalX { get; set; }
        public double KeepNormalY { get; set; }
        public double KeepNormalZ { get; set; } = 1.0;
        public double WeldGapMm { get; set; }
        public double BevelAngleDeg { get; set; } = 45.0;
        public bool BevelInWebPlane { get; set; } = true;
        public double? TargetZ { get; set; }
        public double ExtendMm { get; set; }

        public MemberTrimRecord Clone()
        {
            return new MemberTrimRecord
            {
                ModeInt = ModeInt,
                TrimStartEnd = TrimStartEnd,
                TargetHandle = TargetHandle ?? string.Empty,
                PlanePointX = PlanePointX,
                PlanePointY = PlanePointY,
                PlanePointZ = PlanePointZ,
                KeepNormalX = KeepNormalX,
                KeepNormalY = KeepNormalY,
                KeepNormalZ = KeepNormalZ,
                WeldGapMm = WeldGapMm,
                BevelAngleDeg = BevelAngleDeg,
                BevelInWebPlane = BevelInWebPlane,
                TargetZ = TargetZ,
                ExtendMm = ExtendMm
            };
        }

        public string Serialize()
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string tz = TargetZ.HasValue ? TargetZ.Value.ToString("G17", inv) : string.Empty;
            string safeHandle = (TargetHandle ?? string.Empty).Replace("|", "").Replace(";", "");
            return string.Join("|",
                ModeInt.ToString(inv),
                TrimStartEnd ? "1" : "0",
                safeHandle,
                PlanePointX.ToString("G17", inv),
                PlanePointY.ToString("G17", inv),
                PlanePointZ.ToString("G17", inv),
                KeepNormalX.ToString("G17", inv),
                KeepNormalY.ToString("G17", inv),
                KeepNormalZ.ToString("G17", inv),
                WeldGapMm.ToString("G17", inv),
                BevelAngleDeg.ToString("G17", inv),
                BevelInWebPlane ? "1" : "0",
                tz,
                ExtendMm.ToString("G17", inv));
        }

        public static MemberTrimRecord Deserialize(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            string[] parts = token.Split('|');
            if (parts.Length < 14) return null;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            if (!int.TryParse(parts[0], System.Globalization.NumberStyles.Integer, inv, out int modeInt)) return null;
            double ParseD(string s, double defVal = 0.0) =>
                double.TryParse(s, System.Globalization.NumberStyles.Float, inv, out double v) ? v : defVal;

            double? tz = null;
            if (!string.IsNullOrWhiteSpace(parts[12]) &&
                double.TryParse(parts[12], System.Globalization.NumberStyles.Float, inv, out double tzVal))
                tz = tzVal;

            return new MemberTrimRecord
            {
                ModeInt = modeInt,
                TrimStartEnd = parts[1] == "1",
                TargetHandle = parts[2] ?? string.Empty,
                PlanePointX = ParseD(parts[3]),
                PlanePointY = ParseD(parts[4]),
                PlanePointZ = ParseD(parts[5]),
                KeepNormalX = ParseD(parts[6]),
                KeepNormalY = ParseD(parts[7]),
                KeepNormalZ = ParseD(parts[8], 1.0),
                WeldGapMm = ParseD(parts[9]),
                BevelAngleDeg = ParseD(parts[10], 45.0),
                BevelInWebPlane = parts[11] != "0",
                TargetZ = tz,
                ExtendMm = ParseD(parts[13])
            };
        }
    }
}
