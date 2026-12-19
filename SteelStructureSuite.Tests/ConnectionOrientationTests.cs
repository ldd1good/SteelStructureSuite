using System;
using System.Collections.Generic;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Services.Drawing;
using Xunit;

namespace SteelStructureSuite.Tests
{
    public class ConnectionOrientationTests
    {
        private const double Tol = 1e-6;

        [Fact]
        public void GetAll32AuditSpecs_CoversEveryConnectionTypeUniquely()
        {
            ConnectionType[] allTypes = (ConnectionType[])Enum.GetValues(typeof(ConnectionType));
            IReadOnlyList<ConnectionAuditSpec> specs = ConnectionFrameMath.GetAll32AuditSpecs();

            Assert.Equal(51, allTypes.Length);
            Assert.Equal(51, specs.Count);

            var seen = new HashSet<ConnectionType>();
            foreach (ConnectionAuditSpec spec in specs)
            {
                Assert.True(seen.Add(spec.Type), "重复的审计类型: " + spec.Type);
                Assert.False(string.IsNullOrWhiteSpace(spec.Category));
                Assert.False(string.IsNullOrWhiteSpace(spec.MainDirDesc));
                Assert.False(string.IsNullOrWhiteSpace(spec.SecDirDesc));
                Assert.False(string.IsNullOrWhiteSpace(spec.PlateNormalDesc));
                Assert.False(string.IsNullOrWhiteSpace(spec.BoltAxisDesc));
                Assert.False(string.IsNullOrWhiteSpace(spec.Status));
                Assert.False(string.IsNullOrWhiteSpace(spec.FixNote));
            }

            foreach (ConnectionType type in allTypes)
            {
                Assert.Contains(type, seen);
            }
        }

        [Fact]
        public void ResolveFrame_All32Types_ReturnStrictRightHandedOrthonormalFrame()
        {
            ConnectionType[] allTypes = (ConnectionType[])Enum.GetValues(typeof(ConnectionType));
            var testInputs = new[]
            {
                new { Main = ConnectionVec3.UnitZ, Sec = ConnectionVec3.UnitX },
                new { Main = ConnectionVec3.UnitX, Sec = ConnectionVec3.UnitY },
                new { Main = new ConnectionVec3(0.3, -0.4, 0.866), Sec = new ConnectionVec3(0.6, 0.8, 0.1) },
                new { Main = new ConnectionVec3(0.0, 0.0, 0.93), Sec = new ConnectionVec3(0.0, 0.0, 0.93) },
                new { Main = ConnectionVec3.Zero, Sec = ConnectionVec3.Zero }
            };

            foreach (ConnectionType type in allTypes)
            {
                foreach (var inp in testInputs)
                {
                    ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(type, inp.Main, inp.Sec);
                    AssertRightHandedOrthonormal(frame, type.ToString());
                }
            }
        }

        [Theory]
        [InlineData(ConnectionType.ColumnBasePlate)]
        [InlineData(ConnectionType.ColumnBasePinned)]
        [InlineData(ConnectionType.ColumnBaseEncased)]
        [InlineData(ConnectionType.ColumnBaseSocket)]
        [InlineData(ConnectionType.ColumnBaseShearKey)]
        [InlineData(ConnectionType.ColumnBaseEmbedded)]
        [InlineData(ConnectionType.EmbeddedAnchorPlate)]
        public void ResolveFrame_All7ColumnBaseTypes_LockVerticalUpHorizontalPlateAndDownwardAnchor(ConnectionType type)
        {
            // 即便传入倾斜、水平或倒置的错误 mainAxis，7 类柱脚也必须强制修正为 +Z 向上、底板法向 +Z、锚栓轴向 -Z
            var tiltedMainAxes = new[]
            {
                new ConnectionVec3(0.35, -0.25, 0.90),
                new ConnectionVec3(1.0, 0.0, 0.0),
                new ConnectionVec3(0.0, 0.0, -1.0),
                new ConnectionVec3(0.0, 0.0, 0.95)
            };
            var secInput = new ConnectionVec3(0.6, 0.8, 0.25);

            foreach (ConnectionVec3 badMain in tiltedMainAxes)
            {
                ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(type, badMain, secInput);
                AssertRightHandedOrthonormal(frame, type.ToString());

                AssertVecEqual(ConnectionVec3.UnitZ, frame.MainDir);
                AssertVecEqual(ConnectionVec3.UnitZ, frame.PlateNormal);
                AssertVecEqual(-ConnectionVec3.UnitZ, frame.BoltAxis);
                Assert.True(Math.Abs(frame.SecDir.Z) < Tol, "柱脚 SecDir 必须水平");
                Assert.True(Math.Abs(frame.OutDir.Z) < Tol, "柱脚 OutDir 必须水平");
                AssertVecEqual(new ConnectionVec3(0.6, 0.8, 0.0), frame.SecDir);
            }
        }

        [Theory]
        [InlineData(ConnectionType.BeamColumnEndPlateMoment)]
        [InlineData(ConnectionType.BeamColumnFlushEndPlate)]
        public void ResolveFrame_BeamColumnEndPlateTypes_VerticalPlateNormalAlongBeamAndHorizontalBolts(ConnectionType type)
        {
            var beamDir = new ConnectionVec3(0.8, 0.6, 0.1);
            ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(type, ConnectionVec3.UnitZ, beamDir);

            AssertRightHandedOrthonormal(frame, type.ToString());
            AssertVecEqual(ConnectionVec3.UnitZ, frame.MainDir);
            AssertVecEqual(new ConnectionVec3(0.8, 0.6, 0.0), frame.SecDir);
            AssertVecEqual(frame.SecDir, frame.PlateNormal);
            AssertVecEqual(frame.SecDir, frame.BoltAxis);
            Assert.True(Math.Abs(frame.PlateNormal.Z) < Tol, "梁柱端板必须竖直（法向水平）");
            Assert.True(Math.Abs(frame.BoltAxis.Z) < Tol, "梁柱端板螺栓必须水平");
        }

        [Theory]
        [InlineData(ConnectionType.BeamColumnWeldedBoltedMoment)]
        [InlineData(ConnectionType.BeamColumnDoubleAngleShear)]
        [InlineData(ConnectionType.BeamColumnRbsDogbone)]
        public void ResolveFrame_BeamColumnWebShearTypes_VerticalWebPlateAndHorizontalBolts(ConnectionType type)
        {
            ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(type, ConnectionVec3.UnitZ, ConnectionVec3.UnitY);

            AssertRightHandedOrthonormal(frame, type.ToString());
            AssertVecEqual(ConnectionVec3.UnitZ, frame.MainDir);
            AssertVecEqual(ConnectionVec3.UnitY, frame.SecDir);
            AssertVecEqual(frame.OutDir, frame.PlateNormal);
            AssertVecEqual(frame.OutDir, frame.BoltAxis);
            Assert.True(Math.Abs(frame.PlateNormal.Z) < Tol);
            Assert.True(Math.Abs(frame.BoltAxis.Z) < Tol);
        }

        [Fact]
        public void ResolveFrame_BeamColumnFlangePlateAndCorbel_HaveExpectedPlateAndBoltAxes()
        {
            ConnectionFrameResult fp = ConnectionFrameMath.ResolveFrame(
                ConnectionType.BeamColumnFlangePlateMoment, ConnectionVec3.UnitZ, ConnectionVec3.UnitX);
            AssertRightHandedOrthonormal(fp, nameof(ConnectionType.BeamColumnFlangePlateMoment));
            AssertVecEqual(ConnectionVec3.UnitZ, fp.PlateNormal);
            AssertVecEqual(ConnectionVec3.UnitZ, fp.BoltAxis);

            ConnectionFrameResult corbel = ConnectionFrameMath.ResolveFrame(
                ConnectionType.CantileverCorbelBracket, ConnectionVec3.UnitZ, ConnectionVec3.UnitX);
            AssertRightHandedOrthonormal(corbel, nameof(ConnectionType.CantileverCorbelBracket));
            AssertVecEqual(corbel.OutDir, corbel.PlateNormal);
            AssertVecEqual(ConnectionVec3.UnitZ, corbel.BoltAxis);
        }

        [Fact]
        public void ResolveFrame_BeamToBeamShearPlate_VerticalShearPlateHorizontalBoltsAndSideTracking()
        {
            // 次梁位于 +Y 侧
            ConnectionFrameResult pos = ConnectionFrameMath.ResolveFrame(
                ConnectionType.BeamToBeamShearPlate, ConnectionVec3.UnitX, ConnectionVec3.UnitY);
            AssertRightHandedOrthonormal(pos, "BeamToBeam+Y");
            AssertVecEqual(ConnectionVec3.UnitZ, pos.OutDir);
            AssertVecEqual(ConnectionVec3.UnitX, pos.MainDir);
            AssertVecEqual(ConnectionVec3.UnitY, pos.SecDir);
            AssertVecEqual(pos.MainDir, pos.PlateNormal);
            AssertVecEqual(pos.MainDir, pos.BoltAxis);
            Assert.True(Math.Abs(pos.PlateNormal.Z) < Tol);
            Assert.True(Math.Abs(pos.BoltAxis.Z) < Tol);

            // 次梁位于 -Y 侧：保持 OutDir=+Z 与右手系，SecDir 指向 -Y 侧
            ConnectionFrameResult neg = ConnectionFrameMath.ResolveFrame(
                ConnectionType.BeamToBeamShearPlate, ConnectionVec3.UnitX, -ConnectionVec3.UnitY);
            AssertRightHandedOrthonormal(neg, "BeamToBeam-Y");
            AssertVecEqual(ConnectionVec3.UnitZ, neg.OutDir);
            AssertVecEqual(-ConnectionVec3.UnitY, neg.SecDir);
            Assert.True(Math.Abs(neg.PlateNormal.Z) < Tol);
            Assert.True(Math.Abs(neg.BoltAxis.Z) < Tol);
        }

        [Theory]
        [InlineData(ConnectionType.BeamSpliceBolted)]
        [InlineData(ConnectionType.BeamSpliceEndPlate)]
        [InlineData(ConnectionType.BeamCantileverSplice)]
        [InlineData(ConnectionType.PortalFrameRidgeEndPlate)]
        [InlineData(ConnectionType.PurlinCzLapConnection)]
        [InlineData(ConnectionType.PurlinKneeBraceConnection)]
        [InlineData(ConnectionType.CraneBrakePlateConnection)]
        [InlineData(ConnectionType.CraneRailClampStop)]
        [InlineData(ConnectionType.WebStiffenerRibDetail)]
        public void ResolveFrame_AllBeamLevelTypes_ExplicitUpwardOutDirWithExpectedPlateNormals(ConnectionType type)
        {
            ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(
                type, new ConnectionVec3(0.6, 0.8, 0.05), new ConnectionVec3(-0.8, 0.6, 0.0));
            AssertRightHandedOrthonormal(frame, type.ToString());
            AssertVecEqual(ConnectionVec3.UnitZ, frame.OutDir);
            AssertVecEqual(new ConnectionVec3(0.6, 0.8, 0.0), frame.MainDir);

            if (type == ConnectionType.CraneBrakePlateConnection
                || type == ConnectionType.CraneRailClampStop
                || type == ConnectionType.BeamCantileverSplice)
            {
                AssertVecEqual(ConnectionVec3.UnitZ, frame.PlateNormal);
                AssertVecEqual(ConnectionVec3.UnitZ, frame.BoltAxis);
            }
            else if (type == ConnectionType.BeamSpliceBolted)
            {
                AssertVecEqual(frame.SecDir, frame.PlateNormal);
                AssertVecEqual(frame.SecDir, frame.BoltAxis);
            }
            else
            {
                AssertVecEqual(frame.MainDir, frame.PlateNormal);
                AssertVecEqual(frame.MainDir, frame.BoltAxis);
            }
        }

        [Theory]
        [InlineData(ConnectionType.BraceGussetPlate)]
        [InlineData(ConnectionType.BracePinConnection)]
        [InlineData(ConnectionType.BraceBrbConnection)]
        public void ResolveFrame_All3BraceTypes_GussetNormalPerpendicularToMainSecondaryPlane(ConnectionType type)
        {
            var main = ConnectionVec3.UnitZ;
            var brace = new ConnectionVec3(0.6, 0.8, 0.75);
            ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(type, main, brace);

            AssertRightHandedOrthonormal(frame, type.ToString());
            AssertVecEqual(frame.OutDir, frame.PlateNormal);
            AssertVecEqual(frame.OutDir, frame.BoltAxis);
            Assert.True(Math.Abs(frame.PlateNormal.Dot(main.Normalized())) < Tol, "节点板法向必须垂直于主构件轴");
            Assert.True(Math.Abs(frame.PlateNormal.Dot(brace.Normalized())) < Tol, "节点板法向必须垂直于斜撑轴线（共面）");
        }

        [Fact]
        public void ResolveFrame_ColumnSpliceBolted_VerticalColumnAndHorizontalSpliceBolts()
        {
            ConnectionFrameResult frame = ConnectionFrameMath.ResolveFrame(
                ConnectionType.ColumnSpliceBolted,
                new ConnectionVec3(0.05, 0.0, 1.0),
                new ConnectionVec3(0.0, 1.0, 0.0));

            AssertRightHandedOrthonormal(frame, nameof(ConnectionType.ColumnSpliceBolted));
            AssertVecEqual(ConnectionVec3.UnitZ, frame.MainDir);
            AssertVecEqual(ConnectionVec3.UnitY, frame.SecDir);
            AssertVecEqual(frame.SecDir, frame.PlateNormal);
            AssertVecEqual(frame.SecDir, frame.BoltAxis);
            Assert.True(Math.Abs(frame.PlateNormal.Z) < Tol);
            Assert.True(Math.Abs(frame.BoltAxis.Z) < Tol);
        }

        [Fact]
        public void ResolveFrame_PipeFlangeAndTubularTypes_PreservePipeAxisAndBranchPlane()
        {
            var inclinedPipe = new ConnectionVec3(1.0, 1.0, 1.0).Normalized();
            var refDir = new ConnectionVec3(0.0, 0.0, 1.0);

            ConnectionFrameResult flange = ConnectionFrameMath.ResolveFrame(
                ConnectionType.PipeFlangeBolted, inclinedPipe, refDir);
            AssertRightHandedOrthonormal(flange, nameof(ConnectionType.PipeFlangeBolted));
            AssertVecEqual(inclinedPipe, flange.MainDir);
            AssertVecEqual(inclinedPipe, flange.PlateNormal);
            AssertVecEqual(inclinedPipe, flange.BoltAxis);

            foreach (ConnectionType tubularType in new[]
            {
                ConnectionType.TubularKTJointWelded,
                ConnectionType.TubularYXJointWelded,
                ConnectionType.SpaceGridSphereNode
            })
            {
                ConnectionFrameResult res = ConnectionFrameMath.ResolveFrame(tubularType, inclinedPipe, refDir);
                AssertRightHandedOrthonormal(res, tubularType.ToString());
                AssertVecEqual(inclinedPipe, res.MainDir);
            }
        }

        [Fact]
        public void DrawingBuilders_All32Types_SyncOrientationSummaryFromConnectionFrameMath()
        {
            ConnectionType[] allTypes = (ConnectionType[])Enum.GetValues(typeof(ConnectionType));
            foreach (ConnectionType type in allTypes)
            {
                var input = new ConnectionDesignInput
                {
                    ConnectionType = type,
                    ConnectionId = "JD-" + ((int)type + 1).ToString("00")
                };

                ConnectionDrawingSheet sheet = ConnectionDetailDrawingBuilder.BuildSheet(input, null, null);
                Assert.False(string.IsNullOrWhiteSpace(sheet.OrientationSummary), "详图缺少方向基准摘要: " + type);
                Assert.Contains("方向基准", sheet.OrientationSummary);
                Assert.True(sheet.Notes.Any(n => n.Contains("方向基准")), "技术说明缺少方向基准条目: " + type);
            }
        }

        private static void AssertRightHandedOrthonormal(ConnectionFrameResult frame, string label)
        {
            Assert.NotNull(frame);
            Assert.InRange(Math.Abs(frame.MainDir.Length - 1.0), 0.0, Tol);
            Assert.InRange(Math.Abs(frame.SecDir.Length - 1.0), 0.0, Tol);
            Assert.InRange(Math.Abs(frame.OutDir.Length - 1.0), 0.0, Tol);
            Assert.InRange(Math.Abs(frame.PlateNormal.Length - 1.0), 0.0, Tol);
            Assert.InRange(Math.Abs(frame.BoltAxis.Length - 1.0), 0.0, Tol);

            Assert.True(Math.Abs(frame.MainDir.Dot(frame.SecDir)) < Tol, label + ": Main·Sec != 0");
            Assert.True(Math.Abs(frame.MainDir.Dot(frame.OutDir)) < Tol, label + ": Main·Out != 0");
            Assert.True(Math.Abs(frame.SecDir.Dot(frame.OutDir)) < Tol, label + ": Sec·Out != 0");

            ConnectionVec3 cross = frame.MainDir.Cross(frame.SecDir);
            AssertVecEqual(frame.OutDir, cross);
        }

        private static void AssertVecEqual(ConnectionVec3 expected, ConnectionVec3 actual)
        {
            Assert.True(
                Math.Abs(expected.X - actual.X) < Tol
                && Math.Abs(expected.Y - actual.Y) < Tol
                && Math.Abs(expected.Z - actual.Z) < Tol,
                string.Format("向量不匹配: 期望 {0}，实际 {1}", expected, actual));
        }
    }
}
