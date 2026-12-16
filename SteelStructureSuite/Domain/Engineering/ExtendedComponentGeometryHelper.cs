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
