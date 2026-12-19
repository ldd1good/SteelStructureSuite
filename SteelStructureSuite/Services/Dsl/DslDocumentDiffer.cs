using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>DSL 节点变更类别。</summary>
    public enum DslChangeKind
    {
        Added = 0,
        Modified = 1,
        Removed = 2
    }

    /// <summary>单个 DSL 节点的字段级差分条目。</summary>
    public sealed class DslNodeChange
    {
        public string NodeId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public DslChangeKind ChangeKind { get; set; }
        public bool RequiresRecreate { get; set; }
        public List<string> ChangedFields { get; } = new List<string>();
    }

    /// <summary>两份 DSL 文档的字段级差分结果（按 dslNodeId 索引）。</summary>
    public sealed class DslDiffResult
    {
        public List<DslNodeChange> Changes { get; } = new List<DslNodeChange>();
        public HashSet<string> UnchangedNodeIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool HasChanges => Changes.Count > 0;
        public int AddedCount => Changes.Count(c => c.ChangeKind == DslChangeKind.Added);
        public int ModifiedCount => Changes.Count(c => c.ChangeKind == DslChangeKind.Modified);
        public int RemovedCount => Changes.Count(c => c.ChangeKind == DslChangeKind.Removed);
    }

    /// <summary>增量执行动作类型（严格区分原位更新、轴网同步、节点重建、新增、删除与零改动保留）。</summary>
    public enum DslIncrementalActionKind
    {
        Preserve = 0,
        AddNode = 1,
        UpdateStructureInPlace = 2,
        SyncAxisGrid = 3,
        RecreateNode = 4,
        DeleteNode = 5
    }

    /// <summary>单条增量执行指令。</summary>
    public sealed class DslIncrementalAction
    {
        public string NodeId { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public DslIncrementalActionKind ActionKind { get; set; }
        public string TargetHandle { get; set; } = string.Empty;
        public string TargetGridId { get; set; } = string.Empty;
        public IModelingIrOp TargetOp { get; set; }
        public List<string> ChangedFields { get; } = new List<string>();
    }

    /// <summary>增量执行计划（确保未变更图元的 Handle 与 XData 零改动）。</summary>
    public sealed class DslIncrementalPlan
    {
        public string PlanId { get; set; } = Guid.NewGuid().ToString("N");
        public List<DslIncrementalAction> Actions { get; } = new List<DslIncrementalAction>();

        public int PreservedCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.Preserve);
        public int AddedCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.AddNode);
        public int InPlaceUpdatedCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.UpdateStructureInPlace);
        public int SyncedGridCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.SyncAxisGrid);
        public int RecreatedCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.RecreateNode);
        public int DeletedCount => Actions.Count(a => a.ActionKind == DslIncrementalActionKind.DeleteNode);
    }

    /// <summary>
    /// SteelStructureDSL Phase 3 无头字段级差分比对器与增量计划生成器：
    /// - 严格按 dslNodeId 索引进行字段级比对，绝不触发整图重建；
    /// - 构件参数变更（且类型未变）路由为 UpdateStructureInPlace（保留原 Handle）；
    /// - 轴网参数变更路由为 SyncAxisGrid；
    /// - 深化节点变更路由为 RecreateNode（删旧建新）；
    /// - 未变更节点显式标记为 Preserve，保证零 CAD 写入。
    /// </summary>
    public static class DslDocumentDiffer
    {
        private const double DoubleEps = 1e-6;

        public static DslDiffResult Diff(DslDocument oldDoc, DslDocument newDoc)
        {
            var result = new DslDiffResult();
            DslDocument oldH = oldDoc != null ? DslDefaultHydrator.Hydrate(oldDoc) : new DslDocument();
            DslDocument newH = newDoc != null ? DslDefaultHydrator.Hydrate(newDoc) : new DslDocument();

            DiffCollection(
                oldH.AxisGrids, newH.AxisGrids, x => x?.Id, "AxisGrid",
                CompareAxisGrid, (_, __) => false, result);

            DiffCollection(
                oldH.GridModelings, newH.GridModelings, x => x?.Id, "GridModeling",
                CompareGridModeling, (_, __) => true, result);

            DiffCollection(
                oldH.Structures, newH.Structures, x => x?.Id, "Structure",
                CompareStructure,
                (a, b) => !StrEq(a?.StructureType, b?.StructureType),
                result);

            DiffCollection(
                oldH.Connections, newH.Connections, x => x?.Id, "Connection",
                CompareConnection,
                (_, __) => true, // 节点变更按设计契约走删除重建
                result);

            DiffCollection(
                oldH.AssemblyGroups, newH.AssemblyGroups, x => x?.GroupName, "AssemblyGroup",
                CompareAssemblyGroup,
                (_, __) => false,
                result);

            return result;
        }

        public static DslIncrementalPlan BuildIncrementalPlan(
            DslDiffResult diff,
            ModelingExecutionPlan targetPlan,
            DslTraceRecord previousTrace)
        {
            if (diff == null) throw new ArgumentNullException(nameof(diff));
            if (targetPlan == null) throw new ArgumentNullException(nameof(targetPlan));

            var incPlan = new DslIncrementalPlan { PlanId = targetPlan.PlanId };

            var traceByNode = new Dictionary<string, DslTraceMappingItem>(StringComparer.OrdinalIgnoreCase);
            if (previousTrace?.Mappings != null)
            {
                for (int i = 0; i < previousTrace.Mappings.Count; i++)
                {
                    var m = previousTrace.Mappings[i];
                    if (m != null && !string.IsNullOrWhiteSpace(m.NodeId))
                        traceByNode[m.NodeId.Trim()] = m;
                }
            }

            var changeByNode = new Dictionary<string, DslNodeChange>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < diff.Changes.Count; i++)
            {
                var c = diff.Changes[i];
                if (c != null && !string.IsNullOrWhiteSpace(c.NodeId))
                    changeByNode[c.NodeId.Trim()] = c;
            }

            // 1. 先安排删除动作（移除的下游节点先删，上游轴网后删）
            var removed = diff.Changes
                .Where(c => c.ChangeKind == DslChangeKind.Removed)
                .OrderByDescending(c => CategoryOrder(c.Category))
                .ToList();

            foreach (var rem in removed)
            {
                traceByNode.TryGetValue(rem.NodeId, out DslTraceMappingItem prev);
                incPlan.Actions.Add(new DslIncrementalAction
                {
                    NodeId = rem.NodeId,
                    Category = rem.Category,
                    ActionKind = DslIncrementalActionKind.DeleteNode,
                    TargetHandle = prev?.PrimaryHandle ?? string.Empty,
                    TargetGridId = prev?.GridId ?? (rem.Category == "AxisGrid" ? rem.NodeId : string.Empty)
                });
            }

            // 2. 按目标执行计划的拓扑顺序处理保留 / 原位更新 / 同步 / 重建 / 新增
            for (int i = 0; i < targetPlan.Operations.Count; i++)
            {
                IModelingIrOp op = targetPlan.Operations[i];
                if (op == null) continue;
                string nodeId = op.SourceNodeId ?? string.Empty;
                string category = OpKindToCategory(op.Kind);

                traceByNode.TryGetValue(nodeId, out DslTraceMappingItem prev);
                string prevHandle = prev?.PrimaryHandle ?? string.Empty;
                string prevGridId = prev?.GridId ?? (op is CreateAxisGridOp go ? go.GridId : string.Empty);

                if (!changeByNode.TryGetValue(nodeId, out DslNodeChange change))
                {
                    // 未变更节点：严格 Preserve，零写入
                    incPlan.Actions.Add(new DslIncrementalAction
                    {
                        NodeId = nodeId,
                        Category = category,
                        ActionKind = DslIncrementalActionKind.Preserve,
                        TargetHandle = prevHandle,
                        TargetGridId = prevGridId,
                        TargetOp = op
                    });
                    continue;
                }

                if (change.ChangeKind == DslChangeKind.Added)
                {
                    incPlan.Actions.Add(new DslIncrementalAction
                    {
                        NodeId = nodeId,
                        Category = category,
                        ActionKind = DslIncrementalActionKind.AddNode,
                        TargetGridId = prevGridId,
                        TargetOp = op
                    });
                    continue;
                }

                // Modified 分流
                DslIncrementalActionKind actionKind;
                if (op is CreateAxisGridOp)
                {
                    actionKind = DslIncrementalActionKind.SyncAxisGrid;
                }
                else if (op is CreateStructureOp && !change.RequiresRecreate && !string.IsNullOrWhiteSpace(prevHandle))
                {
                    actionKind = DslIncrementalActionKind.UpdateStructureInPlace;
                }
                else
                {
                    actionKind = DslIncrementalActionKind.RecreateNode;
                }

                var action = new DslIncrementalAction
                {
                    NodeId = nodeId,
                    Category = category,
                    ActionKind = actionKind,
                    TargetHandle = prevHandle,
                    TargetGridId = prevGridId,
                    TargetOp = op
                };
                action.ChangedFields.AddRange(change.ChangedFields);
                incPlan.Actions.Add(action);
            }

            return incPlan;
        }

        private static void DiffCollection<T>(
            List<T> oldItems,
            List<T> newItems,
            Func<T, string> keySelector,
            string category,
            Action<T, T, List<string>> comparer,
            Func<T, T, bool> requiresRecreate,
            DslDiffResult result)
        {
            var oldMap = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            if (oldItems != null)
            {
                foreach (var item in oldItems)
                {
                    string k = keySelector(item);
                    if (!string.IsNullOrWhiteSpace(k)) oldMap[k.Trim()] = item;
                }
            }

            var newMap = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            var newOrder = new List<string>();
            if (newItems != null)
            {
                foreach (var item in newItems)
                {
                    string k = keySelector(item);
                    if (!string.IsNullOrWhiteSpace(k))
                    {
                        string trimmed = k.Trim();
                        if (!newMap.ContainsKey(trimmed)) newOrder.Add(trimmed);
                        newMap[trimmed] = item;
                    }
                }
            }

            foreach (var kv in oldMap)
            {
                if (!newMap.ContainsKey(kv.Key))
                {
                    result.Changes.Add(new DslNodeChange
                    {
                        NodeId = kv.Key,
                        Category = category,
                        ChangeKind = DslChangeKind.Removed
                    });
                }
            }

            foreach (string key in newOrder)
            {
                T newItem = newMap[key];
                if (!oldMap.TryGetValue(key, out T oldItem))
                {
                    result.Changes.Add(new DslNodeChange
                    {
                        NodeId = key,
                        Category = category,
                        ChangeKind = DslChangeKind.Added
                    });
                    continue;
                }

                var changedFields = new List<string>();
                comparer(oldItem, newItem, changedFields);
                if (changedFields.Count == 0)
                {
                    result.UnchangedNodeIds.Add(key);
                }
                else
                {
                    var change = new DslNodeChange
                    {
                        NodeId = key,
                        Category = category,
                        ChangeKind = DslChangeKind.Modified,
                        RequiresRecreate = requiresRecreate(oldItem, newItem)
                    };
                    change.ChangedFields.AddRange(changedFields);
                    result.Changes.Add(change);
                }
            }
        }

        private static void CompareAxisGrid(DslAxisGridSpec a, DslAxisGridSpec b, List<string> f)
        {
            DiffStr("mode", a?.Mode, b?.Mode, f);
            DiffDoubleList("origin", a?.Origin, b?.Origin, f);
            DiffInt("xAxis.startNumber", a?.XAxis?.StartNumber, b?.XAxis?.StartNumber, f);
            DiffInt("xAxis.step", a?.XAxis?.Step, b?.XAxis?.Step, f);
            DiffInt("xAxis.digits", a?.XAxis?.Digits, b?.XAxis?.Digits, f);
            DiffDoubleList("xAxis.spacings", a?.XAxis?.Spacings, b?.XAxis?.Spacings, f);
            DiffStr("yAxis.labelMode", a?.YAxis?.LabelMode, b?.YAxis?.LabelMode, f);
            DiffInt("yAxis.startNumber", a?.YAxis?.StartNumber, b?.YAxis?.StartNumber, f);
            DiffStr("yAxis.startLetter", a?.YAxis?.StartLetter, b?.YAxis?.StartLetter, f);
            DiffInt("yAxis.step", a?.YAxis?.Step, b?.YAxis?.Step, f);
            DiffBool("yAxis.skipIoZ", a?.YAxis?.SkipIoZ, b?.YAxis?.SkipIoZ, f);
            DiffDoubleList("yAxis.spacings", a?.YAxis?.Spacings, b?.YAxis?.Spacings, f);
            DiffDoubleList("levels", a?.Levels, b?.Levels, f);
            DiffStrList("levelLabels", a?.LevelLabels, b?.LevelLabels, f);
            DiffDouble("slopePercent", a?.SlopePercent, b?.SlopePercent, f);
            DiffStr("slopeDirection", a?.SlopeDirection, b?.SlopeDirection, f);
            DiffBool("drawBubbles", a?.DrawBubbles, b?.DrawBubbles, f);
            DiffDouble("bubbleRadius", a?.BubbleRadius, b?.BubbleRadius, f);
            DiffDouble("labelTextHeight", a?.LabelTextHeight, b?.LabelTextHeight, f);
            DiffDouble("extension", a?.Extension, b?.Extension, f);
        }

        private static void CompareGridModeling(DslGridModelingSpec a, DslGridModelingSpec b, List<string> f)
        {
            DiffStr("gridId", a?.GridId, b?.GridId, f);
            DiffStr("kind", a?.Kind, b?.Kind, f);
            DiffDouble("options.defaultHeightMm", a?.Options?.DefaultHeightMm, b?.Options?.DefaultHeightMm, f);
            DiffBool("options.segmentedByStory", a?.Options?.SegmentedByStory, b?.Options?.SegmentedByStory, f);
            DiffStr("options.sectionName", a?.Options?.SectionName, b?.Options?.SectionName, f);
            DiffStr("options.cornerSectionName", a?.Options?.CornerSectionName, b?.Options?.CornerSectionName, f);
            DiffStr("options.edgeSectionName", a?.Options?.EdgeSectionName, b?.Options?.EdgeSectionName, f);
            DiffStr("options.primarySectionName", a?.Options?.PrimarySectionName, b?.Options?.PrimarySectionName, f);
            DiffStr("options.secondarySectionName", a?.Options?.SecondarySectionName, b?.Options?.SecondarySectionName, f);
            DiffStr("options.handrailSectionName", a?.Options?.HandrailSectionName, b?.Options?.HandrailSectionName, f);
            DiffStr("options.material", a?.Options?.Material, b?.Options?.Material, f);
            DiffStr("options.tagPrefix", a?.Options?.TagPrefix, b?.Options?.TagPrefix, f);
            DiffIntList("options.xIndices", a?.Options?.XIndices, b?.Options?.XIndices, f);
            DiffIntList("options.yIndices", a?.Options?.YIndices, b?.Options?.YIndices, f);
            DiffIntList("options.levelIndices", a?.Options?.LevelIndices, b?.Options?.LevelIndices, f);
        }

        private static void CompareStructure(DslStructureSpec a, DslStructureSpec b, List<string> f)
        {
            DiffStr("tag", a?.Tag, b?.Tag, f);
            DiffStr("structureType", a?.StructureType, b?.StructureType, f);
            ComparePlacement("placement", a?.Placement, b?.Placement, f);
            DiffDouble("geometry.span", a?.Geometry?.Span, b?.Geometry?.Span, f);
            DiffDouble("geometry.length", a?.Geometry?.Length, b?.Geometry?.Length, f);
            DiffDouble("geometry.height", a?.Geometry?.Height, b?.Geometry?.Height, f);
            DiffDouble("geometry.subHeight", a?.Geometry?.SubHeight, b?.Geometry?.SubHeight, f);
            DiffInt("geometry.bayCount", a?.Geometry?.BayCount, b?.Geometry?.BayCount, f);
            DiffDouble("geometry.wallThicknessMm", a?.Geometry?.WallThicknessMm, b?.Geometry?.WallThicknessMm, f);
            DiffDouble("geometry.diameterMm", a?.Geometry?.DiameterMm, b?.Geometry?.DiameterMm, f);
            DiffDouble("geometry.plateThicknessMm", a?.Geometry?.PlateThicknessMm, b?.Geometry?.PlateThicknessMm, f);
            DiffStr("sections.columnSection", a?.Sections?.ColumnSection, b?.Sections?.ColumnSection, f);
            DiffStr("sections.beamSection", a?.Sections?.BeamSection, b?.Sections?.BeamSection, f);
            DiffStr("sections.braceSection", a?.Sections?.BraceSection, b?.Sections?.BraceSection, f);
            DiffStr("material", a?.Material, b?.Material, f);
            DiffBool("decomposeToMembers", a?.DecomposeToMembers, b?.DecomposeToMembers, f);
            DiffStr("options.sectionAlign", a?.Options?.SectionAlign, b?.Options?.SectionAlign, f);
            DiffStr("options.sectionOrientation", a?.Options?.SectionOrientation, b?.Options?.SectionOrientation, f);
            DiffStr("options.planAlign", a?.Options?.PlanAlign, b?.Options?.PlanAlign, f);
            DiffStr("engineering.steelGrade", a?.Engineering?.SteelGrade, b?.Engineering?.SteelGrade, f);
            DiffDouble("engineering.importanceFactorGamma0", a?.Engineering?.ImportanceFactorGamma0, b?.Engineering?.ImportanceFactorGamma0, f);
            DiffDouble("engineering.uniformLoadKnPerM", a?.Engineering?.UniformLoadKnPerM, b?.Engineering?.UniformLoadKnPerM, f);
            DiffDouble("engineering.areaLoadKnPerM2", a?.Engineering?.AreaLoadKnPerM2, b?.Engineering?.AreaLoadKnPerM2, f);
            DiffDouble("engineering.concentratedLoadKn", a?.Engineering?.ConcentratedLoadKn, b?.Engineering?.ConcentratedLoadKn, f);
            DiffDouble("engineering.windPressureKnPerM2", a?.Engineering?.WindPressureKnPerM2, b?.Engineering?.WindPressureKnPerM2, f);
        }

        private static void CompareConnection(DslConnectionSpec a, DslConnectionSpec b, List<string> f)
        {
            DiffStr("connectionId", a?.ConnectionId, b?.ConnectionId, f);
            DiffStr("nodeLabel", a?.NodeLabel, b?.NodeLabel, f);
            DiffStr("connectionType", a?.ConnectionType, b?.ConnectionType, f);
            ComparePlacement("placement", a?.Placement, b?.Placement, f);
            DiffDoubleList("frame.mainAxis", a?.Frame?.MainAxis, b?.Frame?.MainAxis, f);
            DiffDoubleList("frame.secondaryAxis", a?.Frame?.SecondaryAxis, b?.Frame?.SecondaryAxis, f);
            DiffStr("members.mainRef", a?.Members?.MainRef, b?.Members?.MainRef, f);
            DiffStr("members.secondaryRef", a?.Members?.SecondaryRef, b?.Members?.SecondaryRef, f);
            DiffStr("members.mainSection", a?.Members?.MainSection, b?.Members?.MainSection, f);
            DiffStr("members.secondarySection", a?.Members?.SecondarySection, b?.Members?.SecondarySection, f);
            DiffStr("members.mainSteelGrade", a?.Members?.MainSteelGrade, b?.Members?.MainSteelGrade, f);
            DiffStr("members.secondarySteelGrade", a?.Members?.SecondarySteelGrade, b?.Members?.SecondarySteelGrade, f);
            DiffStr("members.plateSteelGrade", a?.Members?.PlateSteelGrade, b?.Members?.PlateSteelGrade, f);
            DiffDouble("members.intersectionAngleDeg", a?.Members?.IntersectionAngleDeg, b?.Members?.IntersectionAngleDeg, f);
            DiffDouble("loads.shearKn", a?.Loads?.ShearKn, b?.Loads?.ShearKn, f);
            DiffDouble("loads.momentKnM", a?.Loads?.MomentKnM, b?.Loads?.MomentKnM, f);
            DiffDouble("loads.axialKn", a?.Loads?.AxialKn, b?.Loads?.AxialKn, f);
            DiffInt("loads.seismicIntensity", a?.Loads?.SeismicIntensity, b?.Loads?.SeismicIntensity, f);
            DiffDouble("loads.importanceFactorGamma0", a?.Loads?.ImportanceFactorGamma0, b?.Loads?.ImportanceFactorGamma0, f);
            DiffDouble("loads.seismicFactorGammaRE", a?.Loads?.SeismicFactorGammaRE, b?.Loads?.SeismicFactorGammaRE, f);
            DiffDouble("detailing.plateThicknessMm", a?.Detailing?.PlateThicknessMm, b?.Detailing?.PlateThicknessMm, f);
            DiffDouble("detailing.plateWidthMm", a?.Detailing?.PlateWidthMm, b?.Detailing?.PlateWidthMm, f);
            DiffDouble("detailing.plateHeightMm", a?.Detailing?.PlateHeightMm, b?.Detailing?.PlateHeightMm, f);
            DiffStr("detailing.boltDesignation", a?.Detailing?.BoltDesignation, b?.Detailing?.BoltDesignation, f);
            DiffInt("detailing.boltRows", a?.Detailing?.BoltRows, b?.Detailing?.BoltRows, f);
            DiffInt("detailing.boltColumns", a?.Detailing?.BoltColumns, b?.Detailing?.BoltColumns, f);
            DiffDouble("detailing.kkOutOfPlaneAngleDeg", a?.Detailing?.KkOutOfPlaneAngleDeg, b?.Detailing?.KkOutOfPlaneAngleDeg, f);
            DiffDouble("detailing.kkLongitudinalGapMm", a?.Detailing?.KkLongitudinalGapMm, b?.Detailing?.KkLongitudinalGapMm, f);
            DiffDouble("detailing.kkTransverseGapMm", a?.Detailing?.KkTransverseGapMm, b?.Detailing?.KkTransverseGapMm, f);
            DiffDouble("detailing.uRibCutoutRadiusMm", a?.Detailing?.URibCutoutRadiusMm, b?.Detailing?.URibCutoutRadiusMm, f);
            DiffStr("detailing.weldElectrode", a?.Detailing?.WeldElectrode, b?.Detailing?.WeldElectrode, f);
            DiffStr("detailing.weldQualityGrade", a?.Detailing?.WeldQualityGrade, b?.Detailing?.WeldQualityGrade, f);
        }

        private static void CompareAssemblyGroup(DslAssemblyGroupSpec a, DslAssemblyGroupSpec b, List<string> f)
        {
            DiffStrList("memberRefs", a?.MemberRefs, b?.MemberRefs, f);
        }

        private static void ComparePlacement(string prefix, DslPlacementSpec a, DslPlacementSpec b, List<string> f)
        {
            DiffStr(prefix + ".mode", a?.Mode, b?.Mode, f);
            DiffDoubleList(prefix + ".origin", a?.Origin, b?.Origin, f);
            DiffStr(prefix + ".gridId", a?.GridId, b?.GridId, f);
            DiffStr(prefix + ".xAxis", a?.XAxis, b?.XAxis, f);
            DiffStr(prefix + ".yAxis", a?.YAxis, b?.YAxis, f);
            DiffDouble(prefix + ".level", a?.Level, b?.Level, f);
            DiffStr(prefix + ".levelLabel", a?.LevelLabel, b?.LevelLabel, f);
            DiffDoubleList(prefix + ".offset", a?.Offset, b?.Offset, f);
            DiffDouble(prefix + ".rotationDeg", a?.RotationDeg, b?.RotationDeg, f);
        }

        private static bool StrEq(string a, string b) =>
            string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase);

        private static void DiffStr(string field, string a, string b, List<string> f)
        {
            if (!StrEq(a, b)) f.Add(field);
        }

        private static void DiffInt(string field, int? a, int? b, List<string> f)
        {
            if (a != b) f.Add(field);
        }

        private static void DiffBool(string field, bool? a, bool? b, List<string> f)
        {
            if (a != b) f.Add(field);
        }

        private static void DiffDouble(string field, double? a, double? b, List<string> f)
        {
            if (!a.HasValue && !b.HasValue) return;
            if (a.HasValue != b.HasValue || Math.Abs(a.Value - b.Value) > DoubleEps) f.Add(field);
        }

        private static void DiffDoubleList(string field, List<double> a, List<double> b, List<string> f)
        {
            int ca = a?.Count ?? 0;
            int cb = b?.Count ?? 0;
            if (ca != cb) { f.Add(field); return; }
            for (int i = 0; i < ca; i++)
            {
                if (Math.Abs(a[i] - b[i]) > DoubleEps) { f.Add(field); return; }
            }
        }

        private static void DiffIntList(string field, List<int> a, List<int> b, List<string> f)
        {
            int ca = a?.Count ?? 0;
            int cb = b?.Count ?? 0;
            if (ca != cb) { f.Add(field); return; }
            for (int i = 0; i < ca; i++)
            {
                if (a[i] != b[i]) { f.Add(field); return; }
            }
        }

        private static void DiffStrList(string field, List<string> a, List<string> b, List<string> f)
        {
            int ca = a?.Count ?? 0;
            int cb = b?.Count ?? 0;
            if (ca != cb) { f.Add(field); return; }
            for (int i = 0; i < ca; i++)
            {
                if (!StrEq(a[i], b[i])) { f.Add(field); return; }
            }
        }

        private static int CategoryOrder(string cat)
        {
            switch (cat)
            {
                case "AxisGrid": return 0;
                case "GridModeling": return 1;
                case "Structure": return 2;
                case "Connection": return 3;
                case "AssemblyGroup": return 4;
                default: return 5;
            }
        }

        private static string OpKindToCategory(ModelingIrOpKind kind)
        {
            switch (kind)
            {
                case ModelingIrOpKind.CreateAxisGrid: return "AxisGrid";
                case ModelingIrOpKind.GenerateGridMembers: return "GridModeling";
                case ModelingIrOpKind.CreateStructure:
                case ModelingIrOpKind.CreateZoneAssembly: return "Structure";
                case ModelingIrOpKind.CreateConnection: return "Connection";
                case ModelingIrOpKind.AssignAssemblyGroup: return "AssemblyGroup";
                default: return kind.ToString();
            }
        }
    }
}
