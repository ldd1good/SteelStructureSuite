using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>Phase 2 DSL 命令常量表（与 ComponentStandardRegistry 保持 1:1 一致）。</summary>
    public static class DslCommandNames
    {
        public const string Apply = "SS_DSL_APPLY";
        public const string DryRun = "SS_DSL_DRYRUN";
        public const string ExportCapability = "SS_DSL_EXPORT_CAP";
        public const string NodTraceDictionaryName = "SS_DSL_TRACE_V1";
    }

    /// <summary>单个 DSL 节点在运行期绑定到的 CAD 句柄集合（无 AutoCAD 依赖，可无头单测）。</summary>
    public sealed class DslSymbolBinding
    {
        public string NodeId { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string PrimaryHandle { get; set; } = string.Empty;
        public string GridId { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public List<string> Handles { get; } = new List<string>();
    }

    /// <summary>
    /// DSL 运行时符号表（无头核心）：
    /// 维护 dslNodeId → 主句柄/实体句柄集合/轴网 ID 的映射，供下游深化节点注入 mainHandle / secondaryHandle，
    /// 以及供组合编组与事务失败回滚使用。
    /// </summary>
    public sealed class DslExecutionSymbolTable
    {
        private readonly Dictionary<string, DslSymbolBinding> _bindings =
            new Dictionary<string, DslSymbolBinding>(StringComparer.OrdinalIgnoreCase);

        private readonly List<string> _orderedCreatedHandles = new List<string>();
        private readonly HashSet<string> _createdHandleSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public int Count => _bindings.Count;

        public IReadOnlyCollection<DslSymbolBinding> Bindings => _bindings.Values;

        public void RegisterGrid(string nodeId, string gridId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return;
            string key = nodeId.Trim();
            _bindings[key] = new DslSymbolBinding
            {
                NodeId = key,
                Kind = "AxisGrid",
                GridId = (gridId ?? key).Trim()
            };
        }

        public void RegisterEntity(string nodeId, string kind, string handleHex, string groupName = null)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return;
            var list = string.IsNullOrWhiteSpace(handleHex)
                ? new List<string>()
                : new List<string> { handleHex };
            RegisterEntities(nodeId, kind, list, groupName);
        }

        public void RegisterEntities(string nodeId, string kind, IEnumerable<string> handleHexList, string groupName = null)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return;
            string key = nodeId.Trim();

            if (!_bindings.TryGetValue(key, out DslSymbolBinding binding))
            {
                binding = new DslSymbolBinding
                {
                    NodeId = key,
                    Kind = kind ?? string.Empty
                };
                _bindings[key] = binding;
            }
            else if (!string.IsNullOrWhiteSpace(kind))
            {
                binding.Kind = kind;
            }

            if (!string.IsNullOrWhiteSpace(groupName))
                binding.GroupName = groupName.Trim();

            if (handleHexList != null)
            {
                foreach (string raw in handleHexList)
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string norm = raw.Trim().ToUpperInvariant();
                    if (!binding.Handles.Contains(norm, StringComparer.OrdinalIgnoreCase))
                        binding.Handles.Add(norm);
                    if (string.IsNullOrEmpty(binding.PrimaryHandle))
                        binding.PrimaryHandle = norm;
                    if (_createdHandleSet.Add(norm))
                        _orderedCreatedHandles.Add(norm);
                }
            }
        }

        public bool TryGetBinding(string nodeId, out DslSymbolBinding binding)
        {
            binding = null;
            if (string.IsNullOrWhiteSpace(nodeId)) return false;
            return _bindings.TryGetValue(nodeId.Trim(), out binding);
        }

        public string TryGetPrimaryHandle(string nodeId)
        {
            return TryGetBinding(nodeId, out DslSymbolBinding binding)
                ? (binding.PrimaryHandle ?? string.Empty)
                : string.Empty;
        }

        public IReadOnlyList<string> GetHandles(string nodeId)
        {
            return TryGetBinding(nodeId, out DslSymbolBinding binding)
                ? binding.Handles
                : (IReadOnlyList<string>)Array.Empty<string>();
        }

        /// <summary>解析下游深化节点的 mainRef / secondaryRef 为对应主句柄。</summary>
        public void ResolveConnectionMemberHandles(
            string mainRefNodeId,
            string secondaryRefNodeId,
            out string mainHandle,
            out string secondaryHandle)
        {
            mainHandle = TryGetPrimaryHandle(mainRefNodeId);
            secondaryHandle = TryGetPrimaryHandle(secondaryRefNodeId);
        }

        /// <summary>按 LIFO 逆序返回全部已创建句柄（供原子回滚清理）。</summary>
        public List<string> GetAllCreatedHandlesReversed()
        {
            var reversed = new List<string>(_orderedCreatedHandles.Count);
            for (int i = _orderedCreatedHandles.Count - 1; i >= 0; i--)
                reversed.Add(_orderedCreatedHandles[i]);
            return reversed;
        }
    }

    /// <summary>回滚账本条目类型。</summary>
    public enum DslRollbackActionKind
    {
        AxisGrid = 0,
        GridMembers = 1,
        Entities = 2,
        ConnectionGroup = 3,
        AssemblyGroup = 4
    }

    /// <summary>单步可回滚记录。</summary>
    public sealed class DslRollbackEntry
    {
        public string OpId { get; set; } = string.Empty;
        public string NodeId { get; set; } = string.Empty;
        public DslRollbackActionKind Kind { get; set; }
        public string GridId { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty;
        public List<string> Handles { get; } = new List<string>();
    }

    /// <summary>
    /// DSL 事务原子回滚账本（无头可测）：
    /// 记录每一步已提交的 CAD 资源，在任意步骤失败时按严格 LIFO 逆序生成回滚计划。
    /// </summary>
    public sealed class DslRollbackLedger
    {
        private readonly List<DslRollbackEntry> _entries = new List<DslRollbackEntry>();

        public int EntryCount => _entries.Count;
        public bool RolledBack { get; set; }
        public List<string> RollbackNotes { get; } = new List<string>();
        public List<string> RollbackErrors { get; } = new List<string>();

        public void RecordAxisGrid(string opId, string nodeId, string gridId)
        {
            _entries.Add(new DslRollbackEntry
            {
                OpId = opId ?? string.Empty,
                NodeId = nodeId ?? string.Empty,
                Kind = DslRollbackActionKind.AxisGrid,
                GridId = gridId ?? string.Empty
            });
        }

        public void RecordGridMembers(string opId, string nodeId, string gridId)
        {
            _entries.Add(new DslRollbackEntry
            {
                OpId = opId ?? string.Empty,
                NodeId = nodeId ?? string.Empty,
                Kind = DslRollbackActionKind.GridMembers,
                GridId = gridId ?? string.Empty
            });
        }

        public void RecordEntities(string opId, string nodeId, IEnumerable<string> handles)
        {
            var entry = new DslRollbackEntry
            {
                OpId = opId ?? string.Empty,
                NodeId = nodeId ?? string.Empty,
                Kind = DslRollbackActionKind.Entities
            };
            if (handles != null)
            {
                foreach (string h in handles)
                {
                    if (!string.IsNullOrWhiteSpace(h))
                        entry.Handles.Add(h.Trim().ToUpperInvariant());
                }
            }
            _entries.Add(entry);
        }

        public void RecordConnectionGroup(string opId, string nodeId, string groupName, IEnumerable<string> handles)
        {
            var entry = new DslRollbackEntry
            {
                OpId = opId ?? string.Empty,
                NodeId = nodeId ?? string.Empty,
                Kind = DslRollbackActionKind.ConnectionGroup,
                GroupName = groupName ?? string.Empty
            };
            if (handles != null)
            {
                foreach (string h in handles)
                {
                    if (!string.IsNullOrWhiteSpace(h))
                        entry.Handles.Add(h.Trim().ToUpperInvariant());
                }
            }
            _entries.Add(entry);
        }

        public void RecordAssemblyGroup(string opId, string nodeId, string groupName)
        {
            _entries.Add(new DslRollbackEntry
            {
                OpId = opId ?? string.Empty,
                NodeId = nodeId ?? string.Empty,
                Kind = DslRollbackActionKind.AssemblyGroup,
                GroupName = groupName ?? string.Empty
            });
        }

        /// <summary>生成严格 LIFO 逆序回滚步骤列表（先删下游节点/构件，最后删上游轴网）。</summary>
        public List<DslRollbackEntry> BuildRollbackPlan()
        {
            var plan = new List<DslRollbackEntry>(_entries.Count);
            for (int i = _entries.Count - 1; i >= 0; i--)
                plan.Add(_entries[i]);
            return plan;
        }
    }

    /// <summary>只读 NOD 溯源条目（写入 SS_DSL_TRACE_V1，绝不改动既有实体 XData 格式）。</summary>
    [DataContract]
    public sealed class DslTraceMappingItem
    {
        [DataMember(Name = "nodeId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("nodeId")]
#endif
        public string NodeId { get; set; } = string.Empty;

        [DataMember(Name = "kind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kind")]
#endif
        public string Kind { get; set; } = string.Empty;

        [DataMember(Name = "primaryHandle")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("primaryHandle")]
#endif
        public string PrimaryHandle { get; set; } = string.Empty;

        [DataMember(Name = "gridId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridId")]
#endif
        public string GridId { get; set; }

        [DataMember(Name = "handleCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("handleCount")]
#endif
        public int HandleCount { get; set; }
    }

    /// <summary>只读 NOD 溯源记录（SS_DSL_TRACE_V1）。</summary>
    [DataContract]
    public sealed class DslTraceRecord
    {
        [DataMember(Name = "schema")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("schema")]
#endif
        public string Schema { get; set; } = DslCommandNames.NodTraceDictionaryName;

        [DataMember(Name = "planId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("planId")]
#endif
        public string PlanId { get; set; } = string.Empty;

        [DataMember(Name = "dslVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslVersion")]
#endif
        public string DslVersion { get; set; } = "1.0.0";

        [DataMember(Name = "dslSha256")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslSha256")]
#endif
        public string DslSha256 { get; set; } = string.Empty;

        [DataMember(Name = "executedAtUtc")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("executedAtUtc")]
#endif
        public string ExecutedAtUtc { get; set; } = string.Empty;

        [DataMember(Name = "mappings")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mappings")]
#endif
        public List<DslTraceMappingItem> Mappings { get; set; } = new List<DslTraceMappingItem>();
    }

    /// <summary>SS_DSL_TRACE_V1 哈希计算与 NOD XRecord 行序列化工具（无头可测）。</summary>
    public static class DslTraceSerializer
    {
        public static string ComputeSha256Hex(string content)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(content ?? string.Empty);
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        public static DslTraceRecord BuildTraceRecord(
            ModelingExecutionPlan plan,
            DslExecutionSymbolTable symbolTable,
            string sourceDslJson,
            DateTime? executedAtUtc = null)
        {
            var rec = new DslTraceRecord
            {
                Schema = DslCommandNames.NodTraceDictionaryName,
                PlanId = plan?.PlanId ?? Guid.NewGuid().ToString("N"),
                DslVersion = plan?.DslVersion ?? "1.0.0",
                DslSha256 = ComputeSha256Hex(sourceDslJson ?? string.Empty),
                ExecutedAtUtc = (executedAtUtc ?? DateTime.UtcNow).ToString("O", CultureInfo.InvariantCulture)
            };

            if (symbolTable != null)
            {
                foreach (var b in symbolTable.Bindings.OrderBy(x => x.NodeId, StringComparer.OrdinalIgnoreCase))
                {
                    rec.Mappings.Add(new DslTraceMappingItem
                    {
                        NodeId = b.NodeId,
                        Kind = b.Kind,
                        PrimaryHandle = b.PrimaryHandle ?? string.Empty,
                        GridId = string.IsNullOrWhiteSpace(b.GridId) ? null : b.GridId,
                        HandleCount = b.Handles.Count
                    });
                }
            }

            return rec;
        }

        /// <summary>将溯源记录编码为 NOD XRecord 安全的纯文本行（每行单条，避免单字符串超过 DXF 255 字节限制）。</summary>
        public static List<string> FormatNodRows(DslTraceRecord record)
        {
            var rows = new List<string>();
            if (record == null) return rows;

            rows.Add($"META\t{record.Schema}\t{record.PlanId}\t{record.DslVersion}\t{record.DslSha256}\t{record.ExecutedAtUtc}");
            if (record.Mappings != null)
            {
                for (int i = 0; i < record.Mappings.Count; i++)
                {
                    var m = record.Mappings[i];
                    if (m == null) continue;
                    rows.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "MAP\t{0}\t{1}\t{2}\t{3}\t{4}",
                        SanitizeCell(m.NodeId),
                        SanitizeCell(m.Kind),
                        SanitizeCell(m.PrimaryHandle),
                        SanitizeCell(m.GridId),
                        m.HandleCount));
                }
            }

            return rows;
        }

        /// <summary>从 NOD XRecord 纯文本行反序列化溯源记录。</summary>
        public static DslTraceRecord ParseNodRows(IEnumerable<string> rows)
        {
            if (rows == null) return null;
            DslTraceRecord rec = null;

            foreach (string line in rows)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] parts = line.Split(new[] { '\t' }, StringSplitOptions.None);
                if (parts.Length == 0) continue;

                if (parts[0] == "META" && parts.Length >= 6)
                {
                    rec = new DslTraceRecord
                    {
                        Schema = parts[1],
                        PlanId = parts[2],
                        DslVersion = parts[3],
                        DslSha256 = parts[4],
                        ExecutedAtUtc = parts[5]
                    };
                }
                else if (parts[0] == "MAP" && parts.Length >= 6)
                {
                    if (rec == null) rec = new DslTraceRecord();
                    int.TryParse(parts[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cnt);
                    rec.Mappings.Add(new DslTraceMappingItem
                    {
                        NodeId = parts[1],
                        Kind = parts[2],
                        PrimaryHandle = parts[3],
                        GridId = string.IsNullOrWhiteSpace(parts[4]) ? null : parts[4],
                        HandleCount = cnt
                    });
                }
            }

            return rec;
        }

        private static string SanitizeCell(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            return value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
        }
    }

    /// <summary>DSL CAD 执行器返回的结构化执行结果。</summary>
    public sealed class DslExecutionResult
    {
        public bool Success { get; set; }
        public bool RolledBack { get; set; }
        public string PlanId { get; set; } = string.Empty;
        public string DslSha256 { get; set; } = string.Empty;
        public int ExecutedOpCount { get; set; }
        public int CreatedGridCount { get; set; }
        public int CreatedGridMemberCount { get; set; }
        public int CreatedStructureCount { get; set; }
        public int CreatedConnectionCount { get; set; }
        public int AssignedGroupCount { get; set; }
        public int CreatedEntityCount { get; set; }
        public string FailedOpId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public DslExecutionSymbolTable SymbolTable { get; } = new DslExecutionSymbolTable();
        public DslRollbackLedger RollbackLedger { get; } = new DslRollbackLedger();
        public DslTraceRecord TraceRecord { get; set; }
    }
}
