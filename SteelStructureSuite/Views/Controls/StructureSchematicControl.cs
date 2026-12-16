using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 30 种参数化钢结构构件专属三维轴测示意图画布（单图自适应视图）。
    /// - 统一采用工程轴测投影，将三维杆件、节点、支座、护栏与尺寸标注绘制在同一画布内；
    /// - 自动按画布当前宽高居中缩放，随窗口及分隔条拖拽实时适配，无截断、无遮挡。
    /// </summary>
    public class StructureSchematicControl : Border
    {
        private readonly Canvas _canvas;

        private static readonly Brush BgBrush = new SolidColorBrush(Color.FromRgb(248, 250, 252));
        private static readonly Brush BorderLineBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225));
        private static readonly Brush RefLineBrush = new SolidColorBrush(Color.FromRgb(148, 163, 184));
        private static readonly Brush AxisLineBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
        private static readonly Brush SteelMemberBrush = new SolidColorBrush(Color.FromRgb(15, 108, 189));
        private static readonly Brush SteelBlueSubBrush = new SolidColorBrush(Color.FromRgb(59, 130, 246));
        private static readonly Brush SteelSubBrush = new SolidColorBrush(Color.FromRgb(16, 124, 65));
        private static readonly Brush PlateBrush = new SolidColorBrush(Color.FromRgb(71, 85, 105));
        private static readonly Brush RibBrush = new SolidColorBrush(Color.FromRgb(15, 118, 110));
        private static readonly Brush BoltBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush ConcreteBrush = new SolidColorBrush(Color.FromRgb(100, 116, 139));
        private static readonly Brush DimLineBrush = new SolidColorBrush(Color.FromRgb(217, 119, 6));
        private static readonly Brush DimTextBrush = new SolidColorBrush(Color.FromRgb(180, 83, 9));
        private static readonly Brush TitleBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59));
        private static readonly Brush TriadXBrush = new SolidColorBrush(Color.FromRgb(220, 38, 38));
        private static readonly Brush TriadYBrush = new SolidColorBrush(Color.FromRgb(22, 163, 74));
        private static readonly Brush TriadZBrush = new SolidColorBrush(Color.FromRgb(37, 99, 235));

        static StructureSchematicControl()
        {
            foreach (var b in new[]
            {
                BgBrush, BorderLineBrush, RefLineBrush, AxisLineBrush,
                SteelMemberBrush, SteelBlueSubBrush, SteelSubBrush,
                PlateBrush, RibBrush, BoltBrush, ConcreteBrush,
                DimLineBrush, DimTextBrush, TitleBrush,
                TriadXBrush, TriadYBrush, TriadZBrush
            })
            {
                if (b.CanFreeze) b.Freeze();
            }
        }

        /// <summary>是否在右下角显示截面/材质徽标（窄卡片中可关闭以避免裁切）。</summary>
        public bool ShowBadge { get; set; } = true;

        /// <summary>柱脚编辑弹窗中启用：截短柱身并聚焦放大底部柱脚/基础构造细节。</summary>
        public bool FocusOnColumnBase { get; set; } = false;

        public StructureSchematicControl()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch;
            VerticalAlignment = VerticalAlignment.Stretch;
            MinHeight = 240;
            Background = BgBrush;
            BorderBrush = BorderLineBrush;
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);
            Margin = new Thickness(0);
            ClipToBounds = true;

            _canvas = new Canvas
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch
            };
            Child = _canvas;
        }

        private struct Pt3
        {
            public double X, Y, Z;
            public Pt3(double x, double y, double z) { X = x; Y = y; Z = z; }
        }

        private sealed class Seg3
        {
            public Pt3 A, B;
            public Brush Stroke;
            public double Thickness;
            public bool Dashed;
            public int Layer; // 0=ref, 1=plate, 2=sub, 3=primary
        }

        private sealed class Dim3
        {
            public Pt3 A, B;
            public Pt3 Offset;
            public string Text;
        }

        private sealed class IsoScene
        {
            public readonly List<Seg3> Segments = new List<Seg3>();
            public readonly List<Dim3> Dims = new List<Dim3>();

            public void Line(double x1, double y1, double z1, double x2, double y2, double z2,
                Brush stroke, double thickness = 2.2, bool dashed = false, int layer = 3)
            {
                Segments.Add(new Seg3
                {
                    A = new Pt3(x1, y1, z1),
                    B = new Pt3(x2, y2, z2),
                    Stroke = stroke,
                    Thickness = thickness,
                    Dashed = dashed,
                    Layer = layer
                });
            }

            public void Primary(double x1, double y1, double z1, double x2, double y2, double z2, double thickness = 2.6)
                => Line(x1, y1, z1, x2, y2, z2, SteelMemberBrush, thickness, false, 3);

            public void Sub(double x1, double y1, double z1, double x2, double y2, double z2, double thickness = 1.7)
                => Line(x1, y1, z1, x2, y2, z2, SteelSubBrush, thickness, false, 2);

            public void BlueSub(double x1, double y1, double z1, double x2, double y2, double z2, double thickness = 1.7)
                => Line(x1, y1, z1, x2, y2, z2, SteelBlueSubBrush, thickness, false, 2);

            public void Plate(double x1, double y1, double z1, double x2, double y2, double z2, double thickness = 1.8)
                => Line(x1, y1, z1, x2, y2, z2, PlateBrush, thickness, false, 1);

            public void Ref(double x1, double y1, double z1, double x2, double y2, double z2, bool dashed = true)
                => Line(x1, y1, z1, x2, y2, z2, RefLineBrush, 1.1, dashed, 0);

            public void Base(double x, double y, double z = 0, double r = 0.08)
            {
                Plate(x - r, y - r, z, x + r, y - r, z, 2.0);
                Plate(x + r, y - r, z, x + r, y + r, z, 2.0);
                Plate(x + r, y + r, z, x - r, y + r, z, 2.0);
                Plate(x - r, y + r, z, x - r, y - r, z, 2.0);
            }

            public void Box(double x0, double y0, double z0, double dx, double dy, double dz,
                Brush stroke, double thickness = 2.0, bool dashed = false, int layer = 2)
            {
                double x1 = x0 + dx, y1 = y0 + dy, z1 = z0 + dz;
                Line(x0, y0, z0, x1, y0, z0, stroke, thickness, dashed, layer);
                Line(x1, y0, z0, x1, y1, z0, stroke, thickness, dashed, layer);
                Line(x1, y1, z0, x0, y1, z0, stroke, thickness, dashed, layer);
                Line(x0, y1, z0, x0, y0, z0, stroke, thickness, dashed, layer);

                Line(x0, y0, z1, x1, y0, z1, stroke, thickness, dashed, layer);
                Line(x1, y0, z1, x1, y1, z1, stroke, thickness, dashed, layer);
                Line(x1, y1, z1, x0, y1, z1, stroke, thickness, dashed, layer);
                Line(x0, y1, z1, x0, y0, z1, stroke, thickness, dashed, layer);

                Line(x0, y0, z0, x0, y0, z1, stroke, thickness, dashed, layer);
                Line(x1, y0, z0, x1, y0, z1, stroke, thickness, dashed, layer);
                Line(x1, y1, z0, x1, y1, z1, stroke, thickness, dashed, layer);
                Line(x0, y1, z0, x0, y1, z1, stroke, thickness, dashed, layer);
            }

            public void ArcXY(double cx, double cy, double cz, double r, double startDeg, double sweepDeg,
                Brush stroke, double thickness = 2.2, bool dashed = false, int layer = 3)
            {
                int segs = Math.Max(14, (int)Math.Ceiling(Math.Abs(sweepDeg) / 9.0));
                double a0 = startDeg * Math.PI / 180.0;
                double px = cx + r * Math.Cos(a0);
                double py = cy + r * Math.Sin(a0);
                for (int i = 1; i <= segs; i++)
                {
                    double a = (startDeg + sweepDeg * i / segs) * Math.PI / 180.0;
                    double nx = cx + r * Math.Cos(a);
                    double ny = cy + r * Math.Sin(a);
                    Line(px, py, cz, nx, ny, cz, stroke, thickness, dashed, layer);
                    px = nx; py = ny;
                }
            }

            public void ArcXZ(double cx, double cy, double cz, double r, double startDeg, double sweepDeg,
                Brush stroke, double thickness = 2.2, bool dashed = false, int layer = 3)
            {
                int segs = Math.Max(14, (int)Math.Ceiling(Math.Abs(sweepDeg) / 9.0));
                double a0 = startDeg * Math.PI / 180.0;
                double px = cx + r * Math.Cos(a0);
                double pz = cz + r * Math.Sin(a0);
                for (int i = 1; i <= segs; i++)
                {
                    double a = (startDeg + sweepDeg * i / segs) * Math.PI / 180.0;
                    double nx = cx + r * Math.Cos(a);
                    double nz = cz + r * Math.Sin(a);
                    Line(px, cy, pz, nx, cy, nz, stroke, thickness, dashed, layer);
                    px = nx; pz = nz;
                }
            }

            public void Dim(double x1, double y1, double z1, double x2, double y2, double z2,
                double ox, double oy, double oz, string text)
            {
                Dims.Add(new Dim3
                {
                    A = new Pt3(x1, y1, z1),
                    B = new Pt3(x2, y2, z2),
                    Offset = new Pt3(ox, oy, oz),
                    Text = text
                });
            }
        }

        /// <summary>经典工程轴测投影：X 向右下，Y 向右上（进深），Z 竖直向上。</summary>
        private static Point ProjectRaw(Pt3 p)
        {
            double u = p.X * 0.88 + p.Y * 0.56;
            double v = p.X * 0.28 - p.Y * 0.42 - p.Z * 0.96;
            return new Point(u, v);
        }

        private static double ClampRatio(double value, double reference, double min, double max)
        {
            if (reference <= 1e-6 || value <= 1e-6) return (min + max) * 0.5;
            double r = value / reference;
            if (r < min) return min;
            if (r > max) return max;
            return r;
        }

        private string _lastRenderKey;

        public void RenderSchematic(SteelStructureParams p)
        {
            if (p == null)
            {
                _canvas.Children.Clear();
                _lastRenderKey = null;
                return;
            }

            double w = _canvas.ActualWidth > 80 ? _canvas.ActualWidth : 440;
            double h = _canvas.ActualHeight > 80 ? _canvas.ActualHeight : 360;
            string plateKey = p.StructureType == ParametricStructureType.SteelPlate
                ? $"|{(int)p.PlateShapeMode}|{(int)p.PlateOrientation}|{(int)p.PlateSurfaceType}|{p.PlateThickness:F1}|{p.PlateBoltEnabled}|{p.PlateBoltRows}x{p.PlateBoltColumns}|{p.PlateBoltDiameter:F1}|{p.PlateWaveHeight:F1}|{p.PlateWaveLength:F1}|{p.PlateWeirNotchWidth:F1}|{p.PlateWeirNotchDepth:F1}|{p.PlateWeirNotchCount}|{p.PlateBottomWidth:F1}|{p.PlateBottomLength:F1}|{(p.PlateContourSerialized ?? string.Empty).GetHashCode()}"
                : string.Empty;
            string mainSpec = p.PrimarySectionDisplayName;
            string linearKey = p.StructureType == ParametricStructureType.LinearSteelMember
                ? $"|{(int)p.SectionAlign}|{(int)p.SectionOrientation}|{(int)p.PlanAlign}"
                : "";
            string stairKey = p.StructureType == ParametricStructureType.StairAssembly
                ? $"|{(int)p.StairLayout}|{p.StairTurnLeft}|{p.StairWellGap:F0}"
                : "";
            string renderKey = $"{(int)p.StructureType}|{p.Span:F1}|{p.Length:F1}|{p.Height:F1}|{p.SubHeight:F1}|{p.BayCount}|{(int)p.BaseType}|{mainSpec}|{p.Material}{plateKey}{linearKey}{stairKey}|{w:F0}x{h:F0}|{FocusOnColumnBase}|{ShowBadge}";
            if (string.Equals(_lastRenderKey, renderKey, StringComparison.Ordinal))
                return;
            _lastRenderKey = renderKey;

            _canvas.Children.Clear();

            var scene = new IsoScene();
            BuildIsoScene(scene, p);

            // 计算全部 3D 几何与尺寸线的投影包围盒
            double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
            double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;

            void IncludePt(Pt3 pt)
            {
                Point q = ProjectRaw(pt);
                if (q.X < minU) minU = q.X;
                if (q.X > maxU) maxU = q.X;
                if (q.Y < minV) minV = q.Y;
                if (q.Y > maxV) maxV = q.Y;
            }

            foreach (var s in scene.Segments)
            {
                IncludePt(s.A);
                IncludePt(s.B);
            }
            foreach (var d in scene.Dims)
            {
                IncludePt(new Pt3(d.A.X + d.Offset.X, d.A.Y + d.Offset.Y, d.A.Z + d.Offset.Z));
                IncludePt(new Pt3(d.B.X + d.Offset.X, d.B.Y + d.Offset.Y, d.B.Z + d.Offset.Z));
            }

            if (double.IsInfinity(minU) || double.IsInfinity(minV))
            {
                minU = -1; maxU = 1; minV = -1; maxV = 1;
            }

            double padL = 48, padR = 48, padT = 38, padB = 42;
            double availW = Math.Max(60, w - padL - padR);
            double availH = Math.Max(60, h - padT - padB);
            double spanU = Math.Max(0.15, maxU - minU);
            double spanV = Math.Max(0.15, maxV - minV);
            double scale = Math.Min(availW / spanU, availH / spanV);

            double midU = (minU + maxU) * 0.5;
            double midV = (minV + maxV) * 0.5;
            double cx = padL + availW * 0.5;
            double cy = padT + availH * 0.5;

            Point ToCanvas(Pt3 pt)
            {
                Point q = ProjectRaw(pt);
                return new Point(cx + (q.X - midU) * scale, cy + (q.Y - midV) * scale);
            }

            // 按层级排序绘制线段（参考线 -> 钢板 -> 次构件 -> 主构件）
            scene.Segments.Sort((a, b) => a.Layer.CompareTo(b.Layer));
            foreach (var seg in scene.Segments)
            {
                Point p1 = ToCanvas(seg.A);
                Point p2 = ToCanvas(seg.B);
                DrawLine(p1.X, p1.Y, p2.X, p2.Y, seg.Stroke, seg.Thickness, seg.Dashed);
            }

            // 绘制三维尺寸标注
            foreach (var d in scene.Dims)
            {
                Pt3 da = new Pt3(d.A.X + d.Offset.X, d.A.Y + d.Offset.Y, d.A.Z + d.Offset.Z);
                Pt3 db = new Pt3(d.B.X + d.Offset.X, d.B.Y + d.Offset.Y, d.B.Z + d.Offset.Z);
                Point a0 = ToCanvas(d.A);
                Point b0 = ToCanvas(d.B);
                Point a1 = ToCanvas(da);
                Point b1 = ToCanvas(db);

                DrawLine(a0.X, a0.Y, a1.X, a1.Y, DimLineBrush, 0.9, dashed: true);
                DrawLine(b0.X, b0.Y, b1.X, b1.Y, DimLineBrush, 0.9, dashed: true);
                DrawLine(a1.X, a1.Y, b1.X, b1.Y, DimLineBrush, 1.3);
                DrawTick(a1, b1);
                DrawTick(b1, a1);
                DrawDimBadge((a1.X + b1.X) * 0.5, (a1.Y + b1.Y) * 0.5, d.Text, w, h);
            }

            // 顶部标题
            string header = FocusOnColumnBase
                ? $"柱脚构造示意 · {ColumnBaseTypeConverter.ToDisplayName(p.BaseType)}"
                : $"轴测示意图 · {p.StructureTypeDisplayName}";
            AddTitleText(10, 7, header);

            // 左下角迷你轴测坐标指示
            DrawIsoTriad(24, h - 22);

            // 右下角截面/材质摘要
            string summary = string.IsNullOrWhiteSpace(mainSpec)
                ? (p.Material ?? "Q355B")
                : $"{mainSpec} · {p.Material ?? "Q355B"}";
            if (ShowBadge)
                DrawBottomRightBadge(w - 10, h - 10, summary);
        }

        private static SkeletonInput CreateSkeletonInput(SteelStructureParams p)
        {
            SectionProfile colSec = SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile beamSec = SectionCatalogService.GetByName(p.BeamSection);
            SectionProfile braceSec = SectionCatalogService.GetByName(p.BraceSection);

            return new SkeletonInput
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
        }

        private static bool TryRenderSkeletonToScene(IsoScene s, SteelStructureParams p)
        {
            if (p == null || !StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(p.StructureType))
                return false;

            StructureSkeleton skeleton = StructureSkeletonBuilder.BuildStructureSkeleton(CreateSkeletonInput(p));
            if (skeleton == null || skeleton.Members == null || skeleton.Members.Count == 0)
                return false;

            SkeletonPoint3 min, max;
            if (!skeleton.GetBounds(out min, out max))
                return false;

            double dx = max.X - min.X;
            double dy = max.Y - min.Y;
            double dz = max.Z - min.Z;
            double maxExtent = Math.Max(1.0, Math.Max(dx, Math.Max(dy, dz)));
            double norm = 2.2 / maxExtent;

            for (int i = 0; i < skeleton.Members.Count; i++)
            {
                SkeletonMember m = skeleton.Members[i];
                if (m == null || !m.Start.IsFinite() || !m.End.IsFinite()) continue;

                double x0 = (m.Start.X - min.X) * norm;
                double y0 = (m.Start.Y - min.Y) * norm;
                double z0 = (m.Start.Z - min.Z) * norm;
                double x1 = (m.End.X - min.X) * norm;
                double y1 = (m.End.Y - min.Y) * norm;
                double z1 = (m.End.Z - min.Z) * norm;

                Brush stroke;
                double centerThick;
                double outlineThick;
                int layer;
                bool dashed = false;
                bool drawOutline = false;

                switch (m.Role)
                {
                    case SkeletonMemberRole.Column:
                    case SkeletonMemberRole.MainBeam:
                    case SkeletonMemberRole.Chord:
                        stroke = SteelMemberBrush;
                        centerThick = 2.2;
                        outlineThick = 1.05;
                        layer = 3;
                        drawOutline = true;
                        break;
                    case SkeletonMemberRole.SecondaryBeam:
                        stroke = SteelBlueSubBrush;
                        centerThick = 1.65;
                        outlineThick = 0.85;
                        layer = 2;
                        drawOutline = true;
                        break;
                    case SkeletonMemberRole.Web:
                        stroke = SteelBlueSubBrush;
                        centerThick = 1.45;
                        outlineThick = 0.8;
                        layer = 2;
                        break;
                    case SkeletonMemberRole.Brace:
                        stroke = SteelSubBrush;
                        centerThick = 1.5;
                        outlineThick = 0.8;
                        layer = 2;
                        break;
                    case SkeletonMemberRole.Rail:
                        stroke = RibBrush;
                        centerThick = 1.3;
                        outlineThick = 0.8;
                        layer = 2;
                        break;
                    case SkeletonMemberRole.Cable:
                        stroke = DimLineBrush;
                        centerThick = 1.25;
                        outlineThick = 0.8;
                        layer = 2;
                        dashed = true;
                        break;
                    default:
                        stroke = PlateBrush;
                        centerThick = 1.4;
                        outlineThick = 0.8;
                        layer = 1;
                        break;
                }

                // 中心线
                s.Line(x0, y0, z0, x1, y1, z1, stroke, centerThick, dashed, layer);

                // 截面双线轮廓
                if (drawOutline && m.SectionHeightMm > 10.0)
                {
                    double halfH = m.SectionHeightMm * 0.5 * norm;
                    if (halfH < 0.012) halfH = 0.012;
                    if (halfH > 0.075) halfH = 0.075;

                    SkeletonPoint3 hDir, wDir;
                    SkeletonPoint3.ComputeMemberFrame(m.Start, m.End, m.UpHint, out hDir, out wDir);
                    double ox = hDir.X * halfH;
                    double oy = hDir.Y * halfH;
                    double oz = hDir.Z * halfH;

                    s.Line(x0 + ox, y0 + oy, z0 + oz, x1 + ox, y1 + oy, z1 + oz, stroke, outlineThick, false, layer);
                    s.Line(x0 - ox, y0 - oy, z0 - oz, x1 - ox, y1 - oy, z1 - oz, stroke, outlineThick, false, layer);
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
                        s.Plate(
                            (a.X - min.X) * norm, (a.Y - min.Y) * norm, (a.Z - min.Z) * norm,
                            (b.X - min.X) * norm, (b.Y - min.Y) * norm, (b.Z - min.Z) * norm,
                            1.4);
                    }
                }
            }

            // 关键整体尺寸标注
            double ndx = dx * norm;
            double ndy = dy * norm;
            double ndz = dz * norm;
            if (ndx > 0.15)
                s.Dim(0, 0, 0, ndx, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
            if (ndz > 0.15)
                s.Dim(0, 0, 0, 0, 0, ndz, -0.30, 0, 0, $"H={p.Height:0}");
            if (ndy > 0.25)
                s.Dim(ndx, 0, 0, ndx, ndy, 0, 0.28, 0, 0, $"L={p.Length:0}");

            return true;
        }

        private void BuildIsoScene(IsoScene s, SteelStructureParams p)
        {
            if (TryRenderSkeletonToScene(s, p))
                return;

            double B = 2.0;
            double H = ClampRatio(p.Height, p.Span, 0.75, 1.85) * 1.45;
            double L = ClampRatio(p.Length, p.Span, 0.45, 1.60) * 1.45;
            double h1 = ClampRatio(p.SubHeight, p.Height > 1 ? p.Height : p.Span, 0.28, 0.75) * H;

            switch (p.StructureType)
            {
                // ==================== 1. 单跨门式刚架 ====================
                case ParametricStructureType.PortalFrame:
                {
                    double depth = 0.22;
                    s.Primary(0, 0, 0, 0, 0, H, 3.2);
                    s.Primary(B, 0, 0, B, 0, H, 3.2);
                    s.Primary(-0.08, 0, H, B + 0.08, 0, H, 3.4);
                    // 翼缘厚度示意（轴测纵深感）
                    s.Sub(0, depth, 0, 0, depth, H, 1.3);
                    s.Sub(B, depth, 0, B, depth, H, 1.3);
                    s.Sub(-0.08, depth, H, B + 0.08, depth, H, 1.3);
                    s.Plate(0, 0, H, 0, depth, H, 1.4);
                    s.Plate(B, 0, H, B, depth, H, 1.4);
                    s.Base(0, depth * 0.5, 0, 0.14);
                    s.Base(B, depth * 0.5, 0, 0.14);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 2. 多跨连续门式刚架 ====================
                case ParametricStructureType.MultiSpanPortalFrame:
                {
                    int bays = Math.Max(2, Math.Min(6, p.BayCount));
                    double totalB = 2.4;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = totalB * i / bays;
                        s.Primary(x, 0, 0, x, 0, H, 2.8);
                        s.Base(x, 0, 0, 0.10);
                        if (i < bays)
                        {
                            double xn = totalB * (i + 1) / bays;
                            s.Sub(x, 0, H - 0.22, x + 0.18, 0, H, 1.6);
                            s.Sub(xn, 0, H - 0.22, xn - 0.18, 0, H, 1.6);
                        }
                    }
                    s.Primary(-0.08, 0, H, totalB + 0.08, 0, H, 3.2);
                    // 后排浅色示意纵向延展
                    double d = 0.7;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = totalB * i / bays;
                        s.Ref(x, d, 0, x, d, H);
                        s.Ref(x, 0, H, x, d, H);
                    }
                    s.Ref(0, d, H, totalB, d, H);
                    s.Dim(0, 0, 0, totalB, 0, 0, 0, -0.35, 0, $"总跨 B={p.Span:0} ({bays}跨)");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 3. 带人字斜撑框架 ====================
                case ParametricStructureType.BracedFrame:
                {
                    s.Primary(0, 0, 0, 0, 0, H, 3.0);
                    s.Primary(B, 0, 0, B, 0, H, 3.0);
                    s.Primary(-0.06, 0, H, B + 0.06, 0, H, 3.0);
                    s.Primary(0, 0, h1, B, 0, h1, 2.6);
                    s.Sub(0, 0, h1, B * 0.5, 0, H, 2.2);
                    s.Sub(B, 0, h1, B * 0.5, 0, H, 2.2);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(B, 0, 0, 0.12);
                    // 纵深参考
                    s.Ref(0, 0.45, 0, 0, 0.45, H);
                    s.Ref(B, 0.45, 0, B, 0.45, H);
                    s.Ref(0, 0, H, 0, 0.45, H);
                    s.Ref(B, 0, H, B, 0.45, H);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, 0, 0, B, 0, h1, 0.30, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 4. 双层管廊支架 ====================
                case ParametricStructureType.DoubleTierFrame:
                {
                    double d = 0.55;
                    s.Primary(0, 0, 0, 0, 0, H, 3.0);
                    s.Primary(B, 0, 0, B, 0, H, 3.0);
                    s.Primary(-0.1, 0, H, B + 0.1, 0, H, 3.0);
                    s.Primary(-0.1, 0, h1, B + 0.1, 0, h1, 2.8);
                    s.Sub(0, 0, h1 - 0.25, 0.24, 0, h1, 1.8);
                    s.Sub(B, 0, h1 - 0.25, B - 0.24, 0, h1, 1.8);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(B, 0, 0, 0.12);
                    // 工艺管道示意线沿 Y 方向穿过两层横梁
                    foreach (double px in new[] { B * 0.25, B * 0.5, B * 0.75 })
                    {
                        s.Ref(px, -0.25, H + 0.10, px, d + 0.25, H + 0.10, dashed: false);
                        s.Ref(px, -0.25, h1 + 0.10, px, d + 0.25, h1 + 0.10, dashed: false);
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, 0, 0, B, 0, h1, 0.32, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 5. 多层空间装置钢框架 ====================
                case ParametricStructureType.MultiBaySpaceFrame:
                {
                    double[] xs = { 0, B };
                    double[] ys = { 0, L };
                    foreach (double x in xs)
                        foreach (double y in ys)
                        {
                            s.Primary(x, y, 0, x, y, H, 2.8);
                            s.Base(x, y, 0, 0.10);
                        }
                    foreach (double z in new[] { h1, H })
                    {
                        s.Primary(0, 0, z, B, 0, z, 2.6);
                        s.Primary(0, L, z, B, L, z, 2.4);
                        s.Primary(0, 0, z, 0, L, z, 2.4);
                        s.Primary(B, 0, z, B, L, z, 2.6);
                        s.Sub(B * 0.5, 0, z, B * 0.5, L, z, 1.6);
                    }
                    // 纵向柱间斜撑
                    s.Sub(B, 0, 0, B, L, h1, 1.9);
                    s.Sub(0, 0, 0, 0, L, h1, 1.6);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, L, 0, B, L, h1, 0.30, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 6. 悬臂三角托架 ====================
                case ParametricStructureType.CantileverBracket:
                {
                    double wallD = 0.6;
                    // 附墙参考面
                    s.Ref(0, -wallD * 0.5, 0, 0, wallD * 0.5, 0);
                    s.Ref(0, -wallD * 0.5, H, 0, wallD * 0.5, H);
                    s.Ref(0, -wallD * 0.5, 0, 0, -wallD * 0.5, H);
                    s.Ref(0, wallD * 0.5, 0, 0, wallD * 0.5, H);
                    // 附墙柱 + 挑梁 + 斜撑
                    s.Primary(0, 0, 0, 0, 0, H, 3.2);
                    s.Primary(0, 0, H - 0.1, B, 0, H - 0.1, 3.0);
                    double braceZ = Math.Max(0.15, H - 0.1 - h1);
                    s.Sub(0, 0, braceZ, B * 0.85, 0, H - 0.1, 2.3);
                    s.Base(0, 0, 0, 0.12);
                    s.Dim(0, 0, H - 0.1, B, 0, H - 0.1, 0, 0, 0.28, $"挑出 L={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, 0, braceZ, B, 0, H - 0.1, 0.26, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 7. 四柱空间检修钢平台 ====================
                case ParametricStructureType.SpacePlatform:
                {
                    double railH = Math.Min(0.55, Math.Max(0.32, H * 0.32));
                    DrawPlatform3D(s, B, L, H, railH, withStair: false);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, L, H, B, L, H + railH, 0.28, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 8. 悬挑走道平台 ====================
                case ParametricStructureType.CantileverWalkway:
                {
                    double len = 2.4;
                    double wWalk = ClampRatio(p.Length, p.Span, 0.28, 0.65) * len;
                    double zDeck = 1.0;
                    double railH = 0.48;
                    // 走道纵梁与铺板框
                    s.Primary(0, 0, zDeck, len, 0, zDeck, 2.8);
                    s.Primary(0, wWalk, zDeck, len, wWalk, zDeck, 2.6);
                    int nBr = 4;
                    for (int i = 0; i < nBr; i++)
                    {
                        double x = len * i / (nBr - 1);
                        // 牛腿与三角斜撑
                        s.Primary(x, 0, zDeck, x, wWalk, zDeck, 2.2);
                        s.Primary(x, wWalk, zDeck, x, wWalk, zDeck - 0.45, 2.2);
                        s.Sub(x, wWalk, zDeck - 0.45, x, 0.08, zDeck, 1.8);
                        // 外侧栏杆立柱
                        s.Sub(x, 0, zDeck, x, 0, zDeck + railH, 1.6);
                    }
                    s.Sub(0, 0, zDeck + railH, len, 0, zDeck + railH, 2.0);
                    s.Sub(0, 0, zDeck + railH * 0.5, len, 0, zDeck + railH * 0.5, 1.4);
                    s.Dim(0, 0, zDeck - 0.45, len, 0, zDeck - 0.45, 0, -0.28, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, zDeck, len, wWalk, zDeck, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, zDeck, 0, 0, zDeck + railH, -0.28, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 9. 双坡屋面钢桁架 ====================
                case ParametricStructureType.RoofTruss:
                {
                    double ridge = Math.Max(0.45, Math.Min(0.95, h1));
                    double zTop = H + ridge;
                    s.Primary(0, 0, 0, 0, 0, H, 3.0);
                    s.Primary(B, 0, 0, B, 0, H, 3.0);
                    s.Primary(0, 0, H, B, 0, H, 2.8);
                    s.Primary(0, 0, H, B * 0.5, 0, zTop, 3.0);
                    s.Primary(B, 0, H, B * 0.5, 0, zTop, 3.0);
                    s.Sub(B * 0.5, 0, H, B * 0.5, 0, zTop, 1.8);
                    s.Sub(B * 0.25, 0, H, B * 0.25, 0, H + ridge * 0.5, 1.6);
                    s.Sub(B * 0.75, 0, H, B * 0.75, 0, H + ridge * 0.5, 1.6);
                    s.Sub(B * 0.25, 0, H + ridge * 0.5, B * 0.5, 0, H, 1.6);
                    s.Sub(B * 0.75, 0, H + ridge * 0.5, B * 0.5, 0, H, 1.6);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(B, 0, 0, 0.12);
                    // 纵深第二榀屋架浅色参考
                    double d = 0.75;
                    s.Ref(0, d, 0, 0, d, H); s.Ref(B, d, 0, B, d, H);
                    s.Ref(0, d, H, B, d, H); s.Ref(0, d, H, B * 0.5, d, zTop); s.Ref(B, d, H, B * 0.5, d, zTop);
                    s.Ref(B * 0.5, 0, zTop, B * 0.5, d, zTop); s.Ref(0, 0, H, 0, d, H); s.Ref(B, 0, H, B, d, H);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, 0, H, B, 0, zTop, 0.30, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 10. 空间管廊桁架桥 ====================
                case ParametricStructureType.PipeBridgeTruss:
                {
                    double len = 2.5;
                    double wid = ClampRatio(p.Length, p.Span, 0.25, 0.55) * len;
                    double th = ClampRatio(p.Height, p.Span, 0.25, 0.55) * len;
                    s.Box(0, 0, 0, len, wid, th, SteelMemberBrush, 2.5, false, 3);
                    int segs = 4;
                    for (int i = 0; i < segs; i++)
                    {
                        double xa = len * i / segs;
                        double xb = len * (i + 1) / segs;
                        if (i > 0)
                        {
                            s.Sub(xa, 0, 0, xa, 0, th, 1.6);
                            s.Sub(xa, wid, 0, xa, wid, th, 1.4);
                            s.Sub(xa, 0, 0, xa, wid, 0, 1.4);
                            s.Sub(xa, 0, th, xa, wid, th, 1.4);
                        }
                        s.Sub(xa, 0, 0, xb, 0, th, 1.6);
                        s.Sub(xa, wid, 0, xb, wid, th, 1.3);
                        s.Sub(xa, 0, th, xb, wid, th, 1.2);
                    }
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.32, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, 0, len, wid, 0, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, th, -0.30, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 11. 储罐连续螺旋盘梯 ====================
                case ParametricStructureType.SpiralStair:
                {
                    double rIn = 0.72;
                    double rOut = 1.08;
                    double hTot = 1.85;
                    double sweepDeg = Math.Min(360.0, Math.Max(90.0, p.SubHeight));
                    // 储罐虚线圆柱
                    s.ArcXY(0, 0, 0, rIn, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.ArcXY(0, 0, hTot, rIn, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.Ref(-rIn, 0, 0, -rIn, 0, hTot);
                    s.Ref(rIn, 0, 0, rIn, 0, hTot);

                    int steps = 14;
                    double railH = 0.34;
                    for (int i = 0; i < steps; i++)
                    {
                        double t0 = (double)i / steps, t1 = (double)(i + 1) / steps;
                        double a0 = (sweepDeg * t0) * Math.PI / 180.0;
                        double a1 = (sweepDeg * t1) * Math.PI / 180.0;
                        double z0 = hTot * t0, z1 = hTot * t1;
                        // 外侧螺旋斜梁与扶手
                        s.Primary(rOut * Math.Cos(a0), rOut * Math.Sin(a0), z0,
                                  rOut * Math.Cos(a1), rOut * Math.Sin(a1), z1, 2.6);
                        s.Sub(rOut * Math.Cos(a0), rOut * Math.Sin(a0), z0 + railH,
                              rOut * Math.Cos(a1), rOut * Math.Sin(a1), z1 + railH, 1.8);
                        if (i % 2 == 0 || i == steps - 1)
                        {
                            s.Sub(rOut * Math.Cos(a0), rOut * Math.Sin(a0), z0,
                                  rOut * Math.Cos(a0), rOut * Math.Sin(a0), z0 + railH, 1.4);
                        }
                        // 踏步板
                        s.Plate(rIn * Math.Cos(a0), rIn * Math.Sin(a0), z0,
                                rOut * Math.Cos(a0), rOut * Math.Sin(a0), z0, 1.8);
                    }
                    s.Dim(-rOut, 0, 0, rOut, 0, 0, 0, -0.45, 0, $"D={p.Span:0} ({p.SubHeight:0}°)");
                    s.Dim(rOut, 0, 0, rOut, 0, hTot, 0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 12. 直跑钢斜梯 ====================
                case ParametricStructureType.StraightStair:
                {
                    double len = 2.0;
                    double wid = ClampRatio(p.Length, p.Span, 0.28, 0.65) * len;
                    double hStair = ClampRatio(p.Height, p.Span, 0.55, 1.25) * 1.4;
                    double railH = 0.42;
                    DrawStairFlight3D(s, 0, 0, 0, len, wid, hStair, railH);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.30, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, 0, len, wid, 0, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(len, 0, 0, len, 0, hStair, 0.28, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 13. 带安全护笼钢直梯 ====================
                case ParametricStructureType.SafetyCagedLadder:
                {
                    double ladW = 0.46;
                    double hLad = 2.2;
                    double cageZ = hLad * 0.38;
                    double rCage = 0.36;
                    // 两侧立管
                    s.Primary(-ladW * 0.5, 0, 0, -ladW * 0.5, 0, hLad, 2.8);
                    s.Primary(ladW * 0.5, 0, 0, ladW * 0.5, 0, hLad, 2.8);
                    // 踏棍
                    for (int i = 1; i <= 8; i++)
                    {
                        double z = hLad * i / 8.8;
                        s.Sub(-ladW * 0.5, 0, z, ladW * 0.5, 0, z, 1.7);
                    }
                    // 护笼圆箍 + 竖条
                    for (int k = 0; k <= 3; k++)
                    {
                        double z = cageZ + (hLad - cageZ) * k / 3.0;
                        s.ArcXY(0, -rCage * 0.65, z, rCage, 170, 200, SteelSubBrush, 1.7, false, 2);
                    }
                    foreach (double deg in new[] { 200.0, 270.0, 340.0 })
                    {
                        double rad = deg * Math.PI / 180.0;
                        double x = rCage * Math.Cos(rad);
                        double y = -rCage * 0.65 + rCage * Math.Sin(rad);
                        s.Sub(x, y, cageZ, x, y, hLad, 1.4);
                    }
                    s.Dim(-ladW * 0.5, 0, 0, ladW * 0.5, 0, 0, 0, -0.45, 0, $"W={p.Span:0}");
                    s.Dim(ladW * 0.5, 0, 0, ladW * 0.5, 0, hLad, 0.36, 0, 0, $"H={p.Height:0}");
                    s.Dim(-ladW * 0.5, 0, 0, -ladW * 0.5, 0, cageZ, -0.34, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 14. 平台连续安全栏杆/扶手 ====================
                case ParametricStructureType.HandrailGuardrail:
                {
                    double len = 2.4;
                    double hRail = 1.05;
                    s.Primary(0, 0, hRail, len, 0, hRail, 2.8);
                    s.Sub(0, 0, hRail * 0.52, len, 0, hRail * 0.52, 2.0);
                    s.Plate(0, 0, 0.08, len, 0, 0.08, 2.4);
                    for (int i = 0; i < 4; i++)
                    {
                        double x = len * i / 3.0;
                        s.Primary(x, 0, 0, x, 0, hRail, 2.4);
                        s.Base(x, 0, 0, 0.08);
                    }
                    s.Ref(-0.15, -0.25, 0, len + 0.15, -0.25, 0);
                    s.Ref(-0.15, 0.35, 0, len + 0.15, 0.35, 0);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.35, 0, $"L={p.Span:0} (间距≤{p.SubHeight:0})");
                    s.Dim(0, 0, 0, 0, 0, hRail, -0.30, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 15. 直线单根型钢（起点真实截面 + 一根轴线） ====================
                case ParametricStructureType.LinearSteelMember:
                {
                    SectionProfile sec = SectionCatalogService.GetByName(p.ColumnSection);
                    double len = FocusOnColumnBase ? 1.5 : 2.5;
                    double dz = Math.Abs(p.EndPointOffsetZ) > 10
                        ? ClampRatio(Math.Abs(p.EndPointOffsetZ), Math.Max(p.Span, 100), 0.18, 0.72) * len * Math.Sign(p.EndPointOffsetZ)
                        : 0.0;
                    double secMax = FocusOnColumnBase ? 0.56 : 0.48;

                    // 起点与终点真实截面轮廓（与三维建模一致：x0=(-tz,0,tx), y0=(0,-1,0)，再按 SectionOrientation 旋转）
                    double axLen = Math.Sqrt(len * len + dz * dz);
                    double tx = len / Math.Max(axLen, 1e-6);
                    double tz = dz / Math.Max(axLen, 1e-6);
                    double u0x = -tz, u0y = 0.0, u0z = tx;
                    double v0x = 0.0, v0y = -1.0, v0z = 0.0;
                    double roll = SectionSolidBuilder.GetOrientationRollRad(p.SectionOrientation);
                    double cosR = Math.Cos(roll), sinR = Math.Sin(roll);
                    double ux = u0x * cosR + v0x * sinR, uy = u0y * cosR + v0y * sinR, uz = u0z * cosR + v0z * sinR;
                    double vx = -u0x * sinR + v0x * cosR, vy = -u0y * sinR + v0y * cosR, vz = -u0z * sinR + v0z * cosR;

                    // 计算基线偏移（平面左/右对齐 + 标高顶/底对齐）
                    double maxCoord = Math.Max(10.0, Math.Max(sec.H, sec.B));
                    double preScale = secMax / maxCoord;
                    bool isFlat = SectionSolidBuilder.IsFlatOrientation(p.SectionOrientation);
                    double effH = (isFlat ? sec.B : sec.H) * preScale;
                    double effB = (isFlat ? sec.H : sec.B) * preScale;
                    double offY = p.PlanAlign == PlanBaselineAlignment.Left ? -effB * 0.5
                        : p.PlanAlign == PlanBaselineAlignment.Right ? effB * 0.5 : 0.0;
                    double offZ = p.SectionAlign == SectionAlignment.Top ? -effH * 0.5
                        : p.SectionAlign == SectionAlignment.Bottom ? effH * 0.5 : 0.0;

                    DrawRealSectionLoop(s, sec, 0, offY, offZ, ux, uy, uz, vx, vy, vz, secMax, 0.0, out double secScale);
                    DrawRealSectionLoop(s, sec, len, offY, dz + offZ, ux, uy, uz, vx, vy, vz, secMax, 0.0, out _);

                    // 绘制基线参考（偏心时高亮原始基线）+ 中心轴线 + 4 条纵向包络棱线
                    s.Ref(0, 0, 0, len, 0, dz);
                    if (Math.Abs(offY) > 1e-4 || Math.Abs(offZ) > 1e-4)
                        s.Ref(0, offY, offZ, len, offY, dz + offZ);
                    double halfH = Math.Max(0.04, sec.H * 0.5 * secScale);
                    double halfB = Math.Max(0.03, sec.B * 0.5 * secScale);
                    foreach (double su in new[] { -halfH, halfH })
                    {
                        foreach (double sv in new[] { -halfB, halfB })
                        {
                            double ox = ux * su + vx * sv;
                            double oy = offY + uy * su + vy * sv;
                            double oz = offZ + uz * su + vz * sv;
                            s.Primary(ox, oy, oz, len + ox, oy, dz + oz, 2.2);
                        }
                    }

                    // 若带底部基础/柱脚，按柱脚类型绘制真实差异化构造
                    if (p.BaseType != ColumnBaseType.None)
                    {
                        DrawColumnBaseIso(s, p, sec, secScale, FocusOnColumnBase);
                    }

                    // 若有标高，画地面参考线
                    if (Math.Abs(p.OriginZ) > 1.0 && !FocusOnColumnBase)
                    {
                        double drop = 0.45;
                        s.Ref(0, 0, 0, 0, 0, -drop);
                        s.Ref(len, 0, dz, len, 0, -drop);
                        s.Ref(-0.15, 0, -drop, len + 0.15, 0, -drop);
                    }

                    string alignTag = p.SectionAlign == SectionAlignment.Top ? " [顶对齐]"
                        : p.SectionAlign == SectionAlignment.Bottom ? " [底对齐]" : "";
                    string oriTag = p.SectionOrientation == SectionPlacementOrientation.Flat90 ? " [平放90°]"
                        : p.SectionOrientation == SectionPlacementOrientation.Vertical180 ? " [侧立180°]"
                        : p.SectionOrientation == SectionPlacementOrientation.Flat270 ? " [平放270°]" : "";
                    string planTag = p.PlanAlign == PlanBaselineAlignment.Left ? " [左对齐]"
                        : p.PlanAlign == PlanBaselineAlignment.Right ? " [右对齐]" : "";
                    string elTag = Math.Abs(p.OriginZ) > 1.0 ? $" EL={p.OriginZ:0}" : "";
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.42, 0, $"L={p.Span:0}{elTag}{alignTag}{oriTag}{planTag}");
                    if (Math.Abs(p.EndPointOffsetZ) > 10)
                        s.Dim(len, 0, 0, len, 0, dz, 0.30, 0, 0, $"ΔZ={p.EndPointOffsetZ:0}");
                    break;
                }

                // ==================== 15.1 型钢立柱（底部真实截面 + 一根竖直轴线 + 差异化柱脚） ====================
                case ParametricStructureType.SteelColumn:
                {
                    SectionProfile sec = SectionCatalogService.GetByName(p.ColumnSection);
                    bool focusBase = FocusOnColumnBase;
                    double secMax = focusBase ? 0.68 : 0.56;
                    double plateThIso = p.BaseType == ColumnBaseType.None ? 0.0 : (focusBase ? 0.09 : 0.07);
                    double ch = focusBase ? 1.45 : 2.75;

                    // 底部与顶部真实截面轮廓（随 RotationRad 旋转）
                    DrawRealSectionLoop(s, sec, 0, 0, plateThIso, 1, 0, 0, 0, 1, 0, secMax, p.RotationRad, out double secScale);
                    DrawRealSectionLoop(s, sec, 0, 0, ch, 1, 0, 0, 0, 1, 0, secMax, p.RotationRad, out _);

                    // 中心轴线 + 4 条竖向包络棱线（随 RotationRad 旋转）
                    s.Ref(0, 0, 0, 0, 0, ch);
                    double halfH = Math.Max(0.04, sec.H * 0.5 * secScale);
                    double halfB = Math.Max(0.03, sec.B * 0.5 * secScale);
                    double cosR = Math.Cos(p.RotationRad), sinR = Math.Sin(p.RotationRad);
                    foreach (double lx in new[] { -halfH, halfH })
                    {
                        foreach (double ly in new[] { -halfB, halfB })
                        {
                            double rx = lx * cosR - ly * sinR;
                            double ry = lx * sinR + ly * cosR;
                            s.Primary(rx, ry, plateThIso, rx, ry, ch, 2.2);
                        }
                    }

                    // 差异化柱脚构造（简易垫板 / 铰接螺栓 / 刚接四面加劲肋 / 靴座 / 混凝土基础墩）
                    if (p.BaseType != ColumnBaseType.None)
                    {
                        DrawColumnBaseIso(s, p, sec, secScale, focusBase);
                    }
                    else
                    {
                        // 无柱脚时画地面十字基准参考线
                        double rRef = secMax * 0.72;
                        s.Ref(-rRef, 0, 0, rRef, 0, 0);
                        s.Ref(0, -rRef, 0, 0, rRef, 0);
                    }

                    string hLabel = Math.Abs(p.OriginZ) > 1.0
                        ? $"H={p.Height:0} (EL={p.OriginZ:0})"
                        : $"H={p.Height:0}";
                    if (!focusBase)
                    {
                        s.Dim(0, 0, 0, 0, 0, ch, -0.58, 0, 0, hLabel);
                    }
                    else
                    {
                        s.Dim(0, 0, 0, 0, 0, ch, -0.82, 0, 0, $"柱 H={p.Height:0}");
                    }
                    break;
                }

                // ==================== 15.2 参数化钢板 ====================
                case ParametricStructureType.SteelPlate:
                {
                    double tIso = Math.Max(0.05, Math.Min(0.14, p.PlateThickness * 0.004));
                    bool isCheckered = p.PlateSurfaceType == SteelPlateSurfaceType.Checkered;
                    bool allowBoltOverlay = true;

                    if (p.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                    {
                        double lIso = 1.80;
                        double hIso = Math.Max(0.55, Math.Min(1.25, lIso * Math.Max(80.0, p.Height) / Math.Max(100.0, p.Span)));
                        double ht = tIso * 0.5;
                        int nc = Math.Max(1, Math.Min(12, p.PlateWeirNotchCount));
                        double realSpan = Math.Max(100.0, p.Span);
                        double realH = Math.Max(80.0, p.Height);
                        double nw = Math.Min(lIso / (nc + 0.4), lIso * Math.Max(40.0, p.PlateWeirNotchWidth) / realSpan);
                        double nd = Math.Min(hIso * 0.68, hIso * Math.Max(20.0, p.PlateWeirNotchDepth) / realH);
                        double pitch = lIso / nc;

                        var topPts = new List<Pt3>();
                        topPts.Add(new Pt3(0, -ht, hIso));
                        for (int i = 0; i < nc; i++)
                        {
                            double cx = (i + 0.5) * pitch;
                            double xL = Math.Max(0.02, cx - nw * 0.5);
                            double xR = Math.Min(lIso - 0.02, cx + nw * 0.5);
                            topPts.Add(new Pt3(xL, -ht, hIso));
                            topPts.Add(new Pt3(cx, -ht, hIso - nd));
                            topPts.Add(new Pt3(xR, -ht, hIso));
                        }
                        topPts.Add(new Pt3(lIso, -ht, hIso));

                        // 前后轮廓与底边、侧边
                        foreach (double yFace in new[] { -ht, ht })
                        {
                            double sw = yFace < 0 ? 2.2 : 1.5;
                            s.Primary(0, yFace, 0, lIso, yFace, 0, sw);
                            s.Primary(0, yFace, 0, 0, yFace, hIso, sw);
                            s.Primary(lIso, yFace, 0, lIso, yFace, hIso, sw);
                            for (int i = 0; i < topPts.Count - 1; i++)
                            {
                                s.Primary(topPts[i].X, yFace, topPts[i].Z, topPts[i + 1].X, yFace, topPts[i + 1].Z, sw);
                            }
                        }
                        // 厚度连线（底角 + 缺口折点）
                        s.Primary(0, -ht, 0, 0, ht, 0, 1.5);
                        s.Primary(lIso, -ht, 0, lIso, ht, 0, 1.5);
                        for (int i = 0; i < topPts.Count; i++)
                        {
                            s.Primary(topPts[i].X, -ht, topPts[i].Z, topPts[i].X, ht, topPts[i].Z, 1.3);
                        }
                        s.Dim(0, 0, 0, lIso, 0, 0, 0, -0.35, 0, $"L={p.Span:0}");
                        s.Dim(lIso, 0, 0, lIso, 0, hIso, 0.30, 0, 0, $"H={p.Height:0}");
                        s.Dim(0, 0, hIso, lIso, 0, hIso, 0, 0, 0.26, $"V缺口×{nc} ({p.PlateWeirNotchWidth:0}×{p.PlateWeirNotchDepth:0})");
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                    {
                        allowBoltOverlay = false;
                        double realL = Math.Max(100.0, p.Span);
                        double realB = Math.Max(100.0, p.Length);
                        double realH = Math.Max(80.0, p.Height);
                        double lIso = 1.75;
                        double bIso = Math.Max(0.48, Math.Min(1.15, lIso * realB / realL));
                        double hIso = Math.Max(0.42, Math.Min(1.00, lIso * realH / realL));
                        double wt = Math.Min(tIso, Math.Min(bIso, hIso) * 0.14);
                        double hy = bIso * 0.5;

                        // 底板 + 前后侧壁 + 左右端板（真实开口水槽形态）
                        s.Box(0, -hy, 0, lIso, bIso, wt, PlateBrush, 1.9);
                        s.Box(0, -hy, wt, lIso, wt, hIso - wt, PlateBrush, 2.2);
                        s.Box(0, hy - wt, wt, lIso, wt, hIso - wt, PlateBrush, 2.0);
                        s.Box(0, -hy + wt, wt, wt, bIso - 2.0 * wt, hIso - wt, PlateBrush, 2.0);
                        s.Box(lIso - wt, -hy + wt, wt, wt, bIso - 2.0 * wt, hIso - wt, PlateBrush, 2.0);

                        s.Dim(0, -hy, 0, lIso, -hy, 0, 0, -0.34, 0, $"L={p.Span:0}");
                        s.Dim(lIso, -hy, 0, lIso, hy, 0, 0.32, 0, 0, $"B={p.Length:0}");
                        s.Dim(lIso, hy, 0, lIso, hy, hIso, 0.32, 0, 0, $"H={p.Height:0}");
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        allowBoltOverlay = false;
                        double tw = Math.Max(200.0, p.Span);
                        double tl = Math.Max(200.0, p.Length);
                        double hh = Math.Max(150.0, p.Height);
                        double bw = Math.Max(60.0, Math.Min(tw - 20.0, p.PlateBottomWidth));
                        double bl = Math.Max(60.0, Math.Min(tl - 20.0, p.PlateBottomLength));

                        double scaleIso = 1.65 / Math.Max(tw, tl);
                        double twIso = tw * scaleIso;
                        double tlIso = tl * scaleIso;
                        double bwIso = Math.Max(0.24, bw * scaleIso);
                        double blIso = Math.Max(0.24, bl * scaleIso);
                        double hIso = Math.Max(0.55, Math.Min(1.25, hh * scaleIso));
                        double rim = Math.Min(tIso, Math.Min(bwIso, blIso) * 0.22);

                        Pt3[] topOut =
                        {
                            new Pt3(-twIso * 0.5, -tlIso * 0.5, hIso),
                            new Pt3(twIso * 0.5, -tlIso * 0.5, hIso),
                            new Pt3(twIso * 0.5, tlIso * 0.5, hIso),
                            new Pt3(-twIso * 0.5, tlIso * 0.5, hIso)
                        };
                        Pt3[] topIn =
                        {
                            new Pt3(-twIso * 0.5 + rim, -tlIso * 0.5 + rim, hIso),
                            new Pt3(twIso * 0.5 - rim, -tlIso * 0.5 + rim, hIso),
                            new Pt3(twIso * 0.5 - rim, tlIso * 0.5 - rim, hIso),
                            new Pt3(-twIso * 0.5 + rim, tlIso * 0.5 - rim, hIso)
                        };
                        Pt3[] botOut =
                        {
                            new Pt3(-bwIso * 0.5, -blIso * 0.5, 0),
                            new Pt3(bwIso * 0.5, -blIso * 0.5, 0),
                            new Pt3(bwIso * 0.5, blIso * 0.5, 0),
                            new Pt3(-bwIso * 0.5, blIso * 0.5, 0)
                        };
                        for (int i = 0; i < 4; i++)
                        {
                            int j = (i + 1) % 4;
                            s.Primary(topOut[i].X, topOut[i].Y, topOut[i].Z, topOut[j].X, topOut[j].Y, topOut[j].Z, 2.3);
                            s.Sub(topIn[i].X, topIn[i].Y, topIn[i].Z, topIn[j].X, topIn[j].Y, topIn[j].Z, 1.3);
                            s.Primary(botOut[i].X, botOut[i].Y, botOut[i].Z, botOut[j].X, botOut[j].Y, botOut[j].Z, 2.0);
                            s.Primary(botOut[i].X, botOut[i].Y, botOut[i].Z, topOut[i].X, topOut[i].Y, topOut[i].Z, 2.1);
                            s.Sub(topOut[i].X, topOut[i].Y, topOut[i].Z, topIn[i].X, topIn[i].Y, topIn[i].Z, 1.1);
                        }
                        s.Dim(-twIso * 0.5, -tlIso * 0.5, hIso, twIso * 0.5, -tlIso * 0.5, hIso, 0, -0.34, 0, $"L={p.Span:0}");
                        s.Dim(twIso * 0.5, -tlIso * 0.5, hIso, twIso * 0.5, tlIso * 0.5, hIso, 0.34, 0, 0, $"B={p.Length:0}");
                        s.Dim(twIso * 0.5, tlIso * 0.5, 0, twIso * 0.5, tlIso * 0.5, hIso, 0.34, 0, 0, $"H={p.Height:0}");
                        s.Dim(-bwIso * 0.5, -blIso * 0.5, 0, bwIso * 0.5, -blIso * 0.5, 0, 0, -0.32, 0, $"底口={bw:0}×{bl:0}");
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
                    {
                        allowBoltOverlay = false;
                        double lIso = 1.75;
                        double hIso = Math.Max(0.55, Math.Min(1.18, lIso * Math.Max(100.0, p.Height) / Math.Max(200.0, p.Span)));
                        double wh = Math.Max(0.0, p.PlateWaveHeight);
                        double wl = Math.Max(20.0, p.PlateWaveLength);
                        bool hasWave = wh > 1.0 && wl > 5.0;
                        int waves = hasWave ? Math.Max(3, Math.Min(10, (int)Math.Round(Math.Max(200.0, p.Span) / wl))) : 1;
                        double ampIso = hasWave ? Math.Max(0.08, Math.Min(0.24, lIso * wh / Math.Max(200.0, p.Span) * 1.4)) : 0.0;
                        double ht = tIso * 0.5;

                        int samples = hasWave ? waves * 4 : 1;
                        var pts = new List<Pt3>(samples + 1);
                        for (int i = 0; i <= samples; i++)
                        {
                            double u = (double)i / samples;
                            double x = u * lIso;
                            double y = hasWave ? Math.Sin(u * waves * 2.0 * Math.PI) * ampIso : 0.0;
                            pts.Add(new Pt3(x, y, 0.0));
                        }
                        for (int i = 0; i < pts.Count - 1; i++)
                        {
                            s.Primary(pts[i].X, pts[i].Y - ht, 0, pts[i + 1].X, pts[i + 1].Y - ht, 0, 2.0);
                            s.Primary(pts[i].X, pts[i].Y - ht, hIso, pts[i + 1].X, pts[i + 1].Y - ht, hIso, 2.3);
                            s.Sub(pts[i].X, pts[i].Y + ht, hIso, pts[i + 1].X, pts[i + 1].Y + ht, hIso, 1.3);
                        }
                        for (int i = 0; i < pts.Count; i++)
                        {
                            if (i == 0 || i == pts.Count - 1 || (hasWave && i % 2 == 1))
                            {
                                double sw = (i == 0 || i == pts.Count - 1) ? 2.1 : 1.25;
                                s.Primary(pts[i].X, pts[i].Y - ht, 0, pts[i].X, pts[i].Y - ht, hIso, sw);
                            }
                        }
                        s.Primary(pts[0].X, pts[0].Y - ht, hIso, pts[0].X, pts[0].Y + ht, hIso, 1.4);
                        s.Primary(pts[pts.Count - 1].X, pts[pts.Count - 1].Y - ht, hIso, pts[pts.Count - 1].X, pts[pts.Count - 1].Y + ht, hIso, 1.4);

                        s.Dim(0, -ampIso, 0, lIso, -ampIso, 0, 0, -0.36, 0, $"L={p.Span:0}");
                        s.Dim(lIso, 0, 0, lIso, 0, hIso, 0.30, 0, 0, $"H={p.Height:0}");
                        if (hasWave)
                            s.Dim(0, 0, hIso, lIso, 0, hIso, 0, 0, 0.24, $"瓦楞 H={wh:0}/λ={wl:0}");
                    }
                    else if (p.PlateOrientation == SteelPlateOrientation.Vertical)
                    {
                        double lIso = 1.65;
                        double hIso = 1.15;
                        double ht = tIso * 0.5;
                        s.Box(0, -ht, 0, lIso, tIso, hIso, PlateBrush, 2.2);
                        if (isCheckered)
                        {
                            for (double xx = 0.2; xx < lIso - 0.1; xx += 0.35)
                                s.Sub(xx, -ht, 0.12, xx + 0.18, -ht, hIso - 0.12);
                        }
                        s.Dim(0, 0, 0, lIso, 0, 0, 0, -0.35, 0, $"L={p.Span:0}");
                        s.Dim(lIso, 0, 0, lIso, 0, hIso, 0.30, 0, 0, $"H={p.Height:0}");
                    }
                    else if (p.PlateShapeMode == SteelPlateShapeMode.Polygon)
                    {
                        double[] px = { -0.8, 0.5, 0.9, 0.2, -0.7 };
                        double[] py = { -0.6, -0.6, 0.2, 0.7, 0.5 };
                        for (int i = 0; i < px.Length; i++)
                        {
                            int j = (i + 1) % px.Length;
                            s.Primary(px[i], py[i], 0, px[j], py[j], 0, 2.0);
                            s.Primary(px[i], py[i], tIso, px[j], py[j], tIso, 2.4);
                            s.Primary(px[i], py[i], 0, px[i], py[i], tIso, 1.8);
                        }
                        s.Dim(-0.8, -0.6, 0, 0.9, -0.6, 0, 0, -0.30, 0, $"异形板 t={p.PlateThickness:0}");
                    }
                    else
                    {
                        double hx = 0.95;
                        double hy = 0.65;
                        s.Box(-hx, -hy, 0, hx * 2.0, hy * 2.0, tIso, PlateBrush, 2.2);
                        if (isCheckered)
                        {
                            for (double xx = -hx + 0.2; xx < hx - 0.2; xx += 0.35)
                                s.Sub(xx, -hy + 0.15, tIso, xx + 0.22, hy - 0.15, tIso);
                        }
                        s.Dim(-hx, -hy, 0, hx, -hy, 0, 0, -0.32, 0, $"L={p.Span:0}");
                        s.Dim(hx, -hy, 0, hx, hy, 0, 0.32, 0, 0, $"B={p.Length:0}");
                    }

                    if (p.PlateBoltEnabled && allowBoltOverlay)
                    {
                        int rows = Math.Max(1, Math.Min(20, p.PlateBoltRows));
                        int cols = Math.Max(1, Math.Min(20, p.PlateBoltColumns));
                        double boltR = 0.032 + Math.Min(0.03, Math.Max(8.0, p.PlateBoltDiameter) * 0.0012);
                        bool vertical = p.PlateOrientation == SteelPlateOrientation.Vertical;

                        Action<double, double, double, bool> boltMarker = (cx, cb, cw, isVertical) =>
                        {
                            for (int k = 0; k < 6; k++)
                            {
                                double a1 = k * Math.PI / 3.0;
                                double a2 = (k + 1) * Math.PI / 3.0;
                                if (isVertical)
                                {
                                    s.Primary(cx + boltR * Math.Cos(a1), cb, cw + boltR * Math.Sin(a1),
                                              cx + boltR * Math.Cos(a2), cb, cw + boltR * Math.Sin(a2), 1.5);
                                }
                                else
                                {
                                    s.Primary(cx + boltR * Math.Cos(a1), cb + boltR * Math.Sin(a1), cw,
                                              cx + boltR * Math.Cos(a2), cb + boltR * Math.Sin(a2), cw, 1.5);
                                }
                            }
                        };

                        double x0, x1, b0, b1;
                        if (vertical)
                        {
                            x0 = 0.20; x1 = 1.65 - 0.20;
                            b0 = 0.20; b1 = 1.15 - 0.20;
                        }
                        else if (p.PlateShapeMode == SteelPlateShapeMode.Polygon)
                        {
                            x0 = -0.62; x1 = 0.70;
                            b0 = -0.45; b1 = 0.50;
                        }
                        else
                        {
                            x0 = -0.68; x1 = 0.68;
                            b0 = -0.46; b1 = 0.46;
                        }

                        for (int i = 0; i < cols; i++)
                        {
                            double cx = cols == 1 ? (x0 + x1) * 0.5 : x0 + (x1 - x0) * i / (cols - 1);
                            for (int j = 0; j < rows; j++)
                            {
                                double cb = rows == 1 ? (b0 + b1) * 0.5 : b0 + (b1 - b0) * j / (rows - 1);
                                if (vertical) boltMarker(cx, -tIso * 0.5 - 0.006, cb, true);
                                else boltMarker(cx, cb, tIso + 0.006, false);
                            }
                        }
                    }
                    break;
                }

                // ==================== 15.2 管道支吊架（5 大主体 × 生根形式 × 配套管卡） ====================
                case ParametricStructureType.PipeCantileverSupport:
                case ParametricStructureType.PipeTriangularSupport:
                case ParametricStructureType.PipeLFrameSupport:
                case ParametricStructureType.PipeTFrameSupport:
                case ParametricStructureType.PipePortalSupport:
                case ParametricStructureType.PipeSingleRodHanger:
                case ParametricStructureType.PipeDoubleRodHanger:
                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                {
                    DrawPipeSupportIso(s, p);
                    break;
                }

                // ==================== 16. 弧形单根型钢（起终点真实截面 + 完整包络弧线） ====================
                case ParametricStructureType.ArcSteelMember:
                {
                    SectionProfile sec = SectionCatalogService.GetByName(p.ColumnSection);
                    double r = 1.15;
                    double sweep = Math.Min(360.0, Math.Max(20.0, p.SubHeight));
                    double dz = Math.Abs(p.EndPointOffsetZ) > 10 ? 0.55 * Math.Sign(p.EndPointOffsetZ) : 0;
                    double aEnd = sweep * Math.PI / 180.0;
                    // 起点与终点真实截面轮廓
                    DrawRealSectionLoop(s, sec, r, 0, 0, 1, 0, 0, 0, 0, 1, 0.34, 0.0, out double secScale);
                    if (sweep < 359.0 || Math.Abs(dz) > 1e-3)
                    {
                        DrawRealSectionLoop(s, sec, r * Math.Cos(aEnd), r * Math.Sin(aEnd), dz,
                            Math.Cos(aEnd), Math.Sin(aEnd), 0, 0, 0, 1, 0.34, 0.0, out _);
                    }
                    double halfR = Math.Max(0.04, sec.H * 0.5 * secScale);
                    double halfZ = Math.Max(0.03, sec.B * 0.5 * secScale);
                    int segs = 32;
                    for (int i = 0; i < segs; i++)
                    {
                        double t0 = (double)i / segs, t1 = (double)(i + 1) / segs;
                        double a0 = sweep * t0 * Math.PI / 180.0;
                        double a1 = sweep * t1 * Math.PI / 180.0;
                        double c0 = Math.Cos(a0), s0 = Math.Sin(a0);
                        double c1 = Math.Cos(a1), s1 = Math.Sin(a1);
                        double z0 = dz * t0, z1 = dz * t1;
                        s.Ref(r * c0, r * s0, z0, r * c1, r * s1, z1);
                        foreach (double dr in new[] { -halfR, halfR })
                        {
                            foreach (double dzOff in new[] { -halfZ, halfZ })
                            {
                                double rr = r + dr;
                                s.Primary(rr * c0, rr * s0, z0 + dzOff, rr * c1, rr * s1, z1 + dzOff, 2.0);
                            }
                        }
                    }
                    s.Ref(0, 0, 0, r, 0, 0);
                    s.Ref(0, 0, 0, r * Math.Cos(aEnd), r * Math.Sin(aEnd), 0);
                    s.Dim(0, 0, 0, r, 0, 0, 0, -0.32, 0, $"R={p.Span:0} · {p.SubHeight:0}°");
                    break;
                }

                // ==================== 17. 螺旋单根型钢（起终点真实截面 + 完整包络螺旋线） ====================
                case ParametricStructureType.SpiralSteelMember:
                {
                    SectionProfile sec = SectionCatalogService.GetByName(p.ColumnSection);
                    double r = 0.85;
                    double hHelix = 2.0;
                    double turns = Math.Max(0.25, Math.Min(4.5, p.SubHeight));
                    double aEnd = turns * 2 * Math.PI;
                    // 起点与终点真实截面轮廓
                    DrawRealSectionLoop(s, sec, r, 0, 0, 1, 0, 0, 0, 0, 1, 0.28, 0.0, out double secScale);
                    DrawRealSectionLoop(s, sec, r * Math.Cos(aEnd), r * Math.Sin(aEnd), hHelix,
                        Math.Cos(aEnd), Math.Sin(aEnd), 0, 0, 0, 1, 0.28, 0.0, out _);
                    double halfR = Math.Max(0.03, sec.H * 0.5 * secScale);
                    int segs = 72;
                    for (int i = 0; i < segs; i++)
                    {
                        double t0 = (double)i / segs, t1 = (double)(i + 1) / segs;
                        double a0 = turns * 2 * Math.PI * t0;
                        double a1 = turns * 2 * Math.PI * t1;
                        double c0 = Math.Cos(a0), s0 = Math.Sin(a0);
                        double c1 = Math.Cos(a1), s1 = Math.Sin(a1);
                        double z0 = hHelix * t0, z1 = hHelix * t1;
                        s.Ref(r * c0, r * s0, z0, r * c1, r * s1, z1);
                        s.Primary((r + halfR) * c0, (r + halfR) * s0, z0, (r + halfR) * c1, (r + halfR) * s1, z1, 2.1);
                        s.Primary((r - halfR) * c0, (r - halfR) * s0, z0, (r - halfR) * c1, (r - halfR) * s1, z1, 1.8);
                    }
                    s.Ref(0, 0, 0, 0, 0, hHelix);
                    s.ArcXY(0, 0, 0, r, 0, 360, RefLineBrush, 1.0, true, 0);
                    s.Dim(0, 0, 0, r, 0, 0, 0, -0.32, 0, $"R={p.Length:0} ({p.SubHeight:0.#}圈)");
                    s.Dim(r, 0, 0, r, 0, hHelix, 0.30, 0, 0, $"H={p.Span:0}");
                    break;
                }

                // ==================== 18. 卧式容器鞍式钢支座 ====================
                case ParametricStructureType.VesselSupport:
                {
                    double r = 0.72;
                    double wSad = 0.65;
                    double cz = 1.15;
                    double wrap = Math.Min(150.0, Math.Max(90.0, p.SubHeight));
                    double aStart = 270.0 - wrap * 0.5;
                    // 容器筒体虚线轮廓
                    s.ArcXZ(0, -0.35, cz, r, 0, 360, RefLineBrush, 1.1, true, 0);
                    s.ArcXZ(0, wSad + 0.35, cz, r, 0, 360, RefLineBrush, 1.1, true, 0);
                    s.Ref(-r, -0.35, cz, -r, wSad + 0.35, cz);
                    s.Ref(r, -0.35, cz, r, wSad + 0.35, cz);
                    // 弧形鞍板与腹板/底板
                    s.ArcXZ(0, 0, cz, r, aStart, wrap, SteelMemberBrush, 2.8, false, 3);
                    s.ArcXZ(0, wSad, cz, r, aStart, wrap, SteelMemberBrush, 2.4, false, 3);
                    double aL = aStart * Math.PI / 180.0, aR = (aStart + wrap) * Math.PI / 180.0;
                    double xL = r * Math.Cos(aL), zL = cz + r * Math.Sin(aL);
                    double xR = r * Math.Cos(aR), zR = cz + r * Math.Sin(aR);
                    s.Primary(xL, 0, zL, xL, wSad, zL, 2.4);
                    s.Primary(xR, 0, zR, xR, wSad, zR, 2.4);
                    s.Box(xL - 0.12, 0, 0, (xR - xL) + 0.24, wSad, 0.08, PlateBrush, 2.0, false, 1);
                    s.Primary(xL, wSad * 0.5, 0.08, xL, wSad * 0.5, zL, 2.4);
                    s.Primary(xR, wSad * 0.5, 0.08, xR, wSad * 0.5, zR, 2.4);
                    s.Sub(0, 0, 0.08, 0, 0, cz - r, 1.8);
                    s.Sub(0, wSad, 0.08, 0, wSad, cz - r, 1.8);
                    s.Dim(-r, 0, 0, r, 0, 0, 0, -0.35, 0, $"DN={p.Span:0}");
                    s.Dim(xR + 0.12, 0, 0, xR + 0.12, wSad, 0, 0.28, 0, 0, $"B={p.Length:0}");
                    s.Dim(-r, 0, 0, -r, 0, cz, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 19. 塔器环形检修平台 ====================
                case ParametricStructureType.TowerCircularPlatform:
                {
                    double rIn = 0.65;
                    double rOut = 1.15;
                    double zDeck = 1.05;
                    double railH = 0.42;
                    double sweep = Math.Min(360.0, Math.Max(90.0, p.SubHeight));
                    // 塔壁圆柱
                    s.ArcXY(0, 0, 0, rIn, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.ArcXY(0, 0, zDeck + 0.6, rIn, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.Ref(-rIn, 0, 0, -rIn, 0, zDeck + 0.6);
                    s.Ref(rIn, 0, 0, rIn, 0, zDeck + 0.6);
                    // 内外环梁与扶手
                    s.Primary(0, 0, 0, 0, 0, 0, 0); // noop
                    s.ArcXY(0, 0, zDeck, rIn, 0, sweep, SteelMemberBrush, 2.2, false, 3);
                    s.ArcXY(0, 0, zDeck, rOut, 0, sweep, SteelMemberBrush, 2.8, false, 3);
                    s.ArcXY(0, 0, zDeck + railH, rOut, 0, sweep, SteelSubBrush, 1.8, false, 2);
                    int bCnt = 6;
                    for (int i = 0; i <= bCnt; i++)
                    {
                        double a = (sweep * i / bCnt) * Math.PI / 180.0;
                        double xi = rIn * Math.Cos(a), yi = rIn * Math.Sin(a);
                        double xo = rOut * Math.Cos(a), yo = rOut * Math.Sin(a);
                        s.Primary(xi, yi, zDeck, xo, yo, zDeck, 2.2);
                        s.Sub(xi, yi, zDeck - 0.55, xo * 0.88, yo * 0.88, zDeck, 1.6);
                        s.Sub(xo, yo, zDeck, xo, yo, zDeck + railH, 1.5);
                    }
                    s.Dim(-rIn, 0, 0, rIn, 0, 0, 0, -0.45, 0, $"DN={p.Span:0} ({p.SubHeight:0}°)");
                    s.Dim(rIn, 0, zDeck, rOut, 0, zDeck, 0, -0.35, 0, $"W={p.Length:0}");
                    break;
                }

                // ==================== 20. 立式塔器/容器钢裙座 ====================
                case ParametricStructureType.VerticalVesselSkirt:
                {
                    double rSk = 0.68;
                    double rRing = 0.86;
                    double hSk = 1.75;
                    s.ArcXY(0, 0, 0, rRing, 0, 360, PlateBrush, 2.4, false, 1);
                    s.ArcXY(0, 0, 0, rSk, 0, 360, SteelMemberBrush, 2.4, false, 3);
                    s.ArcXY(0, 0, hSk, rSk, 0, 360, SteelMemberBrush, 2.6, false, 3);
                    s.Primary(-rSk, 0, 0, -rSk, 0, hSk, 2.6);
                    s.Primary(rSk, 0, 0, rSk, 0, hSk, 2.6);
                    int ribs = Math.Max(8, Math.Min(16, p.BayCount));
                    for (int i = 0; i < ribs; i++)
                    {
                        double a = 2.0 * Math.PI * i / ribs;
                        s.Sub(rSk * Math.Cos(a), rSk * Math.Sin(a), 0.34,
                              rRing * Math.Cos(a), rRing * Math.Sin(a), 0, 1.5);
                    }
                    // 检查孔
                    s.ArcXZ(0, -rSk, hSk * 0.48, 0.20, 0, 360, SteelSubBrush, 2.0, false, 2);
                    s.Dim(-rSk, 0, 0, rSk, 0, 0, 0, -0.42, 0, $"DN={p.Span:0} ({ribs}筋)");
                    s.Dim(rRing, 0, 0, rRing, 0, hSk, 0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 21. 化工管道加劲管托/支座 ====================
                case ParametricStructureType.PipeShoeSupport:
                {
                    double rP = 0.42;
                    double len = 1.45;
                    double bw = 0.78;
                    double cz = 1.05;
                    // 工艺管道圆柱
                    s.ArcXZ(0, -0.3, cz, rP, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.ArcXZ(0, len + 0.3, cz, rP, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.Ref(-rP, -0.3, cz, -rP, len + 0.3, cz);
                    s.Ref(rP, -0.3, cz, rP, len + 0.3, cz);
                    // 底板 + 腹板 + 加劲肋 + 双管卡
                    s.Box(-bw * 0.5, 0, 0, bw, len, 0.08, PlateBrush, 2.0, false, 1);
                    s.Primary(0, 0, 0.08, 0, 0, cz - rP, 2.6);
                    s.Primary(0, len, 0.08, 0, len, cz - rP, 2.4);
                    s.Primary(0, 0, cz - rP, 0, len, cz - rP, 2.6);
                    foreach (double ry in new[] { len * 0.25, len * 0.75 })
                    {
                        s.Sub(-bw * 0.42, ry, 0.08, 0, ry, cz - rP, 1.8);
                        s.Sub(bw * 0.42, ry, 0.08, 0, ry, cz - rP, 1.8);
                        s.ArcXZ(0, ry, cz, rP + 0.05, 0, 360, SteelSubBrush, 1.9, false, 2);
                    }
                    s.Dim(-bw * 0.5, 0, 0, bw * 0.5, 0, 0, 0, -0.35, 0, $"B={p.SubHeight:0} (DN{p.Span:0})");
                    s.Dim(bw * 0.5, 0, 0, bw * 0.5, len, 0, 0.28, 0, 0, $"L={p.Length:0}");
                    s.Dim(-bw * 0.5, 0, 0, -bw * 0.5, 0, cz, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 22. 储罐拱顶环形安全栏杆 ====================
                case ParametricStructureType.TankRoofHandrail:
                {
                    double rT = 1.15;
                    double hR = 0.55;
                    double sweep = Math.Min(360.0, Math.Max(90.0, p.SubHeight));
                    s.ArcXY(0, 0, 0, rT, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.ArcXY(0, 0, hR, rT, 0, sweep, SteelMemberBrush, 2.6, false, 3);
                    s.ArcXY(0, 0, hR * 0.5, rT, 0, sweep, SteelSubBrush, 1.7, false, 2);
                    int posts = 8;
                    for (int i = 0; i <= posts; i++)
                    {
                        double a = (sweep * i / posts) * Math.PI / 180.0;
                        double x = rT * Math.Cos(a), y = rT * Math.Sin(a);
                        s.Primary(x, y, 0, x, y, hR, 2.0);
                    }
                    s.Dim(-rT, 0, 0, rT, 0, 0, 0, -0.40, 0, $"D={p.Span:0} ({p.SubHeight:0}°)");
                    s.Dim(rT, 0, 0, rT, 0, hR, 0.30, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 23. 变电站A字型龙门构架 ====================
                case ParametricStructureType.SubstationGantryFrame:
                {
                    double span = 2.3;
                    double spread = 0.72;
                    double hBeam = 1.65;
                    double hRod = 0.45;
                    // 左右 A 字柱
                    foreach (double x in new[] { 0.0, span })
                    {
                        s.Primary(x, 0, 0, x, spread * 0.5, hBeam, 2.8);
                        s.Primary(x, spread, 0, x, spread * 0.5, hBeam, 2.8);
                        s.Base(x, 0, 0, 0.10);
                        s.Base(x, spread, 0, 0.10);
                        for (int k = 1; k <= 3; k++)
                        {
                            double t = k / 4.0;
                            s.Sub(x, spread * 0.5 * t, hBeam * t, x, spread * (1.0 - 0.5 * t), hBeam * t, 1.4);
                        }
                        // 柱顶避雷针
                        s.Sub(x, spread * 0.5, hBeam, x, spread * 0.5, hBeam + hRod, 2.0);
                    }
                    // 顶部格构横梁
                    s.Box(0, spread * 0.5 - 0.12, hBeam - 0.18, span, 0.24, 0.22, SteelSubBrush, 1.8, false, 2);
                    s.Dim(0, 0, 0, span, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(span, 0, 0, span, spread, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hBeam, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 24. 电力电缆沟多层支架 ====================
                case ParametricStructureType.CableTrenchSupport:
                {
                    int tiers = Math.Max(2, Math.Min(6, p.BayCount));
                    double len = 2.2;
                    double armW = 0.62;
                    double hCol = 1.55;
                    int posts = 4;
                    for (int i = 0; i < posts; i++)
                    {
                        double x = len * i / (posts - 1);
                        s.Primary(x, 0, 0, x, 0, hCol, 2.6);
                        for (int t = 0; t < tiers; t++)
                        {
                            double z = 0.25 + (hCol - 0.40) * t / Math.Max(1, tiers - 1);
                            s.Sub(x, 0, z, x, -armW, z, 2.0);
                        }
                    }
                    // 纵向接地扁钢与托盘示意
                    s.Plate(0, 0, 0.08, len, 0, 0.08, 2.2);
                    s.Ref(0, -armW, 0.25, len, -armW, 0.25);
                    s.Dim(0, 0, 0, len, 0, 0, 0, 0.35, 0, $"L={p.Span:0} ({tiers}层)");
                    s.Dim(0, 0, hCol, 0, -armW, hCol, -0.25, 0, 0, $"W={p.Length:0}");
                    s.Dim(len, 0, 0, len, 0, hCol, 0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 25. 冶金厂房重型吊车梁系统 ====================
                case ParametricStructureType.CraneRunwayGirder:
                {
                    double len = 2.5;
                    double gh = 0.68;
                    double brakeW = 0.55;
                    // 吊车梁腹板/上下翼缘
                    s.Primary(0, 0, 0, len, 0, 0, 3.0);
                    s.Primary(0, 0, gh, len, 0, gh, 3.0);
                    s.Primary(0, 0, 0, 0, 0, gh, 2.6);
                    s.Primary(len, 0, 0, len, 0, gh, 2.6);
                    // 钢轨
                    s.Sub(0, 0, gh + 0.08, len, 0, gh + 0.08, 2.2);
                    // 加劲肋
                    for (int i = 1; i <= 4; i++)
                    {
                        double x = len * i / 5.0;
                        s.Sub(x, 0, 0, x, 0, gh, 1.6);
                    }
                    // 制动走道板与边梁
                    s.Plate(0, 0, gh, 0, brakeW, gh, 2.0);
                    s.Plate(len, 0, gh, len, brakeW, gh, 2.0);
                    s.Sub(0, brakeW, gh, len, brakeW, gh, 2.2);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.35, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, gh, len, brakeW, gh, 0.28, 0, 0, $"B={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, gh, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 61. 变电站独立避雷针塔 ====================
                case ParametricStructureType.SubstationLightningMast:
                {
                    double halfB = 0.65;
                    double halfT = 0.20;
                    double hTower = 1.65;
                    double hRod = 0.65;
                    double[] bx = { -halfB, halfB, halfB, -halfB };
                    double[] by = { -halfB, -halfB, halfB, halfB };
                    double[] tx = { -halfT, halfT, halfT, -halfT };
                    double[] ty = { -halfT, -halfT, halfT, halfT };
                    for (int i = 0; i < 4; i++)
                    {
                        s.Primary(bx[i], by[i], 0, tx[i], ty[i], hTower, 2.8);
                        s.Base(bx[i], by[i], 0, 0.10);
                    }
                    int tiers = Math.Max(4, Math.Min(8, p.BayCount));
                    for (int t = 1; t <= tiers; t++)
                    {
                        double r = (double)t / tiers;
                        double w = halfB + (halfT - halfB) * r;
                        double z = hTower * r;
                        s.BlueSub(-w, -w, z, w, -w, z, 1.3);
                        s.BlueSub(w, -w, z, w, w, z, 1.3);
                        s.BlueSub(w, w, z, -w, w, z, 1.3);
                        s.BlueSub(-w, w, z, -w, -w, z, 1.3);
                    }
                    s.Primary(0, 0, hTower, 0, 0, hTower + hRod, 2.4);
                    s.Dim(-halfB, -halfB, 0, halfB, -halfB, 0, 0, -0.30, 0, $"B={p.Span:0}");
                    s.Dim(-halfB, -halfB, 0, -halfT, -halfT, hTower, -0.34, 0, 0, $"H={p.Height:0}");
                    s.Dim(0, 0, hTower, 0, 0, hTower + hRod, 0.30, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 62. 变电站一次设备支架 ====================
                case ParametricStructureType.SubstationEquipmentSupport:
                {
                    double w = 1.45;
                    double hCol = 1.35;
                    s.Primary(0, 0, 0, 0, 0, hCol, 3.0);
                    s.Primary(w, 0, 0, w, 0, hCol, 3.0);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(w, 0, 0, 0.12);
                    s.Primary(-0.20, 0, hCol, w + 0.20, 0, hCol, 3.2);
                    s.BlueSub(0, 0, hCol * 0.52, w, 0, hCol * 0.52, 1.8);
                    s.BlueSub(0, 0, 0.05, w, 0, hCol * 0.52, 1.5);
                    s.BlueSub(w, 0, 0.05, 0, 0, hCol * 0.52, 1.5);
                    s.BlueSub(0, -0.22, hCol + 0.04, 0, 0.22, hCol + 0.04, 2.2);
                    s.BlueSub(w, -0.22, hCol + 0.04, w, 0.22, hCol + 0.04, 2.2);
                    s.Dim(0, 0, 0, w, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, hCol, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 63. 变电站管母线支撑架 ====================
                case ParametricStructureType.SubstationBusbarBridge:
                {
                    double len = 2.4;
                    double w = 1.05;
                    double hBeam = 1.35;
                    int frames = 3;
                    for (int i = 0; i < frames; i++)
                    {
                        double x = len * i / (frames - 1);
                        s.Primary(x, -w * 0.5, 0, x, -w * 0.44, hBeam, 2.6);
                        s.Primary(x, w * 0.5, 0, x, w * 0.44, hBeam, 2.6);
                        s.Primary(x, -w * 0.55, hBeam, x, w * 0.55, hBeam, 2.8);
                        foreach (double py in new[] { -w * 0.30, 0.0, w * 0.30 })
                            s.BlueSub(x, py, hBeam, x, py, hBeam + 0.26, 2.0);
                    }
                    foreach (double py in new[] { -w * 0.30, 0.0, w * 0.30 })
                        s.BlueSub(0, py, hBeam + 0.28, len, py, hBeam + 0.28, 1.4);
                    s.Dim(0, -w * 0.5, 0, len, -w * 0.5, 0, 0, -0.32, 0, $"L={p.Span:0}");
                    s.Dim(len, -w * 0.5, 0, len, w * 0.5, 0, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, -w * 0.5, 0, 0, -w * 0.44, hBeam, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 64. 主变防火墙钢骨架 ====================
                case ParametricStructureType.SubstationTransformerFirewallFrame:
                {
                    double len = 2.5;
                    double hWall = 1.55;
                    int bays = Math.Max(2, Math.Min(6, p.BayCount));
                    double pitch = len / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * pitch;
                        s.Primary(x, 0, 0, x, 0, hWall, 2.8);
                        s.Base(x, 0, 0, 0.10);
                    }
                    for (int t = 1; t <= 4; t++)
                    {
                        double z = hWall * t / 4.0;
                        s.BlueSub(0, 0, z, len, 0, z, t == 4 ? 2.6 : 1.7);
                    }
                    s.BlueSub(0, 0, 0, pitch, 0, hWall, 1.4);
                    s.BlueSub(pitch, 0, 0, 0, 0, hWall, 1.4);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.34, 0, $"L={p.Span:0} ({bays}跨)");
                    s.Dim(0, 0, 0, 0, 0, hWall, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 65. GIS室检修钢平台 ====================
                case ParametricStructureType.SubstationGISPlatform:
                {
                    double len = 2.4;
                    double w = 0.85;
                    double hDeck = 1.15;
                    double hRail = hDeck + 0.45;
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = len * i / bays;
                        s.Primary(x, 0, 0, x, 0, hDeck, 2.6);
                        s.Primary(x, w, 0, x, w, hDeck, 2.6);
                        s.Primary(x, 0, hDeck, x, w, hDeck, 2.4);
                        s.BlueSub(x, 0, hDeck, x, 0, hRail, 1.6);
                        s.BlueSub(x, w, hDeck, x, w, hRail, 1.6);
                    }
                    s.Primary(0, 0, hDeck, len, 0, hDeck, 2.8);
                    s.Primary(0, w, hDeck, len, w, hDeck, 2.8);
                    s.BlueSub(0, 0, hRail, len, 0, hRail, 1.8);
                    s.BlueSub(0, w, hRail, len, w, hRail, 1.8);
                    s.BlueSub(-0.08, w * 0.35, 0, -0.08, w * 0.35, hRail, 1.6);
                    s.BlueSub(-0.08, w * 0.65, 0, -0.08, w * 0.65, hRail, 1.6);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.30, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, 0, len, w, 0, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hDeck, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 66. 主变门型出线构架 ====================
                case ParametricStructureType.SubstationTransformerGantry:
                {
                    double span = 2.4;
                    double cw = 0.22;
                    double hBeam = 1.45;
                    double hPeak = 0.45;
                    foreach (double cx in new[] { 0.0, span })
                    {
                        s.Primary(cx - cw, -cw, 0, cx - cw, -cw, hBeam + 0.28, 2.2);
                        s.Primary(cx + cw, -cw, 0, cx + cw, -cw, hBeam + 0.28, 2.2);
                        s.Primary(cx + cw, cw, 0, cx + cw, cw, hBeam + 0.28, 2.2);
                        s.Primary(cx - cw, cw, 0, cx - cw, cw, hBeam + 0.28, 2.2);
                        s.BlueSub(cx, 0, hBeam + 0.28, cx, 0, hBeam + 0.28 + hPeak, 2.0);
                    }
                    s.Primary(0, -cw, hBeam, span, -cw, hBeam, 2.4);
                    s.Primary(0, cw, hBeam, span, cw, hBeam, 2.4);
                    s.Primary(0, -cw, hBeam + 0.28, span, -cw, hBeam + 0.28, 2.4);
                    s.Primary(0, cw, hBeam + 0.28, span, cw, hBeam + 0.28, 2.4);
                    foreach (double px in new[] { span * 0.25, span * 0.5, span * 0.75 })
                        s.BlueSub(px, -cw - 0.16, hBeam, px, cw + 0.16, hBeam, 1.8);
                    s.Dim(0, -cw, 0, span, -cw, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(0, -cw, 0, 0, -cw, hBeam, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 67. 电容器组钢构架 ====================
                case ParametricStructureType.SubstationCapacitorRack:
                {
                    double len = 2.0;
                    double w = 0.95;
                    double hRack = 1.45;
                    int tiers = Math.Max(2, Math.Min(4, p.BayCount));
                    foreach (double x in new[] { 0.0, len * 0.5, len })
                    {
                        s.Primary(x, 0, 0, x, 0, hRack, 2.6);
                        s.Primary(x, w, 0, x, w, hRack, 2.6);
                    }
                    for (int t = 0; t < tiers; t++)
                    {
                        double z = 0.45 + (hRack - 0.45) * t / Math.Max(1, tiers - 1);
                        s.BlueSub(0, 0, z, len, 0, z, 2.0);
                        s.BlueSub(0, w, z, len, w, z, 2.0);
                        s.BlueSub(0, 0, z, 0, w, z, 1.8);
                        s.BlueSub(len, 0, z, len, w, z, 1.8);
                    }
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.30, 0, $"L={p.Span:0} ({tiers}层)");
                    s.Dim(len, 0, 0, len, w, 0, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hRack, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 68. 变电站架空电缆桥架柱 ====================
                case ParametricStructureType.SubstationCableBridge:
                {
                    double len = 2.4;
                    double halfW = 0.45;
                    double hTop = 1.45;
                    int tiers = Math.Max(1, Math.Min(3, p.BayCount));
                    for (int i = 0; i < 3; i++)
                    {
                        double x = len * i / 2.0;
                        s.Primary(x, 0, 0, x, 0, hTop, 2.8);
                        s.Base(x, 0, 0, 0.10);
                        for (int t = 0; t < tiers; t++)
                        {
                            double z = hTop - t * 0.24;
                            s.BlueSub(x, -halfW, z, x, halfW, z, 2.0);
                        }
                    }
                    for (int t = 0; t < tiers; t++)
                    {
                        double z = hTop - t * 0.24;
                        s.BlueSub(0, -halfW, z, len, -halfW, z, 1.6);
                        s.BlueSub(0, halfW, z, len, halfW, z, 1.6);
                    }
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.30, 0, $"L={p.Span:0}");
                    s.Dim(len, -halfW, hTop, len, halfW, hTop, 0.28, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hTop, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 69. 山墙抗风柱框架 ====================
                case ParametricStructureType.GableEndWindColumnFrame:
                {
                    double ridge = H + Math.Min(0.65, Math.Max(0.25, h1));
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    s.Primary(0, 0, 0, 0, 0, H, 3.0);
                    s.Primary(B, 0, 0, B, 0, H, 3.0);
                    s.Primary(0, 0, H, B / 2.0, 0, ridge, 2.8);
                    s.Primary(B / 2.0, 0, ridge, B, 0, H, 2.8);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(B, 0, 0, 0.12);
                    for (int i = 1; i < bays; i++)
                    {
                        double x = B * i / bays;
                        double zTop = H + (ridge - H) * (1.0 - Math.Abs(x - B / 2.0) / (B / 2.0));
                        s.BlueSub(x, 0, 0, x, 0, zTop, 2.4);
                        s.Base(x, 0, 0, 0.09);
                    }
                    for (int k = 1; k <= 2; k++)
                    {
                        double z = H * k / 3.0;
                        s.Sub(0, 0, z, B, 0, z, 1.4);
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B / 2.0, 0, H, B / 2.0, 0, ridge, 0.25, 0, 0, $"f={p.SubHeight:0}");
                    break;
                }

                // ==================== 70. 厂房钢夹层楼盖框架 ====================
                case ParametricStructureType.MezzanineCompositeFrame:
                {
                    int bays = Math.Max(2, Math.Min(4, p.BayCount));
                    for (int i = 0; i <= bays; i++)
                    {
                        double y = L * i / bays;
                        s.Primary(0, y, 0, 0, y, H, 2.8);
                        s.Primary(B, y, 0, B, y, H, 2.8);
                        s.Primary(0, y, H, B, y, H, 2.4);
                        s.Base(0, y, 0, 0.10);
                        s.Base(B, y, 0, 0.10);
                    }
                    s.Primary(0, 0, H, 0, L, H, 2.2);
                    s.Primary(B, 0, H, B, L, H, 2.2);
                    for (int j = 1; j <= 2; j++)
                    {
                        double x = B * j / 3.0;
                        s.BlueSub(x, 0, H, x, L, H, 1.5);
                    }
                    s.Sub(0, 0, 0, 0, L / bays, H, 1.5);
                    s.Sub(0, L / bays, 0, 0, 0, H, 1.5);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.32, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 71. 跨线过桥双侧钢梯 ====================
                case ParametricStructureType.CrossoverStairBridge:
                {
                    double len = 2.6;
                    double w = 0.72;
                    double hTop = 1.25;
                    double railH = 0.38;
                    double run = 0.65;
                    double x1 = run, x2 = len - run;
                    s.Primary(x1, 0, 0, x1, 0, hTop, 2.6);
                    s.Primary(x1, w, 0, x1, w, hTop, 2.6);
                    s.Primary(x2, 0, 0, x2, 0, hTop, 2.6);
                    s.Primary(x2, w, 0, x2, w, hTop, 2.6);
                    s.Primary(x1, 0, hTop, x2, 0, hTop, 2.4);
                    s.Primary(x1, w, hTop, x2, w, hTop, 2.4);
                    // 左右斜梯段
                    s.BlueSub(0, 0, 0, x1, 0, hTop, 2.2);
                    s.BlueSub(0, w, 0, x1, w, hTop, 2.2);
                    s.BlueSub(len, 0, 0, x2, 0, hTop, 2.2);
                    s.BlueSub(len, w, 0, x2, w, hTop, 2.2);
                    // 平台与斜梯扶手
                    s.Sub(x1, 0, hTop + railH, x2, 0, hTop + railH, 1.4);
                    s.Sub(x1, w, hTop + railH, x2, w, hTop + railH, 1.4);
                    s.Sub(0, 0, railH, x1, 0, hTop + railH, 1.3);
                    s.Sub(len, 0, railH, x2, 0, hTop + railH, 1.3);
                    s.Dim(x1, 0, 0, x2, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(x1, 0, 0, x1, 0, hTop, -0.28, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 72. 设备高空悬挑检修平台 ====================
                case ParametricStructureType.CantileverInspectionPlatform:
                {
                    double outB = 1.45;
                    double w = 1.30;
                    double hTop = 1.40;
                    double hBrace = 0.72;
                    double railH = 0.38;
                    s.Primary(0, 0, 0, 0, 0, hTop + railH, 3.0);
                    s.Primary(0, w, 0, 0, w, hTop + railH, 3.0);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(0, w, 0, 0.12);
                    s.Primary(0, 0, hTop, outB, 0, hTop, 2.5);
                    s.Primary(0, w, hTop, outB, w, hTop, 2.5);
                    s.Primary(outB, 0, hTop, outB, w, hTop, 2.2);
                    s.BlueSub(0, 0, hBrace, outB * 0.85, 0, hTop, 2.2);
                    s.BlueSub(0, w, hBrace, outB * 0.85, w, hTop, 2.2);
                    s.Sub(0, 0, hTop + railH, outB, 0, hTop + railH, 1.4);
                    s.Sub(outB, 0, hTop + railH, outB, w, hTop + railH, 1.4);
                    s.Sub(outB, w, hTop + railH, 0, w, hTop + railH, 1.4);
                    s.Dim(0, 0, hTop, outB, 0, hTop, 0, -0.30, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, hTop, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 73. 换热器抽芯钢框架 ====================
                case ParametricStructureType.HeatExchangerRackFrame:
                {
                    int tiers = Math.Max(2, Math.Min(3, p.BayCount));
                    for (int i = 0; i <= 2; i++)
                    {
                        double y = L * i / 2.0;
                        s.Primary(0, y, 0, 0, y, H, 2.8);
                        s.Primary(B, y, 0, B, y, H, 2.8);
                        s.Base(0, y, 0, 0.10);
                        s.Base(B, y, 0, 0.10);
                        for (int t = 1; t <= tiers; t++)
                        {
                            double z = H * t / tiers;
                            s.Primary(0, y, z, B, y, z, 2.2);
                        }
                    }
                    // 顶部检修电动葫芦挑梁
                    s.BlueSub(B / 2.0, 0, H, B / 2.0, L + 0.45, H, 2.6);
                    s.Sub(0, 0, 0, 0, L / 2.0, H / tiers, 1.5);
                    s.Sub(0, L / 2.0, 0, 0, 0, H / tiers, 1.5);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 74. 化工格构火炬塔架 ====================
                case ParametricStructureType.FlareStackGuyedTower:
                {
                    double bBot = 1.25;
                    double bTop = 0.65;
                    double hTower = 2.40;
                    int segs = 5;
                    for (int i = 0; i < segs; i++)
                    {
                        double t0 = (double)i / segs;
                        double t1 = (double)(i + 1) / segs;
                        double z0 = hTower * t0, z1 = hTower * t1;
                        double s0 = bBot + (bTop - bBot) * t0;
                        double s1 = bBot + (bTop - bBot) * t1;
                        double o0 = (bBot - s0) / 2.0, o1 = (bBot - s1) / 2.0;
                        double[,] c0 = { { o0, o0 }, { o0 + s0, o0 }, { o0 + s0, o0 + s0 }, { o0, o0 + s0 } };
                        double[,] c1 = { { o1, o1 }, { o1 + s1, o1 }, { o1 + s1, o1 + s1 }, { o1, o1 + s1 } };
                        for (int k = 0; k < 4; k++)
                        {
                            int k2 = (k + 1) % 4;
                            s.Primary(c0[k, 0], c0[k, 1], z0, c1[k, 0], c1[k, 1], z1, 2.5);
                            s.Sub(c1[k, 0], c1[k, 1], z1, c1[k2, 0], c1[k2, 1], z1, 1.5);
                            s.Sub(c0[k, 0], c0[k, 1], z0, c1[k2, 0], c1[k2, 1], z1, 1.2);
                        }
                    }
                    // 中心火炬筒体示意
                    s.BlueSub(bBot / 2.0, bBot / 2.0, 0, bBot / 2.0, bBot / 2.0, hTower + 0.25, 2.4);
                    s.Dim(0, 0, 0, bBot, 0, 0, 0, -0.30, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, hTower, -0.35, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 75. 皮带机通廊钢桁架 ====================
                case ParametricStructureType.ConveyorGalleryTruss:
                {
                    double len = 2.6;
                    double w = 0.78;
                    double hLeg = 0.72;
                    double hTruss = 0.65;
                    int segs = 5;
                    // 两端支腿
                    s.Primary(0, 0, 0, 0, 0, hLeg, 2.6);
                    s.Primary(0, w, 0, 0, w, hLeg, 2.6);
                    s.Primary(len, 0, 0, len, 0, hLeg, 2.6);
                    s.Primary(len, w, 0, len, w, hLeg, 2.6);
                    // 空间桁架上下弦与腹杆
                    foreach (double y in new[] { 0.0, w })
                    {
                        s.Primary(0, y, hLeg, len, y, hLeg, 2.3);
                        s.Primary(0, y, hLeg + hTruss, len, y, hLeg + hTruss, 2.3);
                        for (int i = 0; i < segs; i++)
                        {
                            double x0 = len * i / segs;
                            double x1 = len * (i + 1) / segs;
                            s.Sub(x0, y, hLeg, x0, y, hLeg + hTruss, 1.4);
                            s.Sub(x0, y, hLeg, x1, y, hLeg + hTruss, 1.4);
                        }
                        s.Sub(len, y, hLeg, len, y, hLeg + hTruss, 1.4);
                    }
                    s.BlueSub(0, 0, hLeg + hTruss, 0, w, hLeg + hTruss, 1.8);
                    s.BlueSub(len, 0, hLeg + hTruss, len, w, hLeg + hTruss, 1.8);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.32, 0, $"L={p.Span:0}");
                    s.Dim(0, 0, hLeg, 0, 0, hLeg + hTruss, -0.30, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 76. 柱面网壳拱形屋盖 ====================
                case ParametricStructureType.SpaceBarrelVaultTruss:
                {
                    double rise = 0.62;
                    int segs = 6;
                    int bays = 4;
                    double hEave = 0.72;
                    for (int j = 0; j <= bays; j++)
                    {
                        double y = L * j / bays;
                        s.Primary(0, y, 0, 0, y, hEave, 2.2);
                        s.Primary(B, y, 0, B, y, hEave, 2.2);
                        for (int i = 0; i < segs; i++)
                        {
                            double t0 = (double)i / segs;
                            double t1 = (double)(i + 1) / segs;
                            double x0 = B * t0, x1 = B * t1;
                            double z0 = hEave + rise * Math.Sin(Math.PI * t0);
                            double z1 = hEave + rise * Math.Sin(Math.PI * t1);
                            s.BlueSub(x0, y, z0, x1, y, z1, 2.0);
                        }
                    }
                    for (int i = 0; i <= segs; i++)
                    {
                        double t = (double)i / segs;
                        double x = B * t;
                        double z = hEave + rise * Math.Sin(Math.PI * t);
                        s.Sub(x, 0, z, x, L, z, 1.3);
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(B / 2.0, 0, hEave, B / 2.0, 0, hEave + rise, 0.25, 0, 0, $"f={p.SubHeight:0}");
                    break;
                }

                // ==================== 77. 变电站配电区成套构架组合 ====================
                case ParametricStructureType.SubstationSwitchyardAssembly:
                {
                    double len = 2.6;
                    double depth = 1.65;
                    double hG = 1.45;
                    double hBus = 0.72;
                    int bays = Math.Max(1, Math.Min(3, p.BayCount));
                    foreach (double yRow in new[] { 0.0, depth })
                    {
                        for (int i = 0; i <= bays; i++)
                        {
                            double x = len * i / bays;
                            s.Primary(x, yRow - 0.14, 0, x, yRow, hG, 2.5);
                            s.Primary(x, yRow + 0.14, 0, x, yRow, hG, 2.5);
                        }
                        s.Primary(0, yRow, hG, len, yRow, hG, 2.6);
                    }
                    // 中央母线支撑架与跨线
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = len * i / bays;
                        s.BlueSub(x, depth * 0.5, 0, x, depth * 0.5, hBus, 2.0);
                        s.Sub(x, 0, hG * 0.86, x, depth, hG * 0.86, 1.3);
                    }
                    s.BlueSub(0, depth * 0.5, hBus, len, depth * 0.5, hBus, 1.8);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.32, 0, $"W={p.Span:0}");
                    s.Dim(len, 0, 0, len, depth, 0, 0.32, 0, 0, $"D={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hG, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 78. 装置管廊+走道+梯道成套组合 ====================
                case ParametricStructureType.IndustrialCorridorAssembly:
                {
                    double len = 2.6;
                    double w = 0.95;
                    double hTop = 1.45;
                    double hWalk = 0.75;
                    int bays = Math.Max(2, Math.Min(4, p.BayCount));
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = len * i / bays;
                        s.Primary(x, 0, 0, x, 0, hTop, 2.4);
                        s.Primary(x, w, 0, x, w, hTop, 2.4);
                        s.Primary(x, 0, hTop, x, w, hTop, 2.0);
                        s.Primary(x, 0, hWalk, x, w, hWalk, 2.0);
                        // 走道悬挑托架
                        s.BlueSub(x, 0, hWalk, x, -0.32, hWalk, 1.8);
                    }
                    s.Primary(0, 0, hTop, len, 0, hTop, 2.0);
                    s.Primary(0, w, hTop, len, w, hTop, 2.0);
                    s.BlueSub(0, -0.32, hWalk, len, -0.32, hWalk, 1.8);
                    s.BlueSub(0, -0.32, hWalk + 0.25, len, -0.32, hWalk + 0.25, 1.3);
                    // 端部斜梯
                    s.BlueSub(0, -0.32, hWalk, -0.45, -0.32, 0, 2.0);
                    s.Dim(0, 0, 0, len, 0, 0, 0, -0.35, 0, $"L={p.Span:0}");
                    s.Dim(len, 0, 0, len, w, 0, 0.30, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, hTop, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 26. 冶金厂房柱间交叉支撑 ====================
                case ParametricStructureType.CrossBracingFrame:
                {
                    double zCorbel = h1;
                    s.Primary(0, 0, 0, 0, 0, H, 3.2);
                    s.Primary(B, 0, 0, B, 0, H, 3.2);
                    s.Primary(0, 0, H, B, 0, H, 2.6);
                    s.Primary(0, 0, zCorbel, B, 0, zCorbel, 2.6);
                    // 下柱交叉支撑
                    s.Sub(0, 0, 0, B, 0, zCorbel, 2.1);
                    s.Sub(B, 0, 0, 0, 0, zCorbel, 2.1);
                    // 上柱交叉支撑
                    s.Sub(0, 0, zCorbel, B, 0, H, 1.8);
                    s.Sub(B, 0, zCorbel, 0, 0, H, 1.8);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(B, 0, 0, 0.12);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"柱距 L={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    s.Dim(B, 0, 0, B, 0, zCorbel, 0.30, 0, 0, $"h1={p.SubHeight:0}");
                    break;
                }

                // ==================== 27. 钢平台成套（区域组合） ====================
                case ParametricStructureType.PlatformAssembly:
                {
                    double railH = Math.Min(0.50, Math.Max(0.30, H * 0.30));
                    DrawPlatform3D(s, B, L, H, railH, withStair: true);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.32, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 28. 厂房柱列（区域组合） ====================
                case ParametricStructureType.ColumnRowAssembly:
                {
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    double totalL = 2.6;
                    double zCrane = H * 0.68;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = totalL * i / bays;
                        s.Primary(x, 0, 0, x, 0, H, 2.8);
                        s.Base(x, 0, 0, 0.10);
                    }
                    // 顶系杆与吊车梁
                    s.Primary(0, 0, H, totalL, 0, H, 2.4);
                    s.Primary(0, 0.14, zCrane, totalL, 0.14, zCrane, 2.8);
                    // 中跨交叉支撑
                    int mid = bays / 2;
                    double xa = totalL * mid / bays, xb = totalL * (mid + 1) / bays;
                    s.Sub(xa, 0, 0, xb, 0, zCrane, 2.0);
                    s.Sub(xb, 0, 0, xa, 0, zCrane, 2.0);
                    s.Sub(xa, 0, zCrane, xb, 0, H, 1.7);
                    s.Sub(xb, 0, zCrane, xa, 0, H, 1.7);
                    s.Dim(0, 0, 0, totalL, 0, 0, 0, -0.35, 0, $"柱距×{bays}跨");
                    s.Dim(0, 0, 0, 0, 0, H, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 29. 管廊成套区段（区域组合） ====================
                case ParametricStructureType.PipeRackAssembly:
                {
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    double totalY = 2.2;
                    double wRack = 1.35;
                    for (int i = 0; i <= bays; i++)
                    {
                        double y = totalY * i / bays;
                        s.Primary(0, y, 0, 0, y, H, 2.6);
                        s.Primary(wRack, y, 0, wRack, y, H, 2.6);
                        s.Primary(-0.08, y, H, wRack + 0.08, y, H, 2.6);
                        s.Primary(-0.08, y, h1, wRack + 0.08, y, h1, 2.4);
                        s.Base(0, y, 0, 0.08);
                        s.Base(wRack, y, 0, 0.08);
                    }
                    // 纵向系杆
                    s.Sub(0, 0, H, 0, totalY, H, 1.8);
                    s.Sub(wRack, 0, H, wRack, totalY, H, 1.8);
                    s.Sub(0, 0, h1, 0, totalY, h1, 1.6);
                    s.Sub(wRack, 0, h1, wRack, totalY, h1, 1.6);
                    // 纵向支撑
                    s.Sub(wRack, 0, 0, wRack, totalY / bays, h1, 1.8);
                    s.Dim(0, 0, 0, wRack, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(wRack, 0, 0, wRack, totalY, 0, 0.30, 0, 0, $"L×{bays}跨");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 30. 楼梯成套（区域组合，支持单跑/中间平台/U形双跑/L形双跑） ====================
                case ParametricStructureType.StairAssembly:
                {
                    double railH = 0.36;
                    if (p.StairLayout == StairLayoutMode.SingleFlightMidLanding)
                    {
                        double run1 = 1.05, wid = 0.65, midH = 0.72, totH = 1.44, platL = 0.68;
                        DrawStairFlight3D(s, 0, 0, 0, run1, wid, midH, railH);
                        // 中间休息平台
                        s.Primary(run1, 0, midH, run1 + platL, 0, midH, 2.4);
                        s.Primary(run1, wid, midH, run1 + platL, wid, midH, 2.4);
                        s.Primary(run1, 0, midH, run1, wid, midH, 2.2);
                        s.Primary(run1 + platL, 0, midH, run1 + platL, wid, midH, 2.2);
                        s.Primary(run1, 0, 0, run1, 0, midH, 2.2);
                        s.Primary(run1, wid, 0, run1, wid, midH, 2.2);
                        s.Primary(run1 + platL, 0, 0, run1 + platL, 0, midH, 2.2);
                        s.Primary(run1 + platL, wid, 0, run1 + platL, wid, midH, 2.2);
                        s.Sub(run1, 0, midH + railH, run1 + platL, 0, midH + railH, 1.6);
                        s.Sub(run1, wid, midH + railH, run1 + platL, wid, midH + railH, 1.6);
                        // 同向第二跑
                        DrawStairFlight3D(s, run1 + platL, 0, midH, run1, wid, midH, railH);
                        s.Dim(0, 0, 0, run1 * 2 + platL, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                        s.Dim(run1 * 2 + platL, 0, 0, run1 * 2 + platL, wid, 0, 0.30, 0, 0, $"W={p.Length:0}");
                        s.Dim(run1 * 2 + platL, wid, 0, run1 * 2 + platL, wid, totH, 0.30, 0, 0, $"H={p.Height:0}");
                    }
                    else if (p.StairLayout == StairLayoutMode.DoubleFlightParallel)
                    {
                        double run1 = 1.45, wid = 0.62, gap = 0.22, midH = 0.72, totH = 1.44, platL = 0.72;
                        double totW = wid * 2.0 + gap;
                        double sign = p.StairTurnLeft ? -1.0 : 1.0;
                        double y1a = 0, y1b = wid;
                        double y2a = p.StairTurnLeft ? -(gap + wid) : (wid + gap);
                        double y2b = y2a + wid;
                        double yMin = Math.Min(y1a, y2a), yMax = Math.Max(y1b, y2b);
                        // 第一跑（+X 上升至 midH）
                        DrawStairFlight3D(s, 0, y1a, 0, run1, wid, midH, railH);
                        // 中间转向休息平台（X: run1 -> run1+platL, Y: yMin -> yMax）
                        s.Primary(run1, yMin, midH, run1 + platL, yMin, midH, 2.4);
                        s.Primary(run1, yMax, midH, run1 + platL, yMax, midH, 2.4);
                        s.Primary(run1, yMin, midH, run1, yMax, midH, 2.4);
                        s.Primary(run1 + platL, yMin, midH, run1 + platL, yMax, midH, 2.4);
                        s.Primary(run1, yMin, 0, run1, yMin, midH, 2.2);
                        s.Primary(run1, yMax, 0, run1, yMax, midH, 2.2);
                        s.Primary(run1 + platL, yMin, 0, run1 + platL, yMin, midH, 2.2);
                        s.Primary(run1 + platL, yMax, 0, run1 + platL, yMax, midH, 2.2);
                        s.Sub(run1, yMin, midH + railH, run1 + platL, yMin, midH + railH, 1.6);
                        s.Sub(run1, yMax, midH + railH, run1 + platL, yMax, midH + railH, 1.6);
                        s.Sub(run1 + platL, yMin, midH + railH, run1 + platL, yMax, midH + railH, 1.6);
                        // 第二跑（180°折返，沿 -X 从 run1 上升至 0）
                        s.Primary(run1, y2a, midH, 0, y2a, totH, 2.6);
                        s.Primary(run1, y2b, midH, 0, y2b, totH, 2.6);
                        s.Primary(0, y2a, totH, 0, y2b, totH, 2.2);
                        for (int k = 1; k <= 5; k++)
                        {
                            double t = k / 6.0;
                            double xk = run1 * (1.0 - t), zk = midH + midH * t;
                            s.Sub(xk, y2a, zk, xk, y2b, zk, 1.2);
                        }
                        s.Sub(run1, y2a, midH + railH, 0, y2a, totH + railH, 1.7);
                        s.Sub(run1, y2b, midH + railH, 0, y2b, totH + railH, 1.7);
                        s.Sub(0, y2a, totH, 0, y2a, totH + railH, 1.4);
                        s.Sub(0, y2b, totH, 0, y2b, totH + railH, 1.4);
                        s.Dim(0, yMin, 0, run1 + platL, yMin, 0, 0, -0.34 * sign, 0, $"L={p.Span:0}");
                        s.Dim(run1 + platL, yMin, 0, run1 + platL, yMax, 0, 0.30, 0, 0, $"2W+g={p.Length:0}");
                        s.Dim(0, y2b, 0, 0, y2b, totH, -0.30, 0, 0, $"H={p.Height:0}");
                    }
                    else if (p.StairLayout == StairLayoutMode.DoubleFlightLTurn)
                    {
                        double run1 = 1.25, wid = 0.62, platS = 0.72, midH = 0.72, totH = 1.44;
                        double dir = p.StairTurnLeft ? -1.0 : 1.0;
                        // 第一跑沿 +X
                        DrawStairFlight3D(s, 0, 0, 0, run1, wid, midH, railH);
                        // 转角平台
                        double py0 = p.StairTurnLeft ? (wid - platS) : 0.0;
                        double py1 = py0 + platS;
                        s.Primary(run1, py0, midH, run1 + platS, py0, midH, 2.4);
                        s.Primary(run1, py1, midH, run1 + platS, py1, midH, 2.4);
                        s.Primary(run1, py0, midH, run1, py1, midH, 2.4);
                        s.Primary(run1 + platS, py0, midH, run1 + platS, py1, midH, 2.4);
                        s.Primary(run1, py0, 0, run1, py0, midH, 2.2);
                        s.Primary(run1, py1, 0, run1, py1, midH, 2.2);
                        s.Primary(run1 + platS, py0, 0, run1 + platS, py0, midH, 2.2);
                        s.Primary(run1 + platS, py1, 0, run1 + platS, py1, midH, 2.2);
                        // 第二跑沿 +Y 或 -Y（90°转角）
                        double yStart = p.StairTurnLeft ? py0 : py1;
                        double yEnd = yStart + dir * run1;
                        double x2a = run1, x2b = run1 + wid;
                        s.Primary(x2a, yStart, midH, x2a, yEnd, totH, 2.6);
                        s.Primary(x2b, yStart, midH, x2b, yEnd, totH, 2.6);
                        s.Primary(x2a, yEnd, totH, x2b, yEnd, totH, 2.2);
                        for (int k = 1; k <= 5; k++)
                        {
                            double t = k / 6.0;
                            double yk = yStart + dir * run1 * t, zk = midH + midH * t;
                            s.Sub(x2a, yk, zk, x2b, yk, zk, 1.2);
                        }
                        s.Sub(x2a, yStart, midH + railH, x2a, yEnd, totH + railH, 1.7);
                        s.Sub(x2b, yStart, midH + railH, x2b, yEnd, totH + railH, 1.7);
                        s.Sub(x2a, yEnd, totH, x2a, yEnd, totH + railH, 1.4);
                        s.Sub(x2b, yEnd, totH, x2b, yEnd, totH + railH, 1.4);
                        s.Dim(0, 0, 0, run1 + platS, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                        s.Dim(x2b, yEnd, 0, x2b, yEnd, totH, 0.30, 0, 0, $"H={p.Height:0}");
                    }
                    else
                    {
                        double len = 1.9;
                        double wid = 0.72;
                        double hSt = 1.35;
                        double platL = 0.72;
                        DrawStairFlight3D(s, 0, 0, 0, len, wid, hSt, 0.40);
                        // 顶部休息平台 + 平台栏杆
                        s.Primary(len, 0, hSt, len + platL, 0, hSt, 2.6);
                        s.Primary(len, wid, hSt, len + platL, wid, hSt, 2.6);
                        s.Primary(len + platL, 0, hSt, len + platL, wid, hSt, 2.6);
                        s.Primary(len + platL, 0, 0, len + platL, 0, hSt, 2.4);
                        s.Primary(len + platL, wid, 0, len + platL, wid, hSt, 2.4);
                        s.Sub(len, 0, hSt + 0.40, len + platL, 0, hSt + 0.40, 1.8);
                        s.Sub(len + platL, 0, hSt + 0.40, len + platL, wid, hSt + 0.40, 1.8);
                        s.Sub(len, wid, hSt + 0.40, len + platL, wid, hSt + 0.40, 1.8);
                        s.Sub(len + platL, 0, hSt, len + platL, 0, hSt + 0.40, 1.5);
                        s.Sub(len + platL, wid, hSt, len + platL, wid, hSt + 0.40, 1.5);
                        s.Dim(0, 0, 0, len + platL, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                        s.Dim(len + platL, 0, 0, len + platL, wid, 0, 0.30, 0, 0, $"W={p.Length:0}");
                        s.Dim(len + platL, wid, 0, len + platL, wid, hSt, 0.30, 0, 0, $"H={p.Height:0}");
                    }
                    break;
                }

                // ==================== 31. 轻钢厂房成套（区域组合） ====================
                case ParametricStructureType.PortalHallAssembly:
                {
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    double hallW = 1.65;
                    double hallL = 2.35;
                    double eaveH = 1.15;
                    double ridgeZ = eaveH + 0.42;
                    for (int i = 0; i <= bays; i++)
                    {
                        double y = hallL * i / bays;
                        s.Primary(0, y, 0, 0, y, eaveH, 2.4);
                        s.Primary(hallW, y, 0, hallW, y, eaveH, 2.4);
                        s.Primary(0, y, eaveH, hallW * 0.5, y, ridgeZ, 2.4);
                        s.Primary(hallW, y, eaveH, hallW * 0.5, y, ridgeZ, 2.4);
                        s.Base(0, y, 0, 0.07);
                        s.Base(hallW, y, 0, 0.07);
                    }
                    s.Sub(0, 0, eaveH, 0, hallL, eaveH, 1.5);
                    s.Sub(hallW, 0, eaveH, hallW, hallL, eaveH, 1.5);
                    s.Sub(hallW * 0.5, 0, ridgeZ, hallW * 0.5, hallL, ridgeZ, 1.5);
                    s.Sub(hallW, 0, 0, hallW, hallL / bays, eaveH, 1.5);
                    s.Sub(hallW, hallL / bays, 0, hallW, 0, eaveH, 1.5);
                    s.Dim(0, 0, 0, hallW, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(hallW, 0, 0, hallW, hallL, 0, 0.30, 0, 0, $"L={p.Length:0} ({bays}跨)");
                    s.Dim(0, 0, 0, 0, 0, eaveH, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 32. 连廊通廊成套（区域组合） ====================
                case ParametricStructureType.WalkwayBridgeAssembly:
                {
                    int bays = Math.Max(2, Math.Min(4, p.BayCount));
                    double totX = 2.55;
                    double w = 0.72;
                    double dH = 1.20;
                    double rH = 0.38;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = totX * i / bays;
                        s.Primary(x, 0, 0, x, 0, dH, 2.4);
                        s.Primary(x, w, 0, x, w, dH, 2.4);
                        s.Primary(x, 0, dH, x, w, dH, 2.2);
                        s.Base(x, 0, 0, 0.07);
                        s.Base(x, w, 0, 0.07);
                    }
                    s.Primary(0, 0, dH, totX, 0, dH, 2.6);
                    s.Primary(0, w, dH, totX, w, dH, 2.6);
                    s.Sub(0, 0, dH + rH, totX, 0, dH + rH, 1.6);
                    s.Sub(0, w, dH + rH, totX, w, dH + rH, 1.6);
                    for (int i = 0; i <= bays * 2; i++)
                    {
                        double x = totX * i / (bays * 2.0);
                        s.Sub(x, 0, dH, x, 0, dH + rH, 1.3);
                        s.Sub(x, w, dH, x, w, dH + rH, 1.3);
                    }
                    s.Sub(0, 0, 0, totX / bays, 0, dH, 1.5);
                    s.Sub(totX / bays, 0, 0, 0, 0, dH, 1.5);
                    s.Dim(0, 0, 0, totX, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(totX, 0, 0, totX, w, 0, 0.30, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, dH, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 33. 设备框架成套（区域组合） ====================
                case ParametricStructureType.EquipmentFrameAssembly:
                {
                    int floors = 3;
                    int bx = Math.Max(1, Math.Min(3, p.BayCount));
                    double fw = 1.9, fl = 1.3, fh = 1.85, rH = 0.32;
                    for (int ix = 0; ix <= bx; ix++)
                        foreach (double y in new[] { 0.0, fl })
                        {
                            double x = fw * ix / bx;
                            s.Primary(x, y, 0, x, y, fh, 2.4);
                            s.Base(x, y, 0, 0.07);
                        }
                    for (int f = 1; f <= floors; f++)
                    {
                        double z = fh * f / floors;
                        s.Primary(0, 0, z, fw, 0, z, 2.2);
                        s.Primary(0, fl, z, fw, fl, z, 2.2);
                        for (int ix = 0; ix <= bx; ix++)
                            s.Primary(fw * ix / bx, 0, z, fw * ix / bx, fl, z, 2.0);
                    }
                    s.Sub(0, 0, fh + rH, fw, 0, fh + rH, 1.5);
                    s.Sub(0, fl, fh + rH, fw, fl, fh + rH, 1.5);
                    s.Sub(0, 0, fh + rH, 0, fl, fh + rH, 1.5);
                    s.Sub(fw, 0, fh + rH, fw, fl, fh + rH, 1.5);
                    s.Sub(fw, 0, 0, fw, fl, fh / floors, 1.6);
                    s.Dim(0, 0, 0, fw, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(fw, 0, 0, fw, fl, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, fh, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ==================== 34. 钢雨棚成套（区域组合） ====================
                case ParametricStructureType.CanopyAssembly:
                {
                    int bays = Math.Max(2, Math.Min(5, p.BayCount));
                    double totX = 2.45;
                    double cw = 1.15;
                    double eH = 1.25;
                    double rise = 0.32;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = totX * i / bays;
                        s.Primary(x, 0, 0, x, 0, eH, 2.5);
                        s.Base(x, 0, 0, 0.08);
                        s.Primary(x, 0, eH, x, cw, eH + rise, 2.5);
                        s.Sub(x, 0, eH * 0.58, x, cw * 0.58, eH + rise * 0.58, 1.6);
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double t = k / 3.0;
                        s.Sub(0, cw * t, eH + rise * t, totX, cw * t, eH + rise * t, 1.6);
                    }
                    s.Dim(0, 0, 0, totX, 0, 0, 0, -0.34, 0, $"L={p.Span:0} ({bays}跨)");
                    s.Dim(totX, 0, eH, totX, cw, eH, 0.30, 0, 0, $"W={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, eH, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 扩展管道支吊架 (IDs 44..51) ----
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    double hh = Math.Max(1.0, H);
                    s.Primary(0, 0, 0.25, 0, 0, hh, 2.5);
                    s.Box(-0.18, -0.18, hh * 0.42, 0.36, 0.36, hh * 0.34, RibBrush, 2.0, false, 3);
                    s.ArcXZ(0, 0, 0, 0.22, 0, 360, SteelMemberBrush, 2.4, false, 3);
                    s.Dim(0, 0, 0, 0, 0, hh, -0.45, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                {
                    double bw = Math.Max(0.8, B);
                    double bl = Math.Max(0.6, L);
                    double bh = Math.Max(0.45, H * 0.55);
                    s.Box(0, 0, 0, bw, bl, 0.08, SteelMemberBrush, 2.2, false, 3);
                    s.Primary(bw * 0.25, bl * 0.5, 0.08, bw * 0.25, bl * 0.5, bh, 2.6);
                    s.Primary(bw * 0.75, bl * 0.5, 0.08, bw * 0.75, bl * 0.5, bh, 2.6);
                    s.ArcXZ(bw * 0.5, bl * 0.5, bh + 0.26, 0.26, 0, 360, RibBrush, 2.2, false, 3);
                    s.Dim(0, 0, 0, bw, 0, 0, 0, -0.35, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, bh, -0.35, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 网架与网壳 (IDs 52, 96..99) ----
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                {
                    int nx = 4, ny = 3;
                    double gh = Math.Max(0.28, H * 0.38);
                    for (int ix = 0; ix <= nx; ix++)
                    {
                        double x = B * ix / nx;
                        s.Primary(x, 0, gh, x, L, gh, 2.0);
                        if (ix < nx) s.Sub(x + B / (2.0 * nx), 0, 0, x + B / (2.0 * nx), L, 0, 1.5);
                    }
                    for (int iy = 0; iy <= ny; iy++)
                    {
                        double y = L * iy / ny;
                        s.Primary(0, y, gh, B, y, gh, 2.0);
                        if (iy < ny) s.Sub(0, y + L / (2.0 * ny), 0, B, y + L / (2.0 * ny), 0, 1.5);
                    }
                    for (int ix = 0; ix < nx; ix++)
                        for (int iy = 0; iy < ny; iy++)
                        {
                            double cx = B * (ix + 0.5) / nx, cy = L * (iy + 0.5) / ny;
                            s.Sub(B * ix / nx, L * iy / ny, gh, cx, cy, 0, 1.2);
                            s.Sub(B * (ix + 1) / nx, L * (iy + 1) / ny, gh, cx, cy, 0, 1.2);
                        }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"Bx={p.Span:0}");
                    s.Dim(B, 0, 0, B, L, 0, 0.30, 0, 0, $"By={p.Length:0}");
                    s.Dim(0, 0, 0, 0, 0, gh, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.SphericalDomeShell:
                {
                    double r = Math.Max(0.9, B * 0.55);
                    double rise = Math.Max(0.45, H * 0.55);
                    s.ArcXY(r, r, 0, r, 0, 360, SteelMemberBrush, 2.2, false, 3);
                    s.ArcXY(r, r, rise * 0.55, r * 0.65, 0, 360, SteelMemberBrush, 1.8, false, 3);
                    for (int k = 0; k < 8; k++)
                    {
                        double ang = k * Math.PI / 4.0;
                        double x0 = r + r * Math.Cos(ang), y0 = r + r * Math.Sin(ang);
                        double x1 = r + r * 0.65 * Math.Cos(ang), y1 = r + r * 0.65 * Math.Sin(ang);
                        s.Primary(x0, y0, 0, x1, y1, rise * 0.55, 2.0);
                        s.Primary(x1, y1, rise * 0.55, r, r, rise, 2.0);
                    }
                    s.Dim(0, r, 0, 2 * r, r, 0, 0, -0.34, 0, $"D={p.Span:0}");
                    s.Dim(r, r, 0, r, r, rise, -0.36, 0, 0, $"f={p.Height:0}");
                    break;
                }

                // ---- 箱梁/组合梁/单轨梁/檩条/墙梁/天沟/系杆 (IDs 53, 55, 56, 84..89, 92) ----
                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.MonorailHoistBeam:
                case ParametricStructureType.PurlinGirtSystem:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.RoofHorizontalBracing:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.KneeBraceStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                {
                    double bl = Math.Max(1.3, B);
                    double bw = Math.Max(0.28, L * 0.32);
                    double bh = Math.Max(0.32, H * 0.35);
                    s.Box(0, 0, 0, bl, bw, bh, SteelMemberBrush, 2.4, false, 3);
                    s.Sub(bl * 0.25, 0, 0, bl * 0.25, 0, bh, 1.5);
                    s.Sub(bl * 0.50, 0, 0, bl * 0.50, 0, bh, 1.5);
                    s.Sub(bl * 0.75, 0, 0, bl * 0.75, 0, bh, 1.5);
                    s.Dim(0, 0, 0, bl, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, bh, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 格构柱与山墙柱 (IDs 54, 83) ----
                case ParametricStructureType.LatticeLacedColumn:
                case ParametricStructureType.GableEndColumn:
                {
                    double cw = Math.Max(0.36, B * 0.32);
                    double ch = Math.Max(1.35, H);
                    s.Primary(0, 0, 0, 0, 0, ch, 2.8);
                    s.Primary(cw, 0, 0, cw, 0, ch, 2.8);
                    s.Base(0, 0, 0, 0.12);
                    s.Base(cw, 0, 0, 0.12);
                    int segs = 5;
                    for (int i = 0; i < segs; i++)
                    {
                        double z0 = ch * i / segs, z1 = ch * (i + 1) / segs;
                        s.Sub(0, 0, z0, cw, 0, z1, 1.6);
                        s.Sub(cw, 0, z0, 0, 0, z1, 1.6);
                        s.Sub(0, 0, z1, cw, 0, z1, 1.5);
                    }
                    s.Dim(0, 0, 0, cw, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, ch, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 圆筒烟囱/风机塔筒/储罐/料仓 (IDs 57, 59, 105, 111) ----
                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.StorageTankShell:
                case ParametricStructureType.SteelSiloHopper:
                {
                    double rBot = Math.Max(0.36, B * 0.28);
                    double rTop = p.StructureType == ParametricStructureType.StorageTankShell ? rBot : rBot * 0.65;
                    double th = Math.Max(1.25, H);
                    s.ArcXY(rBot, rBot, 0, rBot, 0, 360, SteelMemberBrush, 2.4, false, 3);
                    s.ArcXY(rBot, rBot, th * 0.5, (rBot + rTop) * 0.5, 0, 360, SteelMemberBrush, 1.6, false, 3);
                    s.ArcXY(rBot, rBot, th, rTop, 0, 360, SteelMemberBrush, 2.4, false, 3);
                    s.Primary(0, rBot, 0, rBot - rTop, rBot, th, 2.5);
                    s.Primary(2 * rBot, rBot, 0, rBot + rTop, rBot, th, 2.5);
                    s.Dim(0, rBot, 0, 2 * rBot, rBot, 0, 0, -0.34, 0, $"D={p.Span:0}");
                    s.Dim(0, rBot, 0, 0, rBot, th, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 设备撬座/储能平台/鞍座 (IDs 58, 106, 112) ----
                case ParametricStructureType.EquipmentSkidBase:
                case ParametricStructureType.EnergyStoragePlatform:
                case ParametricStructureType.PipeSaddleSupport:
                {
                    double sb = Math.Max(1.1, B);
                    double sl = Math.Max(0.8, L);
                    double sh = Math.Max(0.24, H * 0.25);
                    s.Box(0, 0, 0, sb, sl, sh, SteelMemberBrush, 2.4, false, 3);
                    for (int i = 1; i <= 3; i++)
                    {
                        double x = sb * i / 4.0;
                        s.Sub(x, 0, sh, x, sl, sh, 1.6);
                    }
                    s.Dim(0, 0, 0, sb, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(sb, 0, 0, sb, sl, 0, 0.30, 0, 0, $"L={p.Length:0}");
                    break;
                }

                // ---- 门式刚架衍生 (IDs 79..82) ----
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                {
                    double eH = Math.Max(0.9, H * 0.72);
                    double rise = Math.Max(0.26, H * 0.28);
                    s.Primary(0, 0, 0, 0, 0, eH, 2.8);
                    s.Primary(B, 0, 0, B, 0, p.StructureType == ParametricStructureType.SingleSlopePortalFrame ? eH + rise : eH, 2.8);
                    s.Base(0, 0, 0, 0.10);
                    s.Base(B, 0, 0, 0.10);
                    if (p.StructureType == ParametricStructureType.SingleSlopePortalFrame)
                    {
                        s.Primary(0, 0, eH, B, 0, eH + rise, 2.8);
                    }
                    else
                    {
                        s.Primary(0, 0, eH, B * 0.5, 0, eH + rise, 2.8);
                        s.Primary(B * 0.5, 0, eH + rise, B, 0, eH, 2.8);
                        if (p.StructureType == ParametricStructureType.CranePortalFrame)
                        {
                            s.Sub(0, 0, eH * 0.62, B * 0.12, 0, eH * 0.62, 2.2);
                            s.Sub(B, 0, eH * 0.62, B * 0.88, 0, eH * 0.62, 2.2);
                        }
                        if (p.StructureType == ParametricStructureType.SkylightPortalFrame)
                        {
                            s.Sub(B * 0.35, 0, eH + rise * 0.7, B * 0.35, 0, eH + rise * 1.35, 1.8);
                            s.Sub(B * 0.65, 0, eH + rise * 0.7, B * 0.65, 0, eH + rise * 1.35, 1.8);
                            s.Sub(B * 0.35, 0, eH + rise * 1.35, B * 0.65, 0, eH + rise * 1.35, 1.8);
                        }
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, eH, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 多层/支撑框架/管廊/炉体/冷箱 (IDs 90, 91, 103, 104, 107) ----
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                {
                    int floors = 3;
                    for (int f = 0; f <= floors; f++)
                    {
                        double z = H * f / floors;
                        if (f > 0)
                        {
                            s.Primary(0, 0, z, B, 0, z, 2.4);
                            s.Primary(0, L, z, B, L, z, 2.0);
                            s.Sub(0, 0, z, 0, L, z, 1.8);
                            s.Sub(B, 0, z, B, L, z, 1.8);
                        }
                    }
                    foreach (double x in new[] { 0.0, B })
                        foreach (double y in new[] { 0.0, L })
                        {
                            s.Primary(x, y, 0, x, y, H, 2.6);
                            s.Base(x, y, 0, 0.09);
                        }
                    s.Sub(0, 0, 0, B * 0.42, 0, H / floors, 1.8);
                    s.Sub(B, 0, 0, B * 0.58, 0, H / floors, 1.8);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 桁架/张弦梁/管桁架/天桥 (IDs 93..95, 100..102, 113) ----
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                {
                    double th = Math.Max(0.42, H * 0.45);
                    s.Primary(0, 0, 0, B, 0, 0, 2.6);
                    s.Primary(0, 0, th, B, 0, th, 2.6);
                    int segs = 6;
                    for (int i = 0; i < segs; i++)
                    {
                        double x0 = B * i / segs, x1 = B * (i + 1) / segs;
                        s.Sub(x0, 0, 0, x0, 0, th, 1.6);
                        s.Sub(x0, 0, i % 2 == 0 ? 0 : th, x1, 0, i % 2 == 0 ? th : 0, 1.8);
                    }
                    s.Sub(B, 0, 0, B, 0, th, 1.6);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, th, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 变电人字柱/光伏支架/幕墙龙骨/标志杆 (IDs 108..110, 114, 115) ----
                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                case ParametricStructureType.CurtainWallMullionFrame:
                case ParametricStructureType.BillboardTrafficPole:
                {
                    s.Primary(0, 0, 0, 0, 0, H, 2.8);
                    s.Primary(B, 0, 0, B, 0, H, 2.8);
                    s.Base(0, 0, 0, 0.10);
                    s.Base(B, 0, 0, 0.10);
                    s.Primary(0, 0, H, B, 0, H, 2.6);
                    s.Sub(0, 0, H * 0.62, B, 0, H * 0.62, 1.8);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.34, 0, 0, $"H={p.Height:0}");
                    break;
                }

                // ---- 钢桥工程（4 类钢箱梁桥 / 系杆拱桥 / 钢桁梁桥，IDs 116..121） ----
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                {
                    bool isStream = p.StructureType == ParametricStructureType.SteelBoxGirderBridgeStreamlined;
                    SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(p.StructureType, 4, out _, out int webCount);
                    double gh = isStream ? Math.Max(0.22, Math.Min(0.42, H * 0.32)) : Math.Max(0.28, Math.Min(0.62, H * 0.45));
                    double boxY0 = isStream ? L * 0.12 : L * 0.16;
                    double boxW = L - 2.0 * boxY0;
                    s.Box(0, 0, 0.12 + gh * 0.84, B, L, gh * 0.16, SteelMemberBrush, 1.8, false, 3);
                    s.Box(0, boxY0, 0.12, B, boxW, gh * 0.12, SteelMemberBrush, 1.8, false, 3);
                    for (int w = 0; w < webCount; w++)
                    {
                        double wy = boxY0 + boxW * w / Math.Max(1, webCount - 1);
                        s.Primary(0, wy, 0.12, 0, wy, 0.12 + gh * 0.84, 2.0);
                        s.Primary(0, wy, 0.12 + gh * 0.42, B, wy, 0.12 + gh * 0.42, 1.4);
                    }
                    s.Base(0.06, boxY0 + boxW * 0.2, 0, 0.10);
                    s.Base(B - 0.06, boxY0 + boxW * 0.2, 0, 0.10);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(0, 0, 0, 0, L, 0, -0.32, 0, 0, $"B={p.Length:0}");
                    break;
                }
                case ParametricStructureType.SteelTiedArchBridge:
                {
                    double zDeck = 0.20;
                    s.Primary(0, 0, zDeck, B, 0, zDeck, 2.8);
                    s.Primary(0, L, zDeck, B, L, zDeck, 2.8);
                    int segs = 12;
                    for (int i = 0; i < segs; i++)
                    {
                        double u0 = (double)i / segs, u1 = (double)(i + 1) / segs;
                        double z0 = zDeck + 4.0 * H * u0 * (1.0 - u0);
                        double z1 = zDeck + 4.0 * H * u1 * (1.0 - u1);
                        s.Primary(B * u0, 0, z0, B * u1, 0, z1, 2.6);
                        s.Primary(B * u0, L, z0, B * u1, L, z1, 2.6);
                        if (i > 0)
                        {
                            s.Sub(B * u0, 0, zDeck, B * u0, 0, z0, 1.4);
                            s.Sub(B * u0, L, zDeck, B * u0, L, z0, 1.4);
                            s.Sub(B * u0, 0, zDeck, B * u0, L, zDeck, 1.2);
                        }
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(B * 0.5, 0, zDeck, B * 0.5, 0, zDeck + H, -0.32, 0, 0, $"f={p.Height:0}");
                    break;
                }
                case ParametricStructureType.SteelTrussGirderBridge:
                {
                    double zBot = 0.14, zTop = zBot + H;
                    int nb = Math.Max(4, Math.Min(10, p.BayCount > 0 ? p.BayCount : 8));
                    s.Primary(0, 0, zBot, B, 0, zBot, 2.6);
                    s.Primary(0, L, zBot, B, L, zBot, 2.6);
                    s.Primary(0, 0, zTop, B, 0, zTop, 2.6);
                    s.Primary(0, L, zTop, B, L, zTop, 2.6);
                    for (int i = 0; i <= nb; i++)
                    {
                        double x = B * i / nb;
                        s.Sub(x, 0, zBot, x, 0, zTop, 1.8);
                        s.Sub(x, L, zBot, x, L, zTop, 1.8);
                        s.Sub(x, 0, zBot, x, L, zBot, 1.4);
                        s.Sub(x, 0, zTop, x, L, zTop, 1.4);
                        if (i < nb)
                        {
                            double xn = B * (i + 1) / nb;
                            double za = (i % 2 == 0) ? zBot : zTop;
                            double zb = (i % 2 == 0) ? zTop : zBot;
                            s.Sub(x, 0, za, xn, 0, zb, 1.6);
                            s.Sub(x, L, za, xn, L, zb, 1.6);
                        }
                    }
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.34, 0, $"L={p.Span:0}");
                    s.Dim(0, 0, zBot, 0, 0, zTop, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }

                default:
                {
                    s.Box(0, 0, 0, B, L, H, SteelMemberBrush, 2.4, false, 3);
                    s.Dim(0, 0, 0, B, 0, 0, 0, -0.32, 0, $"B={p.Span:0}");
                    s.Dim(0, 0, 0, 0, 0, H, -0.32, 0, 0, $"H={p.Height:0}");
                    break;
                }
            }
        }

        private static void DrawPlatform3D(IsoScene s, double B, double L, double H, double railH, bool withStair)
        {
            foreach (double x in new[] { 0.0, B })
                foreach (double y in new[] { 0.0, L })
                {
                    s.Primary(x, y, 0, x, y, H, 2.8);
                    s.Base(x, y, 0, 0.10);
                }
            // 主梁框
            s.Primary(0, 0, H, B, 0, H, 2.8);
            s.Primary(0, L, H, B, L, H, 2.6);
            s.Primary(0, 0, H, 0, L, H, 2.6);
            s.Primary(B, 0, H, B, L, H, 2.8);
            // 次梁
            s.Sub(B / 3.0, 0, H, B / 3.0, L, H, 1.6);
            s.Sub(B * 2.0 / 3.0, 0, H, B * 2.0 / 3.0, L, H, 1.6);
            // 护栏四边（若带斜梯则前侧留出口）
            double frontStart = withStair ? B * 0.42 : 0.0;
            s.Sub(frontStart, 0, H + railH, B, 0, H + railH, 1.8);
            s.Sub(0, L, H + railH, B, L, H + railH, 1.8);
            s.Sub(0, 0, H + railH, 0, L, H + railH, 1.8);
            s.Sub(B, 0, H + railH, B, L, H + railH, 1.8);
            foreach (double x in new[] { 0.0, B * 0.5, B })
            {
                if (!withStair || x >= frontStart)
                    s.Sub(x, 0, H, x, 0, H + railH, 1.4);
                s.Sub(x, L, H, x, L, H + railH, 1.4);
            }
            s.Sub(0, L * 0.5, H, 0, L * 0.5, H + railH, 1.4);
            s.Sub(B, L * 0.5, H, B, L * 0.5, H + railH, 1.4);

            if (withStair)
            {
                // 前侧附带斜梯
                double sw = B * 0.38;
                double sRun = H * 0.85;
                s.Primary(0, -sRun, 0, 0, 0, H, 2.4);
                s.Primary(sw, -sRun, 0, sw, 0, H, 2.4);
                s.Sub(0, -sRun, railH, 0, 0, H + railH, 1.6);
                s.Sub(sw, -sRun, railH, sw, 0, H + railH, 1.6);
                for (int i = 1; i <= 5; i++)
                {
                    double t = i / 6.0;
                    s.Plate(0, -sRun * (1 - t), H * t, sw, -sRun * (1 - t), H * t, 1.5);
                }
            }
        }

        private static void DrawStairFlight3D(IsoScene s, double x0, double y0, double z0, double len, double wid, double h, double railH)
        {
            // 两侧梯梁
            s.Primary(x0, y0, z0, x0 + len, y0, z0 + h, 2.8);
            s.Primary(x0, y0 + wid, z0, x0 + len, y0 + wid, z0 + h, 2.6);
            // 两侧扶手
            s.Sub(x0, y0, z0 + railH, x0 + len, y0, z0 + h + railH, 1.9);
            s.Sub(x0, y0 + wid, z0 + railH, x0 + len, y0 + wid, z0 + h + railH, 1.6);
            // 踏步与栏杆立柱
            int steps = 7;
            for (int i = 0; i <= steps; i++)
            {
                double t = (double)i / steps;
                double sx = x0 + len * t;
                double sz = z0 + h * t;
                s.Plate(sx, y0, sz, sx, y0 + wid, sz, 1.8);
                if (i == 0 || i == steps || i == steps / 2)
                {
                    s.Sub(sx, y0, sz, sx, y0, sz + railH, 1.5);
                    s.Sub(sx, y0 + wid, sz, sx, y0 + wid, sz + railH, 1.3);
                }
            }
        }

        private void DrawIsoTriad(double ox, double oy)
        {
            const double len = 18.0;
            // X (+0.88, +0.28), Y (+0.56, -0.42), Z (0, -0.96)
            DrawLine(ox, oy, ox + len * 0.88, oy + len * 0.28, TriadXBrush, 1.5);
            DrawLine(ox, oy, ox + len * 0.56, oy - len * 0.42, TriadYBrush, 1.5);
            DrawLine(ox, oy, ox, oy - len * 0.96, TriadZBrush, 1.5);

            AddMiniAxisLabel(ox + len * 0.95, oy + len * 0.28 - 6, "X", TriadXBrush);
            AddMiniAxisLabel(ox + len * 0.62, oy - len * 0.48 - 6, "Y", TriadYBrush);
            AddMiniAxisLabel(ox - 4, oy - len * 0.96 - 13, "Z", TriadZBrush);
        }

        private void AddMiniAxisLabel(double x, double y, string text, Brush brush)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 9.5,
                Foreground = brush,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            _canvas.Children.Add(tb);
        }

        private void AddTitleText(double x, double y, string text)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                Foreground = TitleBrush,
                FontWeight = FontWeights.Bold
            };
            Canvas.SetLeft(tb, x);
            Canvas.SetTop(tb, y);
            _canvas.Children.Add(tb);
        }

        private void DrawBottomRightBadge(double rightX, double bottomY, string text)
        {
            Border badge = new Border
            {
                Background = BgBrush,
                BorderBrush = BorderLineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new TextBlock
                {
                    Text = text,
                    FontSize = 10.5,
                    Foreground = TitleBrush,
                    FontWeight = FontWeights.SemiBold
                }
            };
            badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(badge, Math.Max(60, rightX - badge.DesiredSize.Width));
            Canvas.SetTop(badge, Math.Max(26, bottomY - badge.DesiredSize.Height));
            _canvas.Children.Add(badge);
        }

        private void DrawTick(Point p, Point other)
        {
            double dx = other.X - p.X, dy = other.Y - p.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-3) return;
            double nx = -dy / len * 3.5;
            double ny = dx / len * 3.5;
            DrawLine(p.X - nx, p.Y - ny, p.X + nx, p.Y + ny, DimLineBrush, 1.3);
        }

        private void DrawDimBadge(double midX, double midY, string text, double canvasW, double canvasH)
        {
            Border label = new Border
            {
                Background = BgBrush,
                Padding = new Thickness(3, 0, 3, 0),
                Child = new TextBlock
                {
                    Text = text,
                    Foreground = DimTextBrush,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold
                }
            };
            label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double lw = label.DesiredSize.Width;
            double lh = label.DesiredSize.Height;

            double left = Math.Max(4, Math.Min(canvasW - lw - 4, midX - lw * 0.5));
            double top = Math.Max(24, Math.Min(canvasH - lh - 4, midY - lh * 0.5));
            Canvas.SetLeft(label, left);
            Canvas.SetTop(label, top);
            _canvas.Children.Add(label);
        }

        private void DrawLine(double x1, double y1, double x2, double y2, Brush stroke, double thickness, bool dashed = false)
        {
            if (thickness <= 0) return;
            Line ln = new Line
            {
                X1 = x1, Y1 = y1, X2 = x2, Y2 = y2,
                Stroke = stroke,
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            if (dashed)
            {
                ln.StrokeDashArray = new DoubleCollection { 4, 2.5 };
            }
            _canvas.Children.Add(ln);
        }

        /// <summary>
        /// 在轴测空间局部平面 (ox,oy,oz) + u*(ux,uy,uz) + v*(vx,vy,vz) 中绘制真实截面闭合轮廓。
        /// </summary>
        private static void DrawRealSectionLoop(
            IsoScene s,
            SectionProfile sec,
            double ox, double oy, double oz,
            double ux, double uy, double uz,
            double vx, double vy, double vz,
            double maxDimIso,
            double rotRad,
            out double scale)
        {
            scale = 0.002;
            if (s == null || sec == null) return;

            var loops = SectionSolidBuilder.GetProfilePreviewLoops(sec);
            double maxCoord = Math.Max(10.0, Math.Max(sec.H, sec.B));
            foreach (var lp in loops)
            {
                if (lp == null) continue;
                foreach (var pt in lp)
                {
                    maxCoord = Math.Max(maxCoord, Math.Max(Math.Abs(pt.X), Math.Abs(pt.Y)) * 2.0);
                }
            }
            scale = maxDimIso / maxCoord;

            double cosR = Math.Cos(rotRad);
            double sinR = Math.Sin(rotRad);

            for (int li = 0; li < loops.Count; li++)
            {
                var lp = loops[li];
                if (lp == null || lp.Count < 3) continue;
                double thick = li == 0 ? 2.4 : 1.5;
                Brush brush = li == 0 ? SteelMemberBrush : SteelSubBrush;

                for (int i = 0; i < lp.Count; i++)
                {
                    Autodesk.AutoCAD.Geometry.Point2d a = lp[i];
                    Autodesk.AutoCAD.Geometry.Point2d b = lp[(i + 1) % lp.Count];

                    double ax = (a.X * cosR - a.Y * sinR) * scale;
                    double ay = (a.X * sinR + a.Y * cosR) * scale;
                    double bx = (b.X * cosR - b.Y * sinR) * scale;
                    double by = (b.X * sinR + b.Y * cosR) * scale;

                    s.Line(
                        ox + ux * ax + vx * ay, oy + uy * ax + vy * ay, oz + uz * ax + vz * ay,
                        ox + ux * bx + vx * by, oy + uy * bx + vy * by, oz + uz * bx + vz * by,
                        brush, thick, false, 3);
                }
            }
        }

        /// <summary>
        /// 按柱脚类型绘制截然不同、结构准确的三维轴测柱脚/基础示意图。
        /// </summary>
        private static void DrawColumnBaseIso(
            IsoScene s,
            SteelStructureParams p,
            SectionProfile sec,
            double secScale,
            bool detailed)
        {
            if (s == null || p == null || sec == null || p.BaseType == ColumnBaseType.None) return;

            double margin = Math.Max(40.0, p.BasePlateMargin);
            double realPx = Math.Max(sec.H + margin * 2.0, 200.0);
            double realPy = Math.Max(sec.B + margin * 2.0, 200.0);
            double hx = Math.Max(sec.H * 0.5 * secScale, 0.12);
            double hy = Math.Max(sec.B * 0.5 * secScale, 0.12);

            double mx = Math.Min(detailed ? 0.92 : 0.72, Math.Max(hx + 0.16, realPx * 0.5 * secScale));
            double my = Math.Min(detailed ? 0.92 : 0.72, Math.Max(hy + 0.16, realPy * 0.5 * secScale));
            double th = detailed ? 0.09 : 0.07;

            // 1. 钢底板立体板框
            s.Box(-mx, -my, 0.0, mx * 2.0, my * 2.0, th, PlateBrush, 2.2, false, 2);

            // 2. 混凝土独立基础短柱墩（位于 Z <= 0）
            if (p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double pedX = Math.Max(mx * 1.38, Math.Min(1.25, p.PedestalLength * 0.5 * secScale));
                double pedY = Math.Max(my * 1.38, Math.Min(1.25, p.PedestalWidth * 0.5 * secScale));
                double pedZ = detailed
                    ? Math.Max(0.45, Math.Min(0.90, p.PedestalDepth * secScale * 0.65))
                    : Math.Max(0.38, Math.Min(0.65, p.PedestalDepth * secScale * 0.50));
                s.Box(-pedX, -pedY, -pedZ, pedX * 2.0, pedY * 2.0, pedZ, ConcreteBrush, 2.0, false, 1);
                // 混凝土基础顶面斜向辅助线，直观区分混凝土块与钢底板
                s.Line(-pedX, -pedY, 0, -mx, -my, 0, RefLineBrush, 1.0, true, 0);
                s.Line(pedX, -pedY, 0, mx, -my, 0, RefLineBrush, 1.0, true, 0);
                s.Line(pedX, pedY, 0, mx, my, 0, RefLineBrush, 1.0, true, 0);
                s.Line(-pedX, pedY, 0, -mx, my, 0, RefLineBrush, 1.0, true, 0);
                if (detailed)
                {
                    s.Dim(pedX, -pedY, -pedZ, pedX, -pedY, 0, 0.30, 0, 0, $"埋深={p.PedestalDepth:0}");
                }
            }

            // 3. 四面梯形加劲肋（刚接加劲柱脚 & 混凝土基础墩刚接柱脚）
            if (p.BaseType == ColumnBaseType.RigidStiffenedBase ||
                p.BaseType == ColumnBaseType.ConcretePedestalBase)
            {
                double ribH = detailed
                    ? Math.Max(0.32, Math.Min(0.65, p.BaseStiffenerHeight * secScale))
                    : Math.Max(0.24, Math.Min(0.48, p.BaseStiffenerHeight * secScale));
                double reachX = Math.Max(0.10, (mx - hx) * 0.80);
                double reachY = Math.Max(0.10, (my - hy) * 0.80);
                double topWx = reachX * 0.30;
                double topWy = reachY * 0.30;

                foreach (double sgn in new[] { -1.0, 1.0 })
                {
                    // X 两侧梯形加劲肋
                    double x0 = sgn * hx;
                    double x1 = x0 + sgn * reachX;
                    double x2 = x0 + sgn * topWx;
                    s.Line(x0, 0, th, x1, 0, th, RibBrush, 2.2, false, 3);
                    s.Line(x1, 0, th, x2, 0, th + ribH, RibBrush, 2.2, false, 3);
                    s.Line(x2, 0, th + ribH, x0, 0, th + ribH, RibBrush, 2.2, false, 3);
                    s.Line(x0, 0, th + ribH, x0, 0, th, RibBrush, 1.8, false, 3);

                    // Y 两侧梯形加劲肋
                    double y0 = sgn * hy;
                    double y1 = y0 + sgn * reachY;
                    double y2 = y0 + sgn * topWy;
                    s.Line(0, y0, th, 0, y1, th, RibBrush, 2.2, false, 3);
                    s.Line(0, y1, th, 0, y2, th + ribH, RibBrush, 2.2, false, 3);
                    s.Line(0, y2, th + ribH, 0, y0, th + ribH, RibBrush, 2.2, false, 3);
                    s.Line(0, y0, th + ribH, 0, y0, th, RibBrush, 1.8, false, 3);
                }

                if (detailed)
                {
                    s.Dim(hx, 0, th, hx, 0, th + ribH, 0.38, 0, 0, $"肋高={p.BaseStiffenerHeight:0}");
                }
            }

            // 4. 靴座式柱脚（两侧靴座高侧板 + 顶压板）
            if (p.BaseType == ColumnBaseType.ShoeBoxBase)
            {
                double shoeH = detailed
                    ? Math.Max(0.36, Math.Min(0.70, p.BaseStiffenerHeight * secScale))
                    : Math.Max(0.28, Math.Min(0.52, p.BaseStiffenerHeight * secScale));
                double shoeX = Math.Max(hx + 0.08, mx - 0.07);
                double shoeY = my * 0.90;
                double shoeT = 0.04;
                foreach (double sgn in new[] { -1.0, 1.0 })
                {
                    double xCenter = sgn * shoeX;
                    s.Box(xCenter - shoeT * 0.5, -shoeY, th, shoeT, shoeY * 2.0, shoeH, RibBrush, 2.1, false, 3);
                }
                // 顶压板
                s.Box(-mx, -my, th + shoeH, mx * 2.0, my * 2.0, 0.05, PlateBrush, 2.0, false, 3);
                if (detailed)
                {
                    s.Dim(mx, 0, th, mx, 0, th + shoeH, 0.34, 0, 0, $"靴高={p.BaseStiffenerHeight:0}");
                }
            }

            // 5. 地脚螺栓（除简易钢垫板外均有，区分 4/6/8 颗布置）
            if (p.BaseType != ColumnBaseType.SimplePadPlate)
            {
                int count = Math.Max(4, Math.Min(12, p.AnchorBoltCount));
                double ix = mx * 0.74;
                double iy = my * 0.74;
                var pts = new List<(double x, double y)>
                {
                    (-ix, -iy), (ix, -iy), (ix, iy), (-ix, iy)
                };
                if (count >= 6) { pts.Add((0, -iy)); pts.Add((0, iy)); }
                if (count >= 8) { pts.Add((-ix, 0)); pts.Add((ix, 0)); }
                int take = Math.Min(count, pts.Count);
                double boltDown = p.BaseType == ColumnBaseType.ConcretePedestalBase ? -0.26 : -0.18;
                double boltUp = p.BaseType == ColumnBaseType.ShoeBoxBase
                    ? th + (detailed ? Math.Max(0.36, Math.Min(0.70, p.BaseStiffenerHeight * secScale)) : 0.32) + 0.14
                    : th + 0.16;
                double nutR = detailed ? 0.055 : 0.045;

                for (int i = 0; i < take; i++)
                {
                    double bx = pts[i].x, by = pts[i].y;
                    // 螺栓竖杆（地上实线 + 地下虚线）
                    s.Line(bx, by, 0, bx, by, boltUp, BoltBrush, 2.4, false, 3);
                    s.Line(bx, by, boltDown, bx, by, 0, BoltBrush, 1.4, true, 1);
                    // 螺母小方框
                    double nz = p.BaseType == ColumnBaseType.ShoeBoxBase ? boltUp - 0.07 : th + 0.05;
                    s.Box(bx - nutR, by - nutR, nz, nutR * 2.0, nutR * 2.0, 0.045, BoltBrush, 1.8, false, 3);
                }
            }

            if (detailed)
            {
                s.Dim(-mx, -my, 0, mx, -my, 0, 0, -0.34, 0, $"底板 {realPx:0}×{realPy:0}×{p.BasePlateThickness:0}");
            }
        }

        /// <summary>
        /// 绘制 5 类管道支吊架专属三维轴测示意图（含生根锚板/螺栓/预埋锚筋、正/倒装、横梁上管道虚线圆与配套管卡）。
        /// </summary>
        private static void DrawPipeSupportIso(IsoScene s, SteelStructureParams p)
        {
            double span = 2.0;
            double h = ClampRatio(p.Height, p.Span, 0.55, 1.55) * 1.45;
            bool inv = p.SupportInverted;
            bool hasRootPlate = p.SupportRoot != SupportRootType.WeldedToSteel;
            bool embedded = p.SupportRoot == SupportRootType.EmbeddedPlate;

            // 墙面生根锚板 + 螺栓/锚筋
            void drawWallRoot(double cz)
            {
                // 墙面参考框
                s.Ref(0, -0.45, cz - 0.35, 0, 0.45, cz - 0.35);
                s.Ref(0, 0.45, cz - 0.35, 0, 0.45, cz + 0.35);
                s.Ref(0, 0.45, cz + 0.35, 0, -0.45, cz + 0.35);
                s.Ref(0, -0.45, cz + 0.35, 0, -0.45, cz - 0.35);
                if (!hasRootPlate) return;

                double py = 0.28, pz = 0.26, pt = 0.06;
                s.Box(0, -py, cz - pz, pt, py * 2.0, pz * 2.0, PlateBrush, 2.0, false, 2);
                double boltLen = embedded ? 0.32 : 0.22;
                double protrude = embedded ? 0.0 : 0.06;
                foreach (double sy in new[] { -1.0, 1.0 })
                {
                    foreach (double sz in new[] { -1.0, 1.0 })
                    {
                        double y = sy * (py * 0.68), z = cz + sz * (pz * 0.68);
                        s.Line(-boltLen, y, z, 0, y, z, BoltBrush, 1.4, true, 1);
                        if (protrude > 0)
                            s.Line(0, y, z, pt + protrude, y, z, BoltBrush, 2.2, false, 3);
                        else
                            s.Line(-boltLen, y, z, -boltLen, y, z - 0.07, BoltBrush, 1.4, true, 1);
                    }
                }
            }

            // 水平生根底板/顶板 + 螺栓/锚筋
            void drawHorizRoot(double cx, double cz, bool topMounted)
            {
                if (!hasRootPlate)
                {
                    s.Ref(cx - 0.28, 0, cz, cx + 0.28, 0, cz);
                    s.Ref(cx, -0.28, cz, cx, 0.28, cz);
                    return;
                }
                double px = 0.28, py = 0.28, pt = 0.06;
                double z0 = topMounted ? cz - pt : cz;
                s.Box(cx - px, -py, z0, px * 2.0, py * 2.0, pt, PlateBrush, 2.0, false, 2);
                double boltLen = embedded ? 0.30 : 0.22;
                double protrude = embedded ? 0.0 : 0.07;
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    foreach (double sy in new[] { -1.0, 1.0 })
                    {
                        double x = cx + sx * (px * 0.68), y = sy * (py * 0.68);
                        if (topMounted)
                        {
                            s.Line(x, y, cz, x, y, cz + boltLen, BoltBrush, 1.4, true, 1);
                            if (protrude > 0) s.Line(x, y, cz - pt - protrude, x, y, cz, BoltBrush, 2.2, false, 3);
                        }
                        else
                        {
                            s.Line(x, y, cz - boltLen, x, y, cz, BoltBrush, 1.4, true, 1);
                            if (protrude > 0) s.Line(x, y, cz, x, y, cz + pt + protrude, BoltBrush, 2.2, false, 3);
                        }
                    }
                }
            }

            // 在横梁上方绘制管道虚线圆 + 配套管卡（U型管卡 / 双螺栓管夹 / 导向限位块）
            void drawClamps(double xMin, double xMax, double topZ)
            {
                if (p.PipeClamp == PipeClampType.None) return;
                int n = Math.Max(1, Math.Min(6, p.PipeCount));
                double avail = Math.Max(0.4, xMax - xMin);
                double rPipe = Math.Min(0.24, Math.Max(0.11, avail / (n * 3.4)));

                for (int i = 0; i < n; i++)
                {
                    double cx = n == 1
                        ? (xMin + xMax) * 0.5
                        : xMin + avail * (0.16 + 0.68 * i / (n - 1));
                    double cz = topZ + rPipe;

                    // 管道外径虚线圆及沿 Y 向短段示意
                    s.ArcXZ(cx, 0, cz, rPipe, 0, 360, RefLineBrush, 1.1, true, 0);
                    s.Ref(cx, -0.32, cz + rPipe, cx, 0.32, cz + rPipe);
                    s.Ref(cx, -0.32, cz - rPipe, cx, 0.32, cz - rPipe);

                    if (p.PipeClamp == PipeClampType.UBolt)
                    {
                        double rc = rPipe + 0.03;
                        s.ArcXZ(cx, 0, cz, rc, 0, 180, RibBrush, 2.3, false, 3);
                        s.Line(cx - rc, 0, topZ - 0.14, cx - rc, 0, cz, RibBrush, 2.3, false, 3);
                        s.Line(cx + rc, 0, topZ - 0.14, cx + rc, 0, cz, RibBrush, 2.3, false, 3);
                    }
                    else if (p.PipeClamp == PipeClampType.DoubleBoltClamp)
                    {
                        double rc = rPipe + 0.035;
                        s.ArcXZ(cx, 0, cz, rc, 0, 360, RibBrush, 2.3, false, 3);
                        s.Line(cx - rc - 0.08, 0, topZ + 0.02, cx + rc + 0.08, 0, topZ + 0.02, BoltBrush, 2.4, false, 3);
                    }
                    else if (p.PipeClamp == PipeClampType.GuideStop)
                    {
                        double sx = rPipe + 0.04;
                        s.Box(cx - sx - 0.04, -0.07, topZ, 0.04, 0.14, rPipe * 0.9, RibBrush, 2.0, false, 3);
                        s.Box(cx + sx, -0.07, topZ, 0.04, 0.14, rPipe * 0.9, RibBrush, 2.0, false, 3);
                    }
                }
            }

            string clampTag = p.PipeClamp == PipeClampType.None
                ? string.Empty
                : $" · DN{p.PipeNominalDia:0}×{Math.Max(1, p.PipeCount)}";

            switch (p.StructureType)
            {
                case ParametricStructureType.PipeCantileverSupport:
                    s.Primary(0.06, 0, 0, span, 0, 0, 3.0);
                    s.Sub(0.06, 0, 0.10, span, 0, 0.10, 1.5);
                    drawWallRoot(0.0);
                    drawClamps(0.25, span - 0.15, 0.10);
                    s.Dim(0, 0, 0, span, 0, 0, 0, -0.45, 0, $"L={p.Span:0}{clampTag}");
                    break;

                case ParametricStructureType.PipeTriangularSupport:
                {
                    double bz = inv ? 0.0 : h;
                    double rz = inv ? h : 0.0;
                    s.Primary(0.06, 0, bz, span, 0, bz, 3.0);
                    s.Sub(0.06, 0, rz, span * 0.86, 0, bz, 2.3);
                    drawWallRoot(bz);
                    drawWallRoot(rz);
                    drawClamps(0.25, span - 0.15, bz + 0.06);
                    s.Dim(0, 0, bz, span, 0, bz, 0, -0.45, 0, $"L={p.Span:0}{clampTag}");
                    s.Dim(0, 0, 0, 0, 0, h, -0.48, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipeLFrameSupport:
                {
                    double bz = inv ? 0.0 : h;
                    double rz = inv ? h : 0.0;
                    s.Primary(0, 0, 0, 0, 0, h, 3.0);
                    s.Primary(0, 0, bz, span, 0, bz, 3.0);
                    drawHorizRoot(0, rz, inv);
                    drawClamps(0.22, span - 0.12, bz + 0.06);
                    s.Dim(0, 0, bz, span, 0, bz, 0, -0.42, 0, $"L={p.Span:0}{clampTag}");
                    s.Dim(0, 0, 0, 0, 0, h, -0.48, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipeTFrameSupport:
                {
                    double bz = inv ? 0.0 : h;
                    double rz = inv ? h : 0.0;
                    double half = span * 0.5;
                    s.Primary(0, 0, 0, 0, 0, h, 3.0);
                    s.Primary(-half, 0, bz, half, 0, bz, 3.0);
                    drawHorizRoot(0, rz, inv);
                    drawClamps(-half + 0.15, half - 0.15, bz + 0.06);
                    s.Dim(-half, 0, bz, half, 0, bz, 0, -0.45, 0, $"B={p.Span:0}{clampTag}");
                    s.Dim(0, 0, 0, 0, 0, h, -half - 0.35, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipePortalSupport:
                {
                    double bz = inv ? 0.0 : h;
                    double rz = inv ? h : 0.0;
                    s.Primary(0, 0, 0, 0, 0, h, 3.0);
                    s.Primary(span, 0, 0, span, 0, h, 3.0);
                    s.Primary(0, 0, bz, span, 0, bz, 3.0);
                    drawHorizRoot(0, rz, inv);
                    drawHorizRoot(span, rz, inv);
                    drawClamps(0.20, span - 0.20, bz + 0.06);
                    s.Dim(0, 0, bz, span, 0, bz, 0, -0.45, 0, $"B={p.Span:0}{clampTag}");
                    s.Dim(0, 0, 0, 0, 0, h, -0.48, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipeSingleRodHanger:
                {
                    double rPipe = 0.28;
                    // 顶部生根 + 全螺纹吊杆 + 底部抱箍 + 管道虚线圆
                    drawHorizRoot(0, h, topMounted: true);
                    s.Primary(0, 0, rPipe + 0.05, 0, 0, h, 2.4);
                    s.ArcXZ(0, 0, 0, rPipe, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.ArcXZ(0, 0, 0, rPipe + 0.04, 0, 360, RibBrush, 2.5, false, 3);
                    s.Ref(0, -0.42, rPipe, 0, 0.42, rPipe);
                    s.Ref(0, -0.42, -rPipe, 0, 0.42, -rPipe);
                    s.Dim(0, 0, 0, 0, 0, h, -0.52, 0, 0, $"H={p.Height:0} · DN{p.PipeNominalDia:0}");
                    break;
                }

                case ParametricStructureType.PipeDoubleRodHanger:
                {
                    double inset = 0.16;
                    s.Primary(0, 0, 0, span, 0, 0, 3.0);
                    s.Sub(inset, 0, 0, inset, 0, h, 2.2);
                    s.Sub(span - inset, 0, 0, span - inset, 0, h, 2.2);
                    drawHorizRoot(inset, h, topMounted: true);
                    drawHorizRoot(span - inset, h, topMounted: true);
                    drawClamps(inset + 0.12, span - inset - 0.12, 0.06);
                    s.Dim(0, 0, 0, span, 0, 0, 0, -0.45, 0, $"B={p.Span:0}{clampTag}");
                    s.Dim(0, 0, 0, 0, 0, h, -0.48, 0, 0, $"H={p.Height:0}");
                    break;
                }

                case ParametricStructureType.PipeTrunnionSupport:
                {
                    double rPipe = 0.34;
                    double rLeg = 0.14;
                    drawHorizRoot(0, 0, topMounted: false);
                    s.Primary(-rLeg, 0, 0.06, -rLeg, 0, h + 0.08, 2.6);
                    s.Primary(rLeg, 0, 0.06, rLeg, 0, h + 0.08, 2.6);
                    s.ArcXY(0, 0, 0.06, rLeg, 0, 360, SteelMemberBrush, 2.0, false, 3);
                    // 顶部主管虚线轮廓与马鞍弧口
                    s.ArcXZ(0, 0, h + rPipe, rPipe, 0, 360, RefLineBrush, 1.2, true, 0);
                    s.Ref(0, -0.48, h + rPipe * 2.0, 0, 0.48, h + rPipe * 2.0);
                    s.Ref(0, -0.48, h, 0, 0.48, h);
                    s.Dim(0, 0, 0, 0, 0, h, -0.54, 0, 0, $"H={p.Height:0} · DN{p.PipeNominalDia:0}");
                    break;
                }

                case ParametricStructureType.PipeAdjustableSupport:
                {
                    double rPipe = 0.34;
                    double sleeveH = h * 0.62;
                    double rSleeve = 0.14;
                    drawHorizRoot(0, 0, topMounted: false);
                    // 外套管 + 调节螺母 + 丝杆 + 顶部 120° 弧形托板
                    s.Primary(-rSleeve, 0, 0.06, -rSleeve, 0, sleeveH, 2.6);
                    s.Primary(rSleeve, 0, 0.06, rSleeve, 0, sleeveH, 2.6);
                    s.ArcXY(0, 0, sleeveH, rSleeve, 0, 360, SteelMemberBrush, 2.0, false, 3);
                    s.Box(-0.16, -0.16, sleeveH, 0.32, 0.32, 0.09, BoltBrush, 2.0, false, 3);
                    s.Sub(0, 0, sleeveH + 0.09, 0, 0, h, 2.4);
                    s.ArcXZ(0, 0, h + rPipe, rPipe, 210, 120, RibBrush, 2.8, false, 3);
                    s.ArcXZ(0, 0, h + rPipe, rPipe, 0, 360, RefLineBrush, 1.1, true, 0);
                    s.Dim(0, 0, 0, 0, 0, h, -0.54, 0, 0, $"H={p.Height:0} · DN{p.PipeNominalDia:0}");
                    break;
                }
            }
        }
    }
}
