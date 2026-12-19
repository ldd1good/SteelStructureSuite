using System;
using System.Collections.Generic;

namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>
    /// 零 AutoCAD 依赖的杆件几何摘要（世界坐标系，单位 mm），
    /// 供节点拾取最近杆件、轴向分类、交点定位与类型校验共同使用。
    /// </summary>
    public sealed class MemberGeometrySummary
    {
        public double StartX { get; set; }
        public double StartY { get; set; }
        public double StartZ { get; set; }

        public double EndX { get; set; }
        public double EndY { get; set; }
        public double EndZ { get; set; }

        public double AxisX { get; set; }
        public double AxisY { get; set; }
        public double AxisZ { get; set; }

        public double WebDirX { get; set; }
        public double WebDirY { get; set; }
        public double WebDirZ { get; set; }

        public string SectionName { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Handle { get; set; } = string.Empty;

        public bool IsColumn { get; set; }
        public bool IsHorizontal { get; set; }
        public bool IsInclined { get; set; }
        public bool IsTubular { get; set; }

        /// <summary>
        /// 从起终点与可选腹板方向构造已归一化、已分类的杆件几何摘要。
        /// </summary>
        public static MemberGeometrySummary Create(
            double startX, double startY, double startZ,
            double endX, double endY, double endZ,
            string sectionName = "",
            string roleName = "",
            string tag = "",
            string handle = "",
            double webDirX = 1.0, double webDirY = 0.0, double webDirZ = 0.0,
            bool? isTubularOverride = null)
        {
            double dx = endX - startX;
            double dy = endY - startY;
            double dz = endZ - startZ;
            double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            double ax = len > 1e-9 ? dx / len : 0.0;
            double ay = len > 1e-9 ? dy / len : 0.0;
            double az = len > 1e-9 ? dz / len : 0.0;

            ConnectionSelectionRules.ClassifyAxis(ax, ay, az, out bool isCol, out bool isHoriz, out bool isIncl);

            double wLen = Math.Sqrt(webDirX * webDirX + webDirY * webDirY + webDirZ * webDirZ);
            double wx = wLen > 1e-9 ? webDirX / wLen : 1.0;
            double wy = wLen > 1e-9 ? webDirY / wLen : 0.0;
            double wz = wLen > 1e-9 ? webDirZ / wLen : 0.0;

            bool tubular = isTubularOverride.HasValue
                ? isTubularOverride.Value
                : ConnectionSelectionRules.IsTubularSectionName(sectionName);

            return new MemberGeometrySummary
            {
                StartX = startX,
                StartY = startY,
                StartZ = startZ,
                EndX = endX,
                EndY = endY,
                EndZ = endZ,
                AxisX = ax,
                AxisY = ay,
                AxisZ = az,
                WebDirX = wx,
                WebDirY = wy,
                WebDirZ = wz,
                SectionName = sectionName ?? string.Empty,
                RoleName = roleName ?? string.Empty,
                Tag = tag ?? string.Empty,
                Handle = handle ?? string.Empty,
                IsColumn = isCol,
                IsHorizontal = isHoriz,
                IsInclined = isIncl,
                IsTubular = tubular
            };
        }
    }

    /// <summary>节点拾取与构件匹配校验结果。</summary>
    public sealed class SelectionValidationResult
    {
        public bool IsValid { get; set; }
        public string Message { get; set; } = string.Empty;

        public static SelectionValidationResult Ok(string message = "")
        {
            return new SelectionValidationResult
            {
                IsValid = true,
                Message = message ?? string.Empty
            };
        }

        public static SelectionValidationResult Fail(string message)
        {
            return new SelectionValidationResult
            {
                IsValid = false,
                Message = message ?? string.Empty
            };
        }
    }

    /// <summary>模型空间已有节点的轻量化去重签名。</summary>
    public sealed class ExistingConnectionSignature
    {
        public ConnectionType ConnectionType { get; set; }
        public string MainHandle { get; set; } = string.Empty;
        public string SecondaryHandle { get; set; } = string.Empty;
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double OriginZ { get; set; }
        public string GroupName { get; set; } = string.Empty;
    }

    /// <summary>
    /// 节点拾取、杆件轴向分类、交点/柱底定位、类型匹配校验与去重纯逻辑引擎（零 AutoCAD 依赖，兼容 net48 / net8.0）。
    /// </summary>
    public static class ConnectionSelectionRules
    {
        /// <summary>竖向立柱判定阈值：|axis.Z| >= 0.85。</summary>
        public const double ColumnAxisZThreshold = 0.85;

        /// <summary>水平梁判定阈值：|axis.Z| <= 0.25。</summary>
        public const double HorizontalAxisZThreshold = 0.25;

        /// <summary>柱拼接允许最大轴线夹角（度）。</summary>
        public const double ColumnSpliceMaxAngleDeg = 5.0;

        /// <summary>梁梁铰接共线拒绝阈值（|dot| >= 0.985，约 10° 以内视为共线）。</summary>
        public const double CollinearDotThreshold = 0.985;

        /// <summary>按轴线方向向量分类为立柱、水平梁或斜杆。</summary>
        public static void ClassifyAxis(
            double ax, double ay, double az,
            out bool isColumn, out bool isHorizontal, out bool isInclined)
        {
            double len = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (len <= 1e-9)
            {
                isColumn = false;
                isHorizontal = false;
                isInclined = false;
                return;
            }

            double absZ = Math.Abs(az / len);
            isColumn = absZ >= ColumnAxisZThreshold;
            isHorizontal = absZ <= HorizontalAxisZThreshold;
            isInclined = !isColumn && !isHorizontal;
        }

        /// <summary>判断是否属于 7 类柱脚/预埋锚栓节点。</summary>
        public static bool IsColumnBaseType(ConnectionType type)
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

        /// <summary>判断是否属于梁柱类节点（含悬臂牛腿）。</summary>
        public static bool IsBeamColumnType(ConnectionType type)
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

        /// <summary>判断是否属于梁梁类节点。</summary>
        public static bool IsBeamToBeamType(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamToBeamShearPlate:
                case ConnectionType.BeamSpliceBolted:
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.PurlinCzLapConnection:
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

        /// <summary>判断是否属于支撑类节点。</summary>
        public static bool IsBraceType(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BraceGussetPlate:
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.EccentricBraceLinkStiffener:
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.XBraceCrossingGussetNode:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断是否属于管节点/球节点/法兰节点。</summary>
        public static bool IsTubularOrSphereType(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.SpaceGridSphereNode:
                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.RhsDirectWeldedJoint:
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                case ConnectionType.CastSteelMultiLegJoint:
                case ConnectionType.TubularKKJointWelded:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>判断截面名称是否为圆管、方管、矩形管或管材。</summary>
        public static bool IsTubularSectionName(string sectionName)
        {
            if (string.IsNullOrWhiteSpace(sectionName)) return false;
            string s = sectionName.Trim();
            string upper = s.ToUpperInvariant();

            if (upper.StartsWith("CHS", StringComparison.Ordinal) ||
                upper.StartsWith("SHS", StringComparison.Ordinal) ||
                upper.StartsWith("RHS", StringComparison.Ordinal) ||
                upper.StartsWith("PIPE", StringComparison.Ordinal) ||
                upper.StartsWith("TUBE", StringComparison.Ordinal) ||
                upper.StartsWith("DN", StringComparison.Ordinal) ||
                upper.StartsWith("Φ", StringComparison.Ordinal) ||
                upper.StartsWith("Ø", StringComparison.Ordinal) ||
                upper.StartsWith("□", StringComparison.Ordinal) ||
                upper.IndexOf("管", StringComparison.Ordinal) >= 0)
            {
                return true;
            }

            // P219x8 / D219x8 / O219x8 等以 P/D 开头且紧跟数字的圆管标识（排除 PL 钢板、PB 等）
            if (upper.Length >= 2 && (upper[0] == 'P' || upper[0] == 'D') && char.IsDigit(upper[1]))
            {
                return true;
            }

            return false;
        }

        /// <summary>判断杆件是否为管材或网架球节点适用构件。</summary>
        public static bool IsTubularOrSphereCompatibleMember(ConnectionType type, MemberGeometrySummary member)
        {
            if (member == null) return false;
            if (member.IsTubular || IsTubularSectionName(member.SectionName))
                return true;

            if (type == ConnectionType.SpaceGridSphereNode)
            {
                string role = member.RoleName ?? string.Empty;
                string tag = member.Tag ?? string.Empty;
                if (role.IndexOf("网架", StringComparison.Ordinal) >= 0 ||
                    role.IndexOf("球", StringComparison.Ordinal) >= 0 ||
                    role.IndexOf("弦杆", StringComparison.Ordinal) >= 0 ||
                    role.IndexOf("腹杆", StringComparison.Ordinal) >= 0 ||
                    role.IndexOf("管", StringComparison.Ordinal) >= 0 ||
                    tag.IndexOf("SG", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    tag.IndexOf("GRID", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 按点到有限线段的最短距离找出被点选的最近杆件 part 索引。
        /// </summary>
        public static int FindNearestPartIndex(
            IReadOnlyList<MemberGeometrySummary> parts,
            double pickX, double pickY, double pickZ)
        {
            if (parts == null || parts.Count == 0) return -1;

            int bestIndex = -1;
            double bestDistSq = double.MaxValue;

            for (int i = 0; i < parts.Count; i++)
            {
                MemberGeometrySummary part = parts[i];
                if (part == null) continue;

                double dSq = PointToSegmentDistanceSquared(
                    pickX, pickY, pickZ,
                    part.StartX, part.StartY, part.StartZ,
                    part.EndX, part.EndY, part.EndZ);

                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// 计算柱脚原点：取立柱较低端点（Z 较小端）的截面中心 (x, y, minZ)。
        /// </summary>
        public static void ComputeColumnBaseOrigin(
            MemberGeometrySummary colPart,
            out double ox, out double oy, out double oz)
        {
            if (colPart == null)
            {
                ox = 0.0;
                oy = 0.0;
                oz = 0.0;
                return;
            }

            if (colPart.StartZ <= colPart.EndZ)
            {
                ox = colPart.StartX;
                oy = colPart.StartY;
                oz = colPart.StartZ;
            }
            else
            {
                ox = colPart.EndX;
                oy = colPart.EndY;
                oz = colPart.EndZ;
            }
        }

        /// <summary>
        /// 计算两有限线段最近点（返回主构件线段 a 上距次构件线段 b 最近的交点/垂足；
        /// 当两线段相交时与精确交点完全一致）。
        /// </summary>
        public static void ComputeSegmentClosestPoint(
            MemberGeometrySummary a,
            MemberGeometrySummary b,
            out double ox, out double oy, out double oz)
        {
            if (a == null && b == null)
            {
                ox = 0.0; oy = 0.0; oz = 0.0;
                return;
            }
            if (a == null)
            {
                ox = (b.StartX + b.EndX) * 0.5;
                oy = (b.StartY + b.EndY) * 0.5;
                oz = (b.StartZ + b.EndZ) * 0.5;
                return;
            }
            if (b == null)
            {
                ox = (a.StartX + a.EndX) * 0.5;
                oy = (a.StartY + a.EndY) * 0.5;
                oz = (a.StartZ + a.EndZ) * 0.5;
                return;
            }

            ComputeSegmentClosestPair(
                a.StartX, a.StartY, a.StartZ, a.EndX, a.EndY, a.EndZ,
                b.StartX, b.StartY, b.StartZ, b.EndX, b.EndY, b.EndZ,
                out double c1x, out double c1y, out double c1z,
                out double _, out double _, out double _);

            ox = c1x;
            oy = c1y;
            oz = c1z;
        }

        /// <summary>计算两有限线段之间的最短欧氏距离（mm）。</summary>
        public static double ComputeSegmentDistance(MemberGeometrySummary a, MemberGeometrySummary b)
        {
            if (a == null || b == null) return double.MaxValue;

            ComputeSegmentClosestPair(
                a.StartX, a.StartY, a.StartZ, a.EndX, a.EndY, a.EndZ,
                b.StartX, b.StartY, b.StartZ, b.EndX, b.EndY, b.EndZ,
                out double c1x, out double c1y, out double c1z,
                out double c2x, out double c2y, out double c2z);

            double dx = c1x - c2x;
            double dy = c1y - c2y;
            double dz = c1z - c2z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// 将拾取点投影到杆件有限轴线上（用于柱拼接定位）。
        /// </summary>
        public static void ProjectPointOntoAxis(
            MemberGeometrySummary a,
            double px, double py, double pz,
            out double ox, out double oy, out double oz)
        {
            if (a == null)
            {
                ox = px; oy = py; oz = pz;
                return;
            }

            double dx = a.EndX - a.StartX;
            double dy = a.EndY - a.StartY;
            double dz = a.EndZ - a.StartZ;
            double lenSq = dx * dx + dy * dy + dz * dz;
            if (lenSq <= 1e-9)
            {
                ox = a.StartX;
                oy = a.StartY;
                oz = a.StartZ;
                return;
            }

            double t = ((px - a.StartX) * dx + (py - a.StartY) * dy + (pz - a.StartZ) * dz) / lenSq;
            t = Clamp01(t);
            ox = a.StartX + dx * t;
            oy = a.StartY + dy * t;
            oz = a.StartZ + dz * t;
        }

        /// <summary>
        /// 单构件拾取校验（用于柱脚节点校验及双构件节点主构件预检）。
        /// </summary>
        public static SelectionValidationResult ValidateSingleMember(
            ConnectionType type,
            MemberGeometrySummary main)
        {
            if (main == null)
                return SelectionValidationResult.Fail("未识别到有效钢结构构件，请重新选择。");

            EnsureClassification(main, out bool isCol, out bool isHoriz, out bool _);

            if (IsColumnBaseType(type))
            {
                if (!isCol)
                    return SelectionValidationResult.Fail("柱脚节点只能选择竖向立柱，请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (IsBeamColumnType(type))
            {
                if (!isCol)
                    return SelectionValidationResult.Fail("梁柱节点的主构件必须为竖向立柱，请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (IsBeamToBeamType(type))
            {
                if (!isHoriz)
                    return SelectionValidationResult.Fail("梁梁类节点的主构件必须为水平梁，请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (type == ConnectionType.ColumnSpliceBolted || type == ConnectionType.ColumnSectionTransitionSplice)
            {
                if (!isCol)
                    return SelectionValidationResult.Fail("柱拼接节点的主构件必须为竖向立柱，请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (type == ConnectionType.PortalFrameRidgeEndPlate)
            {
                if (isCol)
                    return SelectionValidationResult.Fail("门刚屋脊节点不能选择竖向立柱，请选择屋面梁或横梁。");
                return SelectionValidationResult.Ok();
            }

            if (IsTubularOrSphereType(type))
            {
                if (!IsTubularOrSphereCompatibleMember(type, main))
                {
                    return type == ConnectionType.SpaceGridSphereNode
                        ? SelectionValidationResult.Fail("网架球节点只能选择圆管、方管或网架杆件，请重新选择。")
                        : SelectionValidationResult.Fail("管节点/法兰节点只能选择圆管或方管等管材构件，请重新选择。");
                }
                return SelectionValidationResult.Ok();
            }

            // 支撑类节点的主构件可以是立柱或水平梁
            return SelectionValidationResult.Ok();
        }

        /// <summary>
        /// 双构件配对拾取校验（梁柱、梁梁、支撑、柱拼接、管节点/球节点/法兰等）。
        /// </summary>
        public static SelectionValidationResult ValidatePairMembers(
            ConnectionType type,
            MemberGeometrySummary main,
            MemberGeometrySummary secondary)
        {
            if (main == null)
                return SelectionValidationResult.Fail("未识别到有效主构件，请重新选择。");

            if (IsColumnBaseType(type))
                return ValidateSingleMember(type, main);

            if (secondary == null)
                return SelectionValidationResult.Fail("未识别到有效次构件，请重新选择。");

            if (IsSameMemberSegment(main, secondary))
                return SelectionValidationResult.Fail("主构件与次构件不能为同一根杆件，请重新选择。");

            EnsureClassification(main, out bool mainCol, out bool mainHoriz, out bool _);
            EnsureClassification(secondary, out bool secCol, out bool secHoriz, out bool secIncl);

            if (IsBeamColumnType(type))
            {
                if (!mainCol)
                    return SelectionValidationResult.Fail("梁柱节点的主构件必须为竖向立柱，请重新选择。");
                if (!secHoriz)
                    return SelectionValidationResult.Fail("梁柱节点的次构件必须为水平梁，请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (IsBeamToBeamType(type))
            {
                if (!mainHoriz)
                    return SelectionValidationResult.Fail("梁梁类节点的主构件必须为水平梁，请重新选择。");
                if (!secHoriz)
                    return SelectionValidationResult.Fail("梁梁类节点的次构件必须为水平梁，请重新选择。");

                if (type == ConnectionType.BeamToBeamShearPlate)
                {
                    double absDot = Math.Abs(ComputeNormalizedAxisDot(main, secondary));
                    if (absDot >= CollinearDotThreshold)
                        return SelectionValidationResult.Fail("梁梁铰接节点的两根水平梁不能共线，请重新选择相交的主梁与次梁。");
                }
                return SelectionValidationResult.Ok();
            }

            if (IsBraceType(type))
            {
                if (!secIncl)
                    return SelectionValidationResult.Fail("支撑节点的次构件必须为斜杆（0.25 < |axis.Z| < 0.85），请重新选择。");
                return SelectionValidationResult.Ok();
            }

            if (type == ConnectionType.ColumnSpliceBolted || type == ConnectionType.ColumnSectionTransitionSplice)
            {
                if (!mainCol || !secCol)
                    return SelectionValidationResult.Fail("柱拼接节点的两段构件均必须为竖向立柱，请重新选择。");

                double absDot = Math.Abs(ComputeNormalizedAxisDot(main, secondary));
                double cosLimit = Math.Cos(ColumnSpliceMaxAngleDeg * Math.PI / 180.0);
                if (absDot < cosLimit)
                    return SelectionValidationResult.Fail("柱拼接节点的两段立柱轴线夹角必须小于 5°，请重新选择。");

                return SelectionValidationResult.Ok();
            }

            if (type == ConnectionType.PortalFrameRidgeEndPlate)
            {
                if (mainCol || secCol)
                    return SelectionValidationResult.Fail("门刚屋脊节点不能选择竖向立柱，请选择屋面梁或横梁。");
                return SelectionValidationResult.Ok();
            }

            if (IsTubularOrSphereType(type))
            {
                if (!IsTubularOrSphereCompatibleMember(type, main) ||
                    !IsTubularOrSphereCompatibleMember(type, secondary))
                {
                    return type == ConnectionType.SpaceGridSphereNode
                        ? SelectionValidationResult.Fail("网架球节点只能选择圆管、方管或网架杆件，请重新选择。")
                        : SelectionValidationResult.Fail("管节点/法兰节点只能选择圆管或方管等管材构件，请重新选择。");
                }
                return SelectionValidationResult.Ok();
            }

            return SelectionValidationResult.Ok();
        }

        /// <summary>
        /// 节点重复位置判重：同节点类型 + 同主/次 Handle + 空间距离 <= tolMm（默认 5.0mm）。
        /// </summary>
        public static bool IsDuplicateConnectionLocation(
            ConnectionType type,
            string mainHandle,
            string secHandle,
            double ox, double oy, double oz,
            IEnumerable<ExistingConnectionSignature> existing,
            double tolMm = 5.0)
        {
            return FindDuplicateConnection(type, mainHandle, secHandle, ox, oy, oz, existing, tolMm) != null;
        }

        /// <summary>
        /// 查找命中的重复节点签名，未命中返回 null。
        /// </summary>
        public static ExistingConnectionSignature FindDuplicateConnection(
            ConnectionType type,
            string mainHandle,
            string secHandle,
            double ox, double oy, double oz,
            IEnumerable<ExistingConnectionSignature> existing,
            double tolMm = 5.0)
        {
            if (existing == null) return null;

            string normMain = NormalizeHandle(mainHandle);
            string normSec = NormalizeHandle(secHandle);
            double tol = tolMm < 0.0 ? 0.0 : tolMm;
            double tolSq = tol * tol;

            foreach (ExistingConnectionSignature item in existing)
            {
                if (item == null) continue;
                if (item.ConnectionType != type) continue;

                string itemMain = NormalizeHandle(item.MainHandle);
                string itemSec = NormalizeHandle(item.SecondaryHandle);

                bool handlesMatch =
                    (string.Equals(normMain, itemMain, StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(normSec, itemSec, StringComparison.OrdinalIgnoreCase)) ||
                    (!string.IsNullOrEmpty(normSec) &&
                     string.Equals(normMain, itemSec, StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(normSec, itemMain, StringComparison.OrdinalIgnoreCase));

                if (!handlesMatch) continue;

                double dx = ox - item.OriginX;
                double dy = oy - item.OriginY;
                double dz = oz - item.OriginZ;
                double distSq = dx * dx + dy * dy + dz * dz;
                if (distSq <= tolSq + 1e-9)
                {
                    return item;
                }
            }

            return null;
        }

        private static string NormalizeHandle(string handle)
        {
            return string.IsNullOrWhiteSpace(handle) ? string.Empty : handle.Trim();
        }

        private static void EnsureClassification(
            MemberGeometrySummary m,
            out bool isCol, out bool isHoriz, out bool isIncl)
        {
            double ax = m.AxisX;
            double ay = m.AxisY;
            double az = m.AxisZ;
            double len = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (len <= 1e-9)
            {
                ax = m.EndX - m.StartX;
                ay = m.EndY - m.StartY;
                az = m.EndZ - m.StartZ;
                len = Math.Sqrt(ax * ax + ay * ay + az * az);
            }

            if (len > 1e-9)
            {
                ClassifyAxis(ax, ay, az, out isCol, out isHoriz, out isIncl);
            }
            else
            {
                isCol = m.IsColumn;
                isHoriz = m.IsHorizontal;
                isIncl = m.IsInclined;
            }
        }

        private static double ComputeNormalizedAxisDot(MemberGeometrySummary a, MemberGeometrySummary b)
        {
            GetNormalizedAxis(a, out double ax, out double ay, out double az);
            GetNormalizedAxis(b, out double bx, out double by, out double bz);
            return ax * bx + ay * by + az * bz;
        }

        private static void GetNormalizedAxis(MemberGeometrySummary m, out double ax, out double ay, out double az)
        {
            ax = m.AxisX;
            ay = m.AxisY;
            az = m.AxisZ;
            double len = Math.Sqrt(ax * ax + ay * ay + az * az);
            if (len <= 1e-9)
            {
                ax = m.EndX - m.StartX;
                ay = m.EndY - m.StartY;
                az = m.EndZ - m.StartZ;
                len = Math.Sqrt(ax * ax + ay * ay + az * az);
            }
            if (len > 1e-9)
            {
                ax /= len;
                ay /= len;
                az /= len;
            }
            else
            {
                ax = 0.0;
                ay = 0.0;
                az = 0.0;
            }
        }

        private static bool IsSameMemberSegment(MemberGeometrySummary a, MemberGeometrySummary b)
        {
            if (ReferenceEquals(a, b)) return true;

            string ha = NormalizeHandle(a.Handle);
            string hb = NormalizeHandle(b.Handle);
            if (string.IsNullOrEmpty(ha) || !string.Equals(ha, hb, StringComparison.OrdinalIgnoreCase))
                return false;

            // 多杆件组合体（如门架）各杆件共享同一实体 Handle，因此仅当起终点也重合时才视为同一杆件
            bool sameOrder =
                DistanceSquared(a.StartX, a.StartY, a.StartZ, b.StartX, b.StartY, b.StartZ) <= 1.0 &&
                DistanceSquared(a.EndX, a.EndY, a.EndZ, b.EndX, b.EndY, b.EndZ) <= 1.0;
            bool reverseOrder =
                DistanceSquared(a.StartX, a.StartY, a.StartZ, b.EndX, b.EndY, b.EndZ) <= 1.0 &&
                DistanceSquared(a.EndX, a.EndY, a.EndZ, b.StartX, b.StartY, b.StartZ) <= 1.0;
            return sameOrder || reverseOrder;
        }

        private static double DistanceSquared(
            double x1, double y1, double z1,
            double x2, double y2, double z2)
        {
            double dx = x1 - x2;
            double dy = y1 - y2;
            double dz = z1 - z2;
            return dx * dx + dy * dy + dz * dz;
        }

        private static double PointToSegmentDistanceSquared(
            double px, double py, double pz,
            double ax, double ay, double az,
            double bx, double by, double bz)
        {
            double dx = bx - ax;
            double dy = by - ay;
            double dz = bz - az;
            double lenSq = dx * dx + dy * dy + dz * dz;
            if (lenSq <= 1e-9)
                return DistanceSquared(px, py, pz, ax, ay, az);

            double t = ((px - ax) * dx + (py - ay) * dy + (pz - az) * dz) / lenSq;
            t = Clamp01(t);
            double cx = ax + dx * t;
            double cy = ay + dy * t;
            double cz = az + dz * t;
            return DistanceSquared(px, py, pz, cx, cy, cz);
        }

        private static void ComputeSegmentClosestPair(
            double p1x, double p1y, double p1z,
            double q1x, double q1y, double q1z,
            double p2x, double p2y, double p2z,
            double q2x, double q2y, double q2z,
            out double c1x, out double c1y, out double c1z,
            out double c2x, out double c2y, out double c2z)
        {
            double d1x = q1x - p1x, d1y = q1y - p1y, d1z = q1z - p1z;
            double d2x = q2x - p2x, d2y = q2y - p2y, d2z = q2z - p2z;
            double rx = p1x - p2x, ry = p1y - p2y, rz = p1z - p2z;

            double a = d1x * d1x + d1y * d1y + d1z * d1z;
            double e = d2x * d2x + d2y * d2y + d2z * d2z;
            double f = d2x * rx + d2y * ry + d2z * rz;

            double s, t;

            if (a <= 1e-9 && e <= 1e-9)
            {
                s = 0.0;
                t = 0.0;
            }
            else if (a <= 1e-9)
            {
                s = 0.0;
                t = Clamp01(f / e);
            }
            else
            {
                double c = d1x * rx + d1y * ry + d1z * rz;
                if (e <= 1e-9)
                {
                    t = 0.0;
                    s = Clamp01(-c / a);
                }
                else
                {
                    double b = d1x * d2x + d1y * d2y + d1z * d2z;
                    double denom = a * e - b * b;

                    if (Math.Abs(denom) > 1e-9)
                    {
                        s = Clamp01((b * f - c * e) / denom);
                    }
                    else
                    {
                        // 平行/共线时选取与 b 端最接近的 s
                        double distToP2 = PointToSegmentDistanceSquared(p2x, p2y, p2z, p1x, p1y, p1z, q1x, q1y, q1z);
                        double distToQ2 = PointToSegmentDistanceSquared(q2x, q2y, q2z, p1x, p1y, p1z, q1x, q1y, q1z);
                        if (distToP2 <= distToQ2)
                            s = Clamp01(((p2x - p1x) * d1x + (p2y - p1y) * d1y + (p2z - p1z) * d1z) / a);
                        else
                            s = Clamp01(((q2x - p1x) * d1x + (q2y - p1y) * d1y + (q2z - p1z) * d1z) / a);
                    }

                    t = (b * s + f) / e;
                    if (t < 0.0)
                    {
                        t = 0.0;
                        s = Clamp01(-c / a);
                    }
                    else if (t > 1.0)
                    {
                        t = 1.0;
                        s = Clamp01((b - c) / a);
                    }
                }
            }

            c1x = p1x + d1x * s;
            c1y = p1y + d1y * s;
            c1z = p1z + d1z * s;

            c2x = p2x + d2x * t;
            c2y = p2y + d2y * t;
            c2z = p2z + d2z * t;
        }

        private static double Clamp01(double value)
        {
            if (value < 0.0) return 0.0;
            if (value > 1.0) return 1.0;
            return value;
        }
    }
}
