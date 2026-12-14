using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>节点切平标准类型。</summary>
    public enum JointTrimMode
    {
        /// <summary>自动判定：主从杆件贴面平切，同级斜交/转角对角斜切。</summary>
        Auto = 0,
        /// <summary>贴面平切（GB 50017 T型/K型节点）：次杆端头贴合主杆外轮廓面切平，主杆保持完整。</summary>
        FlushToPrimary = 1,
        /// <summary>对角斜切（L型转角/屋脊节点）：两相交杆件沿角平分面各自斜切（90°即45°对角斜切）。</summary>
        MiterBisector = 2,
        /// <summary>单杆定角斜切：按指定角度与截面轴向对杆件端头斜切（30°/45°/60°等）。</summary>
        BevelEnd = 3,
        /// <summary>水平切平：将斜杆或立柱端头按水平面（Z=0 或指定标高）切平。</summary>
        HorizontalLevel = 4,
        /// <summary>恢复平端：清除既有节点切平记录，恢复为原始完整平端。</summary>
        RestoreFlat = 5
    }

    /// <summary>
    /// 杆件连接处的几何处理：斜接（miter）、主从贴面平切、单杆斜切与水平切平。
    ///
    /// 设计约束（非常重要）：
    ///   本服务只修改 <see cref="SteelStructureBuilder.SolidMemberPart.Solid"/> 的几何，
    ///   <b>绝不修改 StartPt / EndPt</b>。
    ///   因此材料明细、单根下料长度、图纸标注始终是「切割前的真实长度」，
    ///   而三维显示与详图轮廓则是「切割后的真实接头形态」。
    /// </summary>
    public static class SteelJointService
    {
        /// <summary>总开关：启用连接处真实斜接与主从切平处理。</summary>
        public static bool Enabled = true;

        /// <summary>近垂直阈值：|cos| 小于此值视为垂直对接，无需斜接。</summary>
        private const double PerpendicularCos = 0.26;      // 约 75°

        /// <summary>近共线阈值：|cos| 大于此值视为共线，无需斜接。</summary>
        private const double CollinearCos = 0.985;         // 约 10°

        /// <summary>交点必须落在两端点参数区间内，避免把中间交叉的杆件误判为端部连接。</summary>
        private const double EndZoneMin = 0.12;
        private const double EndZoneMax = 0.88;

        /// <summary>切割量小于该值（mm）时不动实体，避免无意义的布尔运算。</summary>
        private const double MinCutDepthMm = 1.0;

        private sealed class AxisInfo
        {
            public Point3d Start;
            public Point3d End;
            public Vector3d Dir;
            public double Length;
            public double HalfWidth;
        }

        /// <summary>一次端部斜接的计算结果（不含布尔运算，便于独立验证）。</summary>
        public sealed class JointCut
        {
            public int PartIndexA;
            public int PartIndexB;
            /// <summary>斜接平面通过点（两轴交点）。</summary>
            public Point3d PlanePoint;
            /// <summary>A 侧保留方向的法向（A 保留该法向正侧）。</summary>
            public Vector3d NormalA;
            /// <summary>B 侧保留方向的法向（B 保留该法向正侧），恒为 NormalA 的反向。</summary>
            public Vector3d NormalB;
        }

        /// <summary>
        /// 纯几何计算：判断两根杆件是否端部斜交、应沿哪个角平分面斜接。
        /// 不触碰任何 Solid3d，可脱离 AutoCAD 运行，便于单元验证。
        /// </summary>
        /// <returns>需要斜接的计划；无需处理时返回 null。</returns>
        public static JointCut PlanJoint(
            int indexA, Point3d startA, Point3d finishA, double halfWidthA,
            int indexB, Point3d startB, Point3d finishB, double halfWidthB)
        {
            var aa = MakeAxis(startA, finishA, halfWidthA);
            var ab = MakeAxis(startB, finishB, halfWidthB);
            if (aa == null || ab == null) return null;

            if (!TryClosestPoints(aa, ab, out Point3d xa, out Point3d xb, out double dist))
                return null;

            // 最近距离超过两者截面半宽之和，说明根本没接触
            double contactLimit = (aa.HalfWidth + ab.HalfWidth) * 0.85;
            if (dist > contactLimit) return null;

            Point3d joint = new Point3d(
                (xa.X + xb.X) * 0.5,
                (xa.Y + xb.Y) * 0.5,
                (xa.Z + xb.Z) * 0.5);

            // 交点必须落在两根杆件的端部区间，中间交叉不处理
            double ta = ParameterOnAxis(aa, xa);
            double tb = ParameterOnAxis(ab, xb);
            if (ta > EndZoneMin && ta < EndZoneMax) return null;
            if (tb > EndZoneMin && tb < EndZoneMax) return null;

            Vector3d dA = DirectionAwayFromJoint(aa, joint);
            Vector3d dB = DirectionAwayFromJoint(ab, joint);
            if (dA.Length < 0.5 || dB.Length < 0.5) return null;

            double cos = Math.Abs(dA.DotProduct(dB));

            // 近垂直：端面本就垂直，无需斜接
            if (cos < PerpendicularCos) return null;
            // 近共线：本身就是连续对接面，无需斜接
            if (cos > CollinearCos) return null;

            // 斜交：角平分面。法向沿 (dA - dB)，A 保留正侧、B 保留负侧。
            Vector3d normalA = (dA - dB);
            if (normalA.Length < 1e-6) return null;
            normalA = normalA.GetNormal();

            return new JointCut
            {
                PartIndexA = indexA,
                PartIndexB = indexB,
                PlanePoint = joint,
                NormalA = normalA,
                NormalB = -normalA
            };
        }

        /// <summary>
        /// 对一组构件执行连接处真实构造裁剪（角平分斜接 + 主从平切 + 落地平切）。
        /// 应在局部坐标系下、整体平移/旋转之前调用。
        /// </summary>
        /// <param name="parts">构件列表（会被就地修改实体几何，端点保持不变）。</param>
        /// <param name="warnings">可选：收集斜接失败的告警。</param>
        /// <returns>实际发生裁剪的构件数量。</returns>
        public static int ApplyJointTrims(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            List<string> warnings = null)
        {
            if (!Enabled || parts == null || parts.Count < 2) return 0;

            // 1. 挑出可参与接头处理的杆件（排除板件、曲线杆件、退化杆件）
            var indices = new List<int>();
            var axes = new Dictionary<int, AxisInfo>();
            var boxes = new Dictionary<int, Extents3d>();

            for (int i = 0; i < parts.Count; i++)
            {
                SteelStructureBuilder.SolidMemberPart p = parts[i];
                if (p?.Solid == null) continue;
                if (p.IsPlate) continue;
                if (p.Section == null) continue;
                if (p.PathPoints != null && p.PathPoints.Count > 2) continue;   // 弧/螺旋杆件不切

                AxisInfo axis = MakeAxis(p.StartPt, p.EndPt, Math.Max(p.Section.H, p.Section.B) * 0.5);
                if (axis == null) continue;

                Extents3d ext;
                try { ext = p.Solid.GeometricExtents; }
                catch { continue; }

                indices.Add(i);
                axes[i] = axis;
                boxes[i] = ext;
            }
            if (indices.Count < 1) return 0;

            var trimmed = new HashSet<int>();

            // 2. 两两处理端部接头（先用包围盒粗筛）
            for (int a = 0; a < indices.Count; a++)
            {
                for (int b = a + 1; b < indices.Count; b++)
                {
                    int ia = indices[a];
                    int ib = indices[b];
                    if (!ExtentsOverlap(boxes[ia], boxes[ib], 1.0)) continue;

                    SteelStructureBuilder.SolidMemberPart pa = parts[ia];
                    SteelStructureBuilder.SolidMemberPart pb = parts[ib];

                    int tierA = GetMemberHierarchyTier(pa.RoleName);
                    int tierB = GetMemberHierarchyTier(pb.RoleName);

                    try
                    {
                        if (tierA != tierB)
                        {
                            // 主从节点：只切次杆端头使其贴合主杆外表面，不动主杆
                            int iPrimary = tierA < tierB ? ia : ib;
                            int iSecondary = tierA < tierB ? ib : ia;
                            if (TrimSecondaryToPrimaryInternal(parts[iSecondary], axes[iSecondary], parts[iPrimary], axes[iPrimary], 1.5, warnings))
                            {
                                trimmed.Add(iSecondary);
                            }
                        }
                        else
                        {
                            // 同级节点（如屋脊双坡斜梁、转角扶手/弦杆）：沿角平分面斜接
                            JointCut cut = PlanJoint(
                                ia, axes[ia].Start, axes[ia].End, axes[ia].HalfWidth,
                                ib, axes[ib].Start, axes[ib].End, axes[ib].HalfWidth);
                            if (cut == null) continue;

                            if (CutMember(pa, cut.PlanePoint, cut.NormalA, warnings))
                                trimmed.Add(ia);
                            if (CutMember(pb, cut.PlanePoint, cut.NormalB, warnings))
                                trimmed.Add(ib);
                        }
                    }
                    catch (Exception ex)
                    {
                        warnings?.Add($"“{pa.RoleName}”与“{pb.RoleName}”接头裁剪失败：{ex.Message}");
                    }
                }
            }

            // 3. 落地斜杆底端水平切平（防止斜撑/梯梁底部斜插到 Z=0 以下）
            foreach (int idx in indices)
            {
                SteelStructureBuilder.SolidMemberPart p = parts[idx];
                AxisInfo ax = axes[idx];
                double absDz = Math.Abs(ax.Dir.Z);
                if (absDz < 0.08 || absDz > 0.96) continue; // 跳过纯水平或纯竖直杆件

                double minZ = Math.Min(ax.Start.Z, ax.End.Z);
                double maxZ = Math.Max(ax.Start.Z, ax.End.Z);
                if (minZ <= 20.0 && maxZ > 150.0)
                {
                    if (CutMember(p, new Point3d(0, 0, Math.Max(0.0, minZ)), Vector3d.ZAxis, warnings))
                        trimmed.Add(idx);
                }
            }

            return trimmed.Count;
        }

        /// <summary>
        /// 判定杆件主从层级：数值越小越为主杆（0=柱/主梁/弦杆/梯梁，1=次梁/系杆/檩条，2=斜撑/隅撑/腹杆/牛腿斜撑）。
        /// </summary>
        private static int GetMemberHierarchyTier(string roleName)
        {
            if (string.IsNullOrEmpty(roleName)) return 1;
            if (roleName.Contains("斜撑") || roleName.Contains("隅撑") || roleName.Contains("腹杆") ||
                roleName.Contains("撑杆") || roleName.Contains("横隔") || roleName.Contains("托臂"))
                return 2;
            if (roleName.Contains("立柱") || roleName.Contains("钢柱") || roleName.Contains("主柱") ||
                roleName.Contains("支柱") || roleName.Contains("主梁") || roleName.Contains("斜梁") ||
                roleName.Contains("边梁") || roleName.Contains("纵梁") || roleName.Contains("横梁") ||
                roleName.Contains("弦杆") || roleName.Contains("梯梁") || roleName.Contains("牛腿主梁") ||
                roleName.Contains("柱牛腿"))
                return 0;
            return 1;
        }

        /// <summary>
        /// 公开的通用半空间裁剪：将杆件裁剪到指定平面，保留 <paramref name="keepNormal"/> 指向的一侧。
        /// </summary>
        public static bool TrimMemberToPlane(
            SteelStructureBuilder.SolidMemberPart part,
            Point3d planePoint,
            Vector3d keepNormal,
            List<string> warnings = null)
            => CutMember(part, planePoint, keepNormal, warnings);

        /// <summary>
        /// 主从切平：将次杆端头裁剪到主杆外轮廓平面（保留微嵌入量 <paramref name="embedMm"/> 以确保布尔合并零缝隙；负值表示留出焊缝间隙）。
        /// </summary>
        public static bool TrimSecondaryToPrimary(
            SteelStructureBuilder.SolidMemberPart secondary,
            SteelStructureBuilder.SolidMemberPart primary,
            double embedMm = 1.5,
            List<string> warnings = null)
        {
            if (secondary?.Section == null || primary?.Section == null) return false;
            AxisInfo secAxis = MakeAxis(secondary.StartPt, secondary.EndPt, Math.Max(secondary.Section.H, secondary.Section.B) * 0.5);
            AxisInfo priAxis = MakeAxis(primary.StartPt, primary.EndPt, Math.Max(primary.Section.H, primary.Section.B) * 0.5);
            if (secAxis == null || priAxis == null) return false;
            return TrimSecondaryToPrimaryInternal(secondary, secAxis, primary, priAxis, embedMm, warnings);
        }

        /// <summary>
        /// 强制对角斜切（支持 90° 直角做 45° 对角斜接，以及任意斜交角平分面斜接）。
        /// </summary>
        public static bool TrimMiterPair(
            SteelStructureBuilder.SolidMemberPart partA,
            SteelStructureBuilder.SolidMemberPart partB,
            out bool trimmedA,
            out bool trimmedB,
            List<string> warnings = null)
        {
            trimmedA = false;
            trimmedB = false;
            if (partA?.Section == null || partB?.Section == null) return false;

            AxisInfo aa = MakeAxis(partA.StartPt, partA.EndPt, Math.Max(partA.Section.H, partA.Section.B) * 0.5);
            AxisInfo ab = MakeAxis(partB.StartPt, partB.EndPt, Math.Max(partB.Section.H, partB.Section.B) * 0.5);
            if (aa == null || ab == null) return false;

            if (!TryClosestPoints(aa, ab, out Point3d xa, out Point3d xb, out double dist))
                return false;

            double contactLimit = (aa.HalfWidth + ab.HalfWidth) * 1.25;
            if (dist > contactLimit) return false;

            double ta = ParameterOnAxis(aa, xa);
            double tb = ParameterOnAxis(ab, xb);
            if (ta > EndZoneMin && ta < EndZoneMax) return false;
            if (tb > EndZoneMin && tb < EndZoneMax) return false;

            Point3d joint = new Point3d(
                (xa.X + xb.X) * 0.5,
                (xa.Y + xb.Y) * 0.5,
                (xa.Z + xb.Z) * 0.5);

            Vector3d dA = DirectionAwayFromJoint(aa, joint);
            Vector3d dB = DirectionAwayFromJoint(ab, joint);
            if (dA.Length < 0.5 || dB.Length < 0.5) return false;

            double cos = Math.Abs(dA.DotProduct(dB));
            if (cos > CollinearCos) return false; // 共线不切

            // 角平分面：对 90° L型转角，dA ⊥ dB，(dA - dB) 精确呈 45° 角平分面
            Vector3d normalA = dA - dB;
            if (normalA.Length < 1e-6) return false;
            normalA = normalA.GetNormal();

            trimmedA = CutMember(partA, joint, normalA, warnings);
            trimmedB = CutMember(partB, joint, -normalA, warnings);
            return trimmedA || trimmedB;
        }

        /// <summary>
        /// 单杆定角斜切：对距离 <paramref name="nearPoint"/> 更近的杆件端头按指定角度斜切。
        /// </summary>
        /// <param name="part">目标杆件</param>
        /// <param name="nearPoint">用于判定切哪一端的参考点（靠近起点切起点，靠近终点切终点）</param>
        /// <param name="bevelAngleDeg">斜切角度（15~75°，支持负值反向倾斜；如 45 或 -45）</param>
        /// <param name="inWebPlane">true=沿强轴腹板平面(H方向)斜切，false=沿弱轴翼缘平面(B方向)斜切</param>
        public static bool TrimMemberBevelEnd(
            SteelStructureBuilder.SolidMemberPart part,
            Point3d nearPoint,
            double bevelAngleDeg,
            bool inWebPlane = true,
            List<string> warnings = null)
        {
            if (part?.Solid == null) return false;
            Vector3d axisVec = part.EndPt - part.StartPt;
            double len = axisVec.Length;
            if (len < 20.0) return false;

            bool trimStart = nearPoint.DistanceTo(part.StartPt) <= nearPoint.DistanceTo(part.EndPt);
            Point3d endPt = trimStart ? part.StartPt : part.EndPt;
            Vector3d dAway = trimStart ? (axisVec / len) : (-axisVec / len);

            SectionSolidBuilder.GetMemberAxes(axisVec / len, out Vector3d px, out Vector3d py, out _);
            Vector3d perp = inWebPlane ? px : py;
            if (bevelAngleDeg < 0)
            {
                perp = -perp;
                bevelAngleDeg = -bevelAngleDeg;
            }

            double clampedDeg = Math.Max(15.0, Math.Min(75.0, bevelAngleDeg));
            double rad = clampedDeg * Math.PI / 180.0;
            Vector3d keepNormal = (dAway * Math.Sin(rad) + perp * Math.Cos(rad)).GetNormal();

            return CutMember(part, endPt, keepNormal, warnings);
        }

        /// <summary>
        /// 水平切平：将杆件底端或顶端按水平面切平（用于斜撑落地平齐底板或顶标高平齐）。
        /// </summary>
        public static bool TrimMemberHorizontalEnd(
            SteelStructureBuilder.SolidMemberPart part,
            bool trimBottomEnd = true,
            double? targetZ = null,
            List<string> warnings = null)
        {
            if (part?.Solid == null) return false;
            Vector3d axisVec = part.EndPt - part.StartPt;
            if (axisVec.Length < 20.0) return false;

            double endZ = trimBottomEnd
                ? Math.Min(part.StartPt.Z, part.EndPt.Z)
                : Math.Max(part.StartPt.Z, part.EndPt.Z);
            double zPlane = targetZ ?? endZ;
            Vector3d keepNormal = trimBottomEnd ? Vector3d.ZAxis : -Vector3d.ZAxis;

            return CutMember(part, new Point3d(0, 0, zPlane), keepNormal, warnings);
        }

        private static bool TrimSecondaryToPrimaryInternal(
            SteelStructureBuilder.SolidMemberPart secondary,
            AxisInfo secAxis,
            SteelStructureBuilder.SolidMemberPart primary,
            AxisInfo priAxis,
            double embedMm,
            List<string> warnings)
        {
            if (!TryClosestPoints(secAxis, priAxis, out Point3d xs, out Point3d xp, out double dist))
                return false;

            double contactLimit = (secAxis.HalfWidth + priAxis.HalfWidth) * 1.1;
            if (dist > contactLimit) return false;

            // 次杆必须是以端部连接到主杆（排除中间穿过主杆的连续杆）
            double ts = ParameterOnAxis(secAxis, xs);
            if (ts > EndZoneMin && ts < EndZoneMax) return false;

            Vector3d dSec = DirectionAwayFromJoint(secAxis, xs);
            double cos = Math.Abs(dSec.DotProduct(priAxis.Dir));
            if (cos > CollinearCos) return false; // 共线不切

            // 垂直于主杆、指向次杆远端的外法向
            Vector3d outNormal = dSec - priAxis.Dir * dSec.DotProduct(priAxis.Dir);
            if (outNormal.Length < 1e-4) return false;
            outNormal = outNormal.GetNormal();

            // 计算主杆截面在该外法向上的真实半宽（精确贴合主杆H/B投影）
            SectionSolidBuilder.GetMemberAxes(priAxis.Dir, out Vector3d px, out Vector3d py, out _);
            double priHalfExtent =
                Math.Abs(px.DotProduct(outNormal)) * (primary.Section.H * 0.5) +
                Math.Abs(py.DotProduct(outNormal)) * (primary.Section.B * 0.5);

            double offset = Math.Max(0.0, priHalfExtent - embedMm);
            Point3d cutPlanePt = xp + outNormal * offset;

            return CutMember(secondary, cutPlanePt, outNormal, warnings);
        }

        /// <summary>
        /// 把杆件切到指定平面：保留 <paramref name="keepNormal"/> 指向的一侧。
        ///
        /// 安全性：先在副本上做布尔运算，成功且结果有效才替换原实体。
        /// 这样即使 BooleanOperation 抛异常或切出空实体，原几何也完好无损，
        /// 绝不会因为接头处理而让构件在模型里消失。
        /// </summary>
        private static bool CutMember(
            SteelStructureBuilder.SolidMemberPart part,
            Point3d planePoint,
            Vector3d keepNormal,
            List<string> warnings)
        {
            if (part?.Solid == null) return false;

            if (keepNormal.Length < 1e-9) return false;
            Vector3d normal = keepNormal.GetNormal();

            Extents3d before;
            try { before = part.Solid.GeometricExtents; }
            catch { return false; }

            double size = (before.MaxPoint - before.MinPoint).Length * 2.0 + 400.0;
            double cutDepth = EstimateDiscardDepth(before, planePoint, normal);
            if (cutDepth < MinCutDepthMm) return false;

            Solid3d work = null;
            Solid3d cutter = null;
            try
            {
                work = (Solid3d)part.Solid.Clone();
                cutter = BuildHalfSpaceCutter(planePoint, normal, size);
                if (cutter == null) return false;

                work.BooleanOperation(BooleanOperationType.BoolSubtract, cutter);

                // 结果必须仍然是一个有体积的实体
                Extents3d after = work.GeometricExtents;
                Vector3d diag = after.MaxPoint - after.MinPoint;
                if (diag.Length < 1.0) return false;

                // 通过校验，用副本替换原实体
                part.Solid.Dispose();
                part.Solid = work;
                work = null;
                return true;
            }
            catch (Exception ex)
            {
                warnings?.Add($"“{part.RoleName}”端部斜接已跳过（保留原几何）：{ex.Message}");
                return false;
            }
            finally
            {
                work?.Dispose();
                cutter?.Dispose();
            }
        }

        /// <summary>估算包围盒在切割平面「丢弃侧」的最大延伸量。</summary>
        private static double EstimateDiscardDepth(Extents3d box, Point3d planePoint, Vector3d keepNormal)
        {
            double maxDepth = 0.0;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Point3d(
                    (i & 1) == 0 ? box.MinPoint.X : box.MaxPoint.X,
                    (i & 2) == 0 ? box.MinPoint.Y : box.MaxPoint.Y,
                    (i & 4) == 0 ? box.MinPoint.Z : box.MaxPoint.Z);

                double d = (corner - planePoint).DotProduct(keepNormal);
                if (d < 0) maxDepth = Math.Max(maxDepth, -d);
            }
            return maxDepth;
        }

        /// <summary>构造半空间切割体：覆盖 <paramref name="keepNormal"/> 反方向那一侧的大盒子。</summary>
        private static Solid3d BuildHalfSpaceCutter(Point3d planePoint, Vector3d keepNormal, double size)
        {
            if (keepNormal.Length < 1e-9) return null;
            Vector3d nx = keepNormal.GetNormal();

            Vector3d reference = Math.Abs(nx.Z) < 0.9 ? Vector3d.ZAxis : Vector3d.XAxis;
            Vector3d ny = nx.CrossProduct(reference);
            if (ny.Length < 1e-9) return null;
            ny = ny.GetNormal();
            Vector3d nz = nx.CrossProduct(ny).GetNormal();

            // 盒子中心落在丢弃侧（keepNormal 的反方向）
            Point3d center = planePoint - nx * (size * 0.5);

            var cutter = new Solid3d();
            cutter.SetDatabaseDefaults();
            cutter.CreateBox(size, size * 2.0, size * 2.0);
            cutter.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                center, nx, ny, nz));
            return cutter;
        }

        // ------------------------------------------------------------------
        // 几何辅助
        // ------------------------------------------------------------------

        private static AxisInfo MakeAxis(Point3d start, Point3d end, double halfWidth)
        {
            double len = start.DistanceTo(end);
            if (len < 20.0) return null;
            return new AxisInfo
            {
                Start = start,
                End = end,
                Dir = (end - start) / len,
                Length = len,
                HalfWidth = Math.Max(6.0, halfWidth)
            };
        }

        private static double ParameterOnAxis(AxisInfo axis, Point3d pt)
        {
            if (axis.Length < 1e-9) return 0.5;
            return (pt - axis.Start).DotProduct(axis.Dir) / axis.Length;
        }

        /// <summary>交点指向杆件远端的方向（单位向量）。</summary>
        private static Vector3d DirectionAwayFromJoint(AxisInfo axis, Point3d joint)
        {
            double t = ParameterOnAxis(axis, joint);
            Point3d far = t <= 0.5 ? axis.End : axis.Start;
            Vector3d v = far - joint;
            return v.Length < 1e-6 ? Vector3d.ZAxis : v.GetNormal();
        }

        private static bool ExtentsOverlap(Extents3d a, Extents3d b, double pad)
        {
            if (a.MaxPoint.X + pad < b.MinPoint.X || b.MaxPoint.X + pad < a.MinPoint.X) return false;
            if (a.MaxPoint.Y + pad < b.MinPoint.Y || b.MaxPoint.Y + pad < a.MinPoint.Y) return false;
            if (a.MaxPoint.Z + pad < b.MinPoint.Z || b.MaxPoint.Z + pad < a.MinPoint.Z) return false;
            return true;
        }

        /// <summary>求两条轴线的最近点对与距离（含平行/共线的稳健处理）。</summary>
        private static bool TryClosestPoints(
            AxisInfo a,
            AxisInfo b,
            out Point3d pa,
            out Point3d pb,
            out double dist)
        {
            pa = a.Start;
            pb = b.Start;
            dist = double.MaxValue;

            Vector3d u = a.End - a.Start;
            Vector3d v = b.End - b.Start;
            Vector3d w = a.Start - b.Start;

            double uu = u.DotProduct(u);
            double vv = v.DotProduct(v);
            double uv = u.DotProduct(v);
            double uw = u.DotProduct(w);
            double vw = v.DotProduct(w);

            double denom = uu * vv - uv * uv;

            if (Math.Abs(denom) > 1e-9 * uu * vv)
            {
                double s = (uv * vw - vv * uw) / denom;
                double t = (uu * vw - uv * uw) / denom;
                s = Math.Max(0.0, Math.Min(1.0, s));
                t = Math.Max(0.0, Math.Min(1.0, t));
                pa = a.Start + u * s;
                pb = b.Start + v * t;
                dist = pa.DistanceTo(pb);
                return true;
            }

            // 平行/共线：用「轴向区间重叠 + 横向垂直距离」判定是否真的相接。
            // 不能直接把端点投影到对方线段上，否则两条平行的远离杆件会因为
            // 投影点被钳制到端点而得到距离 0，被误判成相接。
            if (!SegmentsTouch(a, b))
                return false;

            double lateral = LateralDistance(a, b);
            double tolerance = (a.HalfWidth + b.HalfWidth) * 0.85;
            if (lateral > tolerance)
                return false;

            // 取轴向重叠区内、离对方最近的那个端点作为接触点
            Point3d[] candidates = { a.Start, a.End, b.Start, b.End };
            foreach (Point3d c in candidates)
            {
                Point3d projA = ProjectOntoSegment(c, a);
                double d = c.DistanceTo(projA);
                if (d < dist) { dist = d; pa = projA; pb = c; }

                Point3d projB = ProjectOntoSegment(c, b);
                d = c.DistanceTo(projB);
                if (d < dist) { dist = d; pa = c; pb = projB; }
            }
            return dist < double.MaxValue;
        }

        /// <summary>两条（近似）平行轴线的横向垂直距离。</summary>
        private static double LateralDistance(AxisInfo a, AxisInfo b)
        {
            Vector3d axis = a.Dir;
            Vector3d w = b.Start - a.Start;
            Vector3d perpendicular = w - axis * w.DotProduct(axis);
            return perpendicular.Length;
        }

        /// <summary>判断两条线段在轴向投影上是否重叠（即是否真的首尾相接或交叉）。</summary>
        private static bool SegmentsTouch(AxisInfo a, AxisInfo b)
        {
            // 用 a 的轴向做参数轴，比较两条线段在该轴上的投影区间
            Vector3d axis = a.Dir;
            double a0 = (a.Start - a.Start).DotProduct(axis);
            double a1 = (a.End - a.Start).DotProduct(axis);
            double b0 = (b.Start - a.Start).DotProduct(axis);
            double b1 = (b.End - a.Start).DotProduct(axis);

            double aMin = Math.Min(a0, a1), aMax = Math.Max(a0, a1);
            double bMin = Math.Min(b0, b1), bMax = Math.Max(b0, b1);

            // 允许半个截面宽的容差（端部相互插入的情况）
            double tolerance = (a.HalfWidth + b.HalfWidth) * 0.85;
            return bMin <= aMax + tolerance && bMax >= aMin - tolerance;
        }

        private static Point3d ProjectOntoSegment(Point3d pt, AxisInfo axis)
        {
            Vector3d v = axis.End - axis.Start;
            double vv = v.DotProduct(v);
            if (vv < 1e-12) return axis.Start;
            double t = (pt - axis.Start).DotProduct(v) / vv;
            t = Math.Max(0.0, Math.Min(1.0, t));
            return axis.Start + v * t;
        }

        // ------------------------------------------------------------------
        // 先延长再切分、主次梁判定与持久化重切引擎
        // ------------------------------------------------------------------

        /// <summary>从参数化构件（立柱或直线型钢）提取世界坐标系轴线端点、截面与默认主从角色。</summary>
        public static bool TryComputeMemberEndpoints(
            SteelStructureParams p,
            out SectionProfile sec,
            out Point3d startPt,
            out Point3d endPt,
            out string roleName,
            out bool isPrimary)
        {
            sec = null;
            startPt = Point3d.Origin;
            endPt = Point3d.Origin;
            roleName = string.Empty;
            isPrimary = false;
            if (p == null) return false;

            Matrix3d xf = SteelStructureBuilder.GetPlacementMatrix(p);
            if (p.StructureType == ParametricStructureType.SteelColumn)
            {
                sec = SectionCatalogService.GetByName(p.ColumnSection);
                double h = Math.Max(p.Height, 200.0);
                startPt = Point3d.Origin.TransformBy(xf);
                endPt = new Point3d(0, 0, h).TransformBy(xf);
                roleName = "立柱";
                isPrimary = true;
                return sec != null;
            }
            if (p.StructureType == ParametricStructureType.LinearSteelMember)
            {
                sec = SectionCatalogService.GetByName(p.ColumnSection);
                double span = Math.Max(p.Span, 50.0);
                startPt = Point3d.Origin.TransformBy(xf);
                endPt = new Point3d(span, 0, p.EndPointOffsetZ).TransformBy(xf);
                bool isHoriz = Math.Abs(p.EndPointOffsetZ) <= 20.0;
                roleName = isHoriz ? "横杆" : "斜撑";
                isPrimary = isHoriz;
                return sec != null;
            }
            return false;
        }

        /// <summary>自动计算最小安全延长量（覆盖交点缺口与主/次杆截面投影 + 100mm 余量，不误伤跨中）。</summary>
        public static double ComputeSafeExtendMm(double gapToJointMm, SectionProfile sec, SectionProfile priSec = null)
        {
            double secProj = sec != null ? Math.Max(sec.H, sec.B) : 200.0;
            double priProj = priSec != null ? Math.Max(priSec.H, priSec.B) : 0.0;
            return Math.Max(100.0, Math.Max(0.0, gapToJointMm) + secProj + priProj + 100.0);
        }

        /// <summary>
        /// 判定两根同级水平梁谁为主梁、谁为次梁（端点落在对方中间段者为次梁；若均在端角则截面较大者为主梁）。
        /// </summary>
        public static bool TryResolveBeamTJointRoles(
            SteelStructureBuilder.SolidMemberPart partA,
            SteelStructureBuilder.SolidMemberPart partB,
            out int primaryIndex,
            out int secondaryIndex)
        {
            primaryIndex = 0;
            secondaryIndex = 1;
            if (partA?.Section == null || partB?.Section == null) return false;
            AxisInfo aa = MakeAxis(partA.StartPt, partA.EndPt, Math.Max(partA.Section.H, partA.Section.B) * 0.5);
            AxisInfo ab = MakeAxis(partB.StartPt, partB.EndPt, Math.Max(partB.Section.H, partB.Section.B) * 0.5);
            if (aa == null || ab == null) return false;

            if (!TryClosestPoints(aa, ab, out Point3d xa, out Point3d xb, out double dist))
                return false;

            double maxGap = aa.HalfWidth + ab.HalfWidth + 250.0;
            if (dist > maxGap) return false;

            double ta = ParameterOnAxis(aa, xa);
            double tb = ParameterOnAxis(ab, xb);
            bool aEnd = ta <= EndZoneMin || ta >= EndZoneMax;
            bool bEnd = tb <= EndZoneMin || tb >= EndZoneMax;

            if (aEnd && !bEnd)
            {
                primaryIndex = 1;
                secondaryIndex = 0;
                return true;
            }
            if (bEnd && !aEnd)
            {
                primaryIndex = 0;
                secondaryIndex = 1;
                return true;
            }
            return false;
        }

        /// <summary>规划贴面平切平面与延长量（允许次杆端头在主杆外皮附近或略短于主杆时仍能准确识别）。</summary>
        public static bool TryPlanFlushTrim(
            SteelStructureBuilder.SolidMemberPart secondary,
            SteelStructureBuilder.SolidMemberPart primary,
            double embedMm,
            out bool trimStartEnd,
            out Point3d planePoint,
            out Vector3d keepNormal,
            out double safeExtendMm)
        {
            trimStartEnd = true;
            planePoint = Point3d.Origin;
            keepNormal = Vector3d.ZAxis;
            safeExtendMm = 150.0;

            if (secondary?.Section == null || primary?.Section == null) return false;
            AxisInfo secAxis = MakeAxis(secondary.StartPt, secondary.EndPt, Math.Max(secondary.Section.H, secondary.Section.B) * 0.5);
            AxisInfo priAxis = MakeAxis(primary.StartPt, primary.EndPt, Math.Max(primary.Section.H, primary.Section.B) * 0.5);
            if (secAxis == null || priAxis == null) return false;

            if (!TryClosestPointsUnclampedFirst(secAxis, priAxis, out Point3d xs, out Point3d xp, out double dist, out double rawGap))
                return false;

            double searchLimit = secAxis.HalfWidth + priAxis.HalfWidth + 250.0;
            if (dist > searchLimit) return false;

            double ts = ParameterOnAxis(secAxis, xs);
            if (ts > EndZoneMin && ts < EndZoneMax) return false;
            trimStartEnd = ts <= 0.5;

            Vector3d dSec = DirectionAwayFromJoint(secAxis, xs);
            double cos = Math.Abs(dSec.DotProduct(priAxis.Dir));
            if (cos > CollinearCos) return false;

            Vector3d outNormal = dSec - priAxis.Dir * dSec.DotProduct(priAxis.Dir);
            if (outNormal.Length < 1e-4) return false;
            outNormal = outNormal.GetNormal();

            SectionSolidBuilder.GetMemberAxes(priAxis.Dir, out Vector3d px, out Vector3d py, out _);
            double priHalfExtent =
                Math.Abs(px.DotProduct(outNormal)) * (primary.Section.H * 0.5) +
                Math.Abs(py.DotProduct(outNormal)) * (primary.Section.B * 0.5);

            double offset = Math.Max(0.0, priHalfExtent - embedMm);
            planePoint = xp + outNormal * offset;
            keepNormal = outNormal;
            safeExtendMm = ComputeSafeExtendMm(rawGap, secondary.Section, primary.Section);
            return true;
        }

        /// <summary>规划对角斜切平面与两端最小安全延长量。</summary>
        public static bool TryPlanMiterPair(
            SteelStructureBuilder.SolidMemberPart partA,
            SteelStructureBuilder.SolidMemberPart partB,
            out bool trimStartA,
            out bool trimStartB,
            out Point3d planePoint,
            out Vector3d normalA,
            out Vector3d normalB,
            out double safeExtendA,
            out double safeExtendB)
        {
            trimStartA = true;
            trimStartB = true;
            planePoint = Point3d.Origin;
            normalA = Vector3d.ZAxis;
            normalB = -Vector3d.ZAxis;
            safeExtendA = 150.0;
            safeExtendB = 150.0;

            if (partA?.Section == null || partB?.Section == null) return false;
            AxisInfo aa = MakeAxis(partA.StartPt, partA.EndPt, Math.Max(partA.Section.H, partA.Section.B) * 0.5);
            AxisInfo ab = MakeAxis(partB.StartPt, partB.EndPt, Math.Max(partB.Section.H, partB.Section.B) * 0.5);
            if (aa == null || ab == null) return false;

            if (!TryClosestPointsUnclampedFirst(aa, ab, out Point3d xa, out Point3d xb, out double dist, out double rawGap))
                return false;

            double contactLimit = aa.HalfWidth + ab.HalfWidth + 250.0;
            if (dist > contactLimit) return false;

            double ta = ParameterOnAxis(aa, xa);
            double tb = ParameterOnAxis(ab, xb);
            if (ta > EndZoneMin && ta < EndZoneMax) return false;
            if (tb > EndZoneMin && tb < EndZoneMax) return false;

            trimStartA = ta <= 0.5;
            trimStartB = tb <= 0.5;
            planePoint = new Point3d((xa.X + xb.X) * 0.5, (xa.Y + xb.Y) * 0.5, (xa.Z + xb.Z) * 0.5);

            Vector3d dA = DirectionAwayFromJoint(aa, planePoint);
            Vector3d dB = DirectionAwayFromJoint(ab, planePoint);
            if (dA.Length < 0.5 || dB.Length < 0.5) return false;

            double cos = Math.Abs(dA.DotProduct(dB));
            if (cos > CollinearCos) return false;

            Vector3d diff = dA - dB;
            if (diff.Length < 1e-6) return false;
            normalA = diff.GetNormal();
            normalB = -normalA;
            safeExtendA = ComputeSafeExtendMm(rawGap, partA.Section, partB.Section);
            safeExtendB = ComputeSafeExtendMm(rawGap, partB.Section, partA.Section);
            return true;
        }

        /// <summary>规划单杆定角斜切平面与最小安全延长量。</summary>
        public static bool TryPlanBevelEnd(
            SteelStructureBuilder.SolidMemberPart part,
            Point3d nearPoint,
            double bevelAngleDeg,
            bool inWebPlane,
            out bool trimStartEnd,
            out Point3d planePoint,
            out Vector3d keepNormal,
            out double safeExtendMm)
        {
            trimStartEnd = true;
            planePoint = Point3d.Origin;
            keepNormal = Vector3d.ZAxis;
            safeExtendMm = 120.0;

            if (part == null) return false;
            Vector3d axisVec = part.EndPt - part.StartPt;
            double len = axisVec.Length;
            if (len < 20.0) return false;

            trimStartEnd = nearPoint.DistanceTo(part.StartPt) <= nearPoint.DistanceTo(part.EndPt);
            planePoint = trimStartEnd ? part.StartPt : part.EndPt;
            Vector3d dAway = trimStartEnd ? (axisVec / len) : (-axisVec / len);

            SectionSolidBuilder.GetMemberAxes(axisVec / len, out Vector3d px, out Vector3d py, out _);
            Vector3d perp = inWebPlane ? px : py;
            double ang = bevelAngleDeg;
            if (ang < 0)
            {
                perp = -perp;
                ang = -ang;
            }
            double clampedDeg = Math.Max(15.0, Math.Min(75.0, ang));
            double rad = clampedDeg * Math.PI / 180.0;
            keepNormal = (dAway * Math.Sin(rad) + perp * Math.Cos(rad)).GetNormal();

            double secSize = part.Section != null ? Math.Max(part.Section.H, part.Section.B) : 200.0;
            safeExtendMm = Math.Max(80.0, secSize * 0.6 / Math.Tan(rad) + 60.0);
            return true;
        }

        /// <summary>规划水平切平平面与最小安全延长量。</summary>
        public static bool TryPlanHorizontalEnd(
            SteelStructureBuilder.SolidMemberPart part,
            bool trimBottomEnd,
            double? targetZ,
            out bool trimStartEnd,
            out Point3d planePoint,
            out Vector3d keepNormal,
            out double safeExtendMm)
        {
            trimStartEnd = true;
            planePoint = Point3d.Origin;
            keepNormal = Vector3d.ZAxis;
            safeExtendMm = 120.0;

            if (part == null) return false;
            Vector3d axisVec = part.EndPt - part.StartPt;
            double len = axisVec.Length;
            if (len < 20.0) return false;

            bool startIsLower = part.StartPt.Z <= part.EndPt.Z;
            trimStartEnd = trimBottomEnd ? startIsLower : !startIsLower;
            double endZ = trimBottomEnd
                ? Math.Min(part.StartPt.Z, part.EndPt.Z)
                : Math.Max(part.StartPt.Z, part.EndPt.Z);
            double zPlane = targetZ ?? endZ;
            planePoint = new Point3d(0, 0, zPlane);
            keepNormal = trimBottomEnd ? Vector3d.ZAxis : -Vector3d.ZAxis;

            double extraZ = trimBottomEnd ? Math.Max(0.0, endZ - zPlane) : Math.Max(0.0, zPlane - endZ);
            double sinSlope = Math.Max(0.25, Math.Abs(axisVec.Z) / len);
            safeExtendMm = ComputeSafeExtendMm(extraZ / sinSlope, part.Section);
            return true;
        }

        private static bool TryClosestPointsUnclampedFirst(
            AxisInfo a,
            AxisInfo b,
            out Point3d pa,
            out Point3d pb,
            out double dist,
            out double rawGap)
        {
            rawGap = 0.0;
            if (!TryClosestPoints(a, b, out pa, out pb, out dist))
                return false;

            Vector3d u = a.End - a.Start;
            Vector3d v = b.End - b.Start;
            Vector3d w = a.Start - b.Start;
            double uu = u.DotProduct(u);
            double vv = v.DotProduct(v);
            double uv = u.DotProduct(v);
            double uw = u.DotProduct(w);
            double vw = v.DotProduct(w);
            double denom = uu * vv - uv * uv;
            if (Math.Abs(denom) > 1e-9 * uu * vv)
            {
                double sRaw = (uv * vw - vv * uw) / denom;
                double tRaw = (uu * vw - uv * uw) / denom;
                Point3d paRaw = a.Start + u * sRaw;
                Point3d pbRaw = b.Start + v * tRaw;
                if (paRaw.DistanceTo(pbRaw) <= a.HalfWidth + b.HalfWidth + 200.0 &&
                    sRaw >= -0.35 && sRaw <= 1.35 && tRaw >= -0.35 && tRaw <= 1.35)
                {
                    rawGap = Math.Max(pa.DistanceTo(paRaw), pb.DistanceTo(pbRaw));
                    pa = paRaw;
                    pb = pbRaw;
                    dist = paRaw.DistanceTo(pbRaw);
                }
            }
            return true;
        }

        /// <summary>基于原始参数临时向待切端头延长构造型钢实体（绝不修改参数中的 Span/Origin）。</summary>
        public static Solid3d BuildExtendedStructureSolid(
            SteelStructureParams p,
            double extendStartMm,
            double extendEndMm)
        {
            if (p == null) return null;
            if (extendStartMm <= 1e-3 && extendEndMm <= 1e-3)
                return SteelStructureBuilder.BuildCombinedSolid(p);

            SteelStructureParams ext = p.Clone();
            Matrix3d xf = SteelStructureBuilder.GetPlacementMatrix(p);

            if (p.StructureType == ParametricStructureType.SteelColumn)
            {
                if (extendStartMm > 1e-3)
                {
                    Vector3d zDir = Vector3d.ZAxis.TransformBy(xf).GetNormal();
                    ext.Origin = p.Origin - zDir * extendStartMm;
                    ext.Height = Math.Max(p.Height, 200.0) + extendStartMm;
                }
                if (extendEndMm > 1e-3)
                {
                    ext.Height = Math.Max(ext.Height, 200.0) + extendEndMm;
                }
                return SteelStructureBuilder.BuildCombinedSolid(ext);
            }

            if (p.StructureType == ParametricStructureType.LinearSteelMember)
            {
                double span = Math.Max(p.Span, 50.0);
                Vector3d localVec = new Vector3d(span, 0.0, p.EndPointOffsetZ);
                double len = localVec.Length;
                if (len > 1e-3)
                {
                    Vector3d localDir = localVec / len;
                    if (extendStartMm > 1e-3)
                    {
                        Vector3d worldDir = localDir.TransformBy(xf).GetNormal();
                        ext.Origin = p.Origin - worldDir * extendStartMm;
                        ext.Span += localDir.X * extendStartMm;
                        ext.EndPointOffsetZ += localDir.Z * extendStartMm;
                    }
                    if (extendEndMm > 1e-3)
                    {
                        ext.Span += localDir.X * extendEndMm;
                        ext.EndPointOffsetZ += localDir.Z * extendEndMm;
                    }
                }
                return SteelStructureBuilder.BuildCombinedSolid(ext);
            }

            return SteelStructureBuilder.BuildCombinedSolid(p);
        }

        /// <summary>
        /// 按构件持久化的 TrimRecords 从完整型钢出发先延长再逐条重切（用于多次剪切替换、修改截面、夹点拖拽与主杆联动）。
        /// </summary>
        public static bool ApplyPersistedTrims(
            Database db,
            Solid3d targetSolid,
            SteelStructureParams p,
            Transaction tr = null)
        {
            if (targetSolid == null || p == null || p.TrimRecords == null || p.TrimRecords.Count == 0)
                return false;
            if (!TryComputeMemberEndpoints(p, out SectionProfile sec, out Point3d startPt, out Point3d endPt, out string role, out _))
                return false;

            double extStart = 0.0;
            double extEnd = 0.0;
            foreach (var rec in p.TrimRecords)
            {
                if (rec == null) continue;
                double e = Math.Max(80.0, rec.ExtendMm);
                if (rec.TrimStartEnd) extStart = Math.Max(extStart, e);
                else extEnd = Math.Max(extEnd, e);
            }

            Solid3d work = BuildExtendedStructureSolid(p, extStart, extEnd);
            if (work == null) return false;

            var proxy = new SteelStructureBuilder.SolidMemberPart
            {
                Solid = work,
                RoleName = role,
                Section = sec,
                StartPt = startPt,
                EndPt = endPt
            };

            try
            {
                bool anyCut = false;
                foreach (var rec in p.TrimRecords)
                {
                    if (rec == null) continue;
                    Point3d planePt = new Point3d(rec.PlanePointX, rec.PlanePointY, rec.PlanePointZ);
                    Vector3d keepNormal = new Vector3d(rec.KeepNormalX, rec.KeepNormalY, rec.KeepNormalZ);
                    if (keepNormal.Length < 1e-6) keepNormal = Vector3d.ZAxis;

                    JointTrimMode mode = (JointTrimMode)rec.ModeInt;
                    if (mode == JointTrimMode.BevelEnd)
                    {
                        Point3d refPt = rec.TrimStartEnd ? startPt : endPt;
                        if (TryPlanBevelEnd(proxy, refPt, rec.BevelAngleDeg, rec.BevelInWebPlane,
                            out _, out Point3d bPt, out Vector3d bNorm, out _))
                        {
                            planePt = bPt;
                            keepNormal = bNorm;
                            rec.PlanePointX = bPt.X; rec.PlanePointY = bPt.Y; rec.PlanePointZ = bPt.Z;
                            rec.KeepNormalX = bNorm.X; rec.KeepNormalY = bNorm.Y; rec.KeepNormalZ = bNorm.Z;
                        }
                    }
                    else if (mode == JointTrimMode.HorizontalLevel)
                    {
                        bool trimBottom = rec.TrimStartEnd ? (startPt.Z <= endPt.Z) : (endPt.Z < startPt.Z);
                        if (TryPlanHorizontalEnd(proxy, trimBottom, rec.TargetZ,
                            out _, out Point3d hPt, out Vector3d hNorm, out _))
                        {
                            planePt = hPt;
                            keepNormal = hNorm;
                            rec.PlanePointX = hPt.X; rec.PlanePointY = hPt.Y; rec.PlanePointZ = hPt.Z;
                            rec.KeepNormalX = hNorm.X; rec.KeepNormalY = hNorm.Y; rec.KeepNormalZ = hNorm.Z;
                        }
                    }
                    else if (db != null && !string.IsNullOrWhiteSpace(rec.TargetHandle) &&
                             TryResolveMemberByHandle(db, tr, rec.TargetHandle, out var targetPart))
                    {
                        if (mode == JointTrimMode.MiterBisector)
                        {
                            if (TryPlanMiterPair(proxy, targetPart, out _, out _, out Point3d mPt,
                                out Vector3d nA, out _, out _, out _))
                            {
                                planePt = mPt;
                                keepNormal = nA;
                                rec.PlanePointX = mPt.X; rec.PlanePointY = mPt.Y; rec.PlanePointZ = mPt.Z;
                                rec.KeepNormalX = nA.X; rec.KeepNormalY = nA.Y; rec.KeepNormalZ = nA.Z;
                            }
                        }
                        else
                        {
                            double embedMm = -rec.WeldGapMm;
                            if (TryPlanFlushTrim(proxy, targetPart, embedMm,
                                out _, out Point3d fPt, out Vector3d fNorm, out _))
                            {
                                planePt = fPt;
                                keepNormal = fNorm;
                                rec.PlanePointX = fPt.X; rec.PlanePointY = fPt.Y; rec.PlanePointZ = fPt.Z;
                                rec.KeepNormalX = fNorm.X; rec.KeepNormalY = fNorm.Y; rec.KeepNormalZ = fNorm.Z;
                            }
                        }
                    }

                    if (CutMember(proxy, planePt, keepNormal, null))
                        anyCut = true;
                }

                if (anyCut && proxy.Solid != null)
                {
                    SteelStructureBuilder.CopySolidKeepingLook(targetSolid, proxy.Solid);
                    return true;
                }
                return false;
            }
            finally
            {
                proxy.Solid?.Dispose();
            }
        }

        private static bool TryResolveMemberByHandle(
            Database db,
            Transaction outerTr,
            string handleHex,
            out SteelStructureBuilder.SolidMemberPart part)
        {
            part = null;
            if (db == null || string.IsNullOrWhiteSpace(handleHex)) return false;
            if (!long.TryParse(handleHex.Trim(), System.Globalization.NumberStyles.HexNumber,
                System.Globalization.CultureInfo.InvariantCulture, out long hVal))
                return false;

            try
            {
                if (!db.TryGetObjectId(new Handle(hVal), out ObjectId id) || id.IsNull || id.IsErased)
                    return false;

                Entity ent = null;
                if (outerTr != null)
                {
                    ent = outerTr.GetObject(id, OpenMode.ForRead, false) as Entity;
                }
                else
                {
                    using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                    {
                        ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                        if (ent != null && SteelDataStorage.TryReadParams(ent, out SteelStructureParams tp) &&
                            TryComputeMemberEndpoints(tp, out SectionProfile tSec, out Point3d tStart, out Point3d tEnd, out string tRole, out _))
                        {
                            part = new SteelStructureBuilder.SolidMemberPart
                            {
                                RoleName = tRole,
                                Section = tSec,
                                StartPt = tStart,
                                EndPt = tEnd
                            };
                        }
                        tr.Commit();
                        return part != null;
                    }
                }

                if (ent != null && SteelDataStorage.TryReadParams(ent, out SteelStructureParams p2) &&
                    TryComputeMemberEndpoints(p2, out SectionProfile sec2, out Point3d s2, out Point3d e2, out string r2, out _))
                {
                    part = new SteelStructureBuilder.SolidMemberPart
                    {
                        RoleName = r2,
                        Section = sec2,
                        StartPt = s2,
                        EndPt = e2
                    };
                    return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>两根相交直线型钢转角连接计算结果（支持圆弧 / 自动切分 / 直角）。</summary>
        public sealed class CornerArcJointResult
        {
            public CornerJointMode Mode { get; set; } = CornerJointMode.Arc;
            public SteelStructureParams UpdatedFirst { get; set; }
            public SteelStructureParams UpdatedSecond { get; set; }
            public SteelStructureParams ArcJointParams { get; set; }
            public List<SteelStructureParams> InsertedSegments { get; set; } = new List<SteelStructureParams>();
            public int SplitSegmentCount { get; set; }
            public double Radius { get; set; }
            public double SweepDegrees { get; set; }
            public double SetbackLength { get; set; }
            public Point3d Vertex { get; set; }
            public Point3d TangentPoint1 { get; set; }
            public Point3d TangentPoint2 { get; set; }
        }

        /// <summary>获取直线型钢真实三维实体中心线的世界起终点（含平面基线与标高对齐偏移）。</summary>
        public static bool TryComputeLinearCenterlineEndpoints(
            SteelStructureParams p,
            out SectionProfile sec,
            out Point3d startPt,
            out Point3d endPt)
        {
            sec = null;
            startPt = Point3d.Origin;
            endPt = Point3d.Origin;
            if (p == null || p.StructureType != ParametricStructureType.LinearSteelMember) return false;
            sec = SectionCatalogService.GetByName(p.ColumnSection);
            if (sec == null) return false;

            Matrix3d xf = SteelStructureBuilder.GetPlacementMatrix(p);
            double span = Math.Max(p.Span, 50.0);
            double alignY = SteelStructureBuilder.GetPlanBaselineOffset(p, sec);
            double alignZ = SteelStructureBuilder.GetSectionAlignOffset(p, sec);
            startPt = new Point3d(0.0, alignY, alignZ).TransformBy(xf);
            endPt = new Point3d(span, alignY, p.EndPointOffsetZ + alignZ).TransformBy(xf);
            return startPt.DistanceTo(endPt) > 10.0;
        }

        /// <summary>根据更新后的世界中心线起终点回写直线型钢定位参数（反推基线 Origin、Span、RotationRad、EndPointOffsetZ）。</summary>
        public static void ApplyLinearCenterlineEndpoints(SteelStructureParams p, SectionProfile sec, Point3d newStart, Point3d newEnd)
        {
            if (p == null || sec == null) return;
            double dx = newEnd.X - newStart.X;
            double dy = newEnd.Y - newStart.Y;
            double dz = newEnd.Z - newStart.Z;
            double horiz = Math.Sqrt(dx * dx + dy * dy);
            double rot = horiz >= 1e-3 ? Math.Atan2(dy, dx) : p.RotationRad;

            double alignY = SteelStructureBuilder.GetPlanBaselineOffset(p, sec);
            double alignZ = SteelStructureBuilder.GetSectionAlignOffset(p, sec);
            Vector3d dirY = new Vector3d(-Math.Sin(rot), Math.Cos(rot), 0.0);

            p.UseCurveFrame = false;
            p.Origin = newStart - dirY * alignY - new Vector3d(0.0, 0.0, alignZ);
            p.Span = Math.Round(Math.Max(horiz, 10.0), 1);
            p.RotationRad = rot;
            p.EndPointOffsetZ = Math.Round(dz, 1);
        }

        /// <summary>
        /// 计算两根相交/首尾相接直线型钢的转角真实圆弧连接实体参数，并返回退让后的两根直段参数。
        /// </summary>
        public static bool TryComputeCornerArcJoint(
            SteelStructureParams first,
            SteelStructureParams second,
            double requestedRadius,
            out CornerArcJointResult result,
            out string failReason)
        {
            result = null;
            failReason = null;

            if (!TryComputeLinearCenterlineEndpoints(first, out SectionProfile secA, out Point3d a0, out Point3d a1) ||
                !TryComputeLinearCenterlineEndpoints(second, out SectionProfile secB, out Point3d b0, out Point3d b1))
            {
                failReason = "仅支持两根直线型钢构件（LinearSteelMember）之间的转角圆弧连接。";
                return false;
            }

            Vector3d dA = a1 - a0;
            Vector3d dB = b1 - b0;
            double lenA = dA.Length;
            double lenB = dB.Length;
            if (lenA < 30.0 || lenB < 30.0)
            {
                failReason = "杆件过短，无法生成转角圆弧连接。";
                return false;
            }

            Vector3d uA = dA.GetNormal();
            Vector3d uB = dB.GetNormal();
            double dot = uA.DotProduct(uB);
            if (Math.Abs(dot) > 0.985)
            {
                failReason = "两根型钢近似平行或共线，无需转角圆弧连接。";
                return false;
            }

            // 计算两空间直线的最近交点
            Vector3d w0 = a0 - b0;
            double bDot = uA.DotProduct(uB);
            double d = uA.DotProduct(w0);
            double e = uB.DotProduct(w0);
            double denom = 1.0 - bDot * bDot;
            if (Math.Abs(denom) < 1e-8)
            {
                failReason = "无法求解两杆件中心线交点。";
                return false;
            }

            double sClosest = (bDot * e - d) / denom;
            double tClosest = (e - bDot * d) / denom;
            Point3d pOnA = a0 + uA * sClosest;
            Point3d pOnB = b0 + uB * tClosest;
            double skewDist = pOnA.DistanceTo(pOnB);
            double maxSecDim = Math.Max(Math.Max(secA.H, secA.B), Math.Max(secB.H, secB.B));
            if (skewDist > Math.Max(maxSecDim * 0.75 + 25.0, 80.0))
            {
                failReason = $"两根型钢中心线空间错距过大（{skewDist:0.#} mm），请先调整至共面相交。";
                return false;
            }

            Point3d vertex = new Point3d(
                (pOnA.X + pOnB.X) * 0.5,
                (pOnA.Y + pOnB.Y) * 0.5,
                (pOnA.Z + pOnB.Z) * 0.5);

            bool aNearEnd = vertex.DistanceTo(a1) <= vertex.DistanceTo(a0);
            bool bNearStart = vertex.DistanceTo(b0) <= vertex.DistanceTo(b1);
            Point3d aFar = aNearEnd ? a0 : a1;
            Point3d bFar = bNearStart ? b1 : b0;

            double availA = aFar.DistanceTo(vertex);
            double availB = bFar.DistanceTo(vertex);
            if (availA < 40.0 || availB < 40.0)
            {
                failReason = "交点距杆件远端过近，无法退让生成圆弧。";
                return false;
            }

            Vector3d u1 = (aFar - vertex).GetNormal();
            Vector3d u2 = (bFar - vertex).GetNormal();
            double cosTheta = Math.Max(-1.0, Math.Min(1.0, u1.DotProduct(u2)));
            double theta = Math.Acos(cosTheta);
            double thetaDeg = theta * 180.0 / Math.PI;
            if (thetaDeg < 12.0 || thetaDeg > 168.0)
            {
                failReason = $"转角夹角（{thetaDeg:0.#}°）超出圆弧连接适用范围（12°~168°）。";
                return false;
            }

            double halfTheta = theta * 0.5;
            double tanHalf = Math.Tan(halfTheta);
            double sinHalf = Math.Sin(halfTheta);
            if (tanHalf < 1e-4 || sinHalf < 1e-4)
            {
                failReason = "转角几何退化，无法生成圆弧。";
                return false;
            }

            double defaultR = Math.Max(200.0, maxSecDim * 1.5);
            double radius = requestedRadius > 1.0 ? requestedRadius : defaultR;
            double setback = radius / tanHalf;
            double minRemain = Math.Max(40.0, maxSecDim * 0.25);
            double maxSetback = Math.Min(
                Math.Min(availA - minRemain, availB - minRemain),
                Math.Min(availA * 0.45, availB * 0.45));
            if (maxSetback < 15.0)
            {
                failReason = "剩余直段长度不足，跳过转角圆弧退让以避免短杆过短。";
                return false;
            }
            if (setback > maxSetback)
            {
                setback = maxSetback;
                radius = setback * tanHalf;
            }

            double minSafeR = Math.Max(40.0, maxSecDim * 0.55);
            if (radius < minSafeR || setback < 15.0)
            {
                failReason = $"有效转角半径（R={radius:0.#} mm）过小，杆件长度不足以容纳截面无自交圆弧。";
                return false;
            }

            Point3d t1 = vertex + u1 * setback;
            Point3d t2 = vertex + u2 * setback;
            Vector3d bisector = (u1 + u2);
            if (bisector.Length < 1e-6)
            {
                failReason = "转角角平分线退化。";
                return false;
            }
            bisector = bisector.GetNormal();
            Point3d center = vertex + bisector * (radius / sinHalf);

            Vector3d r1 = (t1 - center).GetNormal();
            Vector3d r2 = (t2 - center).GetNormal();
            Vector3d normal = r1.CrossProduct(r2);
            if (normal.Length < 1e-6)
            {
                failReason = "无法确定转角圆弧所在平面。";
                return false;
            }
            normal = normal.GetNormal();
            double sweepDeg = Math.Round((Math.PI - theta) * 180.0 / Math.PI, 2);

            SteelStructureParams updA = first.Clone();
            if (aNearEnd)
                ApplyLinearCenterlineEndpoints(updA, secA, aFar, t1);
            else
                ApplyLinearCenterlineEndpoints(updA, secA, t1, aFar);

            SteelStructureParams updB = second.Clone();
            if (bNearStart)
                ApplyLinearCenterlineEndpoints(updB, secB, t2, bFar);
            else
                ApplyLinearCenterlineEndpoints(updB, secB, bFar, t2);

            SteelStructureParams arcParams = new SteelStructureParams
            {
                StructureType = ParametricStructureType.ArcSteelMember,
                Origin = center,
                UseCurveFrame = true,
                FrameX = r1,
                FrameZ = normal,
                RotationRad = 0.0,
                Span = Math.Round(radius, 1),
                SubHeight = sweepDeg,
                EndPointOffsetZ = 0.0,
                ColumnSection = first.ColumnSection,
                BeamSection = first.BeamSection,
                BraceSection = first.BraceSection,
                Material = first.Material,
                SectionOrientation = first.SectionOrientation,
                AssemblyGroupId = first.AssemblyGroupId,
                AssemblyGroupName = first.AssemblyGroupName
            };

            result = new CornerArcJointResult
            {
                Mode = CornerJointMode.Arc,
                UpdatedFirst = updA,
                UpdatedSecond = updB,
                ArcJointParams = arcParams,
                InsertedSegments = new List<SteelStructureParams> { arcParams },
                Radius = Math.Round(radius, 1),
                SweepDegrees = sweepDeg,
                SetbackLength = Math.Round(setback, 1),
                Vertex = vertex,
                TangentPoint1 = t1,
                TangentPoint2 = t2
            };
            return true;
        }

        /// <summary>
        /// 按指定的自动连接设置（圆弧 / 自动切分 / 直角）计算两根直线型钢的转角连接结果。
        /// </summary>
        public static bool TryComputeCornerJoint(
            SteelStructureParams first,
            SteelStructureParams second,
            CornerJointSettings settings,
            out CornerArcJointResult result,
            out string failReason)
        {
            CornerJointSettings cfg = settings ?? new CornerJointSettings();
            if (cfg.Mode == CornerJointMode.RightAngle)
                return TryComputeCornerRightAngleJoint(first, second, out result, out failReason);

            if (!TryComputeCornerArcJoint(first, second, cfg.ArcRadiusMm, out result, out failReason))
                return false;

            if (cfg.Mode == CornerJointMode.Arc)
                return true;

            // 自动切分模式：将圆弧按设置切分为多段直线型钢折线
            int segCount = cfg.ComputeSplitSegmentCount(result.SweepDegrees, result.Radius);
            if (!TryComputeLinearCenterlineEndpoints(first, out SectionProfile secA, out _, out _))
            {
                failReason = "无法解析截面尺寸，无法执行自动切分。";
                return false;
            }

            Point3d center = result.ArcJointParams.Origin;
            Vector3d r1 = result.ArcJointParams.FrameX.GetNormal();
            Vector3d normal = result.ArcJointParams.FrameZ.GetNormal();
            Vector3d rPerp = normal.CrossProduct(r1);
            if (rPerp.Length < 1e-6)
            {
                failReason = "转角平面坐标系退化，无法自动切分。";
                return false;
            }
            rPerp = rPerp.GetNormal();

            double sweepRad = result.SweepDegrees * Math.PI / 180.0;
            double radius = result.Radius;
            var pts = new Point3d[segCount + 1];
            pts[0] = result.TangentPoint1;
            pts[segCount] = result.TangentPoint2;
            for (int k = 1; k < segCount; k++)
            {
                double ang = sweepRad * k / segCount;
                pts[k] = center + (r1 * Math.Cos(ang) + rPerp * Math.Sin(ang)) * radius;
            }

            var splitSegs = new List<SteelStructureParams>(segCount);
            for (int k = 0; k < segCount; k++)
            {
                if (pts[k].DistanceTo(pts[k + 1]) < 10.0) continue;
                SteelStructureParams seg = first.Clone();
                seg.StructureType = ParametricStructureType.LinearSteelMember;
                seg.UseCurveFrame = false;
                ApplyLinearCenterlineEndpoints(seg, secA, pts[k], pts[k + 1]);
                splitSegs.Add(seg);
            }

            result.Mode = CornerJointMode.AutoSplit;
            result.ArcJointParams = null;
            result.SplitSegmentCount = splitSegs.Count;
            result.InsertedSegments = splitSegs;
            return true;
        }

        /// <summary>
        /// 直角/折角直接对接模式：将两根直线型钢中心线延长或裁剪至交点，不插入圆弧段。
        /// </summary>
        private static bool TryComputeCornerRightAngleJoint(
            SteelStructureParams first,
            SteelStructureParams second,
            out CornerArcJointResult result,
            out string failReason)
        {
            result = null;
            failReason = null;

            if (!TryComputeLinearCenterlineEndpoints(first, out SectionProfile secA, out Point3d a0, out Point3d a1) ||
                !TryComputeLinearCenterlineEndpoints(second, out SectionProfile secB, out Point3d b0, out Point3d b1))
            {
                failReason = "仅支持两根直线型钢构件（LinearSteelMember）之间的转角连接。";
                return false;
            }

            Vector3d dA = a1 - a0;
            Vector3d dB = b1 - b0;
            if (dA.Length < 30.0 || dB.Length < 30.0)
            {
                failReason = "杆件过短，无法生成转角连接。";
                return false;
            }

            Vector3d uA = dA.GetNormal();
            Vector3d uB = dB.GetNormal();
            if (Math.Abs(uA.DotProduct(uB)) > 0.985)
            {
                failReason = "两根型钢近似平行或共线，无需转角连接。";
                return false;
            }

            Vector3d w0 = a0 - b0;
            double bDot = uA.DotProduct(uB);
            double d = uA.DotProduct(w0);
            double e = uB.DotProduct(w0);
            double denom = 1.0 - bDot * bDot;
            if (Math.Abs(denom) < 1e-8)
            {
                failReason = "无法求解两杆件中心线交点。";
                return false;
            }

            double sClosest = (bDot * e - d) / denom;
            double tClosest = (e - bDot * d) / denom;
            Point3d pOnA = a0 + uA * sClosest;
            Point3d pOnB = b0 + uB * tClosest;
            double skewDist = pOnA.DistanceTo(pOnB);
            double maxSecDim = Math.Max(Math.Max(secA.H, secA.B), Math.Max(secB.H, secB.B));
            if (skewDist > Math.Max(maxSecDim * 0.75 + 25.0, 80.0))
            {
                failReason = $"两根型钢中心线空间错距过大（{skewDist:0.#} mm），请先调整至共面相交。";
                return false;
            }

            Point3d vertex = new Point3d(
                (pOnA.X + pOnB.X) * 0.5,
                (pOnA.Y + pOnB.Y) * 0.5,
                (pOnA.Z + pOnB.Z) * 0.5);

            bool aNearEnd = vertex.DistanceTo(a1) <= vertex.DistanceTo(a0);
            bool bNearStart = vertex.DistanceTo(b0) <= vertex.DistanceTo(b1);
            Point3d aFar = aNearEnd ? a0 : a1;
            Point3d bFar = bNearStart ? b1 : b0;
            if (aFar.DistanceTo(vertex) < 30.0 || bFar.DistanceTo(vertex) < 30.0)
            {
                failReason = "交点距杆件远端过近，无法直角对接。";
                return false;
            }

            SteelStructureParams updA = first.Clone();
            if (aNearEnd)
                ApplyLinearCenterlineEndpoints(updA, secA, aFar, vertex);
            else
                ApplyLinearCenterlineEndpoints(updA, secA, vertex, aFar);

            SteelStructureParams updB = second.Clone();
            if (bNearStart)
                ApplyLinearCenterlineEndpoints(updB, secB, vertex, bFar);
            else
                ApplyLinearCenterlineEndpoints(updB, secB, bFar, vertex);

            result = new CornerArcJointResult
            {
                Mode = CornerJointMode.RightAngle,
                UpdatedFirst = updA,
                UpdatedSecond = updB,
                ArcJointParams = null,
                InsertedSegments = new List<SteelStructureParams>(),
                Radius = 0.0,
                SweepDegrees = 0.0,
                SetbackLength = 0.0,
                Vertex = vertex,
                TangentPoint1 = vertex,
                TangentPoint2 = vertex
            };
            return true;
        }

        /// <summary>
        /// 连续绘制批量确认时按自动连接设置（圆弧 / 自动切分 / 直角）处理各转角，返回新插入的过渡段列表。
        /// </summary>
        public static List<SteelStructureParams> ApplyChainCornerJoints(
            List<SteelStructureParams> chainSegments,
            bool isClosedLoop,
            CornerJointSettings settings = null,
            IReadOnlyList<Point3d> blockedVertices = null)
        {
            var inserted = new List<SteelStructureParams>();
            if (chainSegments == null || chainSegments.Count < 2) return inserted;

            CornerJointSettings cfg = settings ?? new CornerJointSettings();
            bool effectiveClosed = isClosedLoop && chainSegments.Count >= 3;
            int cornerCount = effectiveClosed ? chainSegments.Count : chainSegments.Count - 1;
            for (int i = 0; i < cornerCount; i++)
            {
                int nextIdx = (i + 1) % chainSegments.Count;
                SteelStructureParams segA = chainSegments[i];
                SteelStructureParams segB = chainSegments[nextIdx];
                if (segA == null || segB == null) continue;
                if (segA.StructureType != ParametricStructureType.LinearSteelMember ||
                    segB.StructureType != ParametricStructureType.LinearSteelMember)
                    continue;

                if (TryComputeCornerJoint(segA, segB, cfg, out CornerArcJointResult corner, out _))
                {
                    if (blockedVertices != null && blockedVertices.Count > 0)
                    {
                        bool blocked = false;
                        for (int b = 0; b < blockedVertices.Count; b++)
                        {
                            if (corner.Vertex.DistanceTo(blockedVertices[b]) <= 15.0)
                            {
                                blocked = true;
                                break;
                            }
                        }
                        if (blocked) continue;
                    }
                    chainSegments[i] = corner.UpdatedFirst;
                    chainSegments[nextIdx] = corner.UpdatedSecond;
                    if (corner.InsertedSegments != null && corner.InsertedSegments.Count > 0)
                        inserted.AddRange(corner.InsertedSegments);
                }
            }
            return inserted;
        }

        /// <summary>
        /// 连续绘制批量确认时自动在各转角处生成真实圆弧转角连接实体，并同步退让相邻直段端头（向后兼容入口）。
        /// </summary>
        public static List<SteelStructureParams> ApplyChainCornerArcJoints(
            List<SteelStructureParams> chainSegments,
            bool isClosedLoop,
            double requestedRadius = 0.0,
            IReadOnlyList<Point3d> blockedVertices = null)
        {
            return ApplyChainCornerJoints(
                chainSegments,
                isClosedLoop,
                new CornerJointSettings { Mode = CornerJointMode.Arc, ArcRadiusMm = requestedRadius },
                blockedVertices);
        }
    }
}
