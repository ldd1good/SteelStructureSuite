using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 参数化管道支吊架三维构建器（参考 HG/T 21629-2021 与 25S402 公开几何构造）。
    /// 采用「主体骨架 × 生根形式 × 配套管卡」三层正交组合，服务三维建模、视口预览与材料算量。
    /// </summary>
    public static class PipeSupportBuilder
    {
        /// <summary>
        /// 判断指定构件类型是否属于管道支吊架/管托/鞍座家族（供原位转二维图与支吊架批处理识别）。
        /// </summary>
        public static bool IsPipeSupportType(ParametricStructureType type)
        {
            int code = (int)type;
            if (code >= (int)ParametricStructureType.PipeCantileverSupport &&
                code <= (int)ParametricStructureType.PipeSwayBraceSnubber)
            {
                return true;
            }
            return type == ParametricStructureType.PipeShoeSupport ||
                   type == ParametricStructureType.PipeSaddleSupport ||
                   type == ParametricStructureType.VesselSupport;
        }

        /// <summary>
        /// 判断指定类型是否属于扩展 8 类工业管道支吊架（ParametricStructureType ID 44–51）。
        /// </summary>
        public static bool IsExtendedPipeSupport(ParametricStructureType type)
        {
            int code = (int)type;
            return code >= (int)ParametricStructureType.PipeSpringHanger
                && code <= (int)ParametricStructureType.PipeSwayBraceSnubber;
        }

        /// <summary>
        /// 扩展 8 类工业管道支吊架（ID 44–51）三维 Solid3d 构建分派入口。
        /// </summary>
        public static List<ObjectId> BuildExtendedPipeSupport3D(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            PipeSupportDesignInput input,
            PipeSupportEngineeringResult result = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!IsExtendedPipeSupport(input.SupportType))
                return new List<ObjectId>();
            return Extended3DSolidBuilders.BuildPipeSupport3D(db, tr, ms, origin, input, result);
        }

        /// <summary>根据公称直径 DN (mm) 返回常用钢管外径 OD (mm)。</summary>
        public static double ResolvePipeOuterDiameter(double dn)
        {
            double d = Math.Max(15.0, dn);
            if (d <= 15) return 21.3;
            if (d <= 20) return 26.9;
            if (d <= 25) return 33.7;
            if (d <= 32) return 42.4;
            if (d <= 40) return 48.3;
            if (d <= 50) return 60.3;
            if (d <= 65) return 76.1;
            if (d <= 80) return 88.9;
            if (d <= 100) return 114.3;
            if (d <= 125) return 141.3;
            if (d <= 150) return 168.3;
            if (d <= 200) return 219.1;
            if (d <= 250) return 273.0;
            if (d <= 300) return 323.9;
            if (d <= 350) return 355.6;
            if (d <= 400) return 406.4;
            if (d <= 450) return 457.0;
            if (d <= 500) return 508.0;
            if (d <= 600) return 610.0;
            return d + 16.0;
        }

        /// <summary>根据公称直径 DN 推荐 U 型管卡圆钢直径 (mm)。</summary>
        public static double ResolveUBoltDia(double dn)
        {
            if (dn <= 50) return 8.0;
            if (dn <= 100) return 10.0;
            if (dn <= 200) return 12.0;
            if (dn <= 350) return 16.0;
            return 20.0;
        }

        /// <summary>计算并排管道沿横梁的 X 坐标列表。</summary>
        public static List<double> ComputePipePositionsX(double xStart, double xEnd, int count, double spacing)
        {
            var xs = new List<double>();
            int n = Math.Max(1, Math.Min(6, count));
            double span = Math.Max(100.0, xEnd - xStart);
            double mid = (xStart + xEnd) * 0.5;

            if (n == 1)
            {
                xs.Add(mid);
                return xs;
            }

            if (spacing > 20.0)
            {
                double total = spacing * (n - 1);
                if (total <= span * 0.92)
                {
                    double x0 = mid - total * 0.5;
                    for (int i = 0; i < n; i++) xs.Add(x0 + i * spacing);
                    return xs;
                }
            }

            // 自动均布（两侧预留边距）
            double margin = Math.Min(150.0, span * 0.16);
            double usable = Math.Max(80.0, span - margin * 2.0);
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / (n - 1);
                xs.Add(xStart + margin + usable * t);
            }
            return xs;
        }

        /// <summary>解析自定义管卡横杆 X 坐标序列化串。</summary>
        public static List<double> ParsePipeClampPositions(string serialized)
        {
            var result = new List<double>();
            if (string.IsNullOrWhiteSpace(serialized)) return result;
            string[] tokens = serialized.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string token in tokens)
            {
                if (double.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && !double.IsNaN(v) && !double.IsInfinity(v))
                    result.Add(v);
            }
            return result;
        }

        /// <summary>格式化自定义管卡横杆 X 坐标为 XData 文本。</summary>
        public static string FormatPipeClampPositions(IList<double> positions)
        {
            if (positions == null || positions.Count == 0) return string.Empty;
            var parts = new List<string>(positions.Count);
            foreach (double v in positions)
                parts.Add(Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture));
            return string.Join(",", parts);
        }

        /// <summary>结合自定义夹点位置与默认均布逻辑，返回各管卡沿横杆的最终局部 X 坐标。</summary>
        public static List<double> ResolvePipePositionsX(SteelStructureParams p, double xStart, double xEnd)
        {
            if (xEnd < xStart)
            {
                double mid = (xStart + xEnd) * 0.5;
                xStart = mid;
                xEnd = mid;
            }
            List<double> xs = ComputePipePositionsX(xStart, xEnd, p != null ? p.PipeCount : 1, p != null ? p.PipeSpacing : 0.0);
            if (p != null && !string.IsNullOrWhiteSpace(p.PipeClampPositionsSerialized))
            {
                List<double> custom = ParsePipeClampPositions(p.PipeClampPositionsSerialized);
                int n = Math.Min(xs.Count, custom.Count);
                for (int i = 0; i < n; i++)
                    xs[i] = Math.Max(xStart, Math.Min(xEnd, custom[i]));
            }
            return xs;
        }

        /// <summary>获取含横杆管卡的管道支吊架在局部坐标系中的横杆有效区间 [xMin, xMax] 与横杆顶面标高 beamTopZ。</summary>
        public static bool TryGetClampBeamRange(
            SteelStructureParams p,
            SectionProfile colProf,
            SectionProfile beamProf,
            out double xMin,
            out double xMax,
            out double beamTopZ)
        {
            xMin = 0.0;
            xMax = 0.0;
            beamTopZ = 0.0;
            if (p == null || p.PipeClamp == PipeClampType.None) return false;

            SectionProfile beam = beamProf ?? colProf ?? SectionCatalogService.GetByName(p.BeamSection) ?? SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile col = colProf ?? beamProf ?? SectionCatalogService.GetByName(p.ColumnSection) ?? beam;
            if (beam == null || col == null) return false;

            double span = Math.Max(p.Span, 250.0);
            double h = Math.Max(p.Height, 250.0);
            double plateT = GetRootPlateThickness(p.SupportRoot, Math.Max(col.H, beam.H));

            switch (p.StructureType)
            {
                case ParametricStructureType.PipeCantileverSupport:
                    xMin = plateT + 60.0;
                    xMax = span - 60.0;
                    beamTopZ = beam.H * 0.5;
                    break;
                case ParametricStructureType.PipeTriangularSupport:
                    xMin = plateT + 60.0;
                    xMax = span - 60.0;
                    beamTopZ = (p.SupportInverted ? 0.0 : h) + beam.H * 0.5;
                    break;
                case ParametricStructureType.PipeLFrameSupport:
                    xMin = col.H * 0.5 + 40.0;
                    xMax = span - 50.0;
                    beamTopZ = (p.SupportInverted ? 0.0 : h) + beam.H * 0.5;
                    break;
                case ParametricStructureType.PipeTFrameSupport:
                    xMin = -span * 0.5 + 50.0;
                    xMax = span * 0.5 - 50.0;
                    beamTopZ = (p.SupportInverted ? 0.0 : h) + beam.H * 0.5;
                    break;
                case ParametricStructureType.PipePortalSupport:
                    xMin = col.H * 0.5 + 40.0;
                    xMax = span - col.H * 0.5 - 40.0;
                    beamTopZ = (p.SupportInverted ? 0.0 : h) + beam.H * 0.5;
                    break;
                case ParametricStructureType.PipeDoubleRodHanger:
                {
                    double rodInset = Math.Min(80.0, span * 0.12);
                    xMin = rodInset + 40.0;
                    xMax = span - rodInset - 40.0;
                    beamTopZ = beam.H * 0.5;
                    break;
                }
                default:
                    return false;
            }

            if (xMax < xMin)
            {
                double mid = (xMin + xMax) * 0.5;
                xMin = mid;
                xMax = mid;
            }
            return true;
        }

        /// <summary>获取各管卡中点在构件局部坐标系中的夹点位置及横杆允许移动区间。</summary>
        public static List<Point3d> GetPipeClampLocalMidpoints(SteelStructureParams p, out double xMin, out double xMax)
        {
            var pts = new List<Point3d>();
            xMin = 0.0;
            xMax = 0.0;
            if (p == null || p.PipeClamp == PipeClampType.None) return pts;
            SectionProfile col = SectionCatalogService.GetByName(p.ColumnSection);
            SectionProfile beam = SectionCatalogService.GetByName(p.BeamSection) ?? col;
            if (!TryGetClampBeamRange(p, col, beam, out xMin, out xMax, out double beamTopZ))
                return pts;
            double r = ResolvePipeOuterDiameter(p.PipeNominalDia) * 0.5;
            double zCenter = beamTopZ + r;
            foreach (double cx in ResolvePipePositionsX(p, xMin, xMax))
                pts.Add(new Point3d(cx, 0.0, zCenter));
            return pts;
        }

        private static double GetRootPlateThickness(SupportRootType root, double refSecH)
        {
            if (root == SupportRootType.WeldedToSteel) return 0.0;
            return refSecH >= 160.0 ? 14.0 : (refSecH >= 100.0 ? 12.0 : 10.0);
        }

        private static double GetRootBoltDia(SupportRootType root, double refSecH)
        {
            if (root == SupportRootType.GroundAnchorPlate) return refSecH >= 160.0 ? 20.0 : 16.0;
            if (root == SupportRootType.WallChemicalPlate) return refSecH >= 160.0 ? 16.0 : 12.0;
            return refSecH >= 160.0 ? 16.0 : 12.0;
        }

        // ==================== 一、三维实体构建 ====================

        public static void BuildParts(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            SectionProfile colProf,
            SectionProfile beamProf,
            SectionProfile braceProf,
            SteelStructureParams p)
        {
            if (parts == null || p == null) return;

            double span = Math.Max(p.Span, 250.0);
            double h = Math.Max(p.Height, 250.0);
            SectionProfile beam = beamProf ?? colProf;
            SectionProfile col = colProf ?? beamProf;
            SectionProfile brace = braceProf ?? beam;
            double plateT = GetRootPlateThickness(p.SupportRoot, Math.Max(col.H, beam.H));

            switch (p.StructureType)
            {
                case ParametricStructureType.PipeCantileverSupport:
                {
                    // X=0 为墙面/钢柱生根面，横梁沿 +X 悬挑
                    double startX = plateT;
                    SteelStructureBuilder.AddMember(parts, "悬臂横梁", beam,
                        new Point3d(startX, 0, 0), new Point3d(span, 0, 0));

                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddWallRootPlate(parts, new Point3d(0, 0, 0), beam, plateT, p.SupportRoot);
                    }

                    AddClampsOnBeam(parts, p, beam, startX + 60.0, span - 60.0, beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeTriangularSupport:
                {
                    double startX = plateT;
                    double beamZ = p.SupportInverted ? 0.0 : h;
                    double braceRootZ = p.SupportInverted ? h : 0.0;
                    double braceEndX = Math.Max(startX + 120.0, span * 0.86);
                    double braceEndZ = p.SupportInverted ? beamZ + beam.H * 0.45 : beamZ - beam.H * 0.45;

                    SteelStructureBuilder.AddMember(parts, "三角架横梁", beam,
                        new Point3d(startX, 0, beamZ), new Point3d(span, 0, beamZ));
                    SteelStructureBuilder.AddMember(parts, p.SupportInverted ? "三角架斜拉杆" : "三角架斜撑", brace,
                        new Point3d(startX, 0, braceRootZ), new Point3d(braceEndX, 0, braceEndZ));

                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddWallRootPlate(parts, new Point3d(0, 0, beamZ), beam, plateT, p.SupportRoot);
                        AddWallRootPlate(parts, new Point3d(0, 0, braceRootZ), brace, plateT, p.SupportRoot);
                    }

                    AddClampsOnBeam(parts, p, beam, startX + 60.0, span - 60.0, beamZ + beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeLFrameSupport:
                {
                    // SupportInverted=false: 地面生根立起，顶部横担；true: 顶板吊挂向下，底部横担
                    if (!p.SupportInverted)
                    {
                        SteelStructureBuilder.AddMember(parts, "L形架立柱", col,
                            new Point3d(0, 0, plateT), new Point3d(0, 0, h));
                        SteelStructureBuilder.AddMember(parts, "L形架横担", beam,
                            new Point3d(0, 0, h), new Point3d(span, 0, h));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, 0), col, plateT, p.SupportRoot, topMounted: false);

                        AddClampsOnBeam(parts, p, beam, col.H * 0.5 + 40.0, span - 50.0, h + beam.H * 0.5);
                    }
                    else
                    {
                        SteelStructureBuilder.AddMember(parts, "倒L形架立杆", col,
                            new Point3d(0, 0, 0), new Point3d(0, 0, Math.Max(80.0, h - plateT)));
                        SteelStructureBuilder.AddMember(parts, "倒L形架横担", beam,
                            new Point3d(0, 0, 0), new Point3d(span, 0, 0));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, h), col, plateT, p.SupportRoot, topMounted: true);

                        AddClampsOnBeam(parts, p, beam, col.H * 0.5 + 40.0, span - 50.0, beam.H * 0.5);
                    }
                    break;
                }

                case ParametricStructureType.PipeTFrameSupport:
                {
                    double halfSpan = span * 0.5;
                    if (!p.SupportInverted)
                    {
                        SteelStructureBuilder.AddMember(parts, "T形架立柱", col,
                            new Point3d(0, 0, plateT), new Point3d(0, 0, h));
                        SteelStructureBuilder.AddMember(parts, "T形架横担", beam,
                            new Point3d(-halfSpan, 0, h), new Point3d(halfSpan, 0, h));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, 0), col, plateT, p.SupportRoot, topMounted: false);

                        AddClampsOnBeam(parts, p, beam, -halfSpan + 50.0, halfSpan - 50.0, h + beam.H * 0.5);
                    }
                    else
                    {
                        SteelStructureBuilder.AddMember(parts, "倒T形架立杆", col,
                            new Point3d(0, 0, 0), new Point3d(0, 0, Math.Max(80.0, h - plateT)));
                        SteelStructureBuilder.AddMember(parts, "倒T形架横担", beam,
                            new Point3d(-halfSpan, 0, 0), new Point3d(halfSpan, 0, 0));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, h), col, plateT, p.SupportRoot, topMounted: true);

                        AddClampsOnBeam(parts, p, beam, -halfSpan + 50.0, halfSpan - 50.0, beam.H * 0.5);
                    }
                    break;
                }

                case ParametricStructureType.PipePortalSupport:
                {
                    if (!p.SupportInverted)
                    {
                        SteelStructureBuilder.AddMember(parts, "门架左立柱", col,
                            new Point3d(0, 0, plateT), new Point3d(0, 0, h));
                        SteelStructureBuilder.AddMember(parts, "门架右立柱", col,
                            new Point3d(span, 0, plateT), new Point3d(span, 0, h));
                        SteelStructureBuilder.AddMember(parts, "门架横梁", beam,
                            new Point3d(0, 0, h), new Point3d(span, 0, h));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        {
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, 0), col, plateT, p.SupportRoot, topMounted: false);
                            AddHorizontalRootPlate(parts, new Point3d(span, 0, 0), col, plateT, p.SupportRoot, topMounted: false);
                        }

                        AddClampsOnBeam(parts, p, beam, col.H * 0.5 + 40.0, span - col.H * 0.5 - 40.0, h + beam.H * 0.5);
                    }
                    else
                    {
                        double colTop = Math.Max(80.0, h - plateT);
                        SteelStructureBuilder.AddMember(parts, "倒门架左立杆", col,
                            new Point3d(0, 0, 0), new Point3d(0, 0, colTop));
                        SteelStructureBuilder.AddMember(parts, "倒门架右立杆", col,
                            new Point3d(span, 0, 0), new Point3d(span, 0, colTop));
                        SteelStructureBuilder.AddMember(parts, "倒门架横梁", beam,
                            new Point3d(0, 0, 0), new Point3d(span, 0, 0));

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        {
                            AddHorizontalRootPlate(parts, new Point3d(0, 0, h), col, plateT, p.SupportRoot, topMounted: true);
                            AddHorizontalRootPlate(parts, new Point3d(span, 0, h), col, plateT, p.SupportRoot, topMounted: true);
                        }

                        AddClampsOnBeam(parts, p, beam, col.H * 0.5 + 40.0, span - col.H * 0.5 - 40.0, beam.H * 0.5);
                    }
                    break;
                }

                case ParametricStructureType.PipeSingleRodHanger:
                {
                    // 单杆吊架：顶部生根(Z=h) + 竖直全螺纹吊杆 + 底部光滑旋转抱箍(管中心在 Z=0)
                    double dn = Math.Max(15.0, p.PipeNominalDia);
                    double od = ResolvePipeOuterDiameter(dn);
                    double rPipe = od * 0.5;
                    double rodDia = Math.Max(10.0, ResolveUBoltDia(dn) + 2.0);
                    double rodR = rodDia * 0.5;
                    double bandT = Math.Max(4.0, rodDia * 0.45);
                    double bandW = Math.Max(28.0, rodDia * 2.5);
                    double topLugZ = rPipe + bandT + 28.0;
                    double rodTopZ = Math.Max(topLugZ + 80.0, h - plateT);

                    // 顶部生根锚板 + 螺栓
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddHorizontalRootPlate(parts, new Point3d(0, 0, h), new SectionProfile { H = 80, B = 80 }, plateT, p.SupportRoot, topMounted: true);
                    }

                    // 竖直全螺纹吊杆 + 上下调节螺母
                    AddCylinderPart(parts, "全螺纹吊杆", $"M{rodDia:0}x{(rodTopZ - topLugZ):0}",
                        new Point3d(0, 0, topLugZ), new Point3d(0, 0, rodTopZ), rodR);
                    AddCylinderPart(parts, "调节螺母", $"M{rodDia:0}",
                        new Point3d(0, 0, topLugZ + 12.0), new Point3d(0, 0, topLugZ + 12.0 + rodDia * 0.9), rodDia * 0.95);
                    AddCylinderPart(parts, "调节螺母", $"M{rodDia:0}",
                        new Point3d(0, 0, rodTopZ - rodDia * 1.2), new Point3d(0, 0, rodTopZ - rodDia * 0.3), rodDia * 0.95);

                    // 底部光滑 360° 旋转抱箍（ACIS 原生 CreateRevolvedSolid，零接缝）
                    Solid3d band = CreateRevolvedRectArcSolid(
                        Point3d.Origin, -Vector3d.YAxis, Vector3d.XAxis,
                        rPipe + 1.0, bandT, bandW, 0.0, Math.PI * 2.0);
                    if (band != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = band,
                            RoleName = "单杆吊架管夹",
                            SectionName = $"管夹 DN{dn:0}",
                            IsPlate = true,
                            StartPt = new Point3d(-rPipe, 0, 0),
                            EndPt = new Point3d(rPipe, 0, 0),
                            ArcMeta = new SteelStructureBuilder.ArcCurveMeta
                            {
                                Center = Point3d.Origin,
                                AxisNormal = -Vector3d.YAxis,
                                ZeroAngleDir = Vector3d.XAxis,
                                InnerRadius = rPipe + 1.0,
                                OuterRadius = rPipe + 1.0 + bandT,
                                WidthAlongAxis = bandW,
                                StartAngleRad = 0.0,
                                SweepAngleRad = Math.PI * 2.0,
                                IsCircularTube = false
                            }
                        });
                    }
                    // 顶部吊耳连接块
                    AddBoxPart(parts, "管夹吊耳", $"PL{bandT * 2:0}x{bandW:0}x40",
                        new Point3d(0, 0, rPipe + bandT + 14.0), bandT * 2.5, bandW, 34.0);
                    break;
                }

                case ParametricStructureType.PipeDoubleRodHanger:
                {
                    // 双杆吊架：顶部左右双生根(Z=h) + 双全螺纹吊杆 + 底部槽钢/角钢横担(Z=0) + 配套管卡
                    double rodDia = Math.Max(10.0, ResolveUBoltDia(p.PipeNominalDia) + 2.0);
                    double rodR = rodDia * 0.5;
                    double rodTopZ = Math.Max(120.0, h - plateT);
                    double rodBotZ = -beam.H * 0.5 - 30.0;
                    double rodInset = Math.Min(80.0, span * 0.12);

                    SteelStructureBuilder.AddMember(parts, "双杆吊架横担", beam,
                        new Point3d(0, 0, 0), new Point3d(span, 0, 0));

                    foreach (double rx in new[] { rodInset, span - rodInset })
                    {
                        AddCylinderPart(parts, "全螺纹吊杆", $"M{rodDia:0}x{(rodTopZ - rodBotZ):0}",
                            new Point3d(rx, 0, rodBotZ), new Point3d(rx, 0, rodTopZ), rodR);
                        // 横担下方锁紧螺母
                        AddCylinderPart(parts, "锁紧螺母", $"M{rodDia:0}",
                            new Point3d(rx, 0, -beam.H * 0.5 - rodDia * 1.1),
                            new Point3d(rx, 0, -beam.H * 0.5), rodDia * 0.95);

                        if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        {
                            AddHorizontalRootPlate(parts, new Point3d(rx, 0, h), new SectionProfile { H = 80, B = 80 }, plateT, p.SupportRoot, topMounted: true);
                        }
                    }

                    AddClampsOnBeam(parts, p, beam, rodInset + 40.0, span - rodInset - 40.0, beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeTrunnionSupport:
                {
                    // 直管/弯头耳轴支腿（HG F2/F3）：竖直圆管支腿 + 底板 + 顶部真实圆柱相贯弧口
                    double dn = Math.Max(50.0, p.PipeNominalDia);
                    double mainOd = ResolvePipeOuterDiameter(dn);
                    double mainR = mainOd * 0.5;
                    double legOd = Math.Min(mainOd * 0.85, Math.Max(48.0, col.H));
                    double legR = legOd * 0.5;
                    double legWall = Math.Max(3.5, Math.Min(legR * 0.3, col.Tw > 1.0 ? col.Tw : 5.0));

                    // 竖直空心圆管支腿（先伸到主管中心高度，再用水平主管圆柱精确相贯求差）
                    double topCutZ = h;
                    double rawTopZ = topCutZ + mainR * 0.6;
                    double legH = Math.Max(100.0, rawTopZ - plateT);

                    Solid3d legSolid = CreateHollowCylinderZ(new Point3d(0, 0, plateT), legR, legR - legWall, legH);
                    if (legSolid != null)
                    {
                        // 用水平主管外轮廓圆柱精确切出光滑马鞍相贯弧口
                        try
                        {
                            using (Solid3d pipeCutter = new Solid3d())
                            {
                                pipeCutter.SetDatabaseDefaults();
                                pipeCutter.CreateFrustum(legOd * 3.0, mainR, mainR, mainR);
                                pipeCutter.TransformBy(Matrix3d.AlignCoordinateSystem(
                                    Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                                    new Point3d(0, 0, topCutZ + mainR), Vector3d.XAxis, Vector3d.ZAxis, Vector3d.YAxis));
                                legSolid.BooleanOperation(BooleanOperationType.BoolSubtract, pipeCutter);
                            }
                        }
                        catch { }

                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = legSolid,
                            RoleName = "耳轴圆管支腿",
                            SectionName = $"P{legOd:0}x{legWall:0.#}",
                            Section = col,
                            IsPlate = false,
                            StartPt = new Point3d(0, 0, plateT),
                            EndPt = new Point3d(0, 0, topCutZ)
                        });
                    }

                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddHorizontalRootPlate(parts, Point3d.Origin, new SectionProfile { H = legOd, B = legOd }, plateT, p.SupportRoot, topMounted: false);
                    }
                    break;
                }

                case ParametricStructureType.PipeAdjustableSupport:
                {
                    // 可调管道支架（HG H1/H2）：底板 + 外套圆管 + 调节丝杆 + 调节螺母 + 顶部原生旋转光滑弧形托板
                    double dn = Math.Max(50.0, p.PipeNominalDia);
                    double mainOd = ResolvePipeOuterDiameter(dn);
                    double mainR = mainOd * 0.5;
                    double sleeveOd = Math.Max(60.0, Math.Min(mainOd * 0.65, col.H));
                    double sleeveR = sleeveOd * 0.5;
                    double screwR = Math.Max(14.0, sleeveR * 0.42);
                    double saddleT = Math.Max(8.0, plateT * 0.75);
                    double saddleLen = Math.Max(140.0, Math.Min(300.0, mainOd * 0.9));

                    double totalH = Math.Max(200.0, h);
                    double sleeveTopZ = plateT + (totalH - plateT) * 0.62;
                    double screwTopZ = totalH - saddleT;

                    // 外套圆管底座
                    AddCylinderPart(parts, "可调架外套管", $"P{sleeveOd:0}x5",
                        new Point3d(0, 0, plateT), new Point3d(0, 0, sleeveTopZ), sleeveR);
                    // 调节丝杆
                    AddCylinderPart(parts, "调节丝杆", $"Tr{screwR * 2:0}x{(screwTopZ - sleeveTopZ):0}",
                        new Point3d(0, 0, sleeveTopZ), new Point3d(0, 0, screwTopZ), screwR);
                    // 调节大螺母
                    AddCylinderPart(parts, "调节螺母", $"Tr{screwR * 2:0}",
                        new Point3d(0, 0, sleeveTopZ), new Point3d(0, 0, sleeveTopZ + 28.0), screwR * 1.65);

                    // 顶部 120° 光滑旋转弧形鞍托板（ACIS 原生 CreateRevolvedSolid，严密贴合管道外径）
                    double pipeCenterZ = totalH + mainR;
                    double halfWrap = 60.0 * Math.PI / 180.0; // 共 120° 包角，底部中心位于 -90° (-π/2)
                    Solid3d saddle = CreateRevolvedRectArcSolid(
                        new Point3d(0, 0, pipeCenterZ), -Vector3d.YAxis, Vector3d.XAxis,
                        mainR, saddleT, saddleLen, -Math.PI * 0.5 - halfWrap, halfWrap * 2.0);
                    if (saddle != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = saddle,
                            RoleName = "弧形管托板",
                            SectionName = $"PL{saddleT:0}x{saddleLen:0} (DN{dn:0})",
                            IsPlate = true,
                            StartPt = new Point3d(0, -saddleLen * 0.5, totalH),
                            EndPt = new Point3d(0, saddleLen * 0.5, totalH),
                            ArcMeta = new SteelStructureBuilder.ArcCurveMeta
                            {
                                Center = new Point3d(0, 0, pipeCenterZ),
                                AxisNormal = -Vector3d.YAxis,
                                ZeroAngleDir = Vector3d.XAxis,
                                InnerRadius = mainR,
                                OuterRadius = mainR + saddleT,
                                WidthAlongAxis = saddleLen,
                                StartAngleRad = -Math.PI * 0.5 - halfWrap,
                                SweepAngleRad = halfWrap * 2.0,
                                IsCircularTube = false
                            }
                        });
                    }

                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddHorizontalRootPlate(parts, Point3d.Origin, new SectionProfile { H = sleeveOd, B = sleeveOd }, plateT, p.SupportRoot, topMounted: false);
                    }
                    break;
                }

                // ---- 扩展 8 类工业管道支吊架 (ID 44–51)：构件库一体化三维建模 ----
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                {
                    bool isConst = p.StructureType == ParametricStructureType.PipeConstantSpringHanger;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 200.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double pipeR = od * 0.5;
                    double totalH = Math.Max(600.0, h);
                    double rodDia = Math.Max(14.0, ResolveUBoltDia(dn) + 4.0);
                    double casingR = Math.Max(rodDia * 2.6, isConst ? 85.0 : 65.0);
                    double casingH = Math.Max(180.0, Math.Min(totalH * 0.30, p.Length > 100.0 ? p.Length : 320.0));
                    double flangeT = Math.Max(12.0, plateT);
                    double casingCenterZ = pipeR + Math.Max(220.0, totalH * 0.52);
                    double casingBotZ = casingCenterZ - casingH * 0.5;
                    double casingTopZ = casingCenterZ + casingH * 0.5;
                    double topZ = Math.Max(casingTopZ + 180.0, totalH);

                    // 弹簧箱/弹簧筒主体
                    if (isConst)
                    {
                        AddBoxPart(parts, "恒力弹簧主箱体", $"PH/LH {casingR * 2.2:0}x{casingR * 1.8:0}x{casingH:0}",
                            new Point3d(0, 0, casingCenterZ), casingR * 2.4, casingR * 1.8, casingH);
                        AddBoxPart(parts, "恒力杠杆摇臂", $"PL{flangeT:0}x{casingR * 2.8:0}",
                            new Point3d(casingR * 0.6, 0, casingBotZ - 35.0), casingR * 2.8, casingR * 0.6, 48.0);
                    }
                    else
                    {
                        AddCylinderPart(parts, "可变弹簧外筒", $"VS/TD Ø{casingR * 2:0}x{casingH:0}",
                            new Point3d(0, 0, casingBotZ), new Point3d(0, 0, casingTopZ), casingR);
                    }
                    // 顶底法兰端盖
                    AddCylinderPart(parts, "弹簧顶法兰", $"PL{flangeT:0} Ø{(casingR + 20) * 2:0}",
                        new Point3d(0, 0, casingTopZ), new Point3d(0, 0, casingTopZ + flangeT), casingR + 20.0);
                    AddCylinderPart(parts, "弹簧底法兰", $"PL{flangeT:0} Ø{(casingR + 20) * 2:0}",
                        new Point3d(0, 0, casingBotZ - flangeT), new Point3d(0, 0, casingBotZ), casingR + 20.0);
                    // 上下吊杆与花篮螺母
                    AddCylinderPart(parts, "上部生根吊杆", $"M{rodDia:0}",
                        new Point3d(0, 0, casingTopZ + flangeT), new Point3d(0, 0, topZ), rodDia * 0.5);
                    AddCylinderPart(parts, "下部承重吊杆", $"M{rodDia:0}",
                        new Point3d(0, 0, pipeR + 20.0), new Point3d(0, 0, casingBotZ - flangeT), rodDia * 0.5);
                    AddCylinderPart(parts, "调节花篮螺母", $"M{rodDia:0} 花篮",
                        new Point3d(0, 0, pipeR + 60.0), new Point3d(0, 0, pipeR + 130.0), rodDia * 0.95);
                    // 底部双螺栓管夹环
                    Solid3d clampRing = CreateRevolvedRectArcSolid(
                        Point3d.Origin, -Vector3d.YAxis, Vector3d.XAxis,
                        pipeR, Math.Max(8.0, flangeT * 0.7), Math.Max(45.0, rodDia * 2.5),
                        0.0, Math.PI * 2.0);
                    if (clampRing != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = clampRing,
                            RoleName = "弹簧吊架管夹",
                            SectionName = $"DN{dn:0} 抱箍",
                            IsPlate = true,
                            StartPt = new Point3d(0, -25, 0),
                            EndPt = new Point3d(0, 25, 0)
                        });
                    }
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        AddHorizontalRootPlate(parts, new Point3d(0, 0, topZ),
                            new SectionProfile { H = casingR * 2.0, B = casingR * 2.0 }, flangeT, p.SupportRoot, topMounted: true);
                    }
                    break;
                }

                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                {
                    bool isAnchor = p.StructureType == ParametricStructureType.PipeAnchorFixedSupport;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double pipeR = od * 0.5;
                    double shoeH = Math.Max(100.0, h);
                    double shoeL = Math.Max(220.0, p.Length > 100.0 ? p.Length : 360.0);
                    double baseW = Math.Max(od + 160.0, span);
                    double t = Math.Max(12.0, p.SubHeight > 6.0 && p.SubHeight <= 40.0 ? p.SubHeight : plateT);

                    // 底板
                    AddBoxPart(parts, isAnchor ? "固定支座底板" : "导向支座底板", $"PL{t:0}x{baseW:0}x{shoeL:0}",
                        new Point3d(0, 0, t * 0.5), baseW, shoeL, t);
                    // 管托腹板
                    double webH = Math.Max(60.0, shoeH - t);
                    AddBoxPart(parts, "管托承重腹板", $"PL{t:0}x{shoeL:0}x{webH:0}",
                        new Point3d(0, 0, t + webH * 0.5), t, shoeL * 0.9, webH);
                    // 左右导向/限位挡板
                    double guideX = Math.Max(pipeR * 0.72, baseW * 0.34);
                    double guideH = isAnchor ? webH + pipeR * 0.75 : Math.Max(80.0, webH * 0.85);
                    AddBoxPart(parts, isAnchor ? "左侧固定挡板" : "左侧导向挡板", $"PL{t:0}x{shoeL * 0.75:0}x{guideH:0}",
                        new Point3d(-guideX, 0, t + guideH * 0.5), t * 1.2, shoeL * 0.75, guideH);
                    AddBoxPart(parts, isAnchor ? "右侧固定挡板" : "右侧导向挡板", $"PL{t:0}x{shoeL * 0.75:0}x{guideH:0}",
                        new Point3d(guideX, 0, t + guideH * 0.5), t * 1.2, shoeL * 0.75, guideH);
                    if (isAnchor)
                    {
                        // 固定支架前后止推挡板 + 抱箍压板
                        AddBoxPart(parts, "轴向止推挡板(前)", $"PL{t:0}x{baseW * 0.65:0}x{webH:0}",
                            new Point3d(0, shoeL * 0.42, t + webH * 0.5), baseW * 0.65, t, webH);
                        AddBoxPart(parts, "轴向止推挡板(后)", $"PL{t:0}x{baseW * 0.65:0}x{webH:0}",
                            new Point3d(0, -shoeL * 0.42, t + webH * 0.5), baseW * 0.65, t, webH);
                    }
                    // 顶部弧形鞍托板
                    Solid3d arcSaddle = CreateRevolvedRectArcSolid(
                        new Point3d(0, 0, shoeH + pipeR), -Vector3d.YAxis, Vector3d.XAxis,
                        pipeR, t * 0.8, shoeL * 0.92, -Math.PI * 0.5 - Math.PI / 3.0, Math.PI * 2.0 / 3.0);
                    if (arcSaddle != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = arcSaddle,
                            RoleName = isAnchor ? "固定鞍形抱板" : "导向管托弧板",
                            SectionName = $"PL{t * 0.8:0} (DN{dn:0})",
                            IsPlate = true,
                            StartPt = new Point3d(0, -shoeL * 0.45, shoeH),
                            EndPt = new Point3d(0, shoeL * 0.45, shoeH)
                        });
                    }
                    break;
                }

                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                {
                    bool isCryo = p.StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double pipeR = od * 0.5;
                    double shoeH = Math.Max(120.0, h);
                    double shoeL = Math.Max(260.0, p.Length > 100.0 ? p.Length : 420.0);
                    double baseW = Math.Max(od * 1.15, span);
                    double t = Math.Max(10.0, plateT);
                    double insulT = isCryo ? Math.Max(60.0, p.SubHeight > 30.0 ? p.SubHeight : 100.0) : 0.0;

                    // 底部滑板 + PTFE/不锈钢摩擦副板
                    AddBoxPart(parts, isCryo ? "保冷管托钢底板" : "不锈钢镜面底板", $"PL{t:0}x{baseW:0}x{shoeL:0}",
                        new Point3d(0, 0, t * 0.5), baseW, shoeL, t);
                    AddBoxPart(parts, isCryo ? "低摩擦滑移垫板" : "PTFE聚四氟乙烯滑板", $"PTFE6x{baseW * 0.82:0}x{shoeL * 0.82:0}",
                        new Point3d(0, 0, t + 4.0), baseW * 0.82, shoeL * 0.82, 8.0);
                    double bodyBotZ = t + 8.0;
                    double bodyH = Math.Max(60.0, shoeH - bodyBotZ);
                    if (isCryo)
                    {
                        // 高密度 PIR/红松木保冷块 + 双侧紧固钢箍
                        AddBoxPart(parts, "PIR高密度保冷块", $"PIR{insulT:0}x{baseW * 0.88:0}x{shoeL * 0.88:0}",
                            new Point3d(0, 0, bodyBotZ + bodyH * 0.5), baseW * 0.88, shoeL * 0.88, bodyH);
                        AddBoxPart(parts, "防冷桥钢抱箍(前)", $"PL{t:0}x{baseW * 0.92:0}",
                            new Point3d(0, shoeL * 0.30, bodyBotZ + bodyH * 0.5), baseW * 0.92, 42.0, bodyH * 0.85);
                        AddBoxPart(parts, "防冷桥钢抱箍(后)", $"PL{t:0}x{baseW * 0.92:0}",
                            new Point3d(0, -shoeL * 0.30, bodyBotZ + bodyH * 0.5), baseW * 0.92, 42.0, bodyH * 0.85);
                    }
                    else
                    {
                        // T 形双腹板加劲滑托
                        AddBoxPart(parts, "PTFE管托主腹板", $"PL{t:0}x{shoeL * 0.88:0}x{bodyH:0}",
                            new Point3d(0, 0, bodyBotZ + bodyH * 0.5), t, shoeL * 0.88, bodyH);
                        AddBoxPart(parts, "管托端加劲肋(前)", $"PL{t:0}x{baseW * 0.55:0}x{bodyH:0}",
                            new Point3d(0, shoeL * 0.36, bodyBotZ + bodyH * 0.5), baseW * 0.55, t, bodyH);
                        AddBoxPart(parts, "管托端加劲肋(后)", $"PL{t:0}x{baseW * 0.55:0}x{bodyH:0}",
                            new Point3d(0, -shoeL * 0.36, bodyBotZ + bodyH * 0.5), baseW * 0.55, t, bodyH);
                    }
                    Solid3d shoeArc = CreateRevolvedRectArcSolid(
                        new Point3d(0, 0, shoeH + pipeR), -Vector3d.YAxis, Vector3d.XAxis,
                        pipeR, Math.Max(8.0, t * 0.8), shoeL * 0.9, -Math.PI * 0.5 - Math.PI / 3.0, Math.PI * 2.0 / 3.0);
                    if (shoeArc != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = shoeArc,
                            RoleName = isCryo ? "保冷内鞍板" : "管托弧形鞍板",
                            SectionName = $"PL{t:0} (DN{dn:0})",
                            IsPlate = true,
                            StartPt = new Point3d(0, -shoeL * 0.45, shoeH),
                            EndPt = new Point3d(0, shoeL * 0.45, shoeH)
                        });
                    }
                    break;
                }

                case ParametricStructureType.PipeRiserClampSupport:
                {
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double pipeR = od * 0.5;
                    double clampW = Math.Max(od + 280.0, span);
                    double clampH = Math.Max(80.0, Math.Min(220.0, h));
                    double bandT = Math.Max(12.0, plateT);

                    // 垂直立管环箍（绕 Z 轴）
                    Solid3d riserBand = CreateRevolvedRectArcSolid(
                        new Point3d(0, 0, clampH * 0.5), Vector3d.ZAxis, Vector3d.XAxis,
                        pipeR, bandT, clampH, 0.0, Math.PI * 2.0);
                    if (riserBand != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = riserBand,
                            RoleName = "立管承重环箍",
                            SectionName = $"F1/F4 PL{bandT:0}x{clampH:0} (DN{dn:0})",
                            IsPlate = true,
                            StartPt = new Point3d(0, 0, 0),
                            EndPt = new Point3d(0, 0, clampH)
                        });
                    }
                    // 两侧悬臂支承耳板
                    double earLen = Math.Max(120.0, (clampW - od) * 0.5);
                    AddBoxPart(parts, "立管支承耳板(左)", $"PL{bandT * 2:0}x{earLen:0}x{clampH:0}",
                        new Point3d(-(pipeR + earLen * 0.5), 0, clampH * 0.5), earLen, bandT * 2.2, clampH);
                    AddBoxPart(parts, "立管支承耳板(右)", $"PL{bandT * 2:0}x{earLen:0}x{clampH:0}",
                        new Point3d(pipeR + earLen * 0.5, 0, clampH * 0.5), earLen, bandT * 2.2, clampH);
                    // 两侧防滑焊块（支耳）
                    AddBoxPart(parts, "立管防滑焊块(前)", $"PL{bandT:0}x50x{clampH * 0.7:0}",
                        new Point3d(0, pipeR + bandT * 0.5, clampH + 20.0), 40.0, bandT * 1.5, 40.0);
                    AddBoxPart(parts, "立管防滑焊块(后)", $"PL{bandT:0}x50x{clampH * 0.7:0}",
                        new Point3d(0, -(pipeR + bandT * 0.5), clampH + 20.0), 40.0, bandT * 1.5, 40.0);
                    break;
                }

                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double pipeR = od * 0.5;
                    double braceL = Math.Max(500.0, span);
                    double tubeR = Math.Max(24.0, Math.Min(65.0, col.H * 0.4));
                    double clevisT = Math.Max(14.0, plateT);

                    // 墙/柱侧生根底板与铰接耳座（位于 X=0）
                    AddBoxPart(parts, "拉撑生根底板", $"PL{clevisT:0}x240x240",
                        new Point3d(clevisT * 0.5, 0, 0), clevisT, 240.0, 240.0);
                    AddBoxPart(parts, "后端球铰耳座", $"PL{clevisT:0}x90x100",
                        new Point3d(clevisT + 45.0, 0, 0), 90.0, 60.0, 100.0);
                    // 中央刚性拉撑套筒与伸缩拉杆（沿 +X）
                    double bodyStart = clevisT + 80.0;
                    double bodyEnd = Math.Max(bodyStart + 180.0, braceL - pipeR - 90.0);
                    double midX = (bodyStart + bodyEnd) * 0.5;
                    AddCylinderPart(parts, "刚性拉撑主套筒", $"A6/B4 Ø{tubeR * 2:0}",
                        new Point3d(bodyStart + (bodyEnd - bodyStart) * 0.15, 0, 0),
                        new Point3d(bodyEnd - (bodyEnd - bodyStart) * 0.15, 0, 0), tubeR);
                    AddCylinderPart(parts, "调节拉杆与球铰轴", $"M{tubeR:0}",
                        new Point3d(clevisT + 40.0, 0, 0),
                        new Point3d(braceL - pipeR, 0, 0), tubeR * 0.52);
                    // 管端管夹环（管心位于 X = braceL）
                    Solid3d pipeBand = CreateRevolvedRectArcSolid(
                        new Point3d(braceL, 0, 0), -Vector3d.YAxis, Vector3d.XAxis,
                        pipeR, Math.Max(10.0, clevisT * 0.75), 60.0, 0.0, Math.PI * 2.0);
                    if (pipeBand != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = pipeBand,
                            RoleName = "拉撑管端抱箍",
                            SectionName = $"DN{dn:0} 管夹",
                            IsPlate = true,
                            StartPt = new Point3d(braceL, -30, 0),
                            EndPt = new Point3d(braceL, 30, 0)
                        });
                    }
                    break;
                }
            }
        }

        /// <summary>墙面生根构造（锚板位于 YZ 平面 [0, plateT]，螺栓/锚筋向 -X 伸入墙体）。</summary>
        private static void AddWallRootPlate(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d centerOnWall,
            SectionProfile sec,
            double plateT,
            SupportRootType root)
        {
            double sizeZ = Math.Max(sec.H + 140.0, 200.0);
            double sizeY = Math.Max(sec.B + 140.0, 200.0);
            string role = root == SupportRootType.EmbeddedPlate ? "墙面预埋钢板" : "墙面生根锚板";

            Solid3d plate = new Solid3d();
            plate.SetDatabaseDefaults();
            plate.CreateBox(plateT, sizeY, sizeZ);
            plate.TransformBy(Matrix3d.Displacement(
                centerOnWall + new Vector3d(plateT * 0.5, 0, 0) - Point3d.Origin));

            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = plate,
                RoleName = role,
                SectionName = $"PL{plateT:0}x{sizeY:0}x{sizeZ:0}",
                IsPlate = true,
                StartPt = centerOnWall,
                EndPt = centerOnWall + new Vector3d(plateT, 0, 0)
            });

            // 4 颗膨胀/化学螺栓或预埋锚筋（沿 X 方向布置）
            double dia = GetRootBoltDia(root, sec.H);
            double anchorLen = root == SupportRootType.EmbeddedPlate ? 180.0 : 120.0;
            double iy = sizeY * 0.5 - 40.0;
            double iz = sizeZ * 0.5 - 40.0;
            string boltRole = GetRootFastenerRole(root);
            string boltSec = GetRootFastenerSpec(root, dia, anchorLen);

            foreach (double sy in new[] { -1.0, 1.0 })
            {
                foreach (double sz in new[] { -1.0, 1.0 })
                {
                    Point3d p0 = centerOnWall + new Vector3d(-anchorLen, sy * iy, sz * iz);
                    Point3d p1 = centerOnWall + new Vector3d(plateT + (root == SupportRootType.EmbeddedPlate ? 0.0 : 28.0), sy * iy, sz * iz);
                    AddCylinderPart(parts, boltRole, boltSec, p0, p1, dia * 0.5);
                }
            }
        }

        /// <summary>水平生根构造（地面底板位于 [0, plateT] 或顶面锚板位于 [h-plateT, h]）。</summary>
        private static void AddHorizontalRootPlate(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            Point3d faceCenter,
            SectionProfile sec,
            double plateT,
            SupportRootType root,
            bool topMounted)
        {
            double sizeX = Math.Max(sec.H + 140.0, 200.0);
            double sizeY = Math.Max(sec.B + 140.0, 200.0);
            string role = root == SupportRootType.EmbeddedPlate
                ? (topMounted ? "顶面预埋钢板" : "地面预埋钢板")
                : (topMounted ? "顶面生根锚板" : "柱脚锚固底板");

            Point3d bottomCenter = topMounted
                ? faceCenter - new Vector3d(0, 0, plateT)
                : faceCenter;
            SteelStructureBuilder.AddBasePlate(parts, role, bottomCenter, sizeX, sizeY, plateT);

            double dia = GetRootBoltDia(root, sec.H);
            double anchorLen = root == SupportRootType.EmbeddedPlate ? 180.0
                : (root == SupportRootType.GroundAnchorPlate ? 200.0 : 120.0);
            double ix = sizeX * 0.5 - 40.0;
            double iy = sizeY * 0.5 - 40.0;
            string boltRole = GetRootFastenerRole(root);
            string boltSec = GetRootFastenerSpec(root, dia, anchorLen);
            double protrude = root == SupportRootType.EmbeddedPlate ? 0.0 : 32.0;

            foreach (double sx in new[] { -1.0, 1.0 })
            {
                foreach (double sy in new[] { -1.0, 1.0 })
                {
                    Point3d p0, p1;
                    if (topMounted)
                    {
                        p0 = faceCenter + new Vector3d(sx * ix, sy * iy, -plateT - protrude);
                        p1 = faceCenter + new Vector3d(sx * ix, sy * iy, anchorLen);
                    }
                    else
                    {
                        p0 = faceCenter + new Vector3d(sx * ix, sy * iy, -anchorLen);
                        p1 = faceCenter + new Vector3d(sx * ix, sy * iy, plateT + protrude);
                    }
                    AddCylinderPart(parts, boltRole, boltSec, p0, p1, dia * 0.5);
                }
            }
        }

        private static string GetRootFastenerRole(SupportRootType root)
        {
            switch (root)
            {
                case SupportRootType.WallExpansionPlate: return "膨胀螺栓";
                case SupportRootType.WallChemicalPlate: return "化学锚栓";
                case SupportRootType.GroundAnchorPlate: return "地脚螺栓";
                case SupportRootType.EmbeddedPlate: return "预埋锚筋";
                default: return "锚栓";
            }
        }

        private static string GetRootFastenerSpec(SupportRootType root, double dia, double len)
        {
            if (root == SupportRootType.EmbeddedPlate) return $"Φ{dia:0}x{len:0}";
            return $"M{dia:0}x{len:0}";
        }

        /// <summary>在横梁上表面沿 X 轴布置配套管卡（管道轴线沿 Y 方向穿过横梁）。</summary>
        private static void AddClampsOnBeam(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            SteelStructureParams p,
            SectionProfile beam,
            double xMin,
            double xMax,
            double beamTopZ)
        {
            if (p.PipeClamp == PipeClampType.None) return;

            double dn = Math.Max(15.0, p.PipeNominalDia);
            double od = ResolvePipeOuterDiameter(dn);
            double r = od * 0.5;
            double rodDia = ResolveUBoltDia(dn);
            double rodR = rodDia * 0.5;
            double beamH = Math.Max(beam.H, 40.0);

            List<double> xs = ResolvePipePositionsX(p, xMin, xMax);
            foreach (double cx in xs)
            {
                double pipeCenterZ = beamTopZ + r;

                if (p.PipeClamp == PipeClampType.UBolt)
                {
                    double legX = r + rodR + 2.0;
                    double legBottomZ = beamTopZ - beamH - 28.0;
                    string spec = $"U型管卡 DN{dn:0} (M{rodDia:0})";

                    // 左侧直腿 + 右侧直腿 + 底部双锁紧螺母
                    AddCylinderPart(parts, "U型管卡", spec,
                        new Point3d(cx - legX, 0, legBottomZ),
                        new Point3d(cx - legX, 0, pipeCenterZ), rodR);
                    AddCylinderPart(parts, "U型管卡", spec,
                        new Point3d(cx + legX, 0, legBottomZ),
                        new Point3d(cx + legX, 0, pipeCenterZ), rodR);
                    AddCylinderPart(parts, "U型管卡螺母", $"M{rodDia:0}",
                        new Point3d(cx - legX, 0, beamTopZ - beamH - rodDia * 1.1),
                        new Point3d(cx - legX, 0, beamTopZ - beamH), rodDia * 0.9);
                    AddCylinderPart(parts, "U型管卡螺母", $"M{rodDia:0}",
                        new Point3d(cx + legX, 0, beamTopZ - beamH - rodDia * 1.1),
                        new Point3d(cx + legX, 0, beamTopZ - beamH), rodDia * 0.9);

                    // 上半圆弧：采用 ACIS 原生 CreateRevolvedSolid 旋转 180° 一次成型（零接缝、绝对光滑）
                    Solid3d uArc = CreateRevolvedCircularArcSolid(
                        new Point3d(cx, 0, pipeCenterZ), -Vector3d.YAxis, Vector3d.XAxis,
                        legX, rodR, 0.0, Math.PI);
                    if (uArc != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = uArc,
                            RoleName = "U型管卡",
                            SectionName = spec,
                            IsPlate = false,
                            StartPt = new Point3d(cx - legX, 0, pipeCenterZ),
                            EndPt = new Point3d(cx + legX, 0, pipeCenterZ),
                            ArcMeta = new SteelStructureBuilder.ArcCurveMeta
                            {
                                Center = new Point3d(cx, 0, pipeCenterZ),
                                AxisNormal = -Vector3d.YAxis,
                                ZeroAngleDir = Vector3d.XAxis,
                                InnerRadius = Math.Max(1.0, legX - rodR),
                                OuterRadius = legX + rodR,
                                WidthAlongAxis = rodR * 2.0,
                                StartAngleRad = 0.0,
                                SweepAngleRad = Math.PI,
                                IsCircularTube = true
                            }
                        });
                    }
                }
                else if (p.PipeClamp == PipeClampType.DoubleBoltClamp)
                {
                    // 双螺栓扁钢抱箍：采用 ACIS 原生 CreateRevolvedSolid 旋转 360° 一次成型（零接缝、绝对光滑）
                    double bandT = Math.Max(4.0, rodDia * 0.5);
                    double bandW = Math.Max(26.0, rodDia * 2.6);
                    string spec = $"双螺栓管夹 DN{dn:0}";

                    Solid3d ring = CreateRevolvedRectArcSolid(
                        new Point3d(cx, 0, pipeCenterZ), -Vector3d.YAxis, Vector3d.XAxis,
                        r + 1.0, bandT, bandW, 0.0, Math.PI * 2.0);
                    if (ring != null)
                    {
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = ring,
                            RoleName = "双螺栓管夹",
                            SectionName = spec,
                            IsPlate = true,
                            StartPt = new Point3d(cx - r, 0, pipeCenterZ),
                            EndPt = new Point3d(cx + r, 0, pipeCenterZ),
                            ArcMeta = new SteelStructureBuilder.ArcCurveMeta
                            {
                                Center = new Point3d(cx, 0, pipeCenterZ),
                                AxisNormal = -Vector3d.YAxis,
                                ZeroAngleDir = Vector3d.XAxis,
                                InnerRadius = r + 1.0,
                                OuterRadius = r + 1.0 + bandT,
                                WidthAlongAxis = bandW,
                                StartAngleRad = 0.0,
                                SweepAngleRad = Math.PI * 2.0,
                                IsCircularTube = false
                            }
                        });
                    }

                    // 底部坐落连接板 + 左右紧固耳板螺栓
                    AddBoxPart(parts, "双螺栓管夹", spec,
                        new Point3d(cx, 0, beamTopZ + bandT), r * 2.0 + 76.0, bandW, bandT * 2.0);
                    foreach (double sgn in new[] { -1.0, 1.0 })
                    {
                        double bx = cx + sgn * (r + bandT + 18.0);
                        AddCylinderPart(parts, "管夹紧固螺栓", $"M{rodDia:0}",
                            new Point3d(bx, 0, beamTopZ - beamH - 22.0),
                            new Point3d(bx, 0, beamTopZ + bandT * 2.0 + 18.0), rodR);
                    }
                }
                else if (p.PipeClamp == PipeClampType.GuideStop)
                {
                    // 管道两侧对称导向限位块
                    double stopH = Math.Min(100.0, Math.Max(45.0, r * 0.55));
                    double stopT = 10.0;
                    double stopY = Math.Max(beam.B, 60.0);
                    string spec = $"导向限位块 DN{dn:0}";
                    foreach (double sgn in new[] { -1.0, 1.0 })
                    {
                        double sx = cx + sgn * (r + stopT * 0.5 + 3.0);
                        Solid3d box = new Solid3d();
                        box.SetDatabaseDefaults();
                        box.CreateBox(stopT, stopY, stopH);
                        box.TransformBy(Matrix3d.Displacement(new Vector3d(sx, 0, beamTopZ + stopH * 0.5)));
                        parts.Add(new SteelStructureBuilder.SolidMemberPart
                        {
                            Solid = box,
                            RoleName = "导向限位块",
                            SectionName = spec,
                            IsPlate = true,
                            StartPt = new Point3d(sx, 0, beamTopZ),
                            EndPt = new Point3d(sx, 0, beamTopZ + stopH)
                        });
                    }
                }
            }
        }

        private static void AddCylinderPart(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            string roleName,
            string sectionName,
            Point3d p0,
            Point3d p1,
            double radius)
        {
            Vector3d vec = p1 - p0;
            double len = vec.Length;
            if (len < 2.0) return;

            Solid3d cyl = new Solid3d();
            cyl.SetDatabaseDefaults();
            double r = Math.Max(2.5, radius);
            cyl.CreateFrustum(len, r, r, r);

            Vector3d dir = vec.GetNormal();
            Vector3d refX = Math.Abs(dir.Z) < 0.9 ? Vector3d.ZAxis.CrossProduct(dir).GetNormal() : Vector3d.XAxis.CrossProduct(dir).GetNormal();
            Vector3d refY = dir.CrossProduct(refX).GetNormal();
            Point3d mid = p0 + vec * 0.5;
            cyl.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, refX, refY, dir));

            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = cyl,
                RoleName = roleName,
                SectionName = sectionName,
                IsPlate = false,
                StartPt = p0,
                EndPt = p1
            });
        }

        private static void AddBoxPart(
            List<SteelStructureBuilder.SolidMemberPart> parts,
            string roleName,
            string sectionName,
            Point3d center,
            double sizeX,
            double sizeY,
            double sizeZ)
        {
            Solid3d box = new Solid3d();
            box.SetDatabaseDefaults();
            box.CreateBox(Math.Max(4.0, sizeX), Math.Max(4.0, sizeY), Math.Max(4.0, sizeZ));
            box.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            parts.Add(new SteelStructureBuilder.SolidMemberPart
            {
                Solid = box,
                RoleName = roleName,
                SectionName = sectionName,
                IsPlate = true,
                StartPt = center - new Vector3d(0, 0, sizeZ * 0.5),
                EndPt = center + new Vector3d(0, 0, sizeZ * 0.5)
            });
        }

        /// <summary>
        /// 使用 ACIS 原生 CreateRevolvedSolid 生成光滑圆环/圆弧管体（零接缝，杜绝直圆柱拼接）。
        /// 局部坐标系下圆截面位于 XZ 平面 (majorRadius, 0, 0)，绕 Z 轴从 startAngleRad 扫掠 sweepAngleRad，
        /// 再变换至 (center, zeroAngleDir, axisDir × zeroAngleDir, axisDir)。
        /// </summary>
        internal static Solid3d CreateRevolvedCircularArcSolid(
            Point3d center,
            Vector3d axisDir,
            Vector3d zeroAngleDir,
            double majorRadius,
            double tubeRadius,
            double startAngleRad,
            double sweepAngleRad)
        {
            double R = Math.Max(5.0, majorRadius);
            double r = Math.Max(2.0, Math.Min(tubeRadius, R - 1.0));
            try
            {
                using (Circle profile = new Circle(new Point3d(R, 0, 0), Vector3d.YAxis, r))
                using (DBObjectCollection curves = new DBObjectCollection { profile })
                using (DBObjectCollection regions = Region.CreateFromCurves(curves))
                {
                    if (regions == null || regions.Count == 0) return null;
                    using (Region reg = regions[0] as Region)
                    {
                        if (reg == null) return null;
                        Solid3d solid = new Solid3d();
                        solid.SetDatabaseDefaults();
                        solid.CreateRevolvedSolid(reg, Point3d.Origin, Vector3d.ZAxis, sweepAngleRad, startAngleRad, new RevolveOptions());

                        Vector3d z = axisDir.GetNormal();
                        Vector3d x = (zeroAngleDir - z * zeroAngleDir.DotProduct(z)).GetNormal();
                        Vector3d y = z.CrossProduct(x).GetNormal();
                        solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                            Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                            center, x, y, z));
                        return solid;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// 使用 ACIS 原生 CreateRevolvedSolid 生成光滑矩形截面圆弧带/整圆抱箍/弧形托板（零接缝）。
        /// </summary>
        internal static Solid3d CreateRevolvedRectArcSolid(
            Point3d center,
            Vector3d axisDir,
            Vector3d zeroAngleDir,
            double innerRadius,
            double thickness,
            double widthAlongAxis,
            double startAngleRad,
            double sweepAngleRad)
        {
            double rIn = Math.Max(5.0, innerRadius);
            double rOut = rIn + Math.Max(2.0, thickness);
            double halfW = Math.Max(4.0, widthAlongAxis * 0.5);
            try
            {
                using (Polyline3d pl = new Polyline3d(Poly3dType.SimplePoly, new Point3dCollection
                {
                    new Point3d(rIn, 0, -halfW),
                    new Point3d(rOut, 0, -halfW),
                    new Point3d(rOut, 0, halfW),
                    new Point3d(rIn, 0, halfW)
                }, true))
                using (DBObjectCollection curves = new DBObjectCollection { pl })
                using (DBObjectCollection regions = Region.CreateFromCurves(curves))
                {
                    if (regions == null || regions.Count == 0) return null;
                    using (Region reg = regions[0] as Region)
                    {
                        if (reg == null) return null;
                        Solid3d solid = new Solid3d();
                        solid.SetDatabaseDefaults();
                        solid.CreateRevolvedSolid(reg, Point3d.Origin, Vector3d.ZAxis, sweepAngleRad, startAngleRad, new RevolveOptions());

                        Vector3d z = axisDir.GetNormal();
                        Vector3d x = (zeroAngleDir - z * zeroAngleDir.DotProduct(z)).GetNormal();
                        Vector3d y = z.CrossProduct(x).GetNormal();
                        solid.TransformBy(Matrix3d.AlignCoordinateSystem(
                            Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                            center, x, y, z));
                        return solid;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>生成沿 +Z 方向的空心圆管实体（由外圆柱减去内圆柱）。</summary>
        private static Solid3d CreateHollowCylinderZ(Point3d bottomCenter, double outerR, double innerR, double height)
        {
            double h = Math.Max(10.0, height);
            double rOut = Math.Max(5.0, outerR);
            Solid3d outer = new Solid3d();
            outer.SetDatabaseDefaults();
            outer.CreateFrustum(h, rOut, rOut, rOut);
            if (innerR > 2.0 && innerR < rOut - 1.5)
            {
                try
                {
                    using (Solid3d inner = new Solid3d())
                    {
                        inner.SetDatabaseDefaults();
                        inner.CreateFrustum(h + 20.0, innerR, innerR, innerR);
                        outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                    }
                }
                catch { }
            }
            outer.TransformBy(Matrix3d.Displacement(bottomCenter + new Vector3d(0, 0, h * 0.5) - Point3d.Origin));
            return outer;
        }

        // ==================== 二、CAD 视口极速线框预览 ====================

        public static void BuildPreviewWireframe(
            Action<Point3d, Point3d> addSeg,
            SectionProfile colProf,
            SectionProfile beamProf,
            SteelStructureParams p)
        {
            if (addSeg == null || p == null) return;
            double span = Math.Max(p.Span, 250.0);
            double h = Math.Max(p.Height, 250.0);
            SectionProfile beam = beamProf ?? colProf;
            SectionProfile col = colProf ?? beamProf;
            double plateT = GetRootPlateThickness(p.SupportRoot, Math.Max(col.H, beam.H));

            void addWallPlateWire(Point3d c, double sz, double sy)
            {
                double hz = sz * 0.5, hy = sy * 0.5;
                addSeg(c + new Vector3d(0, -hy, -hz), c + new Vector3d(0, hy, -hz));
                addSeg(c + new Vector3d(0, hy, -hz), c + new Vector3d(0, hy, hz));
                addSeg(c + new Vector3d(0, hy, hz), c + new Vector3d(0, -hy, hz));
                addSeg(c + new Vector3d(0, -hy, hz), c + new Vector3d(0, -hy, -hz));
            }

            void addHorizPlateWire(Point3d c, double sx, double sy)
            {
                double hx = sx * 0.5, hy = sy * 0.5;
                addSeg(c + new Vector3d(-hx, -hy, 0), c + new Vector3d(hx, -hy, 0));
                addSeg(c + new Vector3d(hx, -hy, 0), c + new Vector3d(hx, hy, 0));
                addSeg(c + new Vector3d(hx, hy, 0), c + new Vector3d(-hx, hy, 0));
                addSeg(c + new Vector3d(-hx, hy, 0), c + new Vector3d(-hx, -hy, 0));
            }

            void addClampPreview(double xMin, double xMax, double topZ)
            {
                if (p.PipeClamp == PipeClampType.None) return;
                double r = ResolvePipeOuterDiameter(p.PipeNominalDia) * 0.5;
                foreach (double cx in ResolvePipePositionsX(p, xMin, xMax))
                {
                    double cz = topZ + r;
                    const int n = 12;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n;
                        double a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(cx + r * Math.Cos(a0), 0, cz + r * Math.Sin(a0)),
                               new Point3d(cx + r * Math.Cos(a1), 0, cz + r * Math.Sin(a1)));
                    }
                }
            }

            switch (p.StructureType)
            {
                case ParametricStructureType.PipeCantileverSupport:
                    addSeg(new Point3d(plateT, 0, 0), new Point3d(span, 0, 0));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        addWallPlateWire(Point3d.Origin, Math.Max(beam.H + 140, 200), Math.Max(beam.B + 140, 200));
                    addClampPreview(plateT + 60, span - 60, beam.H * 0.5);
                    break;

                case ParametricStructureType.PipeTriangularSupport:
                {
                    double bz = p.SupportInverted ? 0.0 : h;
                    double rz = p.SupportInverted ? h : 0.0;
                    addSeg(new Point3d(plateT, 0, bz), new Point3d(span, 0, bz));
                    addSeg(new Point3d(plateT, 0, rz), new Point3d(span * 0.86, 0, bz));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        addWallPlateWire(new Point3d(0, 0, bz), Math.Max(beam.H + 140, 200), Math.Max(beam.B + 140, 200));
                        addWallPlateWire(new Point3d(0, 0, rz), Math.Max(beam.H + 140, 200), Math.Max(beam.B + 140, 200));
                    }
                    addClampPreview(plateT + 60, span - 60, bz + beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeLFrameSupport:
                {
                    double bz = p.SupportInverted ? 0.0 : h;
                    double rz = p.SupportInverted ? h : 0.0;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(0, 0, bz), new Point3d(span, 0, bz));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        addHorizPlateWire(new Point3d(0, 0, rz), Math.Max(col.H + 140, 200), Math.Max(col.B + 140, 200));
                    addClampPreview(col.H * 0.5 + 40, span - 50, bz + beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeTFrameSupport:
                {
                    double bz = p.SupportInverted ? 0.0 : h;
                    double rz = p.SupportInverted ? h : 0.0;
                    double half = span * 0.5;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(-half, 0, bz), new Point3d(half, 0, bz));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        addHorizPlateWire(new Point3d(0, 0, rz), Math.Max(col.H + 140, 200), Math.Max(col.B + 140, 200));
                    addClampPreview(-half + 50, half - 50, bz + beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipePortalSupport:
                {
                    double bz = p.SupportInverted ? 0.0 : h;
                    double rz = p.SupportInverted ? h : 0.0;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    addSeg(new Point3d(span, 0, 0), new Point3d(span, 0, h));
                    addSeg(new Point3d(0, 0, bz), new Point3d(span, 0, bz));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        addHorizPlateWire(new Point3d(0, 0, rz), Math.Max(col.H + 140, 200), Math.Max(col.B + 140, 200));
                        addHorizPlateWire(new Point3d(span, 0, rz), Math.Max(col.H + 140, 200), Math.Max(col.B + 140, 200));
                    }
                    addClampPreview(col.H * 0.5 + 40, span - col.H * 0.5 - 40, bz + beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeSingleRodHanger:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia) * 0.5;
                    addSeg(new Point3d(0, 0, r), new Point3d(0, 0, h));
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(r * Math.Cos(a0), 0, r * Math.Sin(a0)),
                               new Point3d(r * Math.Cos(a1), 0, r * Math.Sin(a1)));
                    }
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        addHorizPlateWire(new Point3d(0, 0, h), 180, 180);
                    break;
                }

                case ParametricStructureType.PipeDoubleRodHanger:
                {
                    double inset = Math.Min(80.0, span * 0.12);
                    addSeg(new Point3d(0, 0, 0), new Point3d(span, 0, 0));
                    addSeg(new Point3d(inset, 0, 0), new Point3d(inset, 0, h));
                    addSeg(new Point3d(span - inset, 0, 0), new Point3d(span - inset, 0, h));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                    {
                        addHorizPlateWire(new Point3d(inset, 0, h), 180, 180);
                        addHorizPlateWire(new Point3d(span - inset, 0, h), 180, 180);
                    }
                    addClampPreview(inset + 40, span - inset - 40, beam.H * 0.5);
                    break;
                }

                case ParametricStructureType.PipeTrunnionSupport:
                case ParametricStructureType.PipeAdjustableSupport:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia) * 0.5;
                    addSeg(new Point3d(0, 0, 0), new Point3d(0, 0, h));
                    if (p.SupportRoot != SupportRootType.WeldedToSteel)
                        addHorizPlateWire(Point3d.Origin, Math.Max(col.H + 120, 200), Math.Max(col.H + 120, 200));
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(r * Math.Cos(a0), 0, h + r + r * Math.Sin(a0)),
                               new Point3d(r * Math.Cos(a1), 0, h + r + r * Math.Sin(a1)));
                    }
                    break;
                }

                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia > 0 ? p.PipeNominalDia : 200.0) * 0.5;
                    double totalH = Math.Max(600.0, h);
                    addSeg(new Point3d(0, 0, r), new Point3d(0, 0, totalH));
                    addHorizPlateWire(new Point3d(0, 0, totalH), 220, 220);
                    addHorizPlateWire(new Point3d(0, 0, totalH * 0.55), 160, 160);
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(r * Math.Cos(a0), 0, r * Math.Sin(a0)),
                               new Point3d(r * Math.Cos(a1), 0, r * Math.Sin(a1)));
                    }
                    break;
                }

                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0) * 0.5;
                    double bw = Math.Max(r * 2.2, span);
                    double bl = Math.Max(220.0, p.Length > 100.0 ? p.Length : 380.0);
                    double sh = Math.Max(120.0, h);
                    addHorizPlateWire(Point3d.Origin, bw, bl);
                    addSeg(new Point3d(0, -bl * 0.45, 0), new Point3d(0, -bl * 0.45, sh));
                    addSeg(new Point3d(0, bl * 0.45, 0), new Point3d(0, bl * 0.45, sh));
                    addSeg(new Point3d(0, -bl * 0.45, sh), new Point3d(0, bl * 0.45, sh));
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(r * Math.Cos(a0), 0, sh + r + r * Math.Sin(a0)),
                               new Point3d(r * Math.Cos(a1), 0, sh + r + r * Math.Sin(a1)));
                    }
                    break;
                }

                case ParametricStructureType.PipeRiserClampSupport:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0) * 0.5;
                    double cw = Math.Max(r * 2.0 + 260.0, span);
                    addSeg(new Point3d(-cw * 0.5, 0, h * 0.5), new Point3d(cw * 0.5, 0, h * 0.5));
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(r * Math.Cos(a0), r * Math.Sin(a0), h * 0.5),
                               new Point3d(r * Math.Cos(a1), r * Math.Sin(a1), h * 0.5));
                    }
                    break;
                }

                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    double r = ResolvePipeOuterDiameter(p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0) * 0.5;
                    double bl = Math.Max(500.0, span);
                    addWallPlateWire(Point3d.Origin, 220, 220);
                    addSeg(Point3d.Origin, new Point3d(bl - r, 0, 0));
                    const int n = 16;
                    for (int i = 0; i < n; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / n, a1 = 2.0 * Math.PI * (i + 1) / n;
                        addSeg(new Point3d(bl + r * Math.Cos(a0), 0, r * Math.Sin(a0)),
                               new Point3d(bl + r * Math.Cos(a1), 0, r * Math.Sin(a1)));
                    }
                    break;
                }
            }
        }

        // ==================== 三、BOM 材料明细算量 ====================

        public static void CalculateBillItems(
            List<MemberPartBillItem> list,
            SteelStructureParams p,
            SectionProfile col,
            SectionProfile beam,
            SectionProfile brace,
            Action<string, SectionProfile, int, double> addRow,
            Action<string, double, double, double, int> addPlate,
            ref int seq)
        {
            double span = Math.Max(p.Span, 250.0);
            double h = Math.Max(p.Height, 250.0);
            double plateT = GetRootPlateThickness(p.SupportRoot, Math.Max(col.H, beam.H));
            int rootCount = 0;
            SectionProfile rootRefSec = col;

            switch (p.StructureType)
            {
                case ParametricStructureType.PipeCantileverSupport:
                    addRow("悬臂横梁", beam, 1, Math.Max(100.0, span - plateT));
                    rootCount = 1;
                    rootRefSec = beam;
                    break;

                case ParametricStructureType.PipeTriangularSupport:
                {
                    double beamLen = Math.Max(100.0, span - plateT);
                    double dx = Math.Max(120.0, span * 0.86 - plateT);
                    double braceLen = Math.Sqrt(dx * dx + h * h);
                    addRow("三角架横梁", beam, 1, beamLen);
                    addRow(p.SupportInverted ? "三角架斜拉杆" : "三角架斜撑", brace, 1, braceLen);
                    rootCount = 2;
                    rootRefSec = beam;
                    break;
                }

                case ParametricStructureType.PipeLFrameSupport:
                    addRow(p.SupportInverted ? "倒L形架立杆" : "L形架立柱", col, 1, Math.Max(80.0, h - plateT));
                    addRow(p.SupportInverted ? "倒L形架横担" : "L形架横担", beam, 1, span);
                    rootCount = 1;
                    rootRefSec = col;
                    break;

                case ParametricStructureType.PipeTFrameSupport:
                    addRow(p.SupportInverted ? "倒T形架立杆" : "T形架立柱", col, 1, Math.Max(80.0, h - plateT));
                    addRow(p.SupportInverted ? "倒T形架横担" : "T形架横担", beam, 1, span);
                    rootCount = 1;
                    rootRefSec = col;
                    break;

                case ParametricStructureType.PipePortalSupport:
                    addRow(p.SupportInverted ? "倒门架立杆" : "门架立柱", col, 2, Math.Max(80.0, h - plateT));
                    addRow(p.SupportInverted ? "倒门架横梁" : "门架横梁", beam, 1, span);
                    rootCount = 2;
                    rootRefSec = col;
                    break;

                case ParametricStructureType.PipeSingleRodHanger:
                {
                    double dn = Math.Max(15.0, p.PipeNominalDia);
                    double od = ResolvePipeOuterDiameter(dn);
                    double rodDia = Math.Max(10.0, ResolveUBoltDia(dn) + 2.0);
                    double rodLen = Math.Max(100.0, h - od * 0.5 - plateT);
                    double kgPerM = rodDia * rodDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "全螺纹吊杆",
                        SectionName = $"M{rodDia:0}",
                        ShapeTypeName = "吊杆",
                        Material = "Q235B",
                        Count = 1,
                        SingleLengthMm = Math.Round(rodLen, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(rodLen * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    double bandLen = Math.PI * od + 120.0;
                    double bandT = Math.Max(4.0, rodDia * 0.45);
                    double bandW = Math.Max(28.0, rodDia * 2.5);
                    double clampKg = bandLen * bandW * bandT * 7.85e-6;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "单杆吊架管夹",
                        SectionName = $"单杆管夹 DN{dn:0}",
                        ShapeTypeName = "管道管卡",
                        Material = "Q235B",
                        Count = 1,
                        SingleLengthMm = Math.Round(bandLen, 0),
                        UnitWeightKgPerM = Math.Round(clampKg / Math.Max(bandLen * 0.001, 0.1), 3),
                        TotalWeightKg = Math.Round(clampKg, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    rootCount = 1;
                    rootRefSec = new SectionProfile { H = 80, B = 80 };
                    break;
                }

                case ParametricStructureType.PipeDoubleRodHanger:
                {
                    addRow("双杆吊架横担", beam, 1, span);
                    double rodDia = Math.Max(10.0, ResolveUBoltDia(p.PipeNominalDia) + 2.0);
                    double rodLen = Math.Max(120.0, h + beam.H * 0.5 - plateT);
                    double kgPerM = rodDia * rodDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "全螺纹吊杆",
                        SectionName = $"M{rodDia:0}",
                        ShapeTypeName = "吊杆",
                        Material = "Q235B",
                        Count = 2,
                        SingleLengthMm = Math.Round(rodLen, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(2 * rodLen * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    rootCount = 2;
                    rootRefSec = new SectionProfile { H = 80, B = 80 };
                    break;
                }

                case ParametricStructureType.PipeTrunnionSupport:
                    addRow("耳轴圆管支腿", col, 1, Math.Max(100.0, h - plateT));
                    rootCount = 1;
                    rootRefSec = col;
                    break;

                case ParametricStructureType.PipeAdjustableSupport:
                {
                    double dn = Math.Max(50.0, p.PipeNominalDia);
                    double mainOd = ResolvePipeOuterDiameter(dn);
                    double sleeveH = Math.Max(100.0, (h - plateT) * 0.62);
                    double screwH = Math.Max(80.0, (h - plateT) * 0.38);
                    addRow("可调架外套管", col, 1, sleeveH);
                    double screwDia = Math.Max(28.0, col.H * 0.42);
                    double kgPerM = screwDia * screwDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "调节丝杆",
                        SectionName = $"Tr{screwDia:0}",
                        ShapeTypeName = "调节丝杆",
                        Material = "Q235B",
                        Count = 1,
                        SingleLengthMm = Math.Round(screwH, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(screwH * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    double saddleArcLen = mainOd * Math.PI / 3.0;
                    double saddleLen = Math.Max(140.0, Math.Min(300.0, mainOd * 0.9));
                    addPlate("弧形管托板", Math.Max(8.0, plateT * 0.75), saddleArcLen, saddleLen, 1);
                    rootCount = 1;
                    rootRefSec = col;
                    break;
                }

                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                {
                    bool isConst = p.StructureType == ParametricStructureType.PipeConstantSpringHanger;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 200.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double rodDia = Math.Max(14.0, ResolveUBoltDia(dn) + 4.0);
                    double rodLen = Math.Max(300.0, h * 0.70);
                    double kgPerM = rodDia * rodDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = isConst ? "恒力弹簧组件 (PH/LH)" : "可变弹簧组件 (VS/TD)",
                        SectionName = isConst ? $"PH/LH-DN{dn:0}" : $"VS/TD-DN{dn:0}",
                        ShapeTypeName = "弹簧组件",
                        Material = "Q355B/60Si2Mn",
                        Count = 1,
                        SingleLengthMm = Math.Round(Math.Max(220.0, p.Length > 100.0 ? p.Length : 320.0), 0),
                        UnitWeightKgPerM = 0.0,
                        TotalWeightKg = Math.Round(isConst ? (28.0 + dn * 0.14) : (14.0 + dn * 0.08), 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "上下承重吊杆",
                        SectionName = $"M{rodDia:0}",
                        ShapeTypeName = "吊杆",
                        Material = "Q235B",
                        Count = 1,
                        SingleLengthMm = Math.Round(rodLen, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(rodLen * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                    addPlate("双螺栓管夹环", Math.Max(8.0, plateT * 0.7), Math.PI * od + 120.0, Math.Max(45.0, rodDia * 2.5), 1);
                    rootCount = 1;
                    rootRefSec = col;
                    break;
                }

                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                {
                    bool isAnchor = p.StructureType == ParametricStructureType.PipeAnchorFixedSupport;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double shoeL = Math.Max(220.0, p.Length > 100.0 ? p.Length : 360.0);
                    double baseW = Math.Max(od + 160.0, span);
                    double t = Math.Max(12.0, plateT);
                    addPlate(isAnchor ? "固定支座底板" : "导向支座底板", t, baseW, shoeL, 1);
                    addPlate("管托腹板与挡板", t, shoeL * 0.85, Math.Max(80.0, h - t), isAnchor ? 5 : 3);
                    addPlate("弧形鞍托板", Math.Max(8.0, t * 0.8), od * Math.PI / 3.0, shoeL * 0.9, 1);
                    break;
                }

                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                {
                    bool isCryo = p.StructureType == ParametricStructureType.PipeCryogenicInsulatedSupport;
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double shoeL = Math.Max(260.0, p.Length > 100.0 ? p.Length : 420.0);
                    double baseW = Math.Max(od * 1.15, span);
                    double t = Math.Max(10.0, plateT);
                    addPlate(isCryo ? "保冷管托底板" : "不锈钢滑移底板", t, baseW, shoeL, 1);
                    addPlate(isCryo ? "保冷钢抱箍与鞍板" : "PTFE管托腹板与鞍板", t, shoeL * 0.88, Math.Max(80.0, h - t), 3);
                    break;
                }

                case ParametricStructureType.PipeRiserClampSupport:
                {
                    double dn = Math.Max(50.0, p.PipeNominalDia > 0 ? p.PipeNominalDia : 250.0);
                    double od = ResolvePipeOuterDiameter(dn);
                    double clampH = Math.Max(80.0, Math.Min(220.0, h));
                    double bandT = Math.Max(12.0, plateT);
                    addPlate("立管承重环箍", bandT, Math.PI * od + 160.0, clampH, 1);
                    addPlate("立管双侧支承耳板", bandT * 1.5, Math.Max(120.0, (span - od) * 0.5), clampH, 2);
                    break;
                }

                case ParametricStructureType.PipeSwayBraceSnubber:
                {
                    double braceL = Math.Max(500.0, span);
                    addRow("刚性拉撑主套筒", col, 1, braceL * 0.72);
                    addPlate("拉撑生根底板与耳座", Math.Max(14.0, plateT), 240.0, 240.0, 1);
                    rootCount = 1;
                    rootRefSec = col;
                    break;
                }
            }

            // 生根锚板 + 膨胀/化学/地脚螺栓或预埋锚筋
            if (p.SupportRoot != SupportRootType.WeldedToSteel && rootCount > 0)
            {
                double px = Math.Max(rootRefSec.H + 140.0, 200.0);
                double py = Math.Max(rootRefSec.B + 140.0, 200.0);
                string plateRole = p.SupportRoot == SupportRootType.EmbeddedPlate ? "生根预埋钢板" : "生根锚板";
                addPlate(plateRole, plateT, px, py, rootCount);

                double dia = GetRootBoltDia(p.SupportRoot, rootRefSec.H);
                double anchorLen = p.SupportRoot == SupportRootType.EmbeddedPlate ? 180.0
                    : (p.SupportRoot == SupportRootType.GroundAnchorPlate ? 200.0 : 120.0);
                int boltCount = rootCount * 4;
                double kgPerM = dia * dia / 162.0;
                list.Add(new MemberPartBillItem
                {
                    ParentTag = p.Tag,
                    PartNo = seq++,
                    PartRole = GetRootFastenerRole(p.SupportRoot),
                    SectionName = GetRootFastenerSpec(p.SupportRoot, dia, anchorLen),
                    ShapeTypeName = "生根紧固件",
                    Material = "Q235B",
                    Count = boltCount,
                    SingleLengthMm = Math.Round(anchorLen, 0),
                    UnitWeightKgPerM = Math.Round(kgPerM, 3),
                    TotalWeightKg = Math.Round(boltCount * anchorLen * 0.001 * kgPerM, 2),
                    TotalSurfaceAreaM2 = 0.0
                });
            }

            // 配套管卡按公称管径计件统计（仅对带横梁的支吊架生效，单杆吊架/耳轴/可调架自带管部）
            bool usesBeamClamp = p.StructureType != ParametricStructureType.PipeSingleRodHanger &&
                                 p.StructureType != ParametricStructureType.PipeTrunnionSupport &&
                                 p.StructureType != ParametricStructureType.PipeAdjustableSupport;
            if (usesBeamClamp && p.PipeClamp != PipeClampType.None)
            {
                int n = Math.Max(1, Math.Min(6, p.PipeCount));
                double dn = Math.Max(15.0, p.PipeNominalDia);
                double od = ResolvePipeOuterDiameter(dn);
                double rodDia = ResolveUBoltDia(dn);

                if (p.PipeClamp == PipeClampType.UBolt)
                {
                    double rodLen = Math.PI * (od * 0.5 + rodDia) + (beam.H + 55.0) * 2.0;
                    double kgPerM = rodDia * rodDia / 162.0;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "U型管卡",
                        SectionName = $"U型管卡 DN{dn:0} (M{rodDia:0})",
                        ShapeTypeName = "管道管卡",
                        Material = "Q235B",
                        Count = n,
                        SingleLengthMm = Math.Round(rodLen, 0),
                        UnitWeightKgPerM = Math.Round(kgPerM, 3),
                        TotalWeightKg = Math.Round(n * rodLen * 0.001 * kgPerM, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                }
                else if (p.PipeClamp == PipeClampType.DoubleBoltClamp)
                {
                    double bandLen = Math.PI * od + 160.0;
                    double bandT = Math.Max(4.0, rodDia * 0.5);
                    double bandW = Math.Max(25.0, rodDia * 2.6);
                    double singleKg = bandLen * bandW * bandT * 7.85e-6;
                    list.Add(new MemberPartBillItem
                    {
                        ParentTag = p.Tag,
                        PartNo = seq++,
                        PartRole = "双螺栓管夹",
                        SectionName = $"双螺栓管夹 DN{dn:0}",
                        ShapeTypeName = "管道管卡",
                        Material = "Q235B",
                        Count = n,
                        SingleLengthMm = Math.Round(bandLen, 0),
                        UnitWeightKgPerM = Math.Round(singleKg / Math.Max(bandLen * 0.001, 0.1), 3),
                        TotalWeightKg = Math.Round(n * singleKg, 2),
                        TotalSurfaceAreaM2 = 0.0
                    });
                }
                else if (p.PipeClamp == PipeClampType.GuideStop)
                {
                    double stopH = Math.Min(100.0, Math.Max(45.0, od * 0.28));
                    addPlate("导向限位块", 10.0, Math.Max(beam.B, 60.0), stopH, n * 2);
                }
            }
        }
    }
}
