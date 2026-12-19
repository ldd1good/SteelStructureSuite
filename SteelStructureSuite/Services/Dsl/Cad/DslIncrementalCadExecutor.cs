using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>增量更新执行结果（汇总保留、原位更新、轴网同步、重建、新增与删除统计）。</summary>
    public sealed class DslIncrementalExecutionResult
    {
        public bool Success { get; set; }
        public bool RolledBack { get; set; }
        public string PlanId { get; set; } = string.Empty;
        public string DslSha256 { get; set; } = string.Empty;
        public int PreservedCount { get; set; }
        public int InPlaceUpdatedCount { get; set; }
        public int SyncedGridCount { get; set; }
        public int RecreatedCount { get; set; }
        public int AddedCount { get; set; }
        public int DeletedCount { get; set; }
        public string FailedNodeId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public DslExecutionSymbolTable SymbolTable { get; } = new DslExecutionSymbolTable();
        public DslTraceRecord TraceRecord { get; set; }
    }

    /// <summary>
    /// SteelStructureDSL Phase 3 CAD 增量更新执行器：
    /// 1. 从 NOD/SS_DSL_TRACE_V1 读取上次溯源记录，将 Handle 解析回 ObjectId；
    /// 2. 未变更节点（Preserve）零 CAD 写入，完全保留原有 Handle 与 XData；
    /// 3. 构件参数变更（UpdateStructureInPlace）调用既有 SteelStructureBuilder.UpdateStructureInDatabase 原位更新；
    /// 4. 轴网参数变更（SyncAxisGrid）调用既有 AxisGridModelingService.SyncGridMembers 同步联动构件；
    /// 5. 深化节点或类型变更（RecreateNode）先删除旧图元，再按目标 IR 指令重建并注入最新上游 Handle；
    /// 6. 更新只读 NOD/SS_DSL_TRACE_V1，异常时回滚本次新建资源。
    /// </summary>
    public static class DslIncrementalCadExecutor
    {
        /// <summary>从当前图纸 NOD/SS_DSL_TRACE_V1 读取最新一次执行溯源记录。</summary>
        public static DslTraceRecord TryReadLatestTrace(Database db)
        {
            if (db == null) return null;

            DslTraceRecord latest = null;
            DateTime latestUtc = DateTime.MinValue;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                DBDictionary nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                if (!nod.Contains(DslCommandNames.NodTraceDictionaryName))
                    return null;

                DBDictionary traceDict = (DBDictionary)tr.GetObject(
                    nod.GetAt(DslCommandNames.NodTraceDictionaryName), OpenMode.ForRead);

                foreach (DBDictionaryEntry entry in traceDict)
                {
                    if (entry.Value.IsNull || entry.Value.IsErased) continue;
                    Xrecord xrec = tr.GetObject(entry.Value, OpenMode.ForRead) as Xrecord;
                    if (xrec?.Data == null) continue;

                    var rows = new List<string>();
                    foreach (TypedValue tv in xrec.Data)
                    {
                        if (tv.Value != null)
                            rows.Add(tv.Value.ToString());
                    }

                    DslTraceRecord rec = DslTraceSerializer.ParseNodRows(rows);
                    if (rec == null) continue;

                    DateTime parsedUtc;
                    if (!DateTime.TryParse(
                        rec.ExecutedAtUtc,
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out parsedUtc))
                    {
                        parsedUtc = DateTime.MinValue;
                    }

                    if (latest == null || parsedUtc >= latestUtc)
                    {
                        latest = rec;
                        latestUtc = parsedUtc;
                    }
                }

                tr.Commit();
            }

            return latest;
        }

        /// <summary>按新旧两份 DSL 文档计算字段级差分并在 CAD 中执行增量更新。</summary>
        public static DslIncrementalExecutionResult ApplyIncremental(
            Document doc,
            DslDocument previousDoc,
            DslDocument targetDoc,
            ModelingExecutionPlan targetPlan,
            string targetDslJson = null)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (targetPlan == null) throw new ArgumentNullException(nameof(targetPlan));

            DslTraceRecord previousTrace = TryReadLatestTrace(doc.Database);
            DslDiffResult diff = DslDocumentDiffer.Diff(previousDoc, targetDoc);
            DslIncrementalPlan incPlan = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, previousTrace);
            return ExecuteIncrementalPlan(doc, incPlan, targetPlan, targetDslJson);
        }

        /// <summary>执行已构建好的 DslIncrementalPlan（保证 Preserve 节点零 CAD 写入）。</summary>
        public static DslIncrementalExecutionResult ExecuteIncrementalPlan(
            Document doc,
            DslIncrementalPlan incPlan,
            ModelingExecutionPlan targetPlan,
            string targetDslJson = null)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (incPlan == null) throw new ArgumentNullException(nameof(incPlan));
            if (targetPlan == null) throw new ArgumentNullException(nameof(targetPlan));

            var result = new DslIncrementalExecutionResult
            {
                PlanId = targetPlan.PlanId,
                DslSha256 = DslTraceSerializer.ComputeSha256Hex(targetDslJson ?? string.Empty)
            };

            Database db = doc.Database;
            var primaryObjectIds = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
            var nodeObjectIds = new Dictionary<string, List<ObjectId>>(StringComparer.OrdinalIgnoreCase);
            var gridParamsMap = new Dictionary<string, AxisGridParams>(StringComparer.OrdinalIgnoreCase);
            var newlyCreatedObjectIds = new List<ObjectId>();
            var newlyCreatedGridIds = new List<string>();

            using (DocumentLock dl = doc.LockDocument())
            {
                string currentNodeId = string.Empty;
                try
                {
                    for (int i = 0; i < incPlan.Actions.Count; i++)
                    {
                        DslIncrementalAction action = incPlan.Actions[i];
                        if (action == null) continue;
                        currentNodeId = action.NodeId ?? string.Empty;

                        switch (action.ActionKind)
                        {
                            case DslIncrementalActionKind.Preserve:
                                HandlePreserve(db, action, primaryObjectIds, nodeObjectIds, gridParamsMap, result);
                                result.PreservedCount++;
                                break;

                            case DslIncrementalActionKind.DeleteNode:
                                HandleDelete(db, action);
                                result.DeletedCount++;
                                break;

                            case DslIncrementalActionKind.UpdateStructureInPlace:
                                HandleUpdateStructureInPlace(
                                    db, action, primaryObjectIds, nodeObjectIds, newlyCreatedObjectIds, result);
                                result.InPlaceUpdatedCount++;
                                break;

                            case DslIncrementalActionKind.SyncAxisGrid:
                                HandleSyncAxisGrid(doc, action, gridParamsMap, result);
                                result.SyncedGridCount++;
                                break;

                            case DslIncrementalActionKind.RecreateNode:
                                HandleDelete(db, action);
                                HandleAddOrBuild(
                                    doc, db, action, primaryObjectIds, nodeObjectIds,
                                    gridParamsMap, newlyCreatedObjectIds, newlyCreatedGridIds, result);
                                result.RecreatedCount++;
                                break;

                            case DslIncrementalActionKind.AddNode:
                                HandleAddOrBuild(
                                    doc, db, action, primaryObjectIds, nodeObjectIds,
                                    gridParamsMap, newlyCreatedObjectIds, newlyCreatedGridIds, result);
                                result.AddedCount++;
                                break;
                        }
                    }

                    DslTraceRecord trace = DslTraceSerializer.BuildTraceRecord(targetPlan, result.SymbolTable, targetDslJson);
                    WriteReadOnlyNodTrace(db, trace);
                    result.TraceRecord = trace;
                    result.Success = true;
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.FailedNodeId = currentNodeId;
                    result.ErrorMessage = ex.Message;
                    RollbackNewlyCreated(db, newlyCreatedObjectIds, newlyCreatedGridIds, result);
                }
            }

            return result;
        }

        private static void HandlePreserve(
            Database db,
            DslIncrementalAction action,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            Dictionary<string, AxisGridParams> gridParamsMap,
            DslIncrementalExecutionResult result)
        {
            // 零 CAD 写入：仅把已有 Handle / GridId 注册进运行期符号表，供下游节点引用与新溯源记录写入
            if (action.TargetOp is CreateAxisGridOp gridOp)
            {
                string gridId = !string.IsNullOrWhiteSpace(action.TargetGridId)
                    ? action.TargetGridId.Trim()
                    : (string.IsNullOrWhiteSpace(gridOp.GridId) ? action.NodeId : gridOp.GridId.Trim());
                gridParamsMap[gridId] = gridOp.GridParams;
                result.SymbolTable.RegisterGrid(action.NodeId, gridId);
                return;
            }

            if (!string.IsNullOrWhiteSpace(action.TargetHandle))
            {
                ObjectId oid = TryResolveObjectId(db, action.TargetHandle);
                if (!oid.IsNull && !oid.IsErased)
                {
                    primaryObjectIds[action.NodeId] = oid;
                    nodeObjectIds[action.NodeId] = new List<ObjectId> { oid };
                }

                result.SymbolTable.RegisterEntity(action.NodeId, action.Category, action.TargetHandle);
            }
        }

        private static void HandleUpdateStructureInPlace(
            Database db,
            DslIncrementalAction action,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            List<ObjectId> newlyCreatedObjectIds,
            DslIncrementalExecutionResult result)
        {
            var stOp = action.TargetOp as CreateStructureOp;
            if (stOp == null)
                throw new InvalidOperationException($"节点 {action.NodeId} 缺少有效的 CreateStructureOp。");

            ObjectId targetId = TryResolveObjectId(db, action.TargetHandle);
            SteelStructureParams updatedParams = MapBuildSpecToSteelStructureParams(stOp.BuildSpec);

            if (!targetId.IsNull && !targetId.IsErased)
            {
                // 调用既有原位更新接口：保留实体 Handle 与既有 XData 协议
                SteelStructureBuilder.UpdateStructureInDatabase(db, targetId, updatedParams);
                primaryObjectIds[action.NodeId] = targetId;
                nodeObjectIds[action.NodeId] = new List<ObjectId> { targetId };
                result.SymbolTable.RegisterEntity(
                    action.NodeId,
                    stOp.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                    targetId.Handle.ToString().ToUpperInvariant());
                return;
            }

            // 原实体已被用户手工删除时，安全降级为按新参数重建
            ObjectId rebuilt = SteelStructureBuilder.AppendToCurrentDatabase(db, updatedParams);
            if (rebuilt.IsNull || rebuilt.IsErased)
                throw new InvalidOperationException($"原位更新降级重建构件 {action.NodeId} 失败。");

            newlyCreatedObjectIds.Add(rebuilt);
            primaryObjectIds[action.NodeId] = rebuilt;
            nodeObjectIds[action.NodeId] = new List<ObjectId> { rebuilt };
            result.SymbolTable.RegisterEntity(
                action.NodeId,
                stOp.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                rebuilt.Handle.ToString().ToUpperInvariant());
        }

        private static void HandleSyncAxisGrid(
            Document doc,
            DslIncrementalAction action,
            Dictionary<string, AxisGridParams> gridParamsMap,
            DslIncrementalExecutionResult result)
        {
            var gridOp = action.TargetOp as CreateAxisGridOp;
            if (gridOp == null)
                throw new InvalidOperationException($"轴网节点 {action.NodeId} 缺少有效的 CreateAxisGridOp。");

            string gridId = !string.IsNullOrWhiteSpace(action.TargetGridId)
                ? action.TargetGridId.Trim()
                : (string.IsNullOrWhiteSpace(gridOp.GridId) ? action.NodeId : gridOp.GridId.Trim());

            // 调用既有轴网联动同步服务：原地更新该轴网托管构件并保留未变更项
            AxisGridModelingService.SyncGridMembers(doc, gridId, gridOp.GridParams);
            gridParamsMap[gridId] = gridOp.GridParams;
            result.SymbolTable.RegisterGrid(action.NodeId, gridId);
        }

        private static void HandleDelete(Database db, DslIncrementalAction action)
        {
            if (string.Equals(action.Category, "AxisGrid", StringComparison.OrdinalIgnoreCase))
            {
                string gridId = !string.IsNullOrWhiteSpace(action.TargetGridId) ? action.TargetGridId : action.NodeId;
                if (!string.IsNullOrWhiteSpace(gridId))
                    EraseGridEntities(db, gridId);
                return;
            }

            if (string.IsNullOrWhiteSpace(action.TargetHandle)) return;
            ObjectId id = TryResolveObjectId(db, action.TargetHandle);
            if (id.IsNull || id.IsErased) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead, false);
                if (obj is Entity ent && ConnectionDataStorage.TryReadConnectionData(tr, ent, out StoredConnectionRecord connRec) &&
                    connRec?.MemberEntityIds != null && connRec.MemberEntityIds.Count > 0)
                {
                    for (int i = 0; i < connRec.MemberEntityIds.Count; i++)
                    {
                        ObjectId mid = connRec.MemberEntityIds[i];
                        if (mid.IsNull || mid.IsErased) continue;
                        DBObject member = tr.GetObject(mid, OpenMode.ForWrite, false);
                        if (member != null && !member.IsErased)
                            member.Erase(true);
                    }
                }
                else if (obj != null && !obj.IsErased)
                {
                    obj.UpgradeOpen();
                    obj.Erase(true);
                }

                tr.Commit();
            }
        }

        private static void HandleAddOrBuild(
            Document doc,
            Database db,
            DslIncrementalAction action,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            Dictionary<string, AxisGridParams> gridParamsMap,
            List<ObjectId> newlyCreatedObjectIds,
            List<string> newlyCreatedGridIds,
            DslIncrementalExecutionResult result)
        {
            IModelingIrOp op = action.TargetOp;
            if (op == null) return;

            if (op is CreateAxisGridOp gridOp)
            {
                string gridId = string.IsNullOrWhiteSpace(gridOp.GridId) ? gridOp.SourceNodeId : gridOp.GridId.Trim();
                int created = AxisGridBuilder.Draw(doc, gridOp.GridParams, gridId);
                if (created <= 0)
                    throw new InvalidOperationException($"新增轴网 {gridId} 未生成图元。");
                gridParamsMap[gridId] = gridOp.GridParams;
                newlyCreatedGridIds.Add(gridId);
                result.SymbolTable.RegisterGrid(gridOp.SourceNodeId, gridId);
            }
            else if (op is GenerateGridMembersOp gmOp)
            {
                if (!gridParamsMap.TryGetValue(gmOp.GridId, out AxisGridParams gridParams))
                    throw new InvalidOperationException($"轴网联动 {gmOp.SourceNodeId} 未找到轴网 {gmOp.GridId}。");

                if (string.Equals(gmOp.MemberKind, "Columns", StringComparison.OrdinalIgnoreCase))
                    AxisGridModelingService.GenerateColumns(doc, gridParams, gmOp.GridId, gmOp.ColumnOptions ?? new AxisGridColumnOptions());
                else if (string.Equals(gmOp.MemberKind, "Beams", StringComparison.OrdinalIgnoreCase))
                    AxisGridModelingService.GenerateBeams(doc, gridParams, gmOp.GridId, gmOp.BeamOptions ?? new AxisGridBeamOptions());
                else if (string.Equals(gmOp.MemberKind, "Platform", StringComparison.OrdinalIgnoreCase))
                    AxisGridModelingService.GeneratePlatformFromGrid(doc, gridParams, gmOp.GridId, gmOp.PlatformOptions ?? new AxisGridPlatformOptions());
                else if (string.Equals(gmOp.MemberKind, "Braces", StringComparison.OrdinalIgnoreCase))
                    AxisGridModelingService.GenerateBraces(doc, gridParams, gmOp.GridId, gmOp.BraceOptions ?? new AxisGridBraceOptions());
            }
            else if (op is CreateStructureOp stOp)
            {
                SteelStructureParams p = MapBuildSpecToSteelStructureParams(stOp.BuildSpec);
                var ids = new List<ObjectId>();

                if (stOp.EngineeringInput != null && SteelStructureBuilder.IsExtendedComponent(stOp.StructureType))
                {
                    var engRes = ParametricComponentEngineeringService.Supports(stOp.StructureType)
                        ? ParametricComponentEngineeringService.Execute(stOp.EngineeringInput)
                        : null;
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                        var built = SteelStructureBuilder.BuildExtendedComponent3D(db, tr, ms, p.Origin, stOp.EngineeringInput, engRes);
                        if (built != null)
                        {
                            for (int i = 0; i < built.Count; i++)
                            {
                                ObjectId id = built[i];
                                if (id.IsNull || id.IsErased) continue;
                                ids.Add(id);
                                DBObject obj = tr.GetObject(id, OpenMode.ForWrite);
                                SteelDataStorage.WriteParams(tr, obj, p);
                            }
                        }
                        tr.Commit();
                    }
                }
                else if (stOp.IsZoneAssembly && stOp.DecomposeToMembers)
                {
                    var built = SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers(db, p);
                    if (built != null)
                    {
                        for (int i = 0; i < built.Count; i++)
                        {
                            if (!built[i].IsNull && !built[i].IsErased)
                                ids.Add(built[i]);
                        }
                    }
                }
                else
                {
                    ObjectId id = SteelStructureBuilder.AppendToCurrentDatabase(db, p);
                    if (!id.IsNull && !id.IsErased)
                        ids.Add(id);
                }

                if (ids.Count == 0)
                    throw new InvalidOperationException($"增量创建构件 {stOp.SourceNodeId} 未生成图元。");

                primaryObjectIds[stOp.SourceNodeId] = ids[0];
                nodeObjectIds[stOp.SourceNodeId] = ids;
                newlyCreatedObjectIds.AddRange(ids);
                result.SymbolTable.RegisterEntities(
                    stOp.SourceNodeId,
                    stOp.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                    ids.Select(id => id.Handle.ToString().ToUpperInvariant()));
            }
            else if (op is CreateConnectionOp cnOp)
            {
                string mainHandle = ResolveHandle(cnOp.MainRefNodeId, primaryObjectIds, result.SymbolTable);
                string secHandle = ResolveHandle(cnOp.SecondaryRefNodeId, primaryObjectIds, result.SymbolTable);
                ConnectionCalculationResult calc = ConnectionCalculationService.Calculate(cnOp.DesignInput);
                Point3d origin = new Point3d(cnOp.Origin.X, cnOp.Origin.Y, cnOp.Origin.Z);
                Vector3d mainAxis = ToUnitVector(cnOp.MainAxis, Vector3d.ZAxis);
                Vector3d secAxis = ToUnitVector(cnOp.SecondaryAxis, Vector3d.XAxis);

                StoredConnectionRecord stored;
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    stored = Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                        db, tr, ms, origin, mainAxis, secAxis,
                        cnOp.DesignInput, calc, mainHandle, secHandle, string.Empty);
                    tr.Commit();
                }

                var ids = stored?.MemberEntityIds != null
                    ? stored.MemberEntityIds.Where(id => !id.IsNull && !id.IsErased).ToList()
                    : new List<ObjectId>();

                if (ids.Count == 0)
                    throw new InvalidOperationException($"增量创建节点 {cnOp.SourceNodeId} 未生成图元。");

                primaryObjectIds[cnOp.SourceNodeId] = ids[0];
                nodeObjectIds[cnOp.SourceNodeId] = ids;
                newlyCreatedObjectIds.AddRange(ids);
                result.SymbolTable.RegisterEntities(
                    cnOp.SourceNodeId,
                    "Connection",
                    ids.Select(id => id.Handle.ToString().ToUpperInvariant()),
                    stored.GroupName);
            }
            else if (op is AssignAssemblyGroupOp grpOp)
            {
                var memberIds = new List<ObjectId>();
                if (grpOp.MemberNodeIds != null)
                {
                    for (int i = 0; i < grpOp.MemberNodeIds.Count; i++)
                    {
                        string nid = grpOp.MemberNodeIds[i];
                        if (!string.IsNullOrWhiteSpace(nid) && nodeObjectIds.TryGetValue(nid.Trim(), out List<ObjectId> ids))
                            memberIds.AddRange(ids);
                    }
                }
                if (memberIds.Count > 0)
                    AssemblyGroupService.AssignGroup(db, memberIds, Guid.NewGuid().ToString("N"), grpOp.GroupName);
            }
        }

        private static void EraseGridEntities(Database db, string gridId)
        {
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                foreach (ObjectId entId in ms)
                {
                    if (entId.IsNull || entId.IsErased) continue;
                    DBObject obj = tr.GetObject(entId, OpenMode.ForRead);
                    if (obj == null) continue;

                    bool match =
                        (AxisGridStorage.TryReadGridId(obj, out string gId) && string.Equals(gId, gridId, StringComparison.OrdinalIgnoreCase)) ||
                        (AxisGridStorage.TryReadSource(obj, out string srcGid, out _) && string.Equals(srcGid, gridId, StringComparison.OrdinalIgnoreCase)) ||
                        (AxisGridStorage.TryReadSourceV2(obj, out AxisGridSourceMetadata meta) && meta != null &&
                         string.Equals(meta.GridId, gridId, StringComparison.OrdinalIgnoreCase));

                    if (match)
                    {
                        obj.UpgradeOpen();
                        obj.Erase(true);
                    }
                }

                var ledger = AxisGridStorage.ReadLedgerForGrid(tr, db, gridId);
                if (ledger.Count > 0)
                    AxisGridStorage.RemoveLedgerEntries(tr, db, gridId, ledger.Select(e => e.SlotKey));

                tr.Commit();
            }
        }

        private static void RollbackNewlyCreated(
            Database db,
            List<ObjectId> createdObjectIds,
            List<string> createdGridIds,
            DslIncrementalExecutionResult result)
        {
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    for (int i = createdObjectIds.Count - 1; i >= 0; i--)
                    {
                        ObjectId id = createdObjectIds[i];
                        if (id.IsNull || id.IsErased || !id.IsValid) continue;
                        DBObject obj = tr.GetObject(id, OpenMode.ForWrite, false);
                        if (obj != null && !obj.IsErased)
                            obj.Erase(true);
                    }
                    tr.Commit();
                }

                for (int i = createdGridIds.Count - 1; i >= 0; i--)
                    EraseGridEntities(db, createdGridIds[i]);

                result.RolledBack = true;
            }
            catch
            {
                result.RolledBack = false;
            }
        }

        private static void WriteReadOnlyNodTrace(Database db, DslTraceRecord trace)
        {
            if (db == null || trace == null) return;
            List<string> rows = DslTraceSerializer.FormatNodRows(trace);
            if (rows.Count == 0) return;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                DBDictionary nod = (DBDictionary)tr.GetObject(db.NamedObjectsDictionaryId, OpenMode.ForRead);
                DBDictionary traceDict;
                if (nod.Contains(DslCommandNames.NodTraceDictionaryName))
                {
                    traceDict = (DBDictionary)tr.GetObject(nod.GetAt(DslCommandNames.NodTraceDictionaryName), OpenMode.ForWrite);
                }
                else
                {
                    nod.UpgradeOpen();
                    traceDict = new DBDictionary();
                    nod.SetAt(DslCommandNames.NodTraceDictionaryName, traceDict);
                    tr.AddNewlyCreatedDBObject(traceDict, true);
                }

                string entryKey = string.IsNullOrWhiteSpace(trace.PlanId) ? Guid.NewGuid().ToString("N") : trace.PlanId.Trim();
                if (traceDict.Contains(entryKey))
                    traceDict.Remove(entryKey);

                var xrec = new Xrecord();
                var rb = new ResultBuffer();
                for (int i = 0; i < rows.Count; i++)
                    rb.Add(new TypedValue((int)DxfCode.Text, rows[i]));
                xrec.Data = rb;

                traceDict.SetAt(entryKey, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
                tr.Commit();
            }
        }

        private static ObjectId TryResolveObjectId(Database db, string handleHex)
        {
            if (db == null || string.IsNullOrWhiteSpace(handleHex))
                return ObjectId.Null;

            if (!long.TryParse(handleHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long val))
                return ObjectId.Null;

            Handle handle = new Handle(val);
            return db.TryGetObjectId(handle, out ObjectId id) ? id : ObjectId.Null;
        }

        private static string ResolveHandle(
            string nodeId,
            Dictionary<string, ObjectId> primaryObjectIds,
            DslExecutionSymbolTable symbolTable)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return string.Empty;
            string key = nodeId.Trim();
            if (primaryObjectIds.TryGetValue(key, out ObjectId id) && !id.IsNull)
                return id.Handle.ToString().ToUpperInvariant();
            return symbolTable.TryGetPrimaryHandle(key);
        }

        private static Vector3d ToUnitVector(double[] vec, Vector3d fallback)
        {
            if (vec == null || vec.Length != 3) return fallback;
            var v = new Vector3d(vec[0], vec[1], vec[2]);
            return v.Length > 1e-9 ? v.GetNormal() : fallback;
        }

        private static SteelStructureParams MapBuildSpecToSteelStructureParams(DslStructureBuildSpec spec)
        {
            if (spec == null) return new SteelStructureParams();

            var p = new SteelStructureParams
            {
                Tag = spec.Tag ?? "ST-01",
                StructureType = spec.StructureType,
                Origin = new Point3d(spec.Origin.X, spec.Origin.Y, spec.Origin.Z),
                RotationRad = spec.Origin.RotationRad,
                Span = spec.Span,
                Length = spec.Length,
                Height = spec.Height,
                SubHeight = spec.SubHeight,
                BayCount = spec.BayCount,
                ColumnSection = spec.ColumnSection,
                BeamSection = spec.BeamSection,
                BraceSection = spec.BraceSection,
                Material = spec.Material
            };

            if (Enum.TryParse(spec.SectionAlign ?? string.Empty, true, out SectionAlignment secAlign))
                p.SectionAlign = secAlign;
            if (Enum.TryParse(spec.SectionOrientation ?? string.Empty, true, out SectionPlacementOrientation secOrient))
                p.SectionOrientation = secOrient;
            if (Enum.TryParse(spec.PlanAlign ?? string.Empty, true, out PlanBaselineAlignment planAlign))
                p.PlanAlign = planAlign;

            return p;
        }
    }
}
