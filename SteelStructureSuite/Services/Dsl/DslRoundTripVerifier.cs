using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>无头 Round-Trip 往返一致性校验报告。</summary>
    public sealed class DslRoundTripReport
    {
        public bool IsLossless { get; set; }
        public int DifferenceCount { get; set; }
        public string OriginalJsonSha256 { get; set; } = string.Empty;
        public string RoundTrippedJsonSha256 { get; set; } = string.Empty;
        public List<string> Differences { get; } = new List<string>();
    }

    /// <summary>
    /// DSL 反向导出无头映射工具与 Round-Trip 参数级一致性校验器：
    /// 1. Verify：序列化 → 解析 → 字段级 Diff，验证零参数丢失；
    /// 2. FromAxisGridParams / FromConnectionInput：供 CAD 反向导出器复用，将领域对象无损转为标准 DSL v1.0 节点。
    /// </summary>
    public static class DslRoundTripVerifier
    {
        public static DslRoundTripReport Verify(DslDocument source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            DslDocument hydratedSource = DslDefaultHydrator.Hydrate(source);
            string json1 = DslJsonCodec.SerializeDocument(hydratedSource);
            var parse = DslDocumentParser.Parse(json1);

            var report = new DslRoundTripReport
            {
                OriginalJsonSha256 = DslTraceSerializer.ComputeSha256Hex(json1)
            };

            if (!parse.IsSuccess || parse.Document == null)
            {
                report.IsLossless = false;
                foreach (var d in parse.Diagnostics)
                    report.Differences.Add($"PARSE_FAIL[{d.Code}] {d.Path}: {d.Message}");
                report.DifferenceCount = report.Differences.Count;
                return report;
            }

            DslDocument hydratedRoundTripped = DslDefaultHydrator.Hydrate(parse.Document);
            string json2 = DslJsonCodec.SerializeDocument(hydratedRoundTripped);
            report.RoundTrippedJsonSha256 = DslTraceSerializer.ComputeSha256Hex(json2);

            DslDiffResult diff = DslDocumentDiffer.Diff(hydratedSource, hydratedRoundTripped);
            foreach (var c in diff.Changes)
            {
                string fields = c.ChangedFields.Count > 0 ? string.Join(", ", c.ChangedFields) : c.ChangeKind.ToString();
                report.Differences.Add($"{c.Category}/{c.NodeId} ({c.ChangeKind}): {fields}");
            }

            report.DifferenceCount = report.Differences.Count;
            report.IsLossless = report.DifferenceCount == 0;
            return report;
        }

        public static DslAxisGridSpec FromAxisGridParams(string gridId, AxisGridParams p)
        {
            if (p == null) return null;
            return new DslAxisGridSpec
            {
                Id = string.IsNullOrWhiteSpace(gridId) ? "GRID-EXPORT-01" : gridId.Trim(),
                Mode = p.Mode.ToString(),
                Origin = new List<double> { p.OriginX, p.OriginY, p.OriginZ },
                XAxis = new DslAxisXSpec
                {
                    StartNumber = p.XStartNumber,
                    Step = p.XNumberStep,
                    Digits = p.XNumberDigits,
                    Spacings = p.XSpacings != null ? new List<double>(p.XSpacings) : new List<double>()
                },
                YAxis = new DslAxisYSpec
                {
                    LabelMode = p.YLabelMode.ToString(),
                    StartNumber = p.YStartNumber,
                    Digits = p.YNumberDigits,
                    StartLetter = p.YStartLetter,
                    Step = p.YNumberStep,
                    SkipIoZ = p.YSkipIoZ,
                    Spacings = p.YSpacings != null ? new List<double>(p.YSpacings) : new List<double>()
                },
                Levels = p.Levels != null ? new List<double>(p.Levels) : new List<double>(),
                LevelLabels = p.LevelLabels != null ? new List<string>(p.LevelLabels) : new List<string>(),
                SlopePercent = p.SlopePercent,
                SlopeDirection = p.SlopeDirection.ToString(),
                DrawBubbles = p.DrawBubbles,
                BubbleRadius = p.BubbleRadius,
                LabelTextHeight = p.LabelTextHeight,
                Extension = p.Extension
            };
        }

        public static DslConnectionSpec FromConnectionInput(
            string nodeId,
            ConnectionDesignInput input,
            double originX,
            double originY,
            double originZ,
            double[] mainAxis,
            double[] secondaryAxis,
            string mainRefNodeId = null,
            string secondaryRefNodeId = null)
        {
            if (input == null) return null;
            return new DslConnectionSpec
            {
                Id = string.IsNullOrWhiteSpace(nodeId) ? "CN-EXPORT-01" : nodeId.Trim(),
                ConnectionId = input.ConnectionId,
                NodeLabel = input.NodeLabel,
                ConnectionType = input.ConnectionType.ToString(),
                Placement = new DslPlacementSpec
                {
                    Mode = "world",
                    Origin = new List<double> { originX, originY, originZ }
                },
                Frame = new DslConnectionFrameSpec
                {
                    MainAxis = mainAxis != null && mainAxis.Length == 3 ? mainAxis.ToList() : new List<double> { 0, 0, 1 },
                    SecondaryAxis = secondaryAxis != null && secondaryAxis.Length == 3 ? secondaryAxis.ToList() : new List<double> { 1, 0, 0 }
                },
                Members = new DslConnectionMembersSpec
                {
                    MainRef = string.IsNullOrWhiteSpace(mainRefNodeId) ? null : mainRefNodeId,
                    SecondaryRef = string.IsNullOrWhiteSpace(secondaryRefNodeId) ? null : secondaryRefNodeId,
                    MainSection = input.MainSection?.Name,
                    SecondarySection = input.SecondarySection?.Name,
                    MainSteelGrade = input.MainSteelGrade.ToString(),
                    SecondarySteelGrade = input.SecondarySteelGrade.ToString(),
                    PlateSteelGrade = input.PlateSteelGrade.ToString(),
                    IntersectionAngleDeg = input.IntersectionAngleDeg
                },
                Loads = new DslConnectionLoadsSpec
                {
                    ShearKn = input.ShearKn,
                    MomentKnM = input.MomentKnM,
                    AxialKn = input.AxialKn,
                    SeismicIntensity = input.SeismicIntensity,
                    ImportanceFactorGamma0 = input.ImportanceFactorGamma0,
                    SeismicFactorGammaRE = input.SeismicFactorGammaRE
                },
                Detailing = new DslConnectionDetailingSpec
                {
                    PlateThicknessMm = input.PlateThicknessMm,
                    PlateWidthMm = input.PlateWidthMm,
                    PlateHeightMm = input.PlateHeightMm,
                    IsExtendedEndPlate = input.IsExtendedEndPlate,
                    EndPlateTopExtensionMm = input.EndPlateTopExtensionMm,
                    EndPlateBottomExtensionMm = input.EndPlateBottomExtensionMm,
                    HasColumnWebStiffener = input.HasColumnWebStiffener,
                    ColumnStiffenerThicknessMm = input.ColumnStiffenerThicknessMm,
                    HasEndPlateStiffener = input.HasEndPlateStiffener,
                    EndPlateStiffenerThicknessMm = input.EndPlateStiffenerThicknessMm,
                    BoltKind = input.BoltKind.ToString(),
                    BoltGrade = input.BoltGrade.ToString(),
                    BoltDesignation = $"M{input.BoltDiameterMm}",
                    BoltDiameterMm = input.BoltDiameterMm,
                    BoltRows = input.BoltRows,
                    BoltColumns = input.BoltColumns,
                    BoltPitchMm = input.BoltPitchMm,
                    BoltGaugeMm = input.BoltGaugeMm,
                    EdgeDistanceMm = input.EdgeDistanceMm,
                    EndDistanceMm = input.EndDistanceMm,
                    WeldElectrode = input.WeldElectrode.ToString(),
                    WeldQualityGrade = input.WeldQualityGrade.ToString(),
                    IsFlangeFullPenetrationWeld = input.IsFlangeFullPenetrationWeld,
                    WebFilletLegMm = input.WebFilletLegMm,
                    FlangeFilletLegMm = input.FlangeFilletLegMm,
                    IsRectangularTubularJoint = input.IsRectangularTubularJoint,
                    TubularGapMm = input.TubularGapMm,
                    KkOutOfPlaneAngleDeg = input.KkOutOfPlaneAngleDeg,
                    KkLongitudinalGapMm = input.KkLongitudinalGapMm,
                    KkTransverseGapMm = input.KkTransverseGapMm,
                    CastLegCount = input.CastLegCount,
                    CastTransitionRadiusMm = input.CastTransitionRadiusMm,
                    DamperPinDiameterMm = input.DamperPinDiameterMm,
                    DamperPinHoleDiameterMm = input.DamperPinHoleDiameterMm,
                    DamperEarEndDistMm = input.DamperEarEndDistMm,
                    URibCutoutKind = input.URibCutoutKind.ToString(),
                    DeckPlateThicknessMm = input.DeckPlateThicknessMm,
                    URibCutoutRadiusMm = input.URibCutoutRadiusMm,
                    XBraceCrossingClearanceMm = input.XBraceCrossingClearanceMm,
                    XBraceCrossingAngleDeg = input.XBraceCrossingAngleDeg
                }
            };
        }
    }
}
