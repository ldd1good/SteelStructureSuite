using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Dsl;

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// SteelStructureDSL v1.0 解析器：反序列化 JSON 并完成版本契约、节点 ID 唯一性与引用完整性校验。
    /// </summary>
    public static class DslDocumentParser
    {
        public const int SupportedMajorVersion = 1;
        public static readonly Version CurrentSuiteVersion = new Version(2, 4, 0);

        public static DslParseResult Parse(string json)
        {
            var result = new DslParseResult();
            if (string.IsNullOrWhiteSpace(json))
            {
                result.Diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-PARSE-001",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "DSL JSON 内容不能为空。",
                    Suggestion = "请提供符合 SteelStructureDSL v1.0 规范的完整 JSON 文档。"
                });
                return result;
            }

            DslDocument doc;
            try
            {
                doc = DslJsonCodec.DeserializeDocument(json);
            }
            catch (Exception ex)
            {
                result.Diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-PARSE-002",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "DSL JSON 语法或字段类型解析失败：" + ex.Message,
                    Suggestion = "请检查 JSON 括号闭合、引号、逗号与数值类型是否合法。"
                });
                return result;
            }

            if (doc == null)
            {
                result.Diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-PARSE-003",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "DSL JSON 反序列化结果为空对象。"
                });
                return result;
            }

            NormalizeNullCollections(doc);
            ValidateVersion(doc, result.Diagnostics);
            ValidateUnits(doc, result.Diagnostics);
            ValidateIdsAndReferences(doc, result.Diagnostics);

            result.Document = doc;
            return result;
        }

        private static void NormalizeNullCollections(DslDocument doc)
        {
            if (doc.AxisGrids == null) doc.AxisGrids = new List<DslAxisGridSpec>();
            if (doc.GridModelings == null) doc.GridModelings = new List<DslGridModelingSpec>();
            if (doc.Structures == null) doc.Structures = new List<DslStructureSpec>();
            if (doc.Connections == null) doc.Connections = new List<DslConnectionSpec>();
            if (doc.AssemblyGroups == null) doc.AssemblyGroups = new List<DslAssemblyGroupSpec>();
        }


        private static void ValidateUnits(DslDocument doc, List<DslDiagnostic> diagnostics)
        {
            var u = doc.Metadata?.Units;
            if (u == null) return;
            CheckUnit(u.Length, "mm", "$.metadata.units.length", diagnostics);
            CheckUnit(u.Angle, "deg", "$.metadata.units.angle", diagnostics);
            CheckUnit(u.Force, "kN", "$.metadata.units.force", diagnostics);
            CheckUnit(u.Moment, "kN*m", "$.metadata.units.moment", diagnostics);
        }

        private static void CheckUnit(string actual, string expected, string path, List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(actual)) return;
            if (!string.Equals(actual.Trim(), expected, StringComparison.OrdinalIgnoreCase))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Severity = CheckSeverity.Fail,
                    Code = "DSL-UNIT-001",
                    Path = path,
                    Message = $"不支持的单位 \"{actual}\"，DSL v1.0 仅支持标准单位 \"{expected}\"。"
                });
            }
        }

        private static void ValidateVersion(DslDocument doc, List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(doc.DslVersion))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VER-001",
                    Severity = CheckSeverity.Fail,
                    Path = "$.dslVersion",
                    Message = "缺少必填字段 dslVersion。",
                    Suggestion = "请指定 dslVersion，例如 \"1.0.0\"。"
                });
            }
            else if (!TryParseSemVer(doc.DslVersion, out Version parsedDsl))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VER-002",
                    Severity = CheckSeverity.Fail,
                    Path = "$.dslVersion",
                    Message = $"dslVersion 格式无效：{doc.DslVersion}。",
                    Suggestion = "请使用语义化版本号（如 \"1.0.0\"）。"
                });
            }
            else if (parsedDsl.Major != SupportedMajorVersion)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VER-003",
                    Severity = CheckSeverity.Fail,
                    Path = "$.dslVersion",
                    Message = $"不支持的 DSL 主版本：{doc.DslVersion}（当前仅支持 {SupportedMajorVersion}.x）。",
                    Suggestion = "请升级 SteelStructureSuite 插件或将 DSL 降级至 1.0.0 格式。"
                });
            }

            if (!string.IsNullOrWhiteSpace(doc.MinSuiteVersion))
            {
                if (!TryParseSemVer(doc.MinSuiteVersion, out Version minSuite))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-VER-004",
                        Severity = CheckSeverity.Fail,
                        Path = "$.minSuiteVersion",
                        Message = $"minSuiteVersion 格式无效：{doc.MinSuiteVersion}。"
                    });
                }
                else if (minSuite > CurrentSuiteVersion)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-VER-005",
                        Severity = CheckSeverity.Fail,
                        Path = "$.minSuiteVersion",
                        Message = $"该 DSL 要求套件版本不低于 {doc.MinSuiteVersion}，当前版本为 {CurrentSuiteVersion}。",
                        Suggestion = "请升级 SteelStructureSuite 至目标版本后再执行。"
                    });
                }
            }
        }

        private static void ValidateIdsAndReferences(DslDocument doc, List<DslDiagnostic> diagnostics)
        {
            var allIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var gridIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var structIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < doc.AxisGrids.Count; i++)
            {
                var g = doc.AxisGrids[i];
                string path = $"$.axisGrids[{i}].id";
                if (g == null || string.IsNullOrWhiteSpace(g.Id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-001",
                        Severity = CheckSeverity.Fail,
                        Path = path,
                        Message = "轴网节点缺少必填 id。"
                    });
                    continue;
                }

                string id = g.Id.Trim();
                if (!allIds.Add(id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = id,
                        Path = path,
                        Message = $"节点 id 重复：{id}。"
                    });
                }
                gridIds.Add(id);
            }

            for (int i = 0; i < doc.GridModelings.Count; i++)
            {
                var gm = doc.GridModelings[i];
                string path = $"$.gridModelings[{i}]";
                if (gm == null || string.IsNullOrWhiteSpace(gm.Id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-001",
                        Severity = CheckSeverity.Fail,
                        Path = path + ".id",
                        Message = "轴网联动建模节点缺少必填 id。"
                    });
                }
                else if (!allIds.Add(gm.Id.Trim()))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id.Trim(),
                        Path = path + ".id",
                        Message = $"节点 id 重复：{gm.Id.Trim()}。"
                    });
                }

                if (gm != null && (string.IsNullOrWhiteSpace(gm.GridId) || !gridIds.Contains(gm.GridId.Trim())))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-REF-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id ?? string.Empty,
                        Path = path + ".gridId",
                        Message = $"轴网联动建模引用了不存在的 gridId：{gm.GridId ?? "(空)"}。",
                        Suggestion = "请确保 gridId 已在 axisGrids 中定义。"
                    });
                }
            }

            for (int i = 0; i < doc.Structures.Count; i++)
            {
                var st = doc.Structures[i];
                string path = $"$.structures[{i}]";
                if (st == null || string.IsNullOrWhiteSpace(st.Id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-001",
                        Severity = CheckSeverity.Fail,
                        Path = path + ".id",
                        Message = "参数化构件节点缺少必填 id。"
                    });
                    continue;
                }

                string id = st.Id.Trim();
                if (!allIds.Add(id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = id,
                        Path = path + ".id",
                        Message = $"节点 id 重复：{id}。"
                    });
                }
                structIds.Add(id);

                ValidatePlacementGridRef(st.Placement, id, path + ".placement", gridIds, diagnostics);
            }

            for (int i = 0; i < doc.Connections.Count; i++)
            {
                var cn = doc.Connections[i];
                string path = $"$.connections[{i}]";
                if (cn == null || string.IsNullOrWhiteSpace(cn.Id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-001",
                        Severity = CheckSeverity.Fail,
                        Path = path + ".id",
                        Message = "深化节点缺少必填 id。"
                    });
                    continue;
                }

                string id = cn.Id.Trim();
                if (!allIds.Add(id))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-ID-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = id,
                        Path = path + ".id",
                        Message = $"节点 id 重复：{id}。"
                    });
                }

                ValidatePlacementGridRef(cn.Placement, id, path + ".placement", gridIds, diagnostics);

                if (cn.Members != null)
                {
                    if (!string.IsNullOrWhiteSpace(cn.Members.MainRef) && !structIds.Contains(cn.Members.MainRef.Trim()))
                    {
                        diagnostics.Add(new DslDiagnostic
                        {
                            Code = "DSL-REF-002",
                            Severity = CheckSeverity.Fail,
                            NodeId = id,
                            Path = path + ".members.mainRef",
                            Message = $"节点 mainRef 引用了不存在的构件 id：{cn.Members.MainRef}。"
                        });
                    }

                    if (!string.IsNullOrWhiteSpace(cn.Members.SecondaryRef) && !structIds.Contains(cn.Members.SecondaryRef.Trim()))
                    {
                        diagnostics.Add(new DslDiagnostic
                        {
                            Code = "DSL-REF-003",
                            Severity = CheckSeverity.Fail,
                            NodeId = id,
                            Path = path + ".members.secondaryRef",
                            Message = $"节点 secondaryRef 引用了不存在的构件 id：{cn.Members.SecondaryRef}。"
                        });
                    }
                }
            }

            for (int i = 0; i < doc.AssemblyGroups.Count; i++)
            {
                var grp = doc.AssemblyGroups[i];
                string path = $"$.assemblyGroups[{i}]";
                if (grp == null || string.IsNullOrWhiteSpace(grp.GroupName))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GRP-001",
                        Severity = CheckSeverity.Fail,
                        Path = path + ".groupName",
                        Message = "组合编组缺少必填 groupName。"
                    });
                    continue;
                }

                if (grp.MemberRefs == null || grp.MemberRefs.Count == 0)
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GRP-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = grp.GroupName,
                        Path = path + ".memberRefs",
                        Message = $"组合编组 {grp.GroupName} 的 memberRefs 不能为空。"
                    });
                    continue;
                }

                for (int m = 0; m < grp.MemberRefs.Count; m++)
                {
                    string mref = grp.MemberRefs[m];
                    if (string.IsNullOrWhiteSpace(mref) || !structIds.Contains(mref.Trim()))
                    {
                        diagnostics.Add(new DslDiagnostic
                        {
                            Code = "DSL-REF-004",
                            Severity = CheckSeverity.Fail,
                            NodeId = grp.GroupName,
                            Path = $"{path}.memberRefs[{m}]",
                            Message = $"组合编组 {grp.GroupName} 引用了不存在的构件 id：{mref ?? "(空)"}。"
                        });
                    }
                }
            }
        }

        private static void ValidatePlacementGridRef(
            DslPlacementSpec placement,
            string nodeId,
            string path,
            HashSet<string> gridIds,
            List<DslDiagnostic> diagnostics)
        {
            if (placement == null) return;
            if (string.Equals(placement.Mode, "gridIntersection", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(placement.GridId) || !gridIds.Contains(placement.GridId.Trim()))
                {
                    diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-REF-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = nodeId,
                        Path = path + ".gridId",
                        Message = $"轴网交点定位引用了不存在的 gridId：{placement.GridId ?? "(空)"}。",
                        Suggestion = "请确保 gridId 已在 axisGrids 中声明。"
                    });
                }
            }
        }

        internal static bool TryParseSemVer(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string cleaned = text.Trim();
            int dash = cleaned.IndexOf('-');
            if (dash > 0) cleaned = cleaned.Substring(0, dash);
            string[] parts = cleaned.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return false;
            if (!int.TryParse(parts[0], out int major) || major < 0) return false;
            if (!int.TryParse(parts[1], out int minor) || minor < 0) return false;
            int patch = 0;
            if (parts.Length == 3 && (!int.TryParse(parts[2], out patch) || patch < 0)) return false;
            version = new Version(major, minor, patch);
            return true;
        }
    }
}
