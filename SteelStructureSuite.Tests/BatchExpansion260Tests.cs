using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Export;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class BatchExpansion260Tests
    {
        [Theory]
        [InlineData(ConnectionType.BoxColumnThroughDiaphragm)]
        [InlineData(ConnectionType.BoxColumnInternalDiaphragmESW)]
        [InlineData(ConnectionType.BeamColumnWeakAxisMoment)]
        [InlineData(ConnectionType.BeamColumnHaunchedMoment)]
        [InlineData(ConnectionType.BeamWebOpeningReinforced)]
        [InlineData(ConnectionType.CfstColumnRingPlate)]
        [InlineData(ConnectionType.ColumnSectionTransitionSplice)]
        [InlineData(ConnectionType.RhsDirectWeldedJoint)]
        [InlineData(ConnectionType.SpaceGridWeldedHollowSphere)]
        [InlineData(ConnectionType.SpaceGridBoltedSphere)]
        [InlineData(ConnectionType.BeamToBeamCopeSupport)]
        [InlineData(ConnectionType.EccentricBraceLinkStiffener)]
        [InlineData(ConnectionType.SteelBearingPlateSupport)]
        [InlineData(ConnectionType.PurlinGirtBracketPlate)]
        public void Extended14Connections_CalculateAndSchematic_Valid(ConnectionType type)
        {
            var input = new ConnectionDesignInput
            {
                ConnectionType = type,
                ShearKn = 150,
                MomentKnM = 120,
                AxialKn = 200
            };
            var res = ExtendedConnectionCalculationService.Calculate(input);
            Assert.NotNull(res);
            Assert.NotEmpty(res.Steps);
            Assert.NotEmpty(res.PlateParts);

            var entry = ComponentStandardRegistry.GetByConnectionType(type);
            Assert.NotNull(entry);
            Assert.False(string.IsNullOrWhiteSpace(entry.CommandName));
        }

        [Fact]
        public void WebOpening_ExceedingHalfDepth_TriggersFailTrafficLight()
        {
            var input = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.BeamWebOpeningReinforced,
                MainSection = new SectionProfile("HN500x200x10x16", SectionShapeType.HBeam, 500, 200, 10, 16),
                OpeningShape = WebOpeningShape.Circular,
                OpeningWidthMm = 320.0, // > 0.5 * 500 = 250mm
                OpeningDistFromEndMm = 600.0
            };
            var res = ExtendedConnectionCalculationService.Calculate(input);
            Assert.Contains(res.Steps, s => s.StepId == "WOP-01" && s.Status == CheckSeverity.Fail);
        }

        [Theory]
        [InlineData(ParametricStructureType.SlabSpiralStair)]
        [InlineData(ParametricStructureType.GratingPlateLayout)]
        [InlineData(ParametricStructureType.RoofAccessLadder)]
        [InlineData(ParametricStructureType.AngleSteelRoofTruss)]
        [InlineData(ParametricStructureType.SteelTransferGirderTruss)]
        [InlineData(ParametricStructureType.RoofSkylightFrame)]
        [InlineData(ParametricStructureType.SteppedLatticeColumn)]
        [InlineData(ParametricStructureType.CraneTrussGirderBrake)]
        [InlineData(ParametricStructureType.SphericalTankLegSupport)]
        [InlineData(ParametricStructureType.TransmissionLineTower)]
        [InlineData(ParametricStructureType.SteelConcreteCompositeGirderBridge)]
        [InlineData(ParametricStructureType.SteelBridgePierCapBeam)]
        [InlineData(ParametricStructureType.BulkTransferStationFrame)]
        [InlineData(ParametricStructureType.BoilerSteelFrame)]
        [InlineData(ParametricStructureType.OffshoreJacketFoundation)]
        [InlineData(ParametricStructureType.TubularTransmissionTower500kV)]
        [InlineData(ParametricStructureType.SubstationGantry500kV)]
        [InlineData(ParametricStructureType.GantryEndColumn500kV)]
        [InlineData(ParametricStructureType.GantryMidColumn500kV)]
        [InlineData(ParametricStructureType.GantryLatticeBeam500kV)]
        [InlineData(ParametricStructureType.GantryBeamWalkway500kV)]
        [InlineData(ParametricStructureType.GantryGroundWirePost500kV)]
        [InlineData(ParametricStructureType.TaperedLightningRod500kV)]
        [InlineData(ParametricStructureType.GantryAccessLadder500kV)]
        public void Extended15Structures_GeometryAndCalculation_Valid(ParametricStructureType type)
        {
            var segs = ExtendedComponentGeometryHelper.BuildComponentMemberSegments(type, 12000, 6000, 6000, 6);
            Assert.NotEmpty(segs);
            Assert.All(segs, s =>
            {
                Assert.False(double.IsNaN(s.X0 + s.Y0 + s.Z0 + s.X1 + s.Y1 + s.Z1));
            });

            var entry = ComponentStandardRegistry.GetByStructureType(type);
            Assert.NotNull(entry);
            Assert.False(string.IsNullOrWhiteSpace(entry.CommandName));
        }

        [Fact]
        public void SectionCatalog_ContainsCastellatedCorrugatedAndCraneRails()
        {
            var qu80 = SectionCatalogService.GetByName("QU80");
            Assert.NotNull(qu80);
            Assert.Equal(SectionShapeType.CraneRail, qu80.Shape);
            Assert.True(qu80.AreaCm2 > 50.0);
            Assert.True(qu80.UnitWeightKgPerM > 50.0);

            var ch = SectionCatalogService.GetByName("CH600x220x10x15");
            Assert.NotNull(ch);
            Assert.Equal(SectionShapeType.CastellatedHBeam, ch.Shape);
            Assert.True(ch.AreaCm2 > 40.0);

            var cwh = SectionCatalogService.GetByName("CWH700x250x4x14");
            Assert.NotNull(cwh);
            Assert.Equal(SectionShapeType.CorrugatedWebHBeam, cwh.Shape);
            Assert.True(cwh.UnitWeightKgPerM > 50.0);
        }

        [Fact]
        public void DstvNcExport_GeneratesValidNc1AndPipeUnfold()
        {
            var sec = new SectionProfile("HN400x200x8x13", SectionShapeType.HBeam, 400, 200, 8, 13);
            string nc1 = DstvNcExportService.BuildNc1Content(
                "KL-1", "Q355B", sec, 6000.0, 2,
                holes: new[] { new DstvNcExportService.DstvHoleSpec { Face = "v", XMm = 120.0, YMm = 200.0, DiameterMm = 22.0 } },
                openings: new[] { new DstvNcExportService.DstvInnerOpeningSpec { Face = "v", CenterXMm = 1500.0, CenterYMm = 200.0, WidthMm = 180.0, HeightMm = 180.0 } });

            Assert.Contains("ST", nc1);
            Assert.Contains("KL-1", nc1);
            Assert.Contains("AK", nc1);
            Assert.Contains("IK", nc1);
            Assert.Contains("BO", nc1);
            Assert.Contains("120.00", nc1);
            Assert.Contains("22.00", nc1);
            Assert.Contains("EN", nc1);

            var pts = DstvNcExportService.ComputePipeIntersectionUnfold(325.0, 159.0, 60.0, 24);
            Assert.Equal(25, pts.Count);
            Assert.Equal(0.0, pts[0].Item1);
        }
    }
}
