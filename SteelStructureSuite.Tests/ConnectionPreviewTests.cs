using System;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ConnectionPreviewTests
    {
        private static readonly ConnectionType[] ColumnBaseTypes =
        {
            ConnectionType.ColumnBasePlate,
            ConnectionType.ColumnBasePinned,
            ConnectionType.ColumnBaseShearKey,
            ConnectionType.ColumnBaseEmbedded,
            ConnectionType.ColumnBaseEncased,
            ConnectionType.ColumnBaseSocket,
            ConnectionType.EmbeddedAnchorPlate
        };

        private static readonly ConnectionType[] BeamColumnEndPlateTypes =
        {
            ConnectionType.BeamColumnEndPlateMoment,
            ConnectionType.BeamColumnFlushEndPlate,
            ConnectionType.CantileverCorbelBracket
        };

        private static readonly ConnectionType[] BraceGussetTypes =
        {
            ConnectionType.BraceGussetPlate,
            ConnectionType.BracePinConnection,
            ConnectionType.BraceBrbConnection
        };

        [Fact]
        public void All32ConnectionTypes_BuildScene_ReturnsNonEmptySegmentsAndPolygons()
        {
            ConnectionType[] allTypes = (ConnectionType[])Enum.GetValues(typeof(ConnectionType));
            Assert.Equal(51, allTypes.Length);

            foreach (ConnectionType type in allTypes)
            {
                var input = new ConnectionDesignInput { ConnectionType = type };
                ConnectionSchematicScene scene = ConnectionSchematicGeometry.BuildScene(type, input);

                Assert.NotNull(scene);
                Assert.Equal(type, scene.Type);
                Assert.True(scene.Segments.Count > 0, $"节点 {type} 未生成任何三维线段");
                Assert.True(scene.Polygons.Count > 0, $"节点 {type} 未生成任何三维多边形");
                Assert.False(string.IsNullOrWhiteSpace(scene.SummaryText), $"节点 {type} 缺少构造简注");
            }
        }

        [Fact]
        public void All7ColumnBaseTypes_HaveHorizontalBasePlateAndVerticalAnchorOrColumn()
        {
            foreach (ConnectionType type in ColumnBaseTypes)
            {
                var input = new ConnectionDesignInput { ConnectionType = type };
                ConnectionSchematicScene scene = ConnectionSchematicGeometry.BuildScene(type, input);

                Assert.True(
                    scene.Polygons.Any(p => p.Role == SchematicRole.Plate && p.IsHorizontal),
                    $"柱脚节点 {type} 必须包含水平底板（NormalZ 近似 ±1）");

                Assert.True(
                    scene.Segments.Any(s => s.Role == SchematicRole.Bolt && s.IsVertical),
                    $"柱脚节点 {type} 必须包含竖直锚栓线段");

                Assert.True(
                    scene.Segments.Any(s => s.Role == SchematicRole.MainMember && s.IsVertical),
                    $"柱脚节点 {type} 必须包含竖直钢柱/立柱线段");
            }
        }

        [Fact]
        public void BeamColumnEndPlateTypes_HaveVerticalEndPlateAndHorizontalBolts()
        {
            foreach (ConnectionType type in BeamColumnEndPlateTypes)
            {
                var input = new ConnectionDesignInput { ConnectionType = type };
                ConnectionSchematicScene scene = ConnectionSchematicGeometry.BuildScene(type, input);

                Assert.True(
                    scene.Polygons.Any(p => p.Role == SchematicRole.Plate && p.IsVertical),
                    $"梁柱端板节点 {type} 必须包含竖直端板");

                Assert.True(
                    scene.Segments.Any(s => s.Role == SchematicRole.Bolt && s.IsHorizontal),
                    $"梁柱端板节点 {type} 必须包含水平高强螺栓线段");
            }
        }

        [Fact]
        public void BraceGussetTypes_HaveInclinedBraceSegmentsAndPlatePolygons()
        {
            foreach (ConnectionType type in BraceGussetTypes)
            {
                var input = new ConnectionDesignInput
                {
                    ConnectionType = type,
                    IntersectionAngleDeg = 45.0
                };
                ConnectionSchematicScene scene = ConnectionSchematicGeometry.BuildScene(type, input);

                Assert.True(
                    scene.Segments.Any(s => s.Role == SchematicRole.SecondaryMember && s.IsInclined),
                    $"支撑节点 {type} 必须包含斜向支撑杆件线段");

                Assert.True(
                    scene.Polygons.Any(p => p.Role == SchematicRole.Plate && p.IsVertical),
                    $"支撑节点 {type} 必须包含竖直共面节点板/耳板多边形");
            }
        }

        [Fact]
        public void All32ConnectionTypes_UsageGuidance_IsCompleteAndColumnBaseForbidsHorizontalBeam()
        {
            ConnectionType[] allTypes = (ConnectionType[])Enum.GetValues(typeof(ConnectionType));
            Assert.Equal(51, allTypes.Length);

            foreach (ConnectionType type in allTypes)
            {
                ConnectionUsageGuidance guidance = ConnectionSchematicGeometry.GetUsageGuidance(type);
                Assert.NotNull(guidance);
                Assert.Equal(type, guidance.Type);
                Assert.False(string.IsNullOrWhiteSpace(guidance.ApplicableMembers), $"{type} 缺少适用主/次构件说明");
                Assert.False(string.IsNullOrWhiteSpace(guidance.OrientationRule), $"{type} 缺少方向要求说明");
                Assert.False(string.IsNullOrWhiteSpace(guidance.CodeBasis), $"{type} 缺少规范依据说明");
                Assert.False(string.IsNullOrWhiteSpace(guidance.ForbiddenUsage), $"{type} 缺少禁止用法说明");
            }

            foreach (ConnectionType baseType in ColumnBaseTypes)
            {
                ConnectionUsageGuidance guidance = ConnectionSchematicGeometry.GetUsageGuidance(baseType);
                Assert.Contains("水平梁", guidance.ForbiddenUsage);
            }
        }
    }
}
