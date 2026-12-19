using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Engineering;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// DSL -> IR 编译器：按依赖关系拓扑排序生成 ModelingExecutionPlan，
    /// 并将声明式 DSL 下沉为既有领域 DTO（AxisGridParams / AxisGrid*Options / ParametricComponentDesignInput / ConnectionDesignInput）。
    /// </summary>
    public static class DslIrCompiler
    {
        public static ModelingExecutionPlan Compile(DslSemanticResult semantic)
        {
            if (semantic == null) throw new ArgumentNullException(nameof(semantic));
            if (!semantic.IsValid || semantic.HydratedDocument == null)
                throw new InvalidOperationException("语义校验未通过，无法编译为建模执行计划（IR）。");

            DslDocument doc = semantic.HydratedDocument;
            var plan = new ModelingExecutionPlan
            {
                DslVersion = doc.DslVersion ?? "1.0.0",
                ProjectName = doc.Metadata?.ProjectName ?? string.Empty,
                Policy = doc.ValidationPolicy ?? new DslValidationPolicy()
            };

            int opSeq = 0;
            string NextOpId(string prefix) => $"{prefix}-{(++opSeq):D3}";

            // 阶段 1：轴网（无前置依赖）
            for (int i = 0; i < doc.AxisGrids.Count; i++)
            {
                var g = doc.AxisGrids[i];
                if (g == null || string.IsNullOrWhiteSpace(g.Id)) continue;
                string id = g.Id.Trim();
                if (!semantic.ResolvedAxisGrids.TryGetValue(id, out AxisGridParams gp)) continue;

                plan.Operations.Add(new CreateAxisGridOp
                {
                    OpId = NextOpId("OP-GRID"),
                    SourceNodeId = id,
                    GridId = id,
                    GridParams = gp
                });
            }

            // 阶段 2：轴网联动构件（依赖对应轴网）
            for (int i = 0; i < doc.GridModelings.Count; i++)
            {
                var gm = doc.GridModelings[i];
                if (gm == null || string.IsNullOrWhiteSpace(gm.Id)) continue;
                string gridId = (gm.GridId ?? string.Empty).Trim();
                var op = new GenerateGridMembersOp
                {
                    OpId = NextOpId("OP-GM"),
                    SourceNodeId = gm.Id.Trim(),
                    GridId = gridId,
                    MemberKind = (gm.Kind ?? string.Empty).Trim(),
                    DependsOn = string.IsNullOrEmpty(gridId) ? new List<string>() : new List<string> { gridId }
                };

                PopulateGridModelingOptions(op, gm.Options);
                plan.Operations.Add(op);
            }

            // 阶段 3：参数化构件与区域成套装配（若使用轴网交点定位，则依赖对应轴网）
            for (int i = 0; i < doc.Structures.Count; i++)
            {
                var st = doc.Structures[i];
                if (st == null || string.IsNullOrWhiteSpace(st.Id)) continue;
                if (!DslSemanticValidator.TryParseEnumStrict(st.StructureType, out ParametricStructureType stType))
                    continue;

                string id = st.Id.Trim();
                DslWorldPoint wp = semantic.ResolvedPlacements.TryGetValue(id, out DslWorldPoint p) ? p : new DslWorldPoint();
                var deps = new List<string>();
                if (st.Placement != null &&
                    string.Equals(st.Placement.Mode, "gridIntersection", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(st.Placement.GridId))
                {
                    deps.Add(st.Placement.GridId.Trim());
                }

                var buildSpec = BuildStructureSpec(st, stType, wp);
                var engInput = BuildEngineeringInput(doc, st, stType, buildSpec);

                plan.Operations.Add(new CreateStructureOp
                {
                    OpId = NextOpId("OP-ST"),
                    SourceNodeId = id,
                    DependsOn = deps,
                    StructureType = stType,
                    IsZoneAssembly = IsZoneAssemblyType(stType),
                    DecomposeToMembers = st.DecomposeToMembers.GetValueOrDefault(false),
                    BuildSpec = buildSpec,
                    EngineeringInput = engInput
                });
            }

            // 阶段 4：深化节点（依赖轴网与引用的主/次构件）
            for (int i = 0; i < doc.Connections.Count; i++)
            {
                var cn = doc.Connections[i];
                if (cn == null || string.IsNullOrWhiteSpace(cn.Id)) continue;
                if (!DslSemanticValidator.TryParseEnumStrict(cn.ConnectionType, out ConnectionType connType))
                    continue;

                string id = cn.Id.Trim();
                DslWorldPoint wp = semantic.ResolvedPlacements.TryGetValue(id, out DslWorldPoint p) ? p : new DslWorldPoint();
                var deps = new List<string>();
                if (cn.Placement != null &&
                    string.Equals(cn.Placement.Mode, "gridIntersection", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(cn.Placement.GridId))
                {
                    deps.Add(cn.Placement.GridId.Trim());
                }

                string mainRef = cn.Members?.MainRef?.Trim() ?? string.Empty;
                string secRef = cn.Members?.SecondaryRef?.Trim() ?? string.Empty;
                if (!string.IsNullOrEmpty(mainRef) && !deps.Contains(mainRef)) deps.Add(mainRef);
                if (!string.IsNullOrEmpty(secRef) && !deps.Contains(secRef)) deps.Add(secRef);

                ConnectionDesignInput designInput = BuildConnectionDesignInput(doc, cn, connType);

                plan.Operations.Add(new CreateConnectionOp
                {
                    OpId = NextOpId("OP-CN"),
                    SourceNodeId = id,
                    DependsOn = deps,
                    ConnectionType = connType,
                    DesignInput = designInput,
                    Origin = wp,
                    MainAxis = ToVector3Array(cn.Frame?.MainAxis, 0, 0, 1),
                    SecondaryAxis = ToVector3Array(cn.Frame?.SecondaryAxis, 1, 0, 0),
                    MainRefNodeId = mainRef,
                    SecondaryRefNodeId = secRef
                });
            }

            // 阶段 5：自由组合编组（依赖所有成员构件）
            for (int i = 0; i < doc.AssemblyGroups.Count; i++)
            {
                var grp = doc.AssemblyGroups[i];
                if (grp == null || string.IsNullOrWhiteSpace(grp.GroupName) || grp.MemberRefs == null || grp.MemberRefs.Count == 0)
                    continue;

                var members = new List<string>();
                for (int m = 0; m < grp.MemberRefs.Count; m++)
                {
                    if (!string.IsNullOrWhiteSpace(grp.MemberRefs[m]))
                        members.Add(grp.MemberRefs[m].Trim());
                }

                plan.Operations.Add(new AssignAssemblyGroupOp
                {
                    OpId = NextOpId("OP-GRP"),
                    SourceNodeId = grp.GroupName.Trim(),
                    DependsOn = new List<string>(members),
                    GroupName = grp.GroupName.Trim(),
                    MemberNodeIds = members
                });
            }

            return plan;
        }

        public static bool IsZoneAssemblyType(ParametricStructureType type)
        {
            return (type >= ParametricStructureType.PlatformAssembly && type <= ParametricStructureType.CanopyAssembly)
                || type == ParametricStructureType.SubstationSwitchyardAssembly
                || type == ParametricStructureType.IndustrialCorridorAssembly;
        }

        private static void PopulateGridModelingOptions(GenerateGridMembersOp op, DslGridModelingOptionsSpec opt)
        {
            if (string.Equals(op.MemberKind, "Columns", StringComparison.OrdinalIgnoreCase))
            {
                var c = new AxisGridColumnOptions();
                if (opt != null)
                {
                    if (opt.DefaultHeightMm.HasValue) c.DefaultHeightMm = opt.DefaultHeightMm.Value;
                    if (opt.SegmentedByStory.HasValue) c.SegmentedByStory = opt.SegmentedByStory.Value;
                    if (!string.IsNullOrWhiteSpace(opt.SectionName)) c.SectionName = opt.SectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.CornerSectionName)) c.CornerSectionName = opt.CornerSectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.EdgeSectionName)) c.EdgeSectionName = opt.EdgeSectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.Material)) c.Material = opt.Material.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.TagPrefix)) c.TagPrefix = opt.TagPrefix.Trim();
                    if (opt.XIndices != null) c.XIndices = new List<int>(opt.XIndices);
                    if (opt.YIndices != null) c.YIndices = new List<int>(opt.YIndices);
                    if (opt.LevelIndices != null) c.LevelIndices = new List<int>(opt.LevelIndices);
                }
                op.ColumnOptions = c;
            }
            else if (string.Equals(op.MemberKind, "Beams", StringComparison.OrdinalIgnoreCase))
            {
                var b = new AxisGridBeamOptions();
                if (opt != null)
                {
                    if (!string.IsNullOrWhiteSpace(opt.Direction) &&
                        DslSemanticValidator.TryParseEnumStrict(opt.Direction, out AxisGridBeamDirection dir))
                        b.Direction = dir;
                    if (!string.IsNullOrWhiteSpace(opt.PrimarySectionName)) b.PrimarySectionName = opt.PrimarySectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.SecondarySectionName)) b.SecondarySectionName = opt.SecondarySectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.Material)) b.Material = opt.Material.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.TagPrefix)) b.TagPrefix = opt.TagPrefix.Trim();
                    if (opt.IncludeSecondaryBeams.HasValue) b.IncludeSecondaryBeams = opt.IncludeSecondaryBeams.Value;
                    if (opt.SecondarySubdivisions.HasValue) b.SecondarySubdivisions = opt.SecondarySubdivisions.Value;
                    if (opt.XIndices != null) b.XIndices = new List<int>(opt.XIndices);
                    if (opt.YIndices != null) b.YIndices = new List<int>(opt.YIndices);
                    if (opt.LevelIndices != null) b.TargetLevelIndices = new List<int>(opt.LevelIndices);
                }
                op.BeamOptions = b;
            }
            else if (string.Equals(op.MemberKind, "Platform", StringComparison.OrdinalIgnoreCase))
            {
                var p = new AxisGridPlatformOptions();
                if (opt != null)
                {
                    if (opt.ThicknessMm.HasValue) p.ThicknessMm = opt.ThicknessMm.Value;
                    if (!string.IsNullOrWhiteSpace(opt.Material)) p.Material = opt.Material.Trim();
                    if (opt.IncludeHandrails.HasValue) p.IncludeHandrails = opt.IncludeHandrails.Value;
                    if (!string.IsNullOrWhiteSpace(opt.HandrailSectionName)) p.HandrailSectionName = opt.HandrailSectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.TagPrefix)) p.TagPrefix = opt.TagPrefix.Trim();
                }
                op.PlatformOptions = p;
            }
            else if (string.Equals(op.MemberKind, "Braces", StringComparison.OrdinalIgnoreCase))
            {
                var br = new AxisGridBraceOptions();
                if (opt != null)
                {
                    if (!string.IsNullOrWhiteSpace(opt.Direction) &&
                        DslSemanticValidator.TryParseEnumStrict(opt.Direction, out AxisGridBraceDirection bdir))
                        br.Direction = bdir;
                    if (opt.Pattern.HasValue) br.Pattern = opt.Pattern.Value;
                    if (!string.IsNullOrWhiteSpace(opt.SectionName)) br.SectionName = opt.SectionName.Trim();
                    if (!string.IsNullOrWhiteSpace(opt.Material)) br.Material = opt.Material.Trim();
                    if (opt.SegmentedByStory.HasValue) br.SegmentedByStory = opt.SegmentedByStory.Value;
                    if (opt.LevelIndices != null) br.LevelIndices = new List<int>(opt.LevelIndices);
                }
                op.BraceOptions = br;
            }
        }

        private static DslStructureBuildSpec BuildStructureSpec(DslStructureSpec st, ParametricStructureType stType, DslWorldPoint wp)
        {
            return new DslStructureBuildSpec
            {
                Tag = string.IsNullOrWhiteSpace(st.Tag) ? st.Id : st.Tag.Trim(),
                StructureType = stType,
                Origin = wp,
                Span = st.Geometry?.Span ?? 3000.0,
                Length = st.Geometry?.Length ?? 1500.0,
                Height = st.Geometry?.Height ?? 3600.0,
                SubHeight = st.Geometry?.SubHeight ?? 1800.0,
                BayCount = st.Geometry?.BayCount ?? 2,
                ColumnSection = st.Sections?.ColumnSection ?? "HW200x200x8x12",
                BeamSection = st.Sections?.BeamSection ?? "HN300x150x6.5x9",
                BraceSection = st.Sections?.BraceSection ?? "L100x100x8",
                Material = st.Material ?? "Q355B",
                SectionAlign = st.Options?.SectionAlign ?? "Center",
                SectionOrientation = st.Options?.SectionOrientation ?? "Vertical",
                PlanAlign = st.Options?.PlanAlign ?? "Center",
                PlateThicknessMm = st.Geometry?.PlateThicknessMm ?? 12.0
            };
        }

        private static ParametricComponentDesignInput BuildEngineeringInput(
            DslDocument doc,
            DslStructureSpec st,
            ParametricStructureType stType,
            DslStructureBuildSpec buildSpec)
        {
            ParametricComponentDesignInput input = ParametricComponentEngineeringService.IsRound3ExtendedType(stType)
                ? ParametricComponentEngineeringService.CreateDefaultInputForExtended(stType)
                : ParametricComponentDesignInput.CreateDefaultFor(stType);

            input.ComponentId = buildSpec.Tag;
            input.ComponentType = stType;
            if (!string.IsNullOrWhiteSpace(doc.Metadata?.ProjectName)) input.ProjectName = doc.Metadata.ProjectName;
            if (!string.IsNullOrWhiteSpace(doc.Metadata?.Designer)) input.Designer = doc.Metadata.Designer;

            if (st.Geometry != null)
            {
                if (st.Geometry.Span.HasValue && st.Geometry.Span.Value > 0) input.SpanMm = st.Geometry.Span.Value;
                if (st.Geometry.Length.HasValue && st.Geometry.Length.Value > 0) input.WidthMm = st.Geometry.Length.Value;
                if (st.Geometry.Height.HasValue && st.Geometry.Height.Value > 0) input.HeightMm = st.Geometry.Height.Value;
                if (st.Geometry.BayCount.HasValue && st.Geometry.BayCount.Value > 0) input.GridCountX = st.Geometry.BayCount.Value;
                if (st.Geometry.WallThicknessMm.HasValue && st.Geometry.WallThicknessMm.Value > 0) input.WallThicknessMm = st.Geometry.WallThicknessMm.Value;
                if (st.Geometry.DiameterMm.HasValue && st.Geometry.DiameterMm.Value > 0) input.DiameterMm = st.Geometry.DiameterMm.Value;
            }

            if (st.Engineering != null)
            {
                if (!string.IsNullOrWhiteSpace(st.Engineering.SteelGrade) &&
                    DslSemanticValidator.TryParseEnumStrict(st.Engineering.SteelGrade, out SteelGrade grade))
                    input.SteelGrade = grade;
                if (st.Engineering.ImportanceFactorGamma0.HasValue) input.ImportanceFactorGamma0 = st.Engineering.ImportanceFactorGamma0.Value;
                if (st.Engineering.UniformLoadKnPerM.HasValue) input.UniformLoadKnPerM = st.Engineering.UniformLoadKnPerM.Value;
                if (st.Engineering.AreaLoadKnPerM2.HasValue) input.AreaLoadKnPerM2 = st.Engineering.AreaLoadKnPerM2.Value;
                if (st.Engineering.ConcentratedLoadKn.HasValue) input.ConcentratedLoadKn = st.Engineering.ConcentratedLoadKn.Value;
                if (st.Engineering.WindPressureKnPerM2.HasValue) input.WindPressureKnPerM2 = st.Engineering.WindPressureKnPerM2.Value;
            }

            // 仅在既有引擎允许单根型钢覆盖时应用截面尺寸（复用 ParametricComponentEngineeringService.ApplySectionProfileIfEligible）
            SectionProfile colProf = SectionCatalogService.TryFindByName(buildSpec.ColumnSection);
            if (colProf != null)
            {
                ParametricComponentEngineeringService.ApplySectionProfileIfEligible(input, colProf);
            }

            return input;
        }

        private static ConnectionDesignInput BuildConnectionDesignInput(
            DslDocument doc,
            DslConnectionSpec cn,
            ConnectionType connType)
        {
            var input = new ConnectionDesignInput
            {
                ConnectionId = string.IsNullOrWhiteSpace(cn.ConnectionId) ? cn.Id : cn.ConnectionId.Trim(),
                NodeLabel = string.IsNullOrWhiteSpace(cn.NodeLabel) ? connType.ToString() : cn.NodeLabel.Trim(),
                ProjectName = doc.Metadata?.ProjectName ?? "工业钢结构参数化工程",
                Designer = doc.Metadata?.Designer ?? "SteelStructureSuite",
                ConnectionType = connType
            };

            if (cn.Members != null)
            {
                if (!string.IsNullOrWhiteSpace(cn.Members.MainSection))
                    input.MainSection = SectionCatalogService.TryFindByName(cn.Members.MainSection.Trim())
                                        ?? SectionCatalogService.GetSectionOrDefault(cn.Members.MainSection.Trim());
                if (!string.IsNullOrWhiteSpace(cn.Members.SecondarySection))
                    input.SecondarySection = SectionCatalogService.TryFindByName(cn.Members.SecondarySection.Trim())
                                             ?? SectionCatalogService.GetSectionOrDefault(cn.Members.SecondarySection.Trim());
                if (DslSemanticValidator.TryParseEnumStrict(cn.Members.MainSteelGrade, out SteelGrade mg))
                    input.MainSteelGrade = mg;
                if (DslSemanticValidator.TryParseEnumStrict(cn.Members.SecondarySteelGrade, out SteelGrade sg))
                    input.SecondarySteelGrade = sg;
                if (DslSemanticValidator.TryParseEnumStrict(cn.Members.PlateSteelGrade, out SteelGrade pg))
                    input.PlateSteelGrade = pg;
                if (cn.Members.IntersectionAngleDeg.HasValue)
                    input.IntersectionAngleDeg = cn.Members.IntersectionAngleDeg.Value;
            }

            if (cn.Loads != null)
            {
                if (cn.Loads.ShearKn.HasValue) input.ShearKn = cn.Loads.ShearKn.Value;
                if (cn.Loads.MomentKnM.HasValue) input.MomentKnM = cn.Loads.MomentKnM.Value;
                if (cn.Loads.AxialKn.HasValue) input.AxialKn = cn.Loads.AxialKn.Value;
                if (cn.Loads.SeismicIntensity.HasValue) input.SeismicIntensity = cn.Loads.SeismicIntensity.Value;
                if (cn.Loads.ImportanceFactorGamma0.HasValue) input.ImportanceFactorGamma0 = cn.Loads.ImportanceFactorGamma0.Value;
                if (cn.Loads.SeismicFactorGammaRE.HasValue) input.SeismicFactorGammaRE = cn.Loads.SeismicFactorGammaRE.Value;
            }

            var d = cn.Detailing;
            if (d != null)
            {
                if (d.PlateThicknessMm.HasValue) input.PlateThicknessMm = d.PlateThicknessMm.Value;
                if (d.PlateWidthMm.HasValue) input.PlateWidthMm = d.PlateWidthMm.Value;
                if (d.PlateHeightMm.HasValue) input.PlateHeightMm = d.PlateHeightMm.Value;
                if (d.IsExtendedEndPlate.HasValue) input.IsExtendedEndPlate = d.IsExtendedEndPlate.Value;
                if (d.EndPlateTopExtensionMm.HasValue) input.EndPlateTopExtensionMm = d.EndPlateTopExtensionMm.Value;
                if (d.EndPlateBottomExtensionMm.HasValue) input.EndPlateBottomExtensionMm = d.EndPlateBottomExtensionMm.Value;
                if (d.HasColumnWebStiffener.HasValue) input.HasColumnWebStiffener = d.HasColumnWebStiffener.Value;
                if (d.ColumnStiffenerThicknessMm.HasValue) input.ColumnStiffenerThicknessMm = d.ColumnStiffenerThicknessMm.Value;
                if (d.HasEndPlateStiffener.HasValue) input.HasEndPlateStiffener = d.HasEndPlateStiffener.Value;
                if (d.EndPlateStiffenerThicknessMm.HasValue) input.EndPlateStiffenerThicknessMm = d.EndPlateStiffenerThicknessMm.Value;

                if (DslSemanticValidator.TryParseEnumStrict(d.BoltKind, out BoltConnectionKind bk)) input.BoltKind = bk;
                if (DslSemanticValidator.TryParseEnumStrict(d.BoltGrade, out BoltGrade bg)) input.BoltGrade = bg;
                if (!string.IsNullOrWhiteSpace(d.BoltDesignation))
                {
                    var boltItem = BoltCatalogService.GetByDesignation(d.BoltDesignation.Trim());
                    if (boltItem != null) input.BoltDiameterMm = boltItem.DiameterMm;
                }
                if (d.BoltDiameterMm.HasValue) input.BoltDiameterMm = d.BoltDiameterMm.Value;
                if (d.BoltRows.HasValue) input.BoltRows = d.BoltRows.Value;
                if (d.BoltColumns.HasValue) input.BoltColumns = d.BoltColumns.Value;
                if (d.BoltPitchMm.HasValue) input.BoltPitchMm = d.BoltPitchMm.Value;
                if (d.BoltGaugeMm.HasValue) input.BoltGaugeMm = d.BoltGaugeMm.Value;
                if (d.EdgeDistanceMm.HasValue) input.EdgeDistanceMm = d.EdgeDistanceMm.Value;
                if (d.EndDistanceMm.HasValue) input.EndDistanceMm = d.EndDistanceMm.Value;

                if (DslSemanticValidator.TryParseEnumStrict(d.WeldElectrode, out WeldElectrode we)) input.WeldElectrode = we;
                if (DslSemanticValidator.TryParseEnumStrict(d.WeldQualityGrade, out WeldQualityGrade wg)) input.WeldQualityGrade = wg;
                if (d.IsFlangeFullPenetrationWeld.HasValue) input.IsFlangeFullPenetrationWeld = d.IsFlangeFullPenetrationWeld.Value;
                if (d.WebFilletLegMm.HasValue) input.WebFilletLegMm = d.WebFilletLegMm.Value;
                if (d.FlangeFilletLegMm.HasValue) input.FlangeFilletLegMm = d.FlangeFilletLegMm.Value;

                if (d.IsRectangularTubularJoint.HasValue) input.IsRectangularTubularJoint = d.IsRectangularTubularJoint.Value;
                if (d.TubularGapMm.HasValue) input.TubularGapMm = d.TubularGapMm.Value;
                if (d.KkOutOfPlaneAngleDeg.HasValue) input.KkOutOfPlaneAngleDeg = d.KkOutOfPlaneAngleDeg.Value;
                if (d.KkLongitudinalGapMm.HasValue) input.KkLongitudinalGapMm = d.KkLongitudinalGapMm.Value;
                if (d.KkTransverseGapMm.HasValue) input.KkTransverseGapMm = d.KkTransverseGapMm.Value;
                if (d.CastLegCount.HasValue) input.CastLegCount = d.CastLegCount.Value;
                if (d.CastTransitionRadiusMm.HasValue) input.CastTransitionRadiusMm = d.CastTransitionRadiusMm.Value;
                if (d.DamperPinDiameterMm.HasValue) input.DamperPinDiameterMm = d.DamperPinDiameterMm.Value;
                if (d.DamperPinHoleDiameterMm.HasValue) input.DamperPinHoleDiameterMm = d.DamperPinHoleDiameterMm.Value;
                if (d.DamperEarEndDistMm.HasValue) input.DamperEarEndDistMm = d.DamperEarEndDistMm.Value;
                if (DslSemanticValidator.TryParseEnumStrict(d.URibCutoutKind, out URibCutoutKind uk)) input.URibCutoutKind = uk;
                if (d.DeckPlateThicknessMm.HasValue) input.DeckPlateThicknessMm = d.DeckPlateThicknessMm.Value;
                if (d.URibCutoutRadiusMm.HasValue) input.URibCutoutRadiusMm = d.URibCutoutRadiusMm.Value;
                if (d.XBraceCrossingClearanceMm.HasValue) input.XBraceCrossingClearanceMm = d.XBraceCrossingClearanceMm.Value;
                if (d.XBraceCrossingAngleDeg.HasValue) input.XBraceCrossingAngleDeg = d.XBraceCrossingAngleDeg.Value;
            }

            return input;
        }

        private static double[] ToVector3Array(List<double> vec, double dx, double dy, double dz)
        {
            if (vec != null && vec.Count == 3)
                return new double[] { vec[0], vec[1], vec[2] };
            return new double[] { dx, dy, dz };
        }
    }
}
