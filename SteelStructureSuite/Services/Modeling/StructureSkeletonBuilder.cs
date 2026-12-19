using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 零 AutoCAD 依赖的三维骨架坐标点（单位：mm）。
    /// 兼容 net48 与 net8.0-windows，供统一预览骨架、弹窗轴测示意与 Jig 实时线框共用。
    /// </summary>
    public struct SkeletonPoint3
    {
        public double X;
        public double Y;
        public double Z;

        public static readonly SkeletonPoint3 Zero = new SkeletonPoint3(0.0, 0.0, 0.0);
        public static readonly SkeletonPoint3 UnitX = new SkeletonPoint3(1.0, 0.0, 0.0);
        public static readonly SkeletonPoint3 UnitY = new SkeletonPoint3(0.0, 1.0, 0.0);
        public static readonly SkeletonPoint3 UnitZ = new SkeletonPoint3(0.0, 0.0, 1.0);

        public SkeletonPoint3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double LengthSquared
        {
            get { return X * X + Y * Y + Z * Z; }
        }

        public double Length
        {
            get { return Math.Sqrt(X * X + Y * Y + Z * Z); }
        }

        public bool IsFinite()
        {
            return !double.IsNaN(X) && !double.IsInfinity(X)
                && !double.IsNaN(Y) && !double.IsInfinity(Y)
                && !double.IsNaN(Z) && !double.IsInfinity(Z);
        }

        public SkeletonPoint3 Normalized()
        {
            double len = Length;
            if (len < 1e-9 || double.IsNaN(len) || double.IsInfinity(len))
                return Zero;
            return new SkeletonPoint3(X / len, Y / len, Z / len);
        }

        public static SkeletonPoint3 operator +(SkeletonPoint3 a, SkeletonPoint3 b)
        {
            return new SkeletonPoint3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static SkeletonPoint3 operator -(SkeletonPoint3 a, SkeletonPoint3 b)
        {
            return new SkeletonPoint3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static SkeletonPoint3 operator -(SkeletonPoint3 a)
        {
            return new SkeletonPoint3(-a.X, -a.Y, -a.Z);
        }

        public static SkeletonPoint3 operator *(SkeletonPoint3 a, double s)
        {
            return new SkeletonPoint3(a.X * s, a.Y * s, a.Z * s);
        }

        public static SkeletonPoint3 operator *(double s, SkeletonPoint3 a)
        {
            return new SkeletonPoint3(a.X * s, a.Y * s, a.Z * s);
        }

        public static SkeletonPoint3 operator /(SkeletonPoint3 a, double s)
        {
            if (Math.Abs(s) < 1e-12) return Zero;
            return new SkeletonPoint3(a.X / s, a.Y / s, a.Z / s);
        }

        public static double Dot(SkeletonPoint3 a, SkeletonPoint3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static SkeletonPoint3 Cross(SkeletonPoint3 a, SkeletonPoint3 b)
        {
            return new SkeletonPoint3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static double Distance(SkeletonPoint3 a, SkeletonPoint3 b)
        {
            return (b - a).Length;
        }

        /// <summary>
        /// 为杆件计算稳定的截面正交基（heightDir 对应截面高度 H 方向，widthDir 对应截面宽度 B 方向）。
        /// </summary>
        public static void ComputeMemberFrame(
            SkeletonPoint3 start,
            SkeletonPoint3 end,
            SkeletonPoint3 upHint,
            out SkeletonPoint3 heightDir,
            out SkeletonPoint3 widthDir)
        {
            SkeletonPoint3 axis = (end - start).Normalized();
            if (axis.LengthSquared < 1e-9)
            {
                heightDir = UnitZ;
                widthDir = UnitY;
                return;
            }

            SkeletonPoint3 hint = upHint.IsFinite() && upHint.LengthSquared > 1e-9
                ? upHint.Normalized()
                : UnitZ;

            if (Math.Abs(Dot(axis, hint)) > 0.96)
            {
                hint = Math.Abs(axis.X) < 0.9 ? UnitX : UnitY;
            }

            widthDir = Cross(axis, hint).Normalized();
            if (widthDir.LengthSquared < 1e-9)
                widthDir = UnitY;

            heightDir = Cross(widthDir, axis).Normalized();
            if (heightDir.LengthSquared < 1e-9)
                heightDir = UnitZ;
        }
    }

    /// <summary>骨架杆件工程角色（用于配色、线宽与截面双线轮廓渲染分级）。</summary>
    public enum SkeletonMemberRole
    {
        Column = 0,
        MainBeam = 1,
        SecondaryBeam = 2,
        Brace = 3,
        Chord = 4,
        Web = 5,
        Rail = 6,
        Cable = 7,
        PlateEdge = 8
    }

    /// <summary>骨架单根杆件描述（中心线 + 截面尺寸 + 角色 + 局部上方向提示）。</summary>
    public class SkeletonMember
    {
        public SkeletonPoint3 Start { get; set; }
        public SkeletonPoint3 End { get; set; }
        public string SectionName { get; set; }
        public double SectionHeightMm { get; set; }
        public double SectionWidthMm { get; set; }
        public SkeletonMemberRole Role { get; set; }
        public SkeletonPoint3 UpHint { get; set; }
    }

    /// <summary>骨架板件轮廓描述（顶面/底面闭合多边形顶点 + 板厚）。</summary>
    public class SkeletonPlate
    {
        public List<SkeletonPoint3> Vertices { get; set; } = new List<SkeletonPoint3>();
        public double ThicknessMm { get; set; }
        public SkeletonMemberRole Role { get; set; } = SkeletonMemberRole.PlateEdge;
    }

    /// <summary>统一三维预览骨架结果。</summary>
    public class StructureSkeleton
    {
        public ParametricStructureType StructureType { get; set; }
        public List<SkeletonMember> Members { get; set; } = new List<SkeletonMember>();
        public List<SkeletonPlate> Plates { get; set; } = new List<SkeletonPlate>();

        public bool GetBounds(out SkeletonPoint3 min, out SkeletonPoint3 max)
        {
            double minX = double.PositiveInfinity, minY = double.PositiveInfinity, minZ = double.PositiveInfinity;
            double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity, maxZ = double.NegativeInfinity;
            bool hasAny = false;

            if (Members != null)
            {
                for (int i = 0; i < Members.Count; i++)
                {
                    SkeletonMember m = Members[i];
                    if (m == null) continue;
                    IncludePoint(m.Start, ref hasAny, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);
                    IncludePoint(m.End, ref hasAny, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);
                }
            }

            if (Plates != null)
            {
                for (int i = 0; i < Plates.Count; i++)
                {
                    SkeletonPlate plate = Plates[i];
                    if (plate == null || plate.Vertices == null) continue;
                    for (int j = 0; j < plate.Vertices.Count; j++)
                    {
                        IncludePoint(plate.Vertices[j], ref hasAny, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);
                    }
                }
            }

            if (!hasAny)
            {
                min = SkeletonPoint3.Zero;
                max = SkeletonPoint3.Zero;
                return false;
            }

            min = new SkeletonPoint3(minX, minY, minZ);
            max = new SkeletonPoint3(maxX, maxY, maxZ);
            return true;
        }

        private static void IncludePoint(
            SkeletonPoint3 pt,
            ref bool hasAny,
            ref double minX, ref double minY, ref double minZ,
            ref double maxX, ref double maxY, ref double maxZ)
        {
            if (!pt.IsFinite()) return;
            hasAny = true;
            if (pt.X < minX) minX = pt.X;
            if (pt.Y < minY) minY = pt.Y;
            if (pt.Z < minZ) minZ = pt.Z;
            if (pt.X > maxX) maxX = pt.X;
            if (pt.Y > maxY) maxY = pt.Y;
            if (pt.Z > maxZ) maxZ = pt.Z;
        }
    }

    /// <summary>零 AutoCAD 依赖的骨架构建输入参数。</summary>
    public class SkeletonInput
    {
        public ParametricStructureType StructureType { get; set; } = ParametricStructureType.PortalFrame;
        public double Span { get; set; } = 6000.0;
        public double Length { get; set; } = 3000.0;
        public double Height { get; set; } = 4500.0;
        public double SubHeight { get; set; } = 1800.0;
        public int BayCount { get; set; } = 2;
        public string ColumnSection { get; set; } = "HW200x200x8x12";
        public string BeamSection { get; set; } = "HN250x125x6x9";
        public string BraceSection { get; set; } = "L100x100x8";
        public double ColH { get; set; } = 200.0;
        public double ColB { get; set; } = 200.0;
        public double BeamH { get; set; } = 250.0;
        public double BeamB { get; set; } = 125.0;
        public double BraceH { get; set; } = 100.0;
        public double BraceB { get; set; } = 100.0;
        public double PipeNominalDia { get; set; } = 100.0;
        public double PlateThickness { get; set; } = 12.0;

        /// <summary>为指定构件类型生成符合工程常规尺度的默认骨架输入。</summary>
        public static SkeletonInput CreateDefaultFor(ParametricStructureType type)
        {
            var input = new SkeletonInput
            {
                StructureType = type,
                Span = 6000.0,
                Length = 3000.0,
                Height = 4500.0,
                SubHeight = 1800.0,
                BayCount = 3,
                ColumnSection = "HW250x250x9x14",
                BeamSection = "HN300x150x6.5x9",
                BraceSection = "L100x100x8",
                ColH = 250.0,
                ColB = 250.0,
                BeamH = 300.0,
                BeamB = 150.0,
                BraceH = 100.0,
                BraceB = 100.0,
                PipeNominalDia = 150.0,
                PlateThickness = 12.0
            };

            switch (type)
            {
                // 钢桥族
                case ParametricStructureType.SteelBoxGirderBridge:
                    input.Span = 30000.0; input.Length = 12000.0; input.Height = 1800.0; input.SubHeight = 1200.0; input.BayCount = 12;
                    input.BeamH = 450.0; input.BeamB = 250.0; input.ColH = 350.0; input.ColB = 250.0;
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                    input.Span = 30000.0; input.Length = 10000.0; input.Height = 1400.0; input.SubHeight = 1000.0; input.BayCount = 12;
                    input.BeamH = 400.0; input.BeamB = 220.0;
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                    input.Span = 45000.0; input.Length = 22000.0; input.Height = 2000.0; input.SubHeight = 1400.0; input.BayCount = 16;
                    input.BeamH = 500.0; input.BeamB = 260.0;
                    break;
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    input.Span = 90000.0; input.Length = 28000.0; input.Height = 3000.0; input.SubHeight = 1800.0; input.BayCount = 18;
                    input.BeamH = 600.0; input.BeamB = 300.0;
                    break;
                case ParametricStructureType.SteelTiedArchBridge:
                    input.Span = 80000.0; input.Length = 12000.0; input.Height = 16000.0; input.SubHeight = 2000.0; input.BayCount = 14;
                    input.ColH = 800.0; input.ColB = 800.0; input.BeamH = 600.0; input.BeamB = 350.0; input.BraceH = 260.0; input.BraceB = 260.0;
                    break;
                case ParametricStructureType.SteelTrussGirderBridge:
                    input.Span = 60000.0; input.Length = 10000.0; input.Height = 8000.0; input.SubHeight = 1600.0; input.BayCount = 8;
                    input.ColH = 500.0; input.ColB = 500.0; input.BeamH = 550.0; input.BeamB = 400.0; input.BraceH = 350.0; input.BraceB = 350.0;
                    break;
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
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                case ParametricStructureType.SteelBridgePierCapBeam:
                case ParametricStructureType.BulkTransferStationFrame:
                case ParametricStructureType.BoilerSteelFrame:
                case ParametricStructureType.OffshoreJacketFoundation:
                    input.Span = 12000.0; input.Length = 6000.0; input.Height = 6000.0; input.BayCount = 6;
                    input.ColH = 350.0; input.ColB = 350.0; input.BeamH = 350.0; input.BeamB = 180.0; input.BraceH = 180.0; input.BraceB = 180.0;
                    break;
                case ParametricStructureType.TubularTransmissionTower500kV:
                    input.Span = 10000.0; input.Length = 9500.0; input.Height = 48000.0; input.BayCount = 6;
                    input.ColH = 480.0; input.ColB = 480.0; input.BeamH = 219.0; input.BeamB = 219.0; input.BraceH = 140.0; input.BraceB = 140.0;
                    break;
                case ParametricStructureType.SubstationGantry500kV:
                    input.Span = 26000.0; input.Length = 5200.0; input.Height = 24200.0; input.BayCount = 2;
                    input.ColH = 426.0; input.ColB = 426.0; input.BeamH = 273.0; input.BeamB = 273.0; input.BraceH = 114.0; input.BraceB = 114.0;
                    break;
                case ParametricStructureType.GantryEndColumn500kV:
                    input.Span = 5200.0; input.Length = 2400.0; input.Height = 24200.0; input.BayCount = 6;
                    input.ColH = 480.0; input.ColB = 480.0; input.BeamH = 159.0; input.BeamB = 159.0; input.BraceH = 114.0; input.BraceB = 114.0;
                    break;
                case ParametricStructureType.GantryMidColumn500kV:
                    input.Span = 5050.0; input.Length = 1500.0; input.Height = 24200.0; input.BayCount = 6;
                    input.ColH = 480.0; input.ColB = 480.0; input.BeamH = 159.0; input.BeamB = 159.0; input.BraceH = 114.0; input.BraceB = 114.0;
                    break;
                case ParametricStructureType.GantryLatticeBeam500kV:
                    input.Span = 26000.0; input.Length = 1550.0; input.Height = 2100.0; input.BayCount = 12;
                    input.ColH = 273.0; input.ColB = 273.0; input.BeamH = 219.0; input.BeamB = 219.0; input.BraceH = 114.0; input.BraceB = 114.0;
                    break;
                case ParametricStructureType.GantryBeamWalkway500kV:
                    input.Span = 6982.0; input.Length = 400.0; input.Height = 120.0; input.BayCount = 7;
                    input.ColH = 50.0; input.ColB = 50.0; input.BeamH = 50.0; input.BeamB = 50.0; input.BraceH = 32.0; input.BraceB = 32.0;
                    break;
                case ParametricStructureType.GantryGroundWirePost500kV:
                    input.Span = 1000.0; input.Length = 1000.0; input.Height = 7800.0; input.BayCount = 1;
                    input.ColH = 480.0; input.ColB = 480.0; input.BeamH = 120.0; input.BeamB = 120.0; input.BraceH = 89.0; input.BraceB = 89.0;
                    break;
                case ParametricStructureType.TaperedLightningRod500kV:
                    input.Span = 1200.0; input.Length = 1200.0; input.Height = 25800.0; input.BayCount = 6;
                    input.ColH = 480.0; input.ColB = 480.0; input.BeamH = 299.0; input.BeamB = 299.0; input.BraceH = 127.0; input.BraceB = 127.0;
                    break;
                case ParametricStructureType.GantryAccessLadder500kV:
                    input.Span = 800.0; input.Length = 440.0; input.Height = 12000.0; input.BayCount = 5;
                    input.ColH = 60.0; input.ColB = 60.0; input.BeamH = 42.0; input.BeamB = 42.0; input.BraceH = 25.0; input.BraceB = 25.0;
                    break;
                case ParametricStructureType.DirectAirCoolingPlatform:
                    input.Span = 24000.0; input.Length = 20000.0; input.Height = 18000.0; input.BayCount = 3;
                    input.ColH = 600.0; input.ColB = 600.0; input.BeamH = 500.0; input.BeamB = 200.0; input.BraceH = 200.0; input.BraceB = 200.0;
                    break;
                case ParametricStructureType.CoalBunkerSteelHopper:
                    input.Span = 6000.0; input.Length = 6000.0; input.Height = 8500.0; input.BayCount = 4;
                    input.ColH = 400.0; input.ColB = 200.0; input.BeamH = 250.0; input.BeamB = 125.0; input.BraceH = 140.0; input.BraceB = 140.0;
                    break;
                case ParametricStructureType.LoadingRackPlatform:
                    input.Span = 18000.0; input.Length = 3200.0; input.Height = 7600.0; input.BayCount = 3;
                    input.ColH = 300.0; input.ColB = 300.0; input.BeamH = 300.0; input.BeamB = 150.0; input.BraceH = 120.0; input.BraceB = 120.0;
                    break;
                case ParametricStructureType.BlastFurnaceSteelFrame:
                    input.Span = 14000.0; input.Length = 14000.0; input.Height = 32000.0; input.BayCount = 5;
                    input.ColH = 700.0; input.ColB = 700.0; input.BeamH = 600.0; input.BeamB = 250.0; input.BraceH = 250.0; input.BraceB = 250.0;
                    break;
                case ParametricStructureType.EspScrReactorSteelFrame:
                    input.Span = 16000.0; input.Length = 12000.0; input.Height = 22000.0; input.BayCount = 3;
                    input.ColH = 500.0; input.ColB = 500.0; input.BeamH = 450.0; input.BeamB = 200.0; input.BraceH = 180.0; input.BraceB = 180.0;
                    break;
                case ParametricStructureType.CableStayedBridgePylonAnchor:
                    input.Span = 6000.0; input.Length = 22000.0; input.Height = 65000.0; input.BayCount = 6;
                    input.ColH = 1600.0; input.ColB = 1200.0; input.BeamH = 1200.0; input.BeamB = 800.0; input.BraceH = 273.0; input.BraceB = 273.0;
                    break;
                case ParametricStructureType.HighwaySignGantry:
                    input.Span = 24000.0; input.Length = 1200.0; input.Height = 6200.0; input.BayCount = 10;
                    input.ColH = 325.0; input.ColB = 325.0; input.BeamH = 219.0; input.BeamB = 219.0; input.BraceH = 89.0; input.BraceB = 89.0;
                    break;
                case ParametricStructureType.RebarTrussDeckUnit:
                    input.Span = 3600.0; input.Length = 600.0; input.Height = 120.0; input.BayCount = 3;
                    input.ColH = 12.0; input.ColB = 12.0; input.BeamH = 10.0; input.BeamB = 10.0; input.BraceH = 6.0; input.BraceB = 6.0;
                    break;
                case ParametricStructureType.RidgeVentilatorFrame:
                    input.Span = 18000.0; input.Length = 4500.0; input.Height = 2800.0; input.BayCount = 6;
                    input.ColH = 200.0; input.ColB = 100.0; input.BeamH = 180.0; input.BeamB = 100.0; input.BraceH = 80.0; input.BraceB = 80.0;
                    break;
                case ParametricStructureType.FlexibleCablePvSupport:
                    input.Span = 24000.0; input.Length = 3400.0; input.Height = 3200.0; input.BayCount = 6;
                    input.ColH = 200.0; input.ColB = 200.0; input.BeamH = 30.0; input.BeamB = 30.0; input.BraceH = 60.0; input.BraceB = 40.0;
                    break;

                // 门架与大跨厂房
                case ParametricStructureType.PortalFrame:
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                    input.Span = 18000.0; input.Length = 6000.0; input.Height = 7500.0; input.SubHeight = 1800.0; input.BayCount = 2;
                    input.ColH = 400.0; input.ColB = 250.0; input.BeamH = 450.0; input.BeamB = 220.0;
                    break;
                case ParametricStructureType.MultiSpanPortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.PortalHallAssembly:
                    input.Span = 24000.0; input.Length = 18000.0; input.Height = 8000.0; input.SubHeight = 2000.0; input.BayCount = 3;
                    input.ColH = 400.0; input.ColB = 250.0; input.BeamH = 450.0; input.BeamB = 220.0;
                    break;

                // 平台与梯道
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.PlatformAssembly:
                case ParametricStructureType.SubstationGISPlatform:
                case ParametricStructureType.EnergyStoragePlatform:
                    input.Span = 4800.0; input.Length = 3600.0; input.Height = 3200.0; input.SubHeight = 1100.0; input.BayCount = 2;
                    break;
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.StairAssembly:
                case ParametricStructureType.CrossoverStairBridge:
                    input.Span = 4200.0; input.Length = 1200.0; input.Height = 3000.0; input.SubHeight = 1050.0; input.BayCount = 2;
                    break;
                case ParametricStructureType.SpiralStair:
                    input.Span = 2400.0; input.Length = 900.0; input.Height = 4200.0; input.SubHeight = 270.0; input.BayCount = 2;
                    break;
                case ParametricStructureType.SafetyCagedLadder:
                    input.Span = 500.0; input.Length = 750.0; input.Height = 6000.0; input.SubHeight = 2200.0; input.BayCount = 2;
                    break;
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.TankRoofHandrail:
                    input.Span = 6000.0; input.Length = 1200.0; input.Height = 1100.0; input.SubHeight = 1100.0; input.BayCount = 5;
                    break;

                // 化工构架、塔架与储罐
                case ParametricStructureType.HeatExchangerRackFrame:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.EquipmentFrameAssembly:
                    input.Span = 8000.0; input.Length = 6000.0; input.Height = 10500.0; input.SubHeight = 3500.0; input.BayCount = 3;
                    input.ColH = 350.0; input.ColB = 350.0; input.BeamH = 350.0; input.BeamB = 175.0;
                    break;
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.SubstationLightningMast:
                    input.Span = 3600.0; input.Length = 3600.0; input.Height = 24000.0; input.SubHeight = 4000.0; input.BayCount = 6;
                    input.ColH = 220.0; input.ColB = 220.0;
                    break;
                case ParametricStructureType.SteelSiloHopper:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.VerticalVesselSkirt:
                    input.Span = 6000.0; input.Length = 6000.0; input.Height = 9000.0; input.SubHeight = 3000.0; input.BayCount = 4;
                    break;

                // 管道支吊架族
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
                case ParametricStructureType.PipeSaddleSupport:
                case ParametricStructureType.PipeShoeSupport:
                    input.Span = 1200.0; input.Length = 600.0; input.Height = 1400.0; input.SubHeight = 600.0; input.BayCount = 1;
                    input.ColH = 120.0; input.ColB = 120.0; input.BeamH = 120.0; input.BeamB = 60.0; input.BraceH = 75.0; input.BraceB = 75.0;
                    input.PipeNominalDia = 200.0;
                    break;

                // 网架、网壳与空间桁架
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SpaceBarrelVaultTruss:
                case ParametricStructureType.SphericalDomeShell:
                    input.Span = 18000.0; input.Length = 12000.0; input.Height = 6000.0; input.SubHeight = 2000.0; input.BayCount = 4;
                    break;

                default:
                    break;
            }

            return input;
        }
    }

    /// <summary>
    /// 统一三维预览骨架生成器（中心线 + 截面轮廓 + 板件轮廓）。
    /// 零 AutoCAD 依赖，按构件族模板完整覆盖全部 122 类 ParametricStructureType。
    /// </summary>
    public static class StructureSkeletonBuilder
    {
        /// <summary>
        /// 标记第一批在 StructureSchematicControl 弹窗示意中优先消费统一骨架的重点构件族。
        /// 未在此名单中的类型无缝回退到 StructureSchematicControl 原有 case，保证零空白预览。
        /// </summary>
        public static bool IsSkeletonMigratedInSchematic(ParametricStructureType type)
        {
            switch (type)
            {
                // 1. 全部钢桥族（6 类）
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                case ParametricStructureType.SteelTiedArchBridge:
                case ParametricStructureType.SteelTrussGirderBridge:

                // 2. 门架/框架核心族
                case ParametricStructureType.PortalFrame:
                case ParametricStructureType.MultiSpanPortalFrame:
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                case ParametricStructureType.BracedFrame:
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.DoubleTierFrame:
                case ParametricStructureType.MultiBaySpaceFrame:

                // 3. 平台/梯道核心族
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.CantileverInspectionPlatform:
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.CrossoverStairBridge:

                // 4. 化工框架/塔架族
                case ParametricStructureType.HeatExchangerRackFrame:
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                case ParametricStructureType.MultiTierPipeRack:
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
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                case ParametricStructureType.SteelBridgePierCapBeam:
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
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// 按构件族模板生成完整三维结构骨架（覆盖全部 122 类 ParametricStructureType）。
        /// 保证对所有枚举值返回非空骨架（Members.Count &gt; 0）、无 NaN/Infinity、截面高宽 &gt; 0。
        /// </summary>
        public static StructureSkeleton BuildStructureSkeleton(SkeletonInput rawInput)
        {
            SkeletonInput src = rawInput ?? SkeletonInput.CreateDefaultFor(ParametricStructureType.PortalFrame);
            var ctx = new BuildContext(src);

            switch (src.StructureType)
            {
                // ==================== 一、钢桥族（6 类） ====================
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                case ParametricStructureType.SteelTiedArchBridge:
                case ParametricStructureType.SteelTrussGirderBridge:
                    BuildSteelBridgeFamily(ctx);
                    break;

                // ==================== 一-A、2.6.0 扩展 15 类参数化构件 ====================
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
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                case ParametricStructureType.SteelBridgePierCapBeam:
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
                    BuildExtendedComponentSegmentsFamily(ctx);
                    break;

                // ==================== 二、门式刚架与支撑框架族（10 类） ====================
                case ParametricStructureType.PortalFrame:
                case ParametricStructureType.MultiSpanPortalFrame:
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                case ParametricStructureType.BracedFrame:
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.GableEndWindColumnFrame:
                    BuildPortalAndBracedFrameFamily(ctx);
                    break;

                // ==================== 三、空间框架、化工构架与管廊族（8 类） ====================
                case ParametricStructureType.DoubleTierFrame:
                case ParametricStructureType.MultiBaySpaceFrame:
                case ParametricStructureType.MezzanineCompositeFrame:
                case ParametricStructureType.HeatExchangerRackFrame:
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                case ParametricStructureType.EnergyStoragePlatform:
                    BuildMultiTierAndIndustrialFrameFamily(ctx);
                    break;

                // ==================== 四、桁架、网架、网壳与空间大跨族（16 类） ====================
                case ParametricStructureType.RoofTruss:
                case ParametricStructureType.PipeBridgeTruss:
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SpaceBarrelVaultTruss:
                case ParametricStructureType.SphericalDomeShell:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                case ParametricStructureType.ConveyorGalleryTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                    BuildTrussAndSpaceGridFamily(ctx);
                    break;

                // ==================== 五、平台、托架、梯道与栏杆族（10 类） ====================
                case ParametricStructureType.CantileverBracket:
                case ParametricStructureType.SpacePlatform:
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.CantileverInspectionPlatform:
                case ParametricStructureType.SpiralStair:
                case ParametricStructureType.StraightStair:
                case ParametricStructureType.CrossoverStairBridge:
                case ParametricStructureType.SafetyCagedLadder:
                case ParametricStructureType.HandrailGuardrail:
                case ParametricStructureType.TankRoofHandrail:
                    BuildPlatformStairRailFamily(ctx);
                    break;

                // ==================== 六、单根型钢、板件与次构件族（21 类） ====================
                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.ArcSteelMember:
                case ParametricStructureType.SpiralSteelMember:
                case ParametricStructureType.SteelColumn:
                case ParametricStructureType.SteelPlate:
                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.LatticeLacedColumn:
                case ParametricStructureType.PurlinGirtSystem:
                case ParametricStructureType.MonorailHoistBeam:
                case ParametricStructureType.CraneRunwayGirder:
                case ParametricStructureType.CrossBracingFrame:
                case ParametricStructureType.GableEndColumn:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.RoofHorizontalBracing:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.KneeBraceStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.CurtainWallMullionFrame:
                case ParametricStructureType.BillboardTrafficPole:
                    BuildSingleAndSecondaryMemberFamily(ctx);
                    break;

                // ==================== 七、化工容器、塔器、火炬塔与筒仓族（10 类） ====================
                case ParametricStructureType.VesselSupport:
                case ParametricStructureType.TowerCircularPlatform:
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.PipeShoeSupport:
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.EquipmentSkidBase:
                case ParametricStructureType.SteelSiloHopper:
                case ParametricStructureType.FlareStackGuyedTower:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.WindTurbineTower:
                    BuildChemicalVesselAndTowerFamily(ctx);
                    break;

                // ==================== 八、变电站与新能源光伏族（13 类） ====================
                case ParametricStructureType.SubstationGantryFrame:
                case ParametricStructureType.CableTrenchSupport:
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
                    BuildSubstationAndPvFamily(ctx);
                    break;

                // ==================== 九、管道支吊架族（18 类） ====================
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
                case ParametricStructureType.PipeSaddleSupport:
                    BuildPipeSupportFamily(ctx);
                    break;

                // ==================== 十、区域组合构件族（10 类） ====================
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
                    BuildZoneAssemblyFamily(ctx);
                    break;

                default:
                    BuildFallbackFrame(ctx);
                    break;
            }

            if (ctx.Skeleton.Members.Count == 0)
            {
                BuildFallbackFrame(ctx);
            }

            return ctx.Skeleton;
        }

        // =========================================================================
        // 内部构建上下文（安全尺寸钳制 + 统一加杆/加板辅助）
        // =========================================================================

        private sealed class BuildContext
        {
            public readonly ParametricStructureType Type;
            public readonly double Span;
            public readonly double Length;
            public readonly double Height;
            public readonly double SubHeight;
            public readonly int BayCount;
            public readonly string ColSec;
            public readonly string BeamSec;
            public readonly string BraceSec;
            public readonly double ColH;
            public readonly double ColB;
            public readonly double BeamH;
            public readonly double BeamB;
            public readonly double BraceH;
            public readonly double BraceB;
            public readonly double PipeDia;
            public readonly double PlateT;
            public readonly StructureSkeleton Skeleton;

            public BuildContext(SkeletonInput src)
            {
                Type = src.StructureType;
                Span = SafeDim(src.Span, 6000.0, 100.0);
                Length = SafeDim(src.Length, 3000.0, 100.0);
                Height = SafeDim(src.Height, 4500.0, 100.0);
                SubHeight = SafeDim(src.SubHeight, Math.Max(800.0, Height * 0.45), 60.0);
                BayCount = src.BayCount < 1 ? 2 : (src.BayCount > 36 ? 36 : src.BayCount);

                ColSec = string.IsNullOrWhiteSpace(src.ColumnSection) ? "HW200x200x8x12" : src.ColumnSection;
                BeamSec = string.IsNullOrWhiteSpace(src.BeamSection) ? "HN250x125x6x9" : src.BeamSection;
                BraceSec = string.IsNullOrWhiteSpace(src.BraceSection) ? "L100x100x8" : src.BraceSection;

                ColH = SafeDim(src.ColH, 200.0, 20.0);
                ColB = SafeDim(src.ColB, 200.0, 20.0);
                BeamH = SafeDim(src.BeamH, 250.0, 20.0);
                BeamB = SafeDim(src.BeamB, 125.0, 20.0);
                BraceH = SafeDim(src.BraceH, 100.0, 16.0);
                BraceB = SafeDim(src.BraceB, 100.0, 16.0);
                PipeDia = SafeDim(src.PipeNominalDia, 150.0, 25.0);
                PlateT = SafeDim(src.PlateThickness, 12.0, 3.0);

                Skeleton = new StructureSkeleton
                {
                    StructureType = Type
                };
            }

            public void AddMember(
                double x0, double y0, double z0,
                double x1, double y1, double z1,
                SkeletonMemberRole role,
                double secH,
                double secB,
                string secName,
                SkeletonPoint3 upHint)
            {
                var p0 = new SkeletonPoint3(x0, y0, z0);
                var p1 = new SkeletonPoint3(x1, y1, z1);
                if (!p0.IsFinite() || !p1.IsFinite()) return;
                if (SkeletonPoint3.Distance(p0, p1) < 1e-2) return;

                double h = SafeDim(secH, 120.0, 12.0);
                double b = SafeDim(secB, 80.0, 10.0);
                SkeletonPoint3 hint = upHint.IsFinite() && upHint.LengthSquared > 1e-9
                    ? upHint
                    : SkeletonPoint3.UnitZ;

                Skeleton.Members.Add(new SkeletonMember
                {
                    Start = p0,
                    End = p1,
                    Role = role,
                    SectionHeightMm = h,
                    SectionWidthMm = b,
                    SectionName = secName ?? string.Empty,
                    UpHint = hint
                });
            }

            public void AddCol(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Column, ColH, ColB, ColSec, SkeletonPoint3.UnitX);
            }

            public void AddBeam(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.MainBeam, BeamH, BeamB, BeamSec, SkeletonPoint3.UnitZ);
            }

            public void AddSubBeam(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.SecondaryBeam, Math.Max(60.0, BeamH * 0.72), Math.Max(40.0, BeamB * 0.72), BeamSec, SkeletonPoint3.UnitZ);
            }

            public void AddBrace(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Brace, BraceH, BraceB, BraceSec, SkeletonPoint3.UnitZ);
            }

            public void AddChord(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Chord, BeamH, BeamB, BeamSec, SkeletonPoint3.UnitZ);
            }

            public void AddWeb(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Web, BraceH, BraceB, BraceSec, SkeletonPoint3.UnitZ);
            }

            public void AddRail(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Rail, 48.0, 48.0, "P48x3.5", SkeletonPoint3.UnitZ);
            }

            public void AddCable(double x0, double y0, double z0, double x1, double y1, double z1)
            {
                AddMember(x0, y0, z0, x1, y1, z1, SkeletonMemberRole.Cable, 36.0, 36.0, "CABLE36", SkeletonPoint3.UnitZ);
            }

            public void AddPlateRectXY(double x0, double y0, double x1, double y1, double z, double thickness = 0.0)
            {
                double t = thickness > 0.0 ? thickness : PlateT;
                var plate = new SkeletonPlate
                {
                    ThicknessMm = t,
                    Role = SkeletonMemberRole.PlateEdge
                };
                plate.Vertices.Add(new SkeletonPoint3(x0, y0, z));
                plate.Vertices.Add(new SkeletonPoint3(x1, y0, z));
                plate.Vertices.Add(new SkeletonPoint3(x1, y1, z));
                plate.Vertices.Add(new SkeletonPoint3(x0, y1, z));
                Skeleton.Plates.Add(plate);
            }

            public void AddRingXY(double cx, double cy, double z, double r, int segs, SkeletonMemberRole role, double secH, double secB, string secName)
            {
                int n = Math.Max(8, segs);
                for (int i = 0; i < n; i++)
                {
                    double a0 = 2.0 * Math.PI * i / n;
                    double a1 = 2.0 * Math.PI * (i + 1) / n;
                    AddMember(
                        cx + r * Math.Cos(a0), cy + r * Math.Sin(a0), z,
                        cx + r * Math.Cos(a1), cy + r * Math.Sin(a1), z,
                        role, secH, secB, secName, SkeletonPoint3.UnitZ);
                }
            }
        }

        private static double SafeDim(double value, double fallback, double minVal)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value <= 1e-6)
                return Math.Max(fallback, minVal);
            return value < minVal ? minVal : value;
        }

        private static double Clamp(double v, double min, double max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        // =========================================================================
        // 1. 钢桥族（6 类）：复用 SteelBridgeGeometryHelper，保证与 3D 实体/拆件同源
        // =========================================================================

        private static void BuildSteelBridgeFamily(BuildContext c)
        {
            List<BridgeMemberSegment> segs = SteelBridgeGeometryHelper.BuildBridgeMemberSegments(
                c.Type, c.Span, c.Length, c.Height, c.BayCount);
            AppendSegmentsToContext(c, segs);
        }

        private static void BuildExtendedComponentSegmentsFamily(BuildContext c)
        {
            List<BridgeMemberSegment> segs = ExtendedComponentGeometryHelper.BuildComponentMemberSegments(
                c.Type, c.Span, c.Length, c.Height, c.BayCount);
            AppendSegmentsToContext(c, segs);
        }

        private static void AppendSegmentsToContext(BuildContext c, List<BridgeMemberSegment> segs)
        {

            for (int i = 0; i < segs.Count; i++)
            {
                BridgeMemberSegment seg = segs[i];
                SkeletonMemberRole role;
                double secH, secB;
                string secName;

                if (seg.ProfileRole == 0)
                {
                    role = SkeletonMemberRole.Column;
                    secH = c.ColH; secB = c.ColB; secName = c.ColSec;
                }
                else if (seg.ProfileRole == 1)
                {
                    role = c.Type == ParametricStructureType.SteelTrussGirderBridge
                        ? SkeletonMemberRole.Chord
                        : SkeletonMemberRole.MainBeam;
                    secH = c.BeamH; secB = c.BeamB; secName = c.BeamSec;
                }
                else
                {
                    bool isHanger = c.Type == ParametricStructureType.SteelTiedArchBridge
                        && seg.Name != null && seg.Name.IndexOf("吊杆", StringComparison.Ordinal) >= 0;
                    role = isHanger
                        ? SkeletonMemberRole.Cable
                        : (c.Type == ParametricStructureType.SteelTrussGirderBridge ? SkeletonMemberRole.Web : SkeletonMemberRole.Brace);
                    secH = isHanger ? Math.Max(40.0, c.BraceH * 0.4) : c.BraceH;
                    secB = isHanger ? Math.Max(40.0, c.BraceB * 0.4) : c.BraceB;
                    secName = c.BraceSec;
                }

                c.AddMember(seg.X0, seg.Y0, seg.Z0, seg.X1, seg.Y1, seg.Z1, role, secH, secB, secName, SkeletonPoint3.UnitZ);
            }

            // 附加桥面板轮廓，使桥面与钢箱梁/桁架/拱桥立面层次清晰
            SkeletonPoint3 min, max;
            if (c.Skeleton.GetBounds(out min, out max))
            {
                double deckZ = SteelBridgeGeometryHelper.IsSteelBoxGirderBridge(c.Type)
                    ? max.Z
                    : (min.Z + Math.Min(400.0, (max.Z - min.Z) * 0.1));
                c.AddPlateRectXY(min.X, min.Y, max.X, max.Y, deckZ, Math.Max(16.0, c.PlateT));
            }
        }

        // =========================================================================
        // 2. 门式刚架与支撑框架族（10 类）
        // =========================================================================

        private static void BuildPortalAndBracedFrameFamily(BuildContext c)
        {
            double span = c.Span;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.PortalFrame:
                {
                    double ridgeRise = Math.Min(Math.Max(span * 0.06, 300.0), h * 0.35);
                    double ridgeZ = h + ridgeRise;
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, h, span * 0.5, 0, ridgeZ);
                    c.AddBeam(span * 0.5, 0, ridgeZ, span, 0, h);
                    // 腋部加劲斜撑示意
                    double haunch = Math.Min(span * 0.12, 1200.0);
                    c.AddBrace(0, 0, h - haunch * 0.45, haunch, 0, h + ridgeRise * (haunch / (span * 0.5)));
                    c.AddBrace(span, 0, h - haunch * 0.45, span - haunch, 0, h + ridgeRise * (haunch / (span * 0.5)));
                    break;
                }
                case ParametricStructureType.MultiSpanPortalFrame:
                {
                    int spans = (int)Clamp(c.BayCount, 2, 6);
                    double bayW = span / spans;
                    double rise = Math.Min(Math.Max(bayW * 0.06, 250.0), h * 0.3);
                    for (int i = 0; i <= spans; i++)
                    {
                        double x = i * bayW;
                        c.AddCol(x, 0, 0, x, 0, h);
                        if (i < spans)
                        {
                            double xm = x + bayW * 0.5;
                            c.AddBeam(x, 0, h, xm, 0, h + rise);
                            c.AddBeam(xm, 0, h + rise, x + bayW, 0, h);
                        }
                    }
                    break;
                }
                case ParametricStructureType.SingleSlopePortalFrame:
                {
                    double rise = Clamp(subH, span * 0.04, h * 0.45);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h + rise);
                    c.AddBeam(0, 0, h, span, 0, h + rise);
                    double knee = Math.Min(span * 0.1, 1000.0);
                    c.AddBrace(0, 0, h - knee * 0.5, knee, 0, h + rise * (knee / span));
                    c.AddBrace(span, 0, h + rise - knee * 0.5, span - knee, 0, h + rise * (1.0 - knee / span));
                    break;
                }
                case ParametricStructureType.HighLowSpanPortalFrame:
                {
                    double highSpan = span * 0.6;
                    double highH = h;
                    double lowH = Clamp(subH, h * 0.5, h * 0.82);
                    double highRise = Math.Max(300.0, highSpan * 0.05);
                    c.AddCol(0, 0, 0, 0, 0, highH);
                    c.AddCol(highSpan, 0, 0, highSpan, 0, highH);
                    c.AddCol(span, 0, 0, span, 0, lowH);
                    c.AddBeam(0, 0, highH, highSpan * 0.5, 0, highH + highRise);
                    c.AddBeam(highSpan * 0.5, 0, highH + highRise, highSpan, 0, highH);
                    c.AddBeam(highSpan, 0, lowH + 250.0, span, 0, lowH);
                    c.AddBrace(highSpan, 0, lowH * 0.75, highSpan + (span - highSpan) * 0.2, 0, lowH + 200.0);
                    break;
                }
                case ParametricStructureType.CranePortalFrame:
                {
                    double ridgeZ = h + Math.Max(350.0, span * 0.06);
                    double corbelZ = Clamp(subH, h * 0.55, h - 1200.0);
                    double corbelL = Math.Min(span * 0.08, 750.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, h, span * 0.5, 0, ridgeZ);
                    c.AddBeam(span * 0.5, 0, ridgeZ, span, 0, h);
                    // 双侧吊车牛腿与吊车桥架示意
                    c.AddBeam(0, 0, corbelZ, corbelL, 0, corbelZ);
                    c.AddBrace(0, 0, corbelZ - corbelL * 0.65, corbelL, 0, corbelZ);
                    c.AddBeam(span, 0, corbelZ, span - corbelL, 0, corbelZ);
                    c.AddBrace(span, 0, corbelZ - corbelL * 0.65, span - corbelL, 0, corbelZ);
                    c.AddSubBeam(corbelL, 0, corbelZ + 220.0, span - corbelL, 0, corbelZ + 220.0);
                    break;
                }
                case ParametricStructureType.SkylightPortalFrame:
                {
                    double ridgeRise = Math.Max(350.0, span * 0.06);
                    double ridgeZ = h + ridgeRise;
                    double skyW = Clamp(span * 0.26, 1800.0, span * 0.45);
                    double skyH = Clamp(subH, 900.0, 2600.0);
                    double xL = span * 0.5 - skyW * 0.5;
                    double xR = span * 0.5 + skyW * 0.5;
                    double baseZ = h + ridgeRise * (xL / (span * 0.5));
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, h, span * 0.5, 0, ridgeZ);
                    c.AddBeam(span * 0.5, 0, ridgeZ, span, 0, h);
                    // 屋脊天窗架
                    c.AddSubBeam(xL, 0, baseZ, xL, 0, baseZ + skyH);
                    c.AddSubBeam(xR, 0, baseZ, xR, 0, baseZ + skyH);
                    c.AddSubBeam(xL, 0, baseZ + skyH, span * 0.5, 0, baseZ + skyH + skyW * 0.12);
                    c.AddSubBeam(span * 0.5, 0, baseZ + skyH + skyW * 0.12, xR, 0, baseZ + skyH);
                    c.AddBrace(xL, 0, baseZ, xR, 0, baseZ + skyH);
                    break;
                }
                case ParametricStructureType.BracedFrame:
                {
                    double midZ = Clamp(subH, h * 0.35, h - 400.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(0, 0, midZ, span, 0, midZ);
                    c.AddBrace(0, 0, 0, span * 0.5, 0, midZ);
                    c.AddBrace(span, 0, 0, span * 0.5, 0, midZ);
                    c.AddBrace(0, 0, midZ, span * 0.5, 0, h);
                    c.AddBrace(span, 0, midZ, span * 0.5, 0, h);
                    break;
                }
                case ParametricStructureType.EccentricBracedFrame:
                {
                    double linkHalf = Clamp(span * 0.1, 300.0, 900.0);
                    double midZ = Clamp(subH, h * 0.4, h - 600.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, midZ, span, 0, midZ);
                    c.AddBeam(0, 0, h, span, 0, h);
                    // 偏心耗能连梁段（左右斜撑留出 2*linkHalf 偏心距）
                    c.AddBrace(0, 0, 0, span * 0.5 - linkHalf, 0, midZ);
                    c.AddBrace(span, 0, 0, span * 0.5 + linkHalf, 0, midZ);
                    c.AddBrace(0, 0, midZ, span * 0.5 - linkHalf, 0, h);
                    c.AddBrace(span, 0, midZ, span * 0.5 + linkHalf, 0, h);
                    break;
                }
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                {
                    int floors = (int)Clamp(c.BayCount, 2, 4);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    for (int f = 1; f <= floors; f++)
                    {
                        double z0 = h * (f - 1) / floors;
                        double z1 = h * f / floors;
                        c.AddBeam(0, 0, z1, span, 0, z1);
                        // BRB 屈曲约束支撑人字形布置
                        c.AddBrace(0, 0, z0, span * 0.5, 0, z1);
                        c.AddBrace(span, 0, z0, span * 0.5, 0, z1);
                    }
                    break;
                }
                case ParametricStructureType.GableEndWindColumnFrame:
                {
                    int bays = (int)Clamp(c.BayCount, 2, 6);
                    double roofRise = Math.Max(300.0, subH);
                    double ridgeZ = h + roofRise;
                    c.AddBeam(0, 0, h, span * 0.5, 0, ridgeZ);
                    c.AddBeam(span * 0.5, 0, ridgeZ, span, 0, h);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        double frac = 1.0 - Math.Abs(2.0 * i / bays - 1.0);
                        c.AddCol(x, 0, 0, x, 0, h + roofRise * frac);
                    }
                    int girts = (int)Clamp(Math.Floor(h / 2000.0), 2, 4);
                    for (int g = 1; g <= girts; g++)
                    {
                        double z = h * g / (girts + 1);
                        c.AddSubBeam(0, 0, z, span, 0, z);
                    }
                    break;
                }
            }
        }

        // =========================================================================
        // 3. 多层框架、化工设备构架与管廊族（8 类）
        // =========================================================================

        private static void BuildMultiTierAndIndustrialFrameFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.DoubleTierFrame:
                {
                    double tier1Z = Clamp(subH, h * 0.42, h - 500.0);
                    double knee = Math.Min(span * 0.18, 500.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, tier1Z, span, 0, tier1Z);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBrace(0, 0, tier1Z - knee, knee, 0, tier1Z);
                    c.AddBrace(span, 0, tier1Z - knee, span - knee, 0, tier1Z);
                    break;
                }
                case ParametricStructureType.MultiBaySpaceFrame:
                case ParametricStructureType.MezzanineCompositeFrame:
                case ParametricStructureType.EnergyStoragePlatform:
                {
                    int bx = (int)Clamp(c.BayCount, 1, 4);
                    int by = c.Type == ParametricStructureType.EnergyStoragePlatform ? 1 : (int)Clamp(Math.Round(len / 4000.0), 1, 3);
                    int floors = c.Type == ParametricStructureType.MultiBaySpaceFrame ? 2 : 1;
                    for (int ix = 0; ix <= bx; ix++)
                    {
                        double x = span * ix / bx;
                        for (int iy = 0; iy <= by; iy++)
                        {
                            double y = len * iy / by;
                            c.AddCol(x, y, 0, x, y, h);
                        }
                    }
                    for (int f = 1; f <= floors; f++)
                    {
                        double z = h * f / floors;
                        for (int iy = 0; iy <= by; iy++)
                            c.AddBeam(0, len * iy / by, z, span, len * iy / by, z);
                        for (int ix = 0; ix <= bx; ix++)
                            c.AddBeam(span * ix / bx, 0, z, span * ix / bx, len, z);
                        c.AddSubBeam(0, len * 0.5, z, span, len * 0.5, z);
                    }
                    c.AddBrace(0, 0, 0, 0, len / by, h / floors);
                    c.AddBrace(span, 0, 0, span, len / by, h / floors);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.HeatExchangerRackFrame:
                {
                    double z1 = Clamp(subH, h * 0.35, h * 0.65);
                    double[] xs = new[] { 0.0, span };
                    double[] ys = new[] { 0.0, len };
                    for (int i = 0; i < xs.Length; i++)
                    {
                        for (int j = 0; j < ys.Length; j++)
                            c.AddCol(xs[i], ys[j], 0, xs[i], ys[j], h);
                        c.AddBeam(xs[i], 0, z1, xs[i], len, z1);
                        c.AddBeam(xs[i], 0, h, xs[i], len, h);
                    }
                    for (int j = 0; j < ys.Length; j++)
                    {
                        c.AddBeam(0, ys[j], z1, span, ys[j], z1);
                        c.AddBeam(0, ys[j], h, span, ys[j], h);
                    }
                    // 柱间支撑与顶部抽芯单轨吊梁
                    c.AddBrace(0, 0, 0, 0, len, z1);
                    c.AddBrace(span, 0, 0, span, len, z1);
                    double hoistZ = h + Math.Max(800.0, c.BeamH * 3.0);
                    c.AddCol(0, len * 0.5, h, 0, len * 0.5, hoistZ);
                    c.AddCol(span, len * 0.5, h, span, len * 0.5, hoistZ);
                    c.AddBeam(-Math.Min(1500.0, span * 0.22), len * 0.5, hoistZ, span + Math.Min(800.0, span * 0.12), len * 0.5, hoistZ);
                    c.AddPlateRectXY(0, 0, span, len, z1);
                    break;
                }
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                {
                    int bays = (int)Clamp(c.BayCount, 2, 5);
                    int tiers = c.Type == ParametricStructureType.ColdBoxSteelFrame ? 4 : 3;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddCol(x, len, 0, x, len, h);
                        for (int t = 1; t <= tiers; t++)
                        {
                            double z = h * t / tiers;
                            c.AddBeam(x, 0, z, x, len, z);
                        }
                    }
                    for (int t = 1; t <= tiers; t++)
                    {
                        double z = h * t / tiers;
                        c.AddSubBeam(0, 0, z, span, 0, z);
                        c.AddSubBeam(0, len, z, span, len, z);
                    }
                    // 端跨竖向剪刀撑
                    double bLen = span / bays;
                    c.AddBrace(0, 0, 0, bLen, 0, h / tiers);
                    c.AddBrace(bLen, 0, 0, 0, 0, h / tiers);
                    c.AddBrace(0, len, 0, bLen, len, h / tiers);
                    c.AddBrace(bLen, len, 0, 0, len, h / tiers);
                    break;
                }
            }
        }

        // =========================================================================
        // 4. 桁架、网架、网壳与空间大跨族（16 类）
        // =========================================================================

        private static void BuildTrussAndSpaceGridFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.RoofTruss:
                {
                    double ridgeZ = h + Math.Max(subH, span * 0.1);
                    int halfPanels = (int)Clamp(c.BayCount, 2, 6);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddChord(0, 0, h, span, 0, h);
                    c.AddChord(0, 0, h, span * 0.5, 0, ridgeZ);
                    c.AddChord(span * 0.5, 0, ridgeZ, span, 0, h);
                    for (int i = 1; i < halfPanels * 2; i++)
                    {
                        double x = span * i / (halfPanels * 2);
                        double frac = 1.0 - Math.Abs(2.0 * i / (halfPanels * 2) - 1.0);
                        double zTop = h + (ridgeZ - h) * frac;
                        c.AddWeb(x, 0, h, x, 0, zTop);
                        if (i < halfPanels * 2 - 1)
                        {
                            double xNext = span * (i + 1) / (halfPanels * 2);
                            double fNext = 1.0 - Math.Abs(2.0 * (i + 1) / (halfPanels * 2) - 1.0);
                            c.AddWeb(x, 0, h, xNext, 0, h + (ridgeZ - h) * fNext);
                        }
                    }
                    break;
                }
                case ParametricStructureType.PipeBridgeTruss:
                case ParametricStructureType.ConveyorGalleryTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                {
                    double zBot = c.Type == ParametricStructureType.PipeBridgeTruss ? 0.0 : h;
                    double trussH = c.Type == ParametricStructureType.PipeBridgeTruss
                        ? Math.Max(h, 1500.0)
                        : Clamp(subH, 1800.0, 4000.0);
                    double zTop = zBot + trussH;
                    int panels = (int)Clamp(Math.Round(span / Math.Max(trussH, 1500.0)), 4, 12);
                    double step = span / panels;

                    if (zBot > 100.0)
                    {
                        c.AddCol(0, 0, 0, 0, 0, zBot);
                        c.AddCol(0, len, 0, 0, len, zBot);
                        c.AddCol(span, 0, 0, span, 0, zBot);
                        c.AddCol(span, len, 0, span, len, zBot);
                    }
                    c.AddChord(0, 0, zBot, span, 0, zBot);
                    c.AddChord(0, len, zBot, span, len, zBot);
                    c.AddChord(0, 0, zTop, span, 0, zTop);
                    c.AddChord(0, len, zTop, span, len, zTop);
                    for (int i = 0; i <= panels; i++)
                    {
                        double x = i * step;
                        c.AddWeb(x, 0, zBot, x, 0, zTop);
                        c.AddWeb(x, len, zBot, x, len, zTop);
                        c.AddSubBeam(x, 0, zBot, x, len, zBot);
                        c.AddSubBeam(x, 0, zTop, x, len, zTop);
                        if (i < panels)
                        {
                            c.AddWeb(x, 0, zBot, (i + 1) * step, 0, zTop);
                            c.AddWeb(x, len, zBot, (i + 1) * step, len, zTop);
                        }
                    }
                    c.AddPlateRectXY(0, 0, span, len, zBot);
                    break;
                }
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                {
                    int nx = (int)Clamp(c.BayCount, 2, 6);
                    int ny = (int)Clamp(Math.Round(len / Math.Max(span / nx, 1200.0)), 2, 5);
                    double gridH = Clamp(subH, 800.0, 2600.0);
                    double zBot = h;
                    double zTop = h + gridH;
                    double dx = span / nx;
                    double dy = len / ny;

                    // 四角支承柱
                    c.AddCol(0, 0, 0, 0, 0, zBot);
                    c.AddCol(span, 0, 0, span, 0, zBot);
                    c.AddCol(0, len, 0, 0, len, zBot);
                    c.AddCol(span, len, 0, span, len, zBot);

                    // 上弦网格
                    for (int ix = 0; ix <= nx; ix++)
                        c.AddChord(ix * dx, 0, zTop, ix * dx, len, zTop);
                    for (int iy = 0; iy <= ny; iy++)
                        c.AddChord(0, iy * dy, zTop, span, iy * dy, zTop);

                    // 下弦与斜腹杆（四角锥错位节点）
                    for (int ix = 0; ix < nx; ix++)
                    {
                        for (int iy = 0; iy < ny; iy++)
                        {
                            double bx = (ix + 0.5) * dx;
                            double by = (iy + 0.5) * dy;
                            c.AddWeb(bx, by, zBot, ix * dx, iy * dy, zTop);
                            c.AddWeb(bx, by, zBot, (ix + 1) * dx, iy * dy, zTop);
                            c.AddWeb(bx, by, zBot, (ix + 1) * dx, (iy + 1) * dy, zTop);
                            c.AddWeb(bx, by, zBot, ix * dx, (iy + 1) * dy, zTop);
                            if (ix + 1 < nx)
                                c.AddChord(bx, by, zBot, (ix + 1.5) * dx, by, zBot);
                            if (iy + 1 < ny)
                                c.AddChord(bx, by, zBot, bx, (iy + 1.5) * dy, zBot);
                        }
                    }
                    break;
                }
                case ParametricStructureType.SpaceBarrelVaultTruss:
                {
                    int segs = 8;
                    int rows = 3;
                    double archR = Clamp(subH, span * 0.18, span * 0.42);
                    for (int r = 0; r <= rows; r++)
                    {
                        double y = len * r / rows;
                        c.AddCol(0, y, 0, 0, y, h);
                        c.AddCol(span, y, 0, span, y, h);
                        for (int i = 0; i < segs; i++)
                        {
                            double x0 = span * i / segs, x1 = span * (i + 1) / segs;
                            double z0 = h + Math.Sin(Math.PI * i / segs) * archR;
                            double z1 = h + Math.Sin(Math.PI * (i + 1) / segs) * archR;
                            c.AddChord(x0, y, z0, x1, y, z1);
                            if (r < rows)
                            {
                                double yNext = len * (r + 1) / rows;
                                c.AddWeb(x0, y, z0, x0, yNext, z0);
                                c.AddWeb(x0, y, z0, x1, yNext, z1);
                            }
                        }
                    }
                    break;
                }
                case ParametricStructureType.SphericalDomeShell:
                {
                    double radius = span * 0.5;
                    double domeH = Clamp(subH, radius * 0.25, radius * 0.75);
                    int rings = 3;
                    int radials = 10;
                    for (int k = 1; k <= rings; k++)
                    {
                        double frac = (double)k / rings;
                        double rk = radius * frac;
                        double zk = h + domeH * Math.Cos(frac * Math.PI * 0.5);
                        c.AddRingXY(0, 0, zk, rk, radials, SkeletonMemberRole.Chord, c.BeamH * 0.7, c.BeamB * 0.7, c.BeamSec);
                        double rPrev = radius * (k - 1) / rings;
                        double zPrev = h + domeH * Math.Cos(((double)(k - 1) / rings) * Math.PI * 0.5);
                        for (int i = 0; i < radials; i++)
                        {
                            double a = 2.0 * Math.PI * i / radials;
                            c.AddWeb(rPrev * Math.Cos(a), rPrev * Math.Sin(a), zPrev, rk * Math.Cos(a), rk * Math.Sin(a), zk);
                        }
                    }
                    break;
                }
                case ParametricStructureType.BeamStringStructure:
                {
                    int struts = (int)Clamp(c.BayCount + 1, 3, 7);
                    double sag = Clamp(subH, span * 0.06, span * 0.16);
                    double archRise = sag * 0.45;
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    double prevX = 0.0, prevTopZ = h, prevBotZ = h;
                    for (int i = 1; i <= struts + 1; i++)
                    {
                        double t = (double)i / (struts + 1);
                        double x = span * t;
                        double topZ = h + Math.Sin(Math.PI * t) * archRise;
                        double botZ = h - Math.Sin(Math.PI * t) * sag;
                        c.AddChord(prevX, 0, prevTopZ, x, 0, topZ);
                        c.AddCable(prevX, 0, prevBotZ, x, 0, botZ);
                        if (i <= struts)
                            c.AddWeb(x, 0, botZ, x, 0, topZ);
                        prevX = x; prevTopZ = topZ; prevBotZ = botZ;
                    }
                    break;
                }
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                {
                    double trussH = Clamp(subH, 900.0, Math.Max(h, 3000.0));
                    int panels = (int)Clamp(c.BayCount * 2, 4, 10);
                    double step = span / panels;
                    bool isTri = c.Type == ParametricStructureType.TriangularPipeTruss;
                    double halfW = Math.Min(len * 0.5, trussH * 0.55);

                    if (isTri)
                    {
                        c.AddChord(0, -halfW, trussH, span, -halfW, trussH);
                        c.AddChord(0, halfW, trussH, span, halfW, trussH);
                        c.AddChord(0, 0, 0, span, 0, 0);
                        for (int i = 0; i <= panels; i++)
                        {
                            double x = i * step;
                            c.AddWeb(x, -halfW, trussH, x, halfW, trussH);
                            c.AddWeb(x, -halfW, trussH, x, 0, 0);
                            c.AddWeb(x, halfW, trussH, x, 0, 0);
                            if (i < panels)
                            {
                                c.AddWeb(x, 0, 0, (i + 1) * step, -halfW, trussH);
                                c.AddWeb(x, 0, 0, (i + 1) * step, halfW, trussH);
                            }
                        }
                    }
                    else
                    {
                        c.AddChord(0, 0, 0, span, 0, 0);
                        c.AddChord(0, 0, trussH, span, 0, trussH);
                        for (int i = 0; i <= panels; i++)
                        {
                            double x = i * step;
                            c.AddWeb(x, 0, 0, x, 0, trussH);
                            if (i < panels)
                            {
                                if (i % 2 == 0) c.AddWeb(x, 0, 0, (i + 1) * step, 0, trussH);
                                else c.AddWeb(x, 0, trussH, (i + 1) * step, 0, 0);
                            }
                        }
                    }
                    break;
                }
            }
        }

        // =========================================================================
        // 5. 平台、托架、梯道与栏杆族（10 类）
        // =========================================================================

        private static void BuildPlatformStairRailFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.CantileverBracket:
                {
                    double drop = Clamp(subH, 400.0, h - 150.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBrace(0, 0, h - drop, span * 0.88, 0, h);
                    break;
                }
                case ParametricStructureType.SpacePlatform:
                {
                    double railH = Clamp(subH, 1050.0, 1300.0);
                    double topZ = h + railH;
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddCol(span, len, 0, span, len, h);
                    c.AddCol(0, len, 0, 0, len, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(span, 0, h, span, len, h);
                    c.AddBeam(span, len, h, 0, len, h);
                    c.AddBeam(0, len, h, 0, 0, h);
                    c.AddSubBeam(0, len / 3.0, h, span, len / 3.0, h);
                    c.AddSubBeam(0, len * 2.0 / 3.0, h, span, len * 2.0 / 3.0, h);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    // 四周护栏立柱与扶手
                    c.AddRail(0, 0, h, 0, 0, topZ);
                    c.AddRail(span, 0, h, span, 0, topZ);
                    c.AddRail(span, len, h, span, len, topZ);
                    c.AddRail(0, len, h, 0, len, topZ);
                    c.AddRail(0, 0, topZ, span, 0, topZ);
                    c.AddRail(span, 0, topZ, span, len, topZ);
                    c.AddRail(span, len, topZ, 0, len, topZ);
                    c.AddRail(0, len, topZ, 0, 0, topZ);
                    break;
                }
                case ParametricStructureType.CantileverWalkway:
                case ParametricStructureType.CantileverInspectionPlatform:
                {
                    int bCount = (int)Clamp(Math.Ceiling(span / 1800.0) + 1, 2, 8);
                    double pitch = span / (bCount - 1);
                    double railH = Clamp(subH, 1050.0, 1250.0);
                    double drop = Math.Min(len * 0.75, Math.Max(h * 0.35, 500.0));
                    for (int i = 0; i < bCount; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, 0, Math.Max(0.0, h - drop - 200.0), x, 0, h + railH);
                        c.AddBeam(x, 0, h, x, len, h);
                        c.AddBrace(x, 0, h - drop, x, len * 0.88, h);
                        c.AddRail(x, len, h, x, len, h + railH);
                    }
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(0, len, h, span, len, h);
                    c.AddRail(0, len, h + railH, span, len, h + railH);
                    c.AddRail(0, len, h + railH * 0.52, span, len, h + railH * 0.52);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.SpiralStair:
                {
                    double outerR = Math.Max(span * 0.5, 900.0);
                    double innerR = Math.Max(outerR - len, 320.0);
                    double totalRad = Clamp(subH, 90.0, 360.0) * Math.PI / 180.0;
                    int steps = (int)Clamp(Math.Round(h / 240.0), 8, 24);
                    double railH = 1050.0;
                    c.AddCol(0, 0, 0, 0, 0, h + railH);
                    for (int i = 0; i < steps; i++)
                    {
                        double t0 = (double)i / steps;
                        double t1 = (double)(i + 1) / steps;
                        double a0 = t0 * totalRad, a1 = t1 * totalRad;
                        double z0 = t0 * h, z1 = t1 * h;
                        c.AddBeam(outerR * Math.Cos(a0), outerR * Math.Sin(a0), z0, outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1);
                        c.AddSubBeam(innerR * Math.Cos(a1), innerR * Math.Sin(a1), z1, outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1);
                        c.AddRail(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1, outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1 + railH);
                        c.AddRail(outerR * Math.Cos(a0), outerR * Math.Sin(a0), z0 + railH, outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1 + railH);
                    }
                    break;
                }
                case ParametricStructureType.StraightStair:
                {
                    double w = Math.Max(len, 700.0);
                    double railH = Clamp(subH, 1000.0, 1200.0);
                    c.AddBeam(0, 0, 0, span, 0, h);
                    c.AddBeam(0, w, 0, span, w, h);
                    c.AddRail(0, 0, railH, span, 0, h + railH);
                    c.AddRail(0, w, railH, span, w, h + railH);
                    c.AddRail(0, 0, 0, 0, 0, railH);
                    c.AddRail(0, w, 0, 0, w, railH);
                    c.AddRail(span, 0, h, span, 0, h + railH);
                    c.AddRail(span, w, h, span, w, h + railH);
                    int steps = (int)Clamp(Math.Round(h / 220.0), 5, 18);
                    for (int i = 1; i <= steps; i++)
                    {
                        double t = (double)i / steps;
                        c.AddSubBeam(span * t, 0, h * t, span * t, w, h * t);
                    }
                    break;
                }
                case ParametricStructureType.CrossoverStairBridge:
                {
                    double run = Clamp(h * 1.05, 1000.0, span * 0.36);
                    double platLen = Math.Max(1000.0, span - 2.0 * run);
                    double x1 = run, x2 = run + platLen;
                    double railH = Clamp(subH, 1050.0, 1200.0);
                    double[] ys = new[] { 0.0, len };
                    for (int j = 0; j < ys.Length; j++)
                    {
                        double y = ys[j];
                        c.AddBeam(0, y, 0, x1, y, h);
                        c.AddBeam(x1, y, h, x2, y, h);
                        c.AddBeam(x2, y, h, x2 + run, y, 0);
                        c.AddCol(x1, y, 0, x1, y, h);
                        c.AddCol(x2, y, 0, x2, y, h);
                        c.AddRail(0, y, railH, x1, y, h + railH);
                        c.AddRail(x1, y, h + railH, x2, y, h + railH);
                        c.AddRail(x2, y, h + railH, x2 + run, y, railH);
                    }
                    c.AddPlateRectXY(x1, 0, x2, len, h);
                    break;
                }
                case ParametricStructureType.SafetyCagedLadder:
                {
                    double w = Math.Max(span, 450.0);
                    double topExt = 1100.0;
                    c.AddCol(0, 0, 0, 0, 0, h + topExt);
                    c.AddCol(w, 0, 0, w, 0, h + topExt);
                    int rungs = (int)Clamp(Math.Floor(h / 300.0), 5, 24);
                    for (int i = 1; i <= rungs; i++)
                        c.AddSubBeam(0, 0, i * 300.0, w, 0, i * 300.0);
                    double cageStart = Clamp(subH, 1800.0, Math.Max(2000.0, h - 600.0));
                    double cageR = Math.Max(len * 0.5, 360.0);
                    c.AddRingXY(w * 0.5, -cageR, cageStart, cageR, 10, SkeletonMemberRole.Rail, 40.0, 40.0, "FL40x5");
                    c.AddRingXY(w * 0.5, -cageR, h + topExt, cageR, 10, SkeletonMemberRole.Rail, 40.0, 40.0, "FL40x5");
                    c.AddRail(w * 0.5, -cageR * 2.0, cageStart, w * 0.5, -cageR * 2.0, h + topExt);
                    break;
                }
                case ParametricStructureType.HandrailGuardrail:
                {
                    int posts = (int)Clamp(Math.Ceiling(span / 1100.0) + 1, 2, 12);
                    double pitch = span / (posts - 1);
                    c.AddRail(0, 0, h, span, 0, h);
                    c.AddRail(0, 0, h * 0.52, span, 0, h * 0.52);
                    c.AddSubBeam(0, 0, 80.0, span, 0, 80.0);
                    for (int i = 0; i < posts; i++)
                        c.AddRail(i * pitch, 0, 0, i * pitch, 0, h);
                    break;
                }
                case ParametricStructureType.TankRoofHandrail:
                {
                    double r = Math.Max(span * 0.5, 800.0);
                    int segs = 12;
                    c.AddRingXY(0, 0, h, r, segs, SkeletonMemberRole.Rail, 48.0, 48.0, "P48x3.5");
                    c.AddRingXY(0, 0, h * 0.52, r, segs, SkeletonMemberRole.Rail, 38.0, 38.0, "P38x3.0");
                    for (int i = 0; i < segs; i += 2)
                    {
                        double a = 2.0 * Math.PI * i / segs;
                        c.AddRail(r * Math.Cos(a), r * Math.Sin(a), 0, r * Math.Cos(a), r * Math.Sin(a), h);
                    }
                    break;
                }
            }
        }

        // =========================================================================
        // 6. 单根型钢、板件与次构件族（21 类）
        // =========================================================================

        private static void BuildSingleAndSecondaryMemberFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.LinearSteelMember:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                    c.AddBeam(0, 0, 0, span, 0, 0);
                    break;

                case ParametricStructureType.ArcSteelMember:
                {
                    double r = Math.Max(span * 0.5, 400.0);
                    int segs = 16;
                    double sweep = Math.PI;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = sweep * i / segs;
                        double a1 = sweep * (i + 1) / segs;
                        c.AddBeam(r * Math.Cos(a0), r * Math.Sin(a0), 0, r * Math.Cos(a1), r * Math.Sin(a1), 0);
                    }
                    break;
                }
                case ParametricStructureType.SpiralSteelMember:
                {
                    double r = Math.Max(len * 0.5, 400.0);
                    int segs = 24;
                    double turns = 1.5;
                    for (int i = 0; i < segs; i++)
                    {
                        double t0 = (double)i / segs, t1 = (double)(i + 1) / segs;
                        double a0 = t0 * turns * Math.PI * 2.0;
                        double a1 = t1 * turns * Math.PI * 2.0;
                        c.AddBeam(r * Math.Cos(a0), r * Math.Sin(a0), t0 * h, r * Math.Cos(a1), r * Math.Sin(a1), t1 * h);
                    }
                    break;
                }
                case ParametricStructureType.SteelColumn:
                case ParametricStructureType.GableEndColumn:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddPlateRectXY(-c.ColH, -c.ColB, c.ColH, c.ColB, 0);
                    break;

                case ParametricStructureType.SteelPlate:
                    c.AddMember(0, 0, 0, span, 0, 0, SkeletonMemberRole.PlateEdge, c.PlateT, c.PlateT, $"PL{c.PlateT:0}", SkeletonPoint3.UnitZ);
                    c.AddMember(span, 0, 0, span, len, 0, SkeletonMemberRole.PlateEdge, c.PlateT, c.PlateT, $"PL{c.PlateT:0}", SkeletonPoint3.UnitZ);
                    c.AddMember(span, len, 0, 0, len, 0, SkeletonMemberRole.PlateEdge, c.PlateT, c.PlateT, $"PL{c.PlateT:0}", SkeletonPoint3.UnitZ);
                    c.AddMember(0, len, 0, 0, 0, 0, SkeletonMemberRole.PlateEdge, c.PlateT, c.PlateT, $"PL{c.PlateT:0}", SkeletonPoint3.UnitZ);
                    c.AddPlateRectXY(0, 0, span, len, 0, c.PlateT);
                    break;

                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.MonorailHoistBeam:
                {
                    c.AddBeam(0, 0, 0, span, 0, 0);
                    if (c.Type == ParametricStructureType.CompositeFloorBeam)
                        c.AddPlateRectXY(0, -len * 0.5, span, len * 0.5, c.BeamH * 0.5);
                    break;
                }
                case ParametricStructureType.LatticeLacedColumn:
                {
                    double limbGap = Clamp(span * 0.15, 300.0, 800.0);
                    int segs = (int)Clamp(Math.Round(h / Math.Max(limbGap, 400.0)), 4, 12);
                    c.AddCol(-limbGap * 0.5, 0, 0, -limbGap * 0.5, 0, h);
                    c.AddCol(limbGap * 0.5, 0, 0, limbGap * 0.5, 0, h);
                    for (int i = 0; i < segs; i++)
                    {
                        double z0 = h * i / segs;
                        double z1 = h * (i + 1) / segs;
                        c.AddWeb(-limbGap * 0.5, 0, z0, limbGap * 0.5, 0, z1);
                        c.AddWeb(limbGap * 0.5, 0, z0, -limbGap * 0.5, 0, z1);
                    }
                    break;
                }
                case ParametricStructureType.PurlinGirtSystem:
                {
                    int rows = (int)Clamp(c.BayCount + 2, 3, 6);
                    for (int i = 0; i < rows; i++)
                    {
                        double y = len * i / (rows - 1);
                        c.AddSubBeam(0, y, 0, span, y, 0);
                    }
                    c.AddBrace(span * 0.5, 0, 0, span * 0.5, len, 0);
                    break;
                }
                case ParametricStructureType.CraneRunwayGirder:
                {
                    c.AddBeam(0, 0, h * 0.5, span, 0, h * 0.5);
                    c.AddSubBeam(0, len, h, span, len, h);
                    c.AddSubBeam(0, 0, h, 0, len, h);
                    c.AddSubBeam(span, 0, h, span, len, h);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.CrossBracingFrame:
                {
                    double corbelZ = Clamp(subH, h * 0.5, h - 500.0);
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, corbelZ, span, 0, corbelZ);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBrace(0, 0, 0, span, 0, corbelZ);
                    c.AddBrace(span, 0, 0, 0, 0, corbelZ);
                    c.AddBrace(0, 0, corbelZ, span, 0, h);
                    c.AddBrace(span, 0, corbelZ, 0, 0, h);
                    break;
                }
                case ParametricStructureType.RoofHorizontalBracing:
                {
                    int bays = (int)Clamp(c.BayCount, 2, 5);
                    c.AddBeam(0, 0, 0, span, 0, 0);
                    c.AddBeam(0, len, 0, span, len, 0);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddSubBeam(x, 0, 0, x, len, 0);
                        if (i < bays)
                        {
                            double xn = span * (i + 1) / bays;
                            c.AddBrace(x, 0, 0, xn, len, 0);
                            c.AddBrace(xn, 0, 0, x, len, 0);
                        }
                    }
                    break;
                }
                case ParametricStructureType.KneeBraceStrut:
                {
                    double leg = Math.Min(span, h);
                    c.AddBrace(0, 0, 0, leg, 0, leg);
                    break;
                }
                case ParametricStructureType.CurtainWallMullionFrame:
                {
                    int bays = (int)Clamp(c.BayCount + 1, 2, 6);
                    int tiers = 3;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                    }
                    for (int t = 0; t <= tiers; t++)
                    {
                        double z = h * t / tiers;
                        c.AddSubBeam(0, 0, z, span, 0, z);
                    }
                    break;
                }
                case ParametricStructureType.BillboardTrafficPole:
                {
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBrace(0, 0, h * 0.72, span * 0.55, 0, h);
                    c.AddSubBeam(span * 0.35, 0, h - 600.0, span, 0, h - 600.0);
                    break;
                }
            }
        }

        // =========================================================================
        // 7. 化工容器、塔器、火炬塔与筒仓族（10 类）
        // =========================================================================

        private static void BuildChemicalVesselAndTowerFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.VesselSupport:
                {
                    double r = Math.Max(span * 0.5, 450.0);
                    double baseW = r * 1.5;
                    c.AddPlateRectXY(-baseW * 0.5, -len * 0.5, baseW * 0.5, len * 0.5, 0);
                    c.AddCol(-baseW * 0.45, 0, 0, -baseW * 0.45, 0, h);
                    c.AddCol(baseW * 0.45, 0, 0, baseW * 0.45, 0, h);
                    int segs = 8;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = -Math.PI * 0.85 + Math.PI * 0.7 * i / segs;
                        double a1 = -Math.PI * 0.85 + Math.PI * 0.7 * (i + 1) / segs;
                        c.AddBeam(r * Math.Cos(a0), 0, h + r + r * Math.Sin(a0), r * Math.Cos(a1), 0, h + r + r * Math.Sin(a1));
                    }
                    break;
                }
                case ParametricStructureType.TowerCircularPlatform:
                {
                    double rIn = Math.Max(span * 0.5, 500.0);
                    double rOut = rIn + Math.Max(len, 800.0);
                    double railH = 1050.0;
                    int segs = 12;
                    c.AddRingXY(0, 0, h, rIn, segs, SkeletonMemberRole.MainBeam, c.BeamH, c.BeamB, c.BeamSec);
                    c.AddRingXY(0, 0, h, rOut, segs, SkeletonMemberRole.MainBeam, c.BeamH, c.BeamB, c.BeamSec);
                    c.AddRingXY(0, 0, h + railH, rOut, segs, SkeletonMemberRole.Rail, 48.0, 48.0, "P48x3.5");
                    for (int i = 0; i < segs; i += 2)
                    {
                        double a = 2.0 * Math.PI * i / segs;
                        c.AddBeam(rIn * Math.Cos(a), rIn * Math.Sin(a), h, rOut * Math.Cos(a), rOut * Math.Sin(a), h);
                        c.AddBrace(rIn * Math.Cos(a), rIn * Math.Sin(a), Math.Max(0.0, h - 900.0), rOut * Math.Cos(a), rOut * Math.Sin(a), h);
                        c.AddRail(rOut * Math.Cos(a), rOut * Math.Sin(a), h, rOut * Math.Cos(a), rOut * Math.Sin(a), h + railH);
                    }
                    break;
                }
                case ParametricStructureType.VerticalVesselSkirt:
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.WindTurbineTower:
                {
                    double rBot = Math.Max(span * 0.5, 450.0);
                    double rTop = (c.Type == ParametricStructureType.SteelChimneyStack || c.Type == ParametricStructureType.WindTurbineTower)
                        ? Math.Max(rBot * 0.52, 250.0)
                        : rBot;
                    int segs = 12;
                    c.AddRingXY(0, 0, 0, rBot, segs, SkeletonMemberRole.MainBeam, c.ColH, c.ColB, c.ColSec);
                    c.AddRingXY(0, 0, h * 0.5, (rBot + rTop) * 0.5, segs, SkeletonMemberRole.SecondaryBeam, c.BeamH * 0.7, c.BeamB * 0.7, c.BeamSec);
                    c.AddRingXY(0, 0, h, rTop, segs, SkeletonMemberRole.MainBeam, c.ColH, c.ColB, c.ColSec);
                    for (int i = 0; i < 4; i++)
                    {
                        double a = Math.PI * 0.5 * i;
                        c.AddCol(rBot * Math.Cos(a), rBot * Math.Sin(a), 0, rTop * Math.Cos(a), rTop * Math.Sin(a), h);
                    }
                    break;
                }
                case ParametricStructureType.SteelSiloHopper:
                {
                    double r = Math.Max(span * 0.5, 1200.0);
                    double hopperH = Clamp(subH, h * 0.25, h * 0.45);
                    double cylBotZ = hopperH;
                    int segs = 12;
                    c.AddRingXY(0, 0, cylBotZ, r, segs, SkeletonMemberRole.MainBeam, c.BeamH, c.BeamB, c.BeamSec);
                    c.AddRingXY(0, 0, h, r, segs, SkeletonMemberRole.MainBeam, c.BeamH, c.BeamB, c.BeamSec);
                    c.AddRingXY(0, 0, 0, r * 0.2, 8, SkeletonMemberRole.SecondaryBeam, c.BraceH, c.BraceB, c.BraceSec);
                    for (int i = 0; i < 4; i++)
                    {
                        double a = Math.PI * 0.5 * i;
                        double cx = r * Math.Cos(a), cy = r * Math.Sin(a);
                        c.AddCol(cx, cy, 0, cx, cy, cylBotZ);
                        c.AddCol(cx, cy, cylBotZ, cx, cy, h);
                        c.AddWeb(cx, cy, cylBotZ, r * 0.2 * Math.Cos(a), r * 0.2 * Math.Sin(a), 0);
                    }
                    break;
                }
                case ParametricStructureType.FlareStackGuyedTower:
                {
                    double halfB = Math.Max(span * 0.5, 900.0);
                    double halfT = Math.Max(450.0, halfB * 0.62);
                    int tiers = (int)Clamp(c.BayCount, 4, 8);
                    double[] sx = new[] { -1.0, 1.0, 1.0, -1.0 };
                    double[] sy = new[] { -1.0, -1.0, 1.0, 1.0 };
                    for (int k = 0; k < 4; k++)
                    {
                        c.AddCol(sx[k] * halfB, sy[k] * halfB, 0, sx[k] * halfT, sy[k] * halfT, h);
                    }
                    for (int t = 1; t <= tiers; t++)
                    {
                        double frac0 = (double)(t - 1) / tiers;
                        double frac1 = (double)t / tiers;
                        double r0 = halfB + (halfT - halfB) * frac0;
                        double r1 = halfB + (halfT - halfB) * frac1;
                        double z0 = h * frac0;
                        double z1 = h * frac1;
                        for (int k = 0; k < 4; k++)
                        {
                            int kn = (k + 1) % 4;
                            c.AddSubBeam(sx[k] * r1, sy[k] * r1, z1, sx[kn] * r1, sy[kn] * r1, z1);
                            c.AddBrace(sx[k] * r0, sy[k] * r0, z0, sx[kn] * r1, sy[kn] * r1, z1);
                        }
                    }
                    // 3 根斜拉纤绳
                    double guyZ = h * 0.72;
                    double guyR = halfB * 2.4;
                    for (int g = 0; g < 3; g++)
                    {
                        double a = 2.0 * Math.PI * g / 3.0;
                        c.AddCable(0, 0, guyZ, guyR * Math.Cos(a), guyR * Math.Sin(a), 0);
                    }
                    break;
                }
                case ParametricStructureType.EquipmentSkidBase:
                {
                    c.AddBeam(0, 0, 0, span, 0, 0);
                    c.AddBeam(span, 0, 0, span, len, 0);
                    c.AddBeam(span, len, 0, 0, len, 0);
                    c.AddBeam(0, len, 0, 0, 0, 0);
                    int crossCount = (int)Clamp(c.BayCount, 2, 5);
                    for (int i = 1; i < crossCount; i++)
                    {
                        double x = span * i / crossCount;
                        c.AddSubBeam(x, 0, 0, x, len, 0);
                    }
                    c.AddPlateRectXY(0, 0, span, len, c.BeamH * 0.5);
                    break;
                }
                case ParametricStructureType.PipeShoeSupport:
                {
                    double baseW = Math.Max(subH, c.PipeDia * 1.4);
                    c.AddPlateRectXY(-baseW * 0.5, -len * 0.5, baseW * 0.5, len * 0.5, 0);
                    c.AddCol(0, -len * 0.4, 0, 0, -len * 0.4, h);
                    c.AddCol(0, len * 0.4, 0, 0, len * 0.4, h);
                    c.AddBeam(0, -len * 0.5, h, 0, len * 0.5, h);
                    break;
                }
            }
        }

        // =========================================================================
        // 8. 变电站与新能源光伏族（13 类）
        // =========================================================================

        private static void BuildSubstationAndPvFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;

            switch (c.Type)
            {
                case ParametricStructureType.SubstationGantryFrame:
                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.SubstationTransformerGantry:
                {
                    double halfLeg = Math.Max(len * 0.5, 650.0);
                    double peakH = h + Math.Max(subH, 1400.0);
                    c.AddCol(0, -halfLeg, 0, 0, 0, h);
                    c.AddCol(0, halfLeg, 0, 0, 0, h);
                    c.AddCol(0, 0, h, 0, 0, peakH);
                    c.AddCol(span, -halfLeg, 0, span, 0, h);
                    c.AddCol(span, halfLeg, 0, span, 0, h);
                    c.AddCol(span, 0, h, span, 0, peakH);
                    c.AddChord(0, 0, h, span, 0, h);
                    c.AddChord(0, 0, h - 800.0, span, 0, h - 800.0);
                    int panels = 6;
                    for (int i = 0; i < panels; i++)
                        c.AddWeb(span * i / panels, 0, h - 800.0, span * (i + 1) / panels, 0, h);
                    break;
                }
                case ParametricStructureType.SubstationLightningMast:
                {
                    double halfB = Math.Max(span * 0.5, 600.0);
                    double halfT = Math.Max(220.0, halfB * 0.28);
                    double rodH = Math.Max(subH, 2000.0);
                    c.AddCol(-halfB, -halfB, 0, -halfT, -halfT, h);
                    c.AddCol(halfB, -halfB, 0, halfT, -halfT, h);
                    c.AddCol(halfB, halfB, 0, halfT, halfT, h);
                    c.AddCol(-halfB, halfB, 0, -halfT, halfT, h);
                    c.AddSubBeam(-halfT, -halfT, h, halfT, -halfT, h);
                    c.AddSubBeam(halfT, -halfT, h, halfT, halfT, h);
                    c.AddSubBeam(halfT, halfT, h, -halfT, halfT, h);
                    c.AddSubBeam(-halfT, halfT, h, -halfT, -halfT, h);
                    c.AddCol(0, 0, h, 0, 0, h + rodH);
                    break;
                }
                case ParametricStructureType.SubstationEquipmentSupport:
                {
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(-120.0, 0, h, span + 120.0, 0, h);
                    c.AddSubBeam(0, 0, h * 0.5, span, 0, h * 0.5);
                    c.AddBrace(0, 0, 0, span, 0, h * 0.5);
                    c.AddBrace(span, 0, 0, 0, 0, h * 0.5);
                    break;
                }
                case ParametricStructureType.SubstationBusbarBridge:
                case ParametricStructureType.SubstationCableBridge:
                {
                    int frames = (int)Clamp(c.BayCount + 1, 2, 6);
                    double pitch = span / (frames - 1);
                    double halfW = Math.Max(len * 0.5, 600.0);
                    for (int i = 0; i < frames; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, -halfW, 0, x, -halfW * 0.85, h);
                        c.AddCol(x, halfW, 0, x, halfW * 0.85, h);
                        c.AddBeam(x, -halfW, h, x, halfW, h);
                    }
                    c.AddSubBeam(0, -halfW * 0.65, h + 300.0, span, -halfW * 0.65, h + 300.0);
                    c.AddSubBeam(0, 0, h + 300.0, span, 0, h + 300.0);
                    c.AddSubBeam(0, halfW * 0.65, h + 300.0, span, halfW * 0.65, h + 300.0);
                    break;
                }
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                {
                    int bays = (int)Clamp(c.BayCount, 2, 6);
                    for (int i = 0; i <= bays; i++)
                        c.AddCol(span * i / bays, 0, 0, span * i / bays, 0, h);
                    for (int t = 1; t <= 3; t++)
                        c.AddSubBeam(0, 0, h * t / 3.0, span, 0, h * t / 3.0);
                    break;
                }
                case ParametricStructureType.SubstationGISPlatform:
                case ParametricStructureType.SubstationCapacitorRack:
                {
                    int bays = (int)Clamp(c.BayCount, 2, 5);
                    double pitch = span / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddCol(x, len, 0, x, len, h);
                        c.AddBeam(x, 0, h, x, len, h);
                    }
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(0, len, h, span, len, h);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.CableTrenchSupport:
                {
                    int cols = (int)Clamp(c.BayCount + 1, 2, 6);
                    double pitch = span / (cols - 1);
                    for (int i = 0; i < cols; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, 0, 0, x, 0, h);
                        for (int t = 1; t <= 3; t++)
                            c.AddSubBeam(x, 0, h * t / 3.5, x, len, h * t / 3.5);
                    }
                    c.AddSubBeam(0, 0, 120.0, span, 0, 120.0);
                    break;
                }
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                {
                    int posts = (int)Clamp(c.BayCount + 1, 2, 6);
                    double pitch = span / (posts - 1);
                    double tiltDz = Math.Min(len * 0.45, h * 0.45);
                    for (int i = 0; i < posts; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddBeam(x, -len * 0.5, h - tiltDz * 0.5, x, len * 0.5, h + tiltDz * 0.5);
                    }
                    c.AddSubBeam(0, -len * 0.35, h - tiltDz * 0.35, span, -len * 0.35, h - tiltDz * 0.35);
                    c.AddSubBeam(0, len * 0.35, h + tiltDz * 0.35, span, len * 0.35, h + tiltDz * 0.35);
                    break;
                }
            }
        }

        // =========================================================================
        // 9. 管道支吊架族（18 类）
        // =========================================================================

        private static void BuildPipeSupportFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;

            switch (c.Type)
            {
                case ParametricStructureType.PipeCantileverSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(0, 0, h * 0.75, span, 0, h * 0.75);
                    break;

                case ParametricStructureType.PipeTriangularSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(0, 0, h * 0.85, span, 0, h * 0.85);
                    c.AddBrace(0, 0, h * 0.2, span * 0.85, 0, h * 0.85);
                    break;

                case ParametricStructureType.PipeLFrameSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    break;

                case ParametricStructureType.PipeTFrameSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(-span * 0.5, 0, h, span * 0.5, 0, h);
                    break;

                case ParametricStructureType.PipePortalSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    break;

                case ParametricStructureType.PipeSingleRodHanger:
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                    c.AddBeam(-span * 0.3, 0, h, span * 0.3, 0, h);
                    c.AddCable(0, 0, h, 0, 0, h * 0.2);
                    c.AddSubBeam(-c.PipeDia * 0.6, 0, h * 0.2, c.PipeDia * 0.6, 0, h * 0.2);
                    break;

                case ParametricStructureType.PipeDoubleRodHanger:
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddCable(span * 0.2, 0, h, span * 0.2, 0, h * 0.2);
                    c.AddCable(span * 0.8, 0, h, span * 0.8, 0, h * 0.2);
                    c.AddBeam(0, 0, h * 0.2, span, 0, h * 0.2);
                    break;

                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddBeam(-span * 0.4, 0, h, span * 0.4, 0, h);
                    c.AddPlateRectXY(-c.ColH, -c.ColB, c.ColH, c.ColB, 0);
                    break;

                case ParametricStructureType.PipeSwayBraceSnubber:
                    c.AddBeam(0, 0, 0, span, 0, h * 0.5);
                    c.AddBrace(0, 0, 0, span * 0.5, 0, 0);
                    break;

                default:
                    // GuideStop / AnchorFixed / SlidingPtfeShoe / CryogenicInsulated / PipeSaddleSupport
                    c.AddPlateRectXY(-span * 0.4, -len * 0.4, span * 0.4, len * 0.4, 0);
                    c.AddCol(-span * 0.25, 0, 0, -span * 0.25, 0, h * 0.5);
                    c.AddCol(span * 0.25, 0, 0, span * 0.25, 0, h * 0.5);
                    c.AddBeam(-span * 0.35, 0, h * 0.5, span * 0.35, 0, h * 0.5);
                    break;
            }
        }

        // =========================================================================
        // 10. 区域组合构件族（10 类）
        // =========================================================================

        private static void BuildZoneAssemblyFamily(BuildContext c)
        {
            double span = c.Span;
            double len = c.Length;
            double h = c.Height;
            double subH = c.SubHeight;
            int bays = (int)Clamp(c.BayCount, 2, 6);

            switch (c.Type)
            {
                case ParametricStructureType.PlatformAssembly:
                case ParametricStructureType.EquipmentFrameAssembly:
                {
                    int floors = c.Type == ParametricStructureType.EquipmentFrameAssembly ? 2 : 1;
                    for (int ix = 0; ix <= bays; ix++)
                    {
                        double x = span * ix / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddCol(x, len, 0, x, len, h);
                    }
                    for (int f = 1; f <= floors; f++)
                    {
                        double z = h * f / floors;
                        c.AddBeam(0, 0, z, span, 0, z);
                        c.AddBeam(0, len, z, span, len, z);
                        for (int ix = 0; ix <= bays; ix++)
                            c.AddBeam(span * ix / bays, 0, z, span * ix / bays, len, z);
                    }
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.ColumnRowAssembly:
                {
                    double pitch = span / bays;
                    double cZ = Clamp(subH, h * 0.5, h - 500.0);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        c.AddCol(x, 0, 0, x, 0, h);
                        if (i < bays && i % 2 == 0)
                        {
                            c.AddBrace(x, 0, 0, x + pitch, 0, cZ);
                            c.AddBrace(x + pitch, 0, 0, x, 0, cZ);
                        }
                    }
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddSubBeam(0, 300.0, cZ, span, 300.0, cZ);
                    break;
                }
                case ParametricStructureType.PipeRackAssembly:
                case ParametricStructureType.IndustrialCorridorAssembly:
                {
                    double z1 = Clamp(subH, h * 0.45, h - 800.0);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddCol(x, len, 0, x, len, h);
                        c.AddBeam(x, 0, z1, x, len, z1);
                        c.AddBeam(x, 0, h, x, len, h);
                    }
                    c.AddSubBeam(0, 0, z1, span, 0, z1);
                    c.AddSubBeam(0, len, z1, span, len, z1);
                    c.AddSubBeam(0, 0, h, span, 0, h);
                    c.AddSubBeam(0, len, h, span, len, h);
                    break;
                }
                case ParametricStructureType.StairAssembly:
                {
                    double w = Math.Max(len, 800.0);
                    double railH = Clamp(subH, 1000.0, 1200.0);
                    c.AddBeam(0, 0, 0, span * 0.7, 0, h);
                    c.AddBeam(0, w, 0, span * 0.7, w, h);
                    c.AddBeam(span * 0.7, 0, h, span, 0, h);
                    c.AddBeam(span * 0.7, w, h, span, w, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddCol(span, w, 0, span, w, h);
                    c.AddRail(0, 0, railH, span * 0.7, 0, h + railH);
                    c.AddRail(0, w, railH, span * 0.7, w, h + railH);
                    c.AddPlateRectXY(span * 0.7, 0, span, w, h);
                    break;
                }
                case ParametricStructureType.PortalHallAssembly:
                {
                    double rise = Math.Max(400.0, span * 0.06);
                    double ridgeZ = h + rise;
                    for (int i = 0; i <= bays; i++)
                    {
                        double y = len * i / bays;
                        c.AddCol(0, y, 0, 0, y, h);
                        c.AddCol(span, y, 0, span, y, h);
                        c.AddBeam(0, y, h, span * 0.5, y, ridgeZ);
                        c.AddBeam(span * 0.5, y, ridgeZ, span, y, h);
                    }
                    c.AddSubBeam(0, 0, h, 0, len, h);
                    c.AddSubBeam(span, 0, h, span, len, h);
                    c.AddSubBeam(span * 0.5, 0, ridgeZ, span * 0.5, len, ridgeZ);
                    break;
                }
                case ParametricStructureType.WalkwayBridgeAssembly:
                {
                    double railH = Clamp(subH, 1050.0, 1200.0);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddCol(x, len, 0, x, len, h);
                        c.AddBeam(x, 0, h, x, len, h);
                    }
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(0, len, h, span, len, h);
                    c.AddRail(0, 0, h + railH, span, 0, h + railH);
                    c.AddRail(0, len, h + railH, span, len, h + railH);
                    c.AddPlateRectXY(0, 0, span, len, h);
                    break;
                }
                case ParametricStructureType.CanopyAssembly:
                {
                    double rise = Clamp(subH, 250.0, h * 0.35);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        c.AddCol(x, 0, 0, x, 0, h);
                        c.AddBeam(x, 0, h, x, len, h + rise);
                        c.AddBrace(x, 0, h - Math.Min(len * 0.4, h * 0.3), x, len * 0.65, h + rise * 0.65);
                    }
                    c.AddSubBeam(0, 0, h, span, 0, h);
                    c.AddSubBeam(0, len, h + rise, span, len, h + rise);
                    break;
                }
                case ParametricStructureType.SubstationSwitchyardAssembly:
                {
                    c.AddCol(0, 0, 0, 0, 0, h);
                    c.AddCol(span, 0, 0, span, 0, h);
                    c.AddCol(0, len, 0, 0, len, h);
                    c.AddCol(span, len, 0, span, len, h);
                    c.AddBeam(0, 0, h, span, 0, h);
                    c.AddBeam(0, len, h, span, len, h);
                    c.AddSubBeam(0, len * 0.5, subH, span, len * 0.5, subH);
                    break;
                }
            }
        }

        private static void BuildFallbackFrame(BuildContext c)
        {
            c.AddCol(0, 0, 0, 0, 0, c.Height);
            c.AddCol(c.Span, 0, 0, c.Span, 0, c.Height);
            c.AddBeam(0, 0, c.Height, c.Span, 0, c.Height);
        }
    }
}
