using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>语义校验与默认值展开结果。</summary>
    public sealed class DslSemanticResult
    {
        public DslDocument HydratedDocument { get; set; }
        public Dictionary<string, AxisGridParams> ResolvedAxisGrids { get; } = new Dictionary<string, AxisGridParams>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, DslWorldPoint> ResolvedPlacements { get; } = new Dictionary<string, DslWorldPoint>(StringComparer.OrdinalIgnoreCase);
        public List<DslDiagnostic> Diagnostics { get; } = new List<DslDiagnostic>();

        public bool IsValid
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == CheckSeverity.Fail) return false;
                }
                return HydratedDocument != null;
            }
        }
    }

    /// <summary>
    /// DSL 语义校验器：完全复用 ComponentStandardRegistry、SectionCatalogService.TryFindByName、
    /// BoltCatalogService.GetByDesignation、AxisGridParams.Validate 与 AxisGridPlanner.Build。
    /// </summary>
    public static class DslSemanticValidator
    {
        public static DslSemanticResult ValidateAndHydrate(DslDocument rawDocument)
        {
            var result = new DslSemanticResult();
            if (rawDocument == null)
            {
                result.Diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-SEM-000",
                    Severity = CheckSeverity.Fail,
                    Path = "$",
                    Message = "输入 DslDocument 不能为空。"
                });
                return result;
            }

            DslDocument doc = DslDefaultHydrator.Hydrate(rawDocument);
            result.HydratedDocument = doc;

            bool allowSectionFallback = doc.ValidationPolicy != null &&
                                        doc.ValidationPolicy.AllowSectionFallback.GetValueOrDefault(false);

            // 1. 校验并构建全部轴网（复用 AxisGridParams.Validate + AxisGridPlanner.Build）
            for (int i = 0; i < doc.AxisGrids.Count; i++)
            {
                var g = doc.AxisGrids[i];
                string path = $"$.axisGrids[{i}]";
                AxisGridParams gridParams = BuildAxisGridParams(g, path, result.Diagnostics);
                if (gridParams == null) continue;

                string err = gridParams.Validate();
                if (!string.IsNullOrEmpty(err))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GRID-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = g.Id ?? string.Empty,
                        Path = path,
                        Message = $"轴网 {g.Id} 参数校验失败：{err}"
                    });
                    continue;
                }

                // 验证规划器可无异常生成几何
                AxisGridPlanner.Build(gridParams);
                result.ResolvedAxisGrids[g.Id.Trim()] = gridParams;
            }

            // 2. 校验轴网联动建模配置
            for (int i = 0; i < doc.GridModelings.Count; i++)
            {
                var gm = doc.GridModelings[i];
                string path = $"$.gridModelings[{i}]";
                if (gm == null) continue;

                if (string.IsNullOrWhiteSpace(gm.GridId) || !result.ResolvedAxisGrids.ContainsKey(gm.GridId.Trim()))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GM-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id ?? string.Empty,
                        Path = path + ".gridId",
                        Message = $"轴网联动建模 {gm.Id} 引用的轴网 {gm.GridId} 未通过校验或不存在。"
                    });
                }

                string kind = (gm.Kind ?? string.Empty).Trim();
                if (!string.Equals(kind, "Columns", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Beams", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Platform", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(kind, "Braces", StringComparison.OrdinalIgnoreCase))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-GM-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = gm.Id ?? string.Empty,
                        Path = path + ".kind",
                        Message = $"不支持的轴网联动类型：{gm.Kind}（仅支持 Columns / Beams / Platform / Braces）。"
                    });
                }

                if (gm.Options != null)
                {
                    ValidateSectionIfPresent(gm.Options.SectionName, gm.Id, path + ".options.sectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.CornerSectionName, gm.Id, path + ".options.cornerSectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.EdgeSectionName, gm.Id, path + ".options.edgeSectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.PrimarySectionName, gm.Id, path + ".options.primarySectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.SecondarySectionName, gm.Id, path + ".options.secondarySectionName", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(gm.Options.HandrailSectionName, gm.Id, path + ".options.handrailSectionName", allowSectionFallback, result.Diagnostics);
                }
            }

            // 3. 校验全部参数化构件
            for (int i = 0; i < doc.Structures.Count; i++)
            {
                var st = doc.Structures[i];
                string path = $"$.structures[{i}]";
                if (st == null) continue;

                if (!TryParseEnumStrict(st.StructureType, out ParametricStructureType stType))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-STRUCT-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".structureType",
                        Message = $"未知的参数化构件类型：\"{st.StructureType}\"。",
                        Suggestion = "请从 capability-index.json 中选择有效的 ParametricStructureType 枚举名。"
                    });
                    continue;
                }

                StandardCatalogEntry entry = ComponentStandardRegistry.GetByStructureType(stType);
                if (entry == null)
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-STRUCT-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".structureType",
                        Message = $"构件类型 {stType} 未在 ComponentStandardRegistry 中登记。"
                    });
                }

                if (st.Sections != null)
                {
                    ValidateSectionIfPresent(st.Sections.ColumnSection, st.Id, path + ".sections.columnSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(st.Sections.BeamSection, st.Id, path + ".sections.beamSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(st.Sections.BraceSection, st.Id, path + ".sections.braceSection", allowSectionFallback, result.Diagnostics);
                }

                if (!DslPlacementResolver.TryResolve(st.Placement, result.ResolvedAxisGrids, out DslWorldPoint wp, out string placeErr))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-PLACE-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = st.Id ?? string.Empty,
                        Path = path + ".placement",
                        Message = placeErr
                    });
                }
                else if (!string.IsNullOrWhiteSpace(st.Id))
                {
                    result.ResolvedPlacements[st.Id.Trim()] = wp;
                }
            }

            // 4. 校验全部深化节点
            for (int i = 0; i < doc.Connections.Count; i++)
            {
                var cn = doc.Connections[i];
                string path = $"$.connections[{i}]";
                if (cn == null) continue;

                if (!TryParseEnumStrict(cn.ConnectionType, out ConnectionType connType))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-CONN-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".connectionType",
                        Message = $"未知的深化节点类型：\"{cn.ConnectionType}\"。",
                        Suggestion = "请从 capability-index.json 中选择有效的 ConnectionType 枚举名。"
                    });
                    continue;
                }

                StandardCatalogEntry entry = ComponentStandardRegistry.GetByConnectionType(connType);
                if (entry == null)
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-CONN-002",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".connectionType",
                        Message = $"节点类型 {connType} 未在 ComponentStandardRegistry 中登记。"
                    });
                }

                if (cn.Members != null)
                {
                    ValidateSectionIfPresent(cn.Members.MainSection, cn.Id, path + ".members.mainSection", allowSectionFallback, result.Diagnostics);
                    ValidateSectionIfPresent(cn.Members.SecondarySection, cn.Id, path + ".members.secondarySection", allowSectionFallback, result.Diagnostics);
                }

                if (cn.Detailing != null && !string.IsNullOrWhiteSpace(cn.Detailing.BoltDesignation))
                {
                    var bolt = BoltCatalogService.GetByDesignation(cn.Detailing.BoltDesignation.Trim());
                    if (bolt == null)
                    {
                        var allBolts = BoltCatalogService.GetAll().Select(b => b.Designation).Take(8);
                        result.Diagnostics.Add(new DslDiagnostic
                        {
                            Code = "DSL-BOLT-001",
                            Severity = CheckSeverity.Fail,
                            NodeId = cn.Id ?? string.Empty,
                            Path = path + ".detailing.boltDesignation",
                            Message = $"螺栓规格 \"{cn.Detailing.BoltDesignation}\" 不在标准螺栓库中（共 {BoltCatalogService.GetAll().Count} 条）。",
                            Suggestion = "可选规格示例：" + string.Join(", ", allBolts)
                        });
                    }
                }

                if (cn.Frame != null)
                {
                    ValidateAxisVector(cn.Frame.MainAxis, cn.Id, path + ".frame.mainAxis", result.Diagnostics);
                    ValidateAxisVector(cn.Frame.SecondaryAxis, cn.Id, path + ".frame.secondaryAxis", result.Diagnostics);
                }

                if (!DslPlacementResolver.TryResolve(cn.Placement, result.ResolvedAxisGrids, out DslWorldPoint wp, out string placeErr))
                {
                    result.Diagnostics.Add(new DslDiagnostic
                    {
                        Code = "DSL-PLACE-001",
                        Severity = CheckSeverity.Fail,
                        NodeId = cn.Id ?? string.Empty,
                        Path = path + ".placement",
                        Message = placeErr
                    });
                }
                else if (!string.IsNullOrWhiteSpace(cn.Id))
                {
                    result.ResolvedPlacements[cn.Id.Trim()] = wp;
                }
            }

            return result;
        }

        private static AxisGridParams BuildAxisGridParams(DslAxisGridSpec spec, string path, List<DslDiagnostic> diagnostics)
        {
            if (spec == null) return null;

            if (!TryParseEnumStrict(spec.Mode ?? "TwoDimensional", out AxisGridMode mode))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-002",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".mode",
                    Message = $"无效的轴网模式：{spec.Mode}（仅支持 TwoDimensional / ThreeDimensional）。"
                });
                return null;
            }

            if (!TryParseEnumStrict(spec.YAxis?.LabelMode ?? "Numeric", out AxisGridLabelMode yLabelMode))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-003",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".yAxis.labelMode",
                    Message = $"无效的 Y 轴编号方式：{spec.YAxis?.LabelMode}（仅支持 Numeric / Alphabetic）。"
                });
                return null;
            }

            if (!TryParseEnumStrict(spec.SlopeDirection ?? "AlongX", out AxisGridSlopeDirection slopeDir))
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-GRID-004",
                    Severity = CheckSeverity.Fail,
                    NodeId = spec.Id ?? string.Empty,
                    Path = path + ".slopeDirection",
                    Message = $"无效的坡度方向：{spec.SlopeDirection}（仅支持 AlongX / AlongY）。"
                });
                return null;
            }

            var p = new AxisGridParams
            {
                Mode = mode,
                OriginX = spec.Origin != null && spec.Origin.Count > 0 ? spec.Origin[0] : 0.0,
                OriginY = spec.Origin != null && spec.Origin.Count > 1 ? spec.Origin[1] : 0.0,
                OriginZ = spec.Origin != null && spec.Origin.Count > 2 ? spec.Origin[2] : 0.0,
                XStartNumber = spec.XAxis?.StartNumber ?? 1,
                XNumberStep = spec.XAxis?.Step ?? 1,
                XNumberDigits = spec.XAxis?.Digits ?? 1,
                XSpacings = spec.XAxis?.Spacings != null ? new List<double>(spec.XAxis.Spacings) : new List<double>(),
                YLabelMode = yLabelMode,
                YStartNumber = spec.YAxis?.StartNumber ?? 1,
                YNumberDigits = spec.YAxis?.Digits ?? 1,
                YStartLetter = spec.YAxis?.StartLetter ?? "A",
                YNumberStep = spec.YAxis?.Step ?? 1,
                YSkipIoZ = spec.YAxis?.SkipIoZ ?? true,
                YSpacings = spec.YAxis?.Spacings != null ? new List<double>(spec.YAxis.Spacings) : new List<double>(),
                Levels = spec.Levels != null ? new List<double>(spec.Levels) : new List<double>(),
                LevelLabels = spec.LevelLabels != null ? new List<string>(spec.LevelLabels) : new List<string>(),
                SlopePercent = spec.SlopePercent ?? 0.0,
                SlopeDirection = slopeDir,
                DrawBubbles = spec.DrawBubbles ?? true,
                BubbleRadius = spec.BubbleRadius ?? 400.0,
                LabelTextHeight = spec.LabelTextHeight ?? 250.0,
                Extension = spec.Extension ?? 1000.0
            };

            return p;
        }

        private static void ValidateSectionIfPresent(
            string sectionName,
            string nodeId,
            string path,
            bool allowFallback,
            List<DslDiagnostic> diagnostics)
        {
            if (string.IsNullOrWhiteSpace(sectionName)) return;

            string trimmed = sectionName.Trim();
            SectionProfile found = SectionCatalogService.TryFindByName(trimmed);
            if (found != null) return;

            var suggestions = SuggestSimilarSections(trimmed, 5);
            diagnostics.Add(new DslDiagnostic
            {
                Code = "DSL-SEC-001",
                Severity = allowFallback ? CheckSeverity.Warning : CheckSeverity.Fail,
                NodeId = nodeId ?? string.Empty,
                Path = path,
                Message = $"型钢截面 \"{trimmed}\" 不存在于标准型钢库中（共 {SectionCatalogService.GetAllSections().Count} 条）。",
                Suggestion = suggestions.Count > 0
                    ? "候选相近规格：" + string.Join(", ", suggestions)
                    : "请从 catalog-sections.compact.json 中选择标准型钢代号。"
            });
        }

        private static List<string> SuggestSimilarSections(string query, int limit)
        {
            var allNames = SectionCatalogService.GetAllNames();
            string prefix = new string(query.TakeWhile(char.IsLetter).ToArray());
            var matches = new List<string>();
            if (!string.IsNullOrEmpty(prefix))
            {
                for (int i = 0; i < allNames.Count && matches.Count < limit; i++)
                {
                    if (allNames[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        matches.Add(allNames[i]);
                }
            }
            return matches;
        }

        private static void ValidateAxisVector(List<double> vec, string nodeId, string path, List<DslDiagnostic> diagnostics)
        {
            if (vec == null || vec.Count != 3)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VEC-001",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = "方向向量必须为包含 3 个数值的数组 [x, y, z]。"
                });
                return;
            }

            double normSq = vec[0] * vec[0] + vec[1] * vec[1] + vec[2] * vec[2];
            if (normSq < 1e-12)
            {
                diagnostics.Add(new DslDiagnostic
                {
                    Code = "DSL-VEC-002",
                    Severity = CheckSeverity.Fail,
                    NodeId = nodeId ?? string.Empty,
                    Path = path,
                    Message = "方向向量不能为零向量 [0, 0, 0]。"
                });
            }
        }

        internal static bool TryParseEnumStrict<TEnum>(string text, out TEnum value) where TEnum : struct
        {
            value = default(TEnum);
            if (string.IsNullOrWhiteSpace(text)) return false;
            string trimmed = text.Trim();
            // 禁止纯数字字符串绕过枚举名校验
            if (int.TryParse(trimmed, out _)) return false;
            return Enum.TryParse(trimmed, true, out value) && Enum.IsDefined(typeof(TEnum), value);
        }
    }
}
