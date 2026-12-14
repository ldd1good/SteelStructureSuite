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
