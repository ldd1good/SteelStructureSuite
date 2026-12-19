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

        [Fact]
        public void ApplyRepairs_SameValueSuggestion_IsNoOpAndDoesNotIncrementAppliedCount()
        {
            const string dsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [
                {
                  ""id"": ""ST-NOOP-01"",
                  ""structureType"": ""PortalFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 12000, ""length"": 6000, ""height"": 6000, ""bayCount"": 2 },
                  ""sections"": { ""columnSection"": ""HW400x400x13x21"", ""beamSection"": ""HN500x200x10x16"", ""braceSection"": ""L100x100x8"" },
                  ""material"": ""Q355B""
                }
              ]
            }";

            var parsed = DslDocumentParser.Parse(dsl);
            Assert.True(parsed.IsSuccess);

            var sameValSuggestions = new List<DslRepairSuggestion>
            {
                new DslRepairSuggestion
                {
                    NodeId = "ST-NOOP-01",
                    SourceCode = "CHK-01",
                    TargetPath = "sections.columnSection",
                    RecommendedValue = "  hw400x400x13x21  ",
                    Rationale = "同值测试建议"
                }
            };

            DslRepairApplyResult res = DslAutoRepairAdvisor.ApplyRepairs(parsed.Document, sameValSuggestions);

            Assert.Equal(0, res.AppliedCount);
            Assert.Empty(res.AppliedLogs);
            Assert.Single(res.NoOpLogs);
            Assert.Contains("[no-op]", res.NoOpLogs[0]);
        }

        [Fact]
        public void SuggestRepairs_DeduplicatesSamePathAndValue_AndEmitsKnownLimitWhenSameAsCurrent()
        {
            const string dslUpgradable = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [
                {
                  ""id"": ""ST-DEDUP-01"",
                  ""structureType"": ""PortalFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 12000, ""length"": 6000, ""height"": 6000, ""bayCount"": 2 },
                  ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN300x150x6.5x9"", ""braceSection"": ""L100x100x8"" },
                  ""material"": ""Q355B""
                }
              ]
            }";

            var docUpgradable = DslDocumentParser.Parse(dslUpgradable).Document;
            var syntheticReport = new DslValidationReport();
            var nr = new DslGateNodeResult { NodeId = "ST-DEDUP-01", Kind = "Structure", TypeName = "PortalFrame" };
            nr.Findings.Add(new SteelStructureSuite.Domain.Connection.ReviewFinding { FindingId = "CHK-01", Severity = SteelStructureSuite.Domain.Connection.CheckSeverity.Fail, Title = "挠度超限" });
            nr.Findings.Add(new SteelStructureSuite.Domain.Connection.ReviewFinding { FindingId = "CHK-02", Severity = SteelStructureSuite.Domain.Connection.CheckSeverity.Fail, Title = "强度超限" });
            nr.Findings.Add(new SteelStructureSuite.Domain.Connection.ReviewFinding { FindingId = "CHK-03", Severity = SteelStructureSuite.Domain.Connection.CheckSeverity.Fail, Title = "稳定超限" });
            syntheticReport.NodeResults.Add(nr);

            // 1. 可升级截面：3 条 CHK-* 指向同一 targetPath + 同一 recommendedValue，必须去重为 1 条
            List<DslRepairSuggestion> deduped = DslAutoRepairAdvisor.SuggestRepairs(syntheticReport, docUpgradable);
            Assert.Single(deduped);
            Assert.Equal("sections.columnSection", deduped[0].TargetPath);
            Assert.NotEqual("HW250x250x9x14", deduped[0].RecommendedValue);
            Assert.NotNull(SectionCatalogService.TryFindByName(deduped[0].RecommendedValue));

            // 2. 已是同族最大截面（取型钢库 HW 族最大规格）：不得再产出同值建议，改为 1 条 KnownLimit 建议
            string maxHw = SectionCatalogService.GetAllSections()
                .Where(s => s.ShapeType == SteelStructureSuite.Domain.Enums.SectionShapeType.HBeam &&
                            s.Name.StartsWith("HW", System.StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.H * s.H * (s.Tf > 0 ? s.Tf : 1.0))
                .ThenBy(s => s.H)
                .Last().Name;
            docUpgradable.Structures[0].Sections.ColumnSection = maxHw;
            List<DslRepairSuggestion> knownLimits = DslAutoRepairAdvisor.SuggestRepairs(syntheticReport, docUpgradable);
            Assert.Single(knownLimits);
            Assert.Equal("KnownLimit", knownLimits[0].SourceCode);
            Assert.Equal("sections.columnSection", knownLimits[0].TargetPath);
            Assert.Equal(string.Empty, knownLimits[0].RecommendedValue);
            Assert.Contains("人工调整", knownLimits[0].Rationale);
        }

        [Fact]
        public void RepairLoop_WhenSuggestionsAreSameAsCurrent_EarlyStopsWithStagnatedTrue()
        {
            // 已配同族最大箱形截面 BOX800x500x20x28，但风载/高度极端导致 CHK-* 失败，自动换截面无更大型号
            const string unrepairableDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""structures"": [
                {
                  ""id"": ""ST-STAG-01"",
                  ""structureType"": ""BlastFurnaceSteelFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 24000, ""length"": 20000, ""height"": 60000, ""bayCount"": 4 },
                  ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN600x200x11x17"", ""braceSection"": ""P325x10"" },
                  ""material"": ""Q355B"",
                  ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 2600.0, ""windPressureKnPerM2"": 0.95 }
                }
              ]
            }";

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(unrepairableDsl, maxRounds: 3);

            Assert.False(loop.Converged);
            Assert.True(loop.Stagnated);
            // 第 1 轮即无有效变更（AppliedCount == 0）→ 立即早停，绝不烧第 2/3 轮
            Assert.Equal(1, loop.RoundsExecuted);
            Assert.Single(loop.Rounds);
            Assert.Empty(loop.Rounds[0].AppliedLogs);
            Assert.Contains(loop.Rounds[0].Suggestions, s => s.SourceCode == "KnownLimit");
        }

        [Fact]
        public void RepairLoop_PartialFixInRound1ThenStagnatedInRound2_EarlyStopsBeforeRound3()
        {
            // 组合场景：构件已用最大截面 BOX800x500x20x28（不可自动修复）+ 节点焊脚 6mm 不足（第 1 轮可修为 7mm）
            // 第 1 轮真实修复焊脚使 failCount 下降；第 2 轮仅剩 KnownLimit → 标记 Stagnated 并提前退出（不烧第 3 轮）
            const string mixedDsl = @"{
              ""dslVersion"": ""1.0.0"",
              ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true, ""allowSectionFallback"": false },
              ""structures"": [
                {
                  ""id"": ""ST-MIX-01"",
                  ""structureType"": ""BlastFurnaceSteelFrame"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                  ""geometry"": { ""span"": 24000, ""length"": 20000, ""height"": 60000, ""bayCount"": 4 },
                  ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN600x200x11x17"", ""braceSection"": ""P325x10"" },
                  ""material"": ""Q355B"",
                  ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 2600.0, ""windPressureKnPerM2"": 0.95 }
                }
              ],
              ""connections"": [
                {
                  ""id"": ""CN-MIX-01"",
                  ""connectionType"": ""BeamColumnEndPlateMoment"",
                  ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 6000] },
                  ""frame"": { ""mainAxis"": [0, 0, 1], ""secondaryAxis"": [1, 0, 0] },
                  ""members"": { ""mainSection"": ""HW250x250x9x14"", ""secondarySection"": ""HN300x150x6.5x9"", ""mainSteelGrade"": ""Q355"", ""secondarySteelGrade"": ""Q355"", ""plateSteelGrade"": ""Q355"" },
                  ""loads"": { ""shearKn"": 120.0, ""momentKnM"": 65.0, ""axialKn"": 20.0 },
                  ""detailing"": { ""boltDesignation"": ""M20"", ""boltGrade"": ""Grade10_9S"", ""boltRows"": 4, ""boltColumns"": 2, ""plateThicknessMm"": 28.0, ""webFilletLegMm"": 6.0 }
                }
              ]
            }";

            DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(mixedDsl, maxRounds: 3);

            Assert.False(loop.Converged);
            Assert.True(loop.Stagnated);
            Assert.Equal(2, loop.RoundsExecuted);
            Assert.Equal(2, loop.Rounds.Count);
            // Round 1 真实修复了焊脚，failCount 严格下降，且不含任何 BOX800 -> BOX800 同值日志
            Assert.NotEmpty(loop.Rounds[0].AppliedLogs);
            Assert.DoesNotContain(loop.Rounds[0].AppliedLogs, l => l.Contains("BOX800x500x20x28 -> BOX800x500x20x28"));
            Assert.True(loop.Rounds[0].PostFailCount < loop.Rounds[0].InitialFailCount);
            // Round 2 无有效变更，立即 Stagnated 退出
            Assert.Empty(loop.Rounds[1].AppliedLogs);
            Assert.Equal(loop.Rounds[1].InitialFailCount, loop.Rounds[1].PostFailCount);
        }
    }
}
