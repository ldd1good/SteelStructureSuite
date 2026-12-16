using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class MenuStandardsAndLinkageTests
    {
        [Fact]
        public void RibbonMenuArchitecture_ZeroDuplicates_100PercentCoverage_AllWithStandards()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"菜单审计未通过: Duplicate=[{string.Join(",", audit.DuplicateCommands)}], " +
                $"UncoveredStruct=[{string.Join(",", audit.UncoveredStructureTypes)}], " +
                $"UncoveredConn=[{string.Join(",", audit.UncoveredConnectionTypes)}], " +
                $"MissingCitations=[{string.Join(",", audit.MissingStandardCitations)}]");

            Assert.Equal(6, audit.TotalPanels);
            Assert.Empty(audit.DuplicateCommands);
            Assert.Empty(audit.UncoveredStructureTypes);
            Assert.Empty(audit.UncoveredConnectionTypes);
            Assert.Empty(audit.MissingStandardCitations);
            Assert.Equal(146, ComponentStandardRegistry.StructureEntries.Count);
            Assert.Equal(46, ComponentStandardRegistry.ConnectionEntries.Count);

            // 验证按工程工作流排序的 6 大面板标题与顺序
            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            Assert.Equal(
                new[] { "轴网与建模", "编辑与辅助", "节点库", "算量出图", "库与管理", "帮助与系统" },
                panels.Select(p => p.Title).ToArray());

            // 面板 1：轴网与建模（保留 PANEL_PARAMETRIC 兼容构件库窗口，仅在 Ribbon 暴露结构轴网拆分下拉）
            var modelingPanel = panels[0];
            Assert.Equal("PANEL_PARAMETRIC", modelingPanel.PanelId);
            Assert.False(modelingPanel.CompactDropdowns, "轴网与建模面板不在 Ribbon 展开 8 大行业下拉，行业分类留在构件库中。");
            Assert.Equal("SS_PARAM_CATALOG", modelingPanel.UnifiedCatalogCommand);
            Assert.Equal(new[] { "SS_PARAM_CATALOG" }, modelingPanel.RibbonLargeCommands);
            Assert.Equal(
                new[] { "SS_COLUMN", "SS_MEMBER", "SS_PLATE", "SS_BRACE", "SS_LINE2STEEL", "SS_LINE_TO_PLATE", "SS_LINEAR_CHAIN", "SS_CONNECT_SETTINGS" },
                modelingPanel.RibbonSmallCommands);
            Assert.Equal(new[] { "GRP_AXIS_GRID_MODELING" }, modelingPanel.RibbonDropdownGroupIds);

            var axisGridGroup = modelingPanel.Groups.First(g => g.GroupId == "GRP_AXIS_GRID_MODELING");
            Assert.Equal("结构轴网", axisGridGroup.Title);
            Assert.Equal(
                new[]
                {
                    "SS_GRID",
                    "SS_GRID_COLUMNS",
                    "SS_GRID_BEAMS",
                    "SS_GRID_PLATFORM",
                    "SS_GRID_BRACES",
                    "SS_GRID_SYNC",
                    "SS_GRID_DETACH"
                },
                axisGridGroup.Items.Select(i => i.CommandName).ToArray());

            var drawGroup = modelingPanel.Groups.First(g => g.Title == "型钢绘制");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_LINEAR_CHAIN");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_LINE2STEEL");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_MEMBER");
            Assert.Contains(drawGroup.Items, i => i.CommandName == "SS_PLATE");

            var pipeGroup = modelingPanel.Groups.First(g => g.Title == "管道支吊架");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PIPESHOE");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PS_SPRING");
            Assert.Contains(pipeGroup.Items, i => i.CommandName == "SS_PS_PTFE");

            // 面板 2：编辑与辅助
            var assistPanel = panels[1];
            Assert.Equal("PANEL_MODEL_ASSIST", assistPanel.PanelId);
            var assistCommands = assistPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Equal(
                new[] { "SS_ALIGN", "SS_ARRAY", "SS_DROPZ0", "SS_GROUP", "SS_UNGROUP", "SS_EXPLODE_ZONE", "SS_EDIT", "SS_MATCH", "SS_RENUMBER", "SS_BATCH_SECTION", "SS_BATCH_MATERIAL" },
                assistCommands);

            // 面板 3：节点库（大按钮改为节点库 SS_CONN_CATALOG；节点深化 SS_CONN_DETAIL 与节点库重复已从 Ribbon 去除）
            var connPanel = panels[2];
            Assert.Equal("PANEL_CONNECTION", connPanel.PanelId);
            Assert.True(connPanel.CompactDropdowns, "节点深化面板应启用紧凑多列下拉，避免功能区横向溢出。");
            Assert.Equal(new[] { "SS_CONN_CATALOG" }, connPanel.RibbonLargeCommands);
            Assert.Equal(
                new[] { "SS_CONN_EDIT", "SS_ADDBASE", "SS_TRIM_MEMBER", "SS_CORNER_JOINT", "SS_CONN_SYNC", "SS_CONN_RENUMBER", "SS_CONN_REPORT", "SS_CONN_DXF" },
                connPanel.RibbonSmallCommands);
            var connGroupCommands = connPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Contains("SS_CONN_CATALOG", connGroupCommands);
            Assert.Contains("SS_CONN_SYNC", connGroupCommands);
            Assert.Contains("SS_CONN_RENUMBER", connGroupCommands);
            Assert.Contains("SS_ADDBASE", connGroupCommands);
            Assert.Contains("SS_TRIM_MEMBER", connGroupCommands);
            var connDropdownTitles = connPanel.Groups
                .Where(g => g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu)
                .Select(g => g.Title)
                .ToArray();
            Assert.Equal(
                new[] { "梁柱连接节点", "柱脚节点", "支撑与斜撑节点", "管桁架与网架节点", "预埋与附属节点" },
                connDropdownTitles);

            // 面板 4：算量出图（恢复 SS_DRAWCFG）
            var drawingPanel = panels[3];
            Assert.Equal("PANEL_TAKEOFF_DRAWING", drawingPanel.PanelId);
            Assert.Equal(new[] { "SS_CALC_CENTER" }, drawingPanel.RibbonLargeCommands);
            var drawingCommands = drawingPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Equal(new[] { "SS_CALC_CENTER", "SS_DRAWING", "SS_BATCHDRAW", "SS_SECTION_DRAW", "SS_DWGMERGE", "SS_DRAWCFG", "SS_BOM", "SS_BATCH_TAKEOFF", "SS_DSTV_EXPORT" }, drawingCommands);

            var calcGroup = drawingPanel.Groups.First(g => g.GroupId == "GRP_OUT_CALC");
            Assert.Equal("计算与复核", calcGroup.Title);
            Assert.Equal(new[] { "SS_CALC_CENTER" }, calcGroup.Items.Select(i => i.CommandName).ToArray());
            Assert.Single(drawingPanel.Groups.SelectMany(g => g.Items), i => i.CommandName == "SS_CALC_CENTER");

            var takeoffGroup = drawingPanel.Groups.First(g => g.GroupId == "GRP_OUT_TAKEOFF");
            Assert.Equal("材料统计", takeoffGroup.Title);
            Assert.Equal(RibbonGroupDisplayStyle.DropdownMenu, takeoffGroup.DisplayStyle);
            Assert.Equal(new[] { "SS_BOM", "SS_BATCH_TAKEOFF", "SS_DSTV_EXPORT" }, takeoffGroup.Items.Select(i => i.CommandName).ToArray());
            Assert.Single(drawingPanel.Groups.SelectMany(g => g.Items), i => i.CommandName == "SS_BOM");
            Assert.Single(drawingPanel.Groups.SelectMany(g => g.Items), i => i.CommandName == "SS_BATCH_TAKEOFF");

            // 面板 5：库与管理
            var mgrPanel = panels[4];
            Assert.Equal("PANEL_MODEL_MGR", mgrPanel.PanelId);
            Assert.Equal(new[] { "SS_MANAGER" }, mgrPanel.RibbonLargeCommands);
            Assert.Equal(new[] { "SS_SECTIONS", "SS_TEMPLATES", "SS_ASSEMBLY_LIBRARY", "SS_SAVETEMPLATE", "SS_SETTINGS" }, mgrPanel.RibbonSmallCommands);
            var mgrCommands = mgrPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Equal(new[] { "SS_MANAGER", "SS_SECTIONS", "SS_TEMPLATES", "SS_ASSEMBLY_LIBRARY", "SS_SAVETEMPLATE", "SS_SETTINGS" }, mgrCommands);

            // 面板 6：帮助与系统（保留 SS_HELP，不再单独出现 SS_STANDARDS）
            var helpPanel = panels[5];
            Assert.Equal("PANEL_HELP_STANDARDS", helpPanel.PanelId);
            var helpCommands = helpPanel.Groups.SelectMany(g => g.Items).Select(i => i.CommandName).ToList();
            Assert.Contains("SS_HELP", helpCommands);
            Assert.Contains("SS_RESETSETTINGS", helpCommands);
            Assert.Contains("SS_ABOUT", helpCommands);
            Assert.DoesNotContain("SS_STANDARDS", helpCommands);

            // 验证标准化命名修正
            Assert.Equal("钢板", ComponentStandardRegistry.GetByCommand("SS_PLATE")?.DisplayName);
            Assert.Equal("重型吊车梁", ComponentStandardRegistry.GetByCommand("SS_CRANE_BEAM")?.DisplayName);
            Assert.Equal("构件详图", ComponentStandardRegistry.GetByCommand("SS_DRAWING")?.DisplayName);
            Assert.Equal("参数刷", ComponentStandardRegistry.GetByCommand("SS_MATCH")?.DisplayName);
            Assert.Equal("解散编组", ComponentStandardRegistry.GetByCommand("SS_UNGROUP")?.DisplayName);
            Assert.Equal("拆为单件", ComponentStandardRegistry.GetByCommand("SS_EXPLODE_ZONE")?.DisplayName);
            Assert.Equal("单箱双室钢箱梁桥", ComponentStandardRegistry.GetByCommand("SS_BRIDGE_BOXGIRDER")?.DisplayName);
            Assert.Equal("系杆拱桥（钢管拱）", ComponentStandardRegistry.GetByCommand("SS_BRIDGE_TIEDARCH")?.DisplayName);
            Assert.Equal("钢桁梁桥", ComponentStandardRegistry.GetByCommand("SS_BRIDGE_TRUSSGIRDER")?.DisplayName);
            Assert.Equal("截面管理", ComponentStandardRegistry.GetByCommand("SS_SECTIONS")?.DisplayName);
            Assert.Equal("厂房柱列成套", ComponentStandardRegistry.GetByCommand("SS_ZONE_COLROW")?.DisplayName);
            Assert.Equal("管廊走道梯道成套", ComponentStandardRegistry.GetByCommand("SS_ZONE_CORRIDOR")?.DisplayName);
            Assert.Equal("完整材料统计", ComponentStandardRegistry.GetByCommand("SS_BOM")?.DisplayName);
            Assert.Equal("快速算量", ComponentStandardRegistry.GetByCommand("SS_BATCH_TAKEOFF")?.DisplayName);

            // 验证所有条目的 FullTooltip 均含规范依据
            Assert.All(ComponentStandardRegistry.AllEntries, e =>
            {
                Assert.Contains("【规范依据】", e.FullTooltip);
            });
        }

        [Fact]
        public void UnifiedNumbering_MergesIdenticalSteelPlatesAcrossConnections()
        {
            var cases = ConnectionDetailingTests.BuildStandardSixNodeCases();
            var ep1 = ConnectionDetailingPipeline.Execute(cases[0]);
            var ep2 = ConnectionDetailingPipeline.Execute(cases[0]); // 与 ep1 完全相同的端板节点
            var sp1 = ConnectionDetailingPipeline.Execute(cases[2]); // 主次梁剪力板节点

            var summary = UnifiedNumberingService.AssignConnectionAndPartNumbers(
                new List<ConnectionDetailingPackage> { ep1, ep2, sp1 }, "JD", "PL");

            Assert.Equal(3, summary.TotalConnections);
            Assert.True(summary.MergedDuplicateInstances > 0, "相同几何的钢板零件应自动归并复用件号");
            Assert.True(summary.UniquePlatePartTypes < summary.TotalPlatePartInstances);
            Assert.Contains(summary.MergedParts, m => m.UsedByConnectionIds.Count >= 2);
        }

        [Fact]
        public void ConnectionLinkageManager_DetectsStaleAndOrphaned_AndRefreshesAutomatically()
        {
            var mgr = new ConnectionLinkageManager();
            var input = ConnectionDetailingTests.BuildStandardSixNodeCases()[0]; // 梁柱端板刚接
            var pkg = ConnectionDetailingPipeline.Execute(input);

            var mainSnap = new MemberSnapshot
            {
                Handle = "H_COL_101",
                SectionName = input.MainSection.Name,
                H = input.MainSection.H,
                B = input.MainSection.B,
                Tw = input.MainSection.Tw,
                Tf = input.MainSection.Tf,
                SteelGrade = input.MainSteelGrade,
                ElevationMm = 0
            };
            var secSnap = new MemberSnapshot
            {
                Handle = "H_BEAM_201",
                SectionName = input.SecondarySection.Name,
                H = input.SecondarySection.H,
                B = input.SecondarySection.B,
                Tw = input.SecondarySection.Tw,
                Tf = input.SecondarySection.Tf,
                SteelGrade = input.SecondarySteelGrade,
                ElevationMm = 4500
            };

            mgr.RegisterConnection(input, mainSnap, secSnap, pkg);

            // 1. 初始未变更时应全部 Synced
            var initialMap = new Dictionary<string, MemberSnapshot>
            {
                [mainSnap.Handle] = mainSnap.Clone(),
                [secSnap.Handle] = secSnap.Clone()
            };
            var detect0 = mgr.DetectChanges(initialMap);
            Assert.Equal(1, detect0.SyncedCount);
            Assert.Equal(0, detect0.StaleCount);

            // 2. 修改次梁截面高度与钢号 -> 必须识别为 Stale
            var updatedSec = secSnap.Clone();
            updatedSec.SectionName = "HN450x200x9x14";
            updatedSec.H = 450;
            updatedSec.Tw = 9;
            updatedSec.Tf = 14;
            updatedSec.SteelGrade = SteelGrade.Q235;
            var changedMap = new Dictionary<string, MemberSnapshot>
            {
                [mainSnap.Handle] = mainSnap.Clone(),
                [updatedSec.Handle] = updatedSec
            };

            var detect1 = mgr.DetectChanges(changedMap);
            Assert.Equal(1, detect1.StaleCount);
            Assert.Equal(0, detect1.SyncedCount);

            // 3. 一键联动刷新 -> 自动重算并恢复 Synced
            var syncReport = mgr.SynchronizeStaleConnections(changedMap);
            Assert.Single(syncReport.RefreshedIds);
            Assert.Equal(1, syncReport.SyncedCount);
            Assert.Equal(0, syncReport.StaleCount);
            Assert.NotEmpty(syncReport.ChangeLogs);

            // 4. 删除主柱句柄 -> 必须识别为 Orphaned
            var orphanMap = new Dictionary<string, MemberSnapshot>
            {
                [updatedSec.Handle] = updatedSec
            };
            var detect2 = mgr.DetectChanges(orphanMap);
            Assert.Equal(1, detect2.OrphanedCount);
        }

        [Fact]
        public void StandardsReferenceHandbook_GeneratesHtmlWithToc()
        {
            string html = ComponentStandardRegistry.GenerateStandardsReferenceHtml();

            Assert.Contains("<html", html, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("目录", html);
            Assert.Contains("GB 50017-2017", html);
            Assert.Contains("HG/T 21629", html);
            Assert.Contains("16G519", html);
            Assert.Contains("JGJ 7-2010", html);
            Assert.Contains("GB 50051-2021", html);
        }
    }
}
