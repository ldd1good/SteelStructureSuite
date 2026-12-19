using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
#if NET8_0_OR_GREATER
using System.Text.Json.Serialization;
#endif
using SteelStructureSuite.Domain.Connection;

namespace SteelStructureSuite.Domain.Dsl
{
    /// <summary>
    /// SteelStructureDSL v1.0 顶层文档模型（纯领域 DTO，零 AutoCAD/WPF 依赖，同时兼容 System.Text.Json 与 DataContractJsonSerializer）。
    /// </summary>
    [DataContract]
    public sealed class DslDocument
    {
        [DataMember(Name = "$schema", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("$schema")]
#endif
        public string Schema { get; set; }

        [DataMember(Name = "dslVersion")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("dslVersion")]
#endif
        public string DslVersion { get; set; }

        [DataMember(Name = "minSuiteVersion", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("minSuiteVersion")]
#endif
        public string MinSuiteVersion { get; set; }

        [DataMember(Name = "metadata", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("metadata")]
#endif
        public DslMetadata Metadata { get; set; }

        [DataMember(Name = "validationPolicy", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("validationPolicy")]
#endif
        public DslValidationPolicy ValidationPolicy { get; set; }

        [DataMember(Name = "axisGrids", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axisGrids")]
#endif
        public List<DslAxisGridSpec> AxisGrids { get; set; } = new List<DslAxisGridSpec>();

        [DataMember(Name = "gridModelings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridModelings")]
#endif
        public List<DslGridModelingSpec> GridModelings { get; set; } = new List<DslGridModelingSpec>();

        [DataMember(Name = "structures", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structures")]
#endif
        public List<DslStructureSpec> Structures { get; set; } = new List<DslStructureSpec>();

        [DataMember(Name = "connections", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connections")]
#endif
        public List<DslConnectionSpec> Connections { get; set; } = new List<DslConnectionSpec>();

        [DataMember(Name = "assemblyGroups", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("assemblyGroups")]
#endif
        public List<DslAssemblyGroupSpec> AssemblyGroups { get; set; } = new List<DslAssemblyGroupSpec>();
    }

    [DataContract]
    public sealed class DslMetadata
    {
        [DataMember(Name = "projectName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("projectName")]
#endif
        public string ProjectName { get; set; } = "工业钢结构参数化工程";

        [DataMember(Name = "designer", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("designer")]
#endif
        public string Designer { get; set; } = "SteelStructureSuite";

        [DataMember(Name = "units", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("units")]
#endif
        public DslUnitsSpec Units { get; set; }
    }

    [DataContract]
    public sealed class DslUnitsSpec
    {
        [DataMember(Name = "length", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("length")]
#endif
        public string Length { get; set; } = "mm";

        [DataMember(Name = "angle", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("angle")]
#endif
        public string Angle { get; set; } = "deg";

        [DataMember(Name = "force", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("force")]
#endif
        public string Force { get; set; } = "kN";

        [DataMember(Name = "moment", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("moment")]
#endif
        public string Moment { get; set; } = "kN*m";
    }

    [DataContract]
    public sealed class DslValidationPolicy
    {
        /// <summary>"strict"（任一 Fail 阻断）或 "warn"（告警放行）。</summary>
        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; } = "strict";

        [DataMember(Name = "enforceConstructionBounds", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enforceConstructionBounds")]
#endif
        public bool? EnforceConstructionBounds { get; set; }

        [DataMember(Name = "enforceEngineeringReview", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("enforceEngineeringReview")]
#endif
        public bool? EnforceEngineeringReview { get; set; }

        [DataMember(Name = "allowSectionFallback", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("allowSectionFallback")]
#endif
        public bool? AllowSectionFallback { get; set; }
    }

    [DataContract]
    public sealed class DslAxisGridSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; }

        [DataMember(Name = "origin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("origin")]
#endif
        public List<double> Origin { get; set; }

        [DataMember(Name = "xAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xAxis")]
#endif
        public DslAxisXSpec XAxis { get; set; }

        [DataMember(Name = "yAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yAxis")]
#endif
        public DslAxisYSpec YAxis { get; set; }

        [DataMember(Name = "levels", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levels")]
#endif
        public List<double> Levels { get; set; }

        [DataMember(Name = "levelLabels", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelLabels")]
#endif
        public List<string> LevelLabels { get; set; }

        [DataMember(Name = "slopePercent", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("slopePercent")]
#endif
        public double? SlopePercent { get; set; }

        [DataMember(Name = "slopeDirection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("slopeDirection")]
#endif
        public string SlopeDirection { get; set; }

        [DataMember(Name = "drawBubbles", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("drawBubbles")]
#endif
        public bool? DrawBubbles { get; set; }

        [DataMember(Name = "bubbleRadius", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bubbleRadius")]
#endif
        public double? BubbleRadius { get; set; }

        [DataMember(Name = "labelTextHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("labelTextHeight")]
#endif
        public double? LabelTextHeight { get; set; }

        [DataMember(Name = "extension", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("extension")]
#endif
        public double? Extension { get; set; }
    }

    [DataContract]
    public sealed class DslAxisXSpec
    {
        [DataMember(Name = "startNumber", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startNumber")]
#endif
        public int? StartNumber { get; set; }

        [DataMember(Name = "step", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("step")]
#endif
        public int? Step { get; set; }

        [DataMember(Name = "digits", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("digits")]
#endif
        public int? Digits { get; set; }

        [DataMember(Name = "spacings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spacings")]
#endif
        public List<double> Spacings { get; set; }
    }

    [DataContract]
    public sealed class DslAxisYSpec
    {
        [DataMember(Name = "labelMode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("labelMode")]
#endif
        public string LabelMode { get; set; }

        [DataMember(Name = "startNumber", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startNumber")]
#endif
        public int? StartNumber { get; set; }

        [DataMember(Name = "digits", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("digits")]
#endif
        public int? Digits { get; set; }

        [DataMember(Name = "startLetter", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("startLetter")]
#endif
        public string StartLetter { get; set; }

        [DataMember(Name = "step", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("step")]
#endif
        public int? Step { get; set; }

        [DataMember(Name = "skipIoZ", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("skipIoZ")]
#endif
        public bool? SkipIoZ { get; set; }

        [DataMember(Name = "spacings", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("spacings")]
#endif
        public List<double> Spacings { get; set; }
    }

    [DataContract]
    public sealed class DslGridModelingSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "gridId")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridId")]
#endif
        public string GridId { get; set; }

        /// <summary>"Columns" | "Beams" | "Platform" | "Braces"</summary>
        [DataMember(Name = "kind")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kind")]
#endif
        public string Kind { get; set; }

        [DataMember(Name = "options", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("options")]
#endif
        public DslGridModelingOptionsSpec Options { get; set; }
    }

    [DataContract]
    public sealed class DslGridModelingOptionsSpec
    {
        [DataMember(Name = "defaultHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("defaultHeightMm")]
#endif
        public double? DefaultHeightMm { get; set; }

        [DataMember(Name = "segmentedByStory", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("segmentedByStory")]
#endif
        public bool? SegmentedByStory { get; set; }

        [DataMember(Name = "sectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionName")]
#endif
        public string SectionName { get; set; }

        [DataMember(Name = "cornerSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("cornerSectionName")]
#endif
        public string CornerSectionName { get; set; }

        [DataMember(Name = "edgeSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("edgeSectionName")]
#endif
        public string EdgeSectionName { get; set; }

        [DataMember(Name = "primarySectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("primarySectionName")]
#endif
        public string PrimarySectionName { get; set; }

        [DataMember(Name = "secondarySectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySectionName")]
#endif
        public string SecondarySectionName { get; set; }

        [DataMember(Name = "handrailSectionName", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("handrailSectionName")]
#endif
        public string HandrailSectionName { get; set; }

        [DataMember(Name = "material", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("material")]
#endif
        public string Material { get; set; }

        [DataMember(Name = "tagPrefix", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tagPrefix")]
#endif
        public string TagPrefix { get; set; }

        [DataMember(Name = "direction", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("direction")]
#endif
        public string Direction { get; set; }

        [DataMember(Name = "pattern", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pattern")]
#endif
        public int? Pattern { get; set; }

        [DataMember(Name = "xIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xIndices")]
#endif
        public List<int> XIndices { get; set; }

        [DataMember(Name = "yIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yIndices")]
#endif
        public List<int> YIndices { get; set; }

        [DataMember(Name = "levelIndices", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelIndices")]
#endif
        public List<int> LevelIndices { get; set; }

        [DataMember(Name = "includeSecondaryBeams", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("includeSecondaryBeams")]
#endif
        public bool? IncludeSecondaryBeams { get; set; }

        [DataMember(Name = "secondarySubdivisions", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySubdivisions")]
#endif
        public int? SecondarySubdivisions { get; set; }

        [DataMember(Name = "thicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("thicknessMm")]
#endif
        public double? ThicknessMm { get; set; }

        [DataMember(Name = "includeHandrails", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("includeHandrails")]
#endif
        public bool? IncludeHandrails { get; set; }
    }

    [DataContract]
    public sealed class DslPlacementSpec
    {
        /// <summary>"world" | "gridIntersection"</summary>
        [DataMember(Name = "mode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mode")]
#endif
        public string Mode { get; set; } = "world";

        [DataMember(Name = "origin", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("origin")]
#endif
        public List<double> Origin { get; set; }

        [DataMember(Name = "gridId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("gridId")]
#endif
        public string GridId { get; set; }

        [DataMember(Name = "xAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xAxis")]
#endif
        public string XAxis { get; set; }

        [DataMember(Name = "yAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("yAxis")]
#endif
        public string YAxis { get; set; }

        [DataMember(Name = "level", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("level")]
#endif
        public double? Level { get; set; }

        [DataMember(Name = "levelLabel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("levelLabel")]
#endif
        public string LevelLabel { get; set; }

        [DataMember(Name = "offset", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("offset")]
#endif
        public List<double> Offset { get; set; }

        [DataMember(Name = "rotationDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("rotationDeg")]
#endif
        public double? RotationDeg { get; set; }
    }

    [DataContract]
    public sealed class DslStructureSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "tag", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tag")]
#endif
        public string Tag { get; set; }

        [DataMember(Name = "structureType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("structureType")]
#endif
        public string StructureType { get; set; }

        [DataMember(Name = "placement", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("placement")]
#endif
        public DslPlacementSpec Placement { get; set; }

        [DataMember(Name = "geometry", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("geometry")]
#endif
        public DslStructureGeometrySpec Geometry { get; set; }

        [DataMember(Name = "sections", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sections")]
#endif
        public DslStructureSectionsSpec Sections { get; set; }

        [DataMember(Name = "material", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("material")]
#endif
        public string Material { get; set; }

        [DataMember(Name = "decomposeToMembers", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("decomposeToMembers")]
#endif
        public bool? DecomposeToMembers { get; set; }

        [DataMember(Name = "options", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("options")]
#endif
        public DslStructureOptionsSpec Options { get; set; }

        [DataMember(Name = "engineering", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("engineering")]
#endif
        public DslStructureEngineeringSpec Engineering { get; set; }
    }

    [DataContract]
    public sealed class DslStructureGeometrySpec
    {
        [DataMember(Name = "span", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("span")]
#endif
        public double? Span { get; set; }

        [DataMember(Name = "length", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("length")]
#endif
        public double? Length { get; set; }

        [DataMember(Name = "height", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("height")]
#endif
        public double? Height { get; set; }

        [DataMember(Name = "subHeight", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("subHeight")]
#endif
        public double? SubHeight { get; set; }

        [DataMember(Name = "bayCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("bayCount")]
#endif
        public int? BayCount { get; set; }

        [DataMember(Name = "wallThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("wallThicknessMm")]
#endif
        public double? WallThicknessMm { get; set; }

        [DataMember(Name = "diameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("diameterMm")]
#endif
        public double? DiameterMm { get; set; }

        [DataMember(Name = "plateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateThicknessMm")]
#endif
        public double? PlateThicknessMm { get; set; }
    }

    [DataContract]
    public sealed class DslStructureSectionsSpec
    {
        [DataMember(Name = "columnSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("columnSection")]
#endif
        public string ColumnSection { get; set; }

        [DataMember(Name = "beamSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("beamSection")]
#endif
        public string BeamSection { get; set; }

        [DataMember(Name = "braceSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("braceSection")]
#endif
        public string BraceSection { get; set; }
    }

    [DataContract]
    public sealed class DslStructureOptionsSpec
    {
        [DataMember(Name = "sectionAlign", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionAlign")]
#endif
        public string SectionAlign { get; set; }

        [DataMember(Name = "sectionOrientation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("sectionOrientation")]
#endif
        public string SectionOrientation { get; set; }

        [DataMember(Name = "planAlign", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("planAlign")]
#endif
        public string PlanAlign { get; set; }

        [DataMember(Name = "baseType", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("baseType")]
#endif
        public string BaseType { get; set; }

        [DataMember(Name = "stairLayout", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("stairLayout")]
#endif
        public string StairLayout { get; set; }

        [DataMember(Name = "supportRoot", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("supportRoot")]
#endif
        public string SupportRoot { get; set; }

        [DataMember(Name = "pipeClamp", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeClamp")]
#endif
        public string PipeClamp { get; set; }

        [DataMember(Name = "pipeNominalDia", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeNominalDia")]
#endif
        public double? PipeNominalDia { get; set; }

        [DataMember(Name = "pipeCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("pipeCount")]
#endif
        public int? PipeCount { get; set; }
    }

    [DataContract]
    public sealed class DslStructureEngineeringSpec
    {
        [DataMember(Name = "steelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("steelGrade")]
#endif
        public string SteelGrade { get; set; }

        [DataMember(Name = "importanceFactorGamma0", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("importanceFactorGamma0")]
#endif
        public double? ImportanceFactorGamma0 { get; set; }

        [DataMember(Name = "uniformLoadKnPerM", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uniformLoadKnPerM")]
#endif
        public double? UniformLoadKnPerM { get; set; }

        [DataMember(Name = "areaLoadKnPerM2", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("areaLoadKnPerM2")]
#endif
        public double? AreaLoadKnPerM2 { get; set; }

        [DataMember(Name = "concentratedLoadKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("concentratedLoadKn")]
#endif
        public double? ConcentratedLoadKn { get; set; }

        [DataMember(Name = "windPressureKnPerM2", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("windPressureKnPerM2")]
#endif
        public double? WindPressureKnPerM2 { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionSpec
    {
        [DataMember(Name = "id")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("id")]
#endif
        public string Id { get; set; }

        [DataMember(Name = "connectionId", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionId")]
#endif
        public string ConnectionId { get; set; }

        [DataMember(Name = "nodeLabel", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("nodeLabel")]
#endif
        public string NodeLabel { get; set; }

        [DataMember(Name = "connectionType")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("connectionType")]
#endif
        public string ConnectionType { get; set; }

        [DataMember(Name = "placement", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("placement")]
#endif
        public DslPlacementSpec Placement { get; set; }

        [DataMember(Name = "frame", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("frame")]
#endif
        public DslConnectionFrameSpec Frame { get; set; }

        [DataMember(Name = "members", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("members")]
#endif
        public DslConnectionMembersSpec Members { get; set; }

        [DataMember(Name = "loads", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("loads")]
#endif
        public DslConnectionLoadsSpec Loads { get; set; }

        [DataMember(Name = "detailing", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("detailing")]
#endif
        public DslConnectionDetailingSpec Detailing { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionFrameSpec
    {
        [DataMember(Name = "mainAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainAxis")]
#endif
        public List<double> MainAxis { get; set; }

        [DataMember(Name = "secondaryAxis", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondaryAxis")]
#endif
        public List<double> SecondaryAxis { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionMembersSpec
    {
        [DataMember(Name = "mainRef", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainRef")]
#endif
        public string MainRef { get; set; }

        [DataMember(Name = "secondaryRef", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondaryRef")]
#endif
        public string SecondaryRef { get; set; }

        [DataMember(Name = "mainSection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainSection")]
#endif
        public string MainSection { get; set; }

        [DataMember(Name = "secondarySection", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySection")]
#endif
        public string SecondarySection { get; set; }

        [DataMember(Name = "mainSteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("mainSteelGrade")]
#endif
        public string MainSteelGrade { get; set; }

        [DataMember(Name = "secondarySteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("secondarySteelGrade")]
#endif
        public string SecondarySteelGrade { get; set; }

        [DataMember(Name = "plateSteelGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateSteelGrade")]
#endif
        public string PlateSteelGrade { get; set; }

        [DataMember(Name = "intersectionAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("intersectionAngleDeg")]
#endif
        public double? IntersectionAngleDeg { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionLoadsSpec
    {
        [DataMember(Name = "shearKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("shearKn")]
#endif
        public double? ShearKn { get; set; }

        [DataMember(Name = "momentKnM", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("momentKnM")]
#endif
        public double? MomentKnM { get; set; }

        [DataMember(Name = "axialKn", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("axialKn")]
#endif
        public double? AxialKn { get; set; }

        [DataMember(Name = "seismicIntensity", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("seismicIntensity")]
#endif
        public int? SeismicIntensity { get; set; }

        [DataMember(Name = "importanceFactorGamma0", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("importanceFactorGamma0")]
#endif
        public double? ImportanceFactorGamma0 { get; set; }

        [DataMember(Name = "seismicFactorGammaRE", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("seismicFactorGammaRE")]
#endif
        public double? SeismicFactorGammaRE { get; set; }
    }

    [DataContract]
    public sealed class DslConnectionDetailingSpec
    {
        [DataMember(Name = "plateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateThicknessMm")]
#endif
        public double? PlateThicknessMm { get; set; }

        [DataMember(Name = "plateWidthMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateWidthMm")]
#endif
        public double? PlateWidthMm { get; set; }

        [DataMember(Name = "plateHeightMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("plateHeightMm")]
#endif
        public double? PlateHeightMm { get; set; }

        [DataMember(Name = "isExtendedEndPlate", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isExtendedEndPlate")]
#endif
        public bool? IsExtendedEndPlate { get; set; }

        [DataMember(Name = "endPlateTopExtensionMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateTopExtensionMm")]
#endif
        public double? EndPlateTopExtensionMm { get; set; }

        [DataMember(Name = "endPlateBottomExtensionMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateBottomExtensionMm")]
#endif
        public double? EndPlateBottomExtensionMm { get; set; }

        [DataMember(Name = "hasColumnWebStiffener", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasColumnWebStiffener")]
#endif
        public bool? HasColumnWebStiffener { get; set; }

        [DataMember(Name = "columnStiffenerThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("columnStiffenerThicknessMm")]
#endif
        public double? ColumnStiffenerThicknessMm { get; set; }

        [DataMember(Name = "hasEndPlateStiffener", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("hasEndPlateStiffener")]
#endif
        public bool? HasEndPlateStiffener { get; set; }

        [DataMember(Name = "endPlateStiffenerThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endPlateStiffenerThicknessMm")]
#endif
        public double? EndPlateStiffenerThicknessMm { get; set; }

        [DataMember(Name = "boltKind", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltKind")]
#endif
        public string BoltKind { get; set; }

        [DataMember(Name = "boltGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltGrade")]
#endif
        public string BoltGrade { get; set; }

        [DataMember(Name = "boltDesignation", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltDesignation")]
#endif
        public string BoltDesignation { get; set; }

        [DataMember(Name = "boltDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltDiameterMm")]
#endif
        public int? BoltDiameterMm { get; set; }

        [DataMember(Name = "boltRows", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltRows")]
#endif
        public int? BoltRows { get; set; }

        [DataMember(Name = "boltColumns", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltColumns")]
#endif
        public int? BoltColumns { get; set; }

        [DataMember(Name = "boltPitchMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltPitchMm")]
#endif
        public double? BoltPitchMm { get; set; }

        [DataMember(Name = "boltGaugeMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("boltGaugeMm")]
#endif
        public double? BoltGaugeMm { get; set; }

        [DataMember(Name = "edgeDistanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("edgeDistanceMm")]
#endif
        public double? EdgeDistanceMm { get; set; }

        [DataMember(Name = "endDistanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("endDistanceMm")]
#endif
        public double? EndDistanceMm { get; set; }

        [DataMember(Name = "weldElectrode", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("weldElectrode")]
#endif
        public string WeldElectrode { get; set; }

        [DataMember(Name = "weldQualityGrade", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("weldQualityGrade")]
#endif
        public string WeldQualityGrade { get; set; }

        [DataMember(Name = "isFlangeFullPenetrationWeld", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isFlangeFullPenetrationWeld")]
#endif
        public bool? IsFlangeFullPenetrationWeld { get; set; }

        [DataMember(Name = "webFilletLegMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("webFilletLegMm")]
#endif
        public double? WebFilletLegMm { get; set; }

        [DataMember(Name = "flangeFilletLegMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("flangeFilletLegMm")]
#endif
        public double? FlangeFilletLegMm { get; set; }

        // --- 2.4.0 高阶节点与相贯管节点专题参数 ---

        [DataMember(Name = "isRectangularTubularJoint", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("isRectangularTubularJoint")]
#endif
        public bool? IsRectangularTubularJoint { get; set; }

        [DataMember(Name = "tubularGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("tubularGapMm")]
#endif
        public double? TubularGapMm { get; set; }

        [DataMember(Name = "kkOutOfPlaneAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkOutOfPlaneAngleDeg")]
#endif
        public double? KkOutOfPlaneAngleDeg { get; set; }

        [DataMember(Name = "kkLongitudinalGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkLongitudinalGapMm")]
#endif
        public double? KkLongitudinalGapMm { get; set; }

        [DataMember(Name = "kkTransverseGapMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("kkTransverseGapMm")]
#endif
        public double? KkTransverseGapMm { get; set; }

        [DataMember(Name = "castLegCount", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("castLegCount")]
#endif
        public int? CastLegCount { get; set; }

        [DataMember(Name = "castTransitionRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("castTransitionRadiusMm")]
#endif
        public double? CastTransitionRadiusMm { get; set; }

        [DataMember(Name = "damperPinDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperPinDiameterMm")]
#endif
        public double? DamperPinDiameterMm { get; set; }

        [DataMember(Name = "damperPinHoleDiameterMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperPinHoleDiameterMm")]
#endif
        public double? DamperPinHoleDiameterMm { get; set; }

        [DataMember(Name = "damperEarEndDistMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("damperEarEndDistMm")]
#endif
        public double? DamperEarEndDistMm { get; set; }

        [DataMember(Name = "uRibCutoutKind", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uRibCutoutKind")]
#endif
        public string URibCutoutKind { get; set; }

        [DataMember(Name = "deckPlateThicknessMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("deckPlateThicknessMm")]
#endif
        public double? DeckPlateThicknessMm { get; set; }

        [DataMember(Name = "uRibCutoutRadiusMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("uRibCutoutRadiusMm")]
#endif
        public double? URibCutoutRadiusMm { get; set; }

        [DataMember(Name = "xBraceCrossingClearanceMm", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xBraceCrossingClearanceMm")]
#endif
        public double? XBraceCrossingClearanceMm { get; set; }

        [DataMember(Name = "xBraceCrossingAngleDeg", EmitDefaultValue = false)]
#if NET8_0_OR_GREATER
        [JsonPropertyName("xBraceCrossingAngleDeg")]
#endif
        public double? XBraceCrossingAngleDeg { get; set; }
    }

    [DataContract]
    public sealed class DslAssemblyGroupSpec
    {
        [DataMember(Name = "groupName")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("groupName")]
#endif
        public string GroupName { get; set; }

        [DataMember(Name = "memberRefs")]
#if NET8_0_OR_GREATER
        [JsonPropertyName("memberRefs")]
#endif
        public List<string> MemberRefs { get; set; } = new List<string>();
    }

    /// <summary>DSL 解析/语义/门禁通用诊断条目。</summary>
    public sealed class DslDiagnostic
    {
        public string Code { get; set; } = string.Empty;
        public CheckSeverity Severity { get; set; } = CheckSeverity.Fail;
        public string NodeId { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Suggestion { get; set; } = string.Empty;
    }

    /// <summary>DSL 解析阶段输出。</summary>
    public sealed class DslParseResult
    {
        public DslDocument Document { get; set; }
        public List<DslDiagnostic> Diagnostics { get; } = new List<DslDiagnostic>();
        public bool IsSuccess => Document != null && !HasErrors;
        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i++)
                {
                    if (Diagnostics[i].Severity == CheckSeverity.Fail) return true;
                }
                return false;
            }
        }
    }
}
