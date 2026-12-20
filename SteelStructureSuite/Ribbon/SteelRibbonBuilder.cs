using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;
using SteelStructureSuite.Domain.Standards;

namespace SteelStructureSuite.Ribbon
{
    /// <summary>
    /// 功能区构建器（紧凑三行密度版）：
    /// 由 <see cref="ComponentStandardRegistry.BuildOptimizedMenuPanels"/> 动态驱动生成 6 大工作流面板；
    /// 全条 Ribbon 仅保留「构件库」1 个大按钮，其余入口统一为 16px 横排小按钮或小号下拉（每列最多 3 行），
    /// 8 个行业分类收敛为单个「行业分类」小号下拉菜单，保持三行 Ribbon 高度。
    /// </summary>
    public static class SteelRibbonBuilder
    {
        private const string TabId = "STEEL_STRUCTURE_SUITE_TAB";
        private const string PrimaryLargeCatalogCommand = "SS_PARAM_CATALOG";
        private const int MaxCompactRows = 3;

        /// <summary>功能区显示模式（统一使用紧凑单行密度）。</summary>
        public enum RibbonDisplayMode
        {
            Compact = 1
        }

        /// <summary>当前显示模式（统一使用紧凑单行密度）。</summary>
        public static RibbonDisplayMode DisplayMode
        {
            get => RibbonDisplayMode.Compact;
            set { }
        }

        /// <summary>检查当前功能区中是否已存在本插件选项卡。</summary>
        public static bool HasRibbonTab()
        {
            RibbonControl ribbon = ComponentManager.Ribbon;
            return ribbon != null && ribbon.FindTab(TabId) != null;
        }

        /// <summary>重建并显示功能区。</summary>
        public static void ToggleDisplayMode()
        {
            BuildOrShowRibbon(activateTab: true);
        }

        /// <summary>
        /// 基于 <see cref="ComponentStandardRegistry"/> 动态构建并显示 AutoCAD 顶部功能区选项卡。
        /// </summary>
        public static void BuildOrShowRibbon(bool activateTab = true)
        {
            RibbonControl ribbon = ComponentManager.Ribbon;
            if (ribbon == null) return;

            RibbonTab existingTab = ribbon.FindTab(TabId);
            if (existingTab != null)
                ribbon.Tabs.Remove(existingTab);

            RibbonTab tab = new RibbonTab
            {
                Title = "参数化钢结构",
                Id = TabId,
                IsVisible = true
            };

            List<RibbonMenuPanelSpec> panelSpecs = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            foreach (RibbonMenuPanelSpec panelSpec in panelSpecs)
            {
                RibbonPanelSource panelSource = CreatePanel(tab, panelSpec.Title);
                PopulateCompactPanel(panelSource, panelSpec);
            }

            ribbon.Tabs.Add(tab);
            if (activateTab)
            {
                tab.IsActive = true;
            }
        }

        /// <summary>
        /// 统一紧凑面板排布：
        /// - 仅 SS_PARAM_CATALOG（构件库）使用 32px 大按钮；
        /// - 其余所有命令与分组下拉统一使用 16px 横排小按钮/小号下拉，按每列最多 3 行分列排布；
        /// - PANEL_PARAMETRIC 中的 8 个行业分类收敛为 1 个「行业分类」小号级联下拉按钮。
        /// </summary>
        private static void PopulateCompactPanel(RibbonPanelSource panelSource, RibbonMenuPanelSpec panelSpec)
        {
            if (panelSource == null || panelSpec == null) return;

            var compactItems = new List<RibbonItem>();

            // 1. 若有快捷命令配置（轴网与建模、节点深化）
            if ((panelSpec.RibbonLargeCommands != null && panelSpec.RibbonLargeCommands.Count > 0) ||
                (panelSpec.RibbonSmallCommands != null && panelSpec.RibbonSmallCommands.Count > 0))
            {
                if (panelSpec.RibbonLargeCommands != null)
                {
                    foreach (string cmd in panelSpec.RibbonLargeCommands)
                    {
                        StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand(cmd);
                        if (entry == null) continue;
                        // 所有显式声明为大按钮的命令（构件库 / 节点库 / 模型管理）均渲染为 32px 大按钮，
                        // 并始终排在该面板最左侧（在紧凑小按钮列之前加入 panelSource.Items）。
                        panelSource.Items.Add(CreateLargeButton(entry));
                    }
                }

                if (panelSpec.RibbonSmallCommands != null)
                {
                    foreach (string cmd in panelSpec.RibbonSmallCommands)
                    {
                        StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand(cmd);
                        if (entry != null)
                        {
                            compactItems.Add(CreateSmallButton(entry));
                        }
                    }
                }

                var renderedDropdownIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // 指定下拉分组（如 结构轴网）：渲染为 16px 小号下拉，不再占大图标
                if (panelSpec.RibbonDropdownGroupIds != null && panelSpec.Groups != null)
                {
                    foreach (string groupId in panelSpec.RibbonDropdownGroupIds)
                    {
                        if (string.IsNullOrWhiteSpace(groupId)) continue;
                        RibbonMenuGroupSpec group = panelSpec.Groups.FirstOrDefault(
                            g => g != null && string.Equals(g.GroupId, groupId, StringComparison.OrdinalIgnoreCase));
                        if (group?.Items != null && group.Items.Count > 0)
                        {
                            compactItems.Add(CreateCompactDropdownMenu(group));
                            renderedDropdownIds.Add(group.GroupId);
                        }
                    }
                }

                // PANEL_PARAMETRIC：将 8 个行业分类合并为 1 个「行业分类」小号级联下拉
                if (string.Equals(panelSpec.PanelId, "PANEL_PARAMETRIC", StringComparison.OrdinalIgnoreCase) &&
                    panelSpec.Groups != null)
                {
                    List<RibbonMenuGroupSpec> industryGroups = panelSpec.Groups
                        .Where(g => g != null
                                    && g.Items != null
                                    && g.Items.Count > 0
                                    && (string.IsNullOrWhiteSpace(g.GroupId) || !renderedDropdownIds.Contains(g.GroupId)))
                        .ToList();
                    if (industryGroups.Count > 0)
                    {
                        compactItems.Add(CreateMergedIndustryDropdown(industryGroups));
                    }
                }
                // PANEL_CONNECTION：将 5 个节点分类下拉合并为 1 个「节点分类」小号级联下拉
                else if (string.Equals(panelSpec.PanelId, "PANEL_CONNECTION", StringComparison.OrdinalIgnoreCase) &&
                         panelSpec.Groups != null)
                {
                    List<RibbonMenuGroupSpec> nodeGroups = panelSpec.Groups
                        .Where(g => g != null
                                    && g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu
                                    && g.Items != null
                                    && g.Items.Count > 0
                                    && (string.IsNullOrWhiteSpace(g.GroupId) || !renderedDropdownIds.Contains(g.GroupId)))
                        .ToList();
                    if (nodeGroups.Count > 0)
                    {
                        int totalEntries = nodeGroups.Sum(g => g.Items.Count);
                        compactItems.Add(CreateMergedCascadeDropdown(
                            nodeGroups,
                            "节点分类",
                            "catalog",
                            "节点分类（全部节点深化）",
                            $"按 {nodeGroups.Count} 个分类快速调用全部 {totalEntries} 类节点深化命令。"));
                    }
                }
                else if (panelSpec.CompactDropdowns && panelSpec.Groups != null)
                {
                    List<RibbonMenuGroupSpec> dropdownGroups = panelSpec.Groups
                        .Where(g => g != null
                                    && g.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu
                                    && g.Items != null
                                    && g.Items.Count > 0
                                    && (string.IsNullOrWhiteSpace(g.GroupId) || !renderedDropdownIds.Contains(g.GroupId)))
                        .ToList();
                    foreach (RibbonMenuGroupSpec grp in dropdownGroups)
                    {
                        compactItems.Add(CreateCompactDropdownMenu(grp));
                    }
                }

                AddCompactColumns(panelSource, compactItems, MaxCompactRows);
                return;
            }

            // 2. 其余常规面板（编辑与辅助、算量出图、库与管理、帮助与系统）：全部压缩为 3 行小按钮/小下拉
            if (panelSpec.Groups != null)
            {
                foreach (RibbonMenuGroupSpec group in panelSpec.Groups)
                {
                    if (group?.Items == null || group.Items.Count == 0) continue;

                    if (group.DisplayStyle == RibbonGroupDisplayStyle.DropdownMenu)
                    {
                        compactItems.Add(CreateCompactDropdownMenu(group));
                    }
                    else
                    {
                        foreach (StandardCatalogEntry entry in group.Items)
                        {
                            compactItems.Add(CreateSmallButton(entry));
                        }
                    }
                }
            }

            AddCompactColumns(panelSource, compactItems, MaxCompactRows);
        }

        /// <summary>将 8 个行业分类合并为 1 个「行业分类」16px 小号下拉菜单（每项展开对应行业全部构件）。</summary>
        private static RibbonMenuButton CreateMergedIndustryDropdown(IList<RibbonMenuGroupSpec> groups)
        {
            int totalEntries = groups.Sum(g => g.Items?.Count ?? 0);
            return CreateMergedCascadeDropdown(
                groups,
                "行业分类",
                "catalog",
                "行业分类（全部参数化构件）",
                $"按 {groups.Count} 个行业分类快速调用全部 {totalEntries} 类参数化钢结构构件。");
        }

        /// <summary>
        /// 将多个分组合并为 1 个 16px 小号级联下拉菜单（每项展开对应分组全部命令）。
        /// 供行业分类与节点分类共用，功能项与命令入口不减少。
        /// </summary>
        private static RibbonMenuButton CreateMergedCascadeDropdown(
            IList<RibbonMenuGroupSpec> groups,
            string rootText,
            string rootGlyph,
            string tooltipTitle,
            string tooltipContent)
        {
            var rootMenu = new RibbonMenuButton
            {
                Text = rootText,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Standard,
                Orientation = Orientation.Horizontal,
                Image = RibbonIconFactory.Create(16, rootGlyph),
                IsSplit = false,
                ToolTip = new RibbonToolTip
                {
                    Title = tooltipTitle,
                    Content = tooltipContent
                }
            };

            foreach (RibbonMenuGroupSpec group in groups)
            {
                string catCmd = ComponentStandardRegistry.ResolveCatalogCommandForGroup(group.GroupId);
                var catItem = new RibbonMenuItem
                {
                    Text = $"{group.Title} ({group.Items.Count})",
                    Image = RibbonIconFactory.Create(16, group.Glyph),
                    ShowImage = true,
                    CommandParameter = FormatCommandParameter(catCmd),
                    CommandHandler = new CadRibbonCommandHandler(),
                    ToolTip = new RibbonToolTip
                    {
                        Title = group.Title,
                        Content = $"包含 {group.Items.Count} 项：点击打开该行业构件库，或悬停展开直接调用。"
                    }
                };

                // 子菜单首项提供显式「打开该行业构件库」入口，规避部分 AutoCAD 版本点击父级子菜单头不触发命令的问题
                catItem.Items.Add(new RibbonMenuItem
                {
                    Text = $"打开「{group.Title}」构件库...",
                    Image = RibbonIconFactory.Create(16, "catalog"),
                    ShowImage = true,
                    CommandParameter = FormatCommandParameter(catCmd),
                    CommandHandler = new CadRibbonCommandHandler(),
                    ToolTip = new RibbonToolTip
                    {
                        Title = $"打开「{group.Title}」构件库",
                        Content = $"在参数化构件库窗口中直接定位到「{group.Title}」分类。",
                        Command = catCmd
                    }
                });

                foreach (StandardCatalogEntry entry in group.Items)
                {
                    catItem.Items.Add(new RibbonMenuItem
                    {
                        Text = entry.DisplayName,
                        Image = RibbonIconFactory.Create(16, entry.Glyph),
                        ShowImage = true,
                        CommandParameter = FormatCommandParameter(entry.CommandName),
                        CommandHandler = new CadRibbonCommandHandler(),
                        ToolTip = CreateToolTip(entry)
                    });
                }

                rootMenu.Items.Add(catItem);
            }

            return rootMenu;
        }

        /// <summary>把单个分组构建为 16px 横排小号下拉菜单按钮。</summary>
        private static RibbonMenuButton CreateCompactDropdownMenu(RibbonMenuGroupSpec group)
        {
            string standardsPreview = string.Join(
                " / ",
                group.Items
                    .Select(i => i.PrimaryStandardCode)
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(4));

            string groupTip = string.IsNullOrWhiteSpace(standardsPreview)
                ? $"展开选择具体功能（共 {group.Items.Count} 项）"
                : $"展开选择具体功能（共 {group.Items.Count} 项）\n【主要规范】{standardsPreview}";

            var menu = new RibbonMenuButton
            {
                Text = group.Title,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Standard,
                Orientation = Orientation.Horizontal,
                Image = RibbonIconFactory.Create(16, group.Glyph),
                IsSplit = false,
                ToolTip = new RibbonToolTip
                {
                    Title = group.Title,
                    Content = groupTip
                }
            };

            foreach (StandardCatalogEntry entry in group.Items)
            {
                menu.Items.Add(new RibbonMenuItem
                {
                    Text = entry.DisplayName,
                    Image = RibbonIconFactory.Create(16, entry.Glyph),
                    ShowImage = true,
                    CommandParameter = FormatCommandParameter(entry.CommandName),
                    CommandHandler = new CadRibbonCommandHandler(),
                    ToolTip = CreateToolTip(entry)
                });
            }

            return menu;
        }

        /// <summary>按「每列最多 maxRows 行」将小按钮与小号下拉紧凑分列排布。</summary>
        private static void AddCompactColumns(
            RibbonPanelSource panel,
            IList<RibbonItem> items,
            int maxRows = MaxCompactRows)
        {
            if (items == null || items.Count == 0) return;

            for (int start = 0; start < items.Count; start += maxRows)
            {
                var col = new RibbonRowPanel();
                int end = Math.Min(start + maxRows, items.Count);
                for (int i = start; i < end; i++)
                {
                    if (i > start) col.Items.Add(CreateRowBreak());
                    col.Items.Add(items[i]);
                }
                panel.Items.Add(col);
            }
        }

        private static RibbonPanelSource CreatePanel(RibbonTab tab, string title)
        {
            RibbonPanelSource source = new RibbonPanelSource { Title = title };
            RibbonPanel panel = new RibbonPanel { Source = source };
            tab.Panels.Add(panel);
            return source;
        }

        private static RibbonButton CreateLargeButton(StandardCatalogEntry entry)
        {
            return new RibbonButton
            {
                Text = entry.DisplayName,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Large,
                Orientation = Orientation.Vertical,
                LargeImage = RibbonIconFactory.Create(32, entry.Glyph),
                Image = RibbonIconFactory.Create(16, entry.Glyph),
                CommandParameter = FormatCommandParameter(entry.CommandName),
                CommandHandler = new CadRibbonCommandHandler(),
                ToolTip = CreateToolTip(entry)
            };
        }

        private static RibbonButton CreateSmallButton(StandardCatalogEntry entry, bool active = false)
        {
            return new RibbonButton
            {
                Text = entry.DisplayName,
                ShowText = true,
                ShowImage = true,
                Size = RibbonItemSize.Standard,
                Orientation = Orientation.Horizontal,
                Image = RibbonIconFactory.Create(16, entry.Glyph, active),
                CommandParameter = FormatCommandParameter(entry.CommandName),
                CommandHandler = new CadRibbonCommandHandler(),
                ToolTip = CreateToolTip(entry)
            };
        }

        private static RibbonToolTip CreateToolTip(StandardCatalogEntry entry)
        {
            return new RibbonToolTip
            {
                Title = entry.DisplayName,
                Content = entry.FullTooltip,
                Command = (entry.CommandName ?? string.Empty).Trim()
            };
        }

        private static string FormatCommandParameter(string commandName)
        {
            string trimmed = (commandName ?? string.Empty).Trim();
            return string.IsNullOrEmpty(trimmed) ? string.Empty : trimmed + " ";
        }

        private static RibbonRowBreak CreateRowBreak() => new RibbonRowBreak();

        private class CadRibbonCommandHandler : System.Windows.Input.ICommand
        {
            public event EventHandler CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object parameter) => true;

            public void Execute(object parameter)
            {
                string cmd;
                if (parameter is RibbonSplitButton splitBtn)
                {
                    cmd = (splitBtn.Current as RibbonCommandItem)?.CommandParameter as string
                          ?? splitBtn.CommandParameter as string;
                }
                else if (parameter is RibbonCommandItem cmdItem)
                {
                    cmd = cmdItem.CommandParameter as string;
                }
                else
                {
                    cmd = parameter as string;
                }

                if (string.IsNullOrWhiteSpace(cmd)) return;

                Document doc = Application.DocumentManager.MdiActiveDocument;
                doc?.SendStringToExecute(cmd, true, false, true);
            }
        }
    }
}
