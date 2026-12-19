using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Dsl.Cad
{
    /// <summary>从 CAD 选区反向导出 DSL 文档的统计结果。</summary>
    public sealed class DslSelectionExportResult
    {
        public DslDocument Document { get; set; } = new DslDocument();
        public string Json { get; set; } = string.Empty;
        public int ExportedAxisGridCount { get; set; }
        public int ExportedStructureCount { get; set; }
        public int ExportedConnectionCount { get; set; }
        public int SkippedEntityCount { get; set; }
    }

    /// <summary>
    /// SteelStructureDSL Phase 3 CAD 反向导出器：
    /// 仅读取既有实体 XData（AxisGridStorage / SteelDataStorage / ConnectionDataStorage），
    /// 绝不修改任何图元或既有存储格式，将选中的既有工程模型导出为标准 DSL v1.0 JSON。
    /// </summary>
    public static class DslSelectionExporter
    {
        public static DslSelectionExportResult ExportEntities(
            Database db,
            IEnumerable<ObjectId> selectedIds,
            string projectName = "CAD 选区反向导出")
        {
            if (db == null) throw new ArgumentNullException(nameof(db));

            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata
                {
                    ProjectName = string.IsNullOrWhiteSpace(projectName) ? "CAD 选区反向导出" : projectName.Trim(),
                    Designer = "SS_DSL_EXPORT_SELECTION",
                    Units = new DslUnitsSpec()
                },
                ValidationPolicy = new DslValidationPolicy
                {
                    Mode = "strict"
                }
            };

            var res = new DslSelectionExportResult { Document = doc };
            if (selectedIds == null)
            {
                res.Json = DslJsonCodec.SerializeDocument(doc);
                return res;
            }

            var seenGridIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenConnectionGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var handleToNodeId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var pendingConnections = new List<Tuple<string, StoredConnectionRecord>>();

            int structureSeq = 1;
            int connectionSeq = 1;

            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in selectedIds)
                {
                    if (id.IsNull || id.IsErased || !id.IsValid) continue;
                    Entity ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null)
                    {
                        res.SkippedEntityCount++;
                        continue;
                    }

                    // 1. 尝试读取轴网放置参数（AxisGridStorage）
                    if (AxisGridStorage.TryReadPlacedParams(tr, ent, out AxisGridParams gridParams, out string gridId) &&
                        gridParams != null)
                    {
                        string key = string.IsNullOrWhiteSpace(gridId) ? $"GRID-EXP-{seenGridIds.Count + 1:D2}" : gridId.Trim();
                        if (seenGridIds.Add(key))
                        {
                            DslAxisGridSpec gridSpec = DslRoundTripVerifier.FromAxisGridParams(key, gridParams);
                            if (gridSpec != null)
                            {
                                doc.AxisGrids.Add(gridSpec);
                                res.ExportedAxisGridCount++;
                            }
                        }
                        continue;
                    }

                    // 2. 尝试读取深化节点存储记录（ConnectionDataStorage）
                    if (ConnectionDataStorage.TryReadConnectionData(tr, ent, out StoredConnectionRecord connRec) &&
                        connRec != null && connRec.Input != null)
                    {
                        string grpKey = !string.IsNullOrWhiteSpace(connRec.GroupName)
                            ? connRec.GroupName.Trim()
                            : ent.Handle.ToString().ToUpperInvariant();
                        if (seenConnectionGroups.Add(grpKey))
                        {
                            string nodeId = !string.IsNullOrWhiteSpace(connRec.Input.ConnectionId)
                                ? connRec.Input.ConnectionId.Trim()
                                : $"CN-EXP-{connectionSeq:D2}";
                            connectionSeq++;
                            pendingConnections.Add(Tuple.Create(nodeId, connRec));
                        }
                        continue;
                    }

                    // 3. 尝试读取参数化钢结构构件（SteelDataStorage）
                    if (SteelDataStorage.TryReadParams(ent, out SteelStructureParams sp) && sp != null)
                    {
                        string nodeId = !string.IsNullOrWhiteSpace(sp.Tag)
                            ? $"{sp.Tag.Trim()}-{structureSeq:D2}"
                            : $"ST-EXP-{structureSeq:D2}";
                        structureSeq++;

                        string handleHex = ent.Handle.ToString().ToUpperInvariant();
                        handleToNodeId[handleHex] = nodeId;

                        doc.Structures.Add(MapSteelParamsToDslStructure(nodeId, sp));
                        res.ExportedStructureCount++;
                        continue;
                    }

                    res.SkippedEntityCount++;
                }

                tr.Commit();
            }

            // 将连接节点的 MainHandle / SecondaryHandle 反查为同批导出的 dslNodeId（如有）
            for (int i = 0; i < pendingConnections.Count; i++)
            {
                string nodeId = pendingConnections[i].Item1;
                StoredConnectionRecord rec = pendingConnections[i].Item2;

                string mainRef = null;
                if (!string.IsNullOrWhiteSpace(rec.MainHandle))
                    handleToNodeId.TryGetValue(rec.MainHandle.Trim().ToUpperInvariant(), out mainRef);

                string secRef = null;
                if (!string.IsNullOrWhiteSpace(rec.SecondaryHandle))
                    handleToNodeId.TryGetValue(rec.SecondaryHandle.Trim().ToUpperInvariant(), out secRef);

                DslConnectionSpec connSpec = DslRoundTripVerifier.FromConnectionInput(
                    nodeId,
                    rec.Input,
                    rec.Origin.X,
                    rec.Origin.Y,
                    rec.Origin.Z,
                    new[] { rec.MainAxis.X, rec.MainAxis.Y, rec.MainAxis.Z },
                    new[] { rec.SecondaryAxis.X, rec.SecondaryAxis.Y, rec.SecondaryAxis.Z },
                    mainRef,
                    secRef);

                if (connSpec != null)
                {
                    doc.Connections.Add(connSpec);
                    res.ExportedConnectionCount++;
                }
            }

            res.Json = DslJsonCodec.SerializeDocument(doc);
            return res;
        }

        private static DslStructureSpec MapSteelParamsToDslStructure(string nodeId, SteelStructureParams sp)
        {
            double rotationDeg = sp.RotationRad * 180.0 / Math.PI;
            return new DslStructureSpec
            {
                Id = nodeId,
                Tag = string.IsNullOrWhiteSpace(sp.Tag) ? nodeId : sp.Tag,
                StructureType = sp.StructureType.ToString(),
                Placement = new DslPlacementSpec
                {
                    Mode = "world",
                    Origin = new List<double> { sp.Origin.X, sp.Origin.Y, sp.Origin.Z },
                    RotationDeg = rotationDeg
                },
                Geometry = new DslStructureGeometrySpec
                {
                    Span = sp.Span,
                    Length = sp.Length,
                    Height = sp.Height,
                    SubHeight = sp.SubHeight,
                    BayCount = sp.BayCount
                },
                Sections = new DslStructureSectionsSpec
                {
                    ColumnSection = sp.ColumnSection,
                    BeamSection = sp.BeamSection,
                    BraceSection = sp.BraceSection
                },
                Material = sp.Material,
                Options = new DslStructureOptionsSpec
                {
                    SectionAlign = sp.SectionAlign.ToString(),
                    SectionOrientation = sp.SectionOrientation.ToString(),
                    PlanAlign = sp.PlanAlign.ToString()
                }
            };
        }
    }
}
