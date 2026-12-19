using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Drawing
{
    /// <summary>
    /// 扩展 6 类钢结构深化节点二维详图生成器
    /// 严格依据 T/CSCS 015-2021、GB/T 50105-2010 与 GB/T 324-2008，
    /// 输出与 ConnectionDrawingSheet 及 ConnectionDxfExporter 完全兼容的国标 A3（420×297 mm）多视图详图。
    /// 支持节点类型：
    /// 1. BeamColumnDoubleAngleShear（梁-柱双角钢高强螺栓铰接节点）
    /// 2. ColumnSpliceBolted（钢柱现场高强螺栓拼接节点，含变截面填板）
    /// 3. PortalFrameRidgeEndPlate（门式刚架屋脊双坡外伸端板高强螺栓拼接节点）
    /// 4. CantileverCorbelBracket（钢柱悬臂牛腿/托座深化节点）
    /// 5. TubularKTJointWelded（圆管/方管直接相贯焊接 K/T 型管节点）
    /// 6. ColumnBaseEmbedded（埋入式/插入式钢柱脚深化节点）
    /// </summary>
    public static class ExtendedConnectionDrawingBuilder
    {
        private const double SheetWidth = 420.0;
        private const double SheetHeight = 297.0;

        // 国标 A3 内图框边界（装订边 a=25mm，其余三边 c=5mm）
        private const double FrameLeft = 25.0;
        private const double FrameRight = 415.0;
        private const double FrameBottom = 5.0;
        private const double FrameTop = 292.0;

        // 六大非重叠功能分区（图纸 mm 坐标，与 ConnectionDetailDrawingBuilder 保持一致）
        // 1. 节点主立面大样图区：X [30, 195], Y [108, 286]
        private const double ElevZoneX1 = 30.0;
        private const double ElevZoneY1 = 108.0;
        private const double ElevZoneX2 = 195.0;
        private const double ElevZoneY2 = 286.0;

        // 2. A-A 侧视/剖面图区：X [199, 295], Y [108, 286]
        private const double SecZoneX1 = 199.0;
        private const double SecZoneY1 = 108.0;
        private const double SecZoneX2 = 295.0;
        private const double SecZoneY2 = 286.0;

        // 3. 钢板零件下料加工图区：X [30, 295], Y [9, 104]
        private const double PartsZoneX1 = 30.0;
        private const double PartsZoneY1 = 9.0;
        private const double PartsZoneX2 = 295.0;
        private const double PartsZoneY2 = 104.0;

        // 4. 材料明细表 (BOM) 与螺栓清单表区：X [299, 412], Y [154, 288]
        private const double BomZoneX1 = 299.0;
        private const double BomZoneY1 = 154.0;
        private const double BomZoneX2 = 412.0;
        private const double BomZoneY2 = 288.0;

        // 5. 技术说明与复核摘要区：X [299, 412], Y [54, 150]
        private const double NotesZoneX1 = 299.0;
        private const double NotesZoneY1 = 54.0;
        private const double NotesZoneX2 = 412.0;
        private const double NotesZoneY2 = 150.0;

        // 6. 国标标题栏区：X [299, 415], Y [5, 50]（紧贴内图框右下角）
        private const double TitleZoneX1 = 299.0;
        private const double TitleZoneY1 = 5.0;
        private const double TitleZoneX2 = 415.0;
        private const double TitleZoneY2 = 50.0;

        private static readonly double[] StandardScaleDenominators = { 5.0, 10.0, 15.0, 20.0, 25.0, 30.0, 40.0, 50.0 };

        /// <summary>视图坐标变换器：将构件真实毫米坐标映射至图纸毫米坐标</summary>
        private sealed class ViewTransform
        {
            public double OriginPaperX { get; }
            public double OriginPaperY { get; }
            public double Scale { get; }

            public ViewTransform(double originPaperX, double originPaperY, double scale)
            {
                OriginPaperX = originPaperX;
                OriginPaperY = originPaperY;
                Scale = scale;
            }

            public double ToX(double modelX) => OriginPaperX + modelX * Scale;
            public double ToY(double modelY) => OriginPaperY + modelY * Scale;
            public double ToLen(double modelLen) => modelLen * Scale;
        }

        /// <summary>
        /// 判断当前扩展详图生成器是否支持指定节点类型
        /// </summary>
        public static bool CanHandle(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                case ConnectionType.ColumnSpliceBolted:
                case ConnectionType.PortalFrameRidgeEndPlate:
                case ConnectionType.CantileverCorbelBracket:
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.ColumnBaseEmbedded:
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamColumnRbsDogbone:
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.SpaceGridSphereNode:
                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.EmbeddedAnchorPlate:
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.BeamWebOpeningReinforced:
                case ConnectionType.CfstColumnRingPlate:
                case ConnectionType.ColumnSectionTransitionSplice:
                case ConnectionType.RhsDirectWeldedJoint:
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                case ConnectionType.BeamToBeamCopeSupport:
                case ConnectionType.EccentricBraceLinkStiffener:
                case ConnectionType.SteelBearingPlateSupport:
                case ConnectionType.PurlinGirtBracketPlate:
                case ConnectionType.CastSteelMultiLegJoint:
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.TubularKKJointWelded:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                case ConnectionType.XBraceCrossingGussetNode:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 构建扩展 6 类节点的完整国标 A3（420×297 mm）深化二维详图
        /// </summary>
        public static ConnectionDrawingSheet BuildSheet(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult = null)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (!CanHandle(input.ConnectionType))
            {
                throw new NotSupportedException("ExtendedConnectionDrawingBuilder 不支持节点类型: " + input.ConnectionType);
            }
            if (calcResult == null) calcResult = new ConnectionCalculationResult { Input = input };

            EnsureValidSections(input);

            double elevScaleDenom = SelectElevationScale(input);
            double elevScale = 1.0 / elevScaleDenom;
            string scaleText = "1:" + elevScaleDenom.ToString("0", CultureInfo.InvariantCulture);

            double secScaleDenom = SelectSectionScale(input, elevScaleDenom);
            double secScale = 1.0 / secScaleDenom;
            string secScaleText = "1:" + secScaleDenom.ToString("0", CultureInfo.InvariantCulture);

            string connId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-07" : input.ConnectionId.Trim();
            string nodeLabel = string.IsNullOrWhiteSpace(input.NodeLabel)
                ? GetConnectionTypeName(input.ConnectionType)
                : input.NodeLabel.Trim();

            ConnectionFrameResult resolvedFrame = ConnectionFrameMath.ResolveFrame(
                input.ConnectionType,
                ConnectionVec3.UnitZ,
                ConnectionVec3.UnitX);
            string orientationSummary = ConnectionFrameMath.BuildDrawingOrientationNote(resolvedFrame.Type);

            var sheet = new ConnectionDrawingSheet
            {
                SheetTitle = connId + " " + nodeLabel + "深化详图",
                SheetNumber = "S-" + connId,
                ScaleText = scaleText,
                OrientationSummary = orientationSummary,
                WidthMm = SheetWidth,
                HeightMm = SheetHeight
            };

            // 1. 绘制国标 A3 图框与分区分割线
            DrawSheetFrameAndDividers(sheet);

            // 2. 绘制节点主立面大样图（含构件轮廓、连接板/角钢/加劲肋、螺栓/栓钉、尺寸标注与 GB/T 324 焊缝符号）
            DrawMainElevationView(sheet, input, calcResult, elevScale, scaleText);

            // 3. 绘制侧视/剖面图（A-A 剖面图或柱脚平面图）
            DrawSectionAAView(sheet, input, calcResult, secScale, secScaleText);

            // 4. 绘制主要钢板零件下料加工图（根据 calcResult.PlateParts，最多 4 块）
            DrawPlateFabricationDetails(sheet, input, calcResult);

            // 5. 绘制节点材料明细表（BOM）与螺栓清单表
            DrawBomAndBoltTables(sheet, input, calcResult);

            // 6. 构建并绘制设计施工技术说明与复核结论摘要栏
            BuildTechnicalNotes(sheet, input, calcResult, reviewResult);
            DrawTechnicalNotesBlock(sheet);

            // 7. 绘制国标标题栏
            DrawTitleBlock(sheet, input, calcResult, reviewResult, scaleText);

            // 8. 坐标有限性与 A3 图幅边界严格校验钳位
            SanitizeAndClampSheet(sheet);

            return sheet;
        }

        private static void EnsureValidSections(ConnectionDesignInput input)
        {
            if (input.MainSection == null)
            {
                input.MainSection = new SectionProfile { Name = "HW300x300x10x15", H = 300, B = 300, Tw = 10, Tf = 15 };
            }
            if (input.SecondarySection == null)
            {
                input.SecondarySection = new SectionProfile { Name = "HN400x200x8x13", H = 400, B = 200, Tw = 8, Tf = 13 };
            }
        }

        private static double SelectElevationScale(ConnectionDesignInput input)
        {
            double mainH = SafePos(input.MainSection.H, 300.0, 80.0);
            double secH = SafePos(input.SecondarySection.H, 350.0, 80.0);
            double plateH = SafePos(input.PlateHeightMm, 400.0, 80.0);
            double plateW = SafePos(input.PlateWidthMm, 200.0, 60.0);

            double estModelW;
            double estModelH;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    estModelW = mainH + Math.Max(SafePos(input.DoubleAngleLegMm, 100.0, 50.0) * 3.5, 420.0) + 120.0;
                    estModelH = Math.Max(secH + 340.0, 760.0);
                    break;

                case ConnectionType.ColumnSpliceBolted:
                    double flgLen = Math.Max(SafePos(input.FlangeSplicePlateLengthMm, 560.0, 260.0), plateH);
                    estModelW = Math.Max(mainH, secH) + 340.0;
                    estModelH = flgLen + 460.0;
                    break;

                case ConnectionType.PortalFrameRidgeEndPlate:
                    double slope = Clamp(SafeVal(input.RoofSlopeRatio, 0.10), 0.02, 0.45);
                    double rafterHalf = Math.Max(420.0, mainH * 1.15);
                    double epH = Math.Max(plateH, mainH + SafePos(input.EndPlateTopExtensionMm, 80.0, 0.0) + SafePos(input.EndPlateBottomExtensionMm, 80.0, 0.0));
                    estModelW = rafterHalf * 2.0 + 220.0;
                    estModelH = epH + rafterHalf * slope + 280.0;
                    break;

                case ConnectionType.CantileverCorbelBracket:
                    double corbelL = SafePos(input.CorbelCantileverLengthMm, 600.0, 200.0);
                    double rootH = SafePos(input.CorbelRootDepthMm, 500.0, 180.0);
                    estModelW = mainH + corbelL + 220.0;
                    estModelH = Math.Max(rootH + 420.0, 820.0);
                    break;

                case ConnectionType.TubularKTJointWelded:
                    double chordD = mainH;
                    double braceD = Math.Min(secH, chordD * 0.95);
                    double gap = SafePos(input.TubularGapMm, 40.0, 10.0);
                    double angleRad = Clamp(SafeVal(input.IntersectionAngleDeg, 45.0), 30.0, 85.0) * Math.PI / 180.0;
                    double braceLen = Math.Max(340.0, braceD * 2.4);
                    estModelW = Math.Max(chordD * 3.8, gap + 2.0 * (braceD / Math.Sin(angleRad) + braceLen * Math.Cos(angleRad)) + 260.0);
                    estModelH = chordD + braceLen * Math.Sin(angleRad) + 280.0;
                    break;

                case ConnectionType.ColumnBaseEmbedded:
                    double fdW = Math.Max(SafePos(input.FoundationWidthMm, 900.0, 400.0), plateW + 260.0);
                    double he = SafePos(input.EmbeddedDepthMm, 900.0, 300.0);
                    double cover = SafePos(input.EmbeddedConcreteCoverMm, 250.0, 100.0);
                    double colAbove = Math.Max(360.0, mainH * 1.15);
                    estModelW = fdW + 240.0;
                    estModelH = he + cover + colAbove + 220.0;
                    break;

                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                    estModelW = Math.Max(plateW + 320.0, mainH + 520.0);
                    estModelH = Math.Max(mainH * 1.5 + 520.0, 950.0);
                    break;

                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.SpaceGridSphereNode:
                    estModelW = Math.Max(mainH * 3.0, plateW * 2.2) + 220.0;
                    estModelH = Math.Max(mainH * 2.0, plateH) + 260.0;
                    break;

                case ConnectionType.TubularYXJointWelded:
                    estModelW = Math.Max(mainH * 3.6, 860.0);
                    estModelH = Math.Max(mainH * 2.6, 720.0);
                    break;

                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.PurlinCzLapConnection:
                    estModelW = Math.Max(plateW * 2.5, 960.0);
                    estModelH = Math.Max(secH + 360.0, 720.0);
                    break;

                default:
                    estModelW = mainH + 640.0;
                    estModelH = Math.Max(secH, plateH) + 460.0;
                    break;
            }

            // 主视图可用绘图区约 124mm × 132mm（四周留足尺寸标注与焊缝符号空间）
            return ChooseScaleDenominator(estModelW, estModelH, 124.0, 132.0);
        }

        private static double SelectSectionScale(ConnectionDesignInput input, double elevScaleDenom)
        {
            double mainH = SafePos(input.MainSection.H, 300.0, 80.0);
            double mainB = SafePos(input.MainSection.B, 300.0, 80.0);
            double secH = SafePos(input.SecondarySection.H, 350.0, 80.0);
            double secB = SafePos(input.SecondarySection.B, 200.0, 60.0);
            double plateW = SafePos(input.PlateWidthMm, 220.0, 60.0);
            double plateH = SafePos(input.PlateHeightMm, 450.0, 80.0);

            double estW;
            double estH;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    estW = Math.Max(mainB, secB + SafePos(input.DoubleAngleLegMm, 100.0, 50.0) * 2.0) + 140.0;
                    estH = Math.Max(secH, plateH) + 220.0;
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    estW = Math.Max(mainB, SafePos(input.FlangeSplicePlateWidthMm, 220.0, 80.0)) + 160.0;
                    estH = Math.Max(SafePos(input.FlangeSplicePlateLengthMm, 560.0, 260.0), plateH) + 340.0;
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    double epH = Math.Max(plateH, mainH + SafePos(input.EndPlateTopExtensionMm, 80.0, 0.0) + SafePos(input.EndPlateBottomExtensionMm, 80.0, 0.0));
                    estW = Math.Max(plateW, mainB) + 160.0;
                    estH = epH + 220.0;
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    double rootH = SafePos(input.CorbelRootDepthMm, 500.0, 180.0);
                    estW = Math.Max(mainB, secB) + 160.0;
                    estH = rootH + 240.0;
                    break;
                case ConnectionType.TubularKTJointWelded:
                    double chordB = input.IsRectangularTubularJoint ? SafePos(input.MainSection.B, mainH, 60.0) : mainH;
                    estW = Math.Max(chordB, secB) + 180.0;
                    estH = mainH + Math.Max(220.0, secH * 1.4) + 160.0;
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    estW = Math.Max(SafePos(input.FoundationWidthMm, 900.0, 400.0), plateW + 200.0) + 180.0;
                    estH = Math.Max(SafePos(input.FoundationLengthMm, 900.0, 400.0), plateH + 200.0) + 200.0;
                    break;
                default:
                    estW = Math.Max(mainB, plateW) + 160.0;
                    estH = Math.Max(secH, plateH) + 220.0;
                    break;
            }

            // A-A 剖面图区宽 96mm、高 178mm，有效绘图区约 66mm × 126mm
            double secDenom = ChooseScaleDenominator(estW, estH, 66.0, 126.0);
            return Math.Max(elevScaleDenom, secDenom);
        }

        private static double ChooseScaleDenominator(double modelW, double modelH, double availW, double availH)
        {
            foreach (double denom in StandardScaleDenominators)
            {
                if (modelW / denom <= availW && modelH / denom <= availH)
                {
                    return denom;
                }
            }
            return StandardScaleDenominators[StandardScaleDenominators.Length - 1];
        }

        // =========================================================================
        // 1. 国标 A3 图框与分区分割线
        // =========================================================================

        private static void DrawSheetFrameAndDividers(ConnectionDrawingSheet sheet)
        {
            // 外图幅裁剪线 (0,0)-(420,297)
            AddRect(sheet, 0.0, 0.0, SheetWidth, SheetHeight, DwgLayers.Frame, 0.15);

            // 内图框粗实线 (25,5)-(415,292)
            AddRect(sheet, FrameLeft, FrameBottom, FrameRight - FrameLeft, FrameTop - FrameBottom, DwgLayers.Frame, 0.50);

            // 左侧装订边线与标识文字
            sheet.Lines.Add(new DwgLine2D(12.0, FrameBottom + 20.0, 12.0, FrameTop - 20.0, DwgLayers.Center));
            sheet.Texts.Add(new DwgText2D(9.5, 148.5, "装 订 边", 3.0, DwgLayers.Frame, 1, 2, 90.0));

            // 左侧视图区与右侧信息区之间的竖向分隔线
            sheet.Lines.Add(new DwgLine2D(297.0, FrameBottom, 297.0, FrameTop, DwgLayers.Frame));

            // 上部主视图/剖面图 与 下部钢板零件下料图 之间的水平分隔线
            sheet.Lines.Add(new DwgLine2D(FrameLeft, 106.0, 297.0, 106.0, DwgLayers.Frame));

            // 主立面图与 A-A 剖面图之间的虚线分隔
            sheet.Lines.Add(new DwgLine2D(197.0, 106.0, 197.0, FrameTop, DwgLayers.Hidden));
        }

        // =========================================================================
        // 2. 节点主立面大样图（6 类扩展节点全覆盖）
        // =========================================================================

        private static void DrawMainElevationView(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            double scale,
            string scaleText)
        {
            double cx = 0.5 * (ElevZoneX1 + ElevZoneX2);
            double cy = 0.5 * (ElevZoneY1 + 16.0 + ElevZoneY2 - 8.0);
            var tf = new ViewTransform(cx, cy, scale);

            string title = "节点主立面大样图  " + scaleText;
            DrawViewTitle(sheet, cx, ElevZoneY1 + 3.0, title);
            ConnectionAuditSpec orientSpec = ConnectionFrameMath.GetAuditSpec(input.ConnectionType);
            string orientBanner = "3D/2D方向基准：" + orientSpec.MainDirDesc + " | " + orientSpec.PlateNormalDesc;
            sheet.Texts.Add(new DwgText2D(ElevZoneX1 + 2.5, ElevZoneY2 - 4.2, TruncateText(orientBanner, 46), 1.8, DwgLayers.Text, 0, 0));

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    DrawElevationDoubleAngleShear(sheet, input, tf);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    DrawElevationColumnSplice(sheet, input, tf);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    DrawElevationPortalFrameRidge(sheet, input, tf);
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    DrawElevationCantileverCorbel(sheet, input, tf);
                    break;
                case ConnectionType.TubularKTJointWelded:
                    DrawElevationTubularKTJoint(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    DrawElevationColumnBaseEmbedded(sheet, input, tf);
                    break;
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamColumnRbsDogbone:
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.CfstColumnRingPlate:
                    DrawElevationBeamColumnMomentVariant(sheet, input, tf);
                    break;
                case ConnectionType.ColumnSectionTransitionSplice:
                    DrawElevationColumnSplice(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                case ConnectionType.SteelBearingPlateSupport:
                    DrawElevationColumnBaseVariant(sheet, input, tf);
                    break;
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.BeamToBeamCopeSupport:
                    DrawElevationBeamSpliceVariant(sheet, input, tf);
                    break;
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                case ConnectionType.EccentricBraceLinkStiffener:
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.XBraceCrossingGussetNode:
                    DrawElevationBraceVariant(sheet, input, tf);
                    break;
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.PurlinGirtBracketPlate:
                    DrawElevationPurlinVariant(sheet, input, tf);
                    break;
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                    DrawElevationCraneVariant(sheet, input, tf);
                    break;
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.SpaceGridSphereNode:
                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.RhsDirectWeldedJoint:
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                case ConnectionType.CastSteelMultiLegJoint:
                case ConnectionType.TubularKKJointWelded:
                    DrawElevationTubularAndFlangeVariant(sheet, input, tf);
                    break;
                case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.EmbeddedAnchorPlate:
                case ConnectionType.BeamWebOpeningReinforced:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    DrawElevationStiffenerOrAnchor(sheet, input, tf);
                    break;
            }
        }

        /// <summary>2.1 梁-柱双角钢高强螺栓铰接节点（主立面大样图）</summary>
        private static void DrawElevationDoubleAngleShear(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 300.0, 120.0);
            double colTf = SafePos(input.MainSection.Tf, 15.0, 6.0);
            double beamH = SafePos(input.SecondarySection.H, 400.0, 150.0);
            double beamTf = SafePos(input.SecondarySection.Tf, 13.0, 6.0);

            double leg = SafePos(input.DoubleAngleLegMm, 100.0, 60.0);
            double angT = SafePos(input.DoubleAngleThicknessMm, 10.0, 6.0);
            double clearance = SafePos(input.EndClearanceMm, 10.0, 5.0);

            int rows = Math.Max(2, input.BoltRows);
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, SafePos(input.BoltPitchMm, 70.0, 50.0));
            double endDist = Math.Max(input.BoltDiameterMm * 1.5, SafePos(input.EndDistanceMm, 40.0, 30.0));
            double minAngH = (rows - 1) * pitch + 2.0 * endDist;
            double maxAngH = Math.Max(120.0, beamH - 2.0 * beamTf - 24.0);
            double angH = Clamp(SafePos(input.PlateHeightMm, minAngH, minAngH), Math.Min(minAngH, maxAngH), maxAngH);
            if (rows >= 2 && (rows - 1) * pitch > angH - 2.0 * endDist)
            {
                pitch = Math.Max(30.0, (angH - 2.0 * endDist) / (rows - 1));
            }

            double colLenHalf = Math.Max(beamH * 0.5 + 150.0, 350.0);
            double beamLen = Math.Max(340.0, leg * 2.6 + 140.0);

            // 坐标系：柱右翼缘外表面 X = 0，梁中心线 Y = 0
            double colLeft = -colH;
            double colRight = 0.0;
            double beamStart = clearance;
            double beamEnd = beamStart + beamLen;

            // --- 钢柱轮廓 ---
            AddModelRect(sheet, tf, colLeft, -colLenHalf, colH, colLenHalf * 2.0, DwgLayers.Outline);
            AddModelLine(sheet, tf, colLeft + colTf, -colLenHalf, colLeft + colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, colRight - colTf, -colLenHalf, colRight - colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5, -colLenHalf - 25.0, -colH * 0.5, colLenHalf + 25.0, DwgLayers.Axis);
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, colLenHalf);
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, -colLenHalf);

            // 可选柱腹板水平加劲肋
            if (input.HasColumnWebStiffener)
            {
                double stT = SafePos(input.ColumnStiffenerThicknessMm, 12.0, 8.0);
                AddModelRect(sheet, tf, colLeft + colTf, beamH * 0.5 - stT, colH - 2.0 * colTf, stT, DwgLayers.Plate);
                AddModelRect(sheet, tf, colLeft + colTf, -beamH * 0.5, colH - 2.0 * colTf, stT, DwgLayers.Plate);
            }

            // --- 钢梁轮廓（含可选切角） ---
            double topCopeL = input.HasTopCope ? SafePos(input.TopCopeLengthMm, 100.0, 40.0) : 0.0;
            double topCopeD = input.HasTopCope ? SafePos(input.TopCopeDepthMm, beamTf + 15.0, beamTf + 5.0) : 0.0;
            double botCopeL = input.HasBottomCope ? SafePos(input.BottomCopeLengthMm, 100.0, 40.0) : 0.0;
            double botCopeD = input.HasBottomCope ? SafePos(input.BottomCopeDepthMm, beamTf + 15.0, beamTf + 5.0) : 0.0;

            var beamPts = new List<Point2D>
            {
                new Point2D(beamStart + topCopeL, beamH * 0.5),
                new Point2D(beamEnd, beamH * 0.5),
                new Point2D(beamEnd, -beamH * 0.5),
                new Point2D(beamStart + botCopeL, -beamH * 0.5)
            };
            if (botCopeL > 0.0)
            {
                beamPts.Add(new Point2D(beamStart + botCopeL, -beamH * 0.5 + botCopeD));
                beamPts.Add(new Point2D(beamStart, -beamH * 0.5 + botCopeD));
            }
            if (topCopeL > 0.0)
            {
                beamPts.Add(new Point2D(beamStart, beamH * 0.5 - topCopeD));
                beamPts.Add(new Point2D(beamStart + topCopeL, beamH * 0.5 - topCopeD));
            }
            AddModelPolygon(sheet, tf, beamPts, true, DwgLayers.Outline);

            AddModelLine(sheet, tf, beamStart + topCopeL, beamH * 0.5 - beamTf, beamEnd, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamStart + botCopeL, -beamH * 0.5 + beamTf, beamEnd, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5 - 20.0, 0.0, beamEnd + 30.0, 0.0, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, beamEnd, -beamH * 0.5 - 20.0, beamH * 0.5 + 20.0);

            // --- 双角钢 2L（立面图：左肢紧贴柱翼缘厚度 angT，伸出肢宽 leg 夹持梁腹板） ---
            double angBot = -angH * 0.5;
            double angTop = angH * 0.5;
            AddModelRect(sheet, tf, 0.0, angBot, leg, angH, DwgLayers.Plate);
            // 角钢竖肢厚度棱线
            AddModelLine(sheet, tf, angT, angBot, angT, angTop, DwgLayers.Plate);

            // --- 螺栓群 ---
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            double boltHoleR = boltCatalog.HoleDiameterMm * 0.5;
            double firstBoltY = -0.5 * (rows - 1) * pitch;

            // 1) 柱翼缘侧螺栓（侧面视图，穿柱翼缘与角钢竖肢）
            for (int r = 0; r < rows; r++)
            {
                double by = firstBoltY + r * pitch;
                DrawModelHorizontalBoltSideView(sheet, tf, -colTf, angT, by, boltCatalog);
            }

            // 2) 梁腹板侧螺栓（正视图，穿双角钢伸出肢与梁腹板）
            int webCols = Math.Max(1, Math.Min(2, input.BoltColumns));
            double webBoltX1 = angT + Math.Max(32.0, (leg - angT) * (webCols == 1 ? 0.55 : 0.35));
            double webBoltDx = webCols > 1 ? Math.Max(input.BoltDiameterMm * 2.5, (leg - angT) * 0.38) : 0.0;
            for (int r = 0; r < rows; r++)
            {
                double by = firstBoltY + r * pitch;
                for (int c = 0; c < webCols; c++)
                {
                    double bx = Math.Min(leg - 18.0, webBoltX1 + c * webBoltDx);
                    DrawModelBoltFaceView(sheet, tf, bx, by, boltHoleR);
                }
            }

            // --- 剖切符号 A-A ---
            DrawSectionCutMark(sheet, tf, leg + 55.0, beamH * 0.5 + 45.0, -beamH * 0.5 - 45.0, "A", -1);

            // --- 构件与角钢文字引注 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(-colH * 0.5), tf.ToY(colLenHalf + 30.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(beamStart + beamLen * 0.58), tf.ToY(beamH * 0.5 + 30.0), input.SecondarySection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(leg + 15.0), tf.ToY(angBot - 35.0),
                string.Format(CultureInfo.InvariantCulture, "双角钢 2L{0:0}×{1:0} L={2:0}", leg, angT, angH), 2.1, DwgLayers.Text, 0, 2));

            // --- 尺寸标注 ---
            double dimTopY = tf.ToY(colLenHalf) + 6.5;
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(colLenHalf), tf.ToX(colRight), tf.ToY(colLenHalf), dimTopY, false, colH, FormatNum(colH));

            double dimRightX = tf.ToX(beamEnd) + 7.5;
            AddLinearDim(sheet, tf.ToX(beamEnd), tf.ToY(-beamH * 0.5), tf.ToX(beamEnd), tf.ToY(beamH * 0.5), dimRightX, true, beamH, FormatNum(beamH));

            double dimLeftX = tf.ToX(colLeft) - 9.0;
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(angBot), tf.ToX(colLeft), tf.ToY(angTop), dimLeftX, true, angH, FormatNum(angH));

            double dimBotY = tf.ToY(-beamH * 0.5) - 7.5;
            AddLinearDim(sheet, tf.ToX(0.0), tf.ToY(angBot), tf.ToX(leg), tf.ToY(angBot), dimBotY, false, leg, "L" + FormatNum(leg));

            if (rows >= 2)
            {
                double spanY = (rows - 1) * pitch;
                AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(firstBoltY), tf.ToX(colLeft), tf.ToY(firstBoltY + spanY),
                    tf.ToX(colLeft) - 4.0, true, spanY,
                    string.Format(CultureInfo.InvariantCulture, "{0}@{1:0}", rows - 1, pitch), 1.9);
            }

            // --- GB/T 324-2008 焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            if (input.HasColumnWebStiffener)
            {
                sheet.WeldSymbols.Add(new DwgWeldSymbol2D
                {
                    ArrowX = tf.ToX(-colTf),
                    ArrowY = tf.ToY(beamH * 0.5 - SafePos(input.ColumnStiffenerThicknessMm, 12.0, 8.0) * 0.5),
                    KneeX = tf.ToX(-colH * 0.45),
                    KneeY = tf.ToY(colLenHalf - 35.0),
                    RefLineLength = -16.0,
                    WeldType = "DoubleFillet",
                    ArrowSideSize = "hf=" + FormatNum(SafePos(input.StiffenerFilletLegMm, 8.0, 6.0)),
                    OtherSideSize = "hf=" + FormatNum(SafePos(input.StiffenerFilletLegMm, 8.0, 6.0)),
                    IsDoubleSided = true,
                    IsFieldWeld = false,
                    TailNote = gradeStr + " " + input.WeldElectrode
                });
            }
            else
            {
                // 标注双角钢厂内组装角焊缝/定位焊要求（或柱翼缘工厂焊缝说明）
                sheet.WeldSymbols.Add(new DwgWeldSymbol2D
                {
                    ArrowX = tf.ToX(leg),
                    ArrowY = tf.ToY(angTop - 25.0),
                    KneeX = tf.ToX(leg + 85.0),
                    KneeY = tf.ToY(beamH * 0.5 + 55.0),
                    RefLineLength = 16.0,
                    WeldType = "Fillet",
                    ArrowSideSize = "hf=" + FormatNum(SafePos(input.WebFilletLegMm, 6.0, 5.0)),
                    IsDoubleSided = false,
                    IsFieldWeld = false,
                    TailNote = "三级(仅焊定位)"
                });
            }
        }

        /// <summary>2.2 钢柱现场高强螺栓拼接节点（主立面大样图，含变截面填板）</summary>
        private static void DrawElevationColumnSplice(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double hBot = SafePos(input.MainSection.H, 350.0, 120.0);
            double tfBot = SafePos(input.MainSection.Tf, 16.0, 6.0);
            double hTop = SafePos(input.SecondarySection.H, hBot, 120.0);
            double tfTop = SafePos(input.SecondarySection.Tf, tfBot, 6.0);

            double fillerT = Math.Max(SafeVal(input.ColumnSpliceFillerThicknessMm, 0.0), Math.Max(0.0, (hBot - hTop) * 0.5));
            double flgPlateT = SafePos(input.FlangeSplicePlateThicknessMm, 16.0, 8.0);
            double flgPlateL = SafePos(input.FlangeSplicePlateLengthMm, 580.0, 260.0);
            double webPlateW = Math.Min(SafePos(input.PlateWidthMm, Math.Min(hBot, hTop) - 2.0 * Math.Max(tfBot, tfTop) - 40.0, 80.0),
                Math.Min(hBot, hTop) - 2.0 * Math.Max(tfBot, tfTop) - 20.0);
            double webPlateH = Math.Min(SafePos(input.PlateHeightMm, flgPlateL * 0.82, 200.0), flgPlateL);

            double seamGap = 6.0;
            double colHalfLen = flgPlateL * 0.5 + 165.0;

            // 坐标系：柱中心轴线 X = 0，拼接缝中心 Y = 0
            // --- 下柱轮廓 ---
            AddModelRect(sheet, tf, -hBot * 0.5, -colHalfLen, hBot, colHalfLen - seamGap * 0.5, DwgLayers.Outline);
            AddModelLine(sheet, tf, -hBot * 0.5 + tfBot, -colHalfLen, -hBot * 0.5 + tfBot, -seamGap * 0.5, DwgLayers.Outline);
            AddModelLine(sheet, tf, hBot * 0.5 - tfBot, -colHalfLen, hBot * 0.5 - tfBot, -seamGap * 0.5, DwgLayers.Outline);
            DrawModelBreakLineHorizontal(sheet, tf, -hBot * 0.5 - 20.0, hBot * 0.5 + 20.0, -colHalfLen);

            // --- 上柱轮廓 ---
            AddModelRect(sheet, tf, -hTop * 0.5, seamGap * 0.5, hTop, colHalfLen - seamGap * 0.5, DwgLayers.Outline);
            AddModelLine(sheet, tf, -hTop * 0.5 + tfTop, seamGap * 0.5, -hTop * 0.5 + tfTop, colHalfLen, DwgLayers.Outline);
            AddModelLine(sheet, tf, hTop * 0.5 - tfTop, seamGap * 0.5, hTop * 0.5 - tfTop, colHalfLen, DwgLayers.Outline);
            DrawModelBreakLineHorizontal(sheet, tf, -hTop * 0.5 - 20.0, hTop * 0.5 + 20.0, colHalfLen);

            // 柱中心线与拼接缝中心线
            AddModelLine(sheet, tf, 0.0, -colHalfLen - 25.0, 0.0, colHalfLen + 25.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, -Math.Max(hBot, hTop) * 0.5 - flgPlateT - 45.0, 0.0,
                Math.Max(hBot, hTop) * 0.5 + flgPlateT + 45.0, 0.0, DwgLayers.Axis);

            // --- 变截面翼缘填板（当上下柱截面高度不同或显式指定填板厚时） ---
            double outerFaceX = Math.Max(hBot, hTop) * 0.5;
            if (fillerT > 0.5)
            {
                double fillerH = flgPlateL * 0.5 - seamGap * 0.5;
                if (hTop <= hBot)
                {
                    // 上柱较窄，填板垫于上柱左右翼缘外侧
                    AddModelRect(sheet, tf, -hTop * 0.5 - fillerT, seamGap * 0.5, fillerT, fillerH, DwgLayers.Plate);
                    AddModelRect(sheet, tf, hTop * 0.5, seamGap * 0.5, fillerT, fillerH, DwgLayers.Plate);
                }
                else
                {
                    // 下柱较窄，填板垫于下柱左右翼缘外侧
                    AddModelRect(sheet, tf, -hBot * 0.5 - fillerT, -flgPlateL * 0.5, fillerT, fillerH, DwgLayers.Plate);
                    AddModelRect(sheet, tf, hBot * 0.5, -flgPlateL * 0.5, fillerT, fillerH, DwgLayers.Plate);
                }
            }

            // --- 左右翼缘外侧拼接板与内侧拼接板 ---
            double spBot = -flgPlateL * 0.5;
            double leftOuterX = -outerFaceX - flgPlateT;
            double rightOuterX = outerFaceX;
            AddModelRect(sheet, tf, leftOuterX, spBot, flgPlateT, flgPlateL, DwgLayers.Plate);
            AddModelRect(sheet, tf, rightOuterX, spBot, flgPlateT, flgPlateL, DwgLayers.Plate);

            // 翼缘内侧拼接板（虚线/板件表示）
            double innerT = Math.Max(8.0, flgPlateT * 0.75);
            double minInnerFace = Math.Min(hBot * 0.5 - tfBot, hTop * 0.5 - tfTop);
            AddModelRect(sheet, tf, -minInnerFace, spBot + 15.0, innerT, flgPlateL - 30.0, DwgLayers.Hidden);
            AddModelRect(sheet, tf, minInnerFace - innerT, spBot + 15.0, innerT, flgPlateL - 30.0, DwgLayers.Hidden);

            // --- 腹板双面拼接板 ---
            AddModelRect(sheet, tf, -webPlateW * 0.5, -webPlateH * 0.5, webPlateW, webPlateH, DwgLayers.Plate);

            // --- 螺栓群 ---
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int flgRowsPerSide = Math.Max(2, input.FlangeBoltRowsPerSide);
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, SafePos(input.BoltPitchMm, 70.0, 50.0));
            double flgStart = Math.Max(40.0, (flgPlateL * 0.5 - (flgRowsPerSide - 1) * pitch) * 0.5);
            if (flgStart + (flgRowsPerSide - 1) * pitch > flgPlateL * 0.5 - 25.0)
            {
                pitch = Math.Max(30.0, (flgPlateL * 0.5 - flgStart - 25.0) / Math.Max(1, flgRowsPerSide - 1));
            }

            // 左右翼缘拼接螺栓（侧面视图）
            for (int r = 0; r < flgRowsPerSide; r++)
            {
                double yPos = flgStart + r * pitch;
                DrawModelHorizontalBoltSideView(sheet, tf, leftOuterX, -minInnerFace + innerT, yPos, boltCatalog);
                DrawModelHorizontalBoltSideView(sheet, tf, leftOuterX, -minInnerFace + innerT, -yPos, boltCatalog);
                DrawModelHorizontalBoltSideView(sheet, tf, minInnerFace - innerT, rightOuterX + flgPlateT, yPos, boltCatalog);
                DrawModelHorizontalBoltSideView(sheet, tf, minInnerFace - innerT, rightOuterX + flgPlateT, -yPos, boltCatalog);
            }

            // 腹板拼接螺栓（正面视图）
            int webRowsPerSide = Math.Max(2, Math.Min(4, input.BoltRows / 2));
            int webCols = Math.Max(2, Math.Min(4, input.BoltColumns));
            double webPitchY = Math.Min(pitch, Math.Max(30.0, (webPlateH * 0.5 - 55.0) / Math.Max(1, webRowsPerSide - 1)));
            double webStartY = Math.Max(32.0, (webPlateH * 0.5 - (webRowsPerSide - 1) * webPitchY) * 0.5);
            double webSpanX = Math.Max(40.0, webPlateW - 60.0);
            double webDx = webCols > 1 ? webSpanX / (webCols - 1) : 0.0;
            double webStartX = -0.5 * (webCols - 1) * webDx;

            for (int r = 0; r < webRowsPerSide; r++)
            {
                double yPos = webStartY + r * webPitchY;
                for (int c = 0; c < webCols; c++)
                {
                    double bx = webStartX + c * webDx;
                    DrawModelBoltFaceView(sheet, tf, bx, yPos, boltCatalog.HoleDiameterMm * 0.5);
                    DrawModelBoltFaceView(sheet, tf, bx, -yPos, boltCatalog.HoleDiameterMm * 0.5);
                }
            }

            // --- 剖切符号 A-A（观察翼缘拼接板正立面） ---
            DrawSectionCutMark(sheet, tf, rightOuterX + flgPlateT + 65.0, flgPlateL * 0.5 + 35.0, -flgPlateL * 0.5 - 35.0, "A", -1);

            // --- 构件规格与填板文字引注 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(colHalfLen + 26.0), "上柱 " + input.SecondarySection.Name, 2.1, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(-colHalfLen - 34.0), "下柱 " + input.MainSection.Name, 2.1, DwgLayers.Text, 1, 0));
            if (fillerT > 0.5)
            {
                sheet.Texts.Add(new DwgText2D(tf.ToX(-outerFaceX - flgPlateT - 20.0), tf.ToY(flgPlateL * 0.30),
                    string.Format(CultureInfo.InvariantCulture, "填板 t={0:0}", fillerT), 2.0, DwgLayers.Text, 2, 2));
            }

            // --- 尺寸标注 ---
            double dimLeftX = tf.ToX(leftOuterX) - 9.0;
            AddLinearDim(sheet, tf.ToX(leftOuterX), tf.ToY(spBot), tf.ToX(leftOuterX), tf.ToY(spBot + flgPlateL), dimLeftX, true, flgPlateL, FormatNum(flgPlateL));

            double dimRightX = tf.ToX(rightOuterX + flgPlateT) + 7.5;
            AddLinearDim(sheet, tf.ToX(webPlateW * 0.5), tf.ToY(-webPlateH * 0.5), tf.ToX(webPlateW * 0.5), tf.ToY(webPlateH * 0.5), dimRightX, true, webPlateH, FormatNum(webPlateH));

            double dimTopY = tf.ToY(colHalfLen) + 6.5;
            AddLinearDim(sheet, tf.ToX(-hTop * 0.5), tf.ToY(colHalfLen), tf.ToX(hTop * 0.5), tf.ToY(colHalfLen), dimTopY, false, hTop, FormatNum(hTop));

            double dimBotY = tf.ToY(-colHalfLen) - 7.5;
            AddLinearDim(sheet, tf.ToX(-hBot * 0.5), tf.ToY(-colHalfLen), tf.ToX(hBot * 0.5), tf.ToY(-colHalfLen), dimBotY, false, hBot, FormatNum(hBot));

            // --- GB/T 324-2008 焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            // 柱端铣平顶紧/坡口焊接说明及柱身厂内角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(hTop * 0.5 - tfTop),
                ArrowY = tf.ToY(flgPlateL * 0.5 + 45.0),
                KneeX = tf.ToX(outerFaceX + flgPlateT + 85.0),
                KneeY = tf.ToY(flgPlateL * 0.5 + 95.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 8.0, 6.0)),
                OtherSideSize = "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 8.0, 6.0)),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = gradeStr + " " + input.WeldElectrode
            });
            if (input.IsFlangeFullPenetrationWeld)
            {
                sheet.WeldSymbols.Add(new DwgWeldSymbol2D
                {
                    ArrowX = tf.ToX(-outerFaceX),
                    ArrowY = tf.ToY(0.0),
                    KneeX = tf.ToX(-outerFaceX - flgPlateT - 85.0),
                    KneeY = tf.ToY(-45.0),
                    RefLineLength = -16.0,
                    WeldType = "VGroove",
                    ArrowSideSize = "全熔透",
                    IsDoubleSided = false,
                    IsFieldWeld = true,
                    TailNote = gradeStr + " 现场焊"
                });
            }
        }

        /// <summary>2.3 门式刚架屋脊双坡外伸端板高强螺栓拼接节点（主立面大样图）</summary>
        private static void DrawElevationPortalFrameRidge(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = SafePos(input.MainSection.H, 450.0, 180.0);
            double beamTf = SafePos(input.MainSection.Tf, 14.0, 6.0);
            double slope = Clamp(SafeVal(input.RoofSlopeRatio, 0.10), 0.02, 0.45);
            double cosA = 1.0 / Math.Sqrt(1.0 + slope * slope);
            double vH = beamH / cosA; // 竖直方向投影高度
            double vTf = beamTf / cosA;

            double epT = SafePos(input.PlateThicknessMm, 20.0, 10.0);
            double topExt = input.IsExtendedEndPlate ? SafePos(input.EndPlateTopExtensionMm, 80.0, 15.0) : 15.0;
            double botExt = input.IsExtendedEndPlate ? SafePos(input.EndPlateBottomExtensionMm, 80.0, 15.0) : 15.0;
            double epH = Math.Max(SafePos(input.PlateHeightMm, vH + topExt + botExt, vH + 30.0), vH + topExt + botExt);
            double epBot = -vH * 0.5 - botExt;
            double epTop = epBot + epH;

            double rafterSpan = Math.Max(360.0, beamH * 0.95);

            // 坐标系：屋脊中线 X = 0，双端板分别位于 [-epT, 0] 与 [0, epT]，屋脊梁中心 Y = 0
            // --- 左侧斜梁（向左侧下坡） ---
            double lx0 = -epT;
            double lx1 = -epT - rafterSpan;
            double drop = rafterSpan * slope;
            var leftRafter = new[]
            {
                new Point2D(lx0, vH * 0.5),
                new Point2D(lx1, vH * 0.5 - drop),
                new Point2D(lx1, -vH * 0.5 - drop),
                new Point2D(lx0, -vH * 0.5)
            };
            AddModelPolygon(sheet, tf, leftRafter, true, DwgLayers.Outline);
            AddModelLine(sheet, tf, lx0, vH * 0.5 - vTf, lx1, vH * 0.5 - vTf - drop, DwgLayers.Outline);
            AddModelLine(sheet, tf, lx0, -vH * 0.5 + vTf, lx1, -vH * 0.5 + vTf - drop, DwgLayers.Outline);
            AddModelLine(sheet, tf, lx0, 0.0, lx1 - 25.0, -drop - 25.0 * slope, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, lx1, -vH * 0.5 - drop - 18.0, vH * 0.5 - drop + 18.0);

            // --- 右侧斜梁（向右侧下坡，对称） ---
            double rx0 = epT;
            double rx1 = epT + rafterSpan;
            var rightRafter = new[]
            {
                new Point2D(rx0, vH * 0.5),
                new Point2D(rx1, vH * 0.5 - drop),
                new Point2D(rx1, -vH * 0.5 - drop),
                new Point2D(rx0, -vH * 0.5)
            };
            AddModelPolygon(sheet, tf, rightRafter, true, DwgLayers.Outline);
            AddModelLine(sheet, tf, rx0, vH * 0.5 - vTf, rx1, vH * 0.5 - vTf - drop, DwgLayers.Outline);
            AddModelLine(sheet, tf, rx0, -vH * 0.5 + vTf, rx1, -vH * 0.5 + vTf - drop, DwgLayers.Outline);
            AddModelLine(sheet, tf, rx0, 0.0, rx1 + 25.0, -drop - 25.0 * slope, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, rx1, -vH * 0.5 - drop - 18.0, vH * 0.5 - drop + 18.0);

            // --- 屋脊双对称端板与中线 ---
            AddModelRect(sheet, tf, -epT, epBot, epT, epH, DwgLayers.Plate);
            AddModelRect(sheet, tf, 0.0, epBot, epT, epH, DwgLayers.Plate);
            AddModelLine(sheet, tf, 0.0, epBot - 35.0, 0.0, epTop + 45.0, DwgLayers.Axis);

            // --- 外伸端板三角形加劲肋 ---
            if (input.HasEndPlateStiffener && input.IsExtendedEndPlate)
            {
                double ribL = Math.Max(90.0, Math.Max(topExt, botExt) * 1.3);
                if (topExt > 15.0)
                {
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(-epT, vH * 0.5),
                        new Point2D(-epT - ribL, vH * 0.5 - ribL * slope),
                        new Point2D(-epT, epTop - 5.0)
                    }, true, DwgLayers.Plate);
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(epT, vH * 0.5),
                        new Point2D(epT + ribL, vH * 0.5 - ribL * slope),
                        new Point2D(epT, epTop - 5.0)
                    }, true, DwgLayers.Plate);
                }
                if (botExt > 15.0)
                {
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(-epT, -vH * 0.5),
                        new Point2D(-epT - ribL, -vH * 0.5 - ribL * slope),
                        new Point2D(-epT, epBot + 5.0)
                    }, true, DwgLayers.Plate);
                    AddModelPolygon(sheet, tf, new[]
                    {
                        new Point2D(epT, -vH * 0.5),
                        new Point2D(epT + ribL, -vH * 0.5 - ribL * slope),
                        new Point2D(epT, epBot + 5.0)
                    }, true, DwgLayers.Plate);
                }
            }

            // --- 坡度符号三角形（标注屋面坡度 1:X） ---
            double slopeBaseX = epT + rafterSpan * 0.32;
            double slopeTriW = Math.Min(110.0, rafterSpan * 0.35);
            double slopeTopY = vH * 0.5 - slopeBaseX * slope + 38.0;
            AddModelPolygon(sheet, tf, new[]
            {
                new Point2D(slopeBaseX, slopeTopY),
                new Point2D(slopeBaseX + slopeTriW, slopeTopY - slopeTriW * slope),
                new Point2D(slopeBaseX, slopeTopY - slopeTriW * slope)
            }, true, DwgLayers.Dim);
            string slopeLabel = string.Format(CultureInfo.InvariantCulture, "i=1:{0:0.#}", 1.0 / slope);
            sheet.Texts.Add(new DwgText2D(tf.ToX(slopeBaseX + slopeTriW * 0.55), tf.ToY(slopeTopY + 18.0), slopeLabel, 2.0, DwgLayers.Dim, 1, 0));

            // --- 对穿高强螺栓群（侧面视图） ---
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            var boltYs = ComputeEndPlateBoltRowY(input, vH, epBot, epTop);
            foreach (double by in boltYs)
            {
                DrawModelHorizontalBoltSideView(sheet, tf, -epT, epT, by, boltCatalog);
            }

            // --- 剖切符号 A-A ---
            DrawSectionCutMark(sheet, tf, epT + 55.0, epTop + 40.0, epBot - 40.0, "A", -1);

            // --- 构件与端板文字引注 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(-epT - rafterSpan * 0.52), tf.ToY(vH * 0.5 + 32.0), input.MainSection.Name, 2.1, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(epBot - 35.0),
                string.Format(CultureInfo.InvariantCulture, "对称端板 2×(-{0:0}×{1:0}×{2:0})", epT, SafePos(input.PlateWidthMm, 220.0, 80.0), epH),
                2.0, DwgLayers.Text, 1, 2));

            // --- 尺寸标注 ---
            double dimLeftX = tf.ToX(lx1) - 8.5;
            AddLinearDim(sheet, tf.ToX(lx1), tf.ToY(-vH * 0.5 - drop), tf.ToX(lx1), tf.ToY(vH * 0.5 - drop), dimLeftX, true, beamH, FormatNum(beamH));

            double dimRightX = tf.ToX(rx1) + 8.5;
            AddLinearDim(sheet, tf.ToX(epT), tf.ToY(epBot), tf.ToX(epT), tf.ToY(epTop), dimRightX, true, epH, FormatNum(epH));

            double dimTopY = tf.ToY(epTop) + 7.0;
            AddLinearDim(sheet, tf.ToX(-epT), tf.ToY(epTop), tf.ToX(epT), tf.ToY(epTop), dimTopY, false, 2.0 * epT,
                string.Format(CultureInfo.InvariantCulture, "2×{0:0}", epT));

            // --- GB/T 324-2008 焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(-epT),
                ArrowY = tf.ToY(vH * 0.5),
                KneeX = tf.ToX(-epT - 110.0),
                KneeY = tf.ToY(epTop + 55.0),
                RefLineLength = -18.0,
                WeldType = input.IsFlangeFullPenetrationWeld ? "BevelGroove" : "DoubleFillet",
                ArrowSideSize = input.IsFlangeFullPenetrationWeld ? "全熔透" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 8.0, 6.0)),
                OtherSideSize = input.IsFlangeFullPenetrationWeld ? "" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 8.0, 6.0)),
                IsDoubleSided = !input.IsFlangeFullPenetrationWeld,
                IsFieldWeld = false,
                TailNote = gradeStr + " " + input.WeldElectrode
            });
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(epT),
                ArrowY = tf.ToY(-vH * 0.15),
                KneeX = tf.ToX(epT + 115.0),
                KneeY = tf.ToY(epBot - 55.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(SafePos(input.WebFilletLegMm, 6.0, 5.0)),
                OtherSideSize = "hf=" + FormatNum(SafePos(input.WebFilletLegMm, 6.0, 5.0)),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = "三级"
            });
        }

        /// <summary>2.4 钢柱悬臂牛腿/托座深化节点（主立面大样图，变截面梯形牛腿+加劲肋）</summary>
        private static void DrawElevationCantileverCorbel(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 350.0, 120.0);
            double colTf = SafePos(input.MainSection.Tf, 16.0, 6.0);
            double corbelL = SafePos(input.CorbelCantileverLengthMm, 600.0, 220.0);
            double rootH = SafePos(input.CorbelRootDepthMm, 500.0, 180.0);
            double tipH = Clamp(SafePos(input.CorbelTipDepthMm, rootH * 0.56, 120.0), 100.0, rootH);
            double cTf = SafePos(input.SecondarySection.Tf, 14.0, 8.0);
            double stT = SafePos(input.ColumnStiffenerThicknessMm, 14.0, 8.0);
            double endT = SafePos(input.EndPlateStiffenerThicknessMm, 12.0, 8.0);

            double colLenHalf = Math.Max(rootH * 0.5 + 180.0, 380.0);

            // 坐标系：柱右翼缘外表面 X = 0，牛腿根部中心 Y = 0
            double colLeft = -colH;
            double colRight = 0.0;
            double topY = rootH * 0.5;
            double botRootY = -rootH * 0.5;
            double botTipY = topY - tipH;

            // --- 钢柱轮廓 ---
            AddModelRect(sheet, tf, colLeft, -colLenHalf, colH, colLenHalf * 2.0, DwgLayers.Outline);
            AddModelLine(sheet, tf, colLeft + colTf, -colLenHalf, colLeft + colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, colRight - colTf, -colLenHalf, colRight - colTf, colLenHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5, -colLenHalf - 25.0, -colH * 0.5, colLenHalf + 25.0, DwgLayers.Axis);
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, colLenHalf);
            DrawModelBreakLineHorizontal(sheet, tf, colLeft - 15.0, colRight + 15.0, -colLenHalf);

            // --- 柱腹板对应牛腿上下翼缘的水平加劲肋 ---
            if (input.HasColumnWebStiffener)
            {
                AddModelRect(sheet, tf, colLeft + colTf, topY - stT, colH - 2.0 * colTf, stT, DwgLayers.Plate);
                AddModelRect(sheet, tf, colLeft + colTf, botRootY, colH - 2.0 * colTf, stT, DwgLayers.Plate);
            }

            // --- 梯形变截面悬臂牛腿轮廓 ---
            var corbelPoly = new[]
            {
                new Point2D(0.0, topY),
                new Point2D(corbelL, topY),
                new Point2D(corbelL, botTipY),
                new Point2D(0.0, botRootY)
            };
            AddModelPolygon(sheet, tf, corbelPoly, true, DwgLayers.Outline);

            // 牛腿上翼缘内侧线
            AddModelLine(sheet, tf, 0.0, topY - cTf, corbelL, topY - cTf, DwgLayers.Outline);

            // 牛腿斜下翼缘内侧线（平行偏移 cTf）
            double dx = corbelL;
            double dy = botTipY - botRootY;
            double hyp = Math.Sqrt(dx * dx + dy * dy);
            double ny = dx / hyp; // 斜翼缘垂直法向 Y 分量
            double vOff = cTf / Math.Max(0.5, ny);
            AddModelLine(sheet, tf, 0.0, botRootY + vOff, corbelL, botTipY + vOff, DwgLayers.Outline);

            // 牛腿端部封头加劲板
            AddModelRect(sheet, tf, corbelL - endT, botTipY + vOff, endT, (topY - cTf) - (botTipY + vOff), DwgLayers.Plate);

            // 牛腿腹板竖向支承加劲肋（位于集中荷载作用点下方）
            double loadX = corbelL * 0.72;
            double botAtLoad = botRootY + (botTipY - botRootY) * (loadX / corbelL);
            if (input.HasEndPlateStiffener)
            {
                AddModelRect(sheet, tf, loadX - endT * 0.5, botAtLoad + vOff, endT, (topY - cTf) - (botAtLoad + vOff), DwgLayers.Plate);
            }
            // 支承荷载中心线
            AddModelLine(sheet, tf, loadX, botAtLoad - 30.0, loadX, topY + 65.0, DwgLayers.Axis);

            // 牛腿顶面支座垫板与安装螺栓（竖向螺栓侧视）
            double padW = Math.Min(corbelL * 0.45, 220.0);
            double padT = Math.Max(14.0, Math.Min(30.0, SafePos(input.PlateThicknessMm, 20.0, 12.0)));
            AddModelRect(sheet, tf, loadX - padW * 0.5, topY, padW, padT, DwgLayers.Plate);

            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            double bOff = Math.Min(padW * 0.32, 65.0);
            DrawModelVerticalBoltSideView(sheet, tf, loadX - bOff, topY - cTf, topY + padT, boltCatalog);
            DrawModelVerticalBoltSideView(sheet, tf, loadX + bOff, topY - cTf, topY + padT, boltCatalog);

            // --- 剖切符号 A-A ---
            DrawSectionCutMark(sheet, tf, corbelL * 0.36, topY + 55.0, botRootY - 45.0, "A", -1);

            // --- 构件规格引注 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(-colH * 0.5), tf.ToY(colLenHalf + 28.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(corbelL * 0.5), tf.ToY(botRootY - 38.0),
                string.Format(CultureInfo.InvariantCulture, "悬臂牛腿 H={0:0}~{1:0} L={2:0}", rootH, tipH, corbelL), 2.1, DwgLayers.Text, 1, 2));

            // --- 尺寸标注 ---
            double dimTopY = tf.ToY(topY + padT) + 9.5;
            AddLinearDim(sheet, tf.ToX(0.0), tf.ToY(topY), tf.ToX(corbelL), tf.ToY(topY), dimTopY, false, corbelL, FormatNum(corbelL));
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(colLenHalf), tf.ToX(colRight), tf.ToY(colLenHalf), tf.ToY(colLenHalf) + 6.0, false, colH, FormatNum(colH));

            double dimLeftX = tf.ToX(colLeft) - 9.0;
            AddLinearDim(sheet, tf.ToX(colLeft), tf.ToY(botRootY), tf.ToX(colLeft), tf.ToY(topY), dimLeftX, true, rootH, FormatNum(rootH));

            double dimRightX = tf.ToX(corbelL) + 8.0;
            AddLinearDim(sheet, tf.ToX(corbelL), tf.ToY(botTipY), tf.ToX(corbelL), tf.ToY(topY), dimRightX, true, tipH, FormatNum(tipH));

            // --- GB/T 324-2008 焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            // 1) 牛腿上翼缘与柱翼缘全熔透坡口焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(0.0),
                ArrowY = tf.ToY(topY),
                KneeX = tf.ToX(95.0),
                KneeY = tf.ToY(topY + 95.0),
                RefLineLength = 18.0,
                WeldType = input.IsFlangeFullPenetrationWeld ? "BevelGroove" : "DoubleFillet",
                ArrowSideSize = input.IsFlangeFullPenetrationWeld ? "全熔透" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 10.0, 6.0)),
                OtherSideSize = input.IsFlangeFullPenetrationWeld ? "" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 10.0, 6.0)),
                IsDoubleSided = !input.IsFlangeFullPenetrationWeld,
                IsFieldWeld = false,
                TailNote = gradeStr + " " + input.WeldElectrode
            });
            // 2) 牛腿腹板与柱翼缘双面角焊缝
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(0.0),
                ArrowY = tf.ToY(0.0),
                KneeX = tf.ToX(120.0),
                KneeY = tf.ToY(botRootY - 60.0),
                RefLineLength = 16.0,
                WeldType = "DoubleFillet",
                ArrowSideSize = "hf=" + FormatNum(SafePos(input.WebFilletLegMm, 8.0, 6.0)),
                OtherSideSize = "hf=" + FormatNum(SafePos(input.WebFilletLegMm, 8.0, 6.0)),
                IsDoubleSided = true,
                IsFieldWeld = false,
                TailNote = gradeStr
            });
        }

        /// <summary>2.5 圆管/方管直接相贯焊接 K/T 型管节点（主立面大样图）</summary>
        private static void DrawElevationTubularKTJoint(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double chordD = SafePos(input.MainSection.H, 273.0, 100.0);
            double chordT = Clamp(SafePos(input.MainSection.Tw, 10.0, 4.0), 4.0, chordD * 0.2);
            double braceD = Clamp(SafePos(input.SecondarySection.H, chordD * 0.55, 60.0), 50.0, chordD * 0.95);
            double braceT = Clamp(SafePos(input.SecondarySection.Tw, 8.0, 3.0), 3.0, braceD * 0.22);

            double angleDeg = Clamp(SafeVal(input.IntersectionAngleDeg, 45.0), 30.0, 88.0);
            bool isTJoint = angleDeg >= 82.0;
            double gap = SafePos(input.TubularGapMm, 40.0, 10.0);
            double braceLen = Math.Max(310.0, braceD * 2.2);

            double chordHalfLen;
            if (isTJoint)
            {
                chordHalfLen = Math.Max(chordD * 1.9, braceD * 1.8 + 180.0);
            }
            else
            {
                double sinA = Math.Sin(angleDeg * Math.PI / 180.0);
                double cosA = Math.Cos(angleDeg * Math.PI / 180.0);
                double footW = braceD / sinA;
                chordHalfLen = Math.Max(chordD * 1.9, gap * 0.5 + footW + braceLen * cosA * 0.55 + 150.0);
            }

            // 坐标系：主管中心线 Y = 0，节点对称轴 X = 0（整体略向下偏移使斜支管居中）
            double yShift = -braceLen * 0.25;
            double chordTop = yShift + chordD * 0.5;
            double chordBot = yShift - chordD * 0.5;

            // --- 主管轮廓与内壁虚线 ---
            AddModelRect(sheet, tf, -chordHalfLen, chordBot, chordHalfLen * 2.0, chordD, DwgLayers.Outline);
            AddModelLine(sheet, tf, -chordHalfLen, chordTop - chordT, chordHalfLen, chordTop - chordT, DwgLayers.Hidden);
            AddModelLine(sheet, tf, -chordHalfLen, chordBot + chordT, chordHalfLen, chordBot + chordT, DwgLayers.Hidden);
            AddModelLine(sheet, tf, -chordHalfLen - 30.0, yShift, chordHalfLen + 30.0, yShift, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, -chordHalfLen, chordBot - 18.0, chordTop + 18.0);
            DrawModelBreakLineVertical(sheet, tf, chordHalfLen, chordBot - 18.0, chordTop + 18.0);

            if (isTJoint)
            {
                // T 型管节点：竖向支管直接相贯于主管顶面
                double bxL = -braceD * 0.5;
                double bxR = braceD * 0.5;
                double bTop = chordTop + braceLen;
                AddModelLine(sheet, tf, bxL, chordTop, bxL, bTop, DwgLayers.Outline);
                AddModelLine(sheet, tf, bxR, chordTop, bxR, bTop, DwgLayers.Outline);
                AddModelLine(sheet, tf, bxL + braceT, chordTop, bxL + braceT, bTop, DwgLayers.Hidden);
                AddModelLine(sheet, tf, bxR - braceT, chordTop, bxR - braceT, bTop, DwgLayers.Hidden);
                AddModelLine(sheet, tf, 0.0, yShift - 20.0, 0.0, bTop + 30.0, DwgLayers.Axis);
                DrawModelBreakLineHorizontal(sheet, tf, bxL - 15.0, bxR + 15.0, bTop);

                // 相贯鞍形焊缝曲线（圆管用微弯弧线，方管用水平交线）
                DrawTubularIntersectionCurve(sheet, tf, bxL, bxR, chordTop, chordD, braceD, input.IsRectangularTubularJoint);

                // 标注支管直径
                AddLinearDim(sheet, tf.ToX(bxL), tf.ToY(bTop), tf.ToX(bxR), tf.ToY(bTop), tf.ToY(bTop) + 6.5, false, braceD,
                    (input.IsRectangularTubularJoint ? "b=" : "Ø") + FormatNum(braceD));
            }
            else
            {
                // K 型管节点：左右两根对称斜支管相贯于主管顶面，趾部净间隙 g
                double rad = angleDeg * Math.PI / 180.0;
                double sinA = Math.Sin(rad);
                double cosA = Math.Cos(rad);
                double footHalf = (braceD * 0.5) / sinA;

                // 左支管趾部在 X = -gap/2，中心线与主管顶面交点在 X = -(gap/2 + footHalf)
                double leftCenterX = -(gap * 0.5 + footHalf);
                double rightCenterX = gap * 0.5 + footHalf;

                DrawInclinedBraceTube(sheet, tf, leftCenterX, chordTop, -cosA, sinA, braceD, braceT, braceLen, chordD, input.IsRectangularTubularJoint);
                DrawInclinedBraceTube(sheet, tf, rightCenterX, chordTop, cosA, sinA, braceD, braceT, braceLen, chordD, input.IsRectangularTubularJoint);

                // 节点对称轴线
                AddModelLine(sheet, tf, 0.0, chordBot - 25.0, 0.0, chordTop + braceLen * sinA * 0.75, DwgLayers.Axis);

                // 间隙 g 标注
                AddLinearDim(sheet, tf.ToX(-gap * 0.5), tf.ToY(chordTop), tf.ToX(gap * 0.5), tf.ToY(chordTop),
                    tf.ToY(chordTop) + 8.5, false, gap, "g=" + FormatNum(gap), 2.0);

                // 夹角 θ 文字标注
                sheet.Texts.Add(new DwgText2D(tf.ToX(rightCenterX + footHalf + 45.0), tf.ToY(chordTop + 42.0),
                    string.Format(CultureInfo.InvariantCulture, "θ={0:0.#}°", angleDeg), 2.1, DwgLayers.Dim, 0, 2));
            }

            // --- 剖切符号 A-A（横切主管） ---
            DrawSectionCutMark(sheet, tf, -chordHalfLen + 70.0, chordTop + 55.0, chordBot - 45.0, "A", 1);

            // --- 构件规格引注 ---
            string shapeTag = input.IsRectangularTubularJoint ? "方/矩形管 RHS" : "圆管 CHS";
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(chordBot - 36.0),
                string.Format(CultureInfo.InvariantCulture, "主管({0}) {1}  t0={2:0.#}", shapeTag, input.MainSection.Name, chordT),
                2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(chordTop + braceLen * Math.Sin(angleDeg * Math.PI / 180.0) + 28.0),
                string.Format(CultureInfo.InvariantCulture, "支管 {0}  t1={1:0.#}", input.SecondarySection.Name, braceT),
                2.0, DwgLayers.Text, 1, 0));

            // --- 主管管径/高度标注 ---
            double dimLeftX = tf.ToX(-chordHalfLen) - 8.0;
            AddLinearDim(sheet, tf.ToX(-chordHalfLen), tf.ToY(chordBot), tf.ToX(-chordHalfLen), tf.ToY(chordTop),
                dimLeftX, true, chordD, (input.IsRectangularTubularJoint ? "H=" : "Ø") + FormatNum(chordD));

            // --- GB/T 324-2008 相贯环焊缝符号（带周围焊缝圆圈标记） ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            double weldAnchorX = isTJoint ? braceD * 0.5 : (gap * 0.5);
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(weldAnchorX),
                ArrowY = tf.ToY(chordTop),
                KneeX = tf.ToX(weldAnchorX + 90.0),
                KneeY = tf.ToY(chordBot - 55.0),
                RefLineLength = 18.0,
                WeldType = input.IsFlangeFullPenetrationWeld ? "BevelGroove" : "Fillet",
                ArrowSideSize = input.IsFlangeFullPenetrationWeld ? "全熔透" : "hf=" + FormatNum(Math.Max(6.0, braceT)),
                IsDoubleSided = false,
                IsFieldWeld = false,
                IsAllAround = true,
                TailNote = gradeStr + " 相贯焊"
            });
        }

        private static void DrawInclinedBraceTube(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double centerXOnChord,
            double chordTopY,
            double dirX,
            double dirY,
            double braceD,
            double braceT,
            double braceLen,
            double chordD,
            bool isRhs)
        {
            double nx = -dirY;
            double ny = dirX;
            double halfD = braceD * 0.5;
            double sinA = Math.Max(0.25, Math.Abs(dirY));

            // 左右外壁与主管顶面 Y = chordTopY 的交点
            double xFoot1 = centerXOnChord - halfD / sinA;
            double xFoot2 = centerXOnChord + halfD / sinA;
            double xTopMid = centerXOnChord + dirX * braceLen;
            double yTopMid = chordTopY + dirY * braceLen;

            // 外壁端点
            double xTop1 = xTopMid + nx * (dirX > 0 ? -halfD : halfD);
            double yTop1 = yTopMid + ny * (dirX > 0 ? -halfD : halfD);
            double xTop2 = xTopMid - nx * (dirX > 0 ? -halfD : halfD);
            double yTop2 = yTopMid - ny * (dirX > 0 ? -halfD : halfD);

            // 确保左侧脚点连向左侧顶点，右侧脚点连向右侧顶点
            if ((xTop1 - xTop2) * (xFoot1 - xFoot2) < 0)
            {
                double tx = xTop1; xTop1 = xTop2; xTop2 = tx;
                double ty = yTop1; yTop1 = yTop2; yTop2 = ty;
            }

            AddModelLine(sheet, tf, xFoot1, chordTopY, xTop1, yTop1, DwgLayers.Outline);
            AddModelLine(sheet, tf, xFoot2, chordTopY, xTop2, yTop2, DwgLayers.Outline);
            AddModelLine(sheet, tf, xTop1, yTop1, xTop2, yTop2, DwgLayers.Outline);

            // 内壁虚线
            double innerRatio = (halfD - braceT) / halfD;
            double ixFoot1 = centerXOnChord + (xFoot1 - centerXOnChord) * innerRatio;
            double ixFoot2 = centerXOnChord + (xFoot2 - centerXOnChord) * innerRatio;
            double ixTop1 = xTopMid + (xTop1 - xTopMid) * innerRatio;
            double iyTop1 = yTopMid + (yTop1 - yTopMid) * innerRatio;
            double ixTop2 = xTopMid + (xTop2 - xTopMid) * innerRatio;
            double iyTop2 = yTopMid + (yTop2 - yTopMid) * innerRatio;
            AddModelLine(sheet, tf, ixFoot1, chordTopY, ixTop1, iyTop1, DwgLayers.Hidden);
            AddModelLine(sheet, tf, ixFoot2, chordTopY, ixTop2, iyTop2, DwgLayers.Hidden);

            // 支管中心线（延伸至主管轴线附近以体现节点偏心）
            double extDown = (chordD * 0.5) / sinA;
            AddModelLine(sheet, tf, centerXOnChord - dirX * extDown, chordTopY - dirY * extDown,
                xTopMid + dirX * 25.0, yTopMid + dirY * 25.0, DwgLayers.Axis);

            // 相贯线
            DrawTubularIntersectionCurve(sheet, tf, xFoot1, xFoot2, chordTopY, chordD, braceD, isRhs);
        }

        private static void DrawTubularIntersectionCurve(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double x1,
            double x2,
            double chordTopY,
            double chordD,
            double braceD,
            bool isRhs)
        {
            if (isRhs)
            {
                AddModelLine(sheet, tf, x1, chordTopY, x2, chordTopY, DwgLayers.Plate);
                return;
            }

            // 圆管相贯鞍形线近似投影（在立面图上表现为向下微凸的弧线）
            double rChord = chordD * 0.5;
            double rBrace = Math.Min(braceD * 0.5, rChord * 0.96);
            double sag = rChord - Math.Sqrt(Math.Max(0.0, rChord * rChord - rBrace * rBrace));
            sag = Math.Min(sag, chordD * 0.22);

            const int segs = 12;
            var pts = new List<Point2D>();
            for (int i = 0; i <= segs; i++)
            {
                double u = (double)i / segs;
                double px = x1 + (x2 - x1) * u;
                double s = Math.Sin(u * Math.PI);
                double py = chordTopY - sag * (1.0 - s * 0.65);
                pts.Add(new Point2D(px, py));
            }
            AddModelPolygon(sheet, tf, pts, false, DwgLayers.Plate);
        }

        /// <summary>2.6 埋入式/插入式钢柱脚深化节点（主立面大样图，含混凝土基础轮廓、埋深 he、栓钉与柱底板）</summary>
        private static void DrawElevationColumnBaseEmbedded(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 350.0, 140.0);
            double colTf = SafePos(input.MainSection.Tf, 16.0, 8.0);
            double he = SafePos(input.EmbeddedDepthMm, 900.0, 350.0);
            double cover = SafePos(input.EmbeddedConcreteCoverMm, 250.0, 120.0);
            double bpT = SafePos(input.PlateThicknessMm, 24.0, 12.0);
            double bpW = Math.Max(SafePos(input.PlateWidthMm, colH + 160.0, colH + 100.0), colH + 80.0);
            double fdW = Math.Max(SafePos(input.FoundationWidthMm, bpW + 360.0, bpW + 240.0), bpW + 180.0);
            double colAbove = Math.Max(340.0, colH * 1.05);

            // 坐标系：柱轴线 X = 0，基础混凝土顶面 Y = yTopConc（使整个柱脚在视图中居中）
            double totalH = colAbove + he + cover;
            double yTopConc = totalH * 0.5 - colAbove;
            double yBasePlateTop = yTopConc - he;
            double yBasePlateBot = yBasePlateTop - bpT;
            double yConcBot = yBasePlateBot - cover;
            double yColTop = yTopConc + colAbove;

            // --- 混凝土基础轮廓 ---
            AddModelRect(sheet, tf, -fdW * 0.5, yConcBot, fdW, he + bpT + cover, DwgLayers.Outline);
            // 基础顶面延伸标高线
            AddModelLine(sheet, tf, -fdW * 0.5 - 45.0, yTopConc, fdW * 0.5 + 45.0, yTopConc, DwgLayers.Outline);
            // 混凝土基础外周 45° 剖面填充斜线（避开钢柱区域，清晰表现混凝土包覆）
            DrawConcreteHatchLines(sheet, tf, -fdW * 0.5, -colH * 0.5 - 20.0, yConcBot, yTopConc, 90.0);
            DrawConcreteHatchLines(sheet, tf, colH * 0.5 + 20.0, fdW * 0.5, yConcBot, yTopConc, 90.0);
            // 基础内配筋保护层虚线框
            double rebarOff = Math.Min(50.0, (fdW - bpW) * 0.25);
            AddModelRect(sheet, tf, -fdW * 0.5 + rebarOff, yConcBot + rebarOff, fdW - 2.0 * rebarOff, (he + bpT + cover) - 2.0 * rebarOff, DwgLayers.Hidden);

            // --- 钢柱主体（地上段 + 埋入段） ---
            AddModelRect(sheet, tf, -colH * 0.5, yBasePlateTop, colH, colAbove + he, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5 + colTf, yBasePlateTop, -colH * 0.5 + colTf, yColTop, DwgLayers.Outline);
            AddModelLine(sheet, tf, colH * 0.5 - colTf, yBasePlateTop, colH * 0.5 - colTf, yColTop, DwgLayers.Outline);
            AddModelLine(sheet, tf, 0.0, yConcBot - 35.0, 0.0, yColTop + 30.0, DwgLayers.Axis);
            DrawModelBreakLineHorizontal(sheet, tf, -colH * 0.5 - 20.0, colH * 0.5 + 20.0, yColTop);

            // --- 埋入段顶部水平加劲肋（基础顶面下约 100mm，传递柱顶水平剪力） ---
            if (input.HasColumnWebStiffener)
            {
                double stT = SafePos(input.ColumnStiffenerThicknessMm, 16.0, 10.0);
                double stY = yTopConc - Math.Min(120.0, he * 0.16);
                AddModelRect(sheet, tf, -colH * 0.5 + colTf, stY - stT, colH - 2.0 * colTf, stT, DwgLayers.Plate);
            }

            // --- 柱底板与临时定位锚栓 ---
            AddModelRect(sheet, tf, -bpW * 0.5, yBasePlateBot, bpW, bpT, DwgLayers.Plate);
            double anchorX = Math.Min(bpW * 0.5 - 35.0, colH * 0.5 + (bpW - colH) * 0.28);
            double anchorD = Math.Max(16.0, input.AnchorBoltDiameterMm);
            double anchorLen = Math.Min(cover * 0.72, Math.Max(120.0, anchorD * 8.0));
            foreach (double sign in new[] { -1.0, 1.0 })
            {
                double ax = sign * anchorX;
                AddModelLine(sheet, tf, ax, yBasePlateBot - anchorLen - 20.0, ax, yBasePlateTop + 45.0, DwgLayers.Center);
                AddModelRect(sheet, tf, ax - anchorD * 0.4, yBasePlateBot - anchorLen, anchorD * 0.8, anchorLen + bpT + 25.0, DwgLayers.Bolt);
                // 底部锚板
                AddModelRect(sheet, tf, ax - anchorD * 1.2, yBasePlateBot - anchorLen - 10.0, anchorD * 2.4, 10.0, DwgLayers.Bolt);
            }

            // --- 圆柱头焊钉（栓钉 Ø19×100，沿埋深 he 两侧翼缘均匀布置） ---
            int studRows = Math.Max(3, Math.Min(6, (int)Math.Round(he / 180.0)));
            double studMarginTop = Math.Min(150.0, he * 0.18);
            double studMarginBot = Math.Min(120.0, he * 0.15);
            double studSpan = Math.Max(80.0, he - studMarginTop - studMarginBot);
            double studStep = studRows > 1 ? studSpan / (studRows - 1) : 0.0;
            double studLen = Math.Min(100.0, Math.Max(55.0, (fdW - colH) * 0.22));
            double studD = 19.0;
            for (int i = 0; i < studRows; i++)
            {
                double sy = yBasePlateTop + studMarginBot + i * studStep;
                // 左侧栓钉
                AddModelLine(sheet, tf, -colH * 0.5, sy, -colH * 0.5 - studLen, sy, DwgLayers.Bolt);
                AddModelRect(sheet, tf, -colH * 0.5 - studLen - 10.0, sy - studD * 0.75, 10.0, studD * 1.5, DwgLayers.Bolt);
                // 右侧栓钉
                AddModelLine(sheet, tf, colH * 0.5, sy, colH * 0.5 + studLen, sy, DwgLayers.Bolt);
                AddModelRect(sheet, tf, colH * 0.5 + studLen, sy - studD * 0.75, 10.0, studD * 1.5, DwgLayers.Bolt);
            }

            // --- 剖切符号 A-A（水平剖切柱底板上方，向下俯视） ---
            double cutY = yBasePlateTop + Math.Min(160.0, he * 0.25);
            double cutLeftPx = tf.ToX(-fdW * 0.5 - 35.0);
            double cutRightPx = tf.ToX(fdW * 0.5 + 35.0);
            double cutPy = tf.ToY(cutY);
            sheet.Lines.Add(new DwgLine2D(cutLeftPx, cutPy, cutLeftPx + 5.0, cutPy, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(cutLeftPx, cutPy, cutLeftPx, cutPy - 4.5, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(cutLeftPx - 2.5, cutPy - 5.5, "A", 2.6, DwgLayers.Text, 1, 2));
            sheet.Lines.Add(new DwgLine2D(cutRightPx, cutPy, cutRightPx - 5.0, cutPy, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(cutRightPx, cutPy, cutRightPx, cutPy - 4.5, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(cutRightPx + 2.5, cutPy - 5.5, "A", 2.6, DwgLayers.Text, 1, 2));

            // --- 标高与构件文字引注 ---
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(yColTop + 26.0), input.MainSection.Name, 2.2, DwgLayers.Text, 1, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(-fdW * 0.5 - 15.0), tf.ToY(yTopConc + 20.0), "基础顶面", 1.9, DwgLayers.Text, 2, 0));
            sheet.Texts.Add(new DwgText2D(tf.ToX(colH * 0.5 + studLen + 25.0), tf.ToY(yBasePlateTop + he * 0.55),
                string.Format(CultureInfo.InvariantCulture, "栓钉 Ø19×100 ({0}排)", studRows), 1.9, DwgLayers.Text, 0, 2));
            sheet.Texts.Add(new DwgText2D(tf.ToX(0.0), tf.ToY(yConcBot - 32.0),
                string.Format(CultureInfo.InvariantCulture, "基础混凝土 {0}  底板 -{1:0}×{2:0}",
                    string.IsNullOrWhiteSpace(input.ConcreteGrade) ? "C30" : input.ConcreteGrade, bpT, bpW),
                2.0, DwgLayers.Text, 1, 2));

            // --- 尺寸标注 ---
            double dimLeftX = tf.ToX(-fdW * 0.5) - 8.5;
            AddLinearDim(sheet, tf.ToX(-fdW * 0.5), tf.ToY(yBasePlateTop), tf.ToX(-fdW * 0.5), tf.ToY(yTopConc),
                dimLeftX, true, he, "he=" + FormatNum(he));
            AddLinearDim(sheet, tf.ToX(-fdW * 0.5), tf.ToY(yConcBot), tf.ToX(-fdW * 0.5), tf.ToY(yBasePlateBot),
                dimLeftX, true, cover, "c=" + FormatNum(cover));

            double dimBotY = tf.ToY(yConcBot) - 7.5;
            AddLinearDim(sheet, tf.ToX(-fdW * 0.5), tf.ToY(yConcBot), tf.ToX(fdW * 0.5), tf.ToY(yConcBot), dimBotY, false, fdW, FormatNum(fdW));

            double dimTopY = tf.ToY(yColTop) + 6.5;
            AddLinearDim(sheet, tf.ToX(-colH * 0.5), tf.ToY(yColTop), tf.ToX(colH * 0.5), tf.ToY(yColTop), dimTopY, false, colH, FormatNum(colH));

            // --- GB/T 324-2008 焊缝符号 ---
            string gradeStr = GetWeldGradeShort(input.WeldQualityGrade);
            sheet.WeldSymbols.Add(new DwgWeldSymbol2D
            {
                ArrowX = tf.ToX(colH * 0.5),
                ArrowY = tf.ToY(yBasePlateTop),
                KneeX = tf.ToX(fdW * 0.5 + 45.0),
                KneeY = tf.ToY(yBasePlateTop + 65.0),
                RefLineLength = 16.0,
                WeldType = input.IsFlangeFullPenetrationWeld ? "BevelGroove" : "DoubleFillet",
                ArrowSideSize = input.IsFlangeFullPenetrationWeld ? "全熔透" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 10.0, 6.0)),
                OtherSideSize = input.IsFlangeFullPenetrationWeld ? "" : "hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 10.0, 6.0)),
                IsDoubleSided = !input.IsFlangeFullPenetrationWeld,
                IsFieldWeld = false,
                TailNote = gradeStr + " " + input.WeldElectrode
            });
        }

        private static void DrawConcreteHatchLines(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double x1,
            double x2,
            double y1,
            double y2,
            double stepModel)
        {
            if (x2 <= x1 + 5.0 || y2 <= y1 + 5.0) return;
            double w = x2 - x1;
            double h = y2 - y1;
            for (double d = stepModel * 0.5; d < w + h; d += stepModel)
            {
                double sx = x1 + Math.Max(0.0, d - h);
                double sy = y1 + Math.Min(h, d);
                double ex = x1 + Math.Min(w, d);
                double ey = y1 + Math.Max(0.0, d - w);
                if (Math.Abs(ex - sx) > 5.0 || Math.Abs(ey - sy) > 5.0)
                {
                    AddModelLine(sheet, tf, sx, sy, ex, ey, DwgLayers.Hidden);
                }
            }
        }

        // =========================================================================
        // 3. A-A 侧视/剖面图（6 类扩展节点专属剖面或平面图）
        // =========================================================================

        private static void DrawSectionAAView(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            double scale,
            string scaleText)
        {
            double cx = 0.5 * (SecZoneX1 + SecZoneX2);
            double cy = 0.5 * (SecZoneY1 + 16.0 + SecZoneY2 - 8.0);
            var tf = new ViewTransform(cx, cy, scale);

            bool isPlanView = ConnectionFrameMath.IsColumnBaseCategory(input.ConnectionType);
            string title = isPlanView
                ? "A-A 柱脚平面图  " + scaleText
                : "A-A 剖面图  " + scaleText;
            DrawViewTitle(sheet, cx, SecZoneY1 + 3.0, title);

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    DrawSectionDoubleAngleShear(sheet, input, tf);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    DrawSectionColumnSplice(sheet, input, tf);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    DrawSectionPortalFrameRidge(sheet, input, tf);
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    DrawSectionCantileverCorbel(sheet, input, tf);
                    break;
                case ConnectionType.TubularKTJointWelded:
                    DrawSectionTubularKTJoint(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    DrawSectionColumnBaseEmbedded(sheet, input, tf);
                    break;
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamColumnRbsDogbone:
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.CfstColumnRingPlate:
                    DrawSectionBeamColumnMomentVariant(sheet, input, tf);
                    break;
                case ConnectionType.ColumnSectionTransitionSplice:
                    DrawSectionColumnSplice(sheet, input, tf);
                    break;
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                case ConnectionType.SteelBearingPlateSupport:
                    DrawSectionColumnBaseVariant(sheet, input, tf);
                    break;
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.BeamToBeamCopeSupport:
                    DrawSectionBeamSpliceVariant(sheet, input, tf);
                    break;
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                case ConnectionType.EccentricBraceLinkStiffener:
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.XBraceCrossingGussetNode:
                    DrawSectionBraceVariant(sheet, input, tf);
                    break;
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.PurlinGirtBracketPlate:
                    DrawSectionPurlinVariant(sheet, input, tf);
                    break;
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                    DrawSectionCraneVariant(sheet, input, tf);
                    break;
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.SpaceGridSphereNode:
                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.RhsDirectWeldedJoint:
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                case ConnectionType.CastSteelMultiLegJoint:
                case ConnectionType.TubularKKJointWelded:
                    DrawSectionTubularAndFlangeVariant(sheet, input, tf);
                    break;
                case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.EmbeddedAnchorPlate:
                case ConnectionType.BeamWebOpeningReinforced:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    DrawSectionStiffenerOrAnchor(sheet, input, tf);
                    break;
            }
        }

        /// <summary>3.1 双角钢铰接节点 A-A 剖面（正视柱翼缘与双角钢螺栓群）</summary>
        private static void DrawSectionDoubleAngleShear(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colB = SafePos(input.MainSection.B, 300.0, 100.0);
            double colTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
            double beamH = SafePos(input.SecondarySection.H, 400.0, 150.0);
            double beamB = SafePos(input.SecondarySection.B, 200.0, 80.0);
            double beamTw = SafePos(input.SecondarySection.Tw, 8.0, 5.0);
            double beamTf = SafePos(input.SecondarySection.Tf, 13.0, 6.0);
            double leg = SafePos(input.DoubleAngleLegMm, 100.0, 60.0);
            double angT = SafePos(input.DoubleAngleThicknessMm, 10.0, 6.0);

            int rows = Math.Max(2, input.BoltRows);
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, SafePos(input.BoltPitchMm, 70.0, 50.0));
            double endDist = Math.Max(input.BoltDiameterMm * 1.5, SafePos(input.EndDistanceMm, 40.0, 30.0));
            double maxAngH = Math.Max(120.0, beamH - 2.0 * beamTf - 24.0);
            double angH = Clamp(SafePos(input.PlateHeightMm, (rows - 1) * pitch + 2.0 * endDist, 140.0), 100.0, maxAngH);
            if (rows >= 2 && (rows - 1) * pitch > angH - 2.0 * endDist)
            {
                pitch = Math.Max(30.0, (angH - 2.0 * endDist) / (rows - 1));
            }

            // 柱翼缘背景轮廓（虚线）
            double bgHalfH = beamH * 0.5 + 85.0;
            AddModelRect(sheet, tf, -colB * 0.5, -bgHalfH, colB, bgHalfH * 2.0, DwgLayers.Hidden);
            AddModelLine(sheet, tf, -colTw * 0.5, -bgHalfH, -colTw * 0.5, bgHalfH, DwgLayers.Hidden);
            AddModelLine(sheet, tf, colTw * 0.5, -bgHalfH, colTw * 0.5, bgHalfH, DwgLayers.Hidden);

            // 钢梁 H 型截面
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);

            // 左右双角钢（紧贴梁腹板两侧）
            AddModelRect(sheet, tf, -beamTw * 0.5 - leg, -angH * 0.5, leg, angH, DwgLayers.Plate);
            AddModelLine(sheet, tf, -beamTw * 0.5 - angT, -angH * 0.5, -beamTw * 0.5 - angT, angH * 0.5, DwgLayers.Plate);
            AddModelRect(sheet, tf, beamTw * 0.5, -angH * 0.5, leg, angH, DwgLayers.Plate);
            AddModelLine(sheet, tf, beamTw * 0.5 + angT, -angH * 0.5, beamTw * 0.5 + angT, angH * 0.5, DwgLayers.Plate);

            // 中心线
            AddModelLine(sheet, tf, 0.0, -bgHalfH - 18.0, 0.0, bgHalfH + 18.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, -Math.Max(colB, beamB) * 0.5 - 20.0, 0.0, Math.Max(colB, beamB) * 0.5 + 20.0, 0.0, DwgLayers.Axis);

            // 螺栓：柱翼缘侧正视螺栓 + 梁腹板侧水平对穿螺栓
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            double gauge = Clamp(SafePos(input.BoltGaugeMm, beamTw + leg, beamTw + 60.0), beamTw + 2.0 * angT + 30.0, beamTw + 2.0 * leg - 35.0);
            double firstY = -0.5 * (rows - 1) * pitch;

            for (int r = 0; r < rows; r++)
            {
                double by = firstY + r * pitch;
                DrawModelBoltFaceView(sheet, tf, -gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
                DrawModelHorizontalBoltSideView(sheet, tf, -beamTw * 0.5 - angT, beamTw * 0.5 + angT, by, boltCatalog);
            }

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-colB * 0.5), tf.ToY(bgHalfH), tf.ToX(colB * 0.5), tf.ToY(bgHalfH),
                tf.ToY(bgHalfH) + 6.0, false, colB, FormatNum(colB), 1.9);
            AddLinearDim(sheet, tf.ToX(-gauge * 0.5), tf.ToY(-angH * 0.5), tf.ToX(gauge * 0.5), tf.ToY(-angH * 0.5),
                tf.ToY(-beamH * 0.5) - 6.5, false, gauge, "g=" + FormatNum(gauge), 1.9);
        }

        /// <summary>3.2 钢柱拼接节点 A-A 侧视图（翼缘拼接板正面螺栓群视图）</summary>
        private static void DrawSectionColumnSplice(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colB = SafePos(input.MainSection.B, 300.0, 100.0);
            double colTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
            double fpW = Math.Min(SafePos(input.FlangeSplicePlateWidthMm, colB - 20.0, 80.0), colB);
            double fpL = SafePos(input.FlangeSplicePlateLengthMm, 580.0, 260.0);
            double colHalfH = fpL * 0.5 + 140.0;

            // 上下柱翼缘正面轮廓
            AddModelRect(sheet, tf, -colB * 0.5, -colHalfH, colB, colHalfH - 3.0, DwgLayers.Outline);
            AddModelRect(sheet, tf, -colB * 0.5, 3.0, colB, colHalfH - 3.0, DwgLayers.Outline);
            // 柱腹板投影虚线
            AddModelLine(sheet, tf, -colTw * 0.5, -colHalfH, -colTw * 0.5, colHalfH, DwgLayers.Hidden);
            AddModelLine(sheet, tf, colTw * 0.5, -colHalfH, colTw * 0.5, colHalfH, DwgLayers.Hidden);
            DrawModelBreakLineHorizontal(sheet, tf, -colB * 0.5 - 15.0, colB * 0.5 + 15.0, colHalfH);
            DrawModelBreakLineHorizontal(sheet, tf, -colB * 0.5 - 15.0, colB * 0.5 + 15.0, -colHalfH);

            // 翼缘外侧拼接板
            AddModelRect(sheet, tf, -fpW * 0.5, -fpL * 0.5, fpW, fpL, DwgLayers.Plate);

            // 中心线
            AddModelLine(sheet, tf, 0.0, -colHalfH - 18.0, 0.0, colHalfH + 18.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, -colB * 0.5 - 20.0, 0.0, colB * 0.5 + 20.0, 0.0, DwgLayers.Axis);

            // 翼缘螺栓正面矩阵
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            int rowsPerSide = Math.Max(2, input.FlangeBoltRowsPerSide);
            int cols = Math.Max(2, Math.Min(4, input.FlangeBoltColumns));
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, SafePos(input.BoltPitchMm, 70.0, 50.0));
            double startY = Math.Max(38.0, (fpL * 0.5 - (rowsPerSide - 1) * pitch) * 0.5);
            if (startY + (rowsPerSide - 1) * pitch > fpL * 0.5 - 24.0)
            {
                pitch = Math.Max(30.0, (fpL * 0.5 - startY - 24.0) / Math.Max(1, rowsPerSide - 1));
            }
            double gauge = Clamp(SafePos(input.BoltGaugeMm, fpW * 0.56, 70.0), colTw + 40.0, Math.Max(colTw + 45.0, fpW - 50.0));
            double colStep = cols > 1 ? gauge / (cols - 1) : 0.0;
            double startX = -0.5 * (cols - 1) * colStep;

            for (int r = 0; r < rowsPerSide; r++)
            {
                double yPos = startY + r * pitch;
                for (int c = 0; c < cols; c++)
                {
                    double bx = startX + c * colStep;
                    DrawModelBoltFaceView(sheet, tf, bx, yPos, boltCatalog.HoleDiameterMm * 0.5);
                    DrawModelBoltFaceView(sheet, tf, bx, -yPos, boltCatalog.HoleDiameterMm * 0.5);
                }
            }

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-fpW * 0.5), tf.ToY(fpL * 0.5), tf.ToX(fpW * 0.5), tf.ToY(fpL * 0.5),
                tf.ToY(colHalfH) + 6.0, false, fpW, FormatNum(fpW), 1.9);
            AddLinearDim(sheet, tf.ToX(-gauge * 0.5), tf.ToY(-fpL * 0.5), tf.ToX(gauge * 0.5), tf.ToY(-fpL * 0.5),
                tf.ToY(-colHalfH) - 6.5, false, gauge, "g=" + FormatNum(gauge), 1.9);
        }

        /// <summary>3.3 门式刚架屋脊端板拼接 A-A 剖面（端板正视图与螺栓群）</summary>
        private static void DrawSectionPortalFrameRidge(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = SafePos(input.MainSection.H, 450.0, 180.0);
            double beamB = SafePos(input.MainSection.B, 200.0, 80.0);
            double beamTw = SafePos(input.MainSection.Tw, 8.0, 5.0);
            double beamTf = SafePos(input.MainSection.Tf, 14.0, 6.0);
            double slope = Clamp(SafeVal(input.RoofSlopeRatio, 0.10), 0.02, 0.45);
            double vH = beamH / (1.0 / Math.Sqrt(1.0 + slope * slope));

            double topExt = input.IsExtendedEndPlate ? SafePos(input.EndPlateTopExtensionMm, 80.0, 15.0) : 15.0;
            double botExt = input.IsExtendedEndPlate ? SafePos(input.EndPlateBottomExtensionMm, 80.0, 15.0) : 15.0;
            double epH = Math.Max(SafePos(input.PlateHeightMm, vH + topExt + botExt, vH + 30.0), vH + topExt + botExt);
            double epW = Math.Max(SafePos(input.PlateWidthMm, beamB + 20.0, beamB), beamB);
            double epBot = -vH * 0.5 - botExt;

            // 端板外框
            AddModelRect(sheet, tf, -epW * 0.5, epBot, epW, epH, DwgLayers.Plate);

            // 斜梁 H 型截面投影（虚线/实线）
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, vH, beamB, beamTw, beamTf, DwgLayers.Outline);

            // 外伸加劲肋投影
            if (input.HasEndPlateStiffener && input.IsExtendedEndPlate)
            {
                double ribT = SafePos(input.EndPlateStiffenerThicknessMm, 10.0, 6.0);
                if (topExt > 15.0) AddModelRect(sheet, tf, -ribT * 0.5, vH * 0.5, ribT, topExt - 5.0, DwgLayers.Plate);
                if (botExt > 15.0) AddModelRect(sheet, tf, -ribT * 0.5, epBot + 5.0, ribT, botExt - 5.0, DwgLayers.Plate);
            }

            // 中心线
            AddModelLine(sheet, tf, 0.0, epBot - 20.0, 0.0, epBot + epH + 20.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, -epW * 0.5 - 20.0, 0.0, epW * 0.5 + 20.0, 0.0, DwgLayers.Axis);

            // 端板螺栓孔矩阵
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            var boltYs = ComputeEndPlateBoltRowY(input, vH, epBot, epBot + epH);
            double gauge = Clamp(SafePos(input.BoltGaugeMm, epW * 0.52, 70.0), beamTw + 45.0, Math.Max(beamTw + 50.0, epW - 50.0));
            foreach (double by in boltYs)
            {
                DrawModelBoltFaceView(sheet, tf, -gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, gauge * 0.5, by, boltCatalog.HoleDiameterMm * 0.5);
            }

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-epW * 0.5), tf.ToY(epBot + epH), tf.ToX(epW * 0.5), tf.ToY(epBot + epH),
                tf.ToY(epBot + epH) + 6.5, false, epW, FormatNum(epW), 1.9);
            AddLinearDim(sheet, tf.ToX(-gauge * 0.5), tf.ToY(epBot), tf.ToX(gauge * 0.5), tf.ToY(epBot),
                tf.ToY(epBot) - 6.5, false, gauge, "g=" + FormatNum(gauge), 1.9);
        }

        /// <summary>3.4 悬臂牛腿/托座节点 A-A 剖面图</summary>
        private static void DrawSectionCantileverCorbel(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colB = SafePos(input.MainSection.B, 300.0, 120.0);
            double colTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
            double rootH = SafePos(input.CorbelRootDepthMm, 500.0, 180.0);
            double tipH = Clamp(SafePos(input.CorbelTipDepthMm, rootH * 0.56, 120.0), 100.0, rootH);
            double cB = SafePos(input.SecondarySection.B, 220.0, 100.0);
            double cTw = SafePos(input.SecondarySection.Tw, 10.0, 6.0);
            double cTf = SafePos(input.SecondarySection.Tf, 14.0, 8.0);
            double padT = Math.Max(14.0, Math.Min(30.0, SafePos(input.PlateThicknessMm, 20.0, 12.0)));

            double bgHalfH = rootH * 0.5 + 85.0;
            // 柱翼缘投影（虚线）
            AddModelRect(sheet, tf, -colB * 0.5, -bgHalfH, colB, bgHalfH * 2.0, DwgLayers.Hidden);
            AddModelLine(sheet, tf, -colTw * 0.5, -bgHalfH, -colTw * 0.5, bgHalfH, DwgLayers.Hidden);
            AddModelLine(sheet, tf, colTw * 0.5, -bgHalfH, colTw * 0.5, bgHalfH, DwgLayers.Hidden);

            // 牛腿根部工字形截面
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, rootH, cB, cTw, cTf, DwgLayers.Outline);

            // 端部高度投影虚线
            double tipBotY = rootH * 0.5 - tipH;
            AddModelLine(sheet, tf, -cB * 0.5, tipBotY, cB * 0.5, tipBotY, DwgLayers.Hidden);

            // 双侧竖向加劲肋投影
            if (input.HasEndPlateStiffener)
            {
                AddModelRect(sheet, tf, -cB * 0.5 + 10.0, tipBotY + cTf, cB * 0.5 - cTw * 0.5 - 10.0, tipH - 2.0 * cTf, DwgLayers.Plate);
                AddModelRect(sheet, tf, cTw * 0.5, tipBotY + cTf, cB * 0.5 - cTw * 0.5 - 10.0, tipH - 2.0 * cTf, DwgLayers.Plate);
            }

            // 顶部垫板
            AddModelRect(sheet, tf, -cB * 0.5, rootH * 0.5, cB, padT, DwgLayers.Plate);

            // 顶面安装螺栓（双列侧视）
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            double bOff = Math.Min(cB * 0.34, Math.Max(cTw + 32.0, 55.0));
            DrawModelVerticalBoltSideView(sheet, tf, -bOff, rootH * 0.5 - cTf, rootH * 0.5 + padT, boltCatalog);
            DrawModelVerticalBoltSideView(sheet, tf, bOff, rootH * 0.5 - cTf, rootH * 0.5 + padT, boltCatalog);

            // 中心线
            AddModelLine(sheet, tf, 0.0, -bgHalfH - 18.0, 0.0, bgHalfH + 18.0, DwgLayers.Axis);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-colB * 0.5), tf.ToY(bgHalfH), tf.ToX(colB * 0.5), tf.ToY(bgHalfH),
                tf.ToY(bgHalfH) + 6.0, false, colB, FormatNum(colB), 1.9);
            AddLinearDim(sheet, tf.ToX(-cB * 0.5), tf.ToY(-rootH * 0.5), tf.ToX(cB * 0.5), tf.ToY(-rootH * 0.5),
                tf.ToY(-rootH * 0.5) - 6.5, false, cB, FormatNum(cB), 1.9);
        }

        /// <summary>3.5 圆管/方管相贯管节点 A-A 剖面图（主管横断面+支管投影）</summary>
        private static void DrawSectionTubularKTJoint(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double chordH = SafePos(input.MainSection.H, 273.0, 100.0);
            double chordB = input.IsRectangularTubularJoint ? SafePos(input.MainSection.B, chordH, 80.0) : chordH;
            double chordT = Clamp(SafePos(input.MainSection.Tw, 10.0, 4.0), 4.0, Math.Min(chordH, chordB) * 0.2);
            double braceH = Clamp(SafePos(input.SecondarySection.H, chordH * 0.55, 60.0), 50.0, chordH * 0.95);
            double braceB = input.IsRectangularTubularJoint ? Clamp(SafePos(input.SecondarySection.B, braceH, 50.0), 40.0, chordB * 0.95) : braceH;
            double braceT = Clamp(SafePos(input.SecondarySection.Tw, 8.0, 3.0), 3.0, braceB * 0.22);

            double yShift = -braceH * 0.45;
            double braceTop = yShift + chordH * 0.5 + Math.Max(180.0, braceH * 1.15);

            if (input.IsRectangularTubularJoint)
            {
                // 方/矩形管主管横断面
                AddModelRect(sheet, tf, -chordB * 0.5, yShift - chordH * 0.5, chordB, chordH, DwgLayers.Outline);
                AddModelRect(sheet, tf, -chordB * 0.5 + chordT, yShift - chordH * 0.5 + chordT,
                    chordB - 2.0 * chordT, chordH - 2.0 * chordT, DwgLayers.Hidden);
            }
            else
            {
                // 圆管主管横断面（外径实线圆 + 内壁虚线圆）
                double px = tf.ToX(0.0);
                double py = tf.ToY(yShift);
                sheet.Circles.Add(new DwgCircle2D(px, py, Math.Max(2.0, tf.ToLen(chordH * 0.5)), DwgLayers.Outline));
                sheet.Circles.Add(new DwgCircle2D(px, py, Math.Max(1.2, tf.ToLen(chordH * 0.5 - chordT)), DwgLayers.Hidden));
            }

            // 支管立面投影
            double bBaseY = yShift + chordH * 0.5;
            AddModelLine(sheet, tf, -braceB * 0.5, bBaseY, -braceB * 0.5, braceTop, DwgLayers.Outline);
            AddModelLine(sheet, tf, braceB * 0.5, bBaseY, braceB * 0.5, braceTop, DwgLayers.Outline);
            AddModelLine(sheet, tf, -braceB * 0.5 + braceT, bBaseY, -braceB * 0.5 + braceT, braceTop, DwgLayers.Hidden);
            AddModelLine(sheet, tf, braceB * 0.5 - braceT, bBaseY, braceB * 0.5 - braceT, braceTop, DwgLayers.Hidden);
            DrawModelBreakLineHorizontal(sheet, tf, -braceB * 0.5 - 12.0, braceB * 0.5 + 12.0, braceTop);

            // 中心线
            AddModelLine(sheet, tf, 0.0, yShift - chordH * 0.5 - 22.0, 0.0, braceTop + 22.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, -chordB * 0.5 - 22.0, yShift, chordB * 0.5 + 22.0, yShift, DwgLayers.Axis);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-chordB * 0.5), tf.ToY(yShift - chordH * 0.5), tf.ToX(chordB * 0.5), tf.ToY(yShift - chordH * 0.5),
                tf.ToY(yShift - chordH * 0.5) - 7.0, false, chordB,
                (input.IsRectangularTubularJoint ? "B=" : "Ø") + FormatNum(chordB), 1.9);
            AddLinearDim(sheet, tf.ToX(-braceB * 0.5), tf.ToY(braceTop), tf.ToX(braceB * 0.5), tf.ToY(braceTop),
                tf.ToY(braceTop) + 6.0, false, braceB,
                (input.IsRectangularTubularJoint ? "b1=" : "Ø") + FormatNum(braceB), 1.9);
        }

        /// <summary>3.6 埋入式柱脚 A-A 水平平面图（基础、底板、钢柱、栓钉与定位锚栓）</summary>
        private static void DrawSectionColumnBaseEmbedded(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 350.0, 140.0);
            double colB = SafePos(input.MainSection.B, 300.0, 120.0);
            double colTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
            double colTf = SafePos(input.MainSection.Tf, 16.0, 8.0);

            double bpW = Math.Max(SafePos(input.PlateWidthMm, colH + 160.0, colH + 100.0), colH + 80.0);
            double bpL = Math.Max(SafePos(input.PlateHeightMm, colB + 160.0, colB + 100.0), colB + 80.0);
            double fdW = Math.Max(SafePos(input.FoundationWidthMm, bpW + 320.0, bpW + 200.0), bpW + 160.0);
            double fdL = Math.Max(SafePos(input.FoundationLengthMm, bpL + 320.0, bpL + 200.0), bpL + 160.0);

            // 混凝土基础平面外轮廓与配筋虚线
            AddModelRect(sheet, tf, -fdW * 0.5, -fdL * 0.5, fdW, fdL, DwgLayers.Outline);
            double rebarOff = Math.Min(50.0, (fdW - bpW) * 0.25);
            AddModelRect(sheet, tf, -fdW * 0.5 + rebarOff, -fdL * 0.5 + rebarOff, fdW - 2.0 * rebarOff, fdL - 2.0 * rebarOff, DwgLayers.Hidden);

            // 柱底板
            AddModelRect(sheet, tf, -bpW * 0.5, -bpL * 0.5, bpW, bpL, DwgLayers.Plate);

            // 钢柱 H 型断面（水平放置，H 沿 X 轴与主立面一致）
            DrawModelHSectionOutlineRotated90(sheet, tf, 0.0, 0.0, colH, colB, colTw, colTf, DwgLayers.Outline);

            // 栓钉平面投影（沿左右翼缘外侧各 2 排）
            double studLen = Math.Min(90.0, (fdW - colH) * 0.22);
            foreach (double sy in new[] { -colB * 0.28, colB * 0.28 })
            {
                AddModelLine(sheet, tf, -colH * 0.5, sy, -colH * 0.5 - studLen, sy, DwgLayers.Bolt);
                AddModelLine(sheet, tf, colH * 0.5, sy, colH * 0.5 + studLen, sy, DwgLayers.Bolt);
            }

            // 定位锚栓孔（四角布置）
            var anchorCatalog = BoltCatalogService.GetByDiameter(Math.Max(16, input.AnchorBoltDiameterMm), true);
            double ax = Math.Min(bpW * 0.5 - 35.0, colH * 0.5 + (bpW - colH) * 0.28);
            double ay = Math.Min(bpL * 0.5 - 35.0, colB * 0.5 + (bpL - colB) * 0.28);
            foreach (double sx in new[] { -1.0, 1.0 })
            {
                foreach (double sy in new[] { -1.0, 1.0 })
                {
                    DrawModelBoltFaceView(sheet, tf, sx * ax, sy * ay, anchorCatalog.HoleDiameterMm * 0.5);
                }
            }

            // 十字中心线
            AddModelLine(sheet, tf, -fdW * 0.5 - 25.0, 0.0, fdW * 0.5 + 25.0, 0.0, DwgLayers.Axis);
            AddModelLine(sheet, tf, 0.0, -fdL * 0.5 - 25.0, 0.0, fdL * 0.5 + 25.0, DwgLayers.Axis);

            // 尺寸标注
            AddLinearDim(sheet, tf.ToX(-fdW * 0.5), tf.ToY(fdL * 0.5), tf.ToX(fdW * 0.5), tf.ToY(fdL * 0.5),
                tf.ToY(fdL * 0.5) + 6.5, false, fdW, FormatNum(fdW), 1.9);
            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(-fdL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(-fdL * 0.5),
                tf.ToY(-fdL * 0.5) - 6.5, false, bpW, FormatNum(bpW), 1.9);
            AddLinearDim(sheet, tf.ToX(fdW * 0.5), tf.ToY(-fdL * 0.5), tf.ToX(fdW * 0.5), tf.ToY(fdL * 0.5),
                tf.ToX(fdW * 0.5) + 6.5, true, fdL, FormatNum(fdL), 1.9);
        }

        // =========================================================================
        // 4. 主要钢板零件下料加工图（根据 calcResult.PlateParts 绘制外形、孔位与尺寸）
        // =========================================================================

        // =========================================================================
        // 2.7~2.14 新增 20 类节点主立面大样图与 A-A 剖面/平面图
        // =========================================================================

        private static void DrawElevationBeamColumnMomentVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 300.0, 140.0);
            double colTf = SafePos(input.MainSection.Tf, 15.0, 6.0);
            double beamH = SafePos(input.SecondarySection.H, 400.0, 160.0);
            double beamTf = SafePos(input.SecondarySection.Tf, 13.0, 6.0);
            double plateT = SafePos(input.PlateThicknessMm, 20.0, 10.0);
            double colHalf = Math.Max(beamH * 0.5 + 160.0, 360.0);
            double beamLen = Math.Max(460.0, beamH * 1.15);
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            // 钢柱立面（X: -colH ~ 0）
            AddModelRect(sheet, tf, -colH, -colHalf, colH, colHalf * 2.0, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH + colTf, -colHalf, -colH + colTf, colHalf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colTf, -colHalf, -colTf, colHalf, DwgLayers.Outline);
            DrawModelBreakLineHorizontal(sheet, tf, -colH - 18.0, 18.0, colHalf);
            DrawModelBreakLineHorizontal(sheet, tf, -colH - 18.0, 18.0, -colHalf);

            // 柱内加劲肋
            AddModelRect(sheet, tf, -colH + colTf, beamH * 0.5 - beamTf, colH - 2.0 * colTf, beamTf, DwgLayers.Plate);
            AddModelRect(sheet, tf, -colH + colTf, -beamH * 0.5, colH - 2.0 * colTf, beamTf, DwgLayers.Plate);

            double beamStart = input.ConnectionType == ConnectionType.BeamColumnFlushEndPlate ? plateT : 10.0;
            // 钢梁立面
            AddModelRect(sheet, tf, beamStart, -beamH * 0.5, beamLen, beamH, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamStart, beamH * 0.5 - beamTf, beamStart + beamLen, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, beamStart, -beamH * 0.5 + beamTf, beamStart + beamLen, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH - 35.0, 0.0, beamStart + beamLen + 35.0, 0.0, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, beamStart + beamLen, -beamH * 0.5 - 16.0, beamH * 0.5 + 16.0);

            int rows = Math.Max(2, input.BoltRows);
            double pitch = SafePos(input.BoltPitchMm, 75.0, 50.0);

            if (input.ConnectionType == ConnectionType.BeamColumnFlushEndPlate)
            {
                // 平齐端板
                AddModelRect(sheet, tf, 0.0, -beamH * 0.5, plateT, beamH, DwgLayers.Plate);
                double yTop = Math.Min(beamH * 0.5 - beamTf - 40.0, (rows - 1) * pitch * 0.5);
                for (int r = 0; r < rows; r++)
                {
                    double y = rows == 1 ? 0.0 : yTop - r * (2.0 * yTop / (rows - 1));
                    DrawModelHorizontalBoltSideView(sheet, tf, -colTf, plateT, y, bolt);
                }
            }
            else if (input.ConnectionType == ConnectionType.BeamColumnFlangePlateMoment)
            {
                // 上下翼缘盖板 + 腹板剪切板
                double fpLen = Math.Max(240.0, Math.Max(2, input.BoltColumns) * pitch + 90.0);
                AddModelRect(sheet, tf, 0.0, beamH * 0.5, fpLen, plateT, DwgLayers.Plate);
                AddModelRect(sheet, tf, 0.0, -beamH * 0.5 - plateT, fpLen, plateT, DwgLayers.Plate);
                int cols = Math.Max(2, input.BoltColumns);
                for (int c = 0; c < cols; c++)
                {
                    double bx = 55.0 + c * pitch;
                    DrawModelVerticalBoltSideView(sheet, tf, bx, beamH * 0.5 - beamTf, beamH * 0.5 + plateT, bolt);
                    DrawModelVerticalBoltSideView(sheet, tf, bx, -beamH * 0.5 - plateT, -beamH * 0.5 + beamTf, bolt);
                }
                double spH = Math.Max(140.0, beamH - 2.0 * beamTf - 30.0);
                AddModelRect(sheet, tf, 0.0, -spH * 0.5, 110.0, spH, DwgLayers.Plate);
                for (int r = 0; r < Math.Min(4, rows); r++)
                {
                    double y = spH * 0.5 - 35.0 - r * Math.Max(40.0, (spH - 70.0) / Math.Max(1, Math.Min(4, rows) - 1));
                    DrawModelBoltFaceView(sheet, tf, 65.0, y, bolt.HoleDiameterMm * 0.5);
                }
            }
            else
            {
                // RBS 狗骨式削弱区标注与削弱线
                double rbsA = Math.Max(100.0, input.SecondarySection.B * 0.65);
                double rbsB = Math.Max(220.0, beamH * 0.75);
                AddModelRect(sheet, tf, beamStart + rbsA, beamH * 0.5 - beamTf, rbsB, beamTf, DwgLayers.Hidden);
                AddModelRect(sheet, tf, beamStart + rbsA, -beamH * 0.5, rbsB, beamTf, DwgLayers.Hidden);
                AddModelLine(sheet, tf, beamStart + rbsA + rbsB * 0.5, -beamH * 0.5 - 35.0, beamStart + rbsA + rbsB * 0.5, beamH * 0.5 + 35.0, DwgLayers.Axis);
                sheet.Texts.Add(new DwgText2D(tf.ToX(beamStart + rbsA + rbsB * 0.5), tf.ToY(beamH * 0.5 + 48.0), "RBS削弱区", 2.2, DwgLayers.Text, 1, 0));
                double spH = Math.Max(140.0, beamH - 2.0 * beamTf - 30.0);
                AddModelRect(sheet, tf, 0.0, -spH * 0.5, 100.0, spH, DwgLayers.Plate);
                for (int r = 0; r < Math.Min(4, rows); r++)
                {
                    double y = spH * 0.5 - 35.0 - r * Math.Max(40.0, (spH - 70.0) / Math.Max(1, Math.Min(4, rows) - 1));
                    DrawModelBoltFaceView(sheet, tf, 55.0, y, bolt.HoleDiameterMm * 0.5);
                }
            }

            AddLinearDim(sheet, tf.ToX(beamStart), tf.ToY(-beamH * 0.5), tf.ToX(beamStart), tf.ToY(beamH * 0.5), tf.ToX(beamStart + beamLen) + 6.0, true, beamH, FormatNum(beamH));
            AddLinearDim(sheet, tf.ToX(-colH), tf.ToY(colHalf), tf.ToX(0.0), tf.ToY(colHalf), tf.ToY(colHalf) + 6.0, false, colH, FormatNum(colH));
            DrawSectionCutMark(sheet, tf, beamStart + 70.0, beamH * 0.5 + 55.0, -beamH * 0.5 - 55.0, "A", -1);
        }

        private static void DrawSectionBeamColumnMomentVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colB = SafePos(input.MainSection.B, 300.0, 120.0);
            double beamH = SafePos(input.SecondarySection.H, 400.0, 160.0);
            double beamB = SafePos(input.SecondarySection.B, 200.0, 100.0);
            double beamTw = SafePos(input.SecondarySection.Tw, 8.0, 5.0);
            double beamTf = SafePos(input.SecondarySection.Tf, 13.0, 6.0);
            double plateW = Math.Max(beamB + 20.0, SafePos(input.PlateWidthMm, beamB + 20.0, 100.0));
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            AddModelRect(sheet, tf, -colB * 0.5, -beamH * 0.5 - 80.0, colB, beamH + 160.0, DwgLayers.Hidden);
            AddModelRect(sheet, tf, -plateW * 0.5, -beamH * 0.5, plateW, beamH, DwgLayers.Plate);
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);

            int rows = Math.Max(2, input.BoltRows);
            double gauge = Math.Min(plateW - 60.0, Math.Max(90.0, beamB * 0.55));
            double ySpan = Math.Max(80.0, beamH - 2.0 * beamTf - 70.0);
            for (int r = 0; r < rows; r++)
            {
                double y = rows == 1 ? 0.0 : ySpan * 0.5 - r * (ySpan / (rows - 1));
                DrawModelBoltFaceView(sheet, tf, -gauge * 0.5, y, bolt.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, gauge * 0.5, y, bolt.HoleDiameterMm * 0.5);
            }

            AddLinearDim(sheet, tf.ToX(-plateW * 0.5), tf.ToY(-beamH * 0.5), tf.ToX(plateW * 0.5), tf.ToY(-beamH * 0.5), tf.ToY(-beamH * 0.5) - 7.0, false, plateW, FormatNum(plateW));
            AddLinearDim(sheet, tf.ToX(plateW * 0.5), tf.ToY(-beamH * 0.5), tf.ToX(plateW * 0.5), tf.ToY(beamH * 0.5), tf.ToX(plateW * 0.5) + 7.0, true, beamH, FormatNum(beamH));
        }

        private static void DrawElevationColumnBaseVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 300.0, 140.0);
            double colTf = SafePos(input.MainSection.Tf, 15.0, 6.0);
            double bpW = Math.Max(colH + 160.0, SafePos(input.PlateWidthMm, colH + 180.0, 260.0));
            double bpT = SafePos(input.PlateThicknessMm, 24.0, 12.0);
            double fdW = bpW + 220.0;
            double fdH = 340.0;
            double colTop = 380.0;
            var anchor = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);

            // 混凝土基础
            AddModelRect(sheet, tf, -fdW * 0.5, -fdH, fdW, fdH, DwgLayers.Hidden);
            AddModelLine(sheet, tf, -fdW * 0.5 - 30.0, 0.0, fdW * 0.5 + 30.0, 0.0, DwgLayers.Axis);

            // 底板与钢柱
            double plateY = input.ConnectionType == ConnectionType.ColumnBaseSocket ? -240.0 : 20.0;
            if (input.ConnectionType == ConnectionType.ColumnBaseEncased)
            {
                // 外包钢筋混凝土短柱
                double encW = colH + 240.0;
                double encH = Math.Min(colTop - 60.0, Math.Max(220.0, colH * 0.8));
                AddModelRect(sheet, tf, -encW * 0.5, 0.0, encW, encH, DwgLayers.Hidden);
            }
            else if (input.ConnectionType == ConnectionType.ColumnBaseSocket)
            {
                // 杯口基础壁
                double cupInner = colH + 120.0;
                AddModelRect(sheet, tf, -cupInner * 0.5, -240.0, cupInner, 240.0, DwgLayers.Hidden);
            }

            AddModelRect(sheet, tf, -bpW * 0.5, plateY, bpW, bpT, DwgLayers.Plate);
            AddModelRect(sheet, tf, -colH * 0.5, plateY + bpT, colH, colTop - plateY - bpT, DwgLayers.Outline);
            AddModelLine(sheet, tf, -colH * 0.5 + colTf, plateY + bpT, -colH * 0.5 + colTf, colTop, DwgLayers.Outline);
            AddModelLine(sheet, tf, colH * 0.5 - colTf, plateY + bpT, colH * 0.5 - colTf, colTop, DwgLayers.Outline);
            DrawModelBreakLineHorizontal(sheet, tf, -colH * 0.5 - 20.0, colH * 0.5 + 20.0, colTop);

            // 锚栓
            double anchorX = input.ConnectionType == ConnectionType.ColumnBasePinned
                ? Math.Max(45.0, colH * 0.25)
                : Math.Max(colH * 0.5 + 45.0, bpW * 0.5 - 50.0);
            DrawModelVerticalBoltSideView(sheet, tf, -anchorX, -220.0, plateY + bpT + 30.0, anchor);
            DrawModelVerticalBoltSideView(sheet, tf, anchorX, -220.0, plateY + bpT + 30.0, anchor);

            if (input.ConnectionType == ConnectionType.ColumnBaseShearKey)
            {
                // 底板下抗剪键短型钢
                double skW = Math.Max(100.0, colH * 0.4);
                double skH = 160.0;
                AddModelRect(sheet, tf, -skW * 0.5, plateY - skH, skW, skH, DwgLayers.Plate);
                sheet.Texts.Add(new DwgText2D(tf.ToX(skW * 0.5 + 30.0), tf.ToY(plateY - skH * 0.5), "抗剪键", 2.2, DwgLayers.Text, 0, 2));
            }

            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(plateY + bpT), tf.ToX(bpW * 0.5), tf.ToY(plateY + bpT), tf.ToY(colTop) + 6.0, false, bpW, FormatNum(bpW));
            AddLinearDim(sheet, tf.ToX(fdW * 0.5), tf.ToY(-fdH), tf.ToX(fdW * 0.5), tf.ToY(0.0), tf.ToX(fdW * 0.5) + 6.0, true, fdH, FormatNum(fdH));
        }

        private static void DrawSectionColumnBaseVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 300.0, 140.0);
            double colB = SafePos(input.MainSection.B, 300.0, 140.0);
            double colTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
            double colTf = SafePos(input.MainSection.Tf, 15.0, 6.0);
            double bpW = Math.Max(colB + 140.0, SafePos(input.PlateWidthMm, colB + 160.0, 240.0));
            double bpL = Math.Max(colH + 140.0, SafePos(input.PlateHeightMm, colH + 160.0, 240.0));
            var anchor = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);

            AddModelRect(sheet, tf, -bpW * 0.5, -bpL * 0.5, bpW, bpL, DwgLayers.Plate);
            DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, colH, colB, colTw, colTf, DwgLayers.Outline);

            double ax = bpW * 0.5 - 50.0;
            double ay = bpL * 0.5 - 50.0;
            DrawModelBoltFaceView(sheet, tf, -ax, -ay, anchor.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, ax, -ay, anchor.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, -ax, ay, anchor.HoleDiameterMm * 0.5);
            DrawModelBoltFaceView(sheet, tf, ax, ay, anchor.HoleDiameterMm * 0.5);

            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToY(-bpL * 0.5) - 6.5, false, bpW, FormatNum(bpW));
            AddLinearDim(sheet, tf.ToX(bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(bpL * 0.5), tf.ToX(bpW * 0.5) + 6.5, true, bpL, FormatNum(bpL));
        }

        private static void DrawElevationBeamSpliceVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = SafePos(input.SecondarySection.H, 400.0, 160.0);
            double beamTf = SafePos(input.SecondarySection.Tf, 13.0, 6.0);
            double plateT = SafePos(input.PlateThicknessMm, 20.0, 10.0);
            double halfLen = 420.0;
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            // 左右钢梁
            AddModelRect(sheet, tf, -halfLen, -beamH * 0.5, halfLen - plateT, beamH, DwgLayers.Outline);
            AddModelRect(sheet, tf, plateT, -beamH * 0.5, halfLen - plateT, beamH, DwgLayers.Outline);
            AddModelLine(sheet, tf, -halfLen, beamH * 0.5 - beamTf, halfLen, beamH * 0.5 - beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -halfLen, -beamH * 0.5 + beamTf, halfLen, -beamH * 0.5 + beamTf, DwgLayers.Outline);
            AddModelLine(sheet, tf, -halfLen - 25.0, 0.0, halfLen + 25.0, 0.0, DwgLayers.Axis);
            DrawModelBreakLineVertical(sheet, tf, -halfLen, -beamH * 0.5 - 15.0, beamH * 0.5 + 15.0);
            DrawModelBreakLineVertical(sheet, tf, halfLen, -beamH * 0.5 - 15.0, beamH * 0.5 + 15.0);

            if (input.ConnectionType == ConnectionType.BeamSpliceEndPlate)
            {
                double epH = beamH + 140.0;
                AddModelRect(sheet, tf, -plateT, -epH * 0.5, plateT, epH, DwgLayers.Plate);
                AddModelRect(sheet, tf, 0.0, -epH * 0.5, plateT, epH, DwgLayers.Plate);
                int rows = Math.Max(4, input.BoltRows);
                double ySpan = epH - 90.0;
                for (int r = 0; r < rows; r++)
                {
                    double y = ySpan * 0.5 - r * (ySpan / Math.Max(1, rows - 1));
                    DrawModelHorizontalBoltSideView(sheet, tf, -plateT, plateT, y, bolt);
                }
            }
            else
            {
                double fpLen = 460.0;
                AddModelRect(sheet, tf, -fpLen * 0.5, beamH * 0.5, fpLen, plateT, DwgLayers.Plate);
                AddModelRect(sheet, tf, -fpLen * 0.5, -beamH * 0.5 - plateT, fpLen, plateT, DwgLayers.Plate);
                double wpH = Math.Max(140.0, beamH - 2.0 * beamTf - 30.0);
                AddModelRect(sheet, tf, -140.0, -wpH * 0.5, 280.0, wpH, DwgLayers.Plate);
                foreach (double bx in new[] { -160.0, -90.0, 90.0, 160.0 })
                {
                    DrawModelVerticalBoltSideView(sheet, tf, bx, beamH * 0.5 - beamTf, beamH * 0.5 + plateT, bolt);
                    DrawModelVerticalBoltSideView(sheet, tf, bx, -beamH * 0.5 - plateT, -beamH * 0.5 + beamTf, bolt);
                }
            }

            AddLinearDim(sheet, tf.ToX(halfLen), tf.ToY(-beamH * 0.5), tf.ToX(halfLen), tf.ToY(beamH * 0.5), tf.ToX(halfLen) + 6.5, true, beamH, FormatNum(beamH));
            DrawSectionCutMark(sheet, tf, 0.0, beamH * 0.5 + 85.0, -beamH * 0.5 - 85.0, "A", 1);
        }

        private static void DrawSectionBeamSpliceVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            DrawSectionBeamColumnMomentVariant(sheet, input, tf);
        }

        private static void DrawElevationBraceVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double colH = SafePos(input.MainSection.H, 300.0, 140.0);
            double gusW = SafePos(input.PlateWidthMm, 420.0, 220.0);
            double gusH = SafePos(input.PlateHeightMm, 420.0, 220.0);
            double angleRad = Clamp(SafeVal(input.IntersectionAngleDeg, 45.0), 25.0, 70.0) * Math.PI / 180.0;
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            // 主柱与横梁边界
            AddModelRect(sheet, tf, -colH, -220.0, colH, gusH + 340.0, DwgLayers.Outline);
            AddModelRect(sheet, tf, 0.0, -220.0, gusW + 220.0, 220.0, DwgLayers.Outline);

            // 切角节点板
            var gusPts = new[]
            {
                new Point2D(0.0, 0.0),
                new Point2D(gusW, 0.0),
                new Point2D(gusW, gusH * 0.45),
                new Point2D(gusW * 0.45, gusH),
                new Point2D(0.0, gusH)
            };
            AddModelPolygon(sheet, tf, gusPts, true, DwgLayers.Plate);

            // 斜向支撑轴线与轮廓
            double cx = gusW * 0.42;
            double cy = gusH * 0.42;
            double dx = Math.Cos(angleRad);
            double dy = Math.Sin(angleRad);
            double nx = -dy;
            double ny = dx;
            double halfB = 70.0;
            double len = 460.0;
            AddModelLine(sheet, tf, cx - dx * 60.0, cy - dy * 60.0, cx + dx * (len + 40.0), cy + dy * (len + 40.0), DwgLayers.Axis);

            var bracePts = new[]
            {
                new Point2D(cx + nx * halfB, cy + ny * halfB),
                new Point2D(cx + dx * len + nx * halfB, cy + dy * len + ny * halfB),
                new Point2D(cx + dx * len - nx * halfB, cy + dy * len - ny * halfB),
                new Point2D(cx - nx * halfB, cy - ny * halfB)
            };
            AddModelPolygon(sheet, tf, bracePts, true, DwgLayers.Outline);

            if (input.ConnectionType == ConnectionType.BracePinConnection)
            {
                // 销轴大孔
                double pinR = Math.Max(30.0, input.BoltDiameterMm * 1.4);
                DrawModelBoltFaceView(sheet, tf, cx + dx * 40.0, cy + dy * 40.0, pinR);
            }
            else
            {
                // BRB 端板螺栓群
                for (int i = 0; i < 3; i++)
                {
                    double s = 40.0 + i * 75.0;
                    DrawModelBoltFaceView(sheet, tf, cx + dx * s + nx * 35.0, cy + dy * s + ny * 35.0, bolt.HoleDiameterMm * 0.5);
                    DrawModelBoltFaceView(sheet, tf, cx + dx * s - nx * 35.0, cy + dy * s - ny * 35.0, bolt.HoleDiameterMm * 0.5);
                }
            }

            AddLinearDim(sheet, tf.ToX(0.0), tf.ToY(0.0), tf.ToX(gusW), tf.ToY(0.0), tf.ToY(-220.0) - 6.0, false, gusW, FormatNum(gusW));
            AddLinearDim(sheet, tf.ToX(0.0), tf.ToY(0.0), tf.ToX(0.0), tf.ToY(gusH), tf.ToX(-colH) - 6.0, true, gusH, FormatNum(gusH));
        }

        private static void DrawSectionBraceVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double gusT = SafePos(input.PlateThicknessMm, 20.0, 10.0);
            double earT = Math.Max(12.0, gusT * 0.75);
            double h = 240.0;
            AddModelRect(sheet, tf, -gusT * 0.5, -h * 0.5, gusT, h, DwgLayers.Plate);
            AddModelRect(sheet, tf, -gusT * 0.5 - earT - 6.0, -h * 0.4, earT, h * 0.8, DwgLayers.Outline);
            AddModelRect(sheet, tf, gusT * 0.5 + 6.0, -h * 0.4, earT, h * 0.8, DwgLayers.Outline);
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            DrawModelHorizontalBoltSideView(sheet, tf, -gusT * 0.5 - earT - 6.0, gusT * 0.5 + earT + 6.0, 0.0, bolt);
            AddLinearDim(sheet, tf.ToX(-gusT * 0.5 - earT - 6.0), tf.ToY(h * 0.5), tf.ToX(gusT * 0.5 + earT + 6.0), tf.ToY(h * 0.5), tf.ToY(h * 0.5) + 6.5, false, gusT + 2.0 * earT + 12.0, FormatNum(gusT + 2.0 * earT + 12.0));
        }

        private static void DrawElevationPurlinVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double pH = SafePos(input.SecondarySection.H, 200.0, 100.0);
            double lapLen = Math.Max(320.0, SafePos(input.PlateWidthMm, 420.0, 200.0));
            var bolt = BoltCatalogService.GetByDiameter(Math.Min(16, input.BoltDiameterMm), false);

            if (input.ConnectionType == ConnectionType.PurlinCzLapConnection)
            {
                // 刚架斜梁顶面 + 檩托板 + 搭接 C/Z 檩条
                AddModelRect(sheet, tf, -120.0, -160.0, 240.0, 160.0, DwgLayers.Outline);
                AddModelRect(sheet, tf, -40.0, 0.0, 80.0, pH - 20.0, DwgLayers.Plate);
                AddModelRect(sheet, tf, -lapLen * 0.9, 0.0, lapLen * 1.4, pH, DwgLayers.Outline);
                AddModelRect(sheet, tf, -lapLen * 0.5, 6.0, lapLen * 1.4, pH - 12.0, DwgLayers.Hidden);
                foreach (double bx in new[] { -lapLen * 0.35, 0.0, lapLen * 0.35 })
                {
                    DrawModelBoltFaceView(sheet, tf, bx, pH * 0.3, bolt.HoleDiameterMm * 0.5);
                    DrawModelBoltFaceView(sheet, tf, bx, pH * 0.7, bolt.HoleDiameterMm * 0.5);
                }
                AddLinearDim(sheet, tf.ToX(-lapLen * 0.5), tf.ToY(pH), tf.ToX(lapLen * 0.5), tf.ToY(pH), tf.ToY(pH) + 6.5, false, lapLen, FormatNum(lapLen));
            }
            else
            {
                // 刚架梁 + 顶面檩条 + 斜向隅撑角钢
                double beamH = SafePos(input.MainSection.H, 400.0, 180.0);
                AddModelRect(sheet, tf, -160.0, -beamH * 0.5, 320.0, beamH, DwgLayers.Outline);
                AddModelRect(sheet, tf, 180.0, beamH * 0.5, 160.0, pH * 0.8, DwgLayers.Outline);
                AddModelLine(sheet, tf, 0.0, -beamH * 0.5 + 30.0, 240.0, beamH * 0.5 + 40.0, DwgLayers.Plate);
                AddModelLine(sheet, tf, 24.0, -beamH * 0.5 + 15.0, 264.0, beamH * 0.5 + 25.0, DwgLayers.Plate);
                DrawModelBoltFaceView(sheet, tf, 16.0, -beamH * 0.5 + 25.0, bolt.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, 248.0, beamH * 0.5 + 32.0, bolt.HoleDiameterMm * 0.5);
                AddLinearDim(sheet, tf.ToX(-160.0), tf.ToY(-beamH * 0.5), tf.ToX(-160.0), tf.ToY(beamH * 0.5), tf.ToX(-160.0) - 6.5, true, beamH, FormatNum(beamH));
            }
        }

        private static void DrawSectionPurlinVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double pH = SafePos(input.SecondarySection.H, 200.0, 100.0);
            double pB = SafePos(input.SecondarySection.B, 70.0, 40.0);
            var cPts = new[]
            {
                new Point2D(pB, pH * 0.5 - 20.0),
                new Point2D(pB, pH * 0.5),
                new Point2D(0.0, pH * 0.5),
                new Point2D(0.0, -pH * 0.5),
                new Point2D(pB, -pH * 0.5),
                new Point2D(pB, -pH * 0.5 + 20.0)
            };
            AddModelPolygon(sheet, tf, cPts, false, DwgLayers.Outline);
            AddModelRect(sheet, tf, -12.0, -pH * 0.45, 12.0, pH * 0.9, DwgLayers.Plate);
            AddLinearDim(sheet, tf.ToX(pB), tf.ToY(-pH * 0.5), tf.ToX(pB), tf.ToY(pH * 0.5), tf.ToX(pB) + 6.5, true, pH, FormatNum(pH));
        }

        private static void DrawElevationCraneVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double beamH = SafePos(input.MainSection.H, 600.0, 240.0);
            double beamB = SafePos(input.MainSection.B, 280.0, 140.0);
            double beamTw = SafePos(input.MainSection.Tw, 12.0, 6.0);
            double beamTf = SafePos(input.MainSection.Tf, 18.0, 8.0);
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            DrawModelHSectionOutline(sheet, tf, -120.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);
            if (input.ConnectionType == ConnectionType.CraneBrakePlateConnection)
            {
                // 水平制动板连接至辅助桁架/制动梁
                double bpW = SafePos(input.PlateWidthMm, 500.0, 260.0);
                double bpT = SafePos(input.PlateThicknessMm, 12.0, 8.0);
                AddModelRect(sheet, tf, -120.0 + beamB * 0.3, beamH * 0.5, bpW, bpT, DwgLayers.Plate);
                DrawModelVerticalBoltSideView(sheet, tf, -120.0 + beamB * 0.4, beamH * 0.5 - beamTf, beamH * 0.5 + bpT, bolt);
                DrawModelVerticalBoltSideView(sheet, tf, -120.0 + beamB * 0.3 + bpW - 45.0, beamH * 0.5 - 16.0, beamH * 0.5 + bpT, bolt);
                AddLinearDim(sheet, tf.ToX(-120.0 + beamB * 0.3), tf.ToY(beamH * 0.5 + bpT), tf.ToX(-120.0 + beamB * 0.3 + bpW), tf.ToY(beamH * 0.5 + bpT), tf.ToY(beamH * 0.5 + bpT) + 6.5, false, bpW, FormatNum(bpW));
            }
            else
            {
                // 轨道 + 压板 + 车挡示意
                AddModelRect(sheet, tf, -155.0, beamH * 0.5, 70.0, 110.0, DwgLayers.Plate);
                AddModelRect(sheet, tf, -230.0, beamH * 0.5, 75.0, 24.0, DwgLayers.Plate);
                AddModelRect(sheet, tf, -85.0, beamH * 0.5, 75.0, 24.0, DwgLayers.Plate);
                DrawModelVerticalBoltSideView(sheet, tf, -195.0, beamH * 0.5 - beamTf, beamH * 0.5 + 24.0, bolt);
                DrawModelVerticalBoltSideView(sheet, tf, -45.0, beamH * 0.5 - beamTf, beamH * 0.5 + 24.0, bolt);
                AddLinearDim(sheet, tf.ToX(-120.0 - beamB * 0.5), tf.ToY(-beamH * 0.5), tf.ToX(-120.0 + beamB * 0.5), tf.ToY(-beamH * 0.5), tf.ToY(-beamH * 0.5) - 6.5, false, beamB, FormatNum(beamB));
            }
        }

        private static void DrawSectionCraneVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double bpW = SafePos(input.PlateWidthMm, 360.0, 160.0);
            double bpL = SafePos(input.PlateHeightMm, 480.0, 200.0);
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
            AddModelRect(sheet, tf, -bpW * 0.5, -bpL * 0.5, bpW, bpL, DwgLayers.Plate);
            foreach (double y in new[] { -bpL * 0.32, 0.0, bpL * 0.32 })
            {
                DrawModelBoltFaceView(sheet, tf, -bpW * 0.32, y, bolt.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, bpW * 0.32, y, bolt.HoleDiameterMm * 0.5);
            }
            AddLinearDim(sheet, tf.ToX(-bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToX(bpW * 0.5), tf.ToY(-bpL * 0.5), tf.ToY(-bpL * 0.5) - 6.5, false, bpW, FormatNum(bpW));
        }

        private static void DrawElevationTubularAndFlangeVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double mainD = SafePos(input.MainSection.H, 219.0, 89.0);
            double secD = SafePos(input.SecondarySection.H, 140.0, 60.0);
            var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);

            if (input.ConnectionType == ConnectionType.TubularYXJointWelded)
            {
                double chordL = Math.Max(700.0, mainD * 3.2);
                AddModelRect(sheet, tf, -chordL * 0.5, -mainD * 0.5, chordL, mainD, DwgLayers.Outline);
                AddModelLine(sheet, tf, -chordL * 0.5 - 25.0, 0.0, chordL * 0.5 + 25.0, 0.0, DwgLayers.Axis);
                double rad = Clamp(SafeVal(input.IntersectionAngleDeg, 50.0), 30.0, 85.0) * Math.PI / 180.0;
                double dx = Math.Cos(rad);
                double dy = Math.Sin(rad);
                double nx = -dy;
                double ny = dx;
                double bLen = Math.Max(320.0, secD * 2.2);
                foreach (double sign in new[] { 1.0, -1.0 })
                {
                    var pts = new[]
                    {
                        new Point2D(nx * secD * 0.5, sign * (mainD * 0.5) + ny * secD * 0.5),
                        new Point2D(dx * bLen + nx * secD * 0.5, sign * (mainD * 0.5 + dy * bLen) + ny * secD * 0.5),
                        new Point2D(dx * bLen - nx * secD * 0.5, sign * (mainD * 0.5 + dy * bLen) - ny * secD * 0.5),
                        new Point2D(-nx * secD * 0.5, sign * (mainD * 0.5) - ny * secD * 0.5)
                    };
                    AddModelPolygon(sheet, tf, pts, true, DwgLayers.Plate);
                }
                AddLinearDim(sheet, tf.ToX(-chordL * 0.5), tf.ToY(-mainD * 0.5), tf.ToX(-chordL * 0.5), tf.ToY(mainD * 0.5), tf.ToX(-chordL * 0.5) - 6.5, true, mainD, "Ø" + FormatNum(mainD));
            }
            else if (input.ConnectionType == ConnectionType.SpaceGridSphereNode)
            {
                double sphereD = Math.Max(160.0, SafePos(input.PlateWidthMm, 260.0, 120.0));
                sheet.Circles.Add(new DwgCircle2D(tf.ToX(0.0), tf.ToY(0.0), tf.ToLen(sphereD * 0.5), DwgLayers.Plate));
                AddModelLine(sheet, tf, -sphereD * 1.4, 0.0, sphereD * 1.4, 0.0, DwgLayers.Axis);
                AddModelLine(sheet, tf, 0.0, -sphereD * 1.1, 0.0, sphereD * 1.1, DwgLayers.Axis);
                foreach (double deg in new[] { 0.0, 45.0, 135.0, 180.0, 225.0, 315.0 })
                {
                    double r = deg * Math.PI / 180.0;
                    double x1 = Math.Cos(r) * sphereD * 0.5;
                    double y1 = Math.Sin(r) * sphereD * 0.5;
                    double x2 = Math.Cos(r) * (sphereD * 0.5 + 180.0);
                    double y2 = Math.Sin(r) * (sphereD * 0.5 + 180.0);
                    AddModelLine(sheet, tf, x1, y1, x2, y2, DwgLayers.Outline);
                }
                AddLinearDim(sheet, tf.ToX(-sphereD * 0.5), tf.ToY(0.0), tf.ToX(sphereD * 0.5), tf.ToY(0.0), tf.ToY(-sphereD * 0.5) - 7.0, false, sphereD, "SØ" + FormatNum(sphereD));
            }
            else
            {
                // 圆管法兰螺栓节点立面
                double flgD = Math.Max(mainD + 140.0, SafePos(input.PlateWidthMm, mainD + 160.0, 240.0));
                double flgT = SafePos(input.PlateThicknessMm, 22.0, 12.0);
                double pLen = 280.0;
                AddModelRect(sheet, tf, -pLen - flgT, -mainD * 0.5, pLen, mainD, DwgLayers.Outline);
                AddModelRect(sheet, tf, flgT, -mainD * 0.5, pLen, mainD, DwgLayers.Outline);
                AddModelRect(sheet, tf, -flgT, -flgD * 0.5, flgT, flgD, DwgLayers.Plate);
                AddModelRect(sheet, tf, 0.0, -flgD * 0.5, flgT, flgD, DwgLayers.Plate);
                AddModelLine(sheet, tf, -pLen - flgT - 25.0, 0.0, pLen + flgT + 25.0, 0.0, DwgLayers.Axis);
                double bY = (mainD * 0.5 + flgD * 0.5) * 0.5;
                DrawModelHorizontalBoltSideView(sheet, tf, -flgT, flgT, bY, bolt);
                DrawModelHorizontalBoltSideView(sheet, tf, -flgT, flgT, -bY, bolt);
                AddLinearDim(sheet, tf.ToX(flgT), tf.ToY(-flgD * 0.5), tf.ToX(flgT), tf.ToY(flgD * 0.5), tf.ToX(pLen + flgT) + 6.5, true, flgD, "Ø" + FormatNum(flgD));
            }
        }

        private static void DrawSectionTubularAndFlangeVariant(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            double mainD = SafePos(input.MainSection.H, 219.0, 89.0);
            if (input.ConnectionType == ConnectionType.PipeFlangeBolted)
            {
                double flgD = Math.Max(mainD + 140.0, SafePos(input.PlateWidthMm, mainD + 160.0, 240.0));
                double pcd = (mainD + flgD) * 0.5;
                var bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, false);
                sheet.Circles.Add(new DwgCircle2D(tf.ToX(0.0), tf.ToY(0.0), tf.ToLen(flgD * 0.5), DwgLayers.Plate));
                sheet.Circles.Add(new DwgCircle2D(tf.ToX(0.0), tf.ToY(0.0), tf.ToLen(mainD * 0.5), DwgLayers.Outline));
                sheet.Circles.Add(new DwgCircle2D(tf.ToX(0.0), tf.ToY(0.0), tf.ToLen(pcd * 0.5), DwgLayers.Center));
                int nBolts = Math.Max(6, input.BoltRows * Math.Max(1, input.BoltColumns));
                for (int i = 0; i < nBolts; i++)
                {
                    double a = 2.0 * Math.PI * i / nBolts;
                    DrawModelBoltFaceView(sheet, tf, Math.Cos(a) * pcd * 0.5, Math.Sin(a) * pcd * 0.5, bolt.HoleDiameterMm * 0.5);
                }
                AddLinearDim(sheet, tf.ToX(-flgD * 0.5), tf.ToY(0.0), tf.ToX(flgD * 0.5), tf.ToY(0.0), tf.ToY(-flgD * 0.5) - 6.5, false, flgD, "Ø" + FormatNum(flgD));
            }
            else
            {
                double d = input.ConnectionType == ConnectionType.SpaceGridSphereNode ? Math.Max(160.0, SafePos(input.PlateWidthMm, 260.0, 120.0)) : mainD;
                sheet.Circles.Add(new DwgCircle2D(tf.ToX(0.0), tf.ToY(0.0), tf.ToLen(d * 0.5), DwgLayers.Outline));
                AddModelLine(sheet, tf, -d * 0.65, 0.0, d * 0.65, 0.0, DwgLayers.Axis);
                AddModelLine(sheet, tf, 0.0, -d * 0.65, 0.0, d * 0.65, DwgLayers.Axis);
                AddLinearDim(sheet, tf.ToX(-d * 0.5), tf.ToY(0.0), tf.ToX(d * 0.5), tf.ToY(0.0), tf.ToY(-d * 0.5) - 6.5, false, d, "Ø" + FormatNum(d));
            }
        }

        private static void DrawElevationStiffenerOrAnchor(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            if (input.ConnectionType == ConnectionType.WebStiffenerRibDetail)
            {
                double beamH = SafePos(input.MainSection.H, 500.0, 200.0);
                double beamTf = SafePos(input.MainSection.Tf, 16.0, 8.0);
                double ribT = SafePos(input.PlateThicknessMm, 12.0, 8.0);
                double span = 620.0;
                AddModelRect(sheet, tf, -span * 0.5, -beamH * 0.5, span, beamH, DwgLayers.Outline);
                AddModelLine(sheet, tf, -span * 0.5, beamH * 0.5 - beamTf, span * 0.5, beamH * 0.5 - beamTf, DwgLayers.Outline);
                AddModelLine(sheet, tf, -span * 0.5, -beamH * 0.5 + beamTf, span * 0.5, -beamH * 0.5 + beamTf, DwgLayers.Outline);
                AddModelRect(sheet, tf, -ribT * 0.5, -beamH * 0.5 + beamTf, ribT, beamH - 2.0 * beamTf, DwgLayers.Plate);
                AddLinearDim(sheet, tf.ToX(span * 0.5), tf.ToY(-beamH * 0.5), tf.ToX(span * 0.5), tf.ToY(beamH * 0.5), tf.ToX(span * 0.5) + 6.5, true, beamH, FormatNum(beamH));
            }
            else
            {
                // 预埋件/后扩底锚栓立面（与三维统一：预埋底板水平+Z、短柱竖直向上+Z、锚栓竖直向下-Z）
                double pW = SafePos(input.PlateWidthMm, 340.0, 180.0);
                double pT = SafePos(input.PlateThicknessMm, 18.0, 10.0);
                double concH = 220.0;
                double stubW = Math.Min(pW * 0.55, SafePos(input.MainSection.H, 240.0, 120.0) * 0.72);
                double stubH = 220.0;
                var anchor = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
                AddModelRect(sheet, tf, -pW * 0.72, -concH, pW * 1.44, concH, DwgLayers.Hidden);
                AddModelRect(sheet, tf, -pW * 0.5, 0.0, pW, pT, DwgLayers.Plate);
                AddModelRect(sheet, tf, -stubW * 0.5, pT, stubW, stubH, DwgLayers.Outline);
                DrawModelVerticalBoltSideView(sheet, tf, -pW * 0.32, -180.0, pT, anchor);
                DrawModelVerticalBoltSideView(sheet, tf, pW * 0.32, -180.0, pT, anchor);
                AddLinearDim(sheet, tf.ToX(-pW * 0.5), tf.ToY(0.0), tf.ToX(pW * 0.5), tf.ToY(0.0), tf.ToY(-concH) - 6.5, false, pW, FormatNum(pW));
            }
        }

        private static void DrawSectionStiffenerOrAnchor(ConnectionDrawingSheet sheet, ConnectionDesignInput input, ViewTransform tf)
        {
            if (input.ConnectionType == ConnectionType.WebStiffenerRibDetail)
            {
                double beamH = SafePos(input.MainSection.H, 500.0, 200.0);
                double beamB = SafePos(input.MainSection.B, 220.0, 100.0);
                double beamTw = SafePos(input.MainSection.Tw, 10.0, 6.0);
                double beamTf = SafePos(input.MainSection.Tf, 16.0, 8.0);
                DrawModelHSectionOutline(sheet, tf, 0.0, 0.0, beamH, beamB, beamTw, beamTf, DwgLayers.Outline);
                double ribW = (beamB - beamTw) * 0.5 - 8.0;
                double ribH = beamH - 2.0 * beamTf;
                AddModelRect(sheet, tf, beamTw * 0.5, -ribH * 0.5, ribW, ribH, DwgLayers.Plate);
                AddModelRect(sheet, tf, -beamTw * 0.5 - ribW, -ribH * 0.5, ribW, ribH, DwgLayers.Plate);
                AddLinearDim(sheet, tf.ToX(-beamB * 0.5), tf.ToY(-beamH * 0.5), tf.ToX(beamB * 0.5), tf.ToY(-beamH * 0.5), tf.ToY(-beamH * 0.5) - 6.5, false, beamB, FormatNum(beamB));
            }
            else
            {
                double pW = SafePos(input.PlateWidthMm, 300.0, 140.0);
                double pH = SafePos(input.PlateHeightMm, 320.0, 140.0);
                var anchor = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
                AddModelRect(sheet, tf, -pW * 0.5, -pH * 0.5, pW, pH, DwgLayers.Plate);
                double ax = pW * 0.5 - 45.0;
                double ay = pH * 0.5 - 45.0;
                DrawModelBoltFaceView(sheet, tf, -ax, -ay, anchor.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, ax, -ay, anchor.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, -ax, ay, anchor.HoleDiameterMm * 0.5);
                DrawModelBoltFaceView(sheet, tf, ax, ay, anchor.HoleDiameterMm * 0.5);
                AddLinearDim(sheet, tf.ToX(-pW * 0.5), tf.ToY(-pH * 0.5), tf.ToX(pW * 0.5), tf.ToY(-pH * 0.5), tf.ToY(-pH * 0.5) - 6.5, false, pW, FormatNum(pW));
            }
        }

        private static void DrawPlateFabricationDetails(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            double titleY = PartsZoneY2 - 4.0;
            sheet.Texts.Add(new DwgText2D(PartsZoneX1 + 2.0, titleY, "主要钢板零件下料加工图（单位：mm，未注比例按零件尺寸标注）", 2.6, DwgLayers.Text, 0, 2));
            sheet.Lines.Add(new DwgLine2D(PartsZoneX1, titleY - 2.2, PartsZoneX2, titleY - 2.2, DwgLayers.Frame));

            var parts = (calcResult.PlateParts ?? new List<ConnectionPlatePart>()).Take(4).ToList();
            if (parts.Count == 0)
            {
                parts = BuildDefaultFallbackPlateParts(input);
            }

            int count = parts.Count;
            double totalW = PartsZoneX2 - PartsZoneX1;
            double cellW = totalW / count;
            double cellY1 = PartsZoneY1;
            double cellY2 = PartsZoneY2 - 7.5;

            for (int i = 0; i < count; i++)
            {
                double x1 = PartsZoneX1 + i * cellW;
                double x2 = x1 + cellW;
                if (i > 0)
                {
                    sheet.Lines.Add(new DwgLine2D(x1, cellY1, x1, cellY2, DwgLayers.Hidden));
                }

                DrawSinglePlatePartCell(sheet, parts[i], x1, cellY1, x2, cellY2);
            }
        }

        private static List<ConnectionPlatePart> BuildDefaultFallbackPlateParts(ConnectionDesignInput input)
        {
            var list = new List<ConnectionPlatePart>();
            var boltCatalog = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, input.ConnectionType == ConnectionType.ColumnBaseEmbedded);
            double d0 = boltCatalog.HoleDiameterMm;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    list.Add(new ConnectionPlatePart
                    {
                        PartMark = "L-1",
                        Role = "双角钢连接件",
                        SteelGrade = input.PlateSteelGrade,
                        ThicknessMm = SafePos(input.DoubleAngleThicknessMm, 10.0, 6.0),
                        WidthMm = SafePos(input.DoubleAngleLegMm, 100.0, 60.0),
                        LengthMm = SafePos(input.PlateHeightMm, 260.0, 120.0),
                        Quantity = 2
                    });
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    list.Add(new ConnectionPlatePart
                    {
                        PartMark = "PL-F1",
                        Role = "翼缘外拼接板",
                        SteelGrade = input.PlateSteelGrade,
                        ThicknessMm = SafePos(input.FlangeSplicePlateThicknessMm, 16.0, 8.0),
                        WidthMm = SafePos(input.FlangeSplicePlateWidthMm, 220.0, 80.0),
                        LengthMm = SafePos(input.FlangeSplicePlateLengthMm, 580.0, 240.0),
                        Quantity = 2
                    });
                    list.Add(new ConnectionPlatePart
                    {
                        PartMark = "PL-W1",
                        Role = "腹板双面拼接板",
                        SteelGrade = input.PlateSteelGrade,
                        ThicknessMm = SafePos(input.PlateThicknessMm, 12.0, 8.0),
                        WidthMm = SafePos(input.PlateWidthMm, 180.0, 80.0),
                        LengthMm = SafePos(input.PlateHeightMm, 440.0, 180.0),
                        Quantity = 2
                    });
                    break;
                case ConnectionType.TubularKTJointWelded:
                    list.Add(new ConnectionPlatePart
                    {
                        PartMark = "TUBE-1",
                        Role = "相贯支管下料展开示意",
                        SteelGrade = input.SecondarySteelGrade,
                        ThicknessMm = SafePos(input.SecondarySection.Tw, 8.0, 3.0),
                        WidthMm = SafePos(input.SecondarySection.H, 140.0, 60.0),
                        LengthMm = Math.Max(300.0, SafePos(input.SecondarySection.H, 140.0, 60.0) * 2.2),
                        Quantity = 2
                    });
                    break;
                default:
                    double w = SafePos(input.PlateWidthMm, 220.0, 80.0);
                    double h = SafePos(input.PlateHeightMm, 420.0, 120.0);
                    var part = new ConnectionPlatePart
                    {
                        PartMark = "PL-1",
                        Role = "主连接板",
                        SteelGrade = input.PlateSteelGrade,
                        ThicknessMm = SafePos(input.PlateThicknessMm, 20.0, 10.0),
                        WidthMm = w,
                        LengthMm = h,
                        Quantity = input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate ? 2 : 1
                    };
                    if (input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate || input.ConnectionType == ConnectionType.ColumnBaseEmbedded)
                    {
                        double ex = Math.Min(45.0, w * 0.2);
                        double ey = Math.Min(45.0, h * 0.2);
                        part.Holes.Add(new BoltHole2D(ex, ey, d0));
                        part.Holes.Add(new BoltHole2D(w - ex, ey, d0));
                        part.Holes.Add(new BoltHole2D(ex, h - ey, d0));
                        part.Holes.Add(new BoltHole2D(w - ex, h - ey, d0));
                    }
                    list.Add(part);
                    break;
            }
            return list;
        }

        private static void DrawSinglePlatePartCell(
            ConnectionDrawingSheet sheet,
            ConnectionPlatePart part,
            double x1,
            double y1,
            double x2,
            double y2)
        {
            List<Point2D> poly;
            if (part.OutlinePolygon != null && part.OutlinePolygon.Count >= 3)
            {
                poly = part.OutlinePolygon;
            }
            else
            {
                double w = SafePos(part.WidthMm, 120.0, 20.0);
                double h = SafePos(part.LengthMm, 200.0, 20.0);
                poly = new List<Point2D>
                {
                    new Point2D(0, 0),
                    new Point2D(w, 0),
                    new Point2D(w, h),
                    new Point2D(0, h)
                };
            }

            double minX = poly.Min(p => p.X);
            double maxX = poly.Max(p => p.X);
            double minY = poly.Min(p => p.Y);
            double maxY = poly.Max(p => p.Y);
            double realW = Math.Max(1.0, maxX - minX);
            double realH = Math.Max(1.0, maxY - minY);

            double drawW = Math.Max(16.0, (x2 - x1) - 22.0);
            double drawH = Math.Max(16.0, (y2 - y1) - 26.0);
            double scale = Math.Min(drawW / realW, drawH / realH);

            double cx = 0.5 * (x1 + x2);
            double cy = y1 + 15.0 + drawH * 0.5;
            double modelCx = 0.5 * (minX + maxX);
            double modelCy = 0.5 * (minY + maxY);

            Func<double, double> tx = mx => cx + (mx - modelCx) * scale;
            Func<double, double> ty = my => cy + (my - modelCy) * scale;

            var paperPts = poly.Select(p => new Point2D(tx(p.X), ty(p.Y))).ToList();
            sheet.Polylines.Add(new DwgPolyline2D(paperPts, true, DwgLayers.Plate, 0.25));

            // 零件中心对称线
            sheet.Lines.Add(new DwgLine2D(tx(minX) - 2.0, cy, tx(maxX) + 2.0, cy, DwgLayers.Center));
            sheet.Lines.Add(new DwgLine2D(cx, ty(minY) - 2.0, cx, ty(maxY) + 2.0, DwgLayers.Center));

            // 螺栓孔与十字中心线
            var holes = part.Holes ?? new List<BoltHole2D>();
            foreach (var hole in holes)
            {
                double hx = tx(hole.X);
                double hy = ty(hole.Y);
                double hr = Clamp((SafePos(hole.DiameterMm, 22.0, 6.0) * 0.5) * scale, 0.75, 3.0);
                sheet.Circles.Add(new DwgCircle2D(hx, hy, hr, DwgLayers.Bolt));
                double ch = hr + 1.0;
                sheet.Lines.Add(new DwgLine2D(hx - ch, hy, hx + ch, hy, DwgLayers.Center));
                sheet.Lines.Add(new DwgLine2D(hx, hy - ch, hx, hy + ch, DwgLayers.Center));
            }

            // 外形宽 × 高线性尺寸标注
            AddLinearDim(sheet, tx(minX), ty(maxY), tx(maxX), ty(maxY), ty(maxY) + 4.5, false, realW, FormatNum(realW), 1.9);
            AddLinearDim(sheet, tx(maxX), ty(minY), tx(maxX), ty(maxY), tx(maxX) + 4.8, true, realH, FormatNum(realH), 1.9);

            // 若存在多孔位，标注横向孔距
            if (holes.Count >= 2)
            {
                var distinctX = holes.Select(h => Math.Round(h.X, 1)).Distinct().OrderBy(v => v).ToList();
                if (distinctX.Count >= 2)
                {
                    double hx1 = distinctX.First();
                    double hx2 = distinctX.Last();
                    AddLinearDim(sheet, tx(hx1), ty(minY), tx(hx2), ty(minY), ty(minY) - 4.2, false, hx2 - hx1,
                        "孔距" + FormatNum(hx2 - hx1), 1.7);
                }
            }

            string header = string.Format(
                CultureInfo.InvariantCulture,
                "{0}  -{1:0.#}  {2}  n={3}",
                string.IsNullOrWhiteSpace(part.PartMark) ? "PL-1" : part.PartMark,
                part.ThicknessMm,
                part.SteelGrade,
                Math.Max(1, part.Quantity));
            sheet.Texts.Add(new DwgText2D(cx, y1 + 6.2, header, 2.2, DwgLayers.Text, 1, 2));

            string holeDesc = holes.Count > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0}  {1}-Ø{2:0.#}", part.Role, holes.Count, holes[0].DiameterMm)
                : string.Format(CultureInfo.InvariantCulture, "{0}  无螺栓孔", part.Role);
            sheet.Texts.Add(new DwgText2D(cx, y1 + 2.4, holeDesc, 1.9, DwgLayers.Text, 1, 2));
        }

        // =========================================================================
        // 5. 节点材料明细表（BOM）与螺栓清单表
        // =========================================================================

        private static void DrawBomAndBoltTables(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult)
        {
            double plateTableTop = BomZoneY2;
            double tableLeft = BomZoneX1;
            double tableWidth = BomZoneX2 - BomZoneX1; // 113 mm

            double[] pCols = { 14.0, 25.0, 31.0, 12.0, 9.0, 22.0 };
            string[] pHeaders = { "件号", "零件名称", "规格(mm)", "材质", "数量", "净重(kg)" };

            double curY = plateTableTop;
            DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 6.0, "节点钢板零件明细表 (BOM)", 2.6);
            curY -= 6.0;
            DrawTableRow(sheet, tableLeft, curY, pCols, 5.5, pHeaders, 2.0);
            curY -= 5.5;

            var parts = calcResult.PlateParts ?? new List<ConnectionPlatePart>();
            const int maxPlateRows = 9;
            int shownParts = Math.Min(parts.Count, maxPlateRows);
            double sumPlateWt = 0.0;
            for (int i = 0; i < parts.Count; i++)
            {
                sumPlateWt += parts[i].NetWeightKg > 0 ? parts[i].NetWeightKg : parts[i].GrossWeightKg;
            }
            if (calcResult.TotalPlateWeightKg > 0) sumPlateWt = calcResult.TotalPlateWeightKg;

            for (int i = 0; i < shownParts; i++)
            {
                var p = parts[i];
                double wt = p.NetWeightKg > 0 ? p.NetWeightKg : p.GrossWeightKg;
                string spec = string.Format(CultureInfo.InvariantCulture, "-{0:0.#}×{1:0}×{2:0}", p.ThicknessMm, p.WidthMm, p.LengthMm);
                string[] cells =
                {
                    p.PartMark,
                    TruncateText(p.Role, 7),
                    spec,
                    p.SteelGrade.ToString(),
                    p.Quantity.ToString(CultureInfo.InvariantCulture),
                    wt.ToString("0.00", CultureInfo.InvariantCulture)
                };
                DrawTableRow(sheet, tableLeft, curY, pCols, 5.2, cells, 1.85);
                curY -= 5.2;
            }

            if (parts.Count == 0)
            {
                DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 5.2, "（纯焊接/暂无钢板零件数据）", 1.9);
                curY -= 5.2;
            }

            DrawTableMergedRow(
                sheet,
                tableLeft,
                curY,
                tableWidth,
                5.5,
                string.Format(CultureInfo.InvariantCulture, "钢板零件合计：{0} 项    总净重：{1:0.00} kg", parts.Count, sumPlateWt),
                2.0);

            // --- 5.2 螺栓 / 锚栓清单表 ---
            double boltTableTop = Math.Min(curY - 8.5, 205.0);
            double[] bCols = { 18.0, 16.0, 14.0, 13.0, 10.0, 42.0 };
            string[] bHeaders = { "规格", "等级", "长度", "孔径", "数量", "标准 / 总重(kg)" };

            curY = boltTableTop;
            DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 6.0, "螺栓 / 锚栓采购清单", 2.6);
            curY -= 6.0;
            DrawTableRow(sheet, tableLeft, curY, bCols, 5.5, bHeaders, 2.0);
            curY -= 5.5;

            var bolts = calcResult.BoltBillItems ?? new List<ConnectionBoltBillItem>();
            const int maxBoltRows = 5;
            int shownBolts = Math.Min(bolts.Count, maxBoltRows);
            double sumBoltWt = calcResult.TotalBoltWeightKg > 0
                ? calcResult.TotalBoltWeightKg
                : bolts.Sum(b => b.TotalWeightKg);

            for (int i = 0; i < shownBolts; i++)
            {
                var b = bolts[i];
                string stdWt = string.Format(
                    CultureInfo.InvariantCulture,
                    "{0} ({1:0.00}kg)",
                    TruncateText(b.Standard, 13),
                    b.TotalWeightKg);
                string[] cells =
                {
                    string.IsNullOrWhiteSpace(b.Specification) ? ("M" + b.DiameterMm) : b.Specification,
                    FormatBoltGradeShort(b.Grade),
                    b.LengthMm.ToString(CultureInfo.InvariantCulture),
                    "Ø" + b.HoleDiameterMm.ToString("0.#", CultureInfo.InvariantCulture),
                    b.Quantity.ToString(CultureInfo.InvariantCulture),
                    stdWt
                };
                DrawTableRow(sheet, tableLeft, curY, bCols, 5.2, cells, 1.85);
                curY -= 5.2;
            }

            if (bolts.Count == 0)
            {
                string emptyMsg = input.ConnectionType == ConnectionType.TubularKTJointWelded
                    ? "（直接相贯全焊接节点，无螺栓项）"
                    : "（无螺栓清单项）";
                DrawTableMergedRow(sheet, tableLeft, curY, tableWidth, 5.2, emptyMsg, 1.9);
                curY -= 5.2;
            }

            DrawTableMergedRow(
                sheet,
                tableLeft,
                curY,
                tableWidth,
                5.5,
                string.Format(CultureInfo.InvariantCulture, "螺栓重：{0:0.00} kg    节点总重：{1:0.00} kg", sumBoltWt, sumPlateWt + sumBoltWt),
                2.0);
        }

        // =========================================================================
        // 6. 设计施工技术说明与复核摘要栏
        // =========================================================================

        private static void BuildTechnicalNotes(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult)
        {
            sheet.Notes.Clear();
            sheet.Notes.Add("1. 制图与验收标准：GB 50017-2017、GB 50205-2020、T/CSCS 015-2021、GB/T 324-2008。");
            sheet.Notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "2. 钢材材质：主构件 {0}，次构件 {1}，连接板/加劲肋 {2}；焊条采用 {3} 型。",
                input.MainSteelGrade,
                input.SecondarySteelGrade,
                input.PlateSteelGrade,
                input.WeldElectrode));

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 双角钢连接：2L{0:0}×{1:0}，螺栓 M{2} {3} ({4})，端部间隙 {5:0}mm，按 JGJ 82 紧固。",
                        SafePos(input.DoubleAngleLegMm, 100.0, 50.0),
                        SafePos(input.DoubleAngleThicknessMm, 10.0, 6.0),
                        input.BoltDiameterMm,
                        FormatBoltGradeShort(input.BoltGrade),
                        FormatBoltKindName(input.BoltKind),
                        SafePos(input.EndClearanceMm, 10.0, 5.0)));
                    break;

                case ConnectionType.ColumnSpliceBolted:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 钢柱拼接：M{0} {1} ({2})，摩擦面{3}；柱端铣平顶紧，变截面处设填板 t={4:0.#}mm。",
                        input.BoltDiameterMm,
                        FormatBoltGradeShort(input.BoltGrade),
                        FormatBoltKindName(input.BoltKind),
                        FormatSurfaceTreatmentName(input.SurfaceTreatment),
                        Math.Max(0.0, input.ColumnSpliceFillerThicknessMm)));
                    break;

                case ConnectionType.PortalFrameRidgeEndPlate:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 屋脊端板拼接：屋面坡度 i=1:{0:0.#}，M{1} {2} 高强螺栓，端板贴合面间隙≤1.0mm。",
                        1.0 / Clamp(SafeVal(input.RoofSlopeRatio, 0.10), 0.02, 0.45),
                        input.BoltDiameterMm,
                        FormatBoltGradeShort(input.BoltGrade)));
                    break;

                case ConnectionType.CantileverCorbelBracket:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 悬臂牛腿：悬挑 L={0:0}mm，根部 H1={1:0}mm，端部 H2={2:0}mm，与柱翼缘工厂全熔透焊接。",
                        SafePos(input.CorbelCantileverLengthMm, 600.0, 200.0),
                        SafePos(input.CorbelRootDepthMm, 500.0, 180.0),
                        SafePos(input.CorbelTipDepthMm, 280.0, 100.0)));
                    break;

                case ConnectionType.TubularKTJointWelded:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 管节点相贯焊：{0}直接相贯，支管夹角 θ={1:0.#}°，间隙 g={2:0}mm，数控相贯线切割坡口。",
                        input.IsRectangularTubularJoint ? "方/矩形管" : "圆管",
                        Clamp(SafeVal(input.IntersectionAngleDeg, 45.0), 30.0, 88.0),
                        SafePos(input.TubularGapMm, 40.0, 10.0)));
                    break;

                case ConnectionType.ColumnBaseEmbedded:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 埋入式柱脚：埋深 he={0:0}mm，底保护层 c={1:0}mm，基础混凝土 {2}，埋入段设 Ø19×100 栓钉。",
                        SafePos(input.EmbeddedDepthMm, 900.0, 300.0),
                        SafePos(input.EmbeddedConcreteCoverMm, 250.0, 100.0),
                        string.IsNullOrWhiteSpace(input.ConcreteGrade) ? "C30" : input.ConcreteGrade));
                    break;

                default:
                    sheet.Notes.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "3. 节点专项构造：{0}，连接件采用 M{1} {2} ({3})，板厚与孔距严格按零件加工图及 BOM 制作。",
                        GetConnectionTypeName(input.ConnectionType),
                        input.BoltDiameterMm,
                        FormatBoltGradeShort(input.BoltGrade),
                        FormatBoltKindName(input.BoltKind)));
                    break;
            }

            sheet.Notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "4. 焊缝要求：{0}；翼缘/相贯焊 {1}，腹板角焊缝 hf={2:0.#}mm，按 GB 50661 探伤验收。",
                GetWeldGradeFull(input.WeldQualityGrade),
                input.IsFlangeFullPenetrationWeld ? "全熔透坡口焊" : ("hf=" + FormatNum(SafePos(input.FlangeFilletLegMm, 8.0, 6.0)) + "mm"),
                SafePos(input.WebFilletLegMm, 6.0, 5.0)));

            sheet.Notes.Add("5. 防腐与施工：抛丸除锈 Sa2.5 级；高强螺栓摩擦面与埋入混凝土段柱面严禁涂刷油漆。");

            sheet.Notes.Add(string.Format(
                CultureInfo.InvariantCulture,
                "6. 验算状态：最大应力比 {0:0.00}（{1}），V={2:0.#}kN M={3:0.#}kN·m N={4:0.#}kN。",
                calcResult.MaxUtilizationRatio,
                calcResult.IsStrengthSafe ? "强度满足" : "需复核",
                input.ShearKn,
                input.MomentKnM,
                input.AxialKn));

            if (reviewResult != null)
            {
                sheet.Notes.Add(string.Format(
                    CultureInfo.InvariantCulture,
                    "7. 规范复核：{0}（通过 {1} 项 / 警告 {2} 项 / 不通过 {3} 项）。",
                    FormatSeverityName(reviewResult.OverallStatus),
                    reviewResult.PassCount,
                    reviewResult.WarningCount,
                    reviewResult.FailCount));
            }

            int orientIdx = reviewResult != null ? 8 : 7;
            sheet.Notes.Add(orientIdx.ToString(CultureInfo.InvariantCulture) + ". " + ConnectionFrameMath.BuildDrawingOrientationNote(input.ConnectionType));
        }

        private static void DrawTechnicalNotesBlock(ConnectionDrawingSheet sheet)
        {
            double x1 = NotesZoneX1;
            double y1 = NotesZoneY1;
            double w = NotesZoneX2 - NotesZoneX1;
            double h = NotesZoneY2 - NotesZoneY1;

            AddRect(sheet, x1, y1, w, h, DwgLayers.Frame, 0.25);
            sheet.Lines.Add(new DwgLine2D(x1, NotesZoneY2 - 6.0, NotesZoneX2, NotesZoneY2 - 6.0, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, NotesZoneY2 - 3.0, "设计施工技术说明与复核摘要", 2.6, DwgLayers.Text, 1, 2));

            double curY = NotesZoneY2 - 9.5;
            const int maxCharsPerLine = 34;
            foreach (string note in sheet.Notes)
            {
                foreach (string wrapped in WrapChineseLine(note, maxCharsPerLine))
                {
                    if (curY < y1 + 2.5) break;
                    sheet.Texts.Add(new DwgText2D(x1 + 2.0, curY, wrapped, 1.9, DwgLayers.Text, 0, 2));
                    curY -= 4.2;
                }
                curY -= 0.8;
            }
        }

        // =========================================================================
        // 7. 国标标题栏（GB/T 50001）
        // =========================================================================

        private static void DrawTitleBlock(
            ConnectionDrawingSheet sheet,
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult,
            string scaleText)
        {
            double x1 = TitleZoneX1;
            double y1 = TitleZoneY1;
            double w = TitleZoneX2 - TitleZoneX1; // 116 mm
            double h = TitleZoneY2 - TitleZoneY1; // 45 mm

            AddRect(sheet, x1, y1, w, h, DwgLayers.Frame, 0.45);

            double r1Bot = TitleZoneY2 - 11.0; // 39
            double r2Bot = r1Bot - 10.0;       // 29
            double r3Bot = r2Bot - 8.0;        // 21
            double r4Bot = r3Bot - 8.0;        // 13
            double r5Bot = y1;                 // 5

            sheet.Lines.Add(new DwgLine2D(x1, r1Bot, TitleZoneX2, r1Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r2Bot, TitleZoneX2, r2Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r3Bot, TitleZoneX2, r3Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(x1, r4Bot, TitleZoneX2, r4Bot, DwgLayers.Frame));

            // Row 1: 工程名称
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, r1Bot + 5.5,
                string.IsNullOrWhiteSpace(input.ProjectName) ? "钢结构节点深化设计工程" : input.ProjectName, 3.2, DwgLayers.Text, 1, 2));

            // Row 2: 图名
            sheet.Texts.Add(new DwgText2D(x1 + w * 0.5, r2Bot + 5.0, sheet.SheetTitle, 2.8, DwgLayers.Text, 1, 2));

            // Row 3: 节点编号 | 比例 | 图号
            double c31 = x1 + 42.0;
            double c32 = x1 + 76.0;
            sheet.Lines.Add(new DwgLine2D(c31, r3Bot, c31, r2Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(c32, r3Bot, c32, r2Bot, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + 21.0, r3Bot + 4.0, "节点: " + input.ConnectionId, 2.1, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c31 + 17.0, r3Bot + 4.0, "比例 " + scaleText, 2.1, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c32 + 20.0, r3Bot + 4.0, "图号 " + sheet.SheetNumber, 2.1, DwgLayers.Text, 1, 2));

            // Row 4: 设计 | 复核 | 日期
            sheet.Lines.Add(new DwgLine2D(c31, r4Bot, c31, r3Bot, DwgLayers.Frame));
            sheet.Lines.Add(new DwgLine2D(c32, r4Bot, c32, r3Bot, DwgLayers.Frame));
            sheet.Texts.Add(new DwgText2D(x1 + 21.0, r4Bot + 4.0, "设计: " + TruncateText(input.Designer, 9), 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c31 + 17.0, r4Bot + 4.0, "复核: " + TruncateText(input.Reviewer, 7), 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c32 + 20.0, r4Bot + 4.0, DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), 2.0, DwgLayers.Text, 1, 2));

            // Row 5: 复核状态摘要 | 制图标准
            double c51 = x1 + 72.0;
            sheet.Lines.Add(new DwgLine2D(c51, r5Bot, c51, r4Bot, DwgLayers.Frame));
            string reviewText = reviewResult != null
                ? string.Format(CultureInfo.InvariantCulture, "复核:{0}  η={1:0.00}", FormatSeverityName(reviewResult.OverallStatus), calcResult.MaxUtilizationRatio)
                : string.Format(CultureInfo.InvariantCulture, "验算:{0}  η={1:0.00}", calcResult.IsStrengthSafe ? "通过" : "超限", calcResult.MaxUtilizationRatio);
            sheet.Texts.Add(new DwgText2D(x1 + 36.0, r5Bot + 4.0, reviewText, 2.0, DwgLayers.Text, 1, 2));
            sheet.Texts.Add(new DwgText2D(c51 + 22.0, r5Bot + 4.0, "T/CSCS 015-2021", 1.9, DwgLayers.Text, 1, 2));
        }

        // =========================================================================
        // 8. 坐标有限性与 A3 图幅边界校验
        // =========================================================================

        private static void SanitizeAndClampSheet(ConnectionDrawingSheet sheet)
        {
            foreach (var line in sheet.Lines)
            {
                line.X1 = ClampSheetX(line.X1);
                line.Y1 = ClampSheetY(line.Y1);
                line.X2 = ClampSheetX(line.X2);
                line.Y2 = ClampSheetY(line.Y2);
            }

            foreach (var circle in sheet.Circles)
            {
                circle.CenterX = ClampSheetX(circle.CenterX);
                circle.CenterY = ClampSheetY(circle.CenterY);
                double maxR = Math.Min(
                    Math.Min(circle.CenterX, SheetWidth - circle.CenterX),
                    Math.Min(circle.CenterY, SheetHeight - circle.CenterY));
                circle.Radius = Clamp(SafePos(circle.Radius, 1.0, 0.2), 0.2, Math.Max(0.2, maxR));
            }

            foreach (var poly in sheet.Polylines)
            {
                if (poly.Points == null) continue;
                for (int i = 0; i < poly.Points.Count; i++)
                {
                    poly.Points[i].X = ClampSheetX(poly.Points[i].X);
                    poly.Points[i].Y = ClampSheetY(poly.Points[i].Y);
                }
                poly.ConstantWidth = SafeVal(poly.ConstantWidth, 0.0);
            }

            foreach (var text in sheet.Texts)
            {
                text.X = ClampSheetX(text.X);
                text.Y = ClampSheetY(text.Y);
                text.Height = Clamp(SafePos(text.Height, 2.2, 1.0), 1.0, 12.0);
                text.RotationDeg = SafeVal(text.RotationDeg, 0.0);
            }

            foreach (var dim in sheet.Dimensions)
            {
                dim.X1 = ClampSheetX(dim.X1);
                dim.Y1 = ClampSheetY(dim.Y1);
                dim.X2 = ClampSheetX(dim.X2);
                dim.Y2 = ClampSheetY(dim.Y2);
                dim.DimLineX = ClampSheetX(dim.DimLineX);
                dim.DimLineY = ClampSheetY(dim.DimLineY);
                dim.MeasuredModelValueMm = SafePos(dim.MeasuredModelValueMm, 0.0, 0.0);
                dim.TextHeight = Clamp(SafePos(dim.TextHeight, 2.0, 1.2), 1.2, 8.0);
            }

            foreach (var weld in sheet.WeldSymbols)
            {
                weld.ArrowX = ClampSheetX(weld.ArrowX);
                weld.ArrowY = ClampSheetY(weld.ArrowY);
                weld.KneeX = ClampSheetX(weld.KneeX);
                weld.KneeY = ClampSheetY(weld.KneeY);
                double refLen = SafeVal(weld.RefLineLength, 16.0);
                if (refLen >= 0.0)
                {
                    refLen = Math.Min(refLen, Math.Max(4.0, FrameRight - 2.0 - weld.KneeX));
                }
                else
                {
                    refLen = -Math.Min(Math.Abs(refLen), Math.Max(4.0, weld.KneeX - (FrameLeft + 2.0)));
                }
                weld.RefLineLength = refLen;
            }
        }

        private static double ClampSheetX(double x) => Clamp(SafeVal(x, 0.0), 0.0, SheetWidth);
        private static double ClampSheetY(double y) => Clamp(SafeVal(y, 0.0), 0.0, SheetHeight);

        // =========================================================================
        // 几何绘图与表格辅助方法
        // =========================================================================

        private static List<double> ComputeEndPlateBoltRowY(ConnectionDesignInput input, double beamH, double epBot, double epTop)
        {
            var result = new List<double>();
            int rows = Math.Max(2, input.BoltRows);
            double pitch = Math.Max(input.BoltDiameterMm * 3.0, SafePos(input.BoltPitchMm, 75.0, 45.0));

            if (input.IsExtendedEndPlate && rows >= 4)
            {
                double topOut = Math.Min(epTop - Math.Max(28.0, SafePos(input.EdgeDistanceMm, 40.0, 25.0) * 0.75),
                    beamH * 0.5 + Math.Max(32.0, SafePos(input.EndPlateTopExtensionMm, 80.0, 20.0) * 0.5));
                double botOut = Math.Max(epBot + Math.Max(28.0, SafePos(input.EdgeDistanceMm, 40.0, 25.0) * 0.75),
                    -beamH * 0.5 - Math.Max(32.0, SafePos(input.EndPlateBottomExtensionMm, 80.0, 20.0) * 0.5));
                result.Add(topOut);
                result.Add(botOut);

                int innerRows = rows - 2;
                double tfBeam = SafePos(input.MainSection.Tf, 14.0, 6.0);
                double innerTop = beamH * 0.5 - tfBeam - Math.Max(40.0, input.BoltDiameterMm * 2.0);
                double innerBot = -beamH * 0.5 + tfBeam + Math.Max(40.0, input.BoltDiameterMm * 2.0);
                if (innerRows == 1 || innerTop <= innerBot + 10.0)
                {
                    result.Add(0.0);
                }
                else
                {
                    double step = (innerTop - innerBot) / (innerRows - 1);
                    for (int i = 0; i < innerRows; i++)
                    {
                        result.Add(innerBot + i * step);
                    }
                }
            }
            else
            {
                double startY = -0.5 * (rows - 1) * pitch;
                for (int i = 0; i < rows; i++)
                {
                    result.Add(Clamp(startY + i * pitch, epBot + 25.0, epTop - 25.0));
                }
            }

            result.Sort();
            return result;
        }

        private static void DrawModelHSectionOutline(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double cx,
            double cy,
            double h,
            double b,
            double tw,
            double tfThick,
            string layer)
        {
            double hh = h * 0.5;
            double hb = b * 0.5;
            double htw = tw * 0.5;
            var pts = new[]
            {
                new Point2D(cx - hb, cy + hh),
                new Point2D(cx + hb, cy + hh),
                new Point2D(cx + hb, cy + hh - tfThick),
                new Point2D(cx + htw, cy + hh - tfThick),
                new Point2D(cx + htw, cy - hh + tfThick),
                new Point2D(cx + hb, cy - hh + tfThick),
                new Point2D(cx + hb, cy - hh),
                new Point2D(cx - hb, cy - hh),
                new Point2D(cx - hb, cy - hh + tfThick),
                new Point2D(cx - htw, cy - hh + tfThick),
                new Point2D(cx - htw, cy + hh - tfThick),
                new Point2D(cx - hb, cy + hh - tfThick)
            };
            AddModelPolygon(sheet, tf, pts, true, layer);
        }

        private static void DrawModelHSectionOutlineRotated90(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double cx,
            double cy,
            double h,
            double b,
            double tw,
            double tfThick,
            string layer)
        {
            double hh = h * 0.5;
            double hb = b * 0.5;
            double htw = tw * 0.5;
            var pts = new[]
            {
                new Point2D(cx - hh, cy + hb),
                new Point2D(cx - hh + tfThick, cy + hb),
                new Point2D(cx - hh + tfThick, cy + htw),
                new Point2D(cx + hh - tfThick, cy + htw),
                new Point2D(cx + hh - tfThick, cy + hb),
                new Point2D(cx + hh, cy + hb),
                new Point2D(cx + hh, cy - hb),
                new Point2D(cx + hh - tfThick, cy - hb),
                new Point2D(cx + hh - tfThick, cy - htw),
                new Point2D(cx - hh + tfThick, cy - htw),
                new Point2D(cx - hh + tfThick, cy - hb),
                new Point2D(cx - hh, cy - hb)
            };
            AddModelPolygon(sheet, tf, pts, true, layer);
        }

        private static void DrawModelBoltFaceView(ConnectionDrawingSheet sheet, ViewTransform tf, double mx, double my, double holeRadiusModel)
        {
            double px = tf.ToX(mx);
            double py = tf.ToY(my);
            double pr = Math.Max(0.85, tf.ToLen(holeRadiusModel));
            sheet.Circles.Add(new DwgCircle2D(px, py, pr, DwgLayers.Bolt));
            sheet.Circles.Add(new DwgCircle2D(px, py, pr * 1.4, DwgLayers.Bolt));
            double ch = pr * 1.75 + 0.8;
            sheet.Lines.Add(new DwgLine2D(px - ch, py, px + ch, py, DwgLayers.Center));
            sheet.Lines.Add(new DwgLine2D(px, py - ch, px, py + ch, DwgLayers.Center));
        }

        private static void DrawModelHorizontalBoltSideView(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double gripLeftX,
            double gripRightX,
            double yModel,
            BoltCatalogItem bolt)
        {
            double d = bolt.DiameterMm;
            double headH = Math.Max(10.0, bolt.HeadHeightMm);
            double nutH = Math.Max(14.0, bolt.NutHeightMm);
            double af = Math.Max(d * 1.5, bolt.HeadAcrossFlatsMm);

            AddModelLine(sheet, tf, gripLeftX - headH - 18.0, yModel, gripRightX + nutH + 22.0, yModel, DwgLayers.Center);
            AddModelRect(sheet, tf, gripLeftX, yModel - d * 0.5, (gripRightX - gripLeftX) + nutH + 8.0, d, DwgLayers.Bolt);
            AddModelRect(sheet, tf, gripLeftX - headH, yModel - af * 0.5, headH, af, DwgLayers.Bolt);
            AddModelRect(sheet, tf, gripRightX, yModel - af * 0.5, nutH, af, DwgLayers.Bolt);
        }

        private static void DrawModelVerticalBoltSideView(
            ConnectionDrawingSheet sheet,
            ViewTransform tf,
            double xModel,
            double gripBotY,
            double gripTopY,
            BoltCatalogItem bolt)
        {
            double d = bolt.DiameterMm;
            double headH = Math.Max(10.0, bolt.HeadHeightMm);
            double nutH = Math.Max(14.0, bolt.NutHeightMm);
            double af = Math.Max(d * 1.5, bolt.HeadAcrossFlatsMm);

            AddModelLine(sheet, tf, xModel, gripBotY - nutH - 18.0, xModel, gripTopY + headH + 18.0, DwgLayers.Center);
            AddModelRect(sheet, tf, xModel - d * 0.5, gripBotY - nutH - 8.0, d, (gripTopY - gripBotY) + nutH + 8.0, DwgLayers.Bolt);
            AddModelRect(sheet, tf, xModel - af * 0.5, gripTopY, af, headH, DwgLayers.Bolt);
            AddModelRect(sheet, tf, xModel - af * 0.5, gripBotY - nutH, af, nutH, DwgLayers.Bolt);
        }

        private static void DrawModelBreakLineHorizontal(ConnectionDrawingSheet sheet, ViewTransform tf, double x1, double x2, double y)
        {
            double mid = 0.5 * (x1 + x2);
            double zig = Math.Min(18.0, Math.Abs(x2 - x1) * 0.08);
            var pts = new[]
            {
                new Point2D(tf.ToX(x1), tf.ToY(y)),
                new Point2D(tf.ToX(mid - zig), tf.ToY(y)),
                new Point2D(tf.ToX(mid - zig * 0.35), tf.ToY(y + zig * 0.85)),
                new Point2D(tf.ToX(mid + zig * 0.35), tf.ToY(y - zig * 0.85)),
                new Point2D(tf.ToX(mid + zig), tf.ToY(y)),
                new Point2D(tf.ToX(x2), tf.ToY(y))
            };
            sheet.Polylines.Add(new DwgPolyline2D(pts, false, DwgLayers.Outline));
        }

        private static void DrawModelBreakLineVertical(ConnectionDrawingSheet sheet, ViewTransform tf, double x, double y1, double y2)
        {
            double mid = 0.5 * (y1 + y2);
            double zig = Math.Min(18.0, Math.Abs(y2 - y1) * 0.08);
            var pts = new[]
            {
                new Point2D(tf.ToX(x), tf.ToY(y1)),
                new Point2D(tf.ToX(x), tf.ToY(mid - zig)),
                new Point2D(tf.ToX(x + zig * 0.85), tf.ToY(mid - zig * 0.35)),
                new Point2D(tf.ToX(x - zig * 0.85), tf.ToY(mid + zig * 0.35)),
                new Point2D(tf.ToX(x), tf.ToY(mid + zig)),
                new Point2D(tf.ToX(x), tf.ToY(y2))
            };
            sheet.Polylines.Add(new DwgPolyline2D(pts, false, DwgLayers.Outline));
        }

        private static void DrawSectionCutMark(ConnectionDrawingSheet sheet, ViewTransform tf, double xModel, double yTopModel, double yBotModel, string label, int dirSign)
        {
            double px = tf.ToX(xModel);
            double pyTop = tf.ToY(yTopModel);
            double pyBot = tf.ToY(yBotModel);
            double arm = 4.5 * dirSign;

            sheet.Lines.Add(new DwgLine2D(px, pyTop, px, pyTop - 5.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(px, pyTop, px + arm, pyTop, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(px + arm * 1.4, pyTop + 1.0, label, 2.8, DwgLayers.Text, 1, 0));

            sheet.Lines.Add(new DwgLine2D(px, pyBot, px, pyBot + 5.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(px, pyBot, px + arm, pyBot, DwgLayers.Text));
            sheet.Texts.Add(new DwgText2D(px + arm * 1.4, pyBot - 3.0, label, 2.8, DwgLayers.Text, 1, 0));
        }

        private static void DrawViewTitle(ConnectionDrawingSheet sheet, double centerX, double y, string title)
        {
            sheet.Texts.Add(new DwgText2D(centerX, y + 2.2, title, 3.0, DwgLayers.Text, 1, 0));
            double halfW = Math.Min(42.0, title.Length * 1.6);
            sheet.Lines.Add(new DwgLine2D(centerX - halfW, y + 1.0, centerX + halfW, y + 1.0, DwgLayers.Text));
            sheet.Lines.Add(new DwgLine2D(centerX - halfW, y + 0.3, centerX + halfW, y + 0.3, DwgLayers.Text));
        }

        private static void AddRect(ConnectionDrawingSheet sheet, double x, double y, double w, double h, string layer, double constantWidth = 0.0)
        {
            sheet.Polylines.Add(new DwgPolyline2D(new[]
            {
                new Point2D(x, y),
                new Point2D(x + w, y),
                new Point2D(x + w, y + h),
                new Point2D(x, y + h)
            }, true, layer, constantWidth));
        }

        private static void AddModelRect(ConnectionDrawingSheet sheet, ViewTransform tf, double x, double y, double w, double h, string layer)
        {
            AddRect(sheet, tf.ToX(x), tf.ToY(y), tf.ToLen(w), tf.ToLen(h), layer);
        }

        private static void AddModelLine(ConnectionDrawingSheet sheet, ViewTransform tf, double x1, double y1, double x2, double y2, string layer)
        {
            sheet.Lines.Add(new DwgLine2D(tf.ToX(x1), tf.ToY(y1), tf.ToX(x2), tf.ToY(y2), layer));
        }

        private static void AddModelPolygon(ConnectionDrawingSheet sheet, ViewTransform tf, IEnumerable<Point2D> modelPts, bool closed, string layer)
        {
            var pts = modelPts.Select(p => new Point2D(tf.ToX(p.X), tf.ToY(p.Y))).ToList();
            sheet.Polylines.Add(new DwgPolyline2D(pts, closed, layer));
        }

        private static void AddLinearDim(
            ConnectionDrawingSheet sheet,
            double x1,
            double y1,
            double x2,
            double y2,
            double dimLinePos,
            bool isVertical,
            double modelValueMm,
            string textOverride,
            double textHeight = 2.1)
        {
            sheet.Dimensions.Add(new DwgDimLinear2D(x1, y1, x2, y2, dimLinePos, isVertical, modelValueMm, textOverride, textHeight));
        }

        private static void DrawTableMergedRow(ConnectionDrawingSheet sheet, double left, double top, double width, double height, string text, double textHeight)
        {
            AddRect(sheet, left, top - height, width, height, DwgLayers.Frame);
            sheet.Texts.Add(new DwgText2D(left + width * 0.5, top - height * 0.5, text, textHeight, DwgLayers.Text, 1, 2));
        }

        private static void DrawTableRow(ConnectionDrawingSheet sheet, double left, double top, double[] colWidths, double height, string[] values, double textHeight)
        {
            double x = left;
            double totalW = colWidths.Sum();
            AddRect(sheet, left, top - height, totalW, height, DwgLayers.Frame);

            for (int i = 0; i < colWidths.Length; i++)
            {
                if (i > 0)
                {
                    sheet.Lines.Add(new DwgLine2D(x, top, x, top - height, DwgLayers.Frame));
                }
                string val = i < values.Length ? (values[i] ?? string.Empty) : string.Empty;
                sheet.Texts.Add(new DwgText2D(x + colWidths[i] * 0.5, top - height * 0.5, val, textHeight, DwgLayers.Text, 1, 2));
                x += colWidths[i];
            }
        }

        // =========================================================================
        // 数值安全与文本格式化工具方法
        // =========================================================================

        private static double SafeVal(double value, double fallback)
        {
            return (double.IsNaN(value) || double.IsInfinity(value)) ? fallback : value;
        }

        private static double SafePos(double value, double fallback, double minValue)
        {
            double v = SafeVal(value, fallback);
            return v >= minValue ? v : Math.Max(minValue, fallback);
        }

        private static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return min;
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string FormatNum(double v) => Math.Round(SafeVal(v, 0.0), 1).ToString("0.#", CultureInfo.InvariantCulture);

        private static string TruncateText(string text, int maxLen)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Length <= maxLen ? text : text.Substring(0, Math.Max(1, maxLen - 1)) + "…";
        }

        private static IEnumerable<string> WrapChineseLine(string text, int maxUnits)
        {
            if (string.IsNullOrEmpty(text)) yield break;
            int idx = 0;
            while (idx < text.Length)
            {
                int len = 0;
                double units = 0.0;
                while (idx + len < text.Length)
                {
                    char c = text[idx + len];
                    double w = c > 127 ? 1.0 : 0.55;
                    if (units + w > maxUnits && len > 0) break;
                    units += w;
                    len++;
                }
                yield return text.Substring(idx, len);
                idx += len;
            }
        }

        private static string GetConnectionTypeName(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear: return "梁柱双角钢铰接节点";
                case ConnectionType.ColumnSpliceBolted: return "钢柱高强螺栓拼接节点";
                case ConnectionType.PortalFrameRidgeEndPlate: return "门式刚架屋脊端板拼接节点";
                case ConnectionType.CantileverCorbelBracket: return "钢柱悬臂牛腿节点";
                case ConnectionType.TubularKTJointWelded: return "圆管方管相贯焊接节点";
                case ConnectionType.ColumnBaseEmbedded: return "埋入式钢柱脚节点";
                case ConnectionType.BeamColumnFlushEndPlate: return "梁柱平齐端板节点";
                case ConnectionType.BeamColumnFlangePlateMoment: return "梁柱翼缘盖板刚接节点";
                case ConnectionType.BeamColumnRbsDogbone: return "梁柱狗骨式削弱节点";
                case ConnectionType.ColumnBasePinned: return "铰接平板柱脚节点";
                case ConnectionType.ColumnBaseEncased: return "外包式钢柱脚节点";
                case ConnectionType.ColumnBaseSocket: return "杯口式钢柱脚节点";
                case ConnectionType.ColumnBaseShearKey: return "锚栓+抗剪键柱脚节点";
                case ConnectionType.BeamSpliceEndPlate: return "钢梁端板拼接节点";
                case ConnectionType.BeamCantileverSplice: return "悬挑梁刚接节点";
                case ConnectionType.BracePinConnection: return "支撑销轴连接节点";
                case ConnectionType.BraceBrbConnection: return "BRB屈曲约束支撑节点";
                case ConnectionType.PurlinCzLapConnection: return "C/Z型檩条搭接节点";
                case ConnectionType.PurlinKneeBraceConnection: return "檩条/墙梁隅撑节点";
                case ConnectionType.CraneBrakePlateConnection: return "吊车梁制动板节点";
                case ConnectionType.CraneRailClampStop: return "吊车轨道压板与车挡节点";
                case ConnectionType.TubularYXJointWelded: return "管桁架Y/X相贯节点";
                case ConnectionType.SpaceGridSphereNode: return "网架螺栓球/焊接空心球节点";
                case ConnectionType.PipeFlangeBolted: return "圆管法兰螺栓节点";
                case ConnectionType.WebStiffenerRibDetail: return "腹板加劲肋深化节点";
                case ConnectionType.EmbeddedAnchorPlate: return "预埋件/化学及后扩底锚栓节点";
                case ConnectionType.BoxColumnThroughDiaphragm: return "箱形柱隔板贯通式梁柱刚接节点";
                case ConnectionType.BoxColumnInternalDiaphragmESW: return "箱形柱内隔板(电渣焊)梁柱刚接节点";
                case ConnectionType.BeamColumnWeakAxisMoment: return "H形柱弱轴梁柱刚接节点";
                case ConnectionType.BeamColumnHaunchedMoment: return "梁端加腋加强型刚接节点";
                case ConnectionType.BeamWebOpeningReinforced: return "梁腹板开洞补强节点";
                case ConnectionType.CfstColumnRingPlate: return "钢管混凝土柱加强环板与穿心牛腿节点";
                case ConnectionType.ColumnSectionTransitionSplice: return "柱截面转换拼接节点";
                case ConnectionType.RhsDirectWeldedJoint: return "矩形/方钢管直接相贯焊接节点";
                case ConnectionType.SpaceGridWeldedHollowSphere: return "焊接空心球网架节点";
                case ConnectionType.SpaceGridBoltedSphere: return "螺栓球网架节点";
                case ConnectionType.BeamToBeamCopeSupport: return "主次梁切角与高差支托节点";
                case ConnectionType.EccentricBraceLinkStiffener: return "偏心支撑耗能梁段加劲肋与斜撑节点";
                case ConnectionType.SteelBearingPlateSupport: return "钢支座节点";
                case ConnectionType.PurlinGirtBracketPlate: return "檩托板与墙梁托板节点";
                case ConnectionType.CastSteelMultiLegJoint: return "铸钢多肢汇交节点";
                case ConnectionType.ViscousDamperDoubleEarPlate: return "粘滞阻尼器双耳板销轴连接节点";
                case ConnectionType.TubularKKJointWelded: return "圆管空间KK型多平面相贯焊接节点";
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout: return "钢桥正交异性桥面板U肋过横隔板切口节点";
                case ConnectionType.XBraceCrossingGussetNode: return "X形交叉支撑中心过板节点";
                default: return "钢结构扩展连接节点";
            }
        }

        private static string GetWeldGradeShort(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级";
                case WeldQualityGrade.Grade2: return "二级";
                default: return "三级";
            }
        }

        private static string GetWeldGradeFull(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级焊缝（100% UT 探伤）";
                case WeldQualityGrade.Grade2: return "二级焊缝（20% UT 探伤）";
                default: return "三级焊缝（外观全检）";
            }
        }

        private static string FormatBoltGradeShort(BoltGrade grade)
        {
            switch (grade)
            {
                case BoltGrade.Grade10_9S: return "10.9S";
                case BoltGrade.Grade8_8S: return "8.8S";
                case BoltGrade.Grade8_8: return "8.8级";
                case BoltGrade.Grade4_8: return "4.8级";
                case BoltGrade.Grade4_6: return "4.6级";
                case BoltGrade.AnchorQ235: return "Q235";
                case BoltGrade.AnchorQ355: return "Q355";
                default: return grade.ToString();
            }
        }

        private static string FormatBoltKindName(BoltConnectionKind kind)
        {
            switch (kind)
            {
                case BoltConnectionKind.HighStrengthFriction: return "高强摩擦型";
                case BoltConnectionKind.HighStrengthBearing: return "高强承压型";
                case BoltConnectionKind.OrdinaryBolt: return "普通螺栓";
                case BoltConnectionKind.AnchorBolt: return "柱脚锚栓";
                default: return kind.ToString();
            }
        }

        private static string FormatSurfaceTreatmentName(SurfaceTreatment treatment)
        {
            switch (treatment)
            {
                case SurfaceTreatment.Sandblasted: return "喷砂(丸)处理";
                case SurfaceTreatment.SandblastedZincRich: return "喷砂后涂无机富锌漆";
                case SurfaceTreatment.SandblastedRust: return "喷砂后生赤锈";
                case SurfaceTreatment.WireBrushed: return "钢丝刷除浮锈";
                default: return "按设计处理";
            }
        }

        private static string FormatSeverityName(CheckSeverity severity)
        {
            switch (severity)
            {
                case CheckSeverity.Pass: return "通过";
                case CheckSeverity.Warning: return "通过(含警告)";
                case CheckSeverity.Fail: return "不通过";
                default: return severity.ToString();
            }
        }
    }
}
