using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Engineering;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// GitHub Issue #1 回归测试：
    /// 1. 8 类扩展管道支吊架（ID 44–51）型号识别、参数默认值、3D 构建与算量链路完整性；
    /// 2. 支吊架自动编组（避免分散三维块且不改动 XData）；
    /// 3. 行业分类入口命令映射与 5 大管道支吊架子分类优化；
    /// 4. 菜单审计 AuditMenuArchitecture().IsClean 零回归。
    /// </summary>
    public class PipeSupportIssue1RegressionTests
    {
        private static readonly ParametricStructureType[] ExtendedPipeSupportTypes =
        {
            ParametricStructureType.PipeSpringHanger,
            ParametricStructureType.PipeConstantSpringHanger,
            ParametricStructureType.PipeGuideStopSupport,
            ParametricStructureType.PipeAnchorFixedSupport,
            ParametricStructureType.PipeSlidingPtfeShoe,
            ParametricStructureType.PipeCryogenicInsulatedSupport,
            ParametricStructureType.PipeRiserClampSupport,
            ParametricStructureType.PipeSwayBraceSnubber
        };

        private static string ResolveRepoRoot()
        {
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "SteelStructureSuite")) &&
                    Directory.Exists(Path.Combine(dir.FullName, "SteelStructureSuite.Tests")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("无法定位 SteelStructureSuite 仓库根目录。");
        }

        [Fact]
        public void ExtendedPipeSupports_AllEightTypes_ResolveStandardModelsInEngineeringService()
        {
            foreach (ParametricStructureType type in ExtendedPipeSupportTypes)
            {
                var input = new PipeSupportDesignInput
                {
                    SupportId = "PS-TEST-" + (int)type,
                    SupportType = type,
                    PipeDnMm = 200,
                    PipeOuterDiaMm = 219.1,
                    VerticalLoadKn = 18.0,
                    ThermalDispZMm = -15.0,
                    SpringRateNPerMm = 120.0,
                    RodDiameterMm = 20,
                    SpanOrCantileverMm = 1400,
                    AxialForceKn = 6.0,
                    LateralForceKn = 5.0
                };

                PipeSupportEngineeringResult res = PipeSupportEngineeringService.Execute(input);
                Assert.NotNull(res);
                Assert.False(string.IsNullOrWhiteSpace(res.SelectedModelCode),
                    $"支吊架类型 {type} 必须识别并输出标准型号代号。");
                Assert.NotEmpty(res.Steps);
                Assert.NotEmpty(res.Parts);
            }
        }

        [Fact]
        public void PipeSupportSubCategories_FiveCleanSubGroups_CoverAll18PipeSupports_AndAuditClean()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"菜单审计未通过: Duplicate=[{string.Join(",", audit.DuplicateCommands)}], " +
                $"UncoveredStruct=[{string.Join(",", audit.UncoveredStructureTypes)}], " +
                $"UncoveredConn=[{string.Join(",", audit.UncoveredConnectionTypes)}]");

            var subCategories = ComponentStandardRegistry.GetPipeSupportSubCategories();
            Assert.Equal(5, subCategories.Count);

            var subNames = subCategories.Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
            Assert.Contains("弹簧支吊架", subNames);
            Assert.Contains("刚性型钢管架", subNames);
            Assert.Contains("吊架与立管支架", subNames);
            Assert.Contains("导向与固定支座", subNames);
            Assert.Contains("管托滑移与拉撑防振", subNames);

            var allPipeEntries = subCategories.SelectMany(kv => kv.Value).ToList();
            Assert.Equal(18, allPipeEntries.Count);
            Assert.Equal(18, allPipeEntries.Select(e => e.CommandName).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            // 确认所有子分类条目的 SubGroup 均保留「管道支吊架」前缀，保证关键字搜索兼容
            Assert.All(allPipeEntries, e => Assert.StartsWith("管道支吊架 - ", e.SubGroup, StringComparison.Ordinal));
        }

        [Theory]
        [InlineData("GRP_STEEL_DRAW", "SS_CAT_STEEL")]
        [InlineData("GRP_FRAMES_TRUSSES", "SS_CAT_FRAME")]
        [InlineData("GRP_PLATFORMS_STAIRS", "SS_CAT_PLATFORM")]
        [InlineData("GRP_PIPE_SUPPORTS", "SS_CAT_PIPE")]
        [InlineData("GRP_CHEMICAL_EQUIP", "SS_CAT_CHEM")]
        [InlineData("GRP_POWER_METALLURGY", "SS_CAT_POWER")]
        [InlineData("GRP_SPECIAL_INDUSTRIAL", "SS_CAT_SPECIAL")]
        [InlineData("GRP_ZONE_ASSEMBLIES", "SS_CAT_ZONE")]
        [InlineData("GRP_BRIDGES", "SS_PARAM_CATALOG")]
        [InlineData("GRP_CONN_BEAM_COL", "SS_CONN_CATALOG")]
        public void ResolveCatalogCommandForGroup_MapsAllIndustryAndConnectionGroups(string groupId, string expectedCommand)
        {
            string actual = ComponentStandardRegistry.ResolveCatalogCommandForGroup(groupId);
            Assert.Equal(expectedCommand, actual);
        }

        [Fact]
        public void CadSourceContracts_All8ExtendedPipeSupportsWiredForPlacementParamsGroupingAndCatalog()
        {
            string root = ResolveRepoRoot();

            string paramsSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Domain", "Models", "SteelStructureParams.cs"));
            string mcSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Commands", "ModelingCommands.cs"));
            string ssbSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Services", "Modeling", "SteelStructureBuilder.cs"));
            string psbSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Services", "Modeling", "PipeSupportBuilder.cs"));
            string extSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Services", "Modeling", "Extended3DSolidBuilders.cs"));
            string ribSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Ribbon", "SteelRibbonBuilder.cs"));
            string catSrc = File.ReadAllText(Path.Combine(root, "SteelStructureSuite", "Views", "ParametricCatalogWindow.xaml.cs"));

            foreach (ParametricStructureType type in ExtendedPipeSupportTypes)
            {
                string token = "ParametricStructureType." + type;
                // SteelStructureParams 应在 IsPipeSupport / DisplayName / Category / Summary / GetPresets 共 5 处覆盖
                Assert.True(CountOccurrences(paramsSrc, token) >= 5,
                    $"SteelStructureParams.cs 对 {token} 的覆盖不足 5 处。");
                // ModelingCommands 应在 CreateDefaultParamsForType 覆盖默认参数
                Assert.Contains("case " + token + ":", mcSrc);
                // SteelStructureBuilder 应在 预览/建模/算量 3 处路由至 PipeSupportBuilder
                Assert.True(CountOccurrences(ssbSrc, "case " + token + ":") >= 3,
                    $"SteelStructureBuilder.cs 对 {token} 的路由不足 3 处。");
                // PipeSupportBuilder 应在 BuildParts/BuildPreviewWireframe/CalculateBillItems 3 处实现
                Assert.True(CountOccurrences(psbSrc, "case " + token + ":") >= 3,
                    $"PipeSupportBuilder.cs 对 {token} 的实现不足 3 处。");
            }

            // 支吊架自动编组（不改变 STEEL_SUPPORT XData AppName）
            Assert.Contains("public const string PipeSupportXDataAppName = \"STEEL_SUPPORT\";", extSrc);
            Assert.Contains("GroupCreatedEntities(db, tr, createdIds,", extSrc);
            Assert.Contains("db.GroupDictionaryId", extSrc);

            // Ribbon 行业分类直接命令绑定 + 构件库二级子分类过滤
            Assert.Contains("ComponentStandardRegistry.ResolveCatalogCommandForGroup(group.GroupId)", ribSrc);
            Assert.Contains("ExtractSubCategoryLabel", catSrc);
            Assert.Contains("SUB:", catSrc);
        }

        private static int CountOccurrences(string text, string pattern)
        {
            int count = 0;
            int idx = 0;
            while ((idx = text.IndexOf(pattern, idx, StringComparison.Ordinal)) >= 0)
            {
                count++;
                idx += pattern.Length;
            }
            return count;
        }
    }
}
