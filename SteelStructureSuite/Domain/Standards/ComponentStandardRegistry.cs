using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;

namespace SteelStructureSuite.Domain.Standards
{
    /// <summary>
    /// 构件、支吊架、深化节点与辅助命令的权威规范依据注册条目（纯领域模型，零 AutoCAD/WPF 依赖）。
    /// </summary>
    /// <summary>
    /// 构件或节点单参数构造边界约束（用于规范复核与参数合法性校核）。
    /// </summary>
    public sealed class ConstructionBoundRule
    {
        public string Parameter { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public string Unit { get; set; }
        public string Basis { get; set; }

        public ConstructionBoundRule()
        {
        }

        public ConstructionBoundRule(string parameter, double min, double max, string unit, string basis)
        {
            Parameter = parameter;
            Min = min;
            Max = max;
            Unit = unit;
            Basis = basis;
        }
    }

    public sealed class StandardCatalogEntry
    {
        public string Key { get; set; }
        public string DisplayName { get; set; }
        public string Category { get; set; }
        public string SubGroup { get; set; }
        public string CommandName { get; set; }
        public string Glyph { get; set; }
        public string PrimaryStandardCode { get; set; }
        public List<string> SecondaryStandardCodes { get; set; } = new List<string>();
        public string ClauseOrAtlasRef { get; set; }
        public string EngineeringSummary { get; set; }
        public bool HasCalculationEngine { get; set; }
        public bool HasDxfDetailEngine { get; set; }
        public ParametricStructureType? StructureType { get; set; }
        public ConnectionType? ConnectionType { get; set; }
        public List<ConstructionBoundRule> ConstructionBounds { get; set; } = new List<ConstructionBoundRule>();

        internal StandardCatalogEntry WithBound(string parameter, double min, double max, string unit, string basis)
        {
            ConstructionBounds.Add(new ConstructionBoundRule(parameter, min, max, unit, basis));
            return this;
        }

        /// <summary>
        /// 自动拼接工程功能说明与规范图集依据，供 Ribbon Tooltip 与规范手册统一复用。
        /// </summary>
        public string FullTooltip
        {
            get
            {
                var sb = new StringBuilder();
                if (!string.IsNullOrWhiteSpace(EngineeringSummary))
                {
                    sb.Append(EngineeringSummary.Trim());
                }

                var stdParts = new List<string>();
                if (!string.IsNullOrWhiteSpace(PrimaryStandardCode))
                {
                    stdParts.Add(PrimaryStandardCode.Trim());
                }
                if (SecondaryStandardCodes != null)
                {
                    foreach (string s in SecondaryStandardCodes)
                    {
                        if (!string.IsNullOrWhiteSpace(s))
                        {
                            stdParts.Add(s.Trim());
                        }
                    }
                }

                if (stdParts.Count > 0 || !string.IsNullOrWhiteSpace(ClauseOrAtlasRef))
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append("【规范依据】");
                    sb.Append(string.Join(" / ", stdParts));
                    if (!string.IsNullOrWhiteSpace(ClauseOrAtlasRef))
                    {
                        sb.Append("（");
                        sb.Append(ClauseOrAtlasRef.Trim());
                        sb.Append("）");
                    }
                }

                if (HasCalculationEngine || HasDxfDetailEngine)
                {
                    var caps = new List<string>();
                    if (HasCalculationEngine) caps.Add("国标计算复核");
                    if (HasDxfDetailEngine) caps.Add("详图引擎");
                    sb.Append("\n【内置能力】");
                    sb.Append(string.Join(" + ", caps));
                }

                return sb.ToString();
            }
        }
    }

    /// <summary>
    /// Ribbon 分组呈现方式。
    /// </summary>
    public enum RibbonGroupDisplayStyle
    {
        LargeButtons = 0,
        DropdownMenu = 1,
        SmallButtonColumns = 2
    }

    /// <summary>
    /// Ribbon 面板内的功能分组规范模型。
    /// </summary>
    public sealed class RibbonMenuGroupSpec
    {
        public string GroupId { get; set; }
        public string Title { get; set; }
        public string Glyph { get; set; }
        public RibbonGroupDisplayStyle DisplayStyle { get; set; }
        public int MaxRows { get; set; } = 3;
        public List<StandardCatalogEntry> Items { get; set; } = new List<StandardCatalogEntry>();
    }

    /// <summary>
    /// Ribbon 顶层面板规范模型。
    /// </summary>
    public sealed class RibbonMenuPanelSpec
    {
        public string PanelId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        /// <summary>true 时把本面板内的所有 DropdownMenu 分组压成多列小号下拉按钮，避免功能区横向溢出。</summary>
        public bool CompactDropdowns { get; set; }
        /// <summary>非空时该面板只渲染一个统一入口按钮（例如参数化构件库窗口），分组数据仍保留用于审计与文档。</summary>
        public string UnifiedCatalogCommand { get; set; }
        /// <summary>当面板使用紧凑快捷入口时，按此命令列表渲染（大按钮 + 小按钮列），分组数据仍保留用于审计与文档。</summary>
        public List<string> RibbonLargeCommands { get; set; } = new List<string>();
        public List<string> RibbonSmallCommands { get; set; } = new List<string>();
        /// <summary>需要以大号拆分/下拉按钮形式直接呈现在 Ribbon 上的分组 ID（不渲染面板内其他目录分组）。</summary>
        public List<string> RibbonDropdownGroupIds { get; set; } = new List<string>();
        public List<RibbonMenuGroupSpec> Groups { get; set; } = new List<RibbonMenuGroupSpec>();
    }

    /// <summary>
    /// 菜单架构与规范覆盖度自动审计结果。
    /// </summary>
    public sealed class RibbonMenuAuditResult
    {
        public int TotalPanels { get; set; }
        public int TotalGroups { get; set; }
        public int TotalCommands { get; set; }
        public List<string> DuplicateCommands { get; set; } = new List<string>();
        public List<ParametricStructureType> UncoveredStructureTypes { get; set; } = new List<ParametricStructureType>();
        public List<ConnectionType> UncoveredConnectionTypes { get; set; } = new List<ConnectionType>();
        public List<string> MissingStandardCitations { get; set; } = new List<string>();

        public bool IsClean =>
            TotalPanels == 6 &&
            DuplicateCommands.Count == 0 &&
            UncoveredStructureTypes.Count == 0 &&
            UncoveredConnectionTypes.Count == 0 &&
            MissingStandardCitations.Count == 0;
    }

    /// <summary>
    /// SteelStructureSuite 权威规范依据注册表与无冗余 Ribbon 菜单架构模型。
    /// 覆盖全部 60 类 ParametricStructureType、12 类 ConnectionType 及全套建模/管理/出图辅助命令。
    /// </summary>
    public static class ComponentStandardRegistry
    {
        private static readonly Lazy<IReadOnlyList<StandardCatalogEntry>> _allEntries =
            new Lazy<IReadOnlyList<StandardCatalogEntry>>(BuildAllEntries);

        private static readonly Lazy<IReadOnlyDictionary<ParametricStructureType, StandardCatalogEntry>> _byStructureType =
            new Lazy<IReadOnlyDictionary<ParametricStructureType, StandardCatalogEntry>>(() =>
                _allEntries.Value
                    .Where(e => e.StructureType.HasValue)
                    .ToDictionary(e => e.StructureType.Value, e => e));

        private static readonly Lazy<IReadOnlyDictionary<ConnectionType, StandardCatalogEntry>> _byConnectionType =
            new Lazy<IReadOnlyDictionary<ConnectionType, StandardCatalogEntry>>(() =>
                _allEntries.Value
                    .Where(e => e.ConnectionType.HasValue)
                    .ToDictionary(e => e.ConnectionType.Value, e => e));

        private static readonly Lazy<IReadOnlyDictionary<string, StandardCatalogEntry>> _byCommand =
            new Lazy<IReadOnlyDictionary<string, StandardCatalogEntry>>(() =>
                _allEntries.Value
                    .ToDictionary(e => NormalizeCommand(e.CommandName), e => e, StringComparer.OrdinalIgnoreCase));

        /// <summary>获取注册表内全部规范条目。</summary>
        public static IReadOnlyList<StandardCatalogEntry> AllEntries => _allEntries.Value;

        /// <summary>获取全部 60 类参数化构件/支吊架条目。</summary>
        public static IReadOnlyList<StandardCatalogEntry> StructureEntries =>
            _allEntries.Value.Where(e => e.StructureType.HasValue).ToList();

        /// <summary>获取全部 12 类深化节点条目。</summary>
        public static IReadOnlyList<StandardCatalogEntry> ConnectionEntries =>
            _allEntries.Value.Where(e => e.ConnectionType.HasValue).ToList();

        /// <summary>按参数化构件枚举查询规范条目。</summary>
        public static StandardCatalogEntry GetByStructureType(ParametricStructureType type)
        {
            return _byStructureType.Value.TryGetValue(type, out StandardCatalogEntry entry) ? entry : null;
        }

        /// <summary>按深化节点枚举查询规范条目。</summary>
        public static StandardCatalogEntry GetByConnectionType(ConnectionType type)
        {
            return _byConnectionType.Value.TryGetValue(type, out StandardCatalogEntry entry) ? entry : null;
        }

        /// <summary>按 AutoCAD 命令名查询规范条目（忽略大小写与首尾空格）。</summary>
        public static StandardCatalogEntry GetByCommand(string commandName)
        {
            if (string.IsNullOrWhiteSpace(commandName)) return null;
            return _byCommand.Value.TryGetValue(NormalizeCommand(commandName), out StandardCatalogEntry entry) ? entry : null;
        }

        /// <summary>
        /// 构建按工程工作流排序的 6 大零冗余优化面板：
        /// 1. 轴网与建模  2. 编辑与辅助  3. 节点深化  4. 算量出图  5. 库与管理  6. 帮助与系统
        /// </summary>
        /// <summary>
        /// 将行业分组 GroupId 映射到对应的参数化构件库入口命令（供 Ribbon「行业分类」直接定位打开）。
        /// 未单独定义 SS_CAT_* 的行业分组安全回退至统一构件库命令 SS_PARAM_CATALOG。
        /// </summary>
        public static string ResolveCatalogCommandForGroup(string groupId)
        {
            if (string.IsNullOrWhiteSpace(groupId)) return "SS_PARAM_CATALOG";
            switch (groupId.Trim().ToUpperInvariant())
            {
                case "GRP_STEEL_DRAW": return "SS_CAT_STEEL";
                case "GRP_FRAMES_TRUSSES": return "SS_CAT_FRAME";
                case "GRP_PLATFORMS_STAIRS": return "SS_CAT_PLATFORM";
                case "GRP_PIPE_SUPPORTS": return "SS_CAT_PIPE";
                case "GRP_CHEMICAL_EQUIP": return "SS_CAT_CHEM";
                case "GRP_POWER_METALLURGY": return "SS_CAT_POWER";
                case "GRP_SPECIAL_INDUSTRIAL": return "SS_CAT_SPECIAL";
                case "GRP_ZONE_ASSEMBLIES": return "SS_CAT_ZONE";
                default:
                    if (groupId.Trim().StartsWith("GRP_CONN_", StringComparison.OrdinalIgnoreCase))
                        return "SS_CONN_CATALOG";
                    return "SS_PARAM_CATALOG";
            }
        }

        /// <summary>
        /// 返回管道支吊架分组（GRP_PIPE_SUPPORTS）下的细分子分类字典（子分类显示名 -> 构件列表）。
        /// </summary>
        public static IReadOnlyList<KeyValuePair<string, List<StandardCatalogEntry>>> GetPipeSupportSubCategories()
        {
            var panels = BuildOptimizedMenuPanels();
            var pipeGroup = panels
                .Where(p => p.PanelId == "PANEL_PARAMETRIC")
                .SelectMany(p => p.Groups)
                .FirstOrDefault(g => string.Equals(g.GroupId, "GRP_PIPE_SUPPORTS", StringComparison.OrdinalIgnoreCase));

            var result = new List<KeyValuePair<string, List<StandardCatalogEntry>>>();
            if (pipeGroup?.Items == null) return result;

            var orderedKeys = new List<string>();
            var map = new Dictionary<string, List<StandardCatalogEntry>>(StringComparer.OrdinalIgnoreCase);

            foreach (StandardCatalogEntry entry in pipeGroup.Items)
            {
                if (entry == null || !entry.StructureType.HasValue) continue;
                string sub = ExtractSubCategoryLabel(entry.SubGroup, pipeGroup.Title);
                if (!map.TryGetValue(sub, out List<StandardCatalogEntry> bucket))
                {
                    bucket = new List<StandardCatalogEntry>();
                    map[sub] = bucket;
                    orderedKeys.Add(sub);
                }
                bucket.Add(entry);
            }

            foreach (string key in orderedKeys)
            {
                result.Add(new KeyValuePair<string, List<StandardCatalogEntry>>(key, map[key]));
            }
            return result;
        }

        public static string ExtractSubCategoryLabel(string subGroup, string fallbackGroupTitle)
        {
            if (string.IsNullOrWhiteSpace(subGroup)) return fallbackGroupTitle ?? string.Empty;
            int idx = subGroup.IndexOf(" - ", StringComparison.Ordinal);
            if (idx >= 0 && idx + 3 < subGroup.Length)
            {
                return subGroup.Substring(idx + 3).Trim();
            }
            return subGroup.Trim();
        }

        public static List<RibbonMenuPanelSpec> BuildOptimizedMenuPanels()
        {
            return new List<RibbonMenuPanelSpec>
            {
                // 面板 1：轴网与建模（构件库大按钮 + 6项高频建模小按钮 + 结构轴网大号拆分下拉；8大行业分类保留在 Groups 供构件库窗口与审计使用）
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_PARAMETRIC",
                    Title = "轴网与建模",
                    Description = "结构轴网与联动建模、常用型钢直绘及 122 类全行业参数化构件库",
                    CompactDropdowns = false,
                    UnifiedCatalogCommand = "SS_PARAM_CATALOG",
                    RibbonLargeCommands = new List<string> { "SS_PARAM_CATALOG" },
                    RibbonSmallCommands = new List<string>
                    {
                        "SS_COLUMN", "SS_MEMBER", "SS_PLATE",
                        "SS_BRACE", "SS_LINE2STEEL", "SS_LINE_TO_PLATE", "SS_LINEAR_CHAIN", "SS_CONNECT_SETTINGS"
                    },
                    RibbonDropdownGroupIds = new List<string> { "GRP_AXIS_GRID_MODELING" },
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_AXIS_GRID_MODELING",
                            Title = "结构轴网",
                            Glyph = "grid",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_GRID"),
                                RequireCmd("SS_GRID_COLUMNS"),
                                RequireCmd("SS_GRID_BEAMS"),
                                RequireCmd("SS_GRID_PLATFORM"),
                                RequireCmd("SS_GRID_BRACES"),
                                RequireCmd("SS_GRID_SYNC"),
                                RequireCmd("SS_GRID_DETACH")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_STEEL_DRAW",
                            Title = "型钢绘制",
                            Glyph = "member",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.SteelColumn),
                                RequireStruct(ParametricStructureType.LinearSteelMember),
                                RequireStruct(ParametricStructureType.SteelPlate),
                                RequireCmd("SS_BRACE"),
                                RequireCmd("SS_LINEAR_CHAIN"),
                                RequireCmd("SS_CONNECT_SETTINGS"),
                                RequireCmd("SS_LINE2STEEL"),
                                RequireCmd("SS_LINE_TO_PLATE"),
                                RequireCmd("SS_PLATE_WEIR"),
                                RequireCmd("SS_PLATE_TROUGH"),
                                RequireCmd("SS_PLATE_HOPPER"),
                                RequireCmd("SS_PLATE_WAVE"),
                                RequireStruct(ParametricStructureType.ArcSteelMember),
                                RequireStruct(ParametricStructureType.SpiralSteelMember)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_FRAMES_TRUSSES",
                            Title = "厂房框架与屋盖",
                            Glyph = "portal",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.PortalFrame),
                                RequireStruct(ParametricStructureType.MultiSpanPortalFrame),
                                RequireStruct(ParametricStructureType.BracedFrame),
                                RequireStruct(ParametricStructureType.DoubleTierFrame),
                                RequireStruct(ParametricStructureType.MultiBaySpaceFrame),
                                RequireStruct(ParametricStructureType.RoofTruss),
                                RequireStruct(ParametricStructureType.PipeBridgeTruss),
                                RequireStruct(ParametricStructureType.GableEndWindColumnFrame),
                                RequireStruct(ParametricStructureType.MezzanineCompositeFrame),
                                RequireStruct(ParametricStructureType.SingleSlopePortalFrame),
                                RequireStruct(ParametricStructureType.HighLowSpanPortalFrame),
                                RequireStruct(ParametricStructureType.CranePortalFrame),
                                RequireStruct(ParametricStructureType.SkylightPortalFrame),
                                RequireStruct(ParametricStructureType.GableEndColumn),
                                RequireStruct(ParametricStructureType.WallGirtBeam),
                                RequireStruct(ParametricStructureType.RoofHorizontalBracing),
                                RequireStruct(ParametricStructureType.LongitudinalTieStrut),
                                RequireStruct(ParametricStructureType.KneeBraceStrut),
                                RequireStruct(ParametricStructureType.SagRodBracing),
                                RequireStruct(ParametricStructureType.RoofSteelGutter),
                                RequireStruct(ParametricStructureType.EccentricBracedFrame),
                                RequireStruct(ParametricStructureType.BucklingRestrainedBraceFrame),
                                RequireStruct(ParametricStructureType.CompositeFloorBeam),
                                RequireStruct(ParametricStructureType.OutriggerTruss),
                                RequireStruct(ParametricStructureType.BeltTruss),
                                RequireStruct(ParametricStructureType.TransferTruss),
                                RequireStruct(ParametricStructureType.AngleSteelRoofTruss),
                                RequireStruct(ParametricStructureType.SteelTransferGirderTruss),
                                RequireStruct(ParametricStructureType.RoofSkylightFrame),
                                RequireStruct(ParametricStructureType.SteppedLatticeColumn),
                                RequireStruct(ParametricStructureType.CraneTrussGirderBrake),
                                RequireStruct(ParametricStructureType.RebarTrussDeckUnit),
                                RequireStruct(ParametricStructureType.RidgeVentilatorFrame)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_PLATFORMS_STAIRS",
                            Title = "平台梯道与栏杆",
                            Glyph = "platform",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.SpacePlatform),
                                RequireStruct(ParametricStructureType.CantileverBracket),
                                RequireStruct(ParametricStructureType.CantileverWalkway),
                                RequireStruct(ParametricStructureType.StraightStair),
                                RequireStruct(ParametricStructureType.SpiralStair),
                                RequireStruct(ParametricStructureType.SafetyCagedLadder),
                                RequireStruct(ParametricStructureType.HandrailGuardrail),
                                RequireStruct(ParametricStructureType.CrossoverStairBridge),
                                RequireStruct(ParametricStructureType.CantileverInspectionPlatform),
                                RequireStruct(ParametricStructureType.SlabSpiralStair),
                                RequireStruct(ParametricStructureType.GratingPlateLayout),
                                RequireStruct(ParametricStructureType.RoofAccessLadder)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_PIPE_SUPPORTS",
                            Title = "管道支吊架",
                            Glyph = "ps_portal",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.PipeShoeSupport),
                                RequireStruct(ParametricStructureType.PipeCantileverSupport),
                                RequireStruct(ParametricStructureType.PipeTriangularSupport),
                                RequireStruct(ParametricStructureType.PipeLFrameSupport),
                                RequireStruct(ParametricStructureType.PipeTFrameSupport),
                                RequireStruct(ParametricStructureType.PipePortalSupport),
                                RequireStruct(ParametricStructureType.PipeSingleRodHanger),
                                RequireStruct(ParametricStructureType.PipeDoubleRodHanger),
                                RequireStruct(ParametricStructureType.PipeTrunnionSupport),
                                RequireStruct(ParametricStructureType.PipeAdjustableSupport),
                                RequireStruct(ParametricStructureType.PipeSpringHanger),
                                RequireStruct(ParametricStructureType.PipeConstantSpringHanger),
                                RequireStruct(ParametricStructureType.PipeGuideStopSupport),
                                RequireStruct(ParametricStructureType.PipeAnchorFixedSupport),
                                RequireStruct(ParametricStructureType.PipeSlidingPtfeShoe),
                                RequireStruct(ParametricStructureType.PipeCryogenicInsulatedSupport),
                                RequireStruct(ParametricStructureType.PipeRiserClampSupport),
                                RequireStruct(ParametricStructureType.PipeSwayBraceSnubber),
                                RequireCmd("SS_SUPPORT_TO_2D")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CHEMICAL_EQUIP",
                            Title = "化工与储运设备",
                            Glyph = "tower",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.TowerCircularPlatform),
                                RequireStruct(ParametricStructureType.VerticalVesselSkirt),
                                RequireStruct(ParametricStructureType.VesselSupport),
                                RequireStruct(ParametricStructureType.TankRoofHandrail),
                                RequireStruct(ParametricStructureType.HeatExchangerRackFrame),
                                RequireStruct(ParametricStructureType.FlareStackGuyedTower),
                                RequireStruct(ParametricStructureType.MultiTierPipeRack),
                                RequireStruct(ParametricStructureType.FurnaceSteelFrame),
                                RequireStruct(ParametricStructureType.StorageTankShell),
                                RequireStruct(ParametricStructureType.PipeSaddleSupport),
                                RequireStruct(ParametricStructureType.ColdBoxSteelFrame),
                                RequireStruct(ParametricStructureType.SphericalTankLegSupport),
                                RequireStruct(ParametricStructureType.LoadingRackPlatform)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_POWER_METALLURGY",
                            Title = "电力冶金与新能源",
                            Glyph = "gantry",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.SubstationGantryFrame),
                                RequireStruct(ParametricStructureType.SubstationLightningMast),
                                RequireStruct(ParametricStructureType.SubstationEquipmentSupport),
                                RequireStruct(ParametricStructureType.SubstationBusbarBridge),
                                RequireStruct(ParametricStructureType.SubstationTransformerFirewallFrame),
                                RequireStruct(ParametricStructureType.SubstationGISPlatform),
                                RequireStruct(ParametricStructureType.SubstationTransformerGantry),
                                RequireStruct(ParametricStructureType.SubstationCapacitorRack),
                                RequireStruct(ParametricStructureType.SubstationCableBridge),
                                RequireStruct(ParametricStructureType.CrossBracingFrame),
                                RequireStruct(ParametricStructureType.CraneRunwayGirder),
                                RequireStruct(ParametricStructureType.CableTrenchSupport),
                                RequireStruct(ParametricStructureType.AFrameSubstationGantry),
                                RequireStruct(ParametricStructureType.FixedPvMountingRack),
                                RequireStruct(ParametricStructureType.TrackingPvMountingRack),
                                RequireStruct(ParametricStructureType.WindTurbineTower),
                                RequireStruct(ParametricStructureType.EnergyStoragePlatform),
                                RequireStruct(ParametricStructureType.TransmissionLineTower),
                                RequireStruct(ParametricStructureType.TubularTransmissionTower500kV),
                                RequireStruct(ParametricStructureType.SubstationGantry500kV),
                                RequireStruct(ParametricStructureType.GantryEndColumn500kV),
                                RequireStruct(ParametricStructureType.GantryMidColumn500kV),
                                RequireStruct(ParametricStructureType.GantryLatticeBeam500kV),
                                RequireStruct(ParametricStructureType.GantryBeamWalkway500kV),
                                RequireStruct(ParametricStructureType.GantryGroundWirePost500kV),
                                RequireStruct(ParametricStructureType.TaperedLightningRod500kV),
                                RequireStruct(ParametricStructureType.GantryAccessLadder500kV),
                                RequireStruct(ParametricStructureType.BulkTransferStationFrame),
                                RequireStruct(ParametricStructureType.BoilerSteelFrame),
                                RequireStruct(ParametricStructureType.OffshoreJacketFoundation),
                                RequireStruct(ParametricStructureType.DirectAirCoolingPlatform),
                                RequireStruct(ParametricStructureType.CoalBunkerSteelHopper),
                                RequireStruct(ParametricStructureType.BlastFurnaceSteelFrame),
                                RequireStruct(ParametricStructureType.EspScrReactorSteelFrame),
                                RequireStruct(ParametricStructureType.FlexibleCablePvSupport)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_SPECIAL_INDUSTRIAL",
                            Title = "空间结构与特种构件",
                            Glyph = "space",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.SpaceGridTruss),
                                RequireStruct(ParametricStructureType.BoxGirderBeam),
                                RequireStruct(ParametricStructureType.LatticeLacedColumn),
                                RequireStruct(ParametricStructureType.PurlinGirtSystem),
                                RequireStruct(ParametricStructureType.MonorailHoistBeam),
                                RequireStruct(ParametricStructureType.SteelChimneyStack),
                                RequireStruct(ParametricStructureType.EquipmentSkidBase),
                                RequireStruct(ParametricStructureType.SteelSiloHopper),
                                RequireStruct(ParametricStructureType.ConveyorGalleryTruss),
                                RequireStruct(ParametricStructureType.SpaceBarrelVaultTruss),
                                RequireStruct(ParametricStructureType.DiagonalSquarePyramidGrid),
                                RequireStruct(ParametricStructureType.TriangularPyramidGrid),
                                RequireStruct(ParametricStructureType.HoneycombSpaceGrid),
                                RequireStruct(ParametricStructureType.SphericalDomeShell),
                                RequireStruct(ParametricStructureType.BeamStringStructure),
                                RequireStruct(ParametricStructureType.TriangularPipeTruss),
                                RequireStruct(ParametricStructureType.TrapezoidalPipeTruss),
                                RequireStruct(ParametricStructureType.PedestrianOverpassBridge),
                                RequireStruct(ParametricStructureType.CurtainWallMullionFrame),
                                RequireStruct(ParametricStructureType.BillboardTrafficPole)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_BRIDGES",
                            Title = "钢桥工程",
                            Glyph = "truss",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.SteelBoxGirderBridgeSingleCell),
                                RequireStruct(ParametricStructureType.SteelBoxGirderBridge),
                                RequireStruct(ParametricStructureType.SteelBoxGirderBridgeMultiCell),
                                RequireStruct(ParametricStructureType.SteelBoxGirderBridgeStreamlined),
                                RequireStruct(ParametricStructureType.SteelTiedArchBridge),
                                RequireStruct(ParametricStructureType.SteelTrussGirderBridge),
                                RequireStruct(ParametricStructureType.SteelConcreteCompositeGirderBridge),
                                RequireStruct(ParametricStructureType.SteelBridgePierCapBeam),
                                RequireStruct(ParametricStructureType.CableStayedBridgePylonAnchor),
                                RequireStruct(ParametricStructureType.HighwaySignGantry)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_ZONE_ASSEMBLIES",
                            Title = "区域组合体",
                            Glyph = "zoneplat",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireStruct(ParametricStructureType.PlatformAssembly),
                                RequireStruct(ParametricStructureType.ColumnRowAssembly),
                                RequireStruct(ParametricStructureType.PipeRackAssembly),
                                RequireStruct(ParametricStructureType.StairAssembly),
                                RequireStruct(ParametricStructureType.EquipmentFrameAssembly),
                                RequireStruct(ParametricStructureType.PortalHallAssembly),
                                RequireStruct(ParametricStructureType.WalkwayBridgeAssembly),
                                RequireStruct(ParametricStructureType.CanopyAssembly),
                                RequireStruct(ParametricStructureType.SubstationSwitchyardAssembly),
                                RequireStruct(ParametricStructureType.IndustrialCorridorAssembly)
                            }
                        }
                    }
                },

                // 面板 2：编辑与辅助（定位阵列、编组管理、属性与位号编辑）
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_MODEL_ASSIST",
                    Title = "编辑与辅助",
                    Description = "三维空间对齐与阵列、组合体编组拆分、参数编辑与位号顺号",
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_ASSIST_PRIMARY",
                            Title = "编组与定位",
                            Glyph = "align",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_ALIGN"),
                                RequireCmd("SS_ARRAY"),
                                RequireCmd("SS_DROPZ0")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_ASSIST_GROUPING",
                            Title = "编组管理",
                            Glyph = "zoneeq",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_GROUP"),
                                RequireCmd("SS_UNGROUP"),
                                RequireCmd("SS_EXPLODE_ZONE")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_ASSIST_EDIT",
                            Title = "属性与编号",
                            Glyph = "edit",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_EDIT"),
                                RequireCmd("SS_MATCH"),
                                RequireCmd("SS_RENUMBER"),
                                RequireCmd("SS_BATCH_SECTION"),
                                RequireCmd("SS_BATCH_MATERIAL")
                            }
                        }
                    }
                },

                // 面板 3：节点深化（节点深化大按钮 + 7项深化维护快捷小按钮 + 32类节点紧凑下拉）
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_CONNECTION",
                    Title = "节点库",
                    Description = "节点库（图片分类浏览）+ 节点编辑、联动刷新、编号、报告与详图",
                    CompactDropdowns = true,
                    // 大按钮改为「节点库」（SS_CONN_CATALOG）：节点深化（SS_CONN_DETAIL）与节点库功能重复，去掉其 Ribbon 入口（命令保留，可命令行调用）
                    RibbonLargeCommands = new List<string> { "SS_CONN_CATALOG" },
                    RibbonSmallCommands = new List<string>
                    {
                        "SS_CONN_EDIT", "SS_ADDBASE", "SS_TRIM_MEMBER", "SS_CORNER_JOINT",
                        "SS_CONN_SYNC", "SS_CONN_RENUMBER", "SS_CONN_REPORT", "SS_CONN_DXF"
                    },
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_BEAM_COL",
                            Title = "梁柱连接节点",
                            Glyph = "edit",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireConn(ConnectionType.BeamColumnEndPlateMoment),
                                RequireConn(ConnectionType.BeamColumnFlushEndPlate),
                                RequireConn(ConnectionType.BeamColumnWeldedBoltedMoment),
                                RequireConn(ConnectionType.BeamColumnFlangePlateMoment),
                                RequireConn(ConnectionType.BeamColumnRbsDogbone),
                                RequireConn(ConnectionType.BeamColumnDoubleAngleShear),
                                RequireConn(ConnectionType.BeamToBeamShearPlate),
                                RequireConn(ConnectionType.BeamSpliceBolted),
                                RequireConn(ConnectionType.BeamSpliceEndPlate),
                                RequireConn(ConnectionType.BeamCantileverSplice),
                                RequireConn(ConnectionType.ColumnSpliceBolted),
                                RequireConn(ConnectionType.PortalFrameRidgeEndPlate),
                                RequireConn(ConnectionType.BoxColumnThroughDiaphragm),
                                RequireConn(ConnectionType.BoxColumnInternalDiaphragmESW),
                                RequireConn(ConnectionType.BeamColumnWeakAxisMoment),
                                RequireConn(ConnectionType.BeamColumnHaunchedMoment),
                                RequireConn(ConnectionType.CfstColumnRingPlate),
                                RequireConn(ConnectionType.ColumnSectionTransitionSplice)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_COLUMN_BASE",
                            Title = "柱脚节点",
                            Glyph = "base",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireConn(ConnectionType.ColumnBasePlate),
                                RequireConn(ConnectionType.ColumnBaseEmbedded),
                                RequireConn(ConnectionType.ColumnBasePinned),
                                RequireConn(ConnectionType.ColumnBaseEncased),
                                RequireConn(ConnectionType.ColumnBaseSocket),
                                RequireConn(ConnectionType.ColumnBaseShearKey)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_BRACE",
                            Title = "支撑与斜撑节点",
                            Glyph = "xbrace",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireConn(ConnectionType.BraceGussetPlate),
                                RequireConn(ConnectionType.BracePinConnection),
                                RequireConn(ConnectionType.BraceBrbConnection),
                                RequireConn(ConnectionType.PurlinKneeBraceConnection),
                                RequireConn(ConnectionType.EccentricBraceLinkStiffener),
                                RequireConn(ConnectionType.ViscousDamperDoubleEarPlate),
                                RequireConn(ConnectionType.XBraceCrossingGussetNode)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_TUBE_GRID",
                            Title = "管桁架与网架节点",
                            Glyph = "truss",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireConn(ConnectionType.TubularKTJointWelded),
                                RequireConn(ConnectionType.TubularYXJointWelded),
                                RequireConn(ConnectionType.SpaceGridSphereNode),
                                RequireConn(ConnectionType.PipeFlangeBolted),
                                RequireConn(ConnectionType.RhsDirectWeldedJoint),
                                RequireConn(ConnectionType.SpaceGridWeldedHollowSphere),
                                RequireConn(ConnectionType.SpaceGridBoltedSphere),
                                RequireConn(ConnectionType.CastSteelMultiLegJoint),
                                RequireConn(ConnectionType.TubularKKJointWelded)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_EMBED_AUX",
                            Title = "预埋与附属节点",
                            Glyph = "bracket",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireConn(ConnectionType.EmbeddedAnchorPlate),
                                RequireConn(ConnectionType.CantileverCorbelBracket),
                                RequireConn(ConnectionType.WebStiffenerRibDetail),
                                RequireConn(ConnectionType.PurlinCzLapConnection),
                                RequireConn(ConnectionType.CraneBrakePlateConnection),
                                RequireConn(ConnectionType.CraneRailClampStop),
                                RequireConn(ConnectionType.BeamWebOpeningReinforced),
                                RequireConn(ConnectionType.BeamToBeamCopeSupport),
                                RequireConn(ConnectionType.SteelBearingPlateSupport),
                                RequireConn(ConnectionType.PurlinGirtBracketPlate),
                                RequireConn(ConnectionType.OrthotropicDeckURibDiaphragmCutout)
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_CONN_TOOLS",
                            Title = "节点工具",
                            Glyph = "regen",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_CONN_CATALOG"),
                                RequireCmd("SS_CONN_EDIT"),
                                RequireCmd("SS_ADDBASE"),
                                RequireCmd("SS_TRIM_MEMBER"),
                                RequireCmd("SS_CORNER_JOINT"),
                                RequireCmd("SS_CONN_SYNC"),
                                RequireCmd("SS_CONN_RENUMBER"),
                                RequireCmd("SS_CONN_REPORT"),
                                RequireCmd("SS_CONN_DXF")
                            }
                        }
                    }
                },

                // 面板 4：算量出图
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_TAKEOFF_DRAWING",
                    Title = "算量出图",
                    Description = "A1~A4 构件施工详图生成与批处理、材料表算量套裁、多图纸合并与出图配置",
                    // 工程计算中心作为本区大按钮（统一计算入口：全部构件/选择构件/节点），其余出图与算量命令保持原样
                    CompactDropdowns = true,
                    RibbonLargeCommands = new List<string> { "SS_CALC_CENTER" },
                    RibbonSmallCommands = new List<string>
                    {
                        "SS_DRAWING", "SS_BATCHDRAW", "SS_SECTION_DRAW", "SS_DWGMERGE", "SS_DRAWCFG"
                    },
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_OUT_CALC",
                            Title = "计算与复核",
                            Glyph = "bom",
                            DisplayStyle = RibbonGroupDisplayStyle.LargeButtons,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_CALC_CENTER")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_OUT_LARGE",
                            Title = "出图",
                            Glyph = "drawing",
                            DisplayStyle = RibbonGroupDisplayStyle.LargeButtons,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_DRAWING")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_OUT_PRIMARY",
                            Title = "算量与批处理",
                            Glyph = "bom",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_BATCHDRAW"),
                                RequireCmd("SS_SECTION_DRAW"),
                                RequireCmd("SS_DWGMERGE"),
                                RequireCmd("SS_DRAWCFG")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_OUT_TAKEOFF",
                            Title = "材料统计",
                            Glyph = "bom",
                            DisplayStyle = RibbonGroupDisplayStyle.DropdownMenu,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_BOM"),
                                RequireCmd("SS_BATCH_TAKEOFF"),
                                RequireCmd("SS_DSTV_EXPORT")
                            }
                        }
                    }
                },

                // 面板 5：库与管理
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_MODEL_MGR",
                    Title = "库与管理",
                    Description = "全图构件检索管理、国标截面/螺栓/材质库、企业模板复用与图层样式配置",
                    // 模型管理恢复为大图标并置于面板最左（首位大按钮），其余库/配置项为紧凑小按钮
                    RibbonLargeCommands = new List<string> { "SS_MANAGER" },
                    RibbonSmallCommands = new List<string>
                    {
                        "SS_SECTIONS", "SS_TEMPLATES", "SS_ASSEMBLY_LIBRARY", "SS_SAVETEMPLATE", "SS_SETTINGS"
                    },
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_MGR_PRIMARY",
                            Title = "核心管理",
                            Glyph = "manager",
                            DisplayStyle = RibbonGroupDisplayStyle.LargeButtons,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_MANAGER")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_MGR_TOOLS",
                            Title = "库与配置",
                            Glyph = "section",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_SECTIONS"),
                                RequireCmd("SS_TEMPLATES"),
                                RequireCmd("SS_ASSEMBLY_LIBRARY"),
                                RequireCmd("SS_SAVETEMPLATE"),
                                RequireCmd("SS_SETTINGS")
                            }
                        }
                    }
                },

                // 面板 6：帮助与系统（3 行满列小按钮，零孤立项）
                new RibbonMenuPanelSpec
                {
                    PanelId = "PANEL_HELP_STANDARDS",
                    Title = "帮助与系统",
                    Description = "用户帮助（离线操作手册与规范速查）、环境重置与版本信息",
                    Groups = new List<RibbonMenuGroupSpec>
                    {
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_HELP_UTIL",
                            Title = "帮助与支持",
                            Glyph = "help",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_HELP"),
                                RequireCmd("SS_RESETSETTINGS"),
                                RequireCmd("SS_ABOUT")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_HELP_DSL",
                            Title = "AI 建模 DSL",
                            Glyph = "settings",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 3,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_DSL_APPLY"),
                                RequireCmd("SS_DSL_DRYRUN"),
                                RequireCmd("SS_DSL_EXPORT_CAP")
                            }
                        },
                        new RibbonMenuGroupSpec
                        {
                            GroupId = "GRP_HELP_DSL_REVERSE",
                            Title = "DSL 反向导出",
                            Glyph = "tplsave",
                            DisplayStyle = RibbonGroupDisplayStyle.SmallButtonColumns,
                            MaxRows = 1,
                            Items = new List<StandardCatalogEntry>
                            {
                                RequireCmd("SS_DSL_EXPORT_SELECTION")
                            }
                        }
                    }
                }
            };
        }

        /// <summary>
        /// 自动校验菜单架构：检查 6 面板结构、0 重复命令、60/60 构件覆盖、12/12 节点覆盖、100% 规范引用完整。
        /// </summary>
        public static RibbonMenuAuditResult AuditMenuArchitecture()
        {
            List<RibbonMenuPanelSpec> panels = BuildOptimizedMenuPanels();
            var result = new RibbonMenuAuditResult
            {
                TotalPanels = panels.Count
            };

            var seenCommands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var dupSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var coveredStructures = new HashSet<ParametricStructureType>();
            var coveredConnections = new HashSet<ConnectionType>();

            foreach (RibbonMenuPanelSpec panel in panels)
            {
                result.TotalGroups += panel.Groups.Count;
                foreach (RibbonMenuGroupSpec group in panel.Groups)
                {
                    foreach (StandardCatalogEntry entry in group.Items)
                    {
                        result.TotalCommands++;
                        string cmd = NormalizeCommand(entry.CommandName);
                        if (!seenCommands.Add(cmd))
                        {
                            dupSet.Add(cmd);
                        }

                        if (entry.StructureType.HasValue)
                        {
                            coveredStructures.Add(entry.StructureType.Value);
                        }

                        if (entry.ConnectionType.HasValue)
                        {
                            coveredConnections.Add(entry.ConnectionType.Value);
                        }

                        if (string.IsNullOrWhiteSpace(entry.PrimaryStandardCode) ||
                            string.IsNullOrWhiteSpace(entry.ClauseOrAtlasRef) ||
                            string.IsNullOrWhiteSpace(entry.EngineeringSummary))
                        {
                            result.MissingStandardCitations.Add($"{entry.Key} ({cmd})");
                        }
                    }
                }
            }

            result.DuplicateCommands = dupSet.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (ParametricStructureType st in Enum.GetValues(typeof(ParametricStructureType)))
            {
                if (!coveredStructures.Contains(st))
                {
                    result.UncoveredStructureTypes.Add(st);
                }
            }

            foreach (ConnectionType ct in Enum.GetValues(typeof(ConnectionType)))
            {
                if (!coveredConnections.Contains(ct))
                {
                    result.UncoveredConnectionTypes.Add(ct);
                }
            }

            return result;
        }

        /// <summary>
        /// 生成《SteelStructureSuite 帮助与规范速查》（带目录与真实三维图库的独立 HTML）。
        /// 采用较大字号与简洁条目排版，既可在窗口内阅读，也可用默认浏览器打开或导出。
        /// </summary>
        public static string GenerateStandardsReferenceHtml(string imageBaseUri = "images/components/")
        {
            List<RibbonMenuPanelSpec> panels = BuildOptimizedMenuPanels();
            RibbonMenuAuditResult audit = AuditMenuArchitecture();
            string baseUri = string.IsNullOrWhiteSpace(imageBaseUri)
                ? "images/components/"
                : (imageBaseUri.EndsWith("/") ? imageBaseUri : imageBaseUri + "/");

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset=\"utf-8\" />");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />");
            sb.AppendLine("<title>SteelStructureSuite 用户帮助与规范速查</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{font-family:'Microsoft YaHei','PingFang SC',sans-serif;margin:28px auto;max-width:1180px;padding:0 24px;color:#1f2937;background:#f8fafc;line-height:1.7;font-size:17px;}");
            sb.AppendLine("h1{color:#0f172a;border-bottom:3px solid #2F6F9F;padding-bottom:10px;margin-bottom:14px;font-size:30px;}");
            sb.AppendLine("h2{color:#0369a1;margin-top:34px;border-left:5px solid #2F6F9F;padding-left:12px;font-size:23px;}");
            sb.AppendLine("h3{color:#334155;margin-top:22px;font-size:19px;}");
            sb.AppendLine(".summary{background:#e4eef5;border:1px solid #b9d3e5;border-radius:8px;padding:14px 18px;margin-bottom:22px;font-size:15px;}");
            sb.AppendLine(".toc{background:#fff;border:1px solid #e2e8f0;border-radius:8px;padding:14px 22px;margin-bottom:26px;}");
            sb.AppendLine(".toc ol{margin:8px 0 0 20px;padding:0;}");
            sb.AppendLine(".toc li{margin:5px 0;}");
            sb.AppendLine(".toc a{color:#0369a1;text-decoration:none;}");
            sb.AppendLine(".toc a:hover{text-decoration:underline;}");
            sb.AppendLine(".item{background:#fff;border:1px solid #e2e8f0;border-radius:6px;padding:14px 18px;margin:12px 0;display:flex;gap:16px;align-items:flex-start;}");
            sb.AppendLine(".item-thumb{width:220px;height:148px;object-fit:contain;background:#f1f5f9;border:1px solid #cbd5e1;border-radius:4px;flex-shrink:0;}");
            sb.AppendLine(".item-body{flex:1;min-width:0;}");
            sb.AppendLine(".item-title{font-size:18px;font-weight:600;color:#0f172a;}");
            sb.AppendLine(".item-meta{font-size:15px;color:#475569;margin-top:6px;}");
            sb.AppendLine(".item-desc{font-size:16px;color:#334155;margin-top:6px;}");
            sb.AppendLine("code{background:#f1f5f9;padding:2px 7px;border-radius:4px;color:#0f172a;font-family:Consolas,monospace;font-size:14px;}");
            sb.AppendLine(".badge{display:inline-block;padding:2px 8px;border-radius:4px;font-size:13px;font-weight:600;margin-left:6px;}");
            sb.AppendLine(".badge-calc{background:#dcfce7;color:#166534;}");
            sb.AppendLine(".badge-dxf{background:#ede9fe;color:#5b21b6;}");
            sb.AppendLine(".badge-model{background:#f1f5f9;color:#475569;}");
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("<h1>SteelStructureSuite 使用指南与功能速查</h1>");
            sb.AppendLine("<p style=\"color:#475569;margin-bottom:18px;\">本手册汇总套件全部功能、常用命令与操作方式；点击下方目录可快速跳转。</p>");

            string rootImgUri = baseUri.EndsWith("components/", StringComparison.OrdinalIgnoreCase)
                ? baseUri.Substring(0, baseUri.Length - "components/".Length)
                : baseUri;
            string connImgUri = rootImgUri + "connections/";


            // 目录：面板 → 分组
            sb.AppendLine("<nav class=\"toc\"><strong>目录</strong><ol>");
            for (int pi = 0; pi < panels.Count; pi++)
            {
                RibbonMenuPanelSpec panel = panels[pi];
                sb.Append($"<li><a href=\"#p{pi}\">{Html(panel.Title)}</a>");
                if (panel.Groups.Count > 0)
                {
                    sb.Append("<ol>");
                    for (int gi = 0; gi < panel.Groups.Count; gi++)
                    {
                        sb.Append($"<li><a href=\"#p{pi}g{gi}\">{Html(panel.Groups[gi].Title)}</a></li>");
                    }
                    sb.Append("</ol>");
                }
                sb.AppendLine("</li>");
            }
            sb.AppendLine("</ol></nav>");

            for (int pi = 0; pi < panels.Count; pi++)
            {
                RibbonMenuPanelSpec panel = panels[pi];
                sb.AppendLine($"<h2 id=\"p{pi}\">{Html(panel.Title)}</h2>");
                if (!string.IsNullOrWhiteSpace(panel.Description))
                {
                    sb.AppendLine($"<p>{Html(panel.Description)}</p>");
                }

                for (int gi = 0; gi < panel.Groups.Count; gi++)
                {
                    RibbonMenuGroupSpec group = panel.Groups[gi];
                    sb.AppendLine($"<h3 id=\"p{pi}g{gi}\">{Html(group.Title)}</h3>");
                    foreach (StandardCatalogEntry item in group.Items)
                    {
                        string usage = BuildUserUsageHint(item);
                        sb.AppendLine("<div class=\"item\">");
                        if (item.StructureType.HasValue)
                        {
                            string imgSrc = Html(baseUri + item.StructureType.Value + ".png");
                            sb.AppendLine($"<img class=\"item-thumb\" src=\"{imgSrc}\" alt=\"{Html(item.DisplayName)}\" loading=\"lazy\" onerror=\"this.style.display='none'\" />");
                        }
                        else if (item.ConnectionType.HasValue)
                        {
                            string imgSrc = Html(connImgUri + item.ConnectionType.Value + ".png");
                            sb.AppendLine($"<img class=\"item-thumb\" src=\"{imgSrc}\" alt=\"{Html(item.DisplayName)}\" loading=\"lazy\" onerror=\"this.style.display='none'\" />");
                        }
                        var stdParts = new List<string>();
                        if (!string.IsNullOrWhiteSpace(item.PrimaryStandardCode))
                        {
                            stdParts.Add(item.PrimaryStandardCode.Trim());
                        }
                        if (item.SecondaryStandardCodes != null)
                        {
                            foreach (string sc in item.SecondaryStandardCodes)
                            {
                                if (!string.IsNullOrWhiteSpace(sc) && !stdParts.Contains(sc.Trim(), StringComparer.OrdinalIgnoreCase))
                                {
                                    stdParts.Add(sc.Trim());
                                }
                            }
                        }
                        string stdLine = string.Join(" / ", stdParts);
                        if (!string.IsNullOrWhiteSpace(item.ClauseOrAtlasRef))
                        {
                            stdLine = string.IsNullOrWhiteSpace(stdLine)
                                ? item.ClauseOrAtlasRef.Trim()
                                : $"{stdLine}（{item.ClauseOrAtlasRef.Trim()}）";
                        }

                        sb.AppendLine("<div class=\"item-body\">");
                        sb.AppendLine($"<div class=\"item-title\">{Html(item.DisplayName)} <code>{Html(item.CommandName)}</code></div>");
                        sb.AppendLine($"<div class=\"item-desc\"><strong>功能：</strong>{Html(item.EngineeringSummary)}</div>");
                        if (!string.IsNullOrWhiteSpace(stdLine))
                        {
                            sb.AppendLine($"<div class=\"item-meta\"><strong>规范：</strong>{Html(stdLine)}</div>");
                        }
                        sb.AppendLine($"<div class=\"item-meta\"><strong>操作：</strong>{Html(usage)}</div>");
                        sb.AppendLine("</div></div>");
                    }
                }
            }

            sb.AppendLine("</body>");
            sb.AppendLine("</html>");
            return sb.ToString();
        }

        public static string BuildUserUsageHint(StandardCatalogEntry item)
        {
            if (item == null) return string.Empty;
            string cmd = (item.CommandName ?? string.Empty).Trim();
            if (string.Equals(cmd, "SS_CORNER_JOINT", StringComparison.OrdinalIgnoreCase))
                return "在命令行输入 SS_CORNER_JOINT，依次拾取两根相交直线型钢；命令行支持 [模式(M)/半径(R)/切分(S)] 切换圆弧（R=0 自动）、自动切分（等分/最大弦长/转角）或直角过渡，设置与连续绘制自动共享。";
            if (string.Equals(cmd, "SS_LINEAR_CHAIN", StringComparison.OrdinalIgnoreCase))
                return "输入 SS_LINEAR_CHAIN 自动恢复上次构件类型、截面、材质、方向与基线对齐；沿路径连续拾取点位（支持 [回退(U)/闭合完成(C)]），回车后一次性生成直段并按当前自动连接设置处理转角。";
            if (string.Equals(cmd, "SS_SECTIONS", StringComparison.OrdinalIgnoreCase))
                return "点击「库与管理 → 截面管理」或输入 SS_SECTIONS，在「截面 / 螺栓 / 材质」三页签中搜索、维护国标型钢截面、高强/普通螺栓与钢材材质（含密度与力学参数）。";
            if (string.Equals(cmd, "SS_SETTINGS", StringComparison.OrdinalIgnoreCase))
                return "点击「库与管理 → 图层样式」或输入 SS_SETTINGS，可从当前图已有图层/文字/标注样式下拉选用并配置出图字高与颜色。";
            if (string.Equals(cmd, "SS_CONNECT_SETTINGS", StringComparison.OrdinalIgnoreCase))
                return "点击「轴网与建模 → 自动连接」或输入 SS_CONNECT_SETTINGS，独立配置连续绘制与转角连接共用的转角模式（圆弧 / 自动切分 / 直角对接）、圆弧半径与切分参数。";
            if (string.Equals(cmd, "SS_ASSEMBLY_LIBRARY", StringComparison.OrdinalIgnoreCase))
                return "点击「库与管理 → 组合库」或输入 SS_ASSEMBLY_LIBRARY，浏览已保存的自由组合体（含成员数、外形尺寸、主截面与材质），点击「放置」或双击行即可点选动态放置到当前图纸。";
            if (string.Equals(cmd, "SS_SECTION_DRAW", StringComparison.OrdinalIgnoreCase))
                return "输入 SS_SECTION_DRAW 框选三维实体后，选择标准正交剖切面（XOY 水平剖 / YOZ 法向 X / XOZ 法向 Y）、正反向与位置偏移（支持命令行 XOY/YOZ/XOZ/D/P/L 快速路径），生成命名块 SS_SECTION_MARK 与带完整标注的 A3 剖面图。";
            if (string.Equals(cmd, "SS_SECTION_DRAW_LINE", StringComparison.OrdinalIgnoreCase))
                return "输入 SS_SECTION_DRAW_LINE 保留旧版两点自由剖切线模式，依次指定剖切线起终点与图纸放置点即可生成剖面图与命名块 SS_SECTION_MARK。";
            if (string.Equals(cmd, "SS_CONN_SYNC", StringComparison.OrdinalIgnoreCase))
                return "输入 SS_CONN_SYNC 打开「主次构件联动监测」页签，查看已同步/待更新/孤立节点状态并点击「一键联动刷新全部待更新节点」；同窗可切换至「同规格钢板归并顺号」。";
            if (string.Equals(cmd, "SS_CONN_RENUMBER", StringComparison.OrdinalIgnoreCase))
                return "输入 SS_CONN_RENUMBER 直接定位「同规格钢板归并顺号」页签，基于同一会话联动状态执行同几何钢板归并顺号（T/CSCS 015-2021）。";
            if (item.StructureType.HasValue)
                return $"在功能区「轴网与建模」点击【构件库】或对应快捷按钮（也可直接输入 {item.CommandName}），选定「{item.DisplayName}」后配置参数并在图中放置（单点放置支持命令行 R 旋转 90°）。";
            if (item.ConnectionType.HasValue)
                return $"在「节点库」(SS_CONN_CATALOG) 中选择「{item.DisplayName}」，拾取主次构件（或输入 B 批量框选）确认参数后生成三维节点。";
            return $"在顶部功能区直接点击「{item.DisplayName}」按钮，或在命令行输入 {item.CommandName} 按界面提示完成操作。";
        }

        private static string NormalizeCommand(string cmd) => (cmd ?? string.Empty).Trim();

        private static string Html(string text) => WebUtility.HtmlEncode(text ?? string.Empty);

        private static StandardCatalogEntry RequireStruct(ParametricStructureType type)
        {
            StandardCatalogEntry entry = GetByStructureType(type);
            if (entry == null)
            {
                throw new InvalidOperationException($"ParametricStructureType.{type} 未在 ComponentStandardRegistry 中登记。");
            }
            return entry;
        }

        private static StandardCatalogEntry RequireConn(ConnectionType type)
        {
            StandardCatalogEntry entry = GetByConnectionType(type);
            if (entry == null)
            {
                throw new InvalidOperationException($"ConnectionType.{type} 未在 ComponentStandardRegistry 中登记。");
            }
            return entry;
        }

        private static StandardCatalogEntry RequireCmd(string commandName)
        {
            StandardCatalogEntry entry = GetByCommand(commandName);
            if (entry == null)
            {
                throw new InvalidOperationException($"命令 {commandName} 未在 ComponentStandardRegistry 中登记。");
            }
            return entry;
        }

        private static StandardCatalogEntry Entry(
            string key,
            string displayName,
            string category,
            string subGroup,
            string commandName,
            string glyph,
            string primaryStandard,
            string clauseOrAtlas,
            string summary,
            bool hasCalc = false,
            bool hasDxf = false,
            ParametricStructureType? structureType = null,
            ConnectionType? connectionType = null,
            params string[] secondaryStandards)
        {
            return new StandardCatalogEntry
            {
                Key = key,
                DisplayName = displayName,
                Category = category,
                SubGroup = subGroup,
                CommandName = commandName.Trim(),
                Glyph = glyph,
                PrimaryStandardCode = primaryStandard,
                SecondaryStandardCodes = secondaryStandards != null ? secondaryStandards.Where(s => !string.IsNullOrWhiteSpace(s)).ToList() : new List<string>(),
                ClauseOrAtlasRef = clauseOrAtlas,
                EngineeringSummary = summary,
                HasCalculationEngine = hasCalc,
                HasDxfDetailEngine = hasDxf,
                StructureType = structureType,
                ConnectionType = connectionType
            };
        }

        private static IReadOnlyList<StandardCatalogEntry> BuildAllEntries()
        {
            return new List<StandardCatalogEntry>
            {
                // ==================== 一、型钢绘制（4 类参数化型钢 + 3 项绘制命令） ====================
                Entry("STRUCT_STEEL_COLUMN", "型钢立柱", "参数化构件", "型钢绘制", "SS_COLUMN", "column",
                    "GB 50017-2017", "第7.1~7.4节 / GB/T 11263-2017",
                    "单点放置竖向热轧或焊接型钢立柱，支持一键附带外露式柱脚底板与加劲肋。",
                    false, true, ParametricStructureType.SteelColumn, null, "GB/T 11263-2017", "GB 50205-2020"),

                Entry("STRUCT_LINEAR_MEMBER", "直线型钢", "参数化构件", "型钢绘制", "SS_MEMBER", "member",
                    "GB 50017-2017", "第6.1~6.2节 / GB/T 706-2016",
                    "三维两点动态绘制直线钢梁、系杆或斜撑，支持多截面对齐基准与端头延伸。",
                    false, true, ParametricStructureType.LinearSteelMember, null, "GB/T 11263-2017", "GB/T 706-2016"),

                Entry("STRUCT_STEEL_PLATE", "钢板", "参数化构件", "型钢绘制", "SS_PLATE", "plate",
                    "GB/T 709-2019", "第5~6章 / GB/T 3277-2023",
                    "绘制矩形、异形多边形、折板/瓦楞钢板及三角堰板、矩形水槽、锥形泥斗三维实体，支持普通/花纹钢板与参数化螺栓分项算量。",
                    false, true, ParametricStructureType.SteelPlate, null, "GB/T 3277-2023", "GB 50017-2017"),

                Entry("CMD_BRACE", "立面斜撑", "参数化构件", "型钢绘制", "SS_BRACE", "braced",
                    "GB 50017-2017", "第7.4节 / 19G518",
                    "选柱一键布置单斜撑、人字撑、V形撑、X形撑或隅撑，亦支持三维两点直绘。",
                    false, true, null, null, "19G518", "GB 50011-2010(2016年版)"),

                Entry("CMD_LINEAR_CHAIN", "连续绘制", "参数化构件", "型钢绘制", "SS_LINEAR_CHAIN", "chain",
                    "GB 50017-2017", "第6章 / GB 4053.3-2009",
                    "按连续折线路径延迟建模绘制钢梁或型钢框架，自动记忆上次构件类型/截面/材质/方向/对齐，并共用自动连接设置（圆弧/自动切分/直角）。",
                    false, false, null, null, "GB 4053.3-2009"),

                Entry("CMD_CONNECT_SETTINGS", "自动连接", "参数化构件", "型钢绘制", "SS_CONNECT_SETTINGS", "chain",
                    "GB 50017-2017", "第11章 / 连续绘制与转角连接构造",
                    "独立配置连续绘制与转角连接共用的转角模式（圆弧 / 自动切分 / 直角对接）、圆弧半径与切分方式参数。",
                    false, false, null, null, "GB/T 50105-2010"),

                Entry("CMD_LINE2STEEL", "线转型钢", "参数化构件", "型钢绘制", "SS_LINE2STEEL", "chain",
                    "GB/T 11263-2017", "表1~表4 / GB/T 706-2016",
                    "框选 AutoCAD 直线、多段线、圆弧或整圆一键批量生成参数化型钢，自动记忆上次截面/材质/方向/对齐并按自动连接设置处理转角。",
                    false, false, null, null, "GB/T 706-2016", "GB/T 6728-2017"),

                Entry("CMD_LINE_TO_PLATE", "线转钢板", "参数化构件", "型钢绘制", "SS_LINE_TO_PLATE", "chain",
                    "GB/T 709-2019", "第5章",
                    "选择平面直线、多段线或圆弧，按材质、板厚、高度、底标高与基线对齐生成参数化钢板（支持瓦楞/折板轮廓）。",
                    false, false, null, null, "GB/T 709-2019"),

                Entry("CMD_PLATE_WEIR", "三角堰板", "参数化构件", "型钢绘制", "SS_PLATE_WEIR", "plate",
                    "GB/T 709-2019", "水处理非标钢板构件",
                    "一键打开三角堰板参数化建模，支持缺口顶宽、缺口深度、缺口数量与净面积精准算量。",
                    false, false, null, null, "GB/T 709-2019"),

                Entry("CMD_PLATE_TROUGH", "矩形水槽", "参数化构件", "型钢绘制", "SS_PLATE_TROUGH", "plate",
                    "GB/T 709-2019", "水处理非标钢板构件",
                    "一键打开矩形钢制水槽参数化建模，自动生成底板、前后侧壁与两端封板并分项计重。",
                    false, false, null, null, "GB/T 709-2019"),

                Entry("CMD_PLATE_HOPPER", "锥形泥斗", "参数化构件", "型钢绘制", "SS_PLATE_HOPPER", "plate",
                    "GB/T 709-2019", "水处理非标钢板构件",
                    "一键打开锥形泥斗参数化建模，采用外/内四棱台放样布尔差集生成四角无缝斜接空心壳体。",
                    false, false, null, null, "GB/T 709-2019"),

                Entry("CMD_PLATE_WAVE", "折板/瓦楞钢板", "参数化构件", "型钢绘制", "SS_PLATE_WAVE", "plate",
                    "GB/T 709-2019", "非标折板/瓦楞池壁",
                    "一键打开折板/瓦楞钢板参数化建模，支持波高、波长参数配置及展开面积精确算量。",
                    false, false, null, null, "GB/T 709-2019"),

                Entry("STRUCT_ARC_MEMBER", "弧形型钢", "参数化构件", "型钢绘制", "SS_ARC", "arc",
                    "GB 50017-2017", "第6章 / GB 50205-2020 第7.4节",
                    "选取空间圆弧路径进行国标型钢截面扫掠，适用于弧形雨棚梁与罐壁环梁。",
                    false, true, ParametricStructureType.ArcSteelMember, null, "GB 50205-2020"),

                Entry("STRUCT_SPIRAL_MEMBER", "螺旋型钢", "参数化构件", "型钢绘制", "SS_SPIRAL", "helix",
                    "GB 50017-2017", "第6章 / GB 50205-2020 第7.4节",
                    "沿空间螺旋线扫掠生成型钢构件，适用于储罐盘梯斜梁与异形空间构件。",
                    false, true, ParametricStructureType.SpiralSteelMember, null, "GB 50205-2020"),

                // ==================== 二、厂房框架与桁架（7 类） ====================
                Entry("STRUCT_PORTAL_FRAME", "单跨门架", "参数化构件", "厂房框架与屋盖", "SS_PORTAL", "portal",
                    "GB 51022-2015", "第4.3节 / 第7.1节 / 02SG518-1",
                    "单跨双坡轻型门式刚架，支持等截面或变截面楔形梁柱及屋面坡度参数化配置。",
                    false, true, ParametricStructureType.PortalFrame, null, "GB 50017-2017", "02SG518-1"),

                Entry("STRUCT_MULTISPAN_PORTAL", "多跨门架", "参数化构件", "厂房框架与屋盖", "SS_MULTIPORTAL", "multiportal",
                    "GB 51022-2015", "第4.3.2条 / 第7.1节",
                    "多跨连续门式刚架，自动布置中柱摇摆柱或刚接柱与连续双坡刚架斜梁。",
                    false, true, ParametricStructureType.MultiSpanPortalFrame, null, "GB 50017-2017"),

                Entry("STRUCT_BRACED_FRAME", "人字撑架", "参数化构件", "厂房框架与屋盖", "SS_BRACED", "braced",
                    "GB 50017-2017", "第8.3节 / 第17.2节",
                    "带中心人字形斜撑的抗侧力钢框架，提升工业厂房与管廊纵向刚度。",
                    false, true, ParametricStructureType.BracedFrame, null, "GB 50011-2010(2016年版)"),

                Entry("STRUCT_DOUBLE_TIER", "双层管廊", "参数化构件", "厂房框架与屋盖", "SS_DOUBLE", "double",
                    "SH/T 3055-2017", "第5~6章 / GB 50017-2017",
                    "石油化工双层管廊钢支架，支持双层横梁标高、悬臂挑出与纵向系杆参数化。",
                    false, true, ParametricStructureType.DoubleTierFrame, null, "GB 50017-2017"),

                Entry("STRUCT_MULTIBAY_SPACEFRAME", "装置框架", "参数化构件", "厂房框架与屋盖", "SS_SPACEFRAME", "space",
                    "SH/T 3070-2016", "第4~5章 / GB 50017-2017 第8章",
                    "多层多跨空间工艺装置钢框架，适用于化工反应塔、换热器与大型设备承重框架。",
                    false, true, ParametricStructureType.MultiBaySpaceFrame, null, "GB 50017-2017"),

                Entry("STRUCT_ROOF_TRUSS", "屋面桁架", "参数化构件", "厂房框架与屋盖", "SS_TRUSS", "truss",
                    "GB 50017-2017", "第12.4节 / 05G511",
                    "双坡三角形或梯形屋面钢桁架，自动划分节间并生成上下弦杆、腹杆与竖杆。",
                    false, true, ParametricStructureType.RoofTruss, null, "05G511"),

                Entry("STRUCT_PIPEBRIDGE_TRUSS", "管廊桁桥", "参数化构件", "厂房框架与屋盖", "SS_PIPEBRIDGE", "bridge",
                    "SH/T 3055-2017", "第6.3节 / GB 50017-2017 第12.4节",
                    "大跨度空间管廊桁架桥，支持线性两点布置，自动生成四面弦杆与空间腹杆。",
                    false, true, ParametricStructureType.PipeBridgeTruss, null, "GB 50017-2017"),

                Entry("STRUCT_WIND_COLUMN", "山墙抗风柱", "参数化构件", "厂房框架与屋盖", "SS_WIND_COLUMN", "portal",
                    "GB 51022-2015", "第7.2节 / 02SG518-1",
                    "门式刚架山墙抗风柱与水平抗风墙梁框架，含柱脚底板与柱顶滑移连接节点，支持线性布置。",
                    false, true, ParametricStructureType.GableEndWindColumnFrame, null, "02SG518-1"),

                Entry("STRUCT_MEZZANINE", "钢夹层框架", "参数化构件", "厂房框架与屋盖", "SS_MEZZANINE", "space",
                    "GB 50017-2017", "第6~8章 / 第14章",
                    "工业厂房内部钢结构夹层楼盖框架，含多跨柱网、主次梁网格、花纹钢板面层与柱间斜撑。",
                    false, true, ParametricStructureType.MezzanineCompositeFrame, null, "GB 50017-2017"),

                // ==================== 三、平台、托架与梯道栏杆（7 类） ====================
                Entry("STRUCT_SPACE_PLATFORM", "四柱平台", "参数化构件", "平台梯道与栏杆", "SS_PLATFORM", "platform",
                    "GB 50017-2017", "第6章 / GB 4053.3-2009 第4章",
                    "四柱独立空间检修钢平台，集成主次梁网格、花纹钢板铺面与四周安全防护栏杆。",
                    false, true, ParametricStructureType.SpacePlatform, null, "GB 4053.3-2009"),

                Entry("STRUCT_CANTILEVER_BRACKET", "悬臂托架", "参数化构件", "平台梯道与栏杆", "SS_BRACKET", "bracket",
                    "GB 50017-2017", "第12.2节 / 16G519",
                    "附墙或附柱悬臂三角形钢托架，含水平悬臂梁、斜撑杆与贴壁安装背板。",
                    false, true, ParametricStructureType.CantileverBracket, null, "16G519"),

                Entry("STRUCT_CANTILEVER_WALKWAY", "悬挑走道", "参数化构件", "平台梯道与栏杆", "SS_WALKWAY", "walkway",
                    "GB 4053.3-2009", "第4.2节 / GB 50017-2017",
                    "沿设备或管廊侧边布置的悬挑检修走道平台，支持两点线性绘制并自动配护栏。",
                    false, true, ParametricStructureType.CantileverWalkway, null, "GB 50017-2017"),

                Entry("STRUCT_STRAIGHT_STAIR", "直跑斜梯", "参数化构件", "平台梯道与栏杆", "SS_STAIR_STRAIGHT", "stair",
                    "GB 4053.2-2009", "第4~5章 / 15J401",
                    "工业固定式直跑钢斜梯（倾角 30°~45°），自动计算踏步步数并生成双侧扶手。",
                    false, true, ParametricStructureType.StraightStair, null, "15J401"),

                Entry("STRUCT_SPIRAL_STAIR", "螺旋盘梯", "参数化构件", "平台梯道与栏杆", "SS_STAIR", "spiral",
                    "SH/T 3070-2016", "第6.4节 / GB 4053.2-2009",
                    "立式储罐外壁连续螺旋盘梯，按罐体半径与倾角自动布置悬挑踏步支架及外侧栏杆。",
                    false, true, ParametricStructureType.SpiralStair, null, "GB 4053.2-2009", "GB 50341-2014"),

                Entry("STRUCT_SAFETY_LADDER", "护笼直梯", "参数化构件", "平台梯道与栏杆", "SS_LADDER", "ladder",
                    "GB 4053.1-2009", "第4~5章 / 15J401",
                    "固定式钢直梯，攀登高度超 3m 自动配置安全护笼水平箍与纵向立杆。",
                    false, true, ParametricStructureType.SafetyCagedLadder, null, "15J401"),

                Entry("STRUCT_HANDRAIL", "安全栏杆", "参数化构件", "平台梯道与栏杆", "SS_HANDRAIL", "rail",
                    "GB 4053.3-2009", "第5章 / 15J401",
                    "平台与通道连续安全防护栏杆，含立柱、顶扶手、中横杆与 100mm 高踢脚板。",
                    false, true, ParametricStructureType.HandrailGuardrail, null, "15J401"),

                Entry("STRUCT_CROSSOVER_BRIDGE", "跨线过桥梯", "参数化构件", "平台梯道与栏杆", "SS_CROSSOVER_BRIDGE", "stair",
                    "GB 4053.2-2009", "第4~5章 / GB 4053.3-2009",
                    "跨越管道与输送线的双侧斜梯+顶部水平过桥平台组合，含花纹踏步、平台板与连续双侧护栏。",
                    false, true, ParametricStructureType.CrossoverStairBridge, null, "GB 4053.3-2009"),

                Entry("STRUCT_CANTILEVER_PLAT", "高空悬挑平台", "参数化构件", "平台梯道与栏杆", "SS_CANTILEVER_PLAT", "walkway",
                    "GB 4053.3-2009", "第4~5章 / GB 50017-2017",
                    "附着于设备/框架侧面的双斜撑悬挑检修平台，含斜撑托架、花纹钢板面层与 1100mm 护栏。",
                    false, true, ParametricStructureType.CantileverInspectionPlatform, null, "GB 50017-2017"),

                // ==================== 四、管道支吊架（18 类，细分 5 大工程子分类） ====================
                Entry("STRUCT_PIPE_SHOE", "加劲管托", "参数化构件", "管道支吊架 - 管托滑移与拉撑防振", "SS_PIPESHOE", "pipeshoe",
                    "HG/T 21629-2021", "A1~A14 / E1~E4",
                    "化工及热力管道焊接/管夹式加劲管托，含弧形鞍板、腹板肋板与底滑板。",
                    true, true, ParametricStructureType.PipeShoeSupport, null, "SH/T 3073-2016"),

                Entry("STRUCT_PS_CANTILEVER", "悬臂管架", "参数化构件", "管道支吊架 - 刚性型钢管架", "SS_PS_CANTILEVER", "ps_cantilever",
                    "HG/T 21629-2021", "D2 / D3 / G11",
                    "附墙或附柱悬臂型钢管道支架，支持生根锚板、加劲肋与 U 形管卡参数化配置。",
                    false, true, ParametricStructureType.PipeCantileverSupport, null, "25S402"),

                Entry("STRUCT_PS_TRIANGLE", "三角管架", "参数化构件", "管道支吊架 - 刚性型钢管架", "SS_PS_TRIANGLE", "ps_triangle",
                    "HG/T 21629-2021", "D5 / D6 / G12",
                    "带斜撑的三角形悬臂管架，支持上斜撑与下斜撑切换，适合中大口径管道承重。",
                    false, true, ParametricStructureType.PipeTriangularSupport, null, "25S402"),

                Entry("STRUCT_PS_LFRAME", "L形/倒L架", "参数化构件", "管道支吊架 - 刚性型钢管架", "SS_PS_LFRAME", "ps_lframe",
                    "HG/T 21629-2021", "D7 / G13",
                    "落地式 L 形与悬吊式倒 L 形管道支架，适用于单管或双管侧向生根支撑。",
                    false, true, ParametricStructureType.PipeLFrameSupport, null, "25S402"),

                Entry("STRUCT_PS_TFRAME", "T形/倒T架", "参数化构件", "管道支吊架 - 刚性型钢管架", "SS_PS_TFRAME", "ps_tframe",
                    "HG/T 21629-2021", "D12 / G4",
                    "单立柱双侧悬臂 T 形/倒 T 形管道支架，适用于管廊多根并行管道对称支承。",
                    false, true, ParametricStructureType.PipeTFrameSupport, null, "25S402"),

                Entry("STRUCT_PS_PORTAL", "门形/倒门架", "参数化构件", "管道支吊架 - 刚性型钢管架", "SS_PS_PORTAL", "ps_portal",
                    "HG/T 21629-2021", "D8 / D13 / D20 / G5 / G6 / G14",
                    "双柱门形落地管架与倒门形悬吊管架，适用于多管成排布置与重荷载支承。",
                    false, true, ParametricStructureType.PipePortalSupport, null, "25S402"),

                Entry("STRUCT_PS_RODHANGER", "单杆吊架", "参数化构件", "管道支吊架 - 吊架与立管支架", "SS_PS_RODHANGER", "ps_rod",
                    "25S402", "C1 / HG/T 21629-2021 C1~C3",
                    "单拉杆刚性管道吊架，配光滑旋转抱箍、花篮螺丝与上部梁夹/焊接吊耳。",
                    false, true, ParametricStructureType.PipeSingleRodHanger, null, "HG/T 21629-2021", "GB/T 17116.1-2018"),

                Entry("STRUCT_PS_DOUBLEROD", "双杆吊架", "参数化构件", "管道支吊架 - 吊架与立管支架", "SS_PS_DOUBLEROD", "ps_double",
                    "25S402", "C7 / HG/T 21629-2021 C7~C9",
                    "双拉杆秋千式横担管道吊架，抗侧向摆动能力强，适用于成排或大口径管道悬吊。",
                    false, true, ParametricStructureType.PipeDoubleRodHanger, null, "HG/T 21629-2021", "GB/T 17116.1-2018"),

                Entry("STRUCT_PS_TRUNNION", "耳轴支腿", "参数化构件", "管道支吊架 - 吊架与立管支架", "SS_PS_TRUNNION", "ps_trunnion",
                    "HG/T 21629-2021", "F2 / F3",
                    "直管底焊或弯头假管耳轴圆管支腿，配补强垫板与底板，适合大口径高温管道。",
                    false, true, ParametricStructureType.PipeTrunnionSupport, null, "SH/T 3073-2016"),

                Entry("STRUCT_PS_ADJUSTABLE", "可调支架", "参数化构件", "管道支吊架 - 管托滑移与拉撑防振", "SS_PS_ADJUSTABLE", "ps_adjust",
                    "HG/T 21629-2021", "H1 / H2",
                    "带丝杠或套管微调机构的可调管道支座，配光滑弧形托板，便于现场安装找平。",
                    false, true, ParametricStructureType.PipeAdjustableSupport, null, "SH/T 3073-2016"),

                Entry("STRUCT_PS_SPRING", "可变弹簧", "参数化构件", "管道支吊架 - 弹簧支吊架", "SS_PS_SPRING", "ps_rod",
                    "GB/T 17116.2-2018", "第5~6章 / VS/TD 系列 / NB/T 47039-2013",
                    "可变弹簧支吊架选型与校核，自动计算冷/热态荷载、刚度、荷载变化率与位移余量。",
                    true, true, ParametricStructureType.PipeSpringHanger, null, "NB/T 47039-2013", "SH/T 3073-2016"),

                Entry("STRUCT_PS_CONSTSPRING", "恒力弹簧", "参数化构件", "管道支吊架 - 弹簧支吊架", "SS_PS_CONSTSPRING", "ps_double",
                    "GB/T 17116.2-2018", "第7章 / PH/LH 系列",
                    "大热位移管道恒力弹簧支吊架，校验恒定度偏差、总行程余量与拉杆强度并出详图。",
                    true, true, ParametricStructureType.PipeConstantSpringHanger, null, "SH/T 3073-2016", "DL/T 5366-2014"),

                Entry("STRUCT_PS_GUIDE", "导向限位", "参数化构件", "管道支吊架 - 导向与固定支座", "SS_PS_GUIDE", "ps_portal",
                    "HG/T 21629-2021", "J1 / J2 / J3",
                    "控制管道轴向或横向热膨胀方向的导向与限位管架，验算挡板抗剪抗弯及焊缝承载力。",
                    true, true, ParametricStructureType.PipeGuideStopSupport, null, "SH/T 3073-2016", "GB 50017-2017"),

                Entry("STRUCT_PS_ANCHOR", "固定管架", "参数化构件", "管道支吊架 - 导向与固定支座", "SS_PS_ANCHOR", "ps_portal",
                    "HG/T 21629-2021", "G1 / G2 / J8",
                    "承受管道三向推力与弯矩的刚性固定管架，执行组合应力、焊缝与锚固拉剪复核。",
                    true, true, ParametricStructureType.PipeAnchorFixedSupport, null, "SH/T 3073-2016", "GB 50017-2017"),

                Entry("STRUCT_PS_PTFE", "PTFE滑托", "参数化构件", "管道支吊架 - 管托滑移与拉撑防振", "SS_PS_PTFE", "pipeshoe",
                    "HG/T 21629-2021", "E1 / E2",
                    "聚四氟乙烯（PTFE）配不锈钢镜面板低摩擦滑动管托，验算面压与热位移滑移余量。",
                    true, true, ParametricStructureType.PipeSlidingPtfeShoe, null, "SH/T 3073-2016", "GB 50017-2017"),

                Entry("STRUCT_PS_CRYO", "保冷管托", "参数化构件", "管道支吊架 - 管托滑移与拉撑防振", "SS_PS_CRYO", "pipeshoe",
                    "SH/T 3073-2016", "第7.3节 / HG/T 21629-2021 E6/E7",
                    "深冷/保冷管道高密度 PIR/红松木保冷管托，校核保冷块抗压强度与防冷桥热流密度。",
                    true, true, ParametricStructureType.PipeCryogenicInsulatedSupport, null, "HG/T 21629-2021", "GB/T 8175-2008"),

                Entry("STRUCT_PS_RISER", "立管管夹", "参数化构件", "管道支吊架 - 吊架与立管支架", "SS_PS_RISER", "ps_trunnion",
                    "HG/T 21629-2021", "F1 / F4 / 25S402",
                    "垂直立管承重管夹与防滑挡块支架，验算管夹环拉弯、螺栓抗剪及支耳局部承压。",
                    true, true, ParametricStructureType.PipeRiserClampSupport, null, "25S402", "GB 50017-2017"),

                Entry("STRUCT_PS_SWAYBRACE", "刚性拉撑", "参数化构件", "管道支吊架 - 管托滑移与拉撑防振", "SS_PS_SWAYBRACE", "ps_adjust",
                    "GB/T 17116.1-2018", "第5~6章 / A6/B4",
                    "管道刚性拉撑与防振阻尼支架，执行长细比压杆稳定、球铰销轴抗剪与动荷载校核。",
                    true, true, ParametricStructureType.PipeSwayBraceSnubber, null, "SH/T 3073-2016", "GB 50017-2017"),

                // ==================== 五、化工设备组件（4 类） ====================
                Entry("STRUCT_TOWER_PLAT", "塔器平台", "参数化构件", "化工与储运设备", "SS_TOWER_PLAT", "tower",
                    "HG/T 21574-2018", "第5~6章 / SH/T 3070-2016",
                    "立式化工塔器外壁环形/扇形检修平台，自动布置径向悬臂牛腿、环梁、铺板与护栏。",
                    false, true, ParametricStructureType.TowerCircularPlatform, null, "SH/T 3070-2016", "GB 4053.3-2009"),

                Entry("STRUCT_VESSEL_SKIRT", "塔器裙座", "参数化构件", "化工与储运设备", "SS_SKIRT", "skirt",
                    "NB/T 47041-2014", "第6章 / 表6-1",
                    "立式塔器与压力容器圆筒形/圆锥形钢裙座，含基础环板、盖板、加劲筋与地脚螺栓座。",
                    false, true, ParametricStructureType.VerticalVesselSkirt, null, "GB/T 150.3-2024"),

                Entry("STRUCT_VESSEL_SADDLE", "容器鞍座", "参数化构件", "化工与储运设备", "SS_SADDLE", "saddle",
                    "NB/T 47042-2014", "第5~6章 / A/B 型轻重型鞍座",
                    "卧式压力容器双鞍式钢支座，含包角垫板、腹板、筋板与固定/滑动底板螺栓孔。",
                    false, true, ParametricStructureType.VesselSupport, null, "GB/T 150.3-2024"),

                Entry("STRUCT_TANK_RAIL", "罐顶栏杆", "参数化构件", "化工与储运设备", "SS_TANK_RAIL", "tank",
                    "SH/T 3070-2016", "第6.5节 / GB 4053.3-2009",
                    "立式拱顶/内浮顶储罐顶部环形安全防护栏杆，按罐顶包边角钢半径自动均布立柱。",
                    false, true, ParametricStructureType.TankRoofHandrail, null, "GB 4053.3-2009", "GB 50341-2014"),

                Entry("STRUCT_EXCHANGER_RACK", "换热器抽芯架", "参数化构件", "化工与储运设备", "SS_EXCHANGER_RACK", "space",
                    "SH/T 3070-2016", "第5章 / HG/T 20670",
                    "炼化管壳式换热器重叠布置钢框架，含多层鞍座承重梁、抽芯检修单轨吊梁与操作平台。",
                    false, true, ParametricStructureType.HeatExchangerRackFrame, null, "GB 50017-2017"),

                Entry("STRUCT_FLARE_TOWER", "火炬支撑塔架", "参数化构件", "化工与储运设备", "SS_FLARE_TOWER", "tower",
                    "SH/T 3070-2016", "第7章 / GB 50135-2019",
                    "化工火炬四肢/三肢角钢格构支撑塔架，含分层水平横隔、交叉腹杆与顶部防风平台。",
                    false, true, ParametricStructureType.FlareStackGuyedTower, null, "GB 50135-2019"),

                // ==================== 六、电力与冶金组件（4 类） ====================
                Entry("STRUCT_GANTRY", "变电构架", "参数化构件", "电力冶金与新能源", "SS_GANTRY", "gantry",
                    "DL/T 5218-2012", "第6章 / DL/T 5457-2012",
                    "变电站 A 字型人字柱与格构式钢横梁龙门构架，适用于 110kV~500kV 配电装置。",
                    false, true, ParametricStructureType.SubstationGantryFrame, null, "DL/T 5457-2012"),

                Entry("STRUCT_XBRACE", "柱间支撑", "参数化构件", "电力冶金与新能源", "SS_XBRACE", "xbrace",
                    "19G518", "第1~3册 / GB 50017-2017 第7.4节",
                    "工业与冶金厂房柱间交叉支撑系统，支持线性两点布置并自动配中节点板与系杆。",
                    false, true, ParametricStructureType.CrossBracingFrame, null, "GB 50017-2017"),

                Entry("STRUCT_CRANE_BEAM", "重型吊车梁", "参数化构件", "电力冶金与新能源", "SS_CRANE_BEAM", "crane",
                    "16G519", "吊车梁详图 / GB 50017-2017 第6.5节",
                    "工业厂房实腹式重型吊车梁与制动桁架/制动板系统，支持按柱距线性布置。",
                    false, true, ParametricStructureType.CraneRunwayGirder, null, "GB 50017-2017", "05G514-1"),

                Entry("STRUCT_CABLE_RACK", "电缆支架", "参数化构件", "电力冶金与新能源", "SS_CABLE_RACK", "cable",
                    "DL/T 5221-2016", "第5.4节 / GB 50217-2018",
                    "电力电缆沟与电缆隧道多层悬臂型钢支架，支持按间距线性连续布置。",
                    false, true, ParametricStructureType.CableTrenchSupport, null, "GB 50217-2018"),
                Entry("STRUCT_LIGHTNING_MAST", "独立避雷针", "参数化构件", "电力冶金与新能源", "SS_LIGHTNING_MAST", "lightning_mast",
                    "DL/T 5218-2012", "第7.2节 / DL/T 5457-2012",
                    "变电站独立四柱角钢格构塔+顶部钢管避雷针组合构架，含柱脚法兰与避雷针尖。",
                    false, true, ParametricStructureType.SubstationLightningMast, null, "DL/T 5457-2012"),
                Entry("STRUCT_EQUIP_SUPPORT", "一次设备支架", "参数化构件", "电力冶金与新能源", "SS_EQUIP_SUPPORT", "equip_support",
                    "DL/T 5218-2012", "第7.3节 / DL/T 5457-2012",
                    "变电站GIS/CT/PT/断路器及避雷器双柱格构/工字钢设备支架，含顶部设备安装法兰板与地脚板。",
                    false, true, ParametricStructureType.SubstationEquipmentSupport, null, "DL/T 5457-2012"),
                Entry("STRUCT_BUSBAR_SUPPORT", "管母线支撑架", "参数化构件", "电力冶金与新能源", "SS_BUSBAR_SUPPORT", "busbar_support",
                    "DL/T 5218-2012", "第7.4节 / DL/T 5222-2005",
                    "变电站110kV~500kV管母线门型/A型支撑构架与支柱绝缘子底座托架，支持线性沿线布置。",
                    false, true, ParametricStructureType.SubstationBusbarBridge, null, "DL/T 5222-2005"),
                Entry("STRUCT_FIREWALL_FRAME", "主变防火墙骨架", "参数化构件", "电力冶金与新能源", "SS_FIREWALL_FRAME", "firewall_frame",
                    "DL/T 5218-2012", "第10.2节 / GB 50229-2019",
                    "主变压器间防爆防火墙H型钢立柱、抗风横梁与斜撑钢骨架，支持按跨距线性连续绘制。",
                    false, true, ParametricStructureType.SubstationTransformerFirewallFrame, null, "GB 50229-2019"),
                Entry("STRUCT_GIS_PLATFORM", "GIS检修钢平台", "参数化构件", "电力冶金与新能源", "SS_GIS_PLATFORM", "gis_platform",
                    "DL/T 5218-2012", "第6.3节 / DL/T 5457-2012",
                    "GIS 组合电器室多层检修操作钢平台，含H型钢立柱、花纹钢板面层、四周安全护栏与直爬梯。",
                    false, true, ParametricStructureType.SubstationGISPlatform, null, "DL/T 5457-2012"),
                Entry("STRUCT_XFMR_GANTRY", "主变门型构架", "参数化构件", "电力冶金与新能源", "SS_XFMR_GANTRY", "xfmr_gantry",
                    "DL/T 5218-2012", "第7.1节 / DL/T 5457-2012",
                    "主变压器侧四肢角钢格构门型出线构架，含空间格构横梁、地线柱与三相挂线横担。",
                    false, true, ParametricStructureType.SubstationTransformerGantry, null, "DL/T 5457-2012"),
                Entry("STRUCT_CAPACITOR_RACK", "电容器钢构架", "参数化构件", "电力冶金与新能源", "SS_CAPACITOR_RACK", "capacitor_rack",
                    "DL/T 5218-2012", "第7.5节 / GB 50227-2017",
                    "高压并联电容器组多层绝缘台架钢构架，含多层支撑梁、柱间斜撑与柱脚法兰底板。",
                    false, true, ParametricStructureType.SubstationCapacitorRack, null, "GB 50227-2017"),
                Entry("STRUCT_CABLE_BRIDGE", "架空电缆桥架柱", "参数化构件", "电力冶金与新能源", "SS_CABLE_BRIDGE", "cable_bridge",
                    "DL/T 5221-2016", "第5.6节 / DL/T 5218-2012",
                    "变电站户外/室内架空电缆桥架门型/T型钢支架与多层托臂横担，支持按走向线性连续绘制。",
                    false, true, ParametricStructureType.SubstationCableBridge, null, "DL/T 5218-2012"),

                // ==================== 七、特种与工业扩展构件（8 类，含完整计算与详图引擎） ====================
                Entry("STRUCT_SPACE_GRID", "空间网架", "参数化构件", "空间结构与特种构件", "SS_SPACEGRID", "space",
                    "JGJ 7-2010", "第3~5章 / 第6.2节",
                    "正放四角锥螺栓球/焊接球空间网架单元，校核上下弦与腹杆内力、挠度及球节点承载。",
                    true, true, ParametricStructureType.SpaceGridTruss, null, "GB 50017-2017"),

                Entry("STRUCT_BOX_GIRDER", "箱形主梁", "参数化构件", "空间结构与特种构件", "SS_BOXGIRDER", "member",
                    "GB 50017-2017", "第6.1~6.3节 / 表6.3.2",
                    "大跨度焊接箱形截面钢主梁，执行抗弯抗剪、宽厚比局部稳定、横隔板间距与挠度验算。",
                    true, true, ParametricStructureType.BoxGirderBeam, null, "GB 50661-2011"),

                Entry("STRUCT_LATTICE_COL", "格构式柱", "参数化构件", "空间结构与特种构件", "SS_LATTICECOL", "column",
                    "GB 50017-2017", "第7.2节 / 式(7.2.2-1)~(7.2.2-4)",
                    "双肢格构式缀条/缀板压弯柱，计算虚轴换算长细比、单肢稳定及缀材剪力校核。",
                    true, true, ParametricStructureType.LatticeLacedColumn, null, "GB 50205-2020"),

                Entry("STRUCT_PURLIN_GIRT", "檩条拉条", "参数化构件", "空间结构与特种构件", "SS_PURLIN", "truss",
                    "GB 50018-2002", "第4~5章 / GB 51022-2015 第9章",
                    "冷弯薄壁卷边 C/Z 型钢屋面檩条与墙梁拉条系统，校核双向受弯、风吸力稳定与挠度。",
                    true, true, ParametricStructureType.PurlinGirtSystem, null, "GB 51022-2015"),

                Entry("STRUCT_MONORAIL", "单轨吊梁", "参数化构件", "空间结构与特种构件", "SS_MONORAIL", "crane",
                    "GB 50017-2017", "第6.1~6.2节 / 第16章",
                    "电动葫芦悬挂工字钢单轨吊梁，验算主弯矩、下翼缘局部弯曲应力、整体稳定与挠度。",
                    true, true, ParametricStructureType.MonorailHoistBeam, null, "GB 50009-2012"),

                Entry("STRUCT_CHIMNEY", "工业烟囱", "参数化构件", "空间结构与特种构件", "SS_CHIMNEY", "skirt",
                    "GB 50051-2021", "第10章 / 表10.3.2",
                    "自立式工业钢烟囱/火炬塔筒，校核风荷载顺横风向涡激共振、筒壁局部屈曲与锚栓。",
                    true, true, ParametricStructureType.SteelChimneyStack, null, "GB 50009-2012", "GB 50017-2017"),

                Entry("STRUCT_SKID_BASE", "撬装底座", "参数化构件", "空间结构与特种构件", "SS_SKID", "platform",
                    "SH/T 3070-2016", "第5章 / GB 50017-2017 第6章",
                    "工业撬装工艺设备钢结构底座与吊装撬块，校核四点吊装动载系数、纵横梁弯剪与吊耳。",
                    true, true, ParametricStructureType.EquipmentSkidBase, null, "GB 50017-2017", "HG/T 21574-2018"),

                Entry("STRUCT_SILO_HOPPER", "钢制筒仓", "参数化构件", "空间结构与特种构件", "SS_SILO", "tower",
                    "GB 50077-2017", "第4~5章 / 第8章",
                    "圆形钢筒仓与锥形卸料漏斗，按 Janssen 公式计算贮料侧压、仓壁环向拉应力与支腿。",
                    true, true, ParametricStructureType.SteelSiloHopper, null, "GB 50017-2017"),

                Entry("STRUCT_CONVEYOR_TRUSS", "皮带机通廊桁架", "参数化构件", "空间结构与特种构件", "SS_CONVEYOR_TRUSS", "bridge",
                    "GB 50017-2017", "第12.4节 / GB 50431-2020",
                    "带式输送机封闭/半封闭通廊空间钢桁架，含上下弦杆、斜腹杆、检修走道板与支腿，支持线性绘制。",
                    false, true, ParametricStructureType.ConveyorGalleryTruss, null, "GB 50431-2020"),

                Entry("STRUCT_BARREL_VAULT", "柱面网壳屋盖", "参数化构件", "空间结构与特种构件", "SS_BARREL_VAULT", "truss",
                    "JGJ 7-2010", "第4~5章 / GB 50017-2017",
                    "大跨度煤棚/料仓柱面双层拱形网壳钢屋盖单元，自动划分环向弧段与纵向网格腹杆。",
                    false, true, ParametricStructureType.SpaceBarrelVaultTruss, null, "GB 50017-2017"),

                // ==================== 八、区域组合构件（8 类） ====================
                Entry("STRUCT_ZONE_PLATFORM", "钢平台成套", "参数化构件", "区域组合体", "SS_ZONE_PLATFORM", "zoneplat",
                    "GB 50017-2017", "第6~8章 / GB 4053.2~3-2009",
                    "一键生成钢平台柱网、主次梁、花纹铺板、四周防护栏杆与配套直跑钢斜梯。",
                    false, true, ParametricStructureType.PlatformAssembly, null, "GB 4053.2-2009", "GB 4053.3-2009"),

                Entry("STRUCT_ZONE_COLROW", "厂房柱列成套", "参数化构件", "区域组合体", "SS_ZONE_COLROW", "zonecol",
                    "GB 50017-2017", "第7~8章 / 19G518 / 16G519",
                    "按柱距一键阵列生成厂房排架柱列、柱间交叉支撑、吊车梁与屋面纵向系杆。",
                    false, true, ParametricStructureType.ColumnRowAssembly, null, "19G518", "16G519"),

                Entry("STRUCT_ZONE_PIPERACK", "管廊成套", "参数化构件", "区域组合体", "SS_ZONE_PIPERACK", "zonerack",
                    "SH/T 3055-2017", "第4~6章 / GB 50017-2017",
                    "按跨数与层数批量生成多跨多层化工管廊区段，含纵向梁、柱间撑与悬臂挑梁。",
                    false, true, ParametricStructureType.PipeRackAssembly, null, "GB 50017-2017"),

                Entry("STRUCT_ZONE_STAIR", "楼梯成套", "参数化构件", "区域组合体", "SS_ZONE_STAIR", "zonestair",
                    "GB 4053.2-2009", "第4~5章 / 15J401",
                    "多层折跑钢楼梯成套生成，集成梯柱、梯梁、踏步板、休息平台与连续扶手栏杆。",
                    false, true, ParametricStructureType.StairAssembly, null, "GB 4053.3-2009", "15J401"),

                Entry("STRUCT_ZONE_EQFRAME", "设备框架成套", "参数化构件", "区域组合体", "SS_ZONE_EQFRAME", "zoneeq",
                    "SH/T 3070-2016", "第4~6章 / GB 50017-2017",
                    "多层多跨化工设备承重框架成套生成，含柱网、各层主次梁、平台铺板与安全护栏。",
                    false, true, ParametricStructureType.EquipmentFrameAssembly, null, "GB 50017-2017", "GB 4053.3-2009"),

                Entry("STRUCT_ZONE_HALL", "轻钢厂房成套", "参数化构件", "区域组合体", "SS_ZONE_HALL", "zonehall",
                    "GB 51022-2015", "第4~9章 / 02SG518-1",
                    "轻型门式刚架厂房整体成套生成，含多榀门架、屋面檩条、系杆与柱间支撑。",
                    false, true, ParametricStructureType.PortalHallAssembly, null, "02SG518-1", "GB 50017-2017"),

                Entry("STRUCT_ZONE_WALKWAY", "连廊通廊成套", "参数化构件", "区域组合体", "SS_ZONE_WALKWAY", "zonewalk",
                    "GB 50017-2017", "第6~8章 / GB 4053.3-2009",
                    "跨区高架连廊与检修通廊成套生成，含支墩柱、纵横梁、花纹板铺面与双侧栏杆。",
                    false, true, ParametricStructureType.WalkwayBridgeAssembly, null, "GB 4053.3-2009"),

                Entry("STRUCT_ZONE_CANOPY", "钢雨棚成套", "参数化构件", "区域组合体", "SS_ZONE_CANOPY", "zonecanopy",
                    "GB 50017-2017", "第6章 / GB 51022-2015 第9章",
                    "工业厂房入口与装卸区钢雨棚成套生成，含立柱、悬挑斜梁、拉杆斜撑与纵向檩条。",
                    false, true, ParametricStructureType.CanopyAssembly, null, "GB 51022-2015"),

                Entry("STRUCT_ZONE_SWITCHYARD", "变电配电区成套", "参数化构件", "区域组合体", "SS_ZONE_SWITCHYARD", "gantry",
                    "DL/T 5218-2012", "第7章 / DL/T 5457-2012",
                    "一键成片布置变电站配电区成套构架：含A字龙门出线构架、管母线支撑架与一次设备支架组合。",
                    false, true, ParametricStructureType.SubstationSwitchyardAssembly, null, "DL/T 5457-2012"),

                Entry("STRUCT_ZONE_CORRIDOR", "管廊走道梯道成套", "参数化构件", "区域组合体", "SS_ZONE_CORRIDOR", "zonerack",
                    "SH/T 3055-2017", "第4~6章 / GB 4053.2~3-2009",
                    "一键生成装置双层多跨工艺管廊 + 侧挂悬挑检修走道 + 上下直跑斜梯成套工业走廊组合。",
                    false, true, ParametricStructureType.IndustrialCorridorAssembly, null, "GB 4053.3-2009"),

                // ==================== 八-B、Round 3 扩展参数化构件（37 类，IDs 79..115） ====================
                Entry("STRUCT_SINGLE_SLOPE_PORTAL", "单坡门式刚架", "参数化构件", "厂房框架与屋盖", "SS_SINGLE_SLOPE_PORTAL", "portal",
                    "GB 51022-2015", "第3~7章 / 02SG518-1",
                    "单坡变截面或等截面门式刚架厂房主框架，自动按坡度计算柱顶标高与斜梁长度。",
                    true, true, ParametricStructureType.SingleSlopePortalFrame, null, "GB 50017-2017"),

                Entry("STRUCT_HIGHLOW_PORTAL", "高低跨门式刚架", "参数化构件", "厂房框架与屋盖", "SS_HIGHLOW_PORTAL", "portal",
                    "GB 51022-2015", "第4.3节 / 第7章",
                    "高低跨连接双跨门式刚架厂房，含高跨柱、低跨柱及高低跨交界抗剪连接梁。",
                    true, true, ParametricStructureType.HighLowSpanPortalFrame, null, "GB 50017-2017"),

                Entry("STRUCT_CRANE_PORTAL", "带吊车门式刚架", "参数化构件", "厂房框架与屋盖", "SS_CRANE_PORTAL", "portal",
                    "GB 51022-2015", "第7.1~7.3节 / GB 50017-2017 第8章",
                    "带牛腿与吊车梁支承体系的门式刚架厂房框架，校核柱肢压弯稳定与牛腿承载。",
                    true, true, ParametricStructureType.CranePortalFrame, null, "GB 50017-2017"),

                Entry("STRUCT_SKYLIGHT_PORTAL", "带天窗门式刚架", "参数化构件", "厂房框架与屋盖", "SS_SKYLIGHT_PORTAL", "portal",
                    "GB 51022-2015", "第4.5节 / 05G513",
                    "屋脊带纵向采光通风天窗架的门式刚架，包含天窗立柱、斜梁与挡风支撑体系。",
                    true, true, ParametricStructureType.SkylightPortalFrame, null, "05G513"),

                Entry("STRUCT_GABLE_COLUMN", "山墙柱", "参数化构件", "厂房框架与屋盖", "SS_GABLE_COLUMN", "column",
                    "GB 51022-2015", "第7.2节 / 02SG518-1",
                    "工业厂房端山墙抗风立柱，含柱脚底板、顶连弹簧板与平面外稳定验算。",
                    true, true, ParametricStructureType.GableEndColumn, null, "GB 50017-2017"),

                Entry("STRUCT_WALL_GIRT", "墙梁", "参数化构件", "厂房框架与屋盖", "SS_WALL_GIRT", "member",
                    "GB 51022-2015", "第9.2节 / GB 50018-2002",
                    "冷弯薄壁 C/Z 型钢墙面墙梁系统，支持拉条支承点设置与风荷载双轴受弯校核。",
                    true, true, ParametricStructureType.WallGirtBeam, null, "GB 50018-2002"),

                Entry("STRUCT_ROOF_BRACING", "屋面水平支撑", "参数化构件", "厂房框架与屋盖", "SS_ROOF_BRACING", "xbrace",
                    "GB 51022-2015", "第8.2节 / 19G518",
                    "屋面横向水平交叉圆钢/角钢张紧支撑体系，校核拉杆长细比与节点板传递剪力。",
                    true, true, ParametricStructureType.RoofHorizontalBracing, null, "19G518"),

                Entry("STRUCT_TIE_STRUT", "纵向系杆", "参数化构件", "厂房框架与屋盖", "SS_TIE_STRUT", "member",
                    "GB 51022-2015", "第8.2.4条 / GB 50017-2017",
                    "厂房柱顶与屋脊纵向刚性圆管/方管系杆，传递山墙风荷载并约束主刚架平面外失稳。",
                    true, true, ParametricStructureType.LongitudinalTieStrut, null, "GB 50017-2017"),

                Entry("STRUCT_KNEE_BRACE", "隅撑", "参数化构件", "厂房框架与屋盖", "SS_KNEE_BRACE", "xbrace",
                    "GB 51022-2015", "第8.2.6条 / 02SG518-1",
                    "连接檩条/墙梁与主刚架梁柱下翼缘的角钢隅撑，为受压翼缘提供侧向支承点。",
                    true, true, ParametricStructureType.KneeBraceStrut, null, "02SG518-1"),

                Entry("STRUCT_SAG_ROD", "檩条拉条", "参数化构件", "厂房框架与屋盖", "SS_SAG_ROD", "member",
                    "GB 51022-2015", "第9.1.7条 / 02SG518-1",
                    "屋面檩条与墙梁间直拉条、斜拉条及撑杆系统，减小冷弯型钢弱轴计算跨度。",
                    true, true, ParametricStructureType.SagRodBracing, null, "GB 50018-2002"),

                Entry("STRUCT_STEEL_GUTTER", "钢天沟", "参数化构件", "厂房框架与屋盖", "SS_STEEL_GUTTER", "plate",
                    "GB 51022-2015", "第4.5节 / 09J202-1",
                    "折边焊接内/外钢天沟及托架组件，校核排水满水荷载与壁板局部抗弯刚度。",
                    true, true, ParametricStructureType.RoofSteelGutter, null, "GB 50017-2017"),

                Entry("STRUCT_EBF_FRAME", "偏心支撑钢框架", "参数化构件", "厂房框架与屋盖", "SS_EBF_FRAME", "braced",
                    "GB 50011-2010(2016年版)", "第8.2节 / GB 50017-2017 第17章",
                    "带耗能连梁段（Link）的偏心支撑抗震钢框架，校核耗能梁段剪切屈服与支撑承载。",
                    true, true, ParametricStructureType.EccentricBracedFrame, null, "GB 50017-2017"),

                Entry("STRUCT_BRB_FRAME", "屈曲约束支撑框架", "参数化构件", "厂房框架与屋盖", "SS_BRB_FRAME", "braced",
                    "JGJ 99-2015", "第6.4节 / GB 50011-2010(2016年版)",
                    "配置防屈曲耗能支撑（BRB）的多层抗震钢框架，兼顾正常使用刚度与大震滞回耗能。",
                    true, true, ParametricStructureType.BucklingRestrainedBraceFrame, null, "GB 50011-2010(2016年版)"),

                Entry("STRUCT_COMPOSITE_BEAM", "组合楼板钢梁", "参数化构件", "厂房框架与屋盖", "SS_COMPOSITE_BEAM", "member",
                    "GB 50017-2017", "第14章 / JGJ 138-2016",
                    "带抗剪栓钉与压型钢板组合翼缘的钢-混组合楼面梁，校核完全/部分抗剪连接承载力。",
                    true, true, ParametricStructureType.CompositeFloorBeam, null, "JGJ 138-2016"),

                Entry("STRUCT_OUTRIGGER_TRUSS", "伸臂桁架", "参数化构件", "厂房框架与屋盖", "SS_OUTRIGGER_TRUSS", "truss",
                    "JGJ 99-2015", "第6.5节 / GB 50017-2017",
                    "超高层加强层核心筒至外框柱伸臂桁架，提升整体抗倾覆刚度并控制顶点位移。",
                    true, true, ParametricStructureType.OutriggerTruss, null, "GB 50017-2017"),

                Entry("STRUCT_BELT_TRUSS", "腰桁架", "参数化构件", "厂房框架与屋盖", "SS_BELT_TRUSS", "truss",
                    "JGJ 99-2015", "第6.5节 / GB 50017-2017",
                    "高层建筑外围周圈加强层腰桁架，协调外框柱轴力均匀分布并增强抗扭刚度。",
                    true, true, ParametricStructureType.BeltTruss, null, "GB 50017-2017"),

                Entry("STRUCT_TRANSFER_TRUSS", "转换桁架", "参数化构件", "厂房框架与屋盖", "SS_TRANSFER_TRUSS", "truss",
                    "JGJ 99-2015", "第6.6节 / GB 50017-2017",
                    "承托上部抽柱荷载的大跨度重载钢转换桁架，校核上下弦杆、腹杆及节点板传力。",
                    true, true, ParametricStructureType.TransferTruss, null, "GB 50017-2017"),

                Entry("STRUCT_DIAG_GRID", "斜放四角锥网架", "参数化构件", "空间结构与特种构件", "SS_DIAG_GRID", "space",
                    "JGJ 7-2010", "第3~5章 / GB 50017-2017",
                    "上弦斜放、下弦正放的四角锥双层空间网格结构，适用于中大跨度屋盖。",
                    true, true, ParametricStructureType.DiagonalSquarePyramidGrid, null, "GB 50017-2017"),

                Entry("STRUCT_TRI_GRID", "三角锥网架", "参数化构件", "空间结构与特种构件", "SS_TRI_GRID", "space",
                    "JGJ 7-2010", "第3~5章 / GB 50017-2017",
                    "由正三角锥单元组成的双层空间网架，空间刚度均匀，适用于三角形/六边形及异形平面。",
                    true, true, ParametricStructureType.TriangularPyramidGrid, null, "GB 50017-2017"),

                Entry("STRUCT_HONEYCOMB_GRID", "蜂窝形网架", "参数化构件", "空间结构与特种构件", "SS_HONEYCOMB_GRID", "space",
                    "JGJ 7-2010", "第3.1节 / GB 50017-2017",
                    "蜂窝形三角锥双层空间网架，下弦呈六边形网格布置，用钢量省且造型轻盈。",
                    true, true, ParametricStructureType.HoneycombSpaceGrid, null, "GB 50017-2017"),

                Entry("STRUCT_SPHERICAL_DOME", "球面网壳", "参数化构件", "空间结构与特种构件", "SS_SPHERICAL_DOME", "space",
                    "JGJ 7-2010", "第4.3节 / 第5章",
                    "肋环型/凯威特型球面单双层网壳结构，按矢跨比自动生成径向肋、环杆与斜杆。",
                    true, true, ParametricStructureType.SphericalDomeShell, null, "GB 50017-2017"),

                Entry("STRUCT_BEAM_STRING", "张弦梁", "参数化构件", "空间结构与特种构件", "SS_BEAM_STRING", "truss",
                    "JGJ 257-2012", "第3~6章 / GB 50017-2017",
                    "上弦拱形刚性钢梁 + 竖向撑杆 + 下弦预应力高强拉索组成的自平衡大跨张弦梁体系。",
                    true, true, ParametricStructureType.BeamStringStructure, null, "GB 50017-2017"),

                Entry("STRUCT_TRI_PIPE_TRUSS", "三角形管桁架", "参数化构件", "空间结构与特种构件", "SS_TRI_PIPE_TRUSS", "truss",
                    "JGJ 7-2010", "第5.3节 / GB 50017-2017 第13章",
                    "倒三角形截面三弦空间圆管/方管相贯桁架，抗扭性能优良，适用于场馆与连廊。",
                    true, true, ParametricStructureType.TriangularPipeTruss, null, "GB 50017-2017"),

                Entry("STRUCT_TRAP_PIPE_TRUSS", "梯形管桁架", "参数化构件", "空间结构与特种构件", "SS_TRAP_PIPE_TRUSS", "truss",
                    "JGJ 7-2010", "第5.3节 / GB 50017-2017 第13章",
                    "四弦梯形截面空间相贯管桁架，双上弦便于铺设屋面檩条与大跨度重载传力。",
                    true, true, ParametricStructureType.TrapezoidalPipeTruss, null, "GB 50017-2017"),

                Entry("STRUCT_MULTI_PIPERACK", "多层综合管廊", "参数化构件", "化工与储运设备", "SS_MULTI_PIPERACK", "zonerack",
                    "SH/T 3055-2017", "第4~6章 / GB 50017-2017",
                    "化工装置多跨多层（2~4层）工艺综合钢结构管廊，含纵向柱间支撑与多层横梁。",
                    true, true, ParametricStructureType.MultiTierPipeRack, null, "GB 50017-2017"),

                Entry("STRUCT_FURNACE_FRAME", "工业炉体框架", "参数化构件", "化工与储运设备", "SS_FURNACE_FRAME", "tower",
                    "SH/T 3070-2016", "第4~7章 / GB 50017-2017",
                    "石油化工加热炉/裂解炉钢结构外框架，含辐射段立柱、对流段横梁与检修平台层。",
                    true, true, ParametricStructureType.FurnaceSteelFrame, null, "GB 50017-2017"),

                Entry("STRUCT_STORAGE_TANK", "钢制立式储罐", "参数化构件", "化工与储运设备", "SS_STORAGE_TANK", "tower",
                    "GB 50341-2014", "第5~8章 / SH/T 3046-1992",
                    "立式圆筒形钢制焊接储罐筒体、抗风圈、包边角钢与锥顶骨架参数化模型。",
                    true, true, ParametricStructureType.StorageTankShell, null, "SH/T 3046-1992"),

                Entry("STRUCT_PIPE_SADDLE", "卧式管道鞍座", "参数化构件", "化工与储运设备", "SS_PIPE_SADDLE", "ps_shoe",
                    "NB/T 47042-2014", "第7章 / HG/T 21629-2021",
                    "大口径卧式压力容器/管道双腹板带筋板弧形钢鞍座，含弧形包角垫板与底板锚栓孔。",
                    true, true, ParametricStructureType.PipeSaddleSupport, null, "HG/T 21629-2021"),

                Entry("STRUCT_COLDBOX_FRAME", "空分冷箱框架", "参数化构件", "化工与储运设备", "SS_COLDBOX_FRAME", "tower",
                    "HG/T 20679-2014", "第4~6章 / GB 50017-2017",
                    "高耸空分装置冷箱钢结构格构主框架，含多层水平圈梁与周圈立面抗剪支撑。",
                    true, true, ParametricStructureType.ColdBoxSteelFrame, null, "GB 50017-2017"),

                Entry("STRUCT_AFRAME_GANTRY", "变电人字柱构架", "参数化构件", "电力冶金与新能源", "SS_AFRAME_GANTRY", "gantry",
                    "DL/T 5218-2012", "第7章 / DL/T 5457-2012",
                    "变电站 110kV~500kV 钢结构人字柱出线门型构架与格构式钢横梁组合。",
                    true, true, ParametricStructureType.AFrameSubstationGantry, null, "DL/T 5457-2012"),

                Entry("STRUCT_PV_FIXED", "固定式光伏支架", "参数化构件", "电力冶金与新能源", "SS_PV_FIXED", "gantry",
                    "NB/T 10115-2018", "第4~7章 / GB 50018-2002",
                    "地面/屋面固定倾角双立柱光伏阵列钢支架，含立柱、斜梁、组件檩条与斜撑。",
                    true, true, ParametricStructureType.FixedPvMountingRack, null, "GB 50018-2002"),

                Entry("STRUCT_PV_TRACKER", "可调/跟踪光伏支架", "参数化构件", "电力冶金与新能源", "SS_PV_TRACKER", "gantry",
                    "NB/T 10115-2018", "第6~8章 / GB 50017-2017",
                    "平单轴跟踪式光伏发电支架，含驱动主立柱、方管主扭矩轴与组件托梁。",
                    true, true, ParametricStructureType.TrackingPvMountingRack, null, "GB 50017-2017"),

                Entry("STRUCT_WIND_TOWER", "风机钢塔筒", "参数化构件", "电力冶金与新能源", "SS_WIND_TOWER", "chimney",
                    "NB/T 10907-2021", "第5~7章 / GB 50135-2019",
                    "风力发电机组分段锥形圆筒钢塔架，含分段内法兰环、门洞加强与局部屈曲校核。",
                    true, true, ParametricStructureType.WindTurbineTower, null, "GB 50135-2019"),

                Entry("STRUCT_ESS_PLATFORM", "储能舱/箱变基础平台", "参数化构件", "电力冶金与新能源", "SS_ESS_PLATFORM", "platform",
                    "GB 50017-2017", "第6~7章 / DL/T 5218-2012",
                    "新能源电化学储能集装箱与箱式变电站钢结构承重基础平台与检修操作走台。",
                    true, true, ParametricStructureType.EnergyStoragePlatform, null, "DL/T 5218-2012"),

                Entry("STRUCT_FOOTBRIDGE", "市政人行天桥", "参数化构件", "空间结构与特种构件", "SS_FOOTBRIDGE", "truss",
                    "CJJ 69-1995", "第3~5章 / GB 50017-2017",
                    "市政钢箱梁/钢桁架人行过街天桥，含主桥跨结构、双侧栏杆扶手与桥墩支座。",
                    true, true, ParametricStructureType.PedestrianOverpassBridge, null, "GB 50017-2017"),

                Entry("STRUCT_CURTAIN_WALL", "幕墙钢龙骨", "参数化构件", "空间结构与特种构件", "SS_CURTAIN_WALL", "member",
                    "JGJ 102-2003", "第6章 / GB 50017-2017",
                    "大跨度玻璃幕墙矩形管立柱与横梁钢龙骨网格框架，校核风荷载挠度限值。",
                    true, true, ParametricStructureType.CurtainWallMullionFrame, null, "GB 50017-2017"),

                Entry("STRUCT_SIGN_GANTRY", "广告牌/信号灯杆", "参数化构件", "空间结构与特种构件", "SS_SIGN_GANTRY", "gantry",
                    "CECS 148:2003", "第4~6章 / GB 50135-2019",
                    "市政道路悬臂/门架式交通标志杆与钢结构广告牌立柱横梁支架。",
                    true, true, ParametricStructureType.BillboardTrafficPole, null, "GB 50135-2019"),

                // ==================== 钢桥工程（2.4.0~2.5.0 共 6 类钢桥构件） ====================
                Entry("STRUCT_BRIDGE_BOXGIRDER_SINGLE", "单箱单室钢箱梁桥", "参数化构件", "钢桥工程", "SS_BRIDGE_BOXGIRDER_SINGLE", "truss",
                    "JTG D64-2015", "第5章 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020",
                    "中小跨径单箱单室正交异性钢箱梁桥（2 道斜腹板、1 个箱室），含顶底板 U 肋、横隔板、悬臂挑檐与支座垫板。",
                    true, true, ParametricStructureType.SteelBoxGirderBridgeSingleCell, null, "JTG/T D64-01-2015", "GB/T 714-2015", "JTG/T 3650-2020", "GB 50017-2017"),

                Entry("STRUCT_BRIDGE_BOXGIRDER", "单箱双室钢箱梁桥", "参数化构件", "钢桥工程", "SS_BRIDGE_BOXGIRDER", "truss",
                    "JTG D64-2015", "第5章 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020",
                    "公路与市政单箱双室正交异性钢箱梁桥（3 道腹板、2 个箱室），含顶底板 U 肋、横隔板、双侧悬臂挑檐与支座垫板。",
                    true, true, ParametricStructureType.SteelBoxGirderBridge, null, "JTG/T D64-01-2015", "GB/T 714-2015", "JTG/T 3650-2020", "GB 50017-2017"),

                Entry("STRUCT_BRIDGE_BOXGIRDER_MULTI", "单箱多室钢箱梁桥", "参数化构件", "钢桥工程", "SS_BRIDGE_BOXGIRDER_MULTI", "truss",
                    "JTG D64-2015", "第5章 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020",
                    "宽桥面单箱多室钢箱梁桥（3~6 个箱室，腹板数随横向格数联动），含顶底板 U 肋、横隔板、悬臂挑檐与多支座。",
                    true, true, ParametricStructureType.SteelBoxGirderBridgeMultiCell, null, "JTG/T D64-01-2015", "GB/T 714-2015", "JTG/T 3650-2020", "GB 50017-2017"),

                Entry("STRUCT_BRIDGE_BOXGIRDER_STREAM", "扁平流线型钢箱梁桥", "参数化构件", "钢桥工程", "SS_BRIDGE_BOXGIRDER_STREAM", "truss",
                    "JTG D64-2015", "第5章 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020",
                    "大跨度/斜拉桥用扁平流线型钢箱梁（宽悬臂风嘴、斜底板多室截面），含正交异性顶底板 U 肋、横隔板与支座。",
                    true, true, ParametricStructureType.SteelBoxGirderBridgeStreamlined, null, "JTG/T D64-01-2015", "GB/T 714-2015", "JTG/T 3650-2020", "GB 50017-2017"),

                Entry("STRUCT_BRIDGE_TIEDARCH", "系杆拱桥（钢管拱）", "参数化构件", "钢桥工程", "SS_BRIDGE_TIEDARCH", "space",
                    "JTG D64-2015", "第8章 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50923-2013",
                    "自平衡钢管混凝土/钢箱系杆拱桥，含两片抛物线钢管拱肋、拱脚、箱形系杆、竖向吊杆、拱顶风撑与桥面纵横梁。",
                    true, true, ParametricStructureType.SteelTiedArchBridge, null, "GB/T 714-2015", "JTG/T 3650-2020", "GB 50923-2013"),

                Entry("STRUCT_BRIDGE_TRUSSGIRDER", "钢桁梁桥", "参数化构件", "钢桥工程", "SS_BRIDGE_TRUSSGIRDER", "truss",
                    "JTG D64-2015", "第6章 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017",
                    "大跨度钢桁梁桥，含双片主桁上下弦杆、竖杆、斜腹杆、上平联横向联结系、桥面纵横梁与支座。",
                    true, true, ParametricStructureType.SteelTrussGirderBridge, null, "GB/T 714-2015", "JTG/T 3650-2020", "GB 50017-2017"),

                // ==================== 九-A、2.6.0 扩展 15 类参数化构件 ====================
                Entry("STRUCT_SLAB_SPIRAL_STAIR", "无中柱板式钢螺旋梯", "参数化构件", "平台梯道与栏杆", "SS_SLAB_SPIRAL_STAIR", "stair",
                    "15J401", "GB 4053.2-2009",
                    "无中心柱双曲螺旋钢板梯梁，含扇形踏步板、内外栏杆立柱与螺旋扶手。",
                    true, true, ParametricStructureType.SlabSpiralStair, null, "GB 4053.2-2009"),

                Entry("STRUCT_GRATING_LAYOUT", "平台钢格栅板排板", "参数化构件", "平台梯道与栏杆", "SS_GRATING_LAYOUT", "platform",
                    "15J401", "YB/T 4001.1-2019",
                    "平台钢格栅板按标准宽度自动排板、扁钢包边与开孔避让支撑框架。",
                    true, true, ParametricStructureType.GratingPlateLayout, null, "YB/T 4001.1-2019"),

                Entry("STRUCT_ROOF_LADDER", "屋面/上吊车钢直梯与斜梯", "参数化构件", "平台梯道与栏杆", "SS_ROOF_LADDER", "stair",
                    "15J401", "GB 4053.1-2009 / GB 4053.2-2009",
                    "含女儿墙翻越段、安全护笼及挑檐固定支架的屋面/上吊车钢直梯与斜梯。",
                    true, true, ParametricStructureType.RoofAccessLadder, null, "GB 4053.1-2009"),

                Entry("STRUCT_ANGLE_ROOF_TRUSS", "双角钢钢屋架", "参数化构件", "厂房框架与屋盖", "SS_ANGLE_ROOF_TRUSS", "truss",
                    "05G511", "GB 50017-2017",
                    "梯形/三角形/芬克式双角钢组合截面钢屋架，含上下弦、腹杆与节点板体系。",
                    true, true, ParametricStructureType.AngleSteelRoofTruss, null, "GB 50017-2017"),

                Entry("STRUCT_TRANSFER_GIRDER", "抽柱大跨钢托架", "参数化构件", "厂房框架与屋盖", "SS_TRANSFER_GIRDER", "truss",
                    "05G513", "GB 50017-2017",
                    "工业厂房抽柱区大跨度钢桁架托架，支承中间屋架荷载并传递至两侧柱列。",
                    true, true, ParametricStructureType.SteelTransferGirderTruss, null, "GB 50017-2017"),

                Entry("STRUCT_ROOF_SKYLIGHT", "纵向/横向钢天窗架", "参数化构件", "厂房框架与屋盖", "SS_ROOF_SKYLIGHT", "truss",
                    "05G512", "GB 50017-2017",
                    "厂房采光通风纵向/横向钢天窗架，含天窗立柱、斜梁、脊梁与挡风板支架。",
                    true, true, ParametricStructureType.RoofSkylightFrame, null, "GB 50017-2017"),

                Entry("STRUCT_STEPPED_LATTICE_COL", "冶金格构式阶形柱", "参数化构件", "厂房框架与屋盖", "SS_STEPPED_LATTICE_COL", "column",
                    "05G514-4", "GB 50017-2017",
                    "上柱实腹H形、下柱双肢/四肢缀条格构柱、肩梁与吊车牛腿一体式阶形柱。",
                    true, true, ParametricStructureType.SteppedLatticeColumn, null, "GB 50017-2017"),

                Entry("STRUCT_CRANE_TRUSS_BRAKE", "桁架式钢吊车梁与制动桁架", "参数化构件", "厂房框架与屋盖", "SS_CRANE_TRUSS_BRAKE", "truss",
                    "05G514", "GB 50017-2017",
                    "大跨重级桁架式钢吊车梁，含上翼缘水平制动桁架与下翼缘水平支撑。",
                    true, true, ParametricStructureType.CraneTrussGirderBrake, null, "GB 50017-2017"),

                Entry("STRUCT_SPHERICAL_TANK_LEG", "球形储罐支柱与拉杆体系", "参数化构件", "化工与储运设备", "SS_SPHERICAL_TANK_LEG", "tower",
                    "SH/T 3077-2012", "GB/T 12337-2014",
                    "球罐赤道正切圆管支柱、支柱底板及柱间交叉花篮拉杆稳定体系。",
                    true, true, ParametricStructureType.SphericalTankLegSupport, null, "GB/T 12337-2014"),

                Entry("STRUCT_TRANSMISSION_TOWER", "架空输电线路铁塔", "参数化构件", "电力冶金与新能源", "SS_TRANSMISSION_TOWER", "tower",
                    "DL/T 5154-2012", "DL/T 5486-2020",
                    "角钢塔身、斜材横隔材、输电横担与地线顶架（猫头/干字/酒杯/鼓型塔）。",
                    true, true, ParametricStructureType.TransmissionLineTower, null, "DL/T 5486-2020"),

                Entry("STRUCT_COMPOSITE_GIRDER_BRIDGE", "钢混叠合梁桥", "参数化构件", "钢桥工程", "SS_COMPOSITE_GIRDER_BRIDGE", "truss",
                    "JTG D64-2015", "JTG/T D64-01-2015",
                    "双工字钢/槽形钢混组合主梁，含横向联结系、抗剪栓钉阵列与混凝土桥面板。",
                    true, true, ParametricStructureType.SteelConcreteCompositeGirderBridge, null, "JTG/T D64-01-2015"),

                Entry("STRUCT_BRIDGE_PIER_CAP", "独柱/门式钢桥墩与钢盖梁", "参数化构件", "钢桥工程", "SS_BRIDGE_PIER_CAP", "gantry",
                    "JTG D64-2015", "GB 50017-2017",
                    "独柱/双柱门式钢桥墩柱、悬臂钢箱盖梁、系梁与支座垫石预埋板。",
                    true, true, ParametricStructureType.SteelBridgePierCapBeam, null, "GB 50017-2017"),

                Entry("STRUCT_BULK_TRANSFER_FRAME", "散料输送转运站钢结构框架", "参数化构件", "电力冶金与新能源", "SS_BULK_TRANSFER_FRAME", "portal",
                    "GB 50017-2017", "冶金重型结构设计手册",
                    "多层散料转运站支撑框架，含落料斗平台梁、皮带机接口与竖向斜撑。",
                    true, true, ParametricStructureType.BulkTransferStationFrame, null, "GB 50017-2017"),

                Entry("STRUCT_BOILER_STEEL_FRAME", "火电大型锅炉钢架", "参数化构件", "电力冶金与新能源", "SS_BOILER_STEEL_FRAME", "portal",
                    "DL/T 5047", "DL/T 5094",
                    "火电厂锅炉主柱、多层炉架横梁、垂直支撑与大跨顶板悬吊梁系。",
                    true, true, ParametricStructureType.BoilerSteelFrame, null, "DL/T 5094"),

                Entry("STRUCT_OFFSHORE_JACKET", "海上风电导管架基础与过渡段", "参数化构件", "电力冶金与新能源", "SS_OFFSHORE_JACKET", "tower",
                    "NB/T 10105-2018", "API RP 2A",
                    "四桩倾斜导管腿柱、多层X型管撑、泥面桩套筒与上部风电过渡段。",
                    true, true, ParametricStructureType.OffshoreJacketFoundation, null, "API RP 2A"),

                Entry("STRUCT_TOWER_500KV", "500kV双回路直线钢管塔", "参数化构件", "电力冶金与新能源", "SS_TOWER_500KV", "tower",
                    "DL/T 5154-2012", "DL/T 5486-2020 / V3-5G2W9A-ZG6",
                    "500kV双回路直线钢管塔，含四肢大口径钢管主材、折线收分塔身、三层鼓型空间导线横担、顶部地线支架与塔脚法兰底板。",
                    true, true, ParametricStructureType.TubularTransmissionTower500kV, null, "DL/T 5486-2020"),

                Entry("STRUCT_GANTRY_500KV", "500kV变电站多跨联合构架", "参数化构件", "电力冶金与新能源", "SS_GANTRY_500KV", "gantry",
                    "DL/T 5457-2012", "DL/T 5218-2012 / B7382S-T0302",
                    "500kV变电站多跨联合构架，含GZ-1三肢钢管端柱、GZ-2双肢人字中柱、GL-1三角形空间格构挂线横梁、GDB梁上检修走道、BLZ-1避雷针与DZ-1避雷线柱。",
                    true, true, ParametricStructureType.SubstationGantry500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_GZ1_500KV", "500kV构架三肢钢管端柱(GZ-1)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_GZ1", "gantry",
                    "DL/T 5457-2012", "B7382S-T0302-03 / DL/T 5218-2012",
                    "500kV构架独立三肢空间钢管格构端柱(GZ-1)，底面三角形三肢布置，含水平横隔、三面交叉斜腹杆、柱脚法兰底板与柱顶刚性节点板。",
                    true, true, ParametricStructureType.GantryEndColumn500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_GZ2_500KV", "500kV构架双肢人字中柱(GZ-2)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_GZ2", "gantry",
                    "DL/T 5457-2012", "B7382S-T0302-04 / DL/T 5218-2012",
                    "500kV构架独立双肢钢管人字格构中柱(GZ-2)，含双主钢管、分段水平横隔与交叉腹杆、柱脚法兰底板与柱顶连接封板。",
                    true, true, ParametricStructureType.GantryMidColumn500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_GL1_500KV", "500kV三角形格构挂线横梁(GL-1)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_GL1", "truss",
                    "DL/T 5457-2012", "B7382S-T0302-05 / DL/T 5218-2012",
                    "500kV变电站正三角形空间格构挂线横梁(GL-1)，含1上弦2下弦钢管、两侧斜腹杆、底面平联及端部法兰连接板。",
                    true, true, ParametricStructureType.GantryLatticeBeam500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_GDB_500KV", "构架梁上格栅检修走道(GDB)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_GDB", "platform",
                    "YB/T 4001.1-2007", "B7382S-T0302-06 / DL/T 5457-2012",
                    "500kV构架格构横梁内部检修走道(GDB-1/GDB-2)，含L50×5边角钢纵梁、G203热镀锌钢格栅板及底部固定连接管。",
                    true, true, ParametricStructureType.GantryBeamWalkway500kV, null, "DL/T 5457-2012"),

                Entry("STRUCT_GANTRY_DZ1_500KV", "500kV构架柱顶避雷线柱(DZ-1)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_DZ1", "tower",
                    "DL/T 5457-2012", "B7382S-T0302-07 / DL/T 5218-2012",
                    "500kV构架柱顶独立圆形钢管避雷线柱(DZ-1)，含Φ480主钢管、底部加劲法兰盘、顶封板与避雷线挂线耳板。",
                    true, true, ParametricStructureType.GantryGroundWirePost500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_BLZ1_500KV", "500kV多段变径法兰避雷针(BLZ-1)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_BLZ1", "tower",
                    "DL/T 5457-2012", "B7382S-T0302-08 / DL/T 5218-2012",
                    "500kV构架柱顶6段变径圆管避雷针(BLZ-1)，从Φ480逐级变径至Φ56针尖，配底座与各分段连接法兰盘。",
                    true, true, ParametricStructureType.TaperedLightningRod500kV, null, "DL/T 5218-2012"),

                Entry("STRUCT_GANTRY_GT_500KV", "500kV构架爬梯与防坠落装置(GT)", "参数化构件", "电力冶金与新能源", "SS_GANTRY_GT", "stair",
                    "GB 4053.1-2009", "B7382S-T0302-09/10 / DL/T 5457-2012",
                    "500kV构架柱身专用直爬梯(GT-1/GT-2)，含双立管踏棍、中央防坠落导轨、柱身固定抱箍支架及底部防攀爬安全门。",
                    true, true, ParametricStructureType.GantryAccessLadder500kV, null, "DL/T 5457-2012"),

                // ==================== 九、节点深化（12 类国标深化节点 + 5 项节点辅助命令） ====================
                Entry("CMD_CONN_CATALOG", "节点库", "节点深化", "节点库", "SS_CONN_CATALOG", "catalog",
                    "GB 50017-2017", "全节点分类索引 / 施工详图选型",
                    "以 5 大节点分类和真实图片卡片浏览 32 类深化节点，选定后执行对应节点命令并继续拾取主/次构件。",
                    false, false, null, null, "GB 50017-2017"),

                Entry("CONN_ENDPLATE_MOMENT", "端板刚接", "节点深化", "梁柱连接节点", "SS_CONN_ENDPLATE", "edit",
                    "GB 51022-2015", "第10.2节 / 16G519 第22~28页",
                    "梁-柱外伸/平齐端板高强螺栓刚接，校核螺栓拉剪、端板抗弯、撬力及柱腹板抗剪。",
                    true, true, null, ConnectionType.BeamColumnEndPlateMoment, "16G519", "GB 50017-2017"),

                Entry("CONN_WELDBOLT_MOMENT", "栓焊刚接", "节点深化", "梁柱连接节点", "SS_CONN_WELDBOLT", "edit",
                    "GB 50017-2017", "第12.3节 / 16G519 第11~18页",
                    "梁-柱栓焊混合刚接（翼缘坡口全熔透焊 + 腹板高强螺栓剪力板），校核节点域抗剪。",
                    true, true, null, ConnectionType.BeamColumnWeldedBoltedMoment, "16G519", "GB 50661-2011"),

                Entry("CONN_BEAM_SPLICE", "钢梁拼接", "节点深化", "梁柱连接节点", "SS_CONN_BEAMSPLICE", "edit",
                    "GB 50017-2017", "第11.4节 / 16G519 第44~49页",
                    "钢梁现场高强螺栓等强拼接节点（翼缘与腹板双面拼接板），校核净截面与滑移承载力。",
                    true, true, null, ConnectionType.BeamSpliceBolted, "16G519", "JGJ 82-2011"),

                Entry("CONN_COL_SPLICE", "钢柱拼接", "节点深化", "梁柱连接节点", "SS_CONN_COLSPLICE", "column",
                    "GB 50017-2017", "第12.2节 / 16G519 第50~55页",
                    "钢柱现场高强螺栓拼接节点，支持上下柱变截面填板折减校核与翼缘/腹板螺栓群验算。",
                    true, true, null, ConnectionType.ColumnSpliceBolted, "16G519", "JGJ 99-2015"),

                Entry("CONN_PORTAL_RIDGE", "门架屋脊端板", "节点深化", "梁柱连接节点", "SS_CONN_RIDGE", "portal",
                    "GB 51022-2015", "第10.2.1~10.2.8条 / 02SG518-1",
                    "门式刚架屋脊双坡外伸端板高强螺栓拼接节点，校核斜梁弯剪轴力组合与端板厚度。",
                    true, true, null, ConnectionType.PortalFrameRidgeEndPlate, "02SG518-1", "GB 50017-2017"),

                Entry("CONN_CORBEL_BRACKET", "钢柱牛腿托座", "节点深化", "预埋与附属节点", "SS_CONN_CORBEL", "bracket",
                    "GB 50017-2017", "第12.2节 / 16G519 第56~60页",
                    "钢柱悬臂焊接牛腿/吊车梁托座深化节点，校核根部弯剪焊缝、加劲肋承压与局部稳定。",
                    true, true, null, ConnectionType.CantileverCorbelBracket, "16G519", "GB 50661-2011"),

                Entry("CONN_SHEAR_PLATE", "主次梁剪力板", "节点深化", "梁柱连接节点", "SS_CONN_SHEARPLATE", "member",
                    "16G519", "第33~38页 / GB 50017-2017 第11.4节",
                    "主次梁单侧剪力板高强螺栓铰接（含次梁翼缘切角），校核螺栓抗剪、块剪撕裂与角焊缝。",
                    true, true, null, ConnectionType.BeamToBeamShearPlate, "GB 50017-2017"),

                Entry("CONN_DOUBLE_ANGLE", "双角钢铰接", "节点深化", "梁柱连接节点", "SS_CONN_DBLANGLE", "braced",
                    "GB 50017-2017", "第11.4节 / 16G519 第39~42页",
                    "梁-柱双角钢双剪高强螺栓铰接节点，校核双剪螺栓群、角钢肢净截面及承压承载力。",
                    true, true, null, ConnectionType.BeamColumnDoubleAngleShear, "16G519"),

                Entry("CONN_BRACE_GUSSET", "支撑节点板", "节点深化", "支撑与斜撑节点", "SS_CONN_GUSSET", "xbrace",
                    "GB 50017-2017", "第11.4节 / 第12.4节 / 16G519",
                    "支撑节点板高强螺栓/焊接连接，执行 Whitmore 有效宽度、块剪撕裂与节点板受压稳定校核。",
                    true, true, null, ConnectionType.BraceGussetPlate, "16G519", "19G518"),

                Entry("CONN_TUBULAR_KT", "管相贯K/T/Y节点", "节点深化", "管桁架与网架节点", "SS_CONN_KTJOINT", "truss",
                    "GB 50017-2017", "第13章 / 表13.1.2 / 式(13.2.1)",
                    "圆管/方管直接相贯焊接 K/T/Y 型管节点，校验几何适用范围参数比与主管塑性承载力。",
                    true, true, null, ConnectionType.TubularKTJointWelded, "JGJ 7-2010", "GB 50661-2011"),

                Entry("CONN_BASE_PLATE", "外露式柱脚节点", "节点深化", "柱脚节点", "SS_CONN_BASEPLATE", "base",
                    "GB 50017-2017", "第12.7节 / GB 51022-2015 第10.2.12条",
                    "外露式钢柱脚深化节点，校核混凝土局压、底板抗弯、加劲肋、抗剪键与锚栓抗拔。",
                    true, true, null, ConnectionType.ColumnBasePlate, "GB 51022-2015", "16G519"),

                Entry("CONN_BASE_EMBEDDED", "埋入/插入式柱脚节点", "节点深化", "柱脚节点", "SS_CONN_EMBEDBASE", "base",
                    "GB 50017-2017", "第12.7.5条 / JGJ 99-2015 第8.6节",
                    "埋入式/插入式刚接钢柱脚，校核最小埋置深度、柱翼缘侧向混凝土承压与栓钉抗剪。",
                    true, true, null, ConnectionType.ColumnBaseEmbedded, "JGJ 99-2015", "GB 50010-2010"),

                Entry("CONN_FLUSH_EP", "平齐端板刚接", "节点深化", "梁柱连接节点", "SS_CONN_FLUSH_EP", "edit",
                    "GB 51022-2015", "第10.2节 / 16G519",
                    "梁-柱平齐式高强螺栓端板半刚/刚接节点，校核螺栓拉剪、端板抗弯与撬力。",
                    true, true, null, ConnectionType.BeamColumnFlushEndPlate, "16G519", "GB 50017-2017"),

                Entry("CONN_FLANGE_PL", "翼缘盖板刚接", "节点深化", "梁柱连接节点", "SS_CONN_FLANGE_PL", "edit",
                    "GB 50017-2017", "第12.3节 / JGJ 82-2011",
                    "梁-柱上下翼缘焊接/高强螺栓盖板加强型刚接节点，校核盖板净截面与角焊缝。",
                    true, true, null, ConnectionType.BeamColumnFlangePlateMoment, "JGJ 82-2011", "16G519"),

                Entry("CONN_RBS_DOGBONE", "狗骨式削弱节点", "节点深化", "梁柱连接节点", "SS_CONN_RBS_DOGBONE", "edit",
                    "GB 50011-2010(2016年版)", "第8.3节 / GB 50017-2017 第17章",
                    "梁端翼缘圆弧削弱型（RBS/狗骨式）抗震刚接节点，引导塑性铰外移保护梁柱焊缝。",
                    true, true, null, ConnectionType.BeamColumnRbsDogbone, "GB 50017-2017", "JGJ 99-2015"),

                Entry("CONN_BASE_PIN", "铰接平板柱脚节点", "节点深化", "柱脚节点", "SS_CONN_BASE_PIN", "base",
                    "GB 50017-2017", "第12.7节 / GB 51022-2015",
                    "单排/双排中心锚栓铰接平板柱脚，校核底板局压抗弯、柱脚剪力与锚栓构造。",
                    true, true, null, ConnectionType.ColumnBasePinned, "GB 51022-2015", "16G519"),

                Entry("CONN_BASE_ENCASED", "外包式钢柱脚节点", "节点深化", "柱脚节点", "SS_CONN_BASE_ENCASED", "base",
                    "GB 50017-2017", "第12.7.5条 / JGJ 99-2015 第8.6节",
                    "钢筋混凝土外包式刚接钢柱脚，校核外包高度、栓钉抗剪及混凝土顶面局压。",
                    true, true, null, ConnectionType.ColumnBaseEncased, "JGJ 99-2015", "GB 50010-2010"),

                Entry("CONN_BASE_SOCKET", "杯口式钢柱脚节点", "节点深化", "柱脚节点", "SS_CONN_BASE_SOCKET", "base",
                    "GB 50017-2017", "第12.7.5条 / GB 50007-2011",
                    "钢柱插入基础杯口二次灌浆刚接柱脚，校核插入深度、杯壁承压与底部定位底板。",
                    true, true, null, ConnectionType.ColumnBaseSocket, "GB 50007-2011"),

                Entry("CONN_BASE_SKEY", "抗剪键柱脚节点", "节点深化", "柱脚节点", "SS_CONN_BASE_SKEY", "base",
                    "GB 50017-2017", "第12.7.4条 / 16G519",
                    "带底板下方型钢/十字板抗剪键的外露式柱脚，专项承担大水平剪力与混凝土侧压。",
                    true, true, null, ConnectionType.ColumnBaseShearKey, "16G519"),

                Entry("CONN_BEAM_EP_SPL", "钢梁端板拼接", "节点深化", "梁柱连接节点", "SS_CONN_BEAM_EP_SPL", "edit",
                    "GB 50017-2017", "第11.4节 / GB 51022-2015",
                    "钢梁高强螺栓外伸端板等强对接拼接节点，校核端板抗弯、螺栓拉剪与翼缘焊缝。",
                    true, true, null, ConnectionType.BeamSpliceEndPlate, "GB 51022-2015"),

                Entry("CONN_CANTILEVER", "悬挑梁刚接", "节点深化", "梁柱连接节点", "SS_CONN_CANTILEVER", "bracket",
                    "GB 50017-2017", "第12.3节 / 16G519",
                    "悬挑钢梁穿柱/外接刚接及拼接节点，校核悬挑根部弯矩、上下翼缘拉压与腹板抗剪。",
                    true, true, null, ConnectionType.BeamCantileverSplice, "16G519"),

                Entry("CONN_BRACE_PIN", "支撑销轴连接", "节点深化", "支撑与斜撑节点", "SS_CONN_BRACE_PIN", "xbrace",
                    "GB 50017-2017", "第11.4节 / 第12.4节",
                    "拉杆/重型支撑双耳板高强销轴铰接节点，校核销轴抗剪抗弯与耳板孔壁承压撕裂。",
                    true, true, null, ConnectionType.BracePinConnection, "JGJ 7-2010"),

                Entry("CONN_BRACE_BRB", "BRB支撑节点", "节点深化", "支撑与斜撑节点", "SS_CONN_BRACE_BRB", "xbrace",
                    "JGJ 99-2015", "第8.4节 / GB 50011-2010(2016年版)",
                    "屈曲约束支撑（BRB）十字/一字耳板节点板连接，按超强系数校核弹性节点板承载。",
                    true, true, null, ConnectionType.BraceBrbConnection, "GB 50011-2010(2016年版)"),

                Entry("CONN_PURLIN_LAP", "檩条搭接节点", "节点深化", "预埋与附属节点", "SS_CONN_PURLIN_LAP", "member",
                    "GB 51022-2015", "第9.1节 / 02SG518-1",
                    "连续 C/Z 型冷弯薄壁檩条支座处套筒/搭接连接及檩托板螺栓详图节点。",
                    true, true, null, ConnectionType.PurlinCzLapConnection, "GB 50018-2002"),

                Entry("CONN_KNEE_BRACE", "隅撑连接节点", "节点深化", "支撑与斜撑节点", "SS_CONN_KNEE_BRACE", "xbrace",
                    "GB 51022-2015", "第8.2.6条 / 02SG518-1",
                    "檩条/墙梁与刚架梁柱翼缘间的角钢隅撑耳板螺栓连接深化节点。",
                    true, true, null, ConnectionType.PurlinKneeBraceConnection, "02SG518-1"),

                Entry("CONN_CRANE_BRAKE", "吊车制动板节点", "节点深化", "预埋与附属节点", "SS_CONN_CRANE_BRAKE", "crane",
                    "GB 50017-2017", "第8.2节 / 05G514",
                    "重级/中级工作制吊车梁上翼缘水平制动钢板与辅桁架连接节点，校核水平刹车力。",
                    true, true, null, ConnectionType.CraneBrakePlateConnection, "05G514"),

                Entry("CONN_CRANE_CLAMP", "轨道压板车挡", "节点深化", "预埋与附属节点", "SS_CONN_CRANE_CLAMP", "crane",
                    "GB 50017-2017", "第8.5节 / 05G525",
                    "吊车轨道弹性复合压板固定与梁端缓冲车挡深化节点，校核撞击水平力与焊缝。",
                    true, true, null, ConnectionType.CraneRailClampStop, "05G525"),

                Entry("CONN_TUBE_YX", "管桁架Y/X相贯", "节点深化", "管桁架与网架节点", "SS_CONN_TUBE_YX", "truss",
                    "GB 50017-2017", "第13.2~13.3节 / JGJ 7-2010",
                    "圆管/方管 Y 型斜交与 X 型平面交叉相贯焊接节点，校核主管壁厚冲剪与径厚比。",
                    true, true, null, ConnectionType.TubularYXJointWelded, "JGJ 7-2010"),

                Entry("CONN_SPHERE_NODE", "网架球节点", "节点深化", "管桁架与网架节点", "SS_CONN_SPHERE_NODE", "space",
                    "JGJ 7-2010", "第5.1~5.2节 / JG/T 10-2009",
                    "空间网架螺栓球与焊接空心球节点，校核球体壁厚受压承载、套筒与高强螺栓拉剪。",
                    true, true, null, ConnectionType.SpaceGridSphereNode, "JG/T 10-2009"),

                Entry("CONN_PIPE_FLANGE", "圆管法兰螺栓", "节点深化", "管桁架与网架节点", "SS_CONN_PIPE_FLANGE", "column",
                    "GB 50017-2017", "第11.4节 / GB 50135-2019",
                    "高耸管塔/格构圆管带加劲肋刚性法兰盘环向高强螺栓对接节点。",
                    true, true, null, ConnectionType.PipeFlangeBolted, "GB 50135-2019"),

                Entry("CONN_STIFFENER", "腹板加劲肋深化", "节点深化", "预埋与附属节点", "SS_CONN_STIFFENER", "edit",
                    "GB 50017-2017", "第6.3节 / 第12.3节",
                    "H型钢梁柱集中力支承加劲肋、横向加劲肋及柱节点域加厚腹板切角详图。",
                    true, true, null, ConnectionType.WebStiffenerRibDetail, "16G519"),

                Entry("CONN_EMBED_ANCHOR", "预埋件锚栓节点", "节点深化", "预埋与附属节点", "SS_CONN_EMBED_ANCHOR", "base",
                    "JGJ 145-2013", "第5~6章 / GB 50010-2010 第9.7节",
                    "混凝土结构预埋钢板与化学/后扩底机械锚栓群锚固节点，校核拉剪破坏与边距。",
                    true, true, null, ConnectionType.EmbeddedAnchorPlate, "GB 50010-2010"),

                Entry("CONN_BOX_THRU_DIA", "箱形柱隔板贯通刚接节点", "节点深化", "梁柱连接节点", "SS_CONN_BOX_THRU_DIA", "edit",
                    "GB 50017-2017", "16G519 / JGJ 99-2015",
                    "箱形柱在梁翼缘标高断开插入贯通水平隔板全熔透焊，腹板高强螺栓剪力板刚接。",
                    true, true, null, ConnectionType.BoxColumnThroughDiaphragm, "16G519"),

                Entry("CONN_BOX_INT_DIA", "箱形柱内隔板(电渣焊)节点", "节点深化", "梁柱连接节点", "SS_CONN_BOX_INT_DIA", "edit",
                    "GB 50017-2017", "16G519 / JGJ 99-2015",
                    "连续箱形柱内部设带电渣焊孔水平内隔板，梁翼缘与柱壁平齐全熔透对接。",
                    true, true, null, ConnectionType.BoxColumnInternalDiaphragmESW, "16G519"),

                Entry("CONN_H_WEAK_AXIS", "H形柱弱轴梁柱刚接节点", "节点深化", "梁柱连接节点", "SS_CONN_H_WEAK_AXIS", "edit",
                    "GB 50017-2017", "第12章 / 16G519",
                    "H柱翼缘间横向加劲肋伸出翼缘外与梁翼缘对接焊，腹板高强螺栓剪力板。",
                    true, true, null, ConnectionType.BeamColumnWeakAxisMoment, "16G519"),

                Entry("CONN_BEAM_HAUNCH", "梁端加腋加强型刚接节点", "节点深化", "梁柱连接节点", "SS_CONN_BEAM_HAUNCH", "edit",
                    "GB 50011-2010", "第8章 / 16G519",
                    "梁端上/下/双侧楔形加腋端板高强螺栓刚接节点，塑性铰外移。",
                    true, true, null, ConnectionType.BeamColumnHaunchedMoment, "16G519"),

                Entry("CONN_WEB_OPENING", "梁腹板开洞补强节点", "节点深化", "预埋与附属节点", "SS_CONN_WEB_OPENING", "edit",
                    "GB 50017-2017", "第6.5节 / 16G519",
                    "钢梁腹板圆形或矩形穿管开洞环形/纵横向加劲肋补强节点，校核开洞限值。",
                    true, true, null, ConnectionType.BeamWebOpeningReinforced, "16G519"),

                Entry("CONN_CFST_RING", "钢管混凝土柱环板/牛腿节点", "节点深化", "梁柱连接节点", "SS_CONN_CFST_RING", "edit",
                    "GB 50017-2017", "第14章 / 16G519",
                    "圆/方钢管混凝土柱外加强环板、内加强环板与穿心牛腿刚接节点。",
                    true, true, null, ConnectionType.CfstColumnRingPlate, "16G519"),

                Entry("CONN_COL_TRANSITION", "柱截面转换拼接节点", "节点深化", "梁柱连接节点", "SS_CONN_COL_TRANSITION", "edit",
                    "GB 50017-2017", "第12.2节 / 16G519",
                    "箱形转H形/十字形及变截面H形柱工厂斜坡过渡与现场螺栓拼接节点。",
                    true, true, null, ConnectionType.ColumnSectionTransitionSplice, "16G519"),

                Entry("CONN_RHS_JOINT", "方矩形管直接相贯焊接节点", "节点深化", "管桁架与网架节点", "SS_CONN_RHS_JOINT", "truss",
                    "GB 50017-2017", "第13.3节",
                    "RHS/SHS方矩形钢管T/Y/K/X型间隙及搭接直接相贯全周坡口焊接节点。",
                    true, true, null, ConnectionType.RhsDirectWeldedJoint, "GB 50017-2017"),

                Entry("CONN_WELDED_SPHERE", "焊接空心球网架节点", "节点深化", "管桁架与网架节点", "SS_CONN_WELDED_SPHERE", "space",
                    "JGJ 7-2010", "第5.3节 / JG/T 11-2009",
                    "带肋及不带肋焊接空心球网架节点，按JGJ 7校核空心球受压/受拉承载力。",
                    true, true, null, ConnectionType.SpaceGridWeldedHollowSphere, "JGJ 7-2010"),

                Entry("CONN_BOLTED_SPHERE", "螺栓球网架节点", "节点深化", "管桁架与网架节点", "SS_CONN_BOLTED_SPHERE", "space",
                    "JGJ 7-2010", "第5.2节 / JG/T 10-2009",
                    "实心螺栓球、六角套筒、锥头/封板、高强螺栓与销钉完整装配节点。",
                    true, true, null, ConnectionType.SpaceGridBoltedSphere, "JGJ 7-2010"),

                Entry("CONN_BEAM_COPE", "主次梁切角与高差支托节点", "节点深化", "预埋与附属节点", "SS_CONN_BEAM_COPE", "edit",
                    "GB 50017-2017", "16G519",
                    "主次梁平顶单/双侧切角圆角过渡及高差支托加劲高强螺栓连接节点。",
                    true, true, null, ConnectionType.BeamToBeamCopeSupport, "16G519"),

                Entry("CONN_ECC_LINK", "偏心支撑耗能梁段节点", "节点深化", "支撑与斜撑节点", "SS_CONN_ECC_LINK", "xbrace",
                    "GB 50011-2010", "16G519 / 23G518-1",
                    "偏心支撑剪切/弯曲型耗能梁段腹板加劲肋与斜撑节点板高强螺栓连接。",
                    true, true, null, ConnectionType.EccentricBraceLinkStiffener, "23G518-1"),

                Entry("CONN_BEARING", "钢支座节点(平板/弧形/球/盆)", "节点深化", "预埋与附属节点", "SS_CONN_BEARING", "base",
                    "GB 50017-2017", "第12.6节 / JTG D64",
                    "平板、弧形、球型及盆式橡胶钢支座，含上下支座板、承压芯体与锚栓。",
                    true, true, null, ConnectionType.SteelBearingPlateSupport, "GB 50017-2017"),

                Entry("CONN_PURLIN_BRACKET", "檩托板与墙梁托板节点", "节点深化", "预埋与附属节点", "SS_CONN_PURLIN_BRACKET", "bracket",
                    "GB 51022-2015", "23G518-1",
                    "门刚屋面檩托板（带/不带加劲肋）与墙梁托板，含安装螺栓孔与斜拉条孔。",
                    true, true, null, ConnectionType.PurlinGirtBracketPlate, "23G518-1"),

                Entry("CMD_TRIM_MEMBER", "节点切平", "节点深化", "节点切平与向导", "SS_TRIM_MEMBER", "edit",
                    "GB 50205-2020", "第7.2节 / 16G519",
                    "按工程构造对相交型钢执行贴面平切、对角斜切、单杆斜切或水平切平。",
                    false, false, null, null, "16G519"),

                Entry("CMD_CORNER_JOINT", "转角圆弧", "节点深化", "节点切平与向导", "SS_CORNER_JOINT", "edit",
                    "GB 50205-2020", "第7.2节",
                    "对两根转角相交直线型钢执行圆弧（默认，R=0 自动）、自动切分（等分/最大弦长/转角步长）或直角过渡连接，支持命令行 [模式(M)/半径(R)/切分(S)] 并与连续绘制共用设置。",
                    false, false, null, null, "16G519"),

                Entry("CMD_CONN_DETAIL", "节点深化", "节点深化", "节点切平与向导", "SS_CONN_DETAIL", "drawing",
                    "GB 50017-2017", "第11~13章 / 16G519",
                    "先拾取主次构件自动识别截面与方向，确认构造参数后生成整体三维节点（支持整体选中与修改）。",
                    false, false, null, null, "16G519", "GB 51022-2015"),

                Entry("CMD_CONN_EDIT", "修改节点", "节点深化", "节点联动维护", "SS_CONN_EDIT", "edit",
                    "GB 50017-2017", "第11~13章",
                    "点选图面中已放置的节点任意钢板或螺栓，整体修改构造参数并原位重建三维节点。",
                    false, false, null, null, "16G519"),

                Entry("CMD_CONN_REPORT", "节点报告", "节点深化", "节点联动维护", "SS_CONN_REPORT", "bom",
                    "GB 50017-2017", "第11~13章 / GB 51022-2015",
                    "放置完成后框选图面节点（或全图汇总），自选路径导出 HTML 报告或在图面插入验算汇总表。",
                    true, false, null, null, "GB/T 50105-2010"),

                Entry("CMD_CONN_DXF", "节点出图", "节点深化", "节点联动维护", "SS_CONN_DXF", "drawing",
                    "GB/T 50105-2010", "第3~5章 / 16G519",
                    "放置完成后框选图面节点，支持在当前图纸插图或自选路径输出原生 DWG 详图（含验算汇总表）。",
                    false, true, null, null, "16G519"),

                Entry("CMD_CONN_SYNC", "联动刷新", "节点深化", "节点联动维护", "SS_CONN_SYNC", "regen",
                    "GB 50017-2017", "第11~13章 / GB/T 50105-2010",
                    "监测当前会话已跟踪节点的主次构件变化并一键联动刷新待更新节点，与同规格钢板归并顺号共用同一窗口与会话状态。",
                    true, true, null, null, "GB/T 50105-2010"),

                Entry("CMD_CONN_RENUMBER", "节点编号", "节点深化", "节点联动维护", "SS_CONN_RENUMBER", "renumber",
                    "GB/T 50105-2010", "第3.2节 / 第4章",
                    "在联动与归并编号窗口的「同规格钢板归并顺号」页签中，按几何特征归并同类节点钢板并统一生成 JD-XX / PL-XX 编号。",
                    false, false, null, null, "GB/T 50001-2017"),

                Entry("CMD_ADDBASE", "快速柱脚", "节点深化", "节点联动维护", "SS_ADDBASE", "base",
                    "GB 50017-2017", "第12.7节 / 16G519",
                    "为图面选中的型钢立柱快速添加或修改三维外露式柱脚底板、靴梁加劲肋与锚栓。",
                    false, true, null, null, "16G519"),

                // ==================== 十、模型管理命令（8 项） ====================
                Entry("CMD_MANAGER", "模型管理", "模型管理", "核心管理", "SS_MANAGER", "manager",
                    "GB/T 50105-2010", "第3章 / 全模型索引",
                    "集中检索、定位、编辑、批量修改截面材质、编组与删除全图全部参数化钢结构构件。",
                    false, false, null, null, "GB 50205-2020"),

                Entry("CMD_CALC_CENTER", "工程计算中心", "工程计算", "计算与复核", "SS_CALC_CENTER", "bom",
                    "GB 50017-2017", "第6~7章 / 全构件统一验算",
                    "统一计算入口：全部构件 / 选择构件输出纯 HTML 计算书与汇总报告（不含图纸，不与详图重复），节点计算输出汇总 HTML；施工详图请统一使用「构件详图」(SS_DRAWING) 或「节点出图」。",
                    true, true, null, null, "GB 50205-2020", "16G519"),

                Entry("CMD_SECTIONS", "截面管理", "模型管理", "核心管理", "SS_SECTIONS", "section",
                    "GB/T 11263-2017", "表1~表4 / GB/T 706-2016 / GB/T 6728-2017",
                    "统一浏览与维护国标型钢截面库、高强/普通螺栓库与钢材材质库（含密度、弹性模量与许用应力）。",
                    false, false, null, null, "GB/T 706-2016", "GB/T 6728-2017"),

                Entry("CMD_TEMPLATES", "模板管理", "模型管理", "模板与编辑", "SS_TEMPLATES", "templ",
                    "GB/T 50001-2017", "第3章 / 单构件模板复用",
                    "管理单构件参数化标准模板库（分类树检索、名称备注编辑、删除与 JSON 导入导出）；自由组合体请前往「组合库」。",
                    false, false, null, null, "GB 50205-2020"),

                Entry("CMD_ASSEMBLY_LIBRARY", "组合库", "模型管理", "模板与编辑", "SS_ASSEMBLY_LIBRARY", "templ",
                    "GB/T 50001-2017", "第3章 / 组合体复用",
                    "独立管理自由组合体库，展示成员数、外形尺寸（长×宽×高）、主截面与材质，支持点选放置、重命名、删除、导入导出与刷新。",
                    false, false, null, null, "GB 50205-2020"),

                Entry("CMD_SAVETEMPLATE", "存为模板", "模型管理", "模板与编辑", "SS_SAVETEMPLATE", "tplsave",
                    "GB/T 50001-2017", "第3章 / 标准化复用",
                    "选中单构件打开模板保存窗口；选中已编组组合体时直接整组存入「组合库」（SS_ASSEMBLY_LIBRARY）。",
                    false, false, null, null),

                Entry("CMD_EDIT", "编辑参数", "模型管理", "模板与编辑", "SS_EDIT", "edit",
                    "GB 50017-2017", "全构件参数驱动",
                    "点选图面构件打开参数编辑对话框，实时修改几何尺寸、截面型号、材质与位号。",
                    false, false, null, null),

                Entry("CMD_RENUMBER", "位号顺号", "模型管理", "模板与编辑", "SS_RENUMBER", "renumber",
                    "GB/T 50105-2010", "第3.2节 / 构件代号规则",
                    "按构件类型或空间坐标顺序批量统一前缀与递增位号，保障图面与材料表编号一致。",
                    false, false, null, null),

                Entry("CMD_BATCH_SECTION", "批量改截面", "模型管理", "模板与编辑", "SS_BATCH_SECTION", "section",
                    "GB/T 11263-2017", "第3章 / 批量属性驱动",
                    "框选多个参数化构件，一键批量替换主柱/主梁/斜撑截面并自动重建三维实体与同步联动。",
                    false, false, null, null, "GB 50017-2017"),

                Entry("CMD_BATCH_MATERIAL", "批量改材质", "模型管理", "模板与编辑", "SS_BATCH_MATERIAL", "edit",
                    "GB/T 1591-2018", "表1 / 钢材牌号",
                    "框选多个参数化构件，批量修改钢材材质（如 Q235B/Q355B/Q390B）并同步回写 XData。",
                    false, false, null, null, "GB 50017-2017"),

                Entry("CMD_MATCH", "参数刷", "模型管理", "模板与编辑", "SS_MATCH", "edit",
                    "GB/T 50105-2010", "第3章 / 属性一致性",
                    "拾取源构件，将截面型号、钢材牌号、图层或对齐属性批量刷入目标构件。",
                    false, false, null, null),

                Entry("CMD_SETTINGS", "图层样式", "模型管理", "模板与编辑", "SS_SETTINGS", "settings",
                    "GB/T 50001-2017", "第4~8章 / 图层线宽字高",
                    "统一配置三维建模与施工详图的图层名、颜色、文字样式与标注样式（支持读取当前图已有样式下拉选用）。",
                    false, false, null, null, "GB/T 50105-2010"),

                // ==================== 十一、建模辅助命令（6 项） ====================
                Entry("CMD_GROUP", "组合编组", "建模辅助", "编组与定位", "SS_GROUP", "zoneeq",
                    "GB/T 50105-2010", "第4章 / 组合件出图",
                    "将自由搭建的立柱、横梁、斜撑与平台编为结构组合体，便于整体移动、统计与出详图。",
                    false, false, null, null),

                Entry("CMD_ALIGN", "三维对齐", "建模辅助", "编组与定位", "SS_ALIGN", "align",
                    "GB 50205-2020", "第10章 / 安装定位基准",
                    "将多个选中构件按 X/Y/Z 轴外皮、顶底面或形心轴线执行一键精确三维对齐。",
                    false, false, null, null),

                Entry("CMD_ARRAY", "阵列复制", "建模辅助", "编组与定位", "SS_ARRAY", "array",
                    "GB/T 50105-2010", "第3.2节 / 柱网阵列",
                    "按定距或离散柱距批量三维阵列复制构件与组合体，自动递增位号并保持编组。",
                    false, false, null, null),

                Entry("CMD_UNGROUP", "解散编组", "建模辅助", "辅助操作", "SS_UNGROUP", "drop",
                    "GB/T 50105-2010", "第4章 / 组合件管理",
                    "解散已有组合体或将选中构件移出组合体，恢复独立单构件编辑状态。",
                    false, false, null, null),

                Entry("CMD_EXPLODE_ZONE", "拆为单件", "建模辅助", "辅助操作", "SS_EXPLODE_ZONE", "drop",
                    "GB/T 50105-2010", "第4章 / 组合分解",
                    "将区域组合/复合结构拆为多个独立参数化构件，或将扩展三维参数化组件不可逆解除绑定为独立实体（保留几何与图层）。",
                    false, false, null, null),

                Entry("CMD_REPEAT_LAST", "重复上次构件", "建模辅助", "辅助操作", "SS_REPEAT_LAST", "add",
                    "GB/T 50105-2010", "第4章 / 连续建模",
                    "零弹窗沿用上次放置的构件类型与该类型记忆参数，直接进入连续放置模式（支持 U 撤销、S 改参、R 旋转、M 镜像、ESC 退出）。",
                    false, false, null, null),

                Entry("CMD_DROPZ0", "标高归零", "建模辅助", "辅助操作", "SS_DROPZ0", "drop",
                    "GB/T 50001-2017", "第10.8节 / 标高基准",
                    "一键将选中构件底部包络面对齐至绝对标高 Z=0.000，消除建模高程漂移。",
                    false, false, null, null),

                Entry("CMD_GRID", "结构轴网", "建模辅助", "结构轴网", "SS_GRID", "grid",
                    "GB/T 50001-2017", "第5章 / 轴网、轴号与标高",
                    "打开结构轴网窗口，在同一个界面切换二维/三维轴网，自动记住上次选择；支持自定义轴距、数字或字母轴号、坡度与三维楼层标高。",
                    false, false, null, null),

                Entry("CMD_GRID_2D", "二维轴网", "建模辅助", "结构轴网", "SS_GRID2D", "grid",
                    "GB/T 50001-2017", "第5章 / 轴网与轴号",
                    "按可自定义的 X/Y 轴距与数字或字母轴号生成二维结构轴网，支持沿 X/Y 向坡度与轴号气泡。",
                    false, false, null, null),

                Entry("CMD_GRID_3D", "三维轴网", "建模辅助", "结构轴网", "SS_GRID3D", "grid",
                    "GB/T 50001-2017", "第5章 / 标高与竖向轴线",
                    "生成带楼层标高与贯通竖向轴线的三维结构轴网，轴线可带坡度，轴号数字或字母可自行指定。",
                    false, false, null, null),

                Entry("CMD_GRID_COLUMNS", "轴网生柱", "轴网与建模", "结构轴网", "SS_GRID_COLUMNS", "column",
                    "GB 50017-2017", "第7.1~7.4节 / GB/T 50001-2017 第5章",
                    "按选定结构轴网交点与楼层标高批量生成参数化型钢立柱，并自动建立轴网联动关系。",
                    false, true, null, null, "GB/T 50001-2017", "GB/T 11263-2017"),

                Entry("CMD_GRID_BEAMS", "轴网生梁", "轴网与建模", "结构轴网", "SS_GRID_BEAMS", "member",
                    "GB 50017-2017", "第6.1~6.2节 / GB/T 50001-2017 第5章",
                    "沿结构轴网轴线段与楼层标高批量生成主次钢梁，支持 X/Y 双向梁截面独立配置与轴网联动。",
                    false, true, null, null, "GB/T 50001-2017", "GB/T 11263-2017"),

                Entry("CMD_GRID_PLATFORM", "柱生平台板", "轴网与建模", "结构轴网", "SS_GRID_PLATFORM", "plate",
                    "GB 50017-2017", "第6章 / GB/T 709-2019 / GB/T 50001-2017 第5章",
                    "依据轴网柱网或选定立柱包络区域自动生成楼层平台钢板（支持普通/花纹钢板）并关联轴网标高。",
                    false, true, null, null, "GB/T 50001-2017", "GB/T 709-2019"),

                Entry("CMD_GRID_BRACES", "轴网布撑", "轴网与建模", "结构轴网", "SS_GRID_BRACES", "xbrace",
                    "GB 50017-2017", "第7.4节 / 19G518 / GB/T 50001-2017 第5章",
                    "在轴网立面柱间批量布置交叉撑、人字撑或单斜撑，自动适配轴距与层高并保持轴网联动。",
                    false, true, null, null, "GB/T 50001-2017", "19G518"),

                Entry("CMD_GRID_SYNC", "轴网刷新", "轴网与建模", "结构轴网", "SS_GRID_SYNC", "regen",
                    "GB/T 50001-2017", "第5章 / GB 50017-2017 轴网联动",
                    "当轴网轴距、楼层标高或坡度调整后，一键同步刷新所有绑定至该轴网的柱、梁、平台板与斜撑。",
                    false, false, null, null, "GB 50017-2017"),

                Entry("CMD_GRID_DETACH", "脱离轴网", "轴网与建模", "结构轴网", "SS_GRID_DETACH", "drop",
                    "GB/T 50001-2017", "第5章 / GB 50017-2017 构件解耦",
                    "解除选中构件与结构轴网的联动绑定关系，保留现有三维几何与参数并转为独立编辑状态。",
                    false, false, null, null, "GB 50017-2017"),

                // ==================== 十二、算量出图报告命令（5 项） ====================
                Entry("CMD_DRAWING", "构件详图", "算量出图报告", "出图与统计", "SS_DRAWING", "drawing",
                    "GB/T 50105-2010", "第4~5章 / GB/T 50001-2017",
                    "点选单个构件或组合体自动消隐投影并生成带尺寸标注与零件表的 A1~A4 施工详图。",
                    false, true, null, null, "GB/T 50001-2017"),

                Entry("CMD_BATCHDRAW", "批量出图", "算量出图报告", "出图与统计", "SS_BATCHDRAW", "drawing",
                    "GB/T 50105-2010", "第4~5章 / 相同构件归并",
                    "框选多个构件或组合体批量生成施工详图，自动归并同规格构件并统计件数。",
                    false, true, null, null, "GB/T 50001-2017"),

                Entry("CMD_SECTION_DRAW", "切面出图", "算量出图报告", "出图与统计", "SS_SECTION_DRAW", "drawing",
                    "GB/T 50105-2010", "第4~5章 / 标准正交剖切",
                    "支持 XOY 水平剖、YOZ 法向 X、XOZ 法向 Y 标准正交剖切面与正反向/偏移设置，生成命名块 SS_SECTION_MARK 与完整标注的 A3 剖面图（保留 L 两点模式）。",
                    false, false, null, null, "GB/T 50001-2017"),

                Entry("CMD_SECTION_DRAW_LINE", "两点剖切出图", "算量出图报告", "出图与统计", "SS_SECTION_DRAW_LINE", "drawing",
                    "GB/T 50105-2010", "第4~5章 / 自由两点剖切线",
                    "保留旧版两点自由剖切线模式，指定起终点对三维实体执行截面剖切并生成带 SS_SECTION_MARK 块的二维剖面图。",
                    false, false, null, null, "GB/T 50001-2017"),

                Entry("CMD_SUPPORT_TO_2D", "支吊架转平面", "参数化构件", "管道支吊架", "SS_SUPPORT_TO_2D", "drawing",
                    "HG/T 21629-2021", "管架平面布置图表达",
                    "选中已布置的三维管道支吊架，在原位生成俯视二维线/圆弧/尺寸标注，可选保留或删除三维对象并保持 XData 关联。",
                    false, false, null, null, "GB/T 50105-2010"),

                Entry("CMD_BOM", "完整材料统计", "算量出图报告", "出图与统计", "SS_BOM", "bom",
                    "GB 50205-2020", "附录A / GB/T 11263-2017 理论重量",
                    "打开完整材料统计窗口，支持全图、预选或框选构件，汇总型钢、钢板与螺栓重量，执行定尺下料套裁并导出 Excel。",
                    true, false, null, null, "GB/T 11263-2017"),

                Entry("CMD_DWGMERGE", "合并图纸", "算量出图报告", "出图与统计", "SS_DWGMERGE", "merge",
                    "GB/T 50001-2017", "第3章 / 图集汇编",
                    "将多张独立导出的 DWG/DXF 施工详图按行列网格自动拼合至单张总图文件。",
                    false, true, null, null),

                Entry("CMD_BATCH_TAKEOFF", "快速算量", "算量出图报告", "出图与统计", "SS_BATCH_TAKEOFF", "bom",
                    "GB 50205-2020", "附录A / 批量工程量汇总",
                    "支持框选指定构件或直接回车统计全图，快速输出总重、按截面分类汇总及图面 BOM 表。",
                    true, false, null, null, "GB/T 11263-2017"),

                Entry("CMD_DSTV_EXPORT", "DSTV数控导出", "算量出图报告", "出图与统计", "SS_DSTV_EXPORT", "bom",
                    "DSTV-NC / GB 50205-2020", "数控下料接口 (.nc1)",
                    "导出选中参数化型钢/钢板构件的 DSTV (.nc1) 数控加工下料文件及管相贯线展开曲线。",
                    true, false, null, null, "GB 50205-2020"),

                Entry("CMD_DRAWCFG", "出图配置", "算量出图报告", "出图配置", "SS_DRAWCFG", "settings",
                    "GB/T 50001-2017", "第3~8章 / 图幅比例图框",
                    "配置详图图幅（A1~A4）、视图比例、消隐精度、标题栏模板及材料表列项。",
                    false, false, null, null, "GB/T 50105-2010"),

                // ==================== 2.4.0 行业专项补缺（10 类参数化构件 + 5 类深化节点） ====================
                Entry("STRUCT_DIRECT_AIR_COOLING_PLATFORM", "直接空冷岛ACC A型钢平台", "参数化构件", "电力冶金与新能源", "SS_ACC_PLATFORM", "gantry",
                    "DL/T 5094-2012", "第6.4节 / 直接空冷岛A型架钢平台",
                    "火电厂直接空冷岛（ACC）阵列式A型斜柱钢平台，集成支柱、A型风机桥架、斜撑及挡风墙立柱横梁。",
                    true, true, ParametricStructureType.DirectAirCoolingPlatform, null, "GB 50017-2017")
                    .WithBound("HeightMm", 12000.0, 55000.0, "mm", "DL/T 5094-2012 空冷平台标高常用范围")
                    .WithBound("SpanMm", 12000.0, 60000.0, "mm", "DL/T 5094-2012 空冷岛单元阵列纵跨构造范围"),

                Entry("STRUCT_COAL_BUNKER_STEEL_HOPPER", "火电厂原煤斗(上方下圆钢煤斗)", "参数化构件", "电力冶金与新能源", "SS_COAL_BUNKER", "silo",
                    "DL/T 5047-2018", "第5.3节 / DL/T 5094 上方下圆钢煤斗",
                    "火电厂锅炉原煤仓上方下圆过渡钢煤斗，包含方形上口、锥形圆下口、环向/竖向加劲肋及支承牛腿。",
                    true, true, ParametricStructureType.CoalBunkerSteelHopper, null, "DL/T 5094-2012", "GB 50017-2017")
                    .WithBound("WallThicknessMm", 10.0, 32.0, "mm", "DL/T 5047-2018 钢煤斗耐磨斗壁厚度构造要求")
                    .WithBound("HeightMm", 4000.0, 18000.0, "mm", "DL/T 5047-2018 上方下圆原煤斗全高常用范围"),

                Entry("STRUCT_LOADING_RACK_PLATFORM", "汽车/火车鹤管装卸栈台", "参数化构件", "化工与储运设备", "SS_LOADING_RACK", "platform",
                    "SH/T 3007-2014", "第6.3节 / GB 4053 装卸栈台与防坠落架",
                    "石油化工汽车/火车装卸车栈台钢结构，集成多鹤位排架、防雨棚悬挑钢架、活动折梯及防坠落龙门滑轨架。",
                    true, true, ParametricStructureType.LoadingRackPlatform, null, "GB 4053.3-2009", "GB 50017-2017")
                    .WithBound("HeightMm", 4500.0, 12000.0, "mm", "SH/T 3007-2014 装卸栈台防雨棚及立柱总高范围")
                    .WithBound("WidthMm", 1800.0, 6500.0, "mm", "SH/T 3007-2014 / GB 4053 鹤管装卸操作平台宽度范围"),

                Entry("STRUCT_BLAST_FURNACE_STEEL_FRAME", "高炉炉体框架与热风炉平台", "参数化构件", "电力冶金与新能源", "SS_BLAST_FURNACE", "tower",
                    "GB 50017-2017", "第8章 / 《冶金工业钢结构设计手册》高炉框架",
                    "冶金高炉四柱/八柱炉体框架结构，集成多层环形检修平台、炉顶吊梁、下降管支架及热风炉联接平台。",
                    true, true, ParametricStructureType.BlastFurnaceSteelFrame, null, "GB 50605-2010")
                    .WithBound("HeightMm", 25000.0, 95000.0, "mm", "GB 50017 / 冶金工业钢结构设计手册 高炉炉体框架总高工程范围")
                    .WithBound("SpanMm", 10000.0, 26000.0, "mm", "高炉四柱/八柱炉体框架柱距范围"),

                Entry("STRUCT_ESP_SCR_REACTOR_FRAME", "除尘器/脱硫脱硝反应器钢架", "参数化构件", "电力冶金与新能源", "SS_ESP_SCR_FRAME", "gantry",
                    "DL/T 5094-2012", "第7.2节 / GB 50017 环保反应器钢支架",
                    "电除尘器（ESP）及脱硫脱硝（SCR）反应器钢架，集成灰斗支承梁、壳体立柱、外部加劲肋、催化剂层梁及检修吊梁。",
                    true, true, ParametricStructureType.EspScrReactorSteelFrame, null, "GB 50017-2017")
                    .WithBound("HeightMm", 12000.0, 50000.0, "mm", "DL/T 5094-2012 SCR/ESP 反应器钢架总高范围")
                    .WithBound("SpanMm", 8000.0, 36000.0, "mm", "DL/T 5094-2012 反应器钢架跨度构造范围"),

                Entry("STRUCT_CABLE_STAYED_BRIDGE_PYLON", "斜拉桥钢索塔与钢锚箱", "参数化构件", "钢桥工程", "SS_CABLE_PYLON", "truss",
                    "JTG D64-2015", "第8.3节 / 斜拉桥钢索塔与锚固区",
                    "斜拉桥A型/H型/钻石型钢索塔结构，集成倾斜箱形塔柱、多道横梁、上部锚固区钢锚箱及斜拉索锚管。",
                    true, true, ParametricStructureType.CableStayedBridgePylonAnchor, null, "JTG/T 3365-01-2020")
                    .WithBound("HeightMm", 35000.0, 260000.0, "mm", "JTG D64-2015 斜拉桥钢索塔高度工程范围")
                    .WithBound("WidthMm", 12000.0, 48000.0, "mm", "JTG D64-2015 钢索塔横向桥面跨宽构造范围"),

                Entry("STRUCT_HIGHWAY_SIGN_GANTRY", "高速跨线门架(ETC/情报板)", "参数化构件", "钢桥工程", "SS_ETC_GANTRY", "gantry",
                    "JTG D60-2015", "第3.6节 / JT/T 交通标志与ETC门架",
                    "高速公路跨线ETC/情报板钢结构门架，包含双管/单管立柱、空间桁架横梁、检修爬梯及标志牌面板。",
                    true, true, ParametricStructureType.HighwaySignGantry, null, "GB 5768.2-2022", "GB 50017-2017")
                    .WithBound("HeightMm", 5500.0, 12000.0, "mm", "JTG D60-2015 高速公路跨线门架净空高度 ≥ 5500mm")
                    .WithBound("SpanMm", 8000.0, 36000.0, "mm", "JT/T 交通标志与ETC门架常用净跨范围"),

                Entry("STRUCT_REBAR_TRUSS_DECK_UNIT", "钢筋桁架楼承板单元", "参数化构件", "厂房框架与屋盖", "SS_REBAR_DECK", "platform",
                    "22G522-1", "第1~3节 / GB/T 12755 钢筋桁架楼承板",
                    "装配式组合楼板用钢筋桁架楼承板单元，包含镀锌底板、上弦/下弦钢筋、连续三角腹杆及端部支座钢筋。",
                    true, true, ParametricStructureType.RebarTrussDeckUnit, null, "GB/T 12755-2008", "JGJ 138-2016")
                    .WithBound("HeightMm", 70.0, 260.0, "mm", "22G522-1 钢筋桁架高度标准系列（70~260mm）")
                    .WithBound("WallThicknessMm", 0.5, 1.2, "mm", "22G522-1 镀锌底板厚度构造要求（0.5~1.2mm）"),

                Entry("STRUCT_RIDGE_VENTILATOR_FRAME", "屋脊/顺坡自然通风气楼骨架", "参数化构件", "厂房框架与屋盖", "SS_RIDGE_VENT", "portal",
                    "18J621-3", "第2~5章 / 05J621-3 屋顶自然通风器",
                    "工业厂房屋脊/顺坡自然通风气楼钢骨架，集成喉口骨架、圆弧外护板支托、防雨板支架及泛水排水槽。",
                    true, true, ParametricStructureType.RidgeVentilatorFrame, null, "05J621-3", "GB 51022-2015")
                    .WithBound("WidthMm", 1500.0, 9000.0, "mm", "18J621-3 / 05J621-3 自然通风气楼喉口宽度系列")
                    .WithBound("HeightMm", 1200.0, 6000.0, "mm", "18J621-3 气楼骨架高度系列"),

                Entry("STRUCT_FLEXIBLE_CABLE_PV_SUPPORT", "柔性索光伏支架", "参数化构件", "电力冶金与新能源", "SS_FLEX_PV", "gantry",
                    "NB/T 10115-2018", "第5~7章 / 大跨度预应力柔性光伏支架",
                    "大跨度预应力钢绞线柔性光伏支架，集成两端刚性门架柱、斜拉风缆地锚、承重索/稳定索、抗风索及光伏组件排布。",
                    true, true, ParametricStructureType.FlexibleCablePvSupport, null, "GB 50797-2012", "GB 50017-2017")
                    .WithBound("SpanMm", 12000.0, 60000.0, "mm", "NB/T 10115-2018 柔性索光伏支架单跨跨度范围")
                    .WithBound("HeightMm", 2000.0, 12000.0, "mm", "NB/T 10115-2018 柔性光伏支架端柱净高构造范围"),

                Entry("CONN_CAST_STEEL_MULTI_LEG_JOINT", "铸钢多肢汇交节点", "节点深化设计", "管桁架与网架节点", "SS_CONN_CAST_HUB", "truss",
                    "JGJ 7-2010", "第5.5节 / 《钢结构连接节点设计手册》铸钢节点",
                    "大跨空间结构多肢（2~8肢）铸钢汇交节点，含渐变汇交本体、等壁厚焊接坡口段及过渡环板，执行肢数/壁厚/过渡半径构造复核。",
                    true, true, null, ConnectionType.CastSteelMultiLegJoint, "GB 50017-2017", "CECS 235:2008")
                    .WithBound("CastLegCount", 2.0, 8.0, "肢", "JGJ 7-2010 铸钢多肢汇交节点有效汇交肢数（2~8肢）")
                    .WithBound("CastTransitionRadius", 40.0, 300.0, "mm", "CECS 235:2008 铸钢分支过渡倒角半径构造范围"),

                Entry("CONN_VISCOUS_DAMPER_DOUBLE_EAR", "粘滞阻尼器双耳板销轴连接节点", "节点深化设计", "支撑与斜撑节点", "SS_CONN_DAMPER_EAR", "xbrace",
                    "JGJ 297-2013", "第6.4节 / GB 50017-2017 第12.5节销轴耳板",
                    "消能减震粘滞阻尼器双耳板销轴节点，含上下双耳板、孔周贴焊补强环板、销轴挡板、阻尼器叉耳与高强螺栓组。",
                    true, true, null, ConnectionType.ViscousDamperDoubleEarPlate, "GB 50017-2017")
                    .WithBound("DamperPinClearance", 0.5, 1.0, "mm", "GB 50017-2017 第12.5节 销轴与耳板销孔间隙 0.5~1.0mm")
                    .WithBound("DamperEarEndDistRatio", 1.35, 3.0, "d0", "GB 50017-2017 第12.5节 销孔端距 a ≥ 1.35d0"),

                Entry("CONN_TUBULAR_KK_JOINT_WELDED", "圆管空间KK型多平面相贯焊接节点", "节点深化设计", "管桁架与网架节点", "SS_CONN_TUBE_KK", "truss",
                    "GB 50017-2017", "第13.2节 / 空间KK型多平面圆管相贯节点",
                    "空间管桁架多平面KK型相贯焊接节点，含主管、双平面4根马鞍形切口支管、相贯焊缝环及环向加劲环板。",
                    true, true, null, ConnectionType.TubularKKJointWelded, "JGJ 7-2010")
                    .WithBound("KkTransverseGap", 20.0, 200.0, "mm", "GB 50017-2017 第13.2节 两平面支管横向净距 ≥ 20mm")
                    .WithBound("KkOutOfPlaneAngleDeg", 45.0, 120.0, "deg", "GB 50017-2017 第13.2节 多平面支管面间夹角 φ 范围"),

                Entry("CONN_ORTHOTROPIC_URIB_CUTOUT", "钢桥正交异性桥面板U肋过横隔板切口节点", "节点深化设计", "预埋与附属节点", "SS_CONN_URIB_CUTOUT", "bracket",
                    "JTG D64-2015", "第7.2节 / TB 10091-2017 正交异性板U肋切口",
                    "钢箱梁正交异性桥面板闭口U肋穿越横隔板弧形切口（苹果形/钥匙孔形）节点，含桥面板、U肋、横隔板及抗疲劳弧形切口复核。",
                    true, true, null, ConnectionType.OrthotropicDeckURibDiaphragmCutout, "TB 10091-2017")
                    .WithBound("URibCutoutRadius", 25.0, 35.0, "mm", "JTG D64-2015 第7章 U肋过横隔板弧形切口半径 R = 25~35mm")
                    .WithBound("URibDeckThickness", 12.0, 24.0, "mm", "JTG D64-2015 正交异性钢桥面板顶板厚度要求"),

                Entry("CONN_XBRACE_CROSSING_GUSSET", "X形交叉支撑中心过板节点", "节点深化设计", "支撑与斜撑节点", "SS_CONN_XBRACE_CROSS", "xbrace",
                    "GB 50017-2017", "第11.4节 / 16G519 X形交叉支撑中心节点",
                    "X形交叉支撑中心错层双过板螺栓连接节点，含两根交叉斜撑、上下错层交叉节点板、中心高强螺栓组及填板加劲肋。",
                    true, true, null, ConnectionType.XBraceCrossingGussetNode, "16G519")
                    .WithBound("XBraceCrossingClearance", 10.0, 80.0, "mm", "16G519 上下交叉过板净距构造控制（≥10mm）")
                    .WithBound("XBraceCrossingAngleDeg", 30.0, 90.0, "deg", "GB 50017-2017 X形交叉支撑夹角构造范围"),

                // ==================== 十三、构件库与分类入口命令 ====================
                Entry("CMD_PARAM_CATALOG", "构件库", "参数化构件", "构件库", "SS_PARAM_CATALOG", "catalog",
                    "GB 50017-2017", "122 类构件树形分类图库",
                    "打开树形分类构件库：支持行业分类筛选、常用收藏、真实三维预览与搜索，选定后进入参数建模。",
                    false, false, null, null),

                Entry("CMD_CAT_STEEL", "型钢绘制", "参数化构件", "行业入口", "SS_CAT_STEEL", "member",
                    "GB/T 11263-2017", "热轧H型钢/槽钢/角钢/圆管",
                    "打开参数化构件库并定位至【型钢绘制】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_FRAME", "厂房框架与屋盖", "参数化构件", "行业入口", "SS_CAT_FRAME", "portal",
                    "GB 51022-2015", "门式刚架/多层框架/桁架",
                    "打开参数化构件库并定位至【厂房框架与屋盖】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_PLATFORM", "平台梯道与栏杆", "参数化构件", "行业入口", "SS_CAT_PLATFORM", "platform",
                    "GB 4053-2009", "工业平台/直梯/螺旋梯/护笼梯",
                    "打开参数化构件库并定位至【平台梯道与栏杆】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_PIPE", "管道支吊架", "参数化构件", "行业入口", "SS_CAT_PIPE", "ps_portal",
                    "HG/T 21629-2021", "18 类标准管架与弹簧吊架",
                    "打开参数化构件库并定位至【管道支吊架】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_CHEM", "化工与储运设备", "参数化构件", "行业入口", "SS_CAT_CHEM", "tower",
                    "HG/T 20582-2020", "塔器圆形平台/裙座/罐顶栏杆",
                    "打开参数化构件库并定位至【化工与储运设备】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_POWER", "电力冶金与新能源", "参数化构件", "行业入口", "SS_CAT_POWER", "gantry",
                    "DL/T 5218-2012", "变电构架/吊车梁/交叉支撑/电缆沟",
                    "打开参数化构件库并定位至【电力冶金与新能源】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_SPECIAL", "空间结构与特种构件", "参数化构件", "行业入口", "SS_CAT_SPECIAL", "space",
                    "JGJ 7-2010", "网架/箱形梁/格构柱/烟囱/料仓",
                    "打开参数化构件库并定位至【空间结构与特种构件】分类。",
                    false, false, null, null),

                Entry("CMD_CAT_ZONE", "区域组合体", "参数化构件", "行业入口", "SS_CAT_ZONE", "zoneplat",
                    "GB 50017-2017", "成套平台/管廊/厂房/栈桥/雨棚",
                    "打开参数化构件库并定位至【区域组合体】分类。",
                    false, false, null, null),

                Entry("CMD_HELP", "用户帮助", "用户帮助", "用户帮助", "SS_HELP", "help",
                    "GB/T 50001-2017", "软件操作与制图工作流",
                    "打开随包发布的离线用户手册（单文件 HTML），支持左侧目录、全部构件与节点图库检索及命令速查。",
                    false, false, null, null),

                Entry("CMD_DSL_APPLY", "执行 DSL", "用户帮助", "AI 建模 DSL", "SS_DSL_APPLY", "settings",
                    "GB 50017-2017 / SteelStructureDSL v1.0", "AI 建模 DSL 事务执行与规范门禁",
                    "选择 SteelStructureDSL JSON 文件，依次执行解析、工程规范门禁校验与原子事务三维建模（含 NOD/SS_DSL_TRACE_V1 溯源）。",
                    false, false, null, null),

                Entry("CMD_DSL_DRYRUN", "预检 DSL", "用户帮助", "AI 建模 DSL", "SS_DSL_DRYRUN", "bom",
                    "GB 50017-2017 / SteelStructureDSL v1.0", "AI 建模 DSL 无头 Dry-Run 预检",
                    "仅执行 DSL 语法解析、型钢/螺栓目录校验与国标工程规范门禁复核，不修改当前 DWG 图形。",
                    false, false, null, null),

                Entry("CMD_DSL_EXPORT_CAP", "导出能力清单", "用户帮助", "AI 建模 DSL", "SS_DSL_EXPORT_CAP", "dxf",
                    "GB 50017-2017 / SteelStructureDSL v1.0", "AI 建模 DSL 能力清单与 Schema 导出",
                    "将全量构件/节点能力索引、型钢库、螺栓库及 JSON Schema 导出至指定目录供 AI 模型调用。",
                    false, false, null, null),

                Entry("CMD_DSL_EXPORT_SELECTION", "选区导出 DSL", "用户帮助", "AI 建模 DSL", "SS_DSL_EXPORT_SELECTION", "tplsave",
                    "GB 50017-2017 / SteelStructureDSL v1.0", "CAD 选区反向导出 SteelStructureDSL v1.0 JSON",
                    "读取选中轴网、参数化构件与深化节点的既有 XData（零修改图元），导出为标准 DSL JSON 并自动运行 Round-Trip 一致性校验。",
                    false, false, null, null),

                Entry("CMD_RESETSETTINGS", "重置设置", "用户帮助", "帮助支持", "SS_RESETSETTINGS", "regen",
                    "GB/T 50001-2017", "默认制图环境恢复",
                    "清除本地界面布局记忆与自定义配置，恢复符合国标默认值的图层与出图设置。",
                    false, false, null, null),

                Entry("CMD_ABOUT", "关于", "用户帮助", "帮助支持", "SS_ABOUT", "about",
                    "GB 50017-2017", "版本与规范体系声明",
                    "查看插件版本号、所支持的 AutoCAD/ZWCAD 平台、规范标准体系及开源许可证信息。",
                    false, false, null, null)
            };
        }
    }
}
