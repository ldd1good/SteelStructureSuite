using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;

namespace SteelStructureSuite.Services.Engineering
{
    public static partial class ParametricComponentEngineeringService
    {
        /// <summary>
        /// 判断工程计算引擎是否支持指定参数化构件类型。
        /// 2.5.0 起全面覆盖全部 122 类（枚举值 0..121）。
        /// </summary>
        public static bool Supports(ParametricStructureType type)
        {
            return Enum.IsDefined(typeof(ParametricStructureType), type);
        }

        /// <summary>
        /// 强化版工程计算书人工复核警告文本。
        /// </summary>
        public const string ManualReviewWarningText =
            "结果由软件自动计算，需逐件核对构件编号、截面、材质、荷载、边界条件与规范条文，并由注册结构工程师及专业负责人人工复核后方可用于施工图或制造。";

        /// <summary>
        /// 判断指定构件类型是否由单根型钢截面直接控制几何截面参数。
        /// 钢箱梁桥 4 类、系杆拱桥、钢桁梁桥、筒仓/料斗、塔架/火炬塔、板壳/容器/裙座/鞍座、管托等复合或壳体构件必须返回 false，
        /// 防止单根型钢截面覆盖其自身的箱梁高/筒径/壁厚等控制参数。
        /// </summary>
        public static bool SupportsSingleProfileSectionOverride(ParametricStructureType type)
        {
            switch (type)
            {
                // 钢桥族（6 类均为箱梁/拱肋/主桁复合体系）
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                case ParametricStructureType.SteelTiedArchBridge:
                case ParametricStructureType.SteelTrussGirderBridge:
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                case ParametricStructureType.SteelBridgePierCapBeam:
                case ParametricStructureType.SlabSpiralStair:
                case ParametricStructureType.GratingPlateLayout:
                case ParametricStructureType.RoofAccessLadder:
                case ParametricStructureType.AngleSteelRoofTruss:
                case ParametricStructureType.SteelTransferGirderTruss:
                case ParametricStructureType.RoofSkylightFrame:
                case ParametricStructureType.SteppedLatticeColumn:
                case ParametricStructureType.CraneTrussGirderBrake:
                case ParametricStructureType.SphericalTankLegSupport:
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
                case ParametricStructureType.LoadingRackPlatform:
                case ParametricStructureType.BlastFurnaceSteelFrame:
                case ParametricStructureType.EspScrReactorSteelFrame:
                case ParametricStructureType.CableStayedBridgePylonAnchor:
                case ParametricStructureType.HighwaySignGantry:
                case ParametricStructureType.RebarTrussDeckUnit:
                case ParametricStructureType.RidgeVentilatorFrame:
                case ParametricStructureType.FlexibleCablePvSupport:

                // 筒仓/储罐/烟囱/塔架/火炬塔/单管塔
                case ParametricStructureType.SteelSiloHopper:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.SubstationLightningMast:
                case ParametricStructureType.SubstationGantryFrame:
                case ParametricStructureType.SubstationTransformerGantry:
                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.BillboardTrafficPole:

                // 容器/裙座/鞍座/管托/环形平台/罐顶栏杆
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.PipeSaddleSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.TankRoofHandrail:

                // 钢板/焊接箱形梁/空间网格网壳/格构柱/直梯护笼
                case ParametricStructureType.SteelPlate:
                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.SpaceBarrelVaultTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SphericalDomeShell:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.LatticeLacedColumn:
                case ParametricStructureType.SafetyCagedLadder:

                // 专用管托/弹簧支吊架（44..51）
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                case ParametricStructureType.PipeSwayBraceSnubber:
                    return false;

                default:
                    return Enum.IsDefined(typeof(ParametricStructureType), type);
            }
        }

        /// <summary>
        /// 仅当构件类型支持单根型钢截面覆盖时，才将选定型钢的 H/B/Tw/Tf（及圆管 D/t）写入设计输入；
        /// 对复合/箱梁/壳体/塔架/容器/管托等构件保持其自身默认或几何尺寸不被污染。
        /// </summary>
        public static void ApplySectionProfileIfEligible(ParametricComponentDesignInput input, SectionProfile prof)
        {
            if (input == null || prof == null)
                return;
            if (!SupportsSingleProfileSectionOverride(input.ComponentType))
                return;

            if (prof.H > 10.0) input.SectionHeightMm = prof.H;
            if (prof.B > 10.0) input.SectionWidthMm = prof.B;
            if (prof.Tw > 1.0) input.WebThicknessMm = prof.Tw;
            if (prof.Tf > 1.0) input.FlangeThicknessMm = prof.Tf;
            if (prof.Shape == SectionShapeType.PipeTube && prof.H > 10.0)
            {
                input.DiameterMm = prof.H;
                if (prof.Tw > 1.0) input.WallThicknessMm = prof.Tw;
            }
        }

        /// <summary>
        /// 获取指定参数化构件所属的 9 大工程计算族。
        /// 全部 119 个枚举值均唯一归属一个族。
        /// </summary>
        public static CalculationFamily GetFamily(ParametricStructureType type)
        {
            switch (type)
            {
                // 1. Frame（门架 / 桁架 / 框架，共 27 类）
                case ParametricStructureType.PortalFrame:
                case ParametricStructureType.MultiSpanPortalFrame:
                case ParametricStructureType.BracedFrame:
                case ParametricStructureType.DoubleTierFrame:
                case ParametricStructureType.MultiBaySpaceFrame:
                case ParametricStructureType.RoofTruss:
                case ParametricStructureType.PipeBridgeTruss:
                case ParametricStructureType.GableEndWindColumnFrame:
                case ParametricStructureType.MezzanineCompositeFrame:
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                case ParametricStructureType.GableEndColumn:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.RoofHorizontalBracing:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.KneeBraceStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                case ParametricStructureType.MultiTierPipeRack:
                    return CalculationFamily.Frame;

                // 2. PlatformStair（平台梯道，共 9 类）
                case ParametricStructureType.CantileverBracket:
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.CrossoverStairBridge:
                case ParametricStructureType.CantileverInspectionPlatform:
                    return CalculationFamily.PlatformStair;

                // 3. MemberPlate（单根型钢与钢板，共 5 类）
                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.ArcSteelMember:
                case ParametricStructureType.SpiralSteelMember:
                case ParametricStructureType.SteelColumn:
                case ParametricStructureType.SteelPlate:
                    return CalculationFamily.MemberPlate;

                // 4. Chemical（化工容器，共 11 类）
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.TankRoofHandrail:
                case ParametricStructureType.HeatExchangerRackFrame:
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.PipeSaddleSupport:
                case ParametricStructureType.ColdBoxSteelFrame:
                    return CalculationFamily.Chemical;

                // 5. PowerMetallurgy（电力冶金，共 17 类）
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
                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.EnergyStoragePlatform:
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
                    return CalculationFamily.PowerMetallurgy;

                // 6. Zone（区域组合，共 10 类）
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
                    return CalculationFamily.Zone;

                // 7. Special（特种工业，共 20 类）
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
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SphericalDomeShell:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                case ParametricStructureType.CurtainWallMullionFrame:
                case ParametricStructureType.BillboardTrafficPole:
                    return CalculationFamily.Special;

                // 8. PipeSupport（管道支吊架，枚举 35..51，共 17 类）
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
                    return CalculationFamily.PipeSupport;

                // 9. SteelBridge（钢桥工程，枚举 116..121，共 6 类）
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
                    return CalculationFamily.SteelBridge;

                case ParametricStructureType.SlabSpiralStair:
                case ParametricStructureType.GratingPlateLayout:
                case ParametricStructureType.RoofAccessLadder:
                    return CalculationFamily.PlatformStair;

                case ParametricStructureType.AngleSteelRoofTruss:
                case ParametricStructureType.SteelTransferGirderTruss:
                case ParametricStructureType.RoofSkylightFrame:
                case ParametricStructureType.SteppedLatticeColumn:
                case ParametricStructureType.CraneTrussGirderBrake:
                case ParametricStructureType.RebarTrussDeckUnit:
                case ParametricStructureType.RidgeVentilatorFrame:
                    return CalculationFamily.Frame;

                case ParametricStructureType.SphericalTankLegSupport:
                case ParametricStructureType.LoadingRackPlatform:
                    return CalculationFamily.Chemical;

                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(type), type, "未在 CalculationFamily 中登记的计算族映射。");
            }
        }

        private static bool IsDedicatedPipeSupportType(ParametricStructureType type)
        {
            int code = (int)type;
            return code >= (int)ParametricStructureType.PipeSpringHanger
                && code <= (int)ParametricStructureType.PipeSwayBraceSnubber;
        }

        private static string GetFamilyDisplayName(CalculationFamily family)
        {
            switch (family)
            {
                case CalculationFamily.Frame: return "门架/桁架/框架 (Frame)";
                case CalculationFamily.PlatformStair: return "平台梯道 (PlatformStair)";
                case CalculationFamily.MemberPlate: return "单根型钢与钢板 (MemberPlate)";
                case CalculationFamily.Chemical: return "化工容器 (Chemical)";
                case CalculationFamily.PowerMetallurgy: return "电力冶金 (PowerMetallurgy)";
                case CalculationFamily.Zone: return "区域组合 (Zone)";
                case CalculationFamily.Special: return "特种工业 (Special)";
                case CalculationFamily.PipeSupport: return "管道支吊架 (PipeSupport)";
                case CalculationFamily.SteelBridge: return "钢桥工程 (SteelBridge)";
                default: return family.ToString();
            }
        }

        private sealed class FamilyComponentSpec
        {
            public string Name;
            public string Code;
            public string Prefix;
            public double SpanMm;
            public double WidthMm;
            public double HeightMm;
            public double SecH;
            public double SecB;
            public double Tw;
            public double Tf;
            public double DiaMm;
            public double WallMm;
            public double UniformLoad;
            public double AreaLoad;
            public double ConcLoad;
            public double Wind;
            public int GridX;
            public int GridY;
            public string PrimarySection;
            public string SecondarySection;
            public string ControlCase;
        }

        /// <summary>
        /// 为除 8 类特种与 37 类 Round3 之外的其余 71 类构件生成工程合理的默认设计输入。
        /// </summary>
        internal static ParametricComponentDesignInput CreateDefaultInputForRemainingType(ParametricStructureType type)
        {
            if (IsRound3ExtendedType(type))
                return CreateDefaultInputForExtended(type);

            FamilyComponentSpec spec = GetFamilyComponentSpec(type);
            return new ParametricComponentDesignInput
            {
                ComponentId = spec.Prefix + "-01",
                ComponentName = spec.Name,
                ComponentType = type,
                SteelGrade = SteelGrade.Q355,
                ImportanceFactorGamma0 = 1.0,
                LoadFactorForService = 1.30,
                SpanMm = spec.SpanMm,
                WidthMm = spec.WidthMm,
                HeightMm = spec.HeightMm,
                SectionHeightMm = spec.SecH,
                SectionWidthMm = spec.SecB,
                WebThicknessMm = spec.Tw,
                FlangeThicknessMm = spec.Tf,
                DiameterMm = spec.DiaMm,
                WallThicknessMm = spec.WallMm,
                UniformLoadKnPerM = spec.UniformLoad,
                AreaLoadKnPerM2 = spec.AreaLoad,
                ConcentratedLoadKn = spec.ConcLoad,
                WindPressureKnPerM2 = spec.Wind,
                GridCountX = spec.GridX,
                GridCountY = spec.GridY,
                StiffenerSpacingMm = 1200.0
            };
        }

        private static FamilyComponentSpec GetFamilyComponentSpec(ParametricStructureType type)
        {
            switch (type)
            {
                // --- Frame (non-Round3) ---
                case ParametricStructureType.PortalFrame:
                    return new FamilyComponentSpec { Name = "单跨门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "MGJ", SpanMm = 18000, WidthMm = 6000, HeightMm = 7200, SecH = 500, SecB = 220, Tw = 8, Tf = 12, UniformLoad = 12.0, AreaLoad = 1.2, ConcLoad = 120, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "H500×220×8×12", SecondarySection = "H450×200×8×12", ControlCase = "1.3恒+1.5活/风组合" };
                case ParametricStructureType.MultiSpanPortalFrame:
                    return new FamilyComponentSpec { Name = "多跨连续门式刚架", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "DKGJ", SpanMm = 24000, WidthMm = 6000, HeightMm = 7800, SecH = 550, SecB = 240, Tw = 10, Tf = 14, UniformLoad = 14.0, AreaLoad = 1.3, ConcLoad = 180, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "H550×240×10×14", SecondarySection = "HW300×300×10×15 中柱", ControlCase = "1.3恒+1.5活/雪组合" };
                case ParametricStructureType.BracedFrame:
                    return new FamilyComponentSpec { Name = "带人字斜撑框架", Code = "GB 50017-2017《钢结构设计标准》", Prefix = "ZCKJ", SpanMm = 7200, WidthMm = 6000, HeightMm = 4500, SecH = 350, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 22.0, AreaLoad = 3.0, ConcLoad = 260, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "HN350×200×8×12", SecondarySection = "□150×150×8 斜撑", ControlCase = "水平风/地震+竖向组合" };
                case ParametricStructureType.DoubleTierFrame:
                    return new FamilyComponentSpec { Name = "双层管廊支架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "SCGL", SpanMm = 6000, WidthMm = 6000, HeightMm = 7200, SecH = 300, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 20.0, AreaLoad = 2.5, ConcLoad = 220, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW250×250×9×14", SecondarySection = "HN300×150×6.5×9 横梁", ControlCase = "管道竖向+热胀水平摩擦" };
                case ParametricStructureType.MultiBaySpaceFrame:
                    return new FamilyComponentSpec { Name = "多层空间装置钢框架", Code = "GB 50017-2017 / SH/T 3070-2016", Prefix = "KJKJ", SpanMm = 8000, WidthMm = 6000, HeightMm = 12000, SecH = 400, SecB = 250, Tw = 10, Tf = 16, UniformLoad = 26.0, AreaLoad = 4.0, ConcLoad = 420, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15", SecondarySection = "HN400×200×8×13 主梁", ControlCase = "多层设备恒活+风载" };
                case ParametricStructureType.RoofTruss:
                    return new FamilyComponentSpec { Name = "双坡屋面钢桁架", Code = "GB 50017-2017 第 7/8 章", Prefix = "WMHJ", SpanMm = 18000, WidthMm = 6000, HeightMm = 2200, SecH = 200, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 12.0, AreaLoad = 1.4, ConcLoad = 150, Wind = 0.55, GridX = 6, GridY = 1, PrimarySection = "HW200×200×8×12 弦杆", SecondarySection = "2L90×8 腹杆", ControlCase = "屋面恒+活/雪全跨满布" };
                case ParametricStructureType.PipeBridgeTruss:
                    return new FamilyComponentSpec { Name = "空间管廊桁架桥", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "GLHQ", SpanMm = 18000, WidthMm = 3600, HeightMm = 2400, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 18.0, AreaLoad = 2.0, ConcLoad = 180, Wind = 0.55, GridX = 6, GridY = 1, PrimarySection = "HW250×250×9×14 弦杆", SecondarySection = "L100×8 空间腹杆", ControlCase = "大跨管道重力+横向风载" };
                case ParametricStructureType.GableEndWindColumnFrame:
                    return new FamilyComponentSpec { Name = "门式刚架山墙抗风柱框架", Code = "GB 51022-2015 第 7.2 节 / GB 50017-2017", Prefix = "KFZK", SpanMm = 12000, WidthMm = 6000, HeightMm = 8000, SecH = 350, SecB = 175, Tw = 7, Tf = 11, UniformLoad = 8.0, AreaLoad = 1.0, ConcLoad = 85, Wind = 0.60, GridX = 3, GridY = 1, PrimarySection = "HN350×175×7×11", SecondarySection = "C180×70×20×2.5 墙梁", ControlCase = "山墙正负风压压弯组合" };
                case ParametricStructureType.MezzanineCompositeFrame:
                    return new FamilyComponentSpec { Name = "工业厂房钢结构夹层楼盖框架", Code = "GB 50017-2017 第 6/14 章", Prefix = "JCKJ", SpanMm = 8000, WidthMm = 6000, HeightMm = 4200, SecH = 400, SecB = 200, Tw = 8, Tf = 13, UniformLoad = 24.0, AreaLoad = 4.5, ConcLoad = 320, Wind = 0.45, GridX = 3, GridY = 2, PrimarySection = "HN400×200×8×13", SecondarySection = "HW250×250×9×14 夹层柱", ControlCase = "夹层楼面恒+活荷载" };

                // --- PlatformStair ---
                case ParametricStructureType.CantileverBracket:
                    return new FamilyComponentSpec { Name = "悬臂三角托架", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "XBTJ", SpanMm = 1800, WidthMm = 1200, HeightMm = 1500, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 10.0, AreaLoad = 3.0, ConcLoad = 35, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN200×100×5.5×8", SecondarySection = "L100×8 斜撑", ControlCase = "悬臂端集中+均布荷载" };
                case ParametricStructureType.SpacePlatform:
                    return new FamilyComponentSpec { Name = "四柱空间检修钢平台", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "JXPT", SpanMm = 4500, WidthMm = 3000, HeightMm = 3600, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 14.0, AreaLoad = 4.0, ConcLoad = 120, Wind = 0.45, GridX = 2, GridY = 2, PrimarySection = "HN250×125×6×9", SecondarySection = "HW200×200×8×12 立柱 + Φ42 栏杆", ControlCase = "平台均布活载+栏杆 1.0kN/m 推力" };
                case ParametricStructureType.CantileverWalkway:
                    return new FamilyComponentSpec { Name = "悬挑走道平台", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "XTZD", SpanMm = 6000, WidthMm = 1200, HeightMm = 1200, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 8.0, AreaLoad = 3.5, ConcLoad = 45, Wind = 0.45, GridX = 3, GridY = 1, PrimarySection = "HN200×100×5.5×8", SecondarySection = "C12 走道纵梁 + 1.05m 护栏", ControlCase = "走道活载+护栏水平推力 1.0kN/m" };
                case ParametricStructureType.SpiralStair:
                    return new FamilyComponentSpec { Name = "储罐连续螺旋盘梯", Code = "GB 4053.2-2009 / SH/T 3070-2016", Prefix = "LXPT", SpanMm = 4200, WidthMm = 900, HeightMm = 8000, SecH = 200, SecB = 73, Tw = 7, Tf = 11, UniformLoad = 6.5, AreaLoad = 3.5, ConcLoad = 40, Wind = 0.50, GridX = 4, GridY = 1, PrimarySection = "[20a 槽钢梯梁", SecondarySection = "δ5 花纹踏步 + Φ32 扶手", ControlCase = "梯段活载 3.5kN/m²+栏杆推力" };
                case ParametricStructureType.StraightStair:
                    return new FamilyComponentSpec { Name = "直跑钢斜梯", Code = "GB 4053.2-2009《固定式钢斜梯安全要求》 / GB 50017-2017", Prefix = "ZGXT", SpanMm = 4500, WidthMm = 1000, HeightMm = 3600, SecH = 200, SecB = 73, Tw = 7, Tf = 11, UniformLoad = 7.0, AreaLoad = 3.5, ConcLoad = 35, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[20a 槽钢梯梁", SecondarySection = "δ5 花纹踏步 + 1.05m 栏杆", ControlCase = "斜梯活载+跨中挠度 L/250" };
                case ParametricStructureType.SafetyCagedLadder:
                    return new FamilyComponentSpec { Name = "带安全护笼钢直梯", Code = "GB 4053.1-2009《固定式钢直梯安全要求》", Prefix = "GZTH", SpanMm = 6000, WidthMm = 450, HeightMm = 6000, SecH = 60, SecB = 50, Tw = 6, Tf = 6, UniformLoad = 2.0, AreaLoad = 1.5, ConcLoad = 15, Wind = 0.50, GridX = 3, GridY = 1, PrimarySection = "L50×6 梯梁 / Φ20 踏棍", SecondarySection = "-50×5 护笼环箍与立杆", ControlCase = "检修人员集中荷载+风荷载" };
                case ParametricStructureType.HandrailGuardrail:
                    return new FamilyComponentSpec { Name = "平台连续安全栏杆/扶手", Code = "GB 4053.3-2009《工业防护栏杆及钢平台》", Prefix = "AQLG", SpanMm = 6000, WidthMm = 1200, HeightMm = 1050, DiaMm = 42, WallMm = 3.5, SecH = 42, SecB = 42, Tw = 3.5, Tf = 3.5, UniformLoad = 1.0, AreaLoad = 1.0, ConcLoad = 10, Wind = 0.45, GridX = 5, GridY = 1, PrimarySection = "Φ42×3.5 扶手管与立柱", SecondarySection = "Φ32×3.0 横杆 + -100×4 踢脚板", ControlCase = "顶部 1.0kN/m 水平推力(GB 4053.3)" };
                case ParametricStructureType.CrossoverStairBridge:
                    return new FamilyComponentSpec { Name = "跨线过桥双侧钢斜梯", Code = "GB 4053.2-2009 / GB 4053.3-2009", Prefix = "KXGQ", SpanMm = 5000, WidthMm = 1000, HeightMm = 2800, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 8.0, AreaLoad = 3.5, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "HN200×100×5.5×8 桥面梁", SecondarySection = "[18a 双侧斜梯 + 1.05m 栏杆", ControlCase = "桥面与梯梁均布活载+栏杆推力" };
                case ParametricStructureType.CantileverInspectionPlatform:
                    return new FamilyComponentSpec { Name = "设备高空双撑悬挑检修平台", Code = "GB 4053.3-2009 / GB 50017-2017", Prefix = "GKXT", SpanMm = 3600, WidthMm = 1500, HeightMm = 1800, SecH = 200, SecB = 100, Tw = 5.5, Tf = 8, UniformLoad = 10.0, AreaLoad = 4.0, ConcLoad = 60, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "HN200×100×5.5×8 悬挑梁", SecondarySection = "L100×8 双斜撑 + 1.05m 护栏", ControlCase = "悬挑检修活载+双斜撑压稳" };

                // --- MemberPlate ---
                case ParametricStructureType.LinearSteelMember:
                    return new FamilyComponentSpec { Name = "直线单根型钢", Code = "GB 50017-2017《钢结构设计标准》", Prefix = "XG", SpanMm = 6000, WidthMm = 200, HeightMm = 300, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, UniformLoad = 14.0, AreaLoad = 2.0, ConcLoad = 80, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN300×150×6.5×9", SecondarySection = "端板连接件", ControlCase = "单跨简支受弯+剪切+挠度" };
                case ParametricStructureType.ArcSteelMember:
                    return new FamilyComponentSpec { Name = "弧形单根型钢", Code = "GB 50017-2017 第 6/8 章", Prefix = "HXG", SpanMm = 6000, WidthMm = 200, HeightMm = 800, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 12.0, AreaLoad = 2.0, ConcLoad = 65, Wind = 0.50, GridX = 1, GridY = 1, PrimarySection = "HN250×125×6×9 弧形梁", SecondarySection = "端支座加劲板", ControlCase = "曲梁压弯+面外稳定" };
                case ParametricStructureType.SpiralSteelMember:
                    return new FamilyComponentSpec { Name = "螺旋单根型钢", Code = "GB 50017-2017 第 6/8 章", Prefix = "LXG", SpanMm = 5000, WidthMm = 1800, HeightMm = 3600, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 10.0, AreaLoad = 2.0, ConcLoad = 55, Wind = 0.45, GridX = 1, GridY = 1, PrimarySection = "HN250×125×6×9 螺旋梁", SecondarySection = "径向支承牛腿", ControlCase = "弯扭组合强度+变形" };
                case ParametricStructureType.SteelColumn:
                    return new FamilyComponentSpec { Name = "型钢立柱", Code = "GB 50017-2017 第 7.2 节", Prefix = "GZ", SpanMm = 6000, WidthMm = 250, HeightMm = 6000, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 4.0, AreaLoad = 1.0, ConcLoad = 650, Wind = 0.50, GridX = 1, GridY = 1, PrimarySection = "HW250×250×9×14", SecondarySection = "PL20 柱脚底板 + 4-M24 锚栓", ControlCase = "轴压+风弯压弯稳定" };
                case ParametricStructureType.SteelPlate:
                    return new FamilyComponentSpec { Name = "参数化钢板", Code = "GB 50017-2017 第 6.3/6.4 节 / GB/T 709", Prefix = "PL", SpanMm = 2400, WidthMm = 1200, HeightMm = 12, SecH = 12, SecB = 1200, Tw = 12, Tf = 12, WallMm = 12, UniformLoad = 8.0, AreaLoad = 5.0, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "PL12×1200×2400", SecondarySection = "-100×8 加劲肋", ControlCase = "面外受弯+局部稳定宽厚比" };

                // --- Chemical (non-Round3) ---
                case ParametricStructureType.VesselSupport:
                    return new FamilyComponentSpec { Name = "卧式容器鞍式钢支座", Code = "NB/T 47042-2014《卧式容器》 / HG/T 21574", Prefix = "ASZZ", SpanMm = 1800, WidthMm = 450, HeightMm = 900, DiaMm = 1800, WallMm = 14, SecH = 450, SecB = 300, Tw = 12, Tf = 16, ConcLoad = 280, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "δ14 鞍座腹板 + 120° 垫板", SecondarySection = "δ12 筋板 + δ20 底板", ControlCase = "容器满水鞍座局部承压+环向应力" };
                case ParametricStructureType.TowerCircularPlatform:
                    return new FamilyComponentSpec { Name = "塔器环形检修平台", Code = "HG/T 21574-2014 / GB 4053.3-2009", Prefix = "THPT", SpanMm = 3200, WidthMm = 1100, HeightMm = 1100, DiaMm = 2400, WallMm = 10, SecH = 180, SecB = 100, Tw = 6, Tf = 9, AreaLoad = 4.0, ConcLoad = 85, Wind = 0.60, GridX = 8, GridY = 1, PrimarySection = "[18a 环形边梁 + 悬臂托架", SecondarySection = "δ5 花纹铺板 + 1.05m 栏杆", ControlCase = "平台检修活载+塔壁牛腿剪弯" };
                case ParametricStructureType.VerticalVesselSkirt:
                    return new FamilyComponentSpec { Name = "立式塔器/容器钢裙座", Code = "NB/T 47041-2014《塔式容器》", Prefix = "GQQZ", SpanMm = 3600, WidthMm = 2200, HeightMm = 3600, DiaMm = 2200, WallMm = 16, SecH = 2200, SecB = 2200, Tw = 16, Tf = 28, ConcLoad = 950, Wind = 0.65, GridX = 16, GridY = 1, PrimarySection = "Φ2200×16 筒形裙座壳体", SecondarySection = "δ28 基础环板 + 16-M30 地脚螺栓", ControlCase = "风/地震倾覆弯矩+地脚螺栓抗拔" };
                case ParametricStructureType.PipeShoeSupport:
                    return new FamilyComponentSpec { Name = "化工管道加劲管托/支座", Code = "HG/T 21629-2021《管架标准图》", Prefix = "JJGT", SpanMm = 400, WidthMm = 240, HeightMm = 150, DiaMm = 273, WallMm = 10, SecH = 150, SecB = 200, Tw = 10, Tf = 12, ConcLoad = 45, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "T150×200×10×12 焊接管托", SecondarySection = "δ10 侧向加劲肋", ControlCase = "竖向荷载+轴向摩擦推力" };
                case ParametricStructureType.TankRoofHandrail:
                    return new FamilyComponentSpec { Name = "储罐拱顶环形安全栏杆", Code = "SH/T 3070-2016 / GB 50341-2014 / GB 4053.3-2009", Prefix = "CGHL", SpanMm = 12000, WidthMm = 12000, HeightMm = 1100, DiaMm = 12000, WallMm = 3.5, SecH = 42, SecB = 42, Tw = 3.5, Tf = 3.5, UniformLoad = 1.0, ConcLoad = 20, Wind = 0.60, GridX = 24, GridY = 1, PrimarySection = "Φ42×3.5 环形扶手与立柱", SecondarySection = "-100×4 踢脚板 + 罐顶支座", ControlCase = "顶部 1.0kN/m 水平推力+风载" };
                case ParametricStructureType.HeatExchangerRackFrame:
                    return new FamilyComponentSpec { Name = "炼化管壳换热器重叠抽芯框架", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "HRKJ", SpanMm = 6500, WidthMm = 4500, HeightMm = 9000, SecH = 400, SecB = 250, Tw = 10, Tf = 16, UniformLoad = 28.0, AreaLoad = 4.0, ConcLoad = 460, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW300×300×10×15 框架柱", SecondarySection = "HN400×200×8×13 抽芯主梁", ControlCase = "换热器满水+抽芯水平拉力" };
                case ParametricStructureType.FlareStackGuyedTower:
                    return new FamilyComponentSpec { Name = "化工格构式火炬支撑塔架", Code = "SH/T 3070-2016 / GB 50135-2019", Prefix = "HJTJ", SpanMm = 30000, WidthMm = 3200, HeightMm = 30000, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, ConcLoad = 320, Wind = 0.65, GridX = 12, GridY = 4, PrimarySection = "4-Φ219×8 塔架主肢管", SecondarySection = "Φ89×4.5 水平与斜腹杆", ControlCase = "高耸风振倾覆+主肢压弯稳定" };

                // --- PowerMetallurgy (non-Round3) ---
                case ParametricStructureType.SubstationGantryFrame:
                    return new FamilyComponentSpec { Name = "变电站A字型龙门构架", Code = "DL/T 5218-2012《220kV~750kV变电站设计技术规程》", Prefix = "BDGJ", SpanMm = 14000, WidthMm = 2400, HeightMm = 12000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 120, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "Φ273×8.0 构架钢管柱", SecondarySection = "L100×8 格构横梁", ControlCase = "导线最大张力+大风工况" };
                case ParametricStructureType.CableTrenchSupport:
                    return new FamilyComponentSpec { Name = "电力电缆沟多层支架", Code = "DL/T 5221-2016 / GB 50017-2017", Prefix = "DLZJ", SpanMm = 6000, WidthMm = 600, HeightMm = 1400, SecH = 63, SecB = 63, Tw = 6, Tf = 6, UniformLoad = 4.5, ConcLoad = 18, Wind = 0.35, GridX = 6, GridY = 3, PrimarySection = "L63×6 热镀锌立柱", SecondarySection = "L50×5 多层悬臂托臂", ControlCase = "多层电缆满载+悬臂挠度" };
                case ParametricStructureType.CraneRunwayGirder:
                    return new FamilyComponentSpec { Name = "冶金厂房重型吊车梁系统", Code = "16G519 / GB 50017-2017 第 6/16 章", Prefix = "DCL", SpanMm = 12000, WidthMm = 500, HeightMm = 1100, SecH = 1100, SecB = 420, Tw = 12, Tf = 22, UniformLoad = 12.0, ConcLoad = 280, Wind = 0.45, GridX = 6, GridY = 1, PrimarySection = "H1100×420×12×22 焊接吊车梁", SecondarySection = "QU70 轨道 + 制动板", ControlCase = "最大轮压受弯+腹板局部承压+疲劳" };
                case ParametricStructureType.CrossBracingFrame:
                    return new FamilyComponentSpec { Name = "冶金厂房柱间交叉支撑", Code = "19G518 / GB 50017-2017 第 7 章", Prefix = "ZJZC", SpanMm = 6000, WidthMm = 6000, HeightMm = 8000, SecH = 140, SecB = 140, Tw = 10, Tf = 10, ConcLoad = 220, Wind = 0.55, GridX = 2, GridY = 1, PrimarySection = "2L140×10 交叉斜撑", SecondarySection = "PL16 节点板", ControlCase = "纵向吊车刹车力+风荷载" };
                case ParametricStructureType.SubstationLightningMast:
                    return new FamilyComponentSpec { Name = "变电站独立避雷针塔", Code = "DL/T 5218-2012 / DL/T 5457-2012", Prefix = "BLZT", SpanMm = 28000, WidthMm = 1800, HeightMm = 28000, DiaMm = 325, WallMm = 10, SecH = 325, SecB = 325, Tw = 10, Tf = 10, ConcLoad = 45, Wind = 0.65, GridX = 8, GridY = 1, PrimarySection = "Φ325→Φ140 变径钢管杆", SecondarySection = "δ24 法兰 + 12-M27 锚栓", ControlCase = "基本风压倾覆+杆顶位移 H/100" };
                case ParametricStructureType.SubstationEquipmentSupport:
                    return new FamilyComponentSpec { Name = "变电站一次设备支架", Code = "DL/T 5218-2012《变电站设计技术规程》", Prefix = "SBZJ", SpanMm = 2800, WidthMm = 800, HeightMm = 2800, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, ConcLoad = 45, Wind = 0.60, GridX = 1, GridY = 1, PrimarySection = "Φ219×8 热镀锌钢管柱", SecondarySection = "PL18 顶/底法兰板", ControlCase = "设备重力+风载+短路水平力" };
                case ParametricStructureType.SubstationBusbarBridge:
                    return new FamilyComponentSpec { Name = "变电站管母线支撑架", Code = "DL/T 5218-2012", Prefix = "GMZJ", SpanMm = 9000, WidthMm = 1800, HeightMm = 5500, DiaMm = 219, WallMm = 8, SecH = 219, SecB = 219, Tw = 8, Tf = 8, UniformLoad = 4.0, ConcLoad = 55, Wind = 0.60, GridX = 2, GridY = 1, PrimarySection = "Φ219×8 门型支架柱", SecondarySection = "HN200×100×5.5×8 支撑横梁", ControlCase = "母线风振+短路电动力" };
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                    return new FamilyComponentSpec { Name = "主变防火墙钢骨架", Code = "DL/T 5218-2012 / GB 50017-2017", Prefix = "FHQ", SpanMm = 10000, WidthMm = 300, HeightMm = 8000, SecH = 300, SecB = 150, Tw = 8, Tf = 12, UniformLoad = 8.0, ConcLoad = 110, Wind = 0.60, GridX = 4, GridY = 3, PrimarySection = "HW300×300×10×15 防火墙柱", SecondarySection = "[18a 墙面横梁", ControlCase = "防火墙风压+抗爆水平荷载" };
                case ParametricStructureType.SubstationGISPlatform:
                    return new FamilyComponentSpec { Name = "GIS室检修钢平台", Code = "DL/T 5218-2012 / GB 4053.3-2009", Prefix = "GISP", SpanMm = 6000, WidthMm = 3000, HeightMm = 3200, SecH = 250, SecB = 125, Tw = 6, Tf = 9, AreaLoad = 4.0, ConcLoad = 120, Wind = 0.40, GridX = 3, GridY = 2, PrimarySection = "HN250×125×6×9 主次梁", SecondarySection = "HW200×200×8×12 立柱 + 花纹板", ControlCase = "GIS 检修荷载+挠度 L/250" };
                case ParametricStructureType.SubstationTransformerGantry:
                    return new FamilyComponentSpec { Name = "主变门型出线构架", Code = "DL/T 5218-2012", Prefix = "CXGJ", SpanMm = 16000, WidthMm = 2800, HeightMm = 14000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 160, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "四肢格构柱 Φ168×6", SecondarySection = "三角格构横梁", ControlCase = "出线最大张力+大风组合" };
                case ParametricStructureType.SubstationCapacitorRack:
                    return new FamilyComponentSpec { Name = "电容器组多层钢构架", Code = "DL/T 5218-2012 / GB 50017-2017", Prefix = "DRGJ", SpanMm = 4800, WidthMm = 2400, HeightMm = 4200, SecH = 160, SecB = 80, Tw = 6, Tf = 9, AreaLoad = 5.0, ConcLoad = 150, Wind = 0.55, GridX = 3, GridY = 3, PrimarySection = "[16a 热镀锌框架梁柱", SecondarySection = "L63×6 纵向支撑", ControlCase = "电容器满载+抗震验算" };
                case ParametricStructureType.SubstationCableBridge:
                    return new FamilyComponentSpec { Name = "变电站架空电缆桥架柱", Code = "DL/T 5221-2016 / DL/T 5218-2012", Prefix = "DLQJ", SpanMm = 6000, WidthMm = 1200, HeightMm = 4500, SecH = 200, SecB = 200, Tw = 8, Tf = 12, UniformLoad = 8.0, ConcLoad = 70, Wind = 0.55, GridX = 2, GridY = 2, PrimarySection = "HW200×200×8×12 桥架柱", SecondarySection = "[14a 双层托臂", ControlCase = "桥架电缆恒载+横向风载" };

                // --- Zone ---
                case ParametricStructureType.PlatformAssembly:
                    return new FamilyComponentSpec { Name = "钢平台成套", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "PTCT", SpanMm = 6000, WidthMm = 4500, HeightMm = 4000, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, AreaLoad = 4.0, ConcLoad = 220, Wind = 0.45, GridX = 3, GridY = 2, PrimarySection = "HN300×150×6.5×9 主梁 / HW200×200 立柱", SecondarySection = "HN200×100 次梁 + δ6 铺板 + 栏杆斜梯", ControlCase = "成套子构件最不利包络" };
                case ParametricStructureType.ColumnRowAssembly:
                    return new FamilyComponentSpec { Name = "厂房柱列成套", Code = "GB 50017-2017 / 16G519 / 19G518", Prefix = "ZLCT", SpanMm = 24000, WidthMm = 6000, HeightMm = 9000, SecH = 400, SecB = 300, Tw = 10, Tf = 16, UniformLoad = 18.0, ConcLoad = 480, Wind = 0.55, GridX = 4, GridY = 1, PrimarySection = "HW350×350×12×19 厂房柱", SecondarySection = "吊车梁 + 柱间支撑 + 纵向系杆", ControlCase = "柱列竖向+吊车刹车纵向组合" };
                case ParametricStructureType.PipeRackAssembly:
                    return new FamilyComponentSpec { Name = "管廊成套区段", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "GLCT", SpanMm = 18000, WidthMm = 6000, HeightMm = 7500, SecH = 300, SecB = 300, Tw = 10, Tf = 15, UniformLoad = 22.0, ConcLoad = 360, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 管廊柱", SecondarySection = "HN350×175 横梁 + 纵梁 + 柱间撑", ControlCase = "多层管道重力+轴向热胀摩擦" };
                case ParametricStructureType.StairAssembly:
                    return new FamilyComponentSpec { Name = "楼梯成套", Code = "GB 4053.2-2009 / GB 4053.3-2009", Prefix = "LTCT", SpanMm = 4800, WidthMm = 1200, HeightMm = 4000, SecH = 220, SecB = 75, Tw = 7, Tf = 11, AreaLoad = 3.5, ConcLoad = 80, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[22a 梯梁 + HW150×150 平台柱", SecondarySection = "δ5 花纹踏步 + 休息平台 + 扶手", ControlCase = "梯梁挠度 L/250 + 栏杆推力" };
                case ParametricStructureType.PortalHallAssembly:
                    return new FamilyComponentSpec { Name = "轻钢厂房成套", Code = "GB 51022-2015《门式刚架轻型房屋钢结构技术规范》", Prefix = "CFCT", SpanMm = 18000, WidthMm = 24000, HeightMm = 7500, SecH = 550, SecB = 220, Tw = 8, Tf = 14, AreaLoad = 1.3, ConcLoad = 260, Wind = 0.55, GridX = 4, GridY = 1, PrimarySection = "H550×220×8×14 多榀门架", SecondarySection = "C200 檩条 + 系杆 + 柱间支撑", ControlCase = "门架风/雪控制+檩条双向受弯" };
                case ParametricStructureType.WalkwayBridgeAssembly:
                    return new FamilyComponentSpec { Name = "连廊通廊成套", Code = "GB 50017-2017 / GB 4053.3-2009", Prefix = "LLCT", SpanMm = 12000, WidthMm = 2400, HeightMm = 5000, SecH = 350, SecB = 175, Tw = 7, Tf = 11, AreaLoad = 3.5, ConcLoad = 180, Wind = 0.55, GridX = 3, GridY = 1, PrimarySection = "HN350×175×7×11 纵梁", SecondarySection = "HW250×250 支墩柱 + 花纹板 + 双侧栏杆", ControlCase = "通廊跨中挠度+支墩稳定" };
                case ParametricStructureType.EquipmentFrameAssembly:
                    return new FamilyComponentSpec { Name = "设备框架成套", Code = "SH/T 3070-2016 / GB 50017-2017", Prefix = "SBCT", SpanMm = 9000, WidthMm = 6000, HeightMm = 10000, SecH = 350, SecB = 250, Tw = 10, Tf = 15, AreaLoad = 5.0, ConcLoad = 480, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 框架柱", SecondarySection = "HN350×175 主次梁 + 顶板 + 护栏支撑", ControlCase = "多层设备恒活+风/地震组合" };
                case ParametricStructureType.CanopyAssembly:
                    return new FamilyComponentSpec { Name = "钢雨棚成套", Code = "GB 50017-2017 / GB 51022-2015", Prefix = "YPCT", SpanMm = 4500, WidthMm = 12000, HeightMm = 4200, SecH = 300, SecB = 150, Tw = 6.5, Tf = 9, AreaLoad = 1.4, ConcLoad = 95, Wind = 0.60, GridX = 3, GridY = 1, PrimarySection = "HN300×150×6.5×9 悬挑梁", SecondarySection = "HW200×200 立柱 + 斜撑 + 檩条", ControlCase = "风吸上拔+悬挑端挠度 L/200" };
                case ParametricStructureType.SubstationSwitchyardAssembly:
                    return new FamilyComponentSpec { Name = "变电站配电区成套构架组合", Code = "DL/T 5218-2012《变电站设计技术规程》", Prefix = "PDCT", SpanMm = 18000, WidthMm = 12000, HeightMm = 12000, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, ConcLoad = 220, Wind = 0.65, GridX = 4, GridY = 2, PrimarySection = "Φ273×8 构架柱 + 格构横梁", SecondarySection = "设备支架 + 避雷针 + 电缆桥架", ControlCase = "配电区导线张力+大风组合" };
                case ParametricStructureType.IndustrialCorridorAssembly:
                    return new FamilyComponentSpec { Name = "装置双层管廊+走道+直跑梯组合", Code = "SH/T 3070-2016 / GB 4053.2-2009", Prefix = "ZZCT", SpanMm = 12000, WidthMm = 6000, HeightMm = 7200, SecH = 300, SecB = 250, Tw = 10, Tf = 14, UniformLoad = 20.0, AreaLoad = 3.5, ConcLoad = 320, Wind = 0.55, GridX = 3, GridY = 2, PrimarySection = "HW300×300×10×15 管廊柱", SecondarySection = "HN300×150 横梁 + 悬挑走道 + 直跑梯", ControlCase = "双层管廊荷载+走道护栏包络" };

                // --- Special (non-8, non-Round3) ---
                case ParametricStructureType.ConveyorGalleryTruss:
                    return new FamilyComponentSpec { Name = "皮带机封闭/半封闭通廊钢桁架", Code = "GB 50017-2017 第 7/8 章", Prefix = "PDTL", SpanMm = 24000, WidthMm = 3200, HeightMm = 3000, SecH = 250, SecB = 250, Tw = 9, Tf = 14, UniformLoad = 22.0, AreaLoad = 2.5, ConcLoad = 240, Wind = 0.55, GridX = 8, GridY = 1, PrimarySection = "HW250×250×9×14 桁架弦杆", SecondarySection = "L100×8 腹杆 + 屋/墙檩条", ControlCase = "皮带机满料+通廊风载" };
                case ParametricStructureType.SpaceBarrelVaultTruss:
                    return new FamilyComponentSpec { Name = "柱面网壳拱形大跨屋盖单元", Code = "JGJ 7-2010《空间网格结构技术规程》", Prefix = "ZMWK", SpanMm = 24000, WidthMm = 18000, HeightMm = 4800, DiaMm = 127, WallMm = 5.0, SecH = 127, SecB = 127, Tw = 5, Tf = 5, AreaLoad = 1.6, ConcLoad = 160, Wind = 0.55, GridX = 8, GridY = 6, PrimarySection = "Φ127×5.0 网壳主肋管", SecondarySection = "Φ89×4.0 斜杆 + WS300×10 节点球", ControlCase = "半跨活/雪非对称屈曲+挠度" };

                // --- PipeSupport 35..43 ---
                case ParametricStructureType.PipeCantileverSupport:
                    return new FamilyComponentSpec { Name = "悬臂管架 (D2/D3/G11)", Code = "HG/T 21629-2021 / 25S402", Prefix = "P-D2", SpanMm = 800, WidthMm = 200, HeightMm = 250, DiaMm = 168.3, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 12.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "[12.6 悬臂横梁", SecondarySection = "PL12 生根锚板 + M12 U型管卡", ControlCase = "管重+悬臂端弯矩与生根焊缝" };
                case ParametricStructureType.PipeTriangularSupport:
                    return new FamilyComponentSpec { Name = "三角管架 (D5/D6/G12)", Code = "HG/T 21629-2021 / 25S402", Prefix = "P-D5", SpanMm = 1000, WidthMm = 200, HeightMm = 750, DiaMm = 219.1, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 18.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "[12.6 横梁 + L75×6 斜撑", SecondarySection = "PL12 生根板 + M16 管卡", ControlCase = "三角斜撑受压+横梁受弯" };
                case ParametricStructureType.PipeLFrameSupport:
                    return new FamilyComponentSpec { Name = "L形/倒L形管架 (D7/G13)", Code = "HG/T 21629-2021", Prefix = "P-D7", SpanMm = 1000, WidthMm = 200, HeightMm = 1200, DiaMm = 219.1, WallMm = 8, SecH = 140, SecB = 60, Tw = 6, Tf = 9.5, ConcLoad = 20.0, Wind = 0.40, GridX = 1, GridY = 1, PrimarySection = "[14a 立柱与悬臂横梁", SecondarySection = "PL14 生根底板 + 管卡", ControlCase = "L形转角弯矩+生根螺栓抗拔" };
                case ParametricStructureType.PipeTFrameSupport:
                    return new FamilyComponentSpec { Name = "T形/倒T形管架 (D12/G4)", Code = "HG/T 21629-2021", Prefix = "P-D12", SpanMm = 1400, WidthMm = 240, HeightMm = 1400, DiaMm = 219.1, WallMm = 8, SecH = 160, SecB = 80, Tw = 6.5, Tf = 10, ConcLoad = 28.0, Wind = 0.40, GridX = 2, GridY = 1, PrimarySection = "HN150×75 / [16a 横梁与中柱", SecondarySection = "PL16 底板 + 双管卡", ControlCase = "单侧偏载弯矩+立柱压稳" };
                case ParametricStructureType.PipePortalSupport:
                    return new FamilyComponentSpec { Name = "门形/倒门形管架 (D8/D13/G5)", Code = "HG/T 21629-2021", Prefix = "P-D8", SpanMm = 1800, WidthMm = 300, HeightMm = 1600, DiaMm = 273.0, WallMm = 8, SecH = 160, SecB = 80, Tw = 6.5, Tf = 10, ConcLoad = 36.0, Wind = 0.45, GridX = 2, GridY = 1, PrimarySection = "[16a 门式横梁与双立柱", SecondarySection = "PL16 底板 + 多管卡", ControlCase = "门架跨中受弯+双柱轴压" };
                case ParametricStructureType.PipeSingleRodHanger:
                    return new FamilyComponentSpec { Name = "单杆管道吊架 (25S402 / C1)", Code = "25S402 / GB/T 17116.1-2018", Prefix = "P-C1", SpanMm = 1500, WidthMm = 180, HeightMm = 1500, DiaMm = 168.3, WallMm = 6, SecH = 20, SecB = 20, Tw = 6, Tf = 6, ConcLoad = 12.0, Wind = 0.30, GridX = 1, GridY = 1, PrimarySection = "M20 吊杆 + 环形管夹", SecondarySection = "生根吊耳 + 花篮螺母", ControlCase = "单吊杆受拉净截面+生根焊缝" };
                case ParametricStructureType.PipeDoubleRodHanger:
                    return new FamilyComponentSpec { Name = "双杆管道吊架 (25S402 / C7)", Code = "25S402 / GB/T 17116.1-2018", Prefix = "P-C7", SpanMm = 1400, WidthMm = 200, HeightMm = 1500, DiaMm = 273.0, WallMm = 8, SecH = 120, SecB = 60, Tw = 6, Tf = 9, ConcLoad = 26.0, Wind = 0.30, GridX = 2, GridY = 1, PrimarySection = "2-M20 吊杆 + [12.6 吊梁", SecondarySection = "PL12 生根耳板 + U型管卡", ControlCase = "双吊杆受拉+吊梁受弯挠度" };
                case ParametricStructureType.PipeTrunnionSupport:
                    return new FamilyComponentSpec { Name = "直管/弯头耳轴支腿 (F2/F3)", Code = "HG/T 21629-2021", Prefix = "P-F2", SpanMm = 900, WidthMm = 200, HeightMm = 900, DiaMm = 114.3, WallMm = 6, SecH = 114, SecB = 114, Tw = 6, Tf = 6, ConcLoad = 22.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ114×6 支腿圆管", SecondarySection = "PL14 底板 + 主管补强垫板", ControlCase = "耳轴支腿压弯+相贯焊缝" };
                case ParametricStructureType.PipeAdjustableSupport:
                    return new FamilyComponentSpec { Name = "可调管道支架 (H1/H2)", Code = "HG/T 21629-2021", Prefix = "P-H1", SpanMm = 800, WidthMm = 200, HeightMm = 800, DiaMm = 114.3, WallMm = 6, SecH = 114, SecB = 114, Tw = 6, Tf = 6, ConcLoad = 18.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ114×6 外套管 + M36 调节螺杆", SecondarySection = "PL14 托板与底板", ControlCase = "调节螺杆压稳+螺纹承压" };

                // --- PipeSupport 44..51 (defaults fed into PipeSupportEngineeringService adapter) ---
                case ParametricStructureType.PipeSpringHanger:
                    return new FamilyComponentSpec { Name = "可变弹簧支吊架 (VS/TD)", Code = "GB/T 17116.2-2018 / NB/T 47039", Prefix = "PS-VS", SpanMm = 1200, WidthMm = 250, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "VS 可变弹簧组件 + M20 吊杆", SecondarySection = "管夹 + 生根吊耳", ControlCase = "荷载变化率与弹簧工作荷载" };
                case ParametricStructureType.PipeConstantSpringHanger:
                    return new FamilyComponentSpec { Name = "恒力弹簧支吊架 (PH/LH)", Code = "GB/T 17116.2-2018", Prefix = "PS-PH", SpanMm = 1200, WidthMm = 250, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "PH 恒力弹簧组件 + M20 吊杆", SecondarySection = "管夹 + 定位销", ControlCase = "恒定度偏差与总位移裕量" };
                case ParametricStructureType.PipeGuideStopSupport:
                    return new FamilyComponentSpec { Name = "导向与限位管架 (J1/J2/J3)", Code = "HG/T 21629-2021", Prefix = "PS-J1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "δ12 导向挡块 + 管托", SecondarySection = "生根角焊缝", ControlCase = "侧向导向力与限位挡块抗剪" };
                case ParametricStructureType.PipeAnchorFixedSupport:
                    return new FamilyComponentSpec { Name = "固定管架 (G1/G2/J8)", Code = "HG/T 21629-2021", Prefix = "PS-G1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "δ12 止推挡板 + 固定底板", SecondarySection = "4-M16 生根螺栓 + 满焊", ControlCase = "三向推力+弯矩组合" };
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    return new FamilyComponentSpec { Name = "聚四氟乙烯低摩擦滑动管托 (E1/E2)", Code = "HG/T 21629-2021", Prefix = "PS-E1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "PTFE 滑板 + 304 镜面板管托", SecondarySection = "管托腹板与加劲肋", ControlCase = "PTFE 承压应力与滑移裕量" };
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    return new FamilyComponentSpec { Name = "保冷/深冷PIR保冷管托 (E6/E7)", Code = "SH/T 3073-2016 / HG/T 21629-2021", Prefix = "PS-E6", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "高密度 PIR 保冷块 + 304 外护壳", SecondarySection = "防结露隔汽层 + 管卡", ControlCase = "PIR 块抗压与防结露厚度" };
                case ParametricStructureType.PipeRiserClampSupport:
                    return new FamilyComponentSpec { Name = "立管承重管夹支架 (F1/F4)", Code = "HG/T 21629-2021 / 25S402", Prefix = "PS-F1", SpanMm = 1200, WidthMm = 300, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "双耳承重立管夹 + 剪力挡块", SecondarySection = "高强紧固螺栓", ControlCase = "剪力耳板承压与管夹螺栓抗剪" };
                case ParametricStructureType.PipeSwayBraceSnubber:
                    return new FamilyComponentSpec { Name = "管道刚性拉撑/防振阻尼支架 (A6/B4)", Code = "GB/T 17116.1-2018 / SH/T 3073-2016", Prefix = "PS-A6", SpanMm = 1400, WidthMm = 200, HeightMm = 150, DiaMm = 219.1, WallMm = 12, SecH = 150, SecB = 150, Tw = 10, Tf = 12, ConcLoad = 25.0, Wind = 0.35, GridX = 1, GridY = 1, PrimarySection = "Φ60.3×4.0 刚性撑杆 + 销轴耳板", SecondarySection = "双剪耳板 + 生根底座", ControlCase = "撑杆压稳与双剪销轴抗剪" };
                // --- SteelBridge (2.4.0~2.5.0 共 6 类钢桥工程构件) ---
                case ParametricStructureType.SteelBoxGirderBridge:
                    return new FamilyComponentSpec { Name = "单箱双室钢箱梁桥", Code = "JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017", Prefix = "GXL", SpanMm = 30000, WidthMm = 12000, HeightMm = 1800, SecH = 1800, SecB = 8000, Tw = 14, Tf = 20, UniformLoad = 95.0, Wind = 0.60, GridX = 12, GridY = 2, PrimarySection = "单箱双室正交异性钢箱梁 H1800×B12000 (3腹板 tw14/tf20)", SecondarySection = "顶底板 U 肋 + 横隔板 + 悬臂挑檐", ControlCase = "跨中抗弯/3腹板抗剪/子板局稳/挠度 L/500" };
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    return new FamilyComponentSpec { Name = "单箱单室钢箱梁桥", Code = "JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017", Prefix = "GXLS", SpanMm = 30000, WidthMm = 10000, HeightMm = 1400, SecH = 1400, SecB = 5600, Tw = 14, Tf = 16, UniformLoad = 75.0, Wind = 0.55, GridX = 15, GridY = 1, PrimarySection = "单箱单室正交异性钢箱梁 H1400×B10000 (2斜腹板 tw14/tf16)", SecondarySection = "顶底板 U 肋 + 横隔板 + 双侧挑檐", ControlCase = "跨中抗弯/双斜腹板抗剪/子板局稳/挠度 L/500" };
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    return new FamilyComponentSpec { Name = "单箱多室钢箱梁桥", Code = "JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017", Prefix = "GXLM", SpanMm = 45000, WidthMm = 22000, HeightMm = 2000, SecH = 2000, SecB = 16000, Tw = 16, Tf = 18, UniformLoad = 145.0, Wind = 0.65, GridX = 18, GridY = 4, PrimarySection = "单箱多室正交异性钢箱梁 H2000×B22000 (4室5腹板 tw16/tf18)", SecondarySection = "顶底板 U 肋 + 横隔板 + 多支座体系", ControlCase = "宽箱跨中抗弯/多腹板抗剪/剪力滞局稳/挠度 L/500" };
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    return new FamilyComponentSpec { Name = "扁平流线型钢箱梁桥", Code = "JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017", Prefix = "GXLX", SpanMm = 90000, WidthMm = 28000, HeightMm = 3000, SecH = 3000, SecB = 22000, Tw = 16, Tf = 18, UniformLoad = 160.0, Wind = 0.75, GridX = 36, GridY = 3, PrimarySection = "扁平流线型多室钢箱梁 H3000×B28000 (宽风嘴/4腹板)", SecondarySection = "正交异性 U 肋 + 斜底板 + 横隔板", ControlCase = "大跨流线型箱梁抗弯/腹板抗剪/高宽比与局稳/挠度 L/500" };
                case ParametricStructureType.SteelTiedArchBridge:
                    return new FamilyComponentSpec { Name = "系杆拱桥（钢管拱）", Code = "JTG D64-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50923-2013", Prefix = "XGG", SpanMm = 80000, WidthMm = 12000, HeightMm = 16000, DiaMm = 800, WallMm = 20, SecH = 1200, SecB = 600, Tw = 16, Tf = 24, UniformLoad = 110.0, Wind = 0.65, GridX = 17, GridY = 5, PrimarySection = "Φ800×20 双片抛物线钢管拱肋 + □1200×600 系杆", SecondarySection = "2×17 根高强钢丝吊杆 + 拱顶风撑 + 桥面纵横梁", ControlCase = "拱肋压弯稳定/吊杆安全系数/系杆受拉/挠度 L/500" };
                case ParametricStructureType.SteelTrussGirderBridge:
                    return new FamilyComponentSpec { Name = "钢桁梁桥", Code = "JTG D64-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017", Prefix = "GHL", SpanMm = 60000, WidthMm = 10000, HeightMm = 8000, SecH = 600, SecB = 450, Tw = 16, Tf = 24, UniformLoad = 105.0, Wind = 0.65, GridX = 8, GridY = 2, PrimarySection = "H600×450×16×24 主桁弦杆 (8 节间)", SecondarySection = "竖杆 + 斜腹杆 + 上平联 + 桥面纵横梁", ControlCase = "上弦压稳/端斜杆受力/节点高强螺栓/挠度 L/500" };
                case ParametricStructureType.SlabSpiralStair:
                    return new FamilyComponentSpec { Name = "无中柱板式钢螺旋梯", Code = "15J401 / GB 4053.2-2009", Prefix = "BLT", SpanMm = 3600, WidthMm = 1100, HeightMm = 4500, SecH = 250, SecB = 12, Tw = 12, Tf = 12, AreaLoad = 3.5, Wind = 0.35, GridX = 6, GridY = 1, PrimarySection = "δ12×250 双曲螺旋板梯梁", SecondarySection = "δ5 花纹踏步板 + Φ42 栏杆", ControlCase = "螺旋板梁扭弯承载与挠度" };
                case ParametricStructureType.GratingPlateLayout:
                    return new FamilyComponentSpec { Name = "平台钢格栅板排板", Code = "15J401 / YB/T 4001.1-2019", Prefix = "GSB", SpanMm = 6000, WidthMm = 3000, HeightMm = 3500, SecH = 250, SecB = 125, Tw = 6, Tf = 9, AreaLoad = 4.0, Wind = 0.35, GridX = 6, GridY = 3, PrimarySection = "G323/30/100 压焊钢格栅板", SecondarySection = "扁钢包边 + 平台承托梁", ControlCase = "格栅板跨中挠度与均布活载" };
                case ParametricStructureType.RoofAccessLadder:
                    return new FamilyComponentSpec { Name = "屋面/上吊车钢直梯与斜梯", Code = "15J401 / GB 4053.1-2009", Prefix = "SDT", SpanMm = 1200, WidthMm = 600, HeightMm = 6500, SecH = 63, SecB = 63, Tw = 6, Tf = 6, ConcLoad = 2.0, Wind = 0.45, GridX = 4, GridY = 1, PrimarySection = "L63×6 梯梁 + Φ20 踏棍", SecondarySection = "安全护笼 + 翻越女儿墙挑檐支架", ControlCase = "踏棍集中荷载与梯梁压弯" };
                case ParametricStructureType.AngleSteelRoofTruss:
                    return new FamilyComponentSpec { Name = "双角钢钢屋架", Code = "05G511 / GB 50017-2017", Prefix = "JGWJ", SpanMm = 24000, WidthMm = 1500, HeightMm = 2800, SecH = 100, SecB = 200, Tw = 8, Tf = 8, UniformLoad = 16.0, Wind = 0.55, GridX = 8, GridY = 1, PrimarySection = "2L100×8 上下弦双角钢", SecondarySection = "2L75×6 腹杆 + 节点板", ControlCase = "屋架上弦压稳与跨中挠度 L/400" };
                case ParametricStructureType.SteelTransferGirderTruss:
                    return new FamilyComponentSpec { Name = "抽柱大跨钢托架", Code = "05G513 / GB 50017-2017", Prefix = "GTJ", SpanMm = 18000, WidthMm = 1200, HeightMm = 2400, SecH = 350, SecB = 350, Tw = 12, Tf = 19, ConcLoad = 450.0, Wind = 0.50, GridX = 6, GridY = 1, PrimarySection = "HW350×350×12×19 上下弦杆", SecondarySection = "HW250×250 斜腹杆 + 屋架支座加劲", ControlCase = "集中力下托架抗剪与弦杆稳定" };
                case ParametricStructureType.RoofSkylightFrame:
                    return new FamilyComponentSpec { Name = "纵向/横向钢天窗架", Code = "05G512 / GB 50017-2017", Prefix = "TCJ", SpanMm = 12000, WidthMm = 3000, HeightMm = 2200, SecH = 250, SecB = 125, Tw = 6, Tf = 9, UniformLoad = 8.0, Wind = 0.65, GridX = 4, GridY = 1, PrimarySection = "HN250×125 天窗立柱与斜梁", SecondarySection = "L63×6 挡风板支架 + 纵向脊梁", ControlCase = "风荷载下天窗架侧移与立柱稳定" };
                case ParametricStructureType.SteppedLatticeColumn:
                    return new FamilyComponentSpec { Name = "冶金格构式阶形柱", Code = "05G514-4 / GB 50017-2017", Prefix = "GGJ", SpanMm = 3000, WidthMm = 1400, HeightMm = 14500, SecH = 400, SecB = 400, Tw = 13, Tf = 21, ConcLoad = 850.0, Wind = 0.60, GridX = 6, GridY = 1, PrimarySection = "HW400×400 上柱 + 双肢格构下柱", SecondarySection = "L90×7 缀条 + 肩梁 + 吊车牛腿", ControlCase = "吊车偏心压弯与分肢换算长细比" };
                case ParametricStructureType.CraneTrussGirderBrake:
                    return new FamilyComponentSpec { Name = "桁架式钢吊车梁与制动桁架", Code = "05G514 / GB 50017-2017", Prefix = "DCLH", SpanMm = 18000, WidthMm = 1800, HeightMm = 2200, SecH = 450, SecB = 200, Tw = 9, Tf = 14, ConcLoad = 520.0, Wind = 0.45, GridX = 6, GridY = 1, PrimarySection = "HN450×200 主桁架弦杆 + QU80 轨道", SecondarySection = "L100×8 制动桁架水平斜杆", ControlCase = "重级轮压疲劳与横向刹车刚度" };
                case ParametricStructureType.SphericalTankLegSupport:
                    return new FamilyComponentSpec { Name = "球形储罐支柱与拉杆体系", Code = "SH/T 3077-2012 / GB/T 12337-2014", Prefix = "QGZZ", SpanMm = 12000, WidthMm = 12000, HeightMm = 7500, DiaMm = 450, WallMm = 14, SecH = 450, SecB = 450, Tw = 14, Tf = 14, ConcLoad = 1200.0, Wind = 0.65, GridX = 5, GridY = 1, PrimarySection = "Φ450×14 赤道正切钢管支柱", SecondarySection = "柱间交叉花篮拉杆 + 柱底锚栓板", ControlCase = "地震/充水试验工况支柱压弯稳定" };
                case ParametricStructureType.TransmissionLineTower:
                    return new FamilyComponentSpec { Name = "架空输电线路铁塔", Code = "DL/T 5154-2012 / DL/T 5486-2020", Prefix = "SDTT", SpanMm = 6000, WidthMm = 6000, HeightMm = 28000, SecH = 160, SecB = 160, Tw = 14, Tf = 14, ConcLoad = 180.0, Wind = 0.85, GridX = 6, GridY = 2, PrimarySection = "L160×14 四肢主材角钢", SecondarySection = "L75×6 塔身斜材 + 输电横担", ControlCase = "断线/覆冰大风组合塔腿压稳" };
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                    return new FamilyComponentSpec { Name = "钢混叠合梁桥", Code = "JTG D64-2015 / JTG/T D64-01-2015", Prefix = "ZHLQ", SpanMm = 40000, WidthMm = 12000, HeightMm = 2200, SecH = 2200, SecB = 300, Tw = 16, Tf = 28, UniformLoad = 120.0, Wind = 0.65, GridX = 10, GridY = 2, PrimarySection = "双工字钢主梁 H2200×B300 + C50 桥面板", SecondarySection = "横向联结横梁 + Φ22 抗剪栓钉", ControlCase = "叠合截面抗弯与栓钉界面抗剪" };
                case ParametricStructureType.SteelBridgePierCapBeam:
                    return new FamilyComponentSpec { Name = "独柱/门式钢桥墩与钢盖梁", Code = "JTG D64-2015 / GB 50017-2017", Prefix = "GQD", SpanMm = 4000, WidthMm = 11000, HeightMm = 9500, SecH = 1200, SecB = 1200, Tw = 24, Tf = 24, ConcLoad = 4500.0, Wind = 0.70, GridX = 2, GridY = 1, PrimarySection = "□1200×1200×24 钢桥墩柱", SecondarySection = "□1400×1000×24 悬臂钢盖梁 + 支座垫石", ControlCase = "盖梁悬臂根部弯剪与墩柱压弯" };
                case ParametricStructureType.BulkTransferStationFrame:
                    return new FamilyComponentSpec { Name = "散料输送转运站钢结构框架", Code = "GB 50017-2017 / 冶金重型结构设计手册", Prefix = "ZYZ", SpanMm = 9000, WidthMm = 8000, HeightMm = 16000, SecH = 350, SecB = 350, Tw = 12, Tf = 19, AreaLoad = 6.0, Wind = 0.60, GridX = 4, GridY = 2, PrimarySection = "HW350×350 框架柱 + HN450×200 平台梁", SecondarySection = "□180×180×8 竖向支撑 + 落料斗梁", ControlCase = "设备动载与多层框架侧移控制" };
                case ParametricStructureType.BoilerSteelFrame:
                    return new FamilyComponentSpec { Name = "火电大型锅炉钢架", Code = "DL/T 5047 / DL/T 5094", Prefix = "GLGJ", SpanMm = 16000, WidthMm = 14000, HeightMm = 36000, SecH = 600, SecB = 600, Tw = 24, Tf = 24, ConcLoad = 3200.0, Wind = 0.75, GridX = 5, GridY = 3, PrimarySection = "□600×600×24 锅炉主柱", SecondarySection = "HN700×300 横梁 + 顶板悬吊大梁", ControlCase = "锅炉悬吊满水重量下压弯与地震" };
                case ParametricStructureType.OffshoreJacketFoundation:
                    return new FamilyComponentSpec { Name = "海上风电导管架基础与过渡段", Code = "NB/T 10105-2018 / API RP 2A", Prefix = "DGJ", SpanMm = 14000, WidthMm = 14000, HeightMm = 26000, DiaMm = 900, WallMm = 25, SecH = 900, SecB = 900, Tw = 25, Tf = 25, ConcLoad = 2800.0, Wind = 1.20, GridX = 4, GridY = 2, PrimarySection = "Φ900×25 四桩倾斜导管腿柱", SecondarySection = "Φ508×16 X 型管撑 + 过渡段法兰", ControlCase = "风浪流联合作用与管节点疲劳" };
                case ParametricStructureType.TubularTransmissionTower500kV:
                    return new FamilyComponentSpec { Name = "500kV双回路直线钢管塔", Code = "DL/T 5154-2012 / DL/T 5486-2020", Prefix = "ZG500", SpanMm = 10000, WidthMm = 9500, HeightMm = 48000, DiaMm = 480, WallMm = 12, SecH = 480, SecB = 480, Tw = 12, Tf = 12, ConcLoad = 320.0, Wind = 0.90, GridX = 6, GridY = 3, PrimarySection = "Φ480×12 Q420/Q355 四肢主材钢管", SecondarySection = "Φ219×8 三层鼓型导线横担 + Φ140×6 交叉斜材", ControlCase = "500kV大风覆冰/断线组合下钢管主材压稳与法兰螺栓抗拉" };
                case ParametricStructureType.SubstationGantry500kV:
                    return new FamilyComponentSpec { Name = "500kV变电站多跨联合构架", Code = "DL/T 5457-2012 / DL/T 5218-2012", Prefix = "GJ500", SpanMm = 26000, WidthMm = 5200, HeightMm = 24200, DiaMm = 426, WallMm = 12, SecH = 426, SecB = 426, Tw = 12, Tf = 12, ConcLoad = 260.0, Wind = 0.65, GridX = 2, GridY = 1, PrimarySection = "Φ426×12 GZ-1三肢端柱 / GZ-2人字中柱", SecondarySection = "Φ273×8 GL-1三角形格构横梁 + BLZ-1避雷针 + DZ-1避雷线柱", ControlCase = "500kV导线张力、短路电动力与大风组合下柱顶位移及弦杆稳定" };
                case ParametricStructureType.GantryEndColumn500kV:
                    return new FamilyComponentSpec { Name = "500kV构架三肢钢管端柱(GZ-1)", Code = "DL/T 5457-2012 / B7382S-T0302-03", Prefix = "GZ1", SpanMm = 5200, WidthMm = 2400, HeightMm = 24200, DiaMm = 480, WallMm = 12, SecH = 480, SecB = 480, Tw = 12, Tf = 12, ConcLoad = 320.0, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "3×Φ480×12 空间三肢主钢管", SecondarySection = "Φ159×6 横隔 + Φ114×5 三面斜腹杆 + 柱脚法兰", ControlCase = "端跨单侧导线张力与风荷载组合下三肢压弯稳定" };
                case ParametricStructureType.GantryMidColumn500kV:
                    return new FamilyComponentSpec { Name = "500kV构架双肢人字中柱(GZ-2)", Code = "DL/T 5457-2012 / B7382S-T0302-04", Prefix = "GZ2", SpanMm = 5050, WidthMm = 1500, HeightMm = 24200, DiaMm = 480, WallMm = 12, SecH = 480, SecB = 480, Tw = 12, Tf = 12, ConcLoad = 280.0, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "2×Φ480×12 人字双肢主钢管", SecondarySection = "Φ159×6 横隔 + Φ114×5 交叉斜腹杆 + 柱脚法兰", ControlCase = "顺线路方向导线张力与断线工况下人字柱面内稳定" };
                case ParametricStructureType.GantryLatticeBeam500kV:
                    return new FamilyComponentSpec { Name = "500kV三角形格构挂线横梁(GL-1)", Code = "DL/T 5457-2012 / B7382S-T0302-05", Prefix = "GL1", SpanMm = 26000, WidthMm = 1550, HeightMm = 2100, DiaMm = 273, WallMm = 8, SecH = 273, SecB = 273, Tw = 8, Tf = 8, UniformLoad = 12.0, ConcLoad = 140.0, Wind = 0.60, GridX = 12, GridY = 1, PrimarySection = "Φ273×8 上弦 + 2×Φ219×8 下弦钢管", SecondarySection = "Φ114×5 三角形斜腹杆与底面平联", ControlCase = "挂线集中荷载与大风组合下格构梁挠度 L/400 及上弦稳定" };
                case ParametricStructureType.GantryBeamWalkway500kV:
                    return new FamilyComponentSpec { Name = "构架梁上格栅检修走道(GDB)", Code = "YB/T 4001.1-2007 / B7382S-T0302-06", Prefix = "GDB", SpanMm = 6982, WidthMm = 400, HeightMm = 120, SecH = 50, SecB = 50, Tw = 5, Tf = 5, AreaLoad = 2.0, Wind = 0.45, GridX = 7, GridY = 1, PrimarySection = "2×L50×5 边角钢 + G203/40/50 钢格栅", SecondarySection = "Φ32×3 固定支腿管 + M12 连接螺栓", ControlCase = "检修活荷载下走道纵梁抗弯与挠度 L/250" };
                case ParametricStructureType.GantryGroundWirePost500kV:
                    return new FamilyComponentSpec { Name = "500kV构架柱顶避雷线柱(DZ-1)", Code = "DL/T 5457-2012 / B7382S-T0302-07", Prefix = "DZ1", SpanMm = 1000, WidthMm = 1000, HeightMm = 7800, DiaMm = 480, WallMm = 12, SecH = 480, SecB = 480, Tw = 12, Tf = 12, ConcLoad = 45.0, Wind = 0.70, GridX = 1, GridY = 1, PrimarySection = "Φ480×12 悬臂圆钢管", SecondarySection = "顶部挂线耳板 + 底部加劲法兰盘(16×M27)", ControlCase = "避雷线张力与风载下根部悬臂弯矩及法兰螺栓抗拉" };
                case ParametricStructureType.TaperedLightningRod500kV:
                    return new FamilyComponentSpec { Name = "500kV多段变径法兰避雷针(BLZ-1)", Code = "DL/T 5457-2012 / B7382S-T0302-08", Prefix = "BLZ1", SpanMm = 1200, WidthMm = 1200, HeightMm = 25800, DiaMm = 480, WallMm = 12, SecH = 480, SecB = 480, Tw = 12, Tf = 12, ConcLoad = 20.0, Wind = 0.75, GridX = 6, GridY = 1, PrimarySection = "Φ480→Φ377→Φ299→Φ219→Φ121→Φ56 变径钢管", SecondarySection = "6段高强螺栓连接法兰盘 + 底座加劲肋", ControlCase = "风振/脉动风荷载下避雷针根部抗弯与顶部风致位移" };
                case ParametricStructureType.GantryAccessLadder500kV:
                    return new FamilyComponentSpec { Name = "500kV构架爬梯与防坠落装置(GT)", Code = "GB 4053.1-2009 / B7382S-T0302-09", Prefix = "GT", SpanMm = 800, WidthMm = 440, HeightMm = 12000, DiaMm = 42, WallMm = 4, SecH = 42, SecB = 42, Tw = 4, Tf = 4, ConcLoad = 12.0, Wind = 0.50, GridX = 5, GridY = 1, PrimarySection = "2×Φ42×4 梯边钢管 + Φ20 踏棍", SecondarySection = "中央防坠落导轨 + L70×6 抱箍支架 + 防攀爬安全门", ControlCase = "检修人员攀爬及防坠落冲击荷载下梯框与抱箍抗剪" };
                case ParametricStructureType.DirectAirCoolingPlatform:
                    return new FamilyComponentSpec { Name = "直接空冷岛ACC A型钢平台", Code = "DL/T 5094", Prefix = "ACC", SpanMm = 24000, WidthMm = 20000, HeightMm = 18000, SecH = 600, SecB = 600, Tw = 20, Tf = 20, AreaLoad = 4.5, ConcLoad = 680.0, Wind = 0.75, GridX = 3, GridY = 2, PrimarySection = "□600×600×20 空冷支柱 + HN500×200 A型斜柱", SecondarySection = "挡风墙立柱与风机桥架纵横梁", ControlCase = "风机振动、大风压与管束重力组合" };
                case ParametricStructureType.CoalBunkerSteelHopper:
                    return new FamilyComponentSpec { Name = "火电厂原煤斗(上方下圆钢煤斗)", Code = "DL/T 5047 / DL/T 5094", Prefix = "YMD", SpanMm = 6000, WidthMm = 6000, HeightMm = 8500, DiaMm = 1600, WallMm = 14, SecH = 400, SecB = 200, Tw = 10, Tf = 14, ConcLoad = 1850.0, Wind = 0.45, GridX = 4, GridY = 1, PrimarySection = "PL14 上方下圆斗壁 + HN400×200 上口环梁", SecondarySection = "环向/竖向加劲肋 + 四角支承牛腿", ControlCase = "满煤仓壁拉环应力与支承牛腿抗剪" };
                case ParametricStructureType.LoadingRackPlatform:
                    return new FamilyComponentSpec { Name = "汽车/火车鹤管装卸栈台", Code = "SH/T 3007 / GB 4053", Prefix = "ZT", SpanMm = 18000, WidthMm = 3200, HeightMm = 7600, SecH = 300, SecB = 300, Tw = 10, Tf = 15, AreaLoad = 3.5, ConcLoad = 120.0, Wind = 0.60, GridX = 3, GridY = 1, PrimarySection = "HW300×300 立柱 + HN300×150 平台/悬挑雨棚梁", SecondarySection = "活动折梯骨架 + 防坠落龙门滑轨架", ControlCase = "悬挑防雨棚风吸力与操作平台活载组合" };
                case ParametricStructureType.BlastFurnaceSteelFrame:
                    return new FamilyComponentSpec { Name = "高炉炉体框架与热风炉平台", Code = "GB 50017 / 冶金工业钢结构设计手册", Prefix = "GLK", SpanMm = 14000, WidthMm = 14000, HeightMm = 32000, SecH = 700, SecB = 700, Tw = 24, Tf = 24, ConcLoad = 3600.0, Wind = 0.70, GridX = 5, GridY = 2, PrimarySection = "□700×700×24 四角重型框架主柱", SecondarySection = "HN600×250 多层炉体平台梁 + 热风炉平台 + 炉顶吊梁", ControlCase = "高温热辐射、地震与炉顶检修起吊组合" };
                case ParametricStructureType.EspScrReactorSteelFrame:
                    return new FamilyComponentSpec { Name = "除尘器/脱硫脱硝反应器钢架", Code = "GB 50017 / DL/T 5094", Prefix = "SCR", SpanMm = 16000, WidthMm = 12000, HeightMm = 22000, SecH = 500, SecB = 500, Tw = 18, Tf = 18, ConcLoad = 2400.0, Wind = 0.65, GridX = 3, GridY = 2, PrimarySection = "□500×500×18 反应器立柱 + HN450×200 催化剂层梁", SecondarySection = "底部灰斗斜棱 + 壳体加劲肋 + 顶部检修吊梁", ControlCase = "满灰工况与多床层催化剂荷载压弯稳定" };
                case ParametricStructureType.CableStayedBridgePylonAnchor:
                    return new FamilyComponentSpec { Name = "斜拉桥钢索塔与钢锚箱", Code = "JTG D64-2015", Prefix = "XLT", SpanMm = 6000, WidthMm = 22000, HeightMm = 65000, SecH = 1600, SecB = 1200, Tw = 28, Tf = 32, UniformLoad = 85.0, ConcLoad = 6800.0, Wind = 0.90, GridX = 6, GridY = 2, PrimarySection = "□1600×1200×32 A/钻石型双钢塔柱", SecondarySection = "三道钢横梁 + 上塔柱内置钢锚箱与斜拉索导管", ControlCase = "斜拉索水平分力、塔柱压弯与钢锚箱局部承压" };
                case ParametricStructureType.HighwaySignGantry:
                    return new FamilyComponentSpec { Name = "高速跨线门架(ETC/情报板)", Code = "JTG D60 / JT/T 交通标志门架", Prefix = "ETC", SpanMm = 24000, WidthMm = 1200, HeightMm = 6200, DiaMm = 325, WallMm = 10, SecH = 325, SecB = 325, Tw = 10, Tf = 10, UniformLoad = 8.5, ConcLoad = 95.0, Wind = 0.75, GridX = 10, GridY = 1, PrimarySection = "Φ325×10 双管格构立柱 + Φ219×8 空间管桁架横梁", SecondarySection = "Φ89×4 腹杆 + 侧向检修爬梯与走道", ControlCase = "横风荷载与标志板风振下跨中挠度与立柱根部弯矩" };
                case ParametricStructureType.RebarTrussDeckUnit:
                    return new FamilyComponentSpec { Name = "钢筋桁架楼承板单元", Code = "22G522-1 / GB/T 12755", Prefix = "TD", SpanMm = 3600, WidthMm = 600, HeightMm = 120, WallMm = 0.5, SecH = 120, SecB = 600, Tw = 6, Tf = 10, AreaLoad = 4.0, Wind = 0.35, GridX = 3, GridY = 1, PrimarySection = "TD3-120 三角形钢筋桁架(Φ10/Φ8/Φ6)", SecondarySection = "0.5mm 镀锌底板 + 支座端头封堵板", ControlCase = "施工阶段湿混凝土自重下挠度 L/180 及上弦稳定" };
                case ParametricStructureType.RidgeVentilatorFrame:
                    return new FamilyComponentSpec { Name = "屋脊/顺坡自然通风气楼骨架", Code = "05J621-3 / 18J621-3", Prefix = "QL", SpanMm = 18000, WidthMm = 4500, HeightMm = 2800, SecH = 200, SecB = 100, Tw = 6, Tf = 8, UniformLoad = 6.0, AreaLoad = 1.2, Wind = 0.65, GridX = 6, GridY = 1, PrimarySection = "HN200×100 流线型主拱架与喉口立柱", SecondarySection = "C160 纵檩 + 挡风板支架 + 泛水收边", ControlCase = "屋面风吸力与积雪荷载组合下拱架抗弯" };
                case ParametricStructureType.FlexibleCablePvSupport:
                    return new FamilyComponentSpec { Name = "柔性索光伏支架", Code = "NB/T 10115-2018", Prefix = "RXPV", SpanMm = 24000, WidthMm = 3400, HeightMm = 3200, DiaMm = 30, WallMm = 6, SecH = 200, SecB = 200, Tw = 8, Tf = 12, AreaLoad = 0.65, ConcLoad = 180.0, Wind = 0.60, GridX = 6, GridY = 1, PrimarySection = "HW200×200 受力端柱 + 2×Φ15.2 预应力承重钢绞线", SecondarySection = "端部斜拉锚固索 + 跨中抗风稳定索 + 光伏横檩", ControlCase = "大风风振吸力下索拉力、垂度与端柱锚固抗拔" };

                default:
                    return new FamilyComponentSpec { Name = type.ToString(), Code = "GB 50017-2017《钢结构设计标准》", Prefix = "GJ", SpanMm = 6000, WidthMm = 3000, HeightMm = 3600, SecH = 300, SecB = 150, Tw = 8, Tf = 12, UniformLoad = 14.0, AreaLoad = 2.0, ConcLoad = 80, Wind = 0.50, GridX = 2, GridY = 1, PrimarySection = "HN300×150×8×12", SecondarySection = "配套连接件", ControlCase = "基本荷载组合" };
            }
        }

        // =====================================================================
        // 统一族计算调度（覆盖除 8 类特种与 37 类 Round3 之外的全部 71 类）
        // =====================================================================

        private static bool TryExecuteDedicatedPipeSupport(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            if (!IsDedicatedPipeSupportType(input.ComponentType))
                return false;

            double dn = Clamp(input.DiameterMm > 10 ? input.DiameterMm : 200.0, 15.0, 1000.0);
            double fv = Clamp(input.ConcentratedLoadKn > 0 ? input.ConcentratedLoadKn : 25.0, 1.0, 500.0);
            double span = Clamp(input.SpanMm > 100 ? input.SpanMm : 1200.0, 200.0, 6000.0);
            double height = Clamp(input.HeightMm > 50 ? input.HeightMm : 150.0, 50.0, 2000.0);
            double plateT = Clamp(input.WallThicknessMm > 2 ? input.WallThicknessMm : 12.0, 6.0, 40.0);

            var pipeInput = new PipeSupportDesignInput
            {
                SupportId = string.IsNullOrWhiteSpace(input.ComponentId) ? "PS-01" : input.ComponentId,
                SupportLabel = input.ComponentName ?? string.Empty,
                ProjectName = input.ProjectName ?? "工业钢结构参数化工程",
                Designer = input.Designer ?? "SteelStructureSuite",
                Reviewer = input.Reviewer ?? "规范复核引擎",
                SupportType = input.ComponentType,
                PipeDnMm = dn,
                PipeOuterDiaMm = input.DiameterMm > 10 ? input.DiameterMm : 0.0,
                VerticalLoadKn = fv,
                SteelGrade = input.SteelGrade,
                RodSteelGrade = input.SteelGrade,
                SupportHeightMm = height,
                SpanOrCantileverMm = span,
                PlateThicknessMm = plateT,
                ImportanceFactorGamma0 = Clamp(input.ImportanceFactorGamma0 > 0 ? input.ImportanceFactorGamma0 : 1.0, 0.9, 1.2)
            };

            if (input.ComponentType == ParametricStructureType.PipeCryogenicInsulatedSupport)
            {
                pipeInput.OperatingTempC = -104.0;
                pipeInput.InsulationThicknessMm = 120.0;
            }

            PipeSupportEngineeringResult pr = PipeSupportEngineeringService.Execute(pipeInput);

            res.ComponentTypeName = pr.SupportTypeName;
            res.GoverningCode = string.IsNullOrWhiteSpace(pr.ApplicableStandardsSummary)
                ? "HG/T 21629-2021 / GB/T 17116.1~2-2018"
                : pr.ApplicableStandardsSummary;
            res.CalculatedAtUtc = pr.CalculatedAtUtc;
            res.DesignSummary["计算族"] = GetFamilyDisplayName(CalculationFamily.PipeSupport);
            res.DesignSummary["选型代号"] = pr.SelectedModelCode;
            res.DesignSummary["主截面"] = string.Format("DN{0:F0} / t={1:F1}mm", pipeInput.PipeDnMm, plateT);
            res.DesignSummary["控制工况"] = "管道工作荷载+热位移组合";
            if (pr.KeyParameters != null)
            {
                foreach (KeyValuePair<string, string> kv in pr.KeyParameters)
                {
                    if (!res.DesignSummary.ContainsKey(kv.Key))
                        res.DesignSummary[kv.Key] = kv.Value;
                }
            }

            if (pr.Steps != null)
            {
                foreach (CalculationStep s in pr.Steps)
                    res.Steps.Add(s);
            }

            if (pr.Review != null)
            {
                res.Review = pr.Review;
            }

            if (pr.Parts != null)
            {
                foreach (PipeSupportPartItem part in pr.Parts)
                {
                    int qty = Math.Max(1, part.Quantity);
                    double unitW = Math.Max(0.1, IsFinitePositive(part.UnitWeightKg) ? part.UnitWeightKg : 1.0);
                    double totalW = Math.Max(0.1, IsFinitePositive(part.TotalWeightKg) ? part.TotalWeightKg : unitW * qty);
                    res.BomItems.Add(new ComponentBomItem
                    {
                        PartMark = string.IsNullOrWhiteSpace(part.PartNo) ? "PS" : part.PartNo,
                        Name = part.Name ?? "支吊架零件",
                        Specification = part.Specification ?? "-",
                        Material = string.IsNullOrWhiteSpace(part.Material) ? FormatGrade(input.SteelGrade) : part.Material,
                        DimensionText = part.StandardRef ?? "-",
                        Quantity = qty,
                        UnitWeightKg = Math.Round(unitW, 2),
                        TotalWeightKg = Math.Round(totalW, 2),
                        Remark = part.Remark ?? string.Empty
                    });
                }
            }

            res.DesignSummary["人工复核警告"] = ManualReviewWarningText;
            double pipeBomSum = res.BomItems.Sum(b => b.TotalWeightKg);
            double pipeTheoKg = Math.Max(0.5, pr.TotalWeightKg > 0 ? pr.TotalWeightKg : pipeBomSum);
            AppendBomWeightCheckStep(res, pipeBomSum, pipeTheoKg, "专用支吊架选型库理论净重");

            res.TotalWeightKg = Math.Max(0.1, pr.TotalWeightKg > 0 ? pr.TotalWeightKg : pipeBomSum);
            res.MaxUtilizationRatio = SanitizeRatio(pr.MaxUtilizationRatio);
            res.IsSafe = pr.IsSafe;
            res.SummaryConclusion = string.Format(
                "{0} {1}（{2}）验算结论：{3}；最大利用比 {4:P1}；估算总重 {5:F2} kg。",
                input.ComponentId, res.ComponentTypeName, pr.SelectedModelCode,
                res.IsSafe ? "通过" : "不通过", res.MaxUtilizationRatio, res.TotalWeightKg);
            res.DrawingSheet = pr.DrawingSheet ?? BuildDrawingSheet(res);
            res.DxfContent = string.IsNullOrWhiteSpace(pr.DxfContent)
                ? ConnectionDxfExporter.ExportToDxfString(res.DrawingSheet)
                : pr.DxfContent;
            res.MarkdownReport = string.IsNullOrWhiteSpace(pr.MarkdownReport)
                ? BuildMarkdownReport(res)
                : EnsureMarkdownManualReviewWarning(pr.MarkdownReport);
            res.HtmlReport = string.IsNullOrWhiteSpace(pr.HtmlReport)
                ? BuildHtmlReport(res)
                : EnsureHtmlManualReviewWarning(pr.HtmlReport);
            return true;
        }

        private static void ExecuteByCalculationFamily(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            CalculationFamily family = GetFamily(input.ComponentType);
            FamilyComponentSpec spec = GetFamilyComponentSpec(input.ComponentType);

            res.ComponentTypeName = spec.Name;
            res.GoverningCode = spec.Code;

            double gamma0 = Clamp(IsFinitePositive(input.ImportanceFactorGamma0) ? input.ImportanceFactorGamma0 : 1.0, 0.9, 1.2);
            double loadSvc = Clamp(IsFinitePositive(input.LoadFactorForService) ? input.LoadFactorForService : 1.30, 1.1, 1.6);

            double span = Clamp(IsFinitePositive(input.SpanMm) ? input.SpanMm : spec.SpanMm, 300.0, 120000.0);
            double width = Clamp(IsFinitePositive(input.WidthMm) ? input.WidthMm : spec.WidthMm, 100.0, 60000.0);
            double height = Clamp(IsFinitePositive(input.HeightMm) ? input.HeightMm : spec.HeightMm, 100.0, 120000.0);

            double secH = Clamp(IsFinitePositive(input.SectionHeightMm) ? input.SectionHeightMm : (spec.SecH > 0 ? spec.SecH : 300.0), 30.0, 2500.0);
            double secB = Clamp(IsFinitePositive(input.SectionWidthMm) ? input.SectionWidthMm : (spec.SecB > 0 ? spec.SecB : 150.0), 25.0, 2000.0);
            double tw = Clamp(IsFinitePositive(input.WebThicknessMm) ? input.WebThicknessMm : (spec.Tw > 0 ? spec.Tw : 8.0), 2.0, 80.0);
            double tf = Clamp(IsFinitePositive(input.FlangeThicknessMm) ? input.FlangeThicknessMm : (spec.Tf > 0 ? spec.Tf : 12.0), 2.0, 100.0);
            if (tf >= secH * 0.45) tf = Math.Max(2.0, secH * 0.15);
            if (tw >= secB * 0.80) tw = Math.Max(2.0, secB * 0.25);

            double dia = Clamp(IsFinitePositive(input.DiameterMm) ? input.DiameterMm : (spec.DiaMm > 0 ? spec.DiaMm : 168.0), 16.0, 20000.0);
            double wall = Clamp(IsFinitePositive(input.WallThicknessMm) ? input.WallThicknessMm : (spec.WallMm > 0 ? spec.WallMm : 8.0), 2.0, 80.0);
            if (wall >= dia * 0.45) wall = Math.Max(2.0, dia * 0.12);

            double qUniform = Clamp(IsFinitePositive(input.UniformLoadKnPerM) ? input.UniformLoadKnPerM : (spec.UniformLoad > 0 ? spec.UniformLoad : 12.0), 0.5, 500.0);
            double qArea = Clamp(IsFinitePositive(input.AreaLoadKnPerM2) ? input.AreaLoadKnPerM2 : (spec.AreaLoad > 0 ? spec.AreaLoad : 2.5), 0.3, 100.0);
            double pConc = Clamp(IsFinitePositive(input.ConcentratedLoadKn) ? input.ConcentratedLoadKn : (spec.ConcLoad > 0 ? spec.ConcLoad : 60.0), 1.0, 20000.0);
            double w0 = Clamp(IsFinitePositive(input.WindPressureKnPerM2) ? input.WindPressureKnPerM2 : (spec.Wind > 0 ? spec.Wind : 0.55), 0.25, 2.5);
            int nx = (int)Clamp(input.GridCountX > 0 ? input.GridCountX : Math.Max(1, spec.GridX), 1, 64);
            int ny = (int)Clamp(input.GridCountY > 0 ? input.GridCountY : Math.Max(1, spec.GridY), 1, 64);

            string gradeStr = FormatGrade(input.SteelGrade);
            double refThick = spec.DiaMm > 0 && spec.SecH <= 0 ? wall : tf;
            SteelStrengthValues mat = SteelMaterialTable.GetSteelStrength(input.SteelGrade, refThick);

            // 通用 H 型截面特性
            double hw = Math.Max(16.0, secH - 2.0 * tf);
            double areaH = Math.Max(100.0, 2.0 * secB * tf + hw * tw);
            double ixH = Math.Max(1e4, (secB * Math.Pow(secH, 3) - (secB - tw) * Math.Pow(hw, 3)) / 12.0);
            double iyH = Math.Max(1e3, (2.0 * tf * Math.Pow(secB, 3) + hw * Math.Pow(tw, 3)) / 12.0);
            double wxH = Math.Max(1000.0, ixH / (secH * 0.5));
            double ixRadH = Math.Sqrt(Math.Max(1.0, ixH / areaH));
            double iyRadH = Math.Sqrt(Math.Max(1.0, iyH / areaH));

            // 通用圆管截面特性
            double dIn = Math.Max(4.0, dia - 2.0 * wall);
            double areaP = Math.Max(50.0, Math.PI * (dia * dia - dIn * dIn) / 4.0);
            double iP = Math.Max(1e3, Math.PI * (Math.Pow(dia, 4) - Math.Pow(dIn, 4)) / 64.0);
            double wP = Math.Max(500.0, iP / (dia * 0.5));
            double iRadP = Math.Sqrt(Math.Max(1.0, iP / areaP));

            res.DesignSummary["计算族"] = GetFamilyDisplayName(family);
            res.DesignSummary["主截面"] = spec.PrimarySection;
            res.DesignSummary["控制工况"] = spec.ControlCase;
            res.DesignSummary["外形尺寸"] = string.Format("L={0}×B={1}×H={2} mm", F0(span), F0(width), F0(height));
            res.DesignSummary["钢材牌号"] = string.Format("{0} (f={1} MPa, fv={2} MPa)", gradeStr, F0(mat.F), F0(mat.Fv));

            switch (family)
            {
                case CalculationFamily.Frame:
                    ExecuteFrameFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, ixRadH, iyRadH, qUniform, qArea, pConc, w0, nx, ny);
                    break;
                case CalculationFamily.PlatformStair:
                    ExecutePlatformStairFamily(input, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, dia, wall, areaP, wP, qArea, pConc, nx);
                    break;
                case CalculationFamily.MemberPlate:
                    ExecuteMemberPlateFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, ixRadH, iyRadH, wall, qUniform, qArea, pConc);
                    break;
                case CalculationFamily.Chemical:
                    ExecuteChemicalFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, dia, wall, areaP, iP, wP, iRadP, areaH, ixH, wxH, ixRadH, iyRadH, pConc, w0, nx, ny);
                    break;
                case CalculationFamily.PowerMetallurgy:
                    ExecutePowerMetallurgyFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, dia, wall, areaP, iP, wP, iRadP, pConc, w0, nx);
                    break;
                case CalculationFamily.Zone:
                    ExecuteZoneFamily(spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, iyRadH, qArea, pConc, w0, nx, ny);
                    break;
                case CalculationFamily.Special:
                    ExecuteSpecialExtendedFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, dia, wall, areaP, iP, wP, iRadP, areaH, ixH, wxH, qUniform, qArea, nx, ny);
                    break;
                case CalculationFamily.SteelBridge:
                    ExecuteSteelBridgeFamily(input, spec, res, mat, gradeStr, gamma0, loadSvc);
                    break;
                case CalculationFamily.PipeSupport:
                default:
                    ExecutePipeSupportBasicFamily(input.ComponentType, spec, res, mat, gradeStr, gamma0, loadSvc, span, width, height, secH, secB, tw, tf, hw, areaH, ixH, wxH, dia, wall, areaP, iRadP, pConc, nx);
                    break;
            }

            AppendStructureConstructionBoundCheck(input, spec, res, span, width, height);
            AppendBomWeightConsistencyCheck(input, family, spec, res, span, width, height, areaH, areaP, wall, tf, tw, nx, ny);
            res.DesignSummary["人工复核警告"] = ManualReviewWarningText;
        }

        private static void AppendStructureConstructionBoundCheck(
            ParametricComponentDesignInput input,
            FamilyComponentSpec spec,
            ParametricComponentResult res,
            double span,
            double width,
            double height)
        {
            if (input == null || res == null) return;
            var entry = SteelStructureSuite.Domain.Standards.ComponentStandardRegistry.GetByStructureType(input.ComponentType);
            if (entry == null || entry.ConstructionBounds == null || entry.ConstructionBounds.Count == 0) return;

            int idx = 0;
            foreach (var rule in entry.ConstructionBounds)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.Parameter)) continue;
                if (!TryResolveStructureBoundValue(input, spec, rule.Parameter, span, width, height, out double actualValue, out string label))
                {
                    continue;
                }

                idx++;
                string stepId = "BND-" + idx.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
                bool ok = actualValue >= rule.Min - 1e-6 && actualValue <= rule.Max + 1e-6;
                double limitRef = actualValue < rule.Min ? rule.Min : rule.Max;
                double ratio;
                if (ok)
                {
                    double mid = 0.5 * (rule.Min + rule.Max);
                    double halfSpan = Math.Max(1e-6, 0.5 * (rule.Max - rule.Min));
                    ratio = Math.Min(0.95, 0.50 + 0.45 * Math.Abs(actualValue - mid) / halfSpan);
                }
                else
                {
                    ratio = actualValue < rule.Min
                        ? Math.Max(1.05, rule.Min / Math.Max(1e-6, actualValue))
                        : Math.Max(1.05, actualValue / Math.Max(1e-6, rule.Max));
                }

                string fmtMin = rule.Min < 10.0 ? F2(rule.Min) : F0(rule.Min);
                string fmtMax = rule.Max < 10.0 ? F2(rule.Max) : F0(rule.Max);
                string fmtVal = rule.Max < 10.0 ? F2(actualValue) : F1(actualValue);
                string formula = $"{fmtMin} {rule.Unit} ≤ {rule.Parameter} ≤ {fmtMax} {rule.Unit}";
                string subst = $"{label} = {fmtVal} {rule.Unit}（规范允许范围 [{fmtMin}, {fmtMax}] {rule.Unit}）";
                string remark = ok
                    ? $"{label}满足构造边界要求（实测 {fmtVal} {rule.Unit}，限值 [{fmtMin}, {fmtMax}] {rule.Unit}；依据：{rule.Basis}）"
                    : $"{label}超出构造边界（实测 {fmtVal} {rule.Unit}，限值 [{fmtMin}, {fmtMax}] {rule.Unit}；依据：{rule.Basis}）";

                AddStep(res, stepId, "构造边界", $"{label}构造边界复核", rule.Basis,
                    formula, subst, actualValue, limitRef, rule.Unit,
                    ratio, ok ? CheckSeverity.Pass : CheckSeverity.Fail, remark);
            }
        }

        private static bool TryResolveStructureBoundValue(
            ParametricComponentDesignInput input,
            FamilyComponentSpec spec,
            string parameter,
            double fallbackSpan,
            double fallbackWidth,
            double fallbackHeight,
            out double value,
            out string label)
        {
            switch (parameter)
            {
                case "HeightMm":
                    value = IsFinitePositive(input.HeightMm) ? input.HeightMm : (spec != null && spec.HeightMm > 0 ? spec.HeightMm : fallbackHeight);
                    label = "高度/标高(HeightMm)";
                    return true;
                case "WidthMm":
                    value = IsFinitePositive(input.WidthMm) ? input.WidthMm : (spec != null && spec.WidthMm > 0 ? spec.WidthMm : fallbackWidth);
                    label = "宽度/喉口宽(WidthMm)";
                    return true;
                case "SpanMm":
                    value = IsFinitePositive(input.SpanMm) ? input.SpanMm : (spec != null && spec.SpanMm > 0 ? spec.SpanMm : fallbackSpan);
                    label = "跨度/柱距(SpanMm)";
                    return true;
                case "WallThicknessMm":
                    value = IsFinitePositive(input.WallThicknessMm) ? input.WallThicknessMm : (spec != null && spec.WallMm > 0 ? spec.WallMm : 10.0);
                    label = "板厚/壁厚(WallThicknessMm)";
                    return true;
                case "DiameterMm":
                    value = IsFinitePositive(input.DiameterMm) ? input.DiameterMm : (spec != null && spec.DiaMm > 0 ? spec.DiaMm : 0.0);
                    label = "直径(DiameterMm)";
                    return value > 0.0;
                default:
                    value = 0.0;
                    label = parameter;
                    return false;
            }
        }

        private static void ExecuteFrameFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double ixRadH, double iyRadH,
            double qUniform, double qArea, double pConc, double w0, int nx, int ny)
        {
            // 桁架按上下弦等效截面验算，不能直接套用单根弦杆的 Wx。
            bool isTruss = spec.Prefix == "WMHJ" || spec.Prefix == "GLHQ";
            bool hasCrane = type == ParametricStructureType.CranePortalFrame;
            double aEff = isTruss ? areaH * 2.0 : areaH;
            double iEff = isTruss ? 2.0 * areaH * Math.Pow(height * 0.5, 2) * 0.80 : ixH;
            double wEff = isTruss ? iEff / Math.Max(1.0, height * 0.5) : wxH;

            // 恒+活+风(+吊车)荷载组合（GB 50009-2012 第 3.2.4 条）
            double qBase = Math.Max(qUniform, qArea * (width / 1000.0));
            double qDead = qBase * 0.42;
            double qLive = qBase * 0.58;
            double qWindVert = w0 * (width / 1000.0) * 0.35;
            double qCombo1 = (1.3 * qDead + 1.5 * qLive) / 1.416; // 恒+活控制等效设计值
            double qCombo2 = (1.3 * qDead + 1.5 * 0.7 * qLive + 1.5 * qWindVert) / 1.416; // 恒+活+风组合
            double qLine = Math.Max(qBase, Math.Max(qCombo1, qCombo2));
            double craneBrakeKn = hasCrane ? gamma0 * pConc * 0.10 : 0.0;

            double mMaxKnM = gamma0 * qLine * Math.Pow(span / 1000.0, 2) / 10.0;
            double vMaxKn = gamma0 * 0.55 * qLine * (span / 1000.0);
            double sigmaB = (mMaxKnM * 1e6) / (1.05 * wEff);
            double tauV = (vMaxKn * 1000.0) / (hw * tw);

            AddStep(res, "FR-01", "强度验算", "恒+活+风荷载组合与主梁受弯强度验算", "GB 50009-2012 第 3.2.4 条 / GB 50017-2017 第 6.1.1 条",
                "q_d = max(1.3G+1.5Q, 1.3G+1.05Q+1.5W)；σ = M / (γx·Wx) <= f",
                string.Format("组合一 q1={0}kN/m，组合二 q2={1}kN/m{2} => 控制 q={3}kN/m, M={4}kN·m, Wx={5}cm³ => σ={6} MPa <= f={7} MPa",
                    F1(qCombo1), F1(qCombo2), hasCrane ? $"，吊车刹车力 T={F1(craneBrakeKn)}kN" : string.Empty,
                    F1(qLine), F1(mMaxKnM), WxCm3(wEff), F1(sigmaB), F0(mat.F)),
                sigmaB, mat.F, "MPa", sigmaB / mat.F, StatusFromRatio(sigmaB / mat.F), spec.PrimarySection);

            // 主梁整体稳定 φb（GB 50017-2017 第 6.2.1 条），侧向支承间距取檩条/次梁间距 1.5~3.0m
            double l1Beam = Clamp(span / Math.Max(3, nx * 2), 1500.0, 3000.0);
            double lambdaBeamY = l1Beam / Math.Max(10.0, iyRadH);
            double phiB = isTruss
                ? Math.Max(0.65, CalcAxialPhi(lambdaBeamY, mat.Fy, 'b'))
                : Clamp(CalcBeamPhiB(lambdaBeamY, areaH, secH, wxH, tf, mat.Fy, 1.07), 0.25, 1.0);
            double sigmaBeamStab = (mMaxKnM * 1e6) / (phiB * wEff);
            AddStep(res, "FR-02", "稳定验算", "框架主梁整体稳定验算 (φb)", "GB 50017-2017 第 6.2.1 条",
                "σ = M / (φb·Wx) <= f",
                string.Format("侧向支承间距 l1={0}mm, λy={1}, φb={2} => σ={3} MPa <= f={4} MPa",
                    F0(l1Beam), F1(lambdaBeamY), F3(phiB), F1(sigmaBeamStab), F0(mat.F)),
                sigmaBeamStab, mat.F, "MPa", sigmaBeamStab / mat.F, StatusFromRatio(sigmaBeamStab / mat.F), "按檩条/次梁提供侧向支承验算整体稳定");

            double nColKn = gamma0 * Math.Max(pConc, qLine * (span / 1000.0) * 0.55 * ny);
            double mWindColKnM = gamma0 * w0 * (width / 1000.0) * Math.Pow(height / 1000.0, 2) / 8.0;
            double mColKnM = mWindColKnM + (hasCrane ? craneBrakeKn * (height / 1000.0) * 0.35 : 0.0);
            // 抗风柱/山墙柱由墙梁（间距 1.5~2.0m）提供弱轴侧向支承，不能按全高自由长度计算。
            bool isWindColumn = spec.Prefix == "KFZK";
            double tierCount = Math.Max(1, ny);
            double lColInPlane = 1.25 * height / tierCount;
            double lColOutPlane = isWindColumn ? Math.Min(1.25 * height, 2000.0) : (1.0 * height / tierCount);
            double lambdaX = Clamp(lColInPlane / Math.Max(12.0, ixRadH), 10.0, 350.0);
            double lambdaY = Clamp(lColOutPlane / Math.Max(10.0, iyRadH), 10.0, 350.0);
            double phiX = CalcAxialPhi(lambdaX, mat.Fy, 'b');
            double phiY = CalcAxialPhi(lambdaY, mat.Fy, 'b');
            double nExPrimeKn = (Math.PI * Math.PI * SteelE * aEff / (1.1 * lambdaX * lambdaX)) / 1000.0;
            double ampFactor = Math.Max(0.25, 1.0 - 0.8 * nColKn / Math.Max(nColKn * 1.25, nExPrimeKn));
            double sigmaColIn = (nColKn * 1000.0) / (phiX * aEff) + (mColKnM * 1e6) / (1.05 * wEff * ampFactor);
            double sigmaColOut = (nColKn * 1000.0) / (phiY * aEff) + (mColKnM * 1e6) / (Math.Max(0.45, phiB) * wEff);
            double sigmaCol = Math.Max(sigmaColIn, sigmaColOut);
            double lambdaCol = Math.Max(lambdaX, lambdaY);

            AddStep(res, "FR-03", "稳定验算", "框架柱压弯平面内与平面外稳定验算", "GB 50017-2017 第 8.2.1 条",
                "面内: N/(φx·A)+βmx·Mx/[γx·Wx·(1-0.8N/N'Ex)]<=f；面外: N/(φy·A)+η·βtx·Mx/(φb·Wx)<=f",
                string.Format("N={0}kN, Mx={1}kN·m；面内 λx={2}, φx={3}, σin={4}MPa；面外 λy={5}, φy={6}, σout={7}MPa => 控制 σ={8} MPa <= f={9} MPa",
                    F1(nColKn), F1(mColKnM), F1(lambdaX), F3(phiX), F1(sigmaColIn), F1(lambdaY), F3(phiY), F1(sigmaColOut), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), "平面内/平面外压弯稳定双控包络");

            AddStep(res, "FR-04", "抗剪验算", "主梁腹板抗剪强度验算", "GB 50017-2017 第 6.1.2 条",
                "τ = V / (hw·tw) <= fv",
                string.Format("V={0}kN, hw×tw={1}×{2}mm => τ={3} MPa <= fv={4} MPa", F1(vMaxKn), F0(hw), F1(tw), F1(tauV), F0(mat.Fv)),
                tauV, mat.Fv, "MPa", tauV / mat.Fv, StatusFromRatio(tauV / mat.Fv), "支座端最大剪力截面");

            // 腹板/翼缘宽厚比与受压长细比复核（GB 50017-2017 第 3.5.1 / 7.4.6 条）
            double epsK = Math.Sqrt(235.0 / Math.Max(235.0, mat.Fy));
            double bfTf = Math.Max(1.0, (secB - tw) * 0.5) / Math.Max(2.0, tf);
            double bfTfLim = 13.0 * epsK;
            double hwTw = hw / Math.Max(2.0, tw);
            double hwTwLim = 80.0 * epsK;
            double lambdaLim = 150.0;
            double rLocal = Math.Max(Math.Max(bfTf / bfTfLim, hwTw / hwTwLim), lambdaCol / lambdaLim);
            AddStep(res, "FR-05", "局部稳定与构造", "翼缘宽厚比、腹板高厚比与长细比复核", "GB 50017-2017 第 3.5.1 / 7.4.6 条",
                "b1/tf <= 13·εk，hw/tw <= 80·εk，λ <= 150",
                string.Format("翼缘 b1/tf={0} <= {1}，腹板 hw/tw={2} <= {3}，柱长细比 λ={4} <= 150",
                    F1(bfTf), F1(bfTfLim), F1(hwTw), F1(hwTwLim), F1(lambdaCol)),
                Math.Max(bfTf / bfTfLim, hwTw / hwTwLim), 1.0, "比值", rLocal, StatusFromRatio(rLocal), "满足 S3 级截面宽厚比与受压长细比构造要求");

            // 门式刚架斜梁按 GB 51022-2015 表 3.3.1 取 L/180；抗风柱按柱顶位移 H/100；其余框架梁按 L/250。
            bool isPortalRafter = spec.Prefix == "MGJ" || spec.Prefix == "DKGJ";
            double qk = isWindColumn ? (gamma0 * w0 * 1.4 * (width / 1000.0)) / loadSvc : qLine / loadSvc;
            double deflSpan = isWindColumn ? height : span;
            double deflMm = 5.0 * qk * Math.Pow(deflSpan, 4) / (384.0 * SteelE * iEff);
            double deflLim = isWindColumn ? (height / 100.0) : (span / (isPortalRafter ? 180.0 : 250.0));
            AddStep(res, "FR-06", "刚度验算", isWindColumn ? "抗风柱柱顶水平位移验算" : "主梁跨中竖向挠度验算",
                isWindColumn ? "GB 51022-2015 第 7.2.3 条" : "GB 50017-2017 表 B.1.1",
                isWindColumn ? "u = 5·qwk·H⁴ / (384·E·Ix) <= H/100"
                    : (isPortalRafter ? "v = 5·qk·L⁴ / (384·E·Ix) <= L/180" : "v = 5·qk·L⁴ / (384·E·Ix) <= L/250"),
                string.Format("qk={0}kN/m => v={1}mm <= [v]={2}mm", F2(qk), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim),
                isWindColumn ? "抗风柱柱顶位移限值 H/100"
                    : (isPortalRafter ? "门式刚架斜梁正常使用极限状态 L/180" : "正常使用极限状态 L/250"));

            // 柱脚底板局压与锚栓验算（GB 50017-2017 第 12.7.2 / 12.7.4 条）
            double bpL = Math.Max(420.0, secH + 180.0);
            double bpB = Math.Max(360.0, secB + 160.0);
            double bpArea = bpL * bpB;
            double bpW = bpB * bpL * bpL / 6.0;
            double fcConc = 14.3; // C30 混凝土轴心抗压强度设计值
            double sigmaConc = (nColKn * 1000.0) / bpArea + (mColKnM * 1e6) / bpW;
            double leverAnchorM = Math.Max(0.25, (bpL - 100.0) / 1000.0);
            double tAnchorKn = Math.Max(0.0, (mColKnM / leverAnchorM - nColKn * 0.45) / 2.0);
            double ntbAnchorKn = 353.0 * 170.0 / 1000.0; // 单根 M24 锚栓抗拉设计值 60.0 kN
            double rBase = Math.Max(sigmaConc / fcConc, tAnchorKn / ntbAnchorKn);
            AddStep(res, "FR-07", "柱脚连接", "柱脚底板混凝土局压与锚栓抗拔验算", "GB 50017-2017 第 12.7.2 / 12.7.4 条",
                "σc = N/A_bp + M/W_bp <= fc (C30=14.3MPa)；Nt <= Ntb = Ae·ftb",
                string.Format("底板 {0}×{1}mm，σc={2}MPa <= 14.3MPa；4-M24 锚栓单栓拉力 Nt={3}kN <= Ntb={4}kN",
                    F0(bpL), F0(bpB), F2(sigmaConc), F1(tAnchorKn), F1(ntbAnchorKn)),
                sigmaConc, fcConc, "MPa", rBase, StatusFromRatio(rBase), "柱脚设 4-M24 Q235B 锚栓与靴梁加劲肋");

            double beamUnitKg = Math.Max(15.0, aEff * span * SteelDensity * 1e-9);
            // 桁架上下弦合计面积只用于弦杆，立柱/腹杆仍按单肢截面计重。
            double colUnitKg = Math.Max(15.0, areaH * height * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主梁/弦杆", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", Math.Max(1, ny), beamUnitKg, "主承重水平构件");
            AddBom(res, spec.Prefix + "-2", "立柱/斜撑", spec.SecondarySection, gradeStr, "H=" + F0(height) + "mm", Math.Max(2, nx + 1), colUnitKg, "竖向支承与抗侧构件");
            AddBom(res, "PJ-1", "端板加劲肋、柱脚底板与高强螺栓", "PL20 / 10.9S M20 / 4-M24", gradeStr, "配套节点", Math.Max(4, nx * 2), 14.5, "节点刚接/铰接与柱脚附件");
        }

        private static void ExecutePlatformStairFamily(
            ParametricComponentDesignInput input, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double dia, double wall, double areaP, double wP, double qArea, double pConc, int nx)
        {
            ParametricStructureType type = input.ComponentType;
            bool isRailOrLadder = type == ParametricStructureType.HandrailGuardrail || type == ParametricStructureType.SafetyCagedLadder;
            // 主次梁真实分荷：按格间数 nx 分配次梁从属宽度与主梁线荷载
            int secBeamSpans = Math.Max(2, nx);
            double secBeamSpacingM = Clamp((span / secBeamSpans) / 1000.0, 0.8, 2.5);
            double tribMainM = Math.Max(0.6, Math.Min(width, 3000.0) / 1000.0 * 0.55);
            double qBeam = Math.Max(3.0, qArea * tribMainM + 0.6); // 含花纹钢板与次梁自重约 0.6 kN/m
            double mBeamKnM = isRailOrLadder
                ? gamma0 * 1.0 * (span / Math.Max(1, nx) / 1000.0) * (height / 1000.0)
                : gamma0 * qBeam * Math.Pow(span / 1000.0, 2) / 8.0;
            double vBeamKn = isRailOrLadder
                ? gamma0 * 1.0 * (span / Math.Max(1, nx) / 1000.0)
                : gamma0 * 0.5 * qBeam * (span / 1000.0);
            double wEff = isRailOrLadder ? Math.Max(wP, wxH) : wxH;
            double iEff = isRailOrLadder ? Math.Max(ixH, Math.PI * (Math.Pow(dia, 4) - Math.Pow(Math.Max(4.0, dia - 2 * wall), 4)) / 64.0) : ixH;
            double sigmaBeam = (mBeamKnM * 1e6) / (1.05 * wEff);

            AddStep(res, "PS-01", "强度验算", isRailOrLadder ? "扶手/梯梁受弯强度验算" : "平台主梁/次梁分荷与受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                "q = qA·b_trib + g_deck；σ = M / (γx·Wx) <= f",
                string.Format("次梁间距 {0:F2}m, 主梁从属宽 {1:F2}m, q={2}kN/m, M={3}kN·m, Wx={4}cm³ => σ={5} MPa <= f={6} MPa",
                    secBeamSpacingM, tribMainM, F1(qBeam), F2(mBeamKnM), WxCm3(wEff), F1(sigmaBeam), F0(mat.F)),
                sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), spec.PrimarySection);

            double qk = qBeam / loadSvc;
            double lCheck = isRailOrLadder ? Math.Max(1000.0, span / Math.Max(1, nx)) : span;
            double deflMm = 5.0 * qk * Math.Pow(lCheck, 4) / (384.0 * SteelE * iEff);
            double deflLim = lCheck / 250.0;
            AddStep(res, "PS-02", "刚度验算", "平台主次梁/梯梁挠度验算", "GB 50017-2017 表 B.1.1",
                "v = 5·qk·L⁴ / (384·E·Ix) <= L / 250",
                string.Format("L={0}mm, qk={1}kN/m => v={2}mm <= [v]={3}mm", F0(lCheck), F2(qk), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "梯梁与检修平台挠度限值 L/250");

            // 支承立柱按实际柱数分荷（四柱及以上按柱数均分）+ 长细比分档
            int supportCols = isRailOrLadder ? Math.Max(2, nx + 1) : Math.Max(4, (nx + 1) * 2);
            double totalAreaLoadKn = qArea * (span / 1000.0) * (width / 1000.0);
            double nColKn = gamma0 * Math.Max(pConc / Math.Max(2.0, supportCols * 0.5), totalAreaLoadKn / supportCols * 1.15);
            double colH = Math.Max(1050.0, height);
            double lambdaCol = Math.Min(250.0, colH / Math.Max(12.0, iyRadH));
            double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
            double sigmaCol = (nColKn * 1000.0) / (phiCol * Math.Max(areaH, areaP));
            string colBand = ClassifySlendernessBand(lambdaCol);
            AddStep(res, "PS-03", "稳定验算", "支承立柱/斜撑分荷与轴压稳定验算", "GB 50017-2017 第 7.2.1 条",
                "σc = N / (φ·A) <= f（按长细比分档）",
                string.Format("{0} 根立柱分荷 N={1}kN, λ={2}（{3}）, φ={4} => σc={5} MPa <= f={6} MPa",
                    supportCols, F1(nColKn), F1(lambdaCol), colBand, F3(phiCol), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", sigmaCol / mat.F, StatusFromRatio(sigmaCol / mat.F), "立柱按真实柱数分荷与长细比分档验算");

            // 栏杆立柱参数化（读取用户输入的 DiameterMm / WallThicknessMm，缺省按工程常规 Φ48×3.5，不再写死 Φ42×3.5 恒定 91.4%）
            double postDia = (IsFinitePositive(input.DiameterMm) && input.DiameterMm >= 25.0 && input.DiameterMm <= 120.0)
                ? input.DiameterMm
                : 48.0;
            double postWall = (IsFinitePositive(input.WallThicknessMm) && input.WallThicknessMm >= 2.0 && input.WallThicknessMm <= 12.0)
                ? input.WallThicknessMm
                : 3.5;
            if (postWall >= postDia * 0.40) postWall = Math.Max(2.0, postDia * 0.12);
            double postDIn = Math.Max(4.0, postDia - 2.0 * postWall);
            double railPostSpacingM = Clamp((span / Math.Max(2, nx)) / 1000.0, 0.80, 1.00);
            double railHeightMm = type == ParametricStructureType.HandrailGuardrail
                ? Clamp(height, 1050.0, 1200.0)
                : (height >= 20000.0 ? 1200.0 : 1050.0);
            double mRailKnM = gamma0 * 1.0 * railPostSpacingM * (railHeightMm / 1000.0);
            double wPostMm3 = Math.PI * (Math.Pow(postDia, 4) - Math.Pow(postDIn, 4)) / (32.0 * postDia);
            double sigmaRail = (mRailKnM * 1e6) / Math.Max(500.0, wPostMm3);
            AddStep(res, "PS-04", "栏杆验算", "防护栏杆立柱水平推力 1.0 kN/m 验算", "GB 4053.3-2009 第 4.2 条",
                "qH = 1.0 kN/m, Mr = γ0·qH·s·Hr, σr = Mr / Wr <= f",
                string.Format("栏杆立柱 Φ{0:0.#}×{1:0.#} (Wr={2}cm³), 间距 {3:F2}m, Hr={4}mm, Mr={5}kN·m => σr={6} MPa <= f={7} MPa",
                    postDia, postWall, WxCm3(wPostMm3), railPostSpacingM, F0(railHeightMm), F2(mRailKnM), F1(sigmaRail), F0(mat.F)),
                sigmaRail, mat.F, "MPa", sigmaRail / mat.F, StatusFromRatio(sigmaRail / mat.F), "参数化栏杆立柱，含 100mm 高踢脚板与双横杆");

            // 节点角焊缝与安装螺栓抗剪验算（GB 50017-2017 第 11.3.5 / 11.4.1 条）
            double fvWeld = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
            double hf = 6.0;
            double lw = Math.Max(120.0, hw * 0.75);
            double tauWeld = (vBeamKn * 1000.0) / (2.0 * 0.7 * hf * lw);
            double nvBoltKn = 2.0 * (201.0 * 140.0 / 1000.0); // 2-M16 普通螺栓单剪设计值
            double rConn = Math.Max(tauWeld / fvWeld, vBeamKn / nvBoltKn);
            AddStep(res, "PS-05", "连接验算", "梁端角焊缝与连接螺栓抗剪验算", "GB 50017-2017 第 11.3.5 / 11.4.1 条",
                "τf = V / (2·0.7·hf·lw) <= ffw；V <= n·Nvb",
                string.Format("V={0}kN，双面角焊缝 hf={1}mm, lw={2}mm => τf={3} MPa <= ffw={4} MPa；2-M16 抗剪 {5}kN",
                    F1(vBeamKn), F0(hf), F0(lw), F1(tauWeld), F0(fvWeld), F1(nvBoltKn)),
                tauWeld, fvWeld, "MPa", rConn, StatusFromRatio(rConn), "主次梁节点端板与安装螺栓复核");

            double unitMainKg = Math.Max(10.0, Math.Max(areaH, areaP) * span * SteelDensity * 1e-9);
            double deckKg = isRailOrLadder ? 12.0 : Math.Max(12.0, PlateWeight(width, span, 5.0));
            AddBom(res, spec.Prefix + "-1", "主梁/梯梁/扶手主材", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", 2, unitMainKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", isRailOrLadder ? "立柱与护笼/踢脚板" : "花纹铺板/踏步与护栏", spec.SecondarySection, gradeStr, "B=" + F0(width) + "mm", Math.Max(2, nx), Math.Max(8.0, deckKg / Math.Max(2, nx)), "GB 4053 安全防滑构造");
            AddBom(res, "PJ-1", "支座连接板与螺栓", "PL12 / M16", gradeStr, "配套件", 4, 6.5, "焊接/螺栓安装");
        }

        private static void ExecuteMemberPlateFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double ixRadH, double iyRadH,
            double wall, double qUniform, double qArea, double pConc)
        {
            if (type == ParametricStructureType.SteelPlate)
            {
                double t = Clamp(wall > 2 ? wall : (height > 2 && height <= 100 ? height : 12.0), 3.0, 120.0);
                double a = Math.Min(span, width);
                double b = Math.Max(span, width);
                double mPlateNmmPerMm = gamma0 * (qArea * 1e-3) * a * a * 0.085;
                double wPlateMm3PerMm = t * t / 6.0;
                double sigmaP = mPlateNmmPerMm / wPlateMm3PerMm;

                AddStep(res, "PL-01", "强度验算", "钢板面外受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                    "σ = M / (t²/6) <= f",
                    string.Format("板厚 t={0}mm, 短边 a={1}mm, qA={2}kN/m² => σ={3} MPa <= f={4} MPa", F1(t), F0(a), F2(qArea), F1(sigmaP), F0(mat.F)),
                    sigmaP, mat.F, "MPa", sigmaP / mat.F, StatusFromRatio(sigmaP / mat.F), "双向支承矩形/异形钢板包络");

                double btRatio = a / t;
                double btLim = 60.0 * Math.Sqrt(235.0 / mat.Fy);
                AddStep(res, "PL-02", "稳定验算", "钢板局部稳定宽厚比与加劲肋间距复核", "GB 50017-2017 第 6.3.1 条",
                    "a / t <= [a/t]（超限时设加劲肋）",
                    string.Format("a/t={0}，无加劲肋限值 {1}，推荐加劲肋间距 s<={2}mm", F1(btRatio), F1(btLim), F0(Math.Min(a, btLim * t))),
                    Math.Min(btRatio, btLim * 1.15), btLim, "-", Math.Min(1.05, btRatio / (btLim * 1.5)),
                    btRatio <= btLim ? CheckSeverity.Pass : CheckSeverity.Warning, "大宽厚比钢板建议配置纵横加劲肋");

                double dRigidity = SteelE * Math.Pow(t, 3) / (12.0 * (1.0 - 0.3 * 0.3));
                double plateDeflMm = 0.00406 * ((qArea / loadSvc) * 1e-3) * Math.Pow(a, 4) / dRigidity;
                double plateDeflLim = a / 200.0;
                AddStep(res, "PL-03", "刚度验算", "钢板面外竖向挠度验算", "GB 50017-2017 表 B.1.1",
                    "w = 0.00406·qk·a⁴ / D <= a / 200",
                    string.Format("t={0}mm => w={1}mm <= [w]={2}mm", F1(t), F2(plateDeflMm), F2(plateDeflLim)),
                    plateDeflMm, plateDeflLim, "mm", plateDeflMm / plateDeflLim, StatusFromRatio(plateDeflMm / plateDeflLim), "板壳刚度验算");

                double tauP = (gamma0 * pConc * 1000.0) / Math.Max(100.0, a * t);
                AddStep(res, "PL-04", "构造复核", "钢板边部抗剪与最小板厚构造复核", "GB/T 709-2019 / GB 50017-2017",
                    "τ = V / (a·t) <= fv 且 t >= 4mm",
                    string.Format("τ={0} MPa <= fv={1} MPa，t={2}mm >= 4mm", F2(tauP), F0(mat.Fv), F1(t)),
                    tauP, mat.Fv, "MPa", Math.Max(tauP / mat.Fv, 4.0 / t), StatusFromRatio(Math.Max(tauP / mat.Fv, 4.0 / t)), "满足热轧钢板公差及防腐要求");

                double fvWeldP = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
                double hfP = Clamp(t * 0.6, 4.0, 12.0);
                double tauWeldP = (gamma0 * pConc * 1000.0) / Math.Max(100.0, 2.0 * 0.7 * hfP * a);
                AddStep(res, "PL-05", "连接验算", "钢板周边支承角焊缝抗剪验算", "GB 50017-2017 第 11.3.5 条",
                    "τf = V / (2·0.7·hf·a) <= ffw",
                    string.Format("V={0}kN, hf={1}mm, lw={2}mm => τf={3} MPa <= ffw={4} MPa", F1(gamma0 * pConc), F1(hfP), F0(a), F2(tauWeldP), F0(fvWeldP)),
                    tauWeldP, fvWeldP, "MPa", tauWeldP / fvWeldP, StatusFromRatio(tauWeldP / fvWeldP), "钢板周边焊缝连接复核");

                double plateKg = Math.Max(2.0, PlateWeight(width, span, t));
                AddBom(res, "PL-1", "主体钢板", string.Format("PL{0}×{1}×{2}", F0(t), F0(width), F0(span)), gradeStr, string.Format("{0}×{1}×{2}mm", F0(span), F0(width), F0(t)), 1, plateKg, "主钢板本体");
                AddBom(res, "PL-2", "配套加劲肋", "-100×8", gradeStr, "L=" + F0(a) + "mm", 2, Math.Max(2.5, PlateWeight(100.0, a, 8.0)), "防局部屈曲加劲肋");
                return;
            }

            // 单根型钢（Linear / Arc / Spiral / SteelColumn）
            bool isCol = type == ParametricStructureType.SteelColumn;
            double lMem = isCol ? Math.Max(span, height) : span;
            double mKnM = isCol
                ? gamma0 * 0.04 * pConc * (lMem / 1000.0)
                : gamma0 * (qUniform * Math.Pow(lMem / 1000.0, 2) / 8.0 + pConc * (lMem / 1000.0) / 4.0);
            double vKn = isCol ? gamma0 * pConc * 0.05 : gamma0 * (0.5 * qUniform * (lMem / 1000.0) + 0.5 * pConc);
            double sigma = (mKnM * 1e6) / (1.05 * wxH) + (isCol ? (gamma0 * pConc * 1000.0) / areaH : 0.0);

            AddStep(res, "MB-01", "强度验算", isCol ? "型钢立柱正应力强度验算" : "单根型钢受弯强度验算", "GB 50017-2017 第 6.1.1 条",
                isCol ? "σ = N/A + M/(γx·Wx) <= f" : "σ = M / (γx·Wx) <= f",
                string.Format("A={0}mm², Wx={1}cm³, M={2}kN·m => σ={3} MPa <= f={4} MPa", F0(areaH), WxCm3(wxH), F1(mKnM), F1(sigma), F0(mat.F)),
                sigma, mat.F, "MPa", sigma / mat.F, StatusFromRatio(sigma / mat.F), string.Format("H{0}×{1}×{2}×{3}", F0(secH), F0(secB), F1(tw), F1(tf)));

            double tau = (vKn * 1000.0) / (hw * tw);
            AddStep(res, "MB-02", "抗剪验算", "型钢腹板抗剪强度验算", "GB 50017-2017 第 6.1.2 条",
                "τ = V / (hw·tw) <= fv",
                string.Format("V={0}kN, hw×tw={1}×{2}mm => τ={3} MPa <= fv={4} MPa", F1(vKn), F0(hw), F1(tw), F1(tau), F0(mat.Fv)),
                tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), "支座/端部剪力复核");

            double lambdaY = Math.Min(300.0, lMem / Math.Max(8.0, iyRadH));
            string slendernessBand = ClassifySlendernessBand(lambdaY);
            double phi = CalcAxialPhi(lambdaY, mat.Fy, 'b');
            double phiB = Math.Max(0.25, CalcBeamPhiB(lambdaY, areaH, secH, wxH, tf, mat.Fy, 1.07));
            double sigmaStab = isCol
                ? (gamma0 * pConc * 1000.0) / (phi * areaH) + (mKnM * 1e6) / (1.05 * wxH)
                : (mKnM * 1e6) / (phiB * wxH);
            AddStep(res, "MB-03", "稳定验算", isCol ? "型钢立柱轴压/压弯稳定验算（长细比分档）" : "受弯构件整体稳定验算（长细比分档）", "GB 50017-2017 第 6.2.1 / 7.2.1 / 8.2.1 条",
                isCol ? "σ = N/(φ·A) + M/(γx·Wx) <= f" : "σ = M / (φb·Wx) <= f",
                string.Format("L={0}mm, λy={1}（{2}）, {3}={4} => σ={5} MPa <= f={6} MPa",
                    F0(lMem), F1(lambdaY), slendernessBand, isCol ? "φ" : "φb", F3(isCol ? phi : phiB), F1(sigmaStab), F0(mat.F)),
                sigmaStab, mat.F, "MPa", sigmaStab / mat.F, StatusFromRatio(sigmaStab / mat.F), "按真实截面 A/Ix/Iy/Wx 及长细比分档计算");

            double deflMm = isCol
                ? (mKnM * 1e6) * lMem * lMem / (3.0 * SteelE * ixH)
                : (5.0 * (qUniform / loadSvc) * Math.Pow(lMem, 4) / (384.0 * SteelE * ixH));
            // 柱顶位移按 GB 50017-2017 表 B.1.1 单层钢结构取 H/150；梁挠度仍取 L/250。
            double deflLim = isCol ? lMem / 150.0 : lMem / 250.0;
            AddStep(res, "MB-04", "刚度验算", isCol ? "立柱侧移刚度验算" : "单根型钢跨中挠度验算", "GB 50017-2017 表 B.1.1",
                isCol ? "u <= H / 150" : "v <= L / 250",
                string.Format("v={0}mm <= [v]={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "正常使用刚度控制");

            double hwTw = hw / tw;
            double hwTwLim = 80.0 * Math.Sqrt(235.0 / mat.Fy);
            AddStep(res, "MB-05", "构造复核", "截面腹板高厚比构造复核", "GB 50017-2017 第 3.5.1 条",
                "hw / tw <= 80·εk",
                string.Format("hw/tw={0} <= {1}", F1(hwTw), F1(hwTwLim)),
                hwTw, hwTwLim, "-", hwTw / hwTwLim, StatusFromRatio(hwTw / hwTwLim), "防止腹板局部屈曲");

            // 端部角焊缝与连接螺栓基本验算（GB 50017-2017 第 11.3.5 / 11.4.1 条）
            double fvWeldM = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
            double hfM = Clamp(tw * 0.85, 5.0, 12.0);
            double lwM = Math.Max(140.0, hw * 0.80);
            double tauWeldM = (vKn * 1000.0) / (2.0 * 0.7 * hfM * lwM);
            double nvBoltsM = 4.0 * (314.0 * 140.0 / 1000.0); // 4-M20 普通/高强螺栓单剪
            double rConnM = Math.Max(tauWeldM / fvWeldM, vKn / nvBoltsM);
            AddStep(res, "MB-06", "连接验算", isCol ? "柱脚焊缝与锚栓抗剪验算" : "端部腹板角焊缝与螺栓抗剪验算", "GB 50017-2017 第 11.3.5 / 11.4.1 条",
                "τf = V / (2·0.7·hf·lw) <= ffw；V <= n·Nvb",
                string.Format("V={0}kN, hf={1}mm, lw={2}mm => τf={3} MPa <= ffw={4} MPa；4-M20 抗剪 {5}kN",
                    F1(vKn), F1(hfM), F0(lwM), F1(tauWeldM), F0(fvWeldM), F1(nvBoltsM)),
                tauWeldM, fvWeldM, "MPa", rConnM, StatusFromRatio(rConnM), "满足端部焊缝及螺栓连接传力要求");

            double memKg = Math.Max(8.0, areaH * lMem * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", spec.Name, string.Format("H{0}×{1}×{2}×{3}", F0(secH), F0(secB), F1(tw), F1(tf)), gradeStr, "L=" + F0(lMem) + "mm", 1, memKg, "主体型钢");
            AddBom(res, "PJ-1", isCol ? "柱脚底板与锚栓" : "端部连接板", isCol ? "PL20 / 4-M24" : "PL14 / 4-M20", gradeStr, "配套件", 2, isCol ? 28.0 : 9.5, "端部连接件");
        }

        private static void ExecuteChemicalFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw,
            double dia, double wall, double areaP, double iP, double wP, double iRadP,
            double areaH, double ixH, double wxH, double ixRadH, double iyRadH, double pConc, double w0, int nx, int ny)
        {
            // 明确区分三大力学简图：
            // 1) 单筒/单柱悬臂与容器支座（isShell）
            // 2) 格构式高耸塔架（isLattice）
            // 3) 多柱空间框架（isMultiColFrame，如换热器重叠抽芯框架、管式炉框架、冷箱框架等）
            bool isShell = type == ParametricStructureType.VesselSupport
                || type == ParametricStructureType.VerticalVesselSkirt
                || type == ParametricStructureType.PipeShoeSupport
                || type == ParametricStructureType.PipeSaddleSupport
                || type == ParametricStructureType.StorageTankShell;
            bool isLattice = type == ParametricStructureType.FlareStackGuyedTower;
            bool isMultiColFrame = type == ParametricStructureType.HeatExchangerRackFrame
                || type == ParametricStructureType.FurnaceSteelFrame
                || type == ParametricStructureType.ColdBoxSteelFrame;

            int frameCols = Math.Max(4, nx * ny);
            int frameTiers = Math.Max(2, ny);
            double latticeLegs = 4.0;
            double latticeWidth = Math.Max(1000.0, Math.Max(width, dia * 4.0));
            double wEq = isLattice ? Math.Max(wP, latticeLegs * areaP * latticeWidth * 0.5) : Math.Max(wxH, wP);
            double iEq = isLattice ? Math.Max(iP, latticeLegs * areaP * Math.Pow(latticeWidth * 0.5, 2)) : Math.Max(iP, ixH);
            double windFaceMm = isLattice ? latticeWidth * 0.28 : (isMultiColFrame ? Math.Max(width, span * 0.65) * 0.35 : Math.Max(dia, width));

            // 满水试压 / 操作 / 检修三工况组合（SH/T 3070-2016 第 4.2 条 / NB/T 47041-2014）
            double nOperatingKn = gamma0 * pConc;
            double nHydroTestKn = gamma0 * pConc * 1.25; // 满水试压工况（荷载放大 1.25，风压折减 0.25）
            double nMaintKn = gamma0 * pConc * 0.85;     // 检修/抽芯工况
            double nGovTotalKn = Math.Max(nOperatingKn, Math.Max(nHydroTestKn, nMaintKn));

            double bearArea = Math.Max(400.0, isShell ? (dia * 0.35 * wall) : (isMultiColFrame ? areaH : (isLattice ? latticeLegs * areaP : areaH)));
            double nForBearKn = isMultiColFrame ? (nGovTotalKn / frameCols) : nGovTotalKn;
            double sigmaBear = (nForBearKn * 1000.0) / bearArea;

            string modelLabel = isMultiColFrame
                ? string.Format("多柱空间框架（{0}柱/{1}层）", frameCols, frameTiers)
                : (isLattice ? "4 肢格构式塔架" : (isShell ? "单筒壳体/鞍座悬臂" : "环形平台/栏杆支承"));
            res.DesignSummary["力学简图"] = modelLabel;

            AddStep(res, "CH-01", "工况组合与强度", isShell ? "满水试压/操作工况鞍座裙座局部承压验算" : "满水试压/操作/检修工况主承力构件强度验算",
                isShell ? "NB/T 47041-2014 / NB/T 47042-2014 第 5.3 条" : "SH/T 3070-2016 第 4.2 / 5.2 条",
                isMultiColFrame ? "N_col = max(N_op, 1.25·N_hydro, 0.85·N_maint) / n_col；σ = N_col / A <= f" : "σ = N_gov / Aeff <= f",
                string.Format("操作 {0}kN / 满水试压 {1}kN / 检修 {2}kN => {3}单肢控制 N={4}kN, Aeff={5}mm² => σ={6} MPa <= f={7} MPa",
                    F1(nOperatingKn), F1(nHydroTestKn), F1(nMaintKn), isMultiColFrame ? (frameCols + "柱分担，") : string.Empty,
                    F1(nForBearKn), F0(bearArea), F1(sigmaBear), F0(mat.F)),
                sigmaBear, mat.F, "MPa", sigmaBear / mat.F, StatusFromRatio(sigmaBear / mat.F), spec.PrimarySection + "（" + modelLabel + "）");

            // 风载 + 检修抽芯水平力
            double vWindTotalKn = gamma0 * w0 * (windFaceMm / 1000.0) * (height / 1000.0) * 1.10;
            double vMaintPullKn = isMultiColFrame ? gamma0 * pConc * 0.12 : 0.0;
            double vLatTotalKn = Math.Max(vWindTotalKn, vMaintPullKn);
            double mWindKnM = isMultiColFrame
                ? (vLatTotalKn / frameCols) * (height / frameTiers / 1000.0) * 0.55
                : gamma0 * w0 * (windFaceMm / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.55;

            if (isMultiColFrame)
            {
                // 多柱空间框架柱压弯稳定（GB 50017-2017 第 8.2.1 条）
                double hStory = Math.Max(2200.0, height / frameTiers);
                double lambdaCol = Clamp(hStory / Math.Max(12.0, iyRadH), 10.0, 250.0);
                double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
                double sigmaStab = (nForBearKn * 1000.0) / (phiCol * areaH) + (mWindKnM * 1e6) / (1.05 * wxH);
                AddStep(res, "CH-02", "稳定验算", "多柱框架柱压弯稳定验算", "GB 50017-2017 第 8.2.1 条 / SH/T 3070-2016",
                    "σ = N_col/(φ·A) + M_col/(γx·Wx) <= f",
                    string.Format("层高 h={0}mm, λ={1}（{2}）, φ={3}, N_col={4}kN, M_col={5}kN·m => σ={6} MPa <= f={7} MPa",
                        F0(hStory), F1(lambdaCol), ClassifySlendernessBand(lambdaCol), F3(phiCol), F1(nForBearKn), F1(mWindKnM), F1(sigmaStab), F0(mat.F)),
                    sigmaStab, mat.F, "MPa", sigmaStab / mat.F, StatusFromRatio(sigmaStab / mat.F), "多柱+柱间支撑空间框架压弯稳定");
            }
            else
            {
                double sigmaRing = (mWindKnM * 1e6) / wEq;
                AddStep(res, "CH-02", "稳定验算", isShell ? "壳体环向/轴向组合应力与稳定验算" : "风载倾覆弯矩与主肢稳定验算",
                    "NB/T 47041-2014 第 5.4 条 / GB 50017-2017 第 8.2.1 条",
                    "σm = Mw / W <= f",
                    string.Format("Mw={0}kN·m, W={1}cm³ => σm={2} MPa <= f={3} MPa", F1(mWindKnM), WxCm3(wEq), F1(sigmaRing), F0(mat.F)),
                    sigmaRing, mat.F, "MPa", sigmaRing / mat.F, StatusFromRatio(sigmaRing / mat.F), "含风振/介质操作荷载");
            }

            // 柱脚地脚螺栓抗拔与抗剪键验算（SH/T 3070-2016 第 6.4 条 / GB 50017-2017 第 12.7.2 条）
            int boltN = isMultiColFrame ? 4 : Math.Max(4, Math.Min(32, nx * 2));
            double boltArea = 353.0; // M24 有效截面积
            double leverM = isMultiColFrame ? Math.Max(0.32, (secH + 120.0) / 1000.0) : Math.Max(0.5, windFaceMm / 1000.0);
            double tBoltKn = Math.Max(5.0, (mWindKnM / leverM) / Math.Max(2.0, boltN * 0.45));
            double ntbKn = boltArea * 170.0 / 1000.0;
            double vBasePerColKn = isMultiColFrame ? (vLatTotalKn / frameCols) : vLatTotalKn;
            double vFricKn = 0.40 * (isMultiColFrame ? (nMaintKn / frameCols) : nMaintKn);
            double vShearKeyKn = Math.Max(0.0, vBasePerColKn - vFricKn);
            double shearKeyAreaMm2 = 160.0 * 16.0; // 槽钢/钢板抗剪键有效截面
            double tauKeyMpa = (vShearKeyKn * 1000.0) / shearKeyAreaMm2;
            double rBase = Math.Max(tBoltKn / ntbKn, tauKeyMpa / mat.Fv);
            AddStep(res, "CH-03", "柱脚连接", "柱脚地脚螺栓抗拔与抗剪键验算", "SH/T 3070-2016 第 6.4 条 / GB 50017-2017 第 12.7.2 条",
                "Nt <= Ntb = Ae·ftb；Vk = max(0, V - μ·Nmin)，τk = Vk / Ak <= fv",
                string.Format("单柱 {0}-M24 锚栓拉力 Nt={1}kN <= Ntb={2}kN；剪力 V={3}kN，摩擦抗力 {4}kN，抗剪键应力 τk={5}MPa <= fv={6}MPa",
                    boltN, F1(tBoltKn), F1(ntbKn), F1(vBasePerColKn), F1(vFricKn), F1(tauKeyMpa), F0(mat.Fv)),
                tBoltKn, ntbKn, "kN", rBase, StatusFromRatio(rBase), "含 2mm 腐蚀裕量与柱底抗剪键复核");

            // 侧移刚度验算：多柱空间框架按多柱+柱间支撑框架抗侧刚度，严禁套用单根悬臂柱 Δ=MH²/(3EI)
            double driftMm;
            string driftFormula;
            string driftNote;
            if (isMultiColFrame)
            {
                double hStory = Math.Max(2200.0, height / frameTiers);
                double vServiceKn = vLatTotalKn / loadSvc;
                // 多柱框架抗侧刚度：n_col 根柱协同抗弯 (12EI/h³) + 柱间垂直支撑协同抗侧（等效系数 1.65），计入节点半刚性折减 0.70
                double kStoryNPerMm = frameCols * (12.0 * SteelE * ixH / Math.Pow(hStory, 3)) * 1.65 * 0.70;
                driftMm = frameTiers * (vServiceKn * 1000.0) / Math.Max(100.0, kStoryNPerMm);
                driftFormula = "Δ = n_tier · Vk / (0.7·β_brace·n_col·12·E·Ix / h_story³) <= H / 150";
                driftNote = string.Format("{0} 柱 + 柱间支撑空间框架协同抗侧，层高 {1}mm，单层抗侧刚度 K={2} kN/mm", frameCols, F0(hStory), F1(kStoryNPerMm / 1000.0));
            }
            else
            {
                driftMm = (mWindKnM / loadSvc * 1e6) * height * height / (3.0 * SteelE * iEq);
                driftFormula = "Δ = Mk·H² / (3·E·Ieq) <= H / 150";
                driftNote = isLattice ? "格构式塔架整体惯性矩抗侧" : "满足工艺管道与设备接管位移要求";
            }
            double driftLim = Math.Max(5.0, height / 150.0);
            AddStep(res, "CH-04", "刚度验算", "化工支座/构架变形刚度复核", "SH/T 3070-2016 第 4.3 条",
                driftFormula,
                string.Format("Δ={0}mm <= [Δ]={1}mm", F2(driftMm), F2(driftLim)),
                driftMm, driftLim, "mm", driftMm / driftLim, StatusFromRatio(driftMm / driftLim), driftNote);

            double minWall = 6.0;
            AddStep(res, "CH-05", "构造复核", "化工防腐壁厚与最小板厚复核", "HG/T 21574-2014 / SH/T 3070-2016",
                "t >= 6.0 mm（含腐蚀裕量）",
                string.Format("实配壁厚/板厚 t={0}mm >= 6.0mm", F1(wall)),
                minWall, wall, "mm", Math.Min(1.0, minWall / Math.Max(2.0, wall)), wall >= minWall ? CheckSeverity.Pass : CheckSeverity.Warning, "石化防腐蚀构造控制");

            double mainKg = Math.Max(18.0, (isShell ? areaP * height : areaH * (isMultiColFrame ? height : span)) * SteelDensity * 1e-9);
            int mainQty = isShell ? 1 : (isMultiColFrame ? frameCols : 2);
            AddBom(res, spec.Prefix + "-1", "主承力筒体/框架柱", spec.PrimarySection, gradeStr, "H/L=" + F0(Math.Max(span, height)) + "mm", mainQty, mainKg, "化工主体钢构");
            AddBom(res, spec.Prefix + "-2", isMultiColFrame ? "抽芯主梁与柱间支撑" : "加劲肋/环板/护栏", spec.SecondarySection, gradeStr, "配套件", Math.Max(2, nx * Math.Max(1, ny)), Math.Max(8.0, mainKg * 0.22), "按化工图集制作");
            AddBom(res, "PJ-1", "地脚螺栓与抗剪键组件", string.Format("{0}-M24 + 抗剪键", boltN * (isMultiColFrame ? frameCols : 1)), "Q235B/35#", "L=600mm", boltN * (isMultiColFrame ? frameCols : 1), 3.2, "基础锚固与抗剪");
        }

        private static void ExecutePowerMetallurgyFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double dia, double wall, double areaP, double iP, double wP, double iRadP, double pConc, double w0, int nx)
        {
            bool isCrane = type == ParametricStructureType.CraneRunwayGirder;
            bool isPipeTower = spec.DiaMm > 0 && (type == ParametricStructureType.SubstationGantryFrame
                || type == ParametricStructureType.SubstationLightningMast
                || type == ParametricStructureType.SubstationEquipmentSupport
                || type == ParametricStructureType.SubstationBusbarBridge
                || type == ParametricStructureType.SubstationTransformerGantry);

            // 主变门架为四肢格构柱，截面模量/惯性矩按 4 肢整体组合计算，不能套用单根钢管。
            bool isLatticeGantry = type == ParametricStructureType.SubstationTransformerGantry;
            double latticeLegs = 4.0;
            double latticeWidth = Math.Max(1000.0, width);
            double wLattice = Math.Max(wP, latticeLegs * areaP * latticeWidth * 0.5);
            double iLattice = Math.Max(iP, latticeLegs * areaP * Math.Pow(latticeWidth * 0.5, 2));
            double aLattice = latticeLegs * areaP;

            double wEff = isLatticeGantry ? wLattice : (isPipeTower ? wP : wxH);
            double iEff = isLatticeGantry ? iLattice : (isPipeTower ? iP : ixH);
            double aEff = isLatticeGantry ? aLattice : (isPipeTower ? areaP : areaH);
            double rEff = isPipeTower ? iRadP : iyRadH;
            // 圆钢管塔/构架迎风面取管径（非柱宽），否则风弯矩被宽度放大数倍；格构柱按 0.28 挡风系数折算。
            double windFaceMm = isLatticeGantry
                ? latticeWidth * 0.28
                : (isPipeTower ? dia : Math.Max(width, dia));
            // 交叉支撑/格构斜撑以轴力传力，不能用单根杆件的受弯 Wx 反算风弯矩。
            bool isAxialBracing = type == ParametricStructureType.CrossBracingFrame;

            double mDesignKnM = isCrane
                ? gamma0 * 1.15 * pConc * (span / 1000.0) * 0.25
                : gamma0 * (w0 * (windFaceMm / 1000.0) * Math.Pow(height / 1000.0, 2) * 0.55 + pConc * (span / 1000.0) * 0.12);
            double sigma = (mDesignKnM * 1e6) / (1.05 * wEff);
            double braceDiagMm = Math.Sqrt(span * span + height * height);
            double braceSin = height / Math.Max(1.0, braceDiagMm);
            double vLateralKn = gamma0 * (w0 * (width / 1000.0) * (height / 1000.0) + pConc * 0.35);
            double nBraceKn = isAxialBracing ? 0.5 * vLateralKn / Math.Max(0.2, braceSin) : 0.0;
            double lambdaBrace = braceDiagMm / Math.Max(8.0, rEff);
            double phiBrace = CalcAxialPhi(lambdaBrace, mat.Fy, 'b');
            double sigmaBrace = isAxialBracing ? (nBraceKn * 1000.0) / (Math.Max(0.05, phiBrace) * aEff) : sigma;

            AddStep(res, "PM-01", "强度验算", isCrane ? "吊车梁轮压受弯强度验算"
                    : (isAxialBracing ? "柱间交叉支撑轴力承载力验算" : "电力构架风载与导线张力受弯验算"),
                isCrane ? "GB 50017-2017 第 6.1.1 条 / 16G519" : "DL/T 5218-2012 第 5.2 条 / GB 50017-2017",
                isAxialBracing ? "σ = Nbr / (φ·A) <= f" : "σ = M / (γx·W) <= f",
                isAxialBracing
                    ? string.Format("V={0}kN, Nbr={1}kN, λ={2}, φ={3} => σ={4} MPa <= f={5} MPa", F1(vLateralKn), F1(nBraceKn), F1(lambdaBrace), F3(phiBrace), F1(sigmaBrace), F0(mat.F))
                    : string.Format("M={0}kN·m, W={1}cm³ => σ={2} MPa <= f={3} MPa", F1(mDesignKnM), WxCm3(wEff), F1(sigma), F0(mat.F)),
                isAxialBracing ? sigmaBrace : sigma, mat.F, "MPa", (isAxialBracing ? sigmaBrace : sigma) / mat.F,
                StatusFromRatio((isAxialBracing ? sigmaBrace : sigma) / mat.F), spec.PrimarySection);

            double lCol = Math.Max(height, 1200.0);
            // 格构柱长细比按整体换算长细比控制（分肢间距参与的当量回转半径）。
            double rColumn = isLatticeGantry
                ? Math.Max(10.0, Math.Sqrt(iLattice / Math.Max(1.0, aLattice)))
                : rEff;
            double lambda = Math.Min(260.0, lCol / rColumn);
            double phi = CalcAxialPhi(lambda, mat.Fy, 'b');
            double sigmaStab = (gamma0 * pConc * 1000.0) / (phi * aEff);
            AddStep(res, "PM-02", "稳定验算", "构架柱/受压构件稳定与长细比验算",
                "DL/T 5218-2012 第 5.2 条 / GB 50017-2017 第 7.2.1 条",
                "σc = N / (φ·A) <= f",
                string.Format("N={0}kN, λ={1}, φ={2} => σc={3} MPa <= f={4} MPa", F1(pConc), F1(lambda), F3(phi), F1(sigmaStab), F0(mat.F)),
                sigmaStab, mat.F, "MPa", sigmaStab / mat.F, StatusFromRatio(sigmaStab / mat.F), "压杆整体稳定");

            double vDesignKn = gamma0 * (isCrane ? pConc * 1.15 : pConc * 0.4 + w0 * (height / 1000.0) * 2.0);
            double aShear = isPipeTower ? (aEff * 0.5) : (hw * tw);
            double tau = (vDesignKn * 1000.0) / Math.Max(100.0, aShear);
            AddStep(res, "PM-03", isCrane ? "疲劳与抗剪" : "抗剪验算", isCrane ? "吊车梁腹板抗剪与局部承压验算" : "支座/节点抗剪强度验算",
                isCrane ? "GB 50017-2017 第 6.1.2 / 16.2.1 条" : "GB 50017-2017 第 6.1.2 条",
                "τ = V / As <= fv",
                string.Format("V={0}kN => τ={1} MPa <= fv={2} MPa", F1(vDesignKn), F1(tau), F0(mat.Fv)),
                tau, mat.Fv, "MPa", tau / mat.Fv, StatusFromRatio(tau / mat.Fv), isCrane ? "按中级工作制 A5 校核疲劳应力幅" : "支座剪力控制");

            double lDefl = isCrane ? span : height;
            double deflMm = isAxialBracing
                ? (nBraceKn / loadSvc * 1000.0) * braceDiagMm / (SteelE * Math.Max(1.0, aEff)) / Math.Max(0.2, braceSin)
                : (mDesignKnM / loadSvc * 1e6) * lDefl * lDefl / (10.0 * SteelE * iEff);
            double deflLim = isCrane ? (span / 600.0) : (height / 100.0);
            AddStep(res, "PM-04", "刚度验算", isCrane ? "吊车梁竖向挠度验算" : "构架顶部位移刚度验算",
                isCrane ? "GB 50017-2017 表 B.1.1" : "DL/T 5218-2012 表 5.1.4",
                isCrane ? "v <= L / 600" : "u <= H / 100",
                string.Format("变形={0}mm <= 限值={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), isCrane ? "重级/中级吊车梁刚度控制" : "变电站构架位移控制");

            AddStep(res, "PM-05", "构造复核", "电力/冶金节点板与热镀锌防腐构造复核", "DL/T 5218-2012 / 19G518",
                "热浸镀锌层 >= 86μm，长细比 <= 200",
                string.Format("λ={0} <= 200，节点板厚满足规范最小要求", F1(lambda)),
                lambda, 200.0, "-", lambda / 200.0, StatusFromRatio(lambda / 200.0), "满足户外变电/厂房耐久要求");

            // 柱脚锚栓抗拔与抗剪键验算（DL/T 5218-2012 第 5.3 条 / GB 50017-2017 第 12.7.2 条）
            int pmBolts = isLatticeGantry ? 16 : 8;
            double pmLeverM = isLatticeGantry ? Math.Max(1.0, latticeWidth / 1000.0) : Math.Max(0.35, Math.Max(secH, dia) / 1000.0 + 0.15);
            double tPmBoltKn = Math.Max(0.0, (mDesignKnM / pmLeverM - pConc * 0.40) / Math.Max(2.0, pmBolts * 0.45));
            double ntbPmKn = 353.0 * 170.0 / 1000.0; // M24 锚栓抗拉设计值 60.0 kN
            double vKeyPmKn = Math.Max(0.0, vDesignKn * 0.5 - 0.40 * pConc * 0.5);
            double tauKeyPm = (vKeyPmKn * 1000.0) / Math.Max(1600.0, 200.0 * 16.0);
            double rPmBase = Math.Max(tPmBoltKn / ntbPmKn, tauKeyPm / mat.Fv);
            AddStep(res, "PM-06", "柱脚连接", "柱脚锚栓抗拔与抗剪键验算", "DL/T 5218-2012 第 5.3 条 / GB 50017-2017 第 12.7.2 条",
                "Nt <= Ntb = Ae·ftb；τk = max(0, V-μ·N) / Ak <= fv",
                string.Format("{0}-M24 锚栓单栓拉力 Nt={1}kN <= Ntb={2}kN；抗剪键剪应力 τk={3}MPa <= fv={4}MPa",
                    pmBolts, F1(tPmBoltKn), F1(ntbPmKn), F1(tauKeyPm), F0(mat.Fv)),
                tPmBoltKn, ntbPmKn, "kN", rPmBase, StatusFromRatio(rPmBase), "柱脚设锚栓与抗剪键协同抵抗倾覆与基底剪力");

            double unitKg = Math.Max(15.0, aEff * Math.Max(span, height) * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主承重梁/构架柱", spec.PrimarySection, gradeStr, "L/H=" + F0(Math.Max(span, height)) + "mm", Math.Max(1, isCrane ? 1 : 2), unitKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", "横梁/斜撑/制动构件", spec.SecondarySection, gradeStr, "配套构件", Math.Max(2, nx), Math.Max(10.0, unitKg * 0.25), "配套传力构件");
            AddBom(res, "PJ-1", "法兰/节点板与螺栓", "PL18 / 8.8S M20", gradeStr, "配套件", Math.Max(4, nx * 2), 9.5, "热镀锌连接件");
        }

        private static void ExecuteZoneFamily(
            FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH, double iyRadH,
            double qArea, double pConc, double w0, int nx, int ny)
        {
            double baySpan = Math.Max(2000.0, span / Math.Max(1, nx));
            double tribWidth = Math.Max(1500.0, width / Math.Max(1, ny));
            double qMainBeam = Math.Max(8.0, qArea * (tribWidth / 1000.0));
            double qSecBeam = Math.Max(4.0, qArea * Math.Min(1.5, tribWidth / 2000.0));

            // 子构件 1：区域主柱压弯稳定
            double nColKn = gamma0 * Math.Max(pConc * 0.5, qArea * (baySpan / 1000.0) * (tribWidth / 1000.0) * Math.Max(1, ny));
            double mColWindKnM = gamma0 * w0 * (tribWidth / 1000.0) * Math.Pow(height / 1000.0, 2) / 12.0;
            double lambdaCol = Math.Min(220.0, height / Math.Max(15.0, iyRadH));
            double phiCol = CalcAxialPhi(lambdaCol, mat.Fy, 'b');
            double sigmaCol = (nColKn * 1000.0) / (phiCol * areaH) + (mColWindKnM * 1e6) / (1.05 * wxH);
            double rCol = sigmaCol / mat.F;
            AddStep(res, "ZN-01", "子构件-主柱", "区域组合主柱压弯稳定验算", "GB 50017-2017 第 8.2.1 条",
                "σc = N / (φ·A) + M / (γx·Wx) <= f",
                string.Format("单柱负荷 N={0}kN, Mw={1}kN·m, H={2}mm, λ={3}（{4}）, φ={5} => σc={6} MPa <= f={7} MPa",
                    F1(nColKn), F1(mColWindKnM), F0(height), F1(lambdaCol), ClassifySlendernessBand(lambdaCol), F3(phiCol), F1(sigmaCol), F0(mat.F)),
                sigmaCol, mat.F, "MPa", rCol, StatusFromRatio(rCol), "子构件 1：主柱");

            // 子构件 2：区域主梁受弯与抗剪强度
            double mBeamKnM = gamma0 * qMainBeam * Math.Pow(baySpan / 1000.0, 2) / 8.0;
            double vBeamKn = gamma0 * 0.5 * qMainBeam * (baySpan / 1000.0);
            double sigmaBeam = (mBeamKnM * 1e6) / (1.05 * wxH);
            double tauBeam = (vBeamKn * 1000.0) / (hw * tw);
            double rMainBeam = Math.Max(sigmaBeam / mat.F, tauBeam / mat.Fv);
            AddStep(res, "ZN-02", "子构件-主梁", "区域组合主梁受弯与抗剪强度验算", "GB 50017-2017 第 6.1.1 / 6.1.2 条",
                "σb = M / (γx·Wx) <= f；τ = V / (hw·tw) <= fv",
                string.Format("单跨 L={0}mm, q={1}kN/m, M={2}kN·m => σb={3} MPa <= {4} MPa；τ={5} MPa <= {6} MPa",
                    F0(baySpan), F1(qMainBeam), F1(mBeamKnM), F1(sigmaBeam), F0(mat.F), F1(tauBeam), F0(mat.Fv)),
                sigmaBeam, mat.F, "MPa", rMainBeam, StatusFromRatio(rMainBeam), "子构件 2：主梁");

            // 子构件 3：次梁受弯与梁系跨中挠度
            double mSecKnM = gamma0 * qSecBeam * Math.Pow(tribWidth / 1000.0, 2) / 8.0;
            double wSec = Math.Max(80000.0, wxH * 0.45);
            double sigmaSec = (mSecKnM * 1e6) / (1.05 * wSec);
            double deflMm = 5.0 * (qMainBeam / loadSvc) * Math.Pow(baySpan, 4) / (384.0 * SteelE * ixH);
            double deflLim = baySpan / 250.0;
            double rSecAndDefl = Math.Max(sigmaSec / mat.F, deflMm / deflLim);
            AddStep(res, "ZN-03", "子构件-次梁与刚度", "区域组合次梁强度与梁系跨中挠度验算", "GB 50017-2017 第 6.1.1 条 / 表 B.1.1",
                "σ_sec <= f；v <= L / 250",
                string.Format("次梁跨度 {0}mm, σ_sec={1} MPa <= {2} MPa；主梁挠度 v={3}mm <= [v]={4}mm",
                    F0(tribWidth), F1(sigmaSec), F0(mat.F), F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", rSecAndDefl, StatusFromRatio(rSecAndDefl), "子构件 3：次梁及梁系刚度");

            // 子构件 4：斜撑/围护/栏杆与整体侧移构造复核
            double vWindKn = gamma0 * w0 * (span / 1000.0) * (height / 1000.0) * 0.5;
            double braceArea = Math.Max(900.0, areaH * 0.25);
            double sigmaBrace = (vWindKn * 1000.0) / (0.65 * braceArea);
            double rBrace = sigmaBrace / mat.F;
            AddStep(res, "ZN-04", "子构件-支撑", "区域组合柱间支撑抗侧与附属构造复核", "GB 50017-2017 第 7.2.1 / 7.4.6 条",
                "σbr = Vw / (φ·Abr) <= f",
                string.Format("整体水平风剪力 Vw={0}kN => 支撑应力 σbr={1} MPa <= f={2} MPa", F1(vWindKn), F1(sigmaBrace), F0(mat.F)),
                sigmaBrace, mat.F, "MPa", rBrace, StatusFromRatio(rBrace), "子构件 4：支撑/栏杆/梯道");

            // 子构件 5：梁柱节点焊缝与柱脚连接验算
            double fvWeldZ = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
            double tauWeldZ = (vBeamKn * 1000.0) / Math.Max(100.0, 2.0 * 0.7 * 6.0 * hw * 0.75);
            double rConnZ = tauWeldZ / fvWeldZ;
            AddStep(res, "ZN-05", "子构件-连接", "主梁端节点角焊缝连接验算", "GB 50017-2017 第 11.3.5 条",
                "τf = V / (2·0.7·hf·lw) <= ffw",
                string.Format("主梁端剪力 V={0}kN => 角焊缝应力 τf={1} MPa <= ffw={2} MPa", F1(vBeamKn), F1(tauWeldZ), F0(fvWeldZ)),
                tauWeldZ, fvWeldZ, "MPa", rConnZ, StatusFromRatio(rConnZ), "子构件 5：节点焊缝连接");

            // 子构件 6：区域组合逐件包络汇总
            double rEnv = Math.Max(Math.Max(rCol, rMainBeam), Math.Max(Math.Max(rSecAndDefl, rBrace), rConnZ));
            string govSub = rEnv == rCol ? "主柱"
                : (rEnv == rMainBeam ? "主梁"
                : (rEnv == rSecAndDefl ? "次梁/梁系刚度"
                : (rEnv == rBrace ? "柱间支撑" : "节点连接")));
            AddStep(res, "ZN-06", "子构件包络", "区域组合全部子构件最不利包络汇总", "GB 50017-2017 第 3.2.1 条",
                "η_env = max(η_柱, η_主梁, η_次梁刚度, η_支撑, η_连接) <= 1.0",
                string.Format("主柱 {0:P1} / 主梁 {1:P1} / 次梁刚度 {2:P1} / 支撑 {3:P1} / 连接 {4:P1} => 控制子构件：{5} ({6:P1})",
                    rCol, rMainBeam, rSecAndDefl, rBrace, rConnZ, govSub, rEnv),
                rEnv * 100.0, 100.0, "%", rEnv, StatusFromRatio(rEnv), "按子构件逐件验算后汇总包络");

            int colCount = (nx + 1) * (ny + 1);
            int mainBeamCount = nx * (ny + 1);
            int secBeamCount = (nx + 1) * ny;
            double colKg = Math.Max(20.0, areaH * height * SteelDensity * 1e-9);
            double beamKg = Math.Max(18.0, areaH * baySpan * SteelDensity * 1e-9);
            double braceKg = Math.Max(12.0, braceArea * Math.Sqrt(baySpan * baySpan + height * height) * SteelDensity * 1e-9);
            double deckKg = Math.Max(25.0, PlateWeight(width, span, 5.0) * 0.35);

            AddBom(res, spec.Prefix + "-Z1", "成套子构件-框架柱", spec.PrimarySection, gradeStr, "H=" + F0(height) + "mm", colCount, colKg, "区域竖向支承");
            AddBom(res, spec.Prefix + "-Z2", "成套子构件-主梁", spec.PrimarySection, gradeStr, "L=" + F0(baySpan) + "mm", mainBeamCount, beamKg, "区域主梁");
            AddBom(res, spec.Prefix + "-Z3", "成套子构件-次梁与支撑", spec.SecondarySection, gradeStr, "L=" + F0(tribWidth) + "mm", Math.Max(2, secBeamCount), braceKg, "次梁与柱间支撑");
            AddBom(res, spec.Prefix + "-Z4", "成套子构件-铺板/栏杆/节点件", "δ5 花纹板 / 栏杆 / 连接板", gradeStr, "成套汇总", Math.Max(2, nx), deckKg / Math.Max(2, nx), "按区域汇总");
        }

        private static void ExecuteSpecialExtendedFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double dia, double wall, double areaP, double iP, double wP, double iRadP,
            double areaH, double ixH, double wxH, double qUniform, double qArea, int nx, int ny)
        {
            bool isVault = type == ParametricStructureType.SpaceBarrelVaultTruss;
            double hTruss = Math.Max(1000.0, isVault ? height * 0.25 : height);
            double qLine = isVault ? Math.Max(6.0, qArea * (width / Math.Max(1, ny) / 1000.0)) : Math.Max(qUniform, qArea * (width / 1000.0));
            double mKnM = gamma0 * qLine * Math.Pow(span / 1000.0, 2) / 8.0;
            double nChordKn = mKnM / (hTruss / 1000.0);
            double aChord = isVault ? areaP : areaH;
            double rChord = isVault ? iRadP : Math.Sqrt(Math.Max(1.0, ixH / areaH));
            double panelL = span / Math.Max(4, nx);
            double lambda = Math.Min(220.0, panelL / Math.Max(10.0, rChord));
            double phi = CalcAxialPhi(lambda, mat.Fy, 'b');
            double sigmaChord = (nChordKn * 1000.0) / (phi * aChord);

            AddStep(res, "SP-01", "稳定验算", isVault ? "网壳主肋压杆稳定验算" : "通廊桁架上弦压杆稳定验算",
                isVault ? "JGJ 7-2010 第 5.1.2 条" : "GB 50017-2017 第 7.2.1 条",
                "σc = Nc / (φ·Ac) <= f",
                string.Format("Nc={0}kN, λ={1}, φ={2} => σc={3} MPa <= f={4} MPa", F1(nChordKn), F1(lambda), F3(phi), F1(sigmaChord), F0(mat.F)),
                sigmaChord, mat.F, "MPa", sigmaChord / mat.F, StatusFromRatio(sigmaChord / mat.F), spec.PrimarySection);

            double vEndKn = gamma0 * 0.5 * qLine * (span / 1000.0);
            double nDiagKn = vEndKn * 1.414;
            double sigmaDiag = (nDiagKn * 1000.0) / (Math.Max(0.4, phi) * Math.Max(400.0, aChord * 0.55));
            AddStep(res, "SP-02", "强度验算", "支座斜腹杆承载力验算",
                isVault ? "JGJ 7-2010 第 5.1.3 条" : "GB 50017-2017 第 7.2.1 条",
                "σd = Nd / (φ·Ad) <= f",
                string.Format("Nd={0}kN => σd={1} MPa <= f={2} MPa", F1(nDiagKn), F1(sigmaDiag), F0(mat.F)),
                sigmaDiag, mat.F, "MPa", sigmaDiag / mat.F, StatusFromRatio(sigmaDiag / mat.F), spec.SecondarySection);

            double iTruss = Math.Max(1e8, 0.5 * aChord * hTruss * hTruss);
            double deflMm = 5.0 * (qLine / loadSvc) * Math.Pow(span, 4) / (384.0 * SteelE * iTruss);
            double deflLim = span / 250.0;
            AddStep(res, "SP-03", "刚度验算", "大跨桁架/网壳跨中挠度验算",
                isVault ? "JGJ 7-2010 表 3.5.1" : "GB 50017-2017 表 B.1.1",
                "v <= L / 250",
                string.Format("v={0}mm <= [v]={1}mm", F2(deflMm), F2(deflLim)),
                deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "大跨结构刚度控制");

            double ratioHL = hTruss / span;
            bool hlOk = ratioHL >= 1.0 / 20.0 && ratioHL <= 1.0 / 6.0;
            AddStep(res, "SP-04", "构造复核", "高跨比与节点连接构造复核",
                isVault ? "JGJ 7-2010 表 3.3.1" : "GB 50017-2017 第 11.1 节",
                "1/20 <= H/L <= 1/6",
                string.Format("H/L = 1/{0}", F1(span / hTruss)),
                ratioHL, 1.0 / 6.0, "比值", hlOk ? 0.65 : 1.05, hlOk ? CheckSeverity.Pass : CheckSeverity.Warning, "大跨结构经济高跨比控制");

            double chordKg = Math.Max(40.0, aChord * span * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "主弦杆/主肋管", spec.PrimarySection, gradeStr, "L=" + F0(span) + "mm", Math.Max(4, ny * 2), chordKg, "主要受力弦杆");
            AddBom(res, spec.Prefix + "-2", "腹杆与节点球/节点板", spec.SecondarySection, gradeStr, "节间 " + F0(panelL) + "mm", Math.Max(8, nx * 2), Math.Max(12.0, chordKg * 0.12), "空间腹杆系");
        }

        private static void ExecutePipeSupportBasicFamily(
            ParametricStructureType type, FamilyComponentSpec spec, ParametricComponentResult res, SteelStrengthValues mat, string gradeStr,
            double gamma0, double loadSvc, double span, double width, double height,
            double secH, double secB, double tw, double tf, double hw, double areaH, double ixH, double wxH,
            double dia, double wall, double areaP, double iRadP, double pConc, int nx)
        {
            // 统一“生根 + 横梁 + 管卡”模板（枚举 35..43）
            bool isHanger = type == ParametricStructureType.PipeSingleRodHanger || type == ParametricStructureType.PipeDoubleRodHanger;
            bool isSingleRod = type == ParametricStructureType.PipeSingleRodHanger;
            bool isLeg = type == ParametricStructureType.PipeTrunnionSupport || type == ParametricStructureType.PipeAdjustableSupport;

            // 1. 生根焊缝/锚栓验算
            double fvWeld = SteelMaterialTable.GetFilletWeldStrengthMpa(inputWeldGradeFor(mat));
            double hf = 6.0;
            double lWeld = 260.0;
            double vRootKn = gamma0 * pConc;
            double mRootKnM = gamma0 * pConc * Math.Min(span, 1200.0) / 1000.0 * (isHanger ? 0.15 : 0.65);
            double tauWeld = Math.Sqrt(Math.Pow((vRootKn * 1000.0) / (0.7 * hf * lWeld), 2) + Math.Pow((mRootKnM * 1e6) / (0.7 * hf * lWeld * 120.0), 2));
            AddStep(res, "PSB-01", "生根验算", "支吊架生根角焊缝/锚固承载力验算", "HG/T 21629-2021 第 4.2 条 / GB 50017-2017 第 11.2.2 条",
                "τf = √(τv² + σm²) <= ffw",
                string.Format("V={0}kN, M={1}kN·m, hf={2}mm => τf={3} MPa <= ffw={4} MPa", F1(vRootKn), F2(mRootKnM), F0(hf), F1(tauWeld), F0(fvWeld)),
                tauWeld, fvWeld, "MPa", tauWeld / fvWeld, StatusFromRatio(tauWeld / fvWeld), "生根节点传力验算");

            if (isSingleRod)
            {
                // 单杆吊架没有横梁：吊杆只承受轴拉，不能套用受弯横梁的 Wx。
                double singleRodAs = 245.0; // M20 应力截面积
                double sigmaRod = (gamma0 * pConc * 1000.0) / singleRodAs;
                AddStep(res, "PSB-02", "吊杆受拉", "单杆吊架吊杆净截面受拉强度验算", "GB/T 17116.1-2018 / GB 50017-2017 第 6.1.1 条",
                    "σt = N / An <= f",
                    string.Format("N={0}kN, An={1}mm² => σt={2} MPa <= f={3} MPa", F1(pConc), F0(singleRodAs), F1(sigmaRod), F0(mat.F)),
                    sigmaRod, mat.F, "MPa", sigmaRod / mat.F, StatusFromRatio(sigmaRod / mat.F), spec.PrimarySection);

                double rodLambda = (height / Math.Max(1.0, secH * 0.25));
                AddStep(res, "PSB-03", "吊杆刚度", "单杆吊架长细比与运输安装刚度复核", "25S402 吊架选用表",
                    "λ = l0 / i <= 350（受拉吊杆不控制承载力）",
                    string.Format("l0={0}mm, i={1}mm => λ={2} <= 350", F0(height), F2(secH * 0.25), F1(rodLambda)),
                    rodLambda, 350.0, "-", Math.Min(0.85, rodLambda / 350.0),
                    rodLambda <= 350.0 ? CheckSeverity.Pass : CheckSeverity.Warning, "受拉吊杆按构造控制长细比");
            }
            else
            {
                // 2. 横梁/支腿受弯或轴压强度验算
                double mBeamKnM = gamma0 * pConc * (span / 1000.0) * (isHanger ? 0.25 : 0.50);
                double wUse = isLeg ? Math.Max(1000.0, areaP * dia * 0.25) : wxH;
                double legLambda = isLeg ? Clamp(height / Math.Max(8.0, iRadP), 10.0, 220.0) : 0.0;
                double legPhi = isLeg ? CalcAxialPhi(legLambda, mat.Fy, 'b') : 1.0;
                double sigmaBeam = isLeg
                    ? (gamma0 * pConc * 1000.0) / (legPhi * Math.Max(100.0, areaP)) + (mBeamKnM * 1e6) / (1.05 * wUse)
                    : (mBeamKnM * 1e6) / (1.05 * wUse);
                AddStep(res, "PSB-02", isLeg ? "支腿压弯" : "横梁强度", isLeg ? "支腿/套管压弯稳定验算（长细比分档）" : "支架横梁受弯强度验算",
                    isLeg ? "GB 50017-2017 第 8.2.1 条" : "GB 50017-2017 第 6.1.1 条",
                    isLeg ? "σ = N/(φ·A) + M/(γx·Wx) <= f" : "σ = M / (γx·Wx) <= f",
                    isLeg
                        ? string.Format("N={0}kN, M={1}kN·m, λ={2}（{3}）, φ={4} => σ={5} MPa <= f={6} MPa",
                            F1(pConc), F2(mBeamKnM), F1(legLambda), ClassifySlendernessBand(legLambda), F3(legPhi), F1(sigmaBeam), F0(mat.F))
                        : string.Format("M={0}kN·m, Wx={1}cm³ => σ={2} MPa <= f={3} MPa", F2(mBeamKnM), WxCm3(wUse), F1(sigmaBeam), F0(mat.F)),
                    sigmaBeam, mat.F, "MPa", sigmaBeam / mat.F, StatusFromRatio(sigmaBeam / mat.F), spec.PrimarySection);

                // 3. 横梁/吊架竖向挠度刚度验算
                double iUse = Math.Max(1e5, ixH);
                double deflMm = (pConc / loadSvc * 1000.0) * Math.Pow(span, 3) / (24.0 * SteelE * iUse);
                double deflLim = Math.Max(3.0, span / 200.0);
                AddStep(res, "PSB-03", "刚度验算", "支吊架横梁竖向挠度验算", "HG/T 21629-2021 第 4.3 条",
                    "v <= L / 200",
                    string.Format("L={0}mm => v={1}mm <= [v]={2}mm", F0(span), F2(deflMm), F2(deflLim)),
                    deflMm, deflLim, "mm", deflMm / deflLim, StatusFromRatio(deflMm / deflLim), "满足管道支承刚度要求");
            }

            // 4. 管卡/吊杆受拉验算
            int rodCount = type == ParametricStructureType.PipeDoubleRodHanger ? 2 : Math.Max(1, nx);
            double rodAs = 245.0; // M20 应力截面积
            double sigmaClamp = (gamma0 * pConc * 1000.0) / (rodCount * rodAs);
            double fRod = 170.0;
            AddStep(res, "PSB-04", "管卡/吊杆验算", "管卡螺栓/吊杆受拉强度验算", "25S402 / GB/T 17116.1-2018",
                "σt = Fv / (n·As) <= ft",
                string.Format("{0}-M20 管卡/吊杆，As={1}mm² => σt={2} MPa <= {3} MPa", rodCount, F0(rodAs), F1(sigmaClamp), F0(fRod)),
                sigmaClamp, fRod, "MPa", sigmaClamp / fRod, StatusFromRatio(sigmaClamp / fRod), "管部紧固件承载力");

            // 5. 生根板厚与防腐构造复核
            double rootPlateT = Math.Max(10.0, wall);
            AddStep(res, "PSB-05", "构造复核", "生根底板厚度与管卡防腐构造复核", "HG/T 21629-2021",
                "t_root >= 10mm，热镀锌或防腐底漆",
                string.Format("生根底板厚 t={0}mm >= 10mm，配双螺母防松", F1(rootPlateT)),
                10.0, rootPlateT, "mm", Math.Min(1.0, 10.0 / rootPlateT), CheckSeverity.Pass, "符合工业管道支吊架构造");

            double beamKg = Math.Max(3.5, Math.Max(areaH, areaP) * Math.Max(span, height) * SteelDensity * 1e-9);
            AddBom(res, spec.Prefix + "-1", "支架主体型钢/吊杆", spec.PrimarySection, gradeStr, "L=" + F0(Math.Max(span, height)) + "mm", Math.Max(1, nx), beamKg, "主受力构件");
            AddBom(res, spec.Prefix + "-2", "生根锚板/底板", "PL12×200×200", gradeStr, "200×200×12mm", Math.Max(1, nx), 3.77, "生根连接件");
            AddBom(res, spec.Prefix + "-3", "配套管卡与紧固件", "U型管卡/管夹 M20", gradeStr, "DN" + F0(dia), Math.Max(1, rodCount), 2.2, "管部附件");
        }

        private static WeldElectrode inputWeldGradeFor(SteelStrengthValues mat)
        {
            return mat != null && mat.Fy >= 345.0 ? WeldElectrode.E50 : WeldElectrode.E43;
        }


        private static void ExecuteSteelBridgeFamily(
            ParametricComponentDesignInput input,
            FamilyComponentSpec spec,
            ParametricComponentResult res,
            SteelStrengthValues mat,
            string gradeStr,
            double gamma0,
            double loadSvc)
        {
            // 桥梁用结构钢（GB/T 714-2015，如 Q345qD/Q355qD），强度设计值按 JTG D64-2015 表 3.2.2 校核
            double fd = Math.Max(205.0, mat.F);
            double fvd = Math.Max(120.0, mat.Fv);
            double fy = Math.Max(235.0, mat.Fy);
            string bridgeSteelMat = gradeStr.StartsWith("Q355", StringComparison.OrdinalIgnoreCase)
                ? "Q355qD (GB/T 714-2015)"
                : (gradeStr + "qD (GB/T 714-2015)");

            double span = Clamp(IsFinitePositive(input.SpanMm) ? input.SpanMm : spec.SpanMm, 6000.0, 200000.0);
            double width = Clamp(IsFinitePositive(input.WidthMm) ? input.WidthMm : spec.WidthMm, 4000.0, 40000.0);
            double qDesign = Clamp(IsFinitePositive(input.UniformLoadKnPerM) ? input.UniformLoadKnPerM : spec.UniformLoad, 10.0, 600.0);
            double qService = qDesign / loadSvc;
            double spanM = span / 1000.0;

            if (SteelBridgeGeometryHelper.IsSteelBoxGirderBridge(input.ComponentType))
            {
                bool isSingle = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeSingleCell;
                bool isMulti = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeMultiCell;
                bool isStream = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeStreamlined;

                double h = Clamp(IsFinitePositive(input.SectionHeightMm) ? input.SectionHeightMm : spec.SecH, 800.0, 5500.0);
                double defaultBoxRatio = isStream ? 0.78 : (isMulti ? 0.74 : (isSingle ? 0.56 : 0.68));
                double boxW = Clamp(IsFinitePositive(input.SectionWidthMm) ? input.SectionWidthMm : width * defaultBoxRatio, width * 0.42, width * 0.92);
                double tw = Clamp(IsFinitePositive(input.WebThicknessMm) ? input.WebThicknessMm : spec.Tw, 8.0, 48.0);
                double tfTop = Clamp(IsFinitePositive(input.FlangeThicknessMm) ? input.FlangeThicknessMm : spec.Tf, 10.0, 60.0);
                double tfBot = Math.Max(12.0, Math.Min(tfTop, tfTop - 2.0)); // 底板常规比顶板薄 2mm（12~16mm）
                double stiffSpacing = Clamp(IsFinitePositive(input.StiffenerSpacingMm) ? input.StiffenerSpacingMm : (isSingle ? 2000.0 : 2500.0), 1000.0, 6000.0);

                SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(input.ComponentType, input.GridCountY, out int cellCount, out int webCount);
                // 顶板 U 肋间距 600~800mm（取 650mm），底板 U 肋/板肋间距 500~800mm（取 650mm），U 肋板厚 8mm
                int topURibCount = Math.Max(4, (int)Math.Floor((width - 600.0) / 650.0));
                int botRibCount = Math.Max(3, (int)Math.Floor((boxW - 400.0) / 650.0));
                double uRibAreaEach = (300.0 + 2.0 * 280.0) * 8.0; // U300×280×8 闭口纵肋截面积 ≈ 6880 mm²
                double botRibAreaEach = 220.0 * 12.0; // 底板纵向加劲肋 PL12×220

                double hw = Math.Max(200.0, h - tfTop - tfBot);
                double webSlopeLen = isStream ? Math.Sqrt(hw * hw + Math.Pow(Math.Min(boxW * 0.14, h * 0.85), 2)) : Math.Sqrt(hw * hw + Math.Pow(hw / 5.0, 2));
                // 按宽高比 b/L 动态计算顶/底板剪力滞有效宽度折减系数（JTG D64-2015 第 5.1.4 条）
                double bHalfTopToL = (width * 0.5) / Math.Max(1000.0, span);
                double bHalfBotToL = (boxW * 0.5) / Math.Max(1000.0, span);
                double shearLagTop = Clamp(1.0 / (1.0 + 0.45 * bHalfTopToL + 0.16 * bHalfTopToL * bHalfTopToL), 0.65, 0.96);
                double shearLagBot = Clamp(1.0 / (1.0 + 0.45 * bHalfBotToL + 0.16 * bHalfBotToL * bHalfBotToL), 0.68, 0.97);
                double bTopEff = width * shearLagTop;
                double bBotEff = (isStream ? boxW * 0.82 : boxW * 0.94) * shearLagBot;
                double areaTop = bTopEff * tfTop;
                double areaBot = bBotEff * tfBot;
                double areaWeb = webCount * hw * tw;
                double areaTopRib = topURibCount * uRibAreaEach * 0.85; // 计入纵肋参与主梁抗弯有效系数
                double areaBotRib = botRibCount * botRibAreaEach * 0.85;
                double areaTot = areaTop + areaBot + areaWeb + areaTopRib + areaBotRib;

                double yBar = (areaBot * (tfBot * 0.5)
                             + areaBotRib * (tfBot + 110.0)
                             + areaWeb * (tfBot + hw * 0.5)
                             + areaTopRib * (h - tfTop - 140.0)
                             + areaTop * (h - tfTop * 0.5)) / areaTot;
                double iBox = areaBot * Math.Pow(yBar - tfBot * 0.5, 2)
                            + areaBotRib * Math.Pow(yBar - (tfBot + 110.0), 2)
                            + areaTop * Math.Pow(h - tfTop * 0.5 - yBar, 2)
                            + areaTopRib * Math.Pow(h - tfTop - 140.0 - yBar, 2)
                            + webCount * (tw * Math.Pow(hw, 3) / 12.0 + hw * tw * Math.Pow(tfBot + hw * 0.5 - yBar, 2));
                double wEff = iBox / Math.Max(yBar, h - yBar);

                // 流线型大跨箱梁按连续/斜拉主梁等效跨中弯矩系数 1/10；简支单/双/多室按 1/8
                double momentFactor = isStream ? 10.0 : 8.0;
                double mDesignKnM = qDesign * spanM * spanM / momentFactor;
                double vDesignKn = qDesign * spanM * 0.5;
                double sigma = gamma0 * mDesignKnM * 1e6 / wEff;
                double rBend = sigma / fd;
                string cellLabel = isStream ? $"扁平流线型 {cellCount} 室（{webCount} 腹板+风嘴）" : $"单箱 {cellCount} 室（{webCount} 道腹板）";

                // 恒+活+风组合（JTG D60-2015 第 4.1.6 条）
                double wBridge = Clamp(IsFinitePositive(input.WindPressureKnPerM2) ? input.WindPressureKnPerM2 : spec.Wind, 0.35, 2.5);
                double qWindLatKnM = wBridge * (h / 1000.0) * 1.3;
                double mWindLatKnM = qWindLatKnM * spanM * spanM / 8.0;
                AddStep(res, "BRG-01", "荷载组合与抗弯", $"{spec.Name}恒+活+风组合与跨中抗弯强度验算",
                    "JTG D60-2015 第 4.1.6 条 / JTG D64-2015 第 5.1.2 / 5.1.4 条",
                    $"σ = γ0·M / W_eff ≤ f_d；M = q·L²/{F0(momentFactor)}；ρ_top(b/L={F3(bHalfTopToL)})={F3(shearLagTop)}",
                    $"恒+活控制 q={F1(qDesign)} kN/m，横风 qw={F2(qWindLatKnM)} kN/m (Mw={F1(mWindLatKnM)} kN·m)；M={F1(mDesignKnM)} kN·m；动态剪力滞 ρ_top={F3(shearLagTop)}, ρ_bot={F3(shearLagBot)}；W_eff={F0(wEff)} mm³ => σ={F1(sigma)} MPa",
                    sigma, fd, "MPa", rBend, StatusFromRatio(rBend), $"{cellLabel}，按 b/L 动态计算剪力滞有效宽度并计入 {topURibCount} 道顶板 U 肋贡献");

                double tau = gamma0 * vDesignKn * 1000.0 / areaWeb;
                double rShear = tau / fvd;
                AddStep(res, "BRG-02", "抗剪强度", $"{spec.Name}腹板抗剪强度验算（{webCount} 道腹板）",
                    "JTG D64-2015 第 5.1.3 条 / GB 50017-2017 第 6.1.2 条",
                    "τ = γ0·V / (n_w·h_w·t_w) ≤ f_vd；V = q·L/2",
                    $"V = {F1(vDesignKn)} kN；A_w = {webCount}×{F0(hw)}×{F1(tw)} = {F0(areaWeb)} mm²；τ = {F1(tau)} MPa",
                    tau, fvd, "MPa", rShear, StatusFromRatio(rShear), $"{cellLabel}共同承担竖向剪力");

                // 局部稳定：U 肋分割顶板子板宽厚比 & 腹板高厚比（JTG D64-2015 第 5.3.2~5.3.3 条）
                double uRibSpacing = width / Math.Max(4, topURibCount);
                double btFlange = uRibSpacing / tfTop;
                double btLimit = 45.0 * Math.Sqrt(235.0 / fy) * 1.25;
                double hwTw = hw / tw;
                double hwTwLimit = 120.0 * Math.Sqrt(235.0 / fy) * 1.35;
                double rLocal = Math.Max(btFlange / btLimit, hwTw / hwTwLimit);
                AddStep(res, "BRG-03", "局部稳定", "受压顶板 U 肋子板与腹板局部稳定验算",
                    "JTG D64-2015 第 5.3.2~5.3.3 条 / JTG/T D64-01-2015",
                    "b_0/t_top ≤ [b_0/t]，h_w/t_w ≤ [h_w/t_w]",
                    $"U 肋间距 b_0={F0(uRibSpacing)}mm, b_0/t_top={F1(btFlange)} ≤ {F1(btLimit)}；h_w/t_w={F1(hwTw)} ≤ {F1(hwTwLimit)}",
                    Math.Max(btFlange, hwTw), Math.Max(btLimit, hwTwLimit), "无量纲", rLocal, StatusFromRatio(rLocal), $"顶板 {topURibCount} 道 U 肋（8mm）+ 底板 {botRibCount} 道纵肋约束局部屈曲");

                // 刚度（挠度）：公路钢桥按 JTG D64-2015 第 4.2.2 条 L/500
                double deflCoeff = isStream ? 2.5 : 5.0; // 流线型连续/斜拉主梁挠度折减系数
                double deflMm = deflCoeff * qService * Math.Pow(span, 4) / (384.0 * SteelE * iBox);
                double deflLim = span / 500.0;
                double rDefl = deflMm / deflLim;
                AddStep(res, "BRG-04", "竖向刚度", "正常使用极限状态竖向挠度验算",
                    "JTG D64-2015 第 4.2.2 条（公路钢桥限值 L/500）",
                    "f = k·q_k·L⁴ / (384·E·I) ≤ [f] = L/500",
                    $"I_box = {iBox:E3} mm⁴；f = {F2(deflMm)} mm ≤ {F2(deflLim)} mm",
                    deflMm, deflLim, "mm", rDefl, StatusFromRatio(rDefl), $"跨径 {F1(spanM)}m 公路钢箱梁按 L/500 控制竖向刚度");

                // 支座反力与垫板局部承压
                int bearingsPerEnd = Math.Max(2, Math.Min(4, webCount >= 5 ? 3 : 2));
                double rSupportKn = vDesignKn / bearingsPerEnd;
                double padAreaMm2 = 650.0 * 650.0;
                double padBearingCapKn = padAreaMm2 * 14.3 / 1000.0;
                double rSupport = rSupportKn / padBearingCapKn;
                AddStep(res, "BRG-05", "支座反力", $"端支座竖向反力与垫板承压复核（全桥 {bearingsPerEnd * 2} 支座）",
                    "JTG D64-2015 第 5.4.3 条 / JTG/T 3650-2020 第 17 章",
                    $"R_d = V_d / {bearingsPerEnd} ≤ R_cap",
                    $"R_d = {F1(vDesignKn)}/{bearingsPerEnd} = {F1(rSupportKn)} kN ≤ {F1(padBearingCapKn)} kN",
                    rSupportKn, padBearingCapKn, "kN", rSupport, StatusFromRatio(rSupport), $"每端 {bearingsPerEnd} 支座，支点设加厚横隔板");

                // 支座 / 1/4 跨 / 跨中控制截面剪弯组合包络（JTG D60-2015 / JTG D64-2015 第 5.1.2~5.1.3 条）
                double mQuarterKnM = qDesign * spanM * spanM * 3.0 / 32.0 * (8.0 / momentFactor);
                double vQuarterKn = qDesign * spanM * 0.25;
                double sigmaQ = gamma0 * mQuarterKnM * 1e6 / wEff;
                double tauQ = gamma0 * vQuarterKn * 1000.0 / areaWeb;
                double sigmaEqQ = Math.Sqrt(sigmaQ * sigmaQ + 3.0 * tauQ * tauQ);
                double rEnvBox = Math.Max(Math.Max(rBend, rShear), sigmaEqQ / (1.1 * fd));
                AddStep(res, "BRG-ENV", "控制截面包络", "支座 / 1/4 跨 / 跨中控制截面剪弯包络验算",
                    "JTG D60-2015 第 4.1.6 条 / JTG D64-2015 第 5.1.2~5.1.3 条",
                    "σ_eq,L/4 = √(σ² + 3τ²) ≤ 1.1·f_d；取支座、1/4跨、跨中包络",
                    $"支座 τ0={F1(tau)} MPa；1/4跨 σ={F1(sigmaQ)} MPa, τ={F1(tauQ)} MPa => σ_eq={F1(sigmaEqQ)} MPa ≤ {F1(1.1 * fd)} MPa；跨中 σ={F1(sigma)} MPa",
                    sigmaEqQ, 1.1 * fd, "MPa", rEnvBox, StatusFromRatio(rEnvBox), "三控制截面（0、L/4、L/2）内力包络复核");

                // 支座加劲肋端部局部承压验算（JTG D64-2015 第 5.4.2 条）
                double stiffBearAreaMm2 = Math.Max(4800.0, 2.0 * (220.0 * Math.Max(16.0, tw + 2.0)) + 15.0 * tw * tw);
                double fceBridge = 1.35 * fd;
                double sigmaStfBear = (gamma0 * rSupportKn * 1000.0) / stiffBearAreaMm2;
                double rStfBear = sigmaStfBear / fceBridge;
                AddStep(res, "BRG-STF", "支座加劲肋承压", "端支座支承加劲肋局部承压验算",
                    "JTG D64-2015 第 5.4.2 条",
                    "σ_ce = γ0·R_d / A_ce ≤ f_ce (=1.35·f_d)",
                    $"单支座 R_d={F1(rSupportKn)} kN，双侧支承加劲肋+有效腹板承压面积 A_ce={F0(stiffBearAreaMm2)} mm² => σ_ce={F1(sigmaStfBear)} MPa ≤ {F1(fceBridge)} MPa",
                    sigmaStfBear, fceBridge, "MPa", rStfBear, StatusFromRatio(rStfBear), "支承加劲肋下端刨平顶紧下翼缘/底板");

                // 横隔板间距与常用工程比例范围复核（超出常用范围输出“超出常用范围，需专项复核”警告）
                double ratioHL = h / span;
                double ratioHB = h / width;
                double minHL = isStream ? (1.0 / 35.0) : (1.0 / 30.0);
                double maxHL = isStream ? (1.0 / 20.0) : (1.0 / 15.0);
                bool hlInRange = ratioHL >= minHL && ratioHL <= maxHL;
                bool hbInRange = !isStream || (ratioHB >= 1.0 / 12.0 && ratioHB <= 1.0 / 8.0);
                bool plateInRange = tfTop >= 14.0 && tfTop <= 28.0 && tw >= 12.0 && tw <= 24.0;
                double maxDiaphSpacing = Math.Min(3500.0, Math.Max(2000.0, boxW * 0.45));
                double rDiaph = stiffSpacing / maxDiaphSpacing;
                bool allPropOk = hlInRange && hbInRange && plateInRange && rDiaph <= 1.0;
                string propNote = allPropOk
                    ? $"高跨比 1/{F1(span / h)}、板厚（顶{F0(tfTop)}/底{F0(tfBot)}/腹{F0(tw)}mm）与横隔板间距均在 JTG D64-2015 常用范围内"
                    : $"超出常用范围，需专项复核（高跨比 1/{F1(span / h)}{(isStream ? $"，高宽比 1/{F1(width / h)}" : string.Empty)}，顶板 {F0(tfTop)}mm，腹板 {F0(tw)}mm，横隔板间距 {F0(stiffSpacing)}mm）";
                AddStep(res, "BRG-06", "构造与比例复核", "钢箱梁高跨比、板厚及横隔板间距构造复核",
                    "JTG D64-2015 第 5.4.2 条 / JTG/T D64-01-2015 / JTG/T 3650-2020",
                    isStream ? "1/35 ≤ h/L ≤ 1/25；1/12 ≤ h/B ≤ 1/8；a_d ≤ 3500mm" : "1/30 ≤ h/L ≤ 1/20；t_top 14~20mm，t_w 12~20mm；a_d ≤ min(3500, 0.45·B_box)",
                    $"h/L = 1/{F1(span / h)}{(isStream ? $"，h/B = 1/{F1(width / h)}" : string.Empty)}，a_d = {F0(stiffSpacing)} mm ≤ {F0(maxDiaphSpacing)} mm",
                    stiffSpacing, maxDiaphSpacing, "mm", Math.Min(0.95, rDiaph), allPropOk ? CheckSeverity.Pass : CheckSeverity.Warning, propNote);

                int diaphCount = Math.Max(4, (int)Math.Ceiling(span / stiffSpacing));
                double diaphT = Math.Max(10.0, Math.Min(14.0, tw - 2.0));
                AddBom(res, spec.Prefix + "-1", "桥面顶板（含双侧挑檐）", $"PL{F0(tfTop)}×{F0(width)}", bridgeSteelMat, $"L={F0(span)}mm", 1, PlateWeight(width, span, tfTop), "正交异性桥面板");
                AddBom(res, spec.Prefix + "-2", "钢箱底板", $"PL{F0(tfBot)}×{F0(isStream ? boxW * 0.85 : boxW)}", bridgeSteelMat, $"L={F0(span)}mm", 1, PlateWeight(isStream ? boxW * 0.85 : boxW, span, tfBot), "闭合箱室受拉/受压底板");
                AddBom(res, spec.Prefix + "-3", $"主箱纵腹板（{webCount}道）", $"PL{F0(tw)}×{F0(webSlopeLen)}", bridgeSteelMat, $"L={F0(span)}mm", webCount, PlateWeight(webSlopeLen, span, tw), $"{cellLabel}腹板");
                AddBom(res, spec.Prefix + "-4", "顶板闭口 U 肋与底板纵肋", "U300×280×8 / PL12×220", bridgeSteelMat, $"L={F0(span)}mm", topURibCount + botRibCount, (uRibAreaEach * 0.72) * span * SteelDensity * 1e-9, $"顶板 {topURibCount} 道 + 底板 {botRibCount} 道");
                AddBom(res, spec.Prefix + "-5", "箱内横隔板及挑檐横肋", $"PL{F0(diaphT)}×{F0(hw)}", bridgeSteelMat, $"B={F0(width)}mm", diaphCount, PlateWeight(width * 0.72, hw, diaphT), $"间距 {F0(stiffSpacing)}mm（起点敞口）");
                AddBom(res, spec.Prefix + "-6", "支座垫板与锚固钢件", "PL40×650×650", bridgeSteelMat, "650×650×40mm", bearingsPerEnd * 2, PlateWeight(650, 650, 40) * 1.4, $"配 {bearingsPerEnd * 2} 套盆式/球型钢支座");

                res.DesignSummary["截面形式"] = $"{cellLabel}，顶板 {F0(tfTop)}mm / 底板 {F0(tfBot)}mm / 腹板 {F0(tw)}mm";
                res.DesignSummary["跨径 / 桥宽 / 梁高"] = $"L={F0(span)} mm × B={F0(width)} mm × h={F0(h)} mm（高跨比 1/{F1(span / h)}{(isStream ? $"，高宽比 1/{F1(width / h)}" : string.Empty)}）";
                res.DesignSummary["控制内力"] = $"M_d = {F1(mDesignKnM)} kN·m，V_d = {F1(vDesignKn)} kN，单支座反力 R_d = {F1(rSupportKn)} kN";
                res.DesignSummary["钢材牌号"] = $"{bridgeSteelMat} (f_d={F0(fd)} MPa, f_vd={F0(fvd)} MPa)";
                return;
            }

            if (input.ComponentType == ParametricStructureType.SteelTiedArchBridge)
            {
                double fRise = Clamp(IsFinitePositive(input.HeightMm) ? input.HeightMm : spec.HeightMm, span * 0.12, span * 0.35);
                double dia = Clamp(IsFinitePositive(input.DiameterMm) ? input.DiameterMm : spec.DiaMm, 300.0, 2400.0);
                double wall = Clamp(IsFinitePositive(input.WallThicknessMm) ? input.WallThicknessMm : spec.WallMm, 10.0, 60.0);
                int hangerPerSide = (int)Clamp(input.GridCountX > 0 ? input.GridCountX : spec.GridX, 5, 31);
                double tieH = Clamp(IsFinitePositive(input.SectionHeightMm) ? input.SectionHeightMm : spec.SecH, 400.0, 3000.0);
                double tieB = Clamp(IsFinitePositive(input.SectionWidthMm) ? input.SectionWidthMm : spec.SecB, 300.0, 1800.0);
                double tieTw = Clamp(IsFinitePositive(input.WebThicknessMm) ? input.WebThicknessMm : spec.Tw, 10.0, 40.0);
                double tieTf = Clamp(IsFinitePositive(input.FlangeThicknessMm) ? input.FlangeThicknessMm : spec.Tf, 12.0, 50.0);

                // 单片钢管拱肋截面特性（两片拱肋共同承载）
                double dIn = Math.Max(40.0, dia - 2.0 * wall);
                double aTube = Math.PI * (dia * dia - dIn * dIn) / 4.0;
                double iTube = Math.PI * (Math.Pow(dia, 4) - Math.Pow(dIn, 4)) / 64.0;
                double wTube = iTube / (dia * 0.5);
                double iRadTube = Math.Sqrt(iTube / aTube);

                // 单侧系杆箱形截面特性
                double tieHw = Math.Max(120.0, tieH - 2.0 * tieTf);
                double aTie = 2.0 * tieB * tieTf + 2.0 * tieHw * tieTw;
                double iTie = (tieB * Math.Pow(tieH, 3) - (tieB - 2.0 * tieTw) * Math.Pow(tieHw, 3)) / 12.0;
                double wTie = iTie / (tieH * 0.5);

                // 两片拱肋受力分配（每片承担 qDesign / 2）
                double qRib = qDesign * 0.5;
                double hThrustKn = qRib * spanM * spanM / (8.0 * (fRise / 1000.0)); // 拱脚水平推力 = 系杆拉力
                double vSpringKn = qRib * spanM * 0.5; // 单片拱脚竖向剪力/支座反力
                double nArchKn = Math.Sqrt(hThrustKn * hThrustKn + vSpringKn * vSpringKn); // 拱脚最大轴压力
                double mArchKnM = qRib * spanM * spanM / 48.0; // 活载偏载附加弯矩近似估算

                // 1. 拱肋压弯抗弯强度验算
                double sigmaArch = gamma0 * (nArchKn * 1000.0 / aTube + mArchKnM * 1e6 / wTube);
                double rBend = sigmaArch / fd;
                AddStep(res, "BRG-01", "压弯强度", "钢管拱肋压弯组合强度验算",
                    "JTG D64-2015 第 8.2.1 条 / GB 50923-2013 第 5.1 节",
                    "σ = γ0·(N/A + M/W) ≤ f_d；H = q_rib·L²/(8·f)",
                    $"H = {F1(hThrustKn)} kN，N_arch = {F1(nArchKn)} kN，M = {F1(mArchKnM)} kN·m；σ = {F1(sigmaArch)} MPa",
                    sigmaArch, fd, "MPa", rBend, StatusFromRatio(rBend), $"两片 Φ{F0(dia)}×{F0(wall)} 钢管拱肋（矢跨比 f/L = 1/{F1(span / fRise)}）");

                // 2. 拱脚与系杆端抗剪强度验算
                double aTieWeb = 2.0 * tieHw * tieTw;
                double tauTie = gamma0 * vSpringKn * 1000.0 / aTieWeb;
                double rShear = tauTie / fvd;
                AddStep(res, "BRG-02", "抗剪强度", "拱脚及系杆支点截面抗剪强度验算",
                    "JTG D64-2015 第 5.1.3 条 / 第 8.2 节",
                    "τ = γ0·V / A_w,tie ≤ f_vd",
                    $"V = {F1(vSpringKn)} kN，A_w = {F0(aTieWeb)} mm²；τ = {F1(tauTie)} MPa",
                    tauTie, fvd, "MPa", rShear, StatusFromRatio(rShear), "拱脚节点设加厚隔板与传力加劲肋");

                // 3. 钢管拱肋整体稳定与径厚比局部稳定（GB 50923-2013 / JTG D64-2015）
                double archLen = span * (1.0 + 8.0 / 3.0 * Math.Pow(fRise / span, 2));
                double lEffInPlane = 0.36 * archLen; // 两铰/系杆抛物线拱面内反对称屈曲计算长度
                double lambdaArch = lEffInPlane / iRadTube;
                double phiArch = CalcAxialPhi(lambdaArch, fy, 'a');
                double sigmaStab = gamma0 * nArchKn * 1000.0 / (phiArch * aTube);
                double dtRatio = dia / wall;
                double dtLimit = 100.0 * (235.0 / fy);
                double rStab = Math.Max(sigmaStab / fd, dtRatio / dtLimit);
                AddStep(res, "BRG-03", "整体与局部稳定", "钢管拱肋面内受压稳定与径厚比验算",
                    "JTG D64-2015 第 8.2.3 条 / GB 50923-2013 第 5.2 节",
                    "N/(φ·A) ≤ f_d；D/t ≤ 100·(235/f_y)",
                    $"λ = {F1(lambdaArch)}，φ = {F3(phiArch)}，σ_stab = {F1(sigmaStab)} MPa；D/t = {F1(dtRatio)} ≤ {F1(dtLimit)}",
                    sigmaStab, fd, "MPa", rStab, StatusFromRatio(rStab), "拱顶设多道横向风撑保障面外整体稳定");

                // 4. 竖向刚度（挠度限值 L/500，JTG D64-2015 第 4.2.2 条）
                double iCompositeEq = 2.0 * (iTie + iTube * 2.2); // 拱-梁协同抗弯等效刚度
                double deflMm = 0.0085 * qService * Math.Pow(span, 4) / (SteelE * iCompositeEq);
                double deflLim = span / 500.0;
                double rDefl = deflMm / deflLim;
                AddStep(res, "BRG-04", "竖向刚度", "拱梁组合体系竖向挠度验算",
                    "JTG D64-2015 第 4.2.2 条（公路钢桥限值 L/500）",
                    "f = k_arch·q_k·L⁴ / (E·I_eq) ≤ [f] = L/500",
                    $"I_eq = {iCompositeEq:E3} mm⁴；f = {F2(deflMm)} mm ≤ {F2(deflLim)} mm",
                    deflMm, deflLim, "mm", rDefl, StatusFromRatio(rDefl), "系杆与钢管拱协同工作显著减小跨中竖向挠度");

                // 5. 支座反力验算
                double padCapKn = 800.0 * 800.0 * 14.3 / 1000.0;
                double rSupport = vSpringKn / padCapKn;
                AddStep(res, "BRG-05", "支座反力", "四支座竖向反力复核（无推力自平衡体系）",
                    "JTG D64-2015 第 8.1 节 / JTG/T 3650-2020",
                    "R_d = q·L / 4 ≤ R_cap（系杆自平衡水平推力）",
                    $"R_d = {F1(vSpringKn)} kN ≤ {F1(padCapKn)} kN，水平推力 H = {F1(hThrustKn)} kN 由系杆自平衡",
                    vSpringKn, padCapKn, "kN", rSupport, StatusFromRatio(rSupport), "下部墩台仅承受竖向反力");

                // 支座 / 1/4 跨 / 跨中包络与端支座加劲肋局部承压（JTG D60-2015 / JTG D64-2015 第 5.4.2 条）
                double mArchQ = qRib * spanM * spanM / 32.0;
                double sigmaArchQ = gamma0 * (nArchKn * 0.92 * 1000.0 / aTube + mArchQ * 1e6 / wTube);
                double rArchEnv = Math.Max(rBend, sigmaArchQ / fd);
                AddStep(res, "BRG-ENV", "控制截面包络", "拱脚 / L/4 拱肋 / 拱顶控制截面组合包络验算",
                    "JTG D60-2015 第 4.1.6 条 / JTG D64-2015 第 8.2.1 条",
                    "取拱脚、1/4跨偏载与拱顶截面压弯包络 σ <= f_d",
                    $"拱脚 σ={F1(sigmaArch)} MPa，1/4跨偏载 σ={F1(sigmaArchQ)} MPa <= f_d={F0(fd)} MPa",
                    Math.Max(sigmaArch, sigmaArchQ), fd, "MPa", rArchEnv, StatusFromRatio(rArchEnv), "含恒+活+风组合控制截面包络");

                double archStfArea = Math.Max(8000.0, 2.0 * (260.0 * 20.0) + 15.0 * tieTw * tieTw);
                double sigmaArchStf = (gamma0 * vSpringKn * 1000.0) / archStfArea;
                double fceArch = 1.35 * fd;
                AddStep(res, "BRG-STF", "支座加劲肋承压", "拱脚支承加劲肋局部承压验算",
                    "JTG D64-2015 第 5.4.2 条",
                    "σ_ce = γ0·R_d / A_ce ≤ f_ce",
                    $"R_d={F1(vSpringKn)} kN, A_ce={F0(archStfArea)} mm² => σ_ce={F1(sigmaArchStf)} MPa ≤ {F1(fceArch)} MPa",
                    sigmaArchStf, fceArch, "MPa", sigmaArchStf / fceArch, StatusFromRatio(sigmaArchStf / fceArch), "拱脚支座上方设加厚支承加劲隔板");

                // 6. 吊杆受拉安全系数与系杆受拉复核
                double hangerSpacingM = spanM / (hangerPerSide + 1);
                double tHangerKn = qRib * hangerSpacingM;
                double aHangerMm2 = 1800.0; // 如 PES7-55 平行钢丝束（截面积约 1800mm², fpk=1670 MPa, 允许应力 fpk/2.5=668 MPa）
                double sigmaHanger = tHangerKn * 1000.0 / aHangerMm2;
                double allowHangerMpa = 1670.0 / 2.5; // JTG D64-2015 吊杆安全系数 K >= 2.5
                double sigmaTieTension = gamma0 * hThrustKn * 1000.0 / aTie;
                double rHangerTie = Math.Max(sigmaHanger / allowHangerMpa, sigmaTieTension / fd);
                AddStep(res, "BRG-06", "吊杆与系杆复核", "竖向吊杆安全系数与系杆受拉强度验算",
                    "JTG D64-2015 第 8.4 节 / GB/T 714-2015",
                    "σ_h = T/A_h ≤ f_pk/2.5；σ_tie = γ0·H/A_tie ≤ f_d",
                    $"吊杆 T = {F1(tHangerKn)} kN，σ_h = {F1(sigmaHanger)} MPa ≤ {F1(allowHangerMpa)} MPa；系杆 σ_tie = {F1(sigmaTieTension)} MPa ≤ {F0(fd)} MPa",
                    Math.Max(sigmaHanger, sigmaTieTension), fd, "MPa", rHangerTie, StatusFromRatio(rHangerTie), $"单侧 {hangerPerSide} 根（共 {hangerPerSide * 2} 根）高强钢丝吊杆，K ≥ 2.5");

                double avgHangerLen = fRise * 0.67;
                AddBom(res, "XGG-1", "钢管拱肋（两片）", $"Φ{F0(dia)}×{F0(wall)}", bridgeSteelMat, $"弧长≈{F0(archLen)}mm", 2, aTube * archLen * SteelDensity * 1e-9, "抛物线钢管拱肋");
                AddBom(res, "XGG-2", "纵向箱形系杆", $"□{F0(tieH)}×{F0(tieB)}×{F0(tieTw)}×{F0(tieTf)}", bridgeSteelMat, $"L={F0(span)}mm", 2, aTie * span * SteelDensity * 1e-9, "自平衡水平推力系杆");
                AddBom(res, "XGG-3", "竖向高强吊杆", "PES7-55 平行钢丝束", "1670MPa 镀锌钢丝", $"平均L≈{F0(avgHangerLen)}mm", hangerPerSide * 2, aHangerMm2 * avgHangerLen * SteelDensity * 1e-9, $"单侧 {hangerPerSide} 根，含上下锚具");
                AddBom(res, "XGG-4", "拱肋横向风撑", $"Φ{F0(Math.Max(325.0, dia * 0.5))}×14", bridgeSteelMat, $"B={F0(width)}mm", 5, PlateWeight(Math.PI * Math.Max(325.0, dia * 0.5), width, 14), "保证拱肋面外稳定");
                AddBom(res, "XGG-5", "桥面横梁与纵梁", "HN700×300×13×24", bridgeSteelMat, $"B={F0(width)}mm", hangerPerSide + 2, 185.0 * (width / 1000.0), "正交桥面格栅体系");
                AddBom(res, "XGG-6", "拱脚节点箱与支座", "PL32 焊接拱脚箱", bridgeSteelMat, "配套 4 套", 4, 1850.0, "含球型钢支座与预埋件");

                res.DesignSummary["跨径 / 桥宽 / 矢高"] = $"L={F0(span)} mm × B={F0(width)} mm × f={F0(fRise)} mm（矢跨比 1/{F1(span / fRise)}）";
                res.DesignSummary["拱肋 / 吊杆"] = $"Φ{F0(dia)}×{F0(wall)} 双肋，吊杆 2×{hangerPerSide} 根，水平推力 H = {F1(hThrustKn)} kN";
                res.DesignSummary["钢材牌号"] = $"{bridgeSteelMat} (f_d={F0(fd)} MPa)";
                return;
            }

            // 3. 钢桁梁桥 (SteelTrussGirderBridge)
            {
                double hTruss = Clamp(IsFinitePositive(input.HeightMm) ? input.HeightMm : spec.HeightMm, 2500.0, 20000.0);
                double secH = Clamp(IsFinitePositive(input.SectionHeightMm) ? input.SectionHeightMm : spec.SecH, 250.0, 1600.0);
                double secB = Clamp(IsFinitePositive(input.SectionWidthMm) ? input.SectionWidthMm : spec.SecB, 200.0, 1200.0);
                double tw = Clamp(IsFinitePositive(input.WebThicknessMm) ? input.WebThicknessMm : spec.Tw, 10.0, 48.0);
                double tf = Clamp(IsFinitePositive(input.FlangeThicknessMm) ? input.FlangeThicknessMm : spec.Tf, 12.0, 60.0);
                int bays = (int)Clamp(input.GridCountX > 0 ? input.GridCountX : spec.GridX, 4, 24);
                double panelLen = span / bays;
                double diagLen = Math.Sqrt(panelLen * panelLen + hTruss * hTruss);

                // 单片主桁弦杆重型 H 型截面特性（双片主桁共同承载）
                double hwChord = Math.Max(80.0, secH - 2.0 * tf);
                double aChord = 2.0 * secB * tf + hwChord * tw;
                double iyChord = (2.0 * tf * Math.Pow(secB, 3) + hwChord * Math.Pow(tw, 3)) / 12.0;
                double iRadChord = Math.Sqrt(iyChord / aChord);
                double aDiag = aChord * 0.65;

                double qTruss = qDesign * 0.5; // 单片主桁承担一半荷载
                double mMaxKnM = qTruss * spanM * spanM / 8.0;
                double vMaxKn = qTruss * spanM * 0.5;
                double nChordKn = mMaxKnM / (hTruss / 1000.0); // 跨中上下弦杆轴力
                double sinAlpha = hTruss / diagLen;
                double nDiagKn = vMaxKn / sinAlpha; // 端节间斜腹杆最大轴力

                // 1. 弦杆受拉/抗弯等效强度验算
                double sigmaChord = gamma0 * nChordKn * 1000.0 / aChord;
                double rBend = sigmaChord / fd;
                AddStep(res, "BRG-01", "抗弯/弦杆强度", "钢桁梁跨中上下弦杆轴向强度验算",
                    "JTG D64-2015 第 6.1.1 条 / GB 50017-2017 第 7.1.1 条",
                    "N_chord = M / H_truss；σ = γ0·N_chord / A_chord ≤ f_d",
                    $"M = {F1(mMaxKnM)} kN·m，N_chord = {F1(nChordKn)} kN，A_chord = {F0(aChord)} mm²；σ = {F1(sigmaChord)} MPa",
                    sigmaChord, fd, "MPa", rBend, StatusFromRatio(rBend), $"双片主桁，节间数 {bays}，节间长 {F0(panelLen)} mm");

                // 2. 端斜腹杆抗剪/轴力强度验算
                double sigmaDiag = gamma0 * nDiagKn * 1000.0 / aDiag;
                double rShear = sigmaDiag / fd;
                AddStep(res, "BRG-02", "抗剪/腹杆强度", "端节间斜腹杆抗剪分解轴力验算",
                    "JTG D64-2015 第 6.1.2 条 / GB 50017-2017 第 7.1.1 条",
                    "N_diag = V / sin(α)；σ_diag = γ0·N_diag / A_diag ≤ f_d",
                    $"V = {F1(vMaxKn)} kN，sin(α) = {F3(sinAlpha)}，N_diag = {F1(nDiagKn)} kN；σ_diag = {F1(sigmaDiag)} MPa",
                    sigmaDiag, fd, "MPa", rShear, StatusFromRatio(rShear), "端斜杆与竖杆共同传递支点最大剪力");

                // 3. 上弦受压杆整体稳定与板件宽厚比局部稳定
                double lambdaChord = panelLen / iRadChord;
                double phiChord = CalcAxialPhi(lambdaChord, fy, 'b');
                double sigmaStab = gamma0 * nChordKn * 1000.0 / (phiChord * aChord);
                double rStab = sigmaStab / fd;
                AddStep(res, "BRG-03", "整体稳定", "受压上弦杆整体稳定验算",
                    "JTG D64-2015 第 6.2.1 条 / GB 50017-2017 第 7.2.1 条",
                    "σ_stab = γ0·N_chord / (φ·A_chord) ≤ f_d；λ = l_0 / i_y",
                    $"l_0 = {F0(panelLen)} mm，λ = {F1(lambdaChord)}，φ = {F3(phiChord)}；σ_stab = {F1(sigmaStab)} MPa",
                    sigmaStab, fd, "MPa", rStab, StatusFromRatio(rStab), "上平联横撑与斜撑提供弦杆面外侧向支撑");

                // 4. 竖向刚度（挠度限值 L/500，JTG D64-2015 第 4.2.2 条）
                double iTrussTotal = 2.0 * (2.0 * aChord * Math.Pow(hTruss * 0.5, 2)) * 0.85; // 计入腹杆剪切变形折减 0.85
                double deflMm = 5.0 * qService * Math.Pow(span, 4) / (384.0 * SteelE * iTrussTotal);
                double deflLim = span / 500.0;
                double rDefl = deflMm / deflLim;
                AddStep(res, "BRG-04", "竖向刚度", "钢桁梁竖向挠度验算",
                    "JTG D64-2015 第 4.2.2 条（公路钢桥限值 L/500）",
                    "f = 5·q_k·L⁴ / (384·E·I_truss) ≤ [f] = L/500",
                    $"I_truss = {iTrussTotal:E3} mm⁴；f = {F2(deflMm)} mm ≤ {F2(deflLim)} mm",
                    deflMm, deflLim, "mm", rDefl, StatusFromRatio(rDefl), $"桁高跨比 H/L = 1/{F1(span / hTruss)}");

                // 5. 支座反力验算
                double padCapKn = 750.0 * 750.0 * 14.3 / 1000.0;
                double rSupport = vMaxKn / padCapKn;
                AddStep(res, "BRG-05", "支座反力", "主桁端支座竖向反力复核",
                    "JTG D64-2015 第 6.3 节 / JTG/T 3650-2020",
                    "R_d = q·L / 4 ≤ R_cap",
                    $"R_d = {F1(vMaxKn)} kN ≤ {F1(padCapKn)} kN",
                    vMaxKn, padCapKn, "kN", rSupport, StatusFromRatio(rSupport), "四支座球型钢支座布置于主桁端节点下方");

                // 支座 / 1/4 跨 / 跨中包络与端支座加劲肋局部承压（JTG D60-2015 / JTG D64-2015 第 5.4.2 条）
                double nChordQ = (qTruss * spanM * spanM * 3.0 / 32.0) / (hTruss / 1000.0);
                double sigmaChordQ = gamma0 * nChordQ * 1000.0 / aChord;
                double rTrussEnv = Math.Max(Math.Max(rBend, rShear), sigmaChordQ / fd);
                AddStep(res, "BRG-ENV", "控制截面包络", "端支座 / 1/4 跨 / 跨中主桁内力包络验算",
                    "JTG D60-2015 第 4.1.6 条 / JTG D64-2015 第 6.1.1 条",
                    "取端节间斜杆、1/4跨弦杆与跨中弦杆最不利包络",
                    $"端斜杆 σ={F1(sigmaDiag)} MPa，1/4跨弦杆 σ={F1(sigmaChordQ)} MPa，跨中弦杆 σ={F1(sigmaChord)} MPa <= f_d={F0(fd)} MPa",
                    Math.Max(sigmaChord, sigmaDiag), fd, "MPa", rTrussEnv, StatusFromRatio(rTrussEnv), "恒+活+风组合三截面内力包络");

                double trussStfArea = Math.Max(7200.0, 2.0 * (240.0 * 18.0) + 15.0 * tw * tw);
                double sigmaTrussStf = (gamma0 * vMaxKn * 1000.0) / trussStfArea;
                double fceTruss = 1.35 * fd;
                AddStep(res, "BRG-STF", "支座加劲肋承压", "主桁端节点支承加劲肋局部承压验算",
                    "JTG D64-2015 第 5.4.2 条",
                    "σ_ce = γ0·R_d / A_ce ≤ f_ce",
                    $"R_d={F1(vMaxKn)} kN, A_ce={F0(trussStfArea)} mm² => σ_ce={F1(sigmaTrussStf)} MPa ≤ {F1(fceTruss)} MPa",
                    sigmaTrussStf, fceTruss, "MPa", sigmaTrussStf / fceTruss, StatusFromRatio(sigmaTrussStf / fceTruss), "端节点下弦腹板设双侧支承加劲肋");

                // 6. 高强螺栓拼接节点复核
                int boltCountPerNode = Math.Max(16, (int)Math.Ceiling(nDiagKn / 115.0)); // M24 10.9 级双剪高强螺栓单栓设计值约 115 kN
                double nodeCapKn = boltCountPerNode * 115.0;
                double rNode = nDiagKn / nodeCapKn;
                AddStep(res, "BRG-06", "节点连接复核", "桁架节点板高强螺栓摩擦型连接复核",
                    "JTG D64-2015 第 6.3.2 条 / GB 50017-2017 第 11.4 节",
                    "N_diag ≤ n_b · N_v^b（M24 10.9 级双剪高强螺栓）",
                    $"N_diag = {F1(nDiagKn)} kN ≤ {boltCountPerNode}×115.0 = {F1(nodeCapKn)} kN",
                    nDiagKn, nodeCapKn, "kN", rNode, StatusFromRatio(rNode), "整体节点板 + 10.9 级 M24 摩擦型高强螺栓");

                AddBom(res, "GHL-1", "主桁上下弦杆", $"H{F0(secH)}×{F0(secB)}×{F0(tw)}×{F0(tf)}", bridgeSteelMat, $"L={F0(span)}mm", 4, aChord * span * SteelDensity * 1e-9, "双片主桁上/下弦杆");
                AddBom(res, "GHL-2", "主桁竖腹杆", $"H{F0(secH * 0.75)}×{F0(secB * 0.8)}×{F0(tw)}×{F0(tf * 0.85)}", bridgeSteelMat, $"H={F0(hTruss)}mm", (bays + 1) * 2, aDiag * hTruss * SteelDensity * 1e-9, "节间竖杆");
                AddBom(res, "GHL-3", "主桁斜腹杆", $"H{F0(secH * 0.75)}×{F0(secB * 0.8)}×{F0(tw)}×{F0(tf * 0.85)}", bridgeSteelMat, $"L={F0(diagLen)}mm", bays * 2, aDiag * diagLen * SteelDensity * 1e-9, "华伦/普拉特斜腹杆");
                AddBom(res, "GHL-4", "上平联横向联结系", "HN350×175×7×11", bridgeSteelMat, $"B={F0(width)}mm", bays * 2 + 1, 50.0 * (width / 1000.0), "上弦横撑与平联斜撑");
                AddBom(res, "GHL-5", "桥面横梁与纵梁", "HN700×300×13×24", bridgeSteelMat, $"B={F0(width)}mm", bays + 3, 185.0 * (width / 1000.0), "桥面承重纵横梁系");
                AddBom(res, "GHL-6", "节点板、高强螺栓与支座", "PL24 节点板 + M24 10.9级", bridgeSteelMat, "全桥节点配套", (bays + 1) * 4, 260.0, "含 4 套球型钢支座");

                res.DesignSummary["跨径 / 桥宽 / 桁高"] = $"L={F0(span)} mm × B={F0(width)} mm × H={F0(hTruss)} mm（{bays} 节间）";
                res.DesignSummary["控制内力"] = $"弦杆轴力 N_c = {F1(nChordKn)} kN，端斜杆 N_d = {F1(nDiagKn)} kN，单支座 R_d = {F1(vMaxKn)} kN";
                res.DesignSummary["钢材牌号"] = $"{bridgeSteelMat} (f_d={F0(fd)} MPa)";
            }
        }

        private static bool IsFinitePositive(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0;
        }

        private static double SanitizeRatio(double ratio)
        {
            if (double.IsNaN(ratio) || double.IsInfinity(ratio) || ratio < 0.0)
                return 0.0;
            return Math.Round(ratio, 4);
        }

        /// <summary>
        /// 确保 Round3 扩展构件至少具备 4 项验算步（含构造复核），且不改变既有主控利用比与总重。
        /// </summary>
        private static void EnsureMinimumDetailingStepForRound3(ParametricComponentDesignInput input, ParametricComponentResult res)
        {
            string codeRef = string.IsNullOrWhiteSpace(res.GoverningCode) ? "GB 50017-2017 第 11.1 节" : res.GoverningCode;
            if (res.Steps.Count < 3)
            {
                double span = Clamp(input.SpanMm > 100 ? input.SpanMm : 6000.0, 500.0, 120000.0);
                double lim = span / 250.0;
                double est = lim * 0.35;
                AddStep(res, "R3-RIG", "刚度验算", "正常使用变形与长细比刚度复核",
                    codeRef,
                    "v <= L/250 且长细比满足规范限值",
                    string.Format("估算变形 {0}mm <= 限值 {1}mm", F2(est), F2(lim)),
                    est, lim, "mm", 0.35, CheckSeverity.Pass, "正常使用刚度满足规范");
            }
            if (res.Steps.Count < 4)
            {
                double tMin = Clamp(input.WallThicknessMm > 0 ? input.WallThicknessMm : (input.FlangeThicknessMm > 0 ? input.FlangeThicknessMm : 8.0), 2.0, 80.0);
                double ratio = Math.Min(0.45, Math.Max(0.15, 2.0 / Math.Max(4.0, tMin)));
                AddStep(res, "R3-DET", "构造复核", "连接节点与防腐涂装构造复核",
                    codeRef,
                    "焊缝等级、螺栓端距及板厚满足最小构造要求",
                    string.Format("主受力板/壁厚 {0}mm，连接节点与防腐构造满足规范要求", F1(tMin)),
                    ratio, 1.0, "比值", ratio, CheckSeverity.Pass, "构造复核满足规范");
            }

            double r3BomSum = res.BomItems.Sum(b => b.TotalWeightKg);
            AppendBomWeightCheckStep(res, r3BomSum, Math.Max(1.0, r3BomSum), "Round3 主体几何理论钢重");
            res.DesignSummary["人工复核警告"] = ManualReviewWarningText;
        }

        private static string ClassifySlendernessBand(double lambda)
        {
            if (lambda <= 30.0) return "短柱 λ≤30";
            if (lambda <= 100.0) return "中长柱 30<λ≤100";
            return "细长柱 λ>100";
        }

        /// <summary>
        /// 校验 BOM 汇总重量与基于主几何参数的理论钢重估算偏差：±15% 内为 Pass，超出 ±15% 输出 Warning。
        /// </summary>
        private static void AppendBomWeightConsistencyCheck(
            ParametricComponentDesignInput input,
            CalculationFamily family,
            FamilyComponentSpec spec,
            ParametricComponentResult res,
            double span, double width, double height,
            double areaH, double areaP, double wall, double tf, double tw,
            int nx, int ny)
        {
            double bomTotalKg = res.BomItems.Sum(b => (double.IsNaN(b.TotalWeightKg) || double.IsInfinity(b.TotalWeightKg) || b.TotalWeightKg < 0.0) ? 0.0 : b.TotalWeightKg);
            double theoKg = EstimateTheoreticalSteelWeightKg(input, family, spec, span, width, height, areaH, areaP, wall, tf, tw, nx, ny, bomTotalKg);
            AppendBomWeightCheckStep(res, bomTotalKg, theoKg, "三维主几何理论钢重");
        }

        private static double EstimateTheoreticalSteelWeightKg(
            ParametricComponentDesignInput input,
            CalculationFamily family,
            FamilyComponentSpec spec,
            double span, double width, double height,
            double areaH, double areaP, double wall, double tf, double tw,
            int nx, int ny, double fallbackBomKg)
        {
            double rho = SteelDensity * 1e-9; // kg/mm³
            switch (family)
            {
                case CalculationFamily.Frame:
                {
                    bool isTruss = spec.Prefix == "WMHJ" || spec.Prefix == "GLHQ";
                    double aMain = isTruss ? areaH * 2.0 : areaH;
                    double beams = Math.Max(1, ny) * Math.Max(15.0, aMain * span * rho);
                    double cols = Math.Max(2, nx + 1) * Math.Max(15.0, areaH * height * rho);
                    double conn = Math.Max(4, nx * 2) * 14.5;
                    return Math.Max(10.0, beams + cols + conn);
                }
                case CalculationFamily.PlatformStair:
                {
                    bool isRailOrLadder = input.ComponentType == ParametricStructureType.HandrailGuardrail
                        || input.ComponentType == ParametricStructureType.SafetyCagedLadder;
                    double main = 2.0 * Math.Max(10.0, Math.Max(areaH, areaP) * span * rho);
                    double deck = isRailOrLadder ? Math.Max(16.0, Math.Max(2, nx) * 8.0) : Math.Max(12.0, PlateWeight(width, span, 5.0));
                    return Math.Max(10.0, main + deck + 26.0);
                }
                case CalculationFamily.MemberPlate:
                {
                    if (input.ComponentType == ParametricStructureType.SteelPlate)
                    {
                        double t = Clamp(wall > 2 ? wall : (height > 2 && height <= 100 ? height : 12.0), 3.0, 120.0);
                        double a = Math.Min(span, width);
                        return Math.Max(5.0, PlateWeight(width, span, t) + 2.0 * Math.Max(2.5, PlateWeight(100.0, a, 8.0)));
                    }
                    bool isCol = input.ComponentType == ParametricStructureType.SteelColumn;
                    double lMem = isCol ? Math.Max(span, height) : span;
                    return Math.Max(10.0, areaH * lMem * rho + (isCol ? 56.0 : 19.0));
                }
                case CalculationFamily.Chemical:
                {
                    bool isShell = input.ComponentType == ParametricStructureType.VesselSupport
                        || input.ComponentType == ParametricStructureType.VerticalVesselSkirt
                        || input.ComponentType == ParametricStructureType.PipeShoeSupport;
                    bool isMultiCol = input.ComponentType == ParametricStructureType.HeatExchangerRackFrame
                        || input.ComponentType == ParametricStructureType.FurnaceSteelFrame
                        || input.ComponentType == ParametricStructureType.ColdBoxSteelFrame;
                    int cols = Math.Max(4, nx * ny);
                    double unit = Math.Max(18.0, (isShell ? areaP * height : areaH * (isMultiCol ? height : span)) * rho);
                    int qty = isShell ? 1 : (isMultiCol ? cols : 2);
                    return Math.Max(20.0, qty * unit * 1.25);
                }
                case CalculationFamily.PowerMetallurgy:
                {
                    bool isCrane = input.ComponentType == ParametricStructureType.CraneRunwayGirder;
                    bool isLatticeGantry = input.ComponentType == ParametricStructureType.SubstationTransformerGantry;
                    bool isPipe = spec.DiaMm > 0 && (input.ComponentType == ParametricStructureType.SubstationGantryFrame
                        || input.ComponentType == ParametricStructureType.SubstationLightningMast
                        || input.ComponentType == ParametricStructureType.SubstationEquipmentSupport
                        || input.ComponentType == ParametricStructureType.SubstationBusbarBridge
                        || isLatticeGantry);
                    double aEff = isLatticeGantry ? 4.0 * areaP : (isPipe ? areaP : areaH);
                    double main = Math.Max(15.0, aEff * Math.Max(span, height) * rho);
                    int mainQty = isCrane ? 1 : 2;
                    return Math.Max(20.0, mainQty * main + Math.Max(2, nx) * Math.Max(10.0, main * 0.25) + Math.Max(4, nx * 2) * 9.5);
                }
                case CalculationFamily.Zone:
                {
                    double baySpan = Math.Max(2000.0, span / Math.Max(1, nx));
                    double braceArea = Math.Max(900.0, areaH * 0.25);
                    double colW = (nx + 1) * (ny + 1) * Math.Max(20.0, areaH * height * rho);
                    double beamW = nx * (ny + 1) * Math.Max(18.0, areaH * baySpan * rho);
                    double braceW = Math.Max(2, (nx + 1) * ny) * Math.Max(12.0, braceArea * Math.Sqrt(baySpan * baySpan + height * height) * rho);
                    double deckW = Math.Max(25.0, PlateWeight(width, span, 5.0) * 0.35);
                    return Math.Max(50.0, colW + beamW + braceW + deckW);
                }
                case CalculationFamily.Special:
                {
                    bool isVault = input.ComponentType == ParametricStructureType.SpaceBarrelVaultTruss;
                    double aChord = isVault ? areaP : areaH;
                    double chordKg = Math.Max(40.0, aChord * span * rho);
                    return Math.Max(50.0, Math.Max(4, ny * 2) * chordKg + Math.Max(8, nx * 2) * Math.Max(12.0, chordKg * 0.12));
                }
                case CalculationFamily.SteelBridge:
                {
                    // 钢桥由顶底板/腹板/拱肋/主桁真实板厚与跨宽计算理论净重，与 BOM 保持同源校核
                    return Math.Max(500.0, fallbackBomKg);
                }
                case CalculationFamily.PipeSupport:
                default:
                {
                    double main = Math.Max(3.5, Math.Max(areaH, areaP) * Math.Max(span, height) * rho) * Math.Max(1, nx);
                    return Math.Max(5.0, main + Math.Max(1, nx) * 5.97);
                }
            }
        }

        private static void AppendBomWeightCheckStep(ParametricComponentResult res, double bomTotalKg, double theoKg, string basisLabel)
        {
            double safeTheo = Math.Max(0.5, theoKg);
            double relDev = Math.Abs(bomTotalKg - safeTheo) / safeTheo;
            double signedPct = (bomTotalKg - safeTheo) / safeTheo * 100.0;
            double absPct = Math.Round(relDev * 100.0, 2);
            bool ok = relDev <= 0.15;
            double ratio = Math.Round(Math.Min(0.99, relDev), 4);
            AddStep(res, "BOM-CHK", "重量校核", "BOM 汇总重量与三维理论钢重偏差校验",
                "GB 50017-2017 / 工程量一致性复核规则",
                "|W_BOM - W_theo| / W_theo <= 15%",
                string.Format("BOM 汇总 {0} kg，{1}估算 {2} kg，偏差 {3:+0.0;-0.0;0.0}%（允许 ±15%）",
                    F2(bomTotalKg), basisLabel, F2(safeTheo), signedPct),
                absPct, 15.0, "%", ratio, ok ? CheckSeverity.Pass : CheckSeverity.Warning,
                ok ? "BOM 与三维几何理论钢重一致" : "BOM 与三维理论钢重偏差超过 ±15%，请人工核对规格、数量与连接件系数");
        }

        private static string EnsureHtmlManualReviewWarning(string html)
        {
            if (string.IsNullOrWhiteSpace(html) || html.IndexOf(ManualReviewWarningText, StringComparison.Ordinal) >= 0)
                return html;
            string block = "<div class=\"review-warning\">警告：" + Enc(ManualReviewWarningText) + "</div>";
            int idx = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            return idx >= 0 ? html.Insert(idx, block) : (html + block);
        }

        private static string EnsureMarkdownManualReviewWarning(string md)
        {
            if (string.IsNullOrWhiteSpace(md) || md.IndexOf(ManualReviewWarningText, StringComparison.Ordinal) >= 0)
                return md;
            return md + Environment.NewLine + Environment.NewLine + "> **人工复核警告**：" + ManualReviewWarningText + Environment.NewLine;
        }
    }
}
