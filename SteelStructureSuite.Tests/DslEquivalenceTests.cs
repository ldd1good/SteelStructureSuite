using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// SteelStructureDSL 第四轮双路径一致性测试骨架（无头 DTO 级等价性）：
    /// 证明 DSL → IR → DTO 与命令窗口人工构造路径的 DTO 逐字段完全一致；
    /// 任意字段不一致时，断言消息直接输出第一个不一致的字段名便于定位。
    ///
    /// 【已知边界】本测试覆盖无头层 DTO 参数等价性；三维实体几何落图等价性依赖 AutoCAD/ZWCAD 宿主进程，
    /// 需在本地 CAD 环境下通过 SS_DSL_APPLY 与对应命令人工建模对比实体包围盒及 XData 复验。
    /// </summary>
    public class DslEquivalenceTests
    {
        private static void AssertFieldEqual<T>(string fieldName, T expected, T actual)
        {
            Assert.True(
                EqualityComparer<T>.Default.Equals(expected, actual),
                $"双路径 DTO 字段不一致（首个差异字段={fieldName}）：命令路径={expected}，DSL路径={actual}");
        }

        private static void AssertDoubleFieldEqual(string fieldName, double expected, double actual, double eps = 1e-6)
        {
            Assert.True(
                Math.Abs(expected - actual) <= eps,
                $"双路径 DTO 数值字段不一致（首个差异字段={fieldName}）：命令路径={expected}，DSL路径={actual}");
        }

        private static void AssertListEqual<T>(string fieldName, IReadOnlyList<T> expected, IReadOnlyList<T> actual)
        {
            Assert.True(
                expected != null && actual != null && expected.Count == actual.Count,
                $"双路径 DTO 列表长度不一致（首个差异字段={fieldName}.Count）：命令路径={expected?.Count}，DSL路径={actual?.Count}");
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.True(
                    EqualityComparer<T>.Default.Equals(expected[i], actual[i]),
                    $"双路径 DTO 列表元素不一致（首个差异字段={fieldName}[{i}]）：命令路径={expected[i]}，DSL路径={actual[i]}");
            }
        }

        [Fact]
        public void StructurePath_DslCompiledEngineeringInput_MatchesCommandDefaultAndManualAssignmentFieldByField()
        {
            const string dslJson = @"{
              ""dslVersion"": ""1.0.0"",
              ""structures"": [{
                ""id"": ""EQ-ST-01"",
                ""tag"": ""PYLON-1"",
                ""structureType"": ""CableStayedBridgePylonAnchor"",
                ""placement"": { ""mode"": ""world"", ""origin"": [1000, 2000, 0], ""rotationDeg"": 15.0 },
                ""geometry"": { ""span"": 22000, ""length"": 26000, ""height"": 110000, ""subHeight"": 35000, ""bayCount"": 3, ""wallThicknessMm"": 24.0 },
                ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""BOX600x400x18x24"", ""braceSection"": ""P450x12"" },
                ""material"": ""Q355B"",
                ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 6500.0, ""windPressureKnPerM2"": 0.85 }
              }]
            }";

            DslValidationReport report = DslEngineeringGate.DryRun(dslJson, out ModelingExecutionPlan plan);
            Assert.True(report.CanExecute);
            CreateStructureOp op = Assert.Single(plan.Operations.OfType<CreateStructureOp>());

            // 1. 命令路径手工构造 ParametricComponentDesignInput
            ParametricComponentDesignInput cmdInput = ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.CableStayedBridgePylonAnchor);
            cmdInput.SpanMm = 22000;
            cmdInput.WidthMm = 26000;
            cmdInput.HeightMm = 110000;
            cmdInput.WallThicknessMm = 24.0;
            cmdInput.SteelGrade = SteelGrade.Q355;
            cmdInput.ImportanceFactorGamma0 = 1.1;
            cmdInput.ConcentratedLoadKn = 6500.0;
            cmdInput.WindPressureKnPerM2 = 0.85;

            // 2. 逐字段比对 DSL 编译出的 EngineeringInput 与 BuildSpec
            Assert.NotNull(op.EngineeringInput);
            AssertFieldEqual("ComponentType", cmdInput.ComponentType, op.EngineeringInput.ComponentType);
            AssertDoubleFieldEqual("SpanMm", cmdInput.SpanMm, op.EngineeringInput.SpanMm);
            AssertDoubleFieldEqual("WidthMm", cmdInput.WidthMm, op.EngineeringInput.WidthMm);
            AssertDoubleFieldEqual("HeightMm", cmdInput.HeightMm, op.EngineeringInput.HeightMm);
            AssertDoubleFieldEqual("WallThicknessMm", cmdInput.WallThicknessMm, op.EngineeringInput.WallThicknessMm);
            AssertFieldEqual("SteelGrade", cmdInput.SteelGrade, op.EngineeringInput.SteelGrade);
            AssertDoubleFieldEqual("ImportanceFactorGamma0", cmdInput.ImportanceFactorGamma0, op.EngineeringInput.ImportanceFactorGamma0);
            AssertDoubleFieldEqual("ConcentratedLoadKn", cmdInput.ConcentratedLoadKn, op.EngineeringInput.ConcentratedLoadKn);
            AssertDoubleFieldEqual("WindPressureKnPerM2", cmdInput.WindPressureKnPerM2, op.EngineeringInput.WindPressureKnPerM2);

            // 同时校验 BuildSpec（无头映射至 SteelStructureParams 的直接载体）
            AssertFieldEqual("BuildSpec.Tag", "PYLON-1", op.BuildSpec.Tag);
            AssertFieldEqual("BuildSpec.StructureType", ParametricStructureType.CableStayedBridgePylonAnchor, op.BuildSpec.StructureType);
            AssertDoubleFieldEqual("BuildSpec.Origin.X", 1000.0, op.BuildSpec.Origin.X);
            AssertDoubleFieldEqual("BuildSpec.Origin.Y", 2000.0, op.BuildSpec.Origin.Y);
            AssertDoubleFieldEqual("BuildSpec.Origin.Z", 0.0, op.BuildSpec.Origin.Z);
            AssertDoubleFieldEqual("BuildSpec.Origin.RotationRad", 15.0 * Math.PI / 180.0, op.BuildSpec.Origin.RotationRad);
            AssertDoubleFieldEqual("BuildSpec.Span", 22000.0, op.BuildSpec.Span);
            AssertDoubleFieldEqual("BuildSpec.Length", 26000.0, op.BuildSpec.Length);
            AssertDoubleFieldEqual("BuildSpec.Height", 110000.0, op.BuildSpec.Height);
            AssertFieldEqual("BuildSpec.Material", "Q355B", op.BuildSpec.Material);
        }

        [Fact]
        public void AxisGridPath_DslCompiledAxisGridParams_MatchesCommandWindowDtoAndPassesValidate()
        {
            const string dslJson = @"{
              ""dslVersion"": ""1.0.0"",
              ""axisGrids"": [{
                ""id"": ""EQ-GRID-01"",
                ""mode"": ""ThreeDimensional"",
                ""origin"": [1500, 2500, 300],
                ""xAxis"": { ""startNumber"": 1, ""step"": 1, ""digits"": 2, ""spacings"": [6000, 7500, 6000] },
                ""yAxis"": { ""labelMode"": ""Alphabetic"", ""startLetter"": ""A"", ""step"": 1, ""skipIoZ"": true, ""spacings"": [8000, 8000] },
                ""levels"": [0, 4500, 9000],
                ""levelLabels"": [""±0.000"", ""+4.500"", ""+9.000""],
                ""slopePercent"": 2.5,
                ""slopeDirection"": ""AlongX"",
                ""drawBubbles"": true,
                ""bubbleRadius"": 420,
                ""labelTextHeight"": 300,
                ""extension"": 1600
              }]
            }";

            DslValidationReport report = DslEngineeringGate.DryRun(dslJson, out ModelingExecutionPlan plan);
            Assert.True(report.CanExecute);
            CreateAxisGridOp op = Assert.Single(plan.Operations.OfType<CreateAxisGridOp>());

            var cmdGrid = new AxisGridParams
            {
                Mode = AxisGridMode.ThreeDimensional,
                OriginX = 1500,
                OriginY = 2500,
                OriginZ = 300,
                XStartNumber = 1,
                XNumberStep = 1,
                XNumberDigits = 2,
                XSpacings = new List<double> { 6000, 7500, 6000 },
                YLabelMode = AxisGridLabelMode.Alphabetic,
                YStartLetter = "A",
                YNumberStep = 1,
                YSkipIoZ = true,
                YSpacings = new List<double> { 8000, 8000 },
                Levels = new List<double> { 0, 4500, 9000 },
                LevelLabels = new List<string> { "±0.000", "+4.500", "+9.000" },
                SlopePercent = 2.5,
                SlopeDirection = AxisGridSlopeDirection.AlongX,
                DrawBubbles = true,
                BubbleRadius = 420,
                LabelTextHeight = 300,
                Extension = 1600
            };

            // 复用既有 AxisGridParams.Validate()
            Assert.True(string.IsNullOrEmpty(cmdGrid.Validate()), cmdGrid.Validate());
            Assert.True(string.IsNullOrEmpty(op.GridParams.Validate()), op.GridParams.Validate());

            AssertFieldEqual("Mode", cmdGrid.Mode, op.GridParams.Mode);
            AssertDoubleFieldEqual("OriginX", cmdGrid.OriginX, op.GridParams.OriginX);
            AssertDoubleFieldEqual("OriginY", cmdGrid.OriginY, op.GridParams.OriginY);
            AssertDoubleFieldEqual("OriginZ", cmdGrid.OriginZ, op.GridParams.OriginZ);
            AssertFieldEqual("XStartNumber", cmdGrid.XStartNumber, op.GridParams.XStartNumber);
            AssertFieldEqual("XNumberStep", cmdGrid.XNumberStep, op.GridParams.XNumberStep);
            AssertFieldEqual("XNumberDigits", cmdGrid.XNumberDigits, op.GridParams.XNumberDigits);
            AssertListEqual("XSpacings", cmdGrid.XSpacings, op.GridParams.XSpacings);
            AssertFieldEqual("YLabelMode", cmdGrid.YLabelMode, op.GridParams.YLabelMode);
            AssertFieldEqual("YStartLetter", cmdGrid.YStartLetter, op.GridParams.YStartLetter);
            AssertFieldEqual("YNumberStep", cmdGrid.YNumberStep, op.GridParams.YNumberStep);
            AssertFieldEqual("YSkipIoZ", cmdGrid.YSkipIoZ, op.GridParams.YSkipIoZ);
            AssertListEqual("YSpacings", cmdGrid.YSpacings, op.GridParams.YSpacings);
            AssertListEqual("Levels", cmdGrid.Levels, op.GridParams.Levels);
            AssertListEqual("LevelLabels", cmdGrid.LevelLabels, op.GridParams.LevelLabels);
            AssertDoubleFieldEqual("SlopePercent", cmdGrid.SlopePercent, op.GridParams.SlopePercent);
            AssertFieldEqual("SlopeDirection", cmdGrid.SlopeDirection, op.GridParams.SlopeDirection);
            AssertFieldEqual("DrawBubbles", cmdGrid.DrawBubbles, op.GridParams.DrawBubbles);
            AssertDoubleFieldEqual("BubbleRadius", cmdGrid.BubbleRadius, op.GridParams.BubbleRadius);
            AssertDoubleFieldEqual("LabelTextHeight", cmdGrid.LabelTextHeight, op.GridParams.LabelTextHeight);
            AssertDoubleFieldEqual("Extension", cmdGrid.Extension, op.GridParams.Extension);
        }

        [Fact]
        public void ConnectionPath_DslCompiledConnectionDesignInput_MatchesManualDtoFieldByField()
        {
            const string dslJson = @"{
              ""dslVersion"": ""1.0.0"",
              ""connections"": [{
                ""id"": ""EQ-CN-01"",
                ""connectionId"": ""KK-EQ-01"",
                ""nodeLabel"": ""空间KK节点双路径等价验证"",
                ""connectionType"": ""TubularKKJointWelded"",
                ""placement"": { ""mode"": ""world"", ""origin"": [3000, 4000, 8000] },
                ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
                ""members"": {
                  ""mainSection"": ""P450x12"",
                  ""secondarySection"": ""P245x8"",
                  ""mainSteelGrade"": ""Q355"",
                  ""secondarySteelGrade"": ""Q355"",
                  ""plateSteelGrade"": ""Q355"",
                  ""intersectionAngleDeg"": 55.0
                },
                ""loads"": { ""shearKn"": 110.0, ""momentKnM"": 20.0, ""axialKn"": 380.0 },
                ""detailing"": {
                  ""plateThicknessMm"": 22.0,
                  ""boltKind"": ""HighStrengthFriction"",
                  ""boltGrade"": ""Grade10_9S"",
                  ""boltDesignation"": ""M20"",
                  ""boltRows"": 4,
                  ""boltColumns"": 2,
                  ""weldElectrode"": ""E50"",
                  ""weldQualityGrade"": ""Grade1"",
                  ""isFlangeFullPenetrationWeld"": true,
                  ""webFilletLegMm"": 8.0,
                  ""kkOutOfPlaneAngleDeg"": 60.0,
                  ""kkLongitudinalGapMm"": 50.0,
                  ""kkTransverseGapMm"": 35.0
                }
              }]
            }";

            DslValidationReport report = DslEngineeringGate.DryRun(dslJson, out ModelingExecutionPlan plan);
            Assert.True(report.CanExecute);
            CreateConnectionOp op = Assert.Single(plan.Operations.OfType<CreateConnectionOp>());

            var cmdInput = new ConnectionDesignInput
            {
                ConnectionId = "KK-EQ-01",
                NodeLabel = "空间KK节点双路径等价验证",
                ConnectionType = ConnectionType.TubularKKJointWelded,
                MainSection = SectionCatalogService.TryFindByName("P450x12"),
                SecondarySection = SectionCatalogService.TryFindByName("P245x8"),
                MainSteelGrade = SteelGrade.Q355,
                SecondarySteelGrade = SteelGrade.Q355,
                PlateSteelGrade = SteelGrade.Q355,
                IntersectionAngleDeg = 55.0,
                ShearKn = 110.0,
                MomentKnM = 20.0,
                AxialKn = 380.0,
                PlateThicknessMm = 22.0,
                BoltKind = BoltConnectionKind.HighStrengthFriction,
                BoltGrade = BoltGrade.Grade10_9S,
                BoltDiameterMm = 20,
                BoltRows = 4,
                BoltColumns = 2,
                WeldElectrode = WeldElectrode.E50,
                WeldQualityGrade = WeldQualityGrade.Grade1,
                IsFlangeFullPenetrationWeld = true,
                WebFilletLegMm = 8.0,
                KkOutOfPlaneAngleDeg = 60.0,
                KkLongitudinalGapMm = 50.0,
                KkTransverseGapMm = 35.0
            };

            AssertFieldEqual("ConnectionId", cmdInput.ConnectionId, op.DesignInput.ConnectionId);
            AssertFieldEqual("NodeLabel", cmdInput.NodeLabel, op.DesignInput.NodeLabel);
            AssertFieldEqual("ConnectionType", cmdInput.ConnectionType, op.DesignInput.ConnectionType);
            AssertFieldEqual("MainSection.Name", cmdInput.MainSection.Name, op.DesignInput.MainSection.Name);
            AssertFieldEqual("SecondarySection.Name", cmdInput.SecondarySection.Name, op.DesignInput.SecondarySection.Name);
            AssertFieldEqual("MainSteelGrade", cmdInput.MainSteelGrade, op.DesignInput.MainSteelGrade);
            AssertFieldEqual("SecondarySteelGrade", cmdInput.SecondarySteelGrade, op.DesignInput.SecondarySteelGrade);
            AssertFieldEqual("PlateSteelGrade", cmdInput.PlateSteelGrade, op.DesignInput.PlateSteelGrade);
            AssertDoubleFieldEqual("IntersectionAngleDeg", cmdInput.IntersectionAngleDeg, op.DesignInput.IntersectionAngleDeg);
            AssertDoubleFieldEqual("ShearKn", cmdInput.ShearKn, op.DesignInput.ShearKn);
            AssertDoubleFieldEqual("MomentKnM", cmdInput.MomentKnM, op.DesignInput.MomentKnM);
            AssertDoubleFieldEqual("AxialKn", cmdInput.AxialKn, op.DesignInput.AxialKn);
            AssertDoubleFieldEqual("PlateThicknessMm", cmdInput.PlateThicknessMm, op.DesignInput.PlateThicknessMm);
            AssertFieldEqual("BoltKind", cmdInput.BoltKind, op.DesignInput.BoltKind);
            AssertFieldEqual("BoltGrade", cmdInput.BoltGrade, op.DesignInput.BoltGrade);
            AssertFieldEqual("BoltDiameterMm", cmdInput.BoltDiameterMm, op.DesignInput.BoltDiameterMm);
            AssertFieldEqual("BoltRows", cmdInput.BoltRows, op.DesignInput.BoltRows);
            AssertFieldEqual("BoltColumns", cmdInput.BoltColumns, op.DesignInput.BoltColumns);
            AssertFieldEqual("WeldElectrode", cmdInput.WeldElectrode, op.DesignInput.WeldElectrode);
            AssertFieldEqual("WeldQualityGrade", cmdInput.WeldQualityGrade, op.DesignInput.WeldQualityGrade);
            AssertFieldEqual("IsFlangeFullPenetrationWeld", cmdInput.IsFlangeFullPenetrationWeld, op.DesignInput.IsFlangeFullPenetrationWeld);
            AssertDoubleFieldEqual("WebFilletLegMm", cmdInput.WebFilletLegMm, op.DesignInput.WebFilletLegMm);
            AssertDoubleFieldEqual("KkOutOfPlaneAngleDeg", cmdInput.KkOutOfPlaneAngleDeg, op.DesignInput.KkOutOfPlaneAngleDeg);
            AssertDoubleFieldEqual("KkLongitudinalGapMm", cmdInput.KkLongitudinalGapMm, op.DesignInput.KkLongitudinalGapMm);
            AssertDoubleFieldEqual("KkTransverseGapMm", cmdInput.KkTransverseGapMm, op.DesignInput.KkTransverseGapMm);
        }
    }
}
