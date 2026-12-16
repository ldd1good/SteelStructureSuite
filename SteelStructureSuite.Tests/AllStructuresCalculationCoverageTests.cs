using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class AllStructuresCalculationCoverageTests
    {
        [Fact]
        public void All119StructureTypes_AreSupported_MappedToAll9Families_AndExecuteCleanly()
        {
            Array values = Enum.GetValues(typeof(ParametricStructureType));
            Assert.Equal(146, values.Length);

            var usedFamilies = new HashSet<CalculationFamily>();

            foreach (ParametricStructureType t in values)
            {
                Assert.True(ParametricComponentEngineeringService.Supports(t), "Supports(" + t + ") should be true.");

                CalculationFamily family = ParametricComponentEngineeringService.GetFamily(t);
                Assert.True(Enum.IsDefined(typeof(CalculationFamily), family), "Invalid family for " + t);
                usedFamilies.Add(family);

                ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(t);
                Assert.NotNull(input);
                Assert.Equal(t, input.ComponentType);

                ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);
                Assert.NotNull(res);
                Assert.True(res.Steps != null && res.Steps.Count >= 4,
                    t + " expected >= 4 steps, got " + (res.Steps == null ? 0 : res.Steps.Count));
                Assert.NotNull(res.BomItems);
                Assert.NotEmpty(res.BomItems);
                foreach (ComponentBomItem item in res.BomItems)
                {
                    Assert.True(item.Quantity > 0, t + " BOM item quantity <= 0: " + item.Name);
                    Assert.True(item.TotalWeightKg > 0.0, t + " BOM item TotalWeightKg <= 0: " + item.Name);
                }

                Assert.True(res.TotalWeightKg > 0.0 && !double.IsNaN(res.TotalWeightKg) && !double.IsInfinity(res.TotalWeightKg),
                    t + " invalid TotalWeightKg: " + res.TotalWeightKg);
                Assert.False(string.IsNullOrWhiteSpace(res.GoverningCode), t + " GoverningCode is empty.");
                Assert.True(!double.IsNaN(res.MaxUtilizationRatio) && !double.IsInfinity(res.MaxUtilizationRatio) && res.MaxUtilizationRatio >= 0.0,
                    t + " invalid MaxUtilizationRatio: " + res.MaxUtilizationRatio);
                Assert.NotNull(res.DrawingSheet);
                Assert.False(string.IsNullOrWhiteSpace(res.DxfContent), t + " DxfContent is empty.");
                Assert.False(string.IsNullOrWhiteSpace(res.HtmlReport), t + " HtmlReport is empty.");
            }

            Assert.Equal(9, usedFamilies.Count);
            Assert.False(ParametricComponentEngineeringService.Supports((ParametricStructureType)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ParametricComponentEngineeringService.GetFamily((ParametricStructureType)(-1)));
        }

        [Theory]
        [InlineData(ParametricStructureType.PortalFrame)]
        [InlineData(ParametricStructureType.SpacePlatform)]
        [InlineData(ParametricStructureType.SteelPlate)]
        [InlineData(ParametricStructureType.VesselSupport)]
        [InlineData(ParametricStructureType.SubstationGantryFrame)]
        [InlineData(ParametricStructureType.PlatformAssembly)]
        [InlineData(ParametricStructureType.ConveyorGalleryTruss)]
        [InlineData(ParametricStructureType.PipeCantileverSupport)]
        [InlineData(ParametricStructureType.PipeSpringHanger)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge)]
        [InlineData(ParametricStructureType.SteelTiedArchBridge)]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge)]
        public void ExtremeOrZeroInputs_NeverProduceNaNInfinityOrNegativeWeight(ParametricStructureType type)
        {
            var extremeInput = new ParametricComponentDesignInput
            {
                ComponentId = "EXT-01",
                ComponentType = type,
                SpanMm = -500.0,
                WidthMm = 0.0,
                HeightMm = -10.0,
                SectionHeightMm = 0.0,
                SectionWidthMm = -20.0,
                WebThicknessMm = 0.0,
                FlangeThicknessMm = 5000.0,
                DiameterMm = 10.0,
                WallThicknessMm = 999.0,
                UniformLoadKnPerM = -5.0,
                AreaLoadKnPerM2 = 0.0,
                ConcentratedLoadKn = -100.0,
                WindPressureKnPerM2 = -1.0,
                GridCountX = 0,
                GridCountY = -3
            };

            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(extremeInput);
            Assert.NotNull(res);
            Assert.True(res.TotalWeightKg > 0.0 && !double.IsNaN(res.TotalWeightKg) && !double.IsInfinity(res.TotalWeightKg));
            Assert.True(!double.IsNaN(res.MaxUtilizationRatio) && !double.IsInfinity(res.MaxUtilizationRatio) && res.MaxUtilizationRatio >= 0.0);
            Assert.True(res.Steps.Count >= 4);
        }
    }
}
