using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class SteelBridgeAndExplodeTests
    {
        [Theory]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge, "JTG D64-2015", "GB/T 714-2015", "JTG/T 3650-2020")]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeSingleCell, "JTG D64-2015", "JTG/T D64-01-2015", "GB/T 714-2015")]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeMultiCell, "JTG D64-2015", "JTG/T D64-01-2015", "GB/T 714-2015")]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeStreamlined, "JTG D64-2015", "JTG/T D64-01-2015", "GB/T 714-2015")]
        [InlineData(ParametricStructureType.SteelTiedArchBridge, "JTG D64-2015", "GB 50923-2013", "JTG/T 3650-2020")]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, "JTG D64-2015", "GB/T 714-2015", "GB 50017-2017")]
        public void SteelBridges_Execute_ProducesCompleteStepsBomWeightCodeDrawingAndReport(
            ParametricStructureType type,
            string expectedCode1,
            string expectedCode2,
            string expectedCode3)
        {
            Assert.True(ParametricComponentEngineeringService.Supports(type));
            Assert.Equal(CalculationFamily.SteelBridge, ParametricComponentEngineeringService.GetFamily(type));

            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(type);
            Assert.NotNull(input);
            Assert.Equal(type, input.ComponentType);

            ParametricComponentResult res = ParametricComponentEngineeringService.Execute(input);
            Assert.NotNull(res);
            Assert.NotNull(res.Steps);
            Assert.True(res.Steps.Count >= 6, $"{type}: expected >= 6 calculation steps, got {res.Steps.Count}");
            Assert.All(res.Steps, step =>
            {
                Assert.False(string.IsNullOrWhiteSpace(step.Name));
                Assert.False(string.IsNullOrWhiteSpace(step.ClauseReference));
                Assert.False(string.IsNullOrWhiteSpace(step.Formula));
                Assert.False(string.IsNullOrWhiteSpace(step.Substitution));
                Assert.False(double.IsNaN(step.UtilizationRatio) || double.IsInfinity(step.UtilizationRatio));
            });

            Assert.NotNull(res.BomItems);
            Assert.True(res.BomItems.Count >= 5, $"{type}: expected >= 5 BOM rows");
            Assert.All(res.BomItems, item =>
            {
                Assert.True(item.Quantity > 0);
                Assert.True(item.TotalWeightKg > 0.0);
            });

            Assert.True(res.TotalWeightKg > 1000.0, $"{type}: steel bridge total weight should be > 1000 kg, got {res.TotalWeightKg}");
            Assert.False(string.IsNullOrWhiteSpace(res.GoverningCode));
            Assert.Contains(expectedCode1, res.GoverningCode);
            Assert.Contains(expectedCode2, res.GoverningCode);
            Assert.Contains(expectedCode3, res.GoverningCode);

            Assert.NotNull(res.DrawingSheet);
            Assert.NotEmpty(res.DrawingSheet.Lines);
            Assert.NotEmpty(res.DrawingSheet.Dimensions);
            Assert.False(string.IsNullOrWhiteSpace(res.DxfContent));
            Assert.False(string.IsNullOrWhiteSpace(res.HtmlReport));
            Assert.Contains("人工复核", res.HtmlReport);
        }

        [Fact]
        public void SteelBridges_DefaultInputs_MatchEngineeringDimensions()
        {
            var box = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridge);
            Assert.Equal(30000.0, box.SpanMm);
            Assert.Equal(12000.0, box.WidthMm);
            Assert.Equal(1800.0, box.SectionHeightMm);
            Assert.Equal(14.0, box.WebThicknessMm);
            Assert.Equal(20.0, box.FlangeThicknessMm);

            var arch = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelTiedArchBridge);
            Assert.Equal(80000.0, arch.SpanMm);
            Assert.Equal(12000.0, arch.WidthMm);
            Assert.Equal(16000.0, arch.HeightMm);
            Assert.Equal(800.0, arch.DiameterMm);
            Assert.Equal(20.0, arch.WallThicknessMm);
            Assert.Equal(17, arch.GridCountX);

            var truss = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelTrussGirderBridge);
            Assert.Equal(60000.0, truss.SpanMm);
            Assert.Equal(10000.0, truss.WidthMm);
            Assert.Equal(8000.0, truss.HeightMm);
            Assert.Equal(8, truss.GridCountX);
        }

        [Theory]
        [InlineData(ParametricStructureType.SteelBoxGirderBridge, 30000.0, 12000.0, 1800.0, 12)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeSingleCell, 30000.0, 10000.0, 1400.0, 15)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeMultiCell, 45000.0, 22000.0, 2000.0, 18)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeStreamlined, 90000.0, 28000.0, 3000.0, 36)]
        [InlineData(ParametricStructureType.SteelTiedArchBridge, 80000.0, 12000.0, 16000.0, 17)]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, 60000.0, 10000.0, 8000.0, 8)]
        public void SteelBridges_DecomposeBridgeMembers_ProducesMultipleValidSegments(
            ParametricStructureType type,
            double spanMm,
            double widthMm,
            double heightMm,
            int bayCount)
        {
            List<BridgeMemberSegment> segs = SteelBridgeGeometryHelper.BuildBridgeMemberSegments(
                type, spanMm, widthMm, heightMm, bayCount);

            Assert.NotNull(segs);
            Assert.True(segs.Count >= 20, $"{type}: expected >= 20 decomposed bridge members, got {segs.Count}");
            Assert.All(segs, s =>
            {
                Assert.False(string.IsNullOrWhiteSpace(s.Name));
                Assert.True(s.Length3D >= 100.0, $"{type}/{s.Name}: invalid length {s.Length3D}");
            });
        }

        [Fact]
        public void ExtendedComponentXDataParser_ParsesComponentIdTypeAndName_WithoutChangingFormat()
        {
            var values = new[]
            {
                "ComponentId=GXL-01",
                "ComponentType=SteelBoxGirderBridge",
                "ComponentName=钢箱梁桥",
                "GoverningCode=JTG D64-2015"
            };

            bool ok = SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                values, out string cid, out string ctype, out string cname);

            Assert.True(ok);
            Assert.Equal("GXL-01", cid);
            Assert.Equal("SteelBoxGirderBridge", ctype);
            Assert.Equal("钢箱梁桥", cname);

            Assert.False(SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                Array.Empty<string>(), out _, out _, out _));
            Assert.False(SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                new[] { "UnrelatedKey=123" }, out _, out _, out _));
        }

        [Fact]
        public void MenuRegistry_ContainsSteelBridgeGroupAndRenamedExplodeCommand_WithoutDuplicates()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean);
            Assert.Empty(audit.DuplicateCommands);

            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var modelingPanel = panels.First(p => p.PanelId == "PANEL_PARAMETRIC");
            var bridgeGroup = modelingPanel.Groups.FirstOrDefault(g => g.GroupId == "GRP_BRIDGES");
            Assert.NotNull(bridgeGroup);
            Assert.Equal("钢桥工程", bridgeGroup.Title);

            var cmds = bridgeGroup.Items.Select(i => i.CommandName).ToArray();
            Assert.Equal(new[]
            {
                "SS_BRIDGE_BOXGIRDER_SINGLE",
                "SS_BRIDGE_BOXGIRDER",
                "SS_BRIDGE_BOXGIRDER_MULTI",
                "SS_BRIDGE_BOXGIRDER_STREAM",
                "SS_BRIDGE_TIEDARCH",
                "SS_BRIDGE_TRUSSGIRDER",
                "SS_COMPOSITE_GIRDER_BRIDGE",
                "SS_BRIDGE_PIER_CAP",
                "SS_CABLE_PYLON",
                "SS_ETC_GANTRY"
            }, cmds);

            Assert.Equal("单箱双室钢箱梁桥", ComponentStandardRegistry.GetByCommand("SS_BRIDGE_BOXGIRDER").DisplayName);

            var explodeEntry = ComponentStandardRegistry.GetByCommand("SS_EXPLODE_ZONE");
            Assert.NotNull(explodeEntry);
            Assert.Equal("拆为单件", explodeEntry.DisplayName);
        }

        [Fact]
        public void SteelBoxGirderVariants_DefaultDimensionsCellWebCountsAndOutOfRangeWarning_WorkAsExpected()
        {
            var single = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridgeSingleCell);
            Assert.Equal(30000.0, single.SpanMm);
            Assert.Equal(10000.0, single.WidthMm);
            Assert.Equal(1400.0, single.SectionHeightMm);
            SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(single.ComponentType, single.GridCountY, out int c1, out int w1);
            Assert.Equal(1, c1);
            Assert.Equal(2, w1);

            var dbl = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridge);
            SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(dbl.ComponentType, dbl.GridCountY, out int c2, out int w2);
            Assert.Equal(2, c2);
            Assert.Equal(3, w2);

            var multi = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridgeMultiCell);
            Assert.Equal(45000.0, multi.SpanMm);
            Assert.Equal(22000.0, multi.WidthMm);
            Assert.Equal(2000.0, multi.SectionHeightMm);
            SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(multi.ComponentType, 5, out int cM, out int wM);
            Assert.Equal(5, cM);
            Assert.Equal(6, wM);

            var stream = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridgeStreamlined);
            Assert.Equal(90000.0, stream.SpanMm);
            Assert.Equal(28000.0, stream.WidthMm);
            Assert.Equal(3000.0, stream.SectionHeightMm);
            SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(stream.ComponentType, stream.GridCountY, out int cS, out int wS);
            Assert.Equal(3, cS);
            Assert.Equal(4, wS);

            // 超出常用比例范围时，计算书应输出“超出常用范围，需专项复核”警告
            var extreme = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.SteelBoxGirderBridgeSingleCell);
            extreme.SectionHeightMm = 800.0; // h/L = 1/37.5 超出 1/30~1/20
            var resExtreme = ParametricComponentEngineeringService.Execute(extreme);
            Assert.Contains("超出常用范围，需专项复核", resExtreme.HtmlReport);
        }

        [Fact]
        public void CalcCenter_DoesNotExportDwgOrCallExportComponentPackage()
        {
            string repoRoot = FindRepoRoot();
            string cmdPath = System.IO.Path.Combine(repoRoot, "SteelStructureSuite", "Commands", "ConnectionDetailingCommands.cs");
            Assert.True(System.IO.File.Exists(cmdPath));
            string src = System.IO.File.ReadAllText(cmdPath);

            int start = src.IndexOf("private void GenerateComponentCalcReport(", StringComparison.Ordinal);
            Assert.True(start >= 0);
            int end = src.IndexOf("private static IEnumerable<ObjectId> GetModelSpaceIds(", start, StringComparison.Ordinal);
            Assert.True(end > start);
            string body = src.Substring(start, end - start);

            Assert.DoesNotContain("ExportComponentPackage(", body);
            Assert.DoesNotContain("ExportDetailDwg(", body);
            Assert.Contains("ExportComponentCalcHtmlOnly(", body);
            Assert.Contains("ProgressMeter", body);
            Assert.Contains("不含图纸", body);
        }

        private static string FindRepoRoot()
        {
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (System.IO.Directory.Exists(System.IO.Path.Combine(dir.FullName, "SteelStructureSuite")))
                    return dir.FullName;
                dir = dir.Parent;
            }
            throw new InvalidOperationException("Cannot locate repository root.");
        }
    }
}
