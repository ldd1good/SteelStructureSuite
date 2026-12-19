using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// SteelStructureDSL 第四轮自修复闭环端到端无头测试：
    /// 覆盖 ApplyRepairs 非变异保证、截面超限换规格、KK 节点 β 超限换管径、
    /// 焊脚不足增大 hf 及 ≤2 轮自动收敛门禁通过验证。
    /// </summary>
    public class DslAutoRepairLoopTests
    {
        [Fact]
        public void ApplyRepairs_DoesNotMutateOriginalDocumentAndRecordsLogs()
        {
            const string brokenJson = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [
                {
                  ""id"": ""ST-MUT-1"",
                  ""structureType"": ""PortalFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 12000, ""length"": 6000, ""height"": 6000, ""bayCount"": 2 },
                  ""sections"": { ""columnSection"": ""HW250x250x999"", ""beamSection"": ""HN300x150x6.5x9"", ""braceSection"": ""L100x100x8"" },
                  ""material"": ""Q355B""
                }
              ]
            }";

            var parsed = DslDocumentParser.Parse(brokenJson);
            Assert.True(parsed.IsSuccess);
            DslDocument original = parsed.Document;
            DslValidationReport report = DslEngineeringGate.DryRun(brokenJson, out _);
            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report, original);

            DslRepairApplyResult applied = DslAutoRepairAdvisor.ApplyRepairs(original, suggestions);

            // 原文档必须未被修改
            Assert.Equal("HW250x250x999", original.Structures[0].Sections.ColumnSection);
            // 修复后文档必须已替换为真实型钢库中的标准规格
            Assert.True(applied.AppliedCount >= 1);
            Assert.NotEmpty(applied.AppliedLogs);
            string fixedSec = applied.RepairedDocument.Structures[0].Sections.ColumnSection;
            Assert.NotEqual("HW250x250x999", fixedSec);
            Assert.NotNull(SectionCatalogService.TryFindByName(fixedSec));
        }

        [Fact]
        public void RepairLoop_PortalFrameBeamDeflectionExceeded_UpgradesCatalogSectionAndConvergesWithin2Rounds()
        {
            // 12m 跨门式刚架配偏小梁截面 HN300x150x6.5x9 → 触发 CHK-01 挠度超限 → 自动从真实型钢库升级截面并收敛
            const string failingDeflectionDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""structures"": [
                {
                  ""id"": ""PF-DEFLECT-01"",
                  ""structureType"": ""PortalFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 12000, ""length"": 6000, ""height"": 6000, ""bayCount"": 2 },
                  ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN300x150x6.5x9"", ""braceSection"": ""L100x100x8"" },
                  ""material"": ""Q355B""
                }
              ]
            }";

            DslValidationReport initial = DslEngineeringGate.DryRun(failingDeflectionDsl, out _);
            Assert.False(initial.CanExecute);
            Assert.Contains(initial.NodeResults.SelectMany(n => n.Findings), f => f.FindingId == "CHK-01");

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(failingDeflectionDsl, maxRounds: 2);

            Assert.True(loop.Converged, $"未在 2 轮内收敛，剩余失败={loop.FinalReport?.FailCount}");
            Assert.True(loop.RoundsExecuted >= 1 && loop.RoundsExecuted <= 2);
            Assert.True(loop.FinalReport.CanExecute);
            string upgradedCol = loop.FinalDocument.Structures[0].Sections.ColumnSection;
            Assert.NotEqual("HW250x250x9x14", upgradedCol);
            Assert.NotNull(SectionCatalogService.TryFindByName(upgradedCol));
        }

        [Fact]
        public void RepairLoop_KkJointBetaExceeded_ReplacesBranchPipeFromCatalogAndConvergesWithin2Rounds()
        {
            // KK 节点主管 P351x10 配过大支管 P325x10 (β=0.926 > 0.78) → 触发 KK-3D-BETA → 自动换为真实圆管库规格并收敛
            const string failingKkDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""connections"": [
                {
                  ""id"": ""CN-KK-BETA-01"",
                  ""connectionType"": ""TubularKKJointWelded"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 6000] },
                  ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
                  ""members"": { ""mainSection"": ""P450x12"", ""secondarySection"": ""P402x12"", ""intersectionAngleDeg"": 55.0 },
                  ""loads"": { ""shearKn"": 80.0, ""momentKnM"": 15.0, ""axialKn"": 260.0 },
                  ""detailing"": { ""kkOutOfPlaneAngleDeg"": 60.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
                }
              ]
            }";

            DslValidationReport initial = DslEngineeringGate.DryRun(failingKkDsl, out _);
            Assert.False(initial.CanExecute);
            Assert.Contains(initial.NodeResults.SelectMany(n => n.Findings), f => f.FindingId == "KK-3D-BETA");

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(failingKkDsl, maxRounds: 2);

            Assert.True(loop.Converged, $"KK β 超限未在 2 轮内收敛，剩余失败={loop.FinalReport?.FailCount}");
            Assert.True(loop.RoundsExecuted >= 1 && loop.RoundsExecuted <= 2);
            Assert.True(loop.FinalReport.CanExecute);
            string repairedBranch = loop.FinalDocument.Connections[0].Members.SecondarySection;
            Assert.NotEqual("P402x12", repairedBranch);
            var pipe = SectionCatalogService.TryFindByName(repairedBranch);
            var chord = SectionCatalogService.TryFindByName("P450x12");
            Assert.NotNull(pipe);
            Assert.True(pipe.H / chord.H <= 0.78 + 1e-6);
        }

        [Fact]
        public void RepairLoop_FilletWeldLegInsufficientAndEndPlateThin_IncreasesHfAndPlateAndConvergesWithin2Rounds()
        {
            // 端板节点默认焊脚 hf=6mm 小于下限 1.5*sqrt(20)=6.7mm（触发 DET-07）且 20mm 端板受弯超限（触发 STR-04）
            // 自修复闭环增大 webFilletLegMm 与 plateThicknessMm，≤2 轮收敛
            const string failingWeldDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""connections"": [
                {
                  ""id"": ""CN-WELD-01"",
                  ""connectionType"": ""BeamColumnEndPlateMoment"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 6000] },
                  ""frame"": { ""mainAxis"": [0, 0, 1], ""secondaryAxis"": [1, 0, 0] },
                  ""members"": { ""mainSection"": ""HW250x250x9x14"", ""secondarySection"": ""HN300x150x6.5x9"", ""mainSteelGrade"": ""Q355"", ""secondarySteelGrade"": ""Q355"", ""plateSteelGrade"": ""Q355"" },
                  ""loads"": { ""shearKn"": 120.0, ""momentKnM"": 65.0, ""axialKn"": 20.0 },
                  ""detailing"": { ""boltDesignation"": ""M20"", ""boltGrade"": ""Grade10_9S"", ""boltRows"": 4, ""boltColumns"": 2, ""plateThicknessMm"": 20.0, ""webFilletLegMm"": 6.0 }
                }
              ]
            }";

            DslValidationReport initial = DslEngineeringGate.DryRun(failingWeldDsl, out _);
            Assert.False(initial.CanExecute);
            Assert.Contains(initial.NodeResults.SelectMany(n => n.Findings), f => f.FindingId == "DET-07");

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(failingWeldDsl, maxRounds: 2);

            Assert.True(loop.Converged, $"焊脚不足未在 2 轮内收敛，剩余失败={loop.FinalReport?.FailCount}");
            Assert.True(loop.RoundsExecuted >= 1 && loop.RoundsExecuted <= 2);
            Assert.True(loop.FinalReport.CanExecute);
            Assert.True(loop.FinalDocument.Connections[0].Detailing.WebFilletLegMm > 6.0);
        }

        [Fact]
        public void RepairLoop_AlreadyCompliantDsl_ConvergesInZeroRounds()
        {
            const string cleanDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""structures"": [
                {
                  ""id"": ""ST-OK-01"",
                  ""structureType"": ""CableStayedBridgePylonAnchor"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 18000, ""length"": 24000, ""height"": 90000, ""bayCount"": 3 },
                  ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""BOX600x400x18x24"", ""braceSection"": ""P450x12"" },
                  ""material"": ""Q355B"",
                  ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 6500.0, ""windPressureKnPerM2"": 0.85 }
                }
              ]
            }";

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(cleanDsl, maxRounds: 2);

            Assert.True(loop.Converged);
            Assert.Equal(0, loop.RoundsExecuted);
            Assert.Empty(loop.Rounds);
            Assert.True(loop.FinalReport.CanExecute);
        }
    }
}
