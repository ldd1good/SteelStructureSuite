using System;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using System.Collections.Generic;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Domain.Models;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class UiRoundFeaturesTests
    {
        [Fact]
        public void MaterialCatalog_BuiltInDefaults_HaveExpectedDensitiesAndGrades()
        {
            var defaults = MaterialCatalogService.CreateBuiltInDefaults();

            Assert.True(defaults.Count >= 6);
            var q235 = defaults.FirstOrDefault(m => m.Name == "Q235B");
            var q355 = defaults.FirstOrDefault(m => m.Name == "Q355B");
            var s304 = defaults.FirstOrDefault(m => m.Name == "S30408");
            var crMo = defaults.FirstOrDefault(m => m.Name == "15CrMoR");

            Assert.NotNull(q235);
            Assert.NotNull(q355);
            Assert.NotNull(s304);
            Assert.NotNull(crMo);

            Assert.Equal(7850.0, q235.DensityKgPerM3);
            Assert.Equal(7850.0, q355.DensityKgPerM3);
            Assert.Equal(7930.0, s304.DensityKgPerM3);
            Assert.True(q355.ElasticModulusMpa > 200000.0);
        }

        [Fact]
        public void MaterialCatalog_CrudAndCsvPersistence_WorksAndFallsBackToQ355B()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "sss_mat_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            string csvPath = Path.Combine(tempDir, "UserMaterialCatalog.csv");

            try
            {
                MaterialCatalogService.SetUserCatalogPath(csvPath);
                MaterialCatalogService.ResetToDefault();

                // 旧图缺失/未知材质时平滑回退到 Q355B
                var fallbackEmpty = MaterialCatalogService.ResolveOrDefault(null);
                var fallbackUnknown = MaterialCatalogService.ResolveOrDefault("NON_EXISTENT_GRADE_999");
                Assert.Equal("Q355B", fallbackEmpty.Name);
                Assert.Equal("Q355B", fallbackUnknown.Name);

                // 新增自定义材质并持久化到 CSV
                MaterialCatalogService.AddOrUpdate(new MaterialCatalogItem
                {
                    Name = "Q460C",
                    Category = "高强结构钢",
                    DensityKgPerM3 = 7850.0,
                    ElasticModulusMpa = 206000.0,
                    PoissonRatio = 0.30,
                    AllowableStressMpa = 380.0,
                    Standard = "GB/T 1591",
                    Remark = "测试新增高强钢"
                });

                Assert.True(File.Exists(csvPath));

                // 重新从磁盘加载验证持久化一致
                MaterialCatalogService.Reload();
                var loaded = MaterialCatalogService.GetByName("Q460C");
                Assert.NotNull(loaded);
                Assert.Equal(380.0, loaded.AllowableStressMpa);
                Assert.Equal(7850.0, MaterialCatalogService.GetDensityKgPerM3("Q460C"));

                // 删除自定义材质
                Assert.True(MaterialCatalogService.Delete("Q460C"));
                Assert.Null(MaterialCatalogService.GetByName("Q460C"));
            }
            finally
            {
                MaterialCatalogService.SetUserCatalogPath(null);
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        [Fact]
        public void CornerJointSettings_DefaultIsAutoSplit_AndSplitComputationClampsProperly()
        {
            var settings = CornerJointSettings.CreateDefault();
            Assert.Equal(CornerJointMode.AutoSplit, settings.Mode);
            Assert.Equal(0.0, settings.ArcRadiusMm);

            // 1. 等分段数
            settings.Mode = CornerJointMode.AutoSplit;
            settings.SplitMethod = CornerSplitMethod.EqualSegments;
            settings.SplitSegments = 5;
            Assert.Equal(5, settings.ComputeSplitSegmentCount(90.0, 300.0));

            settings.SplitSegments = 1; // 低于下限应钳位到 2
            Assert.Equal(2, settings.ComputeSplitSegmentCount(90.0, 300.0));

            settings.SplitSegments = 99; // 高于上限应钳位到 32
            Assert.Equal(32, settings.ComputeSplitSegmentCount(90.0, 300.0));

            // 2. 最大弦长（R=300mm, 90° 弧长≈471.24mm，maxChord=150mm -> ceil(471.24/150)=4）
            settings.SplitMethod = CornerSplitMethod.MaxChordLength;
            settings.MaxChordLengthMm = 150.0;
            Assert.Equal(4, settings.ComputeSplitSegmentCount(90.0, 300.0));

            // 3. 转角步长（90° / 15° = 6 段）
            settings.SplitMethod = CornerSplitMethod.TurnAngle;
            settings.TurnAngleDeg = 15.0;
            Assert.Equal(6, settings.ComputeSplitSegmentCount(90.0, 300.0));
        }

        [Fact]
        public void ConnectionPanel_DropdownsMergeIntoOneNodeCategoryCascade_WithoutLosingCommands()
        {
            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var connPanel = panels.First(p => p.PanelId == "PANEL_CONNECTION");

            var dropdownGroups = connPanel.Groups
                .Where(g => g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu)
                .ToList();
            Assert.Equal(5, dropdownGroups.Count);

            // 5 个分类合并为 1 个级联下拉后，46 个节点命令必须全部保留且无重复。
            var nodeCommands = dropdownGroups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Equal(51, nodeCommands.Count);
            Assert.Equal(nodeCommands.Count, nodeCommands.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void ConnectionRibbonGroups_CleanlySeparatedIntoFiveDropdowns_AndColumnBaseNodesNamedConsistently()
        {
            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var connPanel = panels.First(p => p.PanelId == "PANEL_CONNECTION");

            Assert.Equal(6, connPanel.Groups.Count);
            var dropdownGroups = connPanel.Groups.Take(5).ToList();
            Assert.Equal(
                new[] { "梁柱连接节点", "柱脚节点", "支撑与斜撑节点", "管桁架与网架节点", "预埋与附属节点" },
                dropdownGroups.Select(g => g.Title).ToArray());
            Assert.Equal("节点工具", connPanel.Groups[5].Title);

            var baseGroup = connPanel.Groups.First(g => g.GroupId == "GRP_CONN_COLUMN_BASE");
            Assert.Equal(6, baseGroup.Items.Count);
            Assert.All(baseGroup.Items, e => Assert.EndsWith("柱脚节点", e.DisplayName));

            var sectionsEntry = ComponentStandardRegistry.AllEntries.First(e => e.CommandName == "SS_SECTIONS");
            Assert.Equal("截面管理", sectionsEntry.DisplayName);
        }

        [Fact]
        public void HelpUsageHints_Include210Options_AndPreserveHelpAboutCommands()
        {
            var cornerEntry = ComponentStandardRegistry.GetByCommand("SS_CORNER_JOINT");
            var chainEntry = ComponentStandardRegistry.GetByCommand("SS_LINEAR_CHAIN");
            var sectionsEntry = ComponentStandardRegistry.GetByCommand("SS_SECTIONS");
            var settingsEntry = ComponentStandardRegistry.GetByCommand("SS_SETTINGS");

            Assert.NotNull(cornerEntry);
            Assert.NotNull(chainEntry);
            Assert.NotNull(sectionsEntry);
            Assert.NotNull(settingsEntry);
            Assert.NotNull(ComponentStandardRegistry.GetByCommand("SS_HELP"));
            Assert.NotNull(ComponentStandardRegistry.GetByCommand("SS_ABOUT"));

            Assert.Contains("模式(M)", ComponentStandardRegistry.BuildUserUsageHint(cornerEntry));
            Assert.Contains("自动恢复上次", ComponentStandardRegistry.BuildUserUsageHint(chainEntry));
            Assert.Contains("材质", ComponentStandardRegistry.BuildUserUsageHint(sectionsEntry));
            Assert.DoesNotContain("自动连接设置", ComponentStandardRegistry.BuildUserUsageHint(settingsEntry));
            var connectSettingsEntry = ComponentStandardRegistry.GetByCommand("SS_CONNECT_SETTINGS");
            Assert.NotNull(connectSettingsEntry);
            Assert.Contains("自动连接", ComponentStandardRegistry.BuildUserUsageHint(connectSettingsEntry));
            Assert.NotNull(ComponentStandardRegistry.GetByCommand("SS_ASSEMBLY_LIBRARY"));
            Assert.NotNull(ComponentStandardRegistry.GetByCommand("SS_SECTION_DRAW_LINE"));
        }

        [Fact]
        public void StandardSectionCutPlaneHelper_BasisIsOrthonormalAndVerticalAxisIsZ()
        {
            foreach (SectionCutPlaneKind plane in Enum.GetValues(typeof(SectionCutPlaneKind)))
            {
                foreach (bool pos in new[] { true, false })
                {
                    SectionCutPlaneHelper.GetOrthonormalBasis(
                        plane, pos,
                        out double ux, out double uy, out double uz,
                        out double vx, out double vy, out double vz,
                        out double nx, out double ny, out double nz);

                    Assert.Equal(1.0, Math.Sqrt(ux * ux + uy * uy + uz * uz), 6);
                    Assert.Equal(1.0, Math.Sqrt(vx * vx + vy * vy + vz * vz), 6);
                    Assert.Equal(1.0, Math.Sqrt(nx * nx + ny * ny + nz * nz), 6);
                    Assert.Equal(0.0, ux * vx + uy * vy + uz * vz, 6);
                    Assert.Equal(0.0, ux * nx + uy * ny + uz * nz, 6);
                    Assert.Equal(0.0, vx * nx + vy * ny + vz * nz, 6);

                    if (plane == SectionCutPlaneKind.YOZ || plane == SectionCutPlaneKind.XOZ)
                    {
                        Assert.Equal(0.0, vx, 6);
                        Assert.Equal(0.0, vy, 6);
                        Assert.Equal(1.0, vz, 6);
                    }
                }
            }

            Assert.Equal(10.0, SectionCutPlaneHelper.NormalizeEngineeringScale(8.2));
            Assert.Equal(20.0, SectionCutPlaneHelper.NormalizeEngineeringScale(18.5));
        }

        [Fact]
        public void AssemblyBoundingCalculator_ComputesLWHWithoutSchemaChange()
        {
            var members = new List<AssemblyBoundingMember>
            {
                new AssemblyBoundingMember { RelX = 0, RelY = 0, RelZ = 0, Height = 3600 },
                new AssemblyBoundingMember { RelX = 4500, RelY = 1200, RelZ = 0, Height = 3600 }
            };

            AssemblyBoundingCalculator.Compute(members, 0, 0, out double lenX, out double widY, out double hgtZ);
            Assert.Equal(4500.0, lenX, 3);
            Assert.Equal(1200.0, widY, 3);
            Assert.Equal(3600.0, hgtZ, 3);
        }

    }
}
