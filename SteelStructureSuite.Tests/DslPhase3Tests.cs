using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// SteelStructureDSL Phase 3 无头单元测试：
    /// 覆盖字段级差分、增量更新计划路由（保留未变更 Handle）、Round-Trip 无损校验、
    /// 反向导出无头映射、AI 自修复建议引擎及 SS_DSL_EXPORT_SELECTION 菜单注册审计。
    /// </summary>
    public class DslPhase3Tests
    {
        private static DslDocument BuildBaselineDocument()
        {
            return new DslDocument
            {
                DslVersion = "1.0.0",
                Metadata = new DslMetadata
                {
                    ProjectName = "Phase3 增量与往返测试工程",
                    Designer = "SteelStructureSuite",
                    Units = new DslUnitsSpec()
                },
                ValidationPolicy = new DslValidationPolicy
                {
                    Mode = "strict"
                },
                AxisGrids = new List<DslAxisGridSpec>
                {
                    new DslAxisGridSpec
                    {
                        Id = "GRID-01",
                        Mode = "ThreeDimensional",
                        Origin = new List<double> { 0, 0, 0 },
                        XAxis = new DslAxisXSpec { StartNumber = 1, Step = 1, Digits = 1, Spacings = new List<double> { 6000, 6000 } },
                        YAxis = new DslAxisYSpec { LabelMode = "Alphabetic", StartLetter = "A", Step = 1, Spacings = new List<double> { 6000 } },
                        Levels = new List<double> { 0, 4500 }
                    }
                },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "COL-01",
                        Tag = "C1",
                        StructureType = "PortalFrame",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 }, RotationDeg = 0 },
                        Geometry = new DslStructureGeometrySpec { Span = 12000, Length = 6000, Height = 6000, SubHeight = 3000, BayCount = 2 },
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                        Material = "Q355B"
                    },
                    new DslStructureSpec
                    {
                        Id = "PLAT-01",
                        Tag = "P1",
                        StructureType = "SpacePlatform",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 15000, 0, 0 }, RotationDeg = 0 },
                        Geometry = new DslStructureGeometrySpec { Span = 6000, Length = 6000, Height = 3600, SubHeight = 1800, BayCount = 2 },
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                        Material = "Q355B"
                    }
                },
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-01",
                        ConnectionId = "J-01",
                        NodeLabel = "梁柱端板刚接",
                        ConnectionType = "BeamColumnEndPlateMoment",
                        Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 6000 } },
                        Frame = new DslConnectionFrameSpec
                        {
                            MainAxis = new List<double> { 0, 0, 1 },
                            SecondaryAxis = new List<double> { 1, 0, 0 }
                        },
                        Members = new DslConnectionMembersSpec
                        {
                            MainRef = "COL-01",
                            SecondaryRef = "PLAT-01",
                            MainSection = "HW250x250x9x14",
                            SecondarySection = "HN300x150x6.5x9",
                            MainSteelGrade = "Q355",
                            SecondarySteelGrade = "Q355",
                            PlateSteelGrade = "Q355"
                        },
                        Loads = new DslConnectionLoadsSpec { ShearKn = 120, MomentKnM = 65, AxialKn = 20 },
                        Detailing = new DslConnectionDetailingSpec
                        {
                            BoltDesignation = "M20",
                            BoltGrade = "Grade10_9S",
                            BoltRows = 4,
                            BoltColumns = 2,
                            PlateThicknessMm = 20
                        }
                    }
                }
            };
        }

        private static DslDocument CloneDoc(DslDocument src)
        {
            string json = DslJsonCodec.SerializeDocument(src);
            var parsed = DslDocumentParser.Parse(json);
            Assert.True(parsed.IsSuccess);
            return parsed.Document;
        }

        private static DslTraceRecord BuildTraceForBaseline()
        {
            var trace = new DslTraceRecord
            {
                PlanId = "PLAN-BASE-01",
                DslVersion = "1.0.0",
                ExecutedAtUtc = "2026-12-19T00:00:00Z"
            };
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "GRID-01", Kind = "AxisGrid", GridId = "GRID-01" });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "COL-01", Kind = "Structure", PrimaryHandle = "A101", HandleCount = 1 });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "PLAT-01", Kind = "Structure", PrimaryHandle = "A102", HandleCount = 1 });
            trace.Mappings.Add(new DslTraceMappingItem { NodeId = "CN-01", Kind = "Connection", PrimaryHandle = "B201", HandleCount = 6 });
            return trace;
        }

        [Fact]
        public void Differ_IdenticalDocuments_ProducesZeroChangesAndAllUnchanged()
        {
            DslDocument docA = BuildBaselineDocument();
            DslDocument docB = CloneDoc(docA);

            DslDiffResult diff = DslDocumentDiffer.Diff(docA, docB);

            Assert.False(diff.HasChanges);
            Assert.Empty(diff.Changes);
            Assert.Contains("GRID-01", diff.UnchangedNodeIds);
            Assert.Contains("COL-01", diff.UnchangedNodeIds);
            Assert.Contains("PLAT-01", diff.UnchangedNodeIds);
            Assert.Contains("CN-01", diff.UnchangedNodeIds);
        }

        [Fact]
        public void Differ_StructureParamChange_SameType_DoesNotRequireRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].Geometry.Span = 15000;
            newDoc.Structures[0].Sections.ColumnSection = "HW300x300x10x15";

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);

            Assert.True(diff.HasChanges);
            Assert.Equal(1, diff.ModifiedCount);
            Assert.Equal(0, diff.AddedCount);
            Assert.Equal(0, diff.RemovedCount);

            DslNodeChange ch = diff.Changes.Single();
            Assert.Equal("COL-01", ch.NodeId);
            Assert.Equal("Structure", ch.Category);
            Assert.Equal(DslChangeKind.Modified, ch.ChangeKind);
            Assert.False(ch.RequiresRecreate);
            Assert.Contains("geometry.span", ch.ChangedFields);
            Assert.Contains("sections.columnSection", ch.ChangedFields);
            Assert.Contains("PLAT-01", diff.UnchangedNodeIds);
            Assert.Contains("GRID-01", diff.UnchangedNodeIds);
        }

        [Fact]
        public void Differ_StructureTypeChange_RequiresRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].StructureType = "SpacePlatform";

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslNodeChange ch = diff.Changes.Single(c => c.NodeId == "COL-01");

            Assert.True(ch.RequiresRecreate);
            Assert.Contains("structureType", ch.ChangedFields);
        }

        [Fact]
        public void Differ_ConnectionParamChange_AlwaysRequiresRecreate()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections[0].Detailing.BoltRows = 6;

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslNodeChange ch = diff.Changes.Single(c => c.NodeId == "CN-01");

            Assert.Equal(DslChangeKind.Modified, ch.ChangeKind);
            Assert.True(ch.RequiresRecreate);
            Assert.Contains("detailing.boltRows", ch.ChangedFields);
        }

        [Fact]
        public void IncrementalPlan_StructureModified_RoutesToUpdateInPlaceAndPreservesUnchanged()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Structures[0].Geometry.Height = 7200;

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);
            Assert.NotNull(targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            Assert.Equal(1, inc.InPlaceUpdatedCount);
            Assert.Equal(3, inc.PreservedCount);
            Assert.Equal(0, inc.RecreatedCount);
            Assert.Equal(0, inc.AddedCount);
            Assert.Equal(0, inc.DeletedCount);

            DslIncrementalAction updateAct = inc.Actions.Single(a => a.NodeId == "COL-01");
            Assert.Equal(DslIncrementalActionKind.UpdateStructureInPlace, updateAct.ActionKind);
            Assert.Equal("A101", updateAct.TargetHandle);

            DslIncrementalAction platAct = inc.Actions.Single(a => a.NodeId == "PLAT-01");
            Assert.Equal(DslIncrementalActionKind.Preserve, platAct.ActionKind);
            Assert.Equal("A102", platAct.TargetHandle);
        }

        [Fact]
        public void IncrementalPlan_AxisGridModified_RoutesToSyncAxisGrid()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.AxisGrids[0].XAxis.Spacings = new List<double> { 7500, 7500 };

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            DslIncrementalAction gridAct = inc.Actions.Single(a => a.NodeId == "GRID-01");
            Assert.Equal(DslIncrementalActionKind.SyncAxisGrid, gridAct.ActionKind);
            Assert.Equal("GRID-01", gridAct.TargetGridId);
            Assert.Equal(1, inc.SyncedGridCount);
            Assert.Equal(3, inc.PreservedCount);
        }

        [Fact]
        public void IncrementalPlan_ConnectionModified_RoutesToRecreateNode()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections[0].Detailing.PlateThicknessMm = 24;

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            DslIncrementalAction cnAct = inc.Actions.Single(a => a.NodeId == "CN-01");
            Assert.Equal(DslIncrementalActionKind.RecreateNode, cnAct.ActionKind);
            Assert.Equal("B201", cnAct.TargetHandle);
            Assert.Equal(1, inc.RecreatedCount);
            Assert.Equal(3, inc.PreservedCount);
        }

        [Fact]
        public void IncrementalPlan_AddedAndRemovedNodes_DeletesDownstreamBeforeAddingNew()
        {
            DslDocument oldDoc = BuildBaselineDocument();
            DslDocument newDoc = CloneDoc(oldDoc);
            newDoc.Connections.Clear();
            newDoc.Structures.RemoveAll(s => s.Id == "PLAT-01");
            newDoc.Structures.Add(new DslStructureSpec
            {
                Id = "RACK-02",
                Tag = "PR2",
                StructureType = "SpacePlatform",
                Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 20000, 0, 0 } },
                Geometry = new DslStructureGeometrySpec { Span = 6000, Length = 6000, Height = 5000, SubHeight = 2500, BayCount = 2 },
                Sections = new DslStructureSectionsSpec { ColumnSection = "HW250x250x9x14", BeamSection = "HN300x150x6.5x9", BraceSection = "L100x100x8" },
                Material = "Q355B"
            });

            string newJson = DslJsonCodec.SerializeDocument(newDoc);
            DslEngineeringGate.DryRun(newJson, out ModelingExecutionPlan targetPlan);

            DslDiffResult diff = DslDocumentDiffer.Diff(oldDoc, newDoc);
            DslIncrementalPlan inc = DslDocumentDiffer.BuildIncrementalPlan(diff, targetPlan, BuildTraceForBaseline());

            Assert.Equal(2, inc.DeletedCount);
            Assert.Equal(1, inc.AddedCount);
            Assert.Equal(2, inc.PreservedCount);

            Assert.Equal(DslIncrementalActionKind.DeleteNode, inc.Actions[0].ActionKind);
            Assert.Equal("CN-01", inc.Actions[0].NodeId);
            Assert.Equal(DslIncrementalActionKind.DeleteNode, inc.Actions[1].ActionKind);
            Assert.Equal("PLAT-01", inc.Actions[1].NodeId);

            DslIncrementalAction added = inc.Actions.Single(a => a.NodeId == "RACK-02");
            Assert.Equal(DslIncrementalActionKind.AddNode, added.ActionKind);
        }

        [Fact]
        public void RoundTripVerifier_ComplexDocument_IsLosslessWithDeterministicSha256()
        {
            DslDocument doc = BuildBaselineDocument();
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal(0, rt.DifferenceCount);
            Assert.Equal(64, rt.OriginalJsonSha256.Length);
            Assert.Equal(rt.OriginalJsonSha256, rt.RoundTrippedJsonSha256);
        }

        [Fact]
        public void RoundTripVerifier_FromAxisGridParams_PreservesAllGeometryAndSurvivesRoundTrip()
        {
            var gp = new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = 1200,
                OriginY = 3400,
                OriginZ = 500,
                XStartNumber = 1,
                XNumberStep = 1,
                XNumberDigits = 2,
                XSpacings = new List<double> { 6000, 7500, 6000 },
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YNumberStep = 1,
                YSkipIoZ = true,
                YSpacings = new List<double> { 8000, 8000 },
                Levels = new List<double> { 0, 4200, 8400 },
                LevelLabels = new List<string> { "±0.000", "+4.200", "+8.400" },
                SlopePercent = 3.5,
                SlopeDirection = AxisGridSlopeDirection.AlongX,
                DrawBubbles = true,
                BubbleRadius = 450,
                LabelTextHeight = 320,
                Extension = 1800
            };

            DslAxisGridSpec spec = DslRoundTripVerifier.FromAxisGridParams("GRID-EXP-01", gp);
            var doc = new DslDocument { DslVersion = "1.0.0", AxisGrids = new List<DslAxisGridSpec> { spec } };
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal("GRID-EXP-01", spec.Id);
            Assert.Equal(3, spec.XAxis.Spacings.Count);
            Assert.Equal(3.5, spec.SlopePercent.GetValueOrDefault(), 6);
        }

        [Fact]
        public void RoundTripVerifier_FromConnectionInput_PreservesKkJointAndBoltsLosslessly()
        {
            var input = new ConnectionDesignInput
            {
                ConnectionId = "KK-01",
                NodeLabel = "空间KK型相贯节点",
                ConnectionType = ConnectionType.TubularKTJointWelded,
                MainSection = SectionCatalogService.TryFindByName("P273x10") ?? new SectionProfile { Name = "P273x10" },
                SecondarySection = SectionCatalogService.TryFindByName("P159x6") ?? new SectionProfile { Name = "P159x6" },
                MainSteelGrade = SteelGrade.Q355,
                SecondarySteelGrade = SteelGrade.Q355,
                PlateSteelGrade = SteelGrade.Q355,
                IntersectionAngleDeg = 45,
                ShearKn = 90,
                AxialKn = 180,
                BoltKind = BoltConnectionKind.HighStrengthFriction,
                BoltGrade = BoltGrade.Grade10_9S,
                BoltDiameterMm = 20,
                BoltRows = 4,
                BoltColumns = 2,
                KkOutOfPlaneAngleDeg = 60,
                KkLongitudinalGapMm = 40,
                KkTransverseGapMm = 35
            };

            DslConnectionSpec spec = DslRoundTripVerifier.FromConnectionInput(
                "CN-KK-01", input, 1000, 2000, 3000,
                new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 },
                "CHORD-01", "BRACE-01");

            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec { Id = "CHORD-01", StructureType = "PortalFrame", Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 0, 0, 0 } } },
                    new DslStructureSpec { Id = "BRACE-01", StructureType = "PortalFrame", Placement = new DslPlacementSpec { Mode = "world", Origin = new List<double> { 3000, 0, 0 } } }
                },
                Connections = new List<DslConnectionSpec> { spec }
            };
            DslRoundTripReport rt = DslRoundTripVerifier.Verify(doc);

            Assert.True(rt.IsLossless, string.Join("; ", rt.Differences));
            Assert.Equal("CHORD-01", spec.Members.MainRef);
            Assert.Equal("BRACE-01", spec.Members.SecondaryRef);
            Assert.Equal(60.0, spec.Detailing.KkOutOfPlaneAngleDeg.GetValueOrDefault(), 6);
            Assert.Equal("M20", spec.Detailing.BoltDesignation);
        }

        [Fact]
        public void AutoRepairAdvisor_IllegalSectionAndBolt_GeneratesStructuredRepairSuggestions()
        {
            DslDocument doc = BuildBaselineDocument();
            doc.Structures[0].Sections.ColumnSection = "HW250x250x999";
            doc.Connections[0].Detailing.BoltDesignation = "M999";

            string json = DslJsonCodec.SerializeDocument(doc);
            DslValidationReport report = DslEngineeringGate.DryRun(json, out _);

            Assert.False(report.CanExecute);
            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report, doc);

            Assert.Contains(suggestions, s => s.SourceCode == "DSL-SEC-001");
            Assert.Contains(suggestions, s => s.SourceCode == "DSL-BOLT-001");
            Assert.All(suggestions, s =>
            {
                Assert.False(string.IsNullOrWhiteSpace(s.SourceCode));
                Assert.False(string.IsNullOrWhiteSpace(s.Rationale));
            });
        }

        [Fact]
        public void AutoRepairAdvisor_KkBetaFailure_RecommendsValidStandardPipeSection()
        {
            var mainPipe = SectionCatalogService.GetAllSections()
                .FirstOrDefault(s => s.ShapeType == SectionShapeType.PipeTube && s.H >= 200);
            Assert.NotNull(mainPipe);

            var doc = new DslDocument
            {
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-KK-BAD",
                        ConnectionType = "TubularKTJointWelded",
                        Members = new DslConnectionMembersSpec { MainSection = mainPipe.Name, SecondarySection = mainPipe.Name }
                    }
                }
            };

            var report = new DslValidationReport { PolicyMode = "strict", CanExecute = false };
            var nodeRes = new DslGateNodeResult
            {
                NodeId = "CN-KK-BAD",
                Kind = "Connection",
                TypeName = "TubularKTJointWelded",
                Status = CheckSeverity.Fail
            };
            nodeRes.Findings.Add(new ReviewFinding
            {
                FindingId = "KK-3D-BETA",
                Severity = CheckSeverity.Fail,
                Title = "支管与主管外径比 β 超限",
                ActualValue = "0.95",
                RequiredValue = "≤ 0.78",
                CodeClause = "GB 50017-2017 第13.3节",
                Recommendation = "减小支管直径以满足 β ≤ 0.78"
            });
            report.NodeResults.Add(nodeRes);

            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report, doc);

            DslRepairSuggestion sug = Assert.Single(suggestions);
            Assert.Equal("CN-KK-BAD", sug.NodeId);
            Assert.Equal("KK-3D-BETA", sug.SourceCode);
            Assert.Equal("members.secondarySection", sug.TargetPath);
            Assert.False(string.IsNullOrWhiteSpace(sug.RecommendedValue));
            var recSec = SectionCatalogService.TryFindByName(sug.RecommendedValue);
            Assert.NotNull(recSec);
            Assert.True(recSec.H / mainPipe.H <= 0.78 + 1e-6);
        }

        [Fact]
        public void AutoRepairAdvisor_PassingReport_ReturnsEmptyList()
        {
            var report = new DslValidationReport { PolicyMode = "strict", CanExecute = true };
            var nodeRes = new DslGateNodeResult
            {
                NodeId = "COL-01",
                Kind = "Structure",
                TypeName = "PortalFrame",
                Status = CheckSeverity.Pass
            };
            nodeRes.Findings.Add(new ReviewFinding
            {
                FindingId = "OK-01",
                Severity = CheckSeverity.Pass,
                Title = "通过"
            });
            report.NodeResults.Add(nodeRes);

            List<DslRepairSuggestion> suggestions = DslAutoRepairAdvisor.SuggestRepairs(report);
            Assert.Empty(suggestions);
        }

        [Fact]
        public void ComponentStandardRegistry_RegistersExportSelectionAndPassesMenuAudit()
        {
            StandardCatalogEntry entry = ComponentStandardRegistry.GetByCommand("SS_DSL_EXPORT_SELECTION");
            Assert.NotNull(entry);
            Assert.Equal("CMD_DSL_EXPORT_SELECTION", entry.Key);
            Assert.Equal("tplsave", entry.Glyph);
            Assert.Contains("SteelStructureDSL", entry.PrimaryStandardCode);

            RibbonMenuAuditResult audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"Menu audit failed: duplicates={audit.DuplicateCommands.Count}, missing={audit.MissingStandardCitations.Count}");
            Assert.Equal(6, audit.TotalPanels);
            Assert.Empty(audit.DuplicateCommands);
            Assert.Empty(audit.MissingStandardCitations);
            Assert.Empty(audit.UncoveredStructureTypes);
            Assert.Empty(audit.UncoveredConnectionTypes);
        }
    }
}
