using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>
    /// 钢结构扩展 6 类深化节点力学与零件计算引擎
    /// 覆盖：梁柱双角钢铰接、钢柱高强螺栓拼接、门刚屋脊双坡端板、悬臂牛腿、圆管/方管相贯 K/T/Y 管节点、埋入式钢柱脚。
    /// 严格依据 GB 50017-2017（第 11/12/13 章）、GB 51022-2015（第 10.2 节）、JGJ 82-2011、JGJ 99-2015、GB 50661-2011、16G519。
    /// 纯 C# 实现，不依赖 AutoCAD/WPF 程序集，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ExtendedConnectionCalculationService
    {
        private const double SteelDensityKgPerMm3 = SteelMaterialTable.SteelDensityKgPerM3 * 1e-9; // 7.85e-6 kg/mm³
        private const double BetaFTransverse = 1.22; // GB 50017-2017 第 11.2.2 条正面角焊缝强度增大系数 βf

        /// <summary>
        /// 判断当前扩展计算引擎是否支持指定节点类型。
        /// </summary>
        public static bool CanHandle(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                case ConnectionType.ColumnSpliceBolted:
                case ConnectionType.PortalFrameRidgeEndPlate:
                case ConnectionType.CantileverCorbelBracket:
                case ConnectionType.TubularKTJointWelded:
                case ConnectionType.ColumnBaseEmbedded:
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamColumnRbsDogbone:
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                case ConnectionType.ColumnBaseShearKey:
                case ConnectionType.BeamSpliceEndPlate:
                case ConnectionType.BeamCantileverSplice:
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                case ConnectionType.TubularYXJointWelded:
                case ConnectionType.SpaceGridSphereNode:
                case ConnectionType.PipeFlangeBolted:
                case ConnectionType.WebStiffenerRibDetail:
                case ConnectionType.EmbeddedAnchorPlate:
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.BeamWebOpeningReinforced:
                case ConnectionType.CfstColumnRingPlate:
                case ConnectionType.ColumnSectionTransitionSplice:
                case ConnectionType.RhsDirectWeldedJoint:
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                case ConnectionType.BeamToBeamCopeSupport:
                case ConnectionType.EccentricBraceLinkStiffener:
                case ConnectionType.SteelBearingPlateSupport:
                case ConnectionType.PurlinGirtBracketPlate:
                case ConnectionType.CastSteelMultiLegJoint:
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.TubularKKJointWelded:
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                case ConnectionType.XBraceCrossingGussetNode:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 执行扩展 6 类节点的分步规范力学计算、零件几何轮廓与螺栓材料清单汇总。
        /// </summary>
        public static ConnectionCalculationResult Calculate(ConnectionDesignInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            if (!CanHandle(input.ConnectionType))
                throw new NotSupportedException("扩展计算引擎不支持的节点类型: " + input.ConnectionType);

            var result = new ConnectionCalculationResult
            {
                Input = input,
                CalculatedAtUtc = DateTime.UtcNow
            };

            double gamma0 = input.ImportanceFactorGamma0 > 0.0 ? input.ImportanceFactorGamma0 : 1.0;
            double gammaRE = input.SeismicFactorGammaRE > 0.0 ? input.SeismicFactorGammaRE : 1.0;

            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    CalculateBeamColumnDoubleAngleShear(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    CalculateColumnSpliceBolted(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    CalculatePortalFrameRidgeEndPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    CalculateCantileverCorbelBracket(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.TubularKTJointWelded:
                    CalculateTubularKTJointWelded(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    CalculateColumnBaseEmbedded(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnFlushEndPlate:
                    CalculateBeamColumnFlushEndPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnFlangePlateMoment:
                    CalculateBeamColumnFlangePlateMoment(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnRbsDogbone:
                    CalculateBeamColumnRbsDogbone(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBasePinned:
                    CalculateColumnBasePinned(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBaseEncased:
                    CalculateColumnBaseEncased(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBaseSocket:
                    CalculateColumnBaseSocket(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnBaseShearKey:
                    CalculateColumnBaseShearKey(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamSpliceEndPlate:
                    CalculateBeamSpliceEndPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamCantileverSplice:
                    CalculateBeamCantileverSplice(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BracePinConnection:
                    CalculateBracePinConnection(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BraceBrbConnection:
                    CalculateBraceBrbConnection(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PurlinCzLapConnection:
                    CalculatePurlinCzLapConnection(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PurlinKneeBraceConnection:
                    CalculatePurlinKneeBraceConnection(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CraneBrakePlateConnection:
                    CalculateCraneBrakePlateConnection(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CraneRailClampStop:
                    CalculateCraneRailClampStop(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.TubularYXJointWelded:
                    CalculateTubularYXJointWelded(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.SpaceGridSphereNode:
                    CalculateSpaceGridSphereNode(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PipeFlangeBolted:
                    CalculatePipeFlangeBolted(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.WebStiffenerRibDetail:
                    CalculateWebStiffenerRibDetail(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.EmbeddedAnchorPlate:
                    CalculateEmbeddedAnchorPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BoxColumnThroughDiaphragm:
                    CalculateBoxColumnThroughDiaphragm(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                    CalculateBoxColumnInternalDiaphragmESW(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnWeakAxisMoment:
                    CalculateBeamColumnWeakAxisMoment(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamColumnHaunchedMoment:
                    CalculateBeamColumnHaunchedMoment(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamWebOpeningReinforced:
                    CalculateBeamWebOpeningReinforced(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CfstColumnRingPlate:
                    CalculateCfstColumnRingPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ColumnSectionTransitionSplice:
                    CalculateColumnSectionTransitionSplice(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.RhsDirectWeldedJoint:
                    CalculateRhsDirectWeldedJoint(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.SpaceGridWeldedHollowSphere:
                    CalculateSpaceGridWeldedHollowSphere(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.SpaceGridBoltedSphere:
                    CalculateSpaceGridBoltedSphere(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.BeamToBeamCopeSupport:
                    CalculateBeamToBeamCopeSupport(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.EccentricBraceLinkStiffener:
                    CalculateEccentricBraceLinkStiffener(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.SteelBearingPlateSupport:
                    CalculateSteelBearingPlateSupport(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.PurlinGirtBracketPlate:
                    CalculatePurlinGirtBracketPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.CastSteelMultiLegJoint:
                    CalculateCastSteelMultiLegJoint(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.ViscousDamperDoubleEarPlate:
                    CalculateViscousDamperDoubleEarPlate(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.TubularKKJointWelded:
                    CalculateTubularKKJointWelded(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    CalculateOrthotropicDeckURibDiaphragmCutout(input, result, gamma0, gammaRE);
                    break;
                case ConnectionType.XBraceCrossingGussetNode:
                    CalculateXBraceCrossingGussetNode(input, result, gamma0, gammaRE);
                    break;
            }

            FinalizeResult(input, result, gamma0, gammaRE);
            return result;
        }

        // =========================================================================
        // 1. 梁-柱双角钢高强螺栓铰接 (BeamColumnDoubleAngleShear)
        // =========================================================================
        private static void CalculateBeamColumnDoubleAngleShear(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SectionProfile beam = EnsureSection(input.SecondarySection, 400, 200, 8, 13);

            double legMm = input.DoubleAngleLegMm > 0.0 ? input.DoubleAngleLegMm : 100.0;
            double ta = input.DoubleAngleThicknessMm > 0.0 ? input.DoubleAngleThicknessMm : 10.0;

            SteelStrengthValues angleSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, ta);
            SteelStrengthValues beamSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, beam.Tw);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(12, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(2, input.BoltRows);
            int colsWeb = Math.Max(1, input.BoltColumns);
            int webBoltCount = rows * colsWeb;
            int colBoltCount = rows * 2; // 左右双角钢外伸肢各 1 列

            double pitch = Math.Max(bolt.DiameterMm * 2.5, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 75.0);
            double gaugeWeb = Math.Max(bolt.DiameterMm * 2.5, input.BoltGaugeMm > 0.0 ? Math.Min(input.BoltGaugeMm, legMm) : 65.0);
            double endDist = Math.Max(d0 * 1.2, input.EndDistanceMm > 0.0 ? input.EndDistanceMm : 40.0);
            double edgeDist = Math.Max(d0 * 1.2, input.EdgeDistanceMm > 0.0 ? input.EdgeDistanceMm : 35.0);
            double clearance = Math.Max(10.0, input.EndClearanceMm);

            double beamClearWebH = Math.Max(120.0, beam.H - 2.0 * beam.Tf - 20.0);
            double minAngleLen = (rows - 1) * pitch + 2.0 * endDist;
            double angleLen = input.PlateHeightMm > 0.0
                ? Math.Max(minAngleLen, Math.Min(input.PlateHeightMm, beamClearWebH))
                : Math.Min(beamClearWebH, Math.Max(minAngleLen, beamClearWebH * 0.7));
            if (angleLen < minAngleLen) angleLen = minAngleLen;

            double shearAbs = Math.Abs(input.ShearKn);
            double axialKn = input.AxialKn; // 正为受拉，负为受压
            double momentAbs = Math.Abs(input.MomentKnM);

            // --- DA-01: 梁腹板侧双剪面群栓抗剪/承压验算（含偏心距 e0） ---
            // 剪力作用面位于柱翼缘外表面，梁腹板侧螺栓群形心至柱翼缘面偏心距 e0
            double webCentroidFromAngleBack = Math.Max(legMm * 0.5, clearance + edgeDist + 0.5 * (colsWeb - 1) * gaugeWeb);
            double e0 = webCentroidFromAngleBack;
            double meKnMm = shearAbs * e0; // 偏心弯矩 (kN·mm)

            // 计算梁腹板侧螺栓群极惯性矩 Σ(xi² + yi²)
            double sumR2Web = 0.0;
            double maxXWeb = 0.0;
            double maxYWeb = 0.0;
            double halfSpanX = 0.5 * (colsWeb - 1) * gaugeWeb;
            double halfSpanY = 0.5 * (rows - 1) * pitch;

            for (int r = 0; r < rows; r++)
            {
                double yi = -halfSpanY + r * pitch;
                for (int c = 0; c < colsWeb; c++)
                {
                    double xi = -halfSpanX + c * gaugeWeb;
                    sumR2Web += xi * xi + yi * yi;
                    if (Math.Abs(xi) > maxXWeb) maxXWeb = Math.Abs(xi);
                    if (Math.Abs(yi) > maxYWeb) maxYWeb = Math.Abs(yi);
                }
            }
            if (sumR2Web < 1e-6) sumR2Web = 1.0;

            // 最不利角螺栓分量：水平向（轴力 + 弯矩产生水平分力）与竖向（剪力 + 弯矩产生竖向分力）
            double vxWeb = Math.Abs(axialKn) / webBoltCount + meKnMm * maxYWeb / sumR2Web;
            double vyWeb = shearAbs / webBoltCount + meKnMm * maxXWeb / sumR2Web;
            double nvWebMax = gamma0 * Math.Sqrt(vxWeb * vxWeb + vyWeb * vyWeb);

            double sumTBearingWeb = Math.Min(beam.Tw, 2.0 * ta);
            SteelGrade bearingGradeWeb = beam.Tw <= 2.0 * ta ? input.SecondarySteelGrade : input.PlateSteelGrade;
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, bearingGradeWeb, sumTBearingWeb, 2, gammaRE);

            result.Steps.Add(CreateStep(
                "DA-01",
                "螺栓连接",
                "梁腹板侧双剪面群栓抗剪/滑移验算（含偏心距）",
                capWeb.ShearClause,
                "Nv,max = γ0·√[(|N|/nw + V·e0·ymax/Σr²)² + (V/nw + V·e0·xmax/Σr²)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "nw={0}(nf=2), e0={1:F1}mm, Me={2:F1}kN·m, Σr²={3:F0}mm², Vx={4:F2}kN, Vy={5:F2}kN → Nv,max={6:F2}kN; {7} → Nvb/γRE={8:F2}kN",
                    webBoltCount, e0, meKnMm / 1000.0, sumR2Web, vxWeb, vyWeb, nvWebMax, capWeb.ShearDetail, capWeb.ShearCapacityKn),
                nvWebMax,
                capWeb.ShearCapacityKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "双角钢夹梁腹板双剪面（Σt={0:F1}mm），考虑剪力偏心距 e0={1:F1}mm", sumTBearingWeb, e0)));

            // --- DA-02: 梁腹板侧孔壁承压极限复核 ---
            BoltStrengthValues boltStrWeb = SteelMaterialTable.GetBoltStrength(input.BoltGrade, input.BoltKind, bearingGradeWeb);
            double ncbWeb = bolt.DiameterMm * sumTBearingWeb * boltStrWeb.Fcb / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep(
                "DA-02",
                "螺栓连接",
                "梁腹板侧螺栓孔壁承压强度复核",
                "GB 50017-2017 11.4.3-2",
                "Nv,max ≤ Ncb / γRE = d·Σt·fcb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "d={0}mm, Σt=min({1:F1}, 2×{2:F1})={3:F1}mm, fcb={4:F0}MPa → Ncb/γRE={5:F2}kN",
                    bolt.DiameterMm, beam.Tw, ta, sumTBearingWeb, boltStrWeb.Fcb, ncbWeb),
                nvWebMax,
                ncbWeb,
                "kN",
                "校核梁腹板与双角钢叠加厚度的孔壁承压极限储备"));

            // --- DA-03: 柱翼缘侧螺栓群抗剪与拉剪联合作用验算 ---
            double sumTBearingCol = Math.Min(ta, col.Tf);
            SteelGrade bearingGradeCol = ta <= col.Tf ? input.PlateSteelGrade : input.MainSteelGrade;
            BoltCapacityInfo capCol = ComputeSingleBoltCapacity(input, bolt, bearingGradeCol, sumTBearingCol, 1, gammaRE);

            double nvCol = gamma0 * shearAbs / colBoltCount;

            // 柱翼缘侧螺栓受拉：来自梁轴向拉力与输入附加弯矩（中和轴取最底排螺栓中心）
            double sumHi2Col = 0.0;
            double hMaxCol = 0.0;
            for (int r = 0; r < rows; r++)
            {
                double hi = r * pitch;
                if (hi > 0.0)
                {
                    sumHi2Col += 2.0 * hi * hi;
                    if (hi > hMaxCol) hMaxCol = hi;
                }
            }
            if (sumHi2Col < 1e-6)
            {
                hMaxCol = Math.Max(1.0, pitch);
                sumHi2Col = 2.0 * hMaxCol * hMaxCol;
            }
            double ntColRaw = Math.Max(0.0, axialKn) / colBoltCount + (momentAbs * 1e3 * hMaxCol / sumHi2Col);
            double ntCol = gamma0 * ntColRaw;

            double combColRatio;
            string combColClause;
            string combColFormula;
            string combColSub;

            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                double denom = capCol.PreloadKn - 1.25 * ntCol;
                double nvReduced = denom > 1e-6
                    ? 0.9 * capCol.K1 * capCol.K2 * 1.0 * capCol.Mu * denom / gammaRE
                    : 0.0;
                double shearPart = SafeDiv(nvCol, nvReduced);
                double tensionPart = SafeDiv(ntCol, capCol.TensionCapacityKn);
                combColRatio = Math.Max(shearPart, tensionPart);
                combColClause = "GB 50017-2017 11.4.2-6";
                combColFormula = "Nv / [0.9·k1·k2·nf·μ·(P - 1.25·Nt)/γRE] ≤ 1.0 且 Nt ≤ 0.8P/γRE";
                combColSub = string.Format(CultureInfo.InvariantCulture,
                    "nc={0}(nf=1), Nv={1:F2}kN, Nt={2:F2}kN, P={3:F1}kN, Nv,red={4:F2}kN → max({5:F3}, {6:F3})={7:F3}",
                    colBoltCount, nvCol, ntCol, capCol.PreloadKn, nvReduced, shearPart, tensionPart, combColRatio);
            }
            else
            {
                double rv = SafeDiv(nvCol, capCol.ShearCapacityKn);
                double rt = SafeDiv(ntCol, capCol.TensionCapacityKn);
                combColRatio = Math.Sqrt(rv * rv + rt * rt);
                combColClause = "GB 50017-2017 11.4.3-4";
                combColFormula = "√[(Nv/Nvb)² + (Nt/Ntb)²] ≤ 1.0";
                combColSub = string.Format(CultureInfo.InvariantCulture,
                    "nc={0}(nf=1), Nv={1:F2}kN (Nvb={2:F2}kN), Nt={3:F2}kN (Ntb={4:F2}kN) → 联合比={5:F3}",
                    colBoltCount, nvCol, capCol.ShearCapacityKn, ntCol, capCol.TensionCapacityKn, combColRatio);
            }

            result.Steps.Add(CreateStep(
                "DA-03",
                "螺栓连接",
                "柱翼缘侧螺栓群抗剪与拉剪联合作用验算",
                combColClause,
                combColFormula,
                combColSub,
                combColRatio,
                1.0,
                "-",
                string.Format(CultureInfo.InvariantCulture, "柱翼缘侧双列共 {0} 套螺栓（Σt={1:F1}mm）", colBoltCount, sumTBearingCol)));

            // --- DA-04: 双角钢净截面抗剪强度验算 ---
            double anvAngle = Math.Max(1.0, 2.0 * (angleLen - rows * d0) * ta);
            double vCapAngleNet = anvAngle * angleSteel.Fv / 1000.0 / gammaRE;
            double vDemand = gamma0 * shearAbs;

            result.Steps.Add(CreateStep(
                "DA-04",
                "角钢强度",
                "双角钢净截面抗剪强度验算",
                "GB 50017-2017 6.1.2 / 11.4.2",
                "Vd = γ0·V ≤ Anv·fv / γRE = 2·(La - rows·d0)·ta·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "La={0:F1}mm, rows={1}, d0={2:F1}mm, ta={3:F1}mm → Anv={4:F0}mm², fv={5:F0}MPa → Vu={6:F2}kN",
                    angleLen, rows, d0, ta, anvAngle, angleSteel.Fv, vCapAngleNet),
                vDemand,
                vCapAngleNet,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "双角钢 2L{0:F0}×{1:F0}，长度 {2:F0}mm", legMm, ta, angleLen)));

            // --- DA-05: 双角钢块剪（撕裂）破坏验算 ---
            double lnvBlock = Math.Max(1.0, angleLen - endDist - (rows - 0.5) * d0);
            double lntBlock = Math.Max(1.0, edgeDist + (colsWeb - 1) * gaugeWeb - (colsWeb - 0.5) * d0);
            double anvBlock = 2.0 * lnvBlock * ta;
            double antBlock = 2.0 * lntBlock * ta;
            // 按 GB 50017 / 16G519 块剪承载力设计值：净受剪面抗剪 + 净受拉面抗拉，并复核极限抗拉强度折算值
            double vBlockDesign = (anvBlock * angleSteel.Fv + antBlock * angleSteel.F) / 1000.0 / gammaRE;
            double vBlockUlt = (0.6 * anvBlock * angleSteel.Fu + antBlock * angleSteel.Fu) / 1.25 / 1000.0 / gammaRE;
            double vBlockCap = Math.Min(vBlockDesign, vBlockUlt);

            result.Steps.Add(CreateStep(
                "DA-05",
                "角钢强度",
                "双角钢梁腹板侧块剪撕裂破坏验算",
                "GB 50017-2017 11.4.5 / 16G519",
                "Vd ≤ Vbs = min(Anv,b·fv + Ant,b·f, (0.6Anv,b + Ant,b)·fu/1.25) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lnv={0:F1}mm, Lnt={1:F1}mm, Anv,b={2:F0}mm², Ant,b={3:F0}mm² → Vbs={4:F2}kN",
                    lnvBlock, lntBlock, anvBlock, antBlock, vBlockCap),
                vDemand,
                vBlockCap,
                "kN",
                "校核角钢沿最内列螺栓剪切面与底部受拉面联合撕裂破坏"));

            // --- DA-06: 梁腹板净截面抗剪强度验算 ---
            double anvBeamWeb = Math.Max(1.0, (beam.H - 2.0 * beam.Tf - rows * d0) * beam.Tw);
            double vCapBeamWeb = anvBeamWeb * beamSteel.Fv / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "DA-06",
                "构件复核",
                "次梁腹板净截面抗剪强度验算",
                "GB 50017-2017 6.1.2",
                "Vd ≤ (h0 - rows·d0)·tw·fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "h0={0:F1}mm, tw={1:F1}mm, Anv,w={2:F0}mm², fv={3:F0}MPa → Vu,w={4:F2}kN",
                    beam.H - 2.0 * beam.Tf, beam.Tw, anvBeamWeb, beamSteel.Fv, vCapBeamWeb),
                vDemand,
                vCapBeamWeb,
                "kN",
                "复核梁腹板开孔削弱后的抗剪承载力"));

            // --- 零件与螺栓清单 ---
            // 将等边角钢按展开宽度 (2*legMm - ta) 生成加工零件与两肢螺栓孔
            double unfoldedWidth = 2.0 * legMm - ta;
            var angleHoles = new List<BoltHole2D>();
            double startY = (angleLen - (rows - 1) * pitch) * 0.5;
            int holeIdx = 1;
            // 左半部：柱翼缘侧肢（1列）
            double colHoleX = Math.Max(edgeDist, legMm * 0.5);
            for (int r = 0; r < rows; r++)
            {
                angleHoles.Add(new BoltHole2D(Math.Round(colHoleX, 1), Math.Round(startY + r * pitch, 1), d0, "C" + (r + 1)));
            }
            // 右半部：梁腹板侧肢（colsWeb 列）
            for (int r = 0; r < rows; r++)
            {
                double y = startY + r * pitch;
                for (int c = 0; c < colsWeb; c++)
                {
                    double x = legMm + Math.Max(edgeDist, legMm * 0.45) + c * gaugeWeb;
                    if (x > unfoldedWidth - edgeDist * 0.5) x = unfoldedWidth - edgeDist * 0.8;
                    angleHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), d0, "W" + holeIdx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart(
                "L-1",
                string.Format(CultureInfo.InvariantCulture, "连接双角钢 L{0:F0}×{1:F0}（展开详图）", legMm, ta),
                input.PlateSteelGrade,
                ta,
                unfoldedWidth,
                angleLen,
                2,
                angleHoles));

            double gripWeb = beam.Tw + 2.0 * ta;
            double gripCol = col.Tf + ta;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripWeb, webBoltCount));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripCol, colBoltCount));
        }

        // =========================================================================
        // 2. 钢柱现场高强螺栓拼接 (ColumnSpliceBolted)
        // =========================================================================
        private static void CalculateColumnSpliceBolted(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile lowerCol = EnsureSection(input.MainSection, 400, 400, 14, 22);
            SectionProfile upperCol = EnsureSection(input.SecondarySection, 400, 400, 12, 20);

            double fillerT = Math.Max(
                Math.Max(0.0, input.ColumnSpliceFillerThicknessMm),
                Math.Max(0.0, (lowerCol.H - upperCol.H) * 0.5));

            double fpOutT = Math.Max(8.0, input.FlangeSplicePlateThicknessMm > 0.0 ? input.FlangeSplicePlateThicknessMm : Math.Ceiling(upperCol.Tf * 0.65 / 2.0) * 2.0);
            double fpInT = Math.Max(8.0, Math.Ceiling(fpOutT * 0.70 / 2.0) * 2.0);
            double wpT = Math.Max(8.0, input.PlateThicknessMm > 0.0 ? Math.Min(input.PlateThicknessMm, 26.0) : Math.Ceiling(upperCol.Tw * 0.65 / 2.0) * 2.0);

            SteelStrengthValues upperSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, upperCol.Tf);
            SteelStrengthValues fpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, fpOutT);
            SteelStrengthValues wpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, wpT);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int flangeRowsPerSide = Math.Max(2, input.FlangeBoltRowsPerSide);
            int flangeCols = Math.Max(2, input.FlangeBoltColumns);
            int flangeBoltsPerSide = flangeRowsPerSide * flangeCols;

            int webRows = Math.Max(2, input.BoltRows);
            int webColsPerSide = Math.Max(1, input.BoltColumns);
            int webBoltsPerSide = webRows * webColsPerSide;

            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 80.0);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 100.0);
            double endDist = Math.Max(d0 * 1.5, input.EndDistanceMm > 0.0 ? input.EndDistanceMm : 45.0);
            double edgeDist = Math.Max(d0 * 1.5, input.EdgeDistanceMm > 0.0 ? input.EdgeDistanceMm : 45.0);
            double spliceGap = Math.Max(0.0, Math.Min(input.EndClearanceMm, 10.0));

            double fpWidth = Math.Max(
                (flangeCols - 1) * gauge + 2.0 * edgeDist,
                input.FlangeSplicePlateWidthMm > 0.0 ? Math.Min(input.FlangeSplicePlateWidthMm, upperCol.B) : upperCol.B - 20.0);
            double fpMinLen = 2.0 * ((flangeRowsPerSide - 1) * pitch + 2.0 * endDist) + spliceGap;
            double fpLength = Math.Max(fpMinLen, input.FlangeSplicePlateLengthMm);

            double wpMaxH = Math.Max(160.0, upperCol.H - 2.0 * upperCol.Tf - 30.0);
            double wpMinH = (webRows - 1) * pitch + 2.0 * endDist;
            double wpHeight = Math.Max(wpMinH, Math.Min(wpMaxH, input.PlateHeightMm > 0.0 ? input.PlateHeightMm : wpMaxH));
            double wpWidth = 2.0 * ((webColsPerSide - 1) * gauge + 2.0 * endDist) + spliceGap;

            // --- 上柱截面特性与内力按面积/惯性矩分配（GB 50017-2017 第 12.2.5 条） ---
            double h0Upper = Math.Max(1.0, upperCol.H - 2.0 * upperCol.Tf);
            double aFlangeTotal = 2.0 * upperCol.B * upperCol.Tf;
            double aWeb = h0Upper * upperCol.Tw;
            double aTotal = aFlangeTotal + aWeb;

            double yFlange = (upperCol.H - upperCol.Tf) * 0.5;
            double iFlange = 2.0 * (upperCol.B * Math.Pow(upperCol.Tf, 3) / 12.0 + upperCol.B * upperCol.Tf * yFlange * yFlange);
            double iWeb = upperCol.Tw * Math.Pow(h0Upper, 3) / 12.0;
            double iTotal = Math.Max(1.0, iFlange + iWeb);

            // 柱端铣平顶紧受压传力比例：无填板且受压时，接触面直接传压不超过 50%，螺栓至少承担 50%；受拉或有填板时 100% 由螺栓传递
            bool isCompression = input.AxialKn < -1e-6;
            bool canDirectBearing = isCompression && fillerT <= 1e-6 && spliceGap <= 2.0;
            double boltAxialShare = canDirectBearing ? 0.50 : 1.00;

            double nFlangeEachAxial = Math.Abs(input.AxialKn) * (aFlangeTotal / aTotal) * 0.5 * boltAxialShare;
            double mFlangeTotal = Math.Abs(input.MomentKnM) * (iFlange / iTotal);
            double nFlangeFromM = mFlangeTotal * 1e3 / Math.Max(1.0, upperCol.H - upperCol.Tf);
            double nFlangeDesign = gamma0 * (nFlangeEachAxial + nFlangeFromM);

            double nWebAxial = Math.Abs(input.AxialKn) * (aWeb / aTotal) * boltAxialShare;
            double mWebDesign = Math.Abs(input.MomentKnM) * (iWeb / iTotal);
            double shearAbs = Math.Abs(input.ShearKn);

            // --- CS-01: 翼缘拼接板双面高强螺栓群验算（含变截面填板折减系数） ---
            double fillerReduction = 1.0;
            if (fillerT > 0.0 && fillerT <= 6.0)
                fillerReduction = 0.90;
            else if (fillerT > 6.0)
                fillerReduction = Math.Max(0.75, 1.0 - 0.015 * (fillerT - 3.0));

            double sumTFlange = Math.Min(upperCol.Tf, fpOutT + fpInT);
            BoltCapacityInfo capFlange = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, sumTFlange, 2, gammaRE);
            double nFlangeBoltCap = flangeBoltsPerSide * capFlange.ShearCapacityKn * fillerReduction;

            result.Steps.Add(CreateStep(
                "CS-01",
                "翼缘拼接",
                "柱翼缘双面拼接高强螺栓群承载力验算（含填板折减）",
                "GB 50017-2017 12.2.5 / 11.4.2 / JGJ 82-2011",
                "Nf = γ0·(αc·|N|·Af/(2A) + M·If/(Ix·(H-tf))) ≤ n_side·Nvb·βfill / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "αc={0:F2}, Af/A={1:F3}, If/Ix={2:F3}, Nf={3:F2}kN; n_side={4}(nf=2), Nvb/γRE={5:F2}kN, t_fill={6:F1}mm(βfill={7:F2}) → Ncap={8:F2}kN",
                    boltAxialShare, aFlangeTotal / aTotal, iFlange / iTotal, nFlangeDesign, flangeBoltsPerSide, capFlange.ShearCapacityKn, fillerT, fillerReduction, nFlangeBoltCap),
                nFlangeDesign,
                nFlangeBoltCap,
                "kN",
                canDirectBearing
                    ? "柱端铣平顶紧受压，螺栓按不少于 50% 轴压力 + 全部分配弯矩验算"
                    : (fillerT > 0.0 ? string.Format(CultureInfo.InvariantCulture, "存在 {0:F1}mm 变截面填板，已计入折减系数 βfill={1:F2}", fillerT, fillerReduction) : "受拉或非顶紧拼接，轴力 100% 由螺栓传递")));

            // --- CS-02: 翼缘双面拼接板净截面拉压强度验算 ---
            double inPlateNetWidth = Math.Max(40.0, fpWidth - upperCol.Tw - 24.0);
            double anFlangePlates = Math.Max(1.0, (fpWidth - flangeCols * d0) * fpOutT + Math.Max(0.0, inPlateNetWidth - flangeCols * d0) * fpInT);
            double nFlangePlateCap = anFlangePlates * fpSteel.F / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "CS-02",
                "翼缘拼接",
                "翼缘内外双面拼接板净截面拉压强度验算",
                "GB 50017-2017 6.1.1 / 12.2.5",
                "Nf ≤ An,fp·f / γRE = [(bfp - cf·d0)·tout + (bfp,in - cf·d0)·tin]·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "tout={0:F1}mm, tin={1:F1}mm, An,fp={2:F0}mm², f={3:F0}MPa → Nu,fp={4:F2}kN",
                    fpOutT, fpInT, anFlangePlates, fpSteel.F, nFlangePlateCap),
                nFlangeDesign,
                nFlangePlateCap,
                "kN",
                "外侧 1 块盖板 + 内侧 2 块分置腹板两侧盖板联合受力"));

            // --- CS-03: 腹板拼接板双剪面群栓（剪力 + 分配轴力 + 分配弯矩 + 偏心弯矩）验算 ---
            double ew = spliceGap * 0.5 + endDist + 0.5 * (webColsPerSide - 1) * gauge;
            double mWebTotalKnMm = mWebDesign * 1e3 + shearAbs * ew;

            double sumR2Web = 0.0;
            double maxXW = 0.5 * (webColsPerSide - 1) * gauge;
            double maxYW = 0.5 * (webRows - 1) * pitch;
            for (int r = 0; r < webRows; r++)
            {
                double yi = -maxYW + r * pitch;
                for (int c = 0; c < webColsPerSide; c++)
                {
                    double xi = -maxXW + c * gauge;
                    sumR2Web += xi * xi + yi * yi;
                }
            }
            if (sumR2Web < 1e-6) sumR2Web = 1.0;

            double vxWeb = shearAbs / webBoltsPerSide + mWebTotalKnMm * maxYW / sumR2Web;
            double vyWeb = nWebAxial / webBoltsPerSide + mWebTotalKnMm * maxXW / sumR2Web;
            double nvWebMax = gamma0 * Math.Sqrt(vxWeb * vxWeb + vyWeb * vyWeb);

            double sumTWeb = Math.Min(upperCol.Tw, 2.0 * wpT);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, sumTWeb, 2, gammaRE);

            result.Steps.Add(CreateStep(
                "CS-03",
                "腹板拼接",
                "柱腹板双面拼接高强螺栓群联合受力验算",
                capWeb.ShearClause,
                "Nv,max = γ0·√[(V/nw + Mw,tot·ymax/Σr²)² + (Nw/nw + Mw,tot·xmax/Σr²)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "nw={0}(nf=2), ew={1:F1}mm, Mw,tot={2:F2}kN·m, Nw={3:F1}kN → Nv,max={4:F2}kN; Nvb/γRE={5:F2}kN",
                    webBoltsPerSide, ew, mWebTotalKnMm / 1000.0, nWebAxial, nvWebMax, capWeb.ShearCapacityKn),
                nvWebMax,
                capWeb.ShearCapacityKn,
                "kN",
                "已综合计入柱腹板分配轴力、分配弯矩及剪力偏心弯矩 V·ew"));

            // --- CS-04: 腹板双面拼接板净截面弯剪折算强度验算 ---
            double anWebPlates = Math.Max(1.0, 2.0 * (wpHeight - webRows * d0) * wpT);
            double wnWebPlates = Math.Max(1.0, 2.0 * wpT * (Math.Pow(wpHeight, 2) / 6.0) * (1.0 - Math.Min(0.45, webRows * d0 / Math.Max(1.0, wpHeight))));
            double sigmaWp = gamma0 * (mWebDesign * 1e6 / wnWebPlates + nWebAxial * 1e3 / anWebPlates);
            double tauWp = gamma0 * shearAbs * 1e3 / anWebPlates;
            double vmStressWp = Math.Sqrt(sigmaWp * sigmaWp + 3.0 * tauWp * tauWp);
            double allowStressWp = 1.1 * wpSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "CS-04",
                "腹板拼接",
                "腹板双面拼接板净截面弯剪拉压折算应力验算",
                "GB 50017-2017 6.1.4 / 12.2.5",
                "σeq = √(σ² + 3τ²) ≤ 1.1·f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "2×PL{0:F0}×{1:F0}, An={2:F0}mm², Wn={3:F0}mm³, σ={4:F1}MPa, τ={5:F1}MPa → σeq={6:F1}MPa ≤ {7:F1}MPa",
                    wpT, wpHeight, anWebPlates, wnWebPlates, sigmaWp, tauWp, vmStressWp, allowStressWp),
                vmStressWp,
                allowStressWp,
                "MPa",
                "按第四强度理论复核腹板拼接板净截面折算应力"));

            // --- CS-05: 柱拼接节点等强 / 最小承载力储备复核 ---
            double upperFlangeHalfCap = upperCol.B * upperCol.Tf * upperSteel.F / 1000.0;
            double requiredMinFlangeCap = input.SeismicIntensity >= 6 ? upperFlangeHalfCap * 0.65 : upperFlangeHalfCap * 0.50;
            double providedFlangeCap = Math.Min(nFlangeBoltCap, nFlangePlateCap);

            result.Steps.Add(CreateStep(
                "CS-05",
                "构造与等强",
                "柱翼缘拼接承载力与上柱翼缘承载力比例复核",
                "GB 50017-2017 12.2.5 / JGJ 99-2015 8.5.1",
                "min(Nbolt, Nplate) ≥ αmin·Af1·f（非抗震 αmin=0.50，抗震 αmin=0.65）",
                string.Format(CultureInfo.InvariantCulture,
                    "上柱单翼缘承载力={0:F1}kN, 要求下限={1:F1}kN, 拼接提供承载力={2:F1}kN",
                    upperFlangeHalfCap, requiredMinFlangeCap, providedFlangeCap),
                requiredMinFlangeCap,
                providedFlangeCap,
                "kN",
                input.SeismicIntensity >= 6 ? "抗震设防区要求钢柱拼接具备较高承载力储备" : "满足 GB 50017 拼接节点承载力不小于被连接截面承载力 50% 要求"));

            // --- 零件与螺栓清单 ---
            var fpHoles = BuildSymmetricSpliceHoles(fpWidth, fpLength, flangeRowsPerSide, flangeCols, pitch, gauge, spliceGap, endDist, d0, verticalSplice: true);
            result.PlateParts.Add(CreateRectPlatePart("PL-FO", "柱翼缘外侧拼接板", input.PlateSteelGrade, fpOutT, fpWidth, fpLength, 2, fpHoles));

            double innerEachW = Math.Max(50.0, (fpWidth - upperCol.Tw - 24.0) * 0.5);
            int innerCols = Math.Max(1, flangeCols / 2);
            var fpInHoles = BuildSymmetricSpliceHoles(innerEachW, fpLength, flangeRowsPerSide, innerCols, pitch, gauge * 0.5, spliceGap, endDist, d0, verticalSplice: true);
            result.PlateParts.Add(CreateRectPlatePart("PL-FI", "柱翼缘内侧拼接板", input.PlateSteelGrade, fpInT, innerEachW, fpLength, 4, fpInHoles));

            var wpHoles = BuildSymmetricSpliceHoles(wpWidth, wpHeight, webRows, webColsPerSide, pitch, gauge, spliceGap, endDist, d0, verticalSplice: false);
            result.PlateParts.Add(CreateRectPlatePart("PL-W", "柱腹板双面拼接板", input.PlateSteelGrade, wpT, wpWidth, wpHeight, 2, wpHoles));

            if (fillerT > 0.0)
            {
                double fillerLen = fpLength * 0.5 - spliceGap * 0.5;
                var fillHoles = BuildGridHoles(fpWidth, fillerLen, flangeRowsPerSide, flangeCols, pitch, gauge, d0, "F");
                result.PlateParts.Add(CreateRectPlatePart("PL-FILL", "柱变截面翼缘填板", input.PlateSteelGrade, fillerT, fpWidth, fillerLen, 2, fillHoles));
            }

            double gripFlange = upperCol.Tf + fpOutT + fpInT + fillerT;
            double gripWeb = upperCol.Tw + 2.0 * wpT;
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripFlange, 2 * 2 * flangeBoltsPerSide));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, gripWeb, 2 * webBoltsPerSide));
        }

        // =========================================================================
        // 3. 门式刚架屋脊双坡外伸端板拼接 (PortalFrameRidgeEndPlate)
        // =========================================================================
        private static void CalculatePortalFrameRidgeEndPlate(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile rafter = EnsureSection(input.SecondarySection ?? input.MainSection, 500, 200, 8, 12);
            double slope = input.RoofSlopeRatio > 0.0 ? input.RoofSlopeRatio : 0.10;
            double alphaRad = Math.Atan(slope);
            double cosA = Math.Cos(alphaRad);
            double sinA = Math.Sin(alphaRad);

            // 斜梁在竖直端板面上的投影截面尺寸
            double hv = rafter.H / cosA;
            double tfv = rafter.Tf / cosA;

            double tp = Math.Max(8.0, input.PlateThicknessMm > 0.0 ? input.PlateThicknessMm : 20.0);
            double bp = Math.Max(rafter.B + 20.0, input.PlateWidthMm);
            double extTop = Math.Max(0.0, input.EndPlateTopExtensionMm);
            double extBot = Math.Max(60.0, input.EndPlateBottomExtensionMm > 0.0 ? input.EndPlateBottomExtensionMm : 80.0);
            double hp = Math.Max(hv + extTop + extBot, input.PlateHeightMm);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, rafter.Tf, input.WeldQualityGrade);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int totalBolts = rows * cols;
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 110.0, bp - 2.0 * Math.Max(30.0, input.EdgeDistanceMm)));

            // --- 屋面坡度内力换算至竖直拼接端板面 ---
            // 斜梁截面内力 (M, V, N) 投影至竖直端板：法向轴力 Nn（正为拉），切向剪力 Vt
            double nnKn = input.AxialKn * cosA + Math.Abs(input.ShearKn) * sinA;
            double vtKn = Math.Abs(input.ShearKn * cosA - input.AxialKn * sinA);
            double momentAbs = Math.Abs(input.MomentKnM);

            // 构建端板各排螺栓 Y 坐标（屋脊节点下翼缘通常受拉，以端板顶边/上翼缘侧受压翼缘中心为中和轴）
            List<double> rowYs = BuildEndPlateBoltRowYs(hp, hv, tfv, extTop, extBot, rows, input.BoltPitchMm, input.EndDistanceMm, true);

            // 中和轴取受压翼缘中心（此处取上翼缘中心 yComp = hp - extTop - tfv*0.5，向下量测力臂 hi）
            double yComp = hp - extTop - tfv * 0.5;
            double sumColsHi2 = 0.0;
            double hMax = 0.0;
            foreach (double y in rowYs)
            {
                double hi = yComp - y;
                if (hi > 0.0)
                {
                    sumColsHi2 += cols * hi * hi;
                    if (hi > hMax) hMax = hi;
                }
            }
            if (sumColsHi2 < 1e-6)
            {
                hMax = Math.Max(1.0, hv - tfv);
                sumColsHi2 = cols * hMax * hMax;
            }

            double nt1 = Math.Max(0.0, gamma0 * (momentAbs * 1e3 * hMax / sumColsHi2 + nnKn / totalBolts));
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);

            // --- PR-01: 坡度内力换算与最不利受拉螺栓拉力验算 ---
            result.Steps.Add(CreateStep(
                "PR-01",
                "螺栓连接",
                "屋脊双坡内力换算与最不利高强螺栓抗拉验算",
                "GB 51022-2015 10.2.10-1",
                "Nn = N·cosα + |V|·sinα; Nt1 = γ0·(M·h1/Σ(nc·hi²) + Nn/n) ≤ 0.8P/γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "坡度 i={0:F3}(α={1:F2}°), Hv={2:F1}mm, Nn={3:F1}kN, Vt={4:F1}kN, h1={5:F1}mm, Σ(nc·hi²)={6:F0}mm² → Nt1={7:F2}kN; Ntb/γRE={8:F2}kN",
                    slope, alphaRad * 180.0 / Math.PI, hv, nnKn, vtKn, hMax, sumColsHi2, nt1, cap.TensionCapacityKn),
                nt1,
                cap.TensionCapacityKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "按 GB 51022-2015 第 10.2.10 条以受压翼缘中心为中和轴计算，端板螺栓共 {0} 套", totalBolts)));

            // --- PR-02: 高强螺栓抗剪与拉剪联合作用验算 ---
            double nv = gamma0 * vtKn / totalBolts;
            double combRatio;
            string combClause;
            string combFormula;
            string combSub;
            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                double denom = cap.PreloadKn - 1.25 * nt1;
                double nvRed = denom > 1e-6 ? 0.9 * cap.K1 * cap.K2 * 1.0 * cap.Mu * denom / gammaRE : 0.0;
                double rv = SafeDiv(nv, nvRed);
                double rt = SafeDiv(nt1, cap.TensionCapacityKn);
                combRatio = Math.Max(rv, rt);
                combClause = "GB 51022-2015 10.2.10 / GB 50017 11.4.2-6";
                combFormula = "Nv / [0.9·k1·k2·μ·(P - 1.25·Nt1)/γRE] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "Nv={0:F2}kN, Nt1={1:F2}kN, P={2:F1}kN, Nv,red={3:F2}kN → 联合比={4:F3}",
                    nv, nt1, cap.PreloadKn, nvRed, combRatio);
            }
            else
            {
                double rv = SafeDiv(nv, cap.ShearCapacityKn);
                double rt = SafeDiv(nt1, cap.TensionCapacityKn);
                combRatio = Math.Sqrt(rv * rv + rt * rt);
                combClause = "GB 50017-2017 11.4.3-4";
                combFormula = "√[(Nv/Nvb)² + (Nt1/Ntb)²] ≤ 1.0";
                combSub = string.Format(CultureInfo.InvariantCulture,
                    "Nv={0:F2}kN (Nvb={1:F2}kN), Nt1={2:F2}kN (Ntb={3:F2}kN) → 联合比={4:F3}",
                    nv, cap.ShearCapacityKn, nt1, cap.TensionCapacityKn, combRatio);
            }

            result.Steps.Add(CreateStep(
                "PR-02",
                "螺栓连接",
                "屋脊端板高强螺栓拉剪联合作用验算",
                combClause,
                combFormula,
                combSub,
                combRatio,
                1.0,
                "-",
                "计入屋面坡度分解后的端板切向剪力 Vt 与最不利螺栓拉力 Nt1"));

            // --- PR-03: 外伸端板厚度抗弯验算（GB 51022-2015 第 10.2.11 条） ---
            double ef = Math.Max(30.0, Math.Min(extBot * 0.5, 55.0)); // 螺栓中心至受拉翼缘外表面距离
            double ew = Math.Max(25.0, (gauge - rafter.Tw) * 0.5);     // 螺栓中心至腹板表面距离
            double e1 = Math.Max(25.0, (bp - gauge) * 0.5);
            double be = Math.Min(bp * 0.5, ew + e1);
            // GB 51022-2015 第 10.2.11 条端板弯矩计算：有外伸加劲肋时三边支承折减系数 0.75
            double stiffenerFactor = input.HasEndPlateStiffener ? 0.75 : 1.0;
            double mEpNmm = stiffenerFactor * (ef * ew / Math.Max(1.0, ef + ew)) * nt1 * 1000.0;
            double tReq = Math.Sqrt(6.0 * mEpNmm / Math.Max(1.0, be * plateSteel.F / gammaRE));

            result.Steps.Add(CreateStep(
                "PR-03",
                "端板抗弯",
                "屋脊外伸端板厚度抗弯承载力验算",
                "GB 51022-2015 10.2.11",
                "t_req = √[6·βs·ef·ew·Nt1 / ((ef + ew)·be·f/γRE)] ≤ tp",
                string.Format(CultureInfo.InvariantCulture,
                    "ef={0:F1}mm, ew={1:F1}mm, be={2:F1}mm, βs={3:F2}, Nt1={4:F2}kN, f={5:F0}MPa → t_req={6:F2}mm ≤ tp={7:F1}mm",
                    ef, ew, be, stiffenerFactor, nt1, plateSteel.F, tReq, tp),
                tReq,
                tp,
                "mm",
                input.HasEndPlateStiffener ? "已设置外伸端板加劲肋（三边支承折减 βs=0.75）" : "未设置外伸端板加劲肋（按悬臂/两边支承计算）"));

            // --- PR-04: 屋面斜梁翼缘与端板焊缝验算 ---
            double aFlange = rafter.B * rafter.Tf;
            double aTotal = 2.0 * aFlange + (rafter.H - 2.0 * rafter.Tf) * rafter.Tw;
            double nFlangeForce = gamma0 * (momentAbs * 1e3 / Math.Max(1.0, hv - tfv) + Math.Abs(nnKn) * aFlange / Math.Max(1.0, aTotal));

            if (input.IsFlangeFullPenetrationWeld)
            {
                double weldArea = rafter.B * tfv;
                double sigmaW = nFlangeForce * 1e3 / Math.Max(1.0, weldArea);
                double allowW = ftw / gammaRE;
                result.Steps.Add(CreateStep(
                    "PR-04",
                    "焊缝连接",
                    "屋面斜梁翼缘与端板全熔透对接焊缝验算",
                    "GB 51022-2015 10.2.12 / GB 50017 11.2.1",
                    "σw = Nf / (B·tf/cosα) ≤ ftw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, Aw={1:F0}mm² → σw={2:F1}MPa ≤ ftw/γRE={3:F1}MPa",
                        nFlangeForce, weldArea, sigmaW, allowW),
                    sigmaW,
                    allowW,
                    "MPa",
                    "屋面梁翼缘与端板采用全熔透坡口对接焊缝"));
            }
            else
            {
                double hf = Math.Max(6.0, input.FlangeFilletLegMm);
                double lw = Math.Max(1.0, 2.0 * rafter.B - rafter.Tw);
                double sigmaF = nFlangeForce * 1e3 / (0.7 * hf * lw);
                double allowF = BetaFTransverse * ffw / gammaRE;
                result.Steps.Add(CreateStep(
                    "PR-04",
                    "焊缝连接",
                    "屋面斜梁翼缘与端板双面角焊缝验算",
                    "GB 50017-2017 11.2.2",
                    "σf = Nf / (0.7·hf·lw) ≤ βf·ffw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, hf={1:F1}mm, lw={2:F1}mm → σf={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeForce, hf, lw, sigmaF, allowF),
                    sigmaF,
                    allowF,
                    "MPa",
                    "双面围焊正面角焊缝，βf=1.22"));
            }

            // --- PR-05: 屋面斜梁腹板与端板角焊缝验算 ---
            double hfWeb = Math.Max(5.0, input.WebFilletLegMm);
            double lwWeb = Math.Max(1.0, 2.0 * (hv - 2.0 * tfv - 20.0));
            double tauWebWeld = gamma0 * vtKn * 1e3 / (0.7 * hfWeb * lwWeb);
            double allowWebWeld = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "PR-05",
                "焊缝连接",
                "屋面斜梁腹板与端板双面角焊缝抗剪验算",
                "GB 50017-2017 11.2.2 / GB 51022-2015 10.2.12",
                "τf = γ0·Vt / (0.7·hf,w·lw,w) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vt={0:F2}kN, hf,w={1:F1}mm, lw,w={2:F1}mm → τf={3:F1}MPa ≤ ffw/γRE={4:F1}MPa",
                    vtKn, hfWeb, lwWeb, tauWebWeld, allowWebWeld),
                tauWebWeld,
                allowWebWeld,
                "MPa",
                "按竖直投影腹板有效高度计算双面角焊缝长度"));

            // --- 零件与螺栓清单 ---
            var epHoles = new List<BoltHole2D>();
            int idx = 1;
            double xLeft = (bp - gauge) * 0.5;
            double xRight = (bp + gauge) * 0.5;
            foreach (double y in rowYs)
            {
                if (cols == 2)
                {
                    epHoles.Add(new BoltHole2D(Math.Round(xLeft, 1), Math.Round(y, 1), d0, "B" + idx++));
                    epHoles.Add(new BoltHole2D(Math.Round(xRight, 1), Math.Round(y, 1), d0, "B" + idx++));
                }
                else
                {
                    double stepX = gauge / Math.Max(1, cols - 1);
                    for (int c = 0; c < cols; c++)
                        epHoles.Add(new BoltHole2D(Math.Round(xLeft + c * stepX, 1), Math.Round(y, 1), d0, "B" + idx++));
                }
            }

            result.PlateParts.Add(CreateRectPlatePart("PL-EP", "屋脊双坡外伸端板", input.PlateSteelGrade, tp, bp, hp, 2, epHoles));

            if (input.HasEndPlateStiffener)
            {
                double ts = Math.Max(8.0, input.EndPlateStiffenerThicknessMm);
                double stH = Math.Max(60.0, extBot);
                double stL = Math.Max(100.0, stH * 1.5);
                result.PlateParts.Add(CreateTrianglePlatePart("PL-ST", "屋脊端板外伸三角加劲肋", input.PlateSteelGrade, ts, stH, stL, 2));
            }

            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * tp, totalBolts));
        }

        // =========================================================================
        // 4. 钢柱悬臂牛腿深化节点 (CantileverCorbelBracket)
        // =========================================================================
        private static void CalculateCantileverCorbelBracket(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 400, 400, 14, 20);
            SectionProfile sec = EnsureSection(input.SecondarySection, 400, 200, 10, 14);

            double a = input.CorbelCantileverLengthMm > 0.0 ? input.CorbelCantileverLengthMm : 600.0;
            double hRoot = input.CorbelRootDepthMm > 0.0 ? input.CorbelRootDepthMm : Math.Max(350.0, sec.H);
            double hTip = input.CorbelTipDepthMm > 0.0 ? input.CorbelTipDepthMm : Math.Max(200.0, hRoot * 0.55);
            if (hTip > hRoot) hTip = hRoot;

            double bc = Math.Min(col.B, Math.Max(160.0, sec.B));
            double tfc = Math.Max(10.0, sec.Tf);
            double twc = Math.Max(8.0, sec.Tw);

            SteelStrengthValues corbelSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tfc);
            SteelStrengthValues colSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, col.Tw);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.PlateSteelGrade, tfc, input.WeldQualityGrade);

            double vAbs = Math.Abs(input.ShearKn);
            double nAbs = Math.Abs(input.AxialKn);
            double mRoot = Math.Abs(input.MomentKnM) + vAbs * a / 1000.0; // 悬臂引起的根部弯矩 M = V·a + M0

            double slopeAngleRad = Math.Atan((hRoot - hTip) / Math.Max(1.0, a));
            double cosTheta = Math.Cos(slopeAngleRad);

            // --- CB-01: 牛腿根部变截面抗弯强度验算 ---
            double h0Root = Math.Max(1.0, hRoot - 2.0 * tfc);
            double yFlangeRoot = (hRoot - tfc) * 0.5;
            double iRoot = 2.0 * (bc * Math.Pow(tfc, 3) / 12.0 + bc * tfc * yFlangeRoot * yFlangeRoot) + twc * Math.Pow(h0Root, 3) / 12.0;
            double wRoot = iRoot / (hRoot * 0.5);
            double aRoot = 2.0 * bc * tfc + h0Root * twc;

            double sigmaRoot = gamma0 * (mRoot * 1e6 / (Math.Max(1.0, wRoot) * cosTheta) + nAbs * 1e3 / Math.Max(1.0, aRoot));
            double allowBend = corbelSteel.F / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-01",
                "牛腿强度",
                "悬臂牛腿根部变截面抗弯强度验算（M = V·a + M0）",
                "GB 50017-2017 6.1.1 / 16G519",
                "σ = γ0·(Mroot / (Wx,root·cosθ) + |N| / Aroot) ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "a={0:F0}mm, Mroot={1:F2}kN·m, hroot={2:F0}mm, Wx={3:F0}mm³, θ={4:F1}° → σ={5:F1}MPa ≤ {6:F1}MPa",
                    a, mRoot, hRoot, wRoot, slopeAngleRad * 180.0 / Math.PI, sigmaRoot, allowBend),
                sigmaRoot,
                allowBend,
                "MPa",
                "已计入下翼缘倾斜角 θ 引起的斜向压应力放大效应 1/cosθ"));

            // --- CB-02: 牛腿端部与根部腹板抗剪强度验算 ---
            double h0Tip = Math.Max(20.0, hTip - 2.0 * tfc);
            double avTip = h0Tip * twc;
            double tauTip = gamma0 * vAbs * 1e3 / avTip;
            double allowShear = corbelSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-02",
                "牛腿强度",
                "牛腿控制截面（端部）腹板抗剪强度验算",
                "GB 50017-2017 6.1.2",
                "τ = γ0·V / [(htip - 2·tfc)·twc] ≤ fv / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "V={0:F1}kN, h0,tip={1:F1}mm, twc={2:F1}mm, Av={3:F0}mm² → τ={4:F1}MPa ≤ fv/γRE={5:F1}MPa",
                    vAbs, h0Tip, twc, avTip, tauTip, allowShear),
                tauTip,
                allowShear,
                "MPa",
                "变截面牛腿端部腹板净高最小，为抗剪控制截面"));

            // --- CB-03: 牛腿翼缘与柱翼缘连接焊缝验算 ---
            double nFlangeCorbel = gamma0 * (mRoot * 1e3 / Math.Max(1.0, (hRoot - tfc) * cosTheta) + nAbs * 0.5);
            if (input.IsFlangeFullPenetrationWeld)
            {
                double sigmaW = nFlangeCorbel * 1e3 / Math.Max(1.0, bc * tfc);
                double allowW = ftw / gammaRE;
                result.Steps.Add(CreateStep(
                    "CB-03",
                    "焊缝连接",
                    "牛腿翼缘与柱翼缘全熔透坡口焊缝验算",
                    "GB 50017-2017 11.2.1 / GB 50661-2011",
                    "σw = Nf / (bc·tfc) ≤ ftw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, bc={1:F0}mm, tfc={2:F1}mm → σw={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeCorbel, bc, tfc, sigmaW, allowW),
                    sigmaW,
                    allowW,
                    "MPa",
                    "牛腿上下翼缘与柱翼缘采用全熔透对接焊缝"));
            }
            else
            {
                double hf = Math.Max(8.0, input.FlangeFilletLegMm);
                double lw = Math.Max(1.0, 2.0 * bc - twc);
                double sigmaF = nFlangeCorbel * 1e3 / (0.7 * hf * lw);
                double allowF = BetaFTransverse * ffw / gammaRE;
                result.Steps.Add(CreateStep(
                    "CB-03",
                    "焊缝连接",
                    "牛腿翼缘与柱翼缘双面角焊缝验算",
                    "GB 50017-2017 11.2.2",
                    "σf = Nf / (0.7·hf·lw) ≤ βf·ffw / γRE",
                    string.Format(CultureInfo.InvariantCulture,
                        "Nf={0:F2}kN, hf={1:F1}mm, lw={2:F1}mm → σf={3:F1}MPa ≤ {4:F1}MPa",
                        nFlangeCorbel, hf, lw, sigmaF, allowF),
                    sigmaF,
                    allowF,
                    "MPa",
                    "双面角焊缝正面受力 βf=1.22"));
            }

            // --- CB-04: 牛腿腹板与柱翼缘双面角焊缝验算 ---
            double hfWeb = Math.Max(6.0, input.WebFilletLegMm);
            double lwWeb = Math.Max(1.0, 2.0 * (h0Root - 20.0));
            double tauWebW = gamma0 * vAbs * 1e3 / (0.7 * hfWeb * lwWeb);
            double allowWebW = ffw / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-04",
                "焊缝连接",
                "牛腿腹板与柱翼缘双面角焊缝抗剪验算",
                "GB 50017-2017 11.2.2",
                "τf = γ0·V / (0.7·hf,w·lw,w) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "V={0:F1}kN, hf,w={1:F1}mm, lw,w={2:F1}mm → τf={3:F1}MPa ≤ {4:F1}MPa",
                    vAbs, hfWeb, lwWeb, tauWebW, allowWebW),
                tauWebW,
                allowWebW,
                "MPa",
                "牛腿腹板双面角焊缝承担全部竖向剪力"));

            // --- CB-05: 牛腿腹板局部稳定与端部支承加劲肋验算 ---
            double epsK = Math.Sqrt(235.0 / Math.Max(1.0, corbelSteel.Fy));
            double webSlenderness = h0Root / twc;
            double webSlendernessLimit = 80.0 * epsK;

            result.Steps.Add(CreateStep(
                "CB-05",
                "局部稳定",
                "牛腿腹板局部稳定高厚比验算",
                "GB 50017-2017 6.3.2",
                "h0,root / twc ≤ 80·εk = 80·√(235/fy)",
                string.Format(CultureInfo.InvariantCulture,
                    "h0,root={0:F1}mm, twc={1:F1}mm → h0/tw={2:F1} ≤ 80×{3:F3}={4:F1}",
                    h0Root, twc, webSlenderness, epsK, webSlendernessLimit),
                webSlenderness,
                webSlendernessLimit,
                "-",
                "校核牛腿腹板无纵向加劲肋时的局部屈曲限值"));

            double stiffT = Math.Max(10.0, input.EndPlateStiffenerThicknessMm);
            double stiffW = Math.Max(40.0, (bc - twc) * 0.5 - 5.0);
            double bearArea = 2.0 * stiffW * stiffT + 15.0 * twc * twc;
            double sigmaBear = gamma0 * vAbs * 1e3 / Math.Max(1.0, bearArea);
            double allowBear = corbelSteel.Fce / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-06",
                "加劲肋",
                "牛腿端部支承加劲肋端面承压验算",
                "GB 50017-2017 6.4.1 / 16G519",
                "σce = γ0·V / (2·bs·ts + 15·twc²) ≤ fce / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "bs={0:F1}mm, ts={1:F1}mm, Ace={2:F0}mm² → σce={3:F1}MPa ≤ fce/γRE={4:F1}MPa",
                    stiffW, stiffT, bearArea, sigmaBear, allowBear),
                sigmaBear,
                allowBear,
                "MPa",
                "牛腿集中荷载作用处设置双侧竖向支承加劲肋"));

            // --- CB-07: 钢柱节点域抗剪承载力验算 ---
            double vp = Math.Max(1.0, (col.H - col.Tf) * (hRoot - tfc) * col.Tw);
            double pzDemandMpa = gamma0 * mRoot * 1e6 / vp;
            double pzCapMpa = (4.0 / 3.0) * colSteel.Fv / gammaRE;

            result.Steps.Add(CreateStep(
                "CB-07",
                "节点域",
                "钢柱节点域抗剪承载力验算",
                "GB 50017-2017 12.3.3",
                "γ0·Mroot / Vp ≤ (4/3)·fv,col / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vp=(Hc-tfc)(hroot-tf)·twc={0:F0}mm³, Mroot={1:F2}kN·m → τpz={2:F1}MPa ≤ {3:F1}MPa",
                    vp, mRoot, pzDemandMpa, pzCapMpa),
                pzDemandMpa,
                pzCapMpa,
                "MPa",
                "超限时需在柱腹板节点域加焊补强板或加厚柱腹板"));

            // --- 零件与螺栓清单 ---
            var webPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(a, 1), Math.Round(h0Root - h0Tip, 1)),
                new Point2D(Math.Round(a, 1), Math.Round(h0Root, 1)),
                new Point2D(0.0, Math.Round(h0Root, 1))
            };
            result.PlateParts.Add(CreatePolygonPlatePart("PL-CW", "牛腿变截面梯形腹板", input.PlateSteelGrade, twc, a, h0Root, 1, webPoly, new List<BoltHole2D>()));

            // 上翼缘板（含支座安装孔）
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            int topRows = Math.Max(2, Math.Min(input.BoltRows, 4));
            int topCols = Math.Max(2, Math.Min(input.BoltColumns, 2));
            double topGauge = Math.Min(bc - 60.0, Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm > 0.0 ? input.BoltGaugeMm : 110.0));
            var topFlangeHoles = new List<BoltHole2D>();
            int hIdx = 1;
            double xStart = Math.Max(a - 180.0, a * 0.55);
            double xStep = Math.Min(100.0, Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0.0 ? input.BoltPitchMm : 75.0));
            for (int r = 0; r < topRows; r++)
            {
                double x = Math.Min(a - 40.0, xStart + r * xStep);
                topFlangeHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round((bc - topGauge) * 0.5, 1), bolt.HoleDiameterMm, "B" + hIdx++));
                topFlangeHoles.Add(new BoltHole2D(Math.Round(x, 1), Math.Round((bc + topGauge) * 0.5, 1), bolt.HoleDiameterMm, "B" + hIdx++));
            }
            result.PlateParts.Add(CreateRectPlatePart("PL-CF1", "牛腿上翼缘板", input.PlateSteelGrade, tfc, a, bc, 1, topFlangeHoles));

            double botFlangeLen = Math.Sqrt(a * a + (hRoot - hTip) * (hRoot - hTip));
            result.PlateParts.Add(CreateRectPlatePart("PL-CF2", "牛腿斜下翼缘板", input.PlateSteelGrade, tfc, botFlangeLen, bc, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-CS", "牛腿端部支承加劲肋", input.PlateSteelGrade, stiffT, stiffW, h0Tip, 2, new List<BoltHole2D>()));

            if (input.HasColumnWebStiffener)
            {
                double colStiffT = Math.Max(tfc, input.ColumnStiffenerThicknessMm);
                double colStiffW = Math.Max(40.0, (col.B - col.Tw) * 0.5 - 5.0);
                double colStiffL = Math.Max(100.0, col.H - 2.0 * col.Tf);
                result.PlateParts.Add(CreateRectPlatePart("PL-CST", "柱腹板横向加劲肋", input.MainSteelGrade, colStiffT, colStiffW, colStiffL, 4, new List<BoltHole2D>()));
            }

            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tfc + Math.Max(12.0, sec.Tf), topRows * topCols));
        }

        // =========================================================================
        // 5. 圆管/方管直接相贯焊接 K/T/Y 型管节点 (TubularKTJointWelded)
        // =========================================================================
        private static void CalculateTubularKTJointWelded(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            bool isRhs = input.IsRectangularTubularJoint;
            SectionProfile chord = EnsureSection(input.MainSection, 325, 325, 12, 12);
            SectionProfile brace = EnsureSection(input.SecondarySection, 180, 180, 8, 8);

            double D = isRhs ? Math.Max(60.0, chord.B) : Math.Max(60.0, chord.H);
            double H0 = Math.Max(60.0, chord.H);
            double T = Math.Max(3.0, chord.Tw);

            double d = isRhs ? Math.Max(30.0, brace.B) : Math.Max(30.0, brace.H);
            double h1 = Math.Max(30.0, brace.H);
            double t = Math.Max(2.5, brace.Tw);

            double thetaDeg = input.IntersectionAngleDeg > 0.0 ? Math.Max(15.0, Math.Min(90.0, input.IntersectionAngleDeg)) : 60.0;
            double thetaRad = thetaDeg * Math.PI / 180.0;
            double sinTheta = Math.Sin(thetaRad);
            double cosTheta = Math.Cos(thetaRad);

            bool isKJoint = thetaDeg < 80.0 && input.TubularGapMm > 0.0;
            string jointShapeLabel = thetaDeg >= 80.0 ? "T 型" : (isKJoint ? "K 型间隙" : "Y 型");

            double beta = d / D;
            double gamma = D / (2.0 * T);
            double tau = t / T;
            double g = input.TubularGapMm;
            double gRatio = g / D;

            SteelStrengthValues chordSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, T);
            SteelStrengthValues braceSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, t);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, t, input.WeldQualityGrade);

            // 主管截面积与主管轴压应力比 np
            double aChord = isRhs ? 2.0 * (D + H0 - 2.0 * T) * T : Math.PI * (D - T) * T;
            double aBrace = isRhs ? 2.0 * (d + h1 - 2.0 * t) * t : Math.PI * (d - t) * t;

            double braceAxialDesign = gamma0 * Math.Abs(input.AxialKn > 1e-6 || input.AxialKn < -1e-6 ? input.AxialKn : input.ShearKn);
            bool isBraceTension = input.AxialKn > 1e-6;

            // 主管轴压估算：优先取 ShearKn（代表主管轴向压力或节点剪力）与支管水平投影分力的较大值
            double chordAxialEstKn = Math.Max(Math.Abs(input.ShearKn), Math.Abs(input.AxialKn) * cosTheta);
            double sigma0 = chordAxialEstKn * 1e3 / Math.Max(1.0, aChord);
            double np = Math.Min(0.85, sigma0 / Math.Max(1.0, chordSteel.F));

            double psiN;
            if (!isRhs)
            {
                // GB 50017-2017 第 13.2.2 条圆管主管受压影响系数 ψn
                psiN = Math.Max(0.40, Math.Min(1.0, 1.0 - 0.3 * np - 0.3 * np * np));
            }
            else
            {
                // GB 50017-2017 第 13.3.2 条方管主管受压影响系数 ψn
                psiN = Math.Max(0.40, Math.Min(1.0, 1.3 - 0.4 * np / Math.Max(0.2, beta)));
            }

            // --- TJ-01: 几何无量纲参数与主管轴力影响系数校核 ---
            double geomRatio = Math.Max(
                Math.Max(beta > 1.0 ? beta : (beta < 0.2 ? 0.2 / Math.Max(1e-4, beta) : beta), gamma / 25.0),
                tau);
            result.Steps.Add(CreateStep(
                "TJ-01",
                "几何参数",
                string.Format(CultureInfo.InvariantCulture, "{0}{1}管节点几何参数与主管应力系数", isRhs ? "方管(RHS)" : "圆管(CHS)", jointShapeLabel),
                "GB 50017-2017 表 13.1.2 / 13.2.2 / 13.3.2",
                "β=d/D∈[0.2,1.0], γ=D/(2T)≤25, τ=t/T≤1.0; ψn(np)",
                string.Format(CultureInfo.InvariantCulture,
                    "β={0:F3}, γ={1:F2}, τ={2:F3}, g/D={3:F3}, θ={4:F1}°, np={5:F3} → ψn={6:F3}",
                    beta, gamma, tau, gRatio, thetaDeg, np, psiN),
                geomRatio,
                1.0,
                "-",
                string.Format(CultureInfo.InvariantCulture, "主管 {0}({1:F0}×{2:F1})，支管 {3}({4:F0}×{5:F1})", chord.Name, D, T, brace.Name, d, t)));

            // --- TJ-02: 支管轴压/轴拉节点主管塑性破坏承载力设计值 ---
            double nJointCapKn;
            string jointClause;
            string jointFormula;
            string jointSub;

            if (!isRhs)
            {
                if (isKJoint)
                {
                    double psiG = 1.0 + (0.024 * Math.Pow(gamma, 1.2)) / (1.0 + Math.Exp(0.5 * g / T - 1.33));
                    nJointCapKn = (chordSteel.F * T * T / sinTheta) * (1.8 + 10.2 * beta) * Math.Pow(gamma, 0.2) * psiG * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.2.2-3";
                    jointFormula = "Nc,K = (f·T²/sinθ)·(1.8 + 10.2β)·γ^0.2·ψg·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψg={4:F3}, ψn={5:F3}, sinθ={6:F3} → Nu={7:F2}kN",
                        chordSteel.F, T, beta, gamma, psiG, psiN, sinTheta, nJointCapKn);
                }
                else
                {
                    nJointCapKn = (chordSteel.F * T * T / sinTheta) * (2.8 + 14.2 * beta * beta) * Math.Pow(gamma, 0.2) * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.2.2-1";
                    jointFormula = "Nc,TY = (f·T²/sinθ)·(2.8 + 14.2β²)·γ^0.2·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψn={4:F3}, sinθ={5:F3} → Nu={6:F2}kN",
                        chordSteel.F, T, beta, gamma, psiN, sinTheta, nJointCapKn);
                }
            }
            else
            {
                if (isKJoint)
                {
                    nJointCapKn = (8.9 * Math.Pow(gamma, 0.5) * beta / sinTheta) * chordSteel.F * T * T * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.3.2-3";
                    jointFormula = "N_K = (8.9·γ^0.5·β/sinθ)·f·T²·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, β={2:F3}, γ={3:F2}, ψn={4:F3}, sinθ={5:F3} → Nu={6:F2}kN",
                        chordSteel.F, T, beta, gamma, psiN, sinTheta, nJointCapKn);
                }
                else
                {
                    double betaEff = Math.Min(0.85, beta);
                    nJointCapKn = (chordSteel.F * T * T / ((1.0 - betaEff) * sinTheta))
                        * (2.0 * h1 / (D * sinTheta) + 4.0 * Math.Sqrt(1.0 - betaEff)) * psiN / 1000.0 / gammaRE;
                    jointClause = "GB 50017-2017 13.3.2-1";
                    jointFormula = "N_TY = [f·T²/((1-β)·sinθ)]·[2h1/(B·sinθ) + 4√(1-β)]·ψn / γRE";
                    jointSub = string.Format(CultureInfo.InvariantCulture,
                        "f={0:F0}MPa, T={1:F1}mm, βeff={2:F3}, h1/B={3:F3}, ψn={4:F3} → Nu={5:F2}kN",
                        chordSteel.F, T, betaEff, h1 / D, psiN, nJointCapKn);
                }
            }

            result.Steps.Add(CreateStep(
                "TJ-02",
                "节点承载力",
                string.Format(CultureInfo.InvariantCulture, "支管{0}节点主管管壁塑性承载力验算", isBraceTension ? "轴拉" : "轴压"),
                jointClause,
                jointFormula,
                jointSub,
                braceAxialDesign,
                nJointCapKn,
                "kN",
                string.Format(CultureInfo.InvariantCulture, "{0} {1} 节点主导破坏模式承载力", isRhs ? "RHS 方管" : "CHS 圆管", jointShapeLabel)));

            // --- TJ-03: 主管管壁冲剪承载力验算 ---
            double nPunchCapKn;
            string punchClause;
            string punchFormula;
            string punchSub;

            if (!isRhs)
            {
                nPunchCapKn = 0.58 * chordSteel.F * Math.PI * d * T * ((1.0 + sinTheta) / (2.0 * sinTheta * sinTheta)) / 1000.0 / gammaRE;
                punchClause = "GB 50017-2017 13.2.2-6";
                punchFormula = "Np = 0.58·f·π·d·T·(1 + sinθ)/(2·sin²θ) / γRE";
                punchSub = string.Format(CultureInfo.InvariantCulture,
                    "f={0:F0}MPa, d={1:F1}mm, T={2:F1}mm, sinθ={3:F3} → Np={4:F2}kN",
                    chordSteel.F, d, T, sinTheta, nPunchCapKn);
            }
            else
            {
                double bep = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * d);
                nPunchCapKn = (0.58 * chordSteel.F * T / sinTheta) * (2.0 * h1 / sinTheta + 2.0 * bep) / 1000.0 / gammaRE;
                punchClause = "GB 50017-2017 13.3.2-6";
                punchFormula = "Np = (0.58·f·T/sinθ)·(2h1/sinθ + 2bep) / γRE";
                punchSub = string.Format(CultureInfo.InvariantCulture,
                    "f={0:F0}MPa, T={1:F1}mm, h1={2:F1}mm, bep={3:F1}mm → Np={4:F2}kN",
                    chordSteel.F, T, h1, bep, nPunchCapKn);
            }

            result.Steps.Add(CreateStep(
                "TJ-03",
                "冲剪承载力",
                "主管管壁冲剪破坏承载力验算",
                punchClause,
                punchFormula,
                punchSub,
                braceAxialDesign,
                nPunchCapKn,
                "kN",
                "当 β ≤ 1 - 1/γ 时主管管壁可能发生冲剪破坏"));

            // --- TJ-04: 支管有效截面承载力复核 ---
            double nBraceCapKn;
            string braceFormula;
            string braceSub;
            if (isRhs)
            {
                double beBrace = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * (chordSteel.F * T / Math.Max(1.0, braceSteel.F * t)) * d);
                double aEffBrace = Math.Max(1.0, t * (2.0 * h1 - 4.0 * t + 2.0 * beBrace));
                nBraceCapKn = aEffBrace * braceSteel.F / 1000.0 / gammaRE;
                braceFormula = "N_eff = f1·t·(2h1 - 4t + 2be) / γRE";
                braceSub = string.Format(CultureInfo.InvariantCulture,
                    "be={0:F1}mm, Aeff={1:F0}mm², f1={2:F0}MPa → Neff={3:F2}kN",
                    beBrace, aEffBrace, braceSteel.F, nBraceCapKn);
            }
            else
            {
                nBraceCapKn = aBrace * braceSteel.F / 1000.0 / gammaRE;
                braceFormula = "Nb = A1·f1 / γRE";
                braceSub = string.Format(CultureInfo.InvariantCulture,
                    "A1={0:F0}mm², f1={1:F0}MPa → Nb={2:F2}kN",
                    aBrace, braceSteel.F, nBraceCapKn);
            }

            result.Steps.Add(CreateStep(
                "TJ-04",
                "支管强度",
                "支管相贯端有效截面轴向承载力验算",
                "GB 50017-2017 13.3.2 / 6.1.1",
                braceFormula,
                braceSub,
                braceAxialDesign,
                nBraceCapKn,
                "kN",
                isRhs ? "计入方管支管有效宽度 be 折减" : "校核圆管支管全截面轴向承载力"));

            // --- TJ-05: 相贯焊缝有效长度承载力验算 ---
            double lWeldGross;
            double lWeldEff;
            if (!isRhs)
            {
                lWeldGross = Math.PI * d * (1.0 + 1.0 / sinTheta) * 0.5;
                double psiW = Math.Min(1.0, 2.0 / 3.0 + 1.0 / (3.0 * Math.Max(0.2, beta)));
                lWeldEff = lWeldGross * psiW;
            }
            else
            {
                double beWeld = Math.Min(d, (10.0 / Math.Max(1.0, D / T)) * (chordSteel.F * T / Math.Max(1.0, braceSteel.F * t)) * d);
                lWeldGross = 2.0 * (h1 / sinTheta + d);
                lWeldEff = 2.0 * h1 / sinTheta + 2.0 * beWeld;
            }

            double heWeld = input.IsFlangeFullPenetrationWeld ? t : 0.7 * Math.Max(6.0, input.FlangeFilletLegMm);
            double weldStrength = input.IsFlangeFullPenetrationWeld ? ftw : ffw;
            double nWeldCapKn = lWeldEff * heWeld * weldStrength / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "TJ-05",
                "相贯焊缝",
                "支管-主管相贯焊缝有效长度承载力验算",
                "GB 50017-2017 13.2.5 / GB 50661-2011",
                "Nw = lwe·he·fw / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Lw,gross={0:F1}mm, lwe={1:F1}mm, he={2:F1}mm, fw={3:F0}MPa → Nw={4:F2}kN",
                    lWeldGross, lWeldEff, heWeld, weldStrength, nWeldCapKn),
                braceAxialDesign,
                nWeldCapKn,
                "kN",
                input.IsFlangeFullPenetrationWeld ? "全周相贯坡口全熔透焊缝" : "全周相贯角焊缝/部分熔透坡口焊缝"));

            // --- 零件清单（直接相贯焊接无螺栓，输出节点加强环板/相贯区展开示意板件） ---
            if (input.HasColumnWebStiffener)
            {
                double ringT = Math.Max(T, input.ColumnStiffenerThicknessMm);
                double ringW = Math.Max(60.0, D * 0.25);
                double ringL = isRhs ? 2.0 * (D + H0) : Math.PI * (D + ringT);
                result.PlateParts.Add(CreateRectPlatePart("PL-RING", "主管相贯区外包加强环板", input.MainSteelGrade, ringT, ringW, ringL, 1, new List<BoltHole2D>()));
            }
            else
            {
                // 输出主管节点区局部套管/加劲衬板示意（若无外加劲环则记录相贯口工艺坡口封板参考量=0件不计重，或计入主管节点段加强衬环）
                double collarL = Math.Max(200.0, d / sinTheta + 100.0);
                result.PlateParts.Add(CreateRectPlatePart("PL-NOD", "主管节点区相贯加工展开段（参考）", input.MainSteelGrade, T, isRhs ? D : Math.Round(Math.PI * D, 1), collarL, 1, new List<BoltHole2D>()));
            }
        }

        // =========================================================================
        // 6. 埋入式/插入式钢柱脚 (ColumnBaseEmbedded)
        // =========================================================================
        private static void CalculateColumnBaseEmbedded(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 400, 400, 14, 22);
            double hc = col.H;
            double bc = col.B;

            double he = input.EmbeddedDepthMm > 0.0 ? input.EmbeddedDepthMm : 900.0;
            double cover = input.EmbeddedConcreteCoverMm > 0.0 ? input.EmbeddedConcreteCoverMm : 250.0;
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            double ft = GetConcreteFtMpa(input.ConcreteGrade);
            double ec = GetConcreteEcMpa(input.ConcreteGrade);

            double tb = Math.Max(16.0, input.PlateThicknessMm > 0.0 ? input.PlateThicknessMm : 20.0);
            double bb = Math.Max(bc + 100.0, input.PlateWidthMm > 0.0 ? input.PlateWidthMm : bc + 140.0);
            double lb = Math.Max(hc + 100.0, input.PlateHeightMm > 0.0 ? input.PlateHeightMm : hc + 140.0);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tb);

            double mAbs = Math.Abs(input.MomentKnM);
            double vAbs = Math.Abs(input.ShearKn);
            double nComp = Math.Max(0.0, -input.AxialKn); // AxialKn 负为受压
            double nTens = Math.Max(0.0, input.AxialKn);  // AxialKn 正为受拉

            // --- EB-01: 埋入深度 he 与柱截面高度 hc 比值校核 ---
            double minRatio = input.SeismicIntensity >= 6 ? 2.5 : 2.0;
            double heMin = minRatio * hc;

            result.Steps.Add(CreateStep(
                "EB-01",
                "埋深构造",
                "柱脚埋入深度 he 与柱高 hc 比值校核",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.2",
                "he ≥ αe·hc（非抗震 αe=2.0，抗震设防 αe=2.5）",
                string.Format(CultureInfo.InvariantCulture,
                    "hc={0:F0}mm, 规范最小埋深 he,min={1:F1}×{0:F0}={2:F0}mm, 实际埋深 he={3:F0}mm (he/hc={4:F2})",
                    hc, minRatio, heMin, he, he / Math.Max(1.0, hc)),
                heMin,
                he,
                "mm",
                input.SeismicIntensity >= 6 ? "抗震设防区 H 型钢柱埋入深度不应小于 2.5hc" : "非抗震区埋入深度不应小于 2.0hc"));

            // --- EB-02: 埋入段混凝土侧向承压受弯承载力 Mu 验算 ---
            // JGJ 99-2015 第 8.6.3 条：Mu = 0.25·fc·bc·he² / γRE
            double muKnM = 0.25 * fc * bc * he * he / 1e6 / gammaRE;
            double mDemand = gamma0 * mAbs;

            result.Steps.Add(CreateStep(
                "EB-02",
                "埋入受弯",
                "埋入段混凝土侧向承压受弯承载力 Mu 验算",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.3-1",
                "Md = γ0·M ≤ Mu = 0.25·fc·bc·he² / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "fc={0:F1}MPa({1}), bc={2:F0}mm, he={3:F0}mm → Mu={4:F2}kN·m; Md={5:F2}kN·m",
                    fc, input.ConcreteGrade, bc, he, muKnM, mDemand),
                mDemand,
                muKnM,
                "kN·m",
                "埋入段钢柱翼缘上下两侧混凝土形成侧向承压力偶抵抗柱底弯矩"));

            // --- EB-03: 埋入段混凝土侧向抗剪与防劈裂承载力 Vu 验算 ---
            double vuBearing = 0.45 * fc * bc * he / 1000.0 / gammaRE;
            double vuSplit = 1.75 * ft * (bc + 2.0 * cover) * he / 1000.0 / gammaRE;
            double vuKn = Math.Min(vuBearing, vuSplit);
            double vDemand = gamma0 * vAbs;

            result.Steps.Add(CreateStep(
                "EB-03",
                "埋入抗剪",
                "埋入段混凝土侧向抗剪与保护层防冲切承载力 Vu 验算",
                "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.3-2",
                "Vd = γ0·V ≤ Vu = min(0.45·fc·bc·he, 1.75·ft·(bc + 2c)·he) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Vu,bear={0:F1}kN, Vu,split={1:F1}kN (ft={2:F2}MPa, c={3:F0}mm) → Vu={4:F1}kN; Vd={5:F1}kN",
                    vuBearing, vuSplit, ft, cover, vuKn, vDemand),
                vDemand,
                vuKn,
                "kN",
                vuSplit < vuBearing ? "混凝土保护层防冲切/防劈裂起控制作用" : "混凝土侧向局部承压抗剪起控制作用"));

            // --- EB-04: 柱底端板轴压混凝土局部承压验算 ---
            double ab = bb * lb;
            double fdnW = Math.Max(bb + 2.0 * cover, input.FoundationWidthMm);
            double fdnL = Math.Max(lb + 2.0 * cover, input.FoundationLengthMm);
            double aFdn = fdnW * fdnL;
            double betaL = Math.Min(2.0, Math.Sqrt(aFdn / Math.Max(1.0, ab)));
            double sigmaConc = gamma0 * nComp * 1e3 / Math.Max(1.0, ab);
            double allowConc = betaL * fc / gammaRE;

            result.Steps.Add(CreateStep(
                "EB-04",
                "局部承压",
                "柱底端板轴压混凝土局部承压验算",
                "GB 50017-2017 12.7.2 / GB 50010 6.6.1",
                "σc = γ0·Nc / (Bb·Lb) ≤ βl·fc / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Nc={0:F1}kN, Ab={1:F0}×{2:F0}={3:F0}mm², βl={4:F2} → σc={5:F2}MPa ≤ {6:F2}MPa",
                    nComp, bb, lb, ab, betaL, sigmaConc, allowConc),
                sigmaConc,
                allowConc,
                "MPa",
                "复核埋入式柱脚底部安装端板对基础混凝土的局部承压"));

            // --- EB-05: 柱底安装端板厚度抗弯验算 ---
            double cant = Math.Max(20.0, Math.Max((bb - bc) * 0.5, (lb - hc) * 0.5));
            double mPlate = 0.5 * sigmaConc * cant * cant; // N·mm/mm
            double mPlateCap = tb * tb * plateSteel.F / 6.0 / gammaRE;

            result.Steps.Add(CreateStep(
                "EB-05",
                "底板抗弯",
                "柱底安装端板悬臂抗弯承载力验算",
                "GB 50017-2017 12.7.2",
                "m = 0.5·σc·c² ≤ tb²·f / (6·γRE)",
                string.Format(CultureInfo.InvariantCulture,
                    "σc={0:F2}MPa, 挑出 c={1:F1}mm, tb={2:F1}mm → m={3:F0}N·mm/mm ≤ {4:F0}N·mm/mm",
                    sigmaConc, cant, tb, mPlate, mPlateCap),
                mPlate,
                mPlateCap,
                "N·mm/mm",
                "验算柱底定位端板在基底反力作用下的悬臂弯矩"));

            // --- EB-06: 埋入段抗剪栓钉传力与防冲切验算 ---
            // 按 JGJ 99-2015 第 8.6.4 条：埋入段柱翼缘外侧布置 Φ19 抗剪栓钉，间距 ≤ 200mm
            double studDia = 19.0;
            double aStud = Math.PI * studDia * studDia * 0.25;
            double fuStud = 400.0;
            double nvcStud = Math.Min(0.43 * aStud * Math.Sqrt(ec * fc), 0.7 * aStud * fuStud) / 1000.0 / gammaRE;
            int studRows = Math.Max(3, (int)Math.Floor((he - 150.0) / 180.0) + 1);
            int totalStuds = studRows * 2 * 2; // 两翼缘外侧，每侧 2 列
            double studTotalCapKn = totalStuds * nvcStud;
            // 栓钉需可靠传递受拉轴力或至少 30% 柱轴压力（与混凝土协同工作）
            double studDemandKn = gamma0 * Math.Max(nTens, 0.30 * nComp);

            result.Steps.Add(CreateStep(
                "EB-06",
                "抗剪栓钉",
                "埋入段柱翼缘抗剪栓钉（Φ19）传力与抗拔验算",
                "GB 50017-2017 14.3.1 / JGJ 99-2015 8.6.4",
                "Nstud = γ0·max(Nt, 0.30Nc) ≤ n_stud·min(0.43As√(Ec·fc), 0.7As·fu) / γRE",
                string.Format(CultureInfo.InvariantCulture,
                    "Φ19栓钉共 {0} 颗({1}排×2列×2翼缘), 单颗 Nvc={2:F2}kN → 总承载力={3:F1}kN; 需求={4:F1}kN",
                    totalStuds, studRows, nvcStud, studTotalCapKn, studDemandKn),
                studDemandKn,
                studTotalCapKn,
                "kN",
                "埋入段柱翼缘外侧焊接圆柱头栓钉，保证钢柱与基础混凝土可靠粘结抗拔防冲切"));

            // --- 零件与锚栓清单 ---
            int anchorDia = Math.Max(20, input.AnchorBoltDiameterMm);
            int anchorCount = Math.Max(4, input.AnchorBoltCount);
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(anchorDia, true);

            double hx = Math.Max(45.0, (bb - bc) * 0.25);
            double hy = Math.Max(45.0, (lb - hc) * 0.25);
            var bpHoles = new List<BoltHole2D>
            {
                new BoltHole2D(Math.Round(hx, 1), Math.Round(hy, 1), anchor.HoleDiameterMm, "A1"),
                new BoltHole2D(Math.Round(bb - hx, 1), Math.Round(hy, 1), anchor.HoleDiameterMm, "A2"),
                new BoltHole2D(Math.Round(bb - hx, 1), Math.Round(lb - hy, 1), anchor.HoleDiameterMm, "A3"),
                new BoltHole2D(Math.Round(hx, 1), Math.Round(lb - hy, 1), anchor.HoleDiameterMm, "A4")
            };
            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "埋入式柱脚底部安装端板", input.PlateSteelGrade, tb, bb, lb, 1, bpHoles));

            double topStiffT = Math.Max(12.0, input.ColumnStiffenerThicknessMm);
            double topStiffW = Math.Max(40.0, (bc - col.Tw) * 0.5 - 5.0);
            double topStiffL = Math.Max(100.0, hc - 2.0 * col.Tf);
            result.PlateParts.Add(CreateRectPlatePart("PL-ST", "埋入段顶面处柱水平加劲肋", input.MainSteelGrade, topStiffT, topStiffW, topStiffL, 2, new List<BoltHole2D>()));

            int anchorLen = (int)(Math.Ceiling(Math.Max(350.0, input.AnchorEmbedDepthMm > 0.0 ? input.AnchorEmbedDepthMm : 450.0) / 50.0) * 50.0);
            double anchorUnitW = BoltCatalogService.ComputeUnitWeightKg(anchor, anchorLen);
            result.BoltBillItems.Add(new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "M{0}×{1} 定位锚栓 ({2})", anchor.DiameterMm, anchorLen, input.AnchorBoltGrade),
                Standard = anchor.Standard,
                Grade = input.AnchorBoltGrade,
                DiameterMm = anchor.DiameterMm,
                HoleDiameterMm = anchor.HoleDiameterMm,
                LengthMm = anchorLen,
                GripThicknessMm = Math.Round(tb, 1),
                Quantity = anchorCount,
                UnitWeightKg = anchorUnitW,
                TotalWeightKg = Math.Round(anchorUnitW * anchorCount, 3)
            });
        }

        // =========================================================================
        // 通用力学计算与零件几何辅助方法
        // =========================================================================
        private sealed class BoltCapacityInfo
        {
            public double ShearCapacityKn { get; set; }
            public double TensionCapacityKn { get; set; }
            public double PreloadKn { get; set; }
            public double Mu { get; set; }
            public double K1 { get; set; }
            public double K2 { get; set; }
            public string ShearClause { get; set; } = string.Empty;
            public string ShearDetail { get; set; } = string.Empty;
        }

        private static BoltCapacityInfo ComputeSingleBoltCapacity(
            ConnectionDesignInput input,
            BoltCatalogItem bolt,
            SteelGrade bearingSteelGrade,
            double sumTBearingMm,
            int frictionFaces,
            double gammaRE)
        {
            int nf = Math.Max(1, frictionFaces);
            BoltStrengthValues bs = SteelMaterialTable.GetBoltStrength(input.BoltGrade, input.BoltKind, bearingSteelGrade);
            double preload = BoltCatalogService.GetPreloadKn(bolt, input.BoltGrade);
            double mu = SteelMaterialTable.GetFrictionCoefficient(input.SurfaceTreatment, bearingSteelGrade);
            double k1 = 1.0;
            double k2 = 1.0;

            double ntb;
            double nvb;
            string clause;
            string detail;

            if (input.BoltKind == BoltConnectionKind.HighStrengthFriction)
            {
                if (preload <= 0.0) preload = bolt.Preload10_9Kn;
                nvb = 0.9 * k1 * k2 * nf * mu * preload / gammaRE;
                ntb = 0.8 * preload / gammaRE;
                clause = "GB 50017-2017 11.4.2-1";
                detail = string.Format(CultureInfo.InvariantCulture, "nf={0}, μ={1:F2}, P={2:F0}kN", nf, mu, preload);
            }
            else
            {
                double nvShear = nf * Math.PI * bolt.DiameterMm * bolt.DiameterMm * 0.25 * bs.Fvb / 1000.0 / gammaRE;
                double nvBear = bolt.DiameterMm * Math.Max(1.0, sumTBearingMm) * bs.Fcb / 1000.0 / gammaRE;
                nvb = Math.Min(nvShear, nvBear);
                ntb = bolt.EffectiveAreaMm2 * bs.Ftb / 1000.0 / gammaRE;
                clause = "GB 50017-2017 11.4.3";
                detail = string.Format(CultureInfo.InvariantCulture, "Nvb,s={0:F2}kN, Ncb={1:F2}kN (Σt={2:F1}mm)", nvShear, nvBear, sumTBearingMm);
            }

            return new BoltCapacityInfo
            {
                ShearCapacityKn = nvb,
                TensionCapacityKn = ntb,
                PreloadKn = preload,
                Mu = mu,
                K1 = k1,
                K2 = k2,
                ShearClause = clause,
                ShearDetail = detail
            };
        }

        private static List<double> BuildEndPlateBoltRowYs(
            double hp,
            double beamH,
            double beamTf,
            double extTop,
            double extBot,
            int rows,
            double pitchInput,
            double endDistInput,
            bool isExtended)
        {
            var ys = new List<double>();
            double endDist = Math.Max(35.0, endDistInput > 0.0 ? endDistInput : 40.0);
            double pitch = Math.Max(60.0, pitchInput > 0.0 ? pitchInput : 75.0);

            if (isExtended && rows >= 4 && extBot >= 55.0)
            {
                // 下外伸排 + 下翼缘内侧排 + 上翼缘内侧排 + 上外伸/内部均匀排
                double yBotOut = Math.Max(endDist, extBot * 0.5);
                double yBotIn = extBot + beamTf + Math.Max(40.0, pitch * 0.65);
                double yTopIn = hp - extTop - beamTf - Math.Max(40.0, pitch * 0.65);
                double yTopOut = extTop >= 55.0 ? hp - Math.Max(endDist, extTop * 0.5) : yTopIn - pitch;

                ys.Add(yBotOut);
                ys.Add(yBotIn);
                int midCount = rows - 4;
                if (midCount > 0)
                {
                    double step = (yTopIn - yBotIn) / (midCount + 1);
                    for (int i = 1; i <= midCount; i++)
                        ys.Add(yBotIn + i * step);
                }
                ys.Add(yTopIn);
                ys.Add(yTopOut);
                ys.Sort();
                return ys;
            }

            double usable = Math.Max(1.0, hp - 2.0 * endDist);
            double stepY = rows > 1 ? usable / (rows - 1) : 0.0;
            for (int i = 0; i < rows; i++)
                ys.Add(endDist + i * stepY);
            return ys;
        }

        private static List<BoltHole2D> BuildSymmetricSpliceHoles(
            double width,
            double length,
            int rowsPerSide,
            int cols,
            double pitch,
            double gauge,
            double gap,
            double endDist,
            double holeDia,
            bool verticalSplice)
        {
            var holes = new List<BoltHole2D>();
            int idx = 1;
            if (verticalSplice)
            {
                double midY = length * 0.5;
                double startX = (width - (cols - 1) * gauge) * 0.5;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < rowsPerSide; r++)
                    {
                        double y = midY + side * (gap * 0.5 + endDist + r * pitch);
                        for (int c = 0; c < cols; c++)
                        {
                            double x = startX + c * gauge;
                            holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "B" + idx++));
                        }
                    }
                }
            }
            else
            {
                double midX = width * 0.5;
                double startY = (length - (rowsPerSide - 1) * pitch) * 0.5;
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int r = 0; r < rowsPerSide; r++)
                    {
                        double y = startY + r * pitch;
                        for (int c = 0; c < cols; c++)
                        {
                            double x = midX + side * (gap * 0.5 + endDist + c * gauge);
                            holes.Add(new BoltHole2D(Math.Round(x, 1), Math.Round(y, 1), holeDia, "W" + idx++));
                        }
                    }
                }
            }
            return holes;
        }

        private static List<BoltHole2D> BuildGridHoles(
            double width,
            double length,
            int rows,
            int cols,
            double pitch,
            double gauge,
            double holeDia,
            string prefix)
        {
            var holes = new List<BoltHole2D>();
            double startX = (width - (cols - 1) * gauge) * 0.5;
            double startY = (length - (rows - 1) * pitch) * 0.5;
            int idx = 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    holes.Add(new BoltHole2D(Math.Round(startX + c * gauge, 1), Math.Round(startY + r * pitch, 1), holeDia, prefix + idx++));
                }
            }
            return holes;
        }

        private static double GetConcreteFtMpa(string concreteGrade)
        {
            string g = (concreteGrade ?? "C30").Trim().ToUpperInvariant();
            switch (g)
            {
                case "C20": return 1.10;
                case "C25": return 1.27;
                case "C30": return 1.43;
                case "C35": return 1.57;
                case "C40": return 1.71;
                case "C45": return 1.80;
                case "C50": return 1.89;
                default: return 1.43;
            }
        }

        private static double GetConcreteEcMpa(string concreteGrade)
        {
            string g = (concreteGrade ?? "C30").Trim().ToUpperInvariant();
            switch (g)
            {
                case "C20": return 25500.0;
                case "C25": return 28000.0;
                case "C30": return 30000.0;
                case "C35": return 31500.0;
                case "C40": return 32500.0;
                case "C45": return 33500.0;
                case "C50": return 34500.0;
                default: return 30000.0;
            }
        }

        private static ConnectionPlatePart CreateRectPlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity,
            List<BoltHole2D> holes)
        {
            var outline = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(widthMm, 1), 0.0),
                new Point2D(Math.Round(widthMm, 1), Math.Round(lengthMm, 1)),
                new Point2D(0.0, Math.Round(lengthMm, 1))
            };
            return CreatePolygonPlatePart(mark, role, grade, thicknessMm, widthMm, lengthMm, quantity, outline, holes);
        }

        private static ConnectionPlatePart CreateTrianglePlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity)
        {
            var outline = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(widthMm, 1), 0.0),
                new Point2D(0.0, Math.Round(lengthMm, 1))
            };
            return CreatePolygonPlatePart(mark, role, grade, thicknessMm, widthMm, lengthMm, quantity, outline, new List<BoltHole2D>());
        }

        private static ConnectionPlatePart CreatePolygonPlatePart(
            string mark,
            string role,
            SteelGrade grade,
            double thicknessMm,
            double widthMm,
            double lengthMm,
            int quantity,
            List<Point2D> outline,
            List<BoltHole2D> holes)
        {
            double polyArea = ComputePolygonAreaMm2(outline);
            double grossAreaSingle = polyArea > 0.0 ? polyArea : widthMm * lengthMm;
            double holesArea = holes != null ? holes.Sum(h => Math.PI * h.DiameterMm * h.DiameterMm * 0.25) : 0.0;
            double netAreaSingle = Math.Max(0.0, grossAreaSingle - holesArea);

            double grossWeightTotal = grossAreaSingle * thicknessMm * SteelDensityKgPerMm3 * quantity;
            double netWeightTotal = netAreaSingle * thicknessMm * SteelDensityKgPerMm3 * quantity;

            return new ConnectionPlatePart
            {
                PartMark = mark,
                Role = role,
                SteelGrade = grade,
                ThicknessMm = Math.Round(thicknessMm, 1),
                WidthMm = Math.Round(widthMm, 1),
                LengthMm = Math.Round(lengthMm, 1),
                Quantity = quantity,
                NetAreaMm2 = Math.Round(netAreaSingle, 1),
                GrossWeightKg = Math.Round(grossWeightTotal, 3),
                NetWeightKg = Math.Round(netWeightTotal, 3),
                Holes = holes ?? new List<BoltHole2D>(),
                OutlinePolygon = outline ?? new List<Point2D>()
            };
        }

        private static double ComputePolygonAreaMm2(List<Point2D> pts)
        {
            if (pts == null || pts.Count < 3) return 0.0;
            double sum = 0.0;
            for (int i = 0; i < pts.Count; i++)
            {
                Point2D p1 = pts[i];
                Point2D p2 = pts[(i + 1) % pts.Count];
                sum += p1.X * p2.Y - p2.X * p1.Y;
            }
            return Math.Abs(sum) * 0.5;
        }

        private static ConnectionBoltBillItem CreateStructuralBoltBillItem(
            BoltCatalogItem bolt,
            BoltGrade grade,
            double gripThicknessMm,
            int quantity)
        {
            int lengthMm = BoltCatalogService.ComputeStandardBoltLengthMm(bolt, gripThicknessMm);
            double unitWeight = BoltCatalogService.ComputeUnitWeightKg(bolt, lengthMm);
            return new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "M{0}×{1} ({2})", bolt.DiameterMm, lengthMm, grade),
                Standard = bolt.Standard,
                Grade = grade,
                DiameterMm = bolt.DiameterMm,
                HoleDiameterMm = bolt.HoleDiameterMm,
                LengthMm = lengthMm,
                GripThicknessMm = Math.Round(gripThicknessMm, 1),
                Quantity = quantity,
                UnitWeightKg = unitWeight,
                TotalWeightKg = Math.Round(unitWeight * quantity, 3)
            };
        }

        private static CalculationStep CreateStep(
            string stepId,
            string category,
            string name,
            string clauseRef,
            string formula,
            string substitution,
            double demand,
            double capacity,
            string unit,
            string remark)
        {
            double ratio = capacity > 1e-9 ? demand / capacity : (demand > 1e-9 ? 9.999 : 0.0);
            CheckSeverity status = ratio <= 1.0 + 1e-9 ? CheckSeverity.Pass : CheckSeverity.Fail;
            return new CalculationStep
            {
                StepId = stepId,
                Category = category,
                Name = name,
                ClauseReference = clauseRef,
                Formula = formula,
                Substitution = substitution,
                DemandValue = Math.Round(demand, 3),
                CapacityValue = Math.Round(capacity, 3),
                Unit = unit,
                UtilizationRatio = Math.Round(ratio, 4),
                Status = status,
                Remark = remark
            };
        }

        private static SectionProfile EnsureSection(SectionProfile profile, double defH, double defB, double defTw, double defTf)
        {
            if (profile != null && profile.H > 0.0 && profile.B > 0.0 && profile.Tw > 0.0 && profile.Tf > 0.0)
                return profile;

            return new SectionProfile
            {
                Name = profile != null && !string.IsNullOrWhiteSpace(profile.Name)
                    ? profile.Name
                    : string.Format(CultureInfo.InvariantCulture, "H{0}x{1}x{2}x{3}", defH, defB, defTw, defTf),
                H = profile != null && profile.H > 0.0 ? profile.H : defH,
                B = profile != null && profile.B > 0.0 ? profile.B : defB,
                Tw = profile != null && profile.Tw > 0.0 ? profile.Tw : defTw,
                Tf = profile != null && profile.Tf > 0.0 ? profile.Tf : defTf
            };
        }

        private static double SafeDiv(double num, double den)
        {
            if (Math.Abs(den) <= 1e-9) return num > 1e-9 ? 9.999 : 0.0;
            return num / den;
        }

        private static void FinalizeResult(
            ConnectionDesignInput input,
            ConnectionCalculationResult result,
            double gamma0,
            double gammaRE)
        {
            result.TotalPlateWeightKg = Math.Round(result.PlateParts.Sum(p => p.GrossWeightKg), 3);
            result.TotalBoltWeightKg = Math.Round(result.BoltBillItems.Sum(b => b.TotalWeightKg), 3);
            result.RecommendedBoltLengthMm = result.BoltBillItems.Count > 0 ? result.BoltBillItems[0].LengthMm : 0;

            if (result.Steps.Count > 0)
            {
                CalculationStep governing = result.Steps.OrderByDescending(s => s.UtilizationRatio).First();
                result.MaxUtilizationRatio = Math.Round(governing.UtilizationRatio, 4);
                result.IsStrengthSafe = result.Steps.All(s => s.Status != CheckSeverity.Fail);
                result.SummaryConclusion = string.Format(
                    CultureInfo.InvariantCulture,
                    "节点 {0}（{1}）共完成 {2} 项规范验算，最大应力比 {3:F3}（控制项：{4} {5}），验算结论：{6}；钢板总重 {7:F2} kg，螺栓总重 {8:F2} kg。",
                    input.ConnectionId,
                    GetConnectionTypeDisplayName(input.ConnectionType),
                    result.Steps.Count,
                    result.MaxUtilizationRatio,
                    governing.StepId,
                    governing.Name,
                    result.IsStrengthSafe ? "全部满足规范要求" : "存在超限项，需调整节点参数",
                    result.TotalPlateWeightKg,
                    result.TotalBoltWeightKg);
            }
            else
            {
                result.MaxUtilizationRatio = 0.0;
                result.IsStrengthSafe = true;
                result.SummaryConclusion = "未生成验算步骤。";
            }

            SteelStrengthValues plateS = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, input.PlateThicknessMm);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            result.MaterialSummary["节点编号"] = input.ConnectionId ?? string.Empty;
            result.MaterialSummary["节点类型"] = GetConnectionTypeDisplayName(input.ConnectionType);
            result.MaterialSummary["主构件截面"] = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", input.MainSection != null ? input.MainSection.Name : "-", input.MainSteelGrade);
            result.MaterialSummary["次构件截面"] = string.Format(CultureInfo.InvariantCulture, "{0} ({1})", input.SecondarySection != null ? input.SecondarySection.Name : "-", input.SecondarySteelGrade);
            result.MaterialSummary["连接板材"] = string.Format(CultureInfo.InvariantCulture, "{0} (f={1:F0}MPa, fv={2:F0}MPa)", input.PlateSteelGrade, plateS.F, plateS.Fv);
            result.MaterialSummary["焊缝材料"] = string.Format(CultureInfo.InvariantCulture, "{0} (ffw={1:F0}MPa, {2})", input.WeldElectrode, ffw, input.WeldQualityGrade);
            result.MaterialSummary["重要性/抗震系数"] = string.Format(CultureInfo.InvariantCulture, "γ0={0:F2}, γRE={1:F2}", gamma0, gammaRE);
            result.MaterialSummary["钢板零件汇总"] = string.Format(CultureInfo.InvariantCulture, "{0} 项 / {1} 件，毛重 {2:F2} kg", result.PlateParts.Count, result.PlateParts.Sum(p => p.Quantity), result.TotalPlateWeightKg);
            result.MaterialSummary["螺栓连接副汇总"] = string.Format(CultureInfo.InvariantCulture, "{0} 套，总重 {1:F2} kg", result.BoltBillItems.Sum(b => b.Quantity), result.TotalBoltWeightKg);
        }

        // =========================================================================
        // 7~26. 新增 20 类深化节点工程计算引擎（IDs 12..31）
        // =========================================================================

        private static ConnectionBoltBillItem CreateAnchorBillItem(BoltCatalogItem anchor, BoltGrade grade, double embedDepthMm, int quantity)
        {
            int len = Math.Max(300, (int)(Math.Ceiling((embedDepthMm + 120.0) / 50.0) * 50.0));
            double unitW = BoltCatalogService.ComputeUnitWeightKg(anchor, len);
            return new ConnectionBoltBillItem
            {
                Specification = string.Format(CultureInfo.InvariantCulture, "锚栓 M{0}×{1} ({2})", anchor.DiameterMm, len, grade),
                Standard = string.IsNullOrWhiteSpace(anchor.Standard) ? "GB/T 799-2020" : anchor.Standard,
                Grade = grade,
                DiameterMm = anchor.DiameterMm,
                HoleDiameterMm = anchor.HoleDiameterMm,
                LengthMm = len,
                GripThicknessMm = Math.Round(embedDepthMm, 1),
                Quantity = quantity,
                UnitWeightKg = unitW,
                TotalWeightKg = Math.Round(unitW * quantity, 3)
            };
        }

        private static List<Point2D> BuildCirclePolygon(double cx, double cy, double radius, int segments = 36)
        {
            var pts = new List<Point2D>(segments);
            for (int i = 0; i < segments; i++)
            {
                double ang = 2.0 * Math.PI * i / segments;
                pts.Add(new Point2D(Math.Round(cx + radius * Math.Cos(ang), 2), Math.Round(cy + radius * Math.Sin(ang), 2)));
            }
            return pts;
        }

        // 12: 梁柱平齐端板节点 (BeamColumnFlushEndPlate)
        private static void CalculateBeamColumnFlushEndPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            SectionProfile beam = EnsureSection(input.SecondarySection, 400, 200, 8, 13);
            double tp = Math.Max(14.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 20.0);
            double bp = Math.Max(beam.B + 20.0, input.PlateWidthMm);
            double hp = Math.Max(beam.H + 20.0, input.PlateHeightMm > 0 ? Math.Min(input.PlateHeightMm, beam.H + 40.0) : beam.H + 20.0);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int totalBolts = rows * cols;
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0 ? input.BoltGaugeMm : 110.0, bp - 2.0 * Math.Max(35.0, input.EdgeDistanceMm)));

            List<double> rowYs = BuildEndPlateBoltRowYs(hp, beam.H, beam.Tf, 10.0, 10.0, rows, input.BoltPitchMm, input.EndDistanceMm, false);
            double yComp = 10.0 + beam.Tf * 0.5;
            double sumHi2 = 0.0, hMax = 0.0;
            foreach (double y in rowYs)
            {
                double hi = Math.Max(0.0, y - yComp);
                sumHi2 += cols * hi * hi;
                if (hi > hMax) hMax = hi;
            }
            if (sumHi2 < 1e-6) { hMax = Math.Max(1.0, beam.H - beam.Tf); sumHi2 = cols * hMax * hMax; }

            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            double nt1 = Math.Max(0.0, gamma0 * (momentAbs * 1e3 * hMax / sumHi2 + Math.Max(0.0, input.AxialKn) / totalBolts));
            double nv = gamma0 * shearAbs / totalBolts;
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);

            result.Steps.Add(CreateStep("FE-01", "螺栓连接", "平齐端板最不利受拉高强螺栓抗拉验算", "GB 51022-2015 10.2.10",
                "Nt1 = γ0·(M·h1/Σ(nc·hi²) + N/n) ≤ 0.8P/γRE",
                string.Format(CultureInfo.InvariantCulture, "M={0:F1}kN·m, h1={1:F1}mm, n={2} → Nt1={3:F2}kN ≤ {4:F2}kN", momentAbs, hMax, totalBolts, nt1, cap.TensionCapacityKn),
                nt1, cap.TensionCapacityKn, "kN", "平齐端板全部螺栓位于梁上下翼缘之间"));

            double combRatio = input.BoltKind == BoltConnectionKind.HighStrengthFriction
                ? Math.Max(SafeDiv(nv, Math.Max(0.0, 0.9 * cap.Mu * (cap.PreloadKn - 1.25 * nt1) / gammaRE)), SafeDiv(nt1, cap.TensionCapacityKn))
                : Math.Sqrt(Math.Pow(SafeDiv(nv, cap.ShearCapacityKn), 2) + Math.Pow(SafeDiv(nt1, cap.TensionCapacityKn), 2));
            result.Steps.Add(CreateStep("FE-02", "螺栓连接", "平齐端板高强螺栓拉剪联合作用验算", "GB 50017-2017 11.4.2-6",
                "拉剪联合应力比 ≤ 1.0",
                string.Format(CultureInfo.InvariantCulture, "Nv={0:F2}kN, Nt1={1:F2}kN → 联合比={2:F3}", nv, nt1, combRatio),
                combRatio, 1.0, "-", "复核端板摩擦面抗滑移与受拉联合作用"));

            double ef = Math.Max(35.0, (hp - rowYs[rowYs.Count - 1]) - beam.Tf * 0.5);
            double ew = Math.Max(25.0, (gauge - beam.Tw) * 0.5);
            double be = Math.Min(bp * 0.5, ew + Math.Max(30.0, (bp - gauge) * 0.5));
            double tReq = Math.Sqrt(6.0 * (ef * ew / Math.Max(1.0, ef + ew)) * nt1 * 1000.0 / Math.Max(1.0, be * plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("FE-03", "端板抗弯", "平齐端板抗弯厚度验算", "GB 51022-2015 10.2.11",
                "t_req = √[6·ef·ew·Nt1 / ((ef+ew)·be·f/γRE)] ≤ tp",
                string.Format(CultureInfo.InvariantCulture, "ef={0:F1}mm, ew={1:F1}mm, be={2:F1}mm → t_req={3:F2}mm ≤ tp={4:F1}mm", ef, ew, be, tReq, tp),
                tReq, tp, "mm", "平齐端板按三边/两边支承板复核弯曲厚度"));

            double hfW = Math.Max(6.0, input.WebFilletLegMm);
            double lwW = Math.Max(100.0, 2.0 * (beam.H - 2.0 * beam.Tf - 20.0));
            double tauW = gamma0 * shearAbs * 1e3 / (0.7 * hfW * lwW);
            result.Steps.Add(CreateStep("FE-04", "焊缝连接", "梁腹板与平齐端板双面角焊缝抗剪验算", "GB 50017-2017 11.2.2",
                "τf = γ0·V / (0.7·hf·lw) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → τf={2:F1}MPa ≤ {3:F1}MPa", hfW, lwW, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "梁翼缘与端板按全熔透或双面围焊连接"));

            var epHoles = new List<BoltHole2D>();
            double startX = (bp - (cols - 1) * gauge) * 0.5;
            int idx = 1;
            foreach (double y in rowYs)
                for (int c = 0; c < cols; c++)
                    epHoles.Add(new BoltHole2D(Math.Round(startX + c * gauge, 1), Math.Round(y, 1), d0, "B" + idx++));

            result.PlateParts.Add(CreateRectPlatePart("PL-EP", "梁柱平齐端板", input.PlateSteelGrade, tp, bp, hp, 1, epHoles));
            if (input.HasColumnWebStiffener)
            {
                double stW = Math.Max(60.0, (col.B - col.Tw) * 0.5 - 5.0);
                double stL = Math.Max(120.0, col.H - 2.0 * col.Tf);
                result.PlateParts.Add(CreateRectPlatePart("PL-CS", "柱腹板水平加劲肋", input.PlateSteelGrade, Math.Max(10.0, input.ColumnStiffenerThicknessMm), stW, stL, 4, new List<BoltHole2D>()));
            }
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + col.Tf, totalBolts));
        }

        // 13: 梁柱翼缘盖板刚接 (BeamColumnFlangePlateMoment)
        private static void CalculateBeamColumnFlangePlateMoment(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 350, 350, 12, 19);
            SectionProfile beam = EnsureSection(input.SecondarySection, 450, 200, 9, 14);
            double tfp = Math.Max(12.0, input.FlangeSplicePlateThicknessMm > 0 ? input.FlangeSplicePlateThicknessMm : beam.Tf + 2.0);
            double bfp = Math.Max(beam.B - 10.0, input.FlangeSplicePlateWidthMm > 0 ? input.FlangeSplicePlateWidthMm : beam.B);
            double twp = Math.Max(8.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 20.0) : 12.0);

            SteelStrengthValues fpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tfp);
            SteelStrengthValues wpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, twp);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.PlateSteelGrade, tfp, input.WeldQualityGrade);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int fRows = Math.Max(3, input.FlangeBoltRowsPerSide);
            int fCols = Math.Max(2, input.FlangeBoltColumns);
            int fBolts = fRows * fCols;
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0 ? input.BoltPitchMm : 75.0);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0 ? input.BoltGaugeMm : 100.0, bfp - 2.0 * 35.0));
            double endDist = Math.Max(d0 * 1.5, input.EndDistanceMm > 0 ? input.EndDistanceMm : 45.0);
            double lfp = Math.Max((fRows - 1) * pitch + 2.0 * endDist + 40.0, 320.0);

            double nfDesign = gamma0 * (Math.Abs(input.MomentKnM) * 1e3 / Math.Max(1.0, beam.H - beam.Tf) + Math.Abs(input.AxialKn) * 0.5);
            BoltCapacityInfo capFlg = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Min(beam.Tf, tfp), 1, gammaRE);
            double nfBoltCap = fBolts * capFlg.ShearCapacityKn;
            result.Steps.Add(CreateStep("FP-01", "翼缘盖板", "翼缘盖板高强螺栓抗剪/滑移承载力验算", capFlg.ShearClause,
                "Nf = γ0·(M/(H-tf) + |N|/2) ≤ nf_b·Nvb/γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F2}kN, nf_b={1}, Nvb/γRE={2:F2}kN → Ncap={3:F2}kN", nfDesign, fBolts, capFlg.ShearCapacityKn, nfBoltCap),
                nfDesign, nfBoltCap, "kN", "上下翼缘各设 1 块盖板承担弯矩拉压力"));

            double anFp = Math.Max(1.0, (bfp - fCols * d0) * tfp);
            double nfPlateCap = anFp * fpSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("FP-02", "翼缘盖板", "翼缘盖板净截面抗拉强度验算", "GB 50017-2017 6.1.1",
                "Nf ≤ (bfp - cf·d0)·tfp·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "An={0:F0}mm², f={1:F0}MPa → Nu={2:F2}kN", anFp, fpSteel.F, nfPlateCap),
                nfDesign, nfPlateCap, "kN", "复核盖板开孔净截面拉压强度"));

            double sigmaWeld = nfDesign * 1e3 / Math.Max(1.0, bfp * tfp);
            result.Steps.Add(CreateStep("FP-03", "焊缝连接", "翼缘盖板与柱翼缘全熔透坡口焊缝验算", "GB 50017-2017 11.2.1",
                "σw = Nf / (bfp·tfp) ≤ ftw / γRE",
                string.Format(CultureInfo.InvariantCulture, "σw={0:F1}MPa ≤ ftw/γRE={1:F1}MPa", sigmaWeld, ftw / gammaRE),
                sigmaWeld, ftw / gammaRE, "MPa", "翼缘盖板与柱翼缘工厂全熔透焊接"));

            int wRows = Math.Max(3, Math.Min(6, input.BoltRows));
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Min(beam.Tw, twp), 1, gammaRE);
            double vWebBoltCap = wRows * capWeb.ShearCapacityKn;
            result.Steps.Add(CreateStep("FP-04", "腹板剪力板", "腹板剪力板高强螺栓抗剪验算", capWeb.ShearClause,
                "Vd ≤ nw·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vd={0:F2}kN, nw={1} → Ncap={2:F2}kN", vDemand, wRows, vWebBoltCap),
                vDemand, vWebBoltCap, "kN", "腹板剪力板承担梁端竖向剪力"));

            double wpH = Math.Max((wRows - 1) * pitch + 2.0 * endDist, Math.Min(beam.H - 2.0 * beam.Tf - 30.0, 280.0));
            double wpW = Math.Max(110.0, input.PlateWidthMm > 0 ? Math.Min(input.PlateWidthMm, 160.0) : 120.0);
            double vWebPlateCap = Math.Max(1.0, (wpH - wRows * d0) * twp) * wpSteel.Fv / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("FP-05", "腹板剪力板", "腹板剪力板净截面抗剪验算", "GB 50017-2017 6.1.2",
                "Vd ≤ (hp - nw·d0)·twp·fv / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vu={0:F2}kN", vWebPlateCap),
                vDemand, vWebPlateCap, "kN", "校核腹板剪力板净截面抗剪强度"));

            // 切角梯形翼缘盖板（近柱端全宽，远端适度切角减轻应力集中）
            double tipNarrow = Math.Min(25.0, bfp * 0.12);
            var fpPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(bfp, 1), 0.0),
                new Point2D(Math.Round(bfp, 1), Math.Round(lfp - 40.0, 1)),
                new Point2D(Math.Round(bfp - tipNarrow, 1), Math.Round(lfp, 1)),
                new Point2D(Math.Round(tipNarrow, 1), Math.Round(lfp, 1)),
                new Point2D(0.0, Math.Round(lfp - 40.0, 1))
            };
            var fpHoles = BuildGridHoles(bfp, lfp, fRows, fCols, pitch, gauge, d0, "F");
            var fpPart = CreatePolygonPlatePart("PL-FLG", "梁柱翼缘连接盖板", input.PlateSteelGrade, tfp, bfp, lfp, 2, fpPoly, fpHoles);
            fpPart.ShapeKind = "Polygon";
            result.PlateParts.Add(fpPart);

            var wpHoles = BuildGridHoles(wpW, wpH, wRows, 1, pitch, 0.0, d0, "W");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "梁腹板剪力板", input.PlateSteelGrade, twp, wpW, wpH, 1, wpHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tfp + beam.Tf, 2 * fBolts));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, twp + beam.Tw, wRows));
        }

        // 14: 梁柱狗骨式削弱节点 (BeamColumnRbsDogbone)
        private static void CalculateBeamColumnRbsDogbone(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 400, 400, 14, 22);
            SectionProfile beam = EnsureSection(input.SecondarySection, 500, 200, 10, 16);
            SteelStrengthValues beamSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, beam.Tf);
            SteelStrengthValues colSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, col.Tw);
            double ftw = SteelMaterialTable.GetButtWeldTensionStrengthMpa(input.SecondarySteelGrade, beam.Tf, input.WeldQualityGrade);

            // RBS 狗骨削弱几何参数（GB 50017-2017 第 17.2.9 条 / JGJ 99-2015）
            double aRbs = Math.Round(0.60 * beam.B, 1);
            double bRbs = Math.Round(0.75 * beam.H, 1);
            double cRbs = Math.Round(0.22 * beam.B, 1); // 0.20~0.25 bf
            double bReduced = Math.Max(beam.B * 0.5, beam.B - 2.0 * cRbs);

            double h0 = Math.Max(1.0, beam.H - 2.0 * beam.Tf);
            double wpFull = beam.B * beam.Tf * (beam.H - beam.Tf) + beam.Tw * h0 * h0 * 0.25;
            double wpRbs = wpFull - 2.0 * cRbs * beam.Tf * (beam.H - beam.Tf);
            double mpFullKnM = wpFull * beamSteel.F / 1e6;
            double mpRbsKnM = wpRbs * beamSteel.F / 1e6 / gammaRE;
            double momentAbs = Math.Abs(input.MomentKnM);
            double mDemand = gamma0 * momentAbs;

            result.Steps.Add(CreateStep("RBS-01", "狗骨削弱", "梁翼缘狗骨削弱截面抗弯承载力验算", "GB 50017-2017 17.2.9 / JGJ 99",
                "Md ≤ Wp,RBS·f / γRE（a=0.6bf, b=0.75h, c=0.22bf）",
                string.Format(CultureInfo.InvariantCulture, "a={0:F0}mm, b={1:F0}mm, c={2:F1}mm, Wp,RBS/Wp={3:F3} → Mp,RBS={4:F1}kN·m", aRbs, bRbs, cRbs, wpRbs / Math.Max(1.0, wpFull), mpRbsKnM),
                mDemand, mpRbsKnM, "kN·m", "通过翼缘圆弧削弱使塑性铰外移至距柱面 a+b/2 处"));

            double sHinge = aRbs + bRbs * 0.5;
            double mFaceExp = mDemand + Math.Abs(input.ShearKn) * sHinge / 1000.0;
            double mColCap = 1.15 * mpFullKnM / gammaRE;
            result.Steps.Add(CreateStep("RBS-02", "强节点复核", "柱面预期弯矩与强连接承载力复核", "GB 50011-2010 8.2.8",
                "Mf = M_RBS + V·(a+b/2) ≤ 1.15·Mp / γRE",
                string.Format(CultureInfo.InvariantCulture, "sh={0:F0}mm, Mf={1:F1}kN·m ≤ {2:F1}kN·m", sHinge, mFaceExp, mColCap),
                mFaceExp, mColCap, "kN·m", "确保柱面全熔透焊缝在梁塑性铰充分发展前不脆断"));

            double sigmaFlangeWeld = mFaceExp * 1e6 / Math.Max(1.0, (beam.H - beam.Tf) * beam.B * beam.Tf);
            result.Steps.Add(CreateStep("RBS-03", "焊缝连接", "柱面梁翼缘全熔透坡口焊缝强度验算", "GB 50017-2017 11.2.1",
                "σw = Mf / ((H-tf)·B·tf) ≤ ftw / γRE",
                string.Format(CultureInfo.InvariantCulture, "σw={0:F1}MPa ≤ ftw/γRE={1:F1}MPa", sigmaFlangeWeld, ftw / gammaRE),
                sigmaFlangeWeld, ftw / gammaRE, "MPa", "一级全熔透坡口焊缝并设工艺过焊孔"));

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(18, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;
            int wRows = Math.Max(4, input.BoltRows);
            double twp = Math.Max(10.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 18.0) : 12.0);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Min(beam.Tw, twp), 1, gammaRE);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            result.Steps.Add(CreateStep("RBS-04", "腹板连接", "腹板剪力板高强螺栓抗剪验算", capWeb.ShearClause,
                "Vd ≤ nw·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vd={0:F1}kN, nw={1} → Ncap={2:F1}kN", vDemand, wRows, wRows * capWeb.ShearCapacityKn),
                vDemand, wRows * capWeb.ShearCapacityKn, "kN", "梁腹板与柱翼缘剪力板高强螺栓连接"));

            double vpPanel = 0.58 * colSteel.F * (col.H - 2.0 * col.Tf) * col.Tw / 1000.0 / gammaRE;
            double vPanelDemand = mFaceExp * 1e3 / Math.Max(1.0, beam.H - beam.Tf);
            result.Steps.Add(CreateStep("RBS-05", "节点域", "柱节点域腹板抗剪承载力验算", "GB 50017-2017 12.3.3",
                "Vp = Mf/(hb-tfb) ≤ (4/3)·fv·hc·twc / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vp={0:F1}kN ≤ Vp,cap={1:F1}kN", vPanelDemand, vpPanel),
                vPanelDemand, vpPanel, "kN", "超限时可在柱节点域增设贴焊补强板"));

            // 生成带狗骨圆弧削弱特征的翼缘下料示意零件（多边形逼近狗骨凹弧）
            double flgLen = aRbs + bRbs + 120.0;
            var rbsPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(beam.B, 1), 0.0),
                new Point2D(Math.Round(beam.B, 1), Math.Round(aRbs, 1)),
                new Point2D(Math.Round(beam.B - cRbs * 0.72, 1), Math.Round(aRbs + bRbs * 0.25, 1)),
                new Point2D(Math.Round(beam.B - cRbs, 1), Math.Round(aRbs + bRbs * 0.5, 1)),
                new Point2D(Math.Round(beam.B - cRbs * 0.72, 1), Math.Round(aRbs + bRbs * 0.75, 1)),
                new Point2D(Math.Round(beam.B, 1), Math.Round(aRbs + bRbs, 1)),
                new Point2D(Math.Round(beam.B, 1), Math.Round(flgLen, 1)),
                new Point2D(0.0, Math.Round(flgLen, 1)),
                new Point2D(0.0, Math.Round(aRbs + bRbs, 1)),
                new Point2D(Math.Round(cRbs * 0.72, 1), Math.Round(aRbs + bRbs * 0.75, 1)),
                new Point2D(Math.Round(cRbs, 1), Math.Round(aRbs + bRbs * 0.5, 1)),
                new Point2D(Math.Round(cRbs * 0.72, 1), Math.Round(aRbs + bRbs * 0.25, 1)),
                new Point2D(0.0, Math.Round(aRbs, 1))
            };
            var rbsPart = CreatePolygonPlatePart("PL-RBS", "狗骨式削弱梁翼缘加工段", input.SecondarySteelGrade, beam.Tf, beam.B, flgLen, 2, rbsPoly, new List<BoltHole2D>());
            rbsPart.ShapeKind = "SlottedEndPlate";
            result.PlateParts.Add(rbsPart);

            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0 ? input.BoltPitchMm : 75.0);
            double wpH = Math.Max((wRows - 1) * pitch + 90.0, 260.0);
            double wpW = 120.0;
            var wpHoles = BuildGridHoles(wpW, wpH, wRows, 1, pitch, 0.0, d0, "W");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "梁腹板剪力板", input.PlateSteelGrade, twp, wpW, wpH, 1, wpHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, twp + beam.Tw, wRows));
        }

        // 15: 铰接平板柱脚 (ColumnBasePinned)
        private static void CalculateColumnBasePinned(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 300, 300, 10, 15);
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 22.0);
            double bp = Math.Max(col.B + 80.0, input.PlateWidthMm);
            double lp = Math.Max(col.H + 80.0, input.PlateHeightMm);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            double nComp = gamma0 * Math.Abs(input.AxialKn);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double sigmaC = nComp * 1e3 / Math.Max(1.0, bp * lp);
            double allowFc = 1.25 * fc / gammaRE;
            result.Steps.Add(CreateStep("BP-01", "混凝土承压", "铰接柱脚基础混凝土局部受压验算", "GB 50017-2017 12.7.2",
                "σc = γ0·|N| / (Bp·Lp) ≤ βl·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "|N|={0:F1}kN, A={1:F0}×{2:F0}mm² → σc={3:F2}MPa ≤ {4:F2}MPa", nComp, bp, lp, sigmaC, allowFc),
                sigmaC, allowFc, "MPa", "铰接柱脚按轴心受压均匀分布基底反力计算"));

            double c1 = Math.Max(40.0, Math.Max((bp - col.B) * 0.5, (lp - col.H) * 0.5));
            double mCant = 0.5 * sigmaC * c1 * c1;
            double tReq = Math.Sqrt(6.0 * mCant / Math.Max(1.0, plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("BP-02", "底板抗弯", "铰接平板柱脚底板厚度验算", "GB 50017-2017 12.7.2",
                "t_req = √(3·σc·c1² / (f/γRE)) ≤ tp",
                string.Format(CultureInfo.InvariantCulture, "悬臂 c1={0:F1}mm, σc={1:F2}MPa → t_req={2:F2}mm ≤ tp={3:F1}mm", c1, sigmaC, tReq, tp),
                tReq, tp, "mm", "按柱翼缘外侧悬臂板段复核底板抗弯厚度"));

            double vFriction = 0.40 * Math.Max(0.0, -input.AxialKn) / gammaRE;
            int anchorCount = Math.Max(2, Math.Min(4, input.AnchorBoltCount > 0 ? input.AnchorBoltCount : 2));
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(Math.Max(20, input.AnchorBoltDiameterMm), true);
            double vAnchorCap = vFriction + anchorCount * 0.3 * anchor.EffectiveAreaMm2 * 140.0 / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BP-03", "抗剪复核", "铰接柱脚基底摩擦抗剪复核", "GB 50017-2017 12.7.3",
                "Vd ≤ μ·|N| + V_anc（μ=0.40）",
                string.Format(CultureInfo.InvariantCulture, "Vd={0:F1}kN, 摩擦抗剪={1:F1}kN → Vcap={2:F1}kN", vDemand, vFriction, vAnchorCap),
                vDemand, vAnchorCap, "kN", "柱脚底板与二次灌浆层摩擦力承担水平剪力"));

            double hf = Math.Max(6.0, input.FlangeFilletLegMm);
            double lw = 4.0 * col.B + 2.0 * (col.H - 2.0 * col.Tf);
            double tauW = Math.Sqrt(Math.Pow(nComp * 1e3 / Math.Max(1.0, 0.7 * hf * lw), 2) + Math.Pow(vDemand * 1e3 / Math.Max(1.0, 0.7 * hf * lw), 2));
            result.Steps.Add(CreateStep("BP-04", "焊缝连接", "钢柱底端与底板周边角焊缝验算", "GB 50017-2017 11.2.2",
                "τeq ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → τeq={2:F1}MPa ≤ {3:F1}MPa", hf, lw, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "柱底与底板全周双面角焊缝连接"));

            // 铰接柱脚锚栓居中靠近柱腹板轴线布置，减少转动约束
            var holes = new List<BoltHole2D>();
            double d0 = anchor.HoleDiameterMm;
            if (anchorCount == 2)
            {
                holes.Add(new BoltHole2D(Math.Round(bp * 0.5 - Math.Min(col.B * 0.35, 90.0), 1), Math.Round(lp * 0.5, 1), d0, "A1"));
                holes.Add(new BoltHole2D(Math.Round(bp * 0.5 + Math.Min(col.B * 0.35, 90.0), 1), Math.Round(lp * 0.5, 1), d0, "A2"));
            }
            else
            {
                holes = BuildGridHoles(bp, lp, 2, 2, Math.Min(col.H * 0.45, 140.0), Math.Min(col.B * 0.55, 160.0), d0, "A");
            }
            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "铰接柱脚底板", input.PlateSteelGrade, tp, bp, lp, 1, holes));
            result.BoltBillItems.Add(CreateAnchorBillItem(anchor, input.AnchorBoltGrade, Math.Max(400.0, input.AnchorEmbedDepthMm), anchorCount));
        }

        // 16: 外包式钢柱脚 (ColumnBaseEncased)
        private static void CalculateColumnBaseEncased(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 350, 350, 12, 19);
            double hEnc = Math.Max(2.0 * col.H, input.EmbeddedDepthMm > 0 ? input.EmbeddedDepthMm : 750.0);
            double cover = Math.Max(180.0, input.EmbeddedConcreteCoverMm > 0 ? input.EmbeddedConcreteCoverMm : 200.0);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            double ft = GetConcreteFtMpa(input.ConcreteGrade);
            double tp = Math.Max(20.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 24.0);
            double bp = Math.Max(col.B + 120.0, input.PlateWidthMm);
            double lp = Math.Max(col.H + 120.0, input.PlateHeightMm);

            double bConc = col.B + 2.0 * cover;
            double hConc = col.H + 2.0 * cover;
            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nComp = gamma0 * Math.Abs(input.AxialKn);

            // JGJ 99-2015 第 8.6.5 条：外包混凝土受弯与抗剪验算
            double mEncCap = (0.35 * fc * bConc * hConc * hConc * 0.25 + 0.12 * nComp * 1e3 * hConc) / 1e6 / gammaRE;
            result.Steps.Add(CreateStep("BE-01", "外包混凝土", "外包式柱脚混凝土受弯承载力验算", "JGJ 99-2015 8.6.5",
                "Md ≤ Mu,enc / γRE（h_enc ≥ 2.0hc）",
                string.Format(CultureInfo.InvariantCulture, "外包尺寸 {0:F0}×{1:F0}×H{2:F0}mm, fc={3:F1}MPa → Mu={4:F1}kN·m", bConc, hConc, hEnc, fc, mEncCap),
                mDemand, mEncCap, "kN·m", "外包钢筋混凝土短柱承担柱脚弯矩"));

            double vEncCap = (0.7 * ft * bConc * (hConc - 50.0) + 0.05 * nComp * 1e3) / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BE-02", "外包混凝土", "外包式柱脚混凝土抗剪承载力验算", "JGJ 99-2015 8.6.5 / GB 50010",
                "Vd ≤ (0.7·ft·b·h0 + 0.05N) / γRE",
                string.Format(CultureInfo.InvariantCulture, "ft={0:F2}MPa, b={1:F0}mm → Vu={2:F1}kN", ft, bConc, vEncCap),
                vDemand, vEncCap, "kN", "外包混凝土柱箍筋加密区抗剪验算"));

            int studCount = 12;
            double studCap = studCount * 0.43 * (Math.PI * 19.0 * 19.0 * 0.25) * Math.Sqrt(fc * GetConcreteEcMpa(input.ConcreteGrade)) / 1000.0 / gammaRE;
            double studDemand = gamma0 * Math.Abs(input.MomentKnM) * 1e3 / Math.Max(200.0, hEnc * 0.65);
            result.Steps.Add(CreateStep("BE-03", "栓钉连接", "外包段钢柱翼缘抗剪栓钉承载力验算", "GB 50017-2017 14.3.1",
                "V_stud ≤ n_s·Nv^c / γRE（Φ19 圆柱头焊钉）",
                string.Format(CultureInfo.InvariantCulture, "n_s={0}个 Φ19 焊钉 → Ncap={1:F1}kN", studCount, studCap),
                studDemand, studCap, "kN", "外包段柱翼缘外侧均匀布置 Φ19×100 栓钉"));

            double sigmaC = nComp * 1e3 / Math.Max(1.0, bp * lp);
            result.Steps.Add(CreateStep("BE-04", "底板承压", "柱底钢底板下混凝土局部承压验算", "GB 50017-2017 12.7.2",
                "σc = γ0·|N| / (Bp·Lp) ≤ 1.35·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "σc={0:F2}MPa ≤ {1:F2}MPa", sigmaC, 1.35 * fc / gammaRE),
                sigmaC, 1.35 * fc / gammaRE, "MPa", "柱底设定位底板与 4 根安装锚栓"));

            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(Math.Max(20, input.AnchorBoltDiameterMm), true);
            var bpHoles = BuildGridHoles(bp, lp, 2, 2, lp - 120.0, bp - 120.0, anchor.HoleDiameterMm, "A");
            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "外包柱脚定位底板", input.PlateSteelGrade, tp, bp, lp, 1, bpHoles));
            result.PlateParts.Add(CreateRectPlatePart("PL-RIB", "外包顶面水平加劲肋", input.PlateSteelGrade, Math.Max(12.0, col.Tf), (col.B - col.Tw) * 0.5, col.H - 2.0 * col.Tf, 2, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateAnchorBillItem(anchor, input.AnchorBoltGrade, Math.Max(450.0, input.AnchorEmbedDepthMm), 4));
        }

        // 17: 杯口式钢柱脚 (ColumnBaseSocket)
        private static void CalculateColumnBaseSocket(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 350, 350, 12, 19);
            double hSock = Math.Max(1.5 * col.H, input.EmbeddedDepthMm > 0 ? input.EmbeddedDepthMm : 650.0);
            double wallT = Math.Max(200.0, input.EmbeddedConcreteCoverMm > 0 ? input.EmbeddedConcreteCoverMm : 250.0);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            double ft = GetConcreteFtMpa(input.ConcreteGrade);
            double tp = Math.Max(20.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 24.0);
            double bp = col.B + 60.0;
            double lp = col.H + 60.0;

            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nComp = gamma0 * Math.Abs(input.AxialKn);

            // 杯口侧壁局部受压（GB 50017-2017 12.7.5）
            double pSide = (mDemand * 1e6 + vDemand * 1e3 * hSock * 0.35) / Math.Max(1.0, col.B * hSock * hSock * 0.22);
            double allowSide = 1.25 * fc / gammaRE;
            result.Steps.Add(CreateStep("BS-01", "杯口侧壁", "杯口基础侧壁混凝土局部受压验算", "GB 50017-2017 12.7.5",
                "p_side = (M + 0.35·V·hs) / (0.22·bc·hs²) ≤ 1.25·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "插入深度 hs={0:F0}mm, fc={1:F1}MPa → p={2:F2}MPa ≤ {3:F2}MPa", hSock, fc, pSide, allowSide),
                pSide, allowSide, "MPa", "杯口内二次浇筑细石微膨胀混凝土不低于 C30"));

            double vCupPunch = 0.7 * ft * (col.B + 2.0 * wallT) * hSock * 0.5 / 1000.0 / gammaRE;
            double hThrust = (mDemand * 1e3 / Math.Max(200.0, 0.75 * hSock)) + vDemand;
            result.Steps.Add(CreateStep("BS-02", "杯壁抗裂", "杯口壁顶部水平推力抗剪/抗裂验算", "GB 50007-2011 8.2.20",
                "H_top = M/(0.75·hs) + V ≤ 0.7·ft·b_eff·(0.5·hs) / γRE",
                string.Format(CultureInfo.InvariantCulture, "H_top={0:F1}kN, 壁厚 t_w={1:F0}mm → Vcap={2:F1}kN", hThrust, wallT, vCupPunch),
                hThrust, vCupPunch, "kN", "杯口顶部应配置封闭构造钢筋网片"));

            double sigmaBot = nComp * 1e3 / Math.Max(1.0, bp * lp);
            result.Steps.Add(CreateStep("BS-03", "杯底承压", "杯底垫层混凝土局部承压验算", "GB 50017-2017 12.7.2",
                "σb = γ0·|N| / (Bp·Lp) ≤ 1.35·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "σb={0:F2}MPa ≤ {1:F2}MPa", sigmaBot, 1.35 * fc / gammaRE),
                sigmaBot, 1.35 * fc / gammaRE, "MPa", "钢柱底端焊接端板均匀传压至杯底"));

            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "杯口插入段柱底端板", input.PlateSteelGrade, tp, bp, lp, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-KEY", "杯口段水平抗拔/加劲肋", input.PlateSteelGrade, Math.Max(12.0, col.Tf), (col.B - col.Tw) * 0.5, col.H - 2.0 * col.Tf, 2, new List<BoltHole2D>()));
        }

        // 18: 锚栓+抗剪键柱脚 (ColumnBaseShearKey)
        private static void CalculateColumnBaseShearKey(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile col = EnsureSection(input.MainSection, 350, 350, 12, 19);
            double tp = Math.Max(22.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 28.0);
            double bp = Math.Max(col.B + 180.0, input.PlateWidthMm);
            double lp = Math.Max(col.H + 180.0, input.PlateHeightMm);
            double skH = Math.Max(100.0, input.ShearKeyHeightMm > 0 ? input.ShearKeyHeightMm : 140.0);
            double skT = Math.Max(14.0, input.ShearKeyThicknessMm > 0 ? input.ShearKeyThicknessMm : 18.0);
            double skW = Math.Max(140.0, Math.Min(col.B * 0.75, 220.0));

            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(Math.Max(24, input.AnchorBoltDiameterMm), true);
            int ancCount = Math.Max(4, input.AnchorBoltCount);

            double nComp = gamma0 * Math.Abs(input.AxialKn);
            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);

            double sigmaMax = (nComp * 1e3 / (bp * lp)) + (6.0 * mDemand * 1e6 / (bp * lp * lp));
            result.Steps.Add(CreateStep("BK-01", "混凝土承压", "柱脚底板下基础混凝土最大压应力验算", "GB 50017-2017 12.7.2",
                "σmax = N/(B·L) + 6M/(B·L²) ≤ 1.35·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "σmax={0:F2}MPa ≤ {1:F2}MPa", sigmaMax, 1.35 * fc / gammaRE),
                sigmaMax, 1.35 * fc / gammaRE, "MPa", "外露式柱脚偏压基底反力复核"));

            double cCant = Math.Max(50.0, (lp - col.H) * 0.5);
            double tReq = Math.Sqrt(3.0 * sigmaMax * cCant * cCant / Math.Max(1.0, plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("BK-02", "底板抗弯", "柱脚底板抗弯厚度验算", "GB 50017-2017 12.7.2",
                "t_req = √(3·σmax·c²/(f/γRE)) ≤ tp",
                string.Format(CultureInfo.InvariantCulture, "c={0:F1}mm → t_req={1:F2}mm ≤ tp={2:F1}mm", cCant, tReq, tp),
                tReq, tp, "mm", "底板厚需满足弯矩反力与锚栓拉拔要求"));

            double lever = Math.Max(120.0, lp - 120.0);
            double ntEach = Math.Max(0.0, (mDemand * 1e3 / lever - Math.Max(0.0, -input.AxialKn) * 0.4) / Math.Max(2, ancCount / 2));
            BoltStrengthValues ancStr = SteelMaterialTable.GetBoltStrength(input.AnchorBoltGrade, BoltConnectionKind.AnchorBolt, input.PlateSteelGrade);
            double ntCap = anchor.EffectiveAreaMm2 * ancStr.Ftb / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BK-03", "锚栓抗拉", "受拉侧地脚锚栓抗拉承载力验算", "GB 50017-2017 12.7.4",
                "Nt ≤ Ae·ft^a / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nt={0:F2}kN ≤ Nta={1:F2}kN (M{2})", ntEach, ntCap, anchor.DiameterMm),
                ntEach, ntCap, "kN", "锚栓仅承担拉力与定位，水平剪力全部由抗剪键承担"));

            // 抗剪键侧面混凝土局部承压（扣除顶部 30mm 灌浆层）
            double skEffH = Math.Max(50.0, skH - 30.0);
            double sigmaSkConc = vDemand * 1e3 / (skW * skEffH);
            result.Steps.Add(CreateStep("BK-04", "抗剪键", "抗剪键侧面混凝土局部承压验算", "GB 50017-2017 12.7.3",
                "σ_sk = Vd / (b_sk·(h_sk - 30)) ≤ 1.35·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "b_sk={0:F0}mm, h_eff={1:F0}mm → σ_sk={2:F2}MPa ≤ {3:F2}MPa", skW, skEffH, sigmaSkConc, 1.35 * fc / gammaRE),
                sigmaSkConc, 1.35 * fc / gammaRE, "MPa", "抗剪键埋入混凝土预留槽二次灌浆密实"));

            double mSkNmm = vDemand * 1e3 * (30.0 + skEffH * 0.5);
            double hfSk = Math.Max(8.0, input.FlangeFilletLegMm);
            double lwSk = 2.0 * skW;
            double sigmaSkW = mSkNmm / Math.Max(1.0, 0.7 * hfSk * lwSk * skT) + vDemand * 1e3 / Math.Max(1.0, 0.7 * hfSk * lwSk);
            result.Steps.Add(CreateStep("BK-05", "抗剪键焊缝", "抗剪键与柱脚底板连接焊缝验算", "GB 50017-2017 11.2.2",
                "σeq ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, M_sk={1:F1}kN·m → σeq={2:F1}MPa ≤ {3:F1}MPa", hfSk, mSkNmm / 1e6, sigmaSkW, ffw / gammaRE),
                sigmaSkW, ffw / gammaRE, "MPa", "抗剪键根部双面满焊或全熔透坡口焊"));

            int rows = ancCount >= 6 ? 3 : 2;
            int cols = Math.Max(2, (int)Math.Ceiling((double)ancCount / rows));
            var bpHoles = BuildGridHoles(bp, lp, rows, cols, (lp - 130.0) / Math.Max(1, rows - 1), bp - 130.0, anchor.HoleDiameterMm, "A");
            result.PlateParts.Add(CreateRectPlatePart("PL-BP", "抗剪键柱脚底板", input.PlateSteelGrade, tp, bp, lp, 1, bpHoles));
            result.PlateParts.Add(CreateRectPlatePart("PL-SK", "柱脚十字抗剪键板", input.PlateSteelGrade, skT, skW, skH, 2, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateTrianglePlatePart("PL-RIB", "柱脚加劲肋", input.PlateSteelGrade, Math.Max(12.0, input.EndPlateStiffenerThicknessMm), Math.Max(80.0, cCant), Math.Max(180.0, cCant * 1.8), 4));
            result.BoltBillItems.Add(CreateAnchorBillItem(anchor, input.AnchorBoltGrade, Math.Max(550.0, input.AnchorEmbedDepthMm), bpHoles.Count));
        }

        // 19: 钢梁端板拼接节点 (BeamSpliceEndPlate)
        private static void CalculateBeamSpliceEndPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile beam = EnsureSection(input.MainSection, 450, 200, 9, 14);
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 22.0);
            double bp = Math.Max(beam.B + 20.0, input.PlateWidthMm);
            double extTop = input.IsExtendedEndPlate ? Math.Max(60.0, input.EndPlateTopExtensionMm) : 10.0;
            double extBot = input.IsExtendedEndPlate ? Math.Max(60.0, input.EndPlateBottomExtensionMm) : 10.0;
            double hp = Math.Max(beam.H + extTop + extBot, input.PlateHeightMm);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int totalBolts = rows * cols;
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0 ? input.BoltGaugeMm : 110.0, bp - 70.0));

            List<double> rowYs = BuildEndPlateBoltRowYs(hp, beam.H, beam.Tf, extTop, extBot, rows, input.BoltPitchMm, input.EndDistanceMm, input.IsExtendedEndPlate);
            double yComp = extBot + beam.Tf * 0.5;
            double sumHi2 = 0.0, hMax = 0.0;
            foreach (double y in rowYs)
            {
                double hi = Math.Max(0.0, y - yComp);
                sumHi2 += cols * hi * hi;
                if (hi > hMax) hMax = hi;
            }
            if (sumHi2 < 1e-6) { hMax = Math.Max(1.0, beam.H - beam.Tf); sumHi2 = cols * hMax * hMax; }

            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            double nt1 = Math.Max(0.0, gamma0 * (momentAbs * 1e3 * hMax / sumHi2 + Math.Max(0.0, input.AxialKn) / totalBolts));
            double nv = gamma0 * shearAbs / totalBolts;
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);

            result.Steps.Add(CreateStep("SE-01", "螺栓连接", "钢梁拼接端板最不利螺栓抗拉验算", "GB 51022-2015 10.2.10",
                "Nt1 = γ0·(M·h1/Σ(nc·hi²) + N/n) ≤ 0.8P/γRE",
                string.Format(CultureInfo.InvariantCulture, "Nt1={0:F2}kN ≤ {1:F2}kN (共{2}套)", nt1, cap.TensionCapacityKn, totalBolts),
                nt1, cap.TensionCapacityKn, "kN", "对称双端板对接高强螺栓受拉验算"));

            double comb = Math.Max(SafeDiv(nv, Math.Max(1e-3, 0.9 * cap.Mu * Math.Max(0.0, cap.PreloadKn - 1.25 * nt1) / gammaRE)), SafeDiv(nt1, cap.TensionCapacityKn));
            result.Steps.Add(CreateStep("SE-02", "螺栓连接", "钢梁拼接端板螺栓拉剪联合验算", "GB 50017-2017 11.4.2-6",
                "拉剪联合应力比 ≤ 1.0",
                string.Format(CultureInfo.InvariantCulture, "Nv={0:F2}kN, Nt1={1:F2}kN → 联合比={2:F3}", nv, nt1, comb),
                comb, 1.0, "-", "验算对接摩擦面滑移与抗拉联合作用"));

            double ef = Math.Max(32.0, extTop * 0.5);
            double ew = Math.Max(25.0, (gauge - beam.Tw) * 0.5);
            double be = Math.Min(bp * 0.5, ew + Math.Max(30.0, (bp - gauge) * 0.5));
            double betaS = input.HasEndPlateStiffener ? 0.75 : 1.0;
            double tReq = Math.Sqrt(6.0 * betaS * (ef * ew / Math.Max(1.0, ef + ew)) * nt1 * 1000.0 / Math.Max(1.0, be * plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("SE-03", "端板抗弯", "钢梁拼接端板厚度抗弯验算", "GB 51022-2015 10.2.11",
                "t_req ≤ tp",
                string.Format(CultureInfo.InvariantCulture, "t_req={0:F2}mm ≤ tp={1:F1}mm", tReq, tp),
                tReq, tp, "mm", "左右对接端板成对加工，厚度一致"));

            double hfW = Math.Max(6.0, input.WebFilletLegMm);
            double tauW = gamma0 * shearAbs * 1e3 / (0.7 * hfW * Math.Max(100.0, 2.0 * (beam.H - 2.0 * beam.Tf - 20.0)));
            result.Steps.Add(CreateStep("SE-04", "焊缝连接", "钢梁腹板与拼接端板双面角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "τf={0:F1}MPa ≤ {1:F1}MPa", tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "工厂焊接端板，现场高强螺栓对接"));

            var holes = new List<BoltHole2D>();
            double startX = (bp - (cols - 1) * gauge) * 0.5;
            int idx = 1;
            foreach (double y in rowYs)
                for (int c = 0; c < cols; c++)
                    holes.Add(new BoltHole2D(Math.Round(startX + c * gauge, 1), Math.Round(y, 1), d0, "B" + idx++));

            result.PlateParts.Add(CreateRectPlatePart("PL-SEP", "钢梁对称拼接端板", input.PlateSteelGrade, tp, bp, hp, 2, holes));
            if (input.HasEndPlateStiffener && input.IsExtendedEndPlate)
                result.PlateParts.Add(CreateTrianglePlatePart("PL-RIB", "端板外伸三角加劲肋", input.PlateSteelGrade, Math.Max(10.0, input.EndPlateStiffenerThicknessMm), Math.Max(70.0, extTop), Math.Max(90.0, extTop * 1.25), 4));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * tp, totalBolts));
        }

        // 20: 悬挑梁刚接节点 (BeamCantileverSplice)
        private static void CalculateBeamCantileverSplice(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile mainBeam = EnsureSection(input.MainSection, 450, 200, 9, 14);
            SectionProfile cantBeam = EnsureSection(input.SecondarySection, 450, 200, 9, 14);
            double tfp = Math.Max(12.0, input.FlangeSplicePlateThicknessMm > 0 ? input.FlangeSplicePlateThicknessMm : cantBeam.Tf + 2.0);
            double bfp = Math.Max(cantBeam.B - 10.0, input.FlangeSplicePlateWidthMm > 0 ? input.FlangeSplicePlateWidthMm : cantBeam.B);
            double twp = Math.Max(8.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 18.0) : 10.0);

            SteelStrengthValues fpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tfp);
            SteelStrengthValues wpSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, twp);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int fRows = Math.Max(3, input.FlangeBoltRowsPerSide);
            int fCols = Math.Max(2, input.FlangeBoltColumns);
            int fBoltsSide = fRows * fCols;
            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0 ? input.BoltPitchMm : 75.0);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, Math.Min(input.BoltGaugeMm > 0 ? input.BoltGaugeMm : 100.0, bfp - 70.0));
            double endDist = Math.Max(d0 * 1.5, input.EndDistanceMm > 0 ? input.EndDistanceMm : 45.0);
            double lfp = Math.Max(2.0 * ((fRows - 1) * pitch + 2.0 * endDist) + 10.0, input.FlangeSplicePlateLengthMm);

            double nfDesign = gamma0 * (Math.Abs(input.MomentKnM) * 1e3 / Math.Max(1.0, cantBeam.H - cantBeam.Tf) + Math.Abs(input.AxialKn) * 0.5);
            BoltCapacityInfo capFlg = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Min(cantBeam.Tf, tfp), 1, gammaRE);
            result.Steps.Add(CreateStep("CSB-01", "悬挑翼缘", "悬挑梁上翼缘受拉盖板高强螺栓验算", capFlg.ShearClause,
                "Nf = γ0·M/(H-tf) ≤ n_side·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F1}kN, 单侧 {1} 套 → Ncap={2:F1}kN", nfDesign, fBoltsSide, fBoltsSide * capFlg.ShearCapacityKn),
                nfDesign, fBoltsSide * capFlg.ShearCapacityKn, "kN", "悬挑梁负弯矩主要由上翼缘连续盖板传递"));

            double anFp = Math.Max(1.0, (bfp - fCols * d0) * tfp);
            result.Steps.Add(CreateStep("CSB-02", "悬挑翼缘", "悬挑梁翼缘拼接盖板净截面抗拉验算", "GB 50017-2017 6.1.1",
                "Nf ≤ (bfp - cf·d0)·tfp·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "An={0:F0}mm² → Nu={1:F1}kN", anFp, anFp * fpSteel.F / 1000.0 / gammaRE),
                nfDesign, anFp * fpSteel.F / 1000.0 / gammaRE, "kN", "上下翼缘连续盖板双侧对称拼接"));

            int wRows = Math.Max(3, input.BoltRows);
            int wCols = Math.Max(1, input.BoltColumns);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            BoltCapacityInfo capWeb = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Min(cantBeam.Tw, 2.0 * twp), 2, gammaRE);
            result.Steps.Add(CreateStep("CSB-03", "腹板拼接", "悬挑梁腹板双面拼接板高强螺栓抗剪验算", capWeb.ShearClause,
                "Vd ≤ nw·Nvb(nf=2) / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vd={0:F1}kN, 单侧 {1} 套双剪面 → Ncap={2:F1}kN", vDemand, wRows * wCols, wRows * wCols * capWeb.ShearCapacityKn),
                vDemand, wRows * wCols * capWeb.ShearCapacityKn, "kN", "腹板双面夹板承担悬挑根部剪力"));

            double wpH = Math.Max((wRows - 1) * pitch + 2.0 * endDist, Math.Min(cantBeam.H - 2.0 * cantBeam.Tf - 30.0, 300.0));
            double wpW = Math.Max(2.0 * ((wCols - 1) * gauge + 2.0 * endDist) + 10.0, 200.0);
            double vWpCap = Math.Max(1.0, 2.0 * (wpH - wRows * d0) * twp) * wpSteel.Fv / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("CSB-04", "腹板拼接", "悬挑梁腹板双面拼接板净截面抗剪验算", "GB 50017-2017 6.1.2",
                "Vd ≤ 2·(hw - nw·d0)·twp·fv / γRE",
                string.Format(CultureInfo.InvariantCulture, "Vu={0:F1}kN", vWpCap),
                vDemand, vWpCap, "kN", "双面腹板夹板对称布置"));

            var fpHoles = BuildSymmetricSpliceHoles(bfp, lfp, fRows, fCols, pitch, gauge, 10.0, endDist, d0, true);
            result.PlateParts.Add(CreateRectPlatePart("PL-CF", "悬挑梁上下翼缘拼接盖板", input.PlateSteelGrade, tfp, bfp, lfp, 2, fpHoles));
            var wpHoles = BuildSymmetricSpliceHoles(wpW, wpH, wRows, wCols, pitch, gauge, 10.0, endDist, d0, false);
            result.PlateParts.Add(CreateRectPlatePart("PL-CW", "悬挑梁腹板双面拼接板", input.PlateSteelGrade, twp, wpW, wpH, 2, wpHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tfp + cantBeam.Tf, 4 * fBoltsSide));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * twp + cantBeam.Tw, 2 * wRows * wCols));
        }

        // 21: 支撑销轴连接节点 (BracePinConnection)
        private static void CalculateBracePinConnection(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(18.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 24.0);
            double pinDia = Math.Max(40.0, input.BoltDiameterMm >= 30 ? input.BoltDiameterMm : 55.0);
            double pinHoleDia = pinDia + 1.5;
            double nForce = gamma0 * Math.Max(80.0, Math.Abs(input.AxialKn) > 1e-3 ? Math.Abs(input.AxialKn) : Math.Abs(input.ShearKn));
            SteelStrengthValues earSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            // 销轴材质按 40Cr/Q355 调质（fv=215 MPa, f=355 MPa 估算）
            double fvPin = 215.0;
            double fPin = 355.0;
            double aPin = Math.PI * pinDia * pinDia * 0.25;
            double nvPinCap = 2.0 * aPin * fvPin / 1000.0 / gammaRE; // 双剪面
            result.Steps.Add(CreateStep("PIN-01", "销轴验算", "销轴双剪面抗剪承载力验算", "GB 50017-2017 11.4.4",
                "Nd ≤ 2·(π·d²/4)·fv,pin / γRE",
                string.Format(CultureInfo.InvariantCulture, "销轴 Φ{0:F0}, A={1:F0}mm², 双剪面 → Nv,cap={2:F1}kN", pinDia, aPin, nvPinCap),
                nForce, nvPinCap, "kN", "销轴采用 40Cr/45# 调质钢配定位端盖"));

            double wPin = Math.PI * Math.Pow(pinDia, 3) / 32.0;
            double mPinNmm = nForce * 1e3 * (tp * 0.5 + 8.0) * 0.5;
            double mPinCapNmm = 1.2 * wPin * fPin / gammaRE;
            result.Steps.Add(CreateStep("PIN-02", "销轴验算", "销轴抗弯承载力验算", "GB 50017-2017 11.4.4",
                "M_pin ≤ 1.2·W_pin·f_pin / γRE",
                string.Format(CultureInfo.InvariantCulture, "M_pin={0:F2}kN·m ≤ {1:F2}kN·m", mPinNmm / 1e6, mPinCapNmm / 1e6),
                mPinNmm / 1e6, mPinCapNmm / 1e6, "kN·m", "校核双耳板与中耳板间隙引起的销轴弯矩"));

            double nBearCap = pinDia * tp * (1.25 * earSteel.F) / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("PIN-03", "耳板承压", "耳板销孔壁承压承载力验算", "GB 50017-2017 11.4.4",
                "Nd ≤ d_pin·tp·(1.25·f) / γRE",
                string.Format(CultureInfo.InvariantCulture, "d={0:F0}mm, tp={1:F1}mm → Ncb={2:F1}kN", pinDia, tp, nBearCap),
                nForce, nBearCap, "kN", "超限时可在耳板两侧贴焊补强贴板"));

            double earR = Math.Max(pinHoleDia * 1.15, 75.0);
            double earW = Math.Max(2.0 * earR, input.PlateWidthMm > 0 ? Math.Min(input.PlateWidthMm, 2.8 * earR) : 2.0 * earR);
            double earL = Math.Max(earR * 2.4, input.PlateHeightMm > 0 ? Math.Min(input.PlateHeightMm, 3.2 * earR) : earR * 2.5);
            double anEar = Math.Max(1.0, (earW - pinHoleDia) * tp);
            double nTearCap = anEar * earSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("PIN-04", "耳板强度", "耳板销孔净截面抗拉与防撕裂验算", "GB 50017-2017 11.5.2",
                "Nd ≤ (B_ear - d0)·tp·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "B_ear={0:F0}mm, d0={1:F1}mm → Nu={2:F1}kN", earW, pinHoleDia, nTearCap),
                nForce, nTearCap, "kN", "销孔边缘至耳板端部净距不小于 1.1·d0"));

            double hf = Math.Max(8.0, input.WebFilletLegMm);
            double lw = 2.0 * earW;
            double tauW = nForce * 1e3 / (0.7 * hf * lw);
            result.Steps.Add(CreateStep("PIN-05", "焊缝连接", "耳板根部与主构件连接角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → τf={2:F1}MPa ≤ {3:F1}MPa", hf, lw, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "耳板与基板全熔透或双面围焊"));

            // 切角耳板多边形轮廓 + 大直径销孔
            double ch = Math.Min(earW * 0.28, earL * 0.25);
            var earPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(earW, 1), 0.0),
                new Point2D(Math.Round(earW, 1), Math.Round(earL - ch, 1)),
                new Point2D(Math.Round(earW - ch, 1), Math.Round(earL, 1)),
                new Point2D(Math.Round(ch, 1), Math.Round(earL, 1)),
                new Point2D(0.0, Math.Round(earL - ch, 1))
            };
            var pinHoles = new List<BoltHole2D> { new BoltHole2D(Math.Round(earW * 0.5, 1), Math.Round(earL - earR * 0.85, 1), pinHoleDia, "PIN") };
            var earPart = CreatePolygonPlatePart("PL-EAR", "支撑销轴耳板", input.PlateSteelGrade, tp, earW, earL, 1, earPoly, pinHoles);
            earPart.ShapeKind = "PinEarPlate";
            result.PlateParts.Add(earPart);
            result.PlateParts.Add(CreatePolygonPlatePart("PL-CHEEK", "销孔两侧补强贴板", input.PlateSteelGrade, Math.Max(10.0, tp * 0.5), earW * 0.8, earL * 0.65, 2,
                new List<Point2D> { new Point2D(0, 0), new Point2D(Math.Round(earW * 0.8, 1), 0), new Point2D(Math.Round(earW * 0.8, 1), Math.Round(earL * 0.65, 1)), new Point2D(0, Math.Round(earL * 0.65, 1)) },
                new List<BoltHole2D> { new BoltHole2D(Math.Round(earW * 0.4, 1), Math.Round(earL * 0.35, 1), pinHoleDia, "PIN") }));
        }

        // 22: BRB屈曲约束支撑节点 (BraceBrbConnection)
        private static void CalculateBraceBrbConnection(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 20.0);
            double wGus = Math.Max(360.0, input.PlateWidthMm);
            double hGus = Math.Max(420.0, input.PlateHeightMm);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(20, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            // BRB 超强放大系数 ω·β ≈ 1.35（GB 50011 / JGJ 99 / JGJ 297）
            double nNominal = Math.Max(200.0, Math.Abs(input.AxialKn));
            double nAmp = gamma0 * 1.35 * nNominal;
            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int nBolts = rows * cols;
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 2, gammaRE);
            result.Steps.Add(CreateStep("BRB-01", "超强连接", "BRB超强放大轴力下节点板双剪面群栓验算", "JGJ 99-2015 / GB 50017 11.4.2",
                "Nu = 1.35·γ0·|N| ≤ nb·Nvb(nf=2) / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F0}kN → Nu={1:F1}kN, nb={2}(nf=2) → Ncap={3:F1}kN", nNominal, nAmp, nBolts, nBolts * cap.ShearCapacityKn),
                nAmp, nBolts * cap.ShearCapacityKn, "kN", "计入 BRB 应变强化与受压调整系数 ω·β=1.35"));

            double pitch = Math.Max(bolt.DiameterMm * 3.0, input.BoltPitchMm > 0 ? input.BoltPitchMm : 75.0);
            double gauge = Math.Max(bolt.DiameterMm * 3.0, input.BoltGaugeMm > 0 ? input.BoltGaugeMm : 90.0);
            double bWhitmore = (cols - 1) * gauge + 2.0 * ((rows - 1) * pitch) * Math.Tan(Math.PI / 6.0);
            double nWhitmoreCap = bWhitmore * tp * plateSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BRB-02", "节点板强度", "BRB节点板惠特莫尔(Whitmore)有效宽度验算", "GB 50017-2017 12.4 / JGJ 99",
                "Nu ≤ Bw·tp·f / γRE（30°应力扩散角）",
                string.Format(CultureInfo.InvariantCulture, "Bw={0:F1}mm, tp={1:F1}mm → Nw={2:F1}kN", bWhitmore, tp, nWhitmoreCap),
                nAmp, nWhitmoreCap, "kN", "校核节点板在 BRB 超强轴力下的拉压与局部屈曲"));

            double freeEdgeLen = Math.Sqrt(wGus * wGus + hGus * hGus) * 0.55;
            double freeEdgeRatio = freeEdgeLen / tp;
            double maxRatio = 25.0;
            result.Steps.Add(CreateStep("BRB-03", "自由边稳定", "BRB节点板自由边宽厚比与边缘加劲复核", "JGJ 99-2015 / 16G519",
                "L_free / tp ≤ 25（超限时须设自由边加劲肋）",
                string.Format(CultureInfo.InvariantCulture, "L_free={0:F0}mm, tp={1:F1}mm → 比值={2:F1}", freeEdgeLen, tp, freeEdgeRatio),
                freeEdgeRatio, maxRatio, "-", "防止 BRB 受压时节点板发生面外失稳"));

            double hf = Math.Max(8.0, input.WebFilletLegMm);
            double lw = 2.0 * (wGus + hGus - 80.0);
            double tauW = nAmp * 1e3 / (0.7 * hf * lw);
            result.Steps.Add(CreateStep("BRB-04", "焊缝连接", "BRB节点板与梁柱连接双面角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → τf={2:F1}MPa ≤ {3:F1}MPa", hf, lw, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "节点板与柱翼缘、梁翼缘双面连续满焊"));

            // 切角五边形 BRB 节点板
            var gusPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0),
                new Point2D(Math.Round(wGus, 1), 0.0),
                new Point2D(Math.Round(wGus, 1), Math.Round(hGus * 0.35, 1)),
                new Point2D(Math.Round(wGus * 0.42, 1), Math.Round(hGus, 1)),
                new Point2D(0.0, Math.Round(hGus, 1))
            };
            var holes = BuildGridHoles(wGus * 0.85, hGus * 0.78, rows, cols, pitch, gauge, d0, "B");
            var gusPart = CreatePolygonPlatePart("PL-BRB", "BRB切角多边形节点板", input.PlateSteelGrade, tp, wGus, hGus, 1, gusPoly, holes);
            gusPart.ShapeKind = "Polygon";
            result.PlateParts.Add(gusPart);
            result.PlateParts.Add(CreateRectPlatePart("PL-STF", "节点板自由边加劲肋", input.PlateSteelGrade, Math.Max(12.0, tp * 0.75), 90.0, Math.Round(freeEdgeLen, 1), 2, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 24.0, nBolts));
        }

        // 23: C/Z型檩条搭接节点 (PurlinCzLapConnection)
        private static void CalculatePurlinCzLapConnection(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile purlin = EnsureSection(input.SecondarySection, 200, 70, 2.5, 2.5);
            double tp = Math.Max(6.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 12.0) : 8.0);
            double lapLen = Math.Max(400.0, input.PlateWidthMm > 200.0 ? input.PlateWidthMm : 600.0);
            double clipH = Math.Max(140.0, purlin.H - 30.0);
            SteelStrengthValues purlinSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, Math.Max(2.0, purlin.Tw));
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Min(16, Math.Max(12, input.BoltDiameterMm)), false);
            double d0 = bolt.HoleDiameterMm;
            double mNeg = gamma0 * Math.Max(6.0, Math.Abs(input.MomentKnM));
            double vSup = gamma0 * Math.Max(12.0, Math.Abs(input.ShearKn));

            // 搭接长度复核（GB 51022-2015 第 9.1 节：搭接总长 ≥ 400mm 且搭接端螺栓力偶承担负弯矩）
            double leverLap = Math.Max(260.0, lapLen - 100.0);
            double fBoltLap = Math.Sqrt(Math.Pow(mNeg * 1e3 / (2.0 * leverLap), 2) + Math.Pow(vSup / 4.0, 2));
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.SecondarySteelGrade, Math.Max(2.0, purlin.Tw), 1, gammaRE);
            result.Steps.Add(CreateStep("PL-01", "檩条搭接", "C/Z型檩条搭接螺栓抗剪与负弯矩传递验算", "GB 51022-2015 9.1.6",
                "Fb = √[(M/(2·L_lap))² + (V/4)²] ≤ Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "搭接长={0:F0}mm, 杠杆臂={1:F0}mm → Fb={2:F2}kN ≤ {3:F2}kN", lapLen, leverLap, fBoltLap, cap.ShearCapacityKn),
                fBoltLap, cap.ShearCapacityKn, "kN", "连续 Z/C 型冷弯薄壁檩条支座反弯搭接"));

            double tWeb = Math.Max(2.0, purlin.Tw);
            double nBearThin = bolt.DiameterMm * tWeb * (1.8 * purlinSteel.F) / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("PL-02", "薄壁承压", "冷弯薄壁檩条腹板螺栓孔壁承压验算", "GB 50018-2002 6.1.3",
                "Fb ≤ d·tw·fcb,thin / γRE",
                string.Format(CultureInfo.InvariantCulture, "d={0}mm, tw={1:F1}mm → Ncb={2:F2}kN", bolt.DiameterMm, tWeb, nBearThin),
                fBoltLap, nBearThin, "kN", "薄壁檩条重点控制孔壁承压与局部撕裂"));

            double hf = Math.Max(5.0, Math.Min(tp, input.WebFilletLegMm));
            double tauW = vSup * 1e3 / (0.7 * hf * 2.0 * 140.0);
            result.Steps.Add(CreateStep("PL-03", "檩托焊缝", "檩托板与刚架斜梁上翼缘角焊缝验算", "GB 51022-2015 10.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm → τf={1:F1}MPa ≤ {2:F1}MPa", hf, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "檩托板居中满焊于主刚架梁上翼缘"));

            var clipHoles = BuildGridHoles(140.0, clipH, 2, 2, Math.Max(60.0, clipH - 60.0), 60.0, d0, "P");
            result.PlateParts.Add(CreateRectPlatePart("PL-CLIP", "刚架支座檩托板", input.PlateSteelGrade, tp, 140.0, clipH, 1, clipHoles));
            var lapHoles = BuildGridHoles(lapLen, clipH, 2, 2, Math.Max(60.0, clipH - 60.0), leverLap, d0, "L");
            result.PlateParts.Add(CreateRectPlatePart("PL-LAP", "檩条搭接套筒补强板", input.PlateSteelGrade, Math.Max(3.0, tWeb), lapLen, clipH, 1, lapHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, BoltGrade.Grade4_8, tp + 2.0 * tWeb, 6));
        }

        // 24: 檩条/墙梁隅撑节点 (PurlinKneeBraceConnection)
        private static void CalculatePurlinKneeBraceConnection(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile mainFrame = EnsureSection(input.MainSection, 450, 200, 8, 12);
            double tp = Math.Max(6.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 12.0) : 8.0);
            double angArea = 480.0; // L50x5 隅撑角钢截面积 mm²
            double phiBuckle = 0.55; // 长细比 λ≈110 轴压稳定系数
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Min(16, Math.Max(12, input.BoltDiameterMm)), false);
            double d0 = bolt.HoleDiameterMm;

            // GB 51022-2015 第 7.2.4 条：隅撑提供的侧向支承力取受压翼缘压力的 2%
            double nFlangeComp = Math.Max(150.0, Math.Abs(input.MomentKnM) * 1e3 / Math.Max(200.0, mainFrame.H - mainFrame.Tf));
            double fBrace = gamma0 * Math.Max(12.0, 0.02 * nFlangeComp / Math.Max(0.5, Math.Cos(45.0 * Math.PI / 180.0)));
            double nBraceCap = phiBuckle * angArea * steel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("KB-01", "隅撑稳定", "隅撑角钢(L50×5)侧向支承轴压稳定验算", "GB 51022-2015 7.2.4",
                "Fb = 0.02·Nf/cos45° ≤ φ·A·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Fb={0:F2}kN, φ={1:F2}, A={2:F0}mm² → Ncap={3:F2}kN", fBrace, phiBuckle, angArea, nBraceCap),
                fBrace, nBraceCap, "kN", "隅撑与刚架梁下翼缘夹角取 45°~60°"));

            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);
            result.Steps.Add(CreateStep("KB-02", "端部螺栓", "隅撑端部连接螺栓抗剪/承压验算", cap.ShearClause,
                "Fb ≤ 2·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "Fb={0:F2}kN ≤ {1:F2}kN (2-M{2})", fBrace, 2.0 * cap.ShearCapacityKn, bolt.DiameterMm),
                fBrace, 2.0 * cap.ShearCapacityKn, "kN", "隅撑两端与檩条及刚架连接板各设螺栓"));

            double hf = Math.Max(5.0, Math.Min(tp, input.WebFilletLegMm));
            double tauW = fBrace * 1e3 / (0.7 * hf * 2.0 * 110.0);
            result.Steps.Add(CreateStep("KB-03", "耳板焊缝", "隅撑连接耳板与刚架腹板角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "τf={0:F1}MPa ≤ {1:F1}MPa", tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "耳板焊于刚架梁腹板靠近受压翼缘处"));

            var kbPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0), new Point2D(130.0, 0.0), new Point2D(130.0, 75.0),
                new Point2D(85.0, 120.0), new Point2D(0.0, 120.0)
            };
            var kbHoles = new List<BoltHole2D> { new BoltHole2D(45.0, 55.0, d0, "K1"), new BoltHole2D(90.0, 55.0, d0, "K2") };
            var kbPart = CreatePolygonPlatePart("PL-KB", "隅撑切角连接耳板", input.PlateSteelGrade, tp, 130.0, 120.0, 2, kbPoly, kbHoles);
            kbPart.ShapeKind = "Polygon";
            result.PlateParts.Add(kbPart);
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, BoltGrade.Grade4_8, tp + 6.0, 4));
        }

        // 25: 吊车梁制动板节点 (CraneBrakePlateConnection)
        private static void CalculateCraneBrakePlateConnection(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(8.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 16.0) : 10.0);
            double bp = Math.Max(450.0, input.PlateWidthMm > 300.0 ? input.PlateWidthMm : 550.0);
            double lp = Math.Max(600.0, input.PlateHeightMm > 400.0 ? input.PlateHeightMm : 800.0);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            double tLateral = gamma0 * Math.Max(40.0, Math.Abs(input.ShearKn));
            int nBolts = Math.Max(6, input.BoltRows * Math.Max(1, input.BoltColumns));
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);
            result.Steps.Add(CreateStep("CBK-01", "制动板螺栓", "吊车梁横向水平制动力高强螺栓抗剪验算", cap.ShearClause,
                "Td ≤ nb·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "Td={0:F1}kN, nb={1} → Ncap={2:F1}kN", tLateral, nBolts, nBolts * cap.ShearCapacityKn),
                tLateral, nBolts * cap.ShearCapacityKn, "kN", "吊车梁上翼缘与制动板高强螺栓连接"));

            double wBrk = tp * bp * bp / 6.0;
            double mLatNmm = tLateral * 1e3 * lp * 0.25;
            double sigmaBrk = mLatNmm / Math.Max(1.0, wBrk);
            result.Steps.Add(CreateStep("CBK-02", "制动板强度", "制动板面内抗弯正应力验算", "GB 50017-2017 12.6",
                "σ = M_lat / W_brk ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture, "B={0:F0}mm, t={1:F1}mm → σ={2:F1}MPa ≤ {3:F1}MPa", bp, tp, sigmaBrk, plateSteel.F / gammaRE),
                sigmaBrk, plateSteel.F / gammaRE, "MPa", "制动板兼作检修走道板时应铺设防滑花纹钢板"));

            double btRatio = bp / tp;
            double btLimit = 60.0 * Math.Sqrt(235.0 / Math.Max(235.0, plateSteel.F));
            result.Steps.Add(CreateStep("CBK-03", "局部稳定", "制动板宽厚比局部稳定复核", "GB 50017-2017 12.6 / 05G511",
                "B / t ≤ 60·εk（或增设横向加劲肋）",
                string.Format(CultureInfo.InvariantCulture, "B/t={0:F1} ≤ 限值={1:F1}", btRatio, btLimit),
                btRatio, btLimit, "-", "超限时沿长度方向每 1.5m 设横向加劲角钢"));

            double hf = Math.Max(6.0, input.WebFilletLegMm);
            double tauW = tLateral * 1e3 / (0.7 * hf * 2.0 * bp);
            result.Steps.Add(CreateStep("CBK-04", "焊缝连接", "制动板与钢柱连接角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "τf={0:F1}MPa ≤ {1:F1}MPa", tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "制动板与柱翼缘连接传力至柱间支撑"));

            int rows = Math.Max(3, nBolts / 2);
            var holes = BuildGridHoles(bp, lp, rows, 2, (lp - 120.0) / Math.Max(1, rows - 1), bp - 120.0, d0, "C");
            result.PlateParts.Add(CreateRectPlatePart("PL-BRK", "吊车梁水平制动板", input.PlateSteelGrade, tp, bp, lp, 1, holes));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 14.0, holes.Count));
        }

        // 26: 吊车轨道压板与车挡节点 (CraneRailClampStop)
        private static void CalculateCraneRailClampStop(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 20.0);
            double stopW = Math.Max(240.0, input.PlateWidthMm > 180.0 ? input.PlateWidthMm : 260.0);
            double stopH = Math.Max(320.0, input.PlateHeightMm > 240.0 ? input.PlateHeightMm : 360.0);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(20, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            double hBuf = gamma0 * Math.Max(60.0, Math.Abs(input.ShearKn));
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);
            result.Steps.Add(CreateStep("CRS-01", "压板螺栓", "吊车轨道压板与车挡固定螺栓抗剪验算", cap.ShearClause,
                "H_buf ≤ 4·Nvb / γRE",
                string.Format(CultureInfo.InvariantCulture, "缓冲撞击力 H={0:F1}kN → 4-M{1} 承载力={2:F1}kN", hBuf, bolt.DiameterMm, 4.0 * cap.ShearCapacityKn),
                hBuf, 4.0 * cap.ShearCapacityKn, "kN", "采用防松双螺母或弹性垫圈防止吊车振动松动"));

            double mStopNmm = hBuf * 1e3 * (stopH * 0.65);
            double wStop = 2.0 * tp * Math.Pow(stopW * 0.65, 2) / 6.0;
            double sigmaStop = mStopNmm / Math.Max(1.0, wStop);
            result.Steps.Add(CreateStep("CRS-02", "车挡强度", "吊车车挡立板与斜撑根部抗弯强度验算", "05G525 / GB 50017 6.1.1",
                "σ = H_buf·e / W_stop ≤ f / γRE",
                string.Format(CultureInfo.InvariantCulture, "M={0:F1}kN·m → σ={1:F1}MPa ≤ {2:F1}MPa", mStopNmm / 1e6, sigmaStop, plateSteel.F / gammaRE),
                sigmaStop, plateSteel.F / gammaRE, "MPa", "车挡撞击面应加设橡胶缓冲垫块"));

            double hf = Math.Max(8.0, input.FlangeFilletLegMm);
            double tauW = hBuf * 1e3 / (0.7 * hf * 2.0 * stopW);
            result.Steps.Add(CreateStep("CRS-03", "车挡焊缝", "车挡底座与吊车梁上翼缘角焊缝验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm → τf={1:F1}MPa ≤ {2:F1}MPa", hf, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "车挡与吊车梁端头可靠焊接/栓接"));

            var stopPoly = new List<Point2D>
            {
                new Point2D(0.0, 0.0), new Point2D(Math.Round(stopW, 1), 0.0),
                new Point2D(Math.Round(stopW * 0.78, 1), Math.Round(stopH, 1)),
                new Point2D(Math.Round(stopW * 0.22, 1), Math.Round(stopH, 1))
            };
            var stopHoles = BuildGridHoles(stopW, stopH * 0.5, 2, 2, 75.0, stopW - 100.0, d0, "S");
            var stopPart = CreatePolygonPlatePart("PL-STOP", "吊车端头车挡立板", input.PlateSteelGrade, tp, stopW, stopH, 2, stopPoly, stopHoles);
            stopPart.ShapeKind = "Polygon";
            result.PlateParts.Add(stopPart);
            var clampHoles = BuildGridHoles(140.0, 90.0, 1, 2, 0.0, 70.0, d0, "R");
            result.PlateParts.Add(CreateRectPlatePart("PL-CLAMP", "轨道压板底座板", input.PlateSteelGrade, 16.0, 140.0, 90.0, 4, clampHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 16.0, 8));
        }

        // 27: 管桁架Y/X相贯节点 (TubularYXJointWelded)
        private static void CalculateTubularYXJointWelded(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile chord = EnsureSection(input.MainSection, 299, 299, 12, 12);
            SectionProfile brace = EnsureSection(input.SecondarySection, 168, 168, 8, 8);
            double D = Math.Max(80.0, chord.H);
            double T = Math.Max(4.0, chord.Tw);
            double d = Math.Min(D, Math.Max(40.0, brace.H));
            double t = Math.Max(4.0, brace.Tw);
            double thetaDeg = Math.Max(30.0, Math.Min(90.0, input.IntersectionAngleDeg > 1.0 ? input.IntersectionAngleDeg : 45.0));
            double sinTh = Math.Sin(thetaDeg * Math.PI / 180.0);

            SteelStrengthValues chordSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, T);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            double beta = d / D;
            double gamma = D / (2.0 * T);
            double nDemand = gamma0 * Math.Max(120.0, Math.Abs(input.AxialKn));

            // GB 50017-2017 第 13.2.2 条圆管 Y/X 型相贯节点主管塑性失效承载力
            double psiN = 1.0;
            double nPlasticCap = (11.51 / Math.Max(0.2, sinTh)) * (1.0 / (1.0 - 0.81 * Math.Min(0.95, beta))) * T * T * chordSteel.F * psiN / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("TYX-01", "管壁塑性", "Y/X型相贯节点主管管壁塑性失效承载力验算", "GB 50017-2017 13.2.2",
                "Nd ≤ [11.51 / (sinθ·(1 - 0.81β))]·T²·f·ψn / γRE",
                string.Format(CultureInfo.InvariantCulture, "D={0:F0}, T={1:F1}, d={2:F0}, β={3:F3}, θ={4:F0}° → Ncap={5:F1}kN", D, T, d, beta, thetaDeg, nPlasticCap),
                nDemand, nPlasticCap, "kN", "适用于 0.2≤β≤1.0, γ≤25, 30°≤θ≤90° 直接相贯焊接"));

            double nPunchCap = 0.58 * chordSteel.F * T * Math.PI * d * (1.0 + sinTh) / (2.0 * sinTh * sinTh) / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("TYX-02", "管壁冲剪", "相贯节点主管管壁冲剪承载力验算", "GB 50017-2017 13.2.2",
                "Nd ≤ 0.58·f·T·π·d·(1+sinθ)/(2sin²θ) / γRE",
                string.Format(CultureInfo.InvariantCulture, "Np,cap={0:F1}kN", nPunchCap),
                nDemand, nPunchCap, "kN", "校核支管拉拔/冲压主管壁的剪切破坏"));

            double hf = Math.Max(t, input.WebFilletLegMm);
            double lw = Math.PI * d * (1.0 + 1.0 / sinTh) * 0.5;
            double tauW = nDemand * 1e3 / (0.7 * hf * lw);
            result.Steps.Add(CreateStep("TYX-03", "相贯焊缝", "支管全周相贯坡口/角焊缝强度验算", "GB 50017-2017 13.1 / GB 50661",
                "τf = Nd / (0.7·hf·lw) ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "lw={0:F0}mm, hf={1:F1}mm → τf={2:F1}MPa ≤ {3:F1}MPa", lw, hf, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "支管端部采用数控相贯线坡口切割全周连续焊"));

            // 主管节点加强环板（圆环零件，SVG 绘制内外圆）
            double ringOutD = D + 2.0 * Math.Max(45.0, T * 4.0);
            double ringInD = D + 2.0;
            var ringPoly = BuildCirclePolygon(ringOutD * 0.5, ringOutD * 0.5, ringOutD * 0.5, 36);
            var ringPart = CreatePolygonPlatePart("PL-RING", "管桁架Y/X节点主管加劲环板", input.PlateSteelGrade, Math.Max(10.0, T), ringOutD, ringOutD, 2, ringPoly, new List<BoltHole2D>());
            ringPart.ShapeKind = "CircularFlange";
            ringPart.OuterDiameterMm = Math.Round(ringOutD, 1);
            ringPart.InnerDiameterMm = Math.Round(ringInD, 1);
            ringPart.NetAreaMm2 = Math.Round(Math.PI * (ringOutD * ringOutD - ringInD * ringInD) * 0.25, 1);
            result.PlateParts.Add(ringPart);
        }

        // 28: 网架螺栓球/焊接空心球节点 (SpaceGridSphereNode)
        private static void CalculateSpaceGridSphereNode(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile pipe = EnsureSection(input.SecondarySection, 114, 114, 5, 5);
            double dTube = Math.Max(60.0, pipe.H);
            double sphereD = Math.Max(Math.Max(220.0, dTube * 2.6), input.PlateWidthMm > 150.0 ? input.PlateWidthMm : 300.0);
            double sphereT = Math.Max(8.0, input.PlateThicknessMm > 0 ? Math.Min(input.PlateThicknessMm, 24.0) : 12.0);
            SteelStrengthValues sphereSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, sphereT);

            double nDemand = gamma0 * Math.Max(120.0, Math.Abs(input.AxialKn));
            // JGJ 7-2010 第 5.1.2 条焊接空心球受压/受拉承载力（加肋系数 ηc=1.4, ηt=1.1）
            double etaC = 1.40;
            double etaT = 1.10;
            double nrComp = (0.29 + 0.54 * (dTube / sphereD)) * Math.PI * sphereT * dTube * sphereSteel.F * etaC / 1000.0 / gammaRE;
            double nrTens = 0.60 * Math.PI * sphereT * dTube * sphereSteel.F * etaT / 1000.0 / gammaRE;

            result.Steps.Add(CreateStep("SG-01", "空心球受压", "网架焊接空心球受压承载力验算", "JGJ 7-2010 5.1.2-1",
                "Nd ≤ (0.29 + 0.54·d/D)·π·t·d·f·ηc / γRE",
                string.Format(CultureInfo.InvariantCulture, "WS{0:F0}×{1:F0}, 钢管 d={2:F0}mm, ηc=1.40 → Nr,c={3:F1}kN", sphereD, sphereT, dTube, nrComp),
                nDemand, nrComp, "kN", "空心球内设环形加劲肋（加肋承载力提高系数 1.4）"));

            result.Steps.Add(CreateStep("SG-02", "空心球受拉", "网架焊接空心球受拉承载力验算", "JGJ 7-2010 5.1.2-2",
                "Nd ≤ 0.60·π·t·d·f·ηt / γRE",
                string.Format(CultureInfo.InvariantCulture, "ηt=1.10 → Nr,t={0:F1}kN", nrTens),
                nDemand, nrTens, "kN", "复核空心球与钢管相交处受拉承载力"));

            double minSphereD = Math.Max(2.2 * dTube, 180.0);
            result.Steps.Add(CreateStep("SG-03", "球径构造", "空心球外径与相邻杆件防碰撞构造校核", "JGJ 7-2010 5.1.1",
                "D_sphere ≥ 2.2·d_max 且 D/t ∈ [15, 35]",
                string.Format(CultureInfo.InvariantCulture, "D={0:F0}mm (≥{1:F0}mm), D/t={2:F1}", sphereD, minSphereD, sphereD / sphereT),
                minSphereD, sphereD, "mm", "保证相邻杆件焊缝间净距不小于 10mm"));

            // 空心球内加劲肋环板（圆环 + 工艺孔）
            double ribOutD = sphereD - 2.0 * sphereT;
            double ribInD = Math.Max(40.0, ribOutD * 0.35);
            var ribPoly = BuildCirclePolygon(ribOutD * 0.5, ribOutD * 0.5, ribOutD * 0.5, 36);
            var ribHoles = new List<BoltHole2D>();
            int nRadial = 6;
            double pcd = (ribOutD + ribInD) * 0.5;
            for (int i = 0; i < nRadial; i++)
            {
                double ang = 2.0 * Math.PI * i / nRadial;
                ribHoles.Add(new BoltHole2D(Math.Round(ribOutD * 0.5 + pcd * 0.5 * Math.Cos(ang), 1), Math.Round(ribOutD * 0.5 + pcd * 0.5 * Math.Sin(ang), 1), 22.0, "H" + (i + 1)));
            }
            var sphPart = CreatePolygonPlatePart("PL-SPH", "网架空心球内加劲肋环板", input.PlateSteelGrade, Math.Max(10.0, sphereT), ribOutD, ribOutD, 1, ribPoly, ribHoles);
            sphPart.ShapeKind = "CircularFlange";
            sphPart.OuterDiameterMm = Math.Round(ribOutD, 1);
            sphPart.InnerDiameterMm = Math.Round(ribInD, 1);
            sphPart.BoltCircleDiameterMm = Math.Round(pcd, 1);
            result.PlateParts.Add(sphPart);
        }

        // 29: 圆管法兰螺栓节点 (PipeFlangeBolted)
        private static void CalculatePipeFlangeBolted(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile pipe = EnsureSection(input.MainSection, 219, 219, 10, 10);
            double pipeD = Math.Max(100.0, pipe.H);
            double pipeT = Math.Max(6.0, pipe.Tw);
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 22.0);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            double d0 = bolt.HoleDiameterMm;

            int nBolts = Math.Max(6, input.BoltRows * Math.Max(1, input.BoltColumns));
            if (nBolts % 2 != 0) nBolts++;
            double pcd = pipeD + Math.Max(68.0, 3.2 * bolt.DiameterMm);
            double outerD = Math.Max(pcd + 2.0 * Math.Max(35.0, 1.8 * bolt.DiameterMm), input.PlateWidthMm);
            double innerD = Math.Max(40.0, pipeD - 2.0 * pipeT);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            BoltCapacityInfo cap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE);

            double nTens = Math.Max(0.0, input.AxialKn);
            double momentAbs = Math.Abs(input.MomentKnM);
            double shearAbs = Math.Abs(input.ShearKn);
            // 圆周均布螺栓最不利拉力：Nt,max = γ0·(N/n + 4M/(n·PCD))
            double ntMax = gamma0 * (nTens / nBolts + 4.0 * momentAbs * 1e3 / (nBolts * pcd));
            double nvEach = gamma0 * shearAbs / nBolts;

            result.Steps.Add(CreateStep("PFL-01", "法兰螺栓", "圆管法兰圆周高强螺栓最不利抗拉验算", "GB 50017-2017 11.4 / 16G519",
                "Nt,max = γ0·(N/n + 4M/(n·PCD)) ≤ 0.8P / γRE",
                string.Format(CultureInfo.InvariantCulture, "n={0}, PCD={1:F0}mm → Nt,max={2:F2}kN ≤ {3:F2}kN", nBolts, pcd, ntMax, cap.TensionCapacityKn),
                ntMax, cap.TensionCapacityKn, "kN", "圆周等分高强螺栓共同承受轴力与弯矩"));

            double comb = Math.Sqrt(Math.Pow(SafeDiv(nvEach, cap.ShearCapacityKn), 2) + Math.Pow(SafeDiv(ntMax, cap.TensionCapacityKn), 2));
            result.Steps.Add(CreateStep("PFL-02", "法兰螺栓", "圆管法兰螺栓拉剪联合作用验算", "GB 50017-2017 11.4.3-4",
                "√[(Nv/Nvb)² + (Nt/Ntb)²] ≤ 1.0",
                string.Format(CultureInfo.InvariantCulture, "Nv={0:F2}kN, Nt={1:F2}kN → 联合比={2:F3}", nvEach, ntMax, comb),
                comb, 1.0, "-", "验算法兰对接螺栓拉剪复合受力"));

            double eFlange = Math.Max(25.0, (pcd - pipeD) * 0.5);
            double bArc = Math.PI * pipeD / nBolts;
            double stiffK = input.HasEndPlateStiffener ? 0.72 : 1.0;
            double tReq = Math.Sqrt(6.0 * stiffK * ntMax * 1000.0 * eFlange / Math.Max(1.0, bArc * plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("PFL-03", "法兰板厚", "圆环法兰板抗弯厚度验算", "GB 50017-2017 / CECE 159",
                "t_req = √(6·βs·Nt·e / (b_arc·f/γRE)) ≤ tp",
                string.Format(CultureInfo.InvariantCulture, "e={0:F1}mm, b_arc={1:F1}mm → t_req={2:F2}mm ≤ tp={3:F1}mm", eFlange, bArc, tReq, tp),
                tReq, tp, "mm", input.HasEndPlateStiffener ? "已设径向加劲肋降低法兰板弯曲应力" : "无肋刚性法兰按环板悬臂弯矩验算"));

            double hf = Math.Max(6.0, input.FlangeFilletLegMm);
            double lw = 2.0 * Math.PI * pipeD;
            double sigmaW = (gamma0 * Math.Abs(input.AxialKn) * 1e3 + 4.0 * gamma0 * momentAbs * 1e6 / pipeD) / (0.7 * hf * lw);
            result.Steps.Add(CreateStep("PFL-04", "焊缝连接", "圆管与法兰板双面角焊缝验算", "GB 50017-2017 11.2.2",
                "σf ≤ βf·ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → σf={2:F1}MPa ≤ {3:F1}MPa", hf, lw, sigmaW, BetaFTransverse * ffw / gammaRE),
                sigmaW, BetaFTransverse * ffw / gammaRE, "MPa", "圆管内外壁与法兰板全周双面围焊"));

            // 真实圆形环形法兰零件（带外圆、内圆、PCD 螺栓圆及圆周真实孔坐标）
            double cx = outerD * 0.5, cy = outerD * 0.5;
            var flgPoly = BuildCirclePolygon(cx, cy, outerD * 0.5, 36);
            var flgHoles = new List<BoltHole2D>(nBolts);
            for (int i = 0; i < nBolts; i++)
            {
                double ang = 2.0 * Math.PI * i / nBolts;
                flgHoles.Add(new BoltHole2D(
                    Math.Round(cx + pcd * 0.5 * Math.Cos(ang), 1),
                    Math.Round(cy + pcd * 0.5 * Math.Sin(ang), 1),
                    d0,
                    "F" + (i + 1)));
            }
            var flgPart = CreatePolygonPlatePart("PL-FLG", "圆管环形对接法兰板", input.PlateSteelGrade, tp, outerD, outerD, 2, flgPoly, flgHoles);
            flgPart.ShapeKind = "CircularFlange";
            flgPart.OuterDiameterMm = Math.Round(outerD, 1);
            flgPart.InnerDiameterMm = Math.Round(innerD, 1);
            flgPart.BoltCircleDiameterMm = Math.Round(pcd, 1);
            flgPart.NetAreaMm2 = Math.Round(Math.Max(1.0, Math.PI * (outerD * outerD - innerD * innerD) * 0.25 - nBolts * Math.PI * d0 * d0 * 0.25), 1);
            result.PlateParts.Add(flgPart);
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * tp, nBolts));
        }

        // 30: 腹板加劲肋深化节点 (WebStiffenerRibDetail)
        private static void CalculateWebStiffenerRibDetail(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile beam = EnsureSection(input.MainSection, 600, 250, 10, 16);
            double h0 = Math.Max(160.0, beam.H - 2.0 * beam.Tf);
            double bs = Math.Max(60.0, Math.Min((beam.B - beam.Tw) * 0.5 - 5.0, input.PlateWidthMm > 40.0 ? input.PlateWidthMm : (beam.B - beam.Tw) * 0.5 - 5.0));
            double ts = Math.Max(8.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : Math.Ceiling(bs / 15.0));
            SteelStrengthValues stSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, ts);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);

            double ratio = bs / ts;
            double maxRatio = 15.0 * Math.Sqrt(235.0 / Math.Max(235.0, stSteel.F));
            result.Steps.Add(CreateStep("WSR-01", "宽厚比", "腹板横向/支承加劲肋外伸宽厚比验算", "GB 50017-2017 6.3.2",
                "bs / ts ≤ 15·√(235/fy)",
                string.Format(CultureInfo.InvariantCulture, "bs={0:F1}mm, ts={1:F1}mm → bs/ts={2:F2} ≤ {3:F2}", bs, ts, ratio, maxRatio),
                ratio, maxRatio, "-", "控制加劲肋自身局部稳定"));

            double fConc = gamma0 * Math.Max(150.0, Math.Abs(input.ShearKn));
            double cut = Math.Min(25.0, bs * 0.25);
            double aBear = 2.0 * Math.Max(20.0, bs - cut) * ts;
            double sigmaBear = fConc * 1e3 / aBear;
            double fce = 1.25 * stSteel.F / gammaRE;
            result.Steps.Add(CreateStep("WSR-02", "端面承压", "支承加劲肋端面刨平顶紧局部承压验算", "GB 50017-2017 6.4.2",
                "σc = F / (2·(bs - c)·ts) ≤ fce / γRE",
                string.Format(CultureInfo.InvariantCulture, "F={0:F1}kN, 切角 c={1:F0}mm, A_bear={2:F0}mm² → σc={3:F1}MPa ≤ {4:F1}MPa", fConc, cut, aBear, sigmaBear, fce),
                sigmaBear, fce, "MPa", "加劲肋端面刨平顶紧翼缘并避开腹板焊脚切角"));

            double aEff = 2.0 * bs * ts + Math.Min(15.0 * beam.Tw * Math.Sqrt(235.0 / Math.Max(235.0, stSteel.F)), h0 * 0.3) * beam.Tw;
            double nStabCap = 0.85 * aEff * stSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("WSR-03", "面外稳定", "支承加劲肋组合截面面外轴压稳定验算", "GB 50017-2017 6.4.1",
                "F ≤ φ·A_eff·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "A_eff={0:F0}mm², φ≈0.85 → Ncap={1:F1}kN", aEff, nStabCap),
                fConc, nStabCap, "kN", "计入加劲肋两侧各 15·tw·εk 范围腹板共同工作"));

            double hf = Math.Max(6.0, input.StiffenerFilletLegMm);
            double lw = 4.0 * Math.Max(80.0, h0 - 2.0 * cut);
            double tauW = fConc * 1e3 / (0.7 * hf * lw);
            result.Steps.Add(CreateStep("WSR-04", "焊缝连接", "加劲肋与腹板双面角焊缝抗剪验算", "GB 50017-2017 11.2.2",
                "τf ≤ ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "hf={0:F1}mm, lw={1:F0}mm → τf={2:F1}MPa ≤ {3:F1}MPa", hf, lw, tauW, ffw / gammaRE),
                tauW, ffw / gammaRE, "MPa", "加劲肋双面连续角焊缝传力至腹板"));

            // 四角切角多边形加劲肋（避开腹板与翼缘角焊缝）
            var stfPoly = new List<Point2D>
            {
                new Point2D(Math.Round(cut, 1), 0.0),
                new Point2D(Math.Round(bs, 1), 0.0),
                new Point2D(Math.Round(bs, 1), Math.Round(h0, 1)),
                new Point2D(Math.Round(cut, 1), Math.Round(h0, 1)),
                new Point2D(0.0, Math.Round(h0 - cut, 1)),
                new Point2D(0.0, Math.Round(cut, 1))
            };
            var stfPart = CreatePolygonPlatePart("PL-STF", "腹板切角加劲肋", input.PlateSteelGrade, ts, bs, h0, 2, stfPoly, new List<BoltHole2D>());
            stfPart.ShapeKind = "Polygon";
            result.PlateParts.Add(stfPart);
        }

        // 31: 预埋件/化学及后扩底锚栓节点 (EmbeddedAnchorPlate)
        private static void CalculateEmbeddedAnchorPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(12.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 16.0);
            double bp = Math.Max(220.0, input.PlateWidthMm);
            double lp = Math.Max(220.0, input.PlateHeightMm);
            double hef = Math.Max(110.0, input.AnchorEmbedDepthMm > 0 ? Math.Min(input.AnchorEmbedDepthMm, 300.0) : 160.0);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(Math.Max(12, Math.Min(24, input.AnchorBoltDiameterMm)), true);
            int ancCount = Math.Max(4, input.AnchorBoltCount);

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nTens = gamma0 * Math.Max(20.0, Math.Abs(input.AxialKn));
            double mDemand = gamma0 * Math.Abs(input.MomentKnM);

            // JGJ 145-2013 第 6.1 节：后扩底/化学锚栓钢材受拉与混凝土锥体受拉破坏
            double lever = Math.Max(100.0, lp - 90.0);
            double ntEach = nTens / ancCount + (mDemand * 1e3 / lever) / Math.Max(2, ancCount / 2);
            double nvEach = vDemand / ancCount;
            double nSteelCap = anchor.EffectiveAreaMm2 * 310.0 / 1000.0 / gammaRE; // 8.8级化学/后扩底锚栓受拉设计值
            result.Steps.Add(CreateStep("EAP-01", "锚栓受拉", "化学/后扩底锚栓钢材受拉承载力验算", "JGJ 145-2013 6.1.2",
                "Nt ≤ As·fy,a / (γR·γRE)",
                string.Format(CultureInfo.InvariantCulture, "n={0}-M{1}, Nt={2:F2}kN ≤ Nsa={3:F2}kN", ancCount, anchor.DiameterMm, ntEach, nSteelCap),
                ntEach, nSteelCap, "kN", "后锚固锚栓采用 8.8 级化学或机械后扩底锚栓"));

            // 混凝土锥体受拉破坏（JGJ 145-2013 6.1.3：N_Rk,c = 7.0·√fcu·hef^1.5，换算设计值）
            double fcu = fc / 0.67;
            double nConeCap = (7.0 * Math.Sqrt(fcu) * Math.Pow(hef, 1.5) / 1000.0) / (1.8 * gammaRE);
            result.Steps.Add(CreateStep("EAP-02", "混凝土锥体", "锚栓群混凝土锥体受拉破坏承载力验算", "JGJ 145-2013 6.1.3",
                "Nt,tot ≤ N_Rd,c = 7.0·√fcu·hef^1.5 / (γc·γRE)",
                string.Format(CultureInfo.InvariantCulture, "{0}, hef={1:F0}mm → N_Rd,c={2:F1}kN", input.ConcreteGrade, hef, nConeCap),
                nTens, nConeCap, "kN", "须保证混凝土基材无裂缝或按开裂混凝土折减"));

            double vSteelCap = 0.5 * anchor.EffectiveAreaMm2 * 310.0 / 1000.0 / gammaRE;
            double comb = Math.Pow(SafeDiv(ntEach, nSteelCap), 1.5) + Math.Pow(SafeDiv(nvEach, vSteelCap), 1.5);
            result.Steps.Add(CreateStep("EAP-03", "拉剪联合", "后锚固锚栓拉剪联合作用验算", "JGJ 145-2013 6.2.1",
                "(Nt/Nrd)^1.5 + (Nv/Vrd)^1.5 ≤ 1.0",
                string.Format(CultureInfo.InvariantCulture, "Nt={0:F2}kN, Nv={1:F2}kN → 联合比={2:F3}", ntEach, nvEach, comb),
                comb, 1.0, "-", "按 JGJ 145-2013 1.5 次方交互公式复核"));

            double tReq = Math.Sqrt(6.0 * ntEach * 1000.0 * 45.0 / Math.Max(1.0, 110.0 * plateSteel.F / gammaRE));
            result.Steps.Add(CreateStep("EAP-04", "锚板厚度", "预埋锚板抗弯厚度与构造复核", "GB 50010-2010 9.7.2",
                "t_req ≤ tp 且 tp ≥ 0.6·d_anc",
                string.Format(CultureInfo.InvariantCulture, "t_req={0:F2}mm ≤ tp={1:F1}mm", tReq, tp),
                tReq, tp, "mm", "锚板厚度满足抗弯及防翘曲刚度要求"));

            int rows = ancCount >= 6 ? 3 : 2;
            int cols = Math.Max(2, (int)Math.Ceiling((double)ancCount / rows));
            var embHoles = BuildGridHoles(bp, lp, rows, cols, (lp - 90.0) / Math.Max(1, rows - 1), bp - 90.0, anchor.HoleDiameterMm, "E");
            result.PlateParts.Add(CreateRectPlatePart("PL-EMB", "预埋/后锚固钢锚板", input.PlateSteelGrade, tp, bp, lp, 1, embHoles));
            result.BoltBillItems.Add(CreateAnchorBillItem(anchor, input.AnchorBoltGrade, hef, embHoles.Count));
        }

        // 32: 箱形柱隔板贯通式梁柱刚接节点 (BoxColumnThroughDiaphragm)
        private static void CalculateBoxColumnThroughDiaphragm(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double colB = Math.Max(200.0, input.MainSection?.B ?? 400.0);
            double colH = Math.Max(200.0, input.MainSection?.H ?? 400.0);
            double bmH = Math.Max(200.0, input.SecondarySection?.H ?? 450.0);
            double bmB = Math.Max(120.0, input.SecondarySection?.B ?? 200.0);
            double bmTf = Math.Max(8.0, input.SecondarySection?.Tf ?? 14.0);
            double td = Math.Max(bmTf + 2.0, input.DiaphragmThicknessMm > 0 ? input.DiaphragmThicknessMm : 20.0);
            double ext = Math.Max(25.0, input.DiaphragmExtensionMm);
            double tp = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 12.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, td);

            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double fFlange = (mDemand * 1e3) / Math.Max(120.0, bmH - bmTf);
            double diaCap = (bmB * td * plateSteel.F) / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BTD-01", "贯通隔板", "贯通水平隔板与梁翼缘全熔透对接验算", "16G519 / GB 50017 11.2.1",
                "Nf = M/(h-tf) ≤ bf·td·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F1}kN ≤ {1:F1}kN (td={2:F0}mm, 外伸={3:F0}mm)", fFlange, diaCap, td, ext),
                fFlange, diaCap, "kN", "隔板外伸柱壁不小于25mm并与柱壁/梁翼缘全熔透焊"));

            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("BTD-02", "腹板剪力", "腹板高强螺栓剪力板受剪验算", "GB 50017 11.4.2",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN ({2}-M{3})", vDemand, nvCap, rows, bolt.DiameterMm),
                vDemand, nvCap, "kN", "单侧高强螺栓剪力板"));

            double diaW = colB + 2.0 * ext;
            double diaL = colH + 2.0 * ext;
            result.PlateParts.Add(CreateRectPlatePart("PL-DIA", "贯通水平隔板", input.PlateSteelGrade, td, diaW, diaL, 2, new List<BoltHole2D>()));
            var webHoles = BuildGridHoles(120.0, bmH * 0.72, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "腹板剪力连接板", input.PlateSteelGrade, tp, 120.0, bmH * 0.72, 1, webHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 12.0, rows));
        }

        // 33: 箱形柱内隔板(电渣焊)梁柱刚接节点 (BoxColumnInternalDiaphragmESW)
        private static void CalculateBoxColumnInternalDiaphragmESW(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double colB = Math.Max(200.0, input.MainSection?.B ?? 400.0);
            double colH = Math.Max(200.0, input.MainSection?.H ?? 400.0);
            double colTw = Math.Max(8.0, input.MainSection?.Tw ?? 16.0);
            double bmH = Math.Max(200.0, input.SecondarySection?.H ?? 450.0);
            double bmB = Math.Max(120.0, input.SecondarySection?.B ?? 200.0);
            double bmTf = Math.Max(8.0, input.SecondarySection?.Tf ?? 14.0);
            double td = Math.Max(bmTf + 2.0, input.DiaphragmThicknessMm > 0 ? input.DiaphragmThicknessMm : 20.0);
            double holeD = Math.Max(25.0, input.EswHoleDiameterMm);
            double tp = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 12.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, td);

            double fFlange = (gamma0 * Math.Abs(input.MomentKnM) * 1e3) / Math.Max(120.0, bmH - bmTf);
            double diaEffW = Math.Max(60.0, bmB - holeD);
            double diaCap = diaEffW * td * plateSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BID-01", "内隔板承载", "箱柱内隔板电渣焊净截面承载力验算", "JGJ 99 / 16G519",
                "Nf ≤ (bf - d_esw)·td·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F1}kN ≤ {1:F1}kN (电渣焊孔Φ{2:F0})", fFlange, diaCap, holeD),
                fFlange, diaCap, "kN", "内隔板设电渣焊孔与衬垫板"));

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("BID-02", "腹板受剪", "腹板剪力板高强螺栓受剪验算", "GB 50017 11.4.2",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, nvCap),
                vDemand, nvCap, "kN", "腹板螺栓抗剪"));

            double inW = Math.Max(100.0, colB - 2.0 * colTw);
            double inL = Math.Max(100.0, colH - 2.0 * colTw);
            var diaHoles = new List<BoltHole2D> { new BoltHole2D(0, 0, holeD, "ESW") };
            result.PlateParts.Add(CreateRectPlatePart("PL-IDIA", "箱柱内隔板(带电渣焊孔)", input.PlateSteelGrade, td, inW, inL, 2, diaHoles));
            var webHoles = BuildGridHoles(120.0, bmH * 0.72, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "腹板剪力板", input.PlateSteelGrade, tp, 120.0, bmH * 0.72, 1, webHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 12.0, rows));
        }

        // 34: H形柱弱轴梁柱刚接节点 (BeamColumnWeakAxisMoment)
        private static void CalculateBeamColumnWeakAxisMoment(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double colH = Math.Max(200.0, input.MainSection?.H ?? 350.0);
            double colB = Math.Max(150.0, input.MainSection?.B ?? 350.0);
            double colTf = Math.Max(10.0, input.MainSection?.Tf ?? 19.0);
            double bmH = Math.Max(200.0, input.SecondarySection?.H ?? 400.0);
            double bmB = Math.Max(120.0, input.SecondarySection?.B ?? 200.0);
            double bmTf = Math.Max(8.0, input.SecondarySection?.Tf ?? 13.0);
            double outreach = Math.Max(40.0, input.WeakAxisStiffenerOutreachMm);
            double tp = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 12.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues stfSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, bmTf + 2.0);

            double fFlange = (gamma0 * Math.Abs(input.MomentKnM) * 1e3) / Math.Max(120.0, bmH - bmTf);
            double stfCap = bmB * Math.Max(bmTf, tp) * stfSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("HWA-01", "伸出加劲肋", "柱弱轴横向伸出加劲肋抗拉/压验算", "16G519 / GB 50017 12.3",
                "Nf ≤ bf·ts·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F1}kN ≤ {1:F1}kN (伸出={2:F0}mm)", fFlange, stfCap, outreach),
                fFlange, stfCap, "kN", "加劲肋伸出柱翼缘外侧与梁翼缘全熔透对接"));

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("HWA-02", "腹板剪力板", "弱轴腹板剪力板高强螺栓受剪验算", "GB 50017 11.4.2",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, nvCap),
                vDemand, nvCap, "kN", "弱轴竖向剪力连接板"));

            double stfL = (colH - 2.0 * colTf) * 0.5 + colB * 0.5 + outreach;
            result.PlateParts.Add(CreateRectPlatePart("PL-STF-W", "柱弱轴伸出加劲肋", input.PlateSteelGrade, Math.Max(bmTf, 14.0), bmB, stfL, 2, new List<BoltHole2D>()));
            var webHoles = BuildGridHoles(130.0, bmH * 0.72, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "弱轴腹板剪力板", input.PlateSteelGrade, tp, 130.0, bmH * 0.72, 1, webHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 12.0, rows));
        }

        // 35: 梁端加腋加强型刚接节点 (BeamColumnHaunchedMoment)
        private static void CalculateBeamColumnHaunchedMoment(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double bmH = Math.Max(200.0, input.SecondarySection?.H ?? 450.0);
            double bmB = Math.Max(120.0, input.SecondarySection?.B ?? 200.0);
            double hLen = Math.Max(200.0, input.HaunchLengthMm);
            double hDep = Math.Max(100.0, input.HaunchDepthMm);
            double hThk = Math.Max(10.0, input.HaunchPlateThicknessMm);
            double tp = Math.Max(16.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 24.0);
            int rows = Math.Max(4, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);

            double effDepth = bmH + (input.HaunchMode == HaunchMode.Both ? 2.0 * hDep : hDep);
            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double nMaxBolt = (mDemand * 1e3) / Math.Max(150.0, effDepth - 60.0) / cols;
            double ntCap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).TensionCapacityKn;
            result.Steps.Add(CreateStep("BHN-01", "加腋端板螺栓", "加腋后增大力臂高强螺栓抗拉验算", "16G519 / GB 50017 11.4.2",
                "Nt,max ≤ Nt,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "有效高度={0:F0}mm, Nt={1:F1}kN ≤ {2:F1}kN", effDepth, nMaxBolt, ntCap),
                nMaxBolt, ntCap, "kN", "塑性铰外移至加腋末端"));

            double hComp = (mDemand * 1e3) / Math.Max(150.0, effDepth);
            double hCap = bmB * hThk * plateSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BHN-02", "腋板承载", "楔形腋板斜翼缘受压/受拉验算", "GB 50011 第8章",
                "Fh ≤ bh·th·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Fh={0:F1}kN ≤ {1:F1}kN", hComp, hCap),
                hComp, hCap, "kN", "上下加腋腋板全熔透焊"));

            int haunchQty = input.HaunchMode == HaunchMode.Both ? 2 : 1;
            var epHoles = BuildGridHoles(Math.Max(bmB + 40.0, input.PlateWidthMm), effDepth + 120.0, rows, cols, input.BoltPitchMm, input.BoltGaugeMm, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-EP", "加腋端板", input.PlateSteelGrade, tp, Math.Max(bmB + 40.0, input.PlateWidthMm), effDepth + 120.0, 1, epHoles));
            var haunchPoly = new List<Point2D> { new Point2D(0, 0), new Point2D(hLen, 0), new Point2D(0, hDep) };
            var hp = CreatePolygonPlatePart("PL-HNC", "梁端加腋腹板", input.PlateSteelGrade, hThk, hLen, hDep, haunchQty, haunchPoly, new List<BoltHole2D>());
            hp.ShapeKind = "Polygon";
            result.PlateParts.Add(hp);
            result.PlateParts.Add(CreateRectPlatePart("PL-HFL", "梁端加腋斜翼缘", input.PlateSteelGrade, hThk, bmB, Math.Sqrt(hLen * hLen + hDep * hDep), haunchQty, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 20.0, epHoles.Count));
        }

        // 36: 梁腹板开洞补强节点 (BeamWebOpeningReinforced)
        private static void CalculateBeamWebOpeningReinforced(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double bmH = Math.Max(250.0, input.MainSection?.H ?? 550.0);
            double bmTw = Math.Max(6.0, input.MainSection?.Tw ?? 10.0);
            double openH = input.OpeningShape == WebOpeningShape.Circular
                ? Math.Max(50.0, input.OpeningWidthMm)
                : Math.Max(50.0, input.OpeningHeightMm);
            double openW = Math.Max(50.0, input.OpeningWidthMm);
            double distEnd = Math.Max(100.0, input.OpeningDistFromEndMm);
            double tr = Math.Max(6.0, input.OpeningReinforceThicknessMm);
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tr);

            // GB 50017 第 6.5 节：洞高 <= 0.5h，距梁端 >= h
            double maxAllowedH = 0.5 * bmH;
            result.Steps.Add(CreateStep("WOP-01", "洞径限值", "腹板开洞高度限值校验（h0 ≤ 0.5h）", "GB 50017 6.5.1",
                "h0 ≤ 0.5·h",
                string.Format(CultureInfo.InvariantCulture, "h0={0:F0}mm ≤ 0.5×{1:F0}={2:F0}mm", openH, bmH, maxAllowedH),
                openH, maxAllowedH, "mm", "超出 0.5h 须按空腹桁架专门验算或红灯告警"));

            result.Steps.Add(CreateStep("WOP-02", "洞端距限值", "洞口中心距梁端净距校验（d_end ≥ h）", "GB 50017 6.5.1",
                "d_end ≥ h",
                string.Format(CultureInfo.InvariantCulture, "要求 ≥ {0:F0}mm，实取 {1:F0}mm", bmH, distEnd),
                bmH, distEnd, "mm", "避免洞口落入梁端高剪区或塑性铰区"));

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double netWebArea = Math.Max(40.0, bmH - openH - 40.0) * bmTw + 2.0 * 40.0 * tr;
            double vCap = netWebArea * steel.Fv / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("WOP-03", "补强抗剪", "开洞截面补强后净截面抗剪承载力验算", "GB 50017 6.5.2",
                "V ≤ (Aw,net + 2·Ar)·fv / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, vCap),
                vDemand, vCap, "kN", "双侧补强板与纵向加劲肋参与抗剪"));

            double pOut = Math.Max(openW, openH) + 100.0;
            var ring = CreateRectPlatePart("PL-WOP", "腹板开洞补强板", input.PlateSteelGrade, tr, pOut, pOut, 2, new List<BoltHole2D>());
            if (input.OpeningShape == WebOpeningShape.Circular)
            {
                ring.ShapeKind = "CircularFlange";
                ring.OuterDiameterMm = pOut;
                ring.InnerDiameterMm = openW;
            }
            result.PlateParts.Add(ring);
        }

        // 37: 钢管混凝土柱加强环板与穿心牛腿节点 (CfstColumnRingPlate)
        private static void CalculateCfstColumnRingPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double colD = Math.Max(250.0, input.MainSection?.H ?? 450.0);
            double bmH = Math.Max(200.0, input.SecondarySection?.H ?? 450.0);
            double bmB = Math.Max(120.0, input.SecondarySection?.B ?? 200.0);
            double bmTf = Math.Max(8.0, input.SecondarySection?.Tf ?? 14.0);
            double outreach = Math.Max(60.0, input.RingPlateOutreachMm);
            double tr = Math.Max(bmTf + 2.0, input.DiaphragmThicknessMm > 0 ? input.DiaphragmThicknessMm : 20.0);
            double tp = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 12.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tr);

            double fFlange = (gamma0 * Math.Abs(input.MomentKnM) * 1e3) / Math.Max(120.0, bmH - bmTf);
            double ringCap = outreach * tr * steel.F * 2.0 / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("CFR-01", "环板受拉", "钢管混凝土柱加强环板传力承载力验算", "GB 50017 第14章 / 16G519",
                "Nf ≤ 2·b_ring·tr·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "Nf={0:F1}kN ≤ {1:F1}kN (外伸={2:F0}mm)", fFlange, ringCap, outreach),
                fFlange, ringCap, "kN", "环板双侧绕柱传递梁翼缘弯矩"));

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("CFR-02", "腹板栓接", "梁腹板剪力板高强螺栓受剪验算", "GB 50017 11.4.2",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, nvCap),
                vDemand, nvCap, "kN", "竖向剪力连接板"));

            double ringOD = colD + 2.0 * outreach;
            var ringPart = CreateRectPlatePart("PL-RING", "钢管混凝土柱加强环板", input.PlateSteelGrade, tr, ringOD, ringOD, 2, new List<BoltHole2D>());
            if (input.MainSection?.Shape != SectionShapeType.WeldedBox && input.MainSection?.Shape != SectionShapeType.SquareTube && input.MainSection?.Shape != SectionShapeType.RectTube)
            {
                ringPart.ShapeKind = "CircularFlange";
                ringPart.OuterDiameterMm = ringOD;
                ringPart.InnerDiameterMm = colD;
            }
            result.PlateParts.Add(ringPart);
            var webHoles = BuildGridHoles(120.0, bmH * 0.72, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-WEB", "腹板剪力板", input.PlateSteelGrade, tp, 120.0, bmH * 0.72, 1, webHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 12.0, rows));
        }

        // 38: 柱截面转换拼接节点 (ColumnSectionTransitionSplice)
        private static void CalculateColumnSectionTransitionSplice(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double botH = Math.Max(250.0, input.MainSection?.H ?? 400.0);
            double topH = Math.Max(200.0, input.SecondarySection?.H ?? 350.0);
            double topB = Math.Max(150.0, input.SecondarySection?.B ?? 350.0);
            double transL = Math.Max(300.0, input.TransitionZoneLengthMm);
            double tp = Math.Max(14.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 16.0);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);

            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double nBoltTotal = 2 * rows * cols * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("CTR-01", "拼接螺栓", "截面转换拼接高强螺栓群受剪验算", "16G519 / GB 50017 12.2",
                "N_splice ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "分配轴力={0:F1}kN ≤ {1:F1}kN", nDemand * 0.5, nBoltTotal),
                nDemand * 0.5, nBoltTotal, "kN", "转换过渡段上下端设水平封口隔板，柱壁与翼缘按 1:6 坡度过渡"));

            result.PlateParts.Add(CreateRectPlatePart("PL-TDIA", "转换段水平封口隔板", input.PlateSteelGrade, Math.Max(20.0, tp), botH, botH, 2, new List<BoltHole2D>()));
            var spHoles = BuildGridHoles(topB * 0.85, transL * 0.75, rows, cols, input.BoltPitchMm, input.BoltGaugeMm, bolt.HoleDiameterMm, "C");
            result.PlateParts.Add(CreateRectPlatePart("PL-SPL", "转换段翼缘拼接板", input.PlateSteelGrade, tp, topB * 0.85, transL * 0.75, 2, spHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 18.0, spHoles.Count * 2));
        }

        // 39: 矩形/方钢管直接相贯焊接节点 (RhsDirectWeldedJoint)
        private static void CalculateRhsDirectWeldedJoint(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double b0 = Math.Max(100.0, input.MainSection?.B ?? 250.0);
            double t0 = Math.Max(4.0, input.MainSection?.Tw ?? 10.0);
            double bi = Math.Max(50.0, input.SecondarySection?.B ?? 150.0);
            double ti = Math.Max(3.0, input.SecondarySection?.Tw ?? 8.0);
            double theta = Math.Max(30.0, Math.Min(90.0, input.IntersectionAngleDeg)) * Math.PI / 180.0;
            double beta = bi / b0;
            double gamma = b0 / (2.0 * t0);

            result.Steps.Add(CreateStep("RHS-01", "几何适用范围", "方/矩形管相贯节点 β=bi/b0 与宽厚比校验", "GB 50017 13.3.1",
                "0.25 ≤ β ≤ 0.85 且 b0/t0 ≤ 35",
                string.Format(CultureInfo.InvariantCulture, "β={0:F2}, b0/t0={1:F1}", beta, b0 / t0),
                Math.Max(beta / 0.85, (b0 / t0) / 35.0), 1.0, "-", "方管相贯几何参数校验"));

            SteelStrengthValues chordSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, t0);
            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double capKn = (2.0 * chordSteel.F * t0 * t0 / Math.Max(0.25, 1.0 - beta)) * (bi / b0 + 2.0 * Math.Sqrt(1.0 - beta)) / 1000.0 / Math.Sin(theta) / gammaRE;
            result.Steps.Add(CreateStep("RHS-02", "主管壁塑性承载", "方管相贯节点主管受压/拉塑性承载力验算", "GB 50017 表13.3.2",
                "Ni ≤ N_rhs / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (角度={2:F0}°)", nDemand, capKn, input.IntersectionAngleDeg),
                nDemand, capKn, "kN", input.RhsLayout == RhsJointLayout.Overlap ? "搭接型相贯" : "间隙型相贯"));

            result.PlateParts.Add(CreateRectPlatePart("PL-RHS-STF", "支管相贯加劲贴板", input.PlateSteelGrade, Math.Max(8.0, t0), bi + 30.0, bi + 60.0, 1, new List<BoltHole2D>()));
        }

        // 40: 焊接空心球网架节点 (SpaceGridWeldedHollowSphere)
        private static void CalculateSpaceGridWeldedHollowSphere(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double D = Math.Max(160.0, input.SphereDiameterMm > 0 ? input.SphereDiameterMm : 320.0);
            double t = Math.Max(6.0, input.SphereWallThicknessMm > 0 ? input.SphereWallThicknessMm : 12.0);
            double dTube = Math.Max(48.0, input.SecondarySection?.H ?? 140.0);
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, t);

            // JGJ 7-2010 5.3.2：受压承载力 Nc = (0.29 + 0.54*d/D) * eta_c * pi * t * d * f (近似，带肋提高 1.4)
            double ribFactor = input.SphereWithRib ? 1.40 : 1.0;
            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double nCap = ribFactor * (0.29 + 0.54 * (dTube / D)) * Math.PI * t * dTube * steel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("WSP-01", "空心球承载", "焊接空心球受压/受拉承载力验算", "JGJ 7-2010 5.3.2",
                "N ≤ η·(0.29+0.54d/D)·π·t·d·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "WS{0:F0}×{1:F0}({2}), N={3:F1}kN ≤ {4:F1}kN", D, t, input.SphereWithRib ? "带肋" : "无肋", nDemand, nCap),
                nDemand, nCap, "kN", "杆件钢管坡口全熔透焊于空心球表面"));

            var sp = CreateRectPlatePart("WS-SPHERE", input.SphereWithRib ? "带肋焊接空心球" : "无肋焊接空心球", input.PlateSteelGrade, t, D, D, 1, new List<BoltHole2D>());
            sp.ShapeKind = "SphereNode";
            sp.OuterDiameterMm = D;
            sp.InnerDiameterMm = Math.Max(20.0, D - 2.0 * t);
            result.PlateParts.Add(sp);
            if (input.SphereWithRib)
                result.PlateParts.Add(CreateRectPlatePart("PL-RIB", "空心球内部加劲肋", input.PlateSteelGrade, Math.Max(8.0, t * 0.8), D - 2.0 * t, D - 2.0 * t, 1, new List<BoltHole2D>()));
        }

        // 41: 螺栓球网架节点 (SpaceGridBoltedSphere)
        private static void CalculateSpaceGridBoltedSphere(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double D = Math.Max(100.0, input.SphereDiameterMm > 0 ? input.SphereDiameterMm : 200.0);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), true);
            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double ntCap = bolt.EffectiveAreaMm2 * 400.0 / 1000.0 / gammaRE; // 40Cr/20MnTiB 10.9S 网架高强螺栓
            result.Steps.Add(CreateStep("BSP-01", "网架螺栓抗拉", "螺栓球高强螺栓受拉承载力验算", "JGJ 7-2010 5.2.3",
                "N ≤ Ae·ftb / γRE",
                string.Format(CultureInfo.InvariantCulture, "M{0}, N={1:F1}kN ≤ {2:F1}kN", bolt.DiameterMm, nDemand, ntCap),
                nDemand, ntCap, "kN", "高强螺栓拧入球体深度 ≥ 1.1d"));

            double minD = Math.Max(80.0, bolt.DiameterMm * 4.5);
            result.Steps.Add(CreateStep("BSP-02", "球径与套筒", "螺栓球最小球径与套筒抗压复核", "JGJ 7-2010 5.2.5",
                "D_ball ≥ 4.5·d",
                string.Format(CultureInfo.InvariantCulture, "D={0:F0}mm ≥ {1:F0}mm", D, minD),
                minD, D, "mm", "含六角套筒、锥头与销钉防松装配"));

            var bsp = CreateRectPlatePart("BS-SPHERE", "实心螺栓球", input.PlateSteelGrade, D, D, D, 1, new List<BoltHole2D>());
            bsp.ShapeKind = "SphereNode";
            bsp.OuterDiameterMm = D;
            result.PlateParts.Add(bsp);
            result.PlateParts.Add(CreateRectPlatePart("PL-CONE", "杆端锥头/封板与套筒", input.PlateSteelGrade, 16.0, bolt.DiameterMm * 2.2, bolt.DiameterMm * 3.0, 4, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, BoltGrade.Grade10_9S, bolt.DiameterMm * 3.5, 4));
        }

        // 42: 主次梁切角与高差支托节点 (BeamToBeamCopeSupport)
        private static void CalculateBeamToBeamCopeSupport(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double secH = Math.Max(200.0, input.SecondarySection?.H ?? 350.0);
            double secTw = Math.Max(5.0, input.SecondarySection?.Tw ?? 7.0);
            double copeL = Math.Max(60.0, input.TopCopeLengthMm > 0 ? input.TopCopeLengthMm : 130.0);
            double copeD = Math.Max(15.0, input.TopCopeDepthMm > 0 ? input.TopCopeDepthMm : 25.0);
            double tp = Math.Max(8.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 10.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues secSteel = SteelMaterialTable.GetSteelStrength(input.SecondarySteelGrade, secTw);

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double netH = Math.Max(80.0, secH - copeD - (input.HasBottomCope ? input.BottomCopeDepthMm : 0.0));
            double vWebCap = netH * secTw * secSteel.Fv / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BCP-01", "切角净截面", "次梁切角后腹板净截面抗剪验算", "16G519 / GB 50017",
                "V ≤ (h - dc)·tw·fv / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN (切角{2:F0}×{3:F0}, R={4:F0})", vDemand, vWebCap, copeL, copeD, input.CopeFilletRadiusMm),
                vDemand, vWebCap, "kN", "切角转角处须做成 R≥15mm 圆弧过渡"));

            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("BCP-02", "支托螺栓", "剪力板及支托高强螺栓受剪验算", "GB 50017 11.4.2",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, nvCap),
                vDemand, nvCap, "kN", "高差支托板加劲肋协同传力"));

            var spHoles = BuildGridHoles(120.0, netH * 0.85, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-COPE-SP", "切角端剪力板", input.PlateSteelGrade, tp, 120.0, netH * 0.85, 1, spHoles));
            result.PlateParts.Add(CreateRectPlatePart("PL-SEAT", "高差支托托板与加劲肋", input.PlateSteelGrade, tp + 2.0, 140.0, Math.Max(100.0, input.BeamCopeDropMm + 60.0), 1, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + secTw, rows));
        }

        // 43: 偏心支撑耗能梁段加劲肋与斜撑节点 (EccentricBraceLinkStiffener)
        private static void CalculateEccentricBraceLinkStiffener(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double bmH = Math.Max(250.0, input.MainSection?.H ?? 450.0);
            double bmB = Math.Max(150.0, input.MainSection?.B ?? 200.0);
            double bmTw = Math.Max(6.0, input.MainSection?.Tw ?? 9.0);
            double bmTf = Math.Max(10.0, input.MainSection?.Tf ?? 14.0);
            double linkE = Math.Max(300.0, input.EccentricLinkLengthMm);
            double stfSpacing = Math.Max(120.0, input.LinkStiffenerSpacingMm);
            double tp = Math.Max(12.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 16.0);
            int rows = Math.Max(3, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(input.BoltDiameterMm, true);
            SteelStrengthValues steel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, bmTf);

            double vp = 0.58 * bmH * bmTw * steel.Fy / 1000.0;
            double mp = bmB * bmTf * (bmH - bmTf) * steel.Fy / 1e6;
            double eLimit = 1.6 * mp * 1000.0 / Math.Max(1.0, vp);
            result.Steps.Add(CreateStep("ECL-01", "耗能梁段判别", "偏心支撑耗能梁段屈服模式判别（e ≤ 1.6Mp/Vp 为剪切型）", "GB 50011 8.2.8",
                "e ≤ 1.6·Mp/Vp (剪切屈服型耗能最优)",
                string.Format(CultureInfo.InvariantCulture, "e={0:F0}mm, 1.6Mp/Vp={1:F0}mm", linkE, eLimit),
                linkE, eLimit, "mm", linkE <= eLimit ? "剪切型耗能梁段" : "弯剪混合/弯曲型耗能梁段"));

            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double nBoltCap = rows * cols * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 2, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("ECL-02", "斜撑节点板", "斜撑双面高强螺栓连接承载力验算", "GB 50017 11.4.2",
                "N ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN", nDemand, nBoltCap),
                nDemand, nBoltCap, "kN", "双面连接节点板"));

            int stfCount = Math.Max(2, (int)Math.Ceiling(linkE / stfSpacing)) * 2;
            result.PlateParts.Add(CreateRectPlatePart("PL-LSTF", "耗能梁段双侧加劲肋", input.PlateSteelGrade, 10.0, (bmB - bmTw) * 0.5, bmH - 2.0 * bmTf, stfCount, new List<BoltHole2D>()));
            var gpHoles = BuildGridHoles(360.0, 420.0, rows, cols, input.BoltPitchMm, input.BoltGaugeMm, bolt.HoleDiameterMm, "G");
            result.PlateParts.Add(CreateRectPlatePart("PL-GUS", "偏心支撑斜撑节点板", input.PlateSteelGrade, tp, 360.0, 420.0, 1, gpHoles));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, tp + 16.0, gpHoles.Count));
        }

        // 44: 钢支座节点 (SteelBearingPlateSupport)
        private static void CalculateSteelBearingPlateSupport(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(20.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 35.0);
            double bp = Math.Max(300.0, input.PlateWidthMm > 0 ? input.PlateWidthMm : 520.0);
            double lp = Math.Max(300.0, input.PlateHeightMm > 0 ? input.PlateHeightMm : 520.0);
            double fc = SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade);
            BoltCatalogItem anchor = BoltCatalogService.GetByDiameter(Math.Max(20, input.AnchorBoltDiameterMm), true);
            int ancCount = Math.Max(4, input.AnchorBoltCount);

            double nDemand = gamma0 * Math.Abs(input.AxialKn);
            double sigmaC = (nDemand * 1000.0) / (bp * lp);
            double fcCap = 1.25 * fc / gammaRE;
            result.Steps.Add(CreateStep("BRG-01", "支座承压", "支座底板下混凝土垫石局部承压验算", "GB 50017 12.6 / JTG D64",
                "σc = N/(B·L) ≤ 1.25·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "σc={0:F2}MPa ≤ {1:F2}MPa ({2})", sigmaC, fcCap, input.BearingKind),
                sigmaC, fcCap, "MPa", "上下支座板与球冠/盆式承压芯体均匀传力"));

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double vCap = ancCount * anchor.EffectiveAreaMm2 * 140.0 / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("BRG-02", "抗剪限位", "支座锚栓抗剪与限位承载力验算", "GB 50017 12.6",
                "V ≤ n·Av·fv,a / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN", vDemand, vCap),
                vDemand, vCap, "kN", "支座锚栓防滑移限位"));

            var holes = BuildGridHoles(bp, lp, 2, Math.Max(2, ancCount / 2), lp - 110.0, bp - 110.0, anchor.HoleDiameterMm + 4.0, "A");
            result.PlateParts.Add(CreateRectPlatePart("PL-BRG-TOP", "钢支座上支座板", input.PlateSteelGrade, tp, bp * 0.9, lp * 0.9, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-BRG-BOT", "钢支座下支座底板", input.PlateSteelGrade, tp, bp, lp, 1, holes));
            result.BoltBillItems.Add(CreateAnchorBillItem(anchor, input.AnchorBoltGrade, Math.Max(450.0, input.AnchorEmbedDepthMm), holes.Count));
        }

        // 45: 檩托板与墙梁托板节点 (PurlinGirtBracketPlate)
        private static void CalculatePurlinGirtBracketPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double tp = Math.Max(6.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 8.0);
            double pw = Math.Max(90.0, input.PlateWidthMm > 0 ? input.PlateWidthMm : 140.0);
            double ph = Math.Max(120.0, input.PlateHeightMm > 0 ? input.PlateHeightMm : 180.0);
            int rows = Math.Max(2, input.BoltRows);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(12, Math.Min(16, input.BoltDiameterMm)), false);

            double vDemand = gamma0 * Math.Abs(input.ShearKn);
            double nvCap = rows * ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 1, gammaRE).ShearCapacityKn;
            result.Steps.Add(CreateStep("PBR-01", "檩托螺栓", "檩托板普通螺栓抗剪验算", "23G518-1 / GB 51022",
                "V ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN ({2}-M{3})", vDemand, nvCap, rows, bolt.DiameterMm),
                vDemand, nvCap, "kN", input.PurlinBracketWithStiffener ? "带竖向加劲肋檩托板" : "平板型檩托板"));

            var holes = BuildGridHoles(pw, ph, rows, 1, input.BoltPitchMm, 0.0, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-PBR", "檩托板/墙梁托板", input.PlateSteelGrade, tp, pw, ph, 1, holes));
            if (input.PurlinBracketWithStiffener)
                result.PlateParts.Add(CreateRectPlatePart("PL-PBR-STF", "檩托加劲肋", input.PlateSteelGrade, tp, pw * 0.6, ph, 1, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, BoltGrade.Grade4_8, tp + 4.0, rows));
        }

        // 46: 铸钢多肢汇交节点 (CastSteelMultiLegJoint)
        private static void CalculateCastSteelMultiLegJoint(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile main = EnsureSection(input.MainSection, 426, 426, 16, 16);
            SectionProfile sec = EnsureSection(input.SecondarySection, 273, 273, 12, 12);
            int legCount = input.CastLegCount;
            double transR = input.CastTransitionRadiusMm;
            double castT = input.CastWallThicknessMm;
            double neckLen = input.CastBevelNeckLengthMm > 0 ? input.CastBevelNeckLengthMm : 160.0;
            double hubDia = Math.Max(main.H * 1.25, sec.H * 1.5);

            // 构造边界校核：汇交肢数 2~8、过渡倒角半径 R ≥ 30mm、铸钢壁厚 t ≥ 12mm
            bool legsOk = legCount >= 2 && legCount <= 8;
            bool rOk = transR >= 30.0 && transR <= 300.0;
            bool tOk = castT >= 12.0 && castT <= 80.0;
            bool boundOk = legsOk && rOk && tOk;
            var boundStep = new CalculationStep
            {
                StepId = "CSH-00",
                Category = "构造边界",
                Name = "铸钢多肢汇交构造边界校核（肢数/过渡半径/壁厚）",
                ClauseReference = "JGJ 7-2010 / 钢结构连接节点设计手册（第四版）",
                Formula = "2 ≤ n ≤ 8, R ≥ 30 mm, t_cast ≥ 12 mm",
                Substitution = string.Format(CultureInfo.InvariantCulture, "n={0} 肢, R={1:F1}mm, t={2:F1}mm", legCount, transR, castT),
                DemandValue = legsOk ? (rOk ? castT : transR) : legCount,
                CapacityValue = legsOk ? (rOk ? 12.0 : 30.0) : 8.0,
                Unit = legsOk ? "mm" : "肢",
                UtilizationRatio = boundOk ? Math.Min(0.95, legCount / 8.0) : 1.25,
                Status = boundOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Remark = boundOk ? "汇交肢数、过渡倒角半径与铸钢壁厚均满足规范构造要求" : "超出铸钢多肢汇交节点构造边界（肢数应为 2~8、R≥30mm、t≥12mm）"
            };
            result.Steps.Add(boundStep);

            double fCast = 235.0; // G20Mn5QT 铸钢设计强度近似值 (MPa)
            double nDemand = gamma0 * Math.Max(80.0, Math.Abs(input.AxialKn));
            double effT = Math.Max(10.0, castT);
            double neckAreaMm2 = Math.PI * Math.Max(100.0, sec.H - effT) * effT;
            double nCap = neckAreaMm2 * fCast / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("CSH-01", "坡口段强度", "铸钢等壁厚焊接坡口段轴向承载力验算", "JGJ 7-2010 / GB 50017",
                "N ≤ A_neck · f_cast / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (Φ{2:F0}×{3:F1}, L={4:F0}mm)", nDemand, nCap, sec.H, effT, neckLen),
                nDemand, nCap, "kN", "铸钢肢端等壁厚坡口全熔透对接焊缝传力"));

            double mDemand = gamma0 * Math.Abs(input.MomentKnM);
            double wHub = Math.PI * (Math.Pow(hubDia, 4) - Math.Pow(Math.Max(40.0, hubDia - 2.0 * effT), 4)) / (32.0 * hubDia);
            double mCap = wHub * fCast / 1e6 / gammaRE;
            result.Steps.Add(CreateStep("CSH-02", "汇交本体抗弯", "铸钢多肢汇交核心区抗弯承载力验算", "钢结构连接节点设计手册（第四版）",
                "M ≤ W_hub · f_cast / γRE",
                string.Format(CultureInfo.InvariantCulture, "M={0:F1}kN·m ≤ {1:F1}kN·m (D_hub={2:F0}mm)", mDemand, mCap, hubDia),
                mDemand, mCap, "kN·m", "铸钢渐变汇交本体抗应力集中验算"));

            int safeLegs = Math.Max(2, Math.Min(8, legCount));
            result.PlateParts.Add(CreateRectPlatePart("CS-HUB-BODY", "铸钢多肢汇交核心本体", input.PlateSteelGrade, effT, hubDia, hubDia * 1.35, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("CS-NECK-RING", "铸钢等壁厚坡口对接环段", input.PlateSteelGrade, effT, sec.H, neckLen, safeLegs, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("CS-STF-RING", "铸钢过渡环向加劲环板", input.PlateSteelGrade, Math.Max(14.0, effT * 0.7), hubDia * 1.15, Math.Max(60.0, transR), 2, new List<BoltHole2D>()));
        }

        // 47: 粘滞阻尼器双耳板销轴连接节点 (ViscousDamperDoubleEarPlate)
        private static void CalculateViscousDamperDoubleEarPlate(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double pinD = Math.Max(20.0, input.DamperPinDiameterMm);
            double holeD0 = Math.Max(20.5, input.DamperPinHoleDiameterMm);
            double earT = Math.Max(10.0, input.DamperEarThicknessMm);
            double endA = input.DamperEarEndDistMm;
            double edgeC = input.DamperEarEdgeDistMm;
            double reinfT = Math.Max(0.0, input.DamperHoleReinforceThicknessMm);
            double clearance = holeD0 - pinD;

            // 构造边界校核：a ≥ 1.35*d0, c ≥ 1.0*d0, 销轴与耳板间隙 0.5~1.0 mm
            double minA = 1.35 * holeD0;
            double minC = 1.0 * holeD0;
            bool aOk = endA >= minA - 1e-6;
            bool cOk = edgeC >= minC - 1e-6;
            bool clrOk = clearance >= 0.5 - 1e-6 && clearance <= 1.0 + 1e-6;
            bool boundOk = aOk && cOk && clrOk;
            var boundStep = new CalculationStep
            {
                StepId = "VDE-00",
                Category = "构造边界",
                Name = "双耳板销孔端距 a、边距 c 及销轴间隙构造校核",
                ClauseReference = "GB 50017-2017 第 12.5 节 / JGJ 297-2013",
                Formula = "a ≥ 1.35·d0, c ≥ 1.0·d0, 0.5 mm ≤ (d0 - d) ≤ 1.0 mm",
                Substitution = string.Format(CultureInfo.InvariantCulture, "a={0:F1}mm(≥{1:F1}), c={2:F1}mm(≥{3:F1}), Δ={4:F2}mm", endA, minA, edgeC, minC, clearance),
                DemandValue = !aOk ? minA : (!cOk ? minC : clearance),
                CapacityValue = !aOk ? endA : (!cOk ? edgeC : 1.0),
                Unit = "mm",
                UtilizationRatio = boundOk ? Math.Max(minA / Math.Max(1.0, endA), minC / Math.Max(1.0, edgeC)) : 1.30,
                Status = boundOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Remark = boundOk ? "耳板端距、边距与销轴配合间隙均满足消能器销轴连接构造要求" : "耳板端距/边距不足或销轴配合间隙超出 0.5~1.0mm 限值"
            };
            result.Steps.Add(boundStep);

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, earT);
            double nDemand = gamma0 * Math.Max(100.0, Math.Abs(input.AxialKn));
            double pinArea = Math.PI * pinD * pinD / 4.0;
            double pinFv = 260.0; // 40Cr 销轴抗剪强度设计值近似 (MPa)
            double vCapPin = 2.0 * pinArea * pinFv / 1000.0 / gammaRE; // 双剪面
            result.Steps.Add(CreateStep("VDE-01", "销轴双剪", "阻尼器销轴双剪面抗剪承载力验算", "GB 50017-2017 第 12.5.1 条",
                "N ≤ 2·(πd²/4)·fv,pin / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (d={2:F0}mm)", nDemand, vCapPin, pinD),
                nDemand, vCapPin, "kN", "上下双耳板形成对称双剪面传力"));

            double totalBearT = 2.0 * (earT + reinfT);
            double bearCap = pinD * totalBearT * plateSteel.Fce / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("VDE-02", "孔壁承压", "双耳板含孔周补强环板销孔壁承压验算", "GB 50017-2017 第 12.5.2 条",
                "N ≤ d·Σt·fc / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (Σt={2:F1}mm)", nDemand, bearCap, totalBearT),
                nDemand, bearCap, "kN", "含孔周双面贴焊补强环板协同承压"));

            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(20, input.BoltDiameterMm), false);
            int boltRows = Math.Max(2, input.BoltRows);
            int boltCols = Math.Max(2, input.BoltColumns);
            int totalBolts = boltRows * boltCols;
            double earW = Math.Max(2.0 * edgeC + holeD0, 220.0);
            double earL = Math.Max(endA + holeD0 * 0.5 + 160.0, 320.0);
            var baseHoles = BuildGridHoles(earW + 120.0, earW + 120.0, boltRows, boltCols, input.BoltPitchMm, input.BoltGaugeMm, bolt.HoleDiameterMm, "B");

            result.PlateParts.Add(CreateRectPlatePart("PL-DAMPER-EAR", "粘滞阻尼器双耳板", input.PlateSteelGrade, earT, earW, earL, 2, new List<BoltHole2D>()));
            if (reinfT > 0)
                result.PlateParts.Add(CreateRectPlatePart("PL-DAMPER-RING", "耳板孔周补强环板", input.PlateSteelGrade, reinfT, holeD0 + 80.0, holeD0 + 80.0, 2, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-DAMPER-BASE", "阻尼器支座端板与加劲肋", input.PlateSteelGrade, Math.Max(22.0, earT), earW + 120.0, earW + 120.0, 1, baseHoles));
            result.PlateParts.Add(CreateRectPlatePart("PL-DAMPER-FORK", "阻尼器端部叉耳与销轴挡板", input.PlateSteelGrade, Math.Max(20.0, earT * 0.85), earW * 0.85, earL * 0.8, 2, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, earT + 20.0, totalBolts));
        }

        // 48: 圆管空间 KK 型多平面相贯焊接节点 (TubularKKJointWelded)
        private static void CalculateTubularKKJointWelded(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            SectionProfile chord = EnsureSection(input.MainSection, 356, 356, 14, 14);
            SectionProfile brace = EnsureSection(input.SecondarySection, 168, 168, 8, 8);
            double theta = input.IntersectionAngleDeg;
            double phi = input.KkOutOfPlaneAngleDeg;
            double g1 = input.KkLongitudinalGapMm;
            double g2 = input.KkTransverseGapMm;

            // 构造边界校核：两平面支管横向净距 g2 ≥ 20mm，面内夹角 θ ≥ 30°，面间夹角 30° ≤ φ ≤ 120°
            bool g2Ok = g2 >= 20.0 - 1e-6;
            bool thetaOk = theta >= 30.0 - 1e-6 && theta <= 90.0 + 1e-6;
            bool phiOk = phi >= 30.0 - 1e-6 && phi <= 120.0 + 1e-6;
            bool boundOk = g2Ok && thetaOk && phiOk;
            var boundStep = new CalculationStep
            {
                StepId = "TKK-00",
                Category = "构造边界",
                Name = "空间 KK 型节点横向净距 g2 与双平面夹角构造校核",
                ClauseReference = "GB 50017-2017 第 13.2 节",
                Formula = "g2 ≥ 20 mm, 30° ≤ θ ≤ 90°, 30° ≤ φ ≤ 120°",
                Substitution = string.Format(CultureInfo.InvariantCulture, "g2={0:F1}mm, g1={1:F1}mm, θ={2:F1}°, φ={3:F1}°", g2, g1, theta, phi),
                DemandValue = !g2Ok ? 20.0 : theta,
                CapacityValue = !g2Ok ? g2 : 90.0,
                Unit = !g2Ok ? "mm" : "°",
                UtilizationRatio = boundOk ? Math.Min(0.92, 20.0 / Math.Max(1.0, g2)) : 1.35,
                Status = boundOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Remark = boundOk ? "两平面支管横向净距与空间相贯夹角满足施焊与规范要求" : "两平面支管横向净距不足 20mm 或相贯夹角超出规范范围"
            };
            result.Steps.Add(boundStep);

            double D = Math.Max(160.0, chord.H);
            double T = Math.Max(8.0, chord.Tw);
            double d = Math.Max(60.0, brace.H);
            double t = Math.Max(5.0, brace.Tw);
            SteelStrengthValues chordSteel = SteelMaterialTable.GetSteelStrength(input.MainSteelGrade, T);
            double beta = Math.Min(0.95, d / D);
            double sinTh = Math.Sin(Math.Max(30.0, Math.Min(90.0, theta)) * Math.PI / 180.0);
            double muKK = 0.90; // 多平面 KK 节点空间修正系数（GB 50017 第 13.2 节）
            double nDemand = gamma0 * Math.Max(80.0, Math.Abs(input.AxialKn));
            double nCap = muKK * (11.51 / sinTh) * Math.Sqrt(D / (2.0 * T)) * (1.0 + 0.01 * D / T) * T * T * chordSteel.F * beta / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("TKK-01", "空间相贯承载", "KK 型多平面圆管节点主管管壁局部承压验算", "GB 50017-2017 第 13.2.2 条",
                "N ≤ μ_KK · N_K / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (β={2:F2}, μ_KK=0.90)", nDemand, nCap, beta),
                nDemand, nCap, "kN", "考虑双平面 4 支管空间效应折减系数"));

            double weldLen = Math.PI * d * (1.0 + 1.0 / sinTh) * 0.5;
            double hf = Math.Max(6.0, 1.1 * t);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double weldCap = 0.7 * hf * weldLen * ffw / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("TKK-02", "马鞍口焊缝", "空间相贯马鞍形全周焊缝强度验算", "GB 50017-2017 第 13.1 节",
                "N ≤ 0.7·hf·lw·ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (lw={2:F0}mm)", nDemand, weldCap, weldLen),
                nDemand, weldCap, "kN", "4 根空间支管端部全周马鞍口相贯坡口焊"));

            result.PlateParts.Add(CreateRectPlatePart("PL-KK-RING", "主管环向加劲环板", input.MainSteelGrade, Math.Max(12.0, T), D + 100.0, D + 100.0, 2, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-KK-COLLAR", "支管相贯马鞍口补强套环", input.SecondarySteelGrade, Math.Max(8.0, t), d + 30.0, 80.0, 4, new List<BoltHole2D>()));
        }

        // 49: 钢桥正交异性桥面板 U 肋过横隔板切口节点 (OrthotropicDeckURibDiaphragmCutout)
        private static void CalculateOrthotropicDeckURibDiaphragmCutout(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double deckT = input.DeckPlateThicknessMm;
            double uH = Math.Max(150.0, input.URibHeightMm);
            double uTopW = Math.Max(180.0, input.URibTopWidthMm);
            double uBotW = Math.Max(100.0, input.URibBottomWidthMm);
            double uT = input.URibWallThicknessMm;
            double cutR = input.URibCutoutRadiusMm;
            double diaT = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 14.0);

            // 构造边界校核：切口弧形半径 R = 25~35mm，顶板厚 ≥ 12mm，U 肋壁厚 ≥ 6mm
            bool rOk = cutR >= 25.0 - 1e-6 && cutR <= 35.0 + 1e-6;
            bool deckOk = deckT >= 12.0 - 1e-6;
            bool uTOk = uT >= 6.0 - 1e-6;
            bool boundOk = rOk && deckOk && uTOk;
            var boundStep = new CalculationStep
            {
                StepId = "URC-00",
                Category = "构造边界",
                Name = "横隔板弧形切口半径 R 及顶板/U肋板厚构造校核",
                ClauseReference = "JTG D64-2015 第 7.2 节 / TB 10091-2017",
                Formula = "25 mm ≤ R ≤ 35 mm, t_deck ≥ 12 mm, t_u ≥ 6 mm",
                Substitution = string.Format(CultureInfo.InvariantCulture, "R={0:F1}mm ({1}), t_deck={2:F1}mm, t_u={3:F1}mm", cutR, input.URibCutoutKind, deckT, uT),
                DemandValue = !rOk ? cutR : (!deckOk ? deckT : uT),
                CapacityValue = !rOk ? 35.0 : (!deckOk ? 12.0 : 6.0),
                Unit = "mm",
                UtilizationRatio = boundOk ? Math.Min(0.90, cutR / 35.0) : 1.40,
                Status = boundOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Remark = boundOk ? "弧形切口半径与顶板/U肋板厚满足正交异性桥面板抗疲劳构造要求" : "横隔板切口弧形半径超出 25~35mm 范围或顶板/U肋过薄"
            };
            result.Steps.Add(boundStep);

            double vDemand = gamma0 * Math.Max(60.0, Math.Abs(input.ShearKn));
            double legH = Math.Max(120.0, uH - cutR * 2.0);
            double ffw = SteelMaterialTable.GetFilletWeldStrengthMpa(input.WeldElectrode);
            double weldCap = 2.0 * 0.7 * Math.Max(6.0, uT) * legH * ffw / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("URC-01", "肋板角焊缝", "U 肋腹板与横隔板双侧角焊缝抗剪验算", "JTG D64-2015 第 7.2 节",
                "V ≤ 2·0.7·hf·lw·ffw / γRE",
                string.Format(CultureInfo.InvariantCulture, "V={0:F1}kN ≤ {1:F1}kN (lw={2:F0}mm)", vDemand, weldCap, legH),
                vDemand, weldCap, "kN", "U肋腹板穿过横隔板处双面围焊传力"));

            double sigmaFatigue = vDemand * 1000.0 / Math.Max(1000.0, diaT * (uH * 1.6 - 2.0 * cutR));
            double allowFatigue = 70.0; // JTG D64 切口细节疲劳容许应力幅参考 (MPa)
            result.Steps.Add(CreateStep("URC-02", "切口疲劳", "横隔板弧形切口边缘名义疲劳应力幅验算", "JTG D64-2015 第 7.3 节 / TB 10091",
                "Δσ ≤ [Δσ]_fat",
                string.Format(CultureInfo.InvariantCulture, "Δσ={0:F2}MPa ≤ {1:F1}MPa ({2}切口)", sigmaFatigue, allowFatigue, input.URibCutoutKind),
                sigmaFatigue, allowFatigue, "MPa", "苹果形/钥匙孔形弧形切口缓和面外变形应力集中"));

            double diaW = Math.Max(uTopW + 300.0, 600.0);
            double diaH = Math.Max(uH + 260.0, 540.0);
            result.PlateParts.Add(CreateRectPlatePart("PL-DECK-TOP", "正交异性钢桥面顶板", input.MainSteelGrade, Math.Max(12.0, deckT), diaW, 800.0, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-URIB-SHELL", "闭口梯形U肋展开板", input.SecondarySteelGrade, Math.Max(6.0, uT), uBotW + 2.0 * uH, 800.0, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-DIAPH-CUT", "带弧形切口钢桥横隔板", input.PlateSteelGrade, diaT, diaW, diaH, 1, new List<BoltHole2D>()));
            result.PlateParts.Add(CreateRectPlatePart("PL-DIAPH-STF", "横隔板竖向加劲肋", input.PlateSteelGrade, Math.Max(10.0, diaT * 0.8), 110.0, diaH - 40.0, 2, new List<BoltHole2D>()));
        }

        // 50: X 形交叉支撑中心过板节点 (XBraceCrossingGussetNode)
        private static void CalculateXBraceCrossingGussetNode(ConnectionDesignInput input, ConnectionCalculationResult result, double gamma0, double gammaRE)
        {
            double clearance = input.XBraceCrossingClearanceMm;
            double angleDeg = input.XBraceCrossingAngleDeg;
            double tp = Math.Max(10.0, input.PlateThicknessMm > 0 ? input.PlateThicknessMm : 14.0);
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(16, input.BoltDiameterMm), false);
            int rows = Math.Max(2, input.BoltRows);
            int cols = Math.Max(2, input.BoltColumns);
            int boltsPerSide = rows * cols;

            // 构造边界校核：上下过板净距 ≥ 10mm，交叉倾角 30°~65°，螺栓间距 ≥ 3d0
            bool clrOk = clearance >= 10.0 - 1e-6 && clearance <= 60.0 + 1e-6;
            bool angOk = angleDeg >= 30.0 - 1e-6 && angleDeg <= 65.0 + 1e-6;
            bool pitchOk = input.BoltPitchMm >= 3.0 * bolt.HoleDiameterMm - 1e-6;
            bool boundOk = clrOk && angOk && pitchOk;
            var boundStep = new CalculationStep
            {
                StepId = "XBC-00",
                Category = "构造边界",
                Name = "X形交叉支撑过板净距与螺栓布置构造校核",
                ClauseReference = "GB 50017-2017 表 11.5.2 / 16G519",
                Formula = "10 mm ≤ c_clear ≤ 60 mm, 30° ≤ α ≤ 65°, p ≥ 3.0·d0",
                Substitution = string.Format(CultureInfo.InvariantCulture, "c_clear={0:F1}mm, α={1:F1}°, p={2:F1}mm (3d0={3:F1}mm)", clearance, angleDeg, input.BoltPitchMm, 3.0 * bolt.HoleDiameterMm),
                DemandValue = !clrOk ? 10.0 : input.BoltPitchMm,
                CapacityValue = !clrOk ? clearance : 3.0 * bolt.HoleDiameterMm,
                Unit = "mm",
                UtilizationRatio = boundOk ? Math.Min(0.90, (3.0 * bolt.HoleDiameterMm) / Math.Max(1.0, input.BoltPitchMm)) : 1.35,
                Status = boundOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Remark = boundOk ? "上下错层过板净距与中心高强螺栓间距满足 16G519 构造要求" : "上下过板净距不足 10mm 或斜撑夹角/螺栓间距超出规范限值"
            };
            result.Steps.Add(boundStep);

            double nDemand = gamma0 * Math.Max(80.0, Math.Abs(input.AxialKn));
            double singleCap = ComputeSingleBoltCapacity(input, bolt, input.PlateSteelGrade, tp, 2, gammaRE).ShearCapacityKn; // 上下双过板双剪
            double totalCap = boltsPerSide * singleCap;
            result.Steps.Add(CreateStep("XBC-01", "中心螺栓抗剪", "断开斜撑中心高强螺栓群双剪承载力验算", "GB 50017-2017 第 11.4 节",
                "N ≤ n·Nv,b / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN ({2}-M{3} 双剪)", nDemand, totalCap, boltsPerSide, bolt.DiameterMm),
                nDemand, totalCap, "kN", "上下错层中心过板形成对称双剪连接"));

            SteelStrengthValues plateSteel = SteelMaterialTable.GetSteelStrength(input.PlateSteelGrade, tp);
            double plateW = Math.Max(260.0, input.PlateWidthMm > 0 ? input.PlateWidthMm : 360.0);
            double plateH = Math.Max(260.0, input.PlateHeightMm > 0 ? input.PlateHeightMm : 360.0);
            double netW = Math.Max(80.0, plateW - cols * bolt.HoleDiameterMm);
            double netCap = 2.0 * netW * tp * plateSteel.F / 1000.0 / gammaRE;
            result.Steps.Add(CreateStep("XBC-02", "过板净截面", "上下双过板净截面抗拉承载力验算", "GB 50017-2017 第 11.5 节",
                "N ≤ 2·A_net·f / γRE",
                string.Format(CultureInfo.InvariantCulture, "N={0:F1}kN ≤ {1:F1}kN (2×{2:F0}×{3:F0}×{4:F0})", nDemand, netCap, plateW, plateH, tp),
                nDemand, netCap, "kN", "断开斜撑通过上下两块过板连续传力"));

            var holes = BuildGridHoles(plateW, plateH, rows, cols, input.BoltPitchMm, input.BoltGaugeMm, bolt.HoleDiameterMm, "B");
            result.PlateParts.Add(CreateRectPlatePart("PL-XBC-TOP", "X支撑中心上过板", input.PlateSteelGrade, tp, plateW, plateH, 1, holes));
            result.PlateParts.Add(CreateRectPlatePart("PL-XBC-BOT", "X支撑中心下过板", input.PlateSteelGrade, tp, plateW, plateH, 1, holes));
            result.PlateParts.Add(CreateRectPlatePart("PL-XBC-FILL", "交叉中心填板与加劲板", input.PlateSteelGrade, Math.Max(8.0, clearance * 0.5), plateW * 0.45, plateH * 0.45, 2, new List<BoltHole2D>()));
            result.BoltBillItems.Add(CreateStructuralBoltBillItem(bolt, input.BoltGrade, 2.0 * tp + Math.Max(10.0, clearance), boltsPerSide * 2));
        }

        private static string GetConnectionTypeDisplayName(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnDoubleAngleShear: return "梁-柱双角钢高强螺栓铰接";
                case ConnectionType.ColumnSpliceBolted: return "钢柱现场高强螺栓拼接";
                case ConnectionType.PortalFrameRidgeEndPlate: return "门式刚架屋脊双坡外伸端板拼接";
                case ConnectionType.CantileverCorbelBracket: return "钢柱悬臂牛腿深化节点";
                case ConnectionType.TubularKTJointWelded: return "圆管/方管直接相贯焊接 K/T/Y 管节点";
                case ConnectionType.ColumnBaseEmbedded: return "埋入式/插入式钢柱脚";
                case ConnectionType.BeamColumnFlushEndPlate: return "梁柱平齐端板节点";
                case ConnectionType.BeamColumnFlangePlateMoment: return "梁柱翼缘盖板刚接";
                case ConnectionType.BeamColumnRbsDogbone: return "梁柱狗骨式削弱节点";
                case ConnectionType.ColumnBasePinned: return "铰接平板柱脚";
                case ConnectionType.ColumnBaseEncased: return "外包式钢柱脚";
                case ConnectionType.ColumnBaseSocket: return "杯口式钢柱脚";
                case ConnectionType.ColumnBaseShearKey: return "锚栓+抗剪键柱脚";
                case ConnectionType.BeamSpliceEndPlate: return "钢梁端板拼接节点";
                case ConnectionType.BeamCantileverSplice: return "悬挑梁刚接节点";
                case ConnectionType.BracePinConnection: return "支撑销轴连接节点";
                case ConnectionType.BraceBrbConnection: return "BRB屈曲约束支撑节点";
                case ConnectionType.PurlinCzLapConnection: return "C/Z型檩条搭接节点";
                case ConnectionType.PurlinKneeBraceConnection: return "檩条/墙梁隅撑节点";
                case ConnectionType.CraneBrakePlateConnection: return "吊车梁制动板节点";
                case ConnectionType.CraneRailClampStop: return "吊车轨道压板与车挡节点";
                case ConnectionType.TubularYXJointWelded: return "管桁架Y/X相贯节点";
                case ConnectionType.SpaceGridSphereNode: return "网架螺栓球/焊接空心球节点";
                case ConnectionType.PipeFlangeBolted: return "圆管法兰螺栓节点";
                case ConnectionType.WebStiffenerRibDetail: return "腹板加劲肋深化节点";
                case ConnectionType.EmbeddedAnchorPlate: return "预埋件/化学及后扩底锚栓节点";
                case ConnectionType.BoxColumnThroughDiaphragm: return "箱形柱隔板贯通式梁柱刚接节点";
                case ConnectionType.BoxColumnInternalDiaphragmESW: return "箱形柱内隔板(电渣焊)梁柱刚接节点";
                case ConnectionType.BeamColumnWeakAxisMoment: return "H形柱弱轴梁柱刚接节点";
                case ConnectionType.BeamColumnHaunchedMoment: return "梁端加腋加强型刚接节点";
                case ConnectionType.BeamWebOpeningReinforced: return "梁腹板开洞补强节点";
                case ConnectionType.CfstColumnRingPlate: return "钢管混凝土柱加强环板与穿心牛腿节点";
                case ConnectionType.ColumnSectionTransitionSplice: return "柱截面转换拼接节点";
                case ConnectionType.RhsDirectWeldedJoint: return "矩形/方钢管直接相贯焊接节点";
                case ConnectionType.SpaceGridWeldedHollowSphere: return "焊接空心球网架节点";
                case ConnectionType.SpaceGridBoltedSphere: return "螺栓球网架节点";
                case ConnectionType.BeamToBeamCopeSupport: return "主次梁切角与高差支托节点";
                case ConnectionType.EccentricBraceLinkStiffener: return "偏心支撑耗能梁段加劲肋与斜撑节点";
                case ConnectionType.SteelBearingPlateSupport: return "钢支座节点";
                case ConnectionType.PurlinGirtBracketPlate: return "檩托板与墙梁托板节点";
                case ConnectionType.CastSteelMultiLegJoint: return "铸钢多肢汇交节点";
                case ConnectionType.ViscousDamperDoubleEarPlate: return "粘滞阻尼器双耳板销轴连接节点";
                case ConnectionType.TubularKKJointWelded: return "圆管空间KK型多平面相贯焊接节点";
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout: return "钢桥正交异性桥面板U肋过横隔板切口节点";
                case ConnectionType.XBraceCrossingGussetNode: return "X形交叉支撑中心过板节点";
                default: return type.ToString();
            }
        }
    }
}
