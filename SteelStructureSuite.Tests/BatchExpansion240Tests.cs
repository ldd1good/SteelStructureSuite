using System;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// v2.4.0 第一批「行业专项补缺」验收测试：5 类高阶节点 + 10 类行业构件 + 构造边界元数据 + 版本一致性。
    /// </summary>
    public class BatchExpansion240Tests
    {
        private static readonly (ConnectionType Type, int ExpectedId, string CommandName)[] NewConnections =
        {
            (ConnectionType.CastSteelMultiLegJoint, 46, "SS_CONN_CAST_HUB"),
            (ConnectionType.ViscousDamperDoubleEarPlate, 47, "SS_CONN_DAMPER_EAR"),
            (ConnectionType.TubularKKJointWelded, 48, "SS_CONN_TUBE_KK"),
            (ConnectionType.OrthotropicDeckURibDiaphragmCutout, 49, "SS_CONN_URIB_CUTOUT"),
            (ConnectionType.XBraceCrossingGussetNode, 50, "SS_CONN_XBRACE_CROSS")
        };

        private static readonly (ParametricStructureType Type, int ExpectedId, string CommandName)[] NewStructures =
        {
            (ParametricStructureType.DirectAirCoolingPlatform, 146, "SS_ACC_PLATFORM"),
            (ParametricStructureType.CoalBunkerSteelHopper, 147, "SS_COAL_BUNKER"),
            (ParametricStructureType.LoadingRackPlatform, 148, "SS_LOADING_RACK"),
            (ParametricStructureType.BlastFurnaceSteelFrame, 149, "SS_BLAST_FURNACE"),
            (ParametricStructureType.EspScrReactorSteelFrame, 150, "SS_ESP_SCR_FRAME"),
            (ParametricStructureType.CableStayedBridgePylonAnchor, 151, "SS_CABLE_PYLON"),
            (ParametricStructureType.HighwaySignGantry, 152, "SS_ETC_GANTRY"),
            (ParametricStructureType.RebarTrussDeckUnit, 153, "SS_REBAR_DECK"),
            (ParametricStructureType.RidgeVentilatorFrame, 154, "SS_RIDGE_VENT"),
            (ParametricStructureType.FlexibleCablePvSupport, 155, "SS_FLEX_PV")
        };

        [Fact]
        public void EnumCounts_AndExactIds_MatchV240Batch1()
        {
            var allConn = Enum.GetValues(typeof(ConnectionType)).Cast<ConnectionType>().ToList();
            var allStruct = Enum.GetValues(typeof(ParametricStructureType)).Cast<ParametricStructureType>().ToList();

            Assert.Equal(51, allConn.Count);
            Assert.Equal(156, allStruct.Count);

            foreach (var item in NewConnections)
            {
                Assert.Equal(item.ExpectedId, (int)item.Type);
            }

            foreach (var item in NewStructures)
            {
                Assert.Equal(item.ExpectedId, (int)item.Type);
            }
        }

        [Fact]
        public void Registry_AllNewItems_HaveValidStandards_ConstructionBounds_AndCleanMenuAudit()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean);
            Assert.Empty(audit.DuplicateCommands);
            Assert.Empty(audit.UncoveredStructureTypes);
            Assert.Empty(audit.UncoveredConnectionTypes);
            Assert.Empty(audit.MissingStandardCitations);

            foreach (var item in NewConnections)
            {
                var entry = ComponentStandardRegistry.GetByConnectionType(item.Type);
                Assert.NotNull(entry);
                Assert.Equal(item.CommandName, entry.CommandName);
                Assert.False(string.IsNullOrWhiteSpace(entry.PrimaryStandardCode));
                Assert.False(string.IsNullOrWhiteSpace(entry.ClauseOrAtlasRef));
                Assert.NotNull(entry.ConstructionBounds);
                Assert.NotEmpty(entry.ConstructionBounds);
                foreach (ConstructionBoundRule b in entry.ConstructionBounds)
                {
                    Assert.False(string.IsNullOrWhiteSpace(b.Parameter));
                    Assert.False(string.IsNullOrWhiteSpace(b.Unit));
                    Assert.False(string.IsNullOrWhiteSpace(b.Basis));
                    Assert.True(b.Min < b.Max, $"{item.Type} bound {b.Parameter}: Min >= Max");
                }
            }

            foreach (var item in NewStructures)
            {
                var entry = ComponentStandardRegistry.GetByStructureType(item.Type);
                Assert.NotNull(entry);
                Assert.Equal(item.CommandName, entry.CommandName);
                Assert.False(string.IsNullOrWhiteSpace(entry.PrimaryStandardCode));
                Assert.False(string.IsNullOrWhiteSpace(entry.ClauseOrAtlasRef));
                Assert.NotNull(entry.ConstructionBounds);
                Assert.NotEmpty(entry.ConstructionBounds);
                foreach (ConstructionBoundRule b in entry.ConstructionBounds)
                {
                    Assert.False(string.IsNullOrWhiteSpace(b.Parameter));
                    Assert.False(string.IsNullOrWhiteSpace(b.Unit));
                    Assert.False(string.IsNullOrWhiteSpace(b.Basis));
                    Assert.True(b.Min < b.Max, $"{item.Type} bound {b.Parameter}: Min >= Max");
                }
            }
        }

        [Fact]
        public void NewConnections_DefaultCalculation_AndDrawing_SucceedWithNonEmptyStepsAndPlates()
        {
            foreach (var item in NewConnections)
            {
                Assert.True(ExtendedConnectionCalculationService.CanHandle(item.Type));
                Assert.True(ExtendedConnectionDrawingBuilder.CanHandle(item.Type));

                var input = new ConnectionDesignInput
                {
                    ConnectionType = item.Type
                };

                var calc = ConnectionCalculationService.Calculate(input);
                Assert.NotNull(calc);
                Assert.NotEmpty(calc.Steps);
                Assert.NotEmpty(calc.PlateParts);
                Assert.DoesNotContain(calc.Steps, s => s.Status == CheckSeverity.Fail && s.StepId.EndsWith("-00", StringComparison.Ordinal));

                var review = ConnectionReviewService.Review(input, calc);
                Assert.NotNull(review);

                var scene = ConnectionSchematicGeometry.BuildScene(item.Type, input);
                Assert.NotNull(scene);
                Assert.NotEmpty(scene.Segments);
            }
        }

        [Fact]
        public void NewConnections_OutOfBoundsParameters_TriggerExplicitConstructionBoundFailure()
        {
            // 1. CastSteelMultiLegJoint: legCount = 9 > 8
            var castInput = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.CastSteelMultiLegJoint,
                CastLegCount = 9
            };
            var castRes = ConnectionCalculationService.Calculate(castInput);
            Assert.Contains(castRes.Steps, s => s.StepId == "CSH-00" && s.Status == CheckSeverity.Fail);

            // 2. ViscousDamperDoubleEarPlate: end distance < 1.35 * d0
            var damperInput = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.ViscousDamperDoubleEarPlate,
                DamperPinDiameterMm = 60.0,
                DamperPinHoleDiameterMm = 60.8,
                DamperEarEndDistMm = 40.0
            };
            var damperRes = ConnectionCalculationService.Calculate(damperInput);
            Assert.Contains(damperRes.Steps, s => s.StepId == "VDE-00" && s.Status == CheckSeverity.Fail);

            // 3. TubularKKJointWelded: transverse gap < 20mm
            var kkInput = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.TubularKKJointWelded,
                KkTransverseGapMm = 10.0
            };
            var kkRes = ConnectionCalculationService.Calculate(kkInput);
            Assert.Contains(kkRes.Steps, s => s.StepId == "TKK-00" && s.Status == CheckSeverity.Fail);

            // 4. OrthotropicDeckURibDiaphragmCutout: cutout radius 10mm outside [25, 35]mm
            var uribInput = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.OrthotropicDeckURibDiaphragmCutout,
                URibCutoutRadiusMm = 10.0
            };
            var uribRes = ConnectionCalculationService.Calculate(uribInput);
            Assert.Contains(uribRes.Steps, s => s.StepId == "URC-00" && s.Status == CheckSeverity.Fail);

            // 5. XBraceCrossingGussetNode: crossing plate clearance < 10mm
            var xbraceInput = new ConnectionDesignInput
            {
                ConnectionType = ConnectionType.XBraceCrossingGussetNode,
                XBraceCrossingClearanceMm = 4.0
            };
            var xbraceRes = ConnectionCalculationService.Calculate(xbraceInput);
            Assert.Contains(xbraceRes.Steps, s => s.StepId == "XBC-00" && s.Status == CheckSeverity.Fail);
        }

        [Fact]
        public void NewStructures_EngineeringCalculation_GeometrySegments_AndSkeleton_AllValid()
        {
            foreach (var item in NewStructures)
            {
                Assert.True(ParametricComponentEngineeringService.Supports(item.Type));
                var family = ParametricComponentEngineeringService.GetFamily(item.Type);
                Assert.True(Enum.IsDefined(typeof(CalculationFamily), family));

                var input = ParametricComponentDesignInput.CreateDefaultFor(item.Type);
                var res = ParametricComponentEngineeringService.Execute(input);
                Assert.NotNull(res);
                Assert.True(res.Steps.Count >= 4, $"{item.Type} steps < 4");
                Assert.Contains(res.Steps, s => s.StepId == "BND-01");
                Assert.NotEmpty(res.BomItems);
                Assert.All(res.BomItems, b =>
                {
                    Assert.True(b.Quantity > 0);
                    Assert.True(b.TotalWeightKg > 0.0);
                });
                Assert.True(res.TotalWeightKg > 0.0 && !double.IsNaN(res.TotalWeightKg) && !double.IsInfinity(res.TotalWeightKg));
                Assert.False(string.IsNullOrWhiteSpace(res.GoverningCode));

                var segs = ExtendedComponentGeometryHelper.BuildComponentMemberSegments(
                    item.Type, input.SpanMm, input.WidthMm, input.HeightMm, 4);
                Assert.NotNull(segs);
                Assert.NotEmpty(segs);
                Assert.All(segs, seg =>
                {
                    Assert.False(double.IsNaN(seg.X0) || double.IsInfinity(seg.X0));
                    Assert.False(double.IsNaN(seg.Y0) || double.IsInfinity(seg.Y0));
                    Assert.False(double.IsNaN(seg.Z0) || double.IsInfinity(seg.Z0));
                    Assert.False(double.IsNaN(seg.X1) || double.IsInfinity(seg.X1));
                    Assert.False(double.IsNaN(seg.Y1) || double.IsInfinity(seg.Y1));
                    Assert.False(double.IsNaN(seg.Z1) || double.IsInfinity(seg.Z1));
                    Assert.True(seg.Length3D > 0.0);
                });

                var skInput = SkeletonInput.CreateDefaultFor(item.Type);
                var skeleton = StructureSkeletonBuilder.BuildStructureSkeleton(skInput);
                Assert.NotNull(skeleton);
                Assert.NotEmpty(skeleton.Members);
            }
        }

        [Fact]
        public void NewStructures_ConstructionBounds_SingleSourceOfTruth_DefaultPass_AndOutOfBoundsFail()
        {
            foreach (var item in NewStructures)
            {
                var entry = ComponentStandardRegistry.GetByStructureType(item.Type);
                Assert.NotNull(entry);
                Assert.NotEmpty(entry.ConstructionBounds);

                // 1. 默认参数下：每一条已发布规则都产出对应 BND-01/02... 步骤且全部 Pass
                var defaultInput = ParametricComponentDesignInput.CreateDefaultFor(item.Type);
                var defaultRes = ParametricComponentEngineeringService.Execute(defaultInput);
                var defaultBndSteps = defaultRes.Steps.Where(st => st.StepId.StartsWith("BND-", StringComparison.Ordinal)).ToList();
                Assert.Equal(entry.ConstructionBounds.Count, defaultBndSteps.Count);
                Assert.DoesNotContain(defaultBndSteps, st => st.Status == CheckSeverity.Fail);

                // 2. 逐条规则将对应可调参数推至区间之外（低于 Min / 高于 Max），对应 BND-XX 必须判 Fail
                for (int i = 0; i < entry.ConstructionBounds.Count; i++)
                {
                    ConstructionBoundRule rule = entry.ConstructionBounds[i];
                    string expectedStepId = "BND-" + (i + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture);

                    var lowInput = ParametricComponentDesignInput.CreateDefaultFor(item.Type);
                    SetBoundParameter(lowInput, rule.Parameter, rule.Min * 0.5);
                    var lowRes = ParametricComponentEngineeringService.Execute(lowInput);
                    Assert.Contains(lowRes.Steps, st => st.StepId == expectedStepId && st.Status == CheckSeverity.Fail);

                    var highInput = ParametricComponentDesignInput.CreateDefaultFor(item.Type);
                    SetBoundParameter(highInput, rule.Parameter, rule.Max * 1.5);
                    var highRes = ParametricComponentEngineeringService.Execute(highInput);
                    Assert.Contains(highRes.Steps, st => st.StepId == expectedStepId && st.Status == CheckSeverity.Fail);
                }
            }
        }

        private static void SetBoundParameter(ParametricComponentDesignInput input, string parameter, double value)
        {
            switch (parameter)
            {
                case "HeightMm": input.HeightMm = value; break;
                case "WidthMm": input.WidthMm = value; break;
                case "SpanMm": input.SpanMm = value; break;
                case "WallThicknessMm": input.WallThicknessMm = value; break;
                case "DiameterMm": input.DiameterMm = value; break;
                default: throw new InvalidOperationException("Unsupported bound parameter: " + parameter);
            }
        }

        [Fact]
        public void Version241_IsConsistentAcrossProjectInstallerAndPublishFiles()
        {
            string repoRoot = FindRepoRoot();
            Assert.NotNull(repoRoot);

            string csproj = File.ReadAllText(Path.Combine(repoRoot, "SteelStructureSuite", "SteelStructureSuite.csproj"));
            Assert.Contains("<Version>2.4.1</Version>", csproj);
            Assert.Contains("<AssemblyVersion>2.4.1.0</AssemblyVersion>", csproj);
            Assert.Contains("<FileVersion>2.4.1.0</FileVersion>", csproj);

            string iss = File.ReadAllText(Path.Combine(repoRoot, "installer", "SteelStructureSuite.iss"));
            Assert.Contains("#define AppVersion \"2.4.1\"", iss);

            string pkg = File.ReadAllText(Path.Combine(repoRoot, "installer", "PackageContents.xml"));
            Assert.Contains("AppVersion=\"2.4.1\"", pkg);
            Assert.Contains("FriendlyVersion=\"2.4.1\"", pkg);
            Assert.DoesNotContain("2.3.3", pkg);

            string publish = File.ReadAllText(Path.Combine(repoRoot, "tools", "Publish.ps1"));
            Assert.Contains("SteelStructureSuite-bundle-2.4.1.zip", publish);

            string changelog = File.ReadAllText(Path.Combine(repoRoot, "CHANGELOG.md"));
            Assert.Contains("## [2.4.1]", changelog);
        }

        private static string FindRepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                if (File.Exists(Path.Combine(dir, "SteelStructureSuite", "SteelStructureSuite.csproj")))
                {
                    return dir;
                }
                dir = Directory.GetParent(dir)?.FullName;
            }
            return null;
        }
    }
}
