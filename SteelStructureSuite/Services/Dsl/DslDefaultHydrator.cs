using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Engineering;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// DSL 默认值展开器：基于 ComponentStandardRegistry 与 ParametricComponentEngineeringService 既有工程预设，
    /// 为缺省字段填充合法默认值（不覆盖用户已显式提供的任何参数）。
    /// </summary>
    public static class DslDefaultHydrator
    {
        public static DslDocument Hydrate(DslDocument source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            // 通过 JSON 往返做无副作用深拷贝，避免修改调用方原始 AST
            string serialized = DslJsonCodec.SerializeDocument(source);
            DslDocument doc = DslJsonCodec.DeserializeDocument(serialized);

            if (doc.Metadata == null) doc.Metadata = new DslMetadata();
            if (doc.Metadata.Units == null) doc.Metadata.Units = new DslUnitsSpec();

            if (doc.ValidationPolicy == null) doc.ValidationPolicy = new DslValidationPolicy();
            if (string.IsNullOrWhiteSpace(doc.ValidationPolicy.Mode)) doc.ValidationPolicy.Mode = "strict";
            if (!doc.ValidationPolicy.EnforceConstructionBounds.HasValue) doc.ValidationPolicy.EnforceConstructionBounds = true;
            if (!doc.ValidationPolicy.EnforceEngineeringReview.HasValue) doc.ValidationPolicy.EnforceEngineeringReview = true;
            if (!doc.ValidationPolicy.AllowSectionFallback.HasValue) doc.ValidationPolicy.AllowSectionFallback = false;

            if (doc.AxisGrids == null) doc.AxisGrids = new List<DslAxisGridSpec>();
            if (doc.GridModelings == null) doc.GridModelings = new List<DslGridModelingSpec>();
            if (doc.Structures == null) doc.Structures = new List<DslStructureSpec>();
            if (doc.Connections == null) doc.Connections = new List<DslConnectionSpec>();
            if (doc.AssemblyGroups == null) doc.AssemblyGroups = new List<DslAssemblyGroupSpec>();

            foreach (var g in doc.AxisGrids)
            {
                if (g == null) continue;
                if (string.IsNullOrWhiteSpace(g.Mode)) g.Mode = "TwoDimensional";
                if (g.Origin == null || g.Origin.Count == 0) g.Origin = new List<double> { 0, 0, 0 };
                if (g.XAxis == null) g.XAxis = new DslAxisXSpec();
                if (!g.XAxis.StartNumber.HasValue) g.XAxis.StartNumber = 1;
                if (!g.XAxis.Step.HasValue) g.XAxis.Step = 1;
                if (!g.XAxis.Digits.HasValue) g.XAxis.Digits = 1;
                if (g.XAxis.Spacings == null || g.XAxis.Spacings.Count == 0)
                    g.XAxis.Spacings = new List<double> { 6000, 6000, 6000 };

                if (g.YAxis == null) g.YAxis = new DslAxisYSpec();
                if (string.IsNullOrWhiteSpace(g.YAxis.LabelMode)) g.YAxis.LabelMode = "Numeric";
                if (!g.YAxis.StartNumber.HasValue) g.YAxis.StartNumber = 1;
                if (!g.YAxis.Digits.HasValue) g.YAxis.Digits = 1;
                if (string.IsNullOrWhiteSpace(g.YAxis.StartLetter)) g.YAxis.StartLetter = "A";
                if (!g.YAxis.Step.HasValue) g.YAxis.Step = 1;
                if (!g.YAxis.SkipIoZ.HasValue) g.YAxis.SkipIoZ = true;
                if (g.YAxis.Spacings == null || g.YAxis.Spacings.Count == 0)
                    g.YAxis.Spacings = new List<double> { 6000, 6000 };

                if (string.Equals(g.Mode, "ThreeDimensional", StringComparison.OrdinalIgnoreCase) &&
                    (g.Levels == null || g.Levels.Count == 0))
                {
                    g.Levels = new List<double> { 0, 4000, 8000 };
                }

                if (!g.SlopePercent.HasValue) g.SlopePercent = 0.0;
                if (string.IsNullOrWhiteSpace(g.SlopeDirection)) g.SlopeDirection = "AlongX";
                if (!g.DrawBubbles.HasValue) g.DrawBubbles = true;
                if (!g.BubbleRadius.HasValue) g.BubbleRadius = 400.0;
                if (!g.LabelTextHeight.HasValue) g.LabelTextHeight = 250.0;
                if (!g.Extension.HasValue) g.Extension = 1000.0;
            }

            for (int i = 0; i < doc.Structures.Count; i++)
            {
                var st = doc.Structures[i];
                if (st == null) continue;
                if (string.IsNullOrWhiteSpace(st.Tag)) st.Tag = $"ST-{(i + 1):D2}";
                if (st.Placement == null) st.Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } };
                if (st.Geometry == null) st.Geometry = new DslStructureGeometrySpec();
                if (st.Sections == null) st.Sections = new DslStructureSectionsSpec();
                if (st.Options == null) st.Options = new DslStructureOptionsSpec();
                if (st.Engineering == null) st.Engineering = new DslStructureEngineeringSpec();

                if (Enum.TryParse(st.StructureType ?? string.Empty, true, out ParametricStructureType stType) &&
                    Enum.IsDefined(typeof(ParametricStructureType), stType))
                {
                    ParametricComponentDesignInput preset = ResolveDefaultComponentInput(stType);
                    if (!st.Geometry.Span.HasValue && preset.SpanMm > 0) st.Geometry.Span = preset.SpanMm;
                    if (!st.Geometry.Length.HasValue && preset.WidthMm > 0) st.Geometry.Length = preset.WidthMm;
                    if (!st.Geometry.Height.HasValue && preset.HeightMm > 0) st.Geometry.Height = preset.HeightMm;
                    if (!st.Geometry.BayCount.HasValue) st.Geometry.BayCount = Math.Max(1, preset.GridCountX > 0 ? Math.Min(preset.GridCountX, 6) : 2);
                    if (!st.Geometry.SubHeight.HasValue) st.Geometry.SubHeight = Math.Max(1000.0, (st.Geometry.Height ?? 3600.0) * 0.25);

                    if (string.IsNullOrWhiteSpace(st.Sections.ColumnSection)) st.Sections.ColumnSection = "HW200x200x8x12";
                    if (string.IsNullOrWhiteSpace(st.Sections.BeamSection)) st.Sections.BeamSection = "HN300x150x6.5x9";
                    if (string.IsNullOrWhiteSpace(st.Sections.BraceSection)) st.Sections.BraceSection = "L100x100x8";
                    if (string.IsNullOrWhiteSpace(st.Material)) st.Material = "Q355B";
                    if (string.IsNullOrWhiteSpace(st.Engineering.SteelGrade)) st.Engineering.SteelGrade = preset.SteelGrade.ToString();
                }

                if (string.IsNullOrWhiteSpace(st.Options.SectionAlign)) st.Options.SectionAlign = "Center";
                if (string.IsNullOrWhiteSpace(st.Options.SectionOrientation)) st.Options.SectionOrientation = "Vertical";
                if (string.IsNullOrWhiteSpace(st.Options.PlanAlign)) st.Options.PlanAlign = "Center";
            }

            var connDefaults = new ConnectionDesignInput();
            for (int i = 0; i < doc.Connections.Count; i++)
            {
                var cn = doc.Connections[i];
                if (cn == null) continue;
                if (string.IsNullOrWhiteSpace(cn.ConnectionId)) cn.ConnectionId = $"JD-{(i + 1):D2}";
                if (cn.Placement == null) cn.Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } };
                if (cn.Frame == null) cn.Frame = new DslConnectionFrameSpec();
                if (cn.Frame.MainAxis == null || cn.Frame.MainAxis.Count != 3) cn.Frame.MainAxis = new List<double> { 0, 0, 1 };
                if (cn.Frame.SecondaryAxis == null || cn.Frame.SecondaryAxis.Count != 3) cn.Frame.SecondaryAxis = new List<double> { 1, 0, 0 };

                if (cn.Members == null) cn.Members = new DslConnectionMembersSpec();
                if (string.IsNullOrWhiteSpace(cn.Members.MainSection)) cn.Members.MainSection = connDefaults.MainSection.Name;
                if (string.IsNullOrWhiteSpace(cn.Members.SecondarySection)) cn.Members.SecondarySection = connDefaults.SecondarySection.Name;
                if (string.IsNullOrWhiteSpace(cn.Members.MainSteelGrade)) cn.Members.MainSteelGrade = connDefaults.MainSteelGrade.ToString();
                if (string.IsNullOrWhiteSpace(cn.Members.SecondarySteelGrade)) cn.Members.SecondarySteelGrade = connDefaults.SecondarySteelGrade.ToString();
                if (string.IsNullOrWhiteSpace(cn.Members.PlateSteelGrade)) cn.Members.PlateSteelGrade = connDefaults.PlateSteelGrade.ToString();
                if (!cn.Members.IntersectionAngleDeg.HasValue) cn.Members.IntersectionAngleDeg = connDefaults.IntersectionAngleDeg;

                if (cn.Loads == null) cn.Loads = new DslConnectionLoadsSpec();
                if (!cn.Loads.ShearKn.HasValue) cn.Loads.ShearKn = connDefaults.ShearKn;
                if (!cn.Loads.MomentKnM.HasValue) cn.Loads.MomentKnM = connDefaults.MomentKnM;
                if (!cn.Loads.AxialKn.HasValue) cn.Loads.AxialKn = connDefaults.AxialKn;
                if (!cn.Loads.SeismicIntensity.HasValue) cn.Loads.SeismicIntensity = connDefaults.SeismicIntensity;
                if (!cn.Loads.ImportanceFactorGamma0.HasValue) cn.Loads.ImportanceFactorGamma0 = connDefaults.ImportanceFactorGamma0;
                if (!cn.Loads.SeismicFactorGammaRE.HasValue) cn.Loads.SeismicFactorGammaRE = connDefaults.SeismicFactorGammaRE;

                if (cn.Detailing == null) cn.Detailing = new DslConnectionDetailingSpec();

                if (string.IsNullOrWhiteSpace(cn.NodeLabel) &&
                    Enum.TryParse(cn.ConnectionType ?? string.Empty, true, out ConnectionType ct) &&
                    Enum.IsDefined(typeof(ConnectionType), ct))
                {
                    var entry = ComponentStandardRegistry.GetByConnectionType(ct);
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.DisplayName))
                        cn.NodeLabel = entry.DisplayName;
                }
            }

            return doc;
        }

        private static ParametricComponentDesignInput ResolveDefaultComponentInput(ParametricStructureType type)
        {
            if (ParametricComponentEngineeringService.IsRound3ExtendedType(type))
                return ParametricComponentEngineeringService.CreateDefaultInputForExtended(type);

            return ParametricComponentDesignInput.CreateDefaultFor(type);
        }
    }
}
