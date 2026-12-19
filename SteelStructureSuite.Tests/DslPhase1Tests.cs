using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public sealed class DslPhase1Tests
    {
        private const string FullDesignExampleJson = @"{
  ""$schema"": ""https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json"",
  ""dslVersion"": ""1.0.0"",
  ""minSuiteVersion"": ""2.4.0"",
  ""metadata"": {
    ""projectName"": ""某冶金与桥梁钢结构综合示范工程"",
    ""designer"": ""AI-Modeling-Agent"",
    ""units"": {
      ""length"": ""mm"",
      ""angle"": ""deg"",
      ""force"": ""kN"",
      ""moment"": ""kN*m""
    }
  },
  ""validationPolicy"": {
    ""mode"": ""strict"",
    ""enforceConstructionBounds"": true,
    ""enforceEngineeringReview"": true,
    ""allowSectionFallback"": false
  },
  ""axisGrids"": [
    {
      ""id"": ""GRID-MAIN"",
      ""mode"": ""ThreeDimensional"",
      ""origin"": [0, 0, 0],
      ""xAxis"": {
        ""startNumber"": 1,
        ""step"": 1,
        ""digits"": 1,
        ""spacings"": [6000, 6000, 6000]
      },
      ""yAxis"": {
        ""labelMode"": ""Alphabetic"",
        ""startLetter"": ""A"",
        ""step"": 1,
        ""skipIoZ"": true,
        ""spacings"": [6000, 6000]
      },
      ""levels"": [0, 4500, 9000],
      ""levelLabels"": [""±0.000"", ""+4.500"", ""+9.000""],
      ""slopePercent"": 0,
      ""slopeDirection"": ""AlongX"",
      ""drawBubbles"": true,
      ""bubbleRadius"": 400,
      ""labelTextHeight"": 250,
      ""extension"": 1000
    }
  ],
  ""gridModelings"": [
    {
      ""id"": ""GM-COL-01"",
      ""gridId"": ""GRID-MAIN"",
      ""kind"": ""Columns"",
      ""options"": {
        ""segmentedByStory"": false,
        ""sectionName"": ""HW350x350x12x19"",
        ""cornerSectionName"": ""HW400x400x13x21"",
        ""material"": ""Q355B"",
        ""tagPrefix"": ""GZ"",
        ""xIndices"": [0, 1, 2, 3],
        ""yIndices"": [0, 1, 2]
      }
    }
  ],
  ""structures"": [
    {
      ""id"": ""ST-PORTAL-01"",
      ""tag"": ""GJ-01"",
      ""structureType"": ""PortalFrame"",
      ""placement"": {
        ""mode"": ""gridIntersection"",
        ""gridId"": ""GRID-MAIN"",
        ""xAxis"": ""1"",
        ""yAxis"": ""A"",
        ""level"": 0,
        ""offset"": [0, 0, 0],
        ""rotationDeg"": 0
      },
      ""geometry"": {
        ""span"": 18000,
        ""length"": 6000,
        ""height"": 9000,
        ""subHeight"": 1500,
        ""bayCount"": 3
      },
      ""sections"": {
        ""columnSection"": ""HW350x350x12x19"",
        ""beamSection"": ""HN400x200x8x13"",
        ""braceSection"": ""L100x100x8""
      },
      ""material"": ""Q355B"",
      ""options"": {
        ""sectionAlign"": ""Center"",
        ""sectionOrientation"": ""Vertical"",
        ""planAlign"": ""Center""
      }
    },
    {
      ""id"": ""ST-BF-01"",
      ""tag"": ""GL-01"",
      ""structureType"": ""BlastFurnaceSteelFrame"",
      ""placement"": {
        ""mode"": ""world"",
        ""origin"": [30000, 0, 0],
        ""rotationDeg"": 0
      },
      ""geometry"": {
        ""span"": 16000,
        ""length"": 16000,
        ""height"": 48000,
        ""bayCount"": 5
      },
      ""sections"": {
        ""columnSection"": ""BOX600x600x22x26"",
        ""beamSection"": ""HN500x200x10x16"",
        ""braceSection"": ""SHS300x300x12""
      },
      ""material"": ""Q355B"",
      ""engineering"": {
        ""steelGrade"": ""Q355"",
        ""importanceFactorGamma0"": 1.1,
        ""concentratedLoadKn"": 2400.0,
        ""windPressureKnPerM2"": 0.65
      }
    },
    {
      ""id"": ""ST-PYLON-01"",
      ""tag"": ""ST-BR-01"",
      ""structureType"": ""CableStayedBridgePylonAnchor"",
      ""placement"": {
        ""mode"": ""world"",
        ""origin"": [75000, 0, 0],
        ""rotationDeg"": 0
      },
      ""geometry"": {
        ""span"": 18000,
        ""length"": 24000,
        ""height"": 90000,
        ""bayCount"": 3
      },
      ""sections"": {
        ""columnSection"": ""BOX800x500x20x28"",
        ""beamSection"": ""BOX600x400x18x24"",
        ""braceSection"": ""P450x12""
      },
      ""material"": ""Q355B"",
      ""engineering"": {
        ""steelGrade"": ""Q355"",
        ""importanceFactorGamma0"": 1.1,
        ""concentratedLoadKn"": 6500.0,
        ""windPressureKnPerM2"": 0.85
      }
    }
  ],
  ""connections"": [
    {
      ""id"": ""CN-EP-01"",
      ""connectionId"": ""JD-01"",
      ""nodeLabel"": ""1轴A列梁柱外伸端板刚接"",
      ""connectionType"": ""BeamColumnEndPlateMoment"",
      ""placement"": {
        ""mode"": ""gridIntersection"",
        ""gridId"": ""GRID-MAIN"",
        ""xAxis"": ""1"",
        ""yAxis"": ""A"",
        ""level"": 4500
      },
      ""frame"": {
        ""mainAxis"": [0, 0, 1],
        ""secondaryAxis"": [1, 0, 0]
      },
      ""members"": {
        ""mainRef"": ""ST-PORTAL-01"",
        ""mainSection"": ""HW350x350x12x19"",
        ""secondarySection"": ""HN400x200x8x13"",
        ""mainSteelGrade"": ""Q355"",
        ""secondarySteelGrade"": ""Q355"",
        ""plateSteelGrade"": ""Q355"",
        ""intersectionAngleDeg"": 90.0
      },
      ""loads"": {
        ""shearKn"": 180.0,
        ""momentKnM"": 160.0,
        ""axialKn"": 0.0,
        ""seismicIntensity"": 7,
        ""importanceFactorGamma0"": 1.0,
        ""seismicFactorGammaRE"": 0.85
      },
      ""detailing"": {
        ""plateThicknessMm"": 20.0,
        ""plateWidthMm"": 220.0,
        ""plateHeightMm"": 560.0,
        ""isExtendedEndPlate"": true,
        ""endPlateTopExtensionMm"": 80.0,
        ""endPlateBottomExtensionMm"": 80.0,
        ""hasColumnWebStiffener"": true,
        ""columnStiffenerThicknessMm"": 14.0,
        ""hasEndPlateStiffener"": true,
        ""endPlateStiffenerThicknessMm"": 10.0,
        ""boltKind"": ""HighStrengthFriction"",
        ""boltGrade"": ""Grade10_9S"",
        ""boltDesignation"": ""M20"",
        ""boltRows"": 6,
        ""boltColumns"": 2,
        ""boltPitchMm"": 75.0,
        ""boltGaugeMm"": 110.0,
        ""edgeDistanceMm"": 45.0,
        ""endDistanceMm"": 45.0,
        ""weldElectrode"": ""E50"",
        ""weldQualityGrade"": ""Grade2"",
        ""isFlangeFullPenetrationWeld"": true
      }
    },
    {
      ""id"": ""CN-KK-01"",
      ""connectionId"": ""JD-KK-01"",
      ""nodeLabel"": ""空间管桁架圆管KK型多平面相贯节点"",
      ""connectionType"": ""TubularKKJointWelded"",
      ""placement"": {
        ""mode"": ""world"",
        ""origin"": [48000, 12000, 12000]
      },
      ""frame"": {
        ""mainAxis"": [1, 0, 0],
        ""secondaryAxis"": [0, 0, 1]
      },
      ""members"": {
        ""mainSection"": ""P450x12"",
        ""secondarySection"": ""P245x8"",
        ""mainSteelGrade"": ""Q355"",
        ""secondarySteelGrade"": ""Q355"",
        ""plateSteelGrade"": ""Q355"",
        ""intersectionAngleDeg"": 55.0
      },
      ""loads"": {
        ""shearKn"": 120.0,
        ""momentKnM"": 25.0,
        ""axialKn"": 420.0,
        ""seismicIntensity"": 7,
        ""importanceFactorGamma0"": 1.0,
        ""seismicFactorGammaRE"": 0.9
      },
      ""detailing"": {
        ""isRectangularTubularJoint"": false,
        ""kkOutOfPlaneAngleDeg"": 60.0,
        ""kkLongitudinalGapMm"": 50.0,
        ""kkTransverseGapMm"": 35.0,
        ""weldElectrode"": ""E50"",
        ""weldQualityGrade"": ""Grade1""
      }
    }
  ],
  ""assemblyGroups"": [
    {
      ""groupName"": ""ZH-DEMO-01"",
      ""memberRefs"": [""ST-PORTAL-01"", ""ST-BF-01""]
    }
  ]
}";

        // =========================================================================
        // 1. Parser & Version Checks
        // =========================================================================

        [Fact]
        public void Parse_ValidMinimalDocument_Succeeds()
        {
            var json = @"{ ""dslVersion"": ""1.0.0"" }";
            var res = DslDocumentParser.Parse(json);
            Assert.True(res.IsSuccess);
            Assert.NotNull(res.Document);
            Assert.Equal("1.0.0", res.Document.DslVersion);
        }

        [Fact]
        public void Parse_CompatibleMinorVersion_Succeeds()
        {
            var json = @"{ ""dslVersion"": ""1.3.5"", ""minSuiteVersion"": ""2.4.0"" }";
            var res = DslDocumentParser.Parse(json);
            Assert.True(res.IsSuccess);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Parse_EmptyOrWhitespace_ReturnsParseEmptyError(string input)
        {
            var res = DslDocumentParser.Parse(input);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-PARSE-001");
        }

        [Fact]
        public void Parse_MalformedJson_ReturnsJsonError()
        {
            var res = DslDocumentParser.Parse("{ \"dslVersion\": ");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-PARSE-002");
        }

        [Fact]
        public void Parse_MissingDslVersion_Fails()
        {
            var res = DslDocumentParser.Parse(@"{ ""structures"": [] }");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VER-001");
        }

        [Fact]
        public void Parse_InvalidDslVersionFormat_Fails()
        {
            var res = DslDocumentParser.Parse(@"{ ""dslVersion"": ""v1"" }");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VER-002");
        }

        [Fact]
        public void Parse_UnsupportedMajorVersion_Fails()
        {
            var res = DslDocumentParser.Parse(@"{ ""dslVersion"": ""2.0.0"" }");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VER-003");
        }

        [Fact]
        public void Parse_HigherMinSuiteVersion_Fails()
        {
            var res = DslDocumentParser.Parse(@"{ ""dslVersion"": ""1.0.0"", ""minSuiteVersion"": ""9.9.0"" }");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VER-005");
        }

        [Fact]
        public void Parse_InvalidMinSuiteVersionFormat_Fails()
        {
            var res = DslDocumentParser.Parse(@"{ ""dslVersion"": ""1.0.0"", ""minSuiteVersion"": ""not-a-ver"" }");
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VER-004");
        }

        [Fact]
        public void Parse_UnsupportedUnits_Fails()
        {
            var json = @"{ ""dslVersion"": ""1.0.0"", ""metadata"": { ""units"": { ""length"": ""inch"" } } }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-UNIT-001");
        }

        // =========================================================================
        // 2. ID Uniqueness & $ref Integrity
        // =========================================================================

        [Fact]
        public void Parse_DuplicateIdsAcrossCollections_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""axisGrids"": [{ ""id"": ""DUP-1"" }],
                ""structures"": [{ ""id"": ""DUP-1"", ""structureType"": ""PortalFrame"" }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-ID-002" && d.NodeId == "DUP-1");
        }

        [Fact]
        public void Parse_MissingNodeId_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""structures"": [{ ""structureType"": ""PortalFrame"" }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-ID-001");
        }

        [Fact]
        public void Parse_BrokenGridRefInGridModeling_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""gridModelings"": [{ ""id"": ""GM-1"", ""gridId"": ""GRID-NONEXISTENT"", ""kind"": ""Columns"" }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-REF-001");
        }

        [Fact]
        public void Parse_BrokenMainRefInConnection_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""connections"": [{
                    ""id"": ""CN-1"",
                    ""connectionType"": ""BeamColumnEndPlateMoment"",
                    ""members"": { ""mainRef"": ""ST-MISSING"" }
                }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-REF-002" && d.NodeId == "CN-1");
        }

        [Fact]
        public void Parse_BrokenAssemblyGroupMemberRef_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""assemblyGroups"": [{ ""groupName"": ""G1"", ""memberRefs"": [""NO-SUCH-ID""] }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-REF-004");
        }

        [Fact]
        public void Parse_EmptyAssemblyGroupName_Fails()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""assemblyGroups"": [{ ""groupName"": """", ""memberRefs"": [] }]
            }";
            var res = DslDocumentParser.Parse(json);
            Assert.False(res.IsSuccess);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-GRP-001");
        }

        // =========================================================================
        // 3. Dual JSON Codec (System.Text.Json + DataContractJsonSerializer for net48)
        // =========================================================================

        [Fact]
        public void JsonCodec_DataContractMatchesSystemTextJson_OnFullExample()
        {
            var stjDoc = DslJsonCodec.DeserializeDocument(FullDesignExampleJson);
            var dcDoc = DslJsonCodec.DeserializeWithDataContract<DslDocument>(FullDesignExampleJson);

            Assert.NotNull(stjDoc);
            Assert.NotNull(dcDoc);
            Assert.Equal(stjDoc.DslVersion, dcDoc.DslVersion);
            Assert.Equal(stjDoc.MinSuiteVersion, dcDoc.MinSuiteVersion);
            Assert.Equal(stjDoc.AxisGrids.Count, dcDoc.AxisGrids.Count);
            Assert.Equal(stjDoc.GridModelings.Count, dcDoc.GridModelings.Count);
            Assert.Equal(stjDoc.Structures.Count, dcDoc.Structures.Count);
            Assert.Equal(stjDoc.Connections.Count, dcDoc.Connections.Count);
            Assert.Equal(stjDoc.AssemblyGroups.Count, dcDoc.AssemblyGroups.Count);
            Assert.Equal(stjDoc.Structures[1].Geometry.Height, dcDoc.Structures[1].Geometry.Height);
            Assert.Equal(stjDoc.Connections[0].Detailing.BoltDesignation, dcDoc.Connections[0].Detailing.BoltDesignation);
            Assert.Equal(stjDoc.Connections[1].Detailing.KkOutOfPlaneAngleDeg, dcDoc.Connections[1].Detailing.KkOutOfPlaneAngleDeg);
        }

        [Fact]
        public void JsonCodec_DataContractRoundTrip_PreservesDocumentAndCompilesIdentically()
        {
            var dcDoc = DslJsonCodec.DeserializeWithDataContract<DslDocument>(FullDesignExampleJson);
            var reserialized = DslJsonCodec.SerializeWithDataContract(dcDoc);
            var reportStj = DslEngineeringGate.DryRun(FullDesignExampleJson, out var planStj);
            var reportDc = DslEngineeringGate.DryRun(reserialized, out var planDc);

            Assert.NotNull(planStj);
            Assert.NotNull(planDc);
            Assert.Equal(planStj.Operations.Count, planDc.Operations.Count);
            Assert.Equal(8, planDc.Operations.Count);
            Assert.Equal(reportStj.FailCount, reportDc.FailCount);
            Assert.Equal(reportStj.PassCount, reportDc.PassCount);
        }

        // =========================================================================
        // 4. Default Hydrator
        // =========================================================================

        [Fact]
        public void Hydrator_FillsDefaultsWithoutMutatingSourceOrOverwritingExplicitValues()
        {
            var raw = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "ST-1",
                        StructureType = "PortalFrame",
                        Material = "Q420B",
                        Geometry = new DslStructureGeometrySpec { Span = 24000 }
                    }
                }
            };

            var hydrated = DslDefaultHydrator.Hydrate(raw);
            Assert.NotSame(raw, hydrated);
            Assert.Null(raw.Metadata);
            Assert.NotNull(hydrated.Metadata);
            Assert.NotNull(hydrated.ValidationPolicy);
            Assert.Equal("strict", hydrated.ValidationPolicy.Mode);
            Assert.Equal("Q420B", hydrated.Structures[0].Material);
            Assert.Equal(24000, hydrated.Structures[0].Geometry.Span);
            Assert.Equal(6000, hydrated.Structures[0].Geometry.Length);
            Assert.Equal(7200, hydrated.Structures[0].Geometry.Height);
            Assert.Equal("HW200x200x8x12", hydrated.Structures[0].Sections.ColumnSection);
            Assert.Equal("ST-01", hydrated.Structures[0].Tag);
        }

        [Fact]
        public void Hydrator_FillsConnectionDefaults()
        {
            var raw = new DslDocument
            {
                DslVersion = "1.0.0",
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-1",
                        ConnectionType = "BeamColumnEndPlateMoment"
                    }
                }
            };

            var hydrated = DslDefaultHydrator.Hydrate(raw);
            var cn = hydrated.Connections[0];
            Assert.Equal("JD-01", cn.ConnectionId);
            Assert.Equal("HW300x300x10x15", cn.Members.MainSection);
            Assert.Equal("HN400x200x8x13", cn.Members.SecondarySection);
            Assert.NotNull(cn.Detailing);
            Assert.NotNull(cn.Loads);
        }

        // =========================================================================
        // 5. Placement Resolver
        // =========================================================================

        [Fact]
        public void PlacementResolver_WorldMode_ConvertsDegToRad()
        {
            var placement = new DslPlacementSpec
            {
                Mode = "world",
                Origin = new List<double> { 1000, 2000, 3000 },
                RotationDeg = 90.0
            };

            var ok = DslPlacementResolver.TryResolve(placement, new Dictionary<string, SteelStructureSuite.Domain.Models.AxisGridParams>(), out var pt, out var err);
            Assert.True(ok, err);
            Assert.Equal(1000, pt.X, 6);
            Assert.Equal(2000, pt.Y, 6);
            Assert.Equal(3000, pt.Z, 6);
            Assert.Equal(Math.PI / 2.0, pt.RotationRad, 6);
        }

        [Fact]
        public void PlacementResolver_GridIntersection_SkipsIOZ_AndAppliesOffset()
        {
            var grid = new SteelStructureSuite.Domain.Models.AxisGridParams
            {
                OriginX = 1000,
                OriginY = 2000,
                OriginZ = 0,
                XSpacings = new List<double> { 6000, 6000 },
                YSpacings = new List<double> { 5000, 5000, 5000, 5000, 5000, 5000, 5000, 5000, 5000 },
                YLabelMode = SteelStructureSuite.Domain.Models.AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YSkipIoZ = true,
                Levels = new List<double> { 0, 4500, 9000 },
                LevelLabels = new List<string> { "±0.000", "+4.500", "+9.000" }
            };
            var grids = new Dictionary<string, SteelStructureSuite.Domain.Models.AxisGridParams>(StringComparer.OrdinalIgnoreCase)
            {
                ["G1"] = grid
            };

            // A(0), B(1), C(2), D(3), E(4), F(5), G(6), H(7), J(8) [I skipped]
            var placement = new DslPlacementSpec
            {
                Mode = "gridIntersection",
                GridId = "G1",
                XAxis = "2",
                YAxis = "J",
                LevelLabel = "+4.500",
                Offset = new List<double> { 100, -50, 25 },
                RotationDeg = 45
            };

            var ok = DslPlacementResolver.TryResolve(placement, grids, out var pt, out var err);
            Assert.True(ok, err);
            Assert.Equal(1000 + 6000 + 100, pt.X, 6);
            Assert.Equal(2000 + 8 * 5000 - 50, pt.Y, 6);
            Assert.Equal(4500 + 25, pt.Z, 6);
        }

        [Fact]
        public void PlacementResolver_GridIntersection_AppliesSlopeAlongX()
        {
            var grid = new SteelStructureSuite.Domain.Models.AxisGridParams
            {
                XSpacings = new List<double> { 10000 },
                YSpacings = new List<double> { 6000 },
                Levels = new List<double> { 0 },
                SlopePercent = 5.0,
                YLabelMode = SteelStructureSuite.Domain.Models.AxisGridLabelMode.Alphabetic,
                SlopeDirection = SteelStructureSuite.Domain.Models.AxisGridSlopeDirection.AlongX
            };
            var grids = new Dictionary<string, SteelStructureSuite.Domain.Models.AxisGridParams>(StringComparer.OrdinalIgnoreCase)
            {
                ["G1"] = grid
            };
            var placement = new DslPlacementSpec
            {
                Mode = "gridIntersection",
                GridId = "G1",
                XAxis = "2",
                YAxis = "A",
                Level = 0
            };

            var ok = DslPlacementResolver.TryResolve(placement, grids, out var pt, out var err);
            Assert.True(ok, err);
            Assert.Equal(10000, pt.X, 6);
            Assert.Equal(500, pt.Z, 6); // 10000 * 5% = 500
        }

        [Fact]
        public void PlacementResolver_InvalidAxisLabel_Fails()
        {
            var grid = new SteelStructureSuite.Domain.Models.AxisGridParams
            {
                XSpacings = new List<double> { 6000 },
                YSpacings = new List<double> { 6000 }
            };
            var grids = new Dictionary<string, SteelStructureSuite.Domain.Models.AxisGridParams>(StringComparer.OrdinalIgnoreCase)
            {
                ["G1"] = grid
            };
            var placement = new DslPlacementSpec
            {
                Mode = "gridIntersection",
                GridId = "G1",
                XAxis = "99",
                YAxis = "A"
            };

            var ok = DslPlacementResolver.TryResolve(placement, grids, out _, out var err);
            Assert.False(ok);
            Assert.Contains("99", err);
        }

        // =========================================================================
        // 6. Semantic Validator
        // =========================================================================

        [Fact]
        public void SemanticValidator_RejectsUnknownStructureType()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec { Id = "ST-1", StructureType = "NonExistentStructure" }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-STRUCT-001");
        }

        [Fact]
        public void SemanticValidator_RejectsNumericStructureTypeString()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec { Id = "ST-1", StructureType = "0" }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-STRUCT-001");
        }

        [Fact]
        public void SemanticValidator_RejectsUnknownConnectionType()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec { Id = "CN-1", ConnectionType = "FakeConnection" }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-CONN-001");
        }

        [Fact]
        public void SemanticValidator_UnknownSection_StrictFailsWithSuggestions()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                ValidationPolicy = new DslValidationPolicy { AllowSectionFallback = false },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "ST-1",
                        StructureType = "PortalFrame",
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW999x999x99x99" }
                    }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            var diag = res.Diagnostics.FirstOrDefault(d => d.Code == "DSL-SEC-001");
            Assert.NotNull(diag);
            Assert.Equal(CheckSeverity.Fail, diag.Severity);
            Assert.Contains("HW", diag.Message);
        }

        [Fact]
        public void SemanticValidator_UnknownSection_AllowFallbackEmitsWarning()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                ValidationPolicy = new DslValidationPolicy { AllowSectionFallback = true },
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec
                    {
                        Id = "ST-1",
                        StructureType = "PortalFrame",
                        Sections = new DslStructureSectionsSpec { ColumnSection = "HW999x999x99x99" }
                    }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.True(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-SEC-001" && d.Severity == CheckSeverity.Warning);
        }

        [Fact]
        public void SemanticValidator_InvalidBoltDesignation_Fails()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-1",
                        ConnectionType = "BeamColumnEndPlateMoment",
                        Detailing = new DslConnectionDetailingSpec { BoltDesignation = "M999" }
                    }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-BOLT-001");
        }

        [Fact]
        public void SemanticValidator_InvalidAxisGridSpacing_PropagatesAxisGridValidate()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                AxisGrids = new List<DslAxisGridSpec>
                {
                    new DslAxisGridSpec
                    {
                        Id = "G-BAD",
                        XAxis = new DslAxisXSpec { Spacings = new List<double> { -500 } },
                        YAxis = new DslAxisYSpec { Spacings = new List<double> { 6000 } }
                    }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-GRID-001");
        }

        [Fact]
        public void SemanticValidator_ZeroFrameAxisVector_Fails()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Connections = new List<DslConnectionSpec>
                {
                    new DslConnectionSpec
                    {
                        Id = "CN-1",
                        ConnectionType = "BeamColumnEndPlateMoment",
                        Frame = new DslConnectionFrameSpec { MainAxis = new List<double> { 0, 0, 0 }, SecondaryAxis = new List<double> { 1, 0, 0 } }
                    }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-VEC-002");
        }

        [Fact]
        public void SemanticValidator_InvalidGridModelingKind_Fails()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                AxisGrids = new List<DslAxisGridSpec> { new DslAxisGridSpec { Id = "G1" } },
                GridModelings = new List<DslGridModelingSpec>
                {
                    new DslGridModelingSpec { Id = "GM-1", GridId = "G1", Kind = "InvalidKind" }
                }
            };
            var res = DslSemanticValidator.ValidateAndHydrate(doc);
            Assert.False(res.IsValid);
            Assert.Contains(res.Diagnostics, d => d.Code == "DSL-GM-002");
        }

        // =========================================================================
        // 7. IR Compiler & Topological Ordering
        // =========================================================================

        [Fact]
        public void IrCompiler_EmitsOperationsInStrictTopologicalOrder()
        {
            var parse = DslDocumentParser.Parse(FullDesignExampleJson);
            Assert.True(parse.IsSuccess);
            var semantic = DslSemanticValidator.ValidateAndHydrate(parse.Document);
            Assert.True(semantic.IsValid);
            var plan = DslIrCompiler.Compile(semantic);

            Assert.Equal(8, plan.Operations.Count);
            Assert.Equal(ModelingIrOpKind.CreateAxisGrid, plan.Operations[0].Kind);
            Assert.Equal(ModelingIrOpKind.GenerateGridMembers, plan.Operations[1].Kind);
            Assert.Equal(ModelingIrOpKind.CreateStructure, plan.Operations[2].Kind);
            Assert.Equal(ModelingIrOpKind.CreateStructure, plan.Operations[3].Kind);
            Assert.Equal(ModelingIrOpKind.CreateStructure, plan.Operations[4].Kind);
            Assert.Equal(ModelingIrOpKind.CreateConnection, plan.Operations[5].Kind);
            Assert.Equal(ModelingIrOpKind.CreateConnection, plan.Operations[6].Kind);
            Assert.Equal(ModelingIrOpKind.AssignAssemblyGroup, plan.Operations[7].Kind);

            // Verify dependency edges
            Assert.Contains("GRID-MAIN", plan.Operations[1].DependsOn);
            Assert.Contains("GRID-MAIN", plan.Operations[2].DependsOn);
            Assert.Contains("GRID-MAIN", plan.Operations[5].DependsOn);
            Assert.Contains("ST-PORTAL-01", plan.Operations[5].DependsOn);
            Assert.Contains("ST-PORTAL-01", plan.Operations[7].DependsOn);
            Assert.Contains("ST-BF-01", plan.Operations[7].DependsOn);
        }

        [Theory]
        [InlineData(ParametricStructureType.PlatformAssembly, true)]
        [InlineData(ParametricStructureType.SubstationSwitchyardAssembly, true)]
        [InlineData(ParametricStructureType.IndustrialCorridorAssembly, true)]
        [InlineData(ParametricStructureType.PortalFrame, false)]
        [InlineData(ParametricStructureType.BlastFurnaceSteelFrame, false)]
        public void IrCompiler_ClassifiesZoneAssemblyTypesCorrectly(ParametricStructureType type, bool expectedZone)
        {
            Assert.Equal(expectedZone, DslIrCompiler.IsZoneAssemblyType(type));
        }

        [Fact]
        public void IrCompiler_EmitsCreateZoneAssemblyKind_ForPlatformAssembly()
        {
            var doc = new DslDocument
            {
                DslVersion = "1.0.0",
                Structures = new List<DslStructureSpec>
                {
                    new DslStructureSpec { Id = "ST-MSF", StructureType = "PlatformAssembly" }
                }
            };
            var semantic = DslSemanticValidator.ValidateAndHydrate(doc);
            var plan = DslIrCompiler.Compile(semantic);
            var op = Assert.Single(plan.Operations);
            Assert.Equal(ModelingIrOpKind.CreateZoneAssembly, op.Kind);
        }

        // =========================================================================
        // 8. Engineering Gate (Bounds, Reviews, Strict vs Warn)
        // =========================================================================

        [Fact]
        public void EngineeringGate_BlastFurnaceHeightBelowBound_FailsInStrictMode()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true },
                ""structures"": [{
                    ""id"": ""ST-BF-LOW"",
                    ""structureType"": ""BlastFurnaceSteelFrame"",
                    ""geometry"": { ""span"": 16000, ""length"": 16000, ""height"": 15000, ""bayCount"": 3 },
                    ""sections"": { ""columnSection"": ""BOX600x600x22x26"", ""beamSection"": ""HN500x200x10x16"", ""braceSection"": ""SHS300x300x12"" }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.False(report.CanExecute);
            Assert.True(report.FailCount > 0);
            Assert.Contains(report.NodeResults, r => r.NodeId == "ST-BF-LOW" && r.Findings.Any(f => f.FindingId.StartsWith("BND-", StringComparison.OrdinalIgnoreCase) && f.Severity == CheckSeverity.Fail));
        }

        [Fact]
        public void EngineeringGate_BlastFurnaceHeightBelowBound_PassesWithWarningInWarnMode()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""warn"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true },
                ""structures"": [{
                    ""id"": ""ST-BF-LOW"",
                    ""structureType"": ""BlastFurnaceSteelFrame"",
                    ""geometry"": { ""span"": 16000, ""length"": 16000, ""height"": 15000, ""bayCount"": 3 },
                    ""sections"": { ""columnSection"": ""BOX600x600x22x26"", ""beamSection"": ""HN500x200x10x16"", ""braceSection"": ""SHS300x300x12"" }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.True(report.CanExecute);
            Assert.True(report.FailCount > 0);
            Assert.Equal("warn", report.PolicyMode);
        }

        [Fact]
        public void EngineeringGate_CableStayedPylonHeightAboveBound_FailsInStrictMode()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": false },
                ""structures"": [{
                    ""id"": ""ST-PYLON-HIGH"",
                    ""structureType"": ""CableStayedBridgePylonAnchor"",
                    ""geometry"": { ""span"": 18000, ""length"": 24000, ""height"": 300000, ""bayCount"": 3 }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.False(report.CanExecute);
            Assert.Contains(report.NodeResults, r => r.NodeId == "ST-PYLON-HIGH" && r.Findings.Any(f => f.FindingId.StartsWith("BND-", StringComparison.OrdinalIgnoreCase) && f.Severity == CheckSeverity.Fail));
        }

        [Fact]
        public void EngineeringGate_EnforceConstructionBoundsFalse_SkipsRegistryBounds()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": false, ""enforceEngineeringReview"": false },
                ""structures"": [{
                    ""id"": ""ST-PYLON-HIGH"",
                    ""structureType"": ""CableStayedBridgePylonAnchor"",
                    ""geometry"": { ""span"": 18000, ""length"": 24000, ""height"": 300000, ""bayCount"": 3 }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.True(report.CanExecute);
            Assert.True(report.FailCount == 0, string.Join(" || ", report.NodeResults.SelectMany(r => r.Findings.Where(f => f.Severity == CheckSeverity.Fail).Select(f => $"{r.NodeId}:{f.FindingId}:{f.Title}:{f.ActualValue} vs {f.RequiredValue}"))));
        }

        [Fact]
        public void EngineeringGate_TubularKKJointOutOfPlaneAngleViolation_FailsInStrictMode()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true },
                ""connections"": [{
                    ""id"": ""CN-KK-BAD-ANGLE"",
                    ""connectionType"": ""TubularKKJointWelded"",
                    ""members"": { ""mainSection"": ""P450x12"", ""secondarySection"": ""P245x8"", ""intersectionAngleDeg"": 55.0 },
                    ""loads"": { ""axialKn"": 300.0 },
                    ""detailing"": { ""kkOutOfPlaneAngleDeg"": 15.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0 }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.False(report.CanExecute);
            Assert.Contains(report.NodeResults, r => r.NodeId == "CN-KK-BAD-ANGLE" && r.Findings.Any(f => f.FindingId.StartsWith("CONN-BND-", StringComparison.OrdinalIgnoreCase) && f.Severity == CheckSeverity.Fail));
        }

        [Fact]
        public void EngineeringGate_TubularKKJointBetaRatioTooHigh_FailsEngineeringReview()
        {
            // P450x12 main + P402x12 secondary -> beta = 406/450 = 0.902 > 0.78
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": true },
                ""connections"": [{
                    ""id"": ""CN-KK-BAD-BETA"",
                    ""connectionType"": ""TubularKKJointWelded"",
                    ""members"": { ""mainSection"": ""P450x12"", ""secondarySection"": ""P402x12"", ""intersectionAngleDeg"": 55.0 },
                    ""loads"": { ""axialKn"": 420.0 },
                    ""detailing"": { ""kkOutOfPlaneAngleDeg"": 60.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0 }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.False(report.CanExecute);
            Assert.Contains(report.NodeResults, r => r.NodeId == "CN-KK-BAD-BETA" && r.Findings.Any(f => f.Severity == CheckSeverity.Fail));
        }

        [Fact]
        public void EngineeringGate_URibCutoutRadiusViolation_FailsInStrictMode()
        {
            var json = @"{
                ""dslVersion"": ""1.0.0"",
                ""validationPolicy"": { ""mode"": ""strict"", ""enforceConstructionBounds"": true, ""enforceEngineeringReview"": false },
                ""connections"": [{
                    ""id"": ""CN-URIB-BAD"",
                    ""connectionType"": ""OrthotropicDeckURibDiaphragmCutout"",
                    ""members"": { ""mainSection"": ""BOX600x400x18x24"", ""secondarySection"": ""HN400x200x8x13"" },
                    ""detailing"": { ""uRibCutoutRadiusMm"": 10.0 }
                }]
            }";
            var report = DslEngineeringGate.DryRun(json, out _);
            Assert.False(report.CanExecute);
            Assert.Contains(report.NodeResults, r => r.NodeId == "CN-URIB-BAD" && r.Findings.Any(f => f.FindingId.StartsWith("CONN-BND-", StringComparison.OrdinalIgnoreCase) && f.Severity == CheckSeverity.Fail));
        }

        // =========================================================================
        // 9. Capability Catalog Exporter
        // =========================================================================

        [Fact]
        public void CapabilityExporter_CoversAll156StructuresAnd51Connections()
        {
            var index = DslCapabilityCatalogExporter.BuildCapabilityIndex();
            Assert.Equal("1.0.0", index.DslVersion);
            Assert.Equal("2.4.0", index.SuiteVersion);
            Assert.Equal(156, index.StructureCount);
            Assert.Equal(51, index.ConnectionCount);
            Assert.Equal(207, index.Entries.Count);

            var allStructureNames = Enum.GetNames(typeof(ParametricStructureType));
            var exportedStructures = new HashSet<string>(
                index.Entries.Where(e => e.Kind == "structure").Select(e => e.EnumName),
                StringComparer.Ordinal);
            Assert.Equal(allStructureNames.Length, exportedStructures.Count);
            foreach (var name in allStructureNames)
                Assert.Contains(name, exportedStructures);

            var allConnectionNames = Enum.GetNames(typeof(ConnectionType));
            var exportedConnections = new HashSet<string>(
                index.Entries.Where(e => e.Kind == "connection").Select(e => e.EnumName),
                StringComparer.Ordinal);
            Assert.Equal(allConnectionNames.Length, exportedConnections.Count);
            foreach (var name in allConnectionNames)
                Assert.Contains(name, exportedConnections);
        }

        [Fact]
        public void CapabilityExporter_ExportsConstructionBoundsFor240Entries()
        {
            var index = DslCapabilityCatalogExporter.BuildCapabilityIndex();
            var totalBounds = index.Entries.Sum(e => e.Bounds.Count);
            Assert.True(totalBounds >= 30, $"Expected >= 30 construction bounds, got {totalBounds}");

            var bf = index.Entries.FirstOrDefault(e => e.EnumName == nameof(ParametricStructureType.BlastFurnaceSteelFrame));
            Assert.NotNull(bf);
            Assert.Contains(bf.Bounds, b => b.Parameter == "HeightMm");

            var kk = index.Entries.FirstOrDefault(e => e.EnumName == nameof(ConnectionType.TubularKKJointWelded));
            Assert.NotNull(kk);
            Assert.Contains(kk.Bounds, b => b.Parameter == "KkOutOfPlaneAngleDeg");
        }

        [Fact]
        public void CapabilityExporter_ExportsAll544SectionsAnd22Bolts()
        {
            var sections = DslCapabilityCatalogExporter.BuildSectionsCompact();
            Assert.Equal(544, sections.TotalCount);
            Assert.True(sections.Groups.Count >= 20);
            Assert.Contains(sections.Groups.SelectMany(g => g.Designations), d => d == "HW350x350x12x19");
            Assert.Contains(sections.Groups.SelectMany(g => g.Designations), d => d == "P450x12");

            var bolts = DslCapabilityCatalogExporter.BuildBoltsCompact();
            Assert.Equal(22, bolts.TotalCount);
            Assert.Contains(bolts.Bolts, b => b.Designation == "M20");
        }

        [Fact]
        public void CapabilityExporter_DslSchemaJson_IsValidAndEnumeratesAllTypes()
        {
            var schemaJson = DslCapabilityCatalogExporter.ExportDslSchemaJson();
            using var doc = JsonDocument.Parse(schemaJson);
            var root = doc.RootElement;
            Assert.Equal("https://json-schema.org/draft/2020-12/schema", root.GetProperty("$schema").GetString());

            var structEnum = root.GetProperty("properties").GetProperty("structures").GetProperty("items").GetProperty("properties").GetProperty("structureType").GetProperty("enum");
            Assert.Equal(156, structEnum.GetArrayLength());

            var connEnum = root.GetProperty("properties").GetProperty("connections").GetProperty("items").GetProperty("properties").GetProperty("connectionType").GetProperty("enum");
            Assert.Equal(51, connEnum.GetArrayLength());
        }

        [Fact]
        public void CapabilityExporter_ExportAllToDirectory_WritesFourValidJsonFiles()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), "sss_dsl_catalog_test_" + Guid.NewGuid().ToString("N"));
            try
            {
                var summary = DslCapabilityCatalogExporter.ExportAllToDirectory(tempDir);
                Assert.Equal(156, summary.StructureCount);
                Assert.Equal(51, summary.ConnectionCount);
                Assert.Equal(544, summary.SectionCount);
                Assert.Equal(22, summary.BoltCount);

                foreach (var path in new[]
                {
                    summary.CapabilityIndexPath,
                    summary.SectionsCompactPath,
                    summary.BoltsCompactPath,
                    summary.DslSchemaPath
                })
                {
                    Assert.True(File.Exists(path), $"Missing exported file: {path}");
                    var content = File.ReadAllText(path);
                    Assert.False(string.IsNullOrWhiteSpace(content));
                    using var parsed = JsonDocument.Parse(content);
                    Assert.Equal(JsonValueKind.Object, parsed.RootElement.ValueKind);
                }
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        // =========================================================================
        // 10. Full-Pipeline End-to-End Dry-Run (Design Doc Section 4.2 Example)
        // =========================================================================

        [Fact]
        public void DryRun_DesignDocSection42Example_CompilesAndPassesAllConstructionBounds()
        {
            var report = DslEngineeringGate.DryRun(FullDesignExampleJson, out var plan);

            Assert.NotNull(plan);
            Assert.DoesNotContain(report.Diagnostics, d => d.Severity == CheckSeverity.Fail);
            Assert.Equal(8, plan.Operations.Count);

            // Check resolved placements
            var cnEp = plan.Operations.OfType<CreateConnectionOp>().First(o => o.SourceNodeId == "CN-EP-01");
            Assert.Equal(0, cnEp.Origin.X, 6);
            Assert.Equal(0, cnEp.Origin.Y, 6);
            Assert.Equal(4500, cnEp.Origin.Z, 6);
            Assert.Equal(ConnectionType.BeamColumnEndPlateMoment, cnEp.ConnectionType);

            var cnKk = plan.Operations.OfType<CreateConnectionOp>().First(o => o.SourceNodeId == "CN-KK-01");
            Assert.Equal(48000, cnKk.Origin.X, 6);
            Assert.Equal(12000, cnKk.Origin.Y, 6);
            Assert.Equal(12000, cnKk.Origin.Z, 6);
            Assert.Equal(ConnectionType.TubularKKJointWelded, cnKk.ConnectionType);
            Assert.Equal(60.0, cnKk.DesignInput.KkOutOfPlaneAngleDeg, 6);

            // All 3 structures + 2 connections evaluated; all BND-* / CONN-BND-* / KK-3D-BETA pass
            Assert.Equal(5, report.NodeResults.Count);
            var boundFails = report.NodeResults
                .SelectMany(r => r.Findings)
                .Where(f => (f.FindingId.StartsWith("BND-", StringComparison.OrdinalIgnoreCase)
                             || f.FindingId.StartsWith("CONN-BND-", StringComparison.OrdinalIgnoreCase)
                             || f.FindingId == "KK-3D-BETA")
                            && f.Severity == CheckSeverity.Fail)
                .ToList();
            Assert.Empty(boundFails);

            // ST-PYLON-01 and CN-KK-01 pass all engineering checks; real GB 50017 findings on ST-PORTAL-01/ST-BF-01/CN-EP-01 are caught in strict mode
            Assert.NotEqual(CheckSeverity.Fail, report.NodeResults.First(r => r.NodeId == "ST-PYLON-01").Status);
            Assert.NotEqual(CheckSeverity.Fail, report.NodeResults.First(r => r.NodeId == "CN-KK-01").Status);
            Assert.False(report.CanExecute);

            // Same document in warn mode permits execution while preserving findings
            var warnJson = FullDesignExampleJson.Replace("\"mode\": \"strict\"", "\"mode\": \"warn\"");
            var warnReport = DslEngineeringGate.DryRun(warnJson, out _);
            Assert.True(warnReport.CanExecute);
        }

        [Fact]
        public void DryRun_EngineeringCompliantMultiEntityModel_PassesStrictGateWithZeroFailures()
        {
            var compliantJson = @"{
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
                  ""id"": ""G-OK"",
                  ""xAxis"": { ""spacings"": [6000, 6000] },
                  ""yAxis"": { ""labelMode"": ""Alphabetic"", ""startLetter"": ""A"", ""spacings"": [6000] },
                  ""levels"": [0, 6000]
                }
              ],
              ""gridModelings"": [
                {
                  ""id"": ""GM-OK"",
                  ""gridId"": ""G-OK"",
                  ""kind"": ""Columns"",
                  ""options"": { ""sectionName"": ""HW350x350x12x19"", ""material"": ""Q355B"" }
                }
              ],
              ""structures"": [
                {
                  ""id"": ""ST-OK-1"",
                  ""structureType"": ""CableStayedBridgePylonAnchor"",
                  ""placement"": { ""mode"": ""gridIntersection"", ""gridId"": ""G-OK"", ""xAxis"": ""1"", ""yAxis"": ""A"", ""level"": 0 },
                  ""geometry"": { ""span"": 18000, ""length"": 24000, ""height"": 90000, ""bayCount"": 3 },
                  ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""BOX600x400x18x24"", ""braceSection"": ""P450x12"" },
                  ""material"": ""Q355B"",
                  ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 6500.0, ""windPressureKnPerM2"": 0.85 }
                }
              ],
              ""connections"": [
                {
                  ""id"": ""CN-OK-1"",
                  ""connectionType"": ""TubularKKJointWelded"",
                  ""placement"": { ""mode"": ""gridIntersection"", ""gridId"": ""G-OK"", ""xAxis"": ""2"", ""yAxis"": ""A"", ""level"": 6000 },
                  ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
                  ""members"": { ""mainRef"": ""ST-OK-1"", ""mainSection"": ""P450x12"", ""secondarySection"": ""P245x8"", ""intersectionAngleDeg"": 55.0 },
                  ""loads"": { ""shearKn"": 120.0, ""momentKnM"": 25.0, ""axialKn"": 420.0 },
                  ""detailing"": { ""kkOutOfPlaneAngleDeg"": 60.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
                }
              ],
              ""assemblyGroups"": [
                { ""groupName"": ""GRP-OK"", ""memberRefs"": [""ST-OK-1""] }
              ]
            }";

            var report = DslEngineeringGate.DryRun(compliantJson, out var plan);
            Assert.NotNull(plan);
            Assert.Equal(0, report.FailCount);
            Assert.True(report.CanExecute);
            Assert.Equal(5, plan.Operations.Count);
            Assert.All(report.NodeResults, r => Assert.NotEqual(CheckSeverity.Fail, r.Status));
        }

        [Fact]
        public void DryRun_InvalidJson_ReturnsNullPlanAndCannotExecute()
        {
            var report = DslEngineeringGate.DryRun("{ invalid", out var plan);
            Assert.Null(plan);
            Assert.False(report.CanExecute);
            Assert.True(report.FailCount > 0);
        }
    }
}
