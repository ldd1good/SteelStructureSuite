using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class DslPhase2Tests
    {
        private const string CompliantMultiEntityDsl = @"{
          ""dslVersion"": ""1.0.0"",
          ""minSuiteVersion"": ""2.4.0"",
          ""validationPolicy"": {
            ""mode"": ""strict"",
            ""enforceConstructionBounds"": true,
            ""enforceEngineeringReview"": true,
            ""allowSectionFallback"": false
          },
          ""axisGrids"": [
            {
              ""id"": ""G-P2"",
              ""xAxis"": { ""spacings"": [6000, 6000] },
              ""yAxis"": { ""labelMode"": ""Alphabetic"", ""startLetter"": ""A"", ""spacings"": [6000] },
              ""levels"": [0, 6000]
            }
          ],
          ""gridModelings"": [
            {
              ""id"": ""GM-P2"",
              ""gridId"": ""G-P2"",
              ""kind"": ""Columns"",
              ""options"": { ""sectionName"": ""HW350x350x12x19"", ""material"": ""Q355B"" }
            }
          ],
          ""structures"": [
            {
              ""id"": ""ST-P2-1"",
              ""structureType"": ""CableStayedBridgePylonAnchor"",
              ""placement"": { ""mode"": ""gridIntersection"", ""gridId"": ""G-P2"", ""xAxis"": ""1"", ""yAxis"": ""A"", ""level"": 0 },
              ""geometry"": { ""span"": 18000, ""length"": 24000, ""height"": 90000, ""bayCount"": 3 },
              ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""BOX600x400x18x24"", ""braceSection"": ""P450x12"" },
              ""material"": ""Q355B"",
              ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 6500.0, ""windPressureKnPerM2"": 0.85 }
            }
          ],
          ""connections"": [
            {
              ""id"": ""CN-P2-1"",
              ""connectionType"": ""TubularKKJointWelded"",
              ""placement"": { ""mode"": ""gridIntersection"", ""gridId"": ""G-P2"", ""xAxis"": ""2"", ""yAxis"": ""A"", ""level"": 6000 },
              ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
              ""members"": { ""mainRef"": ""ST-P2-1"", ""mainSection"": ""P450x12"", ""secondarySection"": ""P245x8"", ""intersectionAngleDeg"": 55.0 },
              ""loads"": { ""shearKn"": 120.0, ""momentKnM"": 25.0, ""axialKn"": 420.0 },
              ""detailing"": { ""kkOutOfPlaneAngleDeg"": 60.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
            }
          ],
          ""assemblyGroups"": [
            { ""groupName"": ""GRP-P2"", ""memberRefs"": [""ST-P2-1""] }
          ]
        }";

        // =========================================================================
        // 1. Runtime Symbol Table Tests
        // =========================================================================

        [Fact]
        public void SymbolTable_RegisterEntity_NormalizesHandleAndSupportsCaseInsensitiveLookup()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterEntity("ST-Col-01", "Structure", "  1a2b  ");

            Assert.Equal(1, table.Count);
            Assert.Equal("1A2B", table.TryGetPrimaryHandle("st-col-01"));
            Assert.Single(table.GetHandles("ST-COL-01"));
        }

        [Fact]
        public void SymbolTable_RegisterEntities_PreservesFirstAsPrimaryAndDeduplicates()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterEntities("ST-ZONE-1", "ZoneAssembly", new[] { "A01", "A02", "a01", "A03" });

            Assert.Equal("A01", table.TryGetPrimaryHandle("ST-ZONE-1"));
            Assert.Equal(new[] { "A01", "A02", "A03" }, table.GetHandles("ST-ZONE-1"));
        }

        [Fact]
        public void SymbolTable_RegisterGrid_StoresGridIdWithEmptyPrimaryHandle()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterGrid("GRID-MAIN", "GRID-MAIN");

            Assert.True(table.TryGetBinding("grid-main", out var binding));
            Assert.Equal("AxisGrid", binding.Kind);
            Assert.Equal("GRID-MAIN", binding.GridId);
            Assert.Equal(string.Empty, table.TryGetPrimaryHandle("GRID-MAIN"));
        }

        [Fact]
        public void SymbolTable_ResolveConnectionMemberHandles_ResolvesBothMainAndSecondary()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterEntity("ST-MAIN", "Structure", "10F");
            table.RegisterEntity("ST-SEC", "Structure", "20E");

            table.ResolveConnectionMemberHandles("ST-MAIN", "ST-SEC", out string mainH, out string secH);
            Assert.Equal("10F", mainH);
            Assert.Equal("20E", secH);
        }

        [Fact]
        public void SymbolTable_ResolveConnectionMemberHandles_ReturnsEmptyForMissingOrNullRefs()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterEntity("ST-MAIN", "Structure", "10F");

            table.ResolveConnectionMemberHandles("ST-MAIN", "ST-UNKNOWN", out string mainH, out string secH);
            Assert.Equal("10F", mainH);
            Assert.Equal(string.Empty, secH);

            table.ResolveConnectionMemberHandles(null, "", out string emptyMain, out string emptySec);
            Assert.Equal(string.Empty, emptyMain);
            Assert.Equal(string.Empty, emptySec);
        }

        [Fact]
        public void SymbolTable_GetAllCreatedHandlesReversed_ReturnsStrictLifoOrder()
        {
            var table = new DslExecutionSymbolTable();
            table.RegisterEntity("ST-1", "Structure", "100");
            table.RegisterEntities("ST-2", "ZoneAssembly", new[] { "200", "201" });
            table.RegisterEntities("CN-1", "Connection", new[] { "300", "301" }, "SS_CONN_JD01");

            var lifo = table.GetAllCreatedHandlesReversed();
            Assert.Equal(new[] { "301", "300", "201", "200", "100" }, lifo);
        }

        // =========================================================================
        // 2. Atomic Rollback Ledger Tests
        // =========================================================================

        [Fact]
        public void RollbackLedger_BuildRollbackPlan_ReversesExecutionOrderStrictly()
        {
            var ledger = new DslRollbackLedger();
            ledger.RecordAxisGrid("OP-01", "GRID-1", "GRID-1");
            ledger.RecordGridMembers("OP-02", "GM-1", "GRID-1");
            ledger.RecordEntities("OP-03", "ST-1", new[] { "A1", "A2" });
            ledger.RecordConnectionGroup("OP-04", "CN-1", "SS_CONN_JD01", new[] { "B1", "B2" });
            ledger.RecordAssemblyGroup("OP-05", "GRP-1", "ZH-01");

            Assert.Equal(5, ledger.EntryCount);
            var plan = ledger.BuildRollbackPlan();
            Assert.Equal(5, plan.Count);
            Assert.Equal(DslRollbackActionKind.AssemblyGroup, plan[0].Kind);
            Assert.Equal(DslRollbackActionKind.ConnectionGroup, plan[1].Kind);
            Assert.Equal(DslRollbackActionKind.Entities, plan[2].Kind);
            Assert.Equal(DslRollbackActionKind.GridMembers, plan[3].Kind);
            Assert.Equal(DslRollbackActionKind.AxisGrid, plan[4].Kind);
            Assert.Equal("GRID-1", plan[4].GridId);
        }

        [Fact]
        public void RollbackLedger_EmptyLedger_ReturnsEmptyRollbackPlan()
        {
            var ledger = new DslRollbackLedger();
            Assert.Equal(0, ledger.EntryCount);
            Assert.Empty(ledger.BuildRollbackPlan());
        }

        // =========================================================================
        // 3. SS_DSL_TRACE_V1 NOD Trace & Serializer Tests
        // =========================================================================

        [Fact]
        public void TraceSerializer_ComputeSha256Hex_IsDeterministic64LowerHex()
        {
            string h1 = DslTraceSerializer.ComputeSha256Hex("{\"dslVersion\":\"1.0.0\"}");
            string h2 = DslTraceSerializer.ComputeSha256Hex("{\"dslVersion\":\"1.0.0\"}");
            string h3 = DslTraceSerializer.ComputeSha256Hex("{\"dslVersion\":\"1.0.1\"}");

            Assert.Equal(64, h1.Length);
            Assert.Equal(h1, h2);
            Assert.NotEqual(h1, h3);
            Assert.Equal(h1.ToLowerInvariant(), h1);
        }

        [Fact]
        public void TraceSerializer_NodRowsRoundTrip_PreservesMetadataAndAllMappings()
        {
            var symbolTable = new DslExecutionSymbolTable();
            symbolTable.RegisterGrid("GRID-1", "GRID-1");
            symbolTable.RegisterEntity("ST-1", "Structure", "1A2B");
            symbolTable.RegisterEntities("CN-1", "Connection", new[] { "3C4D", "3C4E" }, "SS_CONN_1");

            var plan = new ModelingExecutionPlan { PlanId = "PLAN-TEST-01", DslVersion = "1.0.0" };
            var utc = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
            var trace = DslTraceSerializer.BuildTraceRecord(plan, symbolTable, "{\"dslVersion\":\"1.0.0\"}", utc);

            var rows = DslTraceSerializer.FormatNodRows(trace);
            Assert.Equal(4, rows.Count); // 1 META + 3 MAP
            Assert.All(rows, r => Assert.True(r.Length < 255, $"NOD row exceeds DXF 255 char safe limit: {r}"));

            var parsed = DslTraceSerializer.ParseNodRows(rows);
            Assert.NotNull(parsed);
            Assert.Equal(DslCommandNames.NodTraceDictionaryName, parsed.Schema);
            Assert.Equal("PLAN-TEST-01", parsed.PlanId);
            Assert.Equal("1.0.0", parsed.DslVersion);
            Assert.Equal(trace.DslSha256, parsed.DslSha256);
            Assert.Equal(3, parsed.Mappings.Count);

            var stMap = parsed.Mappings.First(m => m.NodeId == "ST-1");
            Assert.Equal("1A2B", stMap.PrimaryHandle);
            Assert.Equal(1, stMap.HandleCount);

            var cnMap = parsed.Mappings.First(m => m.NodeId == "CN-1");
            Assert.Equal("3C4D", cnMap.PrimaryHandle);
            Assert.Equal(2, cnMap.HandleCount);

            var gridMap = parsed.Mappings.First(m => m.NodeId == "GRID-1");
            Assert.Equal("GRID-1", gridMap.GridId);
        }

        [Fact]
        public void TraceRecord_DualJsonCodec_DataContractMatchesSystemTextJson()
        {
            var symbolTable = new DslExecutionSymbolTable();
            symbolTable.RegisterEntity("ST-1", "Structure", "AB12");
            var plan = new ModelingExecutionPlan { PlanId = "PLAN-DC-01", DslVersion = "1.0.0" };
            var trace = DslTraceSerializer.BuildTraceRecord(plan, symbolTable, "{}");

            string dcJson = DslJsonCodec.SerializeWithDataContract(trace);
            var restored = DslJsonCodec.DeserializeWithDataContract<DslTraceRecord>(dcJson);

            Assert.NotNull(restored);
            Assert.Equal(trace.Schema, restored.Schema);
            Assert.Equal(trace.PlanId, restored.PlanId);
            Assert.Equal(trace.DslSha256, restored.DslSha256);
            Assert.Single(restored.Mappings);
            Assert.Equal("AB12", restored.Mappings[0].PrimaryHandle);
        }

        [Fact]
        public void TraceSerializer_SanitizesTabsAndNewlinesInNodCells()
        {
            var rec = new DslTraceRecord
            {
                PlanId = "P1",
                DslSha256 = "abc",
                ExecutedAtUtc = "2026-12-19T00:00:00Z"
            };
            rec.Mappings.Add(new DslTraceMappingItem
            {
                NodeId = "ST\t1\n",
                Kind = "Structure",
                PrimaryHandle = "FF01",
                HandleCount = 1
            });

            var rows = DslTraceSerializer.FormatNodRows(rec);
            var parsed = DslTraceSerializer.ParseNodRows(rows);
            Assert.NotNull(parsed);
            Assert.Single(parsed.Mappings);
            Assert.Equal("ST 1", parsed.Mappings[0].NodeId);
        }

        // =========================================================================
        // 4. Command Registration & Ribbon Menu Architecture Audit Tests
        // =========================================================================

        [Theory]
        [InlineData(DslCommandNames.Apply)]
        [InlineData(DslCommandNames.DryRun)]
        [InlineData(DslCommandNames.ExportCapability)]
        public void CommandRegistry_RegistersAllThreeDslCommandsWithStandardCitations(string commandName)
        {
            var entry = ComponentStandardRegistry.GetByCommand(commandName);
            Assert.NotNull(entry);
            Assert.Equal(commandName, entry.CommandName);
            Assert.Contains("【规范依据】", entry.FullTooltip);
            Assert.False(string.IsNullOrWhiteSpace(entry.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(entry.Glyph));
        }

        [Fact]
        public void CommandRegistry_MountsDslCommandsInHelpPanelAndPassesMenuAuditCleanly()
        {
            var audit = ComponentStandardRegistry.AuditMenuArchitecture();
            Assert.True(audit.IsClean,
                $"菜单审计失败: Dup=[{string.Join(",", audit.DuplicateCommands)}], " +
                $"MissingCitations=[{string.Join(",", audit.MissingStandardCitations)}]");

            var panels = ComponentStandardRegistry.BuildOptimizedMenuPanels();
            var helpPanel = panels.First(p => p.PanelId == "PANEL_HELP_STANDARDS");
            var dslGroup = helpPanel.Groups.FirstOrDefault(g => g.GroupId == "GRP_HELP_DSL");
            Assert.NotNull(dslGroup);
            Assert.Equal(
                new[] { DslCommandNames.Apply, DslCommandNames.DryRun, DslCommandNames.ExportCapability },
                dslGroup.Items.Select(i => i.CommandName).ToArray());
        }

        // =========================================================================
        // 5. Headless End-to-End Phase 1 -> Phase 2 Orchestration & Rollback Simulation
        // =========================================================================

        [Fact]
        public void HeadlessExecutionSimulation_WiresSymbolTableAndInjectsUpstreamHandleIntoConnection()
        {
            var report = DslEngineeringGate.DryRun(CompliantMultiEntityDsl, out var plan);
            Assert.True(report.CanExecute);
            Assert.NotNull(plan);

            var execResult = new DslExecutionResult
            {
                PlanId = plan.PlanId,
                DslSha256 = DslTraceSerializer.ComputeSha256Hex(CompliantMultiEntityDsl)
            };

            string injectedMainHandle = null;
            int handleSeq = 0x1000;

            foreach (var op in plan.Operations)
            {
                if (op is CreateAxisGridOp gridOp)
                {
                    execResult.SymbolTable.RegisterGrid(gridOp.SourceNodeId, gridOp.GridId);
                    execResult.RollbackLedger.RecordAxisGrid(gridOp.OpId, gridOp.SourceNodeId, gridOp.GridId);
                    execResult.CreatedGridCount++;
                }
                else if (op is GenerateGridMembersOp gmOp)
                {
                    execResult.RollbackLedger.RecordGridMembers(gmOp.OpId, gmOp.SourceNodeId, gmOp.GridId);
                    execResult.CreatedGridMemberCount += 6;
                }
                else if (op is CreateStructureOp stOp)
                {
                    string h = (++handleSeq).ToString("X");
                    execResult.SymbolTable.RegisterEntity(stOp.SourceNodeId, "Structure", h);
                    execResult.RollbackLedger.RecordEntities(stOp.OpId, stOp.SourceNodeId, new[] { h });
                    execResult.CreatedStructureCount++;
                }
                else if (op is CreateConnectionOp cnOp)
                {
                    execResult.SymbolTable.ResolveConnectionMemberHandles(
                        cnOp.MainRefNodeId, cnOp.SecondaryRefNodeId, out string mainH, out _);
                    injectedMainHandle = mainH;

                    string h1 = (++handleSeq).ToString("X");
                    string h2 = (++handleSeq).ToString("X");
                    execResult.SymbolTable.RegisterEntities(cnOp.SourceNodeId, "Connection", new[] { h1, h2 }, "SS_CONN_KK");
                    execResult.RollbackLedger.RecordConnectionGroup(cnOp.OpId, cnOp.SourceNodeId, "SS_CONN_KK", new[] { h1, h2 });
                    execResult.CreatedConnectionCount++;
                }
                else if (op is AssignAssemblyGroupOp grpOp)
                {
                    Assert.All(grpOp.MemberNodeIds, m => Assert.False(string.IsNullOrEmpty(execResult.SymbolTable.TryGetPrimaryHandle(m))));
                    execResult.RollbackLedger.RecordAssemblyGroup(grpOp.OpId, grpOp.SourceNodeId, grpOp.GroupName);
                    execResult.AssignedGroupCount++;
                }
                execResult.ExecutedOpCount++;
            }

            execResult.TraceRecord = DslTraceSerializer.BuildTraceRecord(plan, execResult.SymbolTable, CompliantMultiEntityDsl);
            execResult.Success = true;

            Assert.Equal("1001", injectedMainHandle);
            Assert.Equal(5, execResult.ExecutedOpCount);
            Assert.Equal(1, execResult.CreatedGridCount);
            Assert.Equal(1, execResult.CreatedStructureCount);
            Assert.Equal(1, execResult.CreatedConnectionCount);
            Assert.Equal(1, execResult.AssignedGroupCount);
            Assert.Equal(3, execResult.TraceRecord.Mappings.Count);

            // Simulate mid-execution failure rollback plan: must tear down Connection -> Structure -> GridMembers -> AxisGrid
            var rbPlan = execResult.RollbackLedger.BuildRollbackPlan();
            Assert.Equal(5, rbPlan.Count);
            Assert.Equal(DslRollbackActionKind.AssemblyGroup, rbPlan[0].Kind);
            Assert.Equal(DslRollbackActionKind.ConnectionGroup, rbPlan[1].Kind);
            Assert.Equal(DslRollbackActionKind.Entities, rbPlan[2].Kind);
            Assert.Equal(DslRollbackActionKind.GridMembers, rbPlan[3].Kind);
            Assert.Equal(DslRollbackActionKind.AxisGrid, rbPlan[4].Kind);
            Assert.Equal("G-P2", rbPlan[4].GridId);
        }
    }
}
