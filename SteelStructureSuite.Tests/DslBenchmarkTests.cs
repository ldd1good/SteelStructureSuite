using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Services.Dsl;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// SteelStructureDSL 第四轮 20 场景跨行业 AI 基准集测试：
    /// 覆盖 20 个真实工业/交通/电力/石化/高阶节点场景（全部参数取自 capability-index.json ConstructionBounds 合理范围），
    /// 验收标准：每个场景解析+IR 编译+能力清单校验通过，且一次或 ≤2 轮自修复后 canExecute 通过率 ≥ 95%（≥19/20）。
    /// </summary>
    public class DslBenchmarkTests
    {
        public sealed class BenchmarkScenario
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string ExpectedType { get; set; }
            public string ExpectedKind { get; set; } // "structure" | "connection"
            public int ExpectedOpCount { get; set; }
            public string DslJson { get; set; }
        }

        private static List<BenchmarkScenario> Build20Scenarios()
        {
            return new List<BenchmarkScenario>
            {
                // 1. 工业厂房（多跨门式刚架）
                new BenchmarkScenario
                {
                    Id = "BM-01",
                    Name = "工业厂房-多跨门式刚架",
                    ExpectedType = "MultiSpanPortalFrame",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 2,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""axisGrids"": [{ ""id"": ""G-01"", ""xAxis"": { ""spacings"": [18000, 18000] }, ""yAxis"": { ""labelMode"": ""Alphabetic"", ""startLetter"": ""A"", ""spacings"": [7500, 7500] }, ""levels"": [0, 8000] }],
                      ""structures"": [{
                        ""id"": ""ST-PF-01"", ""structureType"": ""MultiSpanPortalFrame"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 12000, ""length"": 12000, ""height"": 7000, ""bayCount"": 2 },
                        ""sections"": { ""columnSection"": ""HW400x400x13x21"", ""beamSection"": ""HN500x200x10x16"", ""braceSection"": ""L100x100x8"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 2. 石化多层综合管廊
                new BenchmarkScenario
                {
                    Id = "BM-02",
                    Name = "石化多层综合管廊",
                    ExpectedType = "MultiTierPipeRack",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-PR-02"", ""structureType"": ""MultiTierPipeRack"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 8000, ""length"": 24000, ""height"": 9000, ""subHeight"": 4500, ""bayCount"": 4 },
                        ""sections"": { ""columnSection"": ""HW350x350x12x19"", ""beamSection"": ""HN400x200x8x13"", ""braceSection"": ""L125x125x10"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 3. 高炉炉体框架与热风炉平台 (bounds: Height 25000~95000, Span 10000~26000)
                new BenchmarkScenario
                {
                    Id = "BM-03",
                    Name = "冶金高炉炉体框架",
                    ExpectedType = "BlastFurnaceSteelFrame",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-BF-03"", ""structureType"": ""BlastFurnaceSteelFrame"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 10000, ""length"": 1200, ""height"": 25000, ""bayCount"": 4 },
                        ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN600x200x11x17"", ""braceSection"": ""P325x10"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.0, ""concentratedLoadKn"": 60.0, ""windPressureKnPerM2"": 0.20 }
                      }]
                    }"
                },
                // 4. 除尘器/脱硫脱硝反应器钢架 (bounds: Height 12000~50000, Span 8000~36000)
                new BenchmarkScenario
                {
                    Id = "BM-04",
                    Name = "除尘器脱硫脱硝反应器钢架",
                    ExpectedType = "EspScrReactorSteelFrame",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-ESP-04"", ""structureType"": ""EspScrReactorSteelFrame"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 8000, ""length"": 2000, ""height"": 12000, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN500x200x10x16"", ""braceSection"": ""P219x8"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.0, ""concentratedLoadKn"": 80.0, ""windPressureKnPerM2"": 0.25 }
                      }]
                    }"
                },
                // 5. 斜拉桥钢索塔与钢锚箱 (bounds: Height 35000~260000, Width 12000~48000)
                new BenchmarkScenario
                {
                    Id = "BM-05",
                    Name = "斜拉桥钢索塔与钢锚箱",
                    ExpectedType = "CableStayedBridgePylonAnchor",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-PYLON-05"", ""structureType"": ""CableStayedBridgePylonAnchor"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 22000, ""length"": 26000, ""height"": 110000, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""BOX600x400x18x24"", ""braceSection"": ""P450x12"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""importanceFactorGamma0"": 1.1, ""concentratedLoadKn"": 6500.0, ""windPressureKnPerM2"": 0.85 }
                      }]
                    }"
                },
                // 6. 圆管空间KK型多平面相贯焊接节点 (bounds: KkTransverseGap 20~200, KkOutOfPlaneAngleDeg 45~120)
                new BenchmarkScenario
                {
                    Id = "BM-06",
                    Name = "圆管空间KK型相贯焊接节点",
                    ExpectedType = "TubularKKJointWelded",
                    ExpectedKind = "connection",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""connections"": [{
                        ""id"": ""CN-KK-06"", ""connectionType"": ""TubularKKJointWelded"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 8000] },
                        ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
                        ""members"": { ""mainSection"": ""P450x12"", ""secondarySection"": ""P245x8"", ""intersectionAngleDeg"": 55.0 },
                        ""loads"": { ""shearKn"": 110.0, ""momentKnM"": 20.0, ""axialKn"": 380.0 },
                        ""detailing"": { ""kkOutOfPlaneAngleDeg"": 60.0, ""kkLongitudinalGapMm"": 50.0, ""kkTransverseGapMm"": 35.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
                      }]
                    }"
                },
                // 7. 钢桥正交异性桥面板U肋过横隔板切口节点 (bounds: URibCutoutRadius 25~35, URibDeckThickness 12~24)
                new BenchmarkScenario
                {
                    Id = "BM-07",
                    Name = "正交异性桥面板U肋切口节点",
                    ExpectedType = "OrthotropicDeckURibDiaphragmCutout",
                    ExpectedKind = "connection",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""connections"": [{
                        ""id"": ""CN-URIB-07"", ""connectionType"": ""OrthotropicDeckURibDiaphragmCutout"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 12000] },
                        ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 1, 0] },
                        ""members"": { ""mainSection"": ""BOX600x400x18x24"", ""secondarySection"": ""BOX300x300x12x12"" },
                        ""loads"": { ""shearKn"": 85.0, ""momentKnM"": 18.0, ""axialKn"": 40.0 },
                        ""detailing"": { ""uRibCutoutKind"": ""AppleShape"", ""deckPlateThicknessMm"": 16.0, ""uRibCutoutRadiusMm"": 30.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
                      }]
                    }"
                },
                // 8. X形交叉支撑中心过板节点 (bounds: XBraceCrossingClearance 10~80, XBraceCrossingAngleDeg 30~90)
                new BenchmarkScenario
                {
                    Id = "BM-08",
                    Name = "X形交叉支撑中心过板节点",
                    ExpectedType = "XBraceCrossingGussetNode",
                    ExpectedKind = "connection",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""connections"": [{
                        ""id"": ""CN-XB-08"", ""connectionType"": ""XBraceCrossingGussetNode"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [6000, 0, 4500] },
                        ""frame"": { ""mainAxis"": [1, 0, 1], ""secondaryAxis"": [1, 0, -1] },
                        ""members"": { ""mainSection"": ""P219x8"", ""secondarySection"": ""P219x8"", ""intersectionAngleDeg"": 60.0 },
                        ""loads"": { ""shearKn"": 60.0, ""momentKnM"": 5.0, ""axialKn"": 220.0 },
                        ""detailing"": { ""xBraceCrossingClearanceMm"": 25.0, ""xBraceCrossingAngleDeg"": 60.0, ""plateThicknessMm"": 16.0, ""boltDesignation"": ""M20"", ""boltGrade"": ""Grade10_9S"" }
                      }]
                    }"
                },
                // 9. 铸钢多肢汇交节点 (bounds: CastLegCount 2~8, CastTransitionRadius 40~300)
                new BenchmarkScenario
                {
                    Id = "BM-09",
                    Name = "铸钢多肢汇交节点",
                    ExpectedType = "CastSteelMultiLegJoint",
                    ExpectedKind = "connection",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""connections"": [{
                        ""id"": ""CN-CAST-09"", ""connectionType"": ""CastSteelMultiLegJoint"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 15000] },
                        ""frame"": { ""mainAxis"": [0, 0, 1], ""secondaryAxis"": [1, 0, 0] },
                        ""members"": { ""mainSection"": ""P450x12"", ""secondarySection"": ""P245x8"" },
                        ""loads"": { ""shearKn"": 140.0, ""momentKnM"": 45.0, ""axialKn"": 480.0 },
                        ""detailing"": { ""castLegCount"": 4, ""castTransitionRadiusMm"": 120.0, ""weldElectrode"": ""E50"", ""weldQualityGrade"": ""Grade1"" }
                      }]
                    }"
                },
                // 10. 粘滞阻尼器双耳板销轴连接节点 (bounds: DamperPinClearance 0.5~1, DamperEarEndDistRatio 1.35~3)
                new BenchmarkScenario
                {
                    Id = "BM-10",
                    Name = "粘滞阻尼器双耳板销轴节点",
                    ExpectedType = "ViscousDamperDoubleEarPlate",
                    ExpectedKind = "connection",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""connections"": [{
                        ""id"": ""CN-DMP-10"", ""connectionType"": ""ViscousDamperDoubleEarPlate"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [3000, 0, 4200] },
                        ""frame"": { ""mainAxis"": [1, 0, 0], ""secondaryAxis"": [0, 0, 1] },
                        ""members"": { ""mainSection"": ""HW350x350x12x19"", ""secondarySection"": ""P219x8"" },
                        ""loads"": { ""shearKn"": 50.0, ""momentKnM"": 10.0, ""axialKn"": 320.0 },
                        ""detailing"": { ""damperPinDiameterMm"": 60.0, ""damperPinHoleDiameterMm"": 60.8, ""damperEarEndDistMm"": 110.0, ""plateThicknessMm"": 24.0 }
                      }]
                    }"
                },
                // 11. 直接空冷岛 ACC A型钢平台 (bounds: Height 12000~55000, Span 12000~60000)
                new BenchmarkScenario
                {
                    Id = "BM-11",
                    Name = "直接空冷岛ACC A型钢平台",
                    ExpectedType = "DirectAirCoolingPlatform",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-ACC-11"", ""structureType"": ""DirectAirCoolingPlatform"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 12000, ""length"": 2000, ""height"": 12000, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN600x200x11x17"", ""braceSection"": ""P273x10"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""concentratedLoadKn"": 60.0, ""windPressureKnPerM2"": 0.25 }
                      }]
                    }"
                },
                // 12. 火电厂原煤斗 (bounds: WallThicknessMm 10~32, Height 4000~18000)
                new BenchmarkScenario
                {
                    Id = "BM-12",
                    Name = "火电厂上方下圆钢煤斗",
                    ExpectedType = "CoalBunkerSteelHopper",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-COAL-12"", ""structureType"": ""CoalBunkerSteelHopper"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 14000] },
                        ""geometry"": { ""span"": 6000, ""length"": 6000, ""height"": 6500, ""wallThicknessMm"": 18.0, ""bayCount"": 2 },
                        ""sections"": { ""columnSection"": ""BOX800x500x20x28"", ""beamSection"": ""HN450x200x9x14"", ""braceSection"": ""L100x100x8"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""concentratedLoadKn"": 320.0, ""windPressureKnPerM2"": 0.35 }
                      }]
                    }"
                },
                // 13. 汽车/火车鹤管装卸栈台 (bounds: Height 4500~12000, Width 1800~6500)
                new BenchmarkScenario
                {
                    Id = "BM-13",
                    Name = "石化鹤管装卸栈台",
                    ExpectedType = "LoadingRackPlatform",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-LR-13"", ""structureType"": ""LoadingRackPlatform"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 3600, ""length"": 4200, ""height"": 5500, ""subHeight"": 3200, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN300x150x6.5x9"", ""braceSection"": ""L100x100x8"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 14. 高速跨线门架 (bounds: Height 5500~12000, Span 8000~36000)
                new BenchmarkScenario
                {
                    Id = "BM-14",
                    Name = "高速跨线ETC情报板门架",
                    ExpectedType = "HighwaySignGantry",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-HSG-14"", ""structureType"": ""HighwaySignGantry"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 18000, ""length"": 2000, ""height"": 7500, ""bayCount"": 1 },
                        ""sections"": { ""columnSection"": ""P402x10"", ""beamSection"": ""P219x8"", ""braceSection"": ""P114x5"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 15. 钢筋桁架楼承板单元 (bounds: Height 70~260, WallThicknessMm 0.5~1.2)
                new BenchmarkScenario
                {
                    Id = "BM-15",
                    Name = "钢筋桁架楼承板单元",
                    ExpectedType = "RebarTrussDeckUnit",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-DECK-15"", ""structureType"": ""RebarTrussDeckUnit"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 4500] },
                        ""geometry"": { ""span"": 2400, ""length"": 600, ""height"": 150, ""wallThicknessMm"": 0.8, ""bayCount"": 1 },
                        ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""L50x50x5"", ""braceSection"": ""L50x50x5"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 16. 屋脊/顺坡自然通风气楼骨架 (bounds: Width 1500~9000, Height 1200~6000)
                new BenchmarkScenario
                {
                    Id = "BM-16",
                    Name = "工业厂房屋脊自然通风气楼",
                    ExpectedType = "RidgeVentilatorFrame",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-VENT-16"", ""structureType"": ""RidgeVentilatorFrame"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 9000] },
                        ""geometry"": { ""span"": 4500, ""length"": 4500, ""height"": 2400, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""HW350x350x12x19"", ""beamSection"": ""HN250x125x6x9"", ""braceSection"": ""L75x75x6"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 17. 柔性索光伏支架 (bounds: Span 12000~60000, Height 2000~12000)
                new BenchmarkScenario
                {
                    Id = "BM-17",
                    Name = "新能源柔性索光伏支架",
                    ExpectedType = "FlexibleCablePvSupport",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-PV-17"", ""structureType"": ""FlexibleCablePvSupport"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 12000, ""length"": 2000, ""height"": 2400, ""bayCount"": 2 },
                        ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN250x125x6x9"", ""braceSection"": ""P114x5"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""concentratedLoadKn"": 45.0, ""windPressureKnPerM2"": 0.30 }
                      }]
                    }"
                },
                // 18. 500kV 变电站多跨联合构架
                new BenchmarkScenario
                {
                    Id = "BM-18",
                    Name = "500kV变电站多跨联合构架",
                    ExpectedType = "SubstationGantry500kV",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-500KV-18"", ""structureType"": ""SubstationGantry500kV"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 12000, ""length"": 1800, ""height"": 10000, ""bayCount"": 2 },
                        ""sections"": { ""columnSection"": ""P450x12"", ""beamSection"": ""P245x8"", ""braceSection"": ""P114x5"" },
                        ""material"": ""Q355B"",
                        ""engineering"": { ""steelGrade"": ""Q355"", ""concentratedLoadKn"": 60.0, ""windPressureKnPerM2"": 0.25 }
                      }]
                    }"
                },
                // 19. 石化加热炉炉体框架
                new BenchmarkScenario
                {
                    Id = "BM-19",
                    Name = "石化管式加热炉钢框架",
                    ExpectedType = "FurnaceSteelFrame",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-FURN-19"", ""structureType"": ""FurnaceSteelFrame"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 9000, ""length"": 12000, ""height"": 16000, ""subHeight"": 6000, ""bayCount"": 3 },
                        ""sections"": { ""columnSection"": ""HW350x350x12x19"", ""beamSection"": ""HN400x200x8x13"", ""braceSection"": ""L100x100x8"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                },
                // 20. 钢制立式储罐
                new BenchmarkScenario
                {
                    Id = "BM-20",
                    Name = "石化钢制立式储罐",
                    ExpectedType = "StorageTankShell",
                    ExpectedKind = "structure",
                    ExpectedOpCount = 1,
                    DslJson = @"{
                      ""dslVersion"": ""1.0.0"",
                      ""structures"": [{
                        ""id"": ""ST-TANK-20"", ""structureType"": ""StorageTankShell"",
                        ""placement"": { ""mode"": ""world"", ""origin"": [0, 0, 0] },
                        ""geometry"": { ""span"": 16000, ""length"": 16000, ""height"": 14000, ""plateThicknessMm"": 12.0, ""bayCount"": 1 },
                        ""sections"": { ""columnSection"": ""HW250x250x9x14"", ""beamSection"": ""HN250x125x6x9"", ""braceSection"": ""L100x100x8"" },
                        ""material"": ""Q355B""
                      }]
                    }"
                }
            };
        }

        [Fact]
        public void Benchmark20Scenarios_AllParseCompileCatalogMatchAndPassRateAtLeast95Percent()
        {
            List<BenchmarkScenario> scenarios = Build20Scenarios();
            Assert.Equal(20, scenarios.Count);

            // 确认 20 个场景的构件/节点类型均唯一（禁止同一模板改名）
            Assert.Equal(20, scenarios.Select(s => s.ExpectedType).Distinct(StringComparer.OrdinalIgnoreCase).Count());

            DslCapabilityIndexDto index = DslCapabilityCatalogExporter.BuildCapabilityIndex();
            var catalogTypes = new HashSet<string>(
                index.Entries.Select(e => $"{e.Kind}:{e.EnumName}"),
                StringComparer.OrdinalIgnoreCase);

            int executableCount = 0;
            var failures = new List<string>();

            foreach (BenchmarkScenario sc in scenarios)
            {
                // 1. 能力清单中类型必须存在
                Assert.Contains($"{sc.ExpectedKind}:{sc.ExpectedType}", catalogTypes);

                // 2. 解析成功
                DslParseResult parsed = DslDocumentParser.Parse(sc.DslJson);
                Assert.True(parsed.IsSuccess, $"{sc.Id}({sc.Name}) 解析失败: {string.Join("; ", parsed.Diagnostics.Select(d => d.Message))}");

                // 3. 一次或 ≤2 轮自修复后编译与门禁评估
                DslRepairLoopResult loop = DslAutoRepairAdvisor.RepairLoop(sc.DslJson, maxRounds: 2);
                Assert.NotNull(loop.FinalPlan);
                Assert.Equal(sc.ExpectedOpCount, loop.FinalPlan.Operations.Count);

                if (loop.Converged && loop.FinalReport.CanExecute)
                {
                    executableCount++;
                }
                else
                {
                    string reason = string.Join("; ",
                        loop.FinalReport.Diagnostics.Select(d => $"{d.Code}:{d.Message}")
                        .Concat(loop.FinalReport.NodeResults.SelectMany(n => n.Findings)
                            .Where(f => f.Severity == Domain.Connection.CheckSeverity.Fail)
                            .Select(f => $"{f.FindingId}:{f.Title}")));
                    failures.Add($"{sc.Id}({sc.Name}): {reason}");
                }
            }

            double passRate = executableCount / (double)scenarios.Count;
            Assert.True(
                executableCount >= 19 && passRate >= 0.95,
                $"20 场景 AI 基准集通过率不足 95%（当前 {executableCount}/20 = {passRate:P1}），失败项：{string.Join(" | ", failures)}");
        }
    }
}
