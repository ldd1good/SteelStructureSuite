using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Settings;

namespace SteelStructureSuite.Views
{
    public sealed class HelpPanelNode : INotifyPropertyChanged
    {
        private bool _isExpanded = true;
        private bool _isSelected;

        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<HelpGroupNode> Groups { get; set; } = new List<HelpGroupNode>();
        public string HeaderText => $"{Title} ({Groups.Sum(g => g.Entries.Count)})";

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                }
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class HelpGroupNode : INotifyPropertyChanged
    {
        private bool _isExpanded;
        private bool _isSelected;

        public string PanelTitle { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public List<HelpEntryNode> Entries { get; set; } = new List<HelpEntryNode>();
        public string HeaderText => $"{Title} ({Entries.Count})";

        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded != value)
                {
                    _isExpanded = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsExpanded)));
                }
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public sealed class HelpEntryNode : INotifyPropertyChanged
    {
        private bool _isSelected;

        public string PanelTitle { get; set; } = string.Empty;
        public string GroupTitle { get; set; } = string.Empty;
        public StandardCatalogEntry Entry { get; set; }
        public string Title => Entry?.DisplayName ?? string.Empty;
        public bool IsExpanded { get; set; }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    /// <summary>
    /// 帮助与规范速查窗口（WPF 原生左右分栏）：
    /// 左侧为「面板 → 分组 → 条目」可搜索目录树，右侧展示当前条目的名称、命令、功能、规范依据与操作步骤；
    /// 保留「在浏览器中打开」与「导出 HTML」，导出内容与窗口展示完全同源一致。
    /// </summary>
    public partial class HelpManualWindow : Window
    {
        private readonly List<RibbonMenuPanelSpec> _allPanels;
        private readonly string _browserHtml;
        private readonly string _exportHtml;
        private HelpEntryNode _currentEntryNode;
        private bool _isInitialized;

        public HelpManualWindow()
        {
            InitializeComponent();

            _allPanels = ComponentStandardRegistry.BuildOptimizedMenuPanels();

            string imageDir = ResolveImagesDirectory();
            string fileUri = string.IsNullOrEmpty(imageDir)
                ? "images/components/"
                : new Uri(imageDir.TrimEnd('\\', '/') + "/").AbsoluteUri;

            _browserHtml = ComponentStandardRegistry.GenerateStandardsReferenceHtml(fileUri);
            _exportHtml = ComponentStandardRegistry.GenerateStandardsReferenceHtml("images/components/");

            _isInitialized = true;
            RebuildTree(string.Empty);
            UserSettings.AlignWindowToAutoCadScreen(this);
        }

        private void RebuildTree(string keyword)
        {
            if (!_isInitialized || TreeToc == null) return;

            string q = (keyword ?? string.Empty).Trim();
            bool isSearching = !string.IsNullOrEmpty(q);
            var panelNodes = new List<HelpPanelNode>();
            int totalEntries = 0;

            foreach (RibbonMenuPanelSpec panel in _allPanels)
            {
                var groupNodes = new List<HelpGroupNode>();
                foreach (RibbonMenuGroupSpec grp in panel.Groups ?? Enumerable.Empty<RibbonMenuGroupSpec>())
                {
                    var entryNodes = new List<HelpEntryNode>();
                    foreach (StandardCatalogEntry item in grp.Items ?? Enumerable.Empty<StandardCatalogEntry>())
                    {
                        if (!isSearching || MatchesQuery(panel.Title, grp.Title, item, q))
                        {
                            entryNodes.Add(new HelpEntryNode
                            {
                                PanelTitle = panel.Title,
                                GroupTitle = grp.Title,
                                Entry = item
                            });
                        }
                    }

                    if (entryNodes.Count > 0)
                    {
                        totalEntries += entryNodes.Count;
                        groupNodes.Add(new HelpGroupNode
                        {
                            PanelTitle = panel.Title,
                            Title = grp.Title,
                            Entries = entryNodes,
                            IsExpanded = isSearching || (panelNodes.Count == 0 && groupNodes.Count == 0)
                        });
                    }
                }

                if (groupNodes.Count > 0)
                {
                    panelNodes.Add(new HelpPanelNode
                    {
                        Title = panel.Title,
                        Description = panel.Description ?? string.Empty,
                        Groups = groupNodes,
                        IsExpanded = true
                    });
                }
            }

            TreeToc.ItemsSource = panelNodes;
            TxtTotalCount.Text = $"{totalEntries} 项";
            TxtEmptySearch.Visibility = totalEntries == 0
                ? System.Windows.Visibility.Visible
                : System.Windows.Visibility.Collapsed;

            HelpEntryNode firstEntry = panelNodes
                .SelectMany(p => p.Groups)
                .SelectMany(g => g.Entries)
                .FirstOrDefault();

            if (firstEntry != null)
            {
                ShowEntryDetail(firstEntry);
            }
            else
            {
                ShowOverview("未找到匹配条目", "请尝试修改或清空左侧搜索关键字。", new List<HelpEntryNode>());
            }
        }

        private static bool MatchesQuery(string panelTitle, string groupTitle, StandardCatalogEntry item, string query)
        {
            if (item == null) return false;
            return Contains(panelTitle, query) ||
                   Contains(groupTitle, query) ||
                   Contains(item.DisplayName, query) ||
                   Contains(item.CommandName, query) ||
                   Contains(item.PrimaryStandardCode, query) ||
                   Contains(item.ClauseOrAtlasRef, query) ||
                   Contains(item.EngineeringSummary, query);
        }

        private static bool Contains(string text, string query) =>
            !string.IsNullOrEmpty(text) && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

        private void ShowEntryDetail(HelpEntryNode node)
        {
            _currentEntryNode = node;
            if (node?.Entry == null) return;

            StandardCatalogEntry item = node.Entry;
            PanelOverview.Visibility = System.Windows.Visibility.Collapsed;
            PanelEntryDetail.Visibility = System.Windows.Visibility.Visible;

            TxtDetailTitle.Text = item.DisplayName ?? string.Empty;
            TxtDetailCommand.Text = item.CommandName ?? string.Empty;
            TxtDetailPath.Text = $"所属目录：{node.PanelTitle}  ›  {node.GroupTitle}";
            TxtDetailSummary.Text = string.IsNullOrWhiteSpace(item.EngineeringSummary)
                ? "无补充功能说明。"
                : item.EngineeringSummary.Trim();

            var stdParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(item.PrimaryStandardCode))
                stdParts.Add(item.PrimaryStandardCode.Trim());
            if (item.SecondaryStandardCodes != null)
            {
                foreach (string sc in item.SecondaryStandardCodes)
                {
                    if (!string.IsNullOrWhiteSpace(sc) && !stdParts.Contains(sc.Trim(), StringComparer.OrdinalIgnoreCase))
                        stdParts.Add(sc.Trim());
                }
            }
            string stdLine = string.Join(" / ", stdParts);
            if (!string.IsNullOrWhiteSpace(item.ClauseOrAtlasRef))
            {
                stdLine = string.IsNullOrWhiteSpace(stdLine)
                    ? item.ClauseOrAtlasRef.Trim()
                    : $"{stdLine}（{item.ClauseOrAtlasRef.Trim()}）";
            }
            TxtDetailStandards.Text = string.IsNullOrWhiteSpace(stdLine) ? "通用工程规范" : stdLine;
            TxtDetailUsage.Text = ComponentStandardRegistry.BuildUserUsageHint(item);
        }

        private void ShowOverview(string title, string description, List<HelpEntryNode> entries)
        {
            _currentEntryNode = null;
            PanelEntryDetail.Visibility = System.Windows.Visibility.Collapsed;
            PanelOverview.Visibility = System.Windows.Visibility.Visible;

            TxtOverviewTitle.Text = title ?? string.Empty;
            TxtOverviewDesc.Text = string.IsNullOrWhiteSpace(description)
                ? $"当前目录下共包含 {entries?.Count ?? 0} 个功能条目。"
                : description;
            LstOverviewEntries.ItemsSource = entries ?? new List<HelpEntryNode>();
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized) return;
            RebuildTree(TxtSearch?.Text);
        }

        private void OnClearSearchClick(object sender, RoutedEventArgs e)
        {
            TxtSearch.Text = string.Empty;
            TxtSearch.Focus();
        }

        private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (!_isInitialized) return;

            if (e.NewValue is HelpEntryNode entryNode)
            {
                ShowEntryDetail(entryNode);
            }
            else if (e.NewValue is HelpGroupNode groupNode)
            {
                ShowOverview(
                    $"{groupNode.PanelTitle}  ›  {groupNode.Title}",
                    $"共 {groupNode.Entries.Count} 项功能，点击下方列表项查看详细规范与操作步骤。",
                    groupNode.Entries);
            }
            else if (e.NewValue is HelpPanelNode panelNode)
            {
                List<HelpEntryNode> all = panelNode.Groups.SelectMany(g => g.Entries).ToList();
                ShowOverview(panelNode.Title, panelNode.Description, all);
            }
        }

        private void OnOverviewEntrySelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized) return;
            if (LstOverviewEntries?.SelectedItem is HelpEntryNode node)
            {
                ShowEntryDetail(node);
            }
        }

        private void OnCopyCommandClick(object sender, RoutedEventArgs e)
        {
            string cmd = _currentEntryNode?.Entry?.CommandName;
            if (string.IsNullOrWhiteSpace(cmd)) return;
            try
            {
                Clipboard.SetText(cmd);
                TxtStatus.Text = $"已复制命令：{cmd}";
            }
            catch { }
        }

        private static string ResolveImagesDirectory()
        {
            string asmDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location) ?? string.Empty;
            string[] candidates =
            {
                Path.Combine(asmDir, "images", "components"),
                Path.Combine(asmDir, "docs", "images", "components"),
                Path.GetFullPath(Path.Combine(asmDir, "..", "images", "components")),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "images", "components")),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "docs", "images", "components")),
                Path.GetFullPath(Path.Combine(asmDir, "..", "..", "..", "docs", "images", "components"))
            };
            foreach (string dir in candidates)
            {
                if (Directory.Exists(dir)) return dir;
            }
            return null;
        }

        private void OnOpenInBrowserClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string path = Path.Combine(Path.GetTempPath(), "SteelStructureSuite_用户帮助.html");
                File.WriteAllText(path, _browserHtml, new UTF8Encoding(true));
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "打开默认浏览器失败：" + ex.Message, "打开失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnExportHtmlClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SaveFileDialog
            {
                Filter = "HTML 网页文件 (*.html)|*.html",
                FileName = "SteelStructureSuite_用户帮助.html"
            };
            if (dlg.ShowDialog(this) == true)
            {
                File.WriteAllText(dlg.FileName, _exportHtml, new UTF8Encoding(true));
                MessageBox.Show(this, "已导出 HTML：\n" + dlg.FileName, "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}
