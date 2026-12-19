using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>
    /// SteelStructureDSL Phase 2 CAD 事务执行器：
    /// 1. 在 DocumentLock 下按 ModelingExecutionPlan 拓扑顺序编排调用既有建模服务，不自行编写任何几何算法；
    /// 2. 维护运行期符号表 Dictionary&lt;string, ObjectId&gt; 与 DslExecutionSymbolTable，将上游构件 Handle 注入下游深化节点；
    /// 3. 全部建模产物 100% 走既有存储（SteelDataStorage / ConnectionDataStorage / AxisGridStorage），与人工建模完全等价；
    /// 4. 仅在 NOD 新增只读 SS_DSL_TRACE_V1 溯源记录，绝不动既有实体 XData 格式；
    /// 5. 任意步骤异常时原子中止事务并按 LIFO 逆序完整清理本次已创建实体与轴网。
    /// </summary>
    public static class DslCadExecutor
    {
        public static DslExecutionResult Execute(
            Document doc,
            ModelingExecutionPlan plan,
            string sourceDslJson = null)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            var result = new DslExecutionResult
            {
                PlanId = plan.PlanId,
                DslSha256 = DslTraceSerializer.ComputeSha256Hex(sourceDslJson ?? string.Empty)
            };

            Database db = doc.Database;
            var primaryObjectIds = new Dictionary<string, ObjectId>(StringComparer.OrdinalIgnoreCase);
            var nodeObjectIds = new Dictionary<string, List<ObjectId>>(StringComparer.OrdinalIgnoreCase);
            var gridParamsMap = new Dictionary<string, AxisGridParams>(StringComparer.OrdinalIgnoreCase);
            var createdGridIds = new List<string>();
            var createdObjectIds = new List<ObjectId>();

            using (DocumentLock dl = doc.LockDocument())
            {
                try
                {
                    for (int i = 0; i < plan.Operations.Count; i++)
                    {
                        IModelingIrOp op = plan.Operations[i];
                        if (op == null) continue;

                        if (op is CreateAxisGridOp gridOp)
                        {
                            ExecuteCreateAxisGrid(doc, gridOp, gridParamsMap, createdGridIds, result);
                        }
                        else if (op is GenerateGridMembersOp gmOp)
                        {
                            ExecuteGenerateGridMembers(doc, gmOp, gridParamsMap, result);
                        }
                        else if (op is CreateStructureOp stOp)
                        {
                            ExecuteCreateStructure(db, stOp, primaryObjectIds, nodeObjectIds, createdObjectIds, result);
                        }
                        else if (op is CreateConnectionOp cnOp)
                        {
                            ExecuteCreateConnection(db, cnOp, primaryObjectIds, nodeObjectIds, createdObjectIds, result);
                        }
                        else if (op is AssignAssemblyGroupOp grpOp)
                        {
                            ExecuteAssignAssemblyGroup(db, grpOp, nodeObjectIds, result);
                        }

                        result.ExecutedOpCount++;
                    }

                    // 写入只读 NOD 溯源（SS_DSL_TRACE_V1），绝不修改既有实体 XData
                    DslTraceRecord trace = DslTraceSerializer.BuildTraceRecord(plan, result.SymbolTable, sourceDslJson);
                    WriteReadOnlyNodTrace(db, trace);
                    result.TraceRecord = trace;
                    result.Success = true;
                }
                catch (Exception ex)
                {
                    result.Success = false;
                    result.ErrorMessage = ex.Message;
                    if (result.ExecutedOpCount < plan.Operations.Count && plan.Operations[result.ExecutedOpCount] != null)
                        result.FailedOpId = plan.Operations[result.ExecutedOpCount].OpId;

                    RollbackCommittedResources(db, createdObjectIds, createdGridIds, result);
                }
            }

            return result;
        }

        private static void ExecuteCreateAxisGrid(
            Document doc,
            CreateAxisGridOp op,
            Dictionary<string, AxisGridParams> gridParamsMap,
            List<string> createdGridIds,
            DslExecutionResult result)
        {
            string gridId = string.IsNullOrWhiteSpace(op.GridId) ? op.SourceNodeId : op.GridId.Trim();
            int created = AxisGridBuilder.Draw(doc, op.GridParams, gridId);
            if (created <= 0)
                throw new InvalidOperationException($"轴网 {gridId} 绘制未生成任何图元。");

            gridParamsMap[gridId] = op.GridParams;
            createdGridIds.Add(gridId);
            result.CreatedGridCount++;
            result.CreatedEntityCount += created;
            result.SymbolTable.RegisterGrid(op.SourceNodeId, gridId);
            result.RollbackLedger.RecordAxisGrid(op.OpId, op.SourceNodeId, gridId);
        }

        private static void ExecuteGenerateGridMembers(
            Document doc,
            GenerateGridMembersOp op,
            Dictionary<string, AxisGridParams> gridParamsMap,
            DslExecutionResult result)
        {
            if (!gridParamsMap.TryGetValue(op.GridId, out AxisGridParams gridParams))
                throw new InvalidOperationException($"轴网联动建模 {op.SourceNodeId} 未找到已创建的轴网 {op.GridId}。");

            AxisGridModelingResult gmRes;
            if (string.Equals(op.MemberKind, "Columns", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateColumns(
                    doc, gridParams, op.GridId, op.ColumnOptions ?? new AxisGridColumnOptions());
            }
            else if (string.Equals(op.MemberKind, "Beams", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateBeams(
                    doc, gridParams, op.GridId, op.BeamOptions ?? new AxisGridBeamOptions());
            }
            else if (string.Equals(op.MemberKind, "Platform", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GeneratePlatformFromGrid(
                    doc, gridParams, op.GridId, op.PlatformOptions ?? new AxisGridPlatformOptions());
            }
            else if (string.Equals(op.MemberKind, "Braces", StringComparison.OrdinalIgnoreCase))
            {
                gmRes = AxisGridModelingService.GenerateBraces(
                    doc, gridParams, op.GridId, op.BraceOptions ?? new AxisGridBraceOptions());
            }
            else
            {
                throw new InvalidOperationException($"不支持的轴网联动类型：{op.MemberKind}");
            }

            result.CreatedGridMemberCount += gmRes.Created;
            result.CreatedEntityCount += gmRes.Created;
            result.RollbackLedger.RecordGridMembers(op.OpId, op.SourceNodeId, op.GridId);
        }

        private static void ExecuteCreateStructure(
            Database db,
            CreateStructureOp op,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            List<ObjectId> createdObjectIds,
            DslExecutionResult result)
        {
            SteelStructureParams p = MapBuildSpecToSteelStructureParams(op.BuildSpec);
            var ids = new List<ObjectId>();

            if (op.EngineeringInput != null && SteelStructureBuilder.IsExtendedComponent(op.StructureType))
            {
                var engRes = ParametricComponentEngineeringService.Supports(op.StructureType)
                    ? ParametricComponentEngineeringService.Execute(op.EngineeringInput)
                    : null;

                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    var built = SteelStructureBuilder.BuildExtendedComponent3D(db, tr, ms, p.Origin, op.EngineeringInput, engRes);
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
            else if (op.IsZoneAssembly && op.DecomposeToMembers)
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
                throw new InvalidOperationException($"构件 {op.SourceNodeId}（{op.StructureType}）未生成任何三维实体。");

            primaryObjectIds[op.SourceNodeId] = ids[0];
            nodeObjectIds[op.SourceNodeId] = ids;
            createdObjectIds.AddRange(ids);

            List<string> handles = ids.Select(id => id.Handle.ToString().ToUpperInvariant()).ToList();
            result.SymbolTable.RegisterEntities(
                op.SourceNodeId,
                op.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                handles);
            result.RollbackLedger.RecordEntities(op.OpId, op.SourceNodeId, handles);
            result.CreatedStructureCount++;
            result.CreatedEntityCount += ids.Count;
        }

        private static void ExecuteCreateConnection(
            Database db,
            CreateConnectionOp op,
            Dictionary<string, ObjectId> primaryObjectIds,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            List<ObjectId> createdObjectIds,
            DslExecutionResult result)
        {
            // 运行期符号表句柄注入：优先从 ObjectId 符号表取上游构件 Handle，兜底走无头符号表
            string mainHandle = ResolveHandle(op.MainRefNodeId, primaryObjectIds, result.SymbolTable);
            string secondaryHandle = ResolveHandle(op.SecondaryRefNodeId, primaryObjectIds, result.SymbolTable);

            ConnectionCalculationResult calc = ConnectionCalculationService.Calculate(op.DesignInput);
            Point3d origin = new Point3d(op.Origin.X, op.Origin.Y, op.Origin.Z);
            Vector3d mainAxis = ToUnitVector(op.MainAxis, Vector3d.ZAxis);
            Vector3d secAxis = ToUnitVector(op.SecondaryAxis, Vector3d.XAxis);

            StoredConnectionRecord stored;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                stored = Connection3DSolidBuilder.BuildAndPersistConnectionGroup(
                    db,
                    tr,
                    ms,
                    origin,
                    mainAxis,
                    secAxis,
                    op.DesignInput,
                    calc,
                    mainHandle,
                    secondaryHandle,
                    string.Empty);

                tr.Commit();
            }

            var ids = stored?.MemberEntityIds != null
                ? stored.MemberEntityIds.Where(id => !id.IsNull && !id.IsErased).ToList()
                : new List<ObjectId>();

            if (ids.Count == 0)
                throw new InvalidOperationException($"深化节点 {op.SourceNodeId}（{op.ConnectionType}）未生成任何三维实体。");

            primaryObjectIds[op.SourceNodeId] = ids[0];
            nodeObjectIds[op.SourceNodeId] = ids;
            createdObjectIds.AddRange(ids);

            List<string> handles = ids.Select(id => id.Handle.ToString().ToUpperInvariant()).ToList();
            result.SymbolTable.RegisterEntities(op.SourceNodeId, "Connection", handles, stored.GroupName);
            result.RollbackLedger.RecordConnectionGroup(op.OpId, op.SourceNodeId, stored.GroupName, handles);
            result.CreatedConnectionCount++;
            result.CreatedEntityCount += ids.Count;
        }

        private static void ExecuteAssignAssemblyGroup(
            Database db,
            AssignAssemblyGroupOp op,
            Dictionary<string, List<ObjectId>> nodeObjectIds,
            DslExecutionResult result)
        {
            var memberIds = new List<ObjectId>();
            if (op.MemberNodeIds != null)
            {
                for (int i = 0; i < op.MemberNodeIds.Count; i++)
                {
                    string nodeId = op.MemberNodeIds[i];
                    if (string.IsNullOrWhiteSpace(nodeId)) continue;
                    if (nodeObjectIds.TryGetValue(nodeId.Trim(), out List<ObjectId> ids))
                        memberIds.AddRange(ids);
                }
            }

            if (memberIds.Count == 0)
                throw new InvalidOperationException($"组合编组 {op.GroupName} 未解析到任何有效成员实体。");

            string groupId = Guid.NewGuid().ToString("N");
            int assigned = AssemblyGroupService.AssignGroup(db, memberIds, groupId, op.GroupName);
            if (assigned <= 0)
                throw new InvalidOperationException($"组合编组 {op.GroupName} 写入失败。");

            result.AssignedGroupCount++;
            result.RollbackLedger.RecordAssemblyGroup(op.OpId, op.SourceNodeId, op.GroupName);
        }

        /// <summary>在 NOD 中写入只读 SS_DSL_TRACE_V1 溯源字典，绝不修改既有实体 XData 格式。</summary>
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

                string entryKey = string.IsNullOrWhiteSpace(trace.PlanId)
                    ? Guid.NewGuid().ToString("N")
                    : trace.PlanId.Trim();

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

        /// <summary>事务失败时按 LIFO 逆序完整回滚本次会话创建的实体与轴网。</summary>
        private static void RollbackCommittedResources(
            Database db,
            List<ObjectId> createdObjectIds,
            List<string> createdGridIds,
            DslExecutionResult result)
        {
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    // 1. 按 LIFO 逆序擦除所有直接创建的构件与节点实体
                    for (int i = createdObjectIds.Count - 1; i >= 0; i--)
                    {
                        ObjectId id = createdObjectIds[i];
                        if (id.IsNull || id.IsErased || !id.IsValid) continue;
                        try
                        {
                            DBObject obj = tr.GetObject(id, OpenMode.ForWrite, false);
                            if (obj != null && !obj.IsErased)
                                obj.Erase(true);
                        }
                        catch (Exception ex)
                        {
                            result.RollbackLedger.RollbackErrors.Add($"擦除实体 {id.Handle} 失败：{ex.Message}");
                        }
                    }

                    // 2. 清理本次新建的轴网及其关联托管图元与 NOD 账本
                    if (createdGridIds.Count > 0)
                    {
                        var gridIdSet = new HashSet<string>(createdGridIds, StringComparer.OrdinalIgnoreCase);
                        BlockTable bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                        foreach (ObjectId entId in ms)
                        {
                            if (entId.IsNull || entId.IsErased) continue;
                            DBObject obj = tr.GetObject(entId, OpenMode.ForRead);
                            if (obj == null) continue;

                            bool belongsToCreatedGrid = false;
                            if (AxisGridStorage.TryReadGridId(obj, out string gId) && gridIdSet.Contains(gId))
                                belongsToCreatedGrid = true;
                            else if (AxisGridStorage.TryReadSource(obj, out string srcGridId, out _) && gridIdSet.Contains(srcGridId))
                                belongsToCreatedGrid = true;
                            else if (AxisGridStorage.TryReadSourceV2(obj, out AxisGridSourceMetadata meta) &&
                                     meta != null && !string.IsNullOrWhiteSpace(meta.GridId) && gridIdSet.Contains(meta.GridId))
                                belongsToCreatedGrid = true;

                            if (belongsToCreatedGrid)
                            {
                                obj.UpgradeOpen();
                                obj.Erase(true);
                            }
                        }

                        for (int i = createdGridIds.Count - 1; i >= 0; i--)
                        {
                            string gid = createdGridIds[i];
                            var ledgerEntries = AxisGridStorage.ReadLedgerForGrid(tr, db, gid);
                            if (ledgerEntries.Count > 0)
                            {
                                AxisGridStorage.RemoveLedgerEntries(
                                    tr, db, gid, ledgerEntries.Select(e => e.SlotKey));
                            }
                        }
                    }

                    tr.Commit();
                }

                result.RolledBack = true;
                result.RollbackLedger.RolledBack = true;
                result.RollbackLedger.RollbackNotes.Add(
                    $"已按 LIFO 逆序回滚 {createdObjectIds.Count} 个实体及 {createdGridIds.Count} 套轴网。");
            }
            catch (Exception rbEx)
            {
                result.RollbackLedger.RollbackErrors.Add("回滚事务异常：" + rbEx.Message);
            }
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
