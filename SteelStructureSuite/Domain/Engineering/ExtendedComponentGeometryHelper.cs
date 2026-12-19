using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Engineering
{
    /// <summary>
    /// 扩展 15 类参数化工业/厂房/化工/电力/桥梁构件的纯数学三维杆件骨架生成器（零 AutoCAD 依赖，供三维实体构建与单测共用）。
    /// </summary>
    public static class ExtendedComponentGeometryHelper
    {
        public static List<BridgeMemberSegment> BuildComponentMemberSegments(
            ParametricStructureType type,
            double spanMm,
            double widthMm,
            double heightMm,
            int bayCount)
        {
            var segs = new List<BridgeMemberSegment>();
            double sp = Math.Max(1000.0, spanMm);
            double wd = Math.Max(800.0, widthMm);
            double ht = Math.Max(800.0, heightMm);
            int bays = Math.Max(2, Math.Min(16, bayCount));

            switch (type)
            {
                case ParametricStructureType.SlabSpiralStair:
                {
                    double rOut = Math.Max(1200.0, sp * 0.5);
                    double rIn = Math.Max(450.0, rOut - Math.Max(900.0, wd));
                    int steps = Math.Max(10, Math.Min(28, bays * 3));
                    double totalAngle = Math.PI * 1.5;
                    for (int i = 0; i < steps; i++)
                    {
                        double a0 = totalAngle * i / steps;
                        double a1 = totalAngle * (i + 1) / steps;
                        double z0 = ht * i / steps;
                        double z1 = ht * (i + 1) / steps;
                        double c0 = Math.Cos(a0), s0 = Math.Sin(a0);
                        double c1 = Math.Cos(a1), s1 = Math.Sin(a1);
                        // 外侧板式螺旋斜梁
                        segs.Add(Seg("外螺旋斜梁", 1, rOut * c0, rOut * s0, z0, rOut * c1, rOut * s1, z1));
                        // 内侧板式螺旋斜梁（无中柱）
                        segs.Add(Seg("内螺旋斜梁", 1, rIn * c0, rIn * s0, z0, rIn * c1, rIn * s1, z1));
                        // 踏步板
                        segs.Add(Seg("踏步板", 2, rIn * c1, rIn * s1, z1, rOut * c1, rOut * s1, z1));
                        // 外栏杆立柱与扶手
                        segs.Add(Seg("外栏杆扶手", 2, rOut * c0, rOut * s0, z0 + 1050.0, rOut * c1, rOut * s1, z1 + 1050.0));
                        if (i % 2 == 0)
                            segs.Add(Seg("栏杆立柱", 2, rOut * c1, rOut * s1, z1, rOut * c1, rOut * s1, z1 + 1050.0));
                    }
                    break;
                }
                case ParametricStructureType.GratingPlateLayout:
                {
                    // 平台外包边框架
                    segs.Add(Seg("平台包边纵梁", 0, 0, 0, ht, sp, 0, ht));
                    segs.Add(Seg("平台包边纵梁", 0, 0, wd, ht, sp, wd, ht));
                    segs.Add(Seg("平台包边横梁", 0, 0, 0, ht, 0, wd, ht));
                    segs.Add(Seg("平台包边横梁", 0, sp, 0, ht, sp, wd, ht));
                    // 按标准 1000mm 格栅板宽自动分条排板
                    int panels = Math.Max(2, (int)Math.Ceiling(sp / 1000.0));
                    double pw = sp / panels;
                    for (int i = 1; i < panels; i++)
                        segs.Add(Seg("格栅分板接缝梁", 1, i * pw, 0, ht, i * pw, wd, ht));
                    int crossBars = Math.Max(2, (int)Math.Ceiling(wd / 1200.0));
                    for (int j = 1; j < crossBars; j++)
                        segs.Add(Seg("承载扁钢加劲横梁", 2, 0, j * (wd / crossBars), ht, sp, j * (wd / crossBars), ht));
                    break;
                }
                case ParametricStructureType.RoofAccessLadder:
                {
                    double lw = Math.Max(450.0, Math.Min(900.0, wd));
                    // 双侧梯边立柱 + 女儿墙翻越段
                    segs.Add(Seg("梯边主肢", 0, 0, 0, 0, 0, 0, ht + 1100.0));
                    segs.Add(Seg("梯边主肢", 0, 0, lw, 0, 0, lw, ht + 1100.0));
                    segs.Add(Seg("翻越女儿墙水平段", 1, 0, 0, ht + 1100.0, 650.0, 0, ht + 1100.0));
                    segs.Add(Seg("翻越女儿墙水平段", 1, 0, lw, ht + 1100.0, 650.0, lw, ht + 1100.0));
                    int rungs = Math.Max(6, (int)(ht / 300.0));
                    for (int i = 1; i <= rungs; i++)
                    {
                        double z = i * (ht / rungs);
                        segs.Add(Seg("踏棍", 2, 0, 0, z, 0, lw, z));
                        if (ht > 3000.0 && z >= 2200.0 && i % 3 == 0)
                        {
                            // 护笼环箍与纵杆
                            segs.Add(Seg("安全护笼横箍", 2, 0, 0, z, -700.0, lw * 0.5, z));
                            segs.Add(Seg("安全护笼横箍", 2, 0, lw, z, -700.0, lw * 0.5, z));
                        }
                    }
                    if (ht > 3000.0)
                        segs.Add(Seg("安全护笼竖向护条", 2, -700.0, lw * 0.5, 2200.0, -700.0, lw * 0.5, ht + 1100.0));
                    break;
                }
                case ParametricStructureType.AngleSteelRoofTruss:
                {
                    double ridgeH = Math.Max(1200.0, ht);
                    double eaveH = Math.Max(600.0, ridgeH * 0.45);
                    int halfBays = Math.Max(2, bays / 2);
                    double dx = sp / (halfBays * 2);
                    for (int i = 0; i < halfBays * 2; i++)
                    {
                        double x0 = i * dx;
                        double x1 = (i + 1) * dx;
                        double z0 = i < halfBays ? eaveH + (ridgeH - eaveH) * i / halfBays : ridgeH - (ridgeH - eaveH) * (i - halfBays) / halfBays;
                        double z1 = (i + 1) <= halfBays ? eaveH + (ridgeH - eaveH) * (i + 1) / halfBays : ridgeH - (ridgeH - eaveH) * ((i + 1) - halfBays) / halfBays;
                        segs.Add(Seg("双角钢上弦", 0, x0, 0, z0, x1, 0, z1));
                        segs.Add(Seg("双角钢下弦", 1, x0, 0, 0, x1, 0, 0));
                        segs.Add(Seg("竖向腹杆", 2, x0, 0, 0, x0, 0, z0));
                        segs.Add(Seg("斜向腹杆", 2, x0, 0, i < halfBays ? 0 : z0, x1, 0, i < halfBays ? z1 : 0));
                    }
                    segs.Add(Seg("端竖杆", 2, sp, 0, 0, sp, 0, eaveH));
                    break;
                }
                case ParametricStructureType.SteelTransferGirderTruss:
                case ParametricStructureType.CraneTrussGirderBrake:
                {
                    int panels = Math.Max(4, bays);
                    double dx = sp / panels;
                    for (int i = 0; i < panels; i++)
                    {
                        double x0 = i * dx, x1 = (i + 1) * dx;
                        segs.Add(Seg("桁架上弦杆", 0, x0, 0, ht, x1, 0, ht));
                        segs.Add(Seg("桁架下弦杆", 1, x0, 0, 0, x1, 0, 0));
                        segs.Add(Seg("竖腹杆", 2, x0, 0, 0, x0, 0, ht));
                        segs.Add(Seg("斜腹杆", 2, i % 2 == 0 ? x0 : x1, 0, 0, i % 2 == 0 ? x1 : x0, 0, ht));
                        if (type == ParametricStructureType.CraneTrussGirderBrake)
                        {
                            // 制动桁架水平弦杆与水平斜杆
                            segs.Add(Seg("制动桁架外弦", 1, x0, wd, ht, x1, wd, ht));
                            segs.Add(Seg("制动桁架水平斜杆", 2, x0, 0, ht, x1, wd, ht));
                        }
                    }
                    segs.Add(Seg("端竖杆", 2, sp, 0, 0, sp, 0, ht));
                    break;
                }
                case ParametricStructureType.RoofSkylightFrame:
                {
                    double dx = sp / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("天窗立柱", 0, x, 0, 0, x, 0, ht * 0.7));
                        segs.Add(Seg("天窗立柱", 0, x, wd, 0, x, wd, ht * 0.7));
                        segs.Add(Seg("天窗屋面斜梁", 1, x, 0, ht * 0.7, x, wd * 0.5, ht));
                        segs.Add(Seg("天窗屋面斜梁", 1, x, wd, ht * 0.7, x, wd * 0.5, ht));
                        segs.Add(Seg("挡风板支架", 2, x, -450.0, ht * 0.2, x, -450.0, ht * 0.85));
                        segs.Add(Seg("挡风板支架", 2, x, wd + 450.0, ht * 0.2, x, wd + 450.0, ht * 0.85));
                    }
                    segs.Add(Seg("天窗纵向脊梁", 1, 0, wd * 0.5, ht, sp, wd * 0.5, ht));
                    break;
                }
                case ParametricStructureType.SteppedLatticeColumn:
                {
                    double lowerH = ht * 0.65;
                    double legGap = Math.Max(700.0, wd);
                    // 下柱双肢格构
                    segs.Add(Seg("下柱主肢", 0, 0, 0, 0, 0, 0, lowerH));
                    segs.Add(Seg("下柱吊车肢", 0, legGap, 0, 0, legGap, 0, lowerH));
                    int lacings = Math.Max(4, bays);
                    double dz = lowerH / lacings;
                    for (int i = 0; i < lacings; i++)
                    {
                        double z0 = i * dz, z1 = (i + 1) * dz;
                        segs.Add(Seg("缀条斜杆", 2, i % 2 == 0 ? 0 : legGap, 0, z0, i % 2 == 0 ? legGap : 0, 0, z1));
                        segs.Add(Seg("水平缀条", 2, 0, 0, z1, legGap, 0, z1));
                    }
                    // 肩梁 + 吊车牛腿 + 上柱实腹 H 柱
                    segs.Add(Seg("肩梁", 1, -150.0, 0, lowerH, legGap + 250.0, 0, lowerH));
                    segs.Add(Seg("上柱实腹柱", 0, 0, 0, lowerH, 0, 0, ht));
                    segs.Add(Seg("屋面联系梁", 1, 0, 0, ht, sp * 0.35, 0, ht));
                    break;
                }
                case ParametricStructureType.SphericalTankLegSupport:
                {
                    double r = Math.Max(2200.0, sp * 0.5);
                    int legs = Math.Max(6, Math.Min(12, bays * 2));
                    double legH = Math.Max(3000.0, ht * 0.65);
                    for (int i = 0; i < legs; i++)
                    {
                        double a0 = 2.0 * Math.PI * i / legs;
                        double a1 = 2.0 * Math.PI * ((i + 1) % legs) / legs;
                        double x0 = r * Math.Cos(a0), y0 = r * Math.Sin(a0);
                        double x1 = r * Math.Cos(a1), y1 = r * Math.Sin(a1);
                        segs.Add(Seg("球罐赤道支柱", 0, x0, y0, 0, x0, y0, legH));
                        // 柱间交叉拉杆
                        segs.Add(Seg("柱间拉杆", 2, x0, y0, 400.0, x1, y1, legH - 400.0));
                        segs.Add(Seg("柱间拉杆", 2, x1, y1, 400.0, x0, y0, legH - 400.0));
                        segs.Add(Seg("顶部环向系杆", 1, x0, y0, legH, x1, y1, legH));
                    }
                    break;
                }
                case ParametricStructureType.TransmissionLineTower:
                {
                    double baseW = Math.Max(2500.0, sp);
                    double topW = Math.Max(800.0, baseW * 0.25);
                    int segCount = Math.Max(4, bays);
                    for (int i = 0; i < segCount; i++)
                    {
                        double t0 = (double)i / segCount, t1 = (double)(i + 1) / segCount;
                        double w0 = baseW + (topW - baseW) * t0;
                        double w1 = baseW + (topW - baseW) * t1;
                        double z0 = ht * 0.82 * t0, z1 = ht * 0.82 * t1;
                        double h0 = w0 * 0.5, h1 = w1 * 0.5;
                        foreach (var sx in new[] { -1.0, 1.0 })
                            foreach (var sy in new[] { -1.0, 1.0 })
                                segs.Add(Seg("铁塔主材", 0, sx * h0, sy * h0, z0, sx * h1, sy * h1, z1));
                        // 四面斜材
                        segs.Add(Seg("塔身斜材", 2, -h0, -h0, z0, h1, -h1, z1));
                        segs.Add(Seg("塔身斜材", 2, h0, -h0, z0, -h1, -h1, z1));
                        segs.Add(Seg("塔身斜材", 2, -h0, h0, z0, h1, h1, z1));
                        segs.Add(Seg("塔身斜材", 2, h0, h0, z0, -h1, h1, z1));
                        segs.Add(Seg("横隔材", 2, -h1, -h1, z1, h1, -h1, z1));
                        segs.Add(Seg("横隔材", 2, -h1, h1, z1, h1, h1, z1));
                    }
                    // 输电横担与地线顶架
                    double armZ = ht * 0.72;
                    double armSpan = baseW * 1.45;
                    segs.Add(Seg("输电横担主梁", 1, -armSpan * 0.5, 0, armZ, armSpan * 0.5, 0, armZ));
                    segs.Add(Seg("横担斜拉杆", 2, -armSpan * 0.5, 0, armZ, -topW * 0.5, 0, ht * 0.82));
                    segs.Add(Seg("横担斜拉杆", 2, armSpan * 0.5, 0, armZ, topW * 0.5, 0, ht * 0.82));
                    segs.Add(Seg("地线顶架", 2, -topW * 0.5, 0, ht * 0.82, 0, 0, ht));
                    segs.Add(Seg("地线顶架", 2, topW * 0.5, 0, ht * 0.82, 0, 0, ht));
                    break;
                }
                case ParametricStructureType.SteelConcreteCompositeGirderBridge:
                {
                    double y1 = -wd * 0.3, y2 = wd * 0.3;
                    segs.Add(Seg("叠合主梁A", 0, 0, y1, ht, sp, y1, ht));
                    segs.Add(Seg("叠合主梁B", 0, 0, y2, ht, sp, y2, ht));
                    double dx = sp / bays;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("横向联结横梁", 1, x, y1, ht, x, y2, ht));
                        segs.Add(Seg("混凝土桥面板边缘肋", 2, x, -wd * 0.5, ht + 260.0, x, wd * 0.5, ht + 260.0));
                    }
                    segs.Add(Seg("桥面板左缘纵梁", 2, 0, -wd * 0.5, ht + 260.0, sp, -wd * 0.5, ht + 260.0));
                    segs.Add(Seg("桥面板右缘纵梁", 2, 0, wd * 0.5, ht + 260.0, sp, wd * 0.5, ht + 260.0));
                    break;
                }
                case ParametricStructureType.SteelBridgePierCapBeam:
                {
                    double colY1 = -wd * 0.3, colY2 = wd * 0.3;
                    segs.Add(Seg("钢桥墩柱1", 0, 0, colY1, 0, 0, colY1, ht));
                    segs.Add(Seg("钢桥墩柱2", 0, 0, colY2, 0, 0, colY2, ht));
                    segs.Add(Seg("系梁", 1, 0, colY1, ht * 0.5, 0, colY2, ht * 0.5));
                    segs.Add(Seg("悬臂钢盖梁", 1, 0, -wd * 0.55, ht, 0, wd * 0.55, ht));
                    segs.Add(Seg("支座垫石", 2, 0, -wd * 0.4, ht + 180.0, 0, -wd * 0.4, ht + 320.0));
                    segs.Add(Seg("支座垫石", 2, 0, wd * 0.4, ht + 180.0, 0, wd * 0.4, ht + 320.0));
                    break;
                }
                case ParametricStructureType.BulkTransferStationFrame:
                case ParametricStructureType.BoilerSteelFrame:
                {
                    int floors = Math.Max(2, Math.Min(6, bays));
                    double dz = ht / floors;
                    foreach (var x in new[] { 0.0, sp })
                        foreach (var y in new[] { 0.0, wd })
                            segs.Add(Seg("主钢柱", 0, x, y, 0, x, y, ht));
                    for (int f = 1; f <= floors; f++)
                    {
                        double z = f * dz;
                        segs.Add(Seg("框架纵梁", 1, 0, 0, z, sp, 0, z));
                        segs.Add(Seg("框架纵梁", 1, 0, wd, z, sp, wd, z));
                        segs.Add(Seg("框架横梁", 1, 0, 0, z, 0, wd, z));
                        segs.Add(Seg("框架横梁", 1, sp, 0, z, sp, wd, z));
                        segs.Add(Seg("竖向支撑", 2, 0, 0, z - dz, sp, 0, z));
                        segs.Add(Seg("竖向支撑", 2, sp, wd, z - dz, 0, wd, z));
                    }
                    break;
                }
                case ParametricStructureType.OffshoreJacketFoundation:
                {
                    double botR = Math.Max(2500.0, sp * 0.5);
                    double topR = Math.Max(1500.0, botR * 0.65);
                    int levels = Math.Max(3, Math.Min(6, bays));
                    double dz = ht * 0.8 / levels;
                    for (int i = 0; i < levels; i++)
                    {
                        double r0 = botR + (topR - botR) * i / levels;
                        double r1 = botR + (topR - botR) * (i + 1) / levels;
                        double z0 = i * dz, z1 = (i + 1) * dz;
                        foreach (var sx in new[] { -1.0, 1.0 })
                            foreach (var sy in new[] { -1.0, 1.0 })
                                segs.Add(Seg("导管腿柱", 0, sx * r0, sy * r0, z0, sx * r1, sy * r1, z1));
                        segs.Add(Seg("水平横撑", 1, -r1, -r1, z1, r1, -r1, z1));
                        segs.Add(Seg("水平横撑", 1, -r1, r1, z1, r1, r1, z1));
                        segs.Add(Seg("导管架X斜撑", 2, -r0, -r0, z0, r1, -r1, z1));
                        segs.Add(Seg("导管架X斜撑", 2, r0, -r0, z0, -r1, -r1, z1));
                    }
                    segs.Add(Seg("过渡段立柱", 0, 0, 0, ht * 0.8, 0, 0, ht));
                    break;
                }
                case ParametricStructureType.TubularTransmissionTower500kV:
                {
                    // 500kV 双回路直线钢管塔（参考 V3-5G2W9A-ZG6 放样图：四肢大口径钢管主材 + 折线收分 + 交叉斜材/横隔 + 三层鼓型双侧导线横担 + 顶部地线支架）
                    double baseW = Math.Max(4000.0, sp);
                    double armReachMax = Math.Max(3500.0, wd);
                    double totalH = Math.Max(18000.0, ht);
                    double zWaist = totalH * 0.56;
                    double zBodyTop = totalH * 0.90;
                    double hBase = baseW * 0.5;
                    double hWaist = Math.Max(1100.0, baseW * 0.22);
                    double hTop = Math.Max(900.0, baseW * 0.16);

                    Func<double, double> halfWidthAt = z =>
                    {
                        if (z <= zWaist)
                            return hBase + (hWaist - hBase) * (z / Math.Max(1.0, zWaist));
                        double u = Math.Min(1.0, (z - zWaist) / Math.Max(1.0, zBodyTop - zWaist));
                        return hWaist + (hTop - hWaist) * u;
                    };

                    int segCount = Math.Max(6, Math.Min(12, bays + 2));
                    for (int i = 0; i < segCount; i++)
                    {
                        double z0 = zBodyTop * i / segCount;
                        double z1 = zBodyTop * (i + 1) / segCount;
                        double w0 = halfWidthAt(z0);
                        double w1 = halfWidthAt(z1);

                        // 四肢钢管主材
                        foreach (double sx in new[] { -1.0, 1.0 })
                            foreach (double sy in new[] { -1.0, 1.0 })
                                segs.Add(Seg("钢管塔主材", 0, sx * w0, sy * w0, z0, sx * w1, sy * w1, z1));

                        // 四面交叉斜材（前后左右四立面）
                        segs.Add(Seg("塔身交叉斜材", 2, -w0, -w0, z0, w1, -w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, w0, -w0, z0, -w1, -w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, -w0, w0, z0, w1, w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, w0, w0, z0, -w1, w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, -w0, -w0, z0, -w1, w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, -w0, w0, z0, -w1, -w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, w0, -w0, z0, w1, w1, z1));
                        segs.Add(Seg("塔身交叉斜材", 2, w0, w0, z0, w1, -w1, z1));

                        // 分段水平环向横隔杆
                        segs.Add(Seg("塔身水平横隔", 2, -w1, -w1, z1, w1, -w1, z1));
                        segs.Add(Seg("塔身水平横隔", 2, -w1, w1, z1, w1, w1, z1));
                        segs.Add(Seg("塔身水平横隔", 2, -w1, -w1, z1, -w1, w1, z1));
                        segs.Add(Seg("塔身水平横隔", 2, w1, -w1, z1, w1, w1, z1));

                        // 隔层水平对角隔面斜撑
                        if (i % 2 == 1)
                        {
                            segs.Add(Seg("塔身隔面斜撑", 2, -w1, -w1, z1, w1, w1, z1));
                            segs.Add(Seg("塔身隔面斜撑", 2, w1, -w1, z1, -w1, w1, z1));
                        }
                    }

                    // 三层双侧鼓型空间三角形导线横担（下/中/上导线横担）
                    double[] armZRates = { 0.58, 0.72, 0.86 };
                    double[] armReachRates = { 0.85, 1.00, 0.78 };
                    double armRootH = Math.Max(1400.0, totalH * 0.055);
                    for (int tier = 0; tier < 3; tier++)
                    {
                        double zArm = totalH * armZRates[tier];
                        double zUp = Math.Min(zBodyTop, zArm + armRootH);
                        double wArm = halfWidthAt(zArm);
                        double wUp = halfWidthAt(zUp);
                        double reach = armReachMax * armReachRates[tier];

                        foreach (double sx in new[] { -1.0, 1.0 })
                        {
                            double xRoot = sx * wArm;
                            double xUpRoot = sx * wUp;
                            double xTip = sx * (wArm + reach);

                            // 下弦双主梁 + 上弦双拉杆
                            segs.Add(Seg("导线横担下弦", 1, xRoot, -wArm, zArm, xTip, 0, zArm));
                            segs.Add(Seg("导线横担下弦", 1, xRoot, wArm, zArm, xTip, 0, zArm));
                            segs.Add(Seg("导线横担上弦拉杆", 1, xUpRoot, -wUp, zUp, xTip, 0, zArm));
                            segs.Add(Seg("导线横担上弦拉杆", 1, xUpRoot, wUp, zUp, xTip, 0, zArm));

                            // 横担内部空间腹杆（沿悬臂分 3 节间）
                            for (int p = 1; p <= 2; p++)
                            {
                                double u = p / 3.0;
                                double xL = xRoot + (xTip - xRoot) * u;
                                double yL = wArm * (1.0 - u);
                                double xU = xUpRoot + (xTip - xUpRoot) * u;
                                double yU = wUp * (1.0 - u);
                                double zU = zUp + (zArm - zUp) * u;
                                segs.Add(Seg("横担空间腹杆", 2, xL, -yL, zArm, xL, yL, zArm));
                                segs.Add(Seg("横担空间腹杆", 2, xL, -yL, zArm, xU, -yU, zU));
                                segs.Add(Seg("横担空间腹杆", 2, xL, yL, zArm, xU, yU, zU));
                                segs.Add(Seg("横担空间腹杆", 2, xU, -yU, zU, xU, yU, zU));
                            }
                        }
                    }

                    // 顶部双侧地线支架与避雷线顶架
                    double gwReach = armReachMax * 0.44;
                    double zGwTip = totalH * 0.985;
                    foreach (double sx in new[] { -1.0, 1.0 })
                    {
                        double xTip = sx * (hTop + gwReach);
                        segs.Add(Seg("地线支架主材", 1, sx * hTop, -hTop, zBodyTop, xTip, 0, zGwTip));
                        segs.Add(Seg("地线支架主材", 1, sx * hTop, hTop, zBodyTop, xTip, 0, zGwTip));
                        segs.Add(Seg("地线支架斜材", 2, 0, 0, totalH, xTip, 0, zGwTip));
                    }
                    foreach (double sx in new[] { -1.0, 1.0 })
                        foreach (double sy in new[] { -1.0, 1.0 })
                            segs.Add(Seg("塔顶封顶斜材", 1, sx * hTop, sy * hTop, zBodyTop, 0, 0, totalH));
                    break;
                }
                case ParametricStructureType.SubstationGantry500kV:
                {
                    // 500kV 变电站多跨联合构架（参考 B7382S-T0302 加工图：GZ-1 三肢端柱 + GZ-2 双肢人字中柱 + GL-1 正三角形格构横梁 + GDB 梁上走道 + BLZ-1 避雷针 + DZ-1 避雷线柱）
                    double baySpan = Math.Max(12000.0, sp);
                    double baseHalfY = Math.Max(1600.0, wd * 0.5);
                    double colH = Math.Max(14000.0, ht);
                    int nBays = Math.Max(1, Math.Min(8, bays));
                    double endOutX = Math.Max(1800.0, wd * 0.45);
                    double topCapR = 380.0;
                    int colSegs = 5;

                    // 1. 各轴线构架柱（两端为 GZ-1 三肢端柱，中间为 GZ-2 双肢人字中柱）
                    for (int i = 0; i <= nBays; i++)
                    {
                        double xCol = i * baySpan;
                        bool isEndCol = (i == 0 || i == nBays);
                        double outDir = (i == 0) ? -1.0 : 1.0;

                        if (isEndCol)
                        {
                            // GZ-1 三肢空间钢管格构端柱
                            double[] bx = { xCol, xCol, xCol + outDir * endOutX };
                            double[] by = { -baseHalfY, baseHalfY, 0.0 };
                            double[] tx = { xCol, xCol, xCol + outDir * topCapR };
                            double[] ty = { -topCapR, topCapR, 0.0 };

                            for (int leg = 0; leg < 3; leg++)
                                segs.Add(Seg("GZ-1端柱主材", 0, bx[leg], by[leg], 0, tx[leg], ty[leg], colH));

                            for (int k = 0; k < colSegs; k++)
                            {
                                double u0 = (double)k / colSegs;
                                double u1 = (double)(k + 1) / colSegs;
                                double z0 = colH * u0;
                                double z1 = colH * u1;

                                for (int e = 0; e < 3; e++)
                                {
                                    int n = (e + 1) % 3;
                                    double ax0 = bx[e] + (tx[e] - bx[e]) * u0, ay0 = by[e] + (ty[e] - by[e]) * u0;
                                    double ax1 = bx[e] + (tx[e] - bx[e]) * u1, ay1 = by[e] + (ty[e] - by[e]) * u1;
                                    double cx0 = bx[n] + (tx[n] - bx[n]) * u0, cy0 = by[n] + (ty[n] - by[n]) * u0;
                                    double cx1 = bx[n] + (tx[n] - bx[n]) * u1, cy1 = by[n] + (ty[n] - by[n]) * u1;

                                    segs.Add(Seg("GZ-1柱身横隔", 2, ax1, ay1, z1, cx1, cy1, z1));
                                    segs.Add(Seg("GZ-1柱身斜腹杆", 2, ax0, ay0, z0, cx1, cy1, z1));
                                    segs.Add(Seg("GZ-1柱身斜腹杆", 2, cx0, cy0, z0, ax1, ay1, z1));
                                }
                            }
                        }
                        else
                        {
                            // GZ-2 双肢钢管人字格构中柱
                            segs.Add(Seg("GZ-2中柱主材", 0, xCol, -baseHalfY, 0, xCol, -topCapR, colH));
                            segs.Add(Seg("GZ-2中柱主材", 0, xCol, baseHalfY, 0, xCol, topCapR, colH));

                            for (int k = 0; k < colSegs; k++)
                            {
                                double u0 = (double)k / colSegs;
                                double u1 = (double)(k + 1) / colSegs;
                                double z0 = colH * u0;
                                double z1 = colH * u1;
                                double y0 = baseHalfY + (topCapR - baseHalfY) * u0;
                                double y1 = baseHalfY + (topCapR - baseHalfY) * u1;

                                segs.Add(Seg("GZ-2柱身横隔", 2, xCol, -y1, z1, xCol, y1, z1));
                                segs.Add(Seg("GZ-2柱身斜腹杆", 2, xCol, -y0, z0, xCol, y1, z1));
                                segs.Add(Seg("GZ-2柱身斜腹杆", 2, xCol, y0, z0, xCol, -y1, z1));
                            }
                        }

                        // 柱顶避雷针 BLZ-1（端柱与偶数柱）或避雷线柱 DZ-1（奇数中柱）
                        if (isEndCol || i % 2 == 0)
                        {
                            double blzH = Math.Max(12000.0, colH * 0.65);
                            double zMid1 = colH + blzH * 0.45;
                            double zMid2 = colH + blzH * 0.78;
                            segs.Add(Seg("BLZ-1避雷针下段", 0, xCol, 0, colH, xCol, 0, zMid1));
                            segs.Add(Seg("BLZ-1避雷针中段", 1, xCol, 0, zMid1, xCol, 0, zMid2));
                            segs.Add(Seg("BLZ-1避雷针上段", 2, xCol, 0, zMid2, xCol, 0, colH + blzH));
                        }
                        else
                        {
                            double dzH = Math.Max(6500.0, colH * 0.32);
                            segs.Add(Seg("DZ-1柱顶避雷线柱", 0, xCol, 0, colH, xCol, 0, colH + dzH));
                        }
                    }

                    // 2. 各跨 GL-1 正三角形空间格构挂线横梁与 GDB 梁上检修走道
                    double beamH = Math.Max(1800.0, Math.Min(2600.0, baySpan * 0.082));
                    double beamHalfW = Math.Max(650.0, beamH * 0.38);
                    double zTop = colH;
                    double zBot = colH - beamH;
                    int panels = Math.Max(8, Math.Min(16, (int)Math.Round(baySpan / 2200.0)));

                    for (int b = 0; b < nBays; b++)
                    {
                        double xStart = b * baySpan;
                        double xEnd = (b + 1) * baySpan;
                        double dx = (xEnd - xStart) / panels;

                        // 三根主弦杆（1上弦 + 2下弦）
                        segs.Add(Seg("GL-1格构梁上弦", 1, xStart, 0, zTop, xEnd, 0, zTop));
                        segs.Add(Seg("GL-1格构梁下弦", 1, xStart, -beamHalfW, zBot, xEnd, -beamHalfW, zBot));
                        segs.Add(Seg("GL-1格构梁下弦", 1, xStart, beamHalfW, zBot, xEnd, beamHalfW, zBot));

                        // GDB 梁上检修走道双纵梁
                        segs.Add(Seg("GDB梁上走道纵梁", 2, xStart, -200.0, zBot + 80.0, xEnd, -200.0, zBot + 80.0));
                        segs.Add(Seg("GDB梁上走道纵梁", 2, xStart, 200.0, zBot + 80.0, xEnd, 200.0, zBot + 80.0));

                        for (int p = 0; p <= panels; p++)
                        {
                            double x = xStart + p * dx;
                            // 横向三角形隔框
                            segs.Add(Seg("GL-1梁底横撑", 2, x, -beamHalfW, zBot, x, beamHalfW, zBot));
                            segs.Add(Seg("GL-1梁侧竖腹杆", 2, x, -beamHalfW, zBot, x, 0, zTop));
                            segs.Add(Seg("GL-1梁侧竖腹杆", 2, x, beamHalfW, zBot, x, 0, zTop));

                            if (p < panels)
                            {
                                double xNext = x + dx;
                                // 两侧斜腹杆与底面平联斜杆（交替布置）
                                if (p % 2 == 0)
                                {
                                    segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, -beamHalfW, zBot, xNext, 0, zTop));
                                    segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, beamHalfW, zBot, xNext, 0, zTop));
                                    segs.Add(Seg("GL-1梁底平联", 2, x, -beamHalfW, zBot, xNext, beamHalfW, zBot));
                                }
                                else
                                {
                                    segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, 0, zTop, xNext, -beamHalfW, zBot));
                                    segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, 0, zTop, xNext, beamHalfW, zBot));
                                    segs.Add(Seg("GL-1梁底平联", 2, x, beamHalfW, zBot, xNext, -beamHalfW, zBot));
                                }
                            }
                        }
                    }
                    break;
                }
                case ParametricStructureType.GantryEndColumn500kV:
                {
                    // 500kV 构架三肢钢管格构端柱 GZ-1（参考 B7382S-T0302-03：底面三肢三角形布置，顶标高 24.2m）
                    double baseHalfY = Math.Max(1400.0, sp * 0.5);
                    double outX = Math.Max(1600.0, wd);
                    double colH = Math.Max(10000.0, ht);
                    double topR = 380.0;
                    int segsCount = Math.Max(4, Math.Min(10, bays));

                    double[] bx = { 0.0, 0.0, -outX };
                    double[] by = { -baseHalfY, baseHalfY, 0.0 };
                    double[] tx = { 0.0, 0.0, -topR };
                    double[] ty = { -topR, topR, 0.0 };

                    for (int leg = 0; leg < 3; leg++)
                        segs.Add(Seg("GZ-1端柱主钢管", 0, bx[leg], by[leg], 0, tx[leg], ty[leg], colH));

                    for (int k = 0; k < segsCount; k++)
                    {
                        double u0 = (double)k / segsCount;
                        double u1 = (double)(k + 1) / segsCount;
                        double z0 = colH * u0, z1 = colH * u1;

                        for (int e = 0; e < 3; e++)
                        {
                            int n = (e + 1) % 3;
                            double ax0 = bx[e] + (tx[e] - bx[e]) * u0, ay0 = by[e] + (ty[e] - by[e]) * u0;
                            double ax1 = bx[e] + (tx[e] - bx[e]) * u1, ay1 = by[e] + (ty[e] - by[e]) * u1;
                            double cx0 = bx[n] + (tx[n] - bx[n]) * u0, cy0 = by[n] + (ty[n] - by[n]) * u0;
                            double cx1 = bx[n] + (tx[n] - bx[n]) * u1, cy1 = by[n] + (ty[n] - by[n]) * u1;

                            segs.Add(Seg("GZ-1水平横隔", 1, ax1, ay1, z1, cx1, cy1, z1));
                            segs.Add(Seg("GZ-1交叉斜腹杆", 2, ax0, ay0, z0, cx1, cy1, z1));
                            segs.Add(Seg("GZ-1交叉斜腹杆", 2, cx0, cy0, z0, ax1, ay1, z1));
                        }
                    }
                    break;
                }
                case ParametricStructureType.GantryMidColumn500kV:
                {
                    // 500kV 构架双肢人字格构中柱 GZ-2（参考 B7382S-T0302-04：底根开 5050mm，顶标高 24.2m）
                    double baseHalfY = Math.Max(1400.0, sp * 0.5);
                    double colH = Math.Max(10000.0, ht);
                    double topHalfY = 360.0;
                    int segsCount = Math.Max(4, Math.Min(10, bays));

                    segs.Add(Seg("GZ-2中柱主钢管", 0, 0, -baseHalfY, 0, 0, -topHalfY, colH));
                    segs.Add(Seg("GZ-2中柱主钢管", 0, 0, baseHalfY, 0, 0, topHalfY, colH));

                    for (int k = 0; k < segsCount; k++)
                    {
                        double u0 = (double)k / segsCount;
                        double u1 = (double)(k + 1) / segsCount;
                        double z0 = colH * u0, z1 = colH * u1;
                        double y0 = baseHalfY + (topHalfY - baseHalfY) * u0;
                        double y1 = baseHalfY + (topHalfY - baseHalfY) * u1;

                        segs.Add(Seg("GZ-2水平横隔", 1, 0, -y1, z1, 0, y1, z1));
                        segs.Add(Seg("GZ-2交叉斜腹杆", 2, 0, -y0, z0, 0, y1, z1));
                        segs.Add(Seg("GZ-2交叉斜腹杆", 2, 0, y0, z0, 0, -y1, z1));
                    }
                    break;
                }
                case ParametricStructureType.GantryLatticeBeam500kV:
                {
                    // 500kV 三角形空间格构挂线横梁 GL-1（参考 B7382S-T0302-05：跨度 26000mm，底宽 1550mm，梁高 2100mm）
                    double beamSpan = Math.Max(8000.0, sp);
                    double halfW = Math.Max(550.0, wd * 0.5);
                    double beamH = Math.Max(1200.0, ht);
                    int panels = Math.Max(6, Math.Min(18, bays));
                    double dx = beamSpan / panels;

                    // 1 上弦 + 2 下弦钢管
                    segs.Add(Seg("GL-1格构梁上弦", 0, 0, 0, beamH, beamSpan, 0, beamH));
                    segs.Add(Seg("GL-1格构梁下弦", 1, 0, -halfW, 0, beamSpan, -halfW, 0));
                    segs.Add(Seg("GL-1格构梁下弦", 1, 0, halfW, 0, beamSpan, halfW, 0));

                    for (int p = 0; p <= panels; p++)
                    {
                        double x = p * dx;
                        segs.Add(Seg("GL-1梁底横撑", 2, x, -halfW, 0, x, halfW, 0));
                        segs.Add(Seg("GL-1梁侧竖腹杆", 2, x, -halfW, 0, x, 0, beamH));
                        segs.Add(Seg("GL-1梁侧竖腹杆", 2, x, halfW, 0, x, 0, beamH));

                        if (p < panels)
                        {
                            double xn = x + dx;
                            if (p % 2 == 0)
                            {
                                segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, -halfW, 0, xn, 0, beamH));
                                segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, halfW, 0, xn, 0, beamH));
                                segs.Add(Seg("GL-1梁底平联", 2, x, -halfW, 0, xn, halfW, 0));
                            }
                            else
                            {
                                segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, 0, beamH, xn, -halfW, 0));
                                segs.Add(Seg("GL-1梁侧斜腹杆", 2, x, 0, beamH, xn, halfW, 0));
                                segs.Add(Seg("GL-1梁底平联", 2, x, halfW, 0, xn, -halfW, 0));
                            }
                        }
                    }
                    break;
                }
                case ParametricStructureType.GantryBeamWalkway500kV:
                {
                    // 构架梁上格栅检修走道 GDB-1/GDB-2（参考 B7382S-T0302-06：宽 400mm，L50×5 边角钢 + G203 钢格栅 + Φ32 固定管）
                    double walkLen = Math.Max(2000.0, sp);
                    double halfW = Math.Max(180.0, wd * 0.5);
                    int segsCount = Math.Max(4, Math.Min(14, bays));
                    double dx = walkLen / segsCount;

                    // 两侧 L50×5 边角钢纵梁
                    segs.Add(Seg("GDB边角钢纵梁", 1, 0, -halfW, 0, walkLen, -halfW, 0));
                    segs.Add(Seg("GDB边角钢纵梁", 1, 0, halfW, 0, walkLen, halfW, 0));

                    // 格栅扁钢承载横肋与底部 Φ32 固定支撑管
                    for (int i = 0; i <= segsCount; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("GDB横肋与固定管", 2, x, -halfW, 0, x, halfW, 0));
                        segs.Add(Seg("GDB连接支腿", 2, x, -halfW + 30.0, -110.0, x, -halfW + 30.0, 0));
                        segs.Add(Seg("GDB连接支腿", 2, x, halfW - 30.0, -110.0, x, halfW - 30.0, 0));
                    }
                    // 中间纵向格栅扁钢骨架
                    segs.Add(Seg("GDB格栅纵向承载筋", 2, 0, -halfW * 0.45, 0, walkLen, -halfW * 0.45, 0));
                    segs.Add(Seg("GDB格栅纵向承载筋", 2, 0, 0, 0, walkLen, 0, 0));
                    segs.Add(Seg("GDB格栅纵向承载筋", 2, 0, halfW * 0.45, 0, walkLen, halfW * 0.45, 0));
                    break;
                }
                case ParametricStructureType.GantryGroundWirePost500kV:
                {
                    // 500kV 构架柱顶避雷线柱 DZ-1（参考 B7382S-T0302-07：Φ480×10 钢管，高 7800mm，底部加劲法兰 + 顶部挂线耳板）
                    double postH = Math.Max(3000.0, ht);
                    segs.Add(Seg("DZ-1避雷线主钢管", 0, 0, 0, 0, 0, 0, postH));
                    // 顶部挂线耳板外伸悬臂示意杆
                    segs.Add(Seg("DZ-1顶部挂线耳板", 1, 0, 0, postH - 180.0, 385.0, 0, postH - 180.0));
                    break;
                }
                case ParametricStructureType.TaperedLightningRod500kV:
                {
                    // 500kV 多段变径法兰避雷针 BLZ-1（参考 B7382S-T0302-08：总高 25.8m，6 段变径圆管 + 分段法兰）
                    double rodH = Math.Max(10000.0, ht);
                    double z1 = rodH * 0.31;  // Φ480 下段
                    double z2 = rodH * 0.56;  // Φ480->Φ377
                    double z3 = rodH * 0.76;  // Φ377->Φ299
                    double z4 = rodH * 0.93;  // Φ299->Φ219
                    double z5 = rodH * 0.97;  // Φ121 上段
                    segs.Add(Seg("BLZ-1避雷针底部主段", 0, 0, 0, 0, 0, 0, z1));
                    segs.Add(Seg("BLZ-1避雷针下中段", 0, 0, 0, z1, 0, 0, z2));
                    segs.Add(Seg("BLZ-1避雷针中段", 1, 0, 0, z2, 0, 0, z3));
                    segs.Add(Seg("BLZ-1避雷针上中段", 1, 0, 0, z3, 0, 0, z4));
                    segs.Add(Seg("BLZ-1避雷针上部细段", 2, 0, 0, z4, 0, 0, z5));
                    segs.Add(Seg("BLZ-1避雷针针尖", 2, 0, 0, z5, 0, 0, rodH));
                    break;
                }
                case ParametricStructureType.GantryAccessLadder500kV:
                {
                    // 500kV 构架爬梯与防坠落装置 GT-1/GT-2（参考 B7382S-T0302-09/10：宽 440mm，步距 300mm，含中央防坠导轨与柱身抱箍支架）
                    double ladderH = Math.Max(4000.0, ht);
                    double halfW = Math.Max(200.0, wd * 0.5);
                    double bracketDepth = 360.0;

                    // 左右梯边主钢管（Φ42×4）与中央防坠落导轨
                    segs.Add(Seg("GT爬梯左侧立管", 1, 0, -halfW, 0, 0, -halfW, ladderH));
                    segs.Add(Seg("GT爬梯右侧立管", 1, 0, halfW, 0, 0, halfW, ladderH));
                    segs.Add(Seg("GT防坠落中央导轨", 2, -25.0, 0, 300.0, -25.0, 0, ladderH));

                    // 踏棍（步距 300mm）
                    int rungs = Math.Max(8, (int)Math.Round(ladderH / 300.0));
                    for (int r = 1; r <= rungs; r++)
                    {
                        double zr = r * (ladderH / (rungs + 1));
                        segs.Add(Seg("GT爬梯踏棍", 2, 0, -halfW, zr, 0, halfW, zr));
                    }

                    // 沿高度每 2400mm 设置一套固定抱箍支架（L70×6 撑臂 + 抱箍横梁）
                    int brackets = Math.Max(2, (int)Math.Ceiling(ladderH / 2400.0));
                    for (int b = 0; b <= brackets; b++)
                    {
                        double zb = Math.Min(ladderH - 200.0, 600.0 + b * (ladderH - 800.0) / Math.Max(1, brackets));
                        segs.Add(Seg("GT固定支架撑臂", 1, 0, -halfW, zb, -bracketDepth, -halfW, zb));
                        segs.Add(Seg("GT固定支架撑臂", 1, 0, halfW, zb, -bracketDepth, halfW, zb));
                        segs.Add(Seg("GT柱身抱箍横梁", 1, -bracketDepth, -halfW - 60.0, zb, -bracketDepth, halfW + 60.0, zb));
                    }
                    break;
                }

                case ParametricStructureType.DirectAirCoolingPlatform:
                {
                    // 直接空冷岛 ACC A 型钢平台 (DL/T 5094)
                    double platH = Math.Max(12000.0, ht);
                    int rows = Math.Max(2, Math.Min(6, bayCount));
                    int cols = Math.Max(2, Math.Min(6, (int)Math.Round(wd / 10000.0)));
                    double dx = sp / rows;
                    double dy = wd / cols;
                    double aFrameH = Math.Max(6500.0, dx * 0.85);
                    double wallH = aFrameH + 2200.0;

                    // 1. 底部支柱阵列与柱间支撑
                    for (int i = 0; i <= rows; i++)
                    {
                        double x = i * dx;
                        for (int j = 0; j <= cols; j++)
                        {
                            double y = j * dy;
                            segs.Add(Seg("ACC空冷支柱", 0, x, y, 0, x, y, platH));
                            if (i < rows && (j == 0 || j == cols))
                                segs.Add(Seg("ACC柱间支撑", 2, x, y, 0, x + dx, y, platH));
                        }
                    }
                    // 2. 空冷平台主次梁与风机桥架
                    for (int i = 0; i <= rows; i++)
                        segs.Add(Seg("ACC平台主梁", 1, i * dx, 0, platH, i * dx, wd, platH));
                    for (int j = 0; j <= cols; j++)
                        segs.Add(Seg("ACC平台纵梁", 1, 0, j * dy, platH, sp, j * dy, platH));
                    for (int i = 0; i < rows; i++)
                    {
                        double xm = (i + 0.5) * dx;
                        segs.Add(Seg("ACC风机桥架梁", 1, xm, 0, platH - 1200.0, xm, wd, platH - 1200.0));
                        // 3. A 型散热器斜柱 + 顶部脊梁 + 水平系杆
                        for (int j = 0; j <= cols; j++)
                        {
                            double y = j * dy;
                            segs.Add(Seg("ACC A型斜柱左", 1, i * dx + 300.0, y, platH, xm, y, platH + aFrameH));
                            segs.Add(Seg("ACC A型斜柱右", 1, (i + 1) * dx - 300.0, y, platH, xm, y, platH + aFrameH));
                            segs.Add(Seg("ACC A型水平系杆", 2, i * dx + dx * 0.25, y, platH + aFrameH * 0.5, (i + 1) * dx - dx * 0.25, y, platH + aFrameH * 0.5));
                        }
                        segs.Add(Seg("ACC A型顶脊梁", 1, xm, 0, platH + aFrameH, xm, wd, platH + aFrameH));
                    }
                    // 4. 四周挡风墙立柱与横梁
                    for (int i = 0; i <= rows; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("ACC挡风墙立柱", 2, x, 0, platH, x, 0, platH + wallH));
                        segs.Add(Seg("ACC挡风墙立柱", 2, x, wd, platH, x, wd, platH + wallH));
                    }
                    segs.Add(Seg("ACC挡风墙横梁", 2, 0, 0, platH + wallH * 0.5, sp, 0, platH + wallH * 0.5));
                    segs.Add(Seg("ACC挡风墙横梁", 2, 0, wd, platH + wallH * 0.5, sp, wd, platH + wallH * 0.5));
                    segs.Add(Seg("ACC挡风墙顶梁", 2, 0, 0, platH + wallH, sp, 0, platH + wallH));
                    segs.Add(Seg("ACC挡风墙顶梁", 2, 0, wd, platH + wallH, sp, wd, platH + wallH));
                    break;
                }
                case ParametricStructureType.CoalBunkerSteelHopper:
                {
                    // 火电厂原煤斗（上方下圆钢煤斗，DL/T 5047 / DL/T 5094）
                    double topW = Math.Max(3000.0, sp);
                    double topD = Math.Max(3000.0, wd);
                    double totalH = Math.Max(4500.0, ht);
                    double upperH = totalH * 0.38;
                    double outR = Math.Max(400.0, Math.Min(topW, topD) * 0.14);
                    double hx = topW * 0.5, hy = topD * 0.5;

                    // 1. 上口方形支承环梁 + 4 角支承牛腿柱
                    double[,] sq = { { -hx, -hy }, { hx, -hy }, { hx, hy }, { -hx, hy } };
                    for (int i = 0; i < 4; i++)
                    {
                        int nxt = (i + 1) % 4;
                        segs.Add(Seg("煤斗上口主环梁", 0, sq[i, 0], sq[i, 1], totalH, sq[nxt, 0], sq[nxt, 1], totalH));
                        segs.Add(Seg("煤斗直段下环梁", 1, sq[i, 0], sq[i, 1], totalH - upperH, sq[nxt, 0], sq[nxt, 1], totalH - upperH));
                        segs.Add(Seg("煤斗直段竖向加劲肋", 1, sq[i, 0], sq[i, 1], totalH - upperH, sq[i, 0], sq[i, 1], totalH));
                        // 支承牛腿外伸托臂
                        double ox = sq[i, 0] > 0 ? 600.0 : -600.0;
                        double oy = sq[i, 1] > 0 ? 600.0 : -600.0;
                        segs.Add(Seg("煤斗支承牛腿", 0, sq[i, 0], sq[i, 1], totalH - 350.0, sq[i, 0] + ox, sq[i, 1] + oy, totalH - 350.0));
                    }
                    // 2. 上方下圆过渡段 12 根径向加劲肋 + 3 层环向加劲环
                    int nRibs = 12;
                    for (int k = 0; k < nRibs; k++)
                    {
                        double ang = 2.0 * Math.PI * k / nRibs;
                        double cx = Math.Cos(ang), sy = Math.Sin(ang);
                        double scale = 1.0 / Math.Max(Math.Abs(cx) / hx, Math.Abs(sy) / hy);
                        double tx = cx * scale, ty = sy * scale;
                        double bx = outR * cx, by = outR * sy;
                        segs.Add(Seg("上方下圆过渡肋", 1, tx, ty, totalH - upperH, bx, by, 0));
                        segs.Add(Seg("直段壁面竖向加劲肋", 2, tx, ty, totalH - upperH, tx, ty, totalH));
                    }
                    int tiers = Math.Max(2, Math.Min(6, bayCount));
                    for (int t = 1; t <= tiers; t++)
                    {
                        double frac = (double)t / (tiers + 1);
                        double z = frac * (totalH - upperH);
                        for (int k = 0; k < nRibs; k++)
                        {
                            double a0 = 2.0 * Math.PI * k / nRibs;
                            double a1 = 2.0 * Math.PI * ((k + 1) % nRibs) / nRibs;
                            double s0 = 1.0 / Math.Max(Math.Abs(Math.Cos(a0)) / hx, Math.Abs(Math.Sin(a0)) / hy);
                            double s1 = 1.0 / Math.Max(Math.Abs(Math.Cos(a1)) / hx, Math.Abs(Math.Sin(a1)) / hy);
                            double x0 = outR * Math.Cos(a0) * (1.0 - frac) + Math.Cos(a0) * s0 * frac;
                            double y0 = outR * Math.Sin(a0) * (1.0 - frac) + Math.Sin(a0) * s0 * frac;
                            double x1 = outR * Math.Cos(a1) * (1.0 - frac) + Math.Cos(a1) * s1 * frac;
                            double y1 = outR * Math.Sin(a1) * (1.0 - frac) + Math.Sin(a1) * s1 * frac;
                            segs.Add(Seg("煤斗环向加劲环", 2, x0, y0, z, x1, y1, z));
                        }
                    }
                    // 3. 下口圆形出料口环梁
                    for (int k = 0; k < nRibs; k++)
                    {
                        double a0 = 2.0 * Math.PI * k / nRibs;
                        double a1 = 2.0 * Math.PI * ((k + 1) % nRibs) / nRibs;
                        segs.Add(Seg("下口圆形出口环", 0, outR * Math.Cos(a0), outR * Math.Sin(a0), 0, outR * Math.Cos(a1), outR * Math.Sin(a1), 0));
                    }
                    break;
                }
                case ParametricStructureType.LoadingRackPlatform:
                {
                    // 汽车/火车鹤管装卸栈台 (SH/T 3007 / GB 4053)
                    bays = Math.Max(2, Math.Min(10, bayCount));
                    double bayL = sp / bays;
                    double platH = Math.Max(3200.0, ht * 0.55);
                    double roofH = Math.Max(platH + 3400.0, ht);
                    double canopyOut = Math.Max(2200.0, wd * 0.75);

                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * bayL;
                        // 主立柱
                        segs.Add(Seg("栈台主立柱", 0, x, 0, 0, x, 0, roofH));
                        segs.Add(Seg("栈台主立柱", 0, x, wd, 0, x, wd, roofH));
                        // 平台横梁
                        segs.Add(Seg("栈台平台横梁", 1, x, 0, platH, x, wd, platH));
                        // 悬挑防雨棚斜梁（双侧悬挑）
                        segs.Add(Seg("防雨棚悬挑主梁", 1, x, -canopyOut, roofH - 350.0, x, wd * 0.5, roofH));
                        segs.Add(Seg("防雨棚悬挑主梁", 1, x, wd + canopyOut, roofH - 350.0, x, wd * 0.5, roofH));
                        // 顶部防坠落龙门滑轨架立柱与横梁
                        segs.Add(Seg("防坠落龙门横梁", 2, x, -canopyOut * 0.65, platH + 2600.0, x, wd + canopyOut * 0.65, platH + 2600.0));
                        // 平台防护栏杆立柱
                        segs.Add(Seg("栈台护栏立柱", 2, x, 0, platH, x, 0, platH + 1050.0));
                        segs.Add(Seg("栈台护栏立柱", 2, x, wd, platH, x, wd, platH + 1050.0));

                        if (i < bays)
                        {
                            double xm = x + bayL * 0.5;
                            // 活动折梯（踏步自调平骨架，从平台外伸至槽车顶）
                            segs.Add(Seg("活动折梯斜梁", 2, xm - 350.0, wd, platH, xm - 350.0, wd + 1450.0, platH - 650.0));
                            segs.Add(Seg("活动折梯斜梁", 2, xm + 350.0, wd, platH, xm + 350.0, wd + 1450.0, platH - 650.0));
                            const int treadCount = 6;
                            for (int t = 1; t <= treadCount; t++)
                            {
                                double frac = (double)t / treadCount;
                                double yt = wd + 1450.0 * frac;
                                double zt = platH - 650.0 * frac;
                                segs.Add(Seg("活动折梯踏步横档", 2, xm - 350.0, yt, zt, xm + 350.0, yt, zt));
                            }
                        }
                    }
                    // 纵向纵梁、防雨棚檩条、防坠落滑轨及护栏扶手
                    segs.Add(Seg("栈台纵梁", 1, 0, 0, platH, sp, 0, platH));
                    segs.Add(Seg("栈台纵梁", 1, 0, wd, platH, sp, wd, platH));
                    segs.Add(Seg("防雨棚屋脊檩条", 2, 0, wd * 0.5, roofH, sp, wd * 0.5, roofH));
                    segs.Add(Seg("防雨棚檐口檩条", 2, 0, -canopyOut, roofH - 350.0, sp, -canopyOut, roofH - 350.0));
                    segs.Add(Seg("防雨棚檐口檩条", 2, 0, wd + canopyOut, roofH - 350.0, sp, wd + canopyOut, roofH - 350.0));
                    segs.Add(Seg("防坠落滑轨梁", 2, 0, -canopyOut * 0.65, platH + 2600.0, sp, -canopyOut * 0.65, platH + 2600.0));
                    segs.Add(Seg("防坠落滑轨梁", 2, 0, wd + canopyOut * 0.65, platH + 2600.0, sp, wd + canopyOut * 0.65, platH + 2600.0));
                    segs.Add(Seg("栈台护栏扶手", 2, 0, 0, platH + 1050.0, sp, 0, platH + 1050.0));
                    segs.Add(Seg("栈台护栏扶手", 2, 0, wd, platH + 1050.0, sp, wd, platH + 1050.0));
                    break;
                }
                case ParametricStructureType.BlastFurnaceSteelFrame:
                {
                    // 高炉炉体框架与热风炉平台 (GB 50017 / 冶金工业钢结构设计手册)
                    double fw = Math.Max(10000.0, sp);
                    double fd = Math.Max(10000.0, wd);
                    double fh = Math.Max(22000.0, ht);
                    int levels = Math.Max(3, Math.Min(7, bayCount));
                    double[,] cols = { { 0, 0 }, { fw, 0 }, { fw, fd }, { 0, fd } };

                    // 1. 四角重型主柱 + 层间环梁与交叉支撑
                    for (int i = 0; i < 4; i++)
                        segs.Add(Seg("高炉框架主柱", 0, cols[i, 0], cols[i, 1], 0, cols[i, 0], cols[i, 1], fh));

                    for (int lv = 1; lv <= levels; lv++)
                    {
                        double z = fh * lv / levels;
                        double zPrev = fh * (lv - 1) / levels;
                        for (int i = 0; i < 4; i++)
                        {
                            int nxt = (i + 1) % 4;
                            segs.Add(Seg("高炉炉体平台主梁", 1, cols[i, 0], cols[i, 1], z, cols[nxt, 0], cols[nxt, 1], z));
                            segs.Add(Seg("高炉柱间X支撑", 2, cols[i, 0], cols[i, 1], zPrev, cols[nxt, 0], cols[nxt, 1], z));
                        }
                    }
                    // 2. 炉顶重型悬臂吊装梁
                    segs.Add(Seg("炉顶检修吊梁", 0, -2500.0, fd * 0.5, fh + 1800.0, fw + 2500.0, fd * 0.5, fh + 1800.0));
                    segs.Add(Seg("炉顶吊梁立柱", 1, 0, fd * 0.5, fh, 0, fd * 0.5, fh + 1800.0));
                    segs.Add(Seg("炉顶吊梁立柱", 1, fw, fd * 0.5, fh, fw, fd * 0.5, fh + 1800.0));
                    // 3. 侧向热风炉多层操作平台与两端可靠落地的下降管支架
                    double stoveX = fw + 5500.0;
                    double stoveH = fh * 0.65;
                    double stoveY0 = fd * 0.2, stoveY1 = fd * 0.8;
                    segs.Add(Seg("热风炉平台立柱", 1, stoveX, stoveY0, 0, stoveX, stoveY0, stoveH));
                    segs.Add(Seg("热风炉平台立柱", 1, stoveX, stoveY1, 0, stoveX, stoveY1, stoveH));
                    segs.Add(Seg("热风炉平台靠炉立柱", 1, fw, stoveY0, 0, fw, stoveY0, stoveH));
                    segs.Add(Seg("热风炉平台靠炉立柱", 1, fw, stoveY1, 0, fw, stoveY1, stoveH));
                    double[] stoveTiers = { stoveH * 0.35, stoveH * 0.68, stoveH };
                    double prevStoveZ = 0.0;
                    for (int st = 0; st < stoveTiers.Length; st++)
                    {
                        double zSt = stoveTiers[st];
                        segs.Add(Seg("热风炉平台靠炉边梁", 1, fw, stoveY0, zSt, fw, stoveY1, zSt));
                        segs.Add(Seg("热风炉连廊主梁", 1, fw, stoveY0, zSt, stoveX, stoveY0, zSt));
                        segs.Add(Seg("热风炉连廊主梁", 1, fw, stoveY1, zSt, stoveX, stoveY1, zSt));
                        segs.Add(Seg("热风炉平台端梁", 1, stoveX, stoveY0, zSt, stoveX, stoveY1, zSt));
                        // 外侧柱间交叉支撑与侧面斜撑
                        segs.Add(Seg("热风炉平台柱间斜撑", 2, stoveX, stoveY0, prevStoveZ, stoveX, stoveY1, zSt));
                        segs.Add(Seg("热风炉平台柱间斜撑", 2, stoveX, stoveY1, prevStoveZ, stoveX, stoveY0, zSt));
                        segs.Add(Seg("热风炉平台柱间斜撑", 2, fw, stoveY0, prevStoveZ, stoveX, stoveY0, zSt));
                        segs.Add(Seg("热风炉平台柱间斜撑", 2, fw, stoveY1, prevStoveZ, stoveX, stoveY1, zSt));
                        prevStoveZ = zSt;
                    }
                    // 下降管斜向支架：上端落于高炉顶层东侧边梁中点，下端落于热风炉中层端梁中点并配竖杆连接顶层端梁
                    segs.Add(Seg("下降管斜向支架", 2, fw, fd * 0.5, fh, stoveX, fd * 0.5, stoveTiers[1]));
                    segs.Add(Seg("下降管支架竖杆", 2, stoveX, fd * 0.5, stoveTiers[1], stoveX, fd * 0.5, stoveH));
                    break;
                }
                case ParametricStructureType.EspScrReactorSteelFrame:
                {
                    // 除尘器/脱硫脱硝反应器钢架 (GB 50017 / DL/T 5094)
                    bays = Math.Max(2, Math.Min(6, bayCount));
                    double dx = sp / bays;
                    double hopperH = Math.Max(3200.0, ht * 0.26);
                    int catLayers = Math.Max(2, Math.Min(4, bays));

                    // 1. 反应器四周立柱与柱间交叉支撑
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("反应器主立柱", 0, x, 0, 0, x, 0, ht));
                        segs.Add(Seg("反应器主立柱", 0, x, wd, 0, x, wd, ht));
                        segs.Add(Seg("灰斗顶主横梁", 1, x, 0, hopperH, x, wd, hopperH));
                        segs.Add(Seg("反应器顶梁", 1, x, 0, ht, x, wd, ht));
                        if (i < bays)
                        {
                            segs.Add(Seg("反应器竖向支撑", 2, x, 0, 0, x + dx, 0, hopperH));
                            segs.Add(Seg("反应器竖向支撑", 2, x, wd, 0, x + dx, wd, hopperH));
                            // 2. 底部四棱锥灰斗斜棱与闭合底口环梁
                            double xm = x + dx * 0.5, ym = wd * 0.5;
                            double zOut = hopperH * 0.25;
                            segs.Add(Seg("灰斗斜棱角钢", 2, x, 0, hopperH, xm - 300.0, ym - 300.0, zOut));
                            segs.Add(Seg("灰斗斜棱角钢", 2, x + dx, 0, hopperH, xm + 300.0, ym - 300.0, zOut));
                            segs.Add(Seg("灰斗斜棱角钢", 2, x + dx, wd, hopperH, xm + 300.0, ym + 300.0, zOut));
                            segs.Add(Seg("灰斗斜棱角钢", 2, x, wd, hopperH, xm - 300.0, ym + 300.0, zOut));
                            segs.Add(Seg("灰斗底口环梁", 2, xm - 300.0, ym - 300.0, zOut, xm + 300.0, ym - 300.0, zOut));
                            segs.Add(Seg("灰斗底口环梁", 2, xm + 300.0, ym - 300.0, zOut, xm + 300.0, ym + 300.0, zOut));
                            segs.Add(Seg("灰斗底口环梁", 2, xm + 300.0, ym + 300.0, zOut, xm - 300.0, ym + 300.0, zOut));
                            segs.Add(Seg("灰斗底口环梁", 2, xm - 300.0, ym + 300.0, zOut, xm - 300.0, ym - 300.0, zOut));
                        }
                    }
                    // 3. 多层 SCR 催化剂支承梁（承重横梁 + 纵梁 + 中梁，确保中梁逐榀支承落地）
                    for (int lv = 1; lv <= catLayers; lv++)
                    {
                        double z = hopperH + (ht - hopperH) * lv / (catLayers + 1);
                        for (int i = 0; i <= bays; i++)
                        {
                            double x = i * dx;
                            segs.Add(Seg("催化剂层承重横梁", 1, x, 0, z, x, wd, z));
                        }
                        segs.Add(Seg("催化剂层纵梁", 1, 0, 0, z, sp, 0, z));
                        segs.Add(Seg("催化剂层纵梁", 1, 0, wd, z, sp, wd, z));
                        segs.Add(Seg("催化剂层中梁", 1, 0, wd * 0.5, z, sp, wd * 0.5, z));
                    }
                    // 4. 顶部单轨检修吊梁
                    segs.Add(Seg("催化剂检修吊梁", 0, -1800.0, wd * 0.5, ht + 1400.0, sp + 1800.0, wd * 0.5, ht + 1400.0));
                    segs.Add(Seg("检修吊梁支腿", 2, 0, wd * 0.5, ht, 0, wd * 0.5, ht + 1400.0));
                    segs.Add(Seg("检修吊梁支腿", 2, sp, wd * 0.5, ht, sp, wd * 0.5, ht + 1400.0));
                    break;
                }
                case ParametricStructureType.CableStayedBridgePylonAnchor:
                {
                    // 斜拉桥钢索塔与钢锚箱 (JTG D64-2015)
                    double pylonH = Math.Max(30000.0, ht);
                    double baseW = Math.Max(14000.0, wd);
                    double topW = Math.Max(2200.0, baseW * 0.16);
                    double hy0 = baseW * 0.5, hy1 = topW * 0.5;

                    // 1. A 型 / 钻石型双塔柱（底部外扩、中上部收敛至索塔锚固区）
                    double zMid = pylonH * 0.28;
                    double hyMid = hy0 * 1.05;
                    segs.Add(Seg("钢索塔下塔柱左", 0, 0, -hy0, 0, 0, -hyMid, zMid));
                    segs.Add(Seg("钢索塔下塔柱右", 0, 0, hy0, 0, 0, hyMid, zMid));
                    segs.Add(Seg("钢索塔中上塔柱左", 0, 0, -hyMid, zMid, 0, -hy1, pylonH));
                    segs.Add(Seg("钢索塔中上塔柱右", 0, 0, hyMid, zMid, 0, hy1, pylonH));

                    // 2. 下/中/上三道钢横梁
                    double zBeam1 = zMid;
                    double zBeam2 = pylonH * 0.62;
                    double hy2 = hyMid + (hy1 - hyMid) * ((zBeam2 - zMid) / (pylonH - zMid));
                    segs.Add(Seg("索塔下横梁", 1, 0, -hyMid, zBeam1, 0, hyMid, zBeam1));
                    segs.Add(Seg("索塔中横梁", 1, 0, -hy2, zBeam2, 0, hy2, zBeam2));
                    segs.Add(Seg("索塔上横梁", 1, 0, -hy1, pylonH - 800.0, 0, hy1, pylonH - 800.0));

                    // 3. 上塔柱锚固区钢锚箱与双侧斜拉索导向管
                    int anchorPairs = Math.Max(4, Math.Min(10, bayCount));
                    double anchorStartZ = pylonH * 0.68;
                    double anchorEndZ = pylonH * 0.96;
                    for (int k = 0; k < anchorPairs; k++)
                    {
                        double za = anchorStartZ + (anchorEndZ - anchorStartZ) * k / Math.Max(1, anchorPairs - 1);
                        double hyA = hyMid + (hy1 - hyMid) * ((za - zMid) / (pylonH - zMid));
                        segs.Add(Seg("塔内钢锚箱横隔", 1, -750.0, -hyA, za, 750.0, -hyA, za));
                        segs.Add(Seg("塔内钢锚箱横隔", 1, -750.0, hyA, za, 750.0, hyA, za));
                        // 双侧斜拉索锚固导向管示意（35°~55°）
                        double ang = (32.0 + 22.0 * k / Math.Max(1, anchorPairs - 1)) * Math.PI / 180.0;
                        double stubL = 3200.0;
                        segs.Add(Seg("斜拉索锚固导管", 2, 0, -hyA, za, stubL * Math.Cos(ang), -hyA, za - stubL * Math.Sin(ang)));
                        segs.Add(Seg("斜拉索锚固导管", 2, 0, -hyA, za, -stubL * Math.Cos(ang), -hyA, za - stubL * Math.Sin(ang)));
                        segs.Add(Seg("斜拉索锚固导管", 2, 0, hyA, za, stubL * Math.Cos(ang), hyA, za - stubL * Math.Sin(ang)));
                        segs.Add(Seg("斜拉索锚固导管", 2, 0, hyA, za, -stubL * Math.Cos(ang), hyA, za - stubL * Math.Sin(ang)));
                    }
                    break;
                }
                case ParametricStructureType.HighwaySignGantry:
                {
                    // 高速跨线门架（ETC / 情报板，JTG D60 / JT/T 交通标志门架）
                    double clearH = Math.Max(5500.0, ht);
                    double beamH = Math.Max(1200.0, Math.Min(2200.0, sp * 0.065));
                    double beamW = Math.Max(1000.0, Math.Min(1600.0, wd));
                    double hy = beamW * 0.5;
                    int segsN = Math.Max(6, Math.Min(20, (int)Math.Round(sp / 2200.0)));
                    double dx = sp / segsN;

                    // 1. 左右双管格构立柱 + 柱间横缀管
                    foreach (double xCol in new[] { 0.0, sp })
                    {
                        segs.Add(Seg("门架主立柱管", 0, xCol, -hy, 0, xCol, -hy, clearH + beamH));
                        segs.Add(Seg("门架主立柱管", 0, xCol, hy, 0, xCol, hy, clearH + beamH));
                        int colPanels = Math.Max(3, (int)Math.Round(clearH / 1600.0));
                        for (int c = 0; c < colPanels; c++)
                        {
                            double z0 = clearH * c / colPanels;
                            double z1 = clearH * (c + 1) / colPanels;
                            segs.Add(Seg("立柱横缀管", 2, xCol, -hy, z1, xCol, hy, z1));
                            segs.Add(Seg("立柱斜腹管", 2, xCol, -hy, z0, xCol, hy, z1));
                        }
                    }
                    // 2. 跨线矩形空间管桁架横梁（4 弦杆 + 腹杆）
                    segs.Add(Seg("横梁下弦管", 0, 0, -hy, clearH, sp, -hy, clearH));
                    segs.Add(Seg("横梁下弦管", 0, 0, hy, clearH, sp, hy, clearH));
                    segs.Add(Seg("横梁上弦管", 0, 0, -hy, clearH + beamH, sp, -hy, clearH + beamH));
                    segs.Add(Seg("横梁上弦管", 0, 0, hy, clearH + beamH, sp, hy, clearH + beamH));
                    for (int i = 0; i <= segsN; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("横梁竖腹杆", 2, x, -hy, clearH, x, -hy, clearH + beamH));
                        segs.Add(Seg("横梁竖腹杆", 2, x, hy, clearH, x, hy, clearH + beamH));
                        segs.Add(Seg("横梁底平联", 2, x, -hy, clearH, x, hy, clearH));
                        if (i < segsN)
                        {
                            segs.Add(Seg("横梁斜腹杆", 2, x, -hy, clearH, x + dx, -hy, clearH + beamH));
                            segs.Add(Seg("横梁斜腹杆", 2, x, hy, clearH + beamH, x + dx, hy, clearH));
                        }
                    }
                    // 3. 左侧检修爬梯（含踏步与连柱撑杆）+ 横梁顶面检修走道护栏（含立柱、中杆与扶手）
                    double ladderTopZ = clearH + beamH;
                    segs.Add(Seg("门架检修爬梯立杆", 2, -450.0, -220.0, 0, -450.0, -220.0, ladderTopZ));
                    segs.Add(Seg("门架检修爬梯立杆", 2, -450.0, 220.0, 0, -450.0, 220.0, ladderTopZ));
                    int rungCount = Math.Max(6, (int)Math.Floor(ladderTopZ / 350.0));
                    for (int r = 1; r <= rungCount; r++)
                    {
                        double zr = ladderTopZ * r / rungCount;
                        segs.Add(Seg("门架检修爬梯踏步", 2, -450.0, -220.0, zr, -450.0, 220.0, zr));
                    }
                    int tiePanels = Math.Max(3, (int)Math.Round(clearH / 1600.0));
                    for (int c = 1; c <= tiePanels; c++)
                    {
                        double zTie = clearH * c / tiePanels;
                        segs.Add(Seg("爬梯连柱撑杆", 2, -450.0, -220.0, zTie, 0.0, -220.0, zTie));
                        segs.Add(Seg("爬梯连柱撑杆", 2, -450.0, 220.0, zTie, 0.0, 220.0, zTie));
                    }
                    segs.Add(Seg("爬梯连柱撑杆", 2, -450.0, -220.0, ladderTopZ, 0.0, -220.0, ladderTopZ));
                    segs.Add(Seg("爬梯连柱撑杆", 2, -450.0, 220.0, ladderTopZ, 0.0, 220.0, ladderTopZ));

                    for (int i = 0; i <= segsN; i++)
                    {
                        double x = i * dx;
                        segs.Add(Seg("横梁检修护栏立柱", 2, x, hy, ladderTopZ, x, hy, ladderTopZ + 1050.0));
                    }
                    segs.Add(Seg("横梁检修护栏中杆", 2, 0, hy, ladderTopZ + 550.0, sp, hy, ladderTopZ + 550.0));
                    segs.Add(Seg("横梁检修护栏", 2, 0, hy, ladderTopZ + 1050.0, sp, hy, ladderTopZ + 1050.0));
                    break;
                }
                case ParametricStructureType.RebarTrussDeckUnit:
                {
                    // 钢筋桁架楼承板单元 (22G522-1 / GB/T 12755)
                    double deckL = Math.Max(1500.0, sp);
                    double deckW = Math.Max(576.0, Math.Min(1200.0, wd));
                    double trussH = Math.Max(70.0, Math.Min(270.0, ht));
                    int trussCount = Math.Max(2, Math.Min(6, (int)Math.Round(deckW / 200.0)));
                    double pitch = deckW / trussCount;
                    double step = 200.0;
                    int steps = Math.Max(4, (int)Math.Round(deckL / step));
                    double dx = deckL / steps;

                    // 1. 镀锌底板边框 + 端头封堵板
                    segs.Add(Seg("镀锌底板边肋", 1, 0, 0, 0, deckL, 0, 0));
                    segs.Add(Seg("镀锌底板边肋", 1, 0, deckW, 0, deckL, deckW, 0));
                    segs.Add(Seg("端头支座封堵板", 1, 0, 0, 0, 0, deckW, 0));
                    segs.Add(Seg("端头支座封堵板", 1, deckL, 0, 0, deckL, deckW, 0));

                    // 2. 平行三角形钢筋桁架（1 上弦 + 2 下弦 + 连续之字形斜腹杆）
                    for (int t = 0; t < trussCount; t++)
                    {
                        double yc = (t + 0.5) * pitch;
                        double halfBot = Math.Min(45.0, pitch * 0.28);
                        segs.Add(Seg("桁架上弦钢筋", 0, 0, yc, trussH, deckL, yc, trussH));
                        segs.Add(Seg("桁架下弦钢筋", 1, 0, yc - halfBot, 15.0, deckL, yc - halfBot, 15.0));
                        segs.Add(Seg("桁架下弦钢筋", 1, 0, yc + halfBot, 15.0, deckL, yc + halfBot, 15.0));
                        for (int s = 0; s < steps; s++)
                        {
                            double x0 = s * dx, xm = (s + 0.5) * dx, x1 = (s + 1) * dx;
                            segs.Add(Seg("桁架腹杆钢筋", 2, x0, yc - halfBot, 15.0, xm, yc, trussH));
                            segs.Add(Seg("桁架腹杆钢筋", 2, xm, yc, trussH, x1, yc - halfBot, 15.0));
                            segs.Add(Seg("桁架腹杆钢筋", 2, x0, yc + halfBot, 15.0, xm, yc, trussH));
                            segs.Add(Seg("桁架腹杆钢筋", 2, xm, yc, trussH, x1, yc + halfBot, 15.0));
                        }
                    }
                    break;
                }
                case ParametricStructureType.RidgeVentilatorFrame:
                {
                    // 屋脊/顺坡自然通风气楼骨架 (05J621-3 / 18J621-3)
                    double ventL = Math.Max(3000.0, sp);
                    double throatW = Math.Max(1500.0, Math.Min(9000.0, wd));
                    double ventH = Math.Max(1200.0, Math.Min(5500.0, ht));
                    bays = Math.Max(2, Math.Min(12, bayCount));
                    double dx = ventL / bays;
                    double hw = throatW * 0.5;
                    double outerW = hw * 1.45;

                    // 1. 多榀流线型弧形主拱架 + 防雨挡风板外伸支架
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = i * dx;
                        // 喉口基座立柱
                        segs.Add(Seg("气楼喉口立柱", 0, x, -hw, 0, x, -hw, ventH * 0.45));
                        segs.Add(Seg("气楼喉口立柱", 0, x, hw, 0, x, hw, ventH * 0.45));
                        // 流线型弧形主拱架（4 折线段逼近圆弧）
                        segs.Add(Seg("气楼弧形主拱架", 1, x, -outerW, ventH * 0.35, x, -hw * 0.95, ventH * 0.82));
                        segs.Add(Seg("气楼弧形主拱架", 1, x, -hw * 0.95, ventH * 0.82, x, 0, ventH));
                        segs.Add(Seg("气楼弧形主拱架", 1, x, 0, ventH, x, hw * 0.95, ventH * 0.82));
                        segs.Add(Seg("气楼弧形主拱架", 1, x, hw * 0.95, ventH * 0.82, x, outerW, ventH * 0.35));
                        // 挡风板斜撑与防雨百叶支架
                        segs.Add(Seg("气楼挡风板支架", 2, x, -hw, 0, x, -outerW, ventH * 0.35));
                        segs.Add(Seg("气楼挡风板支架", 2, x, hw, 0, x, outerW, ventH * 0.35));
                        segs.Add(Seg("气楼内部水平系杆", 2, x, -hw, ventH * 0.45, x, hw, ventH * 0.45));
                    }
                    // 2. 纵向檩条、喉口泛水收边梁与纵向风撑
                    segs.Add(Seg("气楼顶脊檩条", 1, 0, 0, ventH, ventL, 0, ventH));
                    segs.Add(Seg("气楼挡风板纵梁", 2, 0, -outerW, ventH * 0.35, ventL, -outerW, ventH * 0.35));
                    segs.Add(Seg("气楼挡风板纵梁", 2, 0, outerW, ventH * 0.35, ventL, outerW, ventH * 0.35));
                    segs.Add(Seg("气楼喉口泛水边梁", 1, 0, -hw, 0, ventL, -hw, 0));
                    segs.Add(Seg("气楼喉口泛水边梁", 1, 0, hw, 0, ventL, hw, 0));
                    segs.Add(Seg("气楼纵向斜撑", 2, 0, -hw, 0, dx, -hw, ventH * 0.45));
                    segs.Add(Seg("气楼纵向斜撑", 2, ventL - dx, hw, 0, ventL, hw, ventH * 0.45));
                    break;
                }
                case ParametricStructureType.FlexibleCablePvSupport:
                {
                    // 柔性索光伏支架 (NB/T 10115-2018)
                    double cableSpan = Math.Max(15000.0, Math.Min(40000.0, sp));
                    double rackW = Math.Max(2200.0, wd);
                    double postH = Math.Max(2600.0, ht);
                    double sag = Math.Max(180.0, cableSpan * 0.015);
                    double anchorOut = Math.Max(2800.0, postH * 0.85);
                    int segsN = Math.Max(6, Math.Min(16, bayCount * 2));
                    double dx = cableSpan / segsN;

                    // 1. 两端受力边柱 + 横梁 + 斜拉锚固钢索
                    foreach (double xEnd in new[] { 0.0, cableSpan })
                    {
                        double dir = xEnd == 0.0 ? -1.0 : 1.0;
                        segs.Add(Seg("柔性光伏端边柱", 0, xEnd, 0, 0, xEnd, 0, postH));
                        segs.Add(Seg("柔性光伏端边柱", 0, xEnd, rackW, 0, xEnd, rackW, postH));
                        segs.Add(Seg("端柱顶横梁", 1, xEnd, 0, postH, xEnd, rackW, postH));
                        segs.Add(Seg("端柱柱间斜撑", 2, xEnd, 0, 0, xEnd, rackW, postH));
                        // 背面斜拉锚固索
                        segs.Add(Seg("端部斜拉锚固索", 2, xEnd, 0, postH, xEnd + dir * anchorOut, 0, 0));
                        segs.Add(Seg("端部斜拉锚固索", 2, xEnd, rackW, postH, xEnd + dir * anchorOut, rackW, 0));
                    }
                    // 2. 抛物线垂度承重钢绞线 + 跨中光伏组件横檩 + 跨中抗风稳定索
                    for (int i = 0; i < segsN; i++)
                    {
                        double x0 = i * dx, x1 = (i + 1) * dx;
                        double u0 = (x0 / cableSpan) - 0.5, u1 = (x1 / cableSpan) - 0.5;
                        double z0 = postH - sag * (1.0 - 4.0 * u0 * u0);
                        double z1 = postH - sag * (1.0 - 4.0 * u1 * u1);
                        segs.Add(Seg("主承重预应力钢绞线", 1, x0, 0, z0, x1, 0, z1));
                        segs.Add(Seg("主承重预应力钢绞线", 1, x0, rackW, z0, x1, rackW, z1));
                        segs.Add(Seg("光伏组件横向檩条", 2, x1, 0, z1, x1, rackW, z1));
                    }
                    // 跨中抗风稳定索与下拉立杆
                    double midX = cableSpan * 0.5;
                    double midZ = postH - sag;
                    segs.Add(Seg("跨中抗风稳定撑杆", 2, midX, 0, midZ, midX, 0, midZ - 1200.0));
                    segs.Add(Seg("跨中抗风稳定撑杆", 2, midX, rackW, midZ, midX, rackW, midZ - 1200.0));
                    segs.Add(Seg("跨中抗风稳定索", 2, 0, 0, postH * 0.55, midX, 0, midZ - 1200.0));
                    segs.Add(Seg("跨中抗风稳定索", 2, midX, 0, midZ - 1200.0, cableSpan, 0, postH * 0.55));
                    segs.Add(Seg("跨中抗风稳定索", 2, 0, rackW, postH * 0.55, midX, rackW, midZ - 1200.0));
                    segs.Add(Seg("跨中抗风稳定索", 2, midX, rackW, midZ - 1200.0, cableSpan, rackW, postH * 0.55));
                    break;
                }
            }

            return segs;
        }

        private static BridgeMemberSegment Seg(
            string name, int role, double x0, double y0, double z0, double x1, double y1, double z1)
        {
            return new BridgeMemberSegment
            {
                Name = name,
                ProfileRole = role,
                X0 = x0,
                Y0 = y0,
                Z0 = z0,
                X1 = x1,
                Y1 = y1,
                Z1 = z1
            };
        }
    }
}
