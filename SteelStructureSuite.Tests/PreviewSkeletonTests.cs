using System;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Services.Modeling;
using Xunit;

namespace SteelStructureSuite.Tests
{
    /// <summary>
    /// 统一三维预览骨架（StructureSkeletonBuilder）覆盖率与几何有效性单元测试。
    /// 零 AutoCAD 依赖，直接在 net8.0 下运行。
    /// </summary>
    public class PreviewSkeletonTests
    {
        [Fact]
        public void AllStructureTypes_BuildStructureSkeleton_ProducesValidNonEmptyMembers()
        {
            Array allTypes = Enum.GetValues(typeof(ParametricStructureType));
            Assert.Equal(137, allTypes.Length);

            foreach (ParametricStructureType type in allTypes)
            {
                SkeletonInput input = SkeletonInput.CreateDefaultFor(type);
                Assert.NotNull(input);
                Assert.Equal(type, input.StructureType);

                StructureSkeleton skeleton = StructureSkeletonBuilder.BuildStructureSkeleton(input);
                Assert.NotNull(skeleton);
                Assert.Equal(type, skeleton.StructureType);
                Assert.NotNull(skeleton.Members);
                Assert.True(skeleton.Members.Count > 0, $"{type}: expected Members.Count > 0");

                for (int i = 0; i < skeleton.Members.Count; i++)
                {
                    SkeletonMember m = skeleton.Members[i];
                    Assert.NotNull(m);
                    Assert.True(m.Start.IsFinite(), $"{type} member[{i}] Start contains NaN/Infinity");
                    Assert.True(m.End.IsFinite(), $"{type} member[{i}] End contains NaN/Infinity");
                    Assert.True(m.SectionHeightMm > 0.0 && !double.IsNaN(m.SectionHeightMm) && !double.IsInfinity(m.SectionHeightMm),
                        $"{type} member[{i}] invalid SectionHeightMm={m.SectionHeightMm}");
                    Assert.True(m.SectionWidthMm > 0.0 && !double.IsNaN(m.SectionWidthMm) && !double.IsInfinity(m.SectionWidthMm),
                        $"{type} member[{i}] invalid SectionWidthMm={m.SectionWidthMm}");
                }

                SkeletonPoint3 min, max;
                bool hasBounds = skeleton.GetBounds(out min, out max);
                Assert.True(hasBounds, $"{type}: expected valid bounds");
                Assert.True(min.IsFinite() && max.IsFinite(), $"{type}: bounds contain NaN/Infinity");

                double dx = max.X - min.X;
                double dy = max.Y - min.Y;
                double dz = max.Z - min.Z;
                Assert.True(dx > 0.0 || dy > 0.0 || dz > 0.0, $"{type}: degenerate zero-size bounds");
            }
        }

        [Theory]
        [InlineData(ParametricStructureType.PortalFrame, true, false, true)]
        [InlineData(ParametricStructureType.SpacePlatform, true, true, true)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeSingleCell, true, true, true)]
        [InlineData(ParametricStructureType.SteelBoxGirderBridgeStreamlined, true, true, true)]
        [InlineData(ParametricStructureType.SteelTrussGirderBridge, true, true, true)]
        [InlineData(ParametricStructureType.HeatExchangerRackFrame, true, true, true)]
        [InlineData(ParametricStructureType.FlareStackGuyedTower, true, true, true)]
        public void KeyStructures_GetBounds_HasReasonablePositiveDimensions(
            ParametricStructureType type,
            bool expectPositiveX,
            bool expectPositiveY,
            bool expectPositiveZ)
        {
            SkeletonInput input = SkeletonInput.CreateDefaultFor(type);
            StructureSkeleton skeleton = StructureSkeletonBuilder.BuildStructureSkeleton(input);

            SkeletonPoint3 min, max;
            Assert.True(skeleton.GetBounds(out min, out max));

            double dx = max.X - min.X;
            double dy = max.Y - min.Y;
            double dz = max.Z - min.Z;

            if (expectPositiveX)
            {
                Assert.True(dx >= input.Span * 0.5 && dx <= input.Span * 3.5,
                    $"{type}: dx={dx} out of reasonable range for Span={input.Span}");
            }
            if (expectPositiveY)
            {
                Assert.True(dy >= input.Length * 0.4 && dy <= input.Length * 3.5,
                    $"{type}: dy={dy} out of reasonable range for Length={input.Length}");
            }
            if (expectPositiveZ)
            {
                Assert.True(dz >= input.Height * 0.5 && dz <= input.Height * 2.5,
                    $"{type}: dz={dz} out of reasonable range for Height={input.Height}");
            }
        }

        [Fact]
        public void SchematicMigrationAllowlist_CoversBridgesAndCoreFamilies_AndKeepsFallback()
        {
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelBoxGirderBridge));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelBoxGirderBridgeSingleCell));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelBoxGirderBridgeMultiCell));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelBoxGirderBridgeStreamlined));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelTiedArchBridge));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelTrussGirderBridge));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.PortalFrame));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SpacePlatform));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.HeatExchangerRackFrame));
            Assert.True(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.FlareStackGuyedTower));

            // 细部手绘构件保留原 fallback 路径
            Assert.False(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.SteelPlate));
            Assert.False(StructureSkeletonBuilder.IsSkeletonMigratedInSchematic(ParametricStructureType.LinearSteelMember));
        }

        [Fact]
        public void SkeletonPoint3_BasicOperationsAndFrame_AreValid()
        {
            var a = new SkeletonPoint3(3.0, 4.0, 0.0);
            var b = new SkeletonPoint3(0.0, 0.0, 5.0);
            Assert.Equal(5.0, a.Length, 6);
            Assert.Equal(1.0, a.Normalized().Length, 6);

            SkeletonPoint3 cross = SkeletonPoint3.Cross(SkeletonPoint3.UnitX, SkeletonPoint3.UnitY);
            Assert.Equal(0.0, cross.X, 6);
            Assert.Equal(0.0, cross.Y, 6);
            Assert.Equal(1.0, cross.Z, 6);

            SkeletonPoint3 hDir, wDir;
            SkeletonPoint3.ComputeMemberFrame(SkeletonPoint3.Zero, b, SkeletonPoint3.UnitZ, out hDir, out wDir);
            Assert.True(hDir.IsFinite() && wDir.IsFinite());
            Assert.Equal(1.0, hDir.Length, 6);
            Assert.Equal(1.0, wDir.Length, 6);
            Assert.Equal(0.0, SkeletonPoint3.Dot(hDir, wDir), 6);
        }
    }
}
