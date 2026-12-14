using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ConnectionExtensionAndSvgTests
    {
        [Fact]
        public void ConnectionTypeEnum_ContainsAll32ValuesWithExactIds()
        {
            var allValues = Enum.GetValues(typeof(ConnectionType)).Cast<ConnectionType>().ToList();
            Assert.Equal(46, allValues.Count);

            var expectedNewTypes = new Dictionary<int, string>
            {
                [12] = nameof(ConnectionType.BeamColumnFlushEndPlate),
                [13] = nameof(ConnectionType.BeamColumnFlangePlateMoment),
                [14] = nameof(ConnectionType.BeamColumnRbsDogbone),
                [15] = nameof(ConnectionType.ColumnBasePinned),
                [16] = nameof(ConnectionType.ColumnBaseEncased),
                [17] = nameof(ConnectionType.ColumnBaseSocket),
                [18] = nameof(ConnectionType.ColumnBaseShearKey),
                [19] = nameof(ConnectionType.BeamSpliceEndPlate),
                [20] = nameof(ConnectionType.BeamCantileverSplice),
                [21] = nameof(ConnectionType.BracePinConnection),
                [22] = nameof(ConnectionType.BraceBrbConnection),
                [23] = nameof(ConnectionType.PurlinCzLapConnection),
                [24] = nameof(ConnectionType.PurlinKneeBraceConnection),
                [25] = nameof(ConnectionType.CraneBrakePlateConnection),
                [26] = nameof(ConnectionType.CraneRailClampStop),
                [27] = nameof(ConnectionType.TubularYXJointWelded),
                [28] = nameof(ConnectionType.SpaceGridSphereNode),
                [29] = nameof(ConnectionType.PipeFlangeBolted),
                [30] = nameof(ConnectionType.WebStiffenerRibDetail),
                [31] = nameof(ConnectionType.EmbeddedAnchorPlate),
                [32] = nameof(ConnectionType.BoxColumnThroughDiaphragm),
                [33] = nameof(ConnectionType.BoxColumnInternalDiaphragmESW),
                [34] = nameof(ConnectionType.BeamColumnWeakAxisMoment),
                [35] = nameof(ConnectionType.BeamColumnHaunchedMoment),
                [36] = nameof(ConnectionType.BeamWebOpeningReinforced),
                [37] = nameof(ConnectionType.CfstColumnRingPlate),
                [38] = nameof(ConnectionType.ColumnSectionTransitionSplice),
                [39] = nameof(ConnectionType.RhsDirectWeldedJoint),
                [40] = nameof(ConnectionType.SpaceGridWeldedHollowSphere),
                [41] = nameof(ConnectionType.SpaceGridBoltedSphere),
                [42] = nameof(ConnectionType.BeamToBeamCopeSupport),
                [43] = nameof(ConnectionType.EccentricBraceLinkStiffener),
                [44] = nameof(ConnectionType.SteelBearingPlateSupport),
                [45] = nameof(ConnectionType.PurlinGirtBracketPlate),
            };

            foreach (var kv in expectedNewTypes)
            {
                ConnectionType val = (ConnectionType)kv.Key;
                Assert.Equal(kv.Value, val.ToString());
                Assert.True(ExtendedConnectionCalculationService.CanHandle(val), $"Calc CanHandle failed for {val}");
                Assert.True(ExtendedConnectionDrawingBuilder.CanHandle(val), $"Drawing CanHandle failed for {val}");
            }

            for (int id = 0; id <= 5; id++)
            {
                ConnectionType val = (ConnectionType)id;
                Assert.False(ExtendedConnectionCalculationService.CanHandle(val));
                Assert.False(ExtendedConnectionDrawingBuilder.CanHandle(val));
            }
        }

        public static IEnumerable<object[]> All32ConnectionTypes()
        {
            foreach (ConnectionType type in Enum.GetValues(typeof(ConnectionType)))
            {
                yield return new object[] { type };
            }
        }

        [Theory]
        [MemberData(nameof(All32ConnectionTypes))]
        public void Pipeline_Execute_All32ConnectionTypes_ProduceCompleteEngineeringDeliverablesAndValidSvg(ConnectionType type)
        {
            ConnectionDesignInput input = CreateSampleInput(type);
            ConnectionDetailingPackage pkg = ConnectionDetailingPipeline.Execute(input);

            Assert.NotNull(pkg);
            Assert.NotNull(pkg.Calculation);
            Assert.NotNull(pkg.Review);
            Assert.NotNull(pkg.DrawingSheet);

            // 1. Calculation & BOM
            Assert.True(pkg.Calculation.Steps.Count > 0, $"{type}: Calculation.Steps should not be empty.");
            Assert.True(pkg.Calculation.PlateParts.Count > 0, $"{type}: PlateParts should not be empty.");
            Assert.True(pkg.Calculation.TotalPlateWeightKg > 0, $"{type}: TotalPlateWeightKg should be > 0.");
            Assert.False(double.IsNaN(pkg.Calculation.MaxUtilizationRatio), $"{type}: MaxUtilizationRatio is NaN.");
            Assert.False(double.IsInfinity(pkg.Calculation.MaxUtilizationRatio), $"{type}: MaxUtilizationRatio is Infinity.");
            Assert.True(pkg.Calculation.MaxUtilizationRatio > 0, $"{type}: MaxUtilizationRatio should be > 0.");

            // 2. Normative Review
            Assert.True(pkg.Review.Findings.Count > 0, $"{type}: Review.Findings should not be empty.");

            // 3. 2D Drawing Sheet & DXF
            int entityCount = pkg.DrawingSheet.Lines.Count + pkg.DrawingSheet.Polylines.Count + pkg.DrawingSheet.Circles.Count;
            Assert.True(entityCount > 20, $"{type}: DrawingSheet entity count too low ({entityCount}).");
            Assert.False(string.IsNullOrWhiteSpace(pkg.DxfContent), $"{type}: DxfContent is empty.");
            Assert.Contains("EOF", pkg.DxfContent);

            // 4. Reports & Embedded Engineering SVG（用户侧只输出 HTML）
            Assert.False(string.IsNullOrWhiteSpace(pkg.HtmlReport), $"{type}: HtmlReport is empty.");
            Assert.Contains("<svg", pkg.HtmlReport);
            Assert.Contains("#FFFFFF", pkg.HtmlReport);
            Assert.Contains("#1B365D", pkg.HtmlReport);
            Assert.Contains("零件号", pkg.HtmlReport);
            Assert.Contains("材质", pkg.HtmlReport);
            Assert.Contains("数量", pkg.HtmlReport);
            Assert.Contains("板厚", pkg.HtmlReport);

            // Verify every plate part SVG renders real contour + dimensions + title block
            foreach (ConnectionPlatePart part in pkg.Calculation.PlateParts)
            {
                string svg = ConnectionReportService.BuildPlatePartSvg(part);
                Assert.Contains("<svg", svg);
                Assert.Contains("fill=\"#FFFFFF\"", svg);
                Assert.Contains("#1B365D", svg);
                Assert.Contains(part.PartMark, svg);
                Assert.Contains("t = ", svg);
                Assert.True(
                    svg.Contains("<polygon ") || svg.Contains("<circle ") || svg.Contains("<rect "),
                    $"{type}/{part.PartMark}: SVG missing geometric contour.");
                if (part.Holes != null && part.Holes.Count > 0)
                {
                    Assert.Contains("<circle ", svg);
                    Assert.Contains("<line ", svg);
                }
            }
        }

        [Fact]
        public void BuildPlatePartSvg_SupportsRectPolygonCircularFlangeAndCutoutWithExactBomConsistency()
        {
            // 1. Rectangular end plate
            var rectPart = new ConnectionPlatePart
            {
                PartMark = "PL-RECT-1",
                Role = "平齐端板",
                SteelGrade = SteelGrade.Q355,
                ThicknessMm = 20,
                WidthMm = 220,
                LengthMm = 400,
                Quantity = 2,
                Holes = new List<BoltHole2D>
                {
                    new BoltHole2D(55, 70, 22),
                    new BoltHole2D(165, 70, 22),
                    new BoltHole2D(55, 330, 22),
                    new BoltHole2D(165, 330, 22)
                }
            };
            string rectSvg = ConnectionReportService.BuildPlatePartSvg(rectPart);
            Assert.Contains("fill=\"#FFFFFF\"", rectSvg);
            Assert.Contains("#1B365D", rectSvg);
            Assert.Contains("B = 220", rectSvg);
            Assert.Contains("L = 400", rectSvg);
            Assert.Contains("4-Ø22", rectSvg);
            Assert.Contains("t = 20 mm", rectSvg);
            Assert.Contains("PL-RECT-1", rectSvg);
            Assert.Contains("Q355", rectSvg);

            // 2. Chamfered gusset polygon
            var gussetPart = new ConnectionPlatePart
            {
                PartMark = "PL-GUS-1",
                Role = "切角节点板",
                SteelGrade = SteelGrade.Q355,
                ThicknessMm = 16,
                WidthMm = 380,
                LengthMm = 420,
                Quantity = 1,
                ShapeKind = "Polygon",
                OutlinePolygon = new List<Point2D>
                {
                    new Point2D(0, 0),
                    new Point2D(380, 0),
                    new Point2D(380, 200),
                    new Point2D(190, 420),
                    new Point2D(0, 420)
                },
                Holes = new List<BoltHole2D>
                {
                    new BoltHole2D(150, 150, 24),
                    new BoltHole2D(230, 230, 24)
                }
            };
            string gussetSvg = ConnectionReportService.BuildPlatePartSvg(gussetPart);
            Assert.Contains("<polygon ", gussetSvg);
            Assert.Contains("2-Ø24", gussetSvg);
            Assert.Contains("t = 16 mm", gussetSvg);
            Assert.Contains("PL-GUS-1", gussetSvg);

            // 3. Circular annular pipe flange
            var flangePart = new ConnectionPlatePart
            {
                PartMark = "PL-FLG-1",
                Role = "圆管环形法兰盘",
                SteelGrade = SteelGrade.Q355,
                ThicknessMm = 22,
                WidthMm = 380,
                LengthMm = 380,
                Quantity = 2,
                ShapeKind = "CircularFlange",
                OuterDiameterMm = 380,
                InnerDiameterMm = 219,
                BoltCircleDiameterMm = 310
            };
            for (int i = 0; i < 8; i++)
            {
                double ang = 2.0 * Math.PI * i / 8;
                flangePart.Holes.Add(new BoltHole2D(190 + Math.Cos(ang) * 155, 190 + Math.Sin(ang) * 155, 22));
            }
            string flangeSvg = ConnectionReportService.BuildPlatePartSvg(flangePart);
            Assert.Contains("<circle ", flangeSvg);
            Assert.Contains("ØD = 380", flangeSvg);
            Assert.Contains("Ød = 219", flangeSvg);
            Assert.Contains("PCD", flangeSvg);
            Assert.Contains("8-Ø22", flangeSvg);
            Assert.Contains("t = 22 mm", flangeSvg);

            // 4. Cutout / slotted plate
            var cutoutPart = new ConnectionPlatePart
            {
                PartMark = "PL-CUT-1",
                Role = "带开槽端板",
                SteelGrade = SteelGrade.Q355,
                ThicknessMm = 18,
                WidthMm = 260,
                LengthMm = 440,
                Quantity = 1,
                CutoutPolygon = new List<Point2D>
                {
                    new Point2D(90, 170),
                    new Point2D(170, 170),
                    new Point2D(170, 270),
                    new Point2D(90, 270)
                },
                Holes = new List<BoltHole2D>
                {
                    new BoltHole2D(50, 60, 22),
                    new BoltHole2D(210, 60, 22),
                    new BoltHole2D(50, 380, 22),
                    new BoltHole2D(210, 380, 22)
                }
            };
            string cutoutSvg = ConnectionReportService.BuildPlatePartSvg(cutoutPart);
            Assert.Contains("<polygon ", cutoutSvg);
            Assert.Contains("4-Ø22", cutoutSvg);
            Assert.Contains("PL-CUT-1", cutoutSvg);
            Assert.Contains("B = 260", cutoutSvg);
            Assert.Contains("L = 440", cutoutSvg);
        }

        private static ConnectionDesignInput CreateSampleInput(ConnectionType type)
        {
            var input = new ConnectionDesignInput
            {
                ConnectionId = $"JD-{(int)type:D2}",
                NodeLabel = type.ToString(),
                ConnectionType = type,
                MainSection = new SectionProfile { Name = "HW350x350x12x19", Shape = SectionShapeType.HBeam, H = 350, B = 350, Tw = 12, Tf = 19 },
                SecondarySection = new SectionProfile { Name = "HN450x200x9x14", Shape = SectionShapeType.HBeam, H = 450, B = 200, Tw = 9, Tf = 14 },
                MainSteelGrade = SteelGrade.Q355,
                SecondarySteelGrade = SteelGrade.Q355,
                PlateSteelGrade = SteelGrade.Q355,
                ShearKn = 160,
                MomentKnM = 150,
                AxialKn = 120,
                PlateThicknessMm = 20,
                PlateWidthMm = 240,
                PlateHeightMm = 420,
                BoltDiameterMm = 20,
                BoltRows = 4,
                BoltColumns = 2,
                BoltPitchMm = 75,
                BoltGaugeMm = 110,
                EdgeDistanceMm = 45,
                EndDistanceMm = 45,
                ConcreteGrade = "C30",
                AnchorBoltDiameterMm = 24,
                AnchorBoltCount = 4,
                IntersectionAngleDeg = 45.0,
                EmbeddedDepthMm = 900
            };

            if (type == ConnectionType.TubularKTJointWelded
                || type == ConnectionType.TubularYXJointWelded
                || type == ConnectionType.SpaceGridSphereNode
                || type == ConnectionType.PipeFlangeBolted)
            {
                input.MainSection = new SectionProfile { Name = "P273x10", Shape = SectionShapeType.PipeTube, H = 273, B = 273, Tw = 10, Tf = 10 };
                input.SecondarySection = new SectionProfile { Name = "P159x8", Shape = SectionShapeType.PipeTube, H = 159, B = 159, Tw = 8, Tf = 8 };
                input.PlateWidthMm = 380;
                input.PlateHeightMm = 380;
            }
            else if (type == ConnectionType.ColumnBasePlate
                || type == ConnectionType.ColumnBaseEmbedded
                || type == ConnectionType.ColumnBasePinned
                || type == ConnectionType.ColumnBaseEncased
                || type == ConnectionType.ColumnBaseSocket
                || type == ConnectionType.ColumnBaseShearKey)
            {
                input.AxialKn = -1200;
                input.PlateWidthMm = 500;
                input.PlateHeightMm = 500;
                input.PlateThicknessMm = 26;
            }

            return input;
        }
    }
}
