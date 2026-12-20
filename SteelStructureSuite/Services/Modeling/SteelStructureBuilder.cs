using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Services.Modeling
{
    public static class SteelStructureBuilder
    {
        private static string LayerModel3D => UserSettings.GetCadDisplaySettings().LayerModel3D;
        private static string LayerModelWire => UserSettings.GetCadDisplaySettings().LayerModelWire;
        private const double JointOverlapMm = 22.0;

        public class SolidMemberPart
        {
            public Solid3d Solid { get; set; }
            public string RoleName { get; set; }
            public string ParentTag { get; set; }
            public string SectionName { get; set; }
            public SectionProfile Section { get; set; }
            public bool IsPlate { get; set; }
            /// <summary>混凝土构件（基础墩等），算量时按体积单独统计，不计入钢材重量。</summary>
            public bool IsConcrete { get; set; }
            public Point3d StartPt { get; set; }
            public Point3d EndPt { get; set; }
            /// <summary>可选截面高度参考方向（用于平放/翻转等非默认姿态的三维与二维出图同步）。</summary>
            public Vector3d? PreferredXDir { get; set; }
            /// <summary>弯曲或折线杆件的扫略中心线。出图按整条路径取轮廓，而不是只取首尾。</summary>
            public List<Point3d> PathPoints { get; set; }
            /// <summary>旋转弧形构件（如 U 型管卡半圆弧、抱箍圆环、弧形管托板）的精确圆弧几何元数据。</summary>
            public ArcCurveMeta ArcMeta { get; set; }
        }

        /// <summary>
        /// 旋转弧形构件的精确圆弧几何描述，供详图消隐输出原生 Arc/Circle 与平滑三维弧线轮廓。
        /// </summary>
        public class ArcCurveMeta
        {
            public Point3d Center { get; set; }
            public Vector3d AxisNormal { get; set; }
            public Vector3d ZeroAngleDir { get; set; }
            public double InnerRadius { get; set; }
            public double OuterRadius { get; set; }
            public double WidthAlongAxis { get; set; }
            public double StartAngleRad { get; set; }
            public double SweepAngleRad { get; set; }
            public bool IsCircularTube { get; set; }
            public bool IsFullCircle => Math.Abs(SweepAngleRad) >= Math.PI * 2.0 - 1e-4;
        }

        /// <summary>
        /// 判断指定类型是否属于扩展 8 类工业与特种参数化构件（ParametricStructureType ID 52–59）。
        /// </summary>
        public static bool IsExtendedComponent(ParametricStructureType type)
        {
            int code = (int)type;
            return (code >= (int)ParametricStructureType.SpaceGridTruss
                    && code <= (int)ParametricStructureType.SteelSiloHopper)
                || (code >= (int)ParametricStructureType.SingleSlopePortalFrame
                    && code <= (int)ParametricStructureType.SteelBoxGirderBridgeStreamlined);
        }

        private static bool IsRound3ExtendedComponent(ParametricStructureType type)
        {
            int code = (int)type;
            return code >= (int)ParametricStructureType.SingleSlopePortalFrame
                && code <= (int)ParametricStructureType.FlexibleCablePvSupport;
        }

        /// <summary>
        /// 扩展 8 类工业与特种参数化构件（ID 52–59）三维 Solid3d 构建分派入口。
        /// </summary>
        public static List<ObjectId> BuildExtendedComponent3D(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            ParametricComponentDesignInput input,
            ParametricComponentResult result = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!IsExtendedComponent(input.ComponentType))
                return new List<ObjectId>();
            return Extended3DSolidBuilders.BuildParametricComponent3D(db, tr, ms, origin, input, result);
        }

        /// <summary>最近一次建模过程中的告警（例如布尔合并失败导致构件缺失）。</summary>
        public static readonly List<string> LastBuildWarnings = new List<string>();

        /// <summary>
        /// 构件局部最低点相对参数原点的偏移（用于让插入基点落在结构实际底面，而不是悬空的绝对标高）。
        /// 目前仅悬挑走道需要：模型中走道位于安装标高，基点上移到最下牛腿斜撑底部。
        /// </summary>
        public static double GetBaseOffsetZ(SteelStructureParams p)
        {
            if (p == null) return 0.0;

            if (p.StructureType == ParametricStructureType.CantileverWalkway)
            {
                double w = Math.Max(p.Length, 200.0);
                double h = Math.Max(p.Height, 250.0);
                double kneeDrop = Math.Min(w * 0.65, Math.Max(h * 0.4, 450.0));
                return Math.Max(0.0, h - kneeDrop);
            }

            return 0.0;
        }

        /// <summary>
        /// 局部坐标到世界坐标。曲线拾取使用曲线自身坐标系，其余构件仍绕 Z 轴旋转后平移。
        /// </summary>
        public static Matrix3d GetPlacementMatrix(SteelStructureParams p)
        {
            if (p == null) return Matrix3d.Identity;
            if (p.UseCurveFrame && p.FrameX.Length > 1e-6 && p.FrameZ.Length > 1e-6)
            {
                Vector3d z = p.FrameZ.GetNormal();
                Vector3d x = p.FrameX - z * p.FrameX.DotProduct(z);
                if (x.Length < 1e-6)
                    x = Math.Abs(z.Z) > 0.9 ? Vector3d.XAxis : z.CrossProduct(Vector3d.ZAxis);
                x = x.GetNormal();
                Vector3d y = z.CrossProduct(x).GetNormal();
                x = y.CrossProduct(z).GetNormal();
                return Matrix3d.AlignCoordinateSystem(
                    Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                    p.Origin, x, y, z);
            }

            return Matrix3d.Displacement(p.Origin - Point3d.Origin) *
                   Matrix3d.Rotation(p.RotationRad, Vector3d.ZAxis, Point3d.Origin);
        }

        /// <summary>
        /// 纯数学计算参数化钢结构的截面中心捕捉点（用于 OsnapOverrule 高频实时捕捉）。
        /// </summary>
        public static void GetCenterSnapPoints(
            SteelStructureParams p,
            out List<Point3d> endCenters,
            out List<Point3d> midCenters)
        {
            endCenters = new List<Point3d>();
            midCenters = new List<Point3d>();
            if (p == null) return;

            double baseOffsetZ = GetBaseOffsetZ(p);
            Matrix3d worldMat = GetPlacementMatrix(p) *
                                Matrix3d.Displacement(new Vector3d(0, 0, -baseOffsetZ));

            if (p.StructureType == ParametricStructureType.SteelColumn)
            {
                double h = Math.Max(p.Height, 200.0);
                Point3d bot = new Point3d(0, 0, 0).TransformBy(worldMat);
                Point3d top = new Point3d(0, 0, h).TransformBy(worldMat);
                Point3d mid = new Point3d(0, 0, h * 0.5).TransformBy(worldMat);
                endCenters.Add(bot);
                endCenters.Add(top);
                midCenters.Add(mid);
                return;
            }

            if (p.StructureType == ParametricStructureType.LinearSteelMember)
            {
                double span = Math.Max(p.Span, 50.0);
                Point3d start = new Point3d(0, 0, 0).TransformBy(worldMat);
                Point3d end = new Point3d(span, 0, p.EndPointOffsetZ).TransformBy(worldMat);
                Point3d mid = start + (end - start) * 0.5;
                endCenters.Add(start);
                endCenters.Add(end);
                midCenters.Add(mid);
                return;
            }

            // 一般结构提供基准插入点与包络中心
            endCenters.Add(p.Origin);
            double s = Math.Max(p.Span, 200.0);
            double l = Math.Max(p.Length, 150.0);
            double hh = Math.Max(p.Height, 200.0);
            midCenters.Add(new Point3d(s * 0.5, l * 0.5, hh * 0.5).TransformBy(worldMat));
        }

        /// <summary>
        /// 生成轻量级三维预览线段集合（专供 DrawJig 动态移动鼠标或两点线性绘制时实时渲染）
        /// </summary>
        public static List<Tuple<Point3d, Point3d>> BuildFastPreviewWireframeLines(SteelStructureParams p)
        {
            var lines = new List<Tuple<Point3d, Point3d>>();
            double span = p.StructureType == ParametricStructureType.LinearSteelMember
                ? Math.Max(p.Span, 50.0)
                : Math.Max(p.Span, 200.0);
            double len = Math.Max(p.Length, 150.0);
            double h = Math.Max(p.Height, 200.0);
            double subH = Math.Max(p.SubHeight, 80.0);
            double baseOffsetZ = GetBaseOffsetZ(p);

            // 与 BuildCombinedSolid 完全一致的旋转与平移变换矩阵：先局部下移基点，再绕原点旋转，最后平移到 p.Origin
            Matrix3d worldMat = GetPlacementMatrix(p) *
                                Matrix3d.Displacement(new Vector3d(0, 0, -baseOffsetZ));

            SectionProfile colSec = SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile beamSec = SectionCatalogService.GetByName(p.BeamSection);

            Action<Point3d, Point3d> addSeg = (a, b) =>
            {
                lines.Add(Tuple.Create(a.TransformBy(worldMat), b.TransformBy(worldMat)));
            };

            // 辅助函数：绘制带截面厚度的双线杆件轮廓，使预览与实际三维实体外形完全吻合
            Action<Point3d, Point3d, double> addThickMemberXZ = (p0, p1, halfW) =>
            {
                addSeg(p0, p1);
                Vector3d v = p1 - p0;
                if (v.Length > 10.0)
                {
                    // 法向兜底：构件沿 Y 向时 (-v.Z,0,v.X) 为零向量，退化取世界 X 轴
                    Vector3d perpRaw = new Vector3d(-v.Z, 0, v.X);
                    Vector3d perp = (perpRaw.Length < 1e-6 ? Vector3d.XAxis : perpRaw.GetNormal()) * halfW;
                    addSeg(p0 + perp, p1 + perp);
                    addSeg(p0 - perp, p1 - perp);
                }
            };

            switch (p.StructureType)
            {
                case ParametricStructureType.PortalFrame:
                {
                    double beamZ = h - beamSec.H * 0.5;
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(-colSec.H * 0.5, 0, beamZ), new Point3d(span + colSec.H * 0.5, 0, beamZ), beamSec.H * 0.5);
                    break;
                }
                case ParametricStructureType.MultiSpanPortalFrame:
                {
                    int spans = Math.Max(2, Math.Min(6, p.BayCount));
                    double baySpan = span / spans;
                    double beamZ = h - beamSec.H * 0.5;
                    for (int i = 0; i <= spans; i++)
                    {
                        double x = i * baySpan;
                        addThickMemberXZ(new Point3d(x, 0, 0), new Point3d(x, 0, h), colSec.H * 0.5);
                    }
                    addThickMemberXZ(new Point3d(-colSec.H * 0.5, 0, beamZ), new Point3d(span + colSec.H * 0.5, 0, beamZ), beamSec.H * 0.5);
                    break;
                }
                case ParametricStructureType.BracedFrame:
                {
                    double beamZ = h - beamSec.H * 0.5;
                    double midZ = Math.Min(Math.Max(subH, h * 0.35), h - 300.0);
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(0, 0, beamZ), new Point3d(span, 0, beamZ), beamSec.H * 0.5);
                    addThickMemberXZ(new Point3d(0, 0, midZ), new Point3d(span, 0, midZ), beamSec.H * 0.5);
                    addSeg(new Point3d(0, 0, midZ), new Point3d(span * 0.5, 0, beamZ));
                    addSeg(new Point3d(span, 0, midZ), new Point3d(span * 0.5, 0, beamZ));
                    break;
                }
                case ParametricStructureType.DoubleTierFrame:
                {
                    double beamZ = h - beamSec.H * 0.5;
                    double tier1Z = Math.Min(Math.Max(subH, h * 0.45), h - 400.0);
                    double knee = Math.Min(span * 0.2, 450.0);
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(0, 0, beamZ), new Point3d(span, 0, beamZ), beamSec.H * 0.5);
                    addThickMemberXZ(new Point3d(0, 0, tier1Z), new Point3d(span, 0, tier1Z), beamSec.H * 0.5);
                    addSeg(new Point3d(0, 0, tier1Z - knee), new Point3d(knee, 0, tier1Z));
                    addSeg(new Point3d(span, 0, tier1Z - knee), new Point3d(span - knee, 0, tier1Z));
                    break;
                }
                case ParametricStructureType.MultiBaySpaceFrame:
                {
                    double tier1Z = Math.Min(Math.Max(subH, h * 0.5), h - 500.0);
                    double tier2Z = h - beamSec.H * 0.5;
                    Point3d[] cols = { new Point3d(0, 0, 0), new Point3d(span, 0, 0), new Point3d(0, len, 0), new Point3d(span, len, 0) };
                    foreach (var c in cols) addSeg(c, new Point3d(c.X, c.Y, h));
                    foreach (double z in new[] { tier1Z, tier2Z })
                    {
                        addSeg(new Point3d(0, 0, z), new Point3d(span, 0, z));
                        addSeg(new Point3d(0, len, z), new Point3d(span, len, z));
                        addSeg(new Point3d(0, 0, z), new Point3d(0, len, z));
                        addSeg(new Point3d(span, 0, z), new Point3d(span, len, z));
                        addSeg(new Point3d(0, len * 0.5, z), new Point3d(span, len * 0.5, z));
                    }
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, len, tier1Z));
                    addSeg(new Point3d(span, 0, 0), new Point3d(span, len, tier1Z));
                    break;
                }
                case ParametricStructureType.CantileverBracket:
                {
                    double topZ = h - beamSec.H * 0.5;
                    double braceDrop = Math.Min(Math.Max(subH, 500.0), h - 250.0);
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(0, 0, topZ), new Point3d(span, 0, topZ), beamSec.H * 0.5);
                    addSeg(new Point3d(0, 0, topZ - braceDrop), new Point3d(span * 0.88, 0, topZ));
                    break;
                }
                case ParametricStructureType.SpacePlatform:
                {
                    double railTopZ = h + Math.Max(subH, 1050.0);
                    Point3d[] cols = { new Point3d(0, 0, 0), new Point3d(span, 0, 0), new Point3d(span, len, 0), new Point3d(0, len, 0) };
                    for (int i = 0; i < 4; i++)
                    {
                        Point3d a = cols[i];
                        Point3d b = cols[(i + 1) % 4];
                        addSeg(a, new Point3d(a.X, a.Y, railTopZ));
                        addSeg(new Point3d(a.X, a.Y, h), new Point3d(b.X, b.Y, h));
                        addSeg(new Point3d(a.X, a.Y, railTopZ), new Point3d(b.X, b.Y, railTopZ));
                    }
                    addSeg(new Point3d(0, len / 3.0, h), new Point3d(span, len / 3.0, h));
                    addSeg(new Point3d(0, len * 2.0 / 3.0, h), new Point3d(span, len * 2.0 / 3.0, h));
                    break;
                }
                case ParametricStructureType.CantileverWalkway:
                {
                    int bCount = Math.Max(2, (int)Math.Ceiling(span / 1800.0) + 1);
                    double pitch = span / (bCount - 1);
                    double rH = Math.Max(subH, 1050.0);
                    double kneeDrop = Math.Min(len * 0.65, Math.Max(h * 0.4, 450.0));
                    for (int i = 0; i < bCount; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, h), new Point3d(x, len, h));
                        addSeg(new Point3d(x, 0, h - kneeDrop), new Point3d(x, len * 0.85, h));
                        addSeg(new Point3d(x, len, h), new Point3d(x, len, h + rH));
                    }
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, len, h + rH), new Point3d(span, len, h + rH));
                    addSeg(new Point3d(0, len, h + rH * 0.52), new Point3d(span, len, h + rH * 0.52));
                    break;
                }
                case ParametricStructureType.RoofTruss:
                {
                    double ridgeZ = h + Math.Max(subH, 600.0);
                    double midX = span * 0.5;
                    Point3d ridgePt = new Point3d(midX, 0, ridgeZ);
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.5);
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, h), ridgePt);
                    addSeg(new Point3d(span, 0, h), ridgePt);
                    addSeg(new Point3d(midX, 0, h), ridgePt);
                    double qZ = h + (ridgeZ - h) * 0.5;
                    addSeg(new Point3d(span * 0.25, 0, h), new Point3d(span * 0.25, 0, qZ));
                    addSeg(new Point3d(span * 0.75, 0, h), new Point3d(span * 0.75, 0, qZ));
                    addSeg(new Point3d(span * 0.25, 0, qZ), new Point3d(midX, 0, h));
                    addSeg(new Point3d(span * 0.75, 0, qZ), new Point3d(midX, 0, h));
                    break;
                }
                case ParametricStructureType.PipeBridgeTruss:
                {
                    // 基点位于桁架底弦，插入点即是结构底面
                    double zBot = 0.0;
                    double zTop = Math.Max(h, 1200.0);
                    int panels = Math.Max(3, (int)Math.Round(span / Math.Max(h, 1500.0)));
                    double panelLen = span / panels;
                    addSeg(new Point3d(0, 0, zBot), new Point3d(span, 0, zBot));
                    addSeg(new Point3d(0, len, zBot), new Point3d(span, len, zBot));
                    addSeg(new Point3d(0, 0, zTop), new Point3d(span, 0, zTop));
                    addSeg(new Point3d(0, len, zTop), new Point3d(span, len, zTop));
                    for (int i = 0; i <= panels; i++)
                    {
                        double x = i * panelLen;
                        addSeg(new Point3d(x, 0, zBot), new Point3d(x, 0, zTop));
                        addSeg(new Point3d(x, len, zBot), new Point3d(x, len, zTop));
                        addSeg(new Point3d(x, 0, zBot), new Point3d(x, len, zBot));
                        addSeg(new Point3d(x, 0, zTop), new Point3d(x, len, zTop));
                        if (i < panels)
                        {
                            addSeg(new Point3d(x, 0, zBot), new Point3d((i + 1) * panelLen, 0, zTop));
                            addSeg(new Point3d(x, len, zBot), new Point3d((i + 1) * panelLen, len, zTop));
                        }
                    }
                    break;
                }
                case ParametricStructureType.SpiralStair:
                {
                    double outerR = Math.Max(span * 0.5, 900.0);
                    double innerR = Math.Max(outerR - len, 350.0);
                    double totalRad = Math.Max(subH, 90.0) * Math.PI / 180.0;
                    int stepCount = Math.Max(8, (int)Math.Round(h / 220.0));
                    double handrailH = 1050.0;
                    for (int i = 0; i < stepCount; i++)
                    {
                        double t0 = (double)i / stepCount;
                        double t1 = (double)(i + 1) / stepCount;
                        double a0 = t0 * totalRad, a1 = t1 * totalRad;
                        double z0 = t0 * h, z1 = t1 * h;
                        addSeg(new Point3d(innerR * Math.Cos(a0), innerR * Math.Sin(a0), z0),
                               new Point3d(innerR * Math.Cos(a1), innerR * Math.Sin(a1), z1));
                        addSeg(new Point3d(outerR * Math.Cos(a0), outerR * Math.Sin(a0), z0),
                               new Point3d(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1));
                        addSeg(new Point3d(innerR * Math.Cos(a1), innerR * Math.Sin(a1), z1),
                               new Point3d(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1));
                        addSeg(new Point3d(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1),
                               new Point3d(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1 + handrailH));
                        addSeg(new Point3d(outerR * Math.Cos(a0), outerR * Math.Sin(a0), z0 + handrailH),
                               new Point3d(outerR * Math.Cos(a1), outerR * Math.Sin(a1), z1 + handrailH));
                    }
                    break;
                }
                case ParametricStructureType.StraightStair:
                {
                    double w = Math.Max(len, 650.0);
                    double rH = Math.Max(subH, 1000.0);
                    addSeg(new Point3d(0, 0, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, w, 0), new Point3d(span, w, h));
                    addSeg(new Point3d(0, 0, rH), new Point3d(span, 0, h + rH));
                    addSeg(new Point3d(0, w, rH), new Point3d(span, w, h + rH));
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, rH));
                    addSeg(new Point3d(0, w, 0), new Point3d(0, w, rH));
                    addSeg(new Point3d(span, 0, h), new Point3d(span, 0, h + rH));
                    addSeg(new Point3d(span, w, h), new Point3d(span, w, h + rH));
                    int steps = Math.Max(4, (int)Math.Round(h / 200.0));
                    for (int i = 1; i <= steps; i++)
                    {
                        double t = (double)i / steps;
                        addSeg(new Point3d(span * t, 0, h * t), new Point3d(span * t, w, h * t));
                    }
                    break;
                }
                case ParametricStructureType.SafetyCagedLadder:
                {
                    double w = Math.Max(span, 500.0);
                    double topExt = 1100.0;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h + topExt));
                    addSeg(new Point3d(w, 0, 0), new Point3d(w, 0, h + topExt));
                    int rungs = Math.Max(4, (int)(h / 300.0));
                    for (int i = 1; i <= rungs; i++)
                        addSeg(new Point3d(0, 0, i * 300.0), new Point3d(w, 0, i * 300.0));
                    double startZ = Math.Min(Math.Max(subH, 2000.0), h - 400.0);
                    double cageR = Math.Max(len * 0.5, 350.0);
                    addSeg(new Point3d(w * 0.5, -cageR * 1.7, startZ), new Point3d(w * 0.5, -cageR * 1.7, h + topExt));
                    break;
                }
                case ParametricStructureType.HandrailGuardrail:
                {
                    double spacing = Math.Max(subH, 900.0);
                    if (spacing > 1500.0) spacing = 1100.0;
                    List<double> postOffsets = HandrailChainMath.ComputePostOffsets(span, spacing, p.SkipStartPost);
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, h * 0.52), new Point3d(span, 0, h * 0.52));
                    addSeg(new Point3d(0, 0, 80), new Point3d(span, 0, 80));
                    foreach (double x in postOffsets)
                    {
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, h));
                    }
                    break;
                }
                case ParametricStructureType.ArcSteelMember:
                {
                    double radius = Math.Max(p.Span, 80.0);
                    double sweepDeg = Math.Min(360.0, Math.Max(1.0, p.SubHeight));
                    double sweep = sweepDeg * Math.PI / 180.0;
                    bool full = sweepDeg >= 359.0 && Math.Abs(p.EndPointOffsetZ) < 1.0;
                    double totalAngle = full ? Math.PI * 2.0 : sweep;
                    int n = full ? 36 : Math.Max(12, (int)Math.Ceiling(sweepDeg / 6.0));
                    double halfR = Math.Max(15.0, colSec.H * 0.5);
                    double halfZ = Math.Max(10.0, colSec.B * 0.5);
                    double endZ = Math.Abs(p.EndPointOffsetZ) < 1.0 ? 0.0 : p.EndPointOffsetZ;

                    // 起点与终点真实截面轮廓
                    AddProfileLoopWireframe(addSeg, colSec, new Point3d(radius, 0, 0), Vector3d.XAxis, Vector3d.ZAxis);
                    if (!full)
                    {
                        Point3d endCenter = new Point3d(radius * Math.Cos(totalAngle), radius * Math.Sin(totalAngle), endZ);
                        Vector3d endRadial = new Vector3d(Math.Cos(totalAngle), Math.Sin(totalAngle), 0);
                        AddProfileLoopWireframe(addSeg, colSec, endCenter, endRadial, Vector3d.ZAxis);
                    }

                    // 中心弧线 + 内外上下 4 条完整包络弧线
                    Point3d prevC = new Point3d(radius, 0, 0);
                    Point3d prevOT = new Point3d(radius + halfR, 0, halfZ);
                    Point3d prevOB = new Point3d(radius + halfR, 0, -halfZ);
                    Point3d prevIT = new Point3d(Math.Max(10.0, radius - halfR), 0, halfZ);
                    Point3d prevIB = new Point3d(Math.Max(10.0, radius - halfR), 0, -halfZ);
                    for (int i = 1; i <= n; i++)
                    {
                        double t = (double)i / n;
                        double a = totalAngle * t;
                        double cosA = Math.Cos(a), sinA = Math.Sin(a);
                        double z = endZ * t;
                        double rOut = radius + halfR;
                        double rIn = Math.Max(10.0, radius - halfR);

                        Point3d curC = new Point3d(radius * cosA, radius * sinA, z);
                        Point3d curOT = new Point3d(rOut * cosA, rOut * sinA, z + halfZ);
                        Point3d curOB = new Point3d(rOut * cosA, rOut * sinA, z - halfZ);
                        Point3d curIT = new Point3d(rIn * cosA, rIn * sinA, z + halfZ);
                        Point3d curIB = new Point3d(rIn * cosA, rIn * sinA, z - halfZ);

                        addSeg(prevC, curC);
                        addSeg(prevOT, curOT);
                        addSeg(prevOB, curOB);
                        addSeg(prevIT, curIT);
                        addSeg(prevIB, curIB);

                        prevC = curC;
                        prevOT = curOT; prevOB = curOB;
                        prevIT = curIT; prevIB = curIB;
                    }
                    break;
                }
                case ParametricStructureType.SpiralSteelMember:
                {
                    double radius = Math.Max(p.Length, 1.0);
                    double topR = p.TopRadius > 1.0 ? p.TopRadius : radius;
                    double turns = SpiralTurns(p.SubHeight);
                    double height = Math.Max(p.Span, 1.0);
                    double dir = p.HelixCounterClockwise ? 1.0 : -1.0;
                    int n = Math.Max(28, (int)Math.Ceiling(turns * 18.0));
                    if (n > 180) n = 180;
                    double halfR = Math.Max(12.0, colSec.H * 0.5);

                    // 起点与终点真实截面轮廓
                    AddProfileLoopWireframe(addSeg, colSec, new Point3d(radius, 0, 0), Vector3d.XAxis, Vector3d.ZAxis);
                    double aEnd = dir * turns * Math.PI * 2.0;
                    AddProfileLoopWireframe(addSeg, colSec,
                        new Point3d(topR * Math.Cos(aEnd), topR * Math.Sin(aEnd), height),
                        new Vector3d(Math.Cos(aEnd), Math.Sin(aEnd), 0), Vector3d.ZAxis);

                    // 中心螺旋线 + 内外两条包络螺旋线
                    Point3d prevC = new Point3d(radius, 0, 0);
                    Point3d prevOut = new Point3d(radius + halfR, 0, 0);
                    Point3d prevIn = new Point3d(Math.Max(5.0, radius - halfR), 0, 0);
                    for (int i = 1; i <= n; i++)
                    {
                        double t = (double)i / n;
                        double a = dir * t * turns * Math.PI * 2.0;
                        double cosA = Math.Cos(a), sinA = Math.Sin(a);
                        double rr = radius + (topR - radius) * t;
                        double z = height * t;
                        Point3d curC = new Point3d(rr * cosA, rr * sinA, z);
                        Point3d curOut = new Point3d((rr + halfR) * cosA, (rr + halfR) * sinA, z);
                        Point3d curIn = new Point3d(Math.Max(5.0, rr - halfR) * cosA, Math.Max(5.0, rr - halfR) * sinA, z);
                        addSeg(prevC, curC);
                        addSeg(prevOut, curOut);
                        addSeg(prevIn, curIn);
                        prevC = curC;
                        prevOut = curOut;
                        prevIn = curIn;
                    }
                    break;
                }
                case ParametricStructureType.LinearSteelMember:
                {
                    double alignY = GetPlanBaselineOffset(p, colSec);
                    double alignZ = GetSectionAlignOffset(p, colSec);
                    Point3d p0 = new Point3d(0, alignY, alignZ);
                    Point3d p1 = new Point3d(span, alignY, p.EndPointOffsetZ + alignZ);
                    // 若存在基线偏移，绘制原始定位基线
                    if (Math.Abs(alignY) > 1e-3 || Math.Abs(alignZ) > 1e-3)
                        addSeg(Point3d.Origin, new Point3d(span, 0, p.EndPointOffsetZ));
                    // 中心轴线
                    addSeg(p0, p1);
                    // 起点与终点真实截面轮廓（与三维实体局部轴系完全一致，含侧立/平放旋转）
                    Vector3d axisDir = p1 - p0;
                    if (axisDir.Length < 1e-6) axisDir = Vector3d.XAxis;
                    SectionSolidBuilder.GetMemberAxes(axisDir, p.SectionOrientation, out Vector3d secX, out Vector3d secY, out _);
                    AddProfileLoopWireframe(addSeg, colSec, p0, secX, secY);
                    AddProfileLoopWireframe(addSeg, colSec, p1, secX, secY);
                    // 4 条纵向包络棱线，完整呈现型钢外形
                    double hh = Math.Max(15.0, colSec.H * 0.5);
                    double hb = Math.Max(10.0, colSec.B * 0.5);
                    foreach (double sx in new[] { -hh, hh })
                    {
                        foreach (double sy in new[] { -hb, hb })
                        {
                            Vector3d off = secX * sx + secY * sy;
                            addSeg(p0 + off, p1 + off);
                        }
                    }

                    if (p.BaseType != ColumnBaseType.None)
                    {
                        AddColumnBaseWireframe(addSeg, new Point3d(0, alignY, 0), colSec, p);
                    }
                    break;
                }
                case ParametricStructureType.SteelPlate:
                {
                    double th = Math.Max(2.0, p.PlateThickness);
                    if (p.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
                    {
                        double vh = Math.Max(10.0, p.Height);
                        List<Point2d> foot = BuildPathExtrudedPlateFootprint(ResolvePathExtrudedBasePath(p), th, p.PlanAlign, p.PlateWaveHeight, p.PlateWaveLength, out _);
                        if (foot.Count >= 4)
                        {
                            for (int i = 0; i < foot.Count; i++)
                            {
                                Point2d a = foot[i];
                                Point2d b = foot[(i + 1) % foot.Count];
                                addSeg(new Point3d(a.X, a.Y, 0.0), new Point3d(b.X, b.Y, 0.0));
                                addSeg(new Point3d(a.X, a.Y, vh), new Point3d(b.X, b.Y, vh));
                                if (i == 0 || i == foot.Count / 2 - 1 || i == foot.Count / 2 || i == foot.Count - 1 || foot.Count <= 24)
                                    addSeg(new Point3d(a.X, a.Y, 0.0), new Point3d(a.X, a.Y, vh));
                            }
                            break;
                        }
                    }
                    if (p.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                    {
                        double wLen = Math.Max(100.0, p.Span);
                        double wH = Math.Max(80.0, p.Height);
                        List<Point2d> weirPts = BuildTriangularWeirContour(
                            wLen, wH, p.PlateWeirNotchWidth, p.PlateWeirNotchDepth, p.PlateWeirNotchCount);
                        double halfT = th * 0.5;
                        for (int i = 0; i < weirPts.Count; i++)
                        {
                            Point2d a = weirPts[i];
                            Point2d b = weirPts[(i + 1) % weirPts.Count];
                            addSeg(new Point3d(a.X, -halfT, a.Y), new Point3d(b.X, -halfT, b.Y));
                            addSeg(new Point3d(a.X, halfT, a.Y), new Point3d(b.X, halfT, b.Y));
                            addSeg(new Point3d(a.X, -halfT, a.Y), new Point3d(a.X, halfT, a.Y));
                        }
                        break;
                    }
                    if (p.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                    {
                        double tLen = Math.Max(100.0, p.Span);
                        double tWid = Math.Max(th * 3.0, p.Length);
                        double tH = Math.Max(th * 2.0, p.Height);
                        double hy = tWid * 0.5;
                        double iy = Math.Max(1.0, hy - th);
                        addSeg(new Point3d(0, -hy, 0), new Point3d(tLen, -hy, 0));
                        addSeg(new Point3d(tLen, -hy, 0), new Point3d(tLen, hy, 0));
                        addSeg(new Point3d(tLen, hy, 0), new Point3d(0, hy, 0));
                        addSeg(new Point3d(0, hy, 0), new Point3d(0, -hy, 0));
                        addSeg(new Point3d(0, -hy, tH), new Point3d(tLen, -hy, tH));
                        addSeg(new Point3d(tLen, -hy, tH), new Point3d(tLen, hy, tH));
                        addSeg(new Point3d(tLen, hy, tH), new Point3d(0, hy, tH));
                        addSeg(new Point3d(0, hy, tH), new Point3d(0, -hy, tH));
                        addSeg(new Point3d(0, -hy, 0), new Point3d(0, -hy, tH));
                        addSeg(new Point3d(tLen, -hy, 0), new Point3d(tLen, -hy, tH));
                        addSeg(new Point3d(tLen, hy, 0), new Point3d(tLen, hy, tH));
                        addSeg(new Point3d(0, hy, 0), new Point3d(0, hy, tH));
                        addSeg(new Point3d(th, -iy, tH), new Point3d(tLen - th, -iy, tH));
                        addSeg(new Point3d(tLen - th, -iy, tH), new Point3d(tLen - th, iy, tH));
                        addSeg(new Point3d(tLen - th, iy, tH), new Point3d(th, iy, tH));
                        addSeg(new Point3d(th, iy, tH), new Point3d(th, -iy, tH));
                        break;
                    }
                    if (p.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        double tw = Math.Max(200.0, p.Span);
                        double tl = Math.Max(200.0, p.Length);
                        double hh = Math.Max(150.0, p.Height);
                        double bw = Math.Max(60.0, Math.Min(tw - th * 2.0, p.PlateBottomWidth));
                        double bl = Math.Max(60.0, Math.Min(tl - th * 2.0, p.PlateBottomLength));
                        Point3d[] top =
                        {
                            new Point3d(-tw * 0.5, -tl * 0.5, hh),
                            new Point3d(tw * 0.5, -tl * 0.5, hh),
                            new Point3d(tw * 0.5, tl * 0.5, hh),
                            new Point3d(-tw * 0.5, tl * 0.5, hh)
                        };
                        Point3d[] bot =
                        {
                            new Point3d(-bw * 0.5, -bl * 0.5, 0.0),
                            new Point3d(bw * 0.5, -bl * 0.5, 0.0),
                            new Point3d(bw * 0.5, bl * 0.5, 0.0),
                            new Point3d(-bw * 0.5, bl * 0.5, 0.0)
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            addSeg(top[i], top[(i + 1) % 4]);
                            addSeg(bot[i], bot[(i + 1) % 4]);
                            addSeg(bot[i], top[i]);
                        }
                        break;
                    }
                    if (p.PlateShapeMode == SteelPlateShapeMode.Polygon)
                    {
                        List<Point2d> pts = p.GetPlateContourPoints();
                        if (pts.Count >= 3)
                        {
                            if (p.PlateOrientation == SteelPlateOrientation.Vertical)
                            {
                                double halfT = th * 0.5;
                                for (int i = 0; i < pts.Count; i++)
                                {
                                    Point2d a = pts[i];
                                    Point2d b = pts[(i + 1) % pts.Count];
                                    addSeg(new Point3d(a.X, -halfT, a.Y), new Point3d(b.X, -halfT, b.Y));
                                    addSeg(new Point3d(a.X, halfT, a.Y), new Point3d(b.X, halfT, b.Y));
                                    addSeg(new Point3d(a.X, -halfT, a.Y), new Point3d(a.X, halfT, a.Y));
                                }
                            }
                            else
                            {
                                for (int i = 0; i < pts.Count; i++)
                                {
                                    Point2d a = pts[i];
                                    Point2d b = pts[(i + 1) % pts.Count];
                                    addSeg(new Point3d(a.X, a.Y, 0.0), new Point3d(b.X, b.Y, 0.0));
                                    addSeg(new Point3d(a.X, a.Y, th), new Point3d(b.X, b.Y, th));
                                    addSeg(new Point3d(a.X, a.Y, 0.0), new Point3d(a.X, a.Y, th));
                                }
                            }
                            break;
                        }
                    }

                    if (p.PlateOrientation == SteelPlateOrientation.Vertical)
                    {
                        double l = Math.Max(10.0, p.Span);
                        double vh = Math.Max(10.0, p.Height);
                        double halfT = th * 0.5;
                        Point3d[] btm = { new Point3d(0, -halfT, 0), new Point3d(l, -halfT, 0), new Point3d(l, halfT, 0), new Point3d(0, halfT, 0) };
                        Point3d[] top = { new Point3d(0, -halfT, vh), new Point3d(l, -halfT, vh), new Point3d(l, halfT, vh), new Point3d(0, halfT, vh) };
                        for (int i = 0; i < 4; i++)
                        {
                            addSeg(btm[i], btm[(i + 1) % 4]);
                            addSeg(top[i], top[(i + 1) % 4]);
                            addSeg(btm[i], top[i]);
                        }
                    }
                    else
                    {
                        double hx = Math.Max(10.0, p.Span) * 0.5;
                        double hy = Math.Max(10.0, p.Length) * 0.5;
                        Point3d[] btm = { new Point3d(-hx, -hy, 0), new Point3d(hx, -hy, 0), new Point3d(hx, hy, 0), new Point3d(-hx, hy, 0) };
                        Point3d[] top = { new Point3d(-hx, -hy, th), new Point3d(hx, -hy, th), new Point3d(hx, hy, th), new Point3d(-hx, hy, th) };
                        for (int i = 0; i < 4; i++)
                        {
                            addSeg(btm[i], btm[(i + 1) % 4]);
                            addSeg(top[i], top[(i + 1) % 4]);
                            addSeg(btm[i], top[i]);
                        }
                    }
                    break;
                }
                case ParametricStructureType.SteelColumn:
                {
                    double th = p.BaseType == ColumnBaseType.None ? 0.0 : ColumnBaseBuilder.GetEffectivePlateThickness(p);
                    double top = Math.Max(h, th + 100.0);
                    // 底部与顶部真实截面轮廓 + 中心轴线 + 4 条竖向包络棱线
                    AddProfileLoopWireframe(addSeg, colSec, new Point3d(0, 0, th), Vector3d.XAxis, Vector3d.YAxis);
                    AddProfileLoopWireframe(addSeg, colSec, new Point3d(0, 0, top), Vector3d.XAxis, Vector3d.YAxis);
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, top));
                    double hh = Math.Max(15.0, colSec.H * 0.5);
                    double hb = Math.Max(10.0, colSec.B * 0.5);
                    foreach (double sx in new[] { -hh, hh })
                    {
                        foreach (double sy in new[] { -hb, hb })
                        {
                            addSeg(new Point3d(sx, sy, th), new Point3d(sx, sy, top));
                        }
                    }

                    if (p.BaseType != ColumnBaseType.None)
                    {
                        AddColumnBaseWireframe(addSeg, Point3d.Origin, colSec, p);
                    }
                    break;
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
                    PipeSupportBuilder.BuildPreviewWireframe(addSeg, colSec, beamSec, p);
                    break;
                case ParametricStructureType.VesselSupport:
                {
                    double r = Math.Max(span * 0.5, 500.0);
                    double w = Math.Max(len, 300.0);
                    double baseW = r * 1.55;
                    addSeg(new Point3d(-baseW * 0.5, -w * 0.5, 0), new Point3d(baseW * 0.5, -w * 0.5, 0));
                    addSeg(new Point3d(baseW * 0.5, -w * 0.5, 0), new Point3d(baseW * 0.5, w * 0.5, 0));
                    addSeg(new Point3d(baseW * 0.5, w * 0.5, 0), new Point3d(-baseW * 0.5, w * 0.5, 0));
                    addSeg(new Point3d(-baseW * 0.5, w * 0.5, 0), new Point3d(-baseW * 0.5, -w * 0.5, 0));
                    double halfAngle = Math.Min(Math.Max(subH, 90.0), 150.0) * 0.5 * Math.PI / 180.0;
                    int arcSegs = 6;
                    for (int i = 0; i < arcSegs; i++)
                    {
                        double a0 = -Math.PI * 0.5 - halfAngle + (2.0 * halfAngle * i / arcSegs);
                        double a1 = -Math.PI * 0.5 - halfAngle + (2.0 * halfAngle * (i + 1) / arcSegs);
                        addSeg(new Point3d(r * Math.Cos(a0), 0, h + r * Math.Sin(a0)),
                               new Point3d(r * Math.Cos(a1), 0, h + r * Math.Sin(a1)));
                    }
                    break;
                }
                case ParametricStructureType.TowerCircularPlatform:
                {
                    double rIn = Math.Max(span * 0.5, 400.0);
                    double rOut = rIn + Math.Max(len, 700.0);
                    double sweepRad = Math.Min(360.0, Math.Max(60.0, subH)) * Math.PI / 180.0;
                    int brackets = Math.Max(3, (int)Math.Ceiling(sweepRad / (Math.PI / 4.0)) + 1);
                    double railH = 1050.0;
                    for (int i = 0; i < brackets; i++)
                    {
                        double t0 = (double)i / Math.Max(1, brackets - 1);
                        double a0 = t0 * sweepRad;
                        Point3d pIn = new Point3d(rIn * Math.Cos(a0), rIn * Math.Sin(a0), h);
                        Point3d pOut = new Point3d(rOut * Math.Cos(a0), rOut * Math.Sin(a0), h);
                        Point3d pBot = new Point3d(rIn * Math.Cos(a0), rIn * Math.Sin(a0), 0);
                        Point3d pTop = new Point3d(rOut * Math.Cos(a0), rOut * Math.Sin(a0), h + railH);
                        addSeg(pIn, pOut);
                        addSeg(pBot, pOut);
                        addSeg(pOut, pTop);
                        if (i + 1 < brackets)
                        {
                            double a1 = (double)(i + 1) / Math.Max(1, brackets - 1) * sweepRad;
                            addSeg(pIn, new Point3d(rIn * Math.Cos(a1), rIn * Math.Sin(a1), h));
                            addSeg(pOut, new Point3d(rOut * Math.Cos(a1), rOut * Math.Sin(a1), h));
                            addSeg(pTop, new Point3d(rOut * Math.Cos(a1), rOut * Math.Sin(a1), h + railH));
                        }
                    }
                    break;
                }
                case ParametricStructureType.VerticalVesselSkirt:
                {
                    double r = Math.Max(span * 0.5, 400.0);
                    double rBase = r + Math.Max(len, 180.0);
                    int segs = 12;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / segs;
                        double a1 = 2.0 * Math.PI * (i + 1) / segs;
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0),
                               new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), 0));
                        addSeg(new Point3d(rBase * Math.Cos(a0), rBase * Math.Sin(a0), 0),
                               new Point3d(rBase * Math.Cos(a1), rBase * Math.Sin(a1), 0));
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h),
                               new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), h));
                        if (i % 3 == 0)
                        {
                            addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0),
                                   new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h));
                        }
                    }
                    break;
                }
                case ParametricStructureType.PipeShoeSupport:
                {
                    double rPipe = Math.Max(span * 0.5, 100.0);
                    double shoeLen = Math.Max(len, 250.0);
                    double baseW = Math.Max(subH, rPipe * 1.4);
                    addSeg(new Point3d(-baseW * 0.5, -shoeLen * 0.5, 0), new Point3d(baseW * 0.5, -shoeLen * 0.5, 0));
                    addSeg(new Point3d(baseW * 0.5, -shoeLen * 0.5, 0), new Point3d(baseW * 0.5, shoeLen * 0.5, 0));
                    addSeg(new Point3d(baseW * 0.5, shoeLen * 0.5, 0), new Point3d(-baseW * 0.5, shoeLen * 0.5, 0));
                    addSeg(new Point3d(-baseW * 0.5, shoeLen * 0.5, 0), new Point3d(-baseW * 0.5, -shoeLen * 0.5, 0));
                    addSeg(new Point3d(0, -shoeLen * 0.5, 0), new Point3d(0, -shoeLen * 0.5, h));
                    addSeg(new Point3d(0, shoeLen * 0.5, 0), new Point3d(0, shoeLen * 0.5, h));
                    addSeg(new Point3d(0, -shoeLen * 0.5, h), new Point3d(0, shoeLen * 0.5, h));
                    break;
                }
                case ParametricStructureType.TankRoofHandrail:
                {
                    double r = Math.Max(span * 0.5, 600.0);
                    double sweepDeg = Math.Min(360.0, Math.Max(60.0, subH));
                    double sweepRad = sweepDeg * Math.PI / 180.0;
                    bool isClosed = sweepDeg >= 355.0;
                    double arcLen = r * sweepRad;
                    double effectiveMaxSpacing = Math.Min(1100.0, arcLen / (isClosed ? 4.0 : 3.0));
                    List<double> railOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, false);
                    List<double> postOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, p.SkipStartPost && !isClosed);
                    int postLimit = isClosed ? Math.Max(0, postOffsets.Count - 1) : postOffsets.Count;
                    for (int i = 0; i < postLimit; i++)
                    {
                        double a0 = arcLen > 1e-6 ? sweepRad * (postOffsets[i] / arcLen) : 0.0;
                        Point3d pBot = new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0);
                        Point3d pTop = new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h);
                        addSeg(pBot, pTop);
                    }
                    for (int i = 0; i + 1 < railOffsets.Count; i++)
                    {
                        double a0 = arcLen > 1e-6 ? sweepRad * (railOffsets[i] / arcLen) : 0.0;
                        double a1 = arcLen > 1e-6 ? sweepRad * (railOffsets[i + 1] / arcLen) : 0.0;
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h),
                               new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), h));
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h * 0.52),
                               new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), h * 0.52));
                    }
                    break;
                }
                case ParametricStructureType.SubstationGantryFrame:
                {
                    double halfLeg = Math.Max(len * 0.5, 600.0);
                    double peakH = h + Math.Max(subH, 1200.0);
                    addSeg(new Point3d(0, -halfLeg, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(0, halfLeg, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(0, 0, h), new Point3d(0, 0, peakH));
                    addSeg(new Point3d(span, -halfLeg, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(span, halfLeg, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(span, 0, h), new Point3d(span, 0, peakH));
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, h - 800), new Point3d(span, 0, h - 800));
                    break;
                }
                case ParametricStructureType.CableTrenchSupport:
                {
                    int cols = Math.Max(2, (int)Math.Ceiling(span / 1500.0) + 1);
                    double pitch = span / (cols - 1);
                    int tiers = Math.Max(2, Math.Min(6, p.BayCount));
                    for (int i = 0; i < cols; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, h));
                        for (int t = 1; t <= tiers; t++)
                        {
                            double tz = h * t / (tiers + 0.5);
                            addSeg(new Point3d(x, 0, tz), new Point3d(x, len, tz));
                        }
                    }
                    addSeg(new Point3d(0, 0, 120), new Point3d(span, 0, 120));
                    break;
                }
                case ParametricStructureType.CraneRunwayGirder:
                {
                    double walkW = Math.Max(len, 500.0);
                    addThickMemberXZ(new Point3d(0, 0, h * 0.5), new Point3d(span, 0, h * 0.5), h * 0.5);
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, walkW, h), new Point3d(span, walkW, h));
                    addSeg(new Point3d(0, 0, h), new Point3d(0, walkW, h));
                    addSeg(new Point3d(span, 0, h), new Point3d(span, walkW, h));
                    break;
                }
                case ParametricStructureType.CrossBracingFrame:
                {
                    double corbelZ = Math.Min(Math.Max(subH, h * 0.55), h - 600.0);
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.5);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.5);
                    addSeg(new Point3d(0, 0, corbelZ), new Point3d(span, 0, corbelZ));
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, 0), new Point3d(span, 0, corbelZ));
                    addSeg(new Point3d(span, 0, 0), new Point3d(0, 0, corbelZ));
                    addSeg(new Point3d(0, 0, corbelZ), new Point3d(span, 0, h));
                    addSeg(new Point3d(span, 0, corbelZ), new Point3d(0, 0, h));
                    break;
                }
                case ParametricStructureType.SubstationLightningMast:
                {
                    double halfBase = Math.Max(span * 0.5, 600.0);
                    double halfTop = Math.Max(220.0, halfBase * 0.28);
                    double rodH = Math.Max(subH, 2000.0);
                    addSeg(new Point3d(-halfBase, -halfBase, 0), new Point3d(-halfTop, -halfTop, h));
                    addSeg(new Point3d(halfBase, -halfBase, 0), new Point3d(halfTop, -halfTop, h));
                    addSeg(new Point3d(halfBase, halfBase, 0), new Point3d(halfTop, halfTop, h));
                    addSeg(new Point3d(-halfBase, halfBase, 0), new Point3d(-halfTop, halfTop, h));
                    addSeg(new Point3d(-halfTop, -halfTop, h), new Point3d(halfTop, -halfTop, h));
                    addSeg(new Point3d(halfTop, -halfTop, h), new Point3d(halfTop, halfTop, h));
                    addSeg(new Point3d(halfTop, halfTop, h), new Point3d(-halfTop, halfTop, h));
                    addSeg(new Point3d(-halfTop, halfTop, h), new Point3d(-halfTop, -halfTop, h));
                    addSeg(new Point3d(0, 0, h), new Point3d(0, 0, h + rodH));
                    break;
                }
                case ParametricStructureType.SubstationEquipmentSupport:
                {
                    addThickMemberXZ(new Point3d(0, 0, 0), new Point3d(0, 0, h), colSec.H * 0.45);
                    addThickMemberXZ(new Point3d(span, 0, 0), new Point3d(span, 0, h), colSec.H * 0.45);
                    addSeg(new Point3d(-120, 0, h), new Point3d(span + 120, 0, h));
                    addSeg(new Point3d(0, 0, h * 0.52), new Point3d(span, 0, h * 0.52));
                    addSeg(new Point3d(0, 0, 0), new Point3d(span, 0, h * 0.52));
                    addSeg(new Point3d(span, 0, 0), new Point3d(0, 0, h * 0.52));
                    break;
                }
                case ParametricStructureType.SubstationBusbarBridge:
                {
                    int frames = Math.Max(2, p.BayCount > 1 ? p.BayCount + 1 : (int)Math.Ceiling(span / 4500.0) + 1);
                    double pitch = span / (frames - 1);
                    double halfW = Math.Max(len * 0.5, 900.0);
                    double insZ = h + Math.Max(subH * 0.45, 350.0);
                    for (int i = 0; i < frames; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, -halfW, 0), new Point3d(x, -halfW * 0.85, h));
                        addSeg(new Point3d(x, halfW, 0), new Point3d(x, halfW * 0.85, h));
                        addSeg(new Point3d(x, -halfW * 0.9, h), new Point3d(x, halfW * 0.9, h));
                    }
                    double phaseOff = halfW * 0.65;
                    addSeg(new Point3d(0, -phaseOff, insZ), new Point3d(span, -phaseOff, insZ));
                    addSeg(new Point3d(0, 0, insZ), new Point3d(span, 0, insZ));
                    addSeg(new Point3d(0, phaseOff, insZ), new Point3d(span, phaseOff, insZ));
                    break;
                }
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                {
                    int bays = Math.Max(2, p.BayCount);
                    double pitch = span / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        addThickMemberXZ(new Point3d(x, 0, 0), new Point3d(x, 0, h), colSec.H * 0.45);
                    }
                    int tiers = Math.Max(2, (int)Math.Round(h / Math.Max(subH, 1200.0)));
                    for (int t = 1; t <= tiers; t++)
                    {
                        double z = h * t / tiers;
                        addSeg(new Point3d(0, 0, z), new Point3d(span, 0, z));
                    }
                    break;
                }
                case ParametricStructureType.SubstationGISPlatform:
                {
                    int bays = Math.Max(2, p.BayCount);
                    double pitch = span / bays;
                    double railH = h + Math.Max(subH, 1050.0);
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, railH));
                        addSeg(new Point3d(x, len, 0), new Point3d(x, len, railH));
                        addSeg(new Point3d(x, 0, h), new Point3d(x, len, h));
                    }
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, 0, railH), new Point3d(span, 0, railH));
                    addSeg(new Point3d(0, len, railH), new Point3d(span, len, railH));
                    break;
                }
                case ParametricStructureType.SubstationTransformerGantry:
                {
                    double cw = Math.Max(len * 0.5, 450.0);
                    double peakH = h + Math.Max(subH, 1800.0);
                    foreach (double x in new[] { 0.0, span })
                    {
                        addSeg(new Point3d(x - cw, -cw, 0), new Point3d(x - cw, -cw, h));
                        addSeg(new Point3d(x + cw, -cw, 0), new Point3d(x + cw, -cw, h));
                        addSeg(new Point3d(x + cw, cw, 0), new Point3d(x + cw, cw, h));
                        addSeg(new Point3d(x - cw, cw, 0), new Point3d(x - cw, cw, h));
                        addSeg(new Point3d(x, 0, h), new Point3d(x, 0, peakH));
                    }
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, h + 900), new Point3d(span, 0, h + 900));
                    break;
                }
                case ParametricStructureType.SubstationCapacitorRack:
                {
                    int tiers = Math.Max(2, Math.Min(4, p.BayCount));
                    double z0 = Math.Max(600.0, Math.Min(subH, h * 0.4));
                    foreach (double x in new[] { 0.0, span * 0.5, span })
                    {
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, h));
                        addSeg(new Point3d(x, len, 0), new Point3d(x, len, h));
                    }
                    for (int t = 0; t < tiers; t++)
                    {
                        double z = z0 + (h - z0) * t / Math.Max(1, tiers - 1);
                        addSeg(new Point3d(0, 0, z), new Point3d(span, 0, z));
                        addSeg(new Point3d(0, len, z), new Point3d(span, len, z));
                        addSeg(new Point3d(0, 0, z), new Point3d(0, len, z));
                        addSeg(new Point3d(span, 0, z), new Point3d(span, len, z));
                    }
                    break;
                }
                case ParametricStructureType.SubstationCableBridge:
                {
                    int cols = Math.Max(2, (int)Math.Ceiling(span / 4500.0) + 1);
                    double pitch = span / (cols - 1);
                    double halfW = Math.Max(len * 0.5, 450.0);
                    int tiers = Math.Max(1, Math.Min(3, p.BayCount));
                    double tierStep = Math.Max(300.0, Math.Min(subH, 600.0));
                    for (int i = 0; i < cols; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, h));
                        for (int t = 0; t < tiers; t++)
                        {
                            double z = h - t * tierStep;
                            addSeg(new Point3d(x, -halfW, z), new Point3d(x, halfW, z));
                        }
                    }
                    addSeg(new Point3d(0, -halfW, h), new Point3d(span, -halfW, h));
                    addSeg(new Point3d(0, halfW, h), new Point3d(span, halfW, h));
                    break;
                }
                case ParametricStructureType.GableEndWindColumnFrame:
                {
                    int bays = Math.Max(2, p.BayCount);
                    double eaveH = Math.Max(2400.0, h);
                    double roofRise = Math.Max(200.0, subH);
                    double ridgeZ = eaveH + roofRise;
                    // 两侧坡山墙屋面梁
                    addThickMemberXZ(new Point3d(0, 0, eaveH), new Point3d(span * 0.5, 0, ridgeZ), beamSec.H * 0.45);
                    addThickMemberXZ(new Point3d(span * 0.5, 0, ridgeZ), new Point3d(span, 0, eaveH), beamSec.H * 0.45);
                    // 边柱与中间抗风柱均延伸至坡屋面梁下
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = span * i / bays;
                        double frac = 1.0 - Math.Abs(2.0 * i / bays - 1.0);
                        double colH = eaveH + roofRise * frac;
                        addThickMemberXZ(new Point3d(x, 0, 0), new Point3d(x, 0, colH), colSec.H * 0.45);
                    }
                    // 水平抗风墙梁（檐口高度以下均匀布置）
                    int tiers = Math.Max(2, Math.Min(4, (int)Math.Floor(eaveH / 2200.0)));
                    for (int t = 1; t <= tiers; t++)
                    {
                        double z = eaveH * t / (tiers + 1);
                        addSeg(new Point3d(0, 0, z), new Point3d(span, 0, z));
                    }
                    break;
                }
                case ParametricStructureType.MezzanineCompositeFrame:
                {
                    int baysX = Math.Max(2, Math.Min(5, p.BayCount));
                    int baysY = Math.Max(1, Math.Min(3, (int)Math.Round(len / 4000.0)));
                    for (int ix = 0; ix <= baysX; ix++)
                    {
                        double x = span * ix / baysX;
                        for (int iy = 0; iy <= baysY; iy++)
                        {
                            double y = len * iy / baysY;
                            addSeg(new Point3d(x, y, 0), new Point3d(x, y, h));
                        }
                        addSeg(new Point3d(x, 0, h), new Point3d(x, len, h));
                    }
                    for (int iy = 0; iy <= baysY; iy++)
                    {
                        double y = len * iy / baysY;
                        addSeg(new Point3d(0, y, h), new Point3d(span, y, h));
                    }
                    break;
                }
                case ParametricStructureType.CrossoverStairBridge:
                {
                    double run = Math.Max(1200.0, h * 1.1);
                    double platLen = Math.Max(1200.0, span - 2.0 * run);
                    double x1 = run, x2 = run + platLen;
                    foreach (double y in new[] { 0.0, len })
                    {
                        addSeg(new Point3d(0, y, 0), new Point3d(x1, y, h));
                        addSeg(new Point3d(x1, y, h), new Point3d(x2, y, h));
                        addSeg(new Point3d(x2, y, h), new Point3d(x2 + run, y, 0));
                    }
                    addSeg(new Point3d(x1, 0, 0), new Point3d(x1, 0, h));
                    addSeg(new Point3d(x1, len, 0), new Point3d(x1, len, h));
                    addSeg(new Point3d(x2, 0, 0), new Point3d(x2, 0, h));
                    addSeg(new Point3d(x2, len, 0), new Point3d(x2, len, h));
                    break;
                }
                case ParametricStructureType.CantileverInspectionPlatform:
                {
                    double railZ = h + Math.Max(subH, 1100.0);
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, railZ));
                    addSeg(new Point3d(span, 0, 0), new Point3d(span, 0, railZ));
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, 0, h), new Point3d(0, len, h));
                    addSeg(new Point3d(span, 0, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, 0, h - len * 0.8), new Point3d(0, len, h));
                    addSeg(new Point3d(span, 0, h - len * 0.8), new Point3d(span, len, h));
                    addSeg(new Point3d(0, len, railZ), new Point3d(span, len, railZ));
                    addSeg(new Point3d(0, 0, railZ), new Point3d(0, len, railZ));
                    addSeg(new Point3d(span, 0, railZ), new Point3d(span, len, railZ));
                    break;
                }
                case ParametricStructureType.HeatExchangerRackFrame:
                {
                    double z1 = Math.Max(1400.0, subH);
                    foreach (double x in new[] { 0.0, span })
                    {
                        foreach (double y in new[] { 0.0, len })
                            addSeg(new Point3d(x, y, 0), new Point3d(x, y, h));
                        addSeg(new Point3d(x, 0, z1), new Point3d(x, len, z1));
                        addSeg(new Point3d(x, 0, h), new Point3d(x, len, h));
                    }
                    foreach (double y in new[] { 0.0, len })
                    {
                        addSeg(new Point3d(0, y, z1), new Point3d(span, y, z1));
                        addSeg(new Point3d(0, y, h), new Point3d(span, y, h));
                    }
                    addSeg(new Point3d(-1200, len * 0.5, h + 900), new Point3d(span + 600, len * 0.5, h + 900));
                    break;
                }
                case ParametricStructureType.FlareStackGuyedTower:
                {
                    double halfB = Math.Max(span * 0.5, 900.0);
                    double halfT = Math.Max(500.0, halfB * 0.65);
                    addSeg(new Point3d(-halfB, -halfB, 0), new Point3d(-halfT, -halfT, h));
                    addSeg(new Point3d(halfB, -halfB, 0), new Point3d(halfT, -halfT, h));
                    addSeg(new Point3d(halfB, halfB, 0), new Point3d(halfT, halfT, h));
                    addSeg(new Point3d(-halfB, halfB, 0), new Point3d(-halfT, halfT, h));
                    addSeg(new Point3d(-halfT, -halfT, h), new Point3d(halfT, -halfT, h));
                    addSeg(new Point3d(halfT, -halfT, h), new Point3d(halfT, halfT, h));
                    addSeg(new Point3d(halfT, halfT, h), new Point3d(-halfT, halfT, h));
                    addSeg(new Point3d(-halfT, halfT, h), new Point3d(-halfT, -halfT, h));
                    break;
                }
                case ParametricStructureType.ConveyorGalleryTruss:
                {
                    double th = Math.Max(subH, 2400.0);
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, 0, h + th), new Point3d(span, 0, h + th));
                    addSeg(new Point3d(0, len, h + th), new Point3d(span, len, h + th));
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(0, len, 0), new Point3d(0, len, h));
                    addSeg(new Point3d(span, 0, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(span, len, 0), new Point3d(span, len, h));
                    break;
                }
                case ParametricStructureType.SpaceBarrelVaultTruss:
                {
                    int segs = 8;
                    double archR = Math.Max(subH, span * 0.22);
                    foreach (double xCol in new[] { 0.0, span })
                    {
                        addSeg(new Point3d(xCol, 0, 0), new Point3d(xCol, 0, h));
                        addSeg(new Point3d(xCol, len, 0), new Point3d(xCol, len, h));
                        addSeg(new Point3d(xCol, len * 0.5, 0), new Point3d(xCol, len * 0.5, h));
                    }
                    for (int i = 0; i < segs; i++)
                    {
                        double x0 = span * i / segs, x1 = span * (i + 1) / segs;
                        double z0 = h + Math.Sin(Math.PI * i / segs) * archR;
                        double z1 = h + Math.Sin(Math.PI * (i + 1) / segs) * archR;
                        addSeg(new Point3d(x0, 0, z0), new Point3d(x1, 0, z1));
                        addSeg(new Point3d(x0, len * 0.5, z0), new Point3d(x1, len * 0.5, z1));
                        addSeg(new Point3d(x0, len, z0), new Point3d(x1, len, z1));
                        addSeg(new Point3d(x0, 0, z0), new Point3d(x0, len, z0));
                    }
                    addSeg(new Point3d(span, 0, h), new Point3d(span, len, h));
                    break;
                }
                case ParametricStructureType.SubstationSwitchyardAssembly:
                {
                    foreach (double yRow in new[] { 0.0, len })
                    {
                        addSeg(new Point3d(0, yRow, 0), new Point3d(0, yRow, h));
                        addSeg(new Point3d(span, yRow, 0), new Point3d(span, yRow, h));
                        addSeg(new Point3d(0, yRow, h), new Point3d(span, yRow, h));
                    }
                    addSeg(new Point3d(0, len * 0.5, subH), new Point3d(span, len * 0.5, subH));
                    break;
                }
                case ParametricStructureType.IndustrialCorridorAssembly:
                {
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(span, 0, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, 0), new Point3d(0, len, h));
                    addSeg(new Point3d(span, len, 0), new Point3d(span, len, h));
                    addSeg(new Point3d(0, 0, h), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, len, h), new Point3d(span, len, h));
                    addSeg(new Point3d(0, -1100, subH), new Point3d(span, -1100, subH));
                    break;
                }
                // ---- 区域组合构件单线快速预览 ----
                case ParametricStructureType.PlatformAssembly:
                {
                    double pSpan = Math.Max(span, 1800.0);
                    double pLen = Math.Max(len, 1500.0);
                    double pH = Math.Max(h, 1200.0);
                    double rH = Math.Max(subH, 1050.0);
                    int rawBays = Math.Max(2, p.BayCount);
                    int bx = Math.Max(1, Math.Min(Math.Min(6, rawBays), Math.Max(1, (int)Math.Floor(pSpan / 2200.0))));
                    int by = Math.Max(1, Math.Min(Math.Min(4, Math.Max(1, rawBays - 1)), Math.Max(1, (int)Math.Floor(pLen / 2200.0))));
                    for (int ix = 0; ix <= bx; ix++)
                        for (int iy = 0; iy <= by; iy++)
                            addSeg(new Point3d(pSpan * ix / bx, pLen * iy / by, 0), new Point3d(pSpan * ix / bx, pLen * iy / by, pH));
                    for (int iy = 0; iy <= by; iy++)
                        addSeg(new Point3d(0, pLen * iy / by, pH), new Point3d(pSpan, pLen * iy / by, pH));
                    for (int ix = 0; ix <= bx; ix++)
                        addSeg(new Point3d(pSpan * ix / bx, 0, pH), new Point3d(pSpan * ix / bx, pLen, pH));
                    // 顶部护栏框
                    double topZ = pH + rH;
                    addSeg(new Point3d(0, 0, topZ), new Point3d(pSpan, 0, topZ));
                    addSeg(new Point3d(0, 0, topZ), new Point3d(0, pLen, topZ));
                    addSeg(new Point3d(pSpan, 0, topZ), new Point3d(pSpan, pLen, topZ));
                    double sw = Math.Min(900.0, Math.Max(700.0, pSpan * 0.35));
                    double sx0 = pSpan * 0.5 - sw * 0.5, sx1 = pSpan * 0.5 + sw * 0.5;
                    addSeg(new Point3d(0, pLen, topZ), new Point3d(sx0, pLen, topZ));
                    addSeg(new Point3d(sx1, pLen, topZ), new Point3d(pSpan, pLen, topZ));
                    // 附属斜梯单线
                    double runY = Math.Max(1200.0, pH);
                    addSeg(new Point3d(sx0, pLen + runY, 0), new Point3d(sx0, pLen, pH));
                    addSeg(new Point3d(sx1, pLen + runY, 0), new Point3d(sx1, pLen, pH));
                    addSeg(new Point3d(sx0, pLen + runY, 0), new Point3d(sx1, pLen + runY, 0));
                    break;
                }
                case ParametricStructureType.ColumnRowAssembly:
                {
                    int cnt = Math.Max(2, Math.Min(30, Math.Max(2, p.BayCount)));
                    double sp = len > span * 1.5 ? len / (cnt - 1) : Math.Max(span, 1500.0);
                    double cH = Math.Max(h, 2500.0);
                    double cZ = subH > 600.0 && subH < cH - 600.0 ? subH : cH * 0.65;
                    double totX = (cnt - 1) * sp;
                    for (int i = 0; i < cnt; i++)
                    {
                        double x = i * sp;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, cH));
                        if (i < cnt - 1 && i % 2 == 0)
                        {
                            addSeg(new Point3d(x, 0, 150), new Point3d(x + sp, 0, cZ - 150));
                            addSeg(new Point3d(x + sp, 0, 150), new Point3d(x, 0, cZ - 150));
                        }
                    }
                    addSeg(new Point3d(0, 0, cH), new Point3d(totX, 0, cH));
                    addSeg(new Point3d(0, 350, cZ), new Point3d(totX, 350, cZ));
                    break;
                }
                case ParametricStructureType.PipeRackAssembly:
                {
                    int bays = Math.Max(1, Math.Min(20, Math.Max(2, p.BayCount)));
                    double rw = Math.Max(span, 400.0);
                    double pitch = Math.Max(1800.0, len > 1500.0 ? len / bays : 4000.0);
                    double topH = Math.Max(h, 2400.0);
                    double gap = subH > 800.0 && subH < topH * 0.75 ? subH : topH * 0.42;
                    int tiers = Math.Max(2, Math.Min(4, (int)Math.Floor((topH - 1200.0) / gap) + 1));
                    double totX = bays * pitch;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, topH));
                        addSeg(new Point3d(x, rw, 0), new Point3d(x, rw, topH));
                        for (int t = 0; t < tiers; t++)
                        {
                            double z = topH - t * gap;
                            if (z >= 1200.0) addSeg(new Point3d(x, 0, z), new Point3d(x, rw, z));
                        }
                    }
                    for (int t = 0; t < tiers; t++)
                    {
                        double z = topH - t * gap;
                        if (z < 1200.0) break;
                        addSeg(new Point3d(0, 0, z), new Point3d(totX, 0, z));
                        addSeg(new Point3d(0, rw, z), new Point3d(totX, rw, z));
                    }
                    break;
                }
                case ParametricStructureType.StairAssembly:
                {
                    double runL = Math.Max(span, 1200.0);
                    double w = Math.Max(len, 700.0);
                    double rH = Math.Max(h, 800.0);
                    double railH = Math.Max(subH, 1000.0);
                    if (p.StairLayout == StairLayoutMode.SingleFlightMidLanding)
                    {
                        double fRun = Math.Max(runL * 0.5, 1400.0);
                        double hw = Math.Max(w, 800.0) * 0.5;
                        double pD = Math.Max(w, 1100.0);
                        double midH = Math.Max(rH, 2000.0) * 0.5;
                        double totH = midH * 2.0;
                        double py0 = fRun, py1 = fRun + pD, y2End = py1 + fRun;
                        addSeg(new Point3d(-hw, 0, 0), new Point3d(-hw, fRun, midH));
                        addSeg(new Point3d(hw, 0, 0), new Point3d(hw, fRun, midH));
                        addSeg(new Point3d(-hw, py1, midH), new Point3d(-hw, y2End, totH));
                        addSeg(new Point3d(hw, py1, midH), new Point3d(hw, y2End, totH));
                        addSeg(new Point3d(-hw, py0, 0), new Point3d(-hw, py0, midH));
                        addSeg(new Point3d(hw, py0, 0), new Point3d(hw, py0, midH));
                        addSeg(new Point3d(-hw, py1, 0), new Point3d(-hw, py1, midH));
                        addSeg(new Point3d(hw, py1, 0), new Point3d(hw, py1, midH));
                        addSeg(new Point3d(-hw, py0, midH), new Point3d(hw, py0, midH));
                        addSeg(new Point3d(-hw, py1, midH), new Point3d(hw, py1, midH));
                        addSeg(new Point3d(-hw, py0, midH), new Point3d(-hw, py1, midH));
                        addSeg(new Point3d(hw, py0, midH), new Point3d(hw, py1, midH));
                    }
                    else if (p.StairLayout == StairLayoutMode.DoubleFlightParallel)
                    {
                        double fRun = Math.Max(runL, 1500.0);
                        double fW = Math.Max(w, 800.0);
                        double gap = p.StairWellGap > 10.0 ? Math.Min(1200.0, p.StairWellGap) : Math.Max(150.0, Math.Min(300.0, fW * 0.18));
                        double totW = fW * 2.0 + gap;
                        double midH = Math.Max(rH, 1600.0) * 0.5;
                        double totH = midH * 2.0;
                        double pD = Math.Max(fW + 100.0, 1200.0);
                        double py0 = fRun, py1 = fRun + pD;
                        double x2L = fW + gap, x2R = totW;
                        double mx(double x) => p.StairTurnLeft ? (fW - x) : x;
                        addSeg(new Point3d(mx(0), 0, 0), new Point3d(mx(0), fRun, midH));
                        addSeg(new Point3d(mx(fW), 0, 0), new Point3d(mx(fW), fRun, midH));
                        addSeg(new Point3d(mx(x2L), fRun, midH), new Point3d(mx(x2L), 0, totH));
                        addSeg(new Point3d(mx(x2R), fRun, midH), new Point3d(mx(x2R), 0, totH));
                        addSeg(new Point3d(mx(0), py0, 0), new Point3d(mx(0), py0, midH));
                        addSeg(new Point3d(mx(totW), py0, 0), new Point3d(mx(totW), py0, midH));
                        addSeg(new Point3d(mx(0), py1, 0), new Point3d(mx(0), py1, midH));
                        addSeg(new Point3d(mx(totW), py1, 0), new Point3d(mx(totW), py1, midH));
                        addSeg(new Point3d(mx(0), py0, midH), new Point3d(mx(totW), py0, midH));
                        addSeg(new Point3d(mx(0), py1, midH), new Point3d(mx(totW), py1, midH));
                        addSeg(new Point3d(mx(0), py0, midH), new Point3d(mx(0), py1, midH));
                        addSeg(new Point3d(mx(totW), py0, midH), new Point3d(mx(totW), py1, midH));
                    }
                    else if (p.StairLayout == StairLayoutMode.DoubleFlightLTurn)
                    {
                        double fRun = Math.Max(runL, 1500.0);
                        double fW = Math.Max(w, 800.0);
                        double pSz = Math.Max(fW + 100.0, 1200.0);
                        double midH = Math.Max(rH, 1600.0) * 0.5;
                        double totH = midH * 2.0;
                        double py0 = fRun, py1 = fRun + pSz;
                        double mx(double x) => p.StairTurnLeft ? (fW - x) : x;
                        addSeg(new Point3d(mx(0), 0, 0), new Point3d(mx(0), fRun, midH));
                        addSeg(new Point3d(mx(fW), 0, 0), new Point3d(mx(fW), fRun, midH));
                        addSeg(new Point3d(mx(pSz), py0, midH), new Point3d(mx(pSz + fRun), py0, totH));
                        addSeg(new Point3d(mx(pSz), py0 + fW, midH), new Point3d(mx(pSz + fRun), py0 + fW, totH));
                        addSeg(new Point3d(mx(0), py0, 0), new Point3d(mx(0), py0, midH));
                        addSeg(new Point3d(mx(pSz), py0, 0), new Point3d(mx(pSz), py0, midH));
                        addSeg(new Point3d(mx(0), py1, 0), new Point3d(mx(0), py1, midH));
                        addSeg(new Point3d(mx(pSz), py1, 0), new Point3d(mx(pSz), py1, midH));
                        addSeg(new Point3d(mx(0), py0, midH), new Point3d(mx(pSz), py0, midH));
                        addSeg(new Point3d(mx(0), py1, midH), new Point3d(mx(pSz), py1, midH));
                        addSeg(new Point3d(mx(0), py0, midH), new Point3d(mx(0), py1, midH));
                        addSeg(new Point3d(mx(pSz), py0, midH), new Point3d(mx(pSz), py1, midH));
                    }
                    else
                    {
                        double hw = w * 0.5;
                        double pDepth = Math.Max(w, 1000.0);
                        addSeg(new Point3d(-hw, 0, 0), new Point3d(-hw, runL, rH));
                        addSeg(new Point3d(hw, 0, 0), new Point3d(hw, runL, rH));
                        addSeg(new Point3d(-hw, 0, railH), new Point3d(-hw, runL, rH + railH));
                        addSeg(new Point3d(hw, 0, railH), new Point3d(hw, runL, rH + railH));
                        // 顶部休息平台 + 4 根落地柱
                        double y0 = runL, y1 = runL + pDepth;
                        addSeg(new Point3d(-hw, y0, 0), new Point3d(-hw, y0, rH));
                        addSeg(new Point3d(hw, y0, 0), new Point3d(hw, y0, rH));
                        addSeg(new Point3d(-hw, y1, 0), new Point3d(-hw, y1, rH));
                        addSeg(new Point3d(hw, y1, 0), new Point3d(hw, y1, rH));
                        addSeg(new Point3d(-hw, y0, rH), new Point3d(hw, y0, rH));
                        addSeg(new Point3d(-hw, y1, rH), new Point3d(hw, y1, rH));
                        addSeg(new Point3d(-hw, y0, rH), new Point3d(-hw, y1, rH));
                        addSeg(new Point3d(hw, y0, rH), new Point3d(hw, y1, rH));
                    }
                    break;
                }
                case ParametricStructureType.PortalHallAssembly:
                {
                    double sW = Math.Max(span, 6000.0);
                    int bays = Math.Max(2, Math.Min(16, Math.Max(2, p.BayCount)));
                    double totY = Math.Max(len, bays * 4000.0);
                    double pitch = totY / bays;
                    double eH = Math.Max(h, 3600.0);
                    double rZ = eH + Math.Max(subH, sW * 0.06);
                    for (int i = 0; i <= bays; i++)
                    {
                        double y = i * pitch;
                        addSeg(new Point3d(0, y, 0), new Point3d(0, y, eH));
                        addSeg(new Point3d(sW, y, 0), new Point3d(sW, y, eH));
                        addSeg(new Point3d(0, y, eH), new Point3d(sW * 0.5, y, rZ));
                        addSeg(new Point3d(sW, y, eH), new Point3d(sW * 0.5, y, rZ));
                    }
                    addSeg(new Point3d(0, 0, eH), new Point3d(0, totY, eH));
                    addSeg(new Point3d(sW, 0, eH), new Point3d(sW, totY, eH));
                    addSeg(new Point3d(sW * 0.5, 0, rZ), new Point3d(sW * 0.5, totY, rZ));
                    break;
                }
                case ParametricStructureType.WalkwayBridgeAssembly:
                {
                    double totX = Math.Max(span, 4000.0);
                    double w = Math.Max(len, 1000.0);
                    double dH = Math.Max(h, 2000.0);
                    double rH = Math.Max(subH, 1050.0);
                    int bays = Math.Max(2, Math.Min(12, Math.Max(2, p.BayCount)));
                    double pitch = totX / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, dH));
                        addSeg(new Point3d(x, w, 0), new Point3d(x, w, dH));
                        addSeg(new Point3d(x, 0, dH), new Point3d(x, w, dH));
                    }
                    addSeg(new Point3d(0, 0, dH), new Point3d(totX, 0, dH));
                    addSeg(new Point3d(0, w, dH), new Point3d(totX, w, dH));
                    addSeg(new Point3d(0, 0, dH + rH), new Point3d(totX, 0, dH + rH));
                    addSeg(new Point3d(0, w, dH + rH), new Point3d(totX, w, dH + rH));
                    break;
                }
                case ParametricStructureType.EquipmentFrameAssembly:
                {
                    double fSpan = Math.Max(span, 3000.0);
                    double fLen = Math.Max(len, 2400.0);
                    double totH = Math.Max(h, 3600.0);
                    double tierH = subH > 1500.0 && subH < totH * 0.75 ? subH : totH * 0.5;
                    int floors = Math.Max(2, Math.Min(5, (int)Math.Round(totH / tierH)));
                    int bx = Math.Max(1, Math.Min(4, Math.Min(Math.Max(2, p.BayCount), Math.Max(1, (int)Math.Floor(fSpan / 2500.0)))));
                    int by = Math.Max(1, Math.Min(3, Math.Max(1, (int)Math.Floor(fLen / 2500.0))));
                    for (int ix = 0; ix <= bx; ix++)
                        for (int iy = 0; iy <= by; iy++)
                            addSeg(new Point3d(fSpan * ix / bx, fLen * iy / by, 0), new Point3d(fSpan * ix / bx, fLen * iy / by, totH));
                    for (int f = 1; f <= floors; f++)
                    {
                        double z = totH * f / floors;
                        for (int iy = 0; iy <= by; iy++)
                            addSeg(new Point3d(0, fLen * iy / by, z), new Point3d(fSpan, fLen * iy / by, z));
                        for (int ix = 0; ix <= bx; ix++)
                            addSeg(new Point3d(fSpan * ix / bx, 0, z), new Point3d(fSpan * ix / bx, fLen, z));
                    }
                    break;
                }
                case ParametricStructureType.CanopyAssembly:
                {
                    double totX = Math.Max(span, 3000.0);
                    double cW = Math.Max(len, 1800.0);
                    double eH = Math.Max(h, 2600.0);
                    double rise = Math.Max(subH, 250.0);
                    int bays = Math.Max(2, Math.Min(12, Math.Max(2, p.BayCount)));
                    double pitch = totX / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, eH));
                        addSeg(new Point3d(x, 0, eH), new Point3d(x, cW, eH + rise));
                    }
                    addSeg(new Point3d(0, 0, eH), new Point3d(totX, 0, eH));
                    addSeg(new Point3d(0, cW, eH + rise), new Point3d(totX, cW, eH + rise));
                    break;
                }
                default:
                {
                    int beforeCount = lines.Count;
                    AddSkeletonPreviewWireframe(p, addSeg, colSec, beamSec);
                    if (lines.Count == beforeCount && IsRound3ExtendedComponent(p.StructureType))
                        AddRound3ExtendedWireframe(p, addSeg, span, len, h, subH);
                    break;
                }
            }

            return lines;
        }

        /// <summary>
        /// 消费统一三维预览骨架（StructureSkeletonBuilder），在 Jig 拖拽/预览中输出中心线、截面双线轮廓与板边轮廓。
        /// 仅用于 BuildFastPreviewWireframeLines 的未手写细部类型（钢桥、特种门架、网架、化工构架、扩展管托等），
        /// 做到“弹窗所见 = Jig 所拖 = 落地三维”。
        /// </summary>
        private static void AddSkeletonPreviewWireframe(
            SteelStructureParams p,
            Action<Point3d, Point3d> addSeg,
            SectionProfile colSec,
            SectionProfile beamSec)
        {
            if (p == null || addSeg == null) return;

            SectionProfile braceSec = SectionCatalogService.GetByName(p.BraceSection);
            var input = new SkeletonInput
            {
                StructureType = p.StructureType,
                Span = p.Span,
                Length = p.Length,
                Height = p.Height,
                SubHeight = p.SubHeight,
                BayCount = p.BayCount,
                ColumnSection = p.ColumnSection,
                BeamSection = p.BeamSection,
                BraceSection = p.BraceSection,
                ColH = colSec != null && colSec.H > 1.0 ? colSec.H : 200.0,
                ColB = colSec != null && colSec.B > 1.0 ? colSec.B : 200.0,
                BeamH = beamSec != null && beamSec.H > 1.0 ? beamSec.H : 250.0,
                BeamB = beamSec != null && beamSec.B > 1.0 ? beamSec.B : 125.0,
                BraceH = braceSec != null && braceSec.H > 1.0 ? braceSec.H : 100.0,
                BraceB = braceSec != null && braceSec.B > 1.0 ? braceSec.B : 100.0,
                PipeNominalDia = p.PipeNominalDia,
                PlateThickness = p.PlateThickness
            };

            StructureSkeleton skeleton = StructureSkeletonBuilder.BuildStructureSkeleton(input);
            if (skeleton == null) return;

            if (skeleton.Members != null)
            {
                for (int i = 0; i < skeleton.Members.Count; i++)
                {
                    SkeletonMember m = skeleton.Members[i];
                    if (m == null || !m.Start.IsFinite() || !m.End.IsFinite()) continue;

                    Point3d p0 = new Point3d(m.Start.X, m.Start.Y, m.Start.Z);
                    Point3d p1 = new Point3d(m.End.X, m.End.Y, m.End.Z);
                    addSeg(p0, p1);

                    bool drawDoubleOutline =
                        m.Role == SkeletonMemberRole.Column ||
                        m.Role == SkeletonMemberRole.MainBeam ||
                        m.Role == SkeletonMemberRole.SecondaryBeam ||
                        m.Role == SkeletonMemberRole.Chord;

                    if (drawDoubleOutline && m.SectionHeightMm >= 60.0 && SkeletonPoint3.Distance(m.Start, m.End) >= 150.0)
                    {
                        SkeletonPoint3 hDir, wDir;
                        SkeletonPoint3.ComputeMemberFrame(m.Start, m.End, m.UpHint, out hDir, out wDir);
                        double halfH = m.SectionHeightMm * 0.5;
                        Vector3d off = new Vector3d(hDir.X * halfH, hDir.Y * halfH, hDir.Z * halfH);
                        addSeg(p0 + off, p1 + off);
                        addSeg(p0 - off, p1 - off);
                    }
                }
            }

            if (skeleton.Plates != null)
            {
                for (int i = 0; i < skeleton.Plates.Count; i++)
                {
                    SkeletonPlate plate = skeleton.Plates[i];
                    if (plate == null || plate.Vertices == null || plate.Vertices.Count < 3) continue;
                    int cnt = plate.Vertices.Count;
                    for (int j = 0; j < cnt; j++)
                    {
                        SkeletonPoint3 a = plate.Vertices[j];
                        SkeletonPoint3 b = plate.Vertices[(j + 1) % cnt];
                        if (!a.IsFinite() || !b.IsFinite()) continue;
                        addSeg(new Point3d(a.X, a.Y, a.Z), new Point3d(b.X, b.Y, b.Z));
                    }
                }
            }
        }

        /// <summary>
        /// 将真实截面 2D 轮廓环映射到局部三维平面 (origin, axisX, axisY) 并写入预览线段集合。
        /// </summary>
        private static void AddProfileLoopWireframe(
            Action<Point3d, Point3d> addSeg,
            SectionProfile sec,
            Point3d origin,
            Vector3d axisX,
            Vector3d axisY)
        {
            if (addSeg == null || sec == null) return;
            var loops = SectionSolidBuilder.GetProfilePreviewLoops(sec);
            foreach (var loop in loops)
            {
                if (loop == null || loop.Count < 3) continue;
                for (int i = 0; i < loop.Count; i++)
                {
                    Point2d a = loop[i];
                    Point2d b = loop[(i + 1) % loop.Count];
                    Point3d pa = origin + axisX * a.X + axisY * a.Y;
                    Point3d pb = origin + axisX * b.X + axisY * b.Y;
                    addSeg(pa, pb);
                }
            }
        }

        /// <summary>
        /// 绘制按柱脚类型差异化的三维线框预览（底板 / 地脚螺栓 / 四面加劲肋 / 靴座 / 混凝土基础墩）。
        /// </summary>
        private static void AddColumnBaseWireframe(
            Action<Point3d, Point3d> addSeg,
            Point3d basePt,
            SectionProfile colSec,
            SteelStructureParams p)
        {
            if (addSeg == null || colSec == null || p == null || p.BaseType == ColumnBaseType.None) return;

            double th = ColumnBaseBuilder.GetEffectivePlateThickness(p);
            double margin = ColumnBaseBuilder.GetEffectiveMargin(p);
            double sizeX = Math.Max(colSec.H + margin * 2.0, 200.0);
            double sizeY = Math.Max(colSec.B + margin * 2.0, 200.0);
            double mx = sizeX * 0.5;
            double my = sizeY * 0.5;

            void addBoxWire(Point3d c, double hx, double hy, double z0, double z1)
            {
                addSeg(c + new Vector3d(-hx, -hy, z0), c + new Vector3d(hx, -hy, z0));
                addSeg(c + new Vector3d(hx, -hy, z0), c + new Vector3d(hx, hy, z0));
                addSeg(c + new Vector3d(hx, hy, z0), c + new Vector3d(-hx, hy, z0));
                addSeg(c + new Vector3d(-hx, hy, z0), c + new Vector3d(-hx, -hy, z0));

                addSeg(c + new Vector3d(-hx, -hy, z1), c + new Vector3d(hx, -hy, z1));
                addSeg(c + new Vector3d(hx, -hy, z1), c + new Vector3d(hx, hy, z1));
                addSeg(c + new Vector3d(hx, hy, z1), c + new Vector3d(-hx, hy, z1));
                addSeg(c + new Vector3d(-hx, hy, z1), c + new Vector3d(-hx, -hy, z1));

                addSeg(c + new Vector3d(-hx, -hy, z0), c + new Vector3d(-hx, -hy, z1));
                addSeg(c + new Vector3d(hx, -hy, z0), c + new Vector3d(hx, -hy, z1));
                addSeg(c + new Vector3d(hx, hy, z0), c + new Vector3d(hx, hy, z1));
                addSeg(c + new Vector3d(-hx, hy, z0), c + new Vector3d(-hx, hy, z1));
            }

            // 1. 钢底板立体框
            addBoxWire(basePt, mx, my, 0.0, th);

            // 2. 混凝土基础墩
            if (p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double pw = Math.Max(p.PedestalLength, sizeX) * 0.5;
                double pd = Math.Max(p.PedestalWidth, sizeY) * 0.5;
                double dz = Math.Max(p.PedestalDepth, 100.0);
                addBoxWire(basePt, pw, pd, -dz, 0.0);
            }

            // 3. 四面梯形加劲肋
            if (p.BaseType == ColumnBaseType.RigidStiffenedBase ||
                p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double ribH = Math.Min(Math.Max(p.BaseStiffenerHeight, 100.0), Math.Max(140.0, colSec.H * 1.1));
                double reachX = Math.Max(50.0, Math.Min(margin * 0.85, 220.0));
                double reachY = Math.Min(reachX, Math.Max(50.0, (sizeY - colSec.B) * 0.4));
                double topWx = Math.Max(20.0, reachX * 0.30);
                double topWy = Math.Max(20.0, reachY * 0.30);

                foreach (double s in new[] { -1.0, 1.0 })
                {
                    double x0 = s * colSec.H * 0.5;
                    Point3d a = basePt + new Vector3d(x0, 0, th);
                    Point3d b = basePt + new Vector3d(x0 + s * reachX, 0, th);
                    Point3d c = basePt + new Vector3d(x0 + s * topWx, 0, th + ribH);
                    Point3d d = basePt + new Vector3d(x0, 0, th + ribH);
                    addSeg(a, b); addSeg(b, c); addSeg(c, d); addSeg(d, a);

                    double y0 = s * colSec.B * 0.5;
                    Point3d ay = basePt + new Vector3d(0, y0, th);
                    Point3d by = basePt + new Vector3d(0, y0 + s * reachY, th);
                    Point3d cy = basePt + new Vector3d(0, y0 + s * topWy, th + ribH);
                    Point3d dy = basePt + new Vector3d(0, y0, th + ribH);
                    addSeg(ay, by); addSeg(by, cy); addSeg(cy, dy); addSeg(dy, ay);
                }
            }

            // 4. 靴座侧板 + 顶压板
            if (p.BaseType == ColumnBaseType.ShoeBoxBase)
            {
                double shoeH = Math.Max(p.BaseStiffenerHeight, 180.0);
                double halfX = Math.Max(120.0, sizeX * 0.5 - 30.0);
                double shoeHalfY = Math.Max(sizeY * 0.45, 120.0);
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    double x = s * halfX;
                    addSeg(basePt + new Vector3d(x, -shoeHalfY, th), basePt + new Vector3d(x, shoeHalfY, th));
                    addSeg(basePt + new Vector3d(x, shoeHalfY, th), basePt + new Vector3d(x, shoeHalfY, th + shoeH));
                    addSeg(basePt + new Vector3d(x, shoeHalfY, th + shoeH), basePt + new Vector3d(x, -shoeHalfY, th + shoeH));
                    addSeg(basePt + new Vector3d(x, -shoeHalfY, th + shoeH), basePt + new Vector3d(x, -shoeHalfY, th));
                }
                addBoxWire(basePt, mx, my, th + shoeH, th + shoeH + 14.0);
            }

            // 5. 地脚螺栓
            if (p.BaseType != ColumnBaseType.SimplePadPlate)
            {
                int count = Math.Max(4, Math.Min(12, p.AnchorBoltCount));
                double ix = Math.Max(45.0, sizeX * 0.5 - Math.Min(70.0, sizeX * 0.15));
                double iy = Math.Max(45.0, sizeY * 0.5 - Math.Min(70.0, sizeY * 0.15));
                double nutR = Math.Max(12.0, p.AnchorBoltDia * 0.75);
                var pts = new List<Point2d>
                {
                    new Point2d(-ix, -iy), new Point2d(ix, -iy),
                    new Point2d(ix, iy), new Point2d(-ix, iy)
                };
                if (count >= 6) { pts.Add(new Point2d(0, -iy)); pts.Add(new Point2d(0, iy)); }
                if (count >= 8) { pts.Add(new Point2d(-ix, 0)); pts.Add(new Point2d(ix, 0)); }
                int take = Math.Min(count, pts.Count);
                for (int i = 0; i < take; i++)
                {
                    double bx = pts[i].X, by = pts[i].Y;
                    addSeg(basePt + new Vector3d(bx, by, -140.0), basePt + new Vector3d(bx, by, th + 75.0));
                    addSeg(basePt + new Vector3d(bx - nutR, by, th + 25.0), basePt + new Vector3d(bx + nutR, by, th + 25.0));
                    addSeg(basePt + new Vector3d(bx, by - nutR, th + 25.0), basePt + new Vector3d(bx, by + nutR, th + 25.0));
                }
            }
        }

        /// <summary>
        /// 构建用于 HLR 详图投影的未旋转局部零件实体列表（局部原点为 (0,0,0)）
        /// </summary>
        public static List<SolidMemberPart> BuildDetailedParts(SteelStructureParams p)
        {
            var parts = new List<SolidMemberPart>();
            SectionProfile colProf = SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile beamProf = SectionCatalogService.GetByName(p.BeamSection);
            SectionProfile braceProf = SectionCatalogService.GetByName(p.BraceSection);

            double span = Math.Max(p.Span, 250.0);
            double len = Math.Max(p.Length, 200.0);
            double h = Math.Max(p.Height, 250.0);
            double subH = Math.Max(p.SubHeight, 80.0);

            switch (p.StructureType)
            {
                case ParametricStructureType.PortalFrame:
                    BuildPortalFrameParts(parts, colProf, beamProf, span, h);
                    break;
                case ParametricStructureType.MultiSpanPortalFrame:
                    BuildMultiSpanPortalFrameParts(parts, colProf, beamProf, braceProf, span, h, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.BracedFrame:
                    BuildBracedFrameParts(parts, colProf, beamProf, braceProf, span, h, subH);
                    break;
                case ParametricStructureType.DoubleTierFrame:
                    BuildDoubleTierFrameParts(parts, colProf, beamProf, braceProf, span, h, subH);
                    break;
                case ParametricStructureType.MultiBaySpaceFrame:
                    BuildMultiBaySpaceFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.CantileverBracket:
                    BuildCantileverBracketParts(parts, colProf, beamProf, braceProf, span, h, subH);
                    break;
                case ParametricStructureType.SpacePlatform:
                    BuildSpacePlatformParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.CantileverWalkway:
                    BuildCantileverWalkwayParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.RoofTruss:
                    BuildRoofTrussParts(parts, colProf, beamProf, braceProf, span, h, subH);
                    break;
                case ParametricStructureType.PipeBridgeTruss:
                    BuildPipeBridgeTrussParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.SpiralStair:
                    BuildSpiralStairParts(parts, colProf, beamProf, braceProf, span, len, h, Math.Max(p.SubHeight, 30.0));
                    break;
                case ParametricStructureType.StraightStair:
                    BuildStraightStairParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.SafetyCagedLadder:
                    BuildSafetyCagedLadderParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.HandrailGuardrail:
                    BuildHandrailGuardrailParts(parts, colProf, beamProf, braceProf, span, h, subH, p.SkipStartPost);
                    break;
                case ParametricStructureType.LinearSteelMember:
                    BuildLinearSteelMemberParts(parts, colProf, span, p.EndPointOffsetZ, p);
                    break;
                case ParametricStructureType.SteelColumn:
                    BuildSteelColumnParts(parts, colProf, h, p);
                    break;
                case ParametricStructureType.SteelPlate:
                    BuildSteelPlateParts(parts, p);
                    break;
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
                    PipeSupportBuilder.BuildParts(parts, colProf, beamProf, braceProf, p);
                    break;
                case ParametricStructureType.ArcSteelMember:
                    BuildArcSteelMemberParts(parts, colProf, Math.Max(p.Span, 20.0), p.SubHeight, p.EndPointOffsetZ, SectionSolidBuilder.GetOrientationRollRad(p.SectionOrientation));
                    break;
                case ParametricStructureType.SpiralSteelMember:
                    BuildSpiralSteelMemberParts(parts, colProf, Math.Max(p.Span, 1.0), Math.Max(p.Length, 1.0), p.SubHeight, p.TopRadius, p.HelixCounterClockwise);
                    break;
                case ParametricStructureType.VesselSupport:
                    BuildVesselSupportParts(parts, colProf, beamProf, braceProf, span, len, h, p.SubHeight);
                    break;
                case ParametricStructureType.TowerCircularPlatform:
                    BuildTowerCircularPlatformParts(parts, colProf, beamProf, braceProf, span, len, h, p.SubHeight);
                    break;
                case ParametricStructureType.VerticalVesselSkirt:
                    BuildVerticalVesselSkirtParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(8, p.BayCount));
                    break;
                case ParametricStructureType.PipeShoeSupport:
                    BuildPipeShoeSupportParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.TankRoofHandrail:
                    BuildTankRoofHandrailParts(parts, colProf, beamProf, span, h, p.SubHeight, p.SkipStartPost);
                    break;
                case ParametricStructureType.SubstationGantryFrame:
                    BuildSubstationGantryFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.CableTrenchSupport:
                    BuildCableTrenchSupportParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.CraneRunwayGirder:
                    BuildCraneRunwayGirderParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.CrossBracingFrame:
                    BuildCrossBracingFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.SubstationLightningMast:
                    BuildSubstationLightningMastParts(parts, colProf, beamProf, braceProf, span, h, subH, Math.Max(4, p.BayCount));
                    break;
                case ParametricStructureType.SubstationEquipmentSupport:
                    BuildSubstationEquipmentSupportParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.SubstationBusbarBridge:
                    BuildSubstationBusbarBridgeParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                    BuildSubstationTransformerFirewallFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.SubstationGISPlatform:
                    BuildSubstationGISPlatformParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.SubstationTransformerGantry:
                    BuildSubstationTransformerGantryParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(4, p.BayCount));
                    break;
                case ParametricStructureType.SubstationCapacitorRack:
                    BuildSubstationCapacitorRackParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.SubstationCableBridge:
                    BuildSubstationCableBridgeParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(1, p.BayCount));
                    break;
                case ParametricStructureType.GableEndWindColumnFrame:
                    BuildGableEndWindColumnFrameParts(parts, colProf, beamProf, braceProf, span, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.MezzanineCompositeFrame:
                    BuildMezzanineCompositeFrameParts(parts, colProf, beamProf, braceProf, span, len, h, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.CrossoverStairBridge:
                    BuildCrossoverStairBridgeParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.CantileverInspectionPlatform:
                    BuildCantileverInspectionPlatformParts(parts, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
                case ParametricStructureType.HeatExchangerRackFrame:
                    BuildHeatExchangerRackFrameParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.FlareStackGuyedTower:
                    BuildFlareStackGuyedTowerParts(parts, colProf, beamProf, braceProf, span, h, subH, Math.Max(5, p.BayCount));
                    break;
                case ParametricStructureType.ConveyorGalleryTruss:
                    BuildConveyorGalleryTrussParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(4, p.BayCount));
                    break;
                case ParametricStructureType.SpaceBarrelVaultTruss:
                    BuildSpaceBarrelVaultTrussParts(parts, colProf, beamProf, braceProf, span, len, h, subH, Math.Max(4, p.BayCount));
                    break;

                // ---- 区域组合构件：一次布置一整片 ----
                case ParametricStructureType.PlatformAssembly:
                    ZoneAssemblyBuilder.BuildPlatformAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, Math.Max(p.SubHeight, 1050.0), Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.ColumnRowAssembly:
                    ZoneAssemblyBuilder.BuildColumnRowAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.PipeRackAssembly:
                    ZoneAssemblyBuilder.BuildPipeRackAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.StairAssembly:
                    ZoneAssemblyBuilder.BuildStairAssembly(parts, colProf, braceProf,
                        SectionCatalogService.GetByName("P42x3.5"),
                        span, len, h, Math.Max(p.SubHeight, 900.0), p.BayCount,
                        p.StairLayout, p.StairTurnLeft, p.StairWellGap);
                    break;
                case ParametricStructureType.PortalHallAssembly:
                    ZoneAssemblyBuilder.BuildPortalHallAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.WalkwayBridgeAssembly:
                    ZoneAssemblyBuilder.BuildWalkwayBridgeAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, Math.Max(p.SubHeight, 1050.0), Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.EquipmentFrameAssembly:
                    ZoneAssemblyBuilder.BuildEquipmentFrameAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.CanopyAssembly:
                    ZoneAssemblyBuilder.BuildCanopyAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                case ParametricStructureType.SubstationSwitchyardAssembly:
                    ZoneAssemblyBuilder.BuildSubstationSwitchyardAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(1, p.BayCount));
                    break;
                case ParametricStructureType.IndustrialCorridorAssembly:
                    ZoneAssemblyBuilder.BuildIndustrialCorridorAssembly(parts, colProf, beamProf, braceProf,
                        span, len, h, p.SubHeight, Math.Max(2, p.BayCount));
                    break;
                default:
                    if (IsRound3ExtendedComponent(p.StructureType))
                        BuildRound3ExtendedParts(parts, p, colProf, beamProf, braceProf, span, len, h, subH);
                    break;
            }

            // 对杆件数适中的结构执行真实连接处裁剪（栏杆连续拼接与大跨桁架/塔架/螺旋梯跳过布尔裁剪）
            if (parts.Count <= 24 &&
                p.StructureType != ParametricStructureType.HandrailGuardrail &&
                p.StructureType != ParametricStructureType.TankRoofHandrail)
                SteelJointService.ApplyJointTrims(parts, LastBuildWarnings);

            double baseOffsetZ = GetBaseOffsetZ(p);
            Vector3d shift = new Vector3d(0, 0, -baseOffsetZ);
            foreach (var part in parts)
            {
                part.ParentTag = p.Tag ?? "";
                if (baseOffsetZ > 1e-6)
                {
                    part.Solid?.TransformBy(Matrix3d.Displacement(shift));
                    part.StartPt += shift;
                    part.EndPt += shift;
                    if (part.PathPoints != null)
                    {
                        for (int i = 0; i < part.PathPoints.Count; i++)
                            part.PathPoints[i] += shift;
                    }
                }
            }

            return parts;
        }

        /// <summary>
        /// 构建连续贯通的三维组合实体并自动变换至 p.Origin 与 p.RotationRad（高速两阶段合并，杜绝卡顿）
        /// </summary>
        public static Solid3d BuildCombinedSolid(SteelStructureParams p)
        {
            LastBuildWarnings.Clear();
            List<SolidMemberPart> parts;
            try
            {
                parts = BuildDetailedParts(p);
            }
            finally
            {
                SectionSolidBuilder.ClearTemplateCache();
            }
            var solids = new List<Solid3d>();
            var roles = new List<string>();
            foreach (var part in parts)
            {
                if (part?.Solid != null)
                {
                    solids.Add(part.Solid);
                    roles.Add(string.IsNullOrEmpty(part.RoleName) ? "构件" : part.RoleName);
                }
            }

            // 两两合并，避免一根螺旋实体越并越大、后面每次布尔都卡死。
            while (solids.Count > 1)
            {
                var next = new List<Solid3d>((solids.Count + 1) / 2);
                var nextRoles = new List<string>((solids.Count + 1) / 2);
                for (int i = 0; i < solids.Count; i += 2)
                {
                    Solid3d a = solids[i];
                    if (i + 1 >= solids.Count)
                    {
                        next.Add(a);
                        nextRoles.Add(roles[i]);
                        continue;
                    }
                    Solid3d b = solids[i + 1];
                    bool united = false;
                    System.Exception lastUnionError = null;
                    for (int attempt = 0; attempt < 3 && !united; attempt++)
                    {
                        try
                        {
                            a.BooleanOperation(BooleanOperationType.BoolUnite, b);
                            united = true;
                        }
                        catch (System.Exception ex)
                        {
                            lastUnionError = ex;
                        }
                    }
                    if (!united)
                    {
                        // 布尔合并失败会让该构件在整体实体中丢失，必须让用户看到，
                        // 绝不能像以前一样静默吞掉异常。
                        LastBuildWarnings.Add(
                        $"构件“{roles[i + 1]}”与“{roles[i]}”布尔合并失败，该构件未能并入整体实体：" +
                        (lastUnionError == null ? "未知原因" : lastUnionError.Message));
                    }
                    b.Dispose();
                    next.Add(a);
                    nextRoles.Add(roles[i]);
                }
                solids = next;
                roles = nextRoles;
            }

            Solid3d master = solids.Count > 0 ? solids[0] : null;

            if (master != null)
                master.TransformBy(GetPlacementMatrix(p));

            return master;
        }

        // ==================== 1. 单跨门式刚架 ====================
        private static void BuildPortalFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            double span,
            double h)
        {
            double basePlateT = 20.0;
            double colTop = Math.Max(200.0, h - beamProf.H + 2.0);
            AddMember(parts, "左立柱", colProf, new Point3d(0, 0, basePlateT), new Point3d(0, 0, colTop));
            AddMember(parts, "右立柱", colProf, new Point3d(span, 0, basePlateT), new Point3d(span, 0, colTop));

            double beamZ = h - beamProf.H * 0.5;
            double halfColH = colProf.H * 0.5;
            AddMember(parts, "顶部主梁", beamProf,
                new Point3d(-halfColH, 0, beamZ),
                new Point3d(span + halfColH, 0, beamZ));

            AddColumnBaseWithStiffeners(parts, new Point3d(0, 0, 0), colProf, basePlateT, 110.0, "左柱脚底板");
            AddColumnBaseWithStiffeners(parts, new Point3d(span, 0, 0), colProf, basePlateT, 110.0, "右柱脚底板");

            // 梁柱节点内侧三角形加腋板
            double beamBotZ = h - beamProf.H;
            double haunchX = Math.Min(span * 0.14, Math.Max(260.0, beamProf.H * 1.35));
            double haunchZ = Math.Min(colTop * 0.25, Math.Max(220.0, beamProf.H * 1.1));
            if (span > colProf.H * 2.0 + haunchX * 2.2 && beamBotZ > haunchZ + 200.0)
            {
                AddHaunchGussetXZ(parts, new Point3d(halfColH - 2.0, 0, beamBotZ + 2.0), 1.0, -1.0, haunchX, haunchZ, 12.0);
                AddHaunchGussetXZ(parts, new Point3d(span - halfColH + 2.0, 0, beamBotZ + 2.0), -1.0, -1.0, haunchX, haunchZ, 12.0);
            }
        }

        // ==================== 2. 多跨连续门式刚架 ====================
        private static void BuildMultiSpanPortalFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double totalSpan,
            double h,
            int bayCount)
        {
            int spans = Math.Max(2, Math.Min(6, bayCount));
            double baySpan = totalSpan / spans;
            double basePlateT = 20.0;
            double beamZ = h - beamProf.H * 0.5;
            double beamBotZ = h - beamProf.H;
            double halfColH = colProf.H * 0.5;
            double colTop = Math.Max(200.0, beamBotZ + 2.0);

            for (int i = 0; i <= spans; i++)
            {
                double x = i * baySpan;
                string role = (i == 0 || i == spans) ? "边立柱" : "中立柱";
                AddMember(parts, role, colProf, new Point3d(x, 0, basePlateT), new Point3d(x, 0, colTop));
                AddColumnBaseWithStiffeners(parts, new Point3d(x, 0, 0), colProf, basePlateT, 110.0, "柱脚底板");
            }

            // 连续贯通顶梁
            AddMember(parts, "连续主梁", beamProf,
                new Point3d(-halfColH, 0, beamZ),
                new Point3d(totalSpan + halfColH, 0, beamZ));

            // 梁柱隅撑 (Knee Braces) —— 端头由 SteelJointService 主从切平到柱翼缘与梁底面
            double kneeOffset = Math.Min(baySpan * 0.18, h * 0.22);
            for (int i = 0; i <= spans; i++)
            {
                double x = i * baySpan;
                if (i < spans)
                {
                    AddMemberExtended(parts, "梁柱隅撑", braceProf,
                        new Point3d(x, 0, h - kneeOffset),
                        new Point3d(x + kneeOffset, 0, beamZ), JointOverlapMm);
                }
                if (i > 0)
                {
                    AddMemberExtended(parts, "梁柱隅撑", braceProf,
                        new Point3d(x, 0, h - kneeOffset),
                        new Point3d(x - kneeOffset, 0, beamZ), JointOverlapMm);
                }
            }
        }

        // ==================== 3. 带人字斜撑框架 ====================
        private static void BuildBracedFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double h,
            double subH)
        {
            BuildPortalFrameParts(parts, colProf, beamProf, span, h);
            double midZ = Math.Min(Math.Max(subH, h * 0.35), h - 300.0);
            double beamZ = h - beamProf.H * 0.5;
            double halfColH = colProf.H * 0.5;

            // 中部横梁两端止于柱内翼缘，不穿出柱外皮
            AddMember(parts, "中部横梁", beamProf,
                new Point3d(halfColH - 2.0, 0, midZ),
                new Point3d(span - halfColH + 2.0, 0, midZ));

            Point3d midTop = new Point3d(span * 0.5, 0, beamZ);
            AddMemberExtended(parts, "左人字斜撑", braceProf, new Point3d(0, 0, midZ), midTop, JointOverlapMm);
            AddMemberExtended(parts, "右人字斜撑", braceProf, new Point3d(span, 0, midZ), midTop, JointOverlapMm);

            // 顶部人字节点板
            double gussetW = Math.Max(220.0, braceProf.H * 2.2);
            double gussetH = Math.Max(160.0, braceProf.H * 1.4);
            AddBasePlate(parts, "人字节点板",
                new Point3d(span * 0.5, 0, h - beamProf.H - gussetH + 10.0),
                gussetW, 12.0, gussetH);
        }

        // ==================== 4. 双层管廊支架 ====================
        private static void BuildDoubleTierFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double h,
            double subH)
        {
            BuildPortalFrameParts(parts, colProf, beamProf, span, h);
            double tier1Z = Math.Min(Math.Max(subH, h * 0.45), h - 400.0);
            double halfColH = colProf.H * 0.5;
            AddMember(parts, "一层管廊横梁", beamProf,
                new Point3d(-halfColH, 0, tier1Z),
                new Point3d(span + halfColH, 0, tier1Z));

            double knee = Math.Min(span * 0.2, 450.0);
            AddMemberExtended(parts, "左斜隅撑", braceProf,
                new Point3d(0, 0, tier1Z - knee), new Point3d(knee, 0, tier1Z), JointOverlapMm);
            AddMemberExtended(parts, "右斜隅撑", braceProf,
                new Point3d(span, 0, tier1Z - knee), new Point3d(span - knee, 0, tier1Z), JointOverlapMm);
        }

        // ==================== 5. 多层空间装置钢框架 ====================
        private static void BuildMultiBaySpaceFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double len,
            double h,
            double subH)
        {
            double basePlateT = 20.0;
            double tier1Z = Math.Min(Math.Max(subH, h * 0.5), h - 500.0);
            double tier2Z = h - beamProf.H * 0.5;
            double colTop = Math.Max(200.0, h - beamProf.H + 2.0);
            double halfColH = colProf.H * 0.5;
            double halfColB = colProf.B * 0.5;

            Point3d[] cols =
            {
                new Point3d(0, 0, 0),
                new Point3d(span, 0, 0),
                new Point3d(0, len, 0),
                new Point3d(span, len, 0)
            };

            foreach (var c in cols)
            {
                AddMember(parts, "框架立柱", colProf, new Point3d(c.X, c.Y, basePlateT), new Point3d(c.X, c.Y, colTop));
                AddColumnBaseWithStiffeners(parts, c, colProf, basePlateT, 110.0, "柱脚底板");
            }

            foreach (double z in new[] { tier1Z, tier2Z })
            {
                string prefix = Math.Abs(z - tier1Z) < 1.0 ? "一层" : "顶层";
                // X 向主梁（止于柱外缘）
                AddMember(parts, prefix + "横向主梁", beamProf, new Point3d(-halfColH, 0, z), new Point3d(span + halfColH, 0, z));
                AddMember(parts, prefix + "横向主梁", beamProf, new Point3d(-halfColH, len, z), new Point3d(span + halfColH, len, z));
                // Y 向纵向联系梁（止于柱侧翼缘内侧，避免与横向主梁交叉穿出）
                AddMember(parts, prefix + "纵向主梁", beamProf, new Point3d(0, halfColB - 2.0, z), new Point3d(0, len - halfColB + 2.0, z));
                AddMember(parts, prefix + "纵向主梁", beamProf, new Point3d(span, halfColB - 2.0, z), new Point3d(span, len - halfColB + 2.0, z));
                // 中间次梁（止于纵向主梁内侧）
                AddMember(parts, prefix + "平台次梁", braceProf, new Point3d(beamProf.B * 0.5 - 2.0, len * 0.5, z), new Point3d(span - beamProf.B * 0.5 + 2.0, len * 0.5, z));
            }

            // 侧面纵向柱间斜撑（起点置于柱脚底板上方，端头由 SteelJointService 自动切平）
            double braceBaseZ = Math.Max(120.0, braceProf.H * 0.65);
            AddMemberExtended(parts, "柱间斜撑", braceProf, new Point3d(0, 0, braceBaseZ), new Point3d(0, len, tier1Z), JointOverlapMm);
            AddMemberExtended(parts, "柱间斜撑", braceProf, new Point3d(span, 0, braceBaseZ), new Point3d(span, len, tier1Z), JointOverlapMm);
        }

        // ==================== 6. 悬臂三角托架 ====================
        private static void BuildCantileverBracketParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double h,
            double subH)
        {
            double basePlateT = 20.0;
            AddMember(parts, "附墙立柱", colProf, new Point3d(0, 0, basePlateT), new Point3d(0, 0, h));
            double topZ = h - beamProf.H * 0.5;
            double braceDrop = Math.Min(Math.Max(subH, 500.0), h - 250.0);

            AddMember(parts, "水平悬挑主梁", beamProf,
                new Point3d(-colProf.H * 0.5, 0, topZ),
                new Point3d(span, 0, topZ));

            AddMemberExtended(parts, "斜撑杆", braceProf,
                new Point3d(0, 0, topZ - braceDrop),
                new Point3d(span * 0.88, 0, topZ), JointOverlapMm);

            AddColumnBaseWithStiffeners(parts, new Point3d(0, 0, 0), colProf, basePlateT, 110.0, "柱脚锚固板");
        }

        // ==================== 7. 四柱空间检修钢平台 (带双层护栏与踢脚板) ====================
        private static void BuildSpacePlatformParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double len,
            double h,
            double handrailH)
        {
            Point3d[] colBases =
            {
                new Point3d(0, 0, 0),
                new Point3d(span, 0, 0),
                new Point3d(span, len, 0),
                new Point3d(0, len, 0)
            };

            double basePlateT = 20.0;
            double plateT = 8.0;
            double beamZ = h - beamProf.H * 0.5;
            double colTop = Math.Max(200.0, h - beamProf.H + 2.0);
            double railBaseZ = h + plateT;
            double railTopZ = railBaseZ + Math.Max(handrailH, 1050.0);
            double halfColH = colProf.H * 0.5;
            double halfColB = colProf.B * 0.5;

            for (int i = 0; i < 4; i++)
            {
                AddMember(parts, "平台立柱", colProf, new Point3d(colBases[i].X, colBases[i].Y, basePlateT), new Point3d(colBases[i].X, colBases[i].Y, colTop));
                AddColumnBaseWithStiffeners(parts, colBases[i], colProf, basePlateT, 110.0, "柱脚底板");
            }

            // 四周框架主梁（纵向边梁止于横向主梁内侧，不穿出柱角）
            AddMember(parts, "横向主梁", beamProf, new Point3d(-halfColH, 0, beamZ), new Point3d(span + halfColH, 0, beamZ));
            AddMember(parts, "横向主梁", beamProf, new Point3d(-halfColH, len, beamZ), new Point3d(span + halfColH, len, beamZ));
            AddMember(parts, "纵向边梁", beamProf, new Point3d(0, halfColB - 2.0, beamZ), new Point3d(0, len - halfColB + 2.0, beamZ));
            AddMember(parts, "纵向边梁", beamProf, new Point3d(span, halfColB - 2.0, beamZ), new Point3d(span, len - halfColB + 2.0, beamZ));

            // 平台次梁（止于纵向边梁内侧）
            int subCount = 2;
            double subX0 = beamProf.B * 0.5 - 2.0;
            double subX1 = span - subX0;
            for (int i = 1; i <= subCount; i++)
            {
                double y = len * i / (subCount + 1);
                AddMember(parts, "平台次梁", braceProf,
                    new Point3d(subX0, y, h - braceProf.H * 0.5),
                    new Point3d(subX1, y, h - braceProf.H * 0.5));
            }

            // 平台铺板
            AddBasePlate(parts, "平台花纹钢板", new Point3d(span * 0.5, len * 0.5, h), span, len, plateT);

            // 顶部连续安全栏杆扶手 (圆管 P42x3.5) + 四周踢脚板
            SectionProfile pipeProf = SectionCatalogService.GetByName("P42x3.5");
            double midRailZ = railBaseZ + (railTopZ - railBaseZ) * 0.5;
            for (int i = 0; i < 4; i++)
            {
                Point3d a = colBases[i];
                Point3d b = colBases[(i + 1) % 4];
                AddMember(parts, "护栏立柱", pipeProf, new Point3d(a.X, a.Y, railBaseZ), new Point3d(a.X, a.Y, railTopZ));
                AddMember(parts, "护栏中柱", pipeProf, new Point3d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5, railBaseZ), new Point3d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5, railTopZ));
            }

            double elbowR = Math.Max(pipeProf.H * 2.2, 80.0);
            var topRail = new List<Point3d>();
            var midRail = new List<Point3d>();
            for (int i = 0; i < 4; i++)
            {
                topRail.Add(new Point3d(colBases[i].X, colBases[i].Y, railTopZ));
                midRail.Add(new Point3d(colBases[i].X, colBases[i].Y, midRailZ));
            }
            AddContinuousMember(parts, "顶部扶手管", pipeProf, topRail, elbowR, smooth: false, closed: true);
            AddContinuousMember(parts, "中部横杆", pipeProf, midRail, elbowR, smooth: false, closed: true);

            // 四周踢脚板 (100x6)
            AddBasePlate(parts, "踢脚板", new Point3d(span * 0.5, 0, railBaseZ), span, 6.0, 100.0);
            AddBasePlate(parts, "踢脚板", new Point3d(span * 0.5, len, railBaseZ), span, 6.0, 100.0);
            AddBasePlate(parts, "踢脚板", new Point3d(0, len * 0.5, railBaseZ), 6.0, len, 100.0);
            AddBasePlate(parts, "踢脚板", new Point3d(span, len * 0.5, railBaseZ), 6.0, len, 100.0);
        }

        // ==================== 8. 悬挑走道平台 (带外侧连续安全栏杆，支持线性绘制) ====================
        private static void BuildCantileverWalkwayParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double walkwayLength,
            double walkwayWidth,
            double elevationH,
            double railHeight)
        {
            int bracketCount = Math.Max(2, (int)Math.Ceiling(walkwayLength / 1800.0) + 1);
            double pitch = walkwayLength / (bracketCount - 1);
            double rH = Math.Max(railHeight, 1050.0);
            double kneeDrop = Math.Min(walkwayWidth * 0.65, Math.Max(elevationH * 0.4, 450.0));
            double plateT = 8.0;
            double railBaseZ = elevationH + plateT;
            SectionProfile pipeProf = SectionCatalogService.GetByName("P42x3.5");

            for (int i = 0; i < bracketCount; i++)
            {
                double x = i * pitch;
                // 牛腿横向悬挑梁 (沿 Y 方向从 0 到 walkwayWidth)
                AddMember(parts, "悬挑牛腿主梁", colProf,
                    new Point3d(x, 0, elevationH - colProf.H * 0.5),
                    new Point3d(x, walkwayWidth, elevationH - colProf.H * 0.5));
                // 三角斜撑（由 SteelJointService 主从切平到锚固板与牛腿主梁）
                AddMemberExtended(parts, "牛腿三角斜撑", braceProf,
                    new Point3d(x, 0, elevationH - kneeDrop),
                    new Point3d(x, walkwayWidth * 0.85, elevationH - colProf.H * 0.5), 20.0);
                // 附墙埋件竖板
                AddBasePlate(parts, "附墙锚固板", new Point3d(x, -8.0, elevationH - kneeDrop - 40.0), 180, 16, kneeDrop + 120);
                // 外侧护栏立柱
                AddMember(parts, "走道栏杆立柱", pipeProf,
                    new Point3d(x, walkwayWidth, railBaseZ),
                    new Point3d(x, walkwayWidth, railBaseZ + rH));
            }

            // 内外纵向走道边梁 (沿 X 方向贯通)
            AddMember(parts, "走道内侧纵梁", beamProf,
                new Point3d(0, 0, elevationH - beamProf.H * 0.5),
                new Point3d(walkwayLength, 0, elevationH - beamProf.H * 0.5));
            AddMember(parts, "走道外侧纵梁", beamProf,
                new Point3d(0, walkwayWidth, elevationH - beamProf.H * 0.5),
                new Point3d(walkwayLength, walkwayWidth, elevationH - beamProf.H * 0.5));

            // 走道踏步铺板
            AddBasePlate(parts, "走道钢格栅板",
                new Point3d(walkwayLength * 0.5, walkwayWidth * 0.5, elevationH),
                walkwayLength, walkwayWidth, plateT);

            // 外侧连续扶手、中横杆与踢脚板（端头与首尾立柱平齐）
            AddMember(parts, "外侧顶部扶手", pipeProf,
                new Point3d(0, walkwayWidth, railBaseZ + rH),
                new Point3d(walkwayLength, walkwayWidth, railBaseZ + rH));
            AddMember(parts, "外侧中部横杆", pipeProf,
                new Point3d(0, walkwayWidth, railBaseZ + rH * 0.52),
                new Point3d(walkwayLength, walkwayWidth, railBaseZ + rH * 0.52));
            AddBasePlate(parts, "外侧踢脚板",
                new Point3d(walkwayLength * 0.5, walkwayWidth, railBaseZ),
                walkwayLength, 6.0, 100.0);
        }

        // ==================== 9. 双坡屋面钢桁架 ====================
        private static void BuildRoofTrussParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile chordProf,
            SectionProfile webProf,
            double span,
            double eaveH,
            double riseH)
        {
            double basePlateT = 20.0;
            double ridgeZ = eaveH + Math.Max(riseH, 600.0);
            double midX = span * 0.5;
            double halfColH = colProf.H * 0.5;

            double colTop = Math.Max(200.0, eaveH - chordProf.H * 0.5 + 2.0);
            AddMember(parts, "左桁架柱", colProf, new Point3d(0, 0, basePlateT), new Point3d(0, 0, colTop));
            AddMember(parts, "右桁架柱", colProf, new Point3d(span, 0, basePlateT), new Point3d(span, 0, colTop));
            AddColumnBaseWithStiffeners(parts, new Point3d(0, 0, 0), colProf, basePlateT, 110.0, "左柱脚底板");
            AddColumnBaseWithStiffeners(parts, new Point3d(span, 0, 0), colProf, basePlateT, 110.0, "右柱脚底板");

            AddMember(parts, "桁架下弦杆", chordProf,
                new Point3d(-halfColH, 0, eaveH),
                new Point3d(span + halfColH, 0, eaveH));

            // 拆分为左右两根独立上弦斜梁，使屋脊处自动执行角平分面斜接，形成真实屋脊节点
            Point3d ridgePt = new Point3d(midX, 0, ridgeZ);
            AddMemberExtended(parts, "左坡上弦杆", chordProf, new Point3d(0, 0, eaveH), ridgePt, JointOverlapMm);
            AddMemberExtended(parts, "右坡上弦杆", chordProf, new Point3d(span, 0, eaveH), ridgePt, JointOverlapMm);

            // 腹杆（端头由 SteelJointService 主从切平到弦杆外表面）
            AddMemberExtended(parts, "中竖腹杆", webProf, new Point3d(midX, 0, eaveH), ridgePt, JointOverlapMm);

            double q1X = span * 0.25;
            double q3X = span * 0.75;
            double qZ = eaveH + (ridgeZ - eaveH) * 0.5;
            AddMemberExtended(parts, "左竖腹杆", webProf, new Point3d(q1X, 0, eaveH), new Point3d(q1X, 0, qZ), JointOverlapMm);
            AddMemberExtended(parts, "右竖腹杆", webProf, new Point3d(q3X, 0, eaveH), new Point3d(q3X, 0, qZ), JointOverlapMm);
            AddMemberExtended(parts, "左斜腹杆", webProf, new Point3d(q1X, 0, qZ), new Point3d(midX, 0, eaveH), JointOverlapMm);
            AddMemberExtended(parts, "右斜腹杆", webProf, new Point3d(q3X, 0, qZ), new Point3d(midX, 0, eaveH), JointOverlapMm);

            // 屋脊与下弦跨中节点板
            double gussetW = Math.Max(220.0, webProf.H * 2.2);
            double gussetH = Math.Max(160.0, webProf.H * 1.4);
            AddBasePlate(parts, "屋脊节点板", new Point3d(midX, 0, ridgeZ - gussetH), gussetW, 12.0, gussetH);
            AddBasePlate(parts, "下弦节点板", new Point3d(midX, 0, eaveH), gussetW, 12.0, gussetH);
        }

        // ==================== 10. 空间管廊桁架桥 (支持两点线性绘制) ====================
        private static void BuildPipeBridgeTrussParts(
            List<SolidMemberPart> parts,
            SectionProfile chordProf,
            SectionProfile beamProf,
            SectionProfile webProf,
            double bridgeSpan,
            double bridgeWidth,
            double trussHeight,
            double clearanceZ)
        {
            // 基点位于桁架底弦，插入点即结构底面；clearanceZ 仅保留参数兼容，不再抬高模型
            double zBot = chordProf.H * 0.5;
            double zTop = zBot + Math.Max(trussHeight - chordProf.H, 1100.0);
            int panels = Math.Max(3, (int)Math.Round(bridgeSpan / Math.Max(trussHeight, 1500.0)));
            double panelLen = bridgeSpan / panels;

            // 四根纵向贯通弦杆 (左下、右下、左上、右上)
            AddMember(parts, "下弦纵杆", chordProf, new Point3d(0, 0, zBot), new Point3d(bridgeSpan, 0, zBot));
            AddMember(parts, "下弦纵杆", chordProf, new Point3d(0, bridgeWidth, zBot), new Point3d(bridgeSpan, bridgeWidth, zBot));
            AddMember(parts, "上弦纵杆", chordProf, new Point3d(0, 0, zTop), new Point3d(bridgeSpan, 0, zTop));
            AddMember(parts, "上弦纵杆", chordProf, new Point3d(0, bridgeWidth, zTop), new Point3d(bridgeSpan, bridgeWidth, zTop));

            for (int i = 0; i <= panels; i++)
            {
                double x = i * panelLen;
                // 两侧竖杆（端头由 SteelJointService 切平到弦杆）
                AddMemberExtended(parts, "桁架竖杆", webProf, new Point3d(x, 0, zBot), new Point3d(x, 0, zTop), 18.0);
                AddMemberExtended(parts, "桁架竖杆", webProf, new Point3d(x, bridgeWidth, zBot), new Point3d(x, bridgeWidth, zTop), 18.0);
                // 上下横向承重横梁（止于纵杆内侧）
                double yIn = chordProf.B * 0.5 - 2.0;
                double yOut = bridgeWidth - yIn;
                if (yOut > yIn + 50.0)
                {
                    AddMember(parts, "底部承重横梁", beamProf, new Point3d(x, yIn, zBot), new Point3d(x, yOut, zBot));
                    AddMember(parts, "顶部联系横梁", beamProf, new Point3d(x, yIn, zTop), new Point3d(x, yOut, zTop));
                }

                if (i < panels)
                {
                    double nextX = (i + 1) * panelLen;
                    AddMemberExtended(parts, "侧面斜腹杆", webProf, new Point3d(x, 0, zBot), new Point3d(nextX, 0, zTop), 20.0);
                    AddMemberExtended(parts, "侧面斜腹杆", webProf, new Point3d(x, bridgeWidth, zBot), new Point3d(nextX, bridgeWidth, zTop), 20.0);
                }
            }
        }

        // ==================== 11. 储罐连续螺旋盘梯 (100% 连续贯通) ====================
        private static void BuildSpiralStairParts(
            List<SolidMemberPart> parts,
            SectionProfile stringerProf,
            SectionProfile handrailProf,
            SectionProfile stepProf,
            double outerDia,
            double stepWidth,
            double totalHeight,
            double sweepDeg)
        {
            double outerR = Math.Max(outerDia * 0.5, 900.0);
            double innerR = Math.Max(outerR - stepWidth, 350.0);
            double totalRad = Math.Max(sweepDeg, 90.0) * Math.PI / 180.0;
            int stepCount = Math.Max(8, (int)Math.Round(totalHeight / 220.0));
            double handrailH = 1050.0;

            AddHelixChords(parts, "内螺旋斜梁", stringerProf, innerR, totalHeight, totalRad, 0.0);
            AddHelixChords(parts, "外螺旋斜梁", stringerProf, outerR, totalHeight, totalRad, 0.0);
            AddHelixChords(parts, "外侧螺旋扶手", handrailProf, outerR, totalHeight, totalRad, handrailH);
            AddHelixChords(parts, "螺旋中栏杆", handrailProf, outerR, totalHeight, totalRad, handrailH * 0.5);

            int solidSteps = Math.Min(stepCount, 12);
            int postStride = Math.Max(1, solidSteps / 6);
            double stepRadial = Math.Max(outerR - innerR - stringerProf.B * 0.5, 160.0);
            for (int i = 0; i < solidSteps; i++)
            {
                double t1 = (double)(i + 1) / solidSteps;
                double aStep = t1 * totalRad;
                double zStep = t1 * totalHeight;

                // 踏步板按真实钢板（花纹板）建模，沿径向铺设于内外斜梁之间、绕竖轴跟随踏步角度旋转
                double rMid = (innerR + outerR) * 0.5;
                Point3d stepCenter = new Point3d(rMid * Math.Cos(aStep), rMid * Math.Sin(aStep), zStep);
                AddRotatedPlate(parts, "防滑踏步板", stepCenter, stepRadial, 250.0, 8.0, aStep);

                if (i % postStride == 0 || i == solidSteps - 1)
                {
                    Point3d postBot = new Point3d(outerR * Math.Cos(aStep), outerR * Math.Sin(aStep), zStep);
                    Point3d postTop = new Point3d(outerR * Math.Cos(aStep), outerR * Math.Sin(aStep), zStep + handrailH);
                    AddMember(parts, "栏杆立柱", handrailProf, postBot, postTop);
                }
            }

            Point3d firstBot = new Point3d(outerR, 0, 0);
            Point3d firstTop = new Point3d(outerR, 0, handrailH);
            AddMember(parts, "起始栏杆立柱", handrailProf, firstBot, firstTop);
        }

        // ==================== 12. 直跑钢斜梯 + 双侧连续栏杆扶手 (支持两点线性绘制) ====================
        private static void BuildStraightStairParts(
            List<SolidMemberPart> parts,
            SectionProfile stringerProf,
            SectionProfile handrailProf,
            SectionProfile stepProf,
            double horizontalRun,
            double stairWidth,
            double riseHeight,
            double handrailHeight)
        {
            double run = Math.Max(horizontalRun, 800.0);
            double width = Math.Max(stairWidth, 650.0);
            double rise = Math.Max(riseHeight, 600.0);
            double rH = Math.Max(handrailHeight, 1000.0);
            double basePlateT = 16.0;

            SectionProfile pipeProf = handrailProf.ShapeType == SectionShapeType.PipeTube
                ? handrailProf
                : SectionCatalogService.GetByName("P42x3.5");

            // 左右两根连续槽钢斜梁（延伸两端后，按底板顶面水平切齐、顶部按平台边竖直切齐，形成真实梯梁斜切端头）
            int leftIdx = parts.Count;
            AddMemberExtended(parts, "左梯梁(斜梁)", stringerProf,
                new Point3d(0, 0, 0), new Point3d(run, 0, rise), 45.0);
            if (parts.Count > leftIdx)
            {
                SteelJointService.TrimMemberToPlane(parts[leftIdx], new Point3d(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);
                SteelJointService.TrimMemberToPlane(parts[leftIdx], new Point3d(run, 0, rise), -Vector3d.XAxis, LastBuildWarnings);
            }

            int rightIdx = parts.Count;
            AddMemberExtended(parts, "右梯梁(斜梁)", stringerProf,
                new Point3d(0, width, 0), new Point3d(run, width, rise), 45.0);
            if (parts.Count > rightIdx)
            {
                SteelJointService.TrimMemberToPlane(parts[rightIdx], new Point3d(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);
                SteelJointService.TrimMemberToPlane(parts[rightIdx], new Point3d(run, 0, rise), -Vector3d.XAxis, LastBuildWarnings);
            }

            // 踏步板等分布置（宽度内缩嵌在两根梯梁之间，不穿出梯梁外侧）
            double treadWidth = Math.Max(300.0, width - stringerProf.B * 0.5);
            int stepCount = Math.Max(4, (int)Math.Round(rise / 200.0));
            for (int i = 1; i <= stepCount; i++)
            {
                double t = (double)i / stepCount;
                double x = run * t;
                double z = rise * t;
                AddRotatedPlate(parts, "斜梯踏步板", new Point3d(x, width * 0.5, z), 250.0, treadWidth, 8.0, 0.0);
            }

            // 双侧栏杆立柱 (每隔 2~3 级踏步设一根立柱，并在首尾设端柱，底部起于梯梁中心、顶部止于扶手中心)
            int postStride = Math.Max(1, stepCount / 4);
            for (int i = 0; i <= stepCount; i++)
            {
                if (i == 0 || i == stepCount || i % postStride == 0)
                {
                    double t = (double)i / stepCount;
                    double x = run * t;
                    double z = rise * t;
                    AddMember(parts, "斜梯栏杆立柱", pipeProf,
                        new Point3d(x, 0, z), new Point3d(x, 0, z + rH));
                    AddMember(parts, "斜梯栏杆立柱", pipeProf,
                        new Point3d(x, width, z), new Point3d(x, width, z + rH));
                }
            }

            // 双侧连续顶部斜扶手与中部斜横杆（端头收齐到首尾立柱中心）
            AddMember(parts, "左侧顶部扶手", pipeProf,
                new Point3d(0, 0, rH), new Point3d(run, 0, rise + rH));
            AddMember(parts, "右侧顶部扶手", pipeProf,
                new Point3d(0, width, rH), new Point3d(run, width, rise + rH));
            AddMember(parts, "左侧中部横杆", pipeProf,
                new Point3d(0, 0, rH * 0.52), new Point3d(run, 0, rise + rH * 0.52));
            AddMember(parts, "右侧中部横杆", pipeProf,
                new Point3d(0, width, rH * 0.52), new Point3d(run, width, rise + rH * 0.52));

            // 柱底连接板
            AddBasePlate(parts, "梯脚底板", new Point3d(0, 0, 0), 180, 120, basePlateT);
            AddBasePlate(parts, "梯脚底板", new Point3d(0, width, 0), 180, 120, basePlateT);
        }

        // ==================== 13. 带安全护笼钢直梯 (GB 4053.1) ====================
        private static void BuildSafetyCagedLadderParts(
            List<SolidMemberPart> parts,
            SectionProfile stileProf,
            SectionProfile hoopProf,
            SectionProfile rungProf,
            double ladderWidth,
            double cageDepth,
            double climbHeight,
            double cageStartZ)
        {
            double w = Math.Max(ladderWidth, 500.0);
            double h = Math.Max(climbHeight, 2600.0);
            double topExt = 1100.0;
            SectionProfile pipeStile = SectionCatalogService.GetByName("P48x3.5");
            SectionProfile pipeRung = SectionCatalogService.GetByName("P32x3.2");

            // 两侧直梯立管 (直通至平台上方 1100mm) + 梯脚锚固底板
            AddMember(parts, "直梯左侧立管", pipeStile, new Point3d(0, 0, 12.0), new Point3d(0, 0, h + topExt));
            AddMember(parts, "直梯右侧立管", pipeStile, new Point3d(w, 0, 12.0), new Point3d(w, 0, h + topExt));
            AddBasePlate(parts, "直梯柱脚底板", new Point3d(0, 0, 0), 120, 120, 12);
            AddBasePlate(parts, "直梯柱脚底板", new Point3d(w, 0, 0), 120, 120, 12);

            // 水平防滑踏棍 (@300mm，止于两侧立管内侧，不穿破立管外表面)
            int rungCount = Math.Max(4, (int)(h / 300.0));
            for (int i = 1; i <= rungCount; i++)
            {
                double z = i * 300.0;
                AddMember(parts, "直梯踏棍", pipeRung, new Point3d(0, 0, z), new Point3d(w, 0, z));
            }

            // 安全护笼 (当爬高 >= 2200mm 时，从 cageStartZ 向上设置护笼圆弧箍与竖向连接扁钢)
            double startZ = Math.Min(Math.Max(cageStartZ, 2000.0), h - 400.0);
            double cageR = Math.Max(cageDepth * 0.5, 350.0);
            double centerX = w * 0.5;
            double centerY = -cageR * 0.85;

            int hoopCount = Math.Min(6, Math.Max(2, (int)((h + topExt - startZ) / 1100.0) + 1));
            int arcSegs = 8;
            var cageAngles = new double[arcSegs + 1];
            for (int k = 0; k <= arcSegs; k++)
            {
                // 从右立管 (angle = 0.15*PI) 绕背侧圆弧到左立管 (angle = -1.15*PI)
                cageAngles[k] = 0.15 * Math.PI - (1.30 * Math.PI * k / arcSegs);
            }

            for (int j = 0; j < hoopCount; j++)
            {
                double hz = startZ + (h + topExt - startZ) * j / Math.Max(1, hoopCount - 1);
                var hoop = new List<Point3d>();
                int samples = 24;
                double a0 = cageAngles[0];
                double a1 = cageAngles[arcSegs];
                for (int k = 0; k <= samples; k++)
                {
                    double ang = a0 + (a1 - a0) * k / samples;
                    hoop.Add(new Point3d(centerX + cageR * Math.Cos(ang), centerY + cageR * Math.Sin(ang), hz));
                }
                AddContinuousMember(parts, "护笼横箍", pipeRung, hoop, bendRadius: 0.0, smooth: true, closed: false);
                Point3d rightStile = new Point3d(w, 0, hz);
                Point3d leftStile = new Point3d(0, 0, hz);
                if (rightStile.DistanceTo(hoop[0]) > 20.0)
                    AddMember(parts, "护笼横箍接头", pipeRung, rightStile, hoop[0]);
                if (leftStile.DistanceTo(hoop[hoop.Count - 1]) > 20.0)
                    AddMember(parts, "护笼横箍接头", pipeRung, hoop[hoop.Count - 1], leftStile);
            }

            // 护笼纵向立条 (5 根纵向立杆连接所有护笼横箍，上下平齐于首末护笼箍)
            for (int k = 1; k < arcSegs; k += 2)
            {
                double ang = cageAngles[k];
                double vx = centerX + cageR * Math.Cos(ang);
                double vy = centerY + cageR * Math.Sin(ang);
                AddMember(parts, "护笼纵向立杆", pipeRung,
                    new Point3d(vx, vy, startZ),
                    new Point3d(vx, vy, h + topExt));
            }
        }

        // ==================== 14. 平台连续安全栏杆扶手 (GB 4053.3，支持两点线性动态绘制) ====================
        private static void BuildHandrailGuardrailParts(
            List<SolidMemberPart> parts,
            SectionProfile postProf,
            SectionProfile railProf,
            SectionProfile subProf,
            double totalLength,
            double handrailHeight,
            double maxPostSpacing,
            bool skipStartPost = false)
        {
            double len = Math.Max(totalLength, 400.0);
            double h = Math.Max(handrailHeight, 1050.0);
            double spacing = Math.Max(maxPostSpacing, 900.0);
            if (spacing > 1500.0) spacing = 1100.0;
            double plateT = 12.0;

            List<double> postOffsets = HandrailChainMath.ComputePostOffsets(len, spacing, skipStartPost);

            foreach (double x in postOffsets)
            {
                AddMember(parts, "栏杆立柱", postProf,
                    new Point3d(x, 0, plateT), new Point3d(x, 0, h));
                AddBasePlate(parts, "立柱法兰底板", new Point3d(x, 0, 0), 120, 120, plateT);
            }

            // 顶部连续扶手管 + 中横杆 + 底部踢脚扁钢（收齐到首尾立柱中心）
            AddMember(parts, "顶部连续扶手", railProf,
                new Point3d(0, 0, h), new Point3d(len, 0, h));
            AddMember(parts, "中部安全横杆", railProf,
                new Point3d(0, 0, h * 0.52), new Point3d(len, 0, h * 0.52));
            AddBasePlate(parts, "底部踢脚板(100x6)",
                new Point3d(len * 0.5, 0, plateT), len, 6.0, 100.0);
        }

        // ==================== 15. 线性单根型钢构件 (钢梁/钢柱/斜撑，支持两点三维动态绘制，新增) ====================
        private static void BuildLinearSteelMemberParts(
            List<SolidMemberPart> parts,
            SectionProfile mainProf,
            double horizontalProjLen,
            double deltaZ,
            SteelStructureParams p)
        {
            double alignY = GetPlanBaselineOffset(p, mainProf);
            double alignZ = GetSectionAlignOffset(p, mainProf);
            Point3d pStart = new Point3d(0, alignY, alignZ);
            Point3d pEnd = new Point3d(Math.Max(horizontalProjLen, 50.0), alignY, deltaZ + alignZ);
            Vector3d? preferredXDir = SectionSolidBuilder.GetPreferredXDirForOrientation(pEnd - pStart, p.SectionOrientation);
            AddMember(parts, "主型钢杆件", mainProf, pStart, pEnd, preferredXDir);

            if (p.BaseType != ColumnBaseType.None)
            {
                ColumnBaseBuilder.AddColumnBase(parts, new Point3d(0, alignY, 0), mainProf, p);
            }
        }

        // ==================== 15.1 型钢立柱（单点放置，沿 +Z 拉伸） ====================
        private static void BuildSteelColumnParts(
            List<SolidMemberPart> parts,
            SectionProfile mainProf,
            double height,
            SteelStructureParams p)
        {
            double plateT = p.BaseType == ColumnBaseType.None ? 0.0 : ColumnBaseBuilder.GetEffectivePlateThickness(p);
            double top = Math.Max(height, plateT + 100.0);
            AddMember(parts, "型钢立柱", mainProf,
                new Point3d(0, 0, plateT), new Point3d(0, 0, top));

            if (p.BaseType != ColumnBaseType.None)
            {
                ColumnBaseBuilder.AddColumnBase(parts, Point3d.Origin, mainProf, p);
            }
        }

        // ==================== 15.2 参数化钢板（矩形/异形多边形，水平/竖向，普通/花纹钢板） ====================

        /// <summary>
        /// 将平面基准路径展开为瓦楞/折板中心线（当波高与波长均大于 0 时按梯形折板波纹生成）。
        /// </summary>
        public static List<Point2d> BuildCorrugatedCenterline(IList<Point2d> basePath, double waveHeight, double waveLength)
        {
            var result = new List<Point2d>();
            if (basePath == null || basePath.Count < 2) return result;
            if (waveHeight <= 1.0 || waveLength <= 5.0)
            {
                result.AddRange(basePath);
                return result;
            }

            double halfAmp = waveHeight * 0.5;
            for (int seg = 0; seg < basePath.Count - 1; seg++)
            {
                Point2d a = basePath[seg];
                Point2d b = basePath[seg + 1];
                double dx = b.X - a.X;
                double dy = b.Y - a.Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1.0) continue;

                double tx = dx / len;
                double ty = dy / len;
                double nx = -ty;
                double ny = tx;

                int waves = Math.Max(1, (int)Math.Round(len / waveLength));
                double actualWl = len / waves;
                if (result.Count == 0) result.Add(a);

                for (int w = 0; w < waves; w++)
                {
                    double s0 = w * actualWl;
                    double s1 = s0 + actualWl * 0.15;
                    double s2 = s0 + actualWl * 0.35;
                    double s3 = s0 + actualWl * 0.65;
                    double s4 = s0 + actualWl * 0.85;
                    double s5 = (w + 1) * actualWl;

                    result.Add(new Point2d(a.X + tx * s1 + nx * halfAmp, a.Y + ty * s1 + ny * halfAmp));
                    result.Add(new Point2d(a.X + tx * s2 + nx * halfAmp, a.Y + ty * s2 + ny * halfAmp));
                    result.Add(new Point2d(a.X + tx * s3 - nx * halfAmp, a.Y + ty * s3 - ny * halfAmp));
                    result.Add(new Point2d(a.X + tx * s4 - nx * halfAmp, a.Y + ty * s4 - ny * halfAmp));
                    result.Add(new Point2d(a.X + tx * s5, a.Y + ty * s5));
                }
            }
            return result.Count >= 2 ? result : new List<Point2d>(basePath);
        }

        /// <summary>
        /// 按板厚与平面基线对齐方式（中心/左侧/右侧）将二维折线中心线偏置生成闭合带状轮廓多边形。
        /// </summary>
        /// <summary>生成三角堰板在 (X=堰长, Y=堰高) 局部平面的带 V 型缺口闭合轮廓点。</summary>
        private static List<Point2d> BuildTriangularWeirContour(
            double len, double height, double notchWidth, double notchDepth, int notchCount)
        {
            double l = Math.Max(100.0, len);
            double h = Math.Max(80.0, height);
            int n = Math.Max(1, Math.Min(20, notchCount));
            double nw = Math.Max(30.0, Math.Min(notchWidth, (l * 0.85) / n));
            double nd = Math.Max(15.0, Math.Min(notchDepth, h - 20.0));
            double pitch = l / n;

            var pts = new List<Point2d>(4 + n * 3)
            {
                new Point2d(0.0, 0.0),
                new Point2d(l, 0.0),
                new Point2d(l, h)
            };

            for (int i = n - 1; i >= 0; i--)
            {
                double cx = (i + 0.5) * pitch;
                double xRight = Math.Min(l - 2.0, cx + nw * 0.5);
                double xLeft = Math.Max(2.0, cx - nw * 0.5);
                if (xRight - xLeft < 10.0) continue;
                pts.Add(new Point2d(xRight, h));
                pts.Add(new Point2d(cx, h - nd));
                pts.Add(new Point2d(xLeft, h));
            }

            pts.Add(new Point2d(0.0, h));
            return pts;
        }

        private static Solid3d TryCreateRectFrustumLoft(
            double bottomW,
            double bottomL,
            double zBot,
            double topW,
            double topL,
            double zTop)
        {
            if (bottomW < 5.0 || bottomL < 5.0 || topW < 5.0 || topL < 5.0 || zTop - zBot < 5.0)
                return null;

            Region botReg = null;
            Region topReg = null;
            try
            {
                using (Polyline plBot = new Polyline(4))
                using (Polyline plTop = new Polyline(4))
                {
                    plBot.AddVertexAt(0, new Point2d(-bottomW * 0.5, -bottomL * 0.5), 0, 0, 0);
                    plBot.AddVertexAt(1, new Point2d(bottomW * 0.5, -bottomL * 0.5), 0, 0, 0);
                    plBot.AddVertexAt(2, new Point2d(bottomW * 0.5, bottomL * 0.5), 0, 0, 0);
                    plBot.AddVertexAt(3, new Point2d(-bottomW * 0.5, bottomL * 0.5), 0, 0, 0);
                    plBot.Closed = true;
                    plBot.Elevation = zBot;

                    plTop.AddVertexAt(0, new Point2d(-topW * 0.5, -topL * 0.5), 0, 0, 0);
                    plTop.AddVertexAt(1, new Point2d(topW * 0.5, -topL * 0.5), 0, 0, 0);
                    plTop.AddVertexAt(2, new Point2d(topW * 0.5, topL * 0.5), 0, 0, 0);
                    plTop.AddVertexAt(3, new Point2d(-topW * 0.5, topL * 0.5), 0, 0, 0);
                    plTop.Closed = true;
                    plTop.Elevation = zTop;

                    var botCurves = new DBObjectCollection { plBot };
                    var topCurves = new DBObjectCollection { plTop };
                    DBObjectCollection botRegs = Region.CreateFromCurves(botCurves);
                    DBObjectCollection topRegs = Region.CreateFromCurves(topCurves);
                    if (botRegs == null || botRegs.Count == 0 || topRegs == null || topRegs.Count == 0)
                        return null;

                    botReg = botRegs[0] as Region;
                    topReg = topRegs[0] as Region;
                    for (int i = 1; i < botRegs.Count; i++) try { botRegs[i].Dispose(); } catch { }
                    for (int i = 1; i < topRegs.Count; i++) try { topRegs[i].Dispose(); } catch { }
                    if (botReg == null || topReg == null) return null;

                    Solid3d solid = new Solid3d();
                    solid.SetDatabaseDefaults();
                    solid.CreateLoftedSolid(new Entity[] { botReg, topReg }, new Entity[0], null, new LoftOptions());
                    return solid;
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                try { botReg?.Dispose(); } catch { }
                try { topReg?.Dispose(); } catch { }
            }
        }

        private static Solid3d TryCreateHollowRectFrustumShell(
            double tw,
            double tl,
            double bw,
            double bl,
            double hh,
            double th)
        {
            double dxSlope = Math.Max(0.0, (tw - bw) * 0.5);
            double dySlope = Math.Max(0.0, (tl - bl) * 0.5);
            double sinAlphaX = hh / Math.Sqrt(dxSlope * dxSlope + hh * hh);
            double sinAlphaY = hh / Math.Sqrt(dySlope * dySlope + hh * hh);
            double tHorizX = th / Math.Max(0.15, sinAlphaX);
            double tHorizY = th / Math.Max(0.15, sinAlphaY);

            // 外四棱台（精确沿法向加厚，四角自然斜接共棱）
            Solid3d outer = TryCreateRectFrustumLoft(
                bw + 2.0 * tHorizX, bl + 2.0 * tHorizY, 0.0,
                tw + 2.0 * tHorizX, tl + 2.0 * tHorizY, hh);
            if (outer == null) return null;

            // 内腔四棱台上下略延伸 5mm，确保布尔差集干净贯通上下口且无共面伪影
            double ext = 5.0;
            double bwIn = Math.Max(20.0, bw - (tw - bw) * (ext / hh));
            double blIn = Math.Max(20.0, bl - (tl - bl) * (ext / hh));
            double twIn = tw + (tw - bw) * (ext / hh);
            double tlIn = tl + (tl - bl) * (ext / hh);

            Solid3d inner = TryCreateRectFrustumLoft(bwIn, blIn, -ext, twIn, tlIn, hh + ext);
            if (inner == null)
            {
                try { outer.Dispose(); } catch { }
                return null;
            }

            try
            {
                outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                inner.Dispose();
                return outer;
            }
            catch
            {
                try { inner.Dispose(); } catch { }
                try { outer.Dispose(); } catch { }
                return null;
            }
        }

        public static List<Point2d> ResolvePathExtrudedBasePath(SteelStructureParams p)
        {
            List<Point2d> pts = p?.GetPlateContourPoints();
            if (pts != null && pts.Count >= 2) return pts;
            double span = Math.Max(100.0, p?.Span ?? 2000.0);
            return new List<Point2d> { new Point2d(0.0, 0.0), new Point2d(span, 0.0) };
        }

        public static List<Point2d> BuildPathExtrudedPlateFootprint(
            IList<Point2d> basePath,
            double thickness,
            PlanBaselineAlignment planAlign,
            double waveHeight,
            double waveLength,
            out double expandedLength)
        {
            expandedLength = 0.0;
            var footprint = new List<Point2d>();
            if (basePath == null || basePath.Count < 2) return footprint;

            double th = Math.Max(2.0, thickness);
            double safeWl = waveHeight > 1.0 ? Math.Max(waveLength, th * 4.0) : waveLength;
            List<Point2d> center = BuildCorrugatedCenterline(basePath, waveHeight, safeWl);
            if (center.Count < 2) return footprint;

            var pts = new List<Point2d>(center.Count) { center[0] };
            for (int i = 1; i < center.Count; i++)
            {
                if (center[i].GetDistanceTo(pts[pts.Count - 1]) > 0.5)
                {
                    expandedLength += center[i].GetDistanceTo(pts[pts.Count - 1]);
                    pts.Add(center[i]);
                }
            }
            if (pts.Count < 2) return footprint;

            double leftOff = planAlign == PlanBaselineAlignment.Left ? 0.0
                : planAlign == PlanBaselineAlignment.Right ? th : th * 0.5;
            double rightOff = leftOff - th;

            int n = pts.Count;
            var leftEdge = new List<Point2d>(n);
            var rightEdge = new List<Point2d>(n);

            for (int i = 0; i < n; i++)
            {
                Vector2d nVec;
                double miterScale = 1.0;
                if (i == 0)
                {
                    Vector2d t = (pts[1] - pts[0]).GetNormal();
                    nVec = new Vector2d(-t.Y, t.X);
                }
                else if (i == n - 1)
                {
                    Vector2d t = (pts[n - 1] - pts[n - 2]).GetNormal();
                    nVec = new Vector2d(-t.Y, t.X);
                }
                else
                {
                    Vector2d tPrev = (pts[i] - pts[i - 1]).GetNormal();
                    Vector2d tNext = (pts[i + 1] - pts[i]).GetNormal();
                    Vector2d nPrev = new Vector2d(-tPrev.Y, tPrev.X);
                    Vector2d nNext = new Vector2d(-tNext.Y, tNext.X);
                    Vector2d sum = nPrev + nNext;
                    if (sum.Length < 1e-4)
                    {
                        nVec = nPrev;
                    }
                    else
                    {
                        nVec = sum.GetNormal();
                        double denom = nVec.DotProduct(nPrev);
                        miterScale = Math.Abs(denom) > 0.35 ? Math.Min(2.0, 1.0 / denom) : 1.0;
                    }
                }

                leftEdge.Add(pts[i] + nVec * (leftOff * miterScale));
                rightEdge.Add(pts[i] + nVec * (rightOff * miterScale));
            }

            footprint.AddRange(leftEdge);
            for (int i = n - 1; i >= 0; i--)
                footprint.Add(rightEdge[i]);
            return footprint;
        }

        private static void BuildSteelPlateParts(List<SolidMemberPart> parts, SteelStructureParams p)
        {
            double th = Math.Max(2.0, p.PlateThickness);
            string roleName = p.PlateSurfaceType == SteelPlateSurfaceType.Checkered ? "花纹钢板" : "钢板";
            string prefix = p.PlateSurfaceType == SteelPlateSurfaceType.Checkered ? "花纹钢板" : "PL";

            if (p.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
            {
                double plateH = Math.Max(10.0, p.Height);
                List<Point2d> foot = BuildPathExtrudedPlateFootprint(
                    ResolvePathExtrudedBasePath(p), th, p.PlanAlign, p.PlateWaveHeight, p.PlateWaveLength, out double expLen);
                if (foot.Count >= 4)
                {
                    Solid3d pathSolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                        foot, plateH, new Point3d(0, 0, plateH * 0.5), Vector3d.XAxis, Vector3d.YAxis);
                    if (pathSolid != null)
                    {
                        bool isWave = p.PlateWaveHeight > 1.0 && p.PlateWaveLength > 5.0;
                        string waveTag = isWave ? $" 瓦楞(H{p.PlateWaveHeight:0.#}/L{p.PlateWaveLength:0.#})" : "";
                        parts.Add(new SolidMemberPart
                        {
                            Solid = pathSolid,
                            RoleName = isWave ? "瓦楞/折板钢板" : roleName,
                            SectionName = $"{prefix}{th:0.#}x{plateH:0.#}x{expLen:0}{waveTag}",
                            IsPlate = true,
                            StartPt = Point3d.Origin,
                            EndPt = new Point3d(Math.Max(10.0, expLen), 0, 0)
                        });
                        return;
                    }
                }
            }

            if (p.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
            {
                double weirLen = Math.Max(100.0, p.Span);
                double weirH = Math.Max(80.0, p.Height);
                int nc = Math.Max(1, p.PlateWeirNotchCount);
                List<Point2d> weirContour = BuildTriangularWeirContour(
                    weirLen, weirH, p.PlateWeirNotchWidth, p.PlateWeirNotchDepth, nc);
                Solid3d weirSolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                    weirContour, th, Point3d.Origin, Vector3d.XAxis, Vector3d.ZAxis);
                if (weirSolid != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = weirSolid,
                        RoleName = "三角堰板",
                        SectionName = $"{prefix}{th:0.#}x{weirH:0.#}x{weirLen:0.#} 三角堰({nc}缺口)",
                        IsPlate = true,
                        StartPt = Point3d.Origin,
                        EndPt = new Point3d(weirLen, 0, 0)
                    });
                    AppendPlateBoltParts(parts, p, 0.0, weirLen, 0.0, Math.Max(30.0, weirH - p.PlateWeirNotchDepth), true, th);
                    return;
                }
            }

            if (p.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
            {
                double tLen = Math.Max(100.0, p.Span);
                double tWid = Math.Max(th * 3.0, p.Length);
                double tH = Math.Max(th * 2.0, p.Height);
                double wallH = Math.Max(10.0, tH - th);
                double innerW = Math.Max(10.0, tWid - th * 2.0);

                // 1. 槽底板
                Solid3d bottom = new Solid3d();
                bottom.SetDatabaseDefaults();
                bottom.CreateBox(tLen, tWid, th);
                bottom.TransformBy(Matrix3d.Displacement(new Vector3d(tLen * 0.5, 0.0, th * 0.5)));
                parts.Add(new SolidMemberPart
                {
                    Solid = bottom,
                    RoleName = "水槽底板",
                    SectionName = $"{prefix}{th:0.#}x{tWid:0.#}x{tLen:0.#}",
                    IsPlate = true,
                    StartPt = Point3d.Origin,
                    EndPt = new Point3d(tLen, 0, 0)
                });

                // 2. 前后两侧壁板
                double sideY = tWid * 0.5 - th * 0.5;
                foreach (double sySign in new[] { -1.0, 1.0 })
                {
                    Solid3d side = new Solid3d();
                    side.SetDatabaseDefaults();
                    side.CreateBox(tLen, th, wallH);
                    side.TransformBy(Matrix3d.Displacement(new Vector3d(tLen * 0.5, sySign * sideY, th + wallH * 0.5)));
                    parts.Add(new SolidMemberPart
                    {
                        Solid = side,
                        RoleName = "水槽侧壁",
                        SectionName = $"{prefix}{th:0.#}x{wallH:0.#}x{tLen:0.#}",
                        IsPlate = true,
                        StartPt = new Point3d(0, sySign * sideY, th),
                        EndPt = new Point3d(tLen, sySign * sideY, th)
                    });
                }

                // 3. 左右两端封板
                foreach (double ex in new[] { th * 0.5, tLen - th * 0.5 })
                {
                    Solid3d endPlate = new Solid3d();
                    endPlate.SetDatabaseDefaults();
                    endPlate.CreateBox(th, innerW, wallH);
                    endPlate.TransformBy(Matrix3d.Displacement(new Vector3d(ex, 0.0, th + wallH * 0.5)));
                    parts.Add(new SolidMemberPart
                    {
                        Solid = endPlate,
                        RoleName = "水槽端板",
                        SectionName = $"{prefix}{th:0.#}x{wallH:0.#}x{innerW:0.#}",
                        IsPlate = true,
                        StartPt = new Point3d(ex, -innerW * 0.5, th),
                        EndPt = new Point3d(ex, innerW * 0.5, th)
                    });
                }
                return;
            }

            if (p.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
            {
                double tw = Math.Max(200.0, p.Span);
                double tl = Math.Max(200.0, p.Length);
                double hh = Math.Max(150.0, p.Height);
                double bw = Math.Max(60.0, Math.Min(tw - th * 2.0, p.PlateBottomWidth));
                double bl = Math.Max(60.0, Math.Min(tl - th * 2.0, p.PlateBottomLength));

                // 精确四棱台空心壳体（外四棱台放样减去内四棱台放样），四角自然斜接无交叉重线
                Solid3d hopperShell = TryCreateHollowRectFrustumShell(tw, tl, bw, bl, hh, th);
                if (hopperShell != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = hopperShell,
                        RoleName = "锥形泥斗壳体",
                        SectionName = $"{prefix}{th:0.#} 泥斗({tw:0}x{tl:0}/{bw:0}x{bl:0} H={hh:0})",
                        IsPlate = true,
                        StartPt = new Point3d(-tw * 0.5, -tl * 0.5, 0.0),
                        EndPt = new Point3d(tw * 0.5, tl * 0.5, hh)
                    });
                    return;
                }

                // 兜底：若极端参数导致放样异常，回退至四面斜板拼接
                Point3d[] top =
                {
                    new Point3d(-tw * 0.5, -tl * 0.5, hh),
                    new Point3d(tw * 0.5, -tl * 0.5, hh),
                    new Point3d(tw * 0.5, tl * 0.5, hh),
                    new Point3d(-tw * 0.5, tl * 0.5, hh)
                };
                Point3d[] bot =
                {
                    new Point3d(-bw * 0.5, -bl * 0.5, 0.0),
                    new Point3d(bw * 0.5, -bl * 0.5, 0.0),
                    new Point3d(bw * 0.5, bl * 0.5, 0.0),
                    new Point3d(-bw * 0.5, bl * 0.5, 0.0)
                };
                string[] sideNames = { "泥斗前斜板", "泥斗右斜板", "泥斗后斜板", "泥斗左斜板" };
                for (int i = 0; i < 4; i++)
                {
                    int next = (i + 1) % 4;
                    Point3d b0 = bot[i], b1 = bot[next], t1 = top[next], t0 = top[i];
                    Vector3d xAxis = (b1 - b0).GetNormal();
                    Vector3d upRaw = t0 - b0;
                    Vector3d yAxis = (upRaw - xAxis * upRaw.DotProduct(xAxis)).GetNormal();
                    Vector3d normal = xAxis.CrossProduct(yAxis).GetNormal();
                    Point3d faceMid = new Point3d((b0.X + b1.X + t1.X + t0.X) * 0.25, (b0.Y + b1.Y + t1.Y + t0.Y) * 0.25, (b0.Z + b1.Z + t1.Z + t0.Z) * 0.25);
                    Vector3d radial = new Vector3d(faceMid.X, faceMid.Y, 0.0);
                    if (radial.Length > 1e-6 && normal.DotProduct(radial) < 0.0)
                    {
                        yAxis = -yAxis;
                        normal = xAxis.CrossProduct(yAxis).GetNormal();
                    }
                    Point3d planeOrigin = b0 + normal * (th * 0.5);
                    var trap2d = new List<Point2d>(4);
                    foreach (Point3d c in new[] { b0, b1, t1, t0 })
                    {
                        Vector3d rel = c - b0;
                        trap2d.Add(new Point2d(rel.DotProduct(xAxis), rel.DotProduct(yAxis)));
                    }
                    Solid3d wallSolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(trap2d, th, planeOrigin, xAxis, yAxis);
                    if (wallSolid != null)
                    {
                        double topEdge = t0.DistanceTo(t1);
                        double slopeH = Math.Abs((t0 - b0).DotProduct(yAxis));
                        parts.Add(new SolidMemberPart
                        {
                            Solid = wallSolid,
                            RoleName = sideNames[i],
                            SectionName = $"{prefix}{th:0.#}x{slopeH:0.#}x{topEdge:0.#}",
                            IsPlate = true,
                            StartPt = b0,
                            EndPt = t1
                        });
                    }
                }
                return;
            }

            if (p.PlateShapeMode == SteelPlateShapeMode.Polygon)
            {
                List<Point2d> contour = p.GetPlateContourPoints();
                if (contour.Count >= 3)
                {
                    Point3d polyOrigin = p.PlateOrientation == SteelPlateOrientation.Vertical
                        ? Point3d.Origin
                        : new Point3d(0, 0, th * 0.5);
                    Vector3d xAxis = Vector3d.XAxis;
                    Vector3d yAxis = p.PlateOrientation == SteelPlateOrientation.Vertical
                        ? Vector3d.ZAxis
                        : Vector3d.YAxis;

                    Solid3d polySolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                        contour, th, polyOrigin, xAxis, yAxis);
                    if (polySolid != null)
                    {
                        double areaM2 = p.ComputePolygonPlateAreaMm2() / 1e6;
                        parts.Add(new SolidMemberPart
                        {
                            Solid = polySolid,
                            RoleName = roleName,
                            SectionName = $"{prefix}{th:0.#} 异形({areaM2:0.###}m2)",
                            IsPlate = true,
                            StartPt = Point3d.Origin,
                            EndPt = p.PlateOrientation == SteelPlateOrientation.Vertical
                                ? new Point3d(Math.Max(10.0, p.Span), 0, 0)
                                : new Point3d(0, 0, th)
                        });
                        AppendPlateBoltParts(
                            parts, p,
                            contour.Min(pt => pt.X), contour.Max(pt => pt.X),
                            contour.Min(pt => pt.Y), contour.Max(pt => pt.Y),
                            p.PlateOrientation == SteelPlateOrientation.Vertical,
                            th);
                        return;
                    }
                }
            }

            if (p.PlateOrientation == SteelPlateOrientation.Vertical)
            {
                double plateLen = Math.Max(10.0, p.Span);
                double plateH = Math.Max(10.0, p.Height);
                Solid3d box = new Solid3d();
                box.SetDatabaseDefaults();
                box.CreateBox(plateLen, th, plateH);
                box.TransformBy(Matrix3d.Displacement(new Vector3d(plateLen * 0.5, 0, plateH * 0.5)));
                parts.Add(new SolidMemberPart
                {
                    Solid = box,
                    RoleName = roleName,
                    SectionName = $"{prefix}{th:0.#}x{plateH:0.#}x{plateLen:0.#}",
                    IsPlate = true,
                    StartPt = Point3d.Origin,
                    EndPt = new Point3d(plateLen, 0, 0)
                });
                AppendPlateBoltParts(parts, p, 0.0, plateLen, 0.0, plateH, true, th);
            }
            else
            {
                double sx = Math.Max(10.0, p.Span);
                double sy = Math.Max(10.0, p.Length);
                Solid3d box = new Solid3d();
                box.SetDatabaseDefaults();
                box.CreateBox(sx, sy, th);
                box.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, th * 0.5)));
                parts.Add(new SolidMemberPart
                {
                    Solid = box,
                    RoleName = roleName,
                    SectionName = $"{prefix}{th:0.#}x{sy:0.#}x{sx:0.#}",
                    IsPlate = true,
                    StartPt = Point3d.Origin,
                    EndPt = new Point3d(0, 0, th)
                });
                AppendPlateBoltParts(parts, p, -sx * 0.5, sx * 0.5, -sy * 0.5, sy * 0.5, false, th);
            }
        }

        /// <summary>
        /// 按行列参数在钢板局部范围生成参数化螺栓实体（六角头 + 螺杆 + 螺母），
        /// 作为钢板零件并入整体实体，并在算量中单独列出螺栓行。
        /// </summary>
        private static void AppendPlateBoltParts(
            List<SolidMemberPart> parts,
            SteelStructureParams p,
            double minX, double maxX,
            double minSecondary, double maxSecondary,
            bool vertical,
            double thickness)
        {
            if (parts == null || p == null || !p.PlateBoltEnabled) return;

            double diameter = Math.Max(8.0, Math.Min(48.0, p.PlateBoltDiameter));
            int columns = Math.Max(1, Math.Min(20, p.PlateBoltColumns));
            int rows = Math.Max(1, Math.Min(20, p.PlateBoltRows));
            if (columns * rows > 200) return;

            double margin = Math.Max(10.0, p.PlateBoltEdgeMargin);
            List<double> xs = BoltGridPositions(minX, maxX, columns, margin);
            List<double> bs = BoltGridPositions(minSecondary, maxSecondary, rows, margin);

            double headHeight = Math.Max(6.0, 0.65 * diameter);
            double boltLength = p.PlateBoltLength > 1.0
                ? Math.Max(p.PlateBoltLength, thickness + 2.0 * diameter)
                : Math.Max(thickness + 2.0 * headHeight, thickness + 1.2 * diameter);
            BoltCatalogItem catalog = BoltCatalogService.GetByDiameter((int)Math.Round(diameter));
            int billLength = p.PlateBoltLength > 1.0
                ? (int)Math.Round(boltLength)
                : BoltCatalogService.ComputeStandardBoltLengthMm(catalog, thickness);
            Vector3d normal = vertical ? Vector3d.YAxis : Vector3d.ZAxis;

            foreach (double x in xs)
            {
                foreach (double b in bs)
                {
                    Point3d origin = vertical
                        ? new Point3d(x, 0.0, b)
                        : new Point3d(x, b, thickness * 0.5);

                    Solid3d bolt = Connection3DSolidBuilder.CreateStandaloneBoltSolid(
                        origin, normal, diameter, boltLength, thickness);
                    if (bolt == null) continue;

                    parts.Add(new SolidMemberPart
                    {
                        Solid = bolt,
                        RoleName = "螺栓",
                        SectionName = $"{catalog.Designation}×{billLength}",
                        StartPt = origin - normal * (billLength * 0.5),
                        EndPt = origin + normal * (billLength * 0.5)
                    });
                }
            }
        }

        private static List<double> BoltGridPositions(double min, double max, int count, double margin)
        {
            var result = new List<double>(count);
            if (count <= 1)
            {
                result.Add((min + max) * 0.5);
                return result;
            }

            double span = max - min;
            double safeMargin = Math.Min(Math.Max(10.0, margin), Math.Max(10.0, span * 0.45));
            double lo = min + safeMargin;
            double hi = max - safeMargin;
            if (hi < lo)
            {
                lo = hi = (min + max) * 0.5;
            }

            double step = (hi - lo) / (count - 1);
            for (int i = 0; i < count; i++) result.Add(lo + step * i);
            return result;
        }

        /// <summary>截面基准对齐：Top 时构件整体下移半高，使顶面贴合目标标高；Bottom 反之（平放时按旋转后有效高度 B 计算）。</summary>
        public static double GetSectionAlignOffset(SteelStructureParams p, SectionProfile prof)
        {
            if (p == null || prof == null) return 0.0;
            if (p.StructureType != ParametricStructureType.LinearSteelMember) return 0.0;
            double effH = SectionSolidBuilder.IsFlatOrientation(p.SectionOrientation) ? prof.B : prof.H;
            switch (p.SectionAlign)
            {
                case SectionAlignment.Top: return -effH * 0.5;
                case SectionAlignment.Bottom: return effH * 0.5;
                default: return 0.0;
            }
        }

        /// <summary>平面基线横向对齐偏移（沿构件局部 +Y 左法向）：Left 时基线贴左边缘，Right 时基线贴右边缘。</summary>
        public static double GetPlanBaselineOffset(SteelStructureParams p, SectionProfile prof)
        {
            if (p == null || prof == null) return 0.0;
            if (p.StructureType != ParametricStructureType.LinearSteelMember) return 0.0;
            double effB = SectionSolidBuilder.IsFlatOrientation(p.SectionOrientation) ? prof.H : prof.B;
            switch (p.PlanAlign)
            {
                case PlanBaselineAlignment.Left: return -effB * 0.5;
                case PlanBaselineAlignment.Right: return effB * 0.5;
                default: return 0.0;
            }
        }

        // ==================== 16. 容器鞍式钢支座 (NB/T 47042) ====================
        private static void BuildVesselSupportParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile webProf,
            SectionProfile ribProf,
            double vesselDia,
            double saddleWidth,
            double centerHeight,
            double wrapAngleDeg)
        {
            double r = Math.Max(vesselDia * 0.5, 500.0);
            double w = Math.Max(saddleWidth, 300.0);
            double h = Math.Max(centerHeight, r * 0.65);
            double baseT = 24.0;
            double halfAngle = Math.Min(Math.Max(wrapAngleDeg, 90.0), 150.0) * 0.5 * Math.PI / 180.0;
            double arcHalfSpan = r * Math.Sin(halfAngle);
            double baseW = Math.Max(r * 1.55, arcHalfSpan * 2.04);

            AddBasePlate(parts, "鞍座底板", new Point3d(0, 0, 0), baseW, w, baseT);

            // 主腹板：底边贴底板(Z=baseT)，顶边精确贴合容器圆弧轮廓
            int arcSegs = 16;
            var webPoly = new List<Point2d>(arcSegs + 3)
            {
                new Point2d(-arcHalfSpan, baseT),
                new Point2d(arcHalfSpan, baseT)
            };
            for (int i = arcSegs; i >= 0; i--)
            {
                double a = -Math.PI * 0.5 - halfAngle + (2.0 * halfAngle * i / arcSegs);
                double px = r * Math.Cos(a);
                double pz = Math.Max(baseT + 40.0, h + r * Math.Sin(a));
                webPoly.Add(new Point2d(px, pz));
            }
            Solid3d curvedWeb = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                webPoly, 20.0, Point3d.Origin, Vector3d.XAxis, Vector3d.ZAxis);
            if (curvedWeb != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = curvedWeb,
                    RoleName = "鞍座主腹板",
                    SectionName = $"PL20x{arcHalfSpan * 2.0:0}",
                    IsPlate = true,
                    StartPt = new Point3d(-arcHalfSpan, 0, baseT),
                    EndPt = new Point3d(arcHalfSpan, 0, baseT)
                });
            }

            // 竖向加劲肋：高度根据所在 X 位置对应的圆弧底面精确贴合
            for (int i = -1; i <= 1; i++)
            {
                double x = i * (arcHalfSpan * 0.58);
                double zArc = h - Math.Sqrt(Math.Max(0.0, r * r - x * x));
                double ribH = Math.Max(40.0, zArc - baseT);
                AddBasePlate(parts, "竖向加劲肋", new Point3d(x, 0, baseT), 16.0, w * 0.88, ribH);
            }

            var saddleArc = new List<Point3d>(arcSegs + 1);
            for (int i = 0; i <= arcSegs; i++)
            {
                double a = -Math.PI * 0.5 - halfAngle + (2.0 * halfAngle * i / arcSegs);
                saddleArc.Add(new Point3d(r * Math.Cos(a), 0, h + r * Math.Sin(a)));
            }
            AddContinuousMember(parts, "弧形鞍面板", webProf, saddleArc, bendRadius: 0.0, smooth: true, closed: false);
        }

        // ==================== 19. 化工塔器环形检修平台 (HG/T 21574) ====================
        private static void BuildTowerCircularPlatformParts(
            List<SolidMemberPart> parts,
            SectionProfile bracketProf,
            SectionProfile ringProf,
            SectionProfile braceProf,
            double towerDia,
            double platformWidth,
            double bracketDropH,
            double sweepAngleDeg)
        {
            double rIn = Math.Max(towerDia * 0.5, 450.0);
            double rOut = rIn + Math.Max(platformWidth, 700.0);
            double dropH = Math.Max(bracketDropH, 600.0);
            double sweepDeg = Math.Min(360.0, Math.Max(60.0, sweepAngleDeg));
            double sweepRad = sweepDeg * Math.PI / 180.0;
            bool isFullCircle = sweepDeg >= 355.0;

            int bracketCount = Math.Max(3, (int)Math.Ceiling(sweepDeg / 40.0) + (isFullCircle ? 0 : 1));
            SectionProfile pipeProf = SectionCatalogService.GetByName("P42x3.5");
            double railH = 1050.0;

            var innerArcPts = new List<Point3d>();
            var outerArcPts = new List<Point3d>();
            var topRailPts = new List<Point3d>();
            var midRailPts = new List<Point3d>();

            int totalSteps = isFullCircle ? bracketCount : bracketCount - 1;
            for (int i = 0; i <= totalSteps; i++)
            {
                double t = (double)i / Math.Max(1, totalSteps);
                double ang = t * sweepRad;
                double cos = Math.Cos(ang), sin = Math.Sin(ang);

                Point3d pIn = new Point3d(rIn * cos, rIn * sin, dropH);
                Point3d pOut = new Point3d(rOut * cos, rOut * sin, dropH);
                Point3d pBraceBot = new Point3d(rIn * cos, rIn * sin, 0);
                Point3d pBraceTop = new Point3d((rIn + (rOut - rIn) * 0.82) * cos, (rIn + (rOut - rIn) * 0.82) * sin, dropH);

                innerArcPts.Add(pIn);
                outerArcPts.Add(pOut);
                topRailPts.Add(new Point3d(rOut * cos, rOut * sin, dropH + railH));
                midRailPts.Add(new Point3d(rOut * cos, rOut * sin, dropH + railH * 0.52));

                if (!isFullCircle || i < totalSteps)
                {
                    AddMember(parts, "塔器悬挑牛腿梁", bracketProf, pIn, pOut);
                    AddMemberExtended(parts, "牛腿斜撑杆", braceProf, pBraceBot, pBraceTop, 20.0);
                    AddMember(parts, "外环栏杆立柱", pipeProf, pOut, new Point3d(pOut.X, pOut.Y, dropH + railH));
                }
            }

            AddContinuousMember(parts, "内环联系梁", ringProf, innerArcPts, 0.0, smooth: true, closed: isFullCircle);
            AddContinuousMember(parts, "外环边梁", ringProf, outerArcPts, 0.0, smooth: true, closed: isFullCircle);
            AddContinuousMember(parts, "外环顶部扶手", pipeProf, topRailPts, 0.0, smooth: true, closed: isFullCircle);
            AddContinuousMember(parts, "外环中部横杆", pipeProf, midRailPts, 0.0, smooth: true, closed: isFullCircle);
        }

        // ==================== 20. 立式塔器/容器钢裙座 (NB/T 47041) ====================
        private static void BuildVerticalVesselSkirtParts(
            List<SolidMemberPart> parts,
            SectionProfile shellRefProf,
            SectionProfile ringRefProf,
            SectionProfile gussetRefProf,
            double skirtOuterDia,
            double baseRingWidth,
            double skirtHeight,
            double manholeDia,
            int gussetCount)
        {
            double rOut = Math.Max(skirtOuterDia * 0.5, 450.0);
            double wallT = Math.Max(14.0, Math.Min(32.0, shellRefProf.Tw * 2.0));
            double rIn = Math.Max(100.0, rOut - wallT);
            double ringW = Math.Max(baseRingWidth, 180.0);
            double baseRingT = 28.0;
            double chairH = 260.0;

            // 1. 基础底环板 (Base Ring)
            Solid3d baseRing = new Solid3d();
            baseRing.SetDatabaseDefaults();
            baseRing.CreateFrustum(baseRingT, rOut + ringW * 0.65, rOut + ringW * 0.65, rOut + ringW * 0.65);
            baseRing.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, baseRingT * 0.5)));
            using (Solid3d innerCut = new Solid3d())
            {
                innerCut.SetDatabaseDefaults();
                innerCut.CreateFrustum(baseRingT + 10.0, Math.Max(50.0, rIn - ringW * 0.35), Math.Max(50.0, rIn - ringW * 0.35), Math.Max(50.0, rIn - ringW * 0.35));
                innerCut.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, baseRingT * 0.5)));
                baseRing.BooleanOperation(BooleanOperationType.BoolSubtract, innerCut);
            }

            // 2. 裙座主圆筒体 (Skirt Cylinder) + 侧面引出管检查孔
            Solid3d skirtShell = new Solid3d();
            skirtShell.SetDatabaseDefaults();
            skirtShell.CreateFrustum(skirtHeight, rOut, rOut, rOut);
            skirtShell.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, skirtHeight * 0.5)));
            using (Solid3d shellCore = new Solid3d())
            {
                shellCore.SetDatabaseDefaults();
                shellCore.CreateFrustum(skirtHeight + 10.0, rIn, rIn, rIn);
                shellCore.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, skirtHeight * 0.5)));
                skirtShell.BooleanOperation(BooleanOperationType.BoolSubtract, shellCore);
            }

            double holeR = Math.Min(Math.Max(manholeDia * 0.5, 180.0), Math.Min(rOut * 0.45, skirtHeight * 0.22));
            double holeZ = Math.Max(chairH + holeR + 150.0, skirtHeight * 0.38);
            using (Solid3d holeCut = new Solid3d())
            {
                holeCut.SetDatabaseDefaults();
                holeCut.CreateFrustum(rOut * 2.4, holeR, holeR, holeR);
                holeCut.TransformBy(Matrix3d.Rotation(Math.PI * 0.5, Vector3d.YAxis, Point3d.Origin));
                holeCut.TransformBy(Matrix3d.Displacement(new Vector3d(rOut * 0.5, 0, holeZ)));
                try { skirtShell.BooleanOperation(BooleanOperationType.BoolSubtract, holeCut); } catch { }
            }

            parts.Add(new SolidMemberPart
            {
                Solid = baseRing,
                RoleName = "地脚螺栓底环板",
                SectionName = $"PL{baseRingT:0}x{ringW:0}",
                IsPlate = true,
                StartPt = Point3d.Origin,
                EndPt = new Point3d(0, 0, baseRingT)
            });

            parts.Add(new SolidMemberPart
            {
                Solid = skirtShell,
                RoleName = "裙座圆筒体",
                SectionName = $"DN{skirtOuterDia:0}x{wallT:0}",
                IsPlate = true,
                StartPt = new Point3d(0, 0, baseRingT),
                EndPt = new Point3d(0, 0, skirtHeight)
            });

            // 3. 顶部盖环板 (Anchor Chair Top Ring)
            double chairReach = ringW * 0.58;
            double chairTopT = 20.0;
            Solid3d topRing = new Solid3d();
            topRing.SetDatabaseDefaults();
            topRing.CreateFrustum(chairTopT, rOut + chairReach, rOut + chairReach, rOut + chairReach);
            topRing.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, baseRingT + chairH + chairTopT * 0.5)));
            using (Solid3d topInner = new Solid3d())
            {
                topInner.SetDatabaseDefaults();
                topInner.CreateFrustum(chairTopT + 10.0, rOut - 2.0, rOut - 2.0, rOut - 2.0);
                topInner.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, baseRingT + chairH + chairTopT * 0.5)));
                topRing.BooleanOperation(BooleanOperationType.BoolSubtract, topInner);
            }
            parts.Add(new SolidMemberPart
            {
                Solid = topRing,
                RoleName = "地脚螺栓盖环板",
                SectionName = $"PL{chairTopT:0}x{chairReach:0}",
                IsPlate = true,
                StartPt = new Point3d(0, 0, baseRingT + chairH),
                EndPt = new Point3d(0, 0, baseRingT + chairH + chairTopT)
            });

            // 4. 地脚螺栓座梯形加劲筋板 (Anchor Chair Gussets)
            int nGussets = Math.Max(8, Math.Min(24, gussetCount));
            for (int i = 0; i < nGussets; i++)
            {
                double ang = 2.0 * Math.PI * i / nGussets;
                Vector3d radial = new Vector3d(Math.Cos(ang), Math.Sin(ang), 0);
                Point3d origin = new Point3d((rOut - 2.0) * radial.X, (rOut - 2.0) * radial.Y, baseRingT);
                var poly = new List<Point2d>
                {
                    new Point2d(0, 0),
                    new Point2d(chairReach + 4.0, 0),
                    new Point2d(chairReach * 0.88, chairH),
                    new Point2d(0, chairH)
                };
                Solid3d gusset = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                    poly, 16.0, origin, radial, Vector3d.ZAxis);
                if (gusset != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = gusset,
                        RoleName = "座圈竖向筋板",
                        SectionName = $"PL16x{chairReach:0}x{chairH:0}",
                        IsPlate = true,
                        StartPt = origin,
                        EndPt = origin + new Vector3d(0, 0, chairH)
                    });
                }
            }
        }

        // ==================== 21. 化工管道加劲管托/支座 (HG/T 21629) ====================
        private static void BuildPipeShoeSupportParts(
            List<SolidMemberPart> parts,
            SectionProfile mainProf,
            SectionProfile clampProf,
            SectionProfile ribProf,
            double pipeOuterDia,
            double shoeLength,
            double centerElevationH,
            double basePlateWidth)
        {
            double rPipe = Math.Max(pipeOuterDia * 0.5, 80.0);
            double len = Math.Max(shoeLength, 250.0);
            double hCenter = Math.Max(centerElevationH, rPipe + 120.0);
            double baseW = Math.Max(basePlateWidth, rPipe * 1.25);
            double baseT = 16.0;
            double webH = Math.Max(60.0, hCenter - rPipe - baseT);

            // 1. 底部滑动底板
            AddBasePlate(parts, "管托滑动底板", new Point3d(0, 0, 0), baseW, len, baseT);
            // 2. 纵向主腹板（贴合弧形鞍板底面）
            AddBasePlate(parts, "管托纵向主腹板", new Point3d(0, 0, baseT), 14.0, len * 0.96, webH);
            // 3. 横向双梯形加劲肋板（下宽上窄，顶部贴合管道弧底）
            foreach (double yOff in new[] { -len * 0.32, len * 0.32 })
            {
                double ribBotHalf = baseW * 0.43;
                double ribTopHalf = Math.Max(30.0, Math.Min(ribBotHalf * 0.72, rPipe * 0.55));
                var ribPoly = new List<Point2d>
                {
                    new Point2d(-ribBotHalf, baseT),
                    new Point2d(ribBotHalf, baseT),
                    new Point2d(ribTopHalf, baseT + webH),
                    new Point2d(-ribTopHalf, baseT + webH)
                };
                Solid3d rib = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                    ribPoly, 12.0, new Point3d(0, yOff, 0), Vector3d.XAxis, Vector3d.ZAxis);
                if (rib != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = rib,
                        RoleName = "管托横向加劲肋",
                        SectionName = $"PL12x{baseW * 0.86:0}x{webH:0}",
                        IsPlate = true,
                        StartPt = new Point3d(0, yOff, baseT),
                        EndPt = new Point3d(0, yOff, baseT + webH)
                    });
                }
            }

            // 4. 顶部弧形鞍板与双管卡 (Clamps)
            int segs = 12;
            var lowerArc = new List<Point3d>();
            var upperClamp = new List<Point3d>();
            for (int i = 0; i <= segs; i++)
            {
                double aLow = -Math.PI * 0.85 + (Math.PI * 0.70 * i / segs);
                lowerArc.Add(new Point3d(rPipe * Math.Cos(aLow), 0, hCenter + rPipe * Math.Sin(aLow)));

                double aUp = -Math.PI * 0.15 + (Math.PI * 1.30 * i / segs);
                upperClamp.Add(new Point3d((rPipe + 12.0) * Math.Cos(aUp), 0, hCenter + (rPipe + 12.0) * Math.Sin(aUp)));
            }
            AddContinuousMember(parts, "弧形承重鞍板", clampProf, lowerArc, 0.0, smooth: true, closed: false);
            AddContinuousMember(parts, "重型双螺栓管卡", ribProf, upperClamp, 0.0, smooth: true, closed: false);
        }

        // ==================== 22. 储罐拱顶环形安全栏杆 (SH/T 3070) ====================
        private static void BuildTankRoofHandrailParts(
            List<SolidMemberPart> parts,
            SectionProfile postProf,
            SectionProfile railProf,
            double tankDia,
            double handrailH,
            double sweepAngleDeg,
            bool skipStartPost = false)
        {
            double r = Math.Max(tankDia * 0.5, 600.0);
            double h = Math.Max(handrailH, 1050.0);
            double plateT = 12.0;
            double sweepDeg = Math.Min(360.0, Math.Max(60.0, sweepAngleDeg));
            double sweepRad = sweepDeg * Math.PI / 180.0;
            bool isClosed = sweepDeg >= 355.0;

            double arcLen = r * sweepRad;
            double effectiveMaxSpacing = Math.Min(1100.0, arcLen / (isClosed ? 4.0 : 3.0));
            List<double> railOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, false);
            List<double> postOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, skipStartPost && !isClosed);

            var topPts = new List<Point3d>();
            var midPts = new List<Point3d>();

            foreach (double offset in railOffsets)
            {
                double a = arcLen > 1e-6 ? sweepRad * (offset / arcLen) : 0.0;
                double x = r * Math.Cos(a), y = r * Math.Sin(a);
                topPts.Add(new Point3d(x, y, h));
                midPts.Add(new Point3d(x, y, plateT + (h - plateT) * 0.5));
            }

            int postLimit = isClosed ? Math.Max(0, postOffsets.Count - 1) : postOffsets.Count;
            for (int i = 0; i < postLimit; i++)
            {
                double a = arcLen > 1e-6 ? sweepRad * (postOffsets[i] / arcLen) : 0.0;
                double x = r * Math.Cos(a), y = r * Math.Sin(a);
                AddMember(parts, "罐顶栏杆立柱", postProf, new Point3d(x, y, plateT), new Point3d(x, y, h));
                AddBasePlate(parts, "立柱连接底板", new Point3d(x, y, 0), 120, 120, plateT);
            }

            AddContinuousMember(parts, "环形顶部扶手", railProf, topPts, 0.0, smooth: true, closed: isClosed);
            AddContinuousMember(parts, "环形中部横杆", railProf, midPts, 0.0, smooth: true, closed: isClosed);
        }

        // ==================== 23. 变电站A字型龙门构架 (DL/T 5218) ====================
        private static void BuildSubstationGantryFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile legProf,
            SectionProfile chordProf,
            SectionProfile webProf,
            double gantrySpan,
            double legBaseSpread,
            double beamElevationH,
            double lightningRodH)
        {
            double halfSpread = Math.Max(legBaseSpread * 0.5, 650.0);
            double beamDepth = Math.Max(900.0, gantrySpan * 0.08);
            double rodH = Math.Max(lightningRodH, 1500.0);
            double basePlateT = 24.0;

            // 左右两榀 A 字型双肢钢管构架柱（斜腿由 SteelJointService 切平于底板顶面与顶点）
            foreach (double x in new[] { 0.0, gantrySpan })
            {
                Point3d legFront = new Point3d(x, -halfSpread, basePlateT);
                Point3d legBack = new Point3d(x, halfSpread, basePlateT);
                Point3d apex = new Point3d(x, 0, beamElevationH);

                int idxF = parts.Count;
                AddMemberExtended(parts, "A字柱斜腿主材", legProf, legFront, apex, 25.0);
                if (parts.Count > idxF)
                    SteelJointService.TrimMemberToPlane(parts[idxF], new Point3d(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);

                int idxB = parts.Count;
                AddMemberExtended(parts, "A字柱斜腿主材", legProf, legBack, apex, 25.0);
                if (parts.Count > idxB)
                    SteelJointService.TrimMemberToPlane(parts[idxB], new Point3d(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);

                AddBasePlate(parts, "构架柱法兰底板", new Point3d(x, -halfSpread, 0), legProf.H + 140, legProf.B + 140, basePlateT);
                AddBasePlate(parts, "构架柱法兰底板", new Point3d(x, halfSpread, 0), legProf.H + 140, legProf.B + 140, basePlateT);

                // A 字柱中部水平横隔杆（由 SteelJointService 主从切平到斜腿）
                for (int k = 1; k <= 3; k++)
                {
                    double t = k / 4.0;
                    double ySpread = halfSpread * (1.0 - t);
                    double zk = beamElevationH * t;
                    AddMemberExtended(parts, "A字柱水平横隔", webProf,
                        new Point3d(x, -ySpread, zk), new Point3d(x, ySpread, zk), 18.0);
                }

                // 柱顶避雷针立杆
                AddMember(parts, "柱顶避雷针架", webProf,
                    apex, new Point3d(x, 0, beamElevationH + rodH));
            }

            // 顶部三角形空间格构挂线横梁
            double wHalf = Math.Max(450.0, beamDepth * 0.45);
            double zBot = beamElevationH - beamDepth;
            double zTop = beamElevationH;

            AddMember(parts, "格构梁上弦杆", chordProf, new Point3d(0, 0, zTop), new Point3d(gantrySpan, 0, zTop));
            AddMember(parts, "格构梁下弦杆", chordProf, new Point3d(0, -wHalf, zBot), new Point3d(gantrySpan, -wHalf, zBot));
            AddMember(parts, "格构梁下弦杆", chordProf, new Point3d(0, wHalf, zBot), new Point3d(gantrySpan, wHalf, zBot));

            int panels = Math.Max(4, (int)Math.Round(gantrySpan / 1600.0));
            double pLen = gantrySpan / panels;
            for (int i = 0; i <= panels; i++)
            {
                double x = i * pLen;
                Point3d pTop = new Point3d(x, 0, zTop);
                Point3d pBotF = new Point3d(x, -wHalf, zBot);
                Point3d pBotB = new Point3d(x, wHalf, zBot);
                AddMemberExtended(parts, "格构梁横隔腹杆", webProf, pBotF, pBotB, 16.0);
                AddMemberExtended(parts, "格构梁斜腹杆", webProf, pBotF, pTop, 16.0);
                AddMemberExtended(parts, "格构梁斜腹杆", webProf, pBotB, pTop, 16.0);
            }
        }

        // ==================== 24. 电力电缆沟多层支架 (DL/T 5221，支持线性绘制) ====================
        private static void BuildCableTrenchSupportParts(
            List<SolidMemberPart> parts,
            SectionProfile postProf,
            SectionProfile armProf,
            SectionProfile groundProf,
            double trenchLength,
            double armWidth,
            double postHeight,
            double tierSpacing,
            int tierCount)
        {
            int postCount = Math.Max(2, (int)Math.Ceiling(trenchLength / 1500.0) + 1);
            double pitch = trenchLength / (postCount - 1);
            int tiers = Math.Max(2, Math.Min(6, tierCount));
            double spacing = Math.Min(Math.Max(tierSpacing, 220.0), (postHeight - 200.0) / tiers);

            for (int i = 0; i < postCount; i++)
            {
                double x = i * pitch;
                // 预埋槽钢立柱
                AddMember(parts, "电缆沟槽钢立柱", postProf, new Point3d(x, 0, 0), new Point3d(x, 0, postHeight));
                AddBasePlate(parts, "预埋锚固板", new Point3d(x, 0, 120), 140, 12, 140);
                AddBasePlate(parts, "预埋锚固板", new Point3d(x, 0, postHeight - 160), 140, 12, 140);

                // 多层悬臂角钢电缆托臂（端头收齐到 armWidth，不向外穿出毛刺）
                for (int t = 0; t < tiers; t++)
                {
                    double zArm = postHeight - 120.0 - t * spacing;
                    if (zArm < 180.0) break;
                    AddMember(parts, "角钢悬臂托臂", armProf,
                        new Point3d(x, 0, zArm), new Point3d(x, armWidth, zArm));
                }
            }

            // 底部纵向贯通接地扁钢汇流排
            AddBasePlate(parts, "纵向接地扁钢(-50x5)", new Point3d(trenchLength * 0.5, 0, 100.0), trenchLength, 8.0, 50.0);
        }

        // ==================== 61. 变电站独立避雷针塔 (DL/T 5218 / DL/T 5457) ====================
        private static void BuildSubstationLightningMastParts(
            List<SolidMemberPart> parts,
            SectionProfile legProf,
            SectionProfile rodProf,
            SectionProfile webProf,
            double baseRootWidth,
            double towerHeight,
            double rodHeight,
            int tierCount)
        {
            double halfBase = Math.Max(baseRootWidth * 0.5, 650.0);
            double halfTop = Math.Max(240.0, halfBase * 0.28);
            int tiers = Math.Max(4, Math.Min(12, tierCount));
            double rodH = Math.Max(rodHeight, 2000.0);
            double basePlateT = 24.0;

            Point3d[] botPts = new[]
            {
                new Point3d(-halfBase, -halfBase, basePlateT),
                new Point3d(halfBase, -halfBase, basePlateT),
                new Point3d(halfBase, halfBase, basePlateT),
                new Point3d(-halfBase, halfBase, basePlateT)
            };
            Point3d[] topPts = new[]
            {
                new Point3d(-halfTop, -halfTop, towerHeight),
                new Point3d(halfTop, -halfTop, towerHeight),
                new Point3d(halfTop, halfTop, towerHeight),
                new Point3d(-halfTop, halfTop, towerHeight)
            };

            // 四肢倾斜塔柱主材 + 柱脚法兰底板
            for (int c = 0; c < 4; c++)
            {
                int idx = parts.Count;
                AddMemberExtended(parts, "避雷针塔斜柱主材", legProf, botPts[c], topPts[c], 25.0);
                if (parts.Count > idx)
                {
                    SteelJointService.TrimMemberToPlane(parts[idx], new Point3d(0, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);
                    SteelJointService.TrimMemberToPlane(parts[idx], new Point3d(0, 0, towerHeight), -Vector3d.ZAxis, LastBuildWarnings);
                }
                AddBasePlate(parts, "塔脚法兰底板", new Point3d(botPts[c].X, botPts[c].Y, 0),
                    legProf.H + 140.0, legProf.B + 140.0, basePlateT);
            }

            // 分层水平横隔与四面斜腹杆
            for (int t = 0; t < tiers; t++)
            {
                double r0 = (double)t / tiers;
                double r1 = (double)(t + 1) / tiers;
                double z0 = basePlateT + (towerHeight - basePlateT) * r0;
                double z1 = basePlateT + (towerHeight - basePlateT) * r1;
                double w0 = halfBase + (halfTop - halfBase) * r0;
                double w1 = halfBase + (halfTop - halfBase) * r1;

                Point3d[] lv0 = new[]
                {
                    new Point3d(-w0, -w0, z0), new Point3d(w0, -w0, z0),
                    new Point3d(w0, w0, z0), new Point3d(-w0, w0, z0)
                };
                Point3d[] lv1 = new[]
                {
                    new Point3d(-w1, -w1, z1), new Point3d(w1, -w1, z1),
                    new Point3d(w1, w1, z1), new Point3d(-w1, w1, z1)
                };

                for (int side = 0; side < 4; side++)
                {
                    int next = (side + 1) % 4;
                    AddMemberExtended(parts, "塔身水平横隔", webProf, lv1[side], lv1[next], 15.0);
                    // 交替单斜杆 / 交叉腹杆
                    AddMemberExtended(parts, "塔身斜腹杆", webProf, lv0[side], lv1[next], 15.0);
                    if (t < 2)
                        AddMemberExtended(parts, "塔身斜腹杆", webProf, lv0[next], lv1[side], 15.0);
                }
            }

            // 塔顶避雷针法兰盘 + 两段式钢管避雷针
            double flangeW = halfTop * 2.0 + 180.0;
            AddBasePlate(parts, "塔顶避雷针法兰", new Point3d(0, 0, towerHeight), flangeW, flangeW, 24.0);
            double lowerRodZ = towerHeight + 24.0 + rodH * 0.62;
            AddMember(parts, "顶部钢管避雷针", rodProf,
                new Point3d(0, 0, towerHeight + 24.0), new Point3d(0, 0, lowerRodZ));
            AddMember(parts, "避雷针尖杆", webProf,
                new Point3d(0, 0, lowerRodZ), new Point3d(0, 0, towerHeight + 24.0 + rodH));
            AddBasePlate(parts, "接地引下线端子", new Point3d(-halfBase - 40.0, 0, 300.0), 80.0, 12.0, 140.0);
        }

        // ==================== 62. 变电站一次设备支架 (DL/T 5218 / DL/T 5457) ====================
        private static void BuildSubstationEquipmentSupportParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double supportSpan,
            double mountWidth,
            double supportHeight,
            double beamCantilever)
        {
            double basePlateT = 20.0;
            double colTopZ = Math.Max(800.0, supportHeight - beamProf.H * 0.5);
            double cant = Math.Max(120.0, Math.Min(450.0, beamCantilever * 0.5));
            double plateW = Math.Max(320.0, mountWidth);

            // 左右双立柱 + 柱脚底板
            foreach (double x in new[] { 0.0, supportSpan })
            {
                AddMember(parts, "一次设备立柱", colProf, new Point3d(x, 0, basePlateT), new Point3d(x, 0, colTopZ));
                AddBasePlate(parts, "设备支架柱脚底板", new Point3d(x, 0, 0),
                    colProf.H + 140.0, colProf.B + 140.0, basePlateT);
            }

            // 顶部设备安装承重梁 + 设备底座法兰板
            AddMember(parts, "设备安装顶梁", beamProf,
                new Point3d(-cant, 0, supportHeight), new Point3d(supportSpan + cant, 0, supportHeight));
            double topPlateZ = supportHeight + beamProf.H * 0.5;
            AddBasePlate(parts, "设备安装法兰板", new Point3d(0, 0, topPlateZ),
                Math.Max(360.0, supportSpan * 0.35), plateW, 16.0);
            if (supportSpan >= 700.0)
            {
                AddBasePlate(parts, "设备安装法兰板", new Point3d(supportSpan, 0, topPlateZ),
                    Math.Max(360.0, supportSpan * 0.35), plateW, 16.0);
            }

            // 中部水平系杆与柱间交叉支撑
            double midZ = supportHeight * 0.52;
            AddMember(parts, "中部水平系杆", braceProf, new Point3d(0, 0, midZ), new Point3d(supportSpan, 0, midZ));
            if (supportSpan >= 650.0)
            {
                AddMemberExtended(parts, "支架斜腹杆", braceProf,
                    new Point3d(0, 0, basePlateT + 80.0), new Point3d(supportSpan, 0, midZ), 12.0);
                AddMemberExtended(parts, "支架斜腹杆", braceProf,
                    new Point3d(supportSpan, 0, basePlateT + 80.0), new Point3d(0, 0, midZ), 12.0);
            }
        }

        // ==================== 63. 变电站管母线支撑架 (DL/T 5218，支持线性绘制) ====================
        private static void BuildSubstationBusbarBridgeParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile insProf,
            double totalLength,
            double phaseSpanWidth,
            double beamElevationH,
            double insulatorHeight,
            int bayCount)
        {
            int frameCount = Math.Max(2, bayCount > 1 ? bayCount + 1 : (int)Math.Ceiling(totalLength / 4500.0) + 1);
            double pitch = totalLength / (frameCount - 1);
            double halfBase = Math.Max(phaseSpanWidth * 0.5, 950.0);
            double halfTop = Math.Max(halfBase * 0.88, 850.0);
            double basePlateT = 22.0;
            double insH = Math.Max(insulatorHeight * 0.45, 380.0);
            double phaseOff = halfTop * 0.68;

            for (int i = 0; i < frameCount; i++)
            {
                double x = i * pitch;
                Point3d legL0 = new Point3d(x, -halfBase, basePlateT);
                Point3d legL1 = new Point3d(x, -halfTop, beamElevationH);
                Point3d legR0 = new Point3d(x, halfBase, basePlateT);
                Point3d legR1 = new Point3d(x, halfTop, beamElevationH);

                int idxL = parts.Count;
                AddMemberExtended(parts, "管母线支撑立柱", colProf, legL0, legL1, 20.0);
                if (parts.Count > idxL)
                    SteelJointService.TrimMemberToPlane(parts[idxL], new Point3d(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);

                int idxR = parts.Count;
                AddMemberExtended(parts, "管母线支撑立柱", colProf, legR0, legR1, 20.0);
                if (parts.Count > idxR)
                    SteelJointService.TrimMemberToPlane(parts[idxR], new Point3d(x, 0, basePlateT), Vector3d.ZAxis, LastBuildWarnings);

                AddBasePlate(parts, "管母线支架柱脚底板", new Point3d(x, -halfBase, 0),
                    colProf.H + 140.0, colProf.B + 140.0, basePlateT);
                AddBasePlate(parts, "管母线支架柱脚底板", new Point3d(x, halfBase, 0),
                    colProf.H + 140.0, colProf.B + 140.0, basePlateT);

                // 顶部横向支撑主梁
                AddMember(parts, "管母线支撑横梁", beamProf,
                    new Point3d(x, -halfTop - 220.0, beamElevationH),
                    new Point3d(x, halfTop + 220.0, beamElevationH));

                // 三相支柱绝缘子钢底座与法兰
                double beamTopZ = beamElevationH + beamProf.H * 0.5;
                foreach (double py in new[] { -phaseOff, 0.0, phaseOff })
                {
                    AddMember(parts, "支柱绝缘子钢底座", insProf,
                        new Point3d(x, py, beamTopZ), new Point3d(x, py, beamTopZ + insH));
                    AddBasePlate(parts, "绝缘子安装法兰", new Point3d(x, py, beamTopZ + insH), 260.0, 260.0, 14.0);
                }
            }

            // 三相管母线纵向参考导管（便于空间校核相间净距）
            double busZ = beamElevationH + beamProf.H * 0.5 + insH + 75.0;
            foreach (double py in new[] { -phaseOff, 0.0, phaseOff })
            {
                AddMember(parts, "管母线导体参考线", insProf, new Point3d(0, py, busZ), new Point3d(totalLength, py, busZ));
            }
        }

        // ==================== 64. 主变防火墙钢骨架 (DL/T 5218 / GB 50229，支持线性绘制) ====================
        private static void BuildSubstationTransformerFirewallFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile girtProf,
            SectionProfile braceProf,
            double wallLength,
            double wallThickness,
            double wallHeight,
            double girtSpacing,
            int bayCount)
        {
            int bays = Math.Max(2, bayCount);
            double pitch = wallLength / bays;
            double basePlateT = 24.0;
            double plateW = Math.Max(colProf.B + 160.0, Math.Min(650.0, wallThickness + 160.0));

            for (int i = 0; i <= bays; i++)
            {
                double x = i * pitch;
                AddMember(parts, "防火墙H型钢立柱", colProf,
                    new Point3d(x, 0, basePlateT), new Point3d(x, 0, wallHeight));
                AddBasePlate(parts, "防火墙柱脚底板", new Point3d(x, 0, 0),
                    colProf.H + 160.0, plateW, basePlateT);
            }

            // 墙顶压顶横梁与多层抗风墙梁
            AddMember(parts, "墙顶压顶横梁", girtProf,
                new Point3d(0, 0, wallHeight), new Point3d(wallLength, 0, wallHeight));

            double spacing = Math.Max(1100.0, girtSpacing);
            int tierCount = Math.Max(2, (int)Math.Floor((wallHeight - 600.0) / spacing));
            for (int t = 1; t <= tierCount; t++)
            {
                double z = wallHeight * t / (tierCount + 1);
                AddMember(parts, "防火墙抗风横梁", girtProf,
                    new Point3d(0, 0, z), new Point3d(wallLength, 0, z));
            }

            // 首尾两跨垂直交叉风撑
            int[] braceBays = bays >= 3 ? new[] { 0, bays - 1 } : new[] { 0 };
            foreach (int b in braceBays)
            {
                double x0 = b * pitch;
                double x1 = (b + 1) * pitch;
                AddMemberExtended(parts, "墙体柱间交叉斜撑", braceProf,
                    new Point3d(x0, 0, basePlateT + 100.0), new Point3d(x1, 0, wallHeight - 150.0), 14.0);
                AddMemberExtended(parts, "墙体柱间交叉斜撑", braceProf,
                    new Point3d(x1, 0, basePlateT + 100.0), new Point3d(x0, 0, wallHeight - 150.0), 14.0);
            }
        }

        // ==================== 65. GIS室检修钢平台 (DL/T 5218 / DL/T 5457) ====================
        private static void BuildSubstationGISPlatformParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile railProf,
            double platLength,
            double platWidth,
            double deckHeight,
            double railHeight,
            int bayCount)
        {
            int bays = Math.Max(2, bayCount);
            double pitch = platLength / bays;
            double basePlateT = 20.0;
            double rH = Math.Max(railHeight, 1050.0);
            double deckZ = deckHeight;

            // 柱网立柱与底板
            for (int i = 0; i <= bays; i++)
            {
                double x = i * pitch;
                foreach (double y in new[] { 0.0, platWidth })
                {
                    AddMember(parts, "GIS平台立柱", colProf, new Point3d(x, y, basePlateT), new Point3d(x, y, deckZ - beamProf.H * 0.5));
                    AddBasePlate(parts, "平台柱脚底板", new Point3d(x, y, 0), colProf.H + 120.0, colProf.B + 120.0, basePlateT);
                    // 栏杆立柱
                    AddMember(parts, "安全护栏立柱", railProf, new Point3d(x, y, deckZ), new Point3d(x, y, deckZ + rH));
                }
                // 横向支撑次梁
                AddMember(parts, "平台横向次梁", beamProf, new Point3d(x, 0, deckZ - beamProf.H * 0.5), new Point3d(x, platWidth, deckZ - beamProf.H * 0.5));
            }

            // 纵向主梁与顶部花纹钢板平台面
            AddMember(parts, "平台纵向主梁", beamProf, new Point3d(0, 0, deckZ - beamProf.H * 0.5), new Point3d(platLength, 0, deckZ - beamProf.H * 0.5));
            AddMember(parts, "平台纵向主梁", beamProf, new Point3d(0, platWidth, deckZ - beamProf.H * 0.5), new Point3d(platLength, platWidth, deckZ - beamProf.H * 0.5));
            AddBasePlate(parts, "花纹钢板平台面", new Point3d(platLength * 0.5, platWidth * 0.5, deckZ), platLength, platWidth, 8.0);

            // 纵向双层护栏扶手
            foreach (double frac in new[] { 0.5, 1.0 })
            {
                double rz = deckZ + rH * frac;
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(0, 0, rz), new Point3d(platLength, 0, rz));
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(0, platWidth, rz), new Point3d(platLength, platWidth, rz));
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(platLength, 0, rz), new Point3d(platLength, platWidth, rz));
            }

            // 端头检修直爬梯
            double ladY1 = platWidth * 0.5 - 225.0;
            double ladY2 = platWidth * 0.5 + 225.0;
            AddMember(parts, "检修爬梯边柱", railProf, new Point3d(-80, ladY1, 0), new Point3d(-80, ladY1, deckZ + rH));
            AddMember(parts, "检修爬梯边柱", railProf, new Point3d(-80, ladY2, 0), new Point3d(-80, ladY2, deckZ + rH));
            int rungs = Math.Max(4, (int)Math.Floor(deckZ / 300.0));
            for (int r = 1; r <= rungs; r++)
            {
                double zr = deckZ * r / (rungs + 0.5);
                AddMember(parts, "检修爬梯踏棍", railProf, new Point3d(-80, ladY1, zr), new Point3d(-80, ladY2, zr));
            }
        }

        // ==================== 66. 主变门型出线构架 (DL/T 5218 / DL/T 5457) ====================
        private static void BuildSubstationTransformerGantryParts(
            List<SolidMemberPart> parts,
            SectionProfile legProf,
            SectionProfile chordProf,
            SectionProfile webProf,
            double gantrySpan,
            double colWidth,
            double beamElevationH,
            double earthWireH,
            int colTiers)
        {
            double halfW = Math.Max(colWidth * 0.5, 450.0);
            int tiers = Math.Max(4, Math.Min(10, colTiers));
            double basePlateT = 24.0;
            double beamH = Math.Max(950.0, gantrySpan * 0.085);
            double topZ = beamElevationH + beamH;
            double peakH = Math.Max(earthWireH, 1800.0);

            // 左右双四肢正方形角钢格构柱
            foreach (double cx in new[] { 0.0, gantrySpan })
            {
                Point3d[] pts = new[]
                {
                    new Point3d(cx - halfW, -halfW, 0), new Point3d(cx + halfW, -halfW, 0),
                    new Point3d(cx + halfW, halfW, 0), new Point3d(cx - halfW, halfW, 0)
                };
                foreach (var pt in pts)
                {
                    AddMember(parts, "主变门架格构柱主材", legProf,
                        new Point3d(pt.X, pt.Y, basePlateT), new Point3d(pt.X, pt.Y, topZ));
                    AddBasePlate(parts, "门架柱脚法兰底板", pt, legProf.H + 140.0, legProf.B + 140.0, basePlateT);
                }

                for (int t = 0; t < tiers; t++)
                {
                    double z0 = basePlateT + (topZ - basePlateT) * t / tiers;
                    double z1 = basePlateT + (topZ - basePlateT) * (t + 1) / tiers;
                    for (int s = 0; s < 4; s++)
                    {
                        int next = (s + 1) % 4;
                        AddMemberExtended(parts, "格构柱横隔腹杆", webProf,
                            new Point3d(pts[s].X, pts[s].Y, z1), new Point3d(pts[next].X, pts[next].Y, z1), 14.0);
                        AddMemberExtended(parts, "格构柱斜腹杆", webProf,
                            new Point3d(pts[s].X, pts[s].Y, z0), new Point3d(pts[next].X, pts[next].Y, z1), 14.0);
                    }
                }

                // 柱顶地线柱
                AddMember(parts, "门架地线柱", webProf,
                    new Point3d(cx, 0, topZ), new Point3d(cx, 0, topZ + peakH));
            }

            // 顶部空间矩形格构横梁 + 挂线横担
            AddMember(parts, "门架格构横梁弦杆", chordProf, new Point3d(0, -halfW, beamElevationH), new Point3d(gantrySpan, -halfW, beamElevationH));
            AddMember(parts, "门架格构横梁弦杆", chordProf, new Point3d(0, halfW, beamElevationH), new Point3d(gantrySpan, halfW, beamElevationH));
            AddMember(parts, "门架格构横梁弦杆", chordProf, new Point3d(0, -halfW, topZ), new Point3d(gantrySpan, -halfW, topZ));
            AddMember(parts, "门架格构横梁弦杆", chordProf, new Point3d(0, halfW, topZ), new Point3d(gantrySpan, halfW, topZ));

            int panels = Math.Max(4, (int)Math.Round(gantrySpan / 1500.0));
            double pLen = gantrySpan / panels;
            for (int i = 0; i <= panels; i++)
            {
                double x = i * pLen;
                AddMemberExtended(parts, "格构横梁腹杆", webProf, new Point3d(x, -halfW, beamElevationH), new Point3d(x, -halfW, topZ), 14.0);
                AddMemberExtended(parts, "格构横梁腹杆", webProf, new Point3d(x, halfW, beamElevationH), new Point3d(x, halfW, topZ), 14.0);
                if (i < panels)
                {
                    double nx = (i + 1) * pLen;
                    AddMemberExtended(parts, "格构横梁腹杆", webProf, new Point3d(x, -halfW, beamElevationH), new Point3d(nx, -halfW, topZ), 14.0);
                    AddMemberExtended(parts, "格构横梁腹杆", webProf, new Point3d(x, halfW, beamElevationH), new Point3d(nx, halfW, topZ), 14.0);
                }
            }

            // 三相出线挂线横担
            foreach (double px in new[] { gantrySpan * 0.22, gantrySpan * 0.5, gantrySpan * 0.78 })
            {
                AddMember(parts, "三相挂线横担", chordProf, new Point3d(px, -halfW - 450.0, beamElevationH), new Point3d(px, halfW + 450.0, beamElevationH));
            }
        }

        // ==================== 67. 电容器组多层钢构架 (DL/T 5218 / GB 50227) ====================
        private static void BuildSubstationCapacitorRackParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double rackLength,
            double rackWidth,
            double rackHeight,
            double clearBottomH,
            int tierCount)
        {
            int tiers = Math.Max(2, Math.Min(4, tierCount));
            double z0 = Math.Max(600.0, Math.Min(clearBottomH, rackHeight * 0.45));
            double basePlateT = 20.0;
            double[] xCols = rackLength >= 4000.0 ? new[] { 0.0, rackLength * 0.5, rackLength } : new[] { 0.0, rackLength };

            foreach (double x in xCols)
            {
                foreach (double y in new[] { 0.0, rackWidth })
                {
                    AddMember(parts, "电容器台架立柱", colProf, new Point3d(x, y, basePlateT), new Point3d(x, y, rackHeight));
                    AddBasePlate(parts, "电容器架柱脚底板", new Point3d(x, y, 0), colProf.H + 120.0, colProf.B + 120.0, basePlateT);
                }
            }

            // 多层纵横向电容器单元支撑梁
            for (int t = 0; t < tiers; t++)
            {
                double z = z0 + (rackHeight - z0) * t / Math.Max(1, tiers - 1);
                AddMember(parts, "电容器纵向支撑梁", beamProf, new Point3d(0, 0, z), new Point3d(rackLength, 0, z));
                AddMember(parts, "电容器纵向支撑梁", beamProf, new Point3d(0, rackWidth, z), new Point3d(rackLength, rackWidth, z));
                foreach (double x in xCols)
                    AddMember(parts, "电容器横向联系梁", beamProf, new Point3d(x, 0, z), new Point3d(x, rackWidth, z));
                // 中部台架单元托梁
                AddMember(parts, "电容器单元托梁", braceProf, new Point3d(0, rackWidth * 0.5, z), new Point3d(rackLength, rackWidth * 0.5, z));
            }

            // 两端立面斜撑
            foreach (double x in new[] { 0.0, rackLength })
            {
                AddMemberExtended(parts, "台架柱间斜撑", braceProf, new Point3d(x, 0, basePlateT + 80.0), new Point3d(x, rackWidth, z0), 12.0);
                AddMemberExtended(parts, "台架柱间斜撑", braceProf, new Point3d(x, rackWidth, basePlateT + 80.0), new Point3d(x, 0, z0), 12.0);
            }
        }

        // ==================== 68. 变电站架空电缆桥架柱 (DL/T 5221，支持线性绘制) ====================
        private static void BuildSubstationCableBridgeParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile armProf,
            SectionProfile railProf,
            double bridgeLength,
            double armTotalWidth,
            double topElevationH,
            double tierSpacing,
            int tierCount)
        {
            int colCount = Math.Max(2, (int)Math.Ceiling(bridgeLength / 4500.0) + 1);
            double pitch = bridgeLength / (colCount - 1);
            double halfW = Math.Max(armTotalWidth * 0.5, 450.0);
            int tiers = Math.Max(1, Math.Min(3, tierCount));
            double spacing = Math.Max(320.0, Math.Min(tierSpacing, 650.0));
            double basePlateT = 20.0;

            for (int i = 0; i < colCount; i++)
            {
                double x = i * pitch;
                AddMember(parts, "电缆桥架立柱", colProf, new Point3d(x, 0, basePlateT), new Point3d(x, 0, topElevationH));
                AddBasePlate(parts, "桥架柱脚底板", new Point3d(x, 0, 0), colProf.H + 140.0, colProf.B + 140.0, basePlateT);

                for (int t = 0; t < tiers; t++)
                {
                    double z = topElevationH - t * spacing;
                    if (z < 1200.0) break;
                    AddMember(parts, "桥架多层托臂横担", armProf, new Point3d(x, -halfW, z), new Point3d(x, halfW, z));
                }
            }

            // 顶层与各层桥架纵向边梁及接地扁钢
            for (int t = 0; t < tiers; t++)
            {
                double z = topElevationH - t * spacing;
                if (z < 1200.0) break;
                AddMember(parts, "桥架纵向边槽钢", railProf, new Point3d(0, -halfW, z), new Point3d(bridgeLength, -halfW, z));
                AddMember(parts, "桥架纵向边槽钢", railProf, new Point3d(0, halfW, z), new Point3d(bridgeLength, halfW, z));
            }
            AddBasePlate(parts, "纵向接地扁钢(-50x5)", new Point3d(bridgeLength * 0.5, 0, 120.0), bridgeLength, 8.0, 50.0);
        }

        // ==================== 69. 门式刚架山墙抗风柱框架 (GB 51022) ====================
        private static void BuildGableEndWindColumnFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile rafterProf,
            SectionProfile girtProf,
            double wallSpan,
            double eaveHeight,
            double roofRise,
            int bayCount)
        {
            int bays = Math.Max(2, bayCount);
            double pitch = wallSpan / bays;
            double eaveH = Math.Max(2400.0, eaveHeight);
            double rise = Math.Max(200.0, roofRise);
            double ridgeZ = eaveH + rise;
            double basePlateT = 20.0;

            // 1. 山墙双坡屋面梁（左坡 + 右坡，与示意图标注 H / f 严格一致）
            Point3d leftEave = new Point3d(0.0, 0.0, eaveH);
            Point3d ridgePt = new Point3d(wallSpan * 0.5, 0.0, ridgeZ);
            Point3d rightEave = new Point3d(wallSpan, 0.0, eaveH);
            AddMember(parts, "山墙屋面梁", rafterProf, leftEave, ridgePt);
            AddMember(parts, "山墙屋面梁", rafterProf, ridgePt, rightEave);

            // 2. 山墙边柱与中间抗风柱（全部顶抵双坡屋面梁底面）
            for (int i = 0; i <= bays; i++)
            {
                double x = i * pitch;
                double frac = 1.0 - Math.Abs(2.0 * i / bays - 1.0);
                double roofZ = eaveH + rise * frac;
                double colTop = Math.Max(basePlateT + 500.0, roofZ - rafterProf.H * 0.5);
                bool isEdge = (i == 0 || i == bays);
                string colRole = isEdge ? "山墙边柱" : "山墙抗风柱";
                AddMember(parts, colRole, colProf, new Point3d(x, 0, basePlateT), new Point3d(x, 0, colTop));
                AddBasePlate(parts, "抗风柱铰接底板", new Point3d(x, 0, 0), colProf.H + 120.0, colProf.B + 120.0, basePlateT);
                AddBasePlate(parts, "柱顶连接托板", new Point3d(x, 0, colTop - 14.0), colProf.H + 100.0, colProf.B + 100.0, 14.0);
            }

            // 3. 水平抗风墙梁（沿檐口高度内均布，无多余跨接斜撑）
            int tiers = Math.Max(2, Math.Min(4, (int)Math.Floor(eaveH / 2200.0)));
            for (int t = 1; t <= tiers; t++)
            {
                double z = eaveH * t / (tiers + 1);
                AddMember(parts, "抗风墙梁", girtProf, new Point3d(0.0, 0.0, z), new Point3d(wallSpan, 0.0, z));
            }
        }

        // ==================== 70. 工业厂房钢结构夹层楼盖框架 (GB 50017) ====================
        private static void BuildMezzanineCompositeFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double totalSpan,
            double totalDepth,
            double deckHeight,
            int bayCount)
        {
            int baysX = Math.Max(2, Math.Min(5, bayCount));
            int baysY = Math.Max(1, Math.Min(3, (int)Math.Round(totalDepth / 4000.0)));
            double pitchX = totalSpan / baysX;
            double pitchY = totalDepth / baysY;
            double basePlateT = 22.0;
            double colTop = Math.Max(800.0, deckHeight - beamProf.H * 0.5);

            for (int ix = 0; ix <= baysX; ix++)
            {
                double x = ix * pitchX;
                for (int iy = 0; iy <= baysY; iy++)
                {
                    double y = iy * pitchY;
                    AddMember(parts, "夹层钢柱", colProf, new Point3d(x, y, basePlateT), new Point3d(x, y, colTop));
                    AddBasePlate(parts, "夹层柱脚底板", new Point3d(x, y, 0), colProf.H + 140.0, colProf.B + 140.0, basePlateT);
                }
                AddMember(parts, "夹层主梁", beamProf, new Point3d(x, 0, deckHeight), new Point3d(x, totalDepth, deckHeight));
            }
            for (int iy = 0; iy <= baysY; iy++)
            {
                double y = iy * pitchY;
                AddMember(parts, "夹层次梁", beamProf, new Point3d(0, y, deckHeight), new Point3d(totalSpan, y, deckHeight));
            }
            AddBasePlate(parts, "花纹压型钢楼板", new Point3d(totalSpan * 0.5, totalDepth * 0.5, deckHeight + beamProf.H * 0.5), totalSpan, totalDepth, 10.0);
            AddMemberExtended(parts, "边跨柱间斜撑", braceProf, new Point3d(0, 0, basePlateT + 80), new Point3d(pitchX, 0, colTop), 14.0);
            AddMemberExtended(parts, "边跨柱间斜撑", braceProf, new Point3d(pitchX, 0, basePlateT + 80), new Point3d(0, 0, colTop), 14.0);
        }

        // ==================== 71. 跨线过桥双侧钢斜梯 (GB 4053.2/3) ====================
        private static void BuildCrossoverStairBridgeParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile stringerProf,
            SectionProfile railProf,
            double totalLength,
            double stairWidth,
            double bridgeHeight,
            double railHeight)
        {
            double run = Math.Max(1200.0, Math.Min(bridgeHeight * 1.15, totalLength * 0.36));
            double platLen = Math.Max(1000.0, totalLength - 2.0 * run);
            double x1 = run;
            double x2 = run + platLen;
            double rH = Math.Max(railHeight, 1050.0);
            double basePlateT = 16.0;

            foreach (double x in new[] { x1, x2 })
            {
                foreach (double y in new[] { 0.0, stairWidth })
                {
                    AddMember(parts, "过桥支架立柱", colProf, new Point3d(x, y, basePlateT), new Point3d(x, y, bridgeHeight));
                    AddBasePlate(parts, "过桥柱脚底板", new Point3d(x, y, 0), colProf.H + 100.0, colProf.B + 100.0, basePlateT);
                    AddMember(parts, "过桥护栏立柱", railProf, new Point3d(x, y, bridgeHeight), new Point3d(x, y, bridgeHeight + rH));
                }
                AddMember(parts, "平台横梁", stringerProf, new Point3d(x, 0, bridgeHeight), new Point3d(x, stairWidth, bridgeHeight));
            }
            foreach (double y in new[] { 0.0, stairWidth })
            {
                AddMember(parts, "斜梯梯梁", stringerProf, new Point3d(0, y, 0), new Point3d(x1, y, bridgeHeight));
                AddMember(parts, "过桥平台纵梁", stringerProf, new Point3d(x1, y, bridgeHeight), new Point3d(x2, y, bridgeHeight));
                AddMember(parts, "斜梯梯梁", stringerProf, new Point3d(x2, y, bridgeHeight), new Point3d(x2 + run, y, 0));
                AddMember(parts, "连续扶手管", railProf, new Point3d(0, y, rH), new Point3d(x1, y, bridgeHeight + rH));
                AddMember(parts, "连续扶手管", railProf, new Point3d(x1, y, bridgeHeight + rH), new Point3d(x2, y, bridgeHeight + rH));
                AddMember(parts, "连续扶手管", railProf, new Point3d(x2, y, bridgeHeight + rH), new Point3d(x2 + run, y, rH));
            }
            AddBasePlate(parts, "过桥平台花纹钢板", new Point3d((x1 + x2) * 0.5, stairWidth * 0.5, bridgeHeight + stringerProf.H * 0.5), platLen, stairWidth, 8.0);
            int steps = Math.Max(4, (int)Math.Round(bridgeHeight / 230.0));
            for (int s = 1; s < steps; s++)
            {
                double t = (double)s / steps;
                AddBasePlate(parts, "花纹钢踏步板", new Point3d(x1 * t, stairWidth * 0.5, bridgeHeight * t), 220.0, stairWidth - 20.0, 6.0);
                AddBasePlate(parts, "花纹钢踏步板", new Point3d(x2 + run * t, stairWidth * 0.5, bridgeHeight * (1.0 - t)), 220.0, stairWidth - 20.0, 6.0);
            }
        }

        // ==================== 72. 设备高空双撑悬挑检修平台 (GB 4053.3) ====================
        private static void BuildCantileverInspectionPlatformParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile railProf,
            double platLength,
            double cantileverWidth,
            double elevationH,
            double railHeight)
        {
            double rH = Math.Max(railHeight, 1100.0);
            double dropZ = Math.Max(600.0, cantileverWidth * 0.78);
            foreach (double x in new[] { 0.0, platLength })
            {
                AddBasePlate(parts, "附壁锚固背板", new Point3d(x, 0, elevationH), 260.0, 16.0, 320.0);
                AddBasePlate(parts, "斜撑锚固背板", new Point3d(x, 0, elevationH - dropZ), 220.0, 16.0, 260.0);
                AddMember(parts, "悬挑挑梁", beamProf, new Point3d(x, 0, elevationH), new Point3d(x, cantileverWidth, elevationH));
                AddMemberExtended(parts, "悬挑斜撑", colProf, new Point3d(x, 0, elevationH - dropZ), new Point3d(x, cantileverWidth * 0.78, elevationH), 14.0);
                AddMember(parts, "护栏立柱", railProf, new Point3d(x, cantileverWidth, elevationH), new Point3d(x, cantileverWidth, elevationH + rH));
                AddMember(parts, "护栏立柱", railProf, new Point3d(x, 0, elevationH), new Point3d(x, 0, elevationH + rH));
            }
            AddMember(parts, "平台外边梁", beamProf, new Point3d(0, cantileverWidth, elevationH), new Point3d(platLength, cantileverWidth, elevationH));
            AddBasePlate(parts, "花纹钢板平台面", new Point3d(platLength * 0.5, cantileverWidth * 0.5, elevationH + beamProf.H * 0.5), platLength, cantileverWidth, 8.0);
            foreach (double frac in new[] { 0.5, 1.0 })
            {
                double rz = elevationH + rH * frac;
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(0, cantileverWidth, rz), new Point3d(platLength, cantileverWidth, rz));
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(0, 0, rz), new Point3d(0, cantileverWidth, rz));
                AddMember(parts, "安全护栏横杆", railProf, new Point3d(platLength, 0, rz), new Point3d(platLength, cantileverWidth, rz));
            }
        }

        // ==================== 73. 炼化管壳换热器重叠抽芯框架 (SH/T 3070) ====================
        private static void BuildHeatExchangerRackFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double rackLength,
            double rackWidth,
            double totalHeight,
            double lowerTierZ,
            int bayCount)
        {
            int bays = Math.Max(2, Math.Min(4, bayCount));
            double pitch = rackLength / bays;
            double z1 = Math.Min(Math.Max(lowerTierZ, 1600.0), totalHeight - 1800.0);
            double basePlateT = 24.0;
            double hoistZ = totalHeight + 950.0;

            for (int i = 0; i <= bays; i++)
            {
                double x = i * pitch;
                foreach (double y in new[] { 0.0, rackWidth })
                {
                    AddMember(parts, "换热器框架立柱", colProf, new Point3d(x, y, basePlateT), new Point3d(x, y, hoistZ));
                    AddBasePlate(parts, "框架柱脚底板", new Point3d(x, y, 0), colProf.H + 140.0, colProf.B + 140.0, basePlateT);
                }
                AddMember(parts, "鞍座承重横梁", beamProf, new Point3d(x, 0, z1), new Point3d(x, rackWidth, z1));
                AddMember(parts, "顶层承重横梁", beamProf, new Point3d(x, 0, totalHeight), new Point3d(x, rackWidth, totalHeight));
                AddMember(parts, "抽芯吊梁横梁", beamProf, new Point3d(x, 0, hoistZ), new Point3d(x, rackWidth, hoistZ));
            }
            foreach (double y in new[] { 0.0, rackWidth })
            {
                AddMember(parts, "框架纵向连系梁", beamProf, new Point3d(0, y, z1), new Point3d(rackLength, y, z1));
                AddMember(parts, "框架纵向连系梁", beamProf, new Point3d(0, y, totalHeight), new Point3d(rackLength, y, totalHeight));
                AddMemberExtended(parts, "柱间交叉斜撑", braceProf, new Point3d(0, y, basePlateT + 100), new Point3d(pitch, y, z1), 14.0);
                AddMemberExtended(parts, "柱间交叉斜撑", braceProf, new Point3d(pitch, y, basePlateT + 100), new Point3d(0, y, z1), 14.0);
            }
            AddMember(parts, "抽芯检修单轨吊梁", beamProf, new Point3d(-1600.0, rackWidth * 0.5, hoistZ - beamProf.H), new Point3d(rackLength + 600.0, rackWidth * 0.5, hoistZ - beamProf.H));
        }

        // ==================== 74. 化工格构式火炬支撑塔架 (SH/T 3070) ====================
        private static void BuildFlareStackGuyedTowerParts(
            List<SolidMemberPart> parts,
            SectionProfile legProf,
            SectionProfile ringProf,
            SectionProfile webProf,
            double baseWidth,
            double towerHeight,
            double topPlatformW,
            int tierCount)
        {
            double halfB = Math.Max(baseWidth * 0.5, 900.0);
            double halfT = Math.Max(450.0, Math.Min(halfB * 0.85, topPlatformW > 400 ? topPlatformW * 0.5 : halfB * 0.6));
            int tiers = Math.Max(5, Math.Min(12, tierCount));
            double basePlateT = 24.0;

            Point3d[] bot = { new Point3d(-halfB, -halfB, basePlateT), new Point3d(halfB, -halfB, basePlateT), new Point3d(halfB, halfB, basePlateT), new Point3d(-halfB, halfB, basePlateT) };
            Point3d[] top = { new Point3d(-halfT, -halfT, towerHeight), new Point3d(halfT, -halfT, towerHeight), new Point3d(halfT, halfT, towerHeight), new Point3d(-halfT, halfT, towerHeight) };

            for (int c = 0; c < 4; c++)
            {
                AddMemberExtended(parts, "火炬塔架斜柱主材", legProf, bot[c], top[c], 20.0);
                AddBasePlate(parts, "塔架柱脚底板", new Point3d(bot[c].X, bot[c].Y, 0), legProf.H + 140.0, legProf.B + 140.0, basePlateT);
            }
            for (int t = 0; t < tiers; t++)
            {
                double r0 = (double)t / tiers, r1 = (double)(t + 1) / tiers;
                double z0 = basePlateT + (towerHeight - basePlateT) * r0;
                double z1 = basePlateT + (towerHeight - basePlateT) * r1;
                double w0 = halfB + (halfT - halfB) * r0, w1 = halfB + (halfT - halfB) * r1;
                Point3d[] l0 = { new Point3d(-w0, -w0, z0), new Point3d(w0, -w0, z0), new Point3d(w0, w0, z0), new Point3d(-w0, w0, z0) };
                Point3d[] l1 = { new Point3d(-w1, -w1, z1), new Point3d(w1, -w1, z1), new Point3d(w1, w1, z1), new Point3d(-w1, w1, z1) };
                for (int s = 0; s < 4; s++)
                {
                    int n = (s + 1) % 4;
                    AddMemberExtended(parts, "塔身水平横隔", webProf, l1[s], l1[n], 14.0);
                    AddMemberExtended(parts, "塔身斜腹杆", webProf, l0[s], l1[n], 14.0);
                }
            }
            AddBasePlate(parts, "火炬顶部防风平台", new Point3d(0, 0, towerHeight), halfT * 2.0 + 450.0, halfT * 2.0 + 450.0, 14.0);
            AddMember(parts, "火炬筒体导向套管", ringProf, new Point3d(0, 0, towerHeight - 800), new Point3d(0, 0, towerHeight + 1600));
        }

        // ==================== 75. 皮带机封闭/半封闭通廊钢桁架 (GB 50017) ====================
        private static void BuildConveyorGalleryTrussParts(
            List<SolidMemberPart> parts,
            SectionProfile chordProf,
            SectionProfile legProf,
            SectionProfile webProf,
            double totalSpan,
            double galleryWidth,
            double bottomElevationH,
            double trussDepth,
            int panelCount)
        {
            int panels = Math.Max(4, Math.Min(14, panelCount));
            double pitch = totalSpan / panels;
            double th = Math.Max(trussDepth, 2200.0);
            double zTop = bottomElevationH + th;
            double basePlateT = 22.0;

            foreach (double x in new[] { 0.0, totalSpan })
            {
                foreach (double y in new[] { 0.0, galleryWidth })
                {
                    AddMember(parts, "通廊支撑排架柱", legProf, new Point3d(x, y, basePlateT), new Point3d(x, y, bottomElevationH));
                    AddBasePlate(parts, "排架柱脚底板", new Point3d(x, y, 0), legProf.H + 140.0, legProf.B + 140.0, basePlateT);
                }
                AddMember(parts, "排架横梁", chordProf, new Point3d(x, 0, bottomElevationH), new Point3d(x, galleryWidth, bottomElevationH));
            }
            foreach (double y in new[] { 0.0, galleryWidth })
            {
                AddMember(parts, "通廊桁架下弦杆", chordProf, new Point3d(0, y, bottomElevationH), new Point3d(totalSpan, y, bottomElevationH));
                AddMember(parts, "通廊桁架上弦杆", chordProf, new Point3d(0, y, zTop), new Point3d(totalSpan, y, zTop));
                for (int i = 0; i <= panels; i++)
                {
                    double x = i * pitch;
                    AddMemberExtended(parts, "通廊竖腹杆", webProf, new Point3d(x, y, bottomElevationH), new Point3d(x, y, zTop), 14.0);
                    if (i < panels)
                        AddMemberExtended(parts, "通廊斜腹杆", webProf, new Point3d(x, y, bottomElevationH), new Point3d((i + 1) * pitch, y, zTop), 14.0);
                }
            }
            for (int i = 0; i <= panels; i++)
            {
                double x = i * pitch;
                AddMember(parts, "通廊底部横梁", webProf, new Point3d(x, 0, bottomElevationH), new Point3d(x, galleryWidth, bottomElevationH));
                AddMember(parts, "通廊顶部横梁", webProf, new Point3d(x, 0, zTop), new Point3d(x, galleryWidth, zTop));
            }
            AddBasePlate(parts, "通廊检修走道板", new Point3d(totalSpan * 0.5, galleryWidth * 0.5, bottomElevationH + chordProf.H * 0.5), totalSpan, galleryWidth - 80.0, 8.0);
        }

        // ==================== 76. 柱面网壳拱形大跨屋盖单元 (JGJ 7) ====================
        private static void BuildSpaceBarrelVaultTrussParts(
            List<SolidMemberPart> parts,
            SectionProfile chordProf,
            SectionProfile tieProf,
            SectionProfile webProf,
            double vaultSpan,
            double vaultLength,
            double eaveHeight,
            double archRise,
            int bayCount)
        {
            int arcSegs = 8;
            int longBays = Math.Max(3, Math.Min(10, bayCount));
            double rise = Math.Max(archRise, vaultSpan * 0.22);
            double pitchY = vaultLength / longBays;
            double gridDepth = 700.0;
            double basePlateT = 20.0;

            for (int iy = 0; iy <= longBays; iy++)
            {
                double y = iy * pitchY;
                AddMember(parts, "网壳边支承立柱", chordProf, new Point3d(0, y, basePlateT), new Point3d(0, y, eaveHeight));
                AddMember(parts, "网壳边支承立柱", chordProf, new Point3d(vaultSpan, y, basePlateT), new Point3d(vaultSpan, y, eaveHeight));
                AddBasePlate(parts, "网壳柱脚底板", new Point3d(0, y, 0), chordProf.H + 120.0, chordProf.B + 120.0, basePlateT);
                AddBasePlate(parts, "网壳柱脚底板", new Point3d(vaultSpan, y, 0), chordProf.H + 120.0, chordProf.B + 120.0, basePlateT);

                for (int ia = 0; ia < arcSegs; ia++)
                {
                    double t0 = (double)ia / arcSegs, t1 = (double)(ia + 1) / arcSegs;
                    double x0 = vaultSpan * t0, x1 = vaultSpan * t1;
                    double z0 = eaveHeight + Math.Sin(Math.PI * t0) * rise;
                    double z1 = eaveHeight + Math.Sin(Math.PI * t1) * rise;
                    AddMember(parts, "拱形下弦杆", chordProf, new Point3d(x0, y, z0), new Point3d(x1, y, z1));
                    AddMember(parts, "拱形上弦杆", tieProf, new Point3d(x0, y, z0 + gridDepth), new Point3d(x1, y, z1 + gridDepth));
                    AddMemberExtended(parts, "网壳腹杆", webProf, new Point3d(x0, y, z0), new Point3d(x1, y, z1 + gridDepth), 12.0);
                }
            }
            for (int ia = 0; ia <= arcSegs; ia++)
            {
                double t = (double)ia / arcSegs;
                double x = vaultSpan * t;
                double z = eaveHeight + Math.Sin(Math.PI * t) * rise;
                AddMember(parts, "网壳纵向系杆", webProf, new Point3d(x, 0, z), new Point3d(x, vaultLength, z));
                AddMember(parts, "网壳纵向系杆", webProf, new Point3d(x, 0, z + gridDepth), new Point3d(x, vaultLength, z + gridDepth));
            }
        }

        // ==================== 25. 冶金厂房重型吊车梁系统 (16G519，支持线性绘制) ====================
        private static void BuildCraneRunwayGirderParts(
            List<SolidMemberPart> parts,
            SectionProfile mainGirderProf,
            SectionProfile brakeBeamProf,
            SectionProfile stiffenerProf,
            double girderSpan,
            double brakePlateWidth,
            double girderDepth,
            double stiffenerSpacing)
        {
            double span = Math.Max(girderSpan, 1500.0);
            double depth = Math.Max(girderDepth, 500.0);
            double walkW = Math.Max(brakePlateWidth, 550.0);
            double flangeW = Math.Max(320.0, depth * 0.42);
            double flangeT = 24.0;
            double webT = 16.0;

            // 1. 焊接工字形重型吊车梁主梁 (下翼缘 + 腹板 + 上翼缘)
            AddBasePlate(parts, "吊车梁下翼缘板", new Point3d(span * 0.5, 0, 0), span, flangeW, flangeT);
            AddBasePlate(parts, "吊车梁主腹板", new Point3d(span * 0.5, 0, flangeT), span, webT, depth - flangeT * 2.0);
            AddBasePlate(parts, "吊车梁上翼缘板", new Point3d(span * 0.5, 0, depth - flangeT), span, flangeW * 1.15, flangeT);

            // 2. 顶部起重机重轨 (QU80/QU100 真实钢轨轮廓：宽轨底 + 窄轨腰 + 圆润轨头)
            var railPoly = new List<Point2d>
            {
                new Point2d(-65, 0),
                new Point2d(65, 0),
                new Point2d(65, 18),
                new Point2d(16, 32),
                new Point2d(16, 88),
                new Point2d(40, 102),
                new Point2d(36, 130),
                new Point2d(-36, 130),
                new Point2d(-40, 102),
                new Point2d(-16, 88),
                new Point2d(-16, 32),
                new Point2d(-65, 18)
            };
            Solid3d railSolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                railPoly, span, new Point3d(span * 0.5, 0, depth), Vector3d.YAxis, Vector3d.ZAxis);
            if (railSolid != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = railSolid,
                    RoleName = "重型起重机钢轨(QU轨)",
                    SectionName = "QU80",
                    IsPlate = true,
                    StartPt = new Point3d(0, 0, depth),
                    EndPt = new Point3d(span, 0, depth)
                });
            }

            // 3. 上翼缘外侧花纹走道制动板与制动边梁
            AddBasePlate(parts, "制动走道花纹钢板", new Point3d(span * 0.5, walkW * 0.5, depth - 10.0), span, walkW, 10.0);
            AddMember(parts, "制动边梁", brakeBeamProf,
                new Point3d(0, walkW, depth - brakeBeamProf.H * 0.5),
                new Point3d(span, walkW, depth - brakeBeamProf.H * 0.5));

            // 4. 成对横向竖向加劲肋板
            double pitch = Math.Max(800.0, Math.Min(stiffenerSpacing, 1500.0));
            int ribCount = Math.Max(3, (int)Math.Round(span / pitch) + 1);
            for (int i = 0; i < ribCount; i++)
            {
                double x = span * i / (ribCount - 1);
                AddBasePlate(parts, "腹板竖向加劲肋", new Point3d(x, 0, flangeT), 14.0, flangeW * 0.92, depth - flangeT * 2.0);
            }

            // 5. 端部起重机梯形防撞车挡 (Buffer Stop)
            var bufferPoly = new List<Point2d>
            {
                new Point2d(-160, 0),
                new Point2d(160, 0),
                new Point2d(160, 120),
                new Point2d(30, 360),
                new Point2d(-120, 360),
                new Point2d(-160, 220)
            };
            Solid3d bufferSolid = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                bufferPoly, 180.0, new Point3d(span - 200.0, 0, depth), Vector3d.XAxis, Vector3d.ZAxis);
            if (bufferSolid != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = bufferSolid,
                    RoleName = "端部防撞车挡",
                    SectionName = "PL180x320x360",
                    IsPlate = true,
                    StartPt = new Point3d(span - 200.0, 0, depth),
                    EndPt = new Point3d(span - 200.0, 0, depth + 360.0)
                });
            }
        }

        // ==================== 26. 冶金厂房柱间交叉支撑 (19G518，支持线性绘制) ====================
        private static void BuildCrossBracingFrameParts(
            List<SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile tieStrutProf,
            SectionProfile braceProf,
            double baySpan,
            double colWidth,
            double totalHeight,
            double craneCorbelZ)
        {
            double corbelZ = Math.Min(Math.Max(craneCorbelZ, totalHeight * 0.55), totalHeight - 800.0);
            double basePlateT = 24.0;
            double halfColH = colProf.H * 0.5;

            // 两端厂房主柱 + 真实柱脚加劲底板
            AddMember(parts, "厂房左主柱", colProf, new Point3d(0, 0, basePlateT), new Point3d(0, 0, totalHeight));
            AddMember(parts, "厂房右主柱", colProf, new Point3d(baySpan, 0, basePlateT), new Point3d(baySpan, 0, totalHeight));
            AddColumnBaseWithStiffeners(parts, new Point3d(0, 0, 0), colProf, basePlateT, 140.0, "柱脚底板");
            AddColumnBaseWithStiffeners(parts, new Point3d(baySpan, 0, 0), colProf, basePlateT, 140.0, "柱脚底板");

            // 柱顶刚性系杆与牛腿处中部刚性系杆（止于柱内侧翼缘，不穿出柱外皮）
            AddMember(parts, "柱顶刚性系杆", tieStrutProf,
                new Point3d(halfColH - 2.0, 0, totalHeight - tieStrutProf.H * 0.5),
                new Point3d(baySpan - halfColH + 2.0, 0, totalHeight - tieStrutProf.H * 0.5));
            AddMember(parts, "中部刚性系杆", tieStrutProf,
                new Point3d(halfColH - 2.0, 0, corbelZ),
                new Point3d(baySpan - halfColH + 2.0, 0, corbelZ));

            // 下柱柱间十字交叉支撑 (ZC-下) + 动态尺寸中央节点板
            AddMemberExtended(parts, "下柱交叉斜撑", braceProf,
                new Point3d(0, 0, 200.0), new Point3d(baySpan, 0, corbelZ), 25.0);
            AddMemberExtended(parts, "下柱交叉斜撑", braceProf,
                new Point3d(baySpan, 0, 200.0), new Point3d(0, 0, corbelZ), 25.0);
            double lowGusset = Math.Max(260.0, braceProf.H * 2.6);
            AddBasePlate(parts, "交叉节点连接板", new Point3d(baySpan * 0.5, 0, (corbelZ + 200.0 - lowGusset) * 0.5), lowGusset, 16, lowGusset);

            // 上柱柱间十字交叉支撑 (ZC-上) + 动态尺寸中央节点板
            double topStrutZ = totalHeight - tieStrutProf.H * 0.5;
            AddMemberExtended(parts, "上柱交叉斜撑", braceProf,
                new Point3d(0, 0, corbelZ), new Point3d(baySpan, 0, topStrutZ), 25.0);
            AddMemberExtended(parts, "上柱交叉斜撑", braceProf,
                new Point3d(baySpan, 0, corbelZ), new Point3d(0, 0, topStrutZ), 25.0);
            double upGusset = Math.Max(240.0, braceProf.H * 2.3);
            AddBasePlate(parts, "交叉节点连接板", new Point3d(baySpan * 0.5, 0, (corbelZ + topStrutZ - upGusset) * 0.5), upGusset, 14, upGusset);
        }

        internal static void AddMember(
            List<SolidMemberPart> parts,
            string roleName,
            SectionProfile prof,
            Point3d p0,
            Point3d p1,
            Vector3d? preferredXDir = null)
        {
            Solid3d s = SectionSolidBuilder.CreateMemberSolid(prof, p0, p1, preferredXDir);
            if (s != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = s,
                    RoleName = roleName,
                    SectionName = prof.Name,
                    Section = prof,
                    IsPlate = false,
                    StartPt = p0,
                    EndPt = p1,
                    PreferredXDir = preferredXDir
                });
            }
        }

        internal static void AddMemberExtended(
            List<SolidMemberPart> parts,
            string roleName,
            SectionProfile prof,
            Point3d p0,
            Point3d p1,
            double extendEachEndMm,
            Vector3d? preferredXDir = null)
        {
            Vector3d dir = p1 - p0;
            if (dir.Length < 1e-3) return;
            Vector3d unit = dir.GetNormal();
            Point3d extP0 = p0 - unit * extendEachEndMm;
            Point3d extP1 = p1 + unit * extendEachEndMm;

            Solid3d s = SectionSolidBuilder.CreateMemberSolid(prof, extP0, extP1, preferredXDir);
            if (s != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = s,
                    RoleName = roleName,
                    SectionName = prof.Name,
                    Section = prof,
                    IsPlate = false,
                    StartPt = p0,
                    EndPt = p1,
                    PreferredXDir = preferredXDir
                });
            }
        }

        /// <summary>
        /// 添加真实柱脚构造：柱脚底板 + 4片梯形柱脚加劲肋（加劲肋仅用于真实三维外形，不繁琐列于施工图主材表）。
        /// </summary>
        internal static void AddColumnBaseWithStiffeners(
            List<SolidMemberPart> parts,
            Point3d basePt,
            SectionProfile colProf,
            double plateThickness = 20.0,
            double padMm = 120.0,
            string plateRoleName = "柱脚底板",
            Vector3d? colXDir = null)
        {
            if (parts == null || colProf == null) return;
            double px = colProf.H + padMm;
            double py = colProf.B + padMm;
            double th = Math.Max(12.0, plateThickness);

            // 若柱强轴旋转了90°（沿Y向），交换底板XY尺寸
            bool rotatedY = colXDir.HasValue && Math.Abs(colXDir.Value.Y) > Math.Abs(colXDir.Value.X);
            double sizeX = rotatedY ? py : px;
            double sizeY = rotatedY ? px : py;
            AddBasePlate(parts, plateRoleName, basePt, sizeX, sizeY, th);

            // 在底板顶面沿柱翼缘外侧添加2片梯形加劲肋
            double ribH = Math.Min(220.0, Math.Max(110.0, colProf.H * 0.75));
            double ribReach = Math.Max(35.0, padMm * 0.42);
            double ribTopW = Math.Max(15.0, ribReach * 0.28);
            double ribT = 10.0;
            double halfColH = colProf.H * 0.5;

            Vector3d xAxis = rotatedY ? Vector3d.YAxis : Vector3d.XAxis;
            Vector3d yAxis = Vector3d.ZAxis;

            foreach (double sign in new[] { -1.0, 1.0 })
            {
                Point3d ribOrigin = basePt + xAxis * (sign * halfColH) + new Vector3d(0, 0, th);
                var poly = new List<Point2d>
                {
                    new Point2d(0, 0),
                    new Point2d(sign * ribReach, 0),
                    new Point2d(sign * ribReach, 20.0),
                    new Point2d(sign * ribTopW, ribH),
                    new Point2d(0, ribH)
                };
                Solid3d rib = SectionSolidBuilder.CreateExtrudedPolygonPlate(poly, ribT, ribOrigin, xAxis, yAxis);
                if (rib != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = rib,
                        RoleName = "柱脚加劲肋",
                        SectionName = $"PL{ribT:0}x{ribReach:0}x{ribH:0}",
                        IsPlate = true,
                        StartPt = ribOrigin,
                        EndPt = ribOrigin + new Vector3d(0, 0, ribH)
                    });
                }
            }
        }

        /// <summary>
        /// 添加梁柱节点三角形加腋板（在 XZ 平面内，位于梁底与柱侧交角处）。
        /// </summary>
        internal static void AddHaunchGussetXZ(
            List<SolidMemberPart> parts,
            Point3d cornerPt,
            double signX,
            double signZ,
            double reachX,
            double dropZ,
            double thickness = 12.0)
        {
            if (parts == null) return;
            var poly = new List<Point2d>
            {
                new Point2d(0, 0),
                new Point2d(signX * reachX, 0),
                new Point2d(0, signZ * dropZ)
            };
            Solid3d plate = SectionSolidBuilder.CreateExtrudedPolygonPlate(
                poly, thickness, cornerPt, Vector3d.XAxis, Vector3d.ZAxis);
            if (plate != null)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = plate,
                    RoleName = "梁柱加腋板",
                    SectionName = $"PL{thickness:0}x{reachX:0}x{dropZ:0}",
                    IsPlate = true,
                    StartPt = cornerPt,
                    EndPt = cornerPt + new Vector3d(signX * reachX, 0, 0)
                });
            }
        }

        internal static void AddBasePlate(
            List<SolidMemberPart> parts,
            string roleName,
            Point3d bottomCenter,
            double sizeX,
            double sizeY,
            double thicknessZ)
        {
            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(Math.Max(sizeX, 10), Math.Max(sizeY, 10), Math.Max(thicknessZ, 4));
            box.TransformBy(Matrix3d.Displacement(
                bottomCenter + new Vector3d(0, 0, thicknessZ * 0.5) - Point3d.Origin));

            parts.Add(new SolidMemberPart
            {
                Solid = box,
                RoleName = roleName,
                SectionName = $"PL{thicknessZ:0}x{sizeX:0}x{sizeY:0}",
                Section = null,
                IsPlate = true,
                StartPt = bottomCenter,
                EndPt = bottomCenter + new Vector3d(0, 0, thicknessZ)
            });
        }

        /// <summary>
        /// 可绕竖轴旋转的钢板（踏步板、平台板、节点板等）。
        /// sizeX 为旋转后 X 向尺寸，sizeY 为 Y 向尺寸，thicknessZ 为板厚。
        /// </summary>
        internal static void AddRotatedPlate(
            List<SolidMemberPart> parts,
            string roleName,
            Point3d bottomCenter,
            double sizeX,
            double sizeY,
            double thicknessZ,
            double rotationRad)
        {
            if (parts == null) return;
            double sx = Math.Max(sizeX, 10.0);
            double sy = Math.Max(sizeY, 10.0);
            double th = Math.Max(thicknessZ, 4.0);

            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(sx, sy, th);
            if (Math.Abs(rotationRad) > 1e-9)
                box.TransformBy(Matrix3d.Rotation(rotationRad, Vector3d.ZAxis, Point3d.Origin));
            box.TransformBy(Matrix3d.Displacement(
                bottomCenter + new Vector3d(0, 0, th * 0.5) - Point3d.Origin));

            parts.Add(new SolidMemberPart
            {
                Solid = box,
                RoleName = roleName,
                SectionName = $"PL{th:0}x{sx:0}x{sy:0}",
                IsPlate = true,
                StartPt = bottomCenter,
                EndPt = bottomCenter + new Vector3d(0, 0, th)
            });
        }

        /// <summary>
        /// 计算构件下料零件明细表（纯数学计算，耗时 < 0.1ms，且 PartNo #1, #2... 与轴测图引线编号 100% 对应）
        /// </summary>
        public static List<MemberPartBillItem> CalculatePartBillItems(SteelStructureParams p)
        {
            var list = new List<MemberPartBillItem>();
            SectionProfile col = SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile beam = SectionCatalogService.GetByName(p.BeamSection);
            SectionProfile brace = SectionCatalogService.GetByName(p.BraceSection);
            SectionProfile pipe = SectionCatalogService.GetByName("P42x3.5");

            double span = Math.Max(p.Span, 250.0);
            double len = Math.Max(p.Length, 200.0);
            double h = Math.Max(p.Height, 250.0);
            double subH = Math.Max(p.SubHeight, 80.0);

            int seq = 1;
            Action<string, SectionProfile, int, double> addRow = (role, prof, count, singleLenMm) =>
            {
                double totalLenM = (count * singleLenMm) * 0.001;
                list.Add(new MemberPartBillItem
                {
                    ParentTag = p.Tag,
                    PartNo = seq++,
                    PartRole = role,
                    SectionName = prof.Name,
                    ShapeTypeName = prof.ShapeTypeDisplayName,
                    Material = p.Material,
                    Count = count,
                    SingleLengthMm = Math.Round(singleLenMm, 0),
                    UnitWeightKgPerM = prof.UnitWeightKgPerM,
                    TotalWeightKg = Math.Round(totalLenM * prof.UnitWeightKgPerM, 2),
                    TotalSurfaceAreaM2 = Math.Round(totalLenM * prof.PerimeterMPerM, 2)
                });
            };

            Action<string, double, double, double, int> addPlate = (role, thicknessMm, widthMm, lengthMm, count) =>
            {
                double t = Math.Max(2.0, thicknessMm);
                double w2 = Math.Max(10.0, widthMm);
                double l2 = Math.Max(10.0, lengthMm);
                double oneKg = t * w2 * l2 * 7.85e-6;
                list.Add(new MemberPartBillItem
                {
                    ParentTag = p.Tag,
                    PartNo = seq++,
                    PartRole = role,
                    SectionName = $"PL{t:0}x{w2:0}x{l2:0}",
                    ShapeTypeName = "钢板",
                    Material = p.Material,
                    Count = count,
                    SingleLengthMm = Math.Round(l2, 0),
                    UnitWeightKgPerM = 0.0,
                    TotalWeightKg = Math.Round(oneKg * count, 2),
                    TotalSurfaceAreaM2 = Math.Round(2.0 * w2 * l2 * count / 1e6, 2)
                });
            };

            switch (p.StructureType)
            {
                case ParametricStructureType.PortalFrame:
                    addRow("框架立柱", col, 2, h);
                    addRow("顶部主梁", beam, 1, span);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 2);
                    break;
                case ParametricStructureType.MultiSpanPortalFrame:
                {
                    int bays = Math.Max(2, p.BayCount);
                    addRow("边立柱", col, 2, h);
                    addRow("中立柱", col, bays - 1, h);
                    addRow("连续主梁", beam, 1, span);
                    addRow("梁柱隅撑", brace, bays * 2, Math.Min(span / bays * 0.25, 650.0));
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, bays + 1);
                    break;
                }
                case ParametricStructureType.BracedFrame:
                {
                    addRow("框架立柱", col, 2, h);
                    addRow("顶部与中部横梁", beam, 2, span);
                    double diag = Math.Sqrt(Math.Pow(span * 0.5, 2) + Math.Pow(h - subH, 2));
                    addRow("人字斜撑", brace, 2, diag);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 2);
                    addPlate("人字节点板", 12, Math.Max(160.0, brace.H * 1.4), Math.Max(220.0, brace.H * 2.2), 1);
                    break;
                }
                case ParametricStructureType.DoubleTierFrame:
                    addRow("管廊立柱", col, 2, h);
                    addRow("上下层横梁", beam, 2, span);
                    addRow("斜隅撑", brace, 2, 620.0);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 2);
                    break;
                case ParametricStructureType.MultiBaySpaceFrame:
                    addRow("框架立柱", col, 4, h);
                    addRow("横向主梁", beam, 4, span);
                    addRow("纵向主梁", beam, 4, len);
                    addRow("平台次梁", brace, 2, span);
                    addRow("柱间斜撑", brace, 2, Math.Sqrt(len * len + subH * subH));
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 4);
                    break;
                case ParametricStructureType.CantileverBracket:
                {
                    addRow("附墙立柱", col, 1, h);
                    addRow("悬挑主梁", beam, 1, span);
                    double diag = Math.Sqrt(span * span * 0.78 + subH * subH);
                    addRow("斜撑杆", brace, 1, diag);
                    addPlate("柱脚锚固板", 20, col.H + 100, col.B + 100, 1);
                    break;
                }
                case ParametricStructureType.SpacePlatform:
                {
                    double railH = Math.Max(subH, 1050.0);
                    double perimeter = 2.0 * (span + len);
                    int railPosts = 8;
                    addRow("平台立柱", col, 4, h);
                    addRow("横向主梁", beam, 2, span);
                    addRow("纵向边梁", beam, 2, len);
                    addRow("平台次梁", brace, 2, span);
                    addRow("护栏立柱", pipe, railPosts, railH);
                    addRow("顶部扶手与中横杆", pipe, 8, perimeter / 4.0);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 4);
                    addPlate("平台花纹钢板", 8, span, len, 1);
                    break;
                }
                case ParametricStructureType.CantileverWalkway:
                {
                    int bCount = Math.Max(2, (int)Math.Ceiling(span / 1800.0) + 1);
                    double railH = Math.Max(subH, 1050.0);
                    addRow("悬挑牛腿主梁", col, bCount, len);
                    addRow("牛腿三角斜撑", brace, bCount, len * 1.15);
                    addRow("走道内外纵梁", beam, 2, span);
                    addRow("外侧连续扶手与中杆", pipe, 2, span);
                    addRow("走道栏杆立柱", pipe, bCount, railH);
                    addPlate("附墙锚固板", 16, 180, Math.Max(p.Height * 0.4, 450.0) + 140, bCount);
                    addPlate("走道钢格栅板", 8, span, len, 1);
                    break;
                }
                case ParametricStructureType.RoofTruss:
                {
                    addRow("桁架立柱", col, 2, h);
                    addRow("桁架下弦杆", beam, 1, span);
                    double slopeLen = Math.Sqrt(Math.Pow(span * 0.5, 2) + Math.Pow(subH, 2));
                    addRow("双坡上弦杆", beam, 2, slopeLen);
                    addRow("腹杆组件", brace, 5, subH * 0.88);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, 2);
                    addPlate("屋脊与下弦节点板", 12, Math.Max(160.0, brace.H * 1.4), Math.Max(220.0, brace.H * 2.2), 2);
                    break;
                }
                case ParametricStructureType.PipeBridgeTruss:
                {
                    int panels = Math.Max(3, (int)Math.Round(span / Math.Max(h, 1500.0)));
                    addRow("上下弦纵杆", col, 4, span);
                    addRow("承重与联系横梁", beam, (panels + 1) * 2, len);
                    addRow("桁架竖杆", brace, (panels + 1) * 2, h);
                    double diag = Math.Sqrt(Math.Pow(span / panels, 2) + h * h);
                    addRow("侧面斜腹杆", brace, panels * 2, diag);
                    break;
                }
                case ParametricStructureType.SpiralStair:
                {
                    int steps = Math.Max(8, (int)Math.Round(h / 220.0));
                    double rad = Math.Max(subH, 90.0) * Math.PI / 180.0;
                    double arcOuter = Math.Sqrt(Math.Pow((span * 0.5) * rad, 2) + h * h);
                    double stairOuterR = Math.Max(span * 0.5, 900.0);
                    double stairInnerR = Math.Max(stairOuterR - len, 350.0);
                    double stepRadial = Math.Max(stairOuterR - stairInnerR + 50.0, 200.0);
                    int solidSteps = Math.Min(steps, 12);
                    int helixSeg = Math.Max(6, Math.Min(14, (int)Math.Ceiling(rad / (Math.PI / 7.5))));
                    int postCount = Math.Max(1, solidSteps / Math.Max(1, solidSteps / 6)) + 2;
                    addRow("内外螺旋斜梁", col, 2, arcOuter);
                    addPlate("防滑踏步板", 8, 250, stepRadial, solidSteps);
                    addRow("螺旋扶手与栏杆柱", beam, helixSeg * 2 + postCount, 1150.0);
                    break;
                }
                case ParametricStructureType.StraightStair:
                {
                    double slopeL = Math.Sqrt(span * span + h * h);
                    int steps = Math.Max(4, (int)Math.Round(h / 200.0));
                    int posts = (Math.Max(2, stepCountToPosts(steps))) * 2;
                    addRow("双侧梯梁(斜梁)", col, 2, slopeL);
                    addPlate("斜梯踏步板", 8, 250, Math.Max(len, 650.0), steps);
                    addRow("双侧连续斜扶手与横杆", pipe, 4, slopeL);
                    addRow("斜梯栏杆立柱", pipe, posts, Math.Max(subH, 1000.0));
                    addPlate("梯脚底板", 16, 180, 120, 2);
                    break;
                }
                case ParametricStructureType.SafetyCagedLadder:
                {
                    SectionProfile pStile = SectionCatalogService.GetByName("P48x3.5");
                    SectionProfile pRung = SectionCatalogService.GetByName("P32x3.2");
                    int rungs = Math.Max(4, (int)(h / 300.0));
                    int hoops = Math.Max(2, (int)((h + 1100.0 - subH) / 1100.0) + 1);
                    addRow("直梯双侧立管", pStile, 2, h + 1100.0);
                    addRow("防滑踏棍", pRung, rungs, span);
                    addRow("安全护笼横箍", pRung, hoops, Math.PI * Math.Max(len, 700.0) * 0.75);
                    addRow("护笼纵向立杆", pRung, 5, Math.Max(600.0, h + 1100.0 - subH));
                    break;
                }
                case ParametricStructureType.HandrailGuardrail:
                {
                    double lenVal = Math.Max(span, 400.0);
                    double spacing = Math.Max(subH, 900.0);
                    if (spacing > 1500.0) spacing = 1100.0;
                    int postCount = HandrailChainMath.ComputePostOffsets(lenVal, spacing, p.SkipStartPost).Count;
                    addRow("栏杆立柱", col, postCount, h);
                    addRow("顶部连续扶手管", beam, 1, span);
                    addRow("中部安全横杆", beam, 1, span);
                    addPlate("立柱法兰底板", 12, 120, 120, postCount);
                    break;
                }
                case ParametricStructureType.LinearSteelMember:
                {
                    double l3d = Math.Sqrt(span * span + p.EndPointOffsetZ * p.EndPointOffsetZ);
                    addRow("主型钢杆件", col, 1, l3d);
                    break;
                }
                case ParametricStructureType.SteelColumn:
                    addRow("型钢立柱", col, 1, h);
                    break;
                case ParametricStructureType.SteelPlate:
                {
                    double t = Math.Max(2.0, p.PlateThickness);
                    bool isCheckered = p.PlateSurfaceType == SteelPlateSurfaceType.Checkered;
                    string shapeName = isCheckered ? "花纹钢板" : "钢板";
                    string roleName = isCheckered ? "花纹钢板" : "钢板";
                    string prefix = isCheckered ? "花纹钢板" : "PL";
                    // 花纹钢板按 GB/T 3277 考虑花纹附加重量（约 +1.7 kg/m²）
                    double patternExtraKgPerM2 = isCheckered ? 1.7 : 0.0;

                    void addPlateRow(string partRole, string secName, int count, double singleLenMm, double singleAreaM2)
                    {
                        double totalAreaM2 = Math.Max(0.0, singleAreaM2) * Math.Max(1, count);
                        double weightKg = totalAreaM2 * (t * 7.85 + patternExtraKgPerM2);
                        list.Add(new MemberPartBillItem
                        {
                            ParentTag = p.Tag,
                            PartNo = seq++,
                            PartRole = partRole,
                            SectionName = secName,
                            ShapeTypeName = shapeName,
                            Material = p.Material,
                            Count = Math.Max(1, count),
                            SingleLengthMm = Math.Round(Math.Max(1.0, singleLenMm), 0),
                            UnitWeightKgPerM = 0.0,
                            TotalWeightKg = Math.Round(weightKg, 2),
                            TotalSurfaceAreaM2 = Math.Round(2.0 * totalAreaM2, 2),
                            TotalVolumeM3 = Math.Round(totalAreaM2 * t * 0.001, 4)
                        });
                    }

                    if (p.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                    {
                        double weirLen = Math.Max(100.0, p.Span);
                        double weirH = Math.Max(80.0, p.Height);
                        int nc = Math.Max(1, p.PlateWeirNotchCount);
                        List<Point2d> weirContour = BuildTriangularWeirContour(
                            weirLen, weirH, p.PlateWeirNotchWidth, p.PlateWeirNotchDepth, nc);
                        double areaMm2 = 0.0;
                        for (int i = 0; i < weirContour.Count; i++)
                        {
                            Point2d a = weirContour[i];
                            Point2d b = weirContour[(i + 1) % weirContour.Count];
                            areaMm2 += (a.X * b.Y - b.X * a.Y);
                        }
                        double areaM2 = Math.Abs(areaMm2) * 0.5 / 1e6;
                        addPlateRow(
                            "三角堰板",
                            $"{prefix}{t:0.#}x{weirH:0.#}x{weirLen:0.#} 三角堰({nc}缺口)",
                            1, weirLen, areaM2);
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                    {
                        double tLen = Math.Max(100.0, p.Span);
                        double tWid = Math.Max(t * 3.0, p.Length);
                        double tH = Math.Max(t * 2.0, p.Height);
                        double wallH = Math.Max(10.0, tH - t);
                        double innerW = Math.Max(10.0, tWid - t * 2.0);
                        addPlateRow("水槽底板", $"{prefix}{t:0.#}x{tWid:0.#}x{tLen:0.#}", 1, tLen, (tLen * tWid) / 1e6);
                        addPlateRow("水槽侧壁", $"{prefix}{t:0.#}x{wallH:0.#}x{tLen:0.#}", 2, tLen, (tLen * wallH) / 1e6);
                        addPlateRow("水槽端板", $"{prefix}{t:0.#}x{wallH:0.#}x{innerW:0.#}", 2, innerW, (innerW * wallH) / 1e6);
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        double tw = Math.Max(200.0, p.Span);
                        double tl = Math.Max(200.0, p.Length);
                        double hh = Math.Max(150.0, p.Height);
                        double bw = Math.Max(60.0, Math.Min(tw - t * 2.0, p.PlateBottomWidth));
                        double bl = Math.Max(60.0, Math.Min(tl - t * 2.0, p.PlateBottomLength));
                        double slopeH_FB = Math.Sqrt(Math.Pow((tl - bl) * 0.5, 2.0) + hh * hh);
                        double slopeH_LR = Math.Sqrt(Math.Pow((tw - bw) * 0.5, 2.0) + hh * hh);
                        double areaFB = ((tw + bw) * 0.5 * slopeH_FB) / 1e6;
                        double areaLR = ((tl + bl) * 0.5 * slopeH_LR) / 1e6;
                        addPlateRow("泥斗前后斜板", $"{prefix}{t:0.#}x{slopeH_FB:0.#}x{tw:0.#}/{bw:0.#}", 2, tw, areaFB);
                        addPlateRow("泥斗左右斜板", $"{prefix}{t:0.#}x{slopeH_LR:0.#}x{tl:0.#}/{bl:0.#}", 2, tl, areaLR);
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
                    {
                        double plateH = Math.Max(50.0, p.Height);
                        double wh = Math.Max(0.0, p.PlateWaveHeight);
                        double wl = Math.Max(20.0, p.PlateWaveLength);
                        bool isWave = wh > 1.0 && wl > 5.0;
                        double expLen = 0.0;
                        List<Point2d> pathPts = ResolvePathExtrudedBasePath(p);
                        if (pathPts.Count >= 2)
                        {
                            BuildPathExtrudedPlateFootprint(pathPts, t, p.PlanAlign, wh, wl, out expLen);
                        }
                        if (expLen < 10.0)
                        {
                            double baseLen = Math.Max(10.0, p.Span);
                            double waveFactor = isWave ? Math.Sqrt(1.0 + Math.Pow(4.0 * wh / wl, 2.0)) : 1.0;
                            expLen = baseLen * waveFactor;
                        }
                        string waveTag = isWave ? $" 瓦楞(H{wh:0.#}/L{wl:0.#})" : string.Empty;
                        addPlateRow(
                            isWave ? "瓦楞/折板钢板" : roleName,
                            $"{prefix}{t:0.#}x{plateH:0.#}x{expLen:0}{waveTag}",
                            1, expLen, (expLen * plateH) / 1e6);
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.Polygon && p.GetPlateContourPoints().Count >= 3)
                    {
                        double areaMm2 = p.ComputePolygonPlateAreaMm2();
                        double areaM2 = areaMm2 / 1e6;
                        addPlateRow(roleName, $"{prefix}{t:0.#} 异形({areaM2:0.###}m2)", 1, Math.Max(10.0, p.Span), areaM2);
                    }
                    else
                    {
                        double w2 = p.PlateOrientation == SteelPlateOrientation.Vertical
                            ? Math.Max(10.0, p.Height)
                            : Math.Max(10.0, p.Length);
                        double l2 = Math.Max(10.0, p.Span);
                        addPlateRow(roleName, $"{prefix}{t:0.#}x{w2:0.#}x{l2:0.#}", 1, l2, (w2 * l2) / 1e6);
                    }

                    if (p.PlateBoltEnabled)
                    {
                        int boltCount = Math.Max(1, Math.Min(20, p.PlateBoltRows)) *
                                        Math.Max(1, Math.Min(20, p.PlateBoltColumns));
                        BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(
                            (int)Math.Round(Math.Max(8.0, Math.Min(48.0, p.PlateBoltDiameter))));
                        int boltLen = p.PlateBoltLength > 1.0
                            ? (int)Math.Round(p.PlateBoltLength)
                            : BoltCatalogService.ComputeStandardBoltLengthMm(bolt, t);
                        double unitKg = BoltCatalogService.ComputeUnitWeightKg(bolt, boltLen);
                        list.Add(new MemberPartBillItem
                        {
                            ParentTag = p.Tag,
                            PartNo = seq++,
                            PartRole = "高强螺栓",
                            SectionName = $"{bolt.Designation}×{boltLen}",
                            ShapeTypeName = "螺栓连接副",
                            Material = "10.9S",
                            Count = boltCount,
                            SingleLengthMm = boltLen,
                            UnitWeightKgPerM = 0.0,
                            TotalWeightKg = Math.Round(unitKg * boltCount, 2)
                        });
                    }
                    break;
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
                    PipeSupportBuilder.CalculateBillItems(list, p, col, beam, brace, addRow, addPlate, ref seq);
                    break;
                case ParametricStructureType.ArcSteelMember:
                {
                    double sweep = Math.Min(360.0, Math.Max(1.0, p.SubHeight)) * Math.PI / 180.0;
                    double rise = p.EndPointOffsetZ;
                    double arcLen = Math.Sqrt(Math.Pow(Math.Max(p.Span, 20.0) * sweep, 2) + rise * rise);
                    addRow("弧形型钢", col, 1, arcLen);
                    break;
                }
                case ParametricStructureType.SpiralSteelMember:
                {
                    double radius = Math.Max(p.Length, 1.0);
                    double top = p.TopRadius > 1.0 ? p.TopRadius : radius;
                    double meanR = (radius + top) * 0.5;
                    double turns = SpiralTurns(p.SubHeight);
                    double axisLen = Math.Max(p.Span, 1.0);
                    double helix = Math.Sqrt(Math.Pow(Math.PI * 2.0 * meanR * turns, 2) + axisLen * axisLen);
                    addRow("螺旋型钢", col, 1, helix);
                    break;
                }
                case ParametricStructureType.VesselSupport:
                    addRow("鞍座底板与腹板", col, 2, span * 0.75);
                    addRow("弧形鞍面板", beam, 1, span * 0.85);
                    addRow("竖向加劲肋", brace, 3, h * 0.65);
                    addPlate("鞍座底板", 24, span * 0.78, len, 1);
                    addPlate("鞍座腹板", 20, span * 0.70, h * 0.55, 1);
                    break;
                case ParametricStructureType.TowerCircularPlatform:
                {
                    double rIn = Math.Max(span * 0.5, 450.0);
                    double rOut = rIn + Math.Max(len, 700.0);
                    double sweepRad = Math.Min(360.0, Math.Max(60.0, subH)) * Math.PI / 180.0;
                    int brackets = Math.Max(3, (int)Math.Ceiling(subH / 40.0) + 1);
                    addRow("塔器悬挑牛腿梁", col, brackets, len);
                    addRow("牛腿斜撑杆", brace, brackets, Math.Sqrt(len * len + h * h));
                    addRow("内外弧形环梁", beam, 2, (rIn + rOut) * 0.5 * sweepRad);
                    addRow("外环顶部扶手与中杆", pipe, 2, rOut * sweepRad);
                    addRow("外环栏杆立柱", pipe, brackets, 1050.0);
                    break;
                }
                case ParametricStructureType.VerticalVesselSkirt:
                {
                    int gussets = Math.Max(8, p.BayCount);
                    addPlate("裙座圆筒体", 18, Math.PI * span, h, 1);
                    addPlate("地脚螺栓底环板", 28, len, Math.PI * (span + len), 1);
                    addPlate("座圈竖向筋板", 16, len * 0.65, 260, gussets);
                    break;
                }
                case ParametricStructureType.PipeShoeSupport:
                {
                    addPlate("管托滑动底板", 16, Math.Max(subH, span * 0.7), len, 1);
                    addPlate("管托纵向主腹板", 14, Math.Max(80.0, h - span * 0.5), len, 1);
                    addPlate("管托横向加劲肋", 12, Math.Max(subH, span * 0.6), Math.Max(80.0, h - span * 0.5), 2);
                    addRow("弧形承重鞍板", beam, 1, Math.PI * span * 0.4);
                    addRow("重型双螺栓管卡", brace, 2, Math.PI * span * 0.6);
                    break;
                }
                case ParametricStructureType.TankRoofHandrail:
                {
                    double r = Math.Max(span * 0.5, 600.0);
                    double sweepDeg = Math.Min(360.0, Math.Max(60.0, subH));
                    double sweepRad = sweepDeg * Math.PI / 180.0;
                    bool isClosed = sweepDeg >= 355.0;
                    double arcLen = r * sweepRad;
                    double effectiveMaxSpacing = Math.Min(1100.0, arcLen / (isClosed ? 4.0 : 3.0));
                    List<double> postOffsets = HandrailChainMath.ComputePostOffsets(arcLen, effectiveMaxSpacing, p.SkipStartPost && !isClosed);
                    int posts = isClosed ? Math.Max(0, postOffsets.Count - 1) : postOffsets.Count;
                    addRow("罐顶栏杆立柱", col, posts, h);
                    addRow("环形顶部扶手", beam, 1, arcLen);
                    addRow("环形中部横杆", beam, 1, arcLen);
                    addPlate("立柱连接底板", 12, 120, 120, posts);
                    break;
                }
                case ParametricStructureType.SubstationGantryFrame:
                {
                    double legLen = Math.Sqrt(Math.Pow(len * 0.5, 2) + h * h);
                    int panels = Math.Max(4, (int)Math.Round(span / 1600.0));
                    addRow("A字柱斜腿主材", col, 4, legLen);
                    addRow("A字柱水平横隔", brace, 6, len * 0.5);
                    addRow("格构梁上下弦杆", beam, 3, span);
                    addRow("格构梁斜腹杆", brace, (panels + 1) * 3, 1100.0);
                    addRow("柱顶避雷针架", brace, 2, subH);
                    addPlate("构架柱法兰底板", 24, col.H + 140, col.B + 140, 4);
                    break;
                }
                case ParametricStructureType.CableTrenchSupport:
                {
                    int cols = Math.Max(2, (int)Math.Ceiling(span / 1500.0) + 1);
                    int tiers = Math.Max(2, Math.Min(6, p.BayCount));
                    addRow("电缆沟槽钢立柱", col, cols, h);
                    addRow("角钢悬臂托臂", beam, cols * tiers, len);
                    addPlate("纵向接地扁钢(-50x5)", 6, 50, span, 1);
                    addPlate("预埋锚固板", 12, 140, 140, cols * 2);
                    break;
                }
                case ParametricStructureType.CraneRunwayGirder:
                {
                    double flangeW = Math.Max(320.0, h * 0.42);
                    int ribs = Math.Max(3, (int)Math.Round(span / Math.Max(800.0, subH)) + 1);
                    addPlate("吊车梁上下翼缘板", 24, flangeW, span, 2);
                    addPlate("吊车梁主腹板", 16, h - 48.0, span, 1);
                    addPlate("制动走道花纹钢板", 10, len, span, 1);
                    addRow("制动边梁", beam, 1, span);
                    addPlate("腹板竖向加劲肋", 14, flangeW * 0.9, h - 48.0, ribs);
                    addPlate("重型起重机钢轨(QU轨)", 40, 130, span, 1);
                    break;
                }
                case ParametricStructureType.CrossBracingFrame:
                {
                    double corbelZ = Math.Min(Math.Max(subH, h * 0.55), h - 800.0);
                    double diagLow = Math.Sqrt(span * span + corbelZ * corbelZ);
                    double diagUp = Math.Sqrt(span * span + Math.Pow(h - corbelZ, 2));
                    addRow("厂房左右主柱", col, 2, h);
                    addRow("柱顶与中部刚性系杆", beam, 2, span);
                    addRow("下柱交叉斜撑", brace, 2, diagLow);
                    addRow("上柱交叉斜撑", brace, 2, diagUp);
                    addPlate("交叉节点连接板", 16, 320, 320, 2);
                    addPlate("柱脚底板", 24, col.H + 140, col.B + 140, 2);
                    break;
                }
                case ParametricStructureType.SubstationLightningMast:
                {
                    int tiers = Math.Max(4, Math.Min(12, p.BayCount));
                    double halfBase = Math.Max(span * 0.5, 650.0);
                    double legLen = Math.Sqrt(2 * Math.Pow(halfBase * 0.72, 2) + h * h);
                    addRow("避雷针塔斜柱主材", col, 4, legLen);
                    addRow("塔身水平横隔", brace, tiers * 4, halfBase * 1.25);
                    addRow("塔身斜腹杆", brace, (tiers + 2) * 4, halfBase * 1.5);
                    addRow("顶部钢管避雷针", beam, 1, Math.Max(subH, 2000.0) * 0.62);
                    addRow("避雷针尖杆", brace, 1, Math.Max(subH, 2000.0) * 0.38);
                    addPlate("塔脚法兰底板", 24, col.H + 140, col.B + 140, 4);
                    addPlate("塔顶避雷针法兰", 24, halfBase * 0.56 + 180, halfBase * 0.56 + 180, 1);
                    break;
                }
                case ParametricStructureType.SubstationEquipmentSupport:
                {
                    addRow("一次设备立柱", col, 2, h);
                    addRow("设备安装顶梁", beam, 1, span + 300.0);
                    addRow("中部水平系杆", brace, 1, span);
                    if (span >= 650.0)
                        addRow("支架斜腹杆", brace, 2, Math.Sqrt(span * span + Math.Pow(h * 0.52, 2)));
                    addPlate("设备支架柱脚底板", 20, col.H + 140, col.B + 140, 2);
                    addPlate("设备安装法兰板", 16, Math.Max(360, span * 0.35), Math.Max(320, len), span >= 700.0 ? 2 : 1);
                    break;
                }
                case ParametricStructureType.SubstationBusbarBridge:
                {
                    int frames = Math.Max(2, p.BayCount > 1 ? p.BayCount + 1 : (int)Math.Ceiling(span / 4500.0) + 1);
                    addRow("管母线支撑立柱", col, frames * 2, h);
                    addRow("管母线支撑横梁", beam, frames, Math.Max(len, 1800.0) + 440.0);
                    addRow("支柱绝缘子钢底座", brace, frames * 3, Math.Max(subH * 0.45, 380.0));
                    addRow("管母线导体参考线", brace, 3, span);
                    addPlate("管母线支架柱脚底板", 22, col.H + 140, col.B + 140, frames * 2);
                    addPlate("绝缘子安装法兰", 14, 260, 260, frames * 3);
                    break;
                }
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                {
                    int bays = Math.Max(2, p.BayCount);
                    double pitch = span / bays;
                    int tiers = Math.Max(2, (int)Math.Floor((h - 600.0) / Math.Max(1100.0, subH)));
                    int braceBays = bays >= 3 ? 2 : 1;
                    addRow("防火墙H型钢立柱", col, bays + 1, h);
                    addRow("墙顶与抗风横梁", beam, tiers + 1, span);
                    addRow("墙体柱间交叉斜撑", brace, braceBays * 2, Math.Sqrt(pitch * pitch + h * h));
                    addPlate("防火墙柱脚底板", 24, col.H + 160, Math.Max(col.B + 160, len + 160), bays + 1);
                    break;
                }
                case ParametricStructureType.SubstationGISPlatform:
                {
                    int bays = Math.Max(2, p.BayCount);
                    double rH = Math.Max(subH, 1050.0);
                    addRow("GIS平台立柱", col, (bays + 1) * 2, h);
                    addRow("平台纵横向主次梁", beam, 2, span);
                    addRow("平台横向次梁", beam, bays + 1, len);
                    addRow("安全护栏立柱与横杆", brace, (bays + 1) * 2 + 6, rH + span * 0.35);
                    addPlate("花纹钢板平台面", 8, len, span, 1);
                    addPlate("平台柱脚底板", 20, col.H + 120, col.B + 120, (bays + 1) * 2);
                    break;
                }
                case ParametricStructureType.SubstationTransformerGantry:
                {
                    int tiers = Math.Max(4, Math.Min(10, p.BayCount));
                    int panels = Math.Max(4, (int)Math.Round(span / 1500.0));
                    addRow("主变门架格构柱主材", col, 8, h + 1000.0);
                    addRow("门架格构横梁弦杆", beam, 4, span);
                    addRow("格构柱及横梁腹杆", brace, tiers * 16 + panels * 6, 1100.0);
                    addRow("门架地线柱", brace, 2, Math.Max(subH, 1800.0));
                    addRow("三相挂线横担", beam, 3, Math.Max(len, 900.0) + 900.0);
                    addPlate("门架柱脚法兰底板", 24, col.H + 140, col.B + 140, 8);
                    break;
                }
                case ParametricStructureType.SubstationCapacitorRack:
                {
                    int tiers = Math.Max(2, Math.Min(4, p.BayCount));
                    int colPairs = span >= 4000.0 ? 3 : 2;
                    addRow("电容器台架立柱", col, colPairs * 2, h);
                    addRow("电容器纵横向支撑梁", beam, tiers * 2, span);
                    addRow("电容器横向联系梁", beam, tiers * colPairs, len);
                    addRow("电容器单元托梁与斜撑", brace, tiers + 4, span);
                    addPlate("电容器架柱脚底板", 20, col.H + 120, col.B + 120, colPairs * 2);
                    break;
                }
                case ParametricStructureType.SubstationCableBridge:
                {
                    int cols = Math.Max(2, (int)Math.Ceiling(span / 4500.0) + 1);
                    int tiers = Math.Max(1, Math.Min(3, p.BayCount));
                    addRow("电缆桥架立柱", col, cols, h);
                    addRow("桥架多层托臂横担", beam, cols * tiers, len);
                    addRow("桥架纵向边槽钢", brace, tiers * 2, span);
                    addPlate("桥架柱脚底板", 20, col.H + 140, col.B + 140, cols);
                    addPlate("纵向接地扁钢(-50x5)", 8, 50, span, 1);
                    break;
                }
                case ParametricStructureType.GableEndWindColumnFrame:
                {
                    int bays = Math.Max(2, p.BayCount);
                    addRow("山墙抗风柱", col, bays + 1, h * 0.88);
                    addRow("抗风墙梁", beam, Math.Max(2, (int)Math.Floor(h * 0.78 / Math.Max(subH, 1200.0))), span);
                    addRow("山墙柱间斜撑", brace, 2, Math.Sqrt(Math.Pow(span / bays, 2) + Math.Pow(h * 0.75, 2)));
                    addPlate("抗风柱铰接底板", 20, col.H + 120, col.B + 120, bays + 1);
                    break;
                }
                case ParametricStructureType.MezzanineCompositeFrame:
                {
                    int baysX = Math.Max(2, Math.Min(5, p.BayCount));
                    int baysY = Math.Max(1, Math.Min(3, (int)Math.Round(len / 4000.0)));
                    int cols = (baysX + 1) * (baysY + 1);
                    addRow("夹层钢柱", col, cols, h);
                    addRow("夹层主次梁", beam, baysX + 1, len);
                    addRow("夹层次梁", beam, baysY + 1, span);
                    addPlate("花纹压型钢楼板", 10, len, span, 1);
                    addPlate("夹层柱脚底板", 22, col.H + 140, col.B + 140, cols);
                    break;
                }
                case ParametricStructureType.CrossoverStairBridge:
                {
                    double run = Math.Max(1200.0, Math.Min(h * 1.15, span * 0.36));
                    double platLen = Math.Max(1000.0, span - 2.0 * run);
                    addRow("过桥支架立柱", col, 4, h);
                    addRow("斜梯梯梁与平台纵梁", beam, 2, platLen + 2.0 * Math.Sqrt(run * run + h * h));
                    addRow("连续扶手管与立柱", brace, 4, span + h);
                    addPlate("过桥平台花纹钢板", 8, len, platLen, 1);
                    break;
                }
                case ParametricStructureType.CantileverInspectionPlatform:
                {
                    addRow("悬挑挑梁与边梁", beam, 3, Math.Max(span, len));
                    addRow("悬挑斜撑", col, 2, len * 1.25);
                    addRow("安全护栏杆件", brace, 4, span + 2.0 * len);
                    addPlate("花纹钢板平台面", 8, len, span, 1);
                    break;
                }
                case ParametricStructureType.HeatExchangerRackFrame:
                {
                    int bays = Math.Max(2, Math.Min(4, p.BayCount));
                    addRow("换热器框架立柱", col, (bays + 1) * 2, h + 950.0);
                    addRow("鞍座与顶层承重横梁", beam, (bays + 1) * 3, len);
                    addRow("框架纵向连系梁", beam, 4, span);
                    addRow("抽芯检修单轨吊梁", beam, 1, span + 2200.0);
                    addPlate("框架柱脚底板", 24, col.H + 140, col.B + 140, (bays + 1) * 2);
                    break;
                }
                case ParametricStructureType.FlareStackGuyedTower:
                {
                    int tiers = Math.Max(5, Math.Min(12, p.BayCount));
                    addRow("火炬塔架斜柱主材", col, 4, h);
                    addRow("塔身横隔与斜腹杆", brace, tiers * 8, span * 0.9);
                    addPlate("塔架柱脚底板", 24, col.H + 140, col.B + 140, 4);
                    addPlate("火炬顶部防风平台", 14, span * 0.6, span * 0.6, 1);
                    break;
                }
                case ParametricStructureType.ConveyorGalleryTruss:
                {
                    int panels = Math.Max(4, Math.Min(14, p.BayCount));
                    addRow("通廊桁架上下弦杆", col, 4, span);
                    addRow("通廊支撑排架柱", beam, 4, h);
                    addRow("通廊腹杆与横梁", brace, panels * 6, Math.Max(subH, 2200.0));
                    addPlate("通廊检修走道板", 8, len - 80, span, 1);
                    break;
                }
                case ParametricStructureType.SpaceBarrelVaultTruss:
                {
                    int longBays = Math.Max(3, Math.Min(10, p.BayCount));
                    addRow("网壳边支承立柱", col, (longBays + 1) * 2, h);
                    addRow("拱形上下弦杆", beam, (longBays + 1) * 2, span * 1.15);
                    addRow("网壳纵向系杆与腹杆", brace, 18, len);
                    break;
                }
                case ParametricStructureType.SubstationSwitchyardAssembly:
                {
                    int bays = Math.Max(1, Math.Min(4, p.BayCount));
                    addRow("配电区构架与设备立柱", col, (bays + 1) * 8, h * 0.85);
                    addRow("格构挂线横梁与管母横梁", beam, 8, span);
                    addRow("格构腹杆与绝缘子座", brace, (bays + 1) * 14, 1500.0);
                    addPlate("构架与设备柱脚底板", 24, col.H + 120, col.B + 120, (bays + 1) * 8);
                    break;
                }
                case ParametricStructureType.IndustrialCorridorAssembly:
                {
                    int bays = Math.Max(2, Math.Min(8, p.BayCount));
                    addRow("管廊立柱", col, (bays + 1) * 2, h);
                    addRow("管廊横纵梁与走道托梁", beam, (bays + 1) * 3 + 5, Math.Max(len, span * 0.4));
                    addRow("走道斜撑、护栏与直跑梯", brace, (bays + 1) * 2 + 8, 1600.0);
                    addPlate("走道花纹钢板", 8, 1100, span, 1);
                    break;
                }
                // ---- 区域组合构件 ----
                case ParametricStructureType.PlatformAssembly:
                {
                    double pSpan = Math.Max(span, 1800.0);
                    double pLen = Math.Max(len, 1500.0);
                    double pH = Math.Max(h, 1200.0);
                    double railH = Math.Max(subH, 1050.0);
                    int rawBays = Math.Max(2, p.BayCount);
                    int maxBaysX = Math.Max(1, (int)Math.Floor(pSpan / 2200.0));
                    int maxBaysY = Math.Max(1, (int)Math.Floor(pLen / 2200.0));
                    int baysX = Math.Max(1, Math.Min(Math.Min(6, rawBays), maxBaysX));
                    int baysY = Math.Max(1, Math.Min(Math.Min(4, Math.Max(1, rawBays - 1)), maxBaysY));

                    double colTop = Math.Max(300.0, pH - beam.H);
                    int colCount = (baysX + 1) * (baysY + 1);
                    addRow("平台立柱", col, colCount, colTop);
                    addPlate("柱脚底板", 20, col.H + 100, col.B + 100, colCount);

                    double braceZ0 = Math.Min(150.0, colTop * 0.08);
                    double braceZ1 = Math.Max(braceZ0 + 300.0, colTop - 80.0);
                    double braceDz = braceZ1 - braceZ0;
                    double bayW = pSpan / baysX;
                    double bayD = pLen / baysY;
                    double diagX = Math.Sqrt(bayW * bayW + braceDz * braceDz);
                    double diagY = Math.Sqrt(bayD * bayD + braceDz * braceDz);
                    addRow("柱间支撑", brace, 4, diagY);
                    addRow("柱间支撑", brace, 2, diagX);

                    addRow("平台主梁", beam, baysY + 1, pSpan);
                    addRow("平台主梁", beam, baysX + 1, pLen);
                    addRow("平台次梁", brace, baysY, pSpan);
                    addPlate("平台花纹钢板", 8, pSpan, pLen, 1);

                    double stairWidth = Math.Min(900.0, Math.Max(700.0, pSpan * 0.35));
                    double perimRail = Math.Max(1000.0, 2.0 * (pSpan + pLen) - stairWidth);
                    int postsX = Math.Max(2, (int)Math.Ceiling(pSpan / 1500.0));
                    int postsY = Math.Max(2, (int)Math.Ceiling(pLen / 1500.0));
                    int railPosts = (postsX + 1) + Math.Max(0, postsY - 1) * 2 + 4;
                    addRow("护栏立柱", pipe, railPosts, railH);
                    addRow("顶部扶手", pipe, 1, perimRail);
                    addRow("中横杆", pipe, 1, perimRail);

                    SectionProfile stairStr = SectionCatalogService.TryFindByName("C16a")
                        ?? SectionCatalogService.TryFindByName("C160x60x20x2.5")
                        ?? beam;
                    double runY = Math.Max(1200.0, pH);
                    double slopeLen = Math.Sqrt(runY * runY + pH * pH);
                    int steps = Math.Max(4, (int)Math.Round(pH / 190.0));
                    addRow("斜梯梯梁", stairStr, 2, slopeLen);
                    addPlate("梯脚底板", 14, 160, 180, 2);
                    addPlate("斜梯踏步板", 8, stairWidth, 240.0, Math.Max(1, steps - 1));
                    addRow("梯顶扶手", pipe, 2, slopeLen);
                    addRow("梯中横杆", pipe, 2, slopeLen);
                    addRow("梯扶手立柱", pipe, stepCountToPosts(steps) * 2, Math.Max(railH, 900.0));
                    break;
                }
                case ParametricStructureType.ColumnRowAssembly:
                {
                    int count = Math.Max(2, Math.Min(30, Math.Max(2, p.BayCount)));
                    double colSpacing = Math.Max(span, 1500.0);
                    double pitch = len > colSpacing * 1.5 ? len / (count - 1) : colSpacing;
                    double cH = Math.Max(h, 2500.0);
                    double craneZ = subH > 600.0 && subH < cH - 600.0 ? subH : cH * 0.65;
                    double colTop = Math.Max(500.0, cH - beam.H);
                    double totalX = (count - 1) * pitch;

                    addRow("厂房柱", col, count, colTop);
                    addPlate("柱脚底板", 24, col.H + 160, col.B + 160, count);
                    addRow("柱顶系杆", beam, 1, totalX);
                    double corbelOut = col.B * 0.5 + beam.B * 0.5 + 80.0;
                    addRow("柱牛腿", brace, count, corbelOut + beam.B * 0.5);
                    addRow("牛腿斜撑", brace, count, Math.Sqrt(corbelOut * corbelOut + 350.0 * 350.0));
                    addRow("吊车梁", beam, 1, totalX);

                    int bracedBays = (count - 1 + 1) / 2;
                    double braceDz = Math.Max(500.0, craneZ - 300.0);
                    double diagLen = Math.Sqrt(pitch * pitch + braceDz * braceDz);
                    addRow("柱间支撑", brace, bracedBays * 2, diagLen);
                    double gussetSz = Math.Max(220.0, brace.H * 2.2);
                    addPlate("交叉节点板", 12, gussetSz, gussetSz, bracedBays);
                    break;
                }
                case ParametricStructureType.PipeRackAssembly:
                {
                    int bays = Math.Max(1, Math.Min(20, Math.Max(2, p.BayCount)));
                    double rackWidth = Math.Max(span, 400.0);
                    double bayPitch = Math.Max(1800.0, len > 1500.0 ? len / bays : 4000.0);
                    double topH = Math.Max(h, 2400.0);
                    double gap = subH > 800.0 && subH < topH * 0.75 ? subH : topH * 0.42;
                    int tiers = Math.Max(2, Math.Min(4, (int)Math.Floor((topH - 1200.0) / gap) + 1));
                    double colTop = Math.Max(500.0, topH - beam.H);
                    double totalX = bays * bayPitch;

                    int colCount = (bays + 1) * 2;
                    addRow("管廊立柱", col, colCount, colTop);
                    addPlate("柱脚底板", 22, col.H + 140, col.B + 140, colCount);
                    for (int t = 0; t < tiers; t++)
                    {
                        double z = topH - beam.H * 0.5 - t * gap;
                        if (z < 1200.0) break;
                        addRow($"第{t + 1}层横梁", beam, bays + 1, rackWidth);
                        addRow($"第{t + 1}层纵梁", beam, 2, totalX);
                    }
                    int endBays = bays == 1 ? 1 : 2;
                    double braceDz = Math.Max(500.0, colTop - 250.0);
                    double diagLen = Math.Sqrt(bayPitch * bayPitch + braceDz * braceDz);
                    addRow("柱间支撑", brace, endBays * 4, diagLen);
                    break;
                }
                case ParametricStructureType.StairAssembly:
                {
                    double runLength = Math.Max(span, 1200.0);
                    double width = Math.Max(len, 700.0);
                    double riseHeight = Math.Max(h, 800.0);
                    double railH = Math.Max(subH, 1000.0);
                    SectionProfile landingCol = SectionCatalogService.TryFindByName("F100x100x6")
                        ?? SectionCatalogService.TryFindByName("HW150x150x7x10")
                        ?? col;
                    double beamH = Math.Max(80.0, col.H);

                    if (p.StairLayout == StairLayoutMode.DoubleFlightParallel ||
                        p.StairLayout == StairLayoutMode.DoubleFlightLTurn ||
                        p.StairLayout == StairLayoutMode.SingleFlightMidLanding)
                    {
                        double fW = Math.Max(width, 800.0);
                        double fRun = p.StairLayout == StairLayoutMode.SingleFlightMidLanding
                            ? Math.Max(runLength * 0.5, 1400.0)
                            : Math.Max(runLength, 1500.0);
                        double totRise = Math.Max(riseHeight, p.StairLayout == StairLayoutMode.SingleFlightMidLanding ? 2000.0 : 1600.0);
                        double midH = totRise * 0.5;
                        int halfSteps = p.BayCount > 2
                            ? Math.Max(4, Math.Min(20, p.BayCount / 2))
                            : Math.Max(4, Math.Min(18, (int)Math.Round(midH / 175.0)));
                        double halfSlope = Math.Sqrt(fRun * fRun + midH * midH);
                        double landingColTop = Math.Max(200.0, midH - beamH);

                        addRow("双跑梯梁", col, 4, halfSlope);
                        addPlate("梯脚底板", 14, 160, 180, 2);
                        addPlate("踏步板", 8, fW, 240.0, Math.Max(2, (halfSteps - 1) * 2));
                        addRow("梯扶手", pipe, 4, halfSlope);
                        addRow("梯中横杆", pipe, 4, halfSlope);
                        addRow("扶手立柱", pipe, stepCountToPosts(halfSteps) * 4, railH);
                        addRow("顶层收口边梁", col, 1, fW);

                        double platW, platD;
                        if (p.StairLayout == StairLayoutMode.DoubleFlightParallel)
                        {
                            double gap = p.StairWellGap > 10.0 ? Math.Min(1200.0, p.StairWellGap) : Math.Max(150.0, Math.Min(300.0, fW * 0.18));
                            platW = fW * 2.0 + gap;
                            platD = Math.Max(fW + 100.0, 1200.0);
                        }
                        else if (p.StairLayout == StairLayoutMode.DoubleFlightLTurn)
                        {
                            platW = Math.Max(fW + 100.0, 1200.0);
                            platD = platW;
                        }
                        else
                        {
                            platW = fW;
                            platD = Math.Max(fW, 1100.0);
                        }

                        addRow("中间平台支撑柱", landingCol, 4, landingColTop);
                        addPlate("平台柱脚底板", 16, landingCol.H + 80, landingCol.B + 80, 4);
                        addRow("中间平台边梁", col, 2, platW);
                        addRow("中间平台边梁", col, p.StairLayout == StairLayoutMode.DoubleFlightParallel ? 3 : 2, platD);
                        addPlate("中间休息平台板", 8, platW, platD, 1);

                        double platRailLen = p.StairLayout == StairLayoutMode.DoubleFlightParallel
                            ? (platW + platD * 2.0)
                            : (p.StairLayout == StairLayoutMode.DoubleFlightLTurn ? (platW + platD) : (platD * 2.0));
                        addRow("平台扶手", pipe, 1, platRailLen);
                        addRow("平台中横杆", pipe, 1, platRailLen);
                        addRow("平台护栏立柱", pipe, p.StairLayout == StairLayoutMode.DoubleFlightParallel ? 3 : 2, railH);
                    }
                    else
                    {
                        int steps = p.BayCount > 1 ? Math.Min(40, p.BayCount) : Math.Max(4, (int)Math.Round(riseHeight / 180.0));
                        double slopeLen = Math.Sqrt(runLength * runLength + riseHeight * riseHeight);

                        addRow("左梯梁", col, 1, slopeLen);
                        addRow("右梯梁", col, 1, slopeLen);
                        addPlate("梯脚底板", 14, 160, 180, 2);
                        addPlate("踏步板", 8, width, 240.0, Math.Max(1, steps - 1));
                        addRow("梯扶手", pipe, 2, slopeLen);
                        addRow("梯中横杆", pipe, 2, slopeLen);
                        addRow("扶手立柱", pipe, stepCountToPosts(steps) * 2, railH);

                        double platformDepth = Math.Max(width, 1000.0);
                        double landingColTop = Math.Max(200.0, riseHeight - beamH);
                        addRow("平台支撑柱", landingCol, 4, landingColTop);
                        addPlate("平台柱脚底板", 16, landingCol.H + 80, landingCol.B + 80, 4);
                        addRow("平台边梁", col, 2, width);
                        addRow("平台边梁", col, 2, platformDepth);
                        addPlate("休息平台板", 8, width, platformDepth, 1);
                        double platRailLen = width + platformDepth * 2.0;
                        addRow("平台扶手", pipe, 1, platRailLen);
                        addRow("平台中横杆", pipe, 1, platRailLen);
                        addRow("平台护栏立柱", pipe, 2, railH);
                    }
                    break;
                }
                case ParametricStructureType.PortalHallAssembly:
                {
                    double sW = Math.Max(span, 6000.0);
                    int bays = Math.Max(2, Math.Min(16, Math.Max(2, p.BayCount)));
                    double totY = Math.Max(len, bays * 4000.0);
                    double bayPitch = totY / bays;
                    double eH = Math.Max(h, 3600.0);
                    double rise = Math.Max(subH, sW * 0.06);
                    double colTop = Math.Max(1000.0, eH - beam.H * 0.5);
                    double rafterLen = Math.Sqrt(Math.Pow(sW * 0.5, 2) + rise * rise);
                    SectionProfile purlin = SectionCatalogService.TryFindByName("C160x60x20x2.5") ?? brace;
                    int frames = bays + 1;

                    addRow("厂房钢柱", col, frames * 2, colTop);
                    addPlate("柱脚底板", 24, col.H + 140, col.B + 140, frames * 2);
                    addRow("屋面斜梁", beam, frames * 2, rafterLen);
                    addRow("柱顶系杆", brace, 2, totY);
                    addRow("屋脊系杆", purlin, 1, totY);
                    int purlinsPerSlope = Math.Max(2, Math.Min(6, (int)Math.Round((sW * 0.5) / 1800.0)));
                    addRow("屋面檩条", purlin, (purlinsPerSlope - 1) * 2, totY);
                    double diagLen = Math.Sqrt(bayPitch * bayPitch + Math.Pow(Math.Max(600.0, colTop - 300.0), 2));
                    addRow("柱间支撑", brace, 8, diagLen);
                    break;
                }
                case ParametricStructureType.WalkwayBridgeAssembly:
                {
                    double totX = Math.Max(span, 4000.0);
                    double w = Math.Max(len, 1000.0);
                    double dH = Math.Max(h, 2000.0);
                    double railH = Math.Max(subH, 1050.0);
                    int bays = Math.Max(2, Math.Min(12, Math.Max(2, p.BayCount)));
                    double bayPitch = totX / bays;
                    double colTop = Math.Max(500.0, dH - beam.H);

                    addRow("通廊支墩柱", col, (bays + 1) * 2, colTop);
                    addPlate("柱脚底板", 20, col.H + 120, col.B + 120, (bays + 1) * 2);
                    addRow("通廊横梁", beam, bays + 1, w);
                    addRow("通廊纵梁", beam, 2, totX);
                    int subCross = Math.Max(bays * 2, (int)Math.Ceiling(totX / 1800.0));
                    addRow("通廊次梁", brace, Math.Max(1, subCross - 1), w);
                    addPlate("通廊花纹钢板", 8, totX, w, 1);
                    double diagLen = Math.Sqrt(bayPitch * bayPitch + Math.Pow(Math.Max(500.0, colTop - 250.0), 2));
                    addRow("柱间支撑", brace, 8, diagLen);
                    int posts = Math.Max(3, (int)Math.Ceiling(totX / 1500.0));
                    addRow("通廊顶扶手", pipe, 2, totX);
                    addRow("通廊中横杆", pipe, 2, totX);
                    addRow("通廊护栏立柱", pipe, (posts + 1) * 2, railH);
                    break;
                }
                case ParametricStructureType.EquipmentFrameAssembly:
                {
                    double fSpan = Math.Max(span, 3000.0);
                    double fLen = Math.Max(len, 2400.0);
                    double totH = Math.Max(h, 3600.0);
                    double tierH = subH > 1500.0 && subH < totH * 0.75 ? subH : totH * 0.5;
                    int floors = Math.Max(2, Math.Min(5, (int)Math.Round(totH / tierH)));
                    int bx = Math.Max(1, Math.Min(4, Math.Min(Math.Max(2, p.BayCount), Math.Max(1, (int)Math.Floor(fSpan / 2500.0)))));
                    int by = Math.Max(1, Math.Min(3, Math.Max(1, (int)Math.Floor(fLen / 2500.0))));
                    double colTop = Math.Max(1000.0, totH - beam.H);
                    int colCount = (bx + 1) * (by + 1);

                    addRow("框架柱", col, colCount, colTop);
                    addPlate("柱脚底板", 22, col.H + 140, col.B + 140, colCount);
                    for (int f = 1; f <= floors; f++)
                    {
                        addRow($"第{f}层主梁", beam, by + 1, fSpan);
                        addRow($"第{f}层主梁", beam, bx + 1, fLen);
                        addRow($"第{f}层次梁", brace, by, fSpan);
                    }
                    addPlate("顶层操作平台板", 8, fSpan, fLen, 1);
                    double railPerim = 2.0 * (fSpan + fLen);
                    int px = Math.Max(2, (int)Math.Ceiling(fSpan / 1500.0));
                    int py = Math.Max(2, (int)Math.Ceiling(fLen / 1500.0));
                    addRow("顶层护栏扶手", pipe, 1, railPerim);
                    addRow("顶层护栏中杆", pipe, 1, railPerim);
                    addRow("顶层护栏立柱", pipe, (px + 1) * 2 + Math.Max(0, py - 1) * 2, 1050.0);
                    double diagLen = Math.Sqrt(Math.Pow(fLen / by, 2) + Math.Pow(Math.Max(400.0, totH / floors - beam.H - 230.0), 2));
                    addRow("柱间支撑", brace, 4, diagLen);
                    break;
                }
                case ParametricStructureType.CanopyAssembly:
                {
                    double totX = Math.Max(span, 3000.0);
                    double cW = Math.Max(len, 1800.0);
                    double eH = Math.Max(h, 2600.0);
                    double rise = Math.Max(subH, 250.0);
                    int bays = Math.Max(2, Math.Min(12, Math.Max(2, p.BayCount)));
                    int cols = bays + 1;
                    double rafterLen = Math.Sqrt(cW * cW + rise * rise);
                    double braceDrop = Math.Min(eH * 0.42, cW * 0.45);
                    double braceLen = Math.Sqrt(Math.Pow(cW * 0.58, 2) + Math.Pow(braceDrop + rise * 0.58, 2));
                    int purlinCount = Math.Max(3, Math.Min(7, (int)Math.Round(cW / 1000.0) + 1));

                    addRow("雨棚立柱", col, cols, eH);
                    addPlate("柱脚底板", 18, col.H + 120, col.B + 120, cols);
                    addRow("悬挑斜梁", beam, cols, rafterLen);
                    addRow("悬挑斜撑", brace, cols, braceLen);
                    addRow("柱顶系杆", brace, 1, totX);
                    addRow("雨棚檩条", brace, purlinCount - 1, totX);
                    break;
                }
                default:
                {
                    if (IsRound3ExtendedComponent(p.StructureType))
                        AddRound3ExtendedBillItems(p, col, beam, brace, span, len, h, subH, addRow, addPlate);
                    break;
                }
            }

            if (p.BaseType != ColumnBaseType.None &&
                (p.StructureType == ParametricStructureType.SteelColumn ||
                 p.StructureType == ParametricStructureType.LinearSteelMember))
            {
                AddColumnBaseBillItems(list, p, col, addPlate, ref seq);
            }

            return list;
        }

        // =========================================================================
        // Round 3 扩展 37 类构件（IDs 79..115）线框预览、三维实体及零件表构建
        // =========================================================================

        private static void AddRound3ExtendedWireframe(
            SteelStructureParams p,
            Action<Point3d, Point3d> addSeg,
            double span,
            double len,
            double h,
            double subH)
        {
            double sp = Math.Max(span, 600.0);
            double wd = Math.Max(len, 300.0);
            double ht = Math.Max(h, 300.0);
            int bays = Math.Max(2, Math.Min(8, p.BayCount > 0 ? p.BayCount : 4));

            switch (p.StructureType)
            {
                case ParametricStructureType.SingleSlopePortalFrame:
                {
                    double hR = ht + Math.Max(subH, sp * 0.08);
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp, 0, hR));
                    addSeg(new Point3d(0, 0, ht), new Point3d(sp, 0, hR));
                    break;
                }
                case ParametricStructureType.HighLowSpanPortalFrame:
                {
                    double midX = sp * 0.58;
                    double lowH = ht * 0.72;
                    double ridge = ht + Math.Max(subH, midX * 0.08);
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(midX, 0, 0), new Point3d(midX, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp, 0, lowH));
                    addSeg(new Point3d(0, 0, ht), new Point3d(midX * 0.5, 0, ridge));
                    addSeg(new Point3d(midX * 0.5, 0, ridge), new Point3d(midX, 0, ht));
                    addSeg(new Point3d(midX, 0, lowH + 300.0), new Point3d(sp, 0, lowH));
                    break;
                }
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                {
                    double ridge = ht + Math.Max(subH, sp * 0.08);
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp, 0, ht));
                    addSeg(new Point3d(0, 0, ht), new Point3d(sp * 0.5, 0, ridge));
                    addSeg(new Point3d(sp * 0.5, 0, ridge), new Point3d(sp, 0, ht));
                    if (p.StructureType == ParametricStructureType.CranePortalFrame)
                    {
                        double cz = ht * 0.68;
                        addSeg(new Point3d(0, 0, cz), new Point3d(700, 0, cz));
                        addSeg(new Point3d(sp, 0, cz), new Point3d(sp - 700, 0, cz));
                    }
                    else
                    {
                        double sw = sp * 0.24, sh = Math.Max(900.0, ht * 0.16);
                        double zB = ridge - (sw * 0.5) * (ridge - ht) / (sp * 0.5);
                        addSeg(new Point3d(sp * 0.5 - sw * 0.5, 0, zB), new Point3d(sp * 0.5 - sw * 0.5, 0, zB + sh));
                        addSeg(new Point3d(sp * 0.5 + sw * 0.5, 0, zB), new Point3d(sp * 0.5 + sw * 0.5, 0, zB + sh));
                        addSeg(new Point3d(sp * 0.5 - sw * 0.5, 0, zB + sh), new Point3d(sp * 0.5 + sw * 0.5, 0, zB + sh));
                    }
                    break;
                }
                case ParametricStructureType.GableEndColumn:
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    break;
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                case ParametricStructureType.CompositeFloorBeam:
                    addSeg(new Point3d(0, 0, 0), new Point3d(sp, 0, 0));
                    addSeg(new Point3d(0, 0, Math.Min(ht, 450.0)), new Point3d(sp, 0, Math.Min(ht, 450.0)));
                    break;
                case ParametricStructureType.RoofHorizontalBracing:
                    addSeg(new Point3d(0, 0, 0), new Point3d(sp, wd, 0));
                    addSeg(new Point3d(0, wd, 0), new Point3d(sp, 0, 0));
                    break;
                case ParametricStructureType.KneeBraceStrut:
                    addSeg(Point3d.Origin, new Point3d(sp * 0.707, 0, sp * 0.707));
                    break;
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                {
                    double ecc = p.StructureType == ParametricStructureType.EccentricBracedFrame ? sp * 0.10 : 0.0;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp, 0, ht));
                    addSeg(new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    addSeg(new Point3d(0, 0, 0), new Point3d(sp * 0.5 - ecc, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp * 0.5 + ecc, 0, ht));
                    break;
                }
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                {
                    addSeg(new Point3d(0, 0, 0), new Point3d(sp, 0, 0));
                    addSeg(new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    double step = sp / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * step;
                        addSeg(new Point3d(x, 0, 0), new Point3d(x, 0, ht));
                        if (i < bays)
                            addSeg(new Point3d(x, 0, i % 2 == 0 ? 0 : ht), new Point3d(x + step, 0, i % 2 == 0 ? ht : 0));
                    }
                    break;
                }
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                {
                    double gh = Math.Max(subH, 1200.0);
                    addSeg(new Point3d(0, 0, gh), new Point3d(sp, 0, gh));
                    addSeg(new Point3d(0, wd, gh), new Point3d(sp, wd, gh));
                    addSeg(new Point3d(0, 0, gh), new Point3d(0, wd, gh));
                    addSeg(new Point3d(sp, 0, gh), new Point3d(sp, wd, gh));
                    addSeg(new Point3d(sp * 0.1, wd * 0.1, 0), new Point3d(sp * 0.9, wd * 0.9, 0));
                    addSeg(new Point3d(sp * 0.1, wd * 0.9, 0), new Point3d(sp * 0.9, wd * 0.1, 0));
                    break;
                }
                case ParametricStructureType.SphericalDomeShell:
                {
                    double r = sp * 0.5;
                    int segs = 12;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / segs, a1 = 2.0 * Math.PI * (i + 1) / segs;
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0), new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), 0));
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0), new Point3d(0, 0, ht));
                    }
                    break;
                }
                case ParametricStructureType.BeamStringStructure:
                {
                    int segs = 6;
                    double sag = Math.Max(subH, ht * 0.5);
                    for (int i = 0; i < segs; i++)
                    {
                        double x0 = sp * i / segs, x1 = sp * (i + 1) / segs;
                        double zT0 = sag + ht * 0.5 * Math.Sin(Math.PI * i / segs);
                        double zT1 = sag + ht * 0.5 * Math.Sin(Math.PI * (i + 1) / segs);
                        double zB0 = sag * (1.0 - Math.Sin(Math.PI * i / segs));
                        double zB1 = sag * (1.0 - Math.Sin(Math.PI * (i + 1) / segs));
                        addSeg(new Point3d(x0, 0, zT0), new Point3d(x1, 0, zT1));
                        addSeg(new Point3d(x0, 0, zB0), new Point3d(x1, 0, zB1));
                        if (i > 0) addSeg(new Point3d(x0, 0, zB0), new Point3d(x0, 0, zT0));
                    }
                    break;
                }
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                {
                    double topW = Math.Max(wd, 1200.0);
                    addSeg(new Point3d(0, -topW * 0.5, ht), new Point3d(sp, -topW * 0.5, ht));
                    addSeg(new Point3d(0, topW * 0.5, ht), new Point3d(sp, topW * 0.5, ht));
                    addSeg(new Point3d(0, 0, 0), new Point3d(sp, 0, 0));
                    double step = sp / bays;
                    for (int i = 0; i < bays; i++)
                    {
                        addSeg(new Point3d(i * step, 0, 0), new Point3d((i + 1) * step, -topW * 0.5, ht));
                        addSeg(new Point3d(i * step, 0, 0), new Point3d((i + 1) * step, topW * 0.5, ht));
                    }
                    break;
                }
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.WindTurbineTower:
                {
                    double rBot = Math.Max(sp * 0.5, 1000.0);
                    double rTop = p.StructureType == ParametricStructureType.WindTurbineTower ? rBot * 0.62 : rBot;
                    int segs = 12;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / segs, a1 = 2.0 * Math.PI * (i + 1) / segs;
                        addSeg(new Point3d(rBot * Math.Cos(a0), rBot * Math.Sin(a0), 0), new Point3d(rBot * Math.Cos(a1), rBot * Math.Sin(a1), 0));
                        addSeg(new Point3d(rTop * Math.Cos(a0), rTop * Math.Sin(a0), ht), new Point3d(rTop * Math.Cos(a1), rTop * Math.Sin(a1), ht));
                        if (i % 3 == 0)
                            addSeg(new Point3d(rBot * Math.Cos(a0), rBot * Math.Sin(a0), 0), new Point3d(rTop * Math.Cos(a0), rTop * Math.Sin(a0), ht));
                    }
                    break;
                }
                case ParametricStructureType.AFrameSubstationGantry:
                {
                    double hs = Math.Max(wd * 0.5, 900.0);
                    foreach (double x in new[] { 0.0, sp })
                    {
                        addSeg(new Point3d(x, -hs, 0), new Point3d(x, 0, ht));
                        addSeg(new Point3d(x, hs, 0), new Point3d(x, 0, ht));
                    }
                    addSeg(new Point3d(0, 0, ht * 0.82), new Point3d(sp, 0, ht * 0.82));
                    break;
                }
                case ParametricStructureType.BillboardTrafficPole:
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(0, 0, ht * 0.85), new Point3d(sp, 0, ht * 0.85));
                    break;
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                case ParametricStructureType.SteelTiedArchBridge:
                case ParametricStructureType.SteelTrussGirderBridge:
                {
                    var bSegs = SteelBridgeGeometryHelper.BuildBridgeMemberSegments(p.StructureType, sp, wd, ht, p.BayCount);
                    foreach (var s in bSegs)
                        addSeg(new Point3d(s.X0, s.Y0, s.Z0), new Point3d(s.X1, s.Y1, s.Z1));
                    break;
                }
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
                {
                    var eSegs = Domain.Engineering.ExtendedComponentGeometryHelper.BuildComponentMemberSegments(p.StructureType, sp, wd, ht, p.BayCount);
                    foreach (var s in eSegs)
                        addSeg(new Point3d(s.X0, s.Y0, s.Z0), new Point3d(s.X1, s.Y1, s.Z1));
                    break;
                }
                default:
                {
                    // MultiTierPipeRack, FurnaceSteelFrame, PipeSaddleSupport, ColdBoxSteelFrame,
                    // FixedPvMountingRack, TrackingPvMountingRack, EnergyStoragePlatform,
                    // PedestrianOverpassBridge, CurtainWallMullionFrame
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, ht));
                    addSeg(new Point3d(sp, 0, 0), new Point3d(sp, 0, ht));
                    addSeg(new Point3d(0, wd, 0), new Point3d(0, wd, ht));
                    addSeg(new Point3d(sp, wd, 0), new Point3d(sp, wd, ht));
                    addSeg(new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    addSeg(new Point3d(0, wd, ht), new Point3d(sp, wd, ht));
                    addSeg(new Point3d(0, 0, ht), new Point3d(0, wd, ht));
                    addSeg(new Point3d(sp, 0, ht), new Point3d(sp, wd, ht));
                    break;
                }
            }
        }

        private static void BuildRound3ExtendedParts(
            List<SolidMemberPart> parts,
            SteelStructureParams p,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            double span,
            double len,
            double h,
            double subH)
        {
            double sp = Math.Max(span, 600.0);
            double wd = Math.Max(len, 300.0);
            double ht = Math.Max(h, 300.0);
            double plateT = 20.0;
            int bays = Math.Max(2, Math.Min(8, p.BayCount > 0 ? p.BayCount : 4));

            switch (p.StructureType)
            {
                case ParametricStructureType.SingleSlopePortalFrame:
                {
                    double hR = ht + Math.Max(subH, sp * 0.08);
                    AddMember(parts, "低侧刚架柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddMember(parts, "高侧刚架柱", colProf, new Point3d(sp, 0, plateT), new Point3d(sp, 0, hR));
                    AddMember(parts, "单坡屋面斜梁", beamProf, new Point3d(0, 0, ht), new Point3d(sp, 0, hR));
                    AddBasePlate(parts, "柱脚底板", new Point3d(0, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    AddBasePlate(parts, "柱脚底板", new Point3d(sp, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    break;
                }
                case ParametricStructureType.HighLowSpanPortalFrame:
                {
                    double midX = sp * 0.58;
                    double lowH = ht * 0.72;
                    double ridge = ht + Math.Max(subH, midX * 0.08);
                    AddMember(parts, "高跨边柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddMember(parts, "高低跨中柱", colProf, new Point3d(midX, 0, plateT), new Point3d(midX, 0, ht));
                    AddMember(parts, "低跨边柱", colProf, new Point3d(sp, 0, plateT), new Point3d(sp, 0, lowH));
                    AddMember(parts, "高跨屋面斜梁", beamProf, new Point3d(0, 0, ht), new Point3d(midX * 0.5, 0, ridge));
                    AddMember(parts, "高跨屋面斜梁", beamProf, new Point3d(midX * 0.5, 0, ridge), new Point3d(midX, 0, ht));
                    AddMember(parts, "低跨屋面斜梁", beamProf, new Point3d(midX, 0, lowH + 300.0), new Point3d(sp, 0, lowH));
                    foreach (double x in new[] { 0.0, midX, sp })
                        AddBasePlate(parts, "柱脚底板", new Point3d(x, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    break;
                }
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                {
                    double ridge = ht + Math.Max(subH, sp * 0.08);
                    AddMember(parts, "刚架边柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddMember(parts, "刚架边柱", colProf, new Point3d(sp, 0, plateT), new Point3d(sp, 0, ht));
                    AddMember(parts, "刚架屋面斜梁", beamProf, new Point3d(0, 0, ht), new Point3d(sp * 0.5, 0, ridge));
                    AddMember(parts, "刚架屋面斜梁", beamProf, new Point3d(sp * 0.5, 0, ridge), new Point3d(sp, 0, ht));
                    AddBasePlate(parts, "柱脚底板", new Point3d(0, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    AddBasePlate(parts, "柱脚底板", new Point3d(sp, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    if (p.StructureType == ParametricStructureType.CranePortalFrame)
                    {
                        double cz = ht * 0.68;
                        AddMember(parts, "吊车牛腿", beamProf, new Point3d(0, 0, cz), new Point3d(750, 0, cz));
                        AddMember(parts, "吊车牛腿", beamProf, new Point3d(sp, 0, cz), new Point3d(sp - 750, 0, cz));
                    }
                    else
                    {
                        double sw = sp * 0.24, sh = Math.Max(900.0, ht * 0.16);
                        double zB = ridge - (sw * 0.5) * (ridge - ht) / (sp * 0.5);
                        AddMember(parts, "天窗立柱", braceProf, new Point3d(sp * 0.5 - sw * 0.5, 0, zB), new Point3d(sp * 0.5 - sw * 0.5, 0, zB + sh));
                        AddMember(parts, "天窗立柱", braceProf, new Point3d(sp * 0.5 + sw * 0.5, 0, zB), new Point3d(sp * 0.5 + sw * 0.5, 0, zB + sh));
                        AddMember(parts, "天窗屋脊梁", braceProf, new Point3d(sp * 0.5 - sw * 0.5, 0, zB + sh), new Point3d(sp * 0.5 + sw * 0.5, 0, zB + sh));
                    }
                    break;
                }
                case ParametricStructureType.GableEndColumn:
                    AddMember(parts, "山墙抗风柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddBasePlate(parts, "柱脚底板", Point3d.Origin, colProf.H + 100, colProf.B + 100, plateT);
                    break;
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                case ParametricStructureType.CompositeFloorBeam:
                    AddMember(parts, p.StructureType.ToString(), beamProf, Point3d.Origin, new Point3d(sp, 0, 0));
                    break;
                case ParametricStructureType.RoofHorizontalBracing:
                    AddMember(parts, "屋面交叉支撑", braceProf, new Point3d(0, 0, 0), new Point3d(sp, wd, 0));
                    AddMember(parts, "屋面交叉支撑", braceProf, new Point3d(0, wd, 0), new Point3d(sp, 0, 0));
                    break;
                case ParametricStructureType.KneeBraceStrut:
                    AddMember(parts, "隅撑", braceProf, Point3d.Origin, new Point3d(sp * 0.707, 0, sp * 0.707));
                    break;
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                {
                    double ecc = p.StructureType == ParametricStructureType.EccentricBracedFrame ? sp * 0.10 : 0.0;
                    AddMember(parts, "框架柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddMember(parts, "框架柱", colProf, new Point3d(sp, 0, plateT), new Point3d(sp, 0, ht));
                    AddMember(parts, "框架横梁", beamProf, new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    AddMemberExtended(parts, "抗震斜支撑", braceProf, new Point3d(0, 0, plateT), new Point3d(sp * 0.5 - ecc, 0, ht), 15.0);
                    AddMemberExtended(parts, "抗震斜支撑", braceProf, new Point3d(sp, 0, plateT), new Point3d(sp * 0.5 + ecc, 0, ht), 15.0);
                    AddBasePlate(parts, "柱脚底板", new Point3d(0, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    AddBasePlate(parts, "柱脚底板", new Point3d(sp, 0, 0), colProf.H + 120, colProf.B + 120, plateT);
                    break;
                }
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                {
                    AddMember(parts, "下弦杆", beamProf, new Point3d(0, 0, 0), new Point3d(sp, 0, 0));
                    AddMember(parts, "上弦杆", beamProf, new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    double step = sp / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * step;
                        AddMember(parts, "竖腹杆", colProf, new Point3d(x, 0, 0), new Point3d(x, 0, ht));
                        if (i < bays)
                            AddMemberExtended(parts, "斜腹杆", braceProf, new Point3d(x, 0, i % 2 == 0 ? 0 : ht), new Point3d(x + step, 0, i % 2 == 0 ? ht : 0), 12.0);
                    }
                    break;
                }
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                {
                    int gx = Math.Max(2, Math.Min(6, bays));
                    int gy = Math.Max(2, Math.Min(4, bays - 1));
                    double dx = sp / gx, dy = wd / gy, gh = Math.Max(subH, 1200.0);
                    for (int ix = 0; ix <= gx; ix++)
                        AddMember(parts, "网架上弦", beamProf, new Point3d(ix * dx, 0, gh), new Point3d(ix * dx, wd, gh));
                    for (int iy = 0; iy <= gy; iy++)
                        AddMember(parts, "网架上弦", beamProf, new Point3d(0, iy * dy, gh), new Point3d(sp, iy * dy, gh));
                    for (int ix = 0; ix < gx; ix++)
                    {
                        for (int iy = 0; iy < gy; iy++)
                        {
                            Point3d bot = new Point3d((ix + 0.5) * dx, (iy + 0.5) * dy, 0);
                            AddMemberExtended(parts, "网架斜腹杆", braceProf, bot, new Point3d(ix * dx, iy * dy, gh), 10.0);
                            AddMemberExtended(parts, "网架斜腹杆", braceProf, bot, new Point3d((ix + 1) * dx, (iy + 1) * dy, gh), 10.0);
                        }
                    }
                    break;
                }
                case ParametricStructureType.SphericalDomeShell:
                {
                    double r = sp * 0.5;
                    int segs = 10;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / segs, a1 = 2.0 * Math.PI * (i + 1) / segs;
                        Point3d p0 = new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), 0);
                        Point3d p1 = new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), 0);
                        Point3d mid = new Point3d(r * 0.55 * Math.Cos(a0), r * 0.55 * Math.Sin(a0), ht * 0.72);
                        AddMember(parts, "网壳环杆", beamProf, p0, p1);
                        AddMember(parts, "网壳主肋", colProf, p0, mid);
                        AddMember(parts, "网壳顶肋", braceProf, mid, new Point3d(0, 0, ht));
                    }
                    break;
                }
                case ParametricStructureType.BeamStringStructure:
                {
                    int segs = Math.Max(4, bays);
                    double sag = Math.Max(subH, ht * 0.5);
                    for (int i = 0; i < segs; i++)
                    {
                        double x0 = sp * i / segs, x1 = sp * (i + 1) / segs;
                        double zT0 = sag + ht * 0.5 * Math.Sin(Math.PI * i / segs);
                        double zT1 = sag + ht * 0.5 * Math.Sin(Math.PI * (i + 1) / segs);
                        double zB0 = sag * (1.0 - Math.Sin(Math.PI * i / segs));
                        double zB1 = sag * (1.0 - Math.Sin(Math.PI * (i + 1) / segs));
                        AddMember(parts, "张弦梁上弦拱梁", beamProf, new Point3d(x0, 0, zT0), new Point3d(x1, 0, zT1));
                        AddMember(parts, "下弦高强拉索", braceProf, new Point3d(x0, 0, zB0), new Point3d(x1, 0, zB1));
                        if (i > 0) AddMember(parts, "竖向撑杆", colProf, new Point3d(x0, 0, zB0), new Point3d(x0, 0, zT0));
                    }
                    break;
                }
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                {
                    double topW = Math.Max(wd, 1200.0);
                    double botW = p.StructureType == ParametricStructureType.TriangularPipeTruss ? 0.0 : topW * 0.65;
                    AddMember(parts, "上弦管", beamProf, new Point3d(0, -topW * 0.5, ht), new Point3d(sp, -topW * 0.5, ht));
                    AddMember(parts, "上弦管", beamProf, new Point3d(0, topW * 0.5, ht), new Point3d(sp, topW * 0.5, ht));
                    if (botW < 10.0)
                        AddMember(parts, "下弦管", colProf, new Point3d(0, 0, 0), new Point3d(sp, 0, 0));
                    else
                    {
                        AddMember(parts, "下弦管", colProf, new Point3d(0, -botW * 0.5, 0), new Point3d(sp, -botW * 0.5, 0));
                        AddMember(parts, "下弦管", colProf, new Point3d(0, botW * 0.5, 0), new Point3d(sp, botW * 0.5, 0));
                    }
                    double step = sp / bays;
                    for (int i = 0; i < bays; i++)
                    {
                        AddMemberExtended(parts, "斜腹杆", braceProf, new Point3d(i * step, -botW * 0.5, 0), new Point3d((i + 1) * step, -topW * 0.5, ht), 10.0);
                        AddMemberExtended(parts, "斜腹杆", braceProf, new Point3d(i * step, botW * 0.5, 0), new Point3d((i + 1) * step, topW * 0.5, ht), 10.0);
                    }
                    break;
                }
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.WindTurbineTower:
                {
                    double rBot = Math.Max(sp * 0.5, 1000.0);
                    double rTop = p.StructureType == ParametricStructureType.WindTurbineTower ? rBot * 0.62 : rBot;
                    int segs = 8;
                    for (int i = 0; i < segs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / segs, a1 = 2.0 * Math.PI * (i + 1) / segs;
                        Point3d b0 = new Point3d(rBot * Math.Cos(a0), rBot * Math.Sin(a0), plateT);
                        Point3d b1 = new Point3d(rBot * Math.Cos(a1), rBot * Math.Sin(a1), plateT);
                        Point3d t0 = new Point3d(rTop * Math.Cos(a0), rTop * Math.Sin(a0), ht);
                        Point3d t1 = new Point3d(rTop * Math.Cos(a1), rTop * Math.Sin(a1), ht);
                        AddMember(parts, "筒体立肋", colProf, b0, t0);
                        AddMember(parts, "底环梁", beamProf, b0, b1);
                        AddMember(parts, "顶环梁", beamProf, t0, t1);
                    }
                    break;
                }
                case ParametricStructureType.AFrameSubstationGantry:
                {
                    double hs = Math.Max(wd * 0.5, 900.0);
                    foreach (double x in new[] { 0.0, sp })
                    {
                        AddMember(parts, "人字柱斜肢", colProf, new Point3d(x, -hs, plateT), new Point3d(x, 0, ht));
                        AddMember(parts, "人字柱斜肢", colProf, new Point3d(x, hs, plateT), new Point3d(x, 0, ht));
                        AddBasePlate(parts, "柱脚底板", new Point3d(x, -hs, 0), colProf.H + 120, colProf.B + 120, plateT);
                        AddBasePlate(parts, "柱脚底板", new Point3d(x, hs, 0), colProf.H + 120, colProf.B + 120, plateT);
                    }
                    AddMember(parts, "构架横梁", beamProf, new Point3d(0, 0, ht * 0.82), new Point3d(sp, 0, ht * 0.82));
                    break;
                }
                case ParametricStructureType.BillboardTrafficPole:
                {
                    AddMember(parts, "主立杆", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddBasePlate(parts, "杆脚法兰底板", Point3d.Origin, colProf.H + 200, colProf.B + 200, 28.0);
                    AddMember(parts, "悬臂横杆", beamProf, new Point3d(0, 0, ht * 0.85), new Point3d(sp, 0, ht * 0.85));
                    AddMember(parts, "斜撑", braceProf, new Point3d(0, 0, ht * 0.65), new Point3d(sp * 0.35, 0, ht * 0.85));
                    break;
                }
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                case ParametricStructureType.SteelTiedArchBridge:
                case ParametricStructureType.SteelTrussGirderBridge:
                {
                    var bSegs = SteelBridgeGeometryHelper.BuildBridgeMemberSegments(p.StructureType, sp, wd, ht, p.BayCount);
                    foreach (var s in bSegs)
                    {
                        SectionProfile prof = s.ProfileRole == 0 ? colProf : (s.ProfileRole == 1 ? beamProf : braceProf);
                        AddMember(parts, s.Name, prof, new Point3d(s.X0, s.Y0, s.Z0), new Point3d(s.X1, s.Y1, s.Z1));
                    }
                    break;
                }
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
                {
                    var eSegs = Domain.Engineering.ExtendedComponentGeometryHelper.BuildComponentMemberSegments(p.StructureType, sp, wd, ht, p.BayCount);
                    SectionProfile effColProf = colProf;
                    SectionProfile effBeamProf = beamProf;
                    if (p.StructureType == ParametricStructureType.CableStayedBridgePylonAnchor)
                    {
                        double pylonHRef = Math.Max(30000.0, ht);
                        double minPylonH = Math.Max(1200.0, Math.Min(2200.0, pylonHRef * 0.032));
                        double minPylonB = Math.Max(900.0, Math.Min(1600.0, pylonHRef * 0.024));
                        effColProf = new SectionProfile
                        {
                            Name = colProf.Name,
                            Shape = SectionShapeType.WeldedBox,
                            H = Math.Max(colProf.H, minPylonH),
                            B = Math.Max(colProf.B, minPylonB),
                            Tw = Math.Max(colProf.Tw, 28.0),
                            Tf = Math.Max(colProf.Tf, 32.0)
                        };
                        effBeamProf = new SectionProfile
                        {
                            Name = beamProf.Name,
                            Shape = SectionShapeType.WeldedBox,
                            H = Math.Max(beamProf.H, minPylonH * 0.78),
                            B = Math.Max(beamProf.B, minPylonB * 0.78),
                            Tw = Math.Max(beamProf.Tw, 24.0),
                            Tf = Math.Max(beamProf.Tf, 28.0)
                        };
                    }
                    foreach (var s in eSegs)
                    {
                        SectionProfile prof = s.ProfileRole == 0 ? effColProf : (s.ProfileRole == 1 ? effBeamProf : braceProf);
                        AddMember(parts, s.Name, prof, new Point3d(s.X0, s.Y0, s.Z0), new Point3d(s.X1, s.Y1, s.Z1));
                    }
                    if (p.StructureType == ParametricStructureType.RebarTrussDeckUnit)
                        AddBasePlate(parts, "镀锌钢承板底板", new Point3d(sp * 0.5, wd * 0.5, 0), sp, wd, 1.0);
                    else if (p.StructureType == ParametricStructureType.CoalBunkerSteelHopper)
                    {
                        double topW = Math.Max(3000.0, sp);
                        double topD = Math.Max(3000.0, wd);
                        double outR = Math.Max(400.0, Math.Min(topW, topD) * 0.14);
                        double ringOuterR = outR + 120.0;
                        double ringInnerR = Math.Max(150.0, outR - 15.0);
                        double ringT = 20.0;
                        Solid3d flangeRing = new Solid3d();
                        flangeRing.SetDatabaseDefaults();
                        flangeRing.CreateFrustum(ringT, ringOuterR, ringOuterR, ringOuterR);
                        flangeRing.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, ringT * 0.5)));
                        using (Solid3d innerCut = new Solid3d())
                        {
                            innerCut.SetDatabaseDefaults();
                            innerCut.CreateFrustum(ringT + 10.0, ringInnerR, ringInnerR, ringInnerR);
                            innerCut.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, ringT * 0.5)));
                            flangeRing.BooleanOperation(BooleanOperationType.BoolSubtract, innerCut);
                        }
                        parts.Add(new SolidMemberPart
                        {
                            Solid = flangeRing,
                            RoleName = "原煤斗出料口法兰环板",
                            SectionName = $"RING{ringT:0}xD{ringOuterR * 2.0:0}/d{ringInnerR * 2.0:0}",
                            Section = null,
                            IsPlate = true,
                            StartPt = Point3d.Origin,
                            EndPt = new Point3d(0, 0, ringT)
                        });
                    }
                    else if (p.StructureType == ParametricStructureType.CableStayedBridgePylonAnchor)
                    {
                        double pylonH = Math.Max(30000.0, ht);
                        double baseW = Math.Max(14000.0, wd);
                        double topW = Math.Max(2200.0, baseW * 0.16);
                        double hy0 = baseW * 0.5, hy1 = topW * 0.5;
                        double zMid = pylonH * 0.28;
                        double hyMid = hy0 * 1.05;
                        double plateX = Math.Max(1500.0, effColProf.H + 260.0);
                        double plateY = Math.Max(1100.0, effColProf.B + 220.0);
                        foreach (double frac in new[] { 0.74, 0.84, 0.93 })
                        {
                            double za = pylonH * frac;
                            double hyA = hyMid + (hy1 - hyMid) * ((za - zMid) / (pylonH - zMid));
                            AddBasePlate(parts, "左塔柱钢锚箱承压板", new Point3d(0, -hyA, za), plateX, plateY, 40.0);
                            AddBasePlate(parts, "右塔柱钢锚箱承压板", new Point3d(0, hyA, za), plateX, plateY, 40.0);
                        }
                    }

                    // 为 500kV 电力构件补充真实柱脚法兰底板、柱顶节点板、分段法兰、走道格栅板与安全门实体
                    if (p.StructureType == ParametricStructureType.TubularTransmissionTower500kV)
                    {
                        double baseW = Math.Max(4000.0, sp);
                        double hBase = baseW * 0.5;
                        double footW = Math.Max(780.0, colProf.H + 300.0);
                        foreach (double sx in new[] { -1.0, 1.0 })
                            foreach (double sy in new[] { -1.0, 1.0 })
                                AddBasePlate(parts, "塔脚法兰底板", new Point3d(sx * hBase, sy * hBase, 0), footW, footW, 36.0);
                    }
                    else if (p.StructureType == ParametricStructureType.SubstationGantry500kV)
                    {
                        double baySpan = Math.Max(12000.0, sp);
                        double baseHalfY = Math.Max(1600.0, wd * 0.5);
                        double colH = Math.Max(14000.0, ht);
                        int nBays = Math.Max(1, Math.Min(8, p.BayCount));
                        double endOutX = Math.Max(1800.0, wd * 0.45);
                        double footW = Math.Max(680.0, colProf.H + 240.0);

                        for (int i = 0; i <= nBays; i++)
                        {
                            double xCol = i * baySpan;
                            bool isEndCol = (i == 0 || i == nBays);
                            double outDir = (i == 0) ? -1.0 : 1.0;

                            AddBasePlate(parts, "构架柱脚法兰底板", new Point3d(xCol, -baseHalfY, 0), footW, footW, 32.0);
                            AddBasePlate(parts, "构架柱脚法兰底板", new Point3d(xCol, baseHalfY, 0), footW, footW, 32.0);
                            if (isEndCol)
                                AddBasePlate(parts, "GZ-1端柱外肢底板", new Point3d(xCol + outDir * endOutX, 0, 0), footW, footW, 32.0);

                            // 构架柱顶刚性法兰节点板
                            AddBasePlate(parts, "构架柱顶节点板", new Point3d(xCol, 0, colH - 20.0), 1100.0, 1100.0, 40.0);
                        }
                    }
                    else if (p.StructureType == ParametricStructureType.GantryEndColumn500kV)
                    {
                        double baseHalfY = Math.Max(1400.0, sp * 0.5);
                        double outX = Math.Max(1600.0, wd);
                        double colH = Math.Max(10000.0, ht);
                        double footW = Math.Max(680.0, colProf.H + 240.0);
                        AddBasePlate(parts, "GZ-1柱脚法兰底板", new Point3d(0, -baseHalfY, 0), footW, footW, 32.0);
                        AddBasePlate(parts, "GZ-1柱脚法兰底板", new Point3d(0, baseHalfY, 0), footW, footW, 32.0);
                        AddBasePlate(parts, "GZ-1外肢法兰底板", new Point3d(-outX, 0, 0), footW, footW, 32.0);
                        AddBasePlate(parts, "GZ-1柱顶刚性节点板", new Point3d(-120.0, 0, colH - 20.0), 1150.0, 1150.0, 40.0);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryMidColumn500kV)
                    {
                        double baseHalfY = Math.Max(1400.0, sp * 0.5);
                        double colH = Math.Max(10000.0, ht);
                        double footW = Math.Max(680.0, colProf.H + 240.0);
                        AddBasePlate(parts, "GZ-2柱脚法兰底板", new Point3d(0, -baseHalfY, 0), footW, footW, 32.0);
                        AddBasePlate(parts, "GZ-2柱脚法兰底板", new Point3d(0, baseHalfY, 0), footW, footW, 32.0);
                        AddBasePlate(parts, "GZ-2柱顶连接封板", new Point3d(0, 0, colH - 20.0), 700.0, 1440.0, 36.0);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryLatticeBeam500kV)
                    {
                        double beamSpan = Math.Max(8000.0, sp);
                        double halfW = Math.Max(550.0, wd * 0.5);
                        double beamH = Math.Max(1200.0, ht);
                        AddBasePlate(parts, "GL-1端头法兰连接板", new Point3d(0, 0, beamH), 420.0, 420.0, 24.0);
                        AddBasePlate(parts, "GL-1端头法兰连接板", new Point3d(beamSpan, 0, beamH), 420.0, 420.0, 24.0);
                        AddBasePlate(parts, "GL-1下弦端板", new Point3d(0, -halfW, 0), 340.0, 340.0, 20.0);
                        AddBasePlate(parts, "GL-1下弦端板", new Point3d(0, halfW, 0), 340.0, 340.0, 20.0);
                        AddBasePlate(parts, "GL-1下弦端板", new Point3d(beamSpan, -halfW, 0), 340.0, 340.0, 20.0);
                        AddBasePlate(parts, "GL-1下弦端板", new Point3d(beamSpan, halfW, 0), 340.0, 340.0, 20.0);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryBeamWalkway500kV)
                    {
                        double walkLen = Math.Max(2000.0, sp);
                        double deckW = Math.Max(340.0, wd - 22.0);
                        AddBasePlate(parts, "GDB钢格栅走道板", new Point3d(walkLen * 0.5, 0, -10.0), walkLen, deckW, 20.0);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryGroundWirePost500kV)
                    {
                        double postH = Math.Max(3000.0, ht);
                        double flgW = Math.Max(680.0, colProf.H + 200.0);
                        AddBasePlate(parts, "DZ-1底部加劲法兰盘", new Point3d(0, 0, 0), flgW, flgW, 28.0);
                        AddBasePlate(parts, "DZ-1顶部封板", new Point3d(0, 0, postH), colProf.H + 60.0, colProf.H + 60.0, 20.0);
                    }
                    else if (p.StructureType == ParametricStructureType.TaperedLightningRod500kV)
                    {
                        double rodH = Math.Max(10000.0, ht);
                        double flgBase = Math.Max(680.0, colProf.H + 200.0);
                        AddBasePlate(parts, "BLZ-1底座法兰盘", new Point3d(0, 0, 0), flgBase, flgBase, 28.0);
                        double[] flgRates = { 0.31, 0.56, 0.76, 0.93 };
                        double[] flgSizes = { flgBase * 0.92, flgBase * 0.76, flgBase * 0.62, flgBase * 0.48 };
                        for (int f = 0; f < flgRates.Length; f++)
                            AddBasePlate(parts, "BLZ-1分段连接法兰", new Point3d(0, 0, rodH * flgRates[f]), flgSizes[f], flgSizes[f], 22.0);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryAccessLadder500kV)
                    {
                        double doorW = Math.Max(420.0, wd + 20.0);
                        AddBasePlate(parts, "GT防攀爬安全门板", new Point3d(30.0, 0, 1800.0), 16.0, doorW, 900.0);
                    }
                    break;
                }
                default:
                {
                    // MultiTierPipeRack, FurnaceSteelFrame, PipeSaddleSupport, ColdBoxSteelFrame,
                    // FixedPvMountingRack, TrackingPvMountingRack, EnergyStoragePlatform,
                    // PedestrianOverpassBridge, CurtainWallMullionFrame
                    AddMember(parts, "主立柱", colProf, new Point3d(0, 0, plateT), new Point3d(0, 0, ht));
                    AddMember(parts, "主立柱", colProf, new Point3d(sp, 0, plateT), new Point3d(sp, 0, ht));
                    AddMember(parts, "主立柱", colProf, new Point3d(0, wd, plateT), new Point3d(0, wd, ht));
                    AddMember(parts, "主立柱", colProf, new Point3d(sp, wd, plateT), new Point3d(sp, wd, ht));
                    AddMember(parts, "顶层主梁", beamProf, new Point3d(0, 0, ht), new Point3d(sp, 0, ht));
                    AddMember(parts, "顶层主梁", beamProf, new Point3d(0, wd, ht), new Point3d(sp, wd, ht));
                    AddMember(parts, "横向联系梁", braceProf, new Point3d(0, 0, ht), new Point3d(0, wd, ht));
                    AddMember(parts, "横向联系梁", braceProf, new Point3d(sp, 0, ht), new Point3d(sp, wd, ht));
                    if (subH > 400.0 && subH < ht - 400.0)
                    {
                        AddMember(parts, "中间层横梁", beamProf, new Point3d(0, 0, subH), new Point3d(sp, 0, subH));
                        AddMember(parts, "中间层横梁", beamProf, new Point3d(0, wd, subH), new Point3d(sp, wd, subH));
                    }
                    foreach (var pt in new[] { new Point3d(0, 0, 0), new Point3d(sp, 0, 0), new Point3d(0, wd, 0), new Point3d(sp, wd, 0) })
                        AddBasePlate(parts, "柱脚底板", pt, colProf.H + 100, colProf.B + 100, plateT);
                    break;
                }
            }
        }

        private static void AddRound3ExtendedBillItems(
            SteelStructureParams p,
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            double span,
            double len,
            double h,
            double subH,
            Action<string, SectionProfile, int, double> addRow,
            Action<string, double, double, double, int> addPlate)
        {
            double sp = Math.Max(span, 600.0);
            double wd = Math.Max(len, 300.0);
            double ht = Math.Max(h, 300.0);
            int bays = Math.Max(2, Math.Min(8, p.BayCount > 0 ? p.BayCount : 4));

            switch (p.StructureType)
            {
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                {
                    int colQty = p.StructureType == ParametricStructureType.HighLowSpanPortalFrame ? 3 : 2;
                    addRow("刚架钢柱", col, colQty, ht);
                    addRow("刚架屋面斜梁", beam, 2, sp * 0.54);
                    if (p.StructureType == ParametricStructureType.CranePortalFrame)
                        addRow("吊车梁牛腿", beam, 2, 900.0);
                    else if (p.StructureType == ParametricStructureType.SkylightPortalFrame)
                        addRow("屋脊天窗钢架", brace, 4, Math.Max(1200.0, sp * 0.25));
                    addPlate("柱脚底板与端板", 20, col.H + 120, col.B + 120, colQty * 2);
                    break;
                }
                case ParametricStructureType.GableEndColumn:
                    addRow("山墙柱", col, 1, ht);
                    addPlate("山墙柱脚与顶板", 18, col.H + 100, col.B + 100, 2);
                    break;
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.CompositeFloorBeam:
                    addRow("主构件", beam, 1, sp);
                    addPlate("端部连接板", 12, beam.H + 40, beam.B + 40, 2);
                    break;
                case ParametricStructureType.RoofHorizontalBracing:
                    addRow("屋面水平交叉支撑", brace, 2, Math.Sqrt(sp * sp + wd * wd));
                    addPlate("支撑节点板", 12, 260, 260, 4);
                    break;
                case ParametricStructureType.KneeBraceStrut:
                    addRow("隅撑", brace, 1, sp);
                    addPlate("隅撑连接板", 10, 160, 160, 2);
                    break;
                case ParametricStructureType.RoofSteelGutter:
                    addPlate("钢天沟折弯槽板", 4, wd + 2.0 * Math.Min(ht, 400.0), sp, 1);
                    addRow("天沟托架", brace, Math.Max(2, (int)Math.Ceiling(sp / 1500.0) + 1), wd + 200.0);
                    break;
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                    addRow("框架立柱", col, 2, ht);
                    addRow("框架主梁/消能梁", beam, 1, sp);
                    addRow("抗震斜支撑", brace, 2, Math.Sqrt(sp * sp * 0.25 + ht * ht));
                    addPlate("抗震节点板及柱脚底板", 22, col.H + 140, col.B + 140, 6);
                    break;
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                    addRow("桁架上下弦杆", beam, 2, sp);
                    addRow("桁架竖腹杆", col, bays + 1, ht);
                    addRow("桁架斜腹杆", brace, bays, Math.Sqrt(Math.Pow(sp / bays, 2) + ht * ht));
                    addPlate("桁架节点板", 24, beam.H + 160, beam.H + 160, (bays + 1) * 2);
                    break;
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                case ParametricStructureType.SphericalDomeShell:
                    addRow("网架/网壳上弦杆", beam, bays + 2, sp);
                    addRow("网架/网壳下弦杆", col, bays + 1, wd);
                    addRow("网架/网壳腹杆", brace, bays * 4, Math.Max(subH, 1600.0));
                    break;
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                    addRow("上弦主杆", beam, 2, sp);
                    addRow("下弦杆/拉索", col, p.StructureType == ParametricStructureType.TrapezoidalPipeTruss ? 2 : 1, sp);
                    addRow("腹杆/撑杆", brace, bays * 2, Math.Max(ht, 1500.0));
                    break;
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.WindTurbineTower:
                    addPlate("主体筒壁钢板", 12, Math.PI * sp, ht, 1);
                    addPlate("底板与法兰环板", 24, sp + 200, 350, 2);
                    break;
                case ParametricStructureType.AFrameSubstationGantry:
                    addRow("人字柱斜肢", col, 4, Math.Sqrt(ht * ht + wd * wd * 0.25));
                    addRow("构架格构横梁", beam, 2, sp);
                    addPlate("柱脚底板", 24, col.H + 140, col.B + 140, 4);
                    break;
                case ParametricStructureType.BillboardTrafficPole:
                    addRow("主立杆", col, 1, ht);
                    addRow("悬臂横杆", beam, 1, sp);
                    addPlate("柱脚法兰底板", 28, col.H + 220, col.B + 220, 1);
                    break;
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                {
                    SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(p.StructureType, p.BayCount > 0 ? p.BayCount : 4, out _, out int webCount);
                    addPlate("桥面顶板与箱底板", 18, wd, sp, 2);
                    addPlate($"主箱纵腹板({webCount}道)", 14, ht, sp, webCount);
                    addPlate("箱内横隔板", 14, wd * 0.72, ht, Math.Max(4, bays));
                    addPlate("支座垫板", 40, 650, 650, webCount >= 5 ? 6 : 4);
                    break;
                }
                case ParametricStructureType.SteelTiedArchBridge:
                    addRow("钢管拱肋", beam, 2, sp * 1.12);
                    addRow("纵向系杆", beam, 2, sp);
                    addRow("竖向吊杆", col, Math.Max(10, p.BayCount > 0 ? p.BayCount * 2 : 34), ht * 0.67);
                    addRow("桥面横梁与风撑", brace, Math.Max(8, bays + 5), wd);
                    break;
                case ParametricStructureType.SteelTrussGirderBridge:
                    addRow("主桁上下弦杆", beam, 4, sp);
                    addRow("主桁竖腹杆", col, (bays + 1) * 2, ht);
                    addRow("主桁斜腹杆", brace, bays * 2, Math.Sqrt(Math.Pow(sp / bays, 2) + ht * ht));
                    addRow("桥面横梁与上平联", brace, bays * 2 + 2, wd);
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
                {
                    var eSegs = Domain.Engineering.ExtendedComponentGeometryHelper.BuildComponentMemberSegments(p.StructureType, sp, wd, ht, p.BayCount);
                    foreach (var g in eSegs.GroupBy(s => new { s.Name, s.ProfileRole }))
                    {
                        SectionProfile prof = g.Key.ProfileRole == 0 ? col : (g.Key.ProfileRole == 1 ? beam : brace);
                        double avgLen = g.Average(s => Math.Sqrt(Math.Pow(s.X1 - s.X0, 2) + Math.Pow(s.Y1 - s.Y0, 2) + Math.Pow(s.Z1 - s.Z0, 2)));
                        addRow(g.Key.Name, prof, g.Count(), Math.Max(100.0, avgLen));
                    }
                    if (p.StructureType == ParametricStructureType.TubularTransmissionTower500kV)
                        addPlate("塔脚法兰底板与加劲肋", 36, Math.Max(780.0, col.H + 300.0), Math.Max(780.0, col.H + 300.0), 4);
                    else if (p.StructureType == ParametricStructureType.SubstationGantry500kV)
                    {
                        int nBays = Math.Max(1, Math.Min(8, bays));
                        addPlate("构架柱脚法兰底板", 32, Math.Max(680.0, col.H + 240.0), Math.Max(680.0, col.H + 240.0), (nBays + 1) * 2 + 2);
                        addPlate("构架柱顶节点板", 40, 1100.0, 1100.0, nBays + 1);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryEndColumn500kV)
                    {
                        addPlate("GZ-1柱脚法兰底板", 32, Math.Max(680.0, col.H + 240.0), Math.Max(680.0, col.H + 240.0), 3);
                        addPlate("GZ-1柱顶刚性节点板", 40, 1150.0, 1150.0, 1);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryMidColumn500kV)
                    {
                        addPlate("GZ-2柱脚法兰底板", 32, Math.Max(680.0, col.H + 240.0), Math.Max(680.0, col.H + 240.0), 2);
                        addPlate("GZ-2柱顶连接封板", 36, 700.0, 1440.0, 1);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryLatticeBeam500kV)
                    {
                        addPlate("GL-1端部连接法兰与耳板", 24, 420.0, 420.0, 6);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryBeamWalkway500kV)
                    {
                        addPlate("GDB钢格栅板(G203/40/50)", 20, Math.Max(2000.0, sp), Math.Max(340.0, wd - 22.0), 1);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryGroundWirePost500kV)
                    {
                        addPlate("DZ-1底部加劲法兰与顶封板", 28, Math.Max(680.0, col.H + 200.0), Math.Max(680.0, col.H + 200.0), 2);
                    }
                    else if (p.StructureType == ParametricStructureType.TaperedLightningRod500kV)
                    {
                        addPlate("BLZ-1底座与分段连接法兰盘", 24, Math.Max(520.0, col.H + 120.0), Math.Max(520.0, col.H + 120.0), 5);
                    }
                    else if (p.StructureType == ParametricStructureType.GantryAccessLadder500kV)
                    {
                        addPlate("GT防攀爬安全门", 16, Math.Max(420.0, wd + 20.0), 900.0, 1);
                    }
                    break;
                }
                default:
                    addRow("主体立柱", col, 4, ht);
                    addRow("主承重梁", beam, 4, sp);
                    addRow("次梁与支撑", brace, 4, wd);
                    addPlate("支座底板与节点板", 20, col.H + 100, col.B + 100, 4);
                    break;
            }
        }

        private static void AddColumnBaseBillItems(
            List<MemberPartBillItem> list,
            SteelStructureParams p,
            SectionProfile col,
            Action<string, double, double, double, int> addPlate,
            ref int seq)
        {
            double th = ColumnBaseBuilder.GetEffectivePlateThickness(p);
            double margin = ColumnBaseBuilder.GetEffectiveMargin(p);
            double plateX = Math.Max(col.H + margin * 2.0, 200.0);
            double plateY = Math.Max(col.B + margin * 2.0, 200.0);

            addPlate("柱脚底板", th, plateX, plateY, 1);

            if (p.BaseType == ColumnBaseType.RigidStiffenedBase ||
                p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double ribH = Math.Min(Math.Max(p.BaseStiffenerHeight, 100.0), Math.Max(140.0, col.H * 1.1));
                double reach = Math.Max(50.0, Math.Min(margin * 0.85, 220.0));
                addPlate("柱脚加劲肋", 12.0, reach, ribH, 4);
            }

            if (p.BaseType == ColumnBaseType.ShoeBoxBase)
            {
                double shoeH = Math.Max(p.BaseStiffenerHeight, 180.0);
                addPlate("靴座侧板", 14.0, Math.Max(plateY * 0.9, 240.0), shoeH, 2);
                addPlate("靴座顶压板", 14.0, plateX, plateY, 1);
            }

            int boltCount = p.BaseType == ColumnBaseType.SimplePadPlate
                ? 0
                : Math.Max(4, Math.Min(12, p.AnchorBoltCount));
            if (boltCount > 0)
            {
                double dia = Math.Max(12.0, p.AnchorBoltDia);
                double boltLen = Math.Max(260.0, th + 220.0);
                double kgPerM = dia * dia / 162.0;
                list.Add(new MemberPartBillItem
                {
                    ParentTag = p.Tag,
                    PartNo = seq++,
                    PartRole = "地脚螺栓",
                    SectionName = $"M{dia:0}x{boltLen:0}",
                    ShapeTypeName = "地脚螺栓",
                    Material = "Q235B",
                    Count = boltCount,
                    SingleLengthMm = Math.Round(boltLen, 0),
                    UnitWeightKgPerM = Math.Round(kgPerM, 3),
                    TotalWeightKg = Math.Round(boltCount * boltLen * 0.001 * kgPerM, 2),
                    TotalSurfaceAreaM2 = 0.0
                });
            }

            if (p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double w = Math.Max(p.PedestalLength, plateX);
                double d = Math.Max(p.PedestalWidth, plateY);
                double depth = Math.Max(100.0, p.PedestalDepth);
                list.Add(new MemberPartBillItem
                {
                    ParentTag = p.Tag,
                    PartNo = seq++,
                    PartRole = "混凝土基础墩",
                    SectionName = $"C30 {w:0}x{d:0}x{depth:0}",
                    ShapeTypeName = "混凝土",
                    Material = "C30",
                    Count = 1,
                    SingleLengthMm = Math.Round(depth, 0),
                    UnitWeightKgPerM = 0.0,
                    TotalWeightKg = 0.0,
                    TotalSurfaceAreaM2 = 0.0,
                    TotalVolumeM3 = Math.Round(w * d * depth / 1e9, 3)
                });
            }
        }

        private static int stepCountToPosts(int steps) => Math.Max(3, steps / 3 + 2);

        public static ObjectId AppendToCurrentDatabase(Database db, SteelStructureParams p)
        {
            if (p == null) return ObjectId.Null;

            var cadCfg = UserSettings.GetCadDisplaySettings();
            EnsureLayerExists(db, cadCfg.LayerModel3D, cadCfg.ColorModel3D);
            Solid3d combined = BuildCombinedSolid(p);
            if (combined == null) return ObjectId.Null;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                combined.Layer = cadCfg.LayerModel3D;
                ObjectId id = ms.AppendEntity(combined);
                tr.AddNewlyCreatedDBObject(combined, true);

                SteelDataStorage.WriteParams(tr, combined, p);
                tr.Commit();
                return id;
            }
        }

        /// <summary>
        /// 将区域组合（或复合多杆件）参数拆解为多个独立可编辑的参数化单构件（SteelColumn / LinearSteelMember）参数列表。
        /// </summary>
        public static List<SteelStructureParams> DecomposeZoneAssemblyToParams(SteelStructureParams zoneParams)
        {
            var result = new List<SteelStructureParams>();
            if (zoneParams == null) return result;

            double baseOffsetZ = GetBaseOffsetZ(zoneParams);
            Matrix3d worldMat = GetPlacementMatrix(zoneParams) *
                                Matrix3d.Displacement(new Vector3d(0, 0, -baseOffsetZ));

            List<SolidMemberPart> parts = BuildDetailedParts(zoneParams);
            if (parts == null || parts.Count == 0) return result;

            int seq = 1;
            string baseTag = string.IsNullOrWhiteSpace(zoneParams.Tag) ? "ZN" : zoneParams.Tag.Trim();
            try
            {
                foreach (var part in parts)
                {
                    if (part == null) continue;
                    Point3d p0 = part.StartPt.TransformBy(worldMat);
                    Point3d p1 = part.EndPt.TransformBy(worldMat);
                    double len3d = p0.DistanceTo(p1);
                    if (len3d < 1.0) continue;

                    // 钢板类子件（柱脚底板、平台板、踢脚板、节点板等）不得误拆为型钢立柱或直梁
                    if (part.IsPlate)
                    {
                        string role = part.RoleName ?? string.Empty;
                        // 附属梯形加劲肋/三角形加腋板不单独拆为矩板，避免与柱脚底板重叠或错位
                        if (role.Contains("加劲肋") || role.Contains("加腋板"))
                            continue;

                        if (TryParsePlateDimensions(part.SectionName, out double plateT, out double sizeX, out double sizeY))
                        {
                            var plateMember = new SteelStructureParams
                            {
                                Tag = $"{baseTag}-{seq:D2}",
                                Material = string.IsNullOrWhiteSpace(zoneParams.Material) ? "Q355B" : zoneParams.Material,
                                StructureType = ParametricStructureType.SteelPlate,
                                PlateShapeMode = SteelPlateShapeMode.Rectangle,
                                PlateOrientation = SteelPlateOrientation.Horizontal,
                                PlateSurfaceType = role.Contains("花纹")
                                    ? SteelPlateSurfaceType.Checkered
                                    : SteelPlateSurfaceType.Plain,
                                Origin = p0,
                                Span = Math.Round(sizeX, 2),
                                Length = Math.Round(sizeY, 2),
                                PlateThickness = Math.Round(plateT, 2),
                                RotationRad = zoneParams.RotationRad,
                                BaseType = ColumnBaseType.None
                            };
                            result.Add(plateMember);
                            seq++;
                        }
                        continue;
                    }

                    double dx = p1.X - p0.X;
                    double dy = p1.Y - p0.Y;
                    double dz = p1.Z - p0.Z;
                    double horizDist = Math.Sqrt(dx * dx + dy * dy);
                    string secName = !string.IsNullOrWhiteSpace(part.SectionName)
                        ? part.SectionName
                        : (part.Section?.Name ?? (horizDist < 5.0 ? zoneParams.ColumnSection : zoneParams.BeamSection));

                    var member = new SteelStructureParams
                    {
                        Tag = $"{baseTag}-{seq:D2}",
                        Material = string.IsNullOrWhiteSpace(zoneParams.Material) ? "Q355B" : zoneParams.Material,
                        ColumnSection = secName,
                        BeamSection = secName,
                        BraceSection = secName,
                        BaseType = ColumnBaseType.None
                    };

                    if (horizDist < 5.0 && Math.Abs(dz) >= 10.0)
                    {
                        double extraRot = 0.0;
                        if (part.PreferredXDir.HasValue && part.PreferredXDir.Value.Length > 1e-6)
                        {
                            extraRot = Math.Atan2(part.PreferredXDir.Value.Y, part.PreferredXDir.Value.X);
                        }
                        member.StructureType = ParametricStructureType.SteelColumn;
                        member.Origin = new Point3d(p0.X, p0.Y, Math.Min(p0.Z, p1.Z));
                        member.Height = Math.Round(Math.Abs(dz), 2);
                        member.RotationRad = zoneParams.RotationRad + extraRot;
                    }
                    else
                    {
                        member.StructureType = ParametricStructureType.LinearSteelMember;
                        member.Origin = p0;
                        member.Span = Math.Round(Math.Max(horizDist, 10.0), 2);
                        member.EndPointOffsetZ = Math.Round(dz, 2);
                        member.RotationRad = horizDist >= 1e-4 ? Math.Atan2(dy, dx) : zoneParams.RotationRad;
                        member.SectionAlign = SectionAlignment.Center;
                    }

                    result.Add(member);
                    seq++;
                }
            }
            finally
            {
                foreach (var part in parts)
                {
                    part?.Solid?.Dispose();
                }
            }

            return result;
        }

        /// <summary>
        /// 解析 AddBasePlate 生成的钢板规格字符串（格式如 PL22x320x320），提取板厚与平面尺寸。
        /// </summary>
        private static bool TryParsePlateDimensions(string sectionName, out double thicknessZ, out double sizeX, out double sizeY)
        {
            thicknessZ = 0;
            sizeX = 0;
            sizeY = 0;
            if (string.IsNullOrWhiteSpace(sectionName)) return false;

            string raw = sectionName.Trim();
            if (raw.StartsWith("PL", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(2);
            else if (raw.StartsWith("花纹钢板", StringComparison.Ordinal))
                raw = raw.Substring(4);
            else
                return false;

            string[] tokens = raw.Split(new[] { 'x', 'X', '×' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != 3) return false;

            return double.TryParse(tokens[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out thicknessZ)
                && double.TryParse(tokens[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sizeX)
                && double.TryParse(tokens[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sizeY)
                && thicknessZ >= 2.0 && sizeX >= 10.0 && sizeY >= 10.0;
        }

        /// <summary>
        /// 将区域组合按独立参数化构件逐一写入当前图纸数据库，使每根柱、梁、支撑、梯梁、扶手均可单独编辑、切分和连接。
        /// </summary>
        public static List<ObjectId> AppendZoneAssemblyAsIndependentMembers(
            Database db,
            SteelStructureParams zoneParams,
            string targetLayer = null)
        {
            var ids = new List<ObjectId>();
            if (db == null || zoneParams == null) return ids;

            List<SteelStructureParams> members = DecomposeZoneAssemblyToParams(zoneParams);
            if (members.Count == 0) return ids;

            var cadCfg = UserSettings.GetCadDisplaySettings();
            string layerName = string.IsNullOrWhiteSpace(targetLayer) ? cadCfg.LayerModel3D : targetLayer;
            EnsureLayerExists(db, layerName, cadCfg.ColorModel3D);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                foreach (var m in members)
                {
                    Solid3d solid = BuildCombinedSolid(m);
                    if (solid == null) continue;
                    solid.Layer = layerName;
                    ObjectId id = ms.AppendEntity(solid);
                    tr.AddNewlyCreatedDBObject(solid, true);
                    SteelDataStorage.WriteParams(tr, solid, m);
                    ids.Add(id);
                }

                tr.Commit();
            }

            return ids;
        }

        /// <summary>
        /// 将图纸中已放置的区域组合（或复合参数化构件）就地分解为多个独立参数化构件并删除原组合实体。
        /// </summary>
        public static List<ObjectId> ExplodeZoneAssemblyEntity(Database db, ObjectId entityId, out string message)
        {
            var createdIds = new List<ObjectId>();
            message = string.Empty;
            if (db == null || entityId.IsNull || entityId.IsErased)
            {
                message = "目标实体无效。";
                return createdIds;
            }

            SteelStructureParams p = null;
            string originalLayer = null;
            bool isExtComp = false;
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(entityId, OpenMode.ForRead, false) is Entity ent)
                {
                    if (ent is Solid3d solid)
                    {
                        SteelDataStorage.TryReadParams(solid, out p);
                    }
                    originalLayer = ent.Layer;
                    if (p == null)
                    {
                        isExtComp = Extended3DSolidBuilders.TryReadExtendedComponentMeta(ent, out _, out _, out _);
                    }
                }
                tr.Commit();
            }

            if (p == null && isExtComp)
            {
                return ExplodeExtendedComponentEntities(db, entityId, out message);
            }

            if (p == null)
            {
                message = "所选实体不是有效的参数化钢结构实体。";
                return createdIds;
            }

            if (p.StructureType == ParametricStructureType.LinearSteelMember ||
                p.StructureType == ParametricStructureType.SteelColumn ||
                p.StructureType == ParametricStructureType.ArcSteelMember ||
                p.StructureType == ParametricStructureType.SpiralSteelMember)
            {
                message = $"[{p.Tag}] 已是单根独立构件，无需再分解。";
                return createdIds;
            }

            List<SteelStructureParams> members = DecomposeZoneAssemblyToParams(p);
            if (members.Count <= 1)
            {
                message = $"[{p.Tag}] 仅包含单个几何体，无需分解。";
                return createdIds;
            }

            var cadCfg = UserSettings.GetCadDisplaySettings();
            string layerName = string.IsNullOrWhiteSpace(originalLayer) ? cadCfg.LayerModel3D : originalLayer;
            EnsureLayerExists(db, layerName, cadCfg.ColorModel3D);

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                foreach (var m in members)
                {
                    Solid3d solid = BuildCombinedSolid(m);
                    if (solid == null) continue;
                    solid.Layer = layerName;
                    ObjectId id = ms.AppendEntity(solid);
                    tr.AddNewlyCreatedDBObject(solid, true);
                    SteelDataStorage.WriteParams(tr, solid, m);
                    createdIds.Add(id);
                }

                if (createdIds.Count > 0 && tr.GetObject(entityId, OpenMode.ForWrite, false) is Entity origEnt)
                {
                    origEnt.Erase();
                }

                tr.Commit();
            }

            message = $"已将 [{p.Tag}] ({p.StructureTypeDisplayName}) 拆为 {createdIds.Count} 个独立参数化构件。";
            return createdIds;
        }

        /// <summary>
        /// 解除 STEEL_EXT_COMP 扩展参数化组件绑定（不可逆）：
        /// 按 ComponentId 在模型空间查找同组全部实体，清除其 STEEL_EXT_COMP XData，保留几何与图层。
        /// </summary>
        public static List<ObjectId> ExplodeExtendedComponentEntities(Database db, ObjectId entityId, out string message)
        {
            var releasedIds = new List<ObjectId>();
            message = string.Empty;
            if (db == null || entityId.IsNull || entityId.IsErased)
            {
                message = "目标实体无效。";
                return releasedIds;
            }

            string targetCompId = string.Empty;
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(entityId, OpenMode.ForRead, false) is Entity seedEnt &&
                    Extended3DSolidBuilders.TryReadExtendedComponentMeta(seedEnt, out string compId, out _, out _))
                {
                    targetCompId = compId ?? string.Empty;
                }
                else
                {
                    tr.Commit();
                    message = "所选实体不是有效的参数化钢结构实体。";
                    return releasedIds;
                }
                tr.Commit();
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (string.IsNullOrWhiteSpace(targetCompId))
                {
                    if (tr.GetObject(entityId, OpenMode.ForWrite, false) is Entity singleEnt && !singleEnt.IsErased)
                    {
                        Extended3DSolidBuilders.StripExtendedComponentXData(singleEnt);
                        releasedIds.Add(entityId);
                    }
                }
                else
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        if (!id.IsValid || id.IsErased) continue;
                        if (tr.GetObject(id, OpenMode.ForRead, false) is Entity ent &&
                            !ent.IsErased &&
                            Extended3DSolidBuilders.TryReadExtendedComponentMeta(ent, out string cid, out _, out _) &&
                            string.Equals(cid, targetCompId, StringComparison.OrdinalIgnoreCase))
                        {
                            ent.UpgradeOpen();
                            Extended3DSolidBuilders.StripExtendedComponentXData(ent);
                            releasedIds.Add(id);
                        }
                    }
                }
                tr.Commit();
            }

            if (releasedIds.Count > 0)
            {
                message = $"已拆为 {releasedIds.Count} 个独立构件（不可逆，原参数化组件已解除）";
            }
            else
            {
                message = "未找到可解除绑定的扩展参数化组件实体。";
            }
            return releasedIds;
        }


        public static void UpdateStructureInDatabase(Database db, ObjectId entityId, SteelStructureParams newParams)
        {
            if (entityId.IsNull || entityId.IsErased || newParams == null) return;

            bool wireBlock = false;
            using (Transaction probe = db.TransactionManager.StartOpenCloseTransaction())
            {
                wireBlock = probe.GetObject(entityId, OpenMode.ForRead, false) is BlockReference;
                probe.Commit();
            }

            if (!wireBlock)
            {
                using (Solid3d newSolid = BuildCombinedSolid(newParams))
                {
                    if (newSolid == null) return;
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        if (tr.GetObject(entityId, OpenMode.ForWrite, false) is Solid3d existing)
                        {
                            CopySolidKeepingLook(existing, newSolid);
                            if (newParams.TrimRecords != null && newParams.TrimRecords.Count > 0)
                            {
                                SteelJointService.ApplyPersistedTrims(db, existing, newParams, tr);
                            }
                            SteelDataStorage.WriteParams(tr, existing, newParams);
                        }
                        tr.Commit();
                    }
                }
                return;
            }

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                if (tr.GetObject(entityId, OpenMode.ForWrite, false) is BlockReference br)
                {
                    RewriteWireframe(tr, br, newParams);
                    SteelDataStorage.WriteParams(tr, br, newParams);
                }
                tr.Commit();
            }
        }

        public static bool RewriteWireframe(BlockReference br, SteelStructureParams p)
        {
            if (br == null || p == null) return false;
            Database db = br.Database;
            if (db == null) return false;
            Transaction top = null;
            try { top = db.TransactionManager.TopTransaction; } catch { }
            if (top != null) return RewriteWireframe(top, br, p);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                bool ok = RewriteWireframe(tr, br, p);
                if (ok) tr.Commit();
                return ok;
            }
        }

        private static bool RewriteWireframe(Transaction tr, BlockReference br, SteelStructureParams p)
        {
            if (tr == null || br == null || p == null || br.Database == null) return false;
            var cadCfg = UserSettings.GetCadDisplaySettings();
            EnsureLayerExists(tr, br.Database, cadCfg.LayerModelWire, cadCfg.ColorModelWire);
            if (!br.IsWriteEnabled) br.UpgradeOpen();
            EnsureUniqueWireDefinition(tr, br);
            try { br.BlockTransform = Matrix3d.Identity; } catch { }
            br.Visible = true;
            try { br.Layer = cadCfg.LayerModelWire; } catch { }

            BlockTableRecord btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForWrite);
            var oldIds = new List<ObjectId>();
            foreach (ObjectId id in btr) oldIds.Add(id);
            foreach (ObjectId id in oldIds)
            {
                if (tr.GetObject(id, OpenMode.ForWrite, false) is Entity child && !child.IsErased)
                    child.Erase();
            }
            AddWireSegments(tr, btr, p);
            try { br.RecordGraphicsModified(true); } catch { }
            return true;
        }

        private static ObjectId AppendWireframe(Database db, SteelStructureParams p)
        {
            var cadCfg = UserSettings.GetCadDisplaySettings();
            EnsureLayerExists(db, cadCfg.LayerModelWire, cadCfg.ColorModelWire);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var btr = new BlockTableRecord { Name = "*U" };
                ObjectId btrId = bt.Add(btr);
                tr.AddNewlyCreatedDBObject(btr, true);
                AddWireSegments(tr, btr, p);

                var br = new BlockReference(Point3d.Origin, btrId);
                br.Layer = LayerModelWire;
                ObjectId id = ms.AppendEntity(br);
                tr.AddNewlyCreatedDBObject(br, true);
                SteelDataStorage.WriteParams(tr, br, p);
                tr.Commit();
                return id;
            }
        }

        private static void EnsureUniqueWireDefinition(Transaction tr, BlockReference br)
        {
            BlockTableRecord btr = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
            ObjectIdCollection refs = btr.GetBlockReferenceIds(true, true);
            if (refs != null && refs.Count <= 1) return;
            BlockTable bt = (BlockTable)tr.GetObject(br.Database.BlockTableId, OpenMode.ForWrite);
            var fresh = new BlockTableRecord { Name = "*U" };
            ObjectId freshId = bt.Add(fresh);
            tr.AddNewlyCreatedDBObject(fresh, true);
            if (!br.IsWriteEnabled) br.UpgradeOpen();
            br.BlockTableRecord = freshId;
        }

        private static void AddWireSegments(Transaction tr, BlockTableRecord btr, SteelStructureParams p)
        {
            List<Tuple<Point3d, Point3d>> lines = BuildFastPreviewWireframeLines(p);
            int added = 0;
            if (lines != null)
            {
                foreach (Tuple<Point3d, Point3d> seg in lines)
                {
                    if (seg == null || seg.Item1.DistanceTo(seg.Item2) < 0.5) continue;
                    var line = new Line(seg.Item1, seg.Item2);
                    btr.AppendEntity(line);
                    tr.AddNewlyCreatedDBObject(line, true);
                    line.Layer = LayerModelWire;
                    added++;
                }
            }
            if (added == 0)
            {
                Point3d a = p.Origin;
                var tick = new Line(a, a + new Vector3d(50, 0, 0));
                btr.AppendEntity(tick);
                tr.AddNewlyCreatedDBObject(tick, true);
                tick.Layer = LayerModelWire;
            }
        }


        public static void CopySolidKeepingLook(Solid3d target, Solid3d source)
        {
            if (target == null || source == null) return;

            string layer = null;
            Color color = null;
            ObjectId linetypeId = ObjectId.Null;
            LineWeight lineWeight = LineWeight.ByLayer;
            Transparency transparency = default(Transparency);
            bool captured = false;
            try
            {
                layer = target.Layer;
                color = target.Color;
                linetypeId = target.LinetypeId;
                lineWeight = target.LineWeight;
                transparency = target.Transparency;
                captured = true;
            }
            catch { }

            target.CopyFrom(source);

            if (!captured) return;
            try { if (!string.IsNullOrEmpty(layer)) target.Layer = layer; } catch { }
            try { if (color != null) target.Color = color; } catch { }
            try { if (!linetypeId.IsNull) target.LinetypeId = linetypeId; } catch { }
            try { target.LineWeight = lineWeight; } catch { }
            try { target.Transparency = transparency; } catch { }
        }

        private static void BuildArcSteelMemberParts(
            List<SolidMemberPart> parts,
            SectionProfile sec,
            double radius,
            double sweepDeg,
            double endRise,
            double rollRad = 0.0)
        {
            Curve path = CurveSweepService.CreateArcMemberPath(radius, sweepDeg, endRise);
            if (path == null) return;
            int samples = Math.Max(12, (int)Math.Ceiling(Math.Min(360.0, Math.Max(1.0, sweepDeg)) / 6.0));
            List<Point3d> pts = CurveSweepService.SampleCurve(path, samples);
            AddSweptCurve(parts, "弧形型钢", sec, path, pts, Math.Abs(sweepDeg) >= 359.0 && Math.Abs(endRise) < 1.0, rollRad);
        }

        private static void BuildSpiralSteelMemberParts(
            List<SolidMemberPart> parts,
            SectionProfile sec,
            double axisHeight,
            double helixRadius,
            double turns,
            double topRadius,
            bool counterClockwise)
        {
            double radius = Math.Max(helixRadius, 1.0);
            double top = topRadius > 1.0 ? topRadius : radius;
            double actualTurns = SpiralTurns(turns);
            double height = Math.Max(axisHeight, 1.0);
            Curve path = CurveSweepService.CreateVerticalHelix(radius, top, height, actualTurns, counterClockwise);
            if (path == null) return;
            int samples = Math.Min(720, Math.Max(24, (int)Math.Ceiling(actualTurns * 12.0)));
            List<Point3d> pts = CurveSweepService.SampleCurve(path, samples);
            AddSweptCurve(parts, "螺旋型钢", sec, path, pts, false);
        }

        private static void AddHelixChords(
            List<SolidMemberPart> parts,
            string role,
            SectionProfile prof,
            double radius,
            double height,
            double totalRad,
            double z0)
        {
            if (prof == null) return;
            double turns = Math.Abs(totalRad) / (Math.PI * 2.0);
            Curve path = CurveSweepService.CreateVerticalHelix(radius, radius, Math.Max(Math.Abs(height), 1.0), Math.Max(turns, 0.05), totalRad >= 0.0);
            if (path == null)
            {
                AddContinuousMember(parts, role, prof, SampleHelix(radius, height, totalRad, z0), 0.0, true, false);
                return;
            }
            if (Math.Abs(z0) > 1e-6)
                path.TransformBy(Matrix3d.Displacement(new Vector3d(0, 0, z0)));
            int samples = Math.Max(16, (int)Math.Ceiling(Math.Abs(totalRad) * 180.0 / Math.PI / 8.0));
            AddSweptCurve(parts, role, prof, path, CurveSweepService.SampleCurve(path, samples), false);
        }

        private static void AddSweptCurve(
            List<SolidMemberPart> parts,
            string roleName,
            SectionProfile prof,
            Curve path,
            List<Point3d> samples,
            bool closed,
            double rollRad = 0.0)
        {
            Solid3d solid = null;
            try
            {
                solid = CurveSweepService.SweepProfileAlongCurve(prof, path, rollRad);
            }
            catch (System.Exception ex)
            {
                LastBuildWarnings.Add(roleName + " 扫掠失败：" + ex.Message);
            }
            finally
            {
                try { path?.Dispose(); } catch { }
            }

            if (solid != null && samples != null && samples.Count >= 2)
            {
                parts.Add(new SolidMemberPart
                {
                    Solid = solid,
                    RoleName = roleName,
                    SectionName = prof.Name,
                    Section = prof,
                    IsPlate = false,
                    StartPt = samples[0],
                    EndPt = samples[samples.Count - 1],
                    PathPoints = samples
                });
                return;
            }

            solid?.Dispose();
            LastBuildWarnings.Add(
                roleName + " 未能沿路径扫掠，已改为分段近似。" +
                (string.IsNullOrEmpty(CurveSweepService.LastSweepError)
                    ? ""
                    : " 原因：" + CurveSweepService.LastSweepError));
            AddContinuousMember(parts, roleName, prof, samples, 0.0, false, closed);
        }

        private static double SpiralTurns(double subH)
        {
            return Math.Max(0.05, subH);
        }

        /// <summary>
        /// 一根连续杆件沿整条路径扫略。折点可倒圆，弯曲路径用样条。扫略失败时退回分段挤出并互相搭接。
        /// </summary>
        private static void AddContinuousMember(
            List<SolidMemberPart> parts,
            string roleName,
            SectionProfile prof,
            IList<Point3d> path,
            double bendRadius,
            bool smooth,
            bool closed)
        {
            if (prof == null || path == null || path.Count < 2) return;

            // 折线闭合框（如平台栏杆）直接走折点搭接，不生成 24 段微小圆角，速度提升 5 倍
            List<Point3d> used = CleanPath(path, closed);
            if (used.Count < 2) return;

            if (smooth && used.Count >= 3)
            {
                Solid3d swept = null;
                try
                {
                    swept = SectionSolidBuilder.SweepAlongPath(prof, used, true, closed);
                }
                catch (System.Exception ex)
                {
                    LastBuildWarnings.Add(roleName + " 扫掠失败：" + ex.Message);
                }
                if (swept != null)
                {
                    parts.Add(new SolidMemberPart
                    {
                        Solid = swept,
                        RoleName = roleName,
                        SectionName = prof.Name,
                        Section = prof,
                        IsPlate = false,
                        StartPt = used[0],
                        EndPt = used[used.Count - 1],
                        PathPoints = used
                    });
                    return;
                }
                LastBuildWarnings.Add(
                    roleName + " 未能沿路径扫掠，已改为分段近似。" +
                    (string.IsNullOrEmpty(CurveSweepService.LastSweepError)
                        ? ""
                        : " 原因：" + CurveSweepService.LastSweepError));
            }

            List<Point3d> chords = (smooth || used.Count > 40) ? DownsamplePath(used, closed ? 48 : 36) : used;
            double overlap = Math.Max(10.0, Math.Max(prof.H, prof.B) * 0.32);
            int last = closed ? chords.Count : chords.Count - 1;
            for (int i = 0; i < last; i++)
            {
                Point3d a = chords[i];
                Point3d b = chords[(i + 1) % chords.Count];
                if (a.DistanceTo(b) < 8.0) continue;
                AddMemberExtended(parts, roleName, prof, a, b, overlap);
            }
        }

        private static List<Point3d> DownsamplePath(List<Point3d> pts, int maxSegs)
        {
            if (pts == null || pts.Count <= maxSegs + 1) return pts;
            var res = new List<Point3d>(maxSegs + 1);
            int n = pts.Count - 1;
            for (int i = 0; i <= maxSegs; i++)
            {
                int idx = (int)Math.Round((double)i * n / maxSegs);
                if (idx < 0) idx = 0;
                if (idx > n) idx = n;
                if (res.Count == 0 || res[res.Count - 1].DistanceTo(pts[idx]) > 2.0)
                    res.Add(pts[idx]);
            }
            return res;
        }

        private static List<Point3d> SampleHelix(double radius, double height, double totalRad, double zOffset)
        {
            int segs = Math.Max(24, (int)Math.Ceiling(Math.Abs(totalRad) / (Math.PI / 18.0)));
            var pts = new List<Point3d>(segs + 1);
            for (int i = 0; i <= segs; i++)
            {
                double t = (double)i / segs;
                double a = t * totalRad;
                pts.Add(new Point3d(radius * Math.Cos(a), radius * Math.Sin(a), t * height + zOffset));
            }
            return pts;
        }

        private static List<Point3d> CleanPath(IList<Point3d> pts, bool closed)
        {
            var clean = new List<Point3d>();
            if (pts == null) return clean;
            foreach (Point3d p in pts)
            {
                if (clean.Count == 0 || clean[clean.Count - 1].DistanceTo(p) > 2.0)
                    clean.Add(p);
            }
            if (closed && clean.Count > 2 && clean[0].DistanceTo(clean[clean.Count - 1]) < 2.0)
                clean.RemoveAt(clean.Count - 1);
            return clean;
        }

        private static List<Point3d> FilletPath(IList<Point3d> pts, double radius, bool closed)
        {
            List<Point3d> clean = CleanPath(pts, closed);
            int n = clean.Count;
            if (n < 3 || radius < 5.0) return clean;

            var result = new List<Point3d>();
            if (!closed) AddPathPoint(result, clean[0]);

            int corners = closed ? n : n - 2;
            for (int c = 0; c < corners; c++)
            {
                int i = closed ? c : c + 1;
                Point3d prev = clean[(i - 1 + n) % n];
                Point3d curr = clean[i];
                Point3d next = clean[(i + 1) % n];
                AppendFillet(result, prev, curr, next, radius);
            }

            if (!closed) AddPathPoint(result, clean[n - 1]);
            return result.Count >= 2 ? result : clean;
        }

        private static void AppendFillet(List<Point3d> result, Point3d prev, Point3d curr, Point3d next, double radius)
        {
            Vector3d vIn = curr - prev;
            Vector3d vOut = next - curr;
            if (vIn.Length < 1.0 || vOut.Length < 1.0)
            {
                AddPathPoint(result, curr);
                return;
            }

            Vector3d uIn = vIn.GetNormal();
            Vector3d uOut = vOut.GetNormal();
            double cosTheta = Clamp(-uIn.DotProduct(uOut), -1.0, 1.0);
            double theta = Math.Acos(cosTheta);
            if (theta > Math.PI - 0.12 || theta < 0.12)
            {
                AddPathPoint(result, curr);
                return;
            }

            double r = radius;
            double tanLen = r / Math.Tan(theta * 0.5);
            double maxTan = 0.45 * Math.Min(vIn.Length, vOut.Length);
            if (tanLen > maxTan)
            {
                tanLen = maxTan;
                r = tanLen * Math.Tan(theta * 0.5);
            }
            if (r < 5.0)
            {
                AddPathPoint(result, curr);
                return;
            }

            Point3d tA = curr - uIn * tanLen;
            Point3d tB = curr + uOut * tanLen;
            Vector3d bis = -uIn + uOut;
            if (bis.Length < 1e-6)
            {
                AddPathPoint(result, curr);
                return;
            }

            Point3d center = curr + bis.GetNormal() * (r / Math.Sin(theta * 0.5));
            Vector3d a = tA - center;
            Vector3d b = tB - center;
            const int segs = 5;
            for (int s = 0; s <= segs; s++)
            {
                double u = (double)s / segs;
                AddPathPoint(result, center + Slerp(a, b, u));
            }
        }

        private static Vector3d Slerp(Vector3d a, Vector3d b, double t)
        {
            double len = a.Length;
            if (len < 1e-6) return a;
            Vector3d ua = a / len;
            Vector3d ub = b.GetNormal();
            double cos = Clamp(ua.DotProduct(ub), -1.0, 1.0);
            double ang = Math.Acos(cos);
            if (ang < 1e-4) return a;
            double s = Math.Sin(ang);
            Vector3d dir = ua * (Math.Sin((1.0 - t) * ang) / s) + ub * (Math.Sin(t * ang) / s);
            return dir * len;
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }

        private static void AddPathPoint(List<Point3d> pts, Point3d p)
        {
            if (pts.Count == 0 || pts[pts.Count - 1].DistanceTo(p) > 1.0)
                pts.Add(p);
        }

        private static void EnsureLayerExists(Database db, string layerName, short colorIndex)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                EnsureLayerExists(tr, db, layerName, colorIndex);
                tr.Commit();
            }
        }

        private static void EnsureLayerExists(Transaction tr, Database db, string layerName, short colorIndex)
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

    }
}
