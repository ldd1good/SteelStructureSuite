using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class StructureExtensionTests
    {
        public static IEnumerable<object[]> All37ExtendedTypes()
        {
            for (int id = 79; id <= 115; id++)
            {
                yield return new object[] { (ParametricStructureType)id };
            }
        }

        [Fact]
        public void ParametricStructureType_Count_ShouldBe122_WithExactRound3AndBridgeIds()
        {
            var allValues = Enum.GetValues(typeof(ParametricStructureType))
                .Cast<ParametricStructureType>()
                .ToList();

            Assert.Equal(137, allValues.Count);
            Assert.Equal(ParametricStructureType.SingleSlopePortalFrame, (ParametricStructureType)79);
            Assert.Equal(ParametricStructureType.BillboardTrafficPole, (ParametricStructureType)115);
            Assert.Equal(ParametricStructureType.SteelBoxGirderBridge, (ParametricStructureType)116);
            Assert.Equal(ParametricStructureType.SteelTiedArchBridge, (ParametricStructureType)117);
            Assert.Equal(ParametricStructureType.SteelTrussGirderBridge, (ParametricStructureType)118);
            Assert.Equal(ParametricStructureType.SteelBoxGirderBridgeSingleCell, (ParametricStructureType)119);
            Assert.Equal(ParametricStructureType.SteelBoxGirderBridgeMultiCell, (ParametricStructureType)120);
            Assert.Equal(ParametricStructureType.SteelBoxGirderBridgeStreamlined, (ParametricStructureType)121);

            for (int id = 79; id <= 115; id++)
            {
                var t = (ParametricStructureType)id;
                Assert.True(Enum.IsDefined(typeof(ParametricStructureType), t), $"Missing enum ID {id}");
                Assert.True(ParametricComponentEngineeringService.IsRound3ExtendedType(t), $"IsRound3ExtendedType should be true for {t}");
            }
        }

        [Theory]
        [MemberData(nameof(All37ExtendedTypes))]
        public void Execute_All37NewStructures_DefaultInput_ProducesValidWeightBomAndChecks(ParametricStructureType type)
        {
            var input = ParametricComponentEngineeringService.CreateDefaultInputForExtended(type);
            var result = ParametricComponentEngineeringService.Execute(input);

            Assert.NotNull(result);
            Assert.False(string.IsNullOrWhiteSpace(result.ComponentTypeName));
            Assert.False(string.IsNullOrWhiteSpace(result.GoverningCode));
            Assert.True(result.TotalWeightKg > 0.0, $"{type}: TotalWeightKg must be > 0, got {result.TotalWeightKg}");
            Assert.False(double.IsNaN(result.TotalWeightKg) || double.IsInfinity(result.TotalWeightKg));
            Assert.NotNull(result.BomItems);
            Assert.NotEmpty(result.BomItems);
            Assert.All(result.BomItems, item =>
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Name));
                Assert.True(item.Quantity > 0);
                Assert.True(item.TotalWeightKg > 0.0);
            });
            Assert.NotNull(result.Steps);
            Assert.NotEmpty(result.Steps);
            Assert.All(result.Steps, step =>
            {
                Assert.False(string.IsNullOrWhiteSpace(step.Name));
                Assert.False(string.IsNullOrWhiteSpace(step.ClauseReference));
                Assert.False(double.IsNaN(step.UtilizationRatio) || double.IsInfinity(step.UtilizationRatio));
            });
            Assert.NotNull(result.Review);
            Assert.NotEmpty(result.Review.Findings);
            Assert.False(string.IsNullOrWhiteSpace(result.HtmlReport));
            Assert.False(string.IsNullOrWhiteSpace(result.DxfContent));
        }

        [Theory]
        [MemberData(nameof(All37ExtendedTypes))]
        public void Execute_All37NewStructures_BareInput_NoExceptionAndSafeFallback(ParametricStructureType type)
        {
            var input = new ParametricComponentDesignInput
            {
                ComponentId = $"T-{(int)type}",
                ComponentType = type,
                SpanMm = 0,
                WidthMm = 0,
                HeightMm = 0,
                SectionHeightMm = 0,
                SectionWidthMm = 0,
                WebThicknessMm = 0,
                FlangeThicknessMm = 0,
                DiameterMm = 0,
                WallThicknessMm = 0
            };

            var result = ParametricComponentEngineeringService.Execute(input);

            Assert.NotNull(result);
            Assert.True(result.TotalWeightKg > 0.0, $"{type}: Bare input fallback TotalWeightKg must be > 0");
            Assert.NotEmpty(result.BomItems);
            Assert.NotEmpty(result.Steps);
            Assert.NotEmpty(result.Review.Findings);
        }
    }
}
