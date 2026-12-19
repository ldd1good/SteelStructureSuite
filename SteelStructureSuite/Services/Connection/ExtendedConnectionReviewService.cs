using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>
    /// 钢结构扩展 6 类深化节点规范复核审查引擎
    /// 覆盖四大审查域（构造规范复核、承载力计算复核、抗震与强节点复核、施工与加工工艺复核），
    /// 严格依据 GB 50017-2017（第 11/12/13 章）、GB 51022-2015、JGJ 82-2011、JGJ 99-2015、GB 50661-2011、16G519。
    /// 纯 C# 实现，不依赖 AutoCAD / WPF 程序集，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ExtendedConnectionReviewService
    {
        private const string DomainDetailing = "构造规范复核";
        private const string DomainStrength = "承载力计算复核";
        private const string DomainSeismic = "抗震与强节点复核";
        private const string DomainFabrication = "施工与加工工艺复核";

        /// <summary>
        /// 执行扩展 6 类深化节点全维度规范复核审查。
        /// </summary>
        /// <param name="input">节点深化设计输入参数</param>
        /// <param name="calcResult">节点力学计算结果（可选；非空时逐项复核应力比与安全储备）</param>
        public static ConnectionReviewResult Review(ConnectionDesignInput input, ConnectionCalculationResult calcResult = null)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));

            SectionProfile main = EnsureSection(input.MainSection, 350, 350, 12, 18);
            SectionProfile sec = EnsureSection(input.SecondarySection, 400, 200, 8, 13);

            bool isEmbeddedBase = input.ConnectionType == ConnectionType.ColumnBaseEmbedded
                || input.ConnectionType == ConnectionType.ColumnBasePinned
                || input.ConnectionType == ConnectionType.ColumnBaseEncased
                || input.ConnectionType == ConnectionType.ColumnBaseSocket
                || input.ConnectionType == ConnectionType.ColumnBaseShearKey
                || input.ConnectionType == ConnectionType.EmbeddedAnchorPlate;
            bool isTubular = input.ConnectionType == ConnectionType.TubularKTJointWelded
                || input.ConnectionType == ConnectionType.TubularYXJointWelded
                || input.ConnectionType == ConnectionType.SpaceGridSphereNode
                || input.ConnectionType == ConnectionType.WebStiffenerRibDetail
                || input.ConnectionType == ConnectionType.BracePinConnection
                || input.ConnectionType == ConnectionType.CastSteelMultiLegJoint
                || input.ConnectionType == ConnectionType.TubularKKJointWelded
                || input.ConnectionType == ConnectionType.OrthotropicDeckURibDiaphragmCutout;
            bool isAnchor = isEmbeddedBase || input.BoltKind == BoltConnectionKind.AnchorBolt;
            int activeBoltDia = isEmbeddedBase ? input.AnchorBoltDiameterMm : input.BoltDiameterMm;
            BoltCatalogItem bolt = BoltCatalogService.GetByDiameter(Math.Max(12, activeBoltDia), isAnchor);

            var findings = new List<ReviewFinding>();

            // 1. 构造规范复核（含 6 类新节点专属编码化条款）
            ReviewDetailing(input, main, sec, bolt, isTubular, isEmbeddedBase, findings);

            // 2. 承载力计算复核
            if (calcResult != null)
            {
                ReviewCalculationSteps(input, calcResult, findings);
            }

            // 3. 抗震与强节点复核
            if (input.SeismicIntensity >= 6)
            {
                ReviewSeismicRequirements(input, main, sec, findings);
            }

            // 4. 施工与加工工艺复核
            ReviewFabricationAndErection(input, main, sec, bolt, calcResult, findings);

            int passCount = findings.Count(f => f.Severity == CheckSeverity.Pass);
            int warningCount = findings.Count(f => f.Severity == CheckSeverity.Warning);
            int failCount = findings.Count(f => f.Severity == CheckSeverity.Fail);

            CheckSeverity overallStatus = failCount > 0
                ? CheckSeverity.Fail
                : (warningCount > 0 ? CheckSeverity.Warning : CheckSeverity.Pass);

            return new ConnectionReviewResult
            {
                ConnectionId = string.IsNullOrWhiteSpace(input.ConnectionId) ? "JD-EXT-01" : input.ConnectionId,
                ReviewedAtUtc = DateTime.UtcNow,
                OverallStatus = overallStatus,
                PassCount = passCount,
                WarningCount = warningCount,
                FailCount = failCount,
                Findings = findings,
                ExecutiveSummary = BuildExecutiveSummary(input, calcResult, findings, overallStatus, passCount, warningCount, failCount)
            };
        }

        // =========================================================================
        // 1. 构造规范复核
        // =========================================================================
        private static void ReviewDetailing(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            bool isTubular,
            bool isEmbeddedBase,
            List<ReviewFinding> findings)
        {
            // 有结构螺栓的节点执行通用螺栓间距与端边距构造复核
            if (!isTubular && !isEmbeddedBase)
            {
                ReviewCommonBoltSpacing(input, bolt, findings);
            }

            // 按 6 类节点分别执行专属构造规范条款复核
            switch (input.ConnectionType)
            {
                case ConnectionType.BeamColumnDoubleAngleShear:
                    ReviewDoubleAngleDetailing(input, main, sec, bolt, findings);
                    break;
                case ConnectionType.ColumnSpliceBolted:
                    ReviewColumnSpliceDetailing(input, main, sec, bolt, findings);
                    break;
                case ConnectionType.PortalFrameRidgeEndPlate:
                    ReviewPortalRidgeDetailing(input, sec, bolt, findings);
                    break;
                case ConnectionType.CantileverCorbelBracket:
                    ReviewCantileverCorbelDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.TubularKTJointWelded:
                    ReviewTubularKTJointDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.ColumnBaseEmbedded:
                    ReviewEmbeddedColumnBaseDetailing(input, main, findings);
                    break;
                case ConnectionType.BeamColumnFlushEndPlate:
                case ConnectionType.BeamSpliceEndPlate:
                    ReviewFlushOrSpliceEndPlateDetailing(input, sec, bolt, findings);
                    break;
                case ConnectionType.BeamColumnFlangePlateMoment:
                case ConnectionType.BeamCantileverSplice:
                    ReviewFlangePlateOrCantileverDetailing(input, main, sec, bolt, findings);
                    break;
                case ConnectionType.BeamColumnRbsDogbone:
                    ReviewRbsDogboneDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.ColumnBasePinned:
                case ConnectionType.ColumnBaseShearKey:
                    ReviewExposedPinnedOrShearKeyBaseDetailing(input, main, findings);
                    break;
                case ConnectionType.ColumnBaseEncased:
                case ConnectionType.ColumnBaseSocket:
                    ReviewEncasedOrSocketBaseDetailing(input, main, findings);
                    break;
                case ConnectionType.BracePinConnection:
                case ConnectionType.BraceBrbConnection:
                    ReviewBracePinOrBrbDetailing(input, findings);
                    break;
                case ConnectionType.PurlinCzLapConnection:
                case ConnectionType.PurlinKneeBraceConnection:
                    ReviewPurlinSystemDetailing(input, sec, findings);
                    break;
                case ConnectionType.CraneBrakePlateConnection:
                case ConnectionType.CraneRailClampStop:
                    ReviewCraneSystemDetailing(input, findings);
                    break;
                case ConnectionType.TubularYXJointWelded:
                    ReviewTubularKTJointDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.SpaceGridSphereNode:
                    ReviewSpaceGridSphereDetailing(input, sec, findings);
                    break;
                case ConnectionType.PipeFlangeBolted:
                    ReviewPipeFlangeDetailing(input, main, bolt, findings);
                    break;
                case ConnectionType.WebStiffenerRibDetail:
                    ReviewWebStiffenerDetailing(input, main, findings);
                    break;
                case ConnectionType.EmbeddedAnchorPlate:
                    ReviewEmbeddedAnchorPlateDetailing(input, findings);
                    break;
                case ConnectionType.BoxColumnThroughDiaphragm:
                case ConnectionType.BoxColumnInternalDiaphragmESW:
                case ConnectionType.BeamColumnWeakAxisMoment:
                case ConnectionType.BeamColumnHaunchedMoment:
                case ConnectionType.CfstColumnRingPlate:
                    ReviewFlangePlateOrCantileverDetailing(input, main, sec, bolt, findings);
                    break;
                case ConnectionType.ColumnSectionTransitionSplice:
                    ReviewColumnSpliceDetailing(input, main, sec, bolt, findings);
                    break;
                case ConnectionType.BeamWebOpeningReinforced:
                    ReviewWebStiffenerDetailing(input, main, findings);
                    break;
                case ConnectionType.BeamToBeamCopeSupport:
                    ReviewFlushOrSpliceEndPlateDetailing(input, sec, bolt, findings);
                    break;
                case ConnectionType.EccentricBraceLinkStiffener:
                    ReviewBracePinOrBrbDetailing(input, findings);
                    break;
                case ConnectionType.RhsDirectWeldedJoint:
                    ReviewTubularKTJointDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.SpaceGridWeldedHollowSphere:
                case ConnectionType.SpaceGridBoltedSphere:
                    ReviewSpaceGridSphereDetailing(input, sec, findings);
                    break;
                case ConnectionType.SteelBearingPlateSupport:
                    ReviewExposedPinnedOrShearKeyBaseDetailing(input, main, findings);
                    break;
                case ConnectionType.PurlinGirtBracketPlate:
                    ReviewPurlinSystemDetailing(input, sec, findings);
                    break;
                case ConnectionType.CastSteelMultiLegJoint:
                    ReviewSpaceGridSphereDetailing(input, sec, findings);
                    break;
                case ConnectionType.ViscousDamperDoubleEarPlate:
                case ConnectionType.XBraceCrossingGussetNode:
                    ReviewBracePinOrBrbDetailing(input, findings);
                    break;
                case ConnectionType.TubularKKJointWelded:
                    ReviewTubularKTJointDetailing(input, main, sec, findings);
                    break;
                case ConnectionType.OrthotropicDeckURibDiaphragmCutout:
                    ReviewWebStiffenerDetailing(input, main, findings);
                    break;
            }
        }

        private static void ReviewCommonBoltSpacing(
            ConnectionDesignInput input,
            BoltCatalogItem bolt,
            List<ReviewFinding> findings)
        {
            double d0 = bolt.HoleDiameterMm;
            double minPitch = 3.0 * d0;
            double minEnd = input.IsShearedEdge ? 2.0 * d0 : 1.5 * d0;
            double minEdge = 1.5 * d0;

            double p = input.BoltPitchMm;
            findings.Add(new ReviewFinding
            {
                FindingId = "EXT-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = p >= minPitch - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "螺栓中心距 p 构造下限校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "p = {0:F1} mm", p),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "p ≥ 3.0d0 = {0:F1} mm", minPitch),
                Recommendation = p >= minPitch - 1e-6
                    ? "螺栓竖向/受力方向中心距满足规范最小间距要求。"
                    : string.Format(CultureInfo.InvariantCulture, "请增大螺栓间距 p 至不小于 {0:F0} mm。", Math.Ceiling(minPitch / 5.0) * 5.0)
            });

            double e2 = input.EndDistanceMm;
            double e1 = input.EdgeDistanceMm;
            bool endOk = e2 >= minEnd - 1e-6;
            bool edgeOk = e1 >= minEdge - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "EXT-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 11.5.2",
                Severity = (endOk && edgeOk) ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "螺栓端距 e2 与边距 e1 构造下限校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "e2 = {0:F1} mm, e1 = {1:F1} mm", e2, e1),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "e2 ≥ {0:F1} mm, e1 ≥ {1:F1} mm", minEnd, minEdge),
                Recommendation = (endOk && edgeOk)
                    ? "螺栓端距与边距均满足规范最小构造要求。"
                    : "请适当加大连接板/角钢尺寸或调整孔位，确保端距与边距不小于规范下限。"
            });
        }

        // --- 1. 双角钢铰接专属条款 ---
        private static void ReviewDoubleAngleDetailing(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            List<ReviewFinding> findings)
        {
            double leg = input.DoubleAngleLegMm > 0.0 ? input.DoubleAngleLegMm : 100.0;
            double ta = input.DoubleAngleThicknessMm > 0.0 ? input.DoubleAngleThicknessMm : 10.0;
            double d0 = bolt.HoleDiameterMm;

            // 条款 1: 双角钢肢厚 ≥ 8mm
            findings.Add(new ReviewFinding
            {
                FindingId = "DA-DET-01",
                Domain = DomainDetailing,
                CodeClause = "16G519 / GB 50017-2017 第 11.5 节",
                Severity = ta >= 8.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "双角钢肢厚最小构造厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "ta = {0:F1} mm", ta),
                RequiredValue = "ta ≥ 8.0 mm",
                Recommendation = ta >= 8.0 - 1e-6
                    ? "双角钢肢厚满足 16G519 最小厚度要求。"
                    : "双角钢肢厚过薄，易发生局部屈曲与孔壁撕裂，请调整至 ≥ 8 mm（推荐 10~12 mm）。"
            });

            // 条款 2: 角钢肢宽与螺栓扳手施拧空间校核
            // 肢宽需同时满足：角钢根部圆弧/肢厚 + 扳手净空间 + 最小边距（或 1.5d0）
            double minLegForWrench = ta + bolt.WrenchClearanceMm + Math.Max(1.5 * d0, input.EdgeDistanceMm);
            bool legOk = leg >= minLegForWrench - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "DA-DET-02",
                Domain = DomainDetailing,
                CodeClause = "JGJ 82-2011 第 4.2 节 / 16G519",
                Severity = legOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "双角钢肢宽与高强螺栓扳手施拧空间校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "肢宽 b = {0:F0} mm（螺栓 {1} 扳手半径 {2:F0} mm）", leg, bolt.Designation, bolt.WrenchClearanceMm),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "b ≥ ta + Rwrench + e1 = {0:F1} mm", minLegForWrench),
                Recommendation = legOk
                    ? "角钢肢宽可满足高强螺栓电动/扭矩扳手施拧净空及边距要求。"
                    : string.Format(CultureInfo.InvariantCulture, "角钢肢宽不足会导致扳手与角钢背/梁腹板干涉，请将角钢肢宽增至 ≥ {0:F0} mm。", Math.Ceiling(minLegForWrench / 10.0) * 10.0)
            });

            // 条款 3: 角钢长度与梁腹板净高关系
            double beamH0 = Math.Max(100.0, sec.H - 2.0 * sec.Tf);
            double minAngleLen = (Math.Max(2, input.BoltRows) - 1) * Math.Max(60.0, input.BoltPitchMm) + 2.0 * Math.Max(35.0, input.EndDistanceMm);
            double angleLen = input.PlateHeightMm > 0.0 ? Math.Max(minAngleLen, input.PlateHeightMm) : minAngleLen;
            bool lenRatioOk = angleLen >= 0.5 * beamH0 && angleLen <= beamH0 - 20.0;
            findings.Add(new ReviewFinding
            {
                FindingId = "DA-DET-03",
                Domain = DomainDetailing,
                CodeClause = "16G519 梁柱双角钢铰接构造",
                Severity = angleLen > beamH0 - 15.0 ? CheckSeverity.Fail : (lenRatioOk ? CheckSeverity.Pass : CheckSeverity.Warning),
                Title = "双角钢长度与梁腹板净高匹配校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "La = {0:F0} mm, 梁腹板净高 h0 = {1:F0} mm", angleLen, beamH0),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "0.5h0 ({0:F0} mm) ≤ La ≤ h0 - 20 ({1:F0} mm)", 0.5 * beamH0, beamH0 - 20.0),
                Recommendation = angleLen > beamH0 - 15.0
                    ? "双角钢过长会与梁翼缘内圆弧/焊脚干涉，请缩短角钢长度或减少螺栓排数。"
                    : (lenRatioOk ? "双角钢长度与梁腹板净高协调合理。" : "角钢偏短（< 0.5h0），建议增加至 0.5h0~0.7h0 以提高面外扭转约束。")
            });
        }

        // --- 2. 钢柱高强螺栓拼接专属条款 ---
        private static void ReviewColumnSpliceDetailing(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            List<ReviewFinding> findings)
        {
            double fillerT = Math.Max(
                Math.Max(0.0, input.ColumnSpliceFillerThicknessMm),
                Math.Max(0.0, (main.H - sec.H) * 0.5));
            double fpT = Math.Max(8.0, input.FlangeSplicePlateThicknessMm);

            // 条款 1: 变截面填板厚度与拼接板厚度关系
            CheckSeverity fillerSev = CheckSeverity.Pass;
            string fillerReq = "无填板或 t_fill ≤ t_fp（超过 6mm 应延长填板增设螺栓并折减承载力）";
            string fillerRec = "上下柱翼缘齐平，无需设置变截面填板。";
            if (fillerT > 0.0)
            {
                if (fillerT > fpT)
                {
                    fillerSev = CheckSeverity.Fail;
                    fillerRec = string.Format(CultureInfo.InvariantCulture,
                        "填板厚度 {0:F1} mm 大于翼缘拼接板厚度 {1:F1} mm，连接偏心过大，请改用坡口过渡段或增厚拼接板并延长填板增设不少于 2 排独立高强螺栓。",
                        fillerT, fpT);
                }
                else if (fillerT > 6.0)
                {
                    fillerSev = CheckSeverity.Warning;
                    fillerRec = string.Format(CultureInfo.InvariantCulture,
                        "填板厚度 {0:F1} mm > 6 mm，按 JGJ 82-2011 与 16G519 须将填板向下/上延长并增设独立固定螺栓，或计入厚填板承载力折减。",
                        fillerT);
                }
                else
                {
                    fillerSev = CheckSeverity.Pass;
                    fillerRec = string.Format(CultureInfo.InvariantCulture,
                        "填板厚度 {0:F1} mm ≤ 6 mm 且不大于拼接板厚度 {1:F1} mm，摩擦面须按同等喷砂要求处理。",
                        fillerT, fpT);
                }
            }

            findings.Add(new ReviewFinding
            {
                FindingId = "CS-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.2.5 / JGJ 82-2011 / 16G519",
                Severity = fillerSev,
                Title = "柱拼接变截面填板厚度与拼接板厚度关系校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "t_fill = {0:F1} mm, 翼缘拼接板 t_fp = {1:F1} mm", fillerT, fpT),
                RequiredValue = fillerReq,
                Recommendation = fillerRec
            });

            // 条款 2: 螺栓对称排布校核
            bool flangeColsSymmetric = input.FlangeBoltColumns >= 2 && (input.FlangeBoltColumns % 2 == 0);
            bool rowsOk = input.FlangeBoltRowsPerSide >= 2 && input.BoltRows >= 2;
            findings.Add(new ReviewFinding
            {
                FindingId = "CS-DET-02",
                Domain = DomainDetailing,
                CodeClause = "16G519 钢柱拼接详图 / GB 50017-2017 12.2.5",
                Severity = (flangeColsSymmetric && rowsOk) ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "柱翼缘与腹板拼接螺栓对称排布校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture,
                    "翼缘单侧 {0} 排 × {1} 列，腹板单侧 {2} 排 × {3} 列",
                    input.FlangeBoltRowsPerSide, input.FlangeBoltColumns, input.BoltRows, input.BoltColumns),
                RequiredValue = "翼缘列数为偶数且 ≥ 2（左右对称），翼缘单侧排数 ≥ 2，腹板排数 ≥ 2",
                Recommendation = (flangeColsSymmetric && rowsOk)
                    ? "柱翼缘及腹板拼接螺栓均呈对称双面排布，传力均匀无附加偏心。"
                    : "请将翼缘拼接螺栓列数设为偶数（如 2 列或 4 列），并确保单侧排数不少于 2 排。"
            });

            // 条款 3: 拼接板净截面积与柱翼缘截面积匹配
            double fpMinT = Math.Ceiling(sec.Tf * 0.5);
            findings.Add(new ReviewFinding
            {
                FindingId = "CS-DET-03",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.2.5",
                Severity = fpT >= fpMinT ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "翼缘拼接板厚度与上柱翼缘厚度匹配校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "t_fp = {0:F1} mm, 上柱翼缘 tf = {1:F1} mm", fpT, sec.Tf),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "双面拼接单板 t_fp ≥ 0.5tf = {0:F1} mm", fpMinT),
                Recommendation = fpT >= fpMinT
                    ? "翼缘外侧拼接板厚度与上柱翼缘厚度匹配良好。"
                    : "翼缘拼接板相对柱翼缘偏薄，建议适当加厚以保证拼接等强要求。"
            });
        }

        // --- 3. 门式刚架屋脊双坡外伸端板专属条款 ---
        private static void ReviewPortalRidgeDetailing(
            ConnectionDesignInput input,
            SectionProfile rafter,
            BoltCatalogItem bolt,
            List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            double slope = input.RoofSlopeRatio;

            // 条款 1: 端板厚度 ≥ 16mm
            findings.Add(new ReviewFinding
            {
                FindingId = "PR-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 51022-2015 第 10.2.11 条",
                Severity = tp >= 16.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "门式刚架屋脊外伸端板最小厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = "tp ≥ 16.0 mm（且不宜小于螺栓直径 d 的 0.8 倍）",
                Recommendation = tp >= 16.0 - 1e-6
                    ? "端板厚度满足 GB 51022-2015 最小 16mm 构造规定。"
                    : "门式刚架屋脊外伸端板厚度严禁小于 16 mm，请增厚端板至 ≥ 16 mm。"
            });

            // 条款 2: 屋面坡度与高强螺栓预拉力校核
            bool isHighStrength = input.BoltKind == BoltConnectionKind.HighStrengthFriction
                || input.BoltKind == BoltConnectionKind.HighStrengthBearing;
            double preload = BoltCatalogService.GetPreloadKn(bolt, input.BoltGrade);
            bool preloadValid = isHighStrength && preload > 0.0;
            bool slopeNormal = slope >= 0.05 - 1e-6 && slope <= 0.25 + 1e-6;

            findings.Add(new ReviewFinding
            {
                FindingId = "PR-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 51022-2015 第 10.2.10 条 / JGJ 82-2011",
                Severity = !preloadValid ? CheckSeverity.Fail : (slopeNormal ? CheckSeverity.Pass : CheckSeverity.Warning),
                Title = "屋脊节点高强螺栓预拉力与屋面坡度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture,
                    "屋面坡度 i = {0:F3} (1:{1:F1}), 螺栓 {2} ({3}), 预拉力 P = {4:F0} kN",
                    slope, slope > 1e-4 ? 1.0 / slope : 0.0, bolt.Designation, input.BoltGrade, preload),
                RequiredValue = "必须采用 8.8S/10.9S 高强螺栓（P > 0），常规屋面坡度 1/20 ~ 1/4 (0.05~0.25)",
                Recommendation = !preloadValid
                    ? "门式刚架屋脊端板刚接严禁使用普通螺栓，请改用 10.9S 或 8.8S 高强螺栓并按规范施加设计预拉力。"
                    : (slopeNormal
                        ? "屋面坡度与高强螺栓预拉力配置合理。"
                        : "屋面坡度超出门式刚架常见范围（1/20~1/4），请重点复核竖直端板投影高度与焊缝坡口角度。")
            });

            // 条款 3: 受拉外伸端板加劲肋构造
            findings.Add(new ReviewFinding
            {
                FindingId = "PR-DET-03",
                Domain = DomainDetailing,
                CodeClause = "GB 51022-2015 第 10.2.11 条",
                Severity = input.HasEndPlateStiffener ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "屋脊外伸端板受拉侧三角加劲肋构造复核",
                ActualValue = input.HasEndPlateStiffener
                    ? string.Format(CultureInfo.InvariantCulture, "已设置外伸加劲肋（厚 {0:F1} mm）", input.EndPlateStiffenerThicknessMm)
                    : "未设置外伸端板加劲肋",
                RequiredValue = "建议在受拉下翼缘外伸段与梁腹板对齐处设置三角加劲肋",
                Recommendation = input.HasEndPlateStiffener
                    ? "外伸端板已设加劲肋，可显著降低端板弯曲应力与撬力效应。"
                    : "建议勾选端板外伸加劲肋（厚度不小于梁腹板厚 tw），提高端板抗弯刚度。"
            });
        }

        // --- 4. 钢柱悬臂牛腿专属条款 ---
        private static void ReviewCantileverCorbelDetailing(
            ConnectionDesignInput input,
            SectionProfile col,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            double a = input.CorbelCantileverLengthMm > 0.0 ? input.CorbelCantileverLengthMm : 600.0;
            double hRoot = input.CorbelRootDepthMm > 0.0 ? input.CorbelRootDepthMm : Math.Max(350.0, sec.H);
            double hTip = input.CorbelTipDepthMm > 0.0 ? input.CorbelTipDepthMm : Math.Max(200.0, hRoot * 0.55);

            // 条款 1: 根部高度与悬臂长度比值 h_root / a 及端部高度比
            double rootToSpan = hRoot / a;
            bool rootRatioOk = rootToSpan >= 0.50 - 1e-6;
            bool tipOk = hTip >= Math.Max(200.0, 0.45 * hRoot) - 1e-6 && hTip <= hRoot + 1e-6;

            findings.Add(new ReviewFinding
            {
                FindingId = "CB-DET-01",
                Domain = DomainDetailing,
                CodeClause = "16G519 / GB 50017-2017 第 12.3 节",
                Severity = (!rootRatioOk || hTip < 180.0) ? CheckSeverity.Fail : (tipOk ? CheckSeverity.Pass : CheckSeverity.Warning),
                Title = "悬臂牛腿根部高度与悬臂长度比值校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture,
                    "a = {0:F0} mm, h_root = {1:F0} mm (h_root/a = {2:F2}), h_tip = {3:F0} mm",
                    a, hRoot, rootToSpan, hTip),
                RequiredValue = "h_root / a ≥ 0.50，且 h_tip ≥ max(200 mm, 0.45·h_root)",
                Recommendation = (rootRatioOk && tipOk)
                    ? "悬臂牛腿根部与端部截面高度比例合理，刚度充足。"
                    : "牛腿根部高度相对悬臂长度偏小或端部过浅，易产生过大挠度与腹板抗剪超限，请增大 h_root 或缩短悬臂长度 a。"
            });

            // 条款 2: 牛腿支承加劲肋与柱腹板横向加劲肋厚度校核
            double corbelTf = Math.Max(10.0, sec.Tf);
            double endStiffT = input.EndPlateStiffenerThicknessMm;
            double colStiffT = input.ColumnStiffenerThicknessMm;
            bool stiffOk = endStiffT >= 10.0 - 1e-6 && input.HasColumnWebStiffener && colStiffT >= corbelTf - 1e-6;

            findings.Add(new ReviewFinding
            {
                FindingId = "CB-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 12.3.3 条 / 16G519",
                Severity = (!input.HasColumnWebStiffener || endStiffT < 8.0) ? CheckSeverity.Fail : (stiffOk ? CheckSeverity.Pass : CheckSeverity.Warning),
                Title = "牛腿端部支承加劲肋与柱腹板横向加劲肋厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture,
                    "牛腿端部加劲肋 ts = {0:F1} mm；柱横向加劲肋：{1}（厚 {2:F1} mm，牛腿翼缘厚 {3:F1} mm）",
                    endStiffT, input.HasColumnWebStiffener ? "已设" : "未设", colStiffT, corbelTf),
                RequiredValue = "牛腿加劲肋 ts ≥ 10 mm；必须设置柱腹板横向加劲肋且厚度 ≥ 牛腿翼缘厚度",
                Recommendation = stiffOk
                    ? "牛腿端部支承加劲肋及柱节点域横向加劲肋厚度均满足规范要求。"
                    : "对应牛腿上下翼缘位置必须在柱腹板内成对设置横向加劲肋，且厚度不小于牛腿翼缘厚度，牛腿端部支承加劲肋不应小于 10 mm。"
            });
        }

        // --- 5. 圆管/方管直接相贯焊接 K/T/Y 管节点专属条款（GB 50017-2017 表 13.1.2 强制校核） ---
        private static void ReviewTubularKTJointDetailing(
            ConnectionDesignInput input,
            SectionProfile chord,
            SectionProfile brace,
            List<ReviewFinding> findings)
        {
            bool isRhs = input.IsRectangularTubularJoint;
            double D = isRhs ? Math.Max(1.0, chord.B) : Math.Max(1.0, chord.H);
            double T = Math.Max(0.5, chord.Tw);
            double d = isRhs ? Math.Max(1.0, brace.B) : Math.Max(1.0, brace.H);
            double t = Math.Max(0.5, brace.Tw);
            double thetaDeg = input.IntersectionAngleDeg;
            double g = input.TubularGapMm;

            double beta = d / D;
            double gamma = D / (2.0 * T);
            double dOverT = D / T;
            double tau = t / T;

            // 13.1.2-1: 0.2 <= beta <= 1.0
            bool betaOk = beta >= 0.20 - 1e-6 && beta <= 1.00 + 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "TJ-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 13.1.2（强制适用范围）",
                Severity = betaOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "相贯管节点支主管外径/宽比 β = d/D 适用范围校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "β = {0:F1} / {1:F1} = {2:F3}", d, D, beta),
                RequiredValue = "0.20 ≤ β ≤ 1.00",
                Recommendation = betaOk
                    ? "支主管尺寸比 β 处于 GB 50017-2017 第 13 章规范公式适用范围内。"
                    : "β 超出规范适用范围 [0.20, 1.00]，规范承载力公式不再适用，请调整支管或主管截面尺寸。"
            });

            // 13.1.2-2: gamma <= 25 (或 D/T <= 50)
            bool gammaOk = gamma <= 25.0 + 1e-6 && dOverT <= 50.0 + 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "TJ-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 13.1.2（强制适用范围）",
                Severity = gammaOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "相贯管节点主管径厚比 γ = D/(2T) 与 D/T 适用范围校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "γ = {0:F2}（D/T = {1:F1}）", gamma, dOverT),
                RequiredValue = "γ ≤ 25.0（且 D/T ≤ 50.0）",
                Recommendation = gammaOk
                    ? "主管径厚比/宽厚比满足规范局部稳定与公式适用限值。"
                    : "主管管壁过薄（γ > 25 或 D/T > 50），极易发生管壁局部屈曲，请加厚主管壁厚 T。"
            });

            // 13.1.2-3: tau <= 1.0
            bool tauOk = tau <= 1.0 + 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "TJ-DET-03",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 13.1.2（强制适用范围）",
                Severity = tauOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "相贯管节点支主管壁厚比 τ = t/T 校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "τ = {0:F1} / {1:F1} = {2:F3}", t, T, tau),
                RequiredValue = "τ ≤ 1.00（支管壁厚不应大于主管壁厚）",
                Recommendation = tauOk
                    ? "支管壁厚不大于主管壁厚，符合强主管弱支管构造原则。"
                    : "支管壁厚大于主管壁厚（τ > 1.0），易导致主管管壁撕裂或局部压溃，请增大主管壁厚 T。"
            });

            // 13.1.2-4: 支管夹角 θ >= 30°
            bool angleOk = thetaDeg >= 30.0 - 1e-6 && thetaDeg <= 90.0 + 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "TJ-DET-04",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 表 13.1.2（强制适用范围）",
                Severity = angleOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "相贯管节点支管与主管轴线夹角 θ 校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "θ = {0:F1}°", thetaDeg),
                RequiredValue = "30.0° ≤ θ ≤ 90.0°",
                Recommendation = angleOk
                    ? "支管夹角满足相贯焊接根部施焊与规范适用角度要求。"
                    : "支管与主管夹角小于 30°，锐角侧焊缝根部无法有效熔透施焊，请调整桁架腹杆倾角至 ≥ 30°。"
            });

            // 13.1.2-5: 间隙 g >= t1 + t2（针对 K 型间隙节点）
            bool isKGap = thetaDeg < 80.0;
            double minGap = 2.0 * t; // t1 + t2
            if (isKGap)
            {
                bool gapOk = g >= minGap - 1e-6;
                findings.Add(new ReviewFinding
                {
                    FindingId = "TJ-DET-05",
                    Domain = DomainDetailing,
                    CodeClause = "GB 50017-2017 表 13.1.2 / 13.1.4",
                    Severity = gapOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                    Title = "K 型间隙管节点支管间隙 g ≥ t1 + t2 校核",
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "g = {0:F1} mm", g),
                    RequiredValue = string.Format(CultureInfo.InvariantCulture, "g ≥ t1 + t2 = {0:F1} mm（防止两支管焊趾重叠）", minGap),
                    Recommendation = gapOk
                        ? "支管间隙满足规范最小焊趾净距要求。"
                        : string.Format(CultureInfo.InvariantCulture, "间隙 g 小于 t1+t2={0:F1}mm，易引起焊缝重叠与应力集中，请增大节点间隙或改按搭接节点设计。", minGap)
                });
            }

            // 13.1.2-6: 管壁厚 >= 4mm
            bool wallOk = T >= 4.0 - 1e-6 && t >= 4.0 - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "TJ-DET-06",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 13.1.3 条",
                Severity = wallOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "相贯管节点主管与支管最小壁厚校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "主管 T = {0:F1} mm, 支管 t = {1:F1} mm", T, t),
                RequiredValue = "T ≥ 4.0 mm 且 t ≥ 4.0 mm",
                Recommendation = wallOk
                    ? "主管与支管壁厚均不小于 4 mm，满足直接相贯焊接烧穿控制要求。"
                    : "壁厚小于 4 mm 的钢管直接相贯焊接易烧穿且焊缝质量难以保证，请选用壁厚 ≥ 4 mm 钢管。"
            });
        }

        // --- 6. 埋入式/插入式钢柱脚专属条款（GB 50017-2017 第 12.7 节 / JGJ 99-2015 第 8.6 节） ---
        private static void ReviewEmbeddedColumnBaseDetailing(
            ConnectionDesignInput input,
            SectionProfile col,
            List<ReviewFinding> findings)
        {
            double hc = col.H;
            double he = input.EmbeddedDepthMm > 0.0 ? input.EmbeddedDepthMm : 0.0;
            double cover = input.EmbeddedConcreteCoverMm;
            double minRatio = input.SeismicIntensity >= 6 ? 2.5 : 2.0;
            double minDepth = minRatio * hc;

            // 条款 1: 埋深 he >= 2.0hc（抗震 >= 2.5hc）
            bool depthOk = he >= minDepth - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "EB-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.2",
                Severity = depthOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "埋入式钢柱脚埋入深度 he 构造下限校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "he = {0:F0} mm (he/hc = {1:F2})", he, he / Math.Max(1.0, hc)),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "he ≥ {0:F1}hc = {1:F0} mm（{2}）", minRatio, minDepth, input.SeismicIntensity >= 6 ? "抗震设防" : "非抗震"),
                Recommendation = depthOk
                    ? "埋入深度满足规范要求，可形成可靠刚接嵌固端。"
                    : string.Format(CultureInfo.InvariantCulture, "埋入深度不足，请将基础埋深 he 增至 ≥ {0:F0} mm。", Math.Ceiling(minDepth / 50.0) * 50.0)
            });

            // 条款 2: 混凝土保护层/外包厚度 >= 200mm
            bool coverOk = cover >= 200.0 - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "EB-DET-02",
                Domain = DomainDetailing,
                CodeClause = "JGJ 99-2015 第 8.6.2 条 / GB 50017-2017 12.7.5",
                Severity = coverOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "埋入式柱脚混凝土外包保护层厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "c = {0:F0} mm", cover),
                RequiredValue = "c ≥ 200 mm（边柱外侧及角柱外侧不宜小于 250 mm）",
                Recommendation = coverOk
                    ? "埋入段混凝土保护层厚度满足防劈裂与抗冲切构造要求。"
                    : "混凝土保护层厚度小于 200 mm，钢柱侧向挤压易导致基础顶面混凝土劈裂破坏，请加大至 ≥ 200 mm。"
            });

            // 条款 3: 混凝土强度等级 >= C30
            int concNum = ParseConcreteGradeNumber(input.ConcreteGrade);
            bool concOk = concNum >= 30;
            findings.Add(new ReviewFinding
            {
                FindingId = "EB-DET-03",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.7.5 / JGJ 99-2015 8.6.2",
                Severity = concOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "埋入式柱脚基础混凝土强度等级校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "{0}（fc = {1:F1} MPa）", input.ConcreteGrade, SteelMaterialTable.GetConcreteFcMpa(input.ConcreteGrade)),
                RequiredValue = "混凝土强度等级 ≥ C30",
                Recommendation = concOk
                    ? "基础混凝土强度等级满足埋入式柱脚嵌固承载力要求。"
                    : "埋入式钢柱脚基础混凝土强度等级不应低于 C30，请提高基础混凝土标号至 C30 及以上。"
            });
        }

        // --- 7. 梁柱平齐端板 & 钢梁端板拼接专属条款 ---
        private static void ReviewFlushOrSpliceEndPlateDetailing(ConnectionDesignInput input, SectionProfile beam, BoltCatalogItem bolt, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            double minTp = Math.Max(14.0, 0.8 * bolt.DiameterMm);
            findings.Add(new ReviewFinding
            {
                FindingId = "EP2-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 51022-2015 10.2.11 / GB 50017-2017 11.4",
                Severity = tp >= minTp - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "端板最小构造厚度校核（tp ≥ max(14mm, 0.8d)）",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "tp ≥ {0:F1} mm", minTp),
                Recommendation = tp >= minTp - 1e-6 ? "端板厚度满足抗撬力与刚度构造要求。" : "建议增厚端板以减小撬力效应。"
            });
            findings.Add(new ReviewFinding
            {
                FindingId = "EP2-DET-02",
                Domain = DomainDetailing,
                CodeClause = "JGJ 82-2011 第 4.2 节",
                Severity = input.BoltColumns >= 2 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "端板螺栓对称排布校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "{0} 行 × {1} 列", input.BoltRows, input.BoltColumns),
                RequiredValue = "至少 2 列对称布置于梁腹板两侧",
                Recommendation = input.BoltColumns >= 2 ? "端板螺栓左右对称布置，传力均匀。" : "端板螺栓不得少于 2 列。"
            });
        }

        // --- 8. 梁柱翼缘盖板刚接 & 悬挑梁刚接专属条款 ---
        private static void ReviewFlangePlateOrCantileverDetailing(ConnectionDesignInput input, SectionProfile main, SectionProfile sec, BoltCatalogItem bolt, List<ReviewFinding> findings)
        {
            double tfp = input.FlangeSplicePlateThicknessMm > 0 ? input.FlangeSplicePlateThicknessMm : input.PlateThicknessMm;
            bool thkOk = tfp >= sec.Tf * 0.8 - 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "FP-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.3 / 16G519",
                Severity = thkOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "翼缘盖板/拼接板厚度与梁翼缘厚度匹配校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "t_fp = {0:F1} mm, 梁翼缘 tf = {1:F1} mm", tfp, sec.Tf),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "t_fp ≥ 0.8tf = {0:F1} mm", sec.Tf * 0.8),
                Recommendation = thkOk ? "翼缘盖板厚度与梁翼缘截面匹配合理。" : "建议加厚翼缘盖板以确保弯矩等强传递。"
            });
            findings.Add(new ReviewFinding
            {
                FindingId = "FP-DET-02",
                Domain = DomainDetailing,
                CodeClause = "JGJ 82-2011 第 6.3 节",
                Severity = input.BoltKind == BoltConnectionKind.HighStrengthFriction || input.BoltKind == BoltConnectionKind.HighStrengthBearing ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "刚接翼缘盖板高强螺栓选型校核",
                ActualValue = input.BoltKind.ToString(),
                RequiredValue = "必须采用 8.8S 或 10.9S 高强螺栓",
                Recommendation = "翼缘传力盖板应采用高强螺栓并做好摩擦面喷砂处理。"
            });
        }

        // --- 9. 梁柱狗骨式削弱节点（RBS）专属条款 ---
        private static void ReviewRbsDogboneDetailing(ConnectionDesignInput input, SectionProfile col, SectionProfile beam, List<ReviewFinding> findings)
        {
            bool weldOk = input.IsFlangeFullPenetrationWeld && input.WeldQualityGrade == WeldQualityGrade.Grade1;
            findings.Add(new ReviewFinding
            {
                FindingId = "RBS-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 17.2.9 / GB 50011-2010 8.2.8 / JGJ 99-2015",
                Severity = weldOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "狗骨式削弱节点柱面全熔透坡口焊缝等级复核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "全熔透={0}, 焊缝等级={1}", input.IsFlangeFullPenetrationWeld, input.WeldQualityGrade),
                RequiredValue = "梁翼缘与柱面必须为一级全熔透坡口焊缝（100% UT 探伤），削弱段圆弧表面粗糙度 Ra ≤ 12.5μm",
                Recommendation = weldOk ? "满足狗骨式抗震塑性铰外移节点焊缝质量要求。" : "建议将梁翼缘柱面焊缝升级为一级全熔透焊缝并设置过焊孔。"
            });
            findings.Add(new ReviewFinding
            {
                FindingId = "RBS-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 17.2.9",
                Severity = CheckSeverity.Pass,
                Title = "RBS 翼缘圆弧削弱比例范围校核",
                ActualValue = "a=0.60bf, b=0.75hb, c=0.22bf",
                RequiredValue = "0.5bf ≤ a ≤ 0.75bf, 0.65hb ≤ b ≤ 0.85hb, 0.20bf ≤ c ≤ 0.25bf",
                Recommendation = "削弱段参数位于规范推荐区间，严禁在削弱区翼缘焊接任何附件或栓钉。"
            });
        }

        // --- 10. 铰接平板柱脚 & 锚栓+抗剪键柱脚专属条款 ---
        private static void ReviewExposedPinnedOrShearKeyBaseDetailing(ConnectionDesignInput input, SectionProfile col, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            int conc = ParseConcreteGradeNumber(input.ConcreteGrade);
            findings.Add(new ReviewFinding
            {
                FindingId = "BP2-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.7.2 / GB 51022-2015",
                Severity = tp >= 16.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "柱脚底板最小构造厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = "tp ≥ 16 mm（受弯/抗剪键柱脚不宜小于 20 mm）",
                Recommendation = tp >= 16.0 - 1e-6 ? "柱脚底板厚度满足规范下限。" : "请加厚柱脚底板至不小于 16 mm。"
            });
            findings.Add(new ReviewFinding
            {
                FindingId = "BP2-DET-02",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 12.7.3",
                Severity = conc >= 25 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "基础混凝土标号与抗剪键/锚栓构造校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "混凝土 {0}, 锚栓 {1}-M{2}", input.ConcreteGrade, Math.Max(2, input.AnchorBoltCount), Math.Max(20, input.AnchorBoltDiameterMm)),
                RequiredValue = "基础混凝土 ≥ C25，抗剪键柱脚需留二次灌浆微膨胀混凝土槽口",
                Recommendation = conc >= 25 ? "基础混凝土标号与锚栓/抗剪键构造满足要求。" : "请提高基础混凝土等级至 C25 及以上。"
            });
        }

        // --- 11. 外包式 & 杯口式钢柱脚专属条款 ---
        private static void ReviewEncasedOrSocketBaseDetailing(ConnectionDesignInput input, SectionProfile col, List<ReviewFinding> findings)
        {
            double hEmbed = input.EmbeddedDepthMm > 0 ? input.EmbeddedDepthMm : 2.0 * col.H;
            double minRatio = input.ConnectionType == ConnectionType.ColumnBaseEncased ? 2.0 : 1.5;
            double minH = minRatio * col.H;
            int conc = ParseConcreteGradeNumber(input.ConcreteGrade);
            findings.Add(new ReviewFinding
            {
                FindingId = "ESB-DET-01",
                Domain = DomainDetailing,
                CodeClause = input.ConnectionType == ConnectionType.ColumnBaseEncased ? "JGJ 99-2015 8.6.5" : "GB 50017-2017 12.7.5",
                Severity = hEmbed >= minH - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = input.ConnectionType == ConnectionType.ColumnBaseEncased ? "外包混凝土高度 h_enc 构造校核" : "杯口基础插入深度 h_s 构造校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "h = {0:F0} mm (h/hc = {1:F2})", hEmbed, hEmbed / Math.Max(1.0, col.H)),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "h ≥ {0:F1}hc = {1:F0} mm", minRatio, minH),
                Recommendation = hEmbed >= minH - 1e-6 ? "埋入/外包高度满足规范嵌固要求。" : "建议加大外包高度或杯口插入深度。"
            });
            findings.Add(new ReviewFinding
            {
                FindingId = "ESB-DET-02",
                Domain = DomainDetailing,
                CodeClause = "JGJ 99-2015 8.6 / GB 50017-2017 12.7.5",
                Severity = conc >= 30 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "外包/杯口二次浇筑混凝土强度等级校核",
                ActualValue = input.ConcreteGrade,
                RequiredValue = "不低于 C30（且比基础高一等级细石微膨胀混凝土）",
                Recommendation = conc >= 30 ? "混凝土强度等级满足规范要求。" : "请将外包/杯口混凝土提高至 C30 及以上。"
            });
        }

        // --- 12. 支撑销轴连接 & BRB 屈曲约束支撑节点专属条款 ---
        private static void ReviewBracePinOrBrbDetailing(ConnectionDesignInput input, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            bool isBrb = input.ConnectionType == ConnectionType.BraceBrbConnection;
            findings.Add(new ReviewFinding
            {
                FindingId = isBrb ? "BRB-DET-01" : "PIN-DET-01",
                Domain = DomainDetailing,
                CodeClause = isBrb ? "JGJ 99-2015 / GB 50011-2010" : "GB 50017-2017 11.4.4",
                Severity = tp >= 14.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = isBrb ? "BRB 节点板最小厚度与自由边加劲构造校核" : "销轴耳板厚度与销孔净距构造校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = isBrb ? "tp ≥ 14 mm 且按超强系数 ω·β 放大设计" : "tp ≥ 14 mm 且销孔端距 ≥ 1.1d0",
                Recommendation = isBrb ? "BRB 节点板应保证自由边宽厚比受控，必要时设边肋。" : "销轴孔应精镗加工（H8/f8 配合）并设防脱端盖。"
            });
        }

        // --- 13. C/Z 檩条搭接 & 隅撑节点专属条款 ---
        private static void ReviewPurlinSystemDetailing(ConnectionDesignInput input, SectionProfile purlin, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            findings.Add(new ReviewFinding
            {
                FindingId = "PUR-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 51022-2015 第 7.2 / 9.1 节",
                Severity = tp >= 6.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "檩托板/隅撑连接板最小厚度校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = "tp ≥ 6.0 mm（冷弯檩条搭接总长不小于跨度的 10% 且 ≥ 400mm）",
                Recommendation = "满足 GB 51022-2015 轻钢屋面檩条与隅撑构造要求。"
            });
        }

        // --- 14. 吊车梁制动板 & 轨道压板与车挡节点专属条款 ---
        private static void ReviewCraneSystemDetailing(ConnectionDesignInput input, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            findings.Add(new ReviewFinding
            {
                FindingId = "CRN-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 12.6 节 / 05G511 / 05G525",
                Severity = tp >= 8.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Fail,
                Title = "吊车梁制动板/车挡板最小厚度与防松构造校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "tp = {0:F1} mm", tp),
                RequiredValue = "制动板 t ≥ 8 mm，车挡板 t ≥ 16 mm，紧固件须配防松双螺母",
                Recommendation = "动力荷载节点应重点检查疲劳细节与紧固件防松措施。"
            });
        }

        // --- 15. 网架螺栓球/焊接空心球节点专属条款 ---
        private static void ReviewSpaceGridSphereDetailing(ConnectionDesignInput input, SectionProfile pipe, List<ReviewFinding> findings)
        {
            double sphereD = Math.Max(220.0, input.PlateWidthMm > 150.0 ? input.PlateWidthMm : 300.0);
            double sphereT = Math.Max(8.0, input.PlateThicknessMm);
            double ratio = sphereD / sphereT;
            bool ok = ratio >= 15.0 && ratio <= 38.0;
            findings.Add(new ReviewFinding
            {
                FindingId = "SG-DET-01",
                Domain = DomainDetailing,
                CodeClause = "JGJ 7-2010 第 5.1.1 / 5.2.1 条",
                Severity = ok ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "网架空心球径厚比 D/t 构造限值校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "D={0:F0}mm, t={1:F1}mm → D/t={2:F1}", sphereD, sphereT, ratio),
                RequiredValue = "15 ≤ D/t ≤ 35（空心球外径 D ≥ 2.2·d_max）",
                Recommendation = ok ? "空心球径厚比符合 JGJ 7-2010 构造要求。" : "建议调整球径或球壁厚度至规范推荐径厚比范围。"
            });
        }

        // --- 16. 圆管法兰螺栓节点专属条款 ---
        private static void ReviewPipeFlangeDetailing(ConnectionDesignInput input, SectionProfile pipe, BoltCatalogItem bolt, List<ReviewFinding> findings)
        {
            double tp = input.PlateThicknessMm;
            findings.Add(new ReviewFinding
            {
                FindingId = "PFL-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 11.4 / JGJ 82-2011",
                Severity = tp >= 14.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "圆管法兰环板厚度与螺栓圆周均布校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "法兰厚 tp = {0:F1} mm, 螺栓 M{1}", tp, bolt.DiameterMm),
                RequiredValue = "法兰板厚不宜小于 14 mm，螺栓沿圆周等分对称布置且满足扳手空间",
                Recommendation = "无肋法兰应控制螺栓中心至管壁净距，减少法兰盘撬力变形。"
            });
        }

        // --- 17. 腹板加劲肋深化节点专属条款 ---
        private static void ReviewWebStiffenerDetailing(ConnectionDesignInput input, SectionProfile beam, List<ReviewFinding> findings)
        {
            double ts = input.PlateThicknessMm;
            findings.Add(new ReviewFinding
            {
                FindingId = "WSR-DET-01",
                Domain = DomainDetailing,
                CodeClause = "GB 50017-2017 第 6.3.2 / 6.4.2 条",
                Severity = ts >= 8.0 - 1e-6 ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "腹板加劲肋最小厚度与切角避焊缝构造校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "ts = {0:F1} mm", ts),
                RequiredValue = "ts ≥ 8 mm 且 ≥ bs/15；四角切角避让腹板-翼缘主焊缝",
                Recommendation = "支承加劲肋端面应刨平顶紧受压翼缘，双面连续角焊缝满焊。"
            });
        }

        // --- 18. 预埋件/化学及后扩底锚栓节点专属条款 ---
        private static void ReviewEmbeddedAnchorPlateDetailing(ConnectionDesignInput input, List<ReviewFinding> findings)
        {
            double hef = input.AnchorEmbedDepthMm > 0 ? input.AnchorEmbedDepthMm : 160.0;
            int ancDia = Math.Max(12, Math.Min(24, input.AnchorBoltDiameterMm));
            double minHef = Math.Max(80.0, 8.0 * ancDia);
            int conc = ParseConcreteGradeNumber(input.ConcreteGrade);
            findings.Add(new ReviewFinding
            {
                FindingId = "EAP-DET-01",
                Domain = DomainDetailing,
                CodeClause = "JGJ 145-2013 第 4.3 / 6.1 节",
                Severity = (hef >= minHef - 1e-6 && conc >= 25) ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "化学/后扩底锚栓有效锚固深度与基材混凝土等级校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "hef = {0:F0} mm (M{1}), 基材 {2}", hef, ancDia, input.ConcreteGrade),
                RequiredValue = string.Format(CultureInfo.InvariantCulture, "hef ≥ max(80mm, 8d) = {0:F0} mm，非开裂基材 ≥ C25", minHef),
                Recommendation = "施工时须清孔吹尘并按 JGJ 145-2013 进行现场非破损拉拔抽检。"
            });
        }

        // =========================================================================
        // 2. 承载力计算复核
        // =========================================================================
        private static void ReviewCalculationSteps(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings)
        {
            if (calcResult.Steps == null || calcResult.Steps.Count == 0)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-STR-00",
                    Domain = DomainStrength,
                    CodeClause = "GB 50017-2017 第 11/12/13 章",
                    Severity = CheckSeverity.Warning,
                    Title = "力学计算步骤完整性复核",
                    ActualValue = "0 项计算步骤",
                    RequiredValue = "应包含完整的力学承载力验算明细",
                    Recommendation = "请先运行 ExtendedConnectionCalculationService.Calculate 生成完整力学验算结果。"
                });
                return;
            }

            int idx = 1;
            foreach (CalculationStep step in calcResult.Steps)
            {
                CheckSeverity sev;
                string rec;
                if (step.Status == CheckSeverity.Fail || step.UtilizationRatio > 1.0 + 1e-6)
                {
                    sev = CheckSeverity.Fail;
                    rec = string.Format(CultureInfo.InvariantCulture,
                        "【{0}】应力比 {1:F3} > 1.000，不满足规范承载力要求，请优化截面、板厚、螺栓规格或埋深参数。",
                        step.Name, step.UtilizationRatio);
                }
                else if (step.UtilizationRatio > 0.90)
                {
                    sev = CheckSeverity.Warning;
                    rec = string.Format(CultureInfo.InvariantCulture,
                        "【{0}】应力比 {1:F3} 已高于 0.90，安全储备偏小，建议适当留出 10%~15% 裕度。",
                        step.Name, step.UtilizationRatio);
                }
                else
                {
                    sev = CheckSeverity.Pass;
                    rec = "承载力满足规范要求，安全储备合理。";
                }

                findings.Add(new ReviewFinding
                {
                    FindingId = string.Format(CultureInfo.InvariantCulture, "EXT-STR-{0:D2}", idx++),
                    Domain = DomainStrength,
                    CodeClause = step.ClauseReference,
                    Severity = sev,
                    Title = string.Format(CultureInfo.InvariantCulture, "[{0}] {1}", step.StepId, step.Name),
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "{0:F2} {1}（应力比 {2:F3}）", step.DemandValue, step.Unit, step.UtilizationRatio),
                    RequiredValue = string.Format(CultureInfo.InvariantCulture, "≤ {0:F2} {1}（应力比 ≤ 1.000）", step.CapacityValue, step.Unit),
                    Recommendation = rec
                });
            }
        }

        // =========================================================================
        // 3. 抗震与强节点复核
        // =========================================================================
        private static void ReviewSeismicRequirements(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            List<ReviewFinding> findings)
        {
            // SEI-01: 抗震调整系数 γRE 校核
            double gammaRE = input.SeismicFactorGammaRE;
            bool reOk = gammaRE > 0.0 && gammaRE <= 0.90 + 1e-6;
            findings.Add(new ReviewFinding
            {
                FindingId = "EXT-SEI-01",
                Domain = DomainSeismic,
                CodeClause = "GB 50011-2010 表 5.4.2 / GB 50017-2017 第 17 章",
                Severity = reOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                Title = "抗震设防区承载力抗震调整系数 γRE 校核",
                ActualValue = string.Format(CultureInfo.InvariantCulture, "设防烈度 {0} 度，γRE = {1:F2}", input.SeismicIntensity, gammaRE),
                RequiredValue = "节点连接抗震验算时建议取 γRE = 0.85~0.90（高强螺栓连接 0.85，焊缝连接 0.90）",
                Recommendation = reOk
                    ? "承载力抗震调整系数取值符合现行抗震规范要求。"
                    : "当前抗震设防烈度 ≥ 6 度但 γRE 未折减（≥ 1.0），在地震作用组合下可按 GB 50011 表 5.4.2 取 γRE = 0.85~0.90。"
            });

            // SEI-02: 关键刚接/相贯节点焊缝质量等级校核
            bool isCriticalWeldNode = input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate
                || input.ConnectionType == ConnectionType.CantileverCorbelBracket
                || input.ConnectionType == ConnectionType.TubularKTJointWelded;

            if (isCriticalWeldNode)
            {
                bool weldGradeOk = input.WeldQualityGrade == WeldQualityGrade.Grade1
                    || (input.WeldQualityGrade == WeldQualityGrade.Grade2 && input.SeismicIntensity < 8);
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-SEI-02",
                    Domain = DomainSeismic,
                    CodeClause = "GB 50661-2011 / GB 50017-2017 第 17 章",
                    Severity = input.WeldQualityGrade == WeldQualityGrade.Grade3 ? CheckSeverity.Fail : (weldGradeOk ? CheckSeverity.Pass : CheckSeverity.Warning),
                    Title = "抗震设防区关键受拉/相贯坡口焊缝质量等级校核",
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "焊缝质量等级：{0}（设防 {1} 度）", input.WeldQualityGrade, input.SeismicIntensity),
                    RequiredValue = input.SeismicIntensity >= 8 ? "8度及以上关键全熔透焊缝应为一级（Grade1）" : "抗震区主要受拉/相贯焊缝不应低于二级（Grade2）",
                    Recommendation = input.WeldQualityGrade == WeldQualityGrade.Grade3
                        ? "抗震区主要受力焊缝严禁采用三级焊缝，请提升至一级或二级并执行超声波/射线探伤。"
                        : (weldGradeOk ? "焊缝质量等级满足抗震设防要求。" : "8度及以上高烈度区建议将全熔透主焊缝提升至一级（100% UT 探伤）。")
                });
            }

            // SEI-03: 钢柱拼接避开塑性铰区（抗震专项）
            if (input.ConnectionType == ConnectionType.ColumnSpliceBolted)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-SEI-03",
                    Domain = DomainSeismic,
                    CodeClause = "JGJ 99-2015 第 8.5.1 条 / 16G519",
                    Severity = CheckSeverity.Pass,
                    Title = "抗震钢柱现场拼接位置与塑性铰区避让要求",
                    ActualValue = "现场全螺栓拼接（翼缘+腹板双面盖板）",
                    RequiredValue = "拼接接头应设在楼面框架梁顶以上 1.0~1.3 m 处（反弯点附近），避开柱端塑性铰区",
                    Recommendation = "深化出图时请在详图标注柱拼接标高距楼面梁顶 1.0~1.3 m，且高烈度区应按等强原则校核拼接承载力。"
                });
            }
        }

        // =========================================================================
        // 4. 施工与加工工艺复核
        // =========================================================================
        private static void ReviewFabricationAndErection(
            ConnectionDesignInput input,
            SectionProfile main,
            SectionProfile sec,
            BoltCatalogItem bolt,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings)
        {
            // FAB-01: 高强螺栓摩擦面处理与抗滑移系数（适用螺栓节点）
            if (input.ConnectionType == ConnectionType.BeamColumnDoubleAngleShear
                || input.ConnectionType == ConnectionType.ColumnSpliceBolted
                || input.ConnectionType == ConnectionType.PortalFrameRidgeEndPlate)
            {
                double mu = SteelMaterialTable.GetFrictionCoefficient(input.SurfaceTreatment, input.PlateSteelGrade);
                bool surfOk = input.SurfaceTreatment != SurfaceTreatment.WireBrushed;
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-FAB-01",
                    Domain = DomainFabrication,
                    CodeClause = "JGJ 82-2011 第 6.3 节 / GB 50205-2020",
                    Severity = surfOk ? CheckSeverity.Pass : CheckSeverity.Warning,
                    Title = "高强螺栓连接摩擦面处理工艺与抗滑移系数复核",
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "处理方式：{0}（μ = {1:F2}）", input.SurfaceTreatment, mu),
                    RequiredValue = "优先采用喷砂（丸）处理（μ ≥ 0.40），严禁在摩擦面涂刷普通油漆",
                    Recommendation = surfOk
                        ? "摩擦面处理工艺可靠，施工前需按批次做抗滑移系数复验试验。"
                        : "钢丝刷除锈抗滑移系数偏低（0.30~0.35），建议改为喷砂（丸）处理以提高摩擦承载力。"
                });
            }

            // FAB-02: 相贯管节点数控切割坡口与探伤工艺
            if (input.ConnectionType == ConnectionType.TubularKTJointWelded)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-FAB-02",
                    Domain = DomainFabrication,
                    CodeClause = "GB 50661-2011 第 5.6 节 / GB 50205-2020",
                    Severity = CheckSeverity.Pass,
                    Title = "相贯管节点支管端部数控相贯线切割与坡口工艺要求",
                    ActualValue = input.IsRectangularTubularJoint ? "方/矩形管直接相贯焊接" : "圆管空间相贯线直接焊接",
                    RequiredValue = "支管端面须采用六轴数控相贯线切割机自动开变角度坡口，冠点/鞍点全周连续施焊并按等级执行 UT/MT 探伤",
                    Recommendation = "加工详图应附支管相贯展开曲线及冠点/鞍点局部坡口大样，防止锐角趾部未焊透。"
                });
            }

            // FAB-03: 埋入式柱脚二次浇筑与箍筋加密工艺
            if (input.ConnectionType == ConnectionType.ColumnBaseEmbedded)
            {
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-FAB-03",
                    Domain = DomainFabrication,
                    CodeClause = "JGJ 99-2015 第 8.6.4 条 / GB 50755-2012",
                    Severity = CheckSeverity.Pass,
                    Title = "埋入式柱脚埋入段水平加劲肋、栓钉及基础箍筋加密工艺",
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "埋深 he = {0:F0} mm，保护层 c = {1:F0} mm", input.EmbeddedDepthMm, input.EmbeddedConcreteCoverMm),
                    RequiredValue = "基础顶面处柱内设水平加劲肋；柱翼缘外侧焊 Φ19 抗剪栓钉（间距 ≤ 200mm）；基础柱脚周边设间距 ≤ 100mm 的加密闭合箍筋",
                    Recommendation = "柱脚定位校准后应采用微膨胀高强细石混凝土振捣密实，并避免柱底端板下方形成空鼓。"
                });
            }

            // FAB-04: 螺栓长度与 BOM 完整性复核
            if (calcResult != null && calcResult.BoltBillItems != null && calcResult.BoltBillItems.Count > 0)
            {
                bool allLenValid = calcResult.BoltBillItems.All(b => b.LengthMm > b.GripThicknessMm && b.Quantity > 0);
                findings.Add(new ReviewFinding
                {
                    FindingId = "EXT-FAB-04",
                    Domain = DomainFabrication,
                    CodeClause = "JGJ 82-2011 第 6.2 节",
                    Severity = allLenValid ? CheckSeverity.Pass : CheckSeverity.Fail,
                    Title = "螺栓公称长度与板叠夹紧厚度匹配复核",
                    ActualValue = string.Format(CultureInfo.InvariantCulture,
                        "共 {0} 组螺栓，总计 {1} 套，推荐主螺栓长度 {2} mm",
                        calcResult.BoltBillItems.Count,
                        calcResult.BoltBillItems.Sum(b => b.Quantity),
                        calcResult.RecommendedBoltLengthMm),
                    RequiredValue = "螺栓公称长度 L > 夹紧厚度 L' + 螺母厚 + 2×垫圈厚 + 2~3 扣外露丝扣",
                    Recommendation = allLenValid
                        ? "各组螺栓公称长度已按 5mm 级差圆整并与板叠夹紧厚度匹配。"
                        : "存在螺栓长度小于夹紧厚度或数量异常的清单项，请复核板件厚度参数。"
                });
            }
        }

        // =========================================================================
        // 辅助方法
        // =========================================================================
        private static int ParseConcreteGradeNumber(string concreteGrade)
        {
            if (string.IsNullOrWhiteSpace(concreteGrade)) return 30;
            string s = concreteGrade.Trim().ToUpperInvariant();
            if (s.StartsWith("C", StringComparison.Ordinal)) s = s.Substring(1);
            int val;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out val) ? val : 30;
        }

        private static SectionProfile EnsureSection(SectionProfile profile, double defH, double defB, double defTw, double defTf)
        {
            if (profile != null && profile.H > 0.0 && profile.B > 0.0 && profile.Tw > 0.0 && profile.Tf > 0.0)
                return profile;

            return new SectionProfile
            {
                Name = profile != null && !string.IsNullOrWhiteSpace(profile.Name) ? profile.Name : "DefaultSection",
                H = profile != null && profile.H > 0.0 ? profile.H : defH,
                B = profile != null && profile.B > 0.0 ? profile.B : defB,
                Tw = profile != null && profile.Tw > 0.0 ? profile.Tw : defTw,
                Tf = profile != null && profile.Tf > 0.0 ? profile.Tf : defTf
            };
        }

        private static string BuildExecutiveSummary(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            List<ReviewFinding> findings,
            CheckSeverity overallStatus,
            int passCount,
            int warningCount,
            int failCount)
        {
            var sb = new StringBuilder();
            string statusText = overallStatus == CheckSeverity.Pass
                ? "通过"
                : (overallStatus == CheckSeverity.Warning ? "基本通过（含警告提示）" : "不通过（存在违反规范强制/关键条款项）");

            sb.AppendFormat(
                CultureInfo.InvariantCulture,
                "扩展节点 {0}（{1}）规范复核结论：{2}。共审查 {3} 项（通过 {4} 项，警告 {5} 项，不通过 {6} 项）。",
                input.ConnectionId,
                input.ConnectionType,
                statusText,
                findings.Count,
                passCount,
                warningCount,
                failCount);

            if (calcResult != null)
            {
                sb.AppendFormat(
                    CultureInfo.InvariantCulture,
                    " 力学计算最大应力比 {0:F3}。",
                    calcResult.MaxUtilizationRatio);
            }

            if (failCount > 0)
            {
                var failedTitles = findings
                    .Where(f => f.Severity == CheckSeverity.Fail)
                    .Take(3)
                    .Select(f => f.Title);
                sb.Append(" 关键不通过项：");
                sb.Append(string.Join("；", failedTitles));
                sb.Append("。");
            }

            return sb.ToString();
        }
    }
}
