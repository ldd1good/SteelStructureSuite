using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Dsl
{
    [DataContract]
    public sealed class DslCapabilityBoundDto
    {
        [DataMember(Name = "parameter")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("parameter")]
#endif
        public string Parameter { get; set; }

        [DataMember(Name = "min")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("min")]
#endif
        public double Min { get; set; }

        [DataMember(Name = "max")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("max")]
#endif
        public double Max { get; set; }

        [DataMember(Name = "unit")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("unit")]
#endif
        public string Unit { get; set; }

        [DataMember(Name = "basis")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("basis")]
#endif
        public string Basis { get; set; }
    }

    [DataContract]
    public sealed class DslCapabilityEntryDto
    {
        [DataMember(Name = "key")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("key")]
#endif
        public string Key { get; set; }

        [DataMember(Name = "kind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kind")]
#endif
        public string Kind { get; set; }

        [DataMember(Name = "enumName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enumName")]
#endif
        public string EnumName { get; set; }

        [DataMember(Name = "enumId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enumId")]
#endif
        public int EnumId { get; set; }

        [DataMember(Name = "displayName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("displayName")]
#endif
        public string DisplayName { get; set; }

        [DataMember(Name = "category")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("category")]
#endif
        public string Category { get; set; }

        [DataMember(Name = "subGroup")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("subGroup")]
#endif
        public string SubGroup { get; set; }

        [DataMember(Name = "primaryStandard")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("primaryStandard")]
#endif
        public string PrimaryStandard { get; set; }

        [DataMember(Name = "hasCalculationEngine")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasCalculationEngine")]
#endif
        public bool HasCalculationEngine { get; set; }

        [DataMember(Name = "paramGroups")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("paramGroups")]
#endif
        public List<string> ParamGroups { get; set; } = new List<string>();

        [DataMember(Name = "bounds")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bounds")]
#endif
        public List<DslCapabilityBoundDto> Bounds { get; set; } = new List<DslCapabilityBoundDto>();
    }

    [DataContract]
    public sealed class DslCapabilityIndexDto
    {
        [DataMember(Name = "dslVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslVersion")]
#endif
        public string DslVersion { get; set; } = "1.0.0";

        [DataMember(Name = "suiteVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("suiteVersion")]
#endif
        public string SuiteVersion { get; set; } = "2.4.0";

        [DataMember(Name = "structureCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structureCount")]
#endif
        public int StructureCount { get; set; }

        [DataMember(Name = "connectionCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionCount")]
#endif
        public int ConnectionCount { get; set; }

        [DataMember(Name = "sectionCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionCount")]
#endif
        public int SectionCount { get; set; }

        [DataMember(Name = "boltCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltCount")]
#endif
        public int BoltCount { get; set; }

        [DataMember(Name = "entries")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("entries")]
#endif
        public List<DslCapabilityEntryDto> Entries { get; set; } = new List<DslCapabilityEntryDto>();
    }

    [DataContract]
    public sealed class DslSectionCompactGroupDto
    {
        [DataMember(Name = "shapeType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("shapeType")]
#endif
        public string ShapeType { get; set; }

        [DataMember(Name = "count")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("count")]
#endif
        public int Count { get; set; }

        [DataMember(Name = "designations")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designations")]
#endif
        public List<string> Designations { get; set; } = new List<string>();
    }

    [DataContract]
    public sealed class DslSectionCatalogCompactDto
    {
        [DataMember(Name = "totalCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalCount")]
#endif
        public int TotalCount { get; set; }

        [DataMember(Name = "groups")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("groups")]
#endif
        public List<DslSectionCompactGroupDto> Groups { get; set; } = new List<DslSectionCompactGroupDto>();
    }

    [DataContract]
    public sealed class DslBoltCompactItemDto
    {
        [DataMember(Name = "designation")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designation")]
#endif
        public string Designation { get; set; }

        [DataMember(Name = "standard")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("standard")]
#endif
        public string Standard { get; set; }

        [DataMember(Name = "boltKind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltKind")]
#endif
        public string BoltKind { get; set; }

        [DataMember(Name = "diameterMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public int DiameterMm { get; set; }

        [DataMember(Name = "holeDiameterMm")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("holeDiameterMm")]
#endif
        public double HoleDiameterMm { get; set; }
    }

    [DataContract]
    public sealed class DslBoltCatalogCompactDto
    {
        [DataMember(Name = "totalCount")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("totalCount")]
#endif
        public int TotalCount { get; set; }

        [DataMember(Name = "bolts")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bolts")]
#endif
        public List<DslBoltCompactItemDto> Bolts { get; set; } = new List<DslBoltCompactItemDto>();
    }

    public sealed class DslCatalogExportSummary
    {
        public string OutputDirectory { get; set; } = string.Empty;
        public string CapabilityIndexPath { get; set; } = string.Empty;
        public string SectionsCompactPath { get; set; } = string.Empty;
        public string BoltsCompactPath { get; set; } = string.Empty;
        public string DslSchemaPath { get; set; } = string.Empty;
        public int StructureCount { get; set; }
        public int ConnectionCount { get; set; }
        public int SectionCount { get; set; }
        public int BoltCount { get; set; }
    }

    /// <summary>
    /// AI 能力清单自动导出器：以 ComponentStandardRegistry、SectionCatalogService 与 BoltCatalogService 为单一事实来源（SSOT），
    /// 自动导出 capability-index.json、catalog-sections.compact.json、catalog-bolts.compact.json 与 dsl-v1.0.schema.json。
    /// </summary>
    public static class DslCapabilityCatalogExporter
    {
        public static DslCapabilityIndexDto BuildCapabilityIndex()
        {
            var sections = SectionCatalogService.GetAllSections();
            var bolts = BoltCatalogService.GetAll();
            var index = new DslCapabilityIndexDto
            {
                SectionCount = sections.Count,
                BoltCount = bolts.Count
            };

            foreach (var entry in ComponentStandardRegistry.AllEntries)
            {
                if (entry == null) continue;
                if (entry.StructureType.HasValue)
                {
                    var st = entry.StructureType.Value;
                    var dto = new DslCapabilityEntryDto
                    {
                        Key = entry.Key,
                        Kind = "structure",
                        EnumName = st.ToString(),
                        EnumId = (int)st,
                        DisplayName = entry.DisplayName,
                        Category = entry.Category,
                        SubGroup = entry.SubGroup,
                        PrimaryStandard = entry.PrimaryStandardCode ?? string.Empty,
                        HasCalculationEngine = entry.HasCalculationEngine,
                        ParamGroups = ResolveStructureParamGroups(st)
                    };
                    AppendBounds(entry, dto.Bounds);
                    index.Entries.Add(dto);
                    index.StructureCount++;
                }
                else if (entry.ConnectionType.HasValue)
                {
                    var ct = entry.ConnectionType.Value;
                    var dto = new DslCapabilityEntryDto
                    {
                        Key = entry.Key,
                        Kind = "connection",
                        EnumName = ct.ToString(),
                        EnumId = (int)ct,
                        DisplayName = entry.DisplayName,
                        Category = entry.Category,
                        SubGroup = entry.SubGroup,
                        PrimaryStandard = entry.PrimaryStandardCode ?? string.Empty,
                        HasCalculationEngine = entry.HasCalculationEngine,
                        ParamGroups = ResolveConnectionParamGroups(ct)
                    };
                    AppendBounds(entry, dto.Bounds);
                    index.Entries.Add(dto);
                    index.ConnectionCount++;
                }
            }

            return index;
        }

        public static DslSectionCatalogCompactDto BuildSectionsCompact()
        {
            var all = SectionCatalogService.GetAllSections();
            var dto = new DslSectionCatalogCompactDto { TotalCount = all.Count };
            foreach (var grp in all.GroupBy(s => s.Shape).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
            {
                var names = grp.Select(s => s.Name).ToList();
                dto.Groups.Add(new DslSectionCompactGroupDto
                {
                    ShapeType = grp.Key.ToString(),
                    Count = names.Count,
                    Designations = names
                });
            }
            return dto;
        }

        public static DslBoltCatalogCompactDto BuildBoltsCompact()
        {
            var all = BoltCatalogService.GetAll();
            var dto = new DslBoltCatalogCompactDto { TotalCount = all.Count };
            for (int i = 0; i < all.Count; i++)
            {
                var b = all[i];
                dto.Bolts.Add(new DslBoltCompactItemDto
                {
                    Designation = b.Designation,
                    Standard = b.Standard,
                    BoltKind = b.BoltKind,
                    DiameterMm = b.DiameterMm,
                    HoleDiameterMm = b.HoleDiameterMm
                });
            }
            return dto;
        }

        public static string ExportIndexJson() => DslJsonCodec.SerializeObject(BuildCapabilityIndex());

        public static string ExportSectionsCompactJson() => DslJsonCodec.SerializeObject(BuildSectionsCompact());

        public static string ExportBoltsCompactJson() => DslJsonCodec.SerializeObject(BuildBoltsCompact());

        /// <summary>
        /// 动态生成 JSON Schema Draft 2020-12，其中 structureType 与 connectionType 的 enum 列表直接由源码枚举自动派生。
        /// </summary>
        public static string ExportDslSchemaJson()
        {
            var structNames = Enum.GetNames(typeof(ParametricStructureType));
            var connNames = Enum.GetNames(typeof(ConnectionType));

            var sb = new StringBuilder(8192);
            sb.AppendLine("{");
            sb.AppendLine("  \"$schema\": \"https://json-schema.org/draft/2020-12/schema\",");
            sb.AppendLine("  \"$id\": \"https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json\",");
            sb.AppendLine("  \"title\": \"SteelStructureDSL v1.0\",");
            sb.AppendLine("  \"type\": \"object\",");
            sb.AppendLine("  \"required\": [\"dslVersion\"],");
            sb.AppendLine("  \"properties\": {");
            sb.AppendLine("    \"$schema\": { \"type\": \"string\" },");
            sb.AppendLine("    \"dslVersion\": { \"type\": \"string\", \"pattern\": \"^1\\\\.[0-9]+\\\\.[0-9]+$\" },");
            sb.AppendLine("    \"minSuiteVersion\": { \"type\": \"string\" },");
            sb.AppendLine("    \"metadata\": { \"type\": \"object\" },");
            sb.AppendLine("    \"validationPolicy\": {");
            sb.AppendLine("      \"type\": \"object\",");
            sb.AppendLine("      \"properties\": {");
            sb.AppendLine("        \"mode\": { \"type\": \"string\", \"enum\": [\"strict\", \"warn\"] },");
            sb.AppendLine("        \"enforceConstructionBounds\": { \"type\": \"boolean\" },");
            sb.AppendLine("        \"enforceEngineeringReview\": { \"type\": \"boolean\" },");
            sb.AppendLine("        \"allowSectionFallback\": { \"type\": \"boolean\" }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"axisGrids\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"id\"] } },");
            sb.AppendLine("    \"gridModelings\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"id\", \"gridId\", \"kind\"] } },");
            sb.AppendLine("    \"structures\": {");
            sb.AppendLine("      \"type\": \"array\",");
            sb.AppendLine("      \"items\": {");
            sb.AppendLine("        \"type\": \"object\",");
            sb.AppendLine("        \"required\": [\"id\", \"structureType\"],");
            sb.AppendLine("        \"properties\": {");
            sb.AppendLine("          \"id\": { \"type\": \"string\", \"minLength\": 1 },");
            sb.Append("          \"structureType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, structNames);
            sb.AppendLine("] }");
            sb.AppendLine("        }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"connections\": {");
            sb.AppendLine("      \"type\": \"array\",");
            sb.AppendLine("      \"items\": {");
            sb.AppendLine("        \"type\": \"object\",");
            sb.AppendLine("        \"required\": [\"id\", \"connectionType\"],");
            sb.AppendLine("        \"properties\": {");
            sb.AppendLine("          \"id\": { \"type\": \"string\", \"minLength\": 1 },");
            sb.Append("          \"connectionType\": { \"type\": \"string\", \"enum\": [");
            AppendJsonStringArray(sb, connNames);
            sb.AppendLine("] }");
            sb.AppendLine("        }");
            sb.AppendLine("      }");
            sb.AppendLine("    },");
            sb.AppendLine("    \"assemblyGroups\": { \"type\": \"array\", \"items\": { \"type\": \"object\", \"required\": [\"groupName\", \"memberRefs\"] } }");
            sb.AppendLine("  }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        public static DslCatalogExportSummary ExportAllToDirectory(string outputDir)
        {
            if (string.IsNullOrWhiteSpace(outputDir))
                throw new ArgumentException("导出目录不能为空。", nameof(outputDir));

            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            var index = BuildCapabilityIndex();
            var sections = BuildSectionsCompact();
            var bolts = BuildBoltsCompact();

            string indexPath = Path.Combine(outputDir, "capability-index.json");
            string sectionsPath = Path.Combine(outputDir, "catalog-sections.compact.json");
            string boltsPath = Path.Combine(outputDir, "catalog-bolts.compact.json");
            string schemaPath = Path.Combine(outputDir, "dsl-v1.0.schema.json");

            var utf8NoBom = new UTF8Encoding(false);
            File.WriteAllText(indexPath, DslJsonCodec.SerializeObject(index), utf8NoBom);
            File.WriteAllText(sectionsPath, DslJsonCodec.SerializeObject(sections), utf8NoBom);
            File.WriteAllText(boltsPath, DslJsonCodec.SerializeObject(bolts), utf8NoBom);
            File.WriteAllText(schemaPath, ExportDslSchemaJson(), utf8NoBom);

            return new DslCatalogExportSummary
            {
                OutputDirectory = outputDir,
                CapabilityIndexPath = indexPath,
                SectionsCompactPath = sectionsPath,
                BoltsCompactPath = boltsPath,
                DslSchemaPath = schemaPath,
                StructureCount = index.StructureCount,
                ConnectionCount = index.ConnectionCount,
                SectionCount = sections.TotalCount,
                BoltCount = bolts.TotalCount
            };
        }

        private static void AppendBounds(StandardCatalogEntry entry, List<DslCapabilityBoundDto> target)
        {
            if (entry.ConstructionBounds == null) return;
            for (int i = 0; i < entry.ConstructionBounds.Count; i++)
            {
                var b = entry.ConstructionBounds[i];
                if (b == null) continue;
                target.Add(new DslCapabilityBoundDto
                {
                    Parameter = b.Parameter,
                    Min = b.Min,
                    Max = b.Max,
                    Unit = b.Unit ?? string.Empty,
                    Basis = b.Basis ?? string.Empty
                });
            }
        }

        private static List<string> ResolveStructureParamGroups(ParametricStructureType type)
        {
            var groups = new List<string> { "Core" };
            if (DslIrCompiler.IsZoneAssemblyType(type)) groups.Add("ZoneAssembly");
            if (type == ParametricStructureType.SteelPlate) groups.Add("SteelPlate");
            if (type == ParametricStructureType.StairAssembly || type == ParametricStructureType.StraightStair || type == ParametricStructureType.SpiralStair)
                groups.Add("Stair");
            if ((int)type >= (int)ParametricStructureType.PipeCantileverSupport && (int)type <= (int)ParametricStructureType.PipeSwayBraceSnubber)
                groups.Add("PipeSupport");
            if ((int)type >= (int)ParametricStructureType.SpaceGridTruss)
                groups.Add("EngineeringLoad");
            return groups;
        }

        private static List<string> ResolveConnectionParamGroups(ConnectionType type)
        {
            var groups = new List<string> { "ConnectionCore", "Loads" };
            switch (type)
            {
                case ConnectionType.TubularKKJointWelded:
                    groups.Add("TubularKK");
                    break;
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.RhsDirectWeldedJoint:
                    groups.Add("TubularJoint");
                    break;
                case ConnectionType.CastSteelMultiLegJoint:
                    groups.Add("CastSteelHub");
                    break;
                case ConnectionType.ViscousDamperDoubleEarPlate:
                    groups.Add("DamperEar");
                    break;
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    groups.Add("URibCutout");
                    break;
                case ConnectionType.XBraceCrossingGussetNode:
                    groups.Add("XBraceCrossing");
                    break;
                default:
                    groups.Add("BoltedWeldedPlate");
                    break;
            }
            return groups;
        }

        private static void AppendJsonStringArray(StringBuilder sb, string[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(items[i]).Append('"');
            }
        }
    }
}
