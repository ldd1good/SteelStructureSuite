using System;
using System.Collections.Generic;

namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>
    /// 零 AutoCAD 依赖三维向量（兼容 net48 与 net8.0-windows），供节点局部右手正交坐标系解析与单元测试使用。
    /// </summary>
    public struct ConnectionVec3
    {
        public double X { get; }
        public double Y { get; }
        public double Z { get; }

        public static readonly ConnectionVec3 Zero = new ConnectionVec3(0.0, 0.0, 0.0);
        public static readonly ConnectionVec3 UnitX = new ConnectionVec3(1.0, 0.0, 0.0);
        public static readonly ConnectionVec3 UnitY = new ConnectionVec3(0.0, 1.0, 0.0);
        public static readonly ConnectionVec3 UnitZ = new ConnectionVec3(0.0, 0.0, 1.0);

        public ConnectionVec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double Length
        {
            get
            {
                if (!IsFinite(X) || !IsFinite(Y) || !IsFinite(Z))
                    return 0.0;
                return Math.Sqrt(X * X + Y * Y + Z * Z);
            }
        }

        public double Dot(ConnectionVec3 other)
        {
            return X * other.X + Y * other.Y + Z * other.Z;
        }

        public static double Dot(ConnectionVec3 a, ConnectionVec3 b)
        {
            return a.Dot(b);
        }

        public ConnectionVec3 Cross(ConnectionVec3 other)
        {
            return new ConnectionVec3(
                Y * other.Z - Z * other.Y,
                Z * other.X - X * other.Z,
                X * other.Y - Y * other.X);
        }

        public static ConnectionVec3 Cross(ConnectionVec3 a, ConnectionVec3 b)
        {
            return a.Cross(b);
        }

        public ConnectionVec3 Normalized()
        {
            double len = Length;
            if (len <= 1e-9 || !IsFinite(len))
                return Zero;
            return new ConnectionVec3(X / len, Y / len, Z / len);
        }

        public static ConnectionVec3 operator +(ConnectionVec3 a, ConnectionVec3 b)
        {
            return new ConnectionVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        }

        public static ConnectionVec3 operator -(ConnectionVec3 a, ConnectionVec3 b)
        {
            return new ConnectionVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        public static ConnectionVec3 operator -(ConnectionVec3 v)
        {
            return new ConnectionVec3(-v.X, -v.Y, -v.Z);
        }

        public static ConnectionVec3 operator *(ConnectionVec3 v, double scalar)
        {
            return new ConnectionVec3(v.X * scalar, v.Y * scalar, v.Z * scalar);
        }

        public static ConnectionVec3 operator *(double scalar, ConnectionVec3 v)
        {
            return new ConnectionVec3(v.X * scalar, v.Y * scalar, v.Z * scalar);
        }

        public override string ToString()
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "({0:0.###}, {1:0.###}, {2:0.###})",
                X, Y, Z);
        }

        private static bool IsFinite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }
    }

    /// <summary>
    /// 节点局部右手正交坐标系及核心零件方向解析结果。
    /// </summary>
    public class ConnectionFrameResult
    {
        public ConnectionType Type { get; set; }
        public ConnectionVec3 MainDir { get; set; }
        public ConnectionVec3 SecDir { get; set; }
        public ConnectionVec3 OutDir { get; set; }
        public ConnectionVec3 PlateNormal { get; set; }
        public ConnectionVec3 BoltAxis { get; set; }
        public string Category { get; set; } = string.Empty;
        public string FixNote { get; set; } = string.Empty;
    }

    /// <summary>
    /// 32 类节点方向与几何审计规格（供三维装配、二维详图、manifest.json 审计矩阵与单元测试共享）。
    /// </summary>
    public class ConnectionAuditSpec
    {
        public ConnectionType Type { get; set; }
        public string Category { get; set; } = string.Empty;
        public string MainDirDesc { get; set; } = string.Empty;
        public string SecDirDesc { get; set; } = string.Empty;
        public string PlateNormalDesc { get; set; } = string.Empty;
        public string BoltAxisDesc { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string FixNote { get; set; } = string.Empty;
    }

    /// <summary>
    /// 32 类钢结构节点统一局部右手坐标系解析引擎（零 AutoCAD 依赖）。
    /// 显式按 6 大结构分族定义 MainDir / SecDir / OutDir、PlateNormal 与 BoltAxis，
    /// 彻底消除 |z|&gt;0.92 隐式 90° 翻转突变，保证三维实体与二维详图共用同一套方向基准。
    /// </summary>
    public static class ConnectionFrameMath
    {
        private const double Eps = 1e-6;

        private static readonly IReadOnlyList<ConnectionAuditSpec> All32Specs = BuildAll32AuditSpecs();

        /// <summary>判断是否为 7 类柱脚/预埋锚固节点。</summary>
        public static bool IsColumnBaseCategory(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.ColumnBasePlate:
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                case ConnectionType.ColumnBaseEmbedded:
                case ConnectionType.EmbeddedAnchorPlate:
                case ConnectionType.SteelBearingPlateSupport:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断是否为 7 类梁柱/牛腿节点。</summary>
        public static bool IsBeamColumnCategory(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnEndPlateMoment:
                case ConnectionType.BeamColumnWeldedBoltedMoment:
                case ConnectionType.BeamColumnDoubleAngleShear:
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamColumnRbsDogbone:
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.CfstColumnRingPlate:
                case ConnectionType.CantileverCorbelBracket:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断是否为 10 类梁梁/屋脊/檩条/吊车梁/加劲肋节点。</summary>
        public static bool IsBeamLevelCategory(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamToBeamShearPlate:
                case ConnectionType.BeamSpliceBolted:
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.PortalFrameRidgeEndPlate:
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.BeamWebOpeningReinforced:
                case ConnectionType.BeamToBeamCopeSupport:
                case ConnectionType.PurlinGirtBracketPlate:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断是否为 3 类支撑节点。</summary>
        public static bool IsBraceCategory(ConnectionType type)
        {
            return type == ConnectionType.BraceGussetPlate
                || type == ConnectionType.BracePinConnection
                || type == ConnectionType.BraceBrbConnection
                || type == ConnectionType.EccentricBraceLinkStiffener
                || type == ConnectionType.ViscousDamperDoubleEarPlate
                || type == ConnectionType.XBraceCrossingGussetNode;
        }

        /// <summary>判断是否为 4 类管相贯/球节点/法兰节点。</summary>
        public static bool IsTubularCategory(ConnectionType type)
        {
            return type == ConnectionType.TubularKTJointWelded
                || type == ConnectionType.TubularYXJointWelded
                || type == ConnectionType.SpaceGridSphereNode
                || type == ConnectionType.PipeFlangeBolted
                || type == ConnectionType.RhsDirectWeldedJoint
                || type == ConnectionType.SpaceGridWeldedHollowSphere
                || type == ConnectionType.SpaceGridBoltedSphere
                || type == ConnectionType.CastSteelMultiLegJoint
                || type == ConnectionType.TubularKKJointWelded;
        }

        /// <summary>
        /// 显式分族、稳定、连续地解析全部 32 类节点的右手正交局部坐标系 (MainDir, SecDir, OutDir)
        /// 以及关键连接板法向 (PlateNormal) 与螺栓/锚栓轴向 (BoltAxis)。
        /// </summary>
        public static ConnectionFrameResult ResolveFrame(
            ConnectionType type,
            ConnectionVec3 mainAxis,
            ConnectionVec3 secondaryAxis)
        {
            ConnectionAuditSpec spec = GetAuditSpec(type);
            ConnectionVec3 mainDir;
            ConnectionVec3 secDir;
            ConnectionVec3 outDir;
            ConnectionVec3 plateNormal;
            ConnectionVec3 boltAxis;

            if (IsColumnBaseCategory(type))
            {
                // 柱脚类（7 类）：MainDir 恒定 +Z，SecDir 为水平面投影（默认 +X），OutDir = +Z × SecDir
                // 底板水平（PlateNormal = +Z），锚栓竖直向下（BoltAxis = -Z）
                mainDir = ConnectionVec3.UnitZ;
                secDir = ProjectToHorizontalOrDefault(secondaryAxis, ConnectionVec3.UnitX);
                outDir = mainDir.Cross(secDir).Normalized();
                plateNormal = ConnectionVec3.UnitZ;
                boltAxis = -ConnectionVec3.UnitZ;
            }
            else if (IsBeamColumnCategory(type))
            {
                // 梁柱类（7 类）：MainDir = +Z（柱轴竖直向上），SecDir = 梁轴水平投影（指向梁外侧），OutDir = MainDir × SecDir
                mainDir = ConnectionVec3.UnitZ;
                secDir = ProjectToHorizontalOrDefault(secondaryAxis, ConnectionVec3.UnitX);
                outDir = mainDir.Cross(secDir).Normalized();

                switch (type)
                {
                    case ConnectionType.BeamColumnEndPlateMoment:
                    case ConnectionType.BeamColumnFlushEndPlate:
                    case ConnectionType.BeamColumnHaunchedMoment:
                        plateNormal = secDir;
                        boltAxis = secDir;
                        break;
                    case ConnectionType.BeamColumnFlangePlateMoment:
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                    case ConnectionType.CantileverCorbelBracket:
                        plateNormal = outDir;
                        boltAxis = mainDir;
                        break;
                    default:
                        // BeamColumnWeldedBoltedMoment / BeamColumnDoubleAngleShear / BeamColumnRbsDogbone
                        plateNormal = outDir;
                        boltAxis = outDir;
                        break;
                }
            }
            else if (type == ConnectionType.ColumnSpliceBolted || type == ConnectionType.ColumnSectionTransitionSplice)
            {
                // 柱拼接（1 类）：MainDir = +Z（柱轴竖直），SecDir = 柱强轴/翼缘法向水平投影，OutDir = MainDir × SecDir
                mainDir = ConnectionVec3.UnitZ;
                secDir = ProjectToHorizontalOrDefault(secondaryAxis, ConnectionVec3.UnitX);
                outDir = mainDir.Cross(secDir).Normalized();
                plateNormal = secDir;
                boltAxis = secDir;
            }
            else if (IsBeamLevelCategory(type))
            {
                // 梁梁/屋脊/檩条/吊车梁/加劲肋类（10 类）：
                // OutDir 显式锁定世界 +Z（竖直向上），MainDir 为主梁水平方向，SecDir = OutDir × MainDir（水平正交，满足 MainDir × SecDir = OutDir）
                outDir = ConnectionVec3.UnitZ;
                ConnectionVec3 mainHoriz = ProjectToHorizontal(mainAxis);
                ConnectionVec3 secHoriz = ProjectToHorizontal(secondaryAxis);

                if (mainHoriz.Length > Eps)
                {
                    mainDir = mainHoriz;
                }
                else if (secHoriz.Length > Eps)
                {
                    mainDir = secHoriz;
                }
                else
                {
                    mainDir = ConnectionVec3.UnitX;
                }

                secDir = outDir.Cross(mainDir).Normalized();

                // 对主次梁剪力板连接：若用户拾取的次梁水平方向位于 -secDir 一侧，则翻转主梁方向使 secDir 指向真实次梁外侧，同时保持 OutDir = +Z 与右手系
                if (type == ConnectionType.BeamToBeamShearPlate && secHoriz.Length > Eps)
                {
                    if (secDir.Dot(secHoriz) < -Eps)
                    {
                        mainDir = -mainDir;
                        secDir = outDir.Cross(mainDir).Normalized();
                    }
                }

                switch (type)
                {
                    case ConnectionType.BeamToBeamShearPlate:
                    case ConnectionType.BeamToBeamCopeSupport:
                        // 剪力板竖直贴合次梁腹板（法向沿主梁 mainDir，水平），螺栓水平
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                    case ConnectionType.BeamSpliceEndPlate:
                    case ConnectionType.PortalFrameRidgeEndPlate:
                        // 端板竖直、法向沿梁轴 mainDir，螺栓沿梁轴 mainDir
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                    case ConnectionType.BeamSpliceBolted:
                        // 腹板双面拼接板竖直（法向沿水平侧向 secDir），翼缘拼接板水平
                        plateNormal = secDir;
                        boltAxis = secDir;
                        break;
                    case ConnectionType.BeamCantileverSplice:
                        // 悬挑梁贯通受拉上翼缘盖板水平（法向 +Z），螺栓竖直
                        plateNormal = outDir;
                        boltAxis = outDir;
                        break;
                    case ConnectionType.PurlinCzLapConnection:
                    case ConnectionType.PurlinKneeBraceConnection:
                    case ConnectionType.PurlinGirtBracketPlate:
                        // 檩托板与檩条腹板竖直（法向沿刚架梁 mainDir），搭接/隅撑螺栓水平
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                    case ConnectionType.CraneBrakePlateConnection:
                    case ConnectionType.CraneRailClampStop:
                        // 制动板/轨道压板水平（法向 +Z），固定锚栓/螺栓竖直
                        plateNormal = outDir;
                        boltAxis = outDir;
                        break;
                    case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    default:
                        // 横向加劲肋垂直于梁轴与腹板（法向沿梁轴 mainDir）
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                }
            }
            else if (IsBraceCategory(type))
            {
                // 支撑类（3 类）：MainDir = 主柱/主梁轴，SecDir = 支撑轴向在主次平面内的正交分量，OutDir = MainDir × SecDir（节点板法向）
                mainDir = NormalizeOrDefault(mainAxis, ConnectionVec3.UnitZ);
                secDir = OrthogonalizeOrFallback(secondaryAxis, mainDir);
                outDir = mainDir.Cross(secDir).Normalized();
                plateNormal = outDir;
                boltAxis = outDir;
            }
            else
            {
                // 管相贯/球节点/法兰类（4 类）：MainDir = 主管轴向，SecDir = 支管/盘面参考轴，OutDir = MainDir × SecDir
                mainDir = NormalizeOrDefault(mainAxis, ConnectionVec3.UnitX);
                secDir = OrthogonalizeOrFallback(secondaryAxis, mainDir);
                outDir = mainDir.Cross(secDir).Normalized();

                switch (type)
                {
                    case ConnectionType.PipeFlangeBolted:
                        plateNormal = mainDir;
                        boltAxis = mainDir;
                        break;
                    case ConnectionType.SpaceGridSphereNode:
                        plateNormal = mainDir;
                        boltAxis = secDir;
                        break;
                    default:
                        // TubularKTJointWelded / TubularYXJointWelded
                        plateNormal = outDir;
                        boltAxis = outDir;
                        break;
                }
            }

            return new ConnectionFrameResult
            {
                Type = type,
                MainDir = mainDir,
                SecDir = secDir,
                OutDir = outDir,
                PlateNormal = plateNormal,
                BoltAxis = boltAxis,
                Category = spec.Category,
                FixNote = spec.FixNote
            };
        }

        /// <summary>返回全部 32 类节点的方向审计规格清单。</summary>
        public static IReadOnlyList<ConnectionAuditSpec> GetAll32AuditSpecs()
        {
            return All32Specs;
        }

        /// <summary>获取单个节点类型的审计规格。</summary>
        public static ConnectionAuditSpec GetAuditSpec(ConnectionType type)
        {
            for (int i = 0; i < All32Specs.Count; i++)
            {
                if (All32Specs[i].Type == type)
                    return All32Specs[i];
            }
            return All32Specs[0];
        }

        /// <summary>生成二维详图与三维模型同步的方向基准摘要文本。</summary>
        public static string BuildDrawingOrientationNote(ConnectionType type)
        {
            ConnectionAuditSpec spec = GetAuditSpec(type);
            return string.Format(
                "方向基准({0})：主轴={1}，次轴={2}，板法向={3}，螺栓/锚栓轴={4}。",
                spec.Category,
                spec.MainDirDesc,
                spec.SecDirDesc,
                spec.PlateNormalDesc,
                spec.BoltAxisDesc);
        }

        private static ConnectionVec3 NormalizeOrDefault(ConnectionVec3 v, ConnectionVec3 fallback)
        {
            ConnectionVec3 n = v.Normalized();
            return n.Length > Eps ? n : fallback;
        }

        private static ConnectionVec3 ProjectToHorizontal(ConnectionVec3 v)
        {
            var horiz = new ConnectionVec3(v.X, v.Y, 0.0);
            return horiz.Normalized();
        }

        private static ConnectionVec3 ProjectToHorizontalOrDefault(ConnectionVec3 v, ConnectionVec3 fallback)
        {
            ConnectionVec3 horiz = ProjectToHorizontal(v);
            return horiz.Length > Eps ? horiz : fallback;
        }

        /// <summary>
        /// 无阈值突变的正交化：先将 secondary 投影到 mainDir 的正交补空间；
        /// 若平行或退化，则选取与 mainDir 分量绝对值最小的世界坐标基轴（最小点积保证 |sinθ|≥0.816，无 0.92 跳变）。
        /// </summary>
        private static ConnectionVec3 OrthogonalizeOrFallback(ConnectionVec3 secondary, ConnectionVec3 mainDir)
        {
            ConnectionVec3 secNorm = secondary.Normalized();
            if (secNorm.Length > Eps)
            {
                ConnectionVec3 proj = secNorm - mainDir * secNorm.Dot(mainDir);
                if (proj.Length > Eps)
                    return proj.Normalized();
            }

            double ax = Math.Abs(mainDir.X);
            double ay = Math.Abs(mainDir.Y);
            double az = Math.Abs(mainDir.Z);
            ConnectionVec3 refAxis = (ax <= ay && ax <= az)
                ? ConnectionVec3.UnitX
                : (ay <= az ? ConnectionVec3.UnitY : ConnectionVec3.UnitZ);

            ConnectionVec3 fallbackProj = refAxis - mainDir * refAxis.Dot(mainDir);
            return fallbackProj.Normalized();
        }

        private static IReadOnlyList<ConnectionAuditSpec> BuildAll32AuditSpecs()
        {
            return new List<ConnectionAuditSpec>
            {
                // ==================== 1. 梁柱类（7 类） ====================
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnEndPlateMoment,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "SecDir（端板竖直、法向沿梁轴）",
                    BoltAxisDesc = "SecDir（高强螺栓水平沿梁轴）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；柱竖直+Z、外伸端板竖直且螺栓水平。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnWeldedBoltedMoment,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（腹板剪力板竖直）",
                    BoltAxisDesc = "OutDir（腹板螺栓水平垂直腹板）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；梁翼缘全熔透焊+腹板竖直剪力板与水平螺栓。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamToBeamShearPlate,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "主梁水平轴（XY投影）",
                    SecDirDesc = "次梁水平轴（垂直主梁，指向次梁侧）",
                    PlateNormalDesc = "MainDir（剪力板竖直贴合次梁腹板）",
                    BoltAxisDesc = "MainDir（高强螺栓水平垂直次梁腹板）",
                    Status = "Fixed",
                    FixNote = "修复原三维将 MainDir 误当竖向导致主次梁侧翻 90° 的问题；显式以 OutDir=+Z 定竖向，切角朝主梁侧。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BraceGussetPlate,
                    Category = "支撑类",
                    MainDirDesc = "主柱/主梁轴向",
                    SecDirDesc = "支撑平面内正交参考轴",
                    PlateNormalDesc = "OutDir（节点板法向垂直主次平面）",
                    BoltAxisDesc = "OutDir（连接螺栓垂直节点板面）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；节点板与主次/斜撑轴线共面，消除非连续正交分支。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamSpliceBolted,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "钢梁水平轴（XY投影）",
                    SecDirDesc = "水平侧向（OutDir×MainDir）",
                    PlateNormalDesc = "SecDir（腹板拼接板竖直；翼缘拼接板水平法向+Z）",
                    BoltAxisDesc = "SecDir（腹板螺栓水平；翼缘螺栓竖直+Z）",
                    Status = "Fixed",
                    FixNote = "修复原三维按 MainDir=+Z 假设构建梁拼接的方向错位；统一以 MainDir 沿梁轴、OutDir=+Z 竖直向上。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBasePlate,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴/底板长边水平投影",
                    PlateNormalDesc = "+Z（底板水平）",
                    BoltAxisDesc = "-Z（锚栓竖直向下锚入基础）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；即便输入倾斜主轴亦强制锁定柱+Z、底板水平、锚栓-Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnDoubleAngleShear,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（双角钢腹板肢竖直）",
                    BoltAxisDesc = "OutDir（腹板双剪螺栓水平）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；柱竖直+Z、双角钢肢紧贴梁腹板与柱翼缘。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnSpliceBolted,
                    Category = "柱拼接类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "柱强轴/翼缘法向水平投影",
                    PlateNormalDesc = "SecDir（翼缘拼接板竖直贴合翼缘；腹板拼接板沿OutDir）",
                    BoltAxisDesc = "SecDir（高强螺栓水平垂直拼接板）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；下重柱上轻柱沿+Z对接，填板与拼接板竖直贴合。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.PortalFrameRidgeEndPlate,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "屋脊水平跨度方向（XY投影）",
                    SecDirDesc = "水平纵向（OutDir×MainDir）",
                    PlateNormalDesc = "MainDir（双端板竖直、法向沿跨度方向）",
                    BoltAxisDesc = "MainDir（对拉高强螺栓水平沿跨度方向）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；改为 OutDir=+Z 竖直、左右斜梁沿 ±MainDir 下坡。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.CantileverCorbelBracket,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "牛腿悬挑水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（梯形腹板竖直共面）",
                    BoltAxisDesc = "+Z（上翼缘支座固定螺栓竖直）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；柱竖直+Z，变截面牛腿沿 SecDir 水平悬挑。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.TubularKTJointWelded,
                    Category = "管相贯/球节点/法兰类",
                    MainDirDesc = "圆管主管轴向",
                    SecDirDesc = "支管平面内正交参考轴",
                    PlateNormalDesc = "OutDir（相贯节点平面法向）",
                    BoltAxisDesc = "OutDir（全焊相贯节点平面法向参考轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维将主管置于 SecDir 的轴向反转；主管严格沿 MainDir，K形双斜支管位于 (MainDir,SecDir) 平面。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBaseEmbedded,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴水平投影",
                    PlateNormalDesc = "+Z（埋入底部定位底板水平）",
                    BoltAxisDesc = "-Z（定位锚栓竖直向下）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；基础顶面 Z=0，埋入段向 -Z、地上柱向 +Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnFlushEndPlate,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "SecDir（平齐端板竖直、法向沿梁轴）",
                    BoltAxisDesc = "SecDir（高强螺栓水平沿梁轴）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；平齐端板竖直贴合柱翼缘，螺栓水平。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnFlangePlateMoment,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "+Z（上下翼缘盖板水平）",
                    BoltAxisDesc = "+Z（翼缘盖板高强螺栓竖直）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；柱竖直+Z，上下翼缘盖板水平+腹板竖直剪力板。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnRbsDogbone,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（腹板剪力板竖直）",
                    BoltAxisDesc = "OutDir（腹板高强螺栓水平）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；上下翼缘水平带狗骨圆弧削弱，腹板剪力板竖直。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBasePinned,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴/底板长边水平投影",
                    PlateNormalDesc = "+Z（铰接平板底板水平）",
                    BoltAxisDesc = "-Z（内侧铰接锚栓竖直向下）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；底板水平+Z、4 颗内侧铰接锚栓沿 -Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBaseEncased,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴水平投影",
                    PlateNormalDesc = "+Z（柱底底板水平）",
                    BoltAxisDesc = "-Z（底板锚栓竖直向下）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；外包箍笼与纵筋沿 +Z，底板水平、锚栓 -Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBaseSocket,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴水平投影",
                    PlateNormalDesc = "+Z（杯口底板与定位垫板水平）",
                    BoltAxisDesc = "-Z（杯口插入深度方向竖直向下）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；杯口深槽沿 -Z，柱体沿 +Z 插入并伸出。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnBaseShearKey,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱竖直向上）",
                    SecDirDesc = "柱强轴/底板长边水平投影",
                    PlateNormalDesc = "+Z（底板水平）",
                    BoltAxisDesc = "-Z（锚栓与十字抗剪键竖直向下）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；底板水平+Z，锚栓与底部十字抗剪键沿 -Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamSpliceEndPlate,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "钢梁水平轴（XY投影）",
                    SecDirDesc = "水平侧向（OutDir×MainDir）",
                    PlateNormalDesc = "MainDir（双端板竖直、法向沿梁轴）",
                    BoltAxisDesc = "MainDir（对拉高强螺栓水平沿梁轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；统一为 MainDir 沿梁轴、OutDir=+Z 竖直。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamCantileverSplice,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "主梁/悬挑梁水平轴（XY投影）",
                    SecDirDesc = "水平侧向（OutDir×MainDir）",
                    PlateNormalDesc = "+Z（贯通受拉上翼缘盖板水平）",
                    BoltAxisDesc = "+Z（翼缘盖板螺栓竖直）",
                    Status = "Fixed",
                    FixNote = "修复原三维将梁轴与柱轴互换的坐标系错配；显式以 MainDir 沿悬挑梁、OutDir=+Z 沿支座柱。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BracePinConnection,
                    Category = "支撑类",
                    MainDirDesc = "承力主构件/垂向基准轴",
                    SecDirDesc = "支撑平面内正交参考轴",
                    PlateNormalDesc = "OutDir（双耳板与舌板共面，法向垂直主次平面）",
                    BoltAxisDesc = "OutDir（贯通销轴垂直耳板平面）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；耳板与斜撑共面，销轴严格沿 OutDir。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BraceBrbConnection,
                    Category = "支撑类",
                    MainDirDesc = "主柱/主梁轴向",
                    SecDirDesc = "支撑平面内正交参考轴",
                    PlateNormalDesc = "OutDir（BRB节点板法向垂直主次平面）",
                    BoltAxisDesc = "OutDir（拼接高强螺栓垂直节点板面）",
                    Status = "Verified",
                    FixNote = "统一接入 ResolveConnectionFrame；BRB 节点板、双盖板与套筒共面于 (MainDir,SecDir)。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.PurlinCzLapConnection,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "刚架斜梁水平轴（XY投影）",
                    SecDirDesc = "冷弯C/Z檩条轴向（OutDir×MainDir）",
                    PlateNormalDesc = "MainDir（檩托板与檩条腹板竖直）",
                    BoltAxisDesc = "MainDir（搭接螺栓水平穿过檩条腹板）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；改为刚架梁沿 MainDir、檩条沿 SecDir、竖向 OutDir=+Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.PurlinKneeBraceConnection,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "刚架主梁水平轴（XY投影）",
                    SecDirDesc = "顶部檩条水平轴（OutDir×MainDir）",
                    PlateNormalDesc = "MainDir（檩托板与隅撑连接耳板竖直）",
                    BoltAxisDesc = "MainDir（隅撑端螺栓水平沿主梁轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；改为刚架主梁沿 MainDir、檩条沿 SecDir、竖向 OutDir=+Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.CraneBrakePlateConnection,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "吊车梁水平轴（XY投影）",
                    SecDirDesc = "制动板悬伸水平侧向（OutDir×MainDir）",
                    PlateNormalDesc = "+Z（水平制动钢板法向向上）",
                    BoltAxisDesc = "+Z（制动板与上翼缘连接螺栓竖直）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；吊车梁沿 MainDir、制动板水平法向 +Z、螺栓竖直。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.CraneRailClampStop,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "吊车梁与轨道水平轴（XY投影）",
                    SecDirDesc = "横向水平轴（OutDir×MainDir）",
                    PlateNormalDesc = "+Z（轨道压板与车挡底板水平）",
                    BoltAxisDesc = "+Z（轨道压板锚固螺栓竖直）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；吊车梁与钢轨沿 MainDir、压板水平法向 +Z、螺栓竖直。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.TubularYXJointWelded,
                    Category = "管相贯/球节点/法兰类",
                    MainDirDesc = "圆管主管轴向",
                    SecDirDesc = "支管平面内正交参考轴",
                    PlateNormalDesc = "OutDir（Y/X相贯平面法向）",
                    BoltAxisDesc = "OutDir（全焊相贯节点平面法向参考轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维将主管置于 SecDir 的轴向反转；主管严格沿 MainDir，Y/X 支管位于 (MainDir,SecDir) 平面。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.SpaceGridSphereNode,
                    Category = "管相贯/球节点/法兰类",
                    MainDirDesc = "主弦杆管轴向",
                    SecDirDesc = "正交次弦杆/支管轴向",
                    PlateNormalDesc = "MainDir（主杆套筒端面法向）",
                    BoltAxisDesc = "SecDir（支管高强螺栓套筒轴向）",
                    Status = "Fixed",
                    FixNote = "修复原三维放射杆件与 MainDir/SecDir 映射不一致的问题；主/次正交弦杆严格对齐 ±MainDir 与 ±SecDir。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.PipeFlangeBolted,
                    Category = "管相贯/球节点/法兰类",
                    MainDirDesc = "圆管主轴向",
                    SecDirDesc = "法兰盘面内参考轴",
                    PlateNormalDesc = "MainDir（环形法兰盘法向沿管轴）",
                    BoltAxisDesc = "MainDir（环向高强螺栓平行管轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维将管轴与法兰法向错置到 SecDir 的问题；圆管、法兰法向与环向螺栓均严格沿 MainDir。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.WebStiffenerRibDetail,
                    Category = "梁梁与屋脊/檩条/吊车梁类",
                    MainDirDesc = "钢梁水平轴（XY投影）",
                    SecDirDesc = "梁横向水平轴（OutDir×MainDir）",
                    PlateNormalDesc = "MainDir（横向加劲肋垂直于梁轴与腹板）",
                    BoltAxisDesc = "MainDir（焊接加劲肋法向参考轴沿梁轴）",
                    Status = "Fixed",
                    FixNote = "修复原三维以 MainDir 作竖向的坐标系错配；钢梁沿 MainDir、竖向 OutDir=+Z、横向加劲肋法向沿 MainDir。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.EmbeddedAnchorPlate,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（柱/锚固法向竖直向上）",
                    SecDirDesc = "预埋钢板长边水平投影",
                    PlateNormalDesc = "+Z（预埋钢板水平）",
                    BoltAxisDesc = "-Z（后扩底/化学锚栓竖直向下锚入混凝土）",
                    Status = "Fixed",
                    FixNote = "纳入 7 类柱脚/预埋锚固体系，修复原三维与二维详图竖向放置问题；统一为预埋板水平+Z、锚栓竖直向下-Z、上部短柱+Z。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BoxColumnThroughDiaphragm,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（箱形柱轴竖直向上）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（腹板剪力板竖直；贯通隔板水平法向+Z）",
                    BoltAxisDesc = "OutDir（腹板高强螺栓水平）",
                    Status = "Verified",
                    FixNote = "箱柱在梁翼缘标高处断开，上下柱段间插入水平贯通隔板，梁翼缘与隔板全熔透对接，腹板竖直剪力板栓接。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BoxColumnInternalDiaphragmESW,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（连续箱形柱轴）",
                    SecDirDesc = "梁轴水平外向（XY投影）",
                    PlateNormalDesc = "OutDir（腹板剪力板竖直；内隔板水平+Z）",
                    BoltAxisDesc = "OutDir（腹板高强螺栓水平）",
                    Status = "Verified",
                    FixNote = "箱柱连续，内部四边焊接带电渣焊孔的水平内隔板，梁翼缘与柱壁平齐对接并配衬板。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnWeakAxisMoment,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（H柱轴竖直）",
                    SecDirDesc = "梁轴水平外向（垂直于柱腹板）",
                    PlateNormalDesc = "OutDir（伸出加劲肋水平；腹板剪力板竖直）",
                    BoltAxisDesc = "OutDir（腹板高强螺栓水平）",
                    Status = "Verified",
                    FixNote = "柱翼缘间横向加劲肋伸出翼缘外与梁翼缘全熔透焊，腹板双面或单面剪力板高强螺栓。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamColumnHaunchedMoment,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（柱轴竖直）",
                    SecDirDesc = "梁轴水平外向",
                    PlateNormalDesc = "SecDir（加腋端板竖直）",
                    BoltAxisDesc = "SecDir（端板高强螺栓水平沿梁轴）",
                    Status = "Verified",
                    FixNote = "梁端上/下/双侧焊接楔形腋板增大抗弯截面，端板与柱翼缘高强螺栓刚接。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamWebOpeningReinforced,
                    Category = "梁梁类",
                    MainDirDesc = "主梁轴水平方向",
                    SecDirDesc = "OutDir×MainDir（水平侧向）",
                    PlateNormalDesc = "SecDir（贴合腹板两侧补强板）",
                    BoltAxisDesc = "SecDir（侧向）",
                    Status = "Verified",
                    FixNote = "梁腹板圆形/矩形开洞周边焊环形或纵横向补强板与加劲肋，满足 GB 50017 第 6.5 节构造。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.CfstColumnRingPlate,
                    Category = "梁柱类",
                    MainDirDesc = "+Z（钢管混凝土柱轴）",
                    SecDirDesc = "梁轴水平外向",
                    PlateNormalDesc = "OutDir（腹板连接板竖直；环板水平+Z）",
                    BoltAxisDesc = "OutDir（腹板螺栓水平）",
                    Status = "Verified",
                    FixNote = "圆/方钢管混凝土柱采用外加强环板、内加强环板或穿心牛腿与钢梁刚接。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ColumnSectionTransitionSplice,
                    Category = "柱拼接类",
                    MainDirDesc = "+Z（柱轴竖直）",
                    SecDirDesc = "柱强轴水平投影",
                    PlateNormalDesc = "SecDir（拼接板法向）",
                    BoltAxisDesc = "SecDir（拼接螺栓水平）",
                    Status = "Verified",
                    FixNote = "箱形柱转 H/十字形或变截面 H 柱过渡段拼接，含过渡隔板、斜板与高强螺栓拼接板。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.RhsDirectWeldedJoint,
                    Category = "管相贯类",
                    MainDirDesc = "方/矩形主管轴线",
                    SecDirDesc = "与主管正交的支管平面方向",
                    PlateNormalDesc = "OutDir（支管与主管共面法向）",
                    BoltAxisDesc = "OutDir（全周相贯坡口焊）",
                    Status = "Verified",
                    FixNote = "RHS/SHS 方矩形管 T/Y/K/X 间隙或搭接相贯节点，支管端相贯线切割全周焊接。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.SpaceGridWeldedHollowSphere,
                    Category = "管相贯类",
                    MainDirDesc = "主杆件轴线",
                    SecDirDesc = "与主杆正交方向",
                    PlateNormalDesc = "OutDir（球面法向）",
                    BoltAxisDesc = "MainDir（杆端坡口焊/加劲肋）",
                    Status = "Verified",
                    FixNote = "带肋/不带肋焊接空心球网架节点，钢管端头与空心球环向全熔透焊。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.SpaceGridBoltedSphere,
                    Category = "管相贯类",
                    MainDirDesc = "主杆件轴线",
                    SecDirDesc = "与主杆正交方向",
                    PlateNormalDesc = "OutDir（球面法向）",
                    BoltAxisDesc = "MainDir（高强螺栓沿杆轴拧入球孔）",
                    Status = "Verified",
                    FixNote = "螺栓球 + 六角套筒 + 锥头/封板 + 高强螺栓 + 销钉完整装配。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.BeamToBeamCopeSupport,
                    Category = "梁梁类",
                    MainDirDesc = "主梁轴水平方向",
                    SecDirDesc = "OutDir×MainDir（水平侧向）",
                    PlateNormalDesc = "MainDir（切角端剪力板/支托竖向板）",
                    BoltAxisDesc = "MainDir（高强螺栓水平）",
                    Status = "Verified",
                    FixNote = "主次梁平顶单/双侧切角圆角过渡与高差支托节点，含加劲肋与高强螺栓。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.EccentricBraceLinkStiffener,
                    Category = "支撑类",
                    MainDirDesc = "耗能梁段/主梁轴",
                    SecDirDesc = "斜撑轴向正交分量",
                    PlateNormalDesc = "OutDir（节点板及加劲肋平面法向）",
                    BoltAxisDesc = "OutDir（高强螺栓垂直节点板）",
                    Status = "Verified",
                    FixNote = "偏心支撑耗能梁段设腹板竖向加劲肋并与斜撑节点板连接。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.SteelBearingPlateSupport,
                    Category = "柱脚类",
                    MainDirDesc = "+Z（支座竖向轴）",
                    SecDirDesc = "水平投影（+X）",
                    PlateNormalDesc = "+Z（支座底板水平）",
                    BoltAxisDesc = "-Z（锚栓竖直向下）",
                    Status = "Verified",
                    FixNote = "平板/弧形/球型/盆式钢支座，含上下支座板、承压芯体与锚栓。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.PurlinGirtBracketPlate,
                    Category = "梁梁类",
                    MainDirDesc = "刚架梁/柱轴方向",
                    SecDirDesc = "檩条/墙梁轴向",
                    PlateNormalDesc = "MainDir（檩托板面法向）",
                    BoltAxisDesc = "MainDir（水平固定螺栓）",
                    Status = "Verified",
                    FixNote = "门刚檩托板/墙梁托板带或不带加劲肋，含安装螺栓孔与斜拉条孔。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.CastSteelMultiLegJoint,
                    Category = "管节点类",
                    MainDirDesc = "铸钢汇交主管轴向",
                    SecDirDesc = "空间多肢分支轴向基准",
                    PlateNormalDesc = "OutDir（过渡环板与坡口对接基准面）",
                    BoltAxisDesc = "无螺栓（全熔透等壁厚坡口焊接）",
                    Status = "Verified",
                    FixNote = "铸钢 2~8 肢空间渐变汇交本体 + 等壁厚钢管坡口段 + 环向加劲环板。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.ViscousDamperDoubleEarPlate,
                    Category = "支撑类",
                    MainDirDesc = "支座端板/柱梁轴向",
                    SecDirDesc = "阻尼器轴向正交分量",
                    PlateNormalDesc = "OutDir（双耳板与补强环板面法向）",
                    BoltAxisDesc = "OutDir（销轴轴向垂直耳板平面）",
                    Status = "Verified",
                    FixNote = "粘滞阻尼器上下双耳板+孔周补强环板+销轴/挡板+阻尼器叉耳与连接螺栓组。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.TubularKKJointWelded,
                    Category = "管节点类",
                    MainDirDesc = "空间圆管主管轴向",
                    SecDirDesc = "两平面支管基准方向",
                    PlateNormalDesc = "OutDir（双平面支管空间交汇面法向）",
                    BoltAxisDesc = "无螺栓（马鞍形全周相贯坡口焊）",
                    Status = "Verified",
                    FixNote = "空间 KK 型两平面 4 支管马鞍口相贯焊接节点 + 主管环向加劲环板。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.OrthotropicDeckURibDiaphragmCutout,
                    Category = "梁梁类",
                    MainDirDesc = "纵桥向闭口 U 肋轴向",
                    SecDirDesc = "横桥向横隔板面方向",
                    PlateNormalDesc = "MainDir（横隔板平面法向沿纵桥向）",
                    BoltAxisDesc = "无螺栓（肋板角焊缝与横隔板弧形切口）",
                    Status = "Verified",
                    FixNote = "钢桥正交异性顶板+闭口 U 肋+苹果形/钥匙孔弧形切口横隔板与加劲肋。"
                },
                new ConnectionAuditSpec
                {
                    Type = ConnectionType.XBraceCrossingGussetNode,
                    Category = "支撑类",
                    MainDirDesc = "贯通斜撑轴向",
                    SecDirDesc = "交叉断开斜撑正交分量",
                    PlateNormalDesc = "OutDir（上下错层中心过板平面法向）",
                    BoltAxisDesc = "OutDir（中心高强螺栓垂直过板平面）",
                    Status = "Verified",
                    FixNote = "X 形交叉支撑上下错层中心过板节点，含中心高强螺栓组、填板与加劲肋。"
                }
            };
        }
    }
}
