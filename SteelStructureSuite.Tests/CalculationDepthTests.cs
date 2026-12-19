using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class CalculationDepthTests
    {
        private static readonly HashSet<ParametricStructureType> Special8Types = new HashSet<ParametricStructureType>
        {
            ParametricStructureType.SpaceGridTruss,
            ParametricStructureType.BoxGirderBeam,
            ParametricStructureType.LatticeLacedColumn,
            ParametricStructureType.PurlinGirtSystem,
            ParametricStructureType.MonorailHoistBeam,
            ParametricStructureType.SteelChimneyStack,
            ParametricStructureType.EquipmentSkidBase,
            ParametricStructureType.SteelSiloHopper
        };

        [Fact]
        public void SteelBoxGirderBridge_ApplySectionProfileIfEligible_DoesNotPolluteGirderHeight_AndPasses()
        {
            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.SteelBoxGirderBridgeSingleCell);
            double originalHeight = input.SectionHeightMm;
            Assert.True(originalHeight >= 1300.0 && originalHeight <= 1500.0,
                "Expected default single-cell steel box girder height ~1400 mm, got " + originalHeight);

            var hn350 = new SectionProfile("HN350x175x7x11", SectionShapeType.HBeam, 350.0, 175.0, 7.0, 11.0);
            Assert.False(ParametricComponentEngineeringService.SupportsSingleProfileSectionOverride(
                ParametricStructureType.SteelBoxGirderBridgeSingleCell));

            ParametricComponentEngineeringService.ApplySectionProfileIfEligible(input, hn350);

            Assert.Equal(originalHeight, input.SectionHeightMm);
            Assert.True(input.SectionHeightMm >= 1300.0 && input.SectionHeightMm <= 1500.0,
                "Girder height should remain at 1400mm scale after ApplySectionProfileIfEligible, got " + input.SectionHeightMm);

            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);
            Assert.NotNull(res);
            Assert.True(res.IsSafe,
                "Single-cell steel box girder bridge should pass without false 213.9% FAIL, max ratio=" + res.MaxUtilizationRatio);
            Assert.True(res.MaxUtilizationRatio < 1.0,
                "Expected MaxUtilizationRatio < 1.0, got " + res.MaxUtilizationRatio);
        }

        [Theory]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge, false)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeSingleCell, false)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeMultiCell, false)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeStreamlined, false)]
        [InlineData(ParametricStructureType.SteelTiedArchBridge, false)]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, false)]
        [InlineData(ParametricStructureType.SteelSiloHopper, false)]
        [InlineData(ParametricStructureType.FlareStackGuyedTower, false)]
        [InlineData(ParametricStructureType.VerticalVesselSkirt, false)]
        [InlineData(ParametricStructureType.VesselSupport, false)]
        [InlineData(ParametricStructureType.PipeShoeSupport, false)]
        [InlineData(ParametricStructureType.SteelPlate, false)]
        [InlineData(ParametricStructureType.PortalFrame, true)]
        [InlineData(ParametricStructureType.LinearSteelMember, true)]
        [InlineData(ParametricStructureType.SteelColumn, true)]
        public void SupportsSingleProfileSectionOverride_MatchesCompositeVsMemberClassification(
            ParametricStructureType type, bool expectedEligible)
        {
            Assert.Equal(expectedEligible, ParametricComponentEngineeringService.SupportsSingleProfileSectionOverride(type));
        }

        [Fact]
        public void SingleProfileMember_ApplySectionProfileIfEligible_UpdatesSectionDimensions()
        {
            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.LinearSteelMember);
            var prof = new SectionProfile("HN400x200x8x13", SectionShapeType.HBeam, 400.0, 200.0, 8.0, 13.0);

            ParametricComponentEngineeringService.ApplySectionProfileIfEligible(input, prof);

            Assert.Equal(400.0, input.SectionHeightMm);
            Assert.Equal(200.0, input.SectionWidthMm);
            Assert.Equal(8.0, input.WebThicknessMm);
            Assert.Equal(13.0, input.FlangeThicknessMm);
        }

        [Fact]
        public void HeatExchangerRackFrame_MultiColumnSpaceFrame_NoFalse144PercentFail()
        {
            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.HeatExchangerRackFrame);
            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);

            Assert.NotNull(res);
            Assert.True(res.IsSafe,
                "HeatExchangerRackFrame should pass as multi-column space frame, got max ratio=" + res.MaxUtilizationRatio);
            Assert.True(res.MaxUtilizationRatio < 1.0,
                "Expected MaxUtilizationRatio < 1.0 (no 144.6% false FAIL), got " + res.MaxUtilizationRatio);

            CalculationStep driftStep = res.Steps.FirstOrDefault(s => s.StepId == "CH-04");
            Assert.NotNull(driftStep);
            Assert.True(driftStep.UtilizationRatio < 1.0,
                "Multi-column frame lateral drift should pass, got ratio=" + driftStep.UtilizationRatio);
            Assert.Contains("多柱", res.DesignSummary["力学简图"]);
        }

        [Fact]
        public void PlatformStair_HandrailPost_VariesWithDiameterParameter_NotHardcoded914()
        {
            ParametricComponentDesignInput defaultInput = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.SpacePlatform);
            ParametricComponentResult defaultRes = ParametricComponentEngineeringService.Execute(defaultInput);
            CalculationStep defaultRail = defaultRes.Steps.FirstOrDefault(s => s.StepId == "PS-04");
            Assert.NotNull(defaultRail);
            Assert.True(Math.Abs(defaultRail.UtilizationRatio - 0.914) > 0.05,
                "Default handrail post should use parameterized Φ48×3.5 instead of hardcoded Φ42×3.5 (91.4%), got " + defaultRail.UtilizationRatio);

            ParametricComponentDesignInput strongerInput = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.SpacePlatform);
            strongerInput.DiameterMm = 60.0;
            strongerInput.WallThicknessMm = 4.0;
            ParametricComponentResult strongerRes = ParametricComponentEngineeringService.Execute(strongerInput);
            CalculationStep strongerRail = strongerRes.Steps.FirstOrDefault(s => s.StepId == "PS-04");
            Assert.NotNull(strongerRail);
            Assert.True(strongerRail.UtilizationRatio < defaultRail.UtilizationRatio - 0.10,
                "Larger handrail post Φ60×4.0 should reduce utilization ratio significantly.");

            ParametricComponentDesignInput slenderInput = ParametricComponentDesignInput.CreateDefaultFor(
                ParametricStructureType.SpacePlatform);
            slenderInput.DiameterMm = 38.0;
            slenderInput.WallThicknessMm = 3.0;
            ParametricComponentResult slenderRes = ParametricComponentEngineeringService.Execute(slenderInput);
            CalculationStep slenderRail = slenderRes.Steps.FirstOrDefault(s => s.StepId == "PS-04");
            Assert.NotNull(slenderRail);
            Assert.True(slenderRail.UtilizationRatio > defaultRail.UtilizationRatio + 0.15,
                "Smaller handrail post Φ38×3.0 should increase utilization ratio significantly.");
        }

        [Fact]
        public void FamilyDepthChecks_ContainRequiredEngineeringClausesAndEnvelopes()
        {
            // 1. Frame: GB 50017 第 6.2.1 / 8.2.1 条 + 柱脚底板与锚栓
            ParametricComponentResult frameRes = ParametricComponentEngineeringService.Execute(
                ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.PortalFrame));
            Assert.Contains(frameRes.Steps, s => s.ClauseReference.Contains("6.2.1"));
            Assert.Contains(frameRes.Steps, s => s.ClauseReference.Contains("8.2.1"));
            Assert.Contains(frameRes.Steps, s => s.Name.Contains("柱脚"));

            // 2. SteelBridge: JTG D60-2015 + 1/4跨包络 + 动态剪力滞 + JTG D64-2015 第 5.4.2 条支座加劲肋
            ParametricComponentResult brgRes = ParametricComponentEngineeringService.Execute(
                ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridge));
            Assert.Contains(brgRes.Steps, s => s.ClauseReference.Contains("JTG D60-2015"));
            Assert.Contains(brgRes.Steps, s => s.StepId == "BRG-ENV");
            Assert.Contains(brgRes.Steps, s => s.StepId == "BRG-STF" && s.ClauseReference.Contains("5.4.2"));

            // 3. Zone: 按子构件逐件验算并汇总包络
            ParametricComponentResult zoneRes = ParametricComponentEngineeringService.Execute(
                ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.PlatformAssembly));
            Assert.Contains(zoneRes.Steps, s => s.StepId == "ZN-06" && s.Name.Contains("包络"));
        }

        [Fact]
        public void All122Types_HaveNonEmptyStepsBomClausesPositiveWeight_BomCheckAndManualReviewWarning()
        {
            Array allTypes = Enum.GetValues(typeof(ParametricStructureType));
            Assert.Equal(156, allTypes.Length);

            foreach (ParametricStructureType type in allTypes)
            {
                ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(type);
                ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);

                Assert.NotNull(res);
                Assert.NotNull(res.Steps);
                Assert.True(res.Steps.Count >= 4, type + " expected >= 4 steps, got " + res.Steps.Count);
                Assert.NotNull(res.BomItems);
                Assert.NotEmpty(res.BomItems);
                Assert.False(string.IsNullOrWhiteSpace(res.GoverningCode), type + " GoverningCode is empty.");
                Assert.True(res.TotalWeightKg > 0.0 && !double.IsNaN(res.TotalWeightKg) && !double.IsInfinity(res.TotalWeightKg),
                    type + " invalid TotalWeightKg: " + res.TotalWeightKg);

                foreach (CalculationStep step in res.Steps)
                {
                    Assert.False(string.IsNullOrWhiteSpace(step.ClauseReference),
                        type + " step " + step.StepId + " has empty ClauseReference.");
                    Assert.False(string.IsNullOrWhiteSpace(step.Formula),
                        type + " step " + step.StepId + " has empty Formula.");
                    Assert.False(string.IsNullOrWhiteSpace(step.Substitution),
                        type + " step " + step.StepId + " has empty Substitution.");
                }

                Assert.False(string.IsNullOrWhiteSpace(res.HtmlReport), type + " HtmlReport is empty.");
                Assert.Contains("人工复核", res.HtmlReport);
                Assert.Contains("注册结构工程师", res.HtmlReport);

                if (!Special8Types.Contains(type))
                {
                    Assert.Contains(res.Steps, s => s.StepId == "BOM-CHK");
                    Assert.Contains(ParametricComponentEngineeringService.ManualReviewWarningText, res.HtmlReport);
                }
            }
        }
    }
}
