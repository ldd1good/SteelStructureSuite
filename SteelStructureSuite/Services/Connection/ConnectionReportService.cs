using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Connection
{
    /// <summary>
    /// 钢结构节点深化计算书与规范复核报告生成引擎（支持单节点与多节点批量 Markdown / HTML A4 打印报告）。
    /// 纯 C# 实现，不依赖 AutoCAD / WPF / 第三方库，兼容 .NET 4.8 与 .NET 8。
    /// </summary>
    public static class ConnectionReportService
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // =====================================================================
        // 1. 对外公开 API（4 个核心方法）
        // =====================================================================

        /// <summary>生成单节点正式工程计算书与规范复核报告（Markdown 格式）</summary>
        public static string GenerateMarkdownReport(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult)
        {
            ConnectionDesignInput safeInput = input ?? calcResult?.Input ?? new ConnectionDesignInput();
            ConnectionCalculationResult safeCalc = calcResult ?? new ConnectionCalculationResult { Input = safeInput };
            ConnectionReviewResult safeReview = reviewResult ?? new ConnectionReviewResult { ConnectionId = safeInput.ConnectionId };

            CheckSeverity overallStatus = ResolveOverallStatus(safeCalc, safeReview);
            DateTime reportTime = ResolveReportLocalTime(safeCalc, safeReview);
            IList<CodeStandardItem> standards = GetApplicableStandards(safeInput);
            CalculationStep controllingStep = FindControllingStep(safeCalc);

            var sb = new StringBuilder(16384);

            // --- 报告封面 / 抬头信息块 ---
            sb.AppendLine("# 钢结构节点深化计算书与规范复核报告");
            sb.AppendLine();
            sb.AppendLine("| 项目 | 内容 | 项目 | 内容 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            sb.AppendLine($"| **工程名称** | {MdCell(safeInput.ProjectName)} | **节点编号** | `{MdCell(safeInput.ConnectionId)}` |");
            sb.AppendLine($"| **节点名称** | {MdCell(safeInput.NodeLabel)} | **节点类型** | {MdCell(GetConnectionTypeName(safeInput.ConnectionType))} |");
            sb.AppendLine($"| **设计人** | {MdCell(safeInput.Designer)} | **复核人** | {MdCell(safeInput.Reviewer)} |");
            sb.AppendLine($"| **生成时间** | {reportTime.ToString("yyyy-MM-dd HH:mm:ss", Inv)} | **总体结论** | **{GetSeverityBadgeMarkdown(overallStatus)}** |");
            sb.AppendLine($"| **最大应力比 η_max** | **{Fmt(safeCalc.MaxUtilizationRatio, "F3")}** ({(safeCalc.IsStrengthSafe ? "承载力满足" : "承载力超限")}) | **控制验算项** | {MdCell(controllingStep != null ? $"{controllingStep.StepId} {controllingStep.Name}" : "-")} |");
            sb.AppendLine($"| **规范复核统计** | 通过 {safeReview.PassCount} / 警告 {safeReview.WarningCount} / 不通过 {safeReview.FailCount} | **节点材料总重** | 钢板 {Fmt(GetTotalPlateWeight(safeCalc), "F2")} kg + 螺栓 {Fmt(GetTotalBoltWeight(safeCalc), "F2")} kg = **{Fmt(GetTotalPlateWeight(safeCalc) + GetTotalBoltWeight(safeCalc), "F2")} kg** |");
            sb.AppendLine();

            // --- 一、设计依据与采用规范 ---
            sb.AppendLine("## 一、设计依据与采用规范");
            sb.AppendLine();
            sb.AppendLine("| 序号 | 规范编号 | 规范名称 | 适用范围说明 |");
            sb.AppendLine("| :---: | :--- | :--- | :--- |");
            for (int i = 0; i < standards.Count; i++)
            {
                CodeStandardItem s = standards[i];
                sb.AppendLine($"| {i + 1} | `{MdCell(s.Code)}` | {MdCell(s.Title)} | {MdCell(s.Scope)} |");
            }
            sb.AppendLine();

            // --- 二、节点基本参数与设计内力 ---
            sb.AppendLine("## 二、节点基本参数与设计内力");
            sb.AppendLine();
            sb.AppendLine("### 2.1 构件截面与基本构造参数");
            sb.AppendLine();
            sb.AppendLine("| 参数类别 | 参数名称 | 数值 / 规格 | 说明 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            AppendMarkdownBasicParameters(sb, safeInput, safeCalc);
            sb.AppendLine();

            sb.AppendLine("### 2.2 节点设计内力（基本组合设计值）");
            sb.AppendLine();
            sb.AppendLine("| 内力分项 | 符号 | 基本组合设计值 | 单位 | 考虑重要性系数 γ0 后效应 | 受力状态说明 |");
            sb.AppendLine("| :--- | :---: | :---: | :---: | :---: | :--- |");
            double g0 = safeInput.ImportanceFactorGamma0 > 0 ? safeInput.ImportanceFactorGamma0 : 1.0;
            sb.AppendLine($"| 设计剪力 | V | {Fmt(safeInput.ShearKn, "F2")} | kN | {Fmt(safeInput.ShearKn * g0, "F2")} kN | 面内竖向/主剪力 |");
            sb.AppendLine($"| 设计弯矩 | M | {Fmt(safeInput.MomentKnM, "F2")} | kN·m | {Fmt(safeInput.MomentKnM * g0, "F2")} kN·m | 节点平面内弯矩 |");
            sb.AppendLine($"| 设计轴力 | N | {Fmt(safeInput.AxialKn, "F2")} | kN | {Fmt(safeInput.AxialKn * g0, "F2")} kN | {GetAxialStateText(safeInput.AxialKn)} |");
            sb.AppendLine();

            sb.AppendLine("### 2.3 材料强度设计值与计算参数");
            sb.AppendLine();
            if (safeCalc.MaterialSummary != null && safeCalc.MaterialSummary.Count > 0)
            {
                sb.AppendLine("| 参数名称 | 设计取值 / 说明 |");
                sb.AppendLine("| :--- | :--- |");
                foreach (KeyValuePair<string, string> kv in safeCalc.MaterialSummary)
                {
                    sb.AppendLine($"| {MdCell(kv.Key)} | {MdCell(kv.Value)} |");
                }
            }
            else
            {
                sb.AppendLine("> 注：计算结果未提供 `MaterialSummary` 材料强度明细，已按默认国标牌号执行验算。");
            }
            sb.AppendLine();

            // --- 三、规范力学承载力分步计算书 ---
            sb.AppendLine("## 三、规范力学承载力分步计算书");
            sb.AppendLine();
            IList<CalculationStep> steps = safeCalc.Steps ?? new List<CalculationStep>();
            int stepPass = steps.Count(s => s.Status == CheckSeverity.Pass);
            int stepWarn = steps.Count(s => s.Status == CheckSeverity.Warning);
            int stepFail = steps.Count(s => s.Status == CheckSeverity.Fail);
            sb.AppendLine($"> 验算汇总：共 **{steps.Count}** 项分步验算（通过 **{stepPass}** 项，警告 **{stepWarn}** 项，不通过 **{stepFail}** 项），最大应力比 **η_max = {Fmt(safeCalc.MaxUtilizationRatio, "F3")}**。");
            sb.AppendLine();

            if (steps.Count == 0)
            {
                sb.AppendLine("_暂无分步力学验算记录。_");
                sb.AppendLine();
            }
            else
            {
                IList<IGrouping<string, CalculationStep>> stepGroups = GroupStepsByCategory(steps);
                int catIndex = 1;
                foreach (IGrouping<string, CalculationStep> grp in stepGroups)
                {
                    sb.AppendLine($"### 3.{catIndex} {MdCell(grp.Key)}");
                    sb.AppendLine();
                    sb.AppendLine("| 编号 | 计算项 | 规范条款 | 计算公式 | 数值代入过程 | 作用效应 / 承载力 | 应力比 η | 结论 |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :---: | :---: |");
                    foreach (CalculationStep step in grp)
                    {
                        string demandCap = FormatDemandCapacity(step);
                        string nameCol = string.IsNullOrWhiteSpace(step.Remark)
                            ? MdCell(step.Name)
                            : $"{MdCell(step.Name)}<br/>_{MdCell(step.Remark)}_";
                        sb.AppendLine(
                            $"| `{MdCell(step.StepId)}` | {nameCol} | {MdCell(step.ClauseReference)} | {MdCell(step.Formula)} | {MdCell(step.Substitution)} | {MdCell(demandCap)} | **{Fmt(step.UtilizationRatio, "F3")}** | {GetSeverityBadgeMarkdown(step.Status)} |");
                    }
                    sb.AppendLine();
                    catIndex++;
                }
            }

            if (!string.IsNullOrWhiteSpace(safeCalc.SummaryConclusion))
            {
                sb.AppendLine($"**承载力计算小结**：{safeCalc.SummaryConclusion.Trim()}");
                sb.AppendLine();
            }

            // --- 四、深化构造与规范复核审查意见表 ---
            sb.AppendLine("## 四、深化构造与规范复核审查意见表");
            sb.AppendLine();
            sb.AppendLine($"> 复核结论：**{GetSeverityBadgeMarkdown(safeReview.OverallStatus)}**（通过 **{safeReview.PassCount}** 项 / 警告 **{safeReview.WarningCount}** 项 / 不通过 **{safeReview.FailCount}** 项）");
            if (!string.IsNullOrWhiteSpace(safeReview.ExecutiveSummary))
            {
                sb.AppendLine($"> 审查综述：{safeReview.ExecutiveSummary.Trim()}");
            }
            sb.AppendLine();

            IList<ReviewFinding> findings = safeReview.Findings ?? new List<ReviewFinding>();
            if (findings.Count == 0)
            {
                sb.AppendLine("_暂无规范复核审查记录。_");
                sb.AppendLine();
            }
            else
            {
                IList<IGrouping<string, ReviewFinding>> domainGroups = GroupFindingsByDomain(findings);
                int domIdx = 1;
                foreach (IGrouping<string, ReviewFinding> grp in domainGroups)
                {
                    sb.AppendLine($"### 4.{domIdx} {MdCell(grp.Key)}");
                    sb.AppendLine();
                    sb.AppendLine("| 编号 | 审查域 | 审查项目 | 规范条款 | 实测值 | 规范要求 | 结论 | 整改建议 |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :---: | :--- |");
                    foreach (ReviewFinding f in grp)
                    {
                        sb.AppendLine(
                            $"| `{MdCell(f.FindingId)}` | {MdCell(f.Domain)} | {MdCell(f.Title)} | {MdCell(f.CodeClause)} | {MdCell(f.ActualValue)} | {MdCell(f.RequiredValue)} | {GetSeverityBadgeMarkdown(f.Severity)} | {MdCell(string.IsNullOrWhiteSpace(f.Recommendation) ? "-" : f.Recommendation)} |");
                    }
                    sb.AppendLine();
                    domIdx++;
                }
            }

            // --- 五、节点钢板零件下料图示意与材料统计明细表（BOM） ---
            sb.AppendLine("## 五、节点钢板零件下料图示意与材料统计明细表（BOM）");
            sb.AppendLine();

            IList<ConnectionPlatePart> plates = safeCalc.PlateParts ?? new List<ConnectionPlatePart>();
            IList<ConnectionBoltBillItem> bolts = safeCalc.BoltBillItems ?? new List<ConnectionBoltBillItem>();

            sb.AppendLine("### 5.1 主连接板下料几何与孔位坐标示意");
            sb.AppendLine();
            if (plates.Count > 0)
            {
                ConnectionPlatePart primaryPlate = plates[0];
                sb.AppendLine($"- **主连接板件号**：`{MdCell(primaryPlate.PartMark)}`（{MdCell(primaryPlate.Role)}）");
                sb.AppendLine($"- **材质与外形**：{GetSteelGradeName(primaryPlate.SteelGrade)}，板厚 `t = {Fmt(primaryPlate.ThicknessMm, "0.#")} mm`，外形 `{Fmt(primaryPlate.WidthMm, "0.#")} × {Fmt(primaryPlate.LengthMm, "0.#")} mm`，数量 `{primaryPlate.Quantity}` 件，净面积 `{Fmt(primaryPlate.NetAreaMm2, "F1")} mm²`");
                sb.AppendLine($"- **加工孔位数量**：`{(primaryPlate.Holes != null ? primaryPlate.Holes.Count : 0)}` 个（注：矢量下料详图请查阅配套 HTML 计算书内嵌 SVG 图纸）");
                sb.AppendLine();

                if (primaryPlate.Holes != null && primaryPlate.Holes.Count > 0)
                {
                    sb.AppendLine("| 序号 | 孔编号 | 局部坐标 X (mm) | 局部坐标 Y (mm) | 孔径 d0 (mm) |");
                    sb.AppendLine("| :---: | :--- | :---: | :---: | :---: |");
                    for (int i = 0; i < primaryPlate.Holes.Count; i++)
                    {
                        BoltHole2D h = primaryPlate.Holes[i];
                        string tag = string.IsNullOrWhiteSpace(h.Tag) ? $"H{i + 1}" : h.Tag;
                        sb.AppendLine($"| {i + 1} | `{MdCell(tag)}` | {Fmt(h.X, "F1")} | {Fmt(h.Y, "F1")} | Ø{Fmt(h.DiameterMm, "0.#")} |");
                    }
                    sb.AppendLine();
                }
            }
            else
            {
                sb.AppendLine("_暂无钢板零件几何数据。_");
                sb.AppendLine();
            }

            sb.AppendLine("### 5.2 钢板零件明细表（Plate BOM）");
            sb.AppendLine();
            if (plates.Count > 0)
            {
                sb.AppendLine("| 件号 | 零件名称 | 材质 | 厚度 t (mm) | 宽×长 (mm) | 数量 | 孔数 | 单件/合计净重 (kg) | 毛重 (kg) |");
                sb.AppendLine("| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |");
                int totalPlateQty = 0;
                double totalNetKg = 0.0;
                double totalGrossKg = 0.0;
                foreach (ConnectionPlatePart p in plates)
                {
                    int qty = Math.Max(1, p.Quantity);
                    int holeCnt = p.Holes != null ? p.Holes.Count : 0;
                    totalPlateQty += qty;
                    totalNetKg += p.NetWeightKg;
                    totalGrossKg += p.GrossWeightKg;
                    sb.AppendLine(
                        $"| `{MdCell(p.PartMark)}` | {MdCell(p.Role)} | {GetSteelGradeName(p.SteelGrade)} | {Fmt(p.ThicknessMm, "0.#")} | {Fmt(p.WidthMm, "0.#")} × {Fmt(p.LengthMm, "0.#")} | {qty} | {holeCnt} | {Fmt(p.NetWeightKg, "F2")} | {Fmt(p.GrossWeightKg, "F2")} |");
                }
                double reportedPlateKg = safeCalc.TotalPlateWeightKg > 0 ? safeCalc.TotalPlateWeightKg : totalGrossKg;
                sb.AppendLine($"| **合计** | 钢板零件小计 | - | - | - | **{totalPlateQty}** | - | **{Fmt(totalNetKg, "F2")}** | **{Fmt(reportedPlateKg, "F2")}** |");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("_暂无钢板零件明细。_");
                sb.AppendLine();
            }

            sb.AppendLine("### 5.3 高强螺栓 / 锚栓明细表（Bolt BOM）");
            sb.AppendLine();
            if (bolts.Count > 0)
            {
                sb.AppendLine("| 规格 | 执行标准 | 性能等级 | 孔径 d0 (mm) | 公称长度 L (mm) | 夹紧厚度 (mm) | 数量 (套) | 单套重 (kg) | 总重 (kg) |");
                sb.AppendLine("| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: | :---: |");
                int totalBoltQty = 0;
                double totalBoltKgSum = 0.0;
                foreach (ConnectionBoltBillItem b in bolts)
                {
                    totalBoltQty += b.Quantity;
                    totalBoltKgSum += b.TotalWeightKg;
                    sb.AppendLine(
                        $"| `{MdCell(b.Specification)}` | {MdCell(b.Standard)} | {GetBoltGradeName(b.Grade)} | Ø{Fmt(b.HoleDiameterMm, "0.#")} | {b.LengthMm} | {Fmt(b.GripThicknessMm, "0.#")} | {b.Quantity} | {Fmt(b.UnitWeightKg, "F3")} | {Fmt(b.TotalWeightKg, "F2")} |");
                }
                double reportedBoltKg = safeCalc.TotalBoltWeightKg > 0 ? safeCalc.TotalBoltWeightKg : totalBoltKgSum;
                sb.AppendLine($"| **合计** | 紧固件小计 | - | - | - | - | **{totalBoltQty}** | - | **{Fmt(reportedBoltKg, "F2")}** |");
                sb.AppendLine();
            }
            else
            {
                sb.AppendLine("_暂无高强螺栓 / 锚栓明细。_");
                sb.AppendLine();
            }

            double finalPlateKg = GetTotalPlateWeight(safeCalc);
            double finalBoltKg = GetTotalBoltWeight(safeCalc);
            sb.AppendLine($"**节点材料总计**：钢板总重 **{Fmt(finalPlateKg, "F2")} kg** + 螺栓/锚栓总重 **{Fmt(finalBoltKg, "F2")} kg** = **{Fmt(finalPlateKg + finalBoltKg, "F2")} kg**。");
            sb.AppendLine();

            // --- 六、总结论与签章栏 ---
            sb.AppendLine("## 六、总结论与签章栏");
            sb.AppendLine();
            sb.AppendLine($"- **综合判定结论**：**{GetSeverityBadgeMarkdown(overallStatus)}** — {BuildFinalConclusionText(safeInput, safeCalc, safeReview, overallStatus)}");
            sb.AppendLine();
            sb.AppendLine("| 签署角色 | 姓名 / 印章 | 签署日期 | 备注 |");
            sb.AppendLine("| :---: | :--- | :--- | :--- |");
            sb.AppendLine($"| **设计** | {MdCell(safeInput.Designer)} | {reportTime.ToString("yyyy-MM-dd", Inv)} | 计算与深化设计 |");
            sb.AppendLine($"| **复核** | {MdCell(safeInput.Reviewer)} | {reportTime.ToString("yyyy-MM-dd", Inv)} | 力学与构造复核 |");
            sb.AppendLine("| **审定** | ________________________ | ____年__月__日 | 专业负责人审定 |");
            sb.AppendLine();

            return sb.ToString();
        }

        /// <summary>生成单节点正式工程计算书与规范复核报告（HTML5 + A4 打印优化 + 内嵌 SVG 零件图）</summary>
        public static string GenerateHtmlReport(
            ConnectionDesignInput input,
            ConnectionCalculationResult calcResult,
            ConnectionReviewResult reviewResult)
        {
            ConnectionDesignInput safeInput = input ?? calcResult?.Input ?? new ConnectionDesignInput();
            ConnectionCalculationResult safeCalc = calcResult ?? new ConnectionCalculationResult { Input = safeInput };
            ConnectionReviewResult safeReview = reviewResult ?? new ConnectionReviewResult { ConnectionId = safeInput.ConnectionId };

            CheckSeverity overallStatus = ResolveOverallStatus(safeCalc, safeReview);
            DateTime reportTime = ResolveReportLocalTime(safeCalc, safeReview);
            IList<CodeStandardItem> standards = GetApplicableStandards(safeInput);
            CalculationStep controllingStep = FindControllingStep(safeCalc);

            IList<CalculationStep> steps = safeCalc.Steps ?? new List<CalculationStep>();
            IList<ReviewFinding> findings = safeReview.Findings ?? new List<ReviewFinding>();
            IList<ConnectionPlatePart> plates = safeCalc.PlateParts ?? new List<ConnectionPlatePart>();
            IList<ConnectionBoltBillItem> bolts = safeCalc.BoltBillItems ?? new List<ConnectionBoltBillItem>();

            double plateWeightKg = GetTotalPlateWeight(safeCalc);
            double boltWeightKg = GetTotalBoltWeight(safeCalc);
            double totalWeightKg = plateWeightKg + boltWeightKg;
            int stepPass = steps.Count(s => s.Status == CheckSeverity.Pass);
            int stepWarn = steps.Count(s => s.Status == CheckSeverity.Warning);
            int stepFail = steps.Count(s => s.Status == CheckSeverity.Fail);

            var sb = new StringBuilder(32768);
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset=\"UTF-8\" />");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
            sb.AppendLine($"<title>{H(safeInput.ConnectionId)} 钢结构节点深化计算书与复核报告 - {H(safeInput.ProjectName)}</title>");
            sb.AppendLine("<style>");
            sb.AppendLine(GetSharedCss());
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("<div class=\"report-sheet\">");

            // --- 报告封面 / 抬头信息块 ---
            sb.AppendLine("<header class=\"report-header\">");
            sb.AppendLine("  <div class=\"header-top\">");
            sb.AppendLine("    <div>");
            sb.AppendLine("      <div class=\"doc-tag\">钢结构深化设计计算书与规范复核报告 · ENGINEERING CALCULATION &amp; REVIEW REPORT</div>");
            sb.AppendLine($"      <h1 class=\"doc-title\">{H(safeInput.ProjectName)}</h1>");
            sb.AppendLine($"      <div class=\"doc-subtitle\">节点编号：<strong>{H(safeInput.ConnectionId)}</strong> ｜ {H(safeInput.NodeLabel)} ｜ {H(GetConnectionTypeName(safeInput.ConnectionType))}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"header-status\">");
            sb.AppendLine($"      {RenderStatusBadgeHtml(overallStatus, large: true)}");
            sb.AppendLine($"      <div class=\"eta-hero\">最大应力比 &eta;<sub>max</sub> = <strong>{Fmt(safeCalc.MaxUtilizationRatio, "F3")}</strong></div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");

            sb.AppendLine("  <table class=\"meta-grid\">");
            sb.AppendLine("    <tbody>");
            sb.AppendLine("      <tr>");
            sb.AppendLine($"        <th>工程名称</th><td>{H(safeInput.ProjectName)}</td>");
            sb.AppendLine($"        <th>节点编号</th><td><code class=\"code-inline\">{H(safeInput.ConnectionId)}</code></td>");
            sb.AppendLine($"        <th>节点类型</th><td>{H(GetConnectionTypeName(safeInput.ConnectionType))}</td>");
            sb.AppendLine("      </tr>");
            sb.AppendLine("      <tr>");
            sb.AppendLine($"        <th>设计人</th><td>{H(safeInput.Designer)}</td>");
            sb.AppendLine($"        <th>复核人</th><td>{H(safeInput.Reviewer)}</td>");
            sb.AppendLine($"        <th>生成时间</th><td>{reportTime.ToString("yyyy-MM-dd HH:mm:ss", Inv)}</td>");
            sb.AppendLine("      </tr>");
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");

            sb.AppendLine("  <div class=\"kpi-strip\">");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">最大应力比 &eta;<sub>max</sub></div>");
            sb.AppendLine($"      <div class=\"kpi-value {GetUtilizationCssClass(safeCalc.MaxUtilizationRatio, safeCalc.IsStrengthSafe ? CheckSeverity.Pass : CheckSeverity.Fail)}\">{Fmt(safeCalc.MaxUtilizationRatio, "F3")}</div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">控制项：{H(controllingStep != null ? controllingStep.Name : "-")}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">力学分步验算</div>");
            sb.AppendLine($"      <div class=\"kpi-value\">{stepPass} / {steps.Count}</div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">通过 {stepPass} · 警告 {stepWarn} · 不通过 {stepFail}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">规范构造复核</div>");
            sb.AppendLine($"      <div class=\"kpi-value\">{safeReview.PassCount} / {findings.Count}</div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">通过 {safeReview.PassCount} · 警告 {safeReview.WarningCount} · 不通过 {safeReview.FailCount}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">节点材料总重</div>");
            sb.AppendLine($"      <div class=\"kpi-value\">{Fmt(totalWeightKg, "F2")} <span class=\"kpi-unit\">kg</span></div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">钢板 {Fmt(plateWeightKg, "F2")} kg ＋ 螺栓 {Fmt(boltWeightKg, "F2")} kg</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");
            sb.AppendLine("</header>");

            // --- 一、设计依据与采用规范 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">一、设计依据与采用规范</h2>");
            sb.AppendLine("  <table class=\"data-table\">");
            sb.AppendLine("    <thead><tr><th class=\"col-center\" style=\"width:48px;\">序号</th><th style=\"width:165px;\">规范编号</th><th style=\"width:280px;\">规范名称</th><th>在本节点中的适用范围</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            for (int i = 0; i < standards.Count; i++)
            {
                CodeStandardItem s = standards[i];
                sb.AppendLine($"      <tr><td class=\"col-center\">{i + 1}</td><td><code class=\"code-inline\">{H(s.Code)}</code></td><td><strong>{H(s.Title)}</strong></td><td>{H(s.Scope)}</td></tr>");
            }
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");
            sb.AppendLine("</section>");

            // --- 二、节点基本参数与设计内力 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">二、节点基本参数与设计内力</h2>");

            sb.AppendLine("  <h3 class=\"subsection-title\">2.1 构件截面与基本构造参数</h3>");
            sb.AppendLine("  <table class=\"data-table\">");
            sb.AppendLine("    <thead><tr><th style=\"width:120px;\">参数类别</th><th style=\"width:180px;\">参数名称</th><th style=\"width:260px;\">数值 / 规格</th><th>说明</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            AppendHtmlBasicParameters(sb, safeInput, safeCalc);
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");

            sb.AppendLine("  <h3 class=\"subsection-title\">2.2 节点设计内力（基本组合设计值）</h3>");
            double g0 = safeInput.ImportanceFactorGamma0 > 0 ? safeInput.ImportanceFactorGamma0 : 1.0;
            sb.AppendLine("  <table class=\"data-table\">");
            sb.AppendLine("    <thead><tr><th>内力分项</th><th class=\"col-center\">符号</th><th class=\"col-right\">基本组合设计值</th><th class=\"col-center\">单位</th><th class=\"col-right\">考虑 &gamma;<sub>0</sub> 后效应</th><th>受力状态说明</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            sb.AppendLine($"      <tr><td>设计剪力</td><td class=\"col-center\"><strong>V</strong></td><td class=\"col-right num\">{Fmt(safeInput.ShearKn, "F2")}</td><td class=\"col-center\">kN</td><td class=\"col-right num\">{Fmt(safeInput.ShearKn * g0, "F2")} kN</td><td>节点平面内主剪力</td></tr>");
            sb.AppendLine($"      <tr><td>设计弯矩</td><td class=\"col-center\"><strong>M</strong></td><td class=\"col-right num\">{Fmt(safeInput.MomentKnM, "F2")}</td><td class=\"col-center\">kN&middot;m</td><td class=\"col-right num\">{Fmt(safeInput.MomentKnM * g0, "F2")} kN&middot;m</td><td>节点平面内弯矩</td></tr>");
            sb.AppendLine($"      <tr><td>设计轴力</td><td class=\"col-center\"><strong>N</strong></td><td class=\"col-right num\">{Fmt(safeInput.AxialKn, "F2")}</td><td class=\"col-center\">kN</td><td class=\"col-right num\">{Fmt(safeInput.AxialKn * g0, "F2")} kN</td><td>{H(GetAxialStateText(safeInput.AxialKn))}</td></tr>");
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");

            sb.AppendLine("  <h3 class=\"subsection-title\">2.3 材料强度设计值与计算参数</h3>");
            if (safeCalc.MaterialSummary != null && safeCalc.MaterialSummary.Count > 0)
            {
                sb.AppendLine("  <table class=\"data-table two-col-kv\">");
                sb.AppendLine("    <thead><tr><th style=\"width:28%;\">参数名称</th><th style=\"width:22%;\">设计取值</th><th style=\"width:28%;\">参数名称</th><th style=\"width:22%;\">设计取值</th></tr></thead>");
                sb.AppendLine("    <tbody>");
                List<KeyValuePair<string, string>> matList = safeCalc.MaterialSummary.ToList();
                for (int i = 0; i < matList.Count; i += 2)
                {
                    KeyValuePair<string, string> left = matList[i];
                    sb.Append("      <tr>");
                    sb.Append($"<th>{H(left.Key)}</th><td class=\"num\">{H(left.Value)}</td>");
                    if (i + 1 < matList.Count)
                    {
                        KeyValuePair<string, string> right = matList[i + 1];
                        sb.Append($"<th>{H(right.Key)}</th><td class=\"num\">{H(right.Value)}</td>");
                    }
                    else
                    {
                        sb.Append("<th></th><td></td>");
                    }
                    sb.AppendLine("</tr>");
                }
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            else
            {
                sb.AppendLine("  <div class=\"callout callout-info\">计算结果未提供材料强度明细表，已按默认国标材料强度执行验算。</div>");
            }
            sb.AppendLine("</section>");

            // --- 三、规范力学承载力分步计算书 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">三、规范力学承载力分步计算书</h2>");
            sb.AppendLine($"  <div class=\"callout {(safeCalc.IsStrengthSafe ? "callout-pass" : "callout-fail")}\">");
            sb.AppendLine($"    <strong>力学验算汇总：</strong>共 {steps.Count} 项分步计算（通过 {stepPass} 项，警告 {stepWarn} 项，不通过 {stepFail} 项），最大应力比 <strong>&eta;<sub>max</sub> = {Fmt(safeCalc.MaxUtilizationRatio, "F3")}</strong>。");
            if (!string.IsNullOrWhiteSpace(safeCalc.SummaryConclusion))
            {
                sb.Append($" {H(safeCalc.SummaryConclusion)}");
            }
            sb.AppendLine("  </div>");

            if (steps.Count == 0)
            {
                sb.AppendLine("  <p class=\"muted\">暂无分步力学承载力验算记录。</p>");
            }
            else
            {
                IList<IGrouping<string, CalculationStep>> stepGroups = GroupStepsByCategory(steps);
                int catIdx = 1;
                foreach (IGrouping<string, CalculationStep> grp in stepGroups)
                {
                    sb.AppendLine($"  <h3 class=\"subsection-title\">3.{catIdx} {H(grp.Key)}</h3>");
                    sb.AppendLine("  <table class=\"data-table calc-table\">");
                    sb.AppendLine("    <thead>");
                    sb.AppendLine("      <tr>");
                    sb.AppendLine("        <th style=\"width:62px;\">编号</th>");
                    sb.AppendLine("        <th style=\"width:150px;\">计算项</th>");
                    sb.AppendLine("        <th style=\"width:118px;\">规范条款</th>");
                    sb.AppendLine("        <th style=\"width:160px;\">计算公式</th>");
                    sb.AppendLine("        <th>数值代入过程</th>");
                    sb.AppendLine("        <th style=\"width:128px;\">效应 / 承载力</th>");
                    sb.AppendLine("        <th style=\"width:118px;\">应力比 &eta;</th>");
                    sb.AppendLine("        <th class=\"col-center\" style=\"width:66px;\">结论</th>");
                    sb.AppendLine("      </tr>");
                    sb.AppendLine("    </thead>");
                    sb.AppendLine("    <tbody>");
                    foreach (CalculationStep step in grp)
                    {
                        sb.AppendLine("      <tr>");
                        sb.AppendLine($"        <td><code class=\"code-inline\">{H(step.StepId)}</code></td>");
                        sb.Append($"        <td><strong>{H(step.Name)}</strong>");
                        if (!string.IsNullOrWhiteSpace(step.Remark))
                        {
                            sb.Append($"<div class=\"cell-note\">{H(step.Remark)}</div>");
                        }
                        sb.AppendLine("</td>");
                        sb.AppendLine($"        <td><span class=\"clause-tag\">{H(step.ClauseReference)}</span></td>");
                        sb.AppendLine($"        <td class=\"formula-cell\">{H(step.Formula)}</td>");
                        sb.AppendLine($"        <td class=\"sub-cell\">{H(step.Substitution)}</td>");
                        sb.AppendLine($"        <td class=\"num\">{H(FormatDemandCapacity(step))}</td>");
                        sb.AppendLine($"        <td>{RenderUtilizationBarHtml(step.UtilizationRatio, step.Status)}</td>");
                        sb.AppendLine($"        <td class=\"col-center\">{RenderStatusBadgeHtml(step.Status, large: false)}</td>");
                        sb.AppendLine("      </tr>");
                    }
                    sb.AppendLine("    </tbody>");
                    sb.AppendLine("  </table>");
                    catIdx++;
                }
            }
            sb.AppendLine("</section>");

            // --- 四、深化构造与规范复核审查意见表 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">四、深化构造与规范复核审查意见表</h2>");
            sb.AppendLine($"  <div class=\"callout {GetCalloutCssClass(safeReview.OverallStatus)}\">");
            sb.AppendLine($"    <strong>规范复核结论：</strong>{RenderStatusBadgeHtml(safeReview.OverallStatus, large: false)} &nbsp; 通过 <strong>{safeReview.PassCount}</strong> 项 ／ 警告 <strong>{safeReview.WarningCount}</strong> 项 ／ 不通过 <strong>{safeReview.FailCount}</strong> 项。");
            if (!string.IsNullOrWhiteSpace(safeReview.ExecutiveSummary))
            {
                sb.Append($" {H(safeReview.ExecutiveSummary)}");
            }
            sb.AppendLine("  </div>");

            if (findings.Count == 0)
            {
                sb.AppendLine("  <p class=\"muted\">暂无深化构造与规范复核记录。</p>");
            }
            else
            {
                IList<IGrouping<string, ReviewFinding>> domainGroups = GroupFindingsByDomain(findings);
                int domIdx = 1;
                foreach (IGrouping<string, ReviewFinding> grp in domainGroups)
                {
                    sb.AppendLine($"  <h3 class=\"subsection-title\">4.{domIdx} {H(grp.Key)}</h3>");
                    sb.AppendLine("  <table class=\"data-table review-table\">");
                    sb.AppendLine("    <thead>");
                    sb.AppendLine("      <tr>");
                    sb.AppendLine("        <th style=\"width:64px;\">编号</th>");
                    sb.AppendLine("        <th style=\"width:96px;\">审查域</th>");
                    sb.AppendLine("        <th style=\"width:140px;\">审查项目</th>");
                    sb.AppendLine("        <th style=\"width:118px;\">规范条款</th>");
                    sb.AppendLine("        <th style=\"width:120px;\">实测值</th>");
                    sb.AppendLine("        <th style=\"width:130px;\">规范要求</th>");
                    sb.AppendLine("        <th class=\"col-center\" style=\"width:66px;\">结论</th>");
                    sb.AppendLine("        <th>整改建议</th>");
                    sb.AppendLine("      </tr>");
                    sb.AppendLine("    </thead>");
                    sb.AppendLine("    <tbody>");
                    foreach (ReviewFinding f in grp)
                    {
                        string rowCls = f.Severity == CheckSeverity.Fail
                            ? "row-fail"
                            : (f.Severity == CheckSeverity.Warning ? "row-warn" : string.Empty);
                        sb.AppendLine($"      <tr class=\"{rowCls}\">");
                        sb.AppendLine($"        <td><code class=\"code-inline\">{H(f.FindingId)}</code></td>");
                        sb.AppendLine($"        <td>{H(f.Domain)}</td>");
                        sb.AppendLine($"        <td><strong>{H(f.Title)}</strong></td>");
                        sb.AppendLine($"        <td><span class=\"clause-tag\">{H(f.CodeClause)}</span></td>");
                        sb.AppendLine($"        <td class=\"num\">{H(f.ActualValue)}</td>");
                        sb.AppendLine($"        <td class=\"num\">{H(f.RequiredValue)}</td>");
                        sb.AppendLine($"        <td class=\"col-center\">{RenderStatusBadgeHtml(f.Severity, large: false)}</td>");
                        sb.AppendLine($"        <td>{H(string.IsNullOrWhiteSpace(f.Recommendation) ? "-" : f.Recommendation)}</td>");
                        sb.AppendLine("      </tr>");
                    }
                    sb.AppendLine("    </tbody>");
                    sb.AppendLine("  </table>");
                    domIdx++;
                }
            }
            sb.AppendLine("</section>");

            // --- 五、节点钢板零件下料图示意（SVG）与材料统计明细表（BOM） ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">五、节点钢板零件下料图示意与材料统计明细表（BOM）</h2>");

            sb.AppendLine("  <h3 class=\"subsection-title\">5.1 主连接板下料零件图示意（自适应矢量 SVG）</h3>");
            if (plates.Count > 0)
            {
                sb.AppendLine("  <div class=\"svg-container\">");
                sb.AppendLine(BuildPlatePartSvg(plates[0]));
                sb.AppendLine("  </div>");
                if (plates.Count > 1)
                {
                    sb.AppendLine($"  <div class=\"cell-note\" style=\"margin-top:6px;\">注：图示为主连接板 <strong>{H(plates[0].PartMark)}</strong>（{H(plates[0].Role)}）下料详图；本节点其余 {plates.Count - 1} 种板件几何规格详见下表 5.2。</div>");
                }
            }
            else
            {
                sb.AppendLine("  <div class=\"callout callout-info\">当前计算结果未生成钢板零件数据，暂无零件下料 SVG 示意图。</div>");
            }

            sb.AppendLine("  <h3 class=\"subsection-title\">5.2 钢板零件明细表（Plate BOM）</h3>");
            if (plates.Count > 0)
            {
                sb.AppendLine("  <table class=\"data-table\">");
                sb.AppendLine("    <thead>");
                sb.AppendLine("      <tr>");
                sb.AppendLine("        <th>件号</th><th>零件名称</th><th class=\"col-center\">材质</th><th class=\"col-right\">厚度 t (mm)</th><th class=\"col-center\">宽&times;长 (mm)</th><th class=\"col-center\">数量</th><th class=\"col-center\">孔数</th><th class=\"col-right\">净重 (kg)</th><th class=\"col-right\">毛重 (kg)</th>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </thead>");
                sb.AppendLine("    <tbody>");
                int totalPlateQty = 0;
                double totalNetKg = 0.0;
                double totalGrossKg = 0.0;
                foreach (ConnectionPlatePart p in plates)
                {
                    int qty = Math.Max(1, p.Quantity);
                    int holeCnt = p.Holes != null ? p.Holes.Count : 0;
                    totalPlateQty += qty;
                    totalNetKg += p.NetWeightKg;
                    totalGrossKg += p.GrossWeightKg;
                    sb.AppendLine("      <tr>");
                    sb.AppendLine($"        <td><code class=\"code-inline\">{H(p.PartMark)}</code></td>");
                    sb.AppendLine($"        <td>{H(p.Role)}</td>");
                    sb.AppendLine($"        <td class=\"col-center\">{H(GetSteelGradeName(p.SteelGrade))}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(p.ThicknessMm, "0.#")}</td>");
                    sb.AppendLine($"        <td class=\"col-center num\">{Fmt(p.WidthMm, "0.#")} &times; {Fmt(p.LengthMm, "0.#")}</td>");
                    sb.AppendLine($"        <td class=\"col-center num\">{qty}</td>");
                    sb.AppendLine($"        <td class=\"col-center num\">{holeCnt}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(p.NetWeightKg, "F2")}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(p.GrossWeightKg, "F2")}</td>");
                    sb.AppendLine("      </tr>");
                }
                sb.AppendLine("      <tr class=\"total-row\">");
                sb.AppendLine($"        <td colspan=\"5\"><strong>钢板零件合计</strong></td>");
                sb.AppendLine($"        <td class=\"col-center num\"><strong>{totalPlateQty}</strong></td>");
                sb.AppendLine("        <td class=\"col-center\">-</td>");
                sb.AppendLine($"        <td class=\"col-right num\"><strong>{Fmt(totalNetKg, "F2")}</strong></td>");
                sb.AppendLine($"        <td class=\"col-right num\"><strong>{Fmt(plateWeightKg, "F2")}</strong></td>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            else
            {
                sb.AppendLine("  <p class=\"muted\">暂无钢板零件明细。</p>");
            }

            sb.AppendLine("  <h3 class=\"subsection-title\">5.3 高强螺栓 / 锚栓清单表（Bolt BOM）</h3>");
            if (bolts.Count > 0)
            {
                sb.AppendLine("  <table class=\"data-table\">");
                sb.AppendLine("    <thead>");
                sb.AppendLine("      <tr>");
                sb.AppendLine("        <th>规格</th><th>执行标准</th><th class=\"col-center\">性能等级</th><th class=\"col-right\">孔径 d<sub>0</sub> (mm)</th><th class=\"col-right\">公称长度 L (mm)</th><th class=\"col-right\">夹紧厚度 (mm)</th><th class=\"col-center\">数量 (套)</th><th class=\"col-right\">单套重 (kg)</th><th class=\"col-right\">总重 (kg)</th>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </thead>");
                sb.AppendLine("    <tbody>");
                int totalBoltQty = 0;
                foreach (ConnectionBoltBillItem b in bolts)
                {
                    totalBoltQty += b.Quantity;
                    sb.AppendLine("      <tr>");
                    sb.AppendLine($"        <td><code class=\"code-inline\">{H(b.Specification)}</code></td>");
                    sb.AppendLine($"        <td>{H(b.Standard)}</td>");
                    sb.AppendLine($"        <td class=\"col-center\">{H(GetBoltGradeName(b.Grade))}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">&Oslash;{Fmt(b.HoleDiameterMm, "0.#")}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{b.LengthMm}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(b.GripThicknessMm, "0.#")}</td>");
                    sb.AppendLine($"        <td class=\"col-center num\">{b.Quantity}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(b.UnitWeightKg, "F3")}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(b.TotalWeightKg, "F2")}</td>");
                    sb.AppendLine("      </tr>");
                }
                sb.AppendLine("      <tr class=\"total-row\">");
                sb.AppendLine("        <td colspan=\"6\"><strong>螺栓 / 锚栓合计</strong></td>");
                sb.AppendLine($"        <td class=\"col-center num\"><strong>{totalBoltQty}</strong></td>");
                sb.AppendLine("        <td class=\"col-right\">-</td>");
                sb.AppendLine($"        <td class=\"col-right num\"><strong>{Fmt(boltWeightKg, "F2")}</strong></td>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            else
            {
                sb.AppendLine("  <p class=\"muted\">暂无高强螺栓 / 锚栓清单。</p>");
            }

            sb.AppendLine($"  <div class=\"bom-grand-total\">本节点材料合计总重：钢板 <strong>{Fmt(plateWeightKg, "F2")} kg</strong> ＋ 螺栓/锚栓 <strong>{Fmt(boltWeightKg, "F2")} kg</strong> ＝ <strong class=\"grand-num\">{Fmt(totalWeightKg, "F2")} kg</strong></div>");
            sb.AppendLine("</section>");

            // --- 六、总结论与签章栏 ---
            sb.AppendLine("<section class=\"report-section signoff-box\">");
            sb.AppendLine("  <h2 class=\"section-title\">六、总结论与签章栏</h2>");
            sb.AppendLine($"  <div class=\"callout {GetCalloutCssClass(overallStatus)}\">");
            sb.AppendLine($"    <strong>综合判定结论：</strong>{RenderStatusBadgeHtml(overallStatus, large: false)} &nbsp; {H(BuildFinalConclusionText(safeInput, safeCalc, safeReview, overallStatus))}");
            sb.AppendLine("  </div>");
            sb.AppendLine("  <table class=\"signoff-table\">");
            sb.AppendLine("    <thead><tr><th style=\"width:14%;\">签署角色</th><th style=\"width:28%;\">责任人 / 签字</th><th style=\"width:24%;\">签署日期</th><th>审查说明 / 印章</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            sb.AppendLine($"      <tr><td class=\"col-center\"><strong>设计</strong></td><td>{H(safeInput.Designer)}</td><td>{reportTime.ToString("yyyy-MM-dd", Inv)}</td><td>节点深化计算与详图设计</td></tr>");
            sb.AppendLine($"      <tr><td class=\"col-center\"><strong>复核</strong></td><td>{H(safeInput.Reviewer)}</td><td>{reportTime.ToString("yyyy-MM-dd", Inv)}</td><td>承载力验算与规范构造复核</td></tr>");
            sb.AppendLine("      <tr><td class=\"col-center\"><strong>审定</strong></td><td class=\"sign-line\"></td><td class=\"sign-line\"></td><td>结构专业负责人审定签署</td></tr>");
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");
            sb.AppendLine("</section>");

            sb.AppendLine("  <div class=\"callout callout-warn\"><strong>人工复核警告：</strong>本计算书由软件自动生成，节点几何、连接构造、螺栓群受力、焊缝有效长度、材料强度与规范适用性均需由注册结构工程师及专业负责人结合施工图、现场条件和项目审图要求进行人工复核。未经人工复核签署，不得直接作为施工制造或工程验收依据。</div>");
            sb.AppendLine("<footer class=\"report-footer\">");
            sb.AppendLine($"  <span>SteelStructureSuite 钢结构深化计算书与复核引擎</span>");
            sb.AppendLine($"  <span>节点编号：{H(safeInput.ConnectionId)} · 生成时间：{reportTime.ToString("yyyy-MM-dd HH:mm:ss", Inv)}</span>");
            sb.AppendLine("</footer>");

            sb.AppendLine("</div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            return sb.ToString();
        }

        /// <summary>生成全项目多节点批量汇总计算书与复核报告（Markdown 格式）</summary>
        public static string GenerateBatchMarkdownReport(
            string projectTitle,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items)
        {
            string title = string.IsNullOrWhiteSpace(projectTitle) ? "钢结构节点深化工程项目" : projectTitle.Trim();
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> safeItems =
                items ?? new List<(ConnectionDesignInput, ConnectionCalculationResult, ConnectionReviewResult)>();

            BatchAggregateStats stats = ComputeBatchStats(safeItems);
            DateTime nowLocal = DateTime.Now;

            var sb = new StringBuilder(32768);
            sb.AppendLine($"# {title} — 钢结构节点批量计算与规范复核汇总报告");
            sb.AppendLine();
            sb.AppendLine("| 项目汇总指标 | 数值 | 项目汇总指标 | 数值 |");
            sb.AppendLine("| :--- | :--- | :--- | :--- |");
            sb.AppendLine($"| **项目名称** | {MdCell(title)} | **生成时间** | {nowLocal.ToString("yyyy-MM-dd HH:mm:ss", Inv)} |");
            sb.AppendLine($"| **节点总数** | **{stats.NodeCount}** 个 | **总体状态** | **{GetSeverityBadgeMarkdown(stats.OverallStatus)}** |");
            sb.AppendLine($"| **节点状态分布** | 通过 {stats.PassNodeCount} / 警告 {stats.WarningNodeCount} / 不通过 {stats.FailNodeCount} | **全项目最大应力比** | **{Fmt(stats.MaxUtilizationRatio, "F3")}**（{MdCell(stats.ControllingNodeId)}） |");
            sb.AppendLine($"| **全项目钢板总重** | **{Fmt(stats.TotalPlateWeightKg, "F2")} kg** | **全项目螺栓总重** | **{Fmt(stats.TotalBoltWeightKg, "F2")} kg**（合计 **{Fmt(stats.TotalPlateWeightKg + stats.TotalBoltWeightKg, "F2")} kg**） |");
            sb.AppendLine();

            // --- 一、全项目节点汇总总览表 ---
            sb.AppendLine("## 一、全项目节点汇总总览表");
            sb.AppendLine();
            if (safeItems.Count == 0)
            {
                sb.AppendLine("_当前批量报告未包含任何节点数据。_");
                sb.AppendLine();
                return sb.ToString();
            }

            sb.AppendLine("| 序号 | 节点编号 | 节点名称 | 节点类型 | 最大应力比 η_max | 复核(通/警/否) | 钢板总重 (kg) | 螺栓总重 (kg) | 总体状态 |");
            sb.AppendLine("| :---: | :--- | :--- | :--- | :---: | :---: | :---: | :---: | :---: |");
            for (int i = 0; i < safeItems.Count; i++)
            {
                (ConnectionDesignInput inp, ConnectionCalculationResult calc, ConnectionReviewResult rev) = NormalizeTuple(safeItems[i], i + 1);
                CheckSeverity st = ResolveOverallStatus(calc, rev);
                double pKg = GetTotalPlateWeight(calc);
                double bKg = GetTotalBoltWeight(calc);
                sb.AppendLine(
                    $"| {i + 1} | `{MdCell(inp.ConnectionId)}` | {MdCell(inp.NodeLabel)} | {MdCell(GetConnectionTypeName(inp.ConnectionType))} | **{Fmt(calc.MaxUtilizationRatio, "F3")}** | {rev.PassCount} / {rev.WarningCount} / {rev.FailCount} | {Fmt(pKg, "F2")} | {Fmt(bKg, "F2")} | {GetSeverityBadgeMarkdown(st)} |");
            }
            sb.AppendLine(
                $"| **合计** | **{stats.NodeCount} 个节点** | - | - | **{Fmt(stats.MaxUtilizationRatio, "F3")}** | **{stats.TotalReviewPass} / {stats.TotalReviewWarning} / {stats.TotalReviewFail}** | **{Fmt(stats.TotalPlateWeightKg, "F2")}** | **{Fmt(stats.TotalBoltWeightKg, "F2")}** | **{GetSeverityBadgeMarkdown(stats.OverallStatus)}** |");
            sb.AppendLine();

            // --- 二、全项目材料总汇总 ---
            sb.AppendLine("## 二、全项目材料总汇总");
            sb.AppendLine();

            IList<PlateSummaryGroup> plateSummary = BuildProjectPlateSummary(safeItems);
            IList<BoltSummaryGroup> boltSummary = BuildProjectBoltSummary(safeItems);

            sb.AppendLine("### 2.1 全项目钢板按材质与板厚汇总");
            sb.AppendLine();
            if (plateSummary.Count > 0)
            {
                sb.AppendLine("| 材质 | 板厚 t (mm) | 零件总数 (件) | 净重合计 (kg) | 毛重合计 (kg) |");
                sb.AppendLine("| :---: | :---: | :---: | :---: | :---: |");
                int sumQty = 0;
                double sumNet = 0.0;
                double sumGross = 0.0;
                foreach (PlateSummaryGroup g in plateSummary)
                {
                    sumQty += g.Quantity;
                    sumNet += g.NetWeightKg;
                    sumGross += g.GrossWeightKg;
                    sb.AppendLine($"| {GetSteelGradeName(g.SteelGrade)} | {Fmt(g.ThicknessMm, "0.#")} | {g.Quantity} | {Fmt(g.NetWeightKg, "F2")} | {Fmt(g.GrossWeightKg, "F2")} |");
                }
                sb.AppendLine($"| **合计** | - | **{sumQty}** | **{Fmt(sumNet, "F2")}** | **{Fmt(stats.TotalPlateWeightKg, "F2")}** |");
            }
            else
            {
                sb.AppendLine("_暂无钢板材料汇总数据。_");
            }
            sb.AppendLine();

            sb.AppendLine("### 2.2 全项目高强螺栓与锚栓汇总");
            sb.AppendLine();
            if (boltSummary.Count > 0)
            {
                sb.AppendLine("| 规格 | 执行标准 | 性能等级 | 公称长度 L (mm) | 总数量 (套) | 总重 (kg) |");
                sb.AppendLine("| :--- | :--- | :---: | :---: | :---: | :---: |");
                int sumBQty = 0;
                foreach (BoltSummaryGroup g in boltSummary)
                {
                    sumBQty += g.Quantity;
                    sb.AppendLine($"| `{MdCell(g.Specification)}` | {MdCell(g.Standard)} | {GetBoltGradeName(g.Grade)} | {g.LengthMm} | {g.Quantity} | {Fmt(g.TotalWeightKg, "F2")} |");
                }
                sb.AppendLine($"| **合计** | - | - | - | **{sumBQty}** | **{Fmt(stats.TotalBoltWeightKg, "F2")}** |");
            }
            else
            {
                sb.AppendLine("_暂无螺栓 / 锚栓材料汇总数据。_");
            }
            sb.AppendLine();
            sb.AppendLine($"**全项目材料总计**：钢板 **{Fmt(stats.TotalPlateWeightKg, "F2")} kg** + 螺栓/锚栓 **{Fmt(stats.TotalBoltWeightKg, "F2")} kg** = **{Fmt(stats.TotalPlateWeightKg + stats.TotalBoltWeightKg, "F2")} kg**。");
            sb.AppendLine();

            // --- 三、各节点核心验算与复核摘要 ---
            sb.AppendLine("## 三、各节点核心验算与复核摘要");
            sb.AppendLine();
            for (int i = 0; i < safeItems.Count; i++)
            {
                (ConnectionDesignInput inp, ConnectionCalculationResult calc, ConnectionReviewResult rev) = NormalizeTuple(safeItems[i], i + 1);
                CheckSeverity st = ResolveOverallStatus(calc, rev);
                IList<CalculationStep> keySteps = SelectKeyStepsForSummary(calc);
                IList<ReviewFinding> issueFindings = SelectIssueFindings(rev);

                sb.AppendLine($"### 3.{i + 1} `{MdCell(inp.ConnectionId)}` {MdCell(inp.NodeLabel)}（{GetSeverityBadgeMarkdown(st)}）");
                sb.AppendLine();
                sb.AppendLine($"- **节点类型**：{GetConnectionTypeName(inp.ConnectionType)} ｜ **主构件**：{FormatSectionShort(inp.MainSection, inp.MainSteelGrade)} ｜ **次构件**：{FormatSectionShort(inp.SecondarySection, inp.SecondarySteelGrade)}");
                sb.AppendLine($"- **设计内力**：V = {Fmt(inp.ShearKn, "F2")} kN，M = {Fmt(inp.MomentKnM, "F2")} kN·m，N = {Fmt(inp.AxialKn, "F2")} kN ｜ **最大应力比**：η_max = **{Fmt(calc.MaxUtilizationRatio, "F3")}**");
                sb.AppendLine($"- **材料重量**：钢板 {Fmt(GetTotalPlateWeight(calc), "F2")} kg + 螺栓 {Fmt(GetTotalBoltWeight(calc), "F2")} kg = {Fmt(GetTotalPlateWeight(calc) + GetTotalBoltWeight(calc), "F2")} kg");
                sb.AppendLine();

                if (keySteps.Count > 0)
                {
                    sb.AppendLine("**核心力学控制验算项**：");
                    sb.AppendLine();
                    sb.AppendLine("| 编号 | 计算项 | 规范条款 | 效应 / 承载力 | 应力比 η | 结论 |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :---: | :---: |");
                    foreach (CalculationStep s in keySteps)
                    {
                        sb.AppendLine($"| `{MdCell(s.StepId)}` | {MdCell(s.Name)} | {MdCell(s.ClauseReference)} | {MdCell(FormatDemandCapacity(s))} | **{Fmt(s.UtilizationRatio, "F3")}** | {GetSeverityBadgeMarkdown(s.Status)} |");
                    }
                    sb.AppendLine();
                }

                if (issueFindings.Count > 0)
                {
                    sb.AppendLine($"**规范复核重点意见（共 {issueFindings.Count} 项警告/不通过）**：");
                    sb.AppendLine();
                    sb.AppendLine("| 编号 | 审查域 | 审查项 | 规范条款 | 实测值 | 规范要求 | 结论 | 整改建议 |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :---: | :--- |");
                    foreach (ReviewFinding f in issueFindings)
                    {
                        sb.AppendLine($"| `{MdCell(f.FindingId)}` | {MdCell(f.Domain)} | {MdCell(f.Title)} | {MdCell(f.CodeClause)} | {MdCell(f.ActualValue)} | {MdCell(f.RequiredValue)} | {GetSeverityBadgeMarkdown(f.Severity)} | {MdCell(string.IsNullOrWhiteSpace(f.Recommendation) ? "-" : f.Recommendation)} |");
                    }
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine($"- **规范复核结果**：全部 **{rev.PassCount}** 项构造与规范审查均通过，无警告或不通过项。");
                    sb.AppendLine();
                }
            }

            // --- 四、项目总审签章栏 ---
            sb.AppendLine("## 四、项目总审签章栏");
            sb.AppendLine();
            sb.AppendLine("| 签署角色 | 姓名 / 印章 | 签署日期 |");
            sb.AppendLine("| :---: | :--- | :--- |");
            sb.AppendLine($"| **设计汇总** | ________________________ | {nowLocal.ToString("yyyy-MM-dd", Inv)} |");
            sb.AppendLine("| **专业复核** | ________________________ | ____年__月__日 |");
            sb.AppendLine("| **项目审定** | ________________________ | ____年__月__日 |");
            sb.AppendLine();

            return sb.ToString();
        }

        /// <summary>生成全项目多节点批量汇总计算书与复核报告（HTML5 + A4 打印优化）</summary>
        public static string GenerateBatchHtmlReport(
            string projectTitle,
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items)
        {
            string title = string.IsNullOrWhiteSpace(projectTitle) ? "钢结构节点深化工程项目" : projectTitle.Trim();
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> safeItems =
                items ?? new List<(ConnectionDesignInput, ConnectionCalculationResult, ConnectionReviewResult)>();

            BatchAggregateStats stats = ComputeBatchStats(safeItems);
            IList<PlateSummaryGroup> plateSummary = BuildProjectPlateSummary(safeItems);
            IList<BoltSummaryGroup> boltSummary = BuildProjectBoltSummary(safeItems);
            DateTime nowLocal = DateTime.Now;

            var sb = new StringBuilder(49152);
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"zh-CN\">");
            sb.AppendLine("<head>");
            sb.AppendLine("<meta charset=\"UTF-8\" />");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\" />");
            sb.AppendLine($"<title>{H(title)} - 钢结构节点批量计算与复核汇总报告</title>");
            sb.AppendLine("<style>");
            sb.AppendLine(GetSharedCss());
            sb.AppendLine("</style>");
            sb.AppendLine("</head>");
            sb.AppendLine("<body>");
            sb.AppendLine("<div class=\"report-sheet\">");

            // --- 项目封面 / 抬头 ---
            sb.AppendLine("<header class=\"report-header\">");
            sb.AppendLine("  <div class=\"header-top\">");
            sb.AppendLine("    <div>");
            sb.AppendLine("      <div class=\"doc-tag\">钢结构项目节点批量计算与规范复核汇总报告 · BATCH PROJECT SUMMARY</div>");
            sb.AppendLine($"      <h1 class=\"doc-title\">{H(title)}</h1>");
            sb.AppendLine($"      <div class=\"doc-subtitle\">共汇总 <strong>{stats.NodeCount}</strong> 个深化节点 ｜ 生成时间：{nowLocal.ToString("yyyy-MM-dd HH:mm:ss", Inv)}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"header-status\">");
            sb.AppendLine($"      {RenderStatusBadgeHtml(stats.OverallStatus, large: true)}");
            sb.AppendLine($"      <div class=\"eta-hero\">全项目 &eta;<sub>max</sub> = <strong>{Fmt(stats.MaxUtilizationRatio, "F3")}</strong></div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");

            sb.AppendLine("  <div class=\"kpi-strip\">");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">节点合格率</div>");
            double passRate = stats.NodeCount > 0 ? (100.0 * stats.PassNodeCount / stats.NodeCount) : 0.0;
            sb.AppendLine($"      <div class=\"kpi-value\">{Fmt(passRate, "F1")}<span class=\"kpi-unit\">%</span></div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">通过 {stats.PassNodeCount} · 警告 {stats.WarningNodeCount} · 不通过 {stats.FailNodeCount}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">全项目最大应力比</div>");
            sb.AppendLine($"      <div class=\"kpi-value {GetUtilizationCssClass(stats.MaxUtilizationRatio, stats.OverallStatus)}\">{Fmt(stats.MaxUtilizationRatio, "F3")}</div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">控制节点：{H(stats.ControllingNodeId)}</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">全项目钢板总重</div>");
            sb.AppendLine($"      <div class=\"kpi-value\">{Fmt(stats.TotalPlateWeightKg, "F2")} <span class=\"kpi-unit\">kg</span></div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">共 {plateSummary.Count} 类材质/板厚规格</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("    <div class=\"kpi-card\">");
            sb.AppendLine("      <div class=\"kpi-label\">全项目螺栓总重</div>");
            sb.AppendLine($"      <div class=\"kpi-value\">{Fmt(stats.TotalBoltWeightKg, "F2")} <span class=\"kpi-unit\">kg</span></div>");
            sb.AppendLine($"      <div class=\"kpi-sub\">材料总计 {Fmt(stats.TotalPlateWeightKg + stats.TotalBoltWeightKg, "F2")} kg</div>");
            sb.AppendLine("    </div>");
            sb.AppendLine("  </div>");
            sb.AppendLine("</header>");

            // --- 一、全项目节点汇总总览表 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">一、全项目节点汇总总览表</h2>");
            if (safeItems.Count == 0)
            {
                sb.AppendLine("  <div class=\"callout callout-info\">当前项目汇总未包含任何节点记录。</div>");
            }
            else
            {
                sb.AppendLine("  <table class=\"data-table\">");
                sb.AppendLine("    <thead>");
                sb.AppendLine("      <tr>");
                sb.AppendLine("        <th class=\"col-center\" style=\"width:44px;\">序号</th>");
                sb.AppendLine("        <th style=\"width:88px;\">节点编号</th>");
                sb.AppendLine("        <th>节点名称</th>");
                sb.AppendLine("        <th style=\"width:150px;\">节点类型</th>");
                sb.AppendLine("        <th style=\"width:124px;\">最大应力比 &eta;<sub>max</sub></th>");
                sb.AppendLine("        <th class=\"col-center\" style=\"width:110px;\">复核(通/警/否)</th>");
                sb.AppendLine("        <th class=\"col-right\" style=\"width:88px;\">钢板总重(kg)</th>");
                sb.AppendLine("        <th class=\"col-right\" style=\"width:88px;\">螺栓总重(kg)</th>");
                sb.AppendLine("        <th class=\"col-center\" style=\"width:72px;\">总体状态</th>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </thead>");
                sb.AppendLine("    <tbody>");
                for (int i = 0; i < safeItems.Count; i++)
                {
                    (ConnectionDesignInput inp, ConnectionCalculationResult calc, ConnectionReviewResult rev) = NormalizeTuple(safeItems[i], i + 1);
                    CheckSeverity st = ResolveOverallStatus(calc, rev);
                    double pKg = GetTotalPlateWeight(calc);
                    double bKg = GetTotalBoltWeight(calc);
                    string anchorId = $"node-{i + 1}";
                    string rowCls = st == CheckSeverity.Fail ? "row-fail" : (st == CheckSeverity.Warning ? "row-warn" : string.Empty);

                    sb.AppendLine($"      <tr class=\"{rowCls}\">");
                    sb.AppendLine($"        <td class=\"col-center\">{i + 1}</td>");
                    sb.AppendLine($"        <td><a class=\"node-link\" href=\"#{anchorId}\"><code class=\"code-inline\">{H(inp.ConnectionId)}</code></a></td>");
                    sb.AppendLine($"        <td><strong>{H(inp.NodeLabel)}</strong></td>");
                    sb.AppendLine($"        <td>{H(GetConnectionTypeName(inp.ConnectionType))}</td>");
                    sb.AppendLine($"        <td>{RenderUtilizationBarHtml(calc.MaxUtilizationRatio, calc.IsStrengthSafe ? CheckSeverity.Pass : CheckSeverity.Fail)}</td>");
                    sb.AppendLine($"        <td class=\"col-center num\"><span class=\"txt-pass\">{rev.PassCount}</span> / <span class=\"txt-warn\">{rev.WarningCount}</span> / <span class=\"txt-fail\">{rev.FailCount}</span></td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(pKg, "F2")}</td>");
                    sb.AppendLine($"        <td class=\"col-right num\">{Fmt(bKg, "F2")}</td>");
                    sb.AppendLine($"        <td class=\"col-center\">{RenderStatusBadgeHtml(st, large: false)}</td>");
                    sb.AppendLine("      </tr>");
                }
                sb.AppendLine("      <tr class=\"total-row\">");
                sb.AppendLine($"        <td colspan=\"4\"><strong>全项目合计（共 {stats.NodeCount} 个节点）</strong></td>");
                sb.AppendLine($"        <td class=\"num\"><strong>max = {Fmt(stats.MaxUtilizationRatio, "F3")}</strong></td>");
                sb.AppendLine($"        <td class=\"col-center num\"><strong>{stats.TotalReviewPass} / {stats.TotalReviewWarning} / {stats.TotalReviewFail}</strong></td>");
                sb.AppendLine($"        <td class=\"col-right num\"><strong>{Fmt(stats.TotalPlateWeightKg, "F2")}</strong></td>");
                sb.AppendLine($"        <td class=\"col-right num\"><strong>{Fmt(stats.TotalBoltWeightKg, "F2")}</strong></td>");
                sb.AppendLine($"        <td class=\"col-center\">{RenderStatusBadgeHtml(stats.OverallStatus, large: false)}</td>");
                sb.AppendLine("      </tr>");
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            sb.AppendLine("</section>");

            // --- 二、全项目材料总汇总 ---
            sb.AppendLine("<section class=\"report-section\">");
            sb.AppendLine("  <h2 class=\"section-title\">二、全项目材料总汇总</h2>");

            sb.AppendLine("  <h3 class=\"subsection-title\">2.1 全项目钢板按材质与板厚汇总</h3>");
            if (plateSummary.Count > 0)
            {
                sb.AppendLine("  <table class=\"data-table\">");
                sb.AppendLine("    <thead><tr><th class=\"col-center\">钢材材质</th><th class=\"col-right\">板厚 t (mm)</th><th class=\"col-center\">零件总数 (件)</th><th class=\"col-right\">净重合计 (kg)</th><th class=\"col-right\">毛重合计 (kg)</th></tr></thead>");
                sb.AppendLine("    <tbody>");
                int sumQty = 0;
                double sumNet = 0.0;
                foreach (PlateSummaryGroup g in plateSummary)
                {
                    sumQty += g.Quantity;
                    sumNet += g.NetWeightKg;
                    sb.AppendLine($"      <tr><td class=\"col-center\"><strong>{H(GetSteelGradeName(g.SteelGrade))}</strong></td><td class=\"col-right num\">{Fmt(g.ThicknessMm, "0.#")}</td><td class=\"col-center num\">{g.Quantity}</td><td class=\"col-right num\">{Fmt(g.NetWeightKg, "F2")}</td><td class=\"col-right num\">{Fmt(g.GrossWeightKg, "F2")}</td></tr>");
                }
                sb.AppendLine($"      <tr class=\"total-row\"><td colspan=\"2\"><strong>全项目钢板合计</strong></td><td class=\"col-center num\"><strong>{sumQty}</strong></td><td class=\"col-right num\"><strong>{Fmt(sumNet, "F2")}</strong></td><td class=\"col-right num\"><strong>{Fmt(stats.TotalPlateWeightKg, "F2")}</strong></td></tr>");
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            else
            {
                sb.AppendLine("  <p class=\"muted\">暂无钢板汇总数据。</p>");
            }

            sb.AppendLine("  <h3 class=\"subsection-title\">2.2 全项目高强螺栓与锚栓汇总</h3>");
            if (boltSummary.Count > 0)
            {
                sb.AppendLine("  <table class=\"data-table\">");
                sb.AppendLine("    <thead><tr><th>规格</th><th>执行标准</th><th class=\"col-center\">性能等级</th><th class=\"col-right\">公称长度 L (mm)</th><th class=\"col-center\">总数量 (套)</th><th class=\"col-right\">总重 (kg)</th></tr></thead>");
                sb.AppendLine("    <tbody>");
                int sumBQty = 0;
                foreach (BoltSummaryGroup g in boltSummary)
                {
                    sumBQty += g.Quantity;
                    sb.AppendLine($"      <tr><td><code class=\"code-inline\">{H(g.Specification)}</code></td><td>{H(g.Standard)}</td><td class=\"col-center\">{H(GetBoltGradeName(g.Grade))}</td><td class=\"col-right num\">{g.LengthMm}</td><td class=\"col-center num\">{g.Quantity}</td><td class=\"col-right num\">{Fmt(g.TotalWeightKg, "F2")}</td></tr>");
                }
                sb.AppendLine($"      <tr class=\"total-row\"><td colspan=\"4\"><strong>全项目紧固件合计</strong></td><td class=\"col-center num\"><strong>{sumBQty}</strong></td><td class=\"col-right num\"><strong>{Fmt(stats.TotalBoltWeightKg, "F2")}</strong></td></tr>");
                sb.AppendLine("    </tbody>");
                sb.AppendLine("  </table>");
            }
            else
            {
                sb.AppendLine("  <p class=\"muted\">暂无高强螺栓 / 锚栓汇总数据。</p>");
            }

            sb.AppendLine($"  <div class=\"bom-grand-total\">全项目节点材料总计：钢板 <strong>{Fmt(stats.TotalPlateWeightKg, "F2")} kg</strong> ＋ 螺栓/锚栓 <strong>{Fmt(stats.TotalBoltWeightKg, "F2")} kg</strong> ＝ <strong class=\"grand-num\">{Fmt(stats.TotalPlateWeightKg + stats.TotalBoltWeightKg, "F2")} kg</strong></div>");
            sb.AppendLine("</section>");

            // --- 三、各节点核心验算与复核摘要 ---
            if (safeItems.Count > 0)
            {
                sb.AppendLine("<section class=\"report-section\">");
                sb.AppendLine("  <h2 class=\"section-title\">三、各节点核心验算与复核摘要</h2>");
                for (int i = 0; i < safeItems.Count; i++)
                {
                    (ConnectionDesignInput inp, ConnectionCalculationResult calc, ConnectionReviewResult rev) = NormalizeTuple(safeItems[i], i + 1);
                    CheckSeverity st = ResolveOverallStatus(calc, rev);
                    IList<CalculationStep> keySteps = SelectKeyStepsForSummary(calc);
                    IList<ReviewFinding> issueFindings = SelectIssueFindings(rev);
                    double pKg = GetTotalPlateWeight(calc);
                    double bKg = GetTotalBoltWeight(calc);

                    sb.AppendLine($"  <article class=\"node-summary-card\" id=\"node-{i + 1}\">");
                    sb.AppendLine("    <div class=\"node-card-header\">");
                    sb.AppendLine($"      <div><span class=\"node-index\">#{i + 1}</span> <code class=\"code-inline\">{H(inp.ConnectionId)}</code> <strong>{H(inp.NodeLabel)}</strong> <span class=\"muted\">({H(GetConnectionTypeName(inp.ConnectionType))})</span></div>");
                    sb.AppendLine($"      <div>{RenderStatusBadgeHtml(st, large: false)} &nbsp; <span class=\"num\">&eta;<sub>max</sub> = <strong>{Fmt(calc.MaxUtilizationRatio, "F3")}</strong></span></div>");
                    sb.AppendLine("    </div>");

                    sb.AppendLine("    <div class=\"node-card-meta\">");
                    sb.AppendLine($"      <span><strong>主构件：</strong>{H(FormatSectionShort(inp.MainSection, inp.MainSteelGrade))}</span>");
                    sb.AppendLine($"      <span><strong>次构件：</strong>{H(FormatSectionShort(inp.SecondarySection, inp.SecondarySteelGrade))}</span>");
                    sb.AppendLine($"      <span><strong>内力：</strong>V={Fmt(inp.ShearKn, "F1")} kN, M={Fmt(inp.MomentKnM, "F1")} kN&middot;m, N={Fmt(inp.AxialKn, "F1")} kN</span>");
                    sb.AppendLine($"      <span><strong>用钢量：</strong>板 {Fmt(pKg, "F2")} kg + 栓 {Fmt(bKg, "F2")} kg</span>");
                    sb.AppendLine("    </div>");

                    if (keySteps.Count > 0)
                    {
                        sb.AppendLine("    <table class=\"data-table compact-table\">");
                        sb.AppendLine("      <thead><tr><th style=\"width:62px;\">编号</th><th>核心控制验算项</th><th style=\"width:120px;\">规范条款</th><th style=\"width:130px;\">效应 / 承载力</th><th style=\"width:116px;\">应力比 &eta;</th><th class=\"col-center\" style=\"width:64px;\">结论</th></tr></thead>");
                        sb.AppendLine("      <tbody>");
                        foreach (CalculationStep s in keySteps)
                        {
                            sb.AppendLine("        <tr>");
                            sb.AppendLine($"          <td><code class=\"code-inline\">{H(s.StepId)}</code></td>");
                            sb.AppendLine($"          <td>{H(s.Name)}</td>");
                            sb.AppendLine($"          <td><span class=\"clause-tag\">{H(s.ClauseReference)}</span></td>");
                            sb.AppendLine($"          <td class=\"num\">{H(FormatDemandCapacity(s))}</td>");
                            sb.AppendLine($"          <td>{RenderUtilizationBarHtml(s.UtilizationRatio, s.Status)}</td>");
                            sb.AppendLine($"          <td class=\"col-center\">{RenderStatusBadgeHtml(s.Status, large: false)}</td>");
                            sb.AppendLine("        </tr>");
                        }
                        sb.AppendLine("      </tbody>");
                        sb.AppendLine("    </table>");
                    }

                    if (issueFindings.Count > 0)
                    {
                        sb.AppendLine("    <table class=\"data-table compact-table\" style=\"margin-top:8px;\">");
                        sb.AppendLine("      <thead><tr><th style=\"width:62px;\">编号</th><th style=\"width:88px;\">审查域</th><th style=\"width:130px;\">异常审查项</th><th style=\"width:110px;\">规范条款</th><th style=\"width:110px;\">实测 / 要求</th><th class=\"col-center\" style=\"width:64px;\">结论</th><th>整改建议</th></tr></thead>");
                        sb.AppendLine("      <tbody>");
                        foreach (ReviewFinding f in issueFindings)
                        {
                            string rCls = f.Severity == CheckSeverity.Fail ? "row-fail" : "row-warn";
                            sb.AppendLine($"        <tr class=\"{rCls}\">");
                            sb.AppendLine($"          <td><code class=\"code-inline\">{H(f.FindingId)}</code></td>");
                            sb.AppendLine($"          <td>{H(f.Domain)}</td>");
                            sb.AppendLine($"          <td><strong>{H(f.Title)}</strong></td>");
                            sb.AppendLine($"          <td><span class=\"clause-tag\">{H(f.CodeClause)}</span></td>");
                            sb.AppendLine($"          <td class=\"num\">{H(f.ActualValue)} / {H(f.RequiredValue)}</td>");
                            sb.AppendLine($"          <td class=\"col-center\">{RenderStatusBadgeHtml(f.Severity, large: false)}</td>");
                            sb.AppendLine($"          <td>{H(string.IsNullOrWhiteSpace(f.Recommendation) ? "-" : f.Recommendation)}</td>");
                            sb.AppendLine("        </tr>");
                        }
                        sb.AppendLine("      </tbody>");
                        sb.AppendLine("    </table>");
                    }
                    else
                    {
                        sb.AppendLine($"    <div class=\"node-pass-note\">规范复核：全部 <strong>{rev.PassCount}</strong> 项构造与规范审查均通过，无警告或不通过意见。</div>");
                    }

                    sb.AppendLine("  </article>");
                }
                sb.AppendLine("</section>");
            }

            // --- 四、项目总审签章栏 ---
            sb.AppendLine("<section class=\"report-section signoff-box\">");
            sb.AppendLine("  <h2 class=\"section-title\">四、项目总审签章栏</h2>");
            sb.AppendLine("  <table class=\"signoff-table\">");
            sb.AppendLine("    <thead><tr><th style=\"width:16%;\">签署角色</th><th style=\"width:28%;\">责任人 / 签字</th><th style=\"width:24%;\">签署日期</th><th>审定说明</th></tr></thead>");
            sb.AppendLine("    <tbody>");
            sb.AppendLine($"      <tr><td class=\"col-center\"><strong>设计汇总</strong></td><td class=\"sign-line\"></td><td>{nowLocal.ToString("yyyy-MM-dd", Inv)}</td><td>全项目节点深化计算与汇总</td></tr>");
            sb.AppendLine("      <tr><td class=\"col-center\"><strong>专业复核</strong></td><td class=\"sign-line\"></td><td class=\"sign-line\"></td><td>节点承载力与规范构造复核</td></tr>");
            sb.AppendLine("      <tr><td class=\"col-center\"><strong>项目审定</strong></td><td class=\"sign-line\"></td><td class=\"sign-line\"></td><td>总工程师 / 专业负责人审定</td></tr>");
            sb.AppendLine("    </tbody>");
            sb.AppendLine("  </table>");
            sb.AppendLine("</section>");

            sb.AppendLine("  <div class=\"callout callout-warn\"><strong>人工复核警告：</strong>批量汇总结果由软件自动计算，需逐节点核对编号、型式、构件截面、连接板尺寸、螺栓与焊缝参数及规范条款，并由注册结构工程师及专业负责人人工复核后方可用于施工图或制造。</div>");
            sb.AppendLine("<footer class=\"report-footer\">");
            sb.AppendLine("  <span>SteelStructureSuite 钢结构深化计算书与复核引擎 · 批量项目汇总报告</span>");
            sb.AppendLine($"  <span>项目：{H(title)} · 生成时间：{nowLocal.ToString("yyyy-MM-dd HH:mm:ss", Inv)}</span>");
            sb.AppendLine("</footer>");

            sb.AppendLine("</div>");
            sb.AppendLine("</body>");
            sb.AppendLine("</html>");

            return sb.ToString();
        }

        // =====================================================================
        // 2. 内嵌自适应 SVG 钢板零件下料图生成器
        // =====================================================================

        /// <summary>生成符合国标工程制图规范的钢板零件下料矢量 SVG（白底 #FFFFFF + 工程蓝黑线 #1B365D + 分层尺寸标注 + 规范图签栏）</summary>
        public static string BuildPlatePartSvg(ConnectionPlatePart part)
        {
            if (part == null) return string.Empty;

            bool isCircular = string.Equals(part.ShapeKind, "CircularFlange", StringComparison.OrdinalIgnoreCase)
                || string.Equals(part.ShapeKind, "SphereNode", StringComparison.OrdinalIgnoreCase)
                || part.OuterDiameterMm > 1e-3;

            double outerDia = part.OuterDiameterMm > 1e-3
                ? part.OuterDiameterMm
                : Math.Max(part.WidthMm, part.LengthMm);
            double innerDia = part.InnerDiameterMm > 1e-3 ? Math.Min(part.InnerDiameterMm, outerDia * 0.92) : 0.0;
            double pcdDia = part.BoltCircleDiameterMm > 1e-3 ? part.BoltCircleDiameterMm : 0.0;

            bool hasPolygon = part.OutlinePolygon != null && part.OutlinePolygon.Count >= 3;
            double widthFallback = part.WidthMm > 0 ? part.WidthMm : (isCircular ? outerDia : 200.0);
            double lengthFallback = part.LengthMm > 0 ? part.LengthMm : (isCircular ? outerDia : 300.0);

            List<Point2D> outline;
            if (isCircular && !hasPolygon)
            {
                double rOut = outerDia * 0.5;
                outline = new List<Point2D>
                {
                    new Point2D(0.0, 0.0),
                    new Point2D(outerDia, 0.0),
                    new Point2D(outerDia, outerDia),
                    new Point2D(0.0, outerDia)
                };
            }
            else if (hasPolygon)
            {
                outline = part.OutlinePolygon;
            }
            else
            {
                outline = new List<Point2D>
                {
                    new Point2D(0.0, 0.0),
                    new Point2D(widthFallback, 0.0),
                    new Point2D(widthFallback, lengthFallback),
                    new Point2D(0.0, lengthFallback)
                };
            }

            double minX = outline.Min(p => p.X);
            double maxX = outline.Max(p => p.X);
            double minY = outline.Min(p => p.Y);
            double maxY = outline.Max(p => p.Y);

            List<BoltHole2D> holes = part.Holes ?? new List<BoltHole2D>();
            foreach (BoltHole2D hole in holes)
            {
                if (hole == null) continue;
                double r = (hole.DiameterMm > 0 ? hole.DiameterMm : 20.0) * 0.5;
                if (hole.X - r < minX) minX = hole.X - r;
                if (hole.X + r > maxX) maxX = hole.X + r;
                if (hole.Y - r < minY) minY = hole.Y - r;
                if (hole.Y + r > maxY) maxY = hole.Y + r;
            }

            double spanX = Math.Max(maxX - minX, 10.0);
            double spanY = Math.Max(maxY - minY, 10.0);

            // 固定 A4 友好工程画布，四周留足分层尺寸标注轨道与底部图签栏空间，彻底杜绝重叠
            double vbWidth = 820.0;
            double vbHeight = 560.0;

            double marginLeft = 110.0;
            double marginRight = 136.0;
            double marginTop = 88.0;
            double marginBottom = 114.0; // 为底部规范图签栏 (高度 56px) 与底部标注留足空间

            double availW = vbWidth - marginLeft - marginRight;
            double availH = vbHeight - marginTop - marginBottom;
            double scale = Math.Min(availW / spanX, availH / spanY);

            double drawW = spanX * scale;
            double drawH = spanY * scale;
            double originX = marginLeft + (availW - drawW) * 0.5;
            double originY = marginTop + (availH - drawH) * 0.5;

            Func<double, double> sx = x => originX + (x - minX) * scale;
            Func<double, double> sy = y => originY + (maxY - y) * scale; // 工程坐标系 Y 向上

            double plateLeft = sx(minX);
            double plateRight = sx(maxX);
            double plateTop = sy(maxY);
            double plateBottom = sy(minY);
            double midX = (plateLeft + plateRight) * 0.5;
            double midY = (plateTop + plateBottom) * 0.5;

            double displayWidth = part.WidthMm > 0 ? part.WidthMm : spanX;
            double displayLength = part.LengthMm > 0 ? part.LengthMm : spanY;
            string holeSpecSummary = BuildCompactHoleSpec(holes);
            string partNo = string.IsNullOrWhiteSpace(part.PartMark) ? "PL-1" : part.PartMark;
            string materialText = GetSteelGradeName(part.SteelGrade);
            int qty = Math.Max(1, part.Quantity);

            var svg = new StringBuilder(12288);
            svg.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {Fmt(vbWidth, "0")} {Fmt(vbHeight, "0")}\" class=\"plate-svg\" font-family=\"Segoe UI, Microsoft YaHei, PingFang SC, Arial, sans-serif\" role=\"img\" aria-label=\"{EscapeSvgText(partNo)} 钢板下料零件图\">");
            svg.AppendLine("  <defs>");
            svg.AppendLine("    <marker id=\"dimArrowStart\" markerWidth=\"7\" markerHeight=\"6\" refX=\"0\" refY=\"3\" orient=\"auto\">");
            svg.AppendLine("      <path d=\"M7,0.5 L0,3 L7,5.5 Z\" fill=\"#1B365D\" />");
            svg.AppendLine("    </marker>");
            svg.AppendLine("    <marker id=\"dimArrowEnd\" markerWidth=\"7\" markerHeight=\"6\" refX=\"7\" refY=\"3\" orient=\"auto\">");
            svg.AppendLine("      <path d=\"M0,0.5 L7,3 L0,5.5 Z\" fill=\"#1B365D\" />");
            svg.AppendLine("    </marker>");
            svg.AppendLine("  </defs>");

            // 1. 纯白图纸底板 (#FFFFFF) 与国标双线外图框 (#1B365D)
            svg.AppendLine($"  <rect x=\"0\" y=\"0\" width=\"{Fmt(vbWidth, "0")}\" height=\"{Fmt(vbHeight, "0")}\" fill=\"#FFFFFF\" />");
            svg.AppendLine($"  <rect x=\"6\" y=\"6\" width=\"{Fmt(vbWidth - 12, "0")}\" height=\"{Fmt(vbHeight - 12, "0")}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"1.6\" />");
            svg.AppendLine($"  <rect x=\"10\" y=\"10\" width=\"{Fmt(vbWidth - 20, "0")}\" height=\"{Fmt(vbHeight - 20, "0")}\" fill=\"none\" stroke=\"#1B365D\" stroke-width=\"0.6\" />");

            // 左上角简洁工程图注（单位与视图说明，不侵占绘图区）
            svg.AppendLine($"  <text x=\"20\" y=\"27\" font-size=\"10.5\" font-weight=\"700\" fill=\"#1B365D\">零件下料详图 · {EscapeSvgText(partNo)} ({EscapeSvgText(part.Role)})</text>");
            svg.AppendLine($"  <text x=\"{Fmt(vbWidth - 20, "0")}\" y=\"27\" text-anchor=\"end\" font-size=\"9.5\" fill=\"#1B365D\">单位：mm ｜ 比例自适应</text>");

            // 2. 钢板真实轮廓绘制（圆形法兰 / 节点板多边形 / 带切槽端板 / 标准矩形）
            svg.AppendLine("  <g class=\"svg-contour\">");
            if (isCircular)
            {
                double rOutPx = outerDia * 0.5 * scale;
                svg.AppendLine($"    <circle cx=\"{Fmt(midX, "F1")}\" cy=\"{Fmt(midY, "F1")}\" r=\"{Fmt(rOutPx, "F1")}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"2.2\" />");
                if (innerDia > 1e-3)
                {
                    double rInPx = innerDia * 0.5 * scale;
                    svg.AppendLine($"    <circle cx=\"{Fmt(midX, "F1")}\" cy=\"{Fmt(midY, "F1")}\" r=\"{Fmt(rInPx, "F1")}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"1.8\" />");
                }
                if (pcdDia > 1e-3)
                {
                    double rPcdPx = pcdDia * 0.5 * scale;
                    svg.AppendLine($"    <circle cx=\"{Fmt(midX, "F1")}\" cy=\"{Fmt(midY, "F1")}\" r=\"{Fmt(rPcdPx, "F1")}\" fill=\"none\" stroke=\"#1B365D\" stroke-width=\"0.85\" stroke-dasharray=\"8,3,2,3\" />");
                }
            }
            else
            {
                var ptsBuilder = new StringBuilder();
                for (int i = 0; i < outline.Count; i++)
                {
                    if (i > 0) ptsBuilder.Append(' ');
                    ptsBuilder.Append(Fmt(sx(outline[i].X), "F1"));
                    ptsBuilder.Append(',');
                    ptsBuilder.Append(Fmt(sy(outline[i].Y), "F1"));
                }
                svg.AppendLine($"    <polygon points=\"{ptsBuilder}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"2.2\" stroke-linejoin=\"miter\" />");

                // 内切槽 / 工艺开孔多边形（如带开孔/切槽端板）
                if (part.CutoutPolygon != null && part.CutoutPolygon.Count >= 3)
                {
                    var cutBuilder = new StringBuilder();
                    for (int i = 0; i < part.CutoutPolygon.Count; i++)
                    {
                        if (i > 0) cutBuilder.Append(' ');
                        cutBuilder.Append(Fmt(sx(part.CutoutPolygon[i].X), "F1"));
                        cutBuilder.Append(',');
                        cutBuilder.Append(Fmt(sy(part.CutoutPolygon[i].Y), "F1"));
                    }
                    svg.AppendLine($"    <polygon points=\"{cutBuilder}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"1.6\" stroke-linejoin=\"miter\" />");
                }
            }
            svg.AppendLine("  </g>");

            // 3. 零件对称中心点划线
            svg.AppendLine("  <g class=\"svg-centerlines\">");
            svg.AppendLine($"    <line x1=\"{Fmt(midX, "F1")}\" y1=\"{Fmt(plateTop - 8, "F1")}\" x2=\"{Fmt(midX, "F1")}\" y2=\"{Fmt(plateBottom + 8, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.65\" stroke-dasharray=\"10,3,2,3\" opacity=\"0.65\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(plateLeft - 8, "F1")}\" y1=\"{Fmt(midY, "F1")}\" x2=\"{Fmt(plateRight + 8, "F1")}\" y2=\"{Fmt(midY, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.65\" stroke-dasharray=\"10,3,2,3\" opacity=\"0.65\" />");
            svg.AppendLine("  </g>");

            // 4. 螺栓孔按真实坐标比例绘制 + 十字中心线（严禁示意点）
            svg.AppendLine("  <g class=\"svg-holes\">");
            for (int i = 0; i < holes.Count; i++)
            {
                BoltHole2D hole = holes[i];
                if (hole == null) continue;
                double cx = sx(hole.X);
                double cy = sy(hole.Y);
                double dia = hole.DiameterMm > 0 ? hole.DiameterMm : 20.0;
                double rPx = Clamp(dia * 0.5 * scale, 2.8, 28.0);
                double cross = rPx + 4.5;

                svg.AppendLine($"    <circle cx=\"{Fmt(cx, "F1")}\" cy=\"{Fmt(cy, "F1")}\" r=\"{Fmt(rPx, "F1")}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"1.45\" />");
                svg.AppendLine($"    <line x1=\"{Fmt(cx - cross, "F1")}\" y1=\"{Fmt(cy, "F1")}\" x2=\"{Fmt(cx + cross, "F1")}\" y2=\"{Fmt(cy, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.7\" />");
                svg.AppendLine($"    <line x1=\"{Fmt(cx, "F1")}\" y1=\"{Fmt(cy - cross, "F1")}\" x2=\"{Fmt(cx, "F1")}\" y2=\"{Fmt(cy + cross, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.7\" />");
            }
            svg.AppendLine("  </g>");

            // 5. 外侧分层尺寸标注（总宽、总长、边距、孔距、孔径、板厚，绝不重叠不穿文字）
            svg.AppendLine("  <g class=\"svg-dims\">");
            if (isCircular)
            {
                // 顶部分层：内层内径 / PCD，外层外径 ØD
                double dimTopOuterY = plateTop - 36.0;
                AppendHorizontalDimSvg(svg, plateLeft, plateRight, plateTop, dimTopOuterY, $"ØD = {Fmt(outerDia, "0.#")}");

                if (pcdDia > 1e-3)
                {
                    double rPcdPx = pcdDia * 0.5 * scale;
                    double dimTopInnerY = plateTop - 16.0;
                    AppendHorizontalDimSvg(svg, midX - rPcdPx, midX + rPcdPx, plateTop, dimTopInnerY, $"PCD = {Fmt(pcdDia, "0.#")}");
                }
                if (innerDia > 1e-3)
                {
                    double rInPx = innerDia * 0.5 * scale;
                    double dimRightInnerX = plateRight + 28.0;
                    AppendVerticalDimSvg(svg, midY - rInPx, midY + rInPx, plateRight, dimRightInnerX, $"Ød = {Fmt(innerDia, "0.#")}");
                }
                double dimRightOuterX = plateRight + 68.0;
                AppendVerticalDimSvg(svg, plateTop, plateBottom, plateRight, dimRightOuterX, $"ØD = {Fmt(outerDia, "0.#")}");
            }
            else
            {
                // 顶部内层：X 向边距/孔距链
                List<double> xCoords = ExtractDistinctSortedCoords(holes.Select(h => h.X), minX, maxX);
                if (xCoords.Count >= 3)
                {
                    double dimTopInnerY = plateTop - 18.0;
                    AppendHorizontalChainDimSvg(svg, xCoords, sx, plateTop, dimTopInnerY);
                }

                // 顶部外层：总宽 B
                double dimTopOuterY = plateTop - (xCoords.Count >= 3 ? 42.0 : 22.0);
                AppendHorizontalDimSvg(svg, plateLeft, plateRight, plateTop, dimTopOuterY, $"B = {Fmt(displayWidth, "0.#")}");

                // 右侧内层：Y 向端距/孔距链
                List<double> yCoords = ExtractDistinctSortedCoords(holes.Select(h => h.Y), minY, maxY);
                if (yCoords.Count >= 3)
                {
                    double dimRightInnerX = plateRight + 24.0;
                    AppendVerticalChainDimSvg(svg, yCoords, sy, plateRight, dimRightInnerX);
                }

                // 右侧外层：总长 L
                double dimRightOuterX = plateRight + (yCoords.Count >= 3 ? 66.0 : 28.0);
                AppendVerticalDimSvg(svg, plateTop, plateBottom, plateRight, dimRightOuterX, $"L = {Fmt(displayLength, "0.#")}");
            }

            // 左侧独立标注区：板厚 t=xx mm 与孔径规格（如 4-Ø22），与零件轮廓保持安全净距
            double noteBoxX = 20.0;
            double noteBoxY = Math.Max(46.0, plateTop + 6.0);
            svg.AppendLine($"    <rect x=\"{Fmt(noteBoxX, "F1")}\" y=\"{Fmt(noteBoxY, "F1")}\" width=\"82\" height=\"52\" rx=\"2\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"0.85\" />");
            svg.AppendLine($"    <text x=\"{Fmt(noteBoxX + 6, "F1")}\" y=\"{Fmt(noteBoxY + 16, "F1")}\" font-size=\"9.8\" font-weight=\"700\" fill=\"#1B365D\">t = {Fmt(part.ThicknessMm, "0.#")} mm</text>");
            svg.AppendLine($"    <line x1=\"{Fmt(noteBoxX + 4, "F1")}\" y1=\"{Fmt(noteBoxY + 23, "F1")}\" x2=\"{Fmt(noteBoxX + 78, "F1")}\" y2=\"{Fmt(noteBoxY + 23, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.55\" />");
            svg.AppendLine($"    <text x=\"{Fmt(noteBoxX + 6, "F1")}\" y=\"{Fmt(noteBoxY + 37, "F1")}\" font-size=\"9.2\" font-weight=\"600\" fill=\"#1B365D\">{EscapeSvgText(holeSpecSummary)}</text>");
            svg.AppendLine($"    <text x=\"{Fmt(noteBoxX + 6, "F1")}\" y=\"{Fmt(noteBoxY + 48, "F1")}\" font-size=\"8.2\" fill=\"#1B365D\">{EscapeSvgText(materialText)} · {qty}件</text>");
            svg.AppendLine("  </g>");

            // 6. 底部规范工程图签栏（Title Block：PartNo / Material / Quantity / ThicknessMm）
            double tbX = 16.0;
            double tbW = vbWidth - 32.0;
            double tbH = 48.0;
            double tbY = vbHeight - tbH - 14.0;
            double tbMidY = tbY + 20.0;
            double[] colX = { tbX, tbX + 118.0, tbX + 340.0, tbX + 455.0, tbX + 555.0, tbX + 660.0, tbX + tbW };

            svg.AppendLine("  <g class=\"svg-title-block\">");
            svg.AppendLine($"    <rect x=\"{Fmt(tbX, "F1")}\" y=\"{Fmt(tbY, "F1")}\" width=\"{Fmt(tbW, "F1")}\" height=\"{Fmt(tbH, "F1")}\" fill=\"#FFFFFF\" stroke=\"#1B365D\" stroke-width=\"1.4\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(tbX, "F1")}\" y1=\"{Fmt(tbMidY, "F1")}\" x2=\"{Fmt(tbX + tbW, "F1")}\" y2=\"{Fmt(tbMidY, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.85\" />");
            for (int c = 1; c < colX.Length - 1; c++)
            {
                svg.AppendLine($"    <line x1=\"{Fmt(colX[c], "F1")}\" y1=\"{Fmt(tbY, "F1")}\" x2=\"{Fmt(colX[c], "F1")}\" y2=\"{Fmt(tbY + tbH, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.85\" />");
            }

            string[] headers = { "零件号 (PartNo)", "零件名称", "材质 (Material)", "数量 (Qty)", "板厚 (Thickness)", "规格 / 净重" };
            string[] values =
            {
                partNo,
                TruncateSvgText(part.Role, 18),
                materialText,
                $"{qty} 件",
                $"t = {Fmt(part.ThicknessMm, "0.#")} mm",
                $"{Fmt(displayWidth, "0.#")}×{Fmt(displayLength, "0.#")} / {Fmt(part.NetWeightKg, "F2")} kg"
            };

            for (int c = 0; c < headers.Length; c++)
            {
                double cellCenter = (colX[c] + colX[c + 1]) * 0.5;
                svg.AppendLine($"    <text x=\"{Fmt(cellCenter, "F1")}\" y=\"{Fmt(tbY + 13.5, "F1")}\" text-anchor=\"middle\" font-size=\"8.8\" font-weight=\"600\" fill=\"#1B365D\">{EscapeSvgText(headers[c])}</text>");
                svg.AppendLine($"    <text x=\"{Fmt(cellCenter, "F1")}\" y=\"{Fmt(tbMidY + 18.5, "F1")}\" text-anchor=\"middle\" font-size=\"10.2\" font-weight=\"700\" fill=\"#1B365D\">{EscapeSvgText(values[c])}</text>");
            }
            svg.AppendLine("  </g>");
            svg.AppendLine("</svg>");

            return svg.ToString();
        }

        private static void AppendHorizontalDimSvg(StringBuilder svg, double x1, double x2, double refY, double dimY, string label)
        {
            double left = Math.Min(x1, x2);
            double right = Math.Max(x1, x2);
            double mid = (left + right) * 0.5;
            svg.AppendLine($"    <line x1=\"{Fmt(left, "F1")}\" y1=\"{Fmt(refY - 2, "F1")}\" x2=\"{Fmt(left, "F1")}\" y2=\"{Fmt(dimY - 4, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.75\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(right, "F1")}\" y1=\"{Fmt(refY - 2, "F1")}\" x2=\"{Fmt(right, "F1")}\" y2=\"{Fmt(dimY - 4, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.75\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(left, "F1")}\" y1=\"{Fmt(dimY, "F1")}\" x2=\"{Fmt(right, "F1")}\" y2=\"{Fmt(dimY, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.95\" marker-start=\"url(#dimArrowStart)\" marker-end=\"url(#dimArrowEnd)\" />");
            double boxW = Math.Max(46.0, label.Length * 6.4 + 10.0);
            svg.AppendLine($"    <rect x=\"{Fmt(mid - boxW * 0.5, "F1")}\" y=\"{Fmt(dimY - 8.5, "F1")}\" width=\"{Fmt(boxW, "F1")}\" height=\"13\" fill=\"#FFFFFF\" />");
            svg.AppendLine($"    <text x=\"{Fmt(mid, "F1")}\" y=\"{Fmt(dimY + 1.5, "F1")}\" text-anchor=\"middle\" font-size=\"9.8\" font-weight=\"700\" fill=\"#1B365D\">{EscapeSvgText(label)}</text>");
        }

        private static void AppendVerticalDimSvg(StringBuilder svg, double y1, double y2, double refX, double dimX, string label)
        {
            double top = Math.Min(y1, y2);
            double bot = Math.Max(y1, y2);
            double mid = (top + bot) * 0.5;
            svg.AppendLine($"    <line x1=\"{Fmt(refX + 2, "F1")}\" y1=\"{Fmt(top, "F1")}\" x2=\"{Fmt(dimX + 4, "F1")}\" y2=\"{Fmt(top, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.75\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(refX + 2, "F1")}\" y1=\"{Fmt(bot, "F1")}\" x2=\"{Fmt(dimX + 4, "F1")}\" y2=\"{Fmt(bot, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.75\" />");
            svg.AppendLine($"    <line x1=\"{Fmt(dimX, "F1")}\" y1=\"{Fmt(top, "F1")}\" x2=\"{Fmt(dimX, "F1")}\" y2=\"{Fmt(bot, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.95\" marker-start=\"url(#dimArrowStart)\" marker-end=\"url(#dimArrowEnd)\" />");
            double boxW = Math.Max(48.0, label.Length * 6.2 + 8.0);
            svg.AppendLine($"    <rect x=\"{Fmt(dimX + 5, "F1")}\" y=\"{Fmt(mid - 7, "F1")}\" width=\"{Fmt(boxW, "F1")}\" height=\"13\" fill=\"#FFFFFF\" />");
            svg.AppendLine($"    <text x=\"{Fmt(dimX + 8, "F1")}\" y=\"{Fmt(mid + 3, "F1")}\" font-size=\"9.8\" font-weight=\"700\" fill=\"#1B365D\">{EscapeSvgText(label)}</text>");
        }

        private static void AppendHorizontalChainDimSvg(StringBuilder svg, List<double> xCoords, Func<double, double> sx, double refY, double dimY)
        {
            // 若中间段过多或过密，合并显示首边距、中间总距与尾边距，保证文字绝不重叠
            List<double> pts = xCoords;
            if (pts.Count > 5)
            {
                pts = new List<double> { xCoords[0], xCoords[1], xCoords[xCoords.Count - 2], xCoords[xCoords.Count - 1] };
            }
            for (int i = 0; i < pts.Count; i++)
            {
                double px = sx(pts[i]);
                svg.AppendLine($"    <line x1=\"{Fmt(px, "F1")}\" y1=\"{Fmt(refY - 1, "F1")}\" x2=\"{Fmt(px, "F1")}\" y2=\"{Fmt(dimY - 3, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.65\" />");
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double p1 = sx(pts[i]);
                double p2 = sx(pts[i + 1]);
                double segMm = Math.Abs(pts[i + 1] - pts[i]);
                if (segMm < 1.0) continue;
                svg.AppendLine($"    <line x1=\"{Fmt(p1, "F1")}\" y1=\"{Fmt(dimY, "F1")}\" x2=\"{Fmt(p2, "F1")}\" y2=\"{Fmt(dimY, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.8\" />");
                if (Math.Abs(p2 - p1) >= 22.0)
                {
                    double mid = (p1 + p2) * 0.5;
                    string lbl = Fmt(segMm, "0.#");
                    double bw = Math.Max(22.0, lbl.Length * 5.8 + 6.0);
                    svg.AppendLine($"    <rect x=\"{Fmt(mid - bw * 0.5, "F1")}\" y=\"{Fmt(dimY - 7, "F1")}\" width=\"{Fmt(bw, "F1")}\" height=\"11\" fill=\"#FFFFFF\" />");
                    svg.AppendLine($"    <text x=\"{Fmt(mid, "F1")}\" y=\"{Fmt(dimY + 1.5, "F1")}\" text-anchor=\"middle\" font-size=\"8.6\" fill=\"#1B365D\">{EscapeSvgText(lbl)}</text>");
                }
            }
        }

        private static void AppendVerticalChainDimSvg(StringBuilder svg, List<double> yCoords, Func<double, double> sy, double refX, double dimX)
        {
            List<double> pts = yCoords;
            bool compressed = false;
            int innerSegCount = Math.Max(0, yCoords.Count - 3);
            if (pts.Count > 5)
            {
                compressed = true;
                pts = new List<double> { yCoords[0], yCoords[1], yCoords[yCoords.Count - 2], yCoords[yCoords.Count - 1] };
            }
            for (int i = 0; i < pts.Count; i++)
            {
                double py = sy(pts[i]);
                svg.AppendLine($"    <line x1=\"{Fmt(refX + 1, "F1")}\" y1=\"{Fmt(py, "F1")}\" x2=\"{Fmt(dimX + 3, "F1")}\" y2=\"{Fmt(py, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.65\" />");
            }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double p1 = sy(pts[i]);
                double p2 = sy(pts[i + 1]);
                double segMm = Math.Abs(pts[i + 1] - pts[i]);
                if (segMm < 1.0) continue;
                svg.AppendLine($"    <line x1=\"{Fmt(dimX, "F1")}\" y1=\"{Fmt(p1, "F1")}\" x2=\"{Fmt(dimX, "F1")}\" y2=\"{Fmt(p2, "F1")}\" stroke=\"#1B365D\" stroke-width=\"0.8\" />");
                if (Math.Abs(p2 - p1) >= 16.0)
                {
                    double mid = (p1 + p2) * 0.5;
                    string lbl = (compressed && i == 1 && innerSegCount > 1)
                        ? $"{innerSegCount}@{Fmt(segMm / innerSegCount, "0.#")}"
                        : Fmt(segMm, "0.#");
                    double bw = Math.Max(26.0, lbl.Length * 5.6 + 6.0);
                    svg.AppendLine($"    <rect x=\"{Fmt(dimX + 4, "F1")}\" y=\"{Fmt(mid - 6, "F1")}\" width=\"{Fmt(bw, "F1")}\" height=\"11\" fill=\"#FFFFFF\" />");
                    svg.AppendLine($"    <text x=\"{Fmt(dimX + 6, "F1")}\" y=\"{Fmt(mid + 2.5, "F1")}\" font-size=\"8.6\" fill=\"#1B365D\">{EscapeSvgText(lbl)}</text>");
                }
            }
        }

        private static List<double> ExtractDistinctSortedCoords(IEnumerable<double> holeCoords, double edgeMin, double edgeMax)
        {
            var raw = new List<double> { edgeMin, edgeMax };
            foreach (double v in holeCoords)
            {
                if (v > edgeMin + 1.0 && v < edgeMax - 1.0) raw.Add(v);
            }
            raw.Sort();
            var dedup = new List<double>();
            foreach (double v in raw)
            {
                if (dedup.Count == 0 || Math.Abs(v - dedup[dedup.Count - 1]) > 1.5)
                    dedup.Add(v);
            }
            return dedup;
        }

        private static string BuildCompactHoleSpec(List<BoltHole2D> holes)
        {
            if (holes == null || holes.Count == 0) return "无钻孔";
            var groups = holes
                .Where(h => h != null)
                .GroupBy(h => Math.Round(h.DiameterMm > 0 ? h.DiameterMm : 20.0, 1))
                .OrderByDescending(g => g.Count())
                .Select(g => $"{g.Count()}-Ø{Fmt(g.Key, "0.#")}")
                .ToList();
            return groups.Count == 0 ? "无钻孔" : string.Join(" ", groups.Take(2));
        }

                private static string EscapeSvgText(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }

private static string TruncateSvgText(string text, int maxChars)
        {
            if (string.IsNullOrEmpty(text)) return "-";
            return text.Length <= maxChars ? text : text.Substring(0, maxChars - 1) + "…";
        }

        // =====================================================================
        // 3. 参数表、规范依据、分组与汇总辅助方法
        // =====================================================================

        private sealed class CodeStandardItem
        {
            public string Code { get; set; }
            public string Title { get; set; }
            public string Scope { get; set; }
        }

        private static IList<CodeStandardItem> GetApplicableStandards(ConnectionDesignInput input)
        {
            var list = new List<CodeStandardItem>
            {
                new CodeStandardItem { Code = "GB 55006-2021", Title = "《钢结构通用规范》", Scope = "全文强制性条文：材料基本性能、连接安全等级、抗震构造与施工质量底线要求" },
                new CodeStandardItem { Code = "GB 50017-2017", Title = "《钢结构设计标准》", Scope = "钢材与螺栓/焊缝强度设计值、第11章连接计算与第12章节点构造、第17章抗震性能化设计" },
                new CodeStandardItem { Code = "GB 51022-2015", Title = "《门式刚架轻型房屋钢结构技术规范》", Scope = "外伸/平齐端板高强螺栓刚接、柱脚底板与锚栓计算及加劲肋构造" },
                new CodeStandardItem { Code = "JGJ 82-2011", Title = "《钢结构高强度螺栓连接技术规程》", Scope = "高强螺栓预拉力、摩擦面抗滑移系数、螺栓排列间距/边距及公称长度确定" },
                new CodeStandardItem { Code = "GB 50661-2011", Title = "《钢结构焊接规范》", Scope = "熔透焊缝与角焊缝焊脚尺寸、焊缝质量等级、焊接工艺孔与构造细节" },
                new CodeStandardItem { Code = "16G519", Title = "《多、高层民用建筑钢结构节点构造详图》", Scope = "梁柱刚接、栓焊混合连接、主次梁铰接切角、支撑节点板与梁拼接标准构造" },
                new CodeStandardItem { Code = "T/CSCS 015-2021", Title = "《钢结构连接节点设计规程》", Scope = "钢结构典型连接节点细部承载力复核、撬力效应与节点域补强校核" }
            };

            if (input.SeismicIntensity > 0)
            {
                list.Add(new CodeStandardItem
                {
                    Code = "GB 50011-2010",
                    Title = "《建筑抗震设计规范》（2016年版）",
                    Scope = $"抗震设防烈度 {input.SeismicIntensity} 度下的节点承载力抗震调整系数 γRE 与强连接弱构件构造复核"
                });
            }

            if (input.ConnectionType == ConnectionType.SpaceGridSphereNode)
            {
                list.Add(new CodeStandardItem
                {
                    Code = "JGJ 7-2010",
                    Title = "《空间网格结构技术规程》",
                    Scope = "网架螺栓球与焊接空心球节点受拉/受压承载力与杆件防碰撞构造校核"
                });
            }
            if (input.ConnectionType == ConnectionType.EmbeddedAnchorPlate)
            {
                list.Add(new CodeStandardItem
                {
                    Code = "JGJ 145-2013",
                    Title = "《混凝土结构后锚固技术规程》",
                    Scope = "预埋件、化学锚栓及后扩底锚栓抗拉/抗剪与混凝土锥体破坏验算"
                });
            }
            if (input.ConnectionType == ConnectionType.ColumnBaseEncased
                || input.ConnectionType == ConnectionType.ColumnBaseEmbedded
                || input.ConnectionType == ConnectionType.BeamColumnRbsDogbone
                || input.ConnectionType == ConnectionType.BraceBrbConnection)
            {
                list.Add(new CodeStandardItem
                {
                    Code = "JGJ 99-2015",
                    Title = "《高层民用建筑钢结构技术规程》",
                    Scope = "外包式/埋入式柱脚、狗骨式削弱节点及屈曲约束支撑节点抗震构造与计算"
                });
            }

            if (input.ConnectionType == ConnectionType.ColumnBasePlate
                || input.ConnectionType == ConnectionType.ColumnBasePinned
                || input.ConnectionType == ConnectionType.ColumnBaseEncased
                || input.ConnectionType == ConnectionType.ColumnBaseSocket
                || input.ConnectionType == ConnectionType.ColumnBaseShearKey
                || input.ConnectionType == ConnectionType.ColumnBaseEmbedded
                || input.ConnectionType == ConnectionType.EmbeddedAnchorPlate
                || input.BoltKind == BoltConnectionKind.AnchorBolt)
            {
                list.Add(new CodeStandardItem
                {
                    Code = "GB 50010-2010",
                    Title = "《混凝土结构设计规范》（2015年版）",
                    Scope = $"基础混凝土（{input.ConcreteGrade}）局部受压承载力与地脚锚栓锚固深度校核"
                });
                list.Add(new CodeStandardItem
                {
                    Code = "GB/T 799-2020",
                    Title = "《地脚螺栓》",
                    Scope = "柱脚锚栓规格、孔径及理论重量标准"
                });
            }
            else
            {
                list.Add(new CodeStandardItem
                {
                    Code = "GB/T 1228-2006",
                    Title = "《钢结构用高强度大六角头螺栓》",
                    Scope = "高强螺栓连接副尺寸规格、扳手施工空间与重量参数"
                });
            }

            return list;
        }

        private static List<(string Category, string Name, string Value, string Note)> BuildBasicParameterRows(
            ConnectionDesignInput input,
            ConnectionCalculationResult calc)
        {
            var rows = new List<(string, string, string, string)>();

            SectionProfile mainSec = input.MainSection;
            SectionProfile secSec = input.SecondarySection;

            rows.Add(("构件截面", "主构件截面与材质",
                FormatSectionDetail(mainSec, input.MainSteelGrade),
                mainSec != null ? $"{mainSec.ShapeDisplayName}，A={Fmt(mainSec.AreaCm2, "F2")} cm²，米重 {Fmt(mainSec.UnitWeightKgPerM, "F2")} kg/m" : "-"));

            rows.Add(("构件截面", "次构件截面与材质",
                FormatSectionDetail(secSec, input.SecondarySteelGrade),
                secSec != null ? $"{secSec.ShapeDisplayName}，A={Fmt(secSec.AreaCm2, "F2")} cm²，米重 {Fmt(secSec.UnitWeightKgPerM, "F2")} kg/m" : "-"));

            rows.Add(("构件截面", "主/次构件轴线夹角",
                $"{Fmt(input.IntersectionAngleDeg, "0.#")}°",
                Math.Abs(input.IntersectionAngleDeg - 90.0) < 0.01 ? "正交连接" : "斜交连接"));

            rows.Add(("设计条件", "抗震设防烈度",
                input.SeismicIntensity > 0 ? $"{input.SeismicIntensity} 度抗震设防" : "非抗震设防",
                $"结构重要性系数 γ0 = {Fmt(input.ImportanceFactorGamma0, "F2")}，承载力抗震调整系数 γRE = {Fmt(input.SeismicFactorGammaRE, "F2")}"));

            rows.Add(("连接板件", "主连接板规格与材质",
                $"{GetSteelGradeName(input.PlateSteelGrade)}，t={Fmt(input.PlateThicknessMm, "0.#")} mm，{Fmt(input.PlateWidthMm, "0.#")}×{Fmt(input.PlateHeightMm, "0.#")} mm",
                BuildPlateFeatureNote(input)));

            if (input.ConnectionType == ConnectionType.ColumnBasePlate)
            {
                rows.Add(("基础与锚栓", "基础混凝土与尺寸",
                    $"{input.ConcreteGrade}，基础台面 {Fmt(input.FoundationWidthMm, "0.#")}×{Fmt(input.FoundationLengthMm, "0.#")} mm",
                    $"锚栓 {input.AnchorBoltCount}-M{input.AnchorBoltDiameterMm}（{GetBoltGradeName(input.AnchorBoltGrade)}），埋深 {Fmt(input.AnchorEmbedDepthMm, "0.#")} mm"));
                if (input.HasShearKey)
                {
                    rows.Add(("基础与锚栓", "柱脚抗剪键",
                        $"设置抗剪键，高 {Fmt(input.ShearKeyHeightMm, "0.#")} mm，厚 {Fmt(input.ShearKeyThicknessMm, "0.#")} mm",
                        "承担柱脚水平剪力"));
                }
            }
            else
            {
                string boltLayout = $"{input.BoltRows} 行 × {input.BoltColumns} 列（共 {input.BoltRows * input.BoltColumns} 套），M{input.BoltDiameterMm}";
                string boltSpecNote = $"间距 p={Fmt(input.BoltPitchMm, "0.#")} mm，横向距 g={Fmt(input.BoltGaugeMm, "0.#")} mm，边距 e1={Fmt(input.EdgeDistanceMm, "0.#")} mm，端距 e2={Fmt(input.EndDistanceMm, "0.#")} mm";
                rows.Add(("螺栓连接", "螺栓类型与性能等级",
                    $"{GetBoltKindName(input.BoltKind)} · {GetBoltGradeName(input.BoltGrade)}",
                    $"摩擦面：{GetSurfaceTreatmentName(input.SurfaceTreatment)}，传力面数 nf={input.FrictionFacesCount}"));
                rows.Add(("螺栓连接", "螺栓排列与公称长度",
                    calc.RecommendedBoltLengthMm > 0 ? $"{boltLayout}，推荐 L={calc.RecommendedBoltLengthMm} mm" : boltLayout,
                    boltSpecNote + (input.IsShearedEdge ? "（剪切边）" : "（轧制/焰切边）")));
            }

            if (input.ConnectionType == ConnectionType.BeamSpliceBolted)
            {
                rows.Add(("拼接板件", "翼缘拼接板参数",
                    $"t={Fmt(input.FlangeSplicePlateThicknessMm, "0.#")} mm，{Fmt(input.FlangeSplicePlateWidthMm, "0.#")}×{Fmt(input.FlangeSplicePlateLengthMm, "0.#")} mm",
                    $"翼缘每侧螺栓 {input.FlangeBoltRowsPerSide} 行 × {input.FlangeBoltColumns} 列"));
            }

            rows.Add(("焊缝与细部", "焊材与焊缝质量等级",
                $"{GetWeldElectrodeName(input.WeldElectrode)} 焊条 · {GetWeldQualityGradeName(input.WeldQualityGrade)}",
                $"翼缘：{(input.IsFlangeFullPenetrationWeld ? "全熔透对接焊缝" : $"角焊缝 hf={Fmt(input.FlangeFilletLegMm, "0.#")} mm")}；腹板角焊缝 hf={Fmt(input.WebFilletLegMm, "0.#")} mm；工艺孔 R={Fmt(input.WeldAccessHoleRadiusMm, "0.#")} mm"));

            if (input.HasColumnWebStiffener || input.HasEndPlateStiffener)
            {
                var stiffParts = new List<string>();
                if (input.HasColumnWebStiffener) stiffParts.Add($"柱腹板水平加劲肋 t={Fmt(input.ColumnStiffenerThicknessMm, "0.#")} mm");
                if (input.HasEndPlateStiffener) stiffParts.Add($"端板/底板三角加劲肋 t={Fmt(input.EndPlateStiffenerThicknessMm, "0.#")} mm");
                rows.Add(("焊缝与细部", "加劲肋配置",
                    string.Join("；", stiffParts),
                    $"加劲肋角焊缝焊脚 hf={Fmt(input.StiffenerFilletLegMm, "0.#")} mm"));
            }

            if (input.HasTopCope || input.HasBottomCope)
            {
                var copeParts = new List<string>();
                if (input.HasTopCope) copeParts.Add($"上翼缘切角 {Fmt(input.TopCopeLengthMm, "0.#")}×{Fmt(input.TopCopeDepthMm, "0.#")} mm");
                if (input.HasBottomCope) copeParts.Add($"下翼缘切角 {Fmt(input.BottomCopeLengthMm, "0.#")}×{Fmt(input.BottomCopeDepthMm, "0.#")} mm");
                rows.Add(("焊缝与细部", "次梁翼缘切角（Cope）",
                    string.Join("；", copeParts),
                    $"切角转角圆弧半径 R={Fmt(input.CopeFilletRadiusMm, "0.#")} mm，端部安装间隙 {Fmt(input.EndClearanceMm, "0.#")} mm"));
            }

            return rows;
        }

        private static string BuildPlateFeatureNote(ConnectionDesignInput input)
        {
            if (input.ConnectionType == ConnectionType.BeamColumnEndPlateMoment)
            {
                return input.IsExtendedEndPlate
                    ? $"外伸端板（上伸出 {Fmt(input.EndPlateTopExtensionMm, "0.#")} mm，下伸出 {Fmt(input.EndPlateBottomExtensionMm, "0.#")} mm）"
                    : "平齐端板";
            }
            if (input.ConnectionType == ConnectionType.BeamToBeamShearPlate)
            {
                return $"主次梁端部安装间隙 {Fmt(input.EndClearanceMm, "0.#")} mm";
            }
            return "主传力连接板";
        }

        private static void AppendMarkdownBasicParameters(
            StringBuilder sb,
            ConnectionDesignInput input,
            ConnectionCalculationResult calc)
        {
            foreach (var row in BuildBasicParameterRows(input, calc))
            {
                sb.AppendLine($"| {MdCell(row.Category)} | {MdCell(row.Name)} | {MdCell(row.Value)} | {MdCell(row.Note)} |");
            }
        }

        private static void AppendHtmlBasicParameters(
            StringBuilder sb,
            ConnectionDesignInput input,
            ConnectionCalculationResult calc)
        {
            foreach (var row in BuildBasicParameterRows(input, calc))
            {
                sb.AppendLine($"      <tr><td><strong>{H(row.Category)}</strong></td><td>{H(row.Name)}</td><td class=\"num\">{H(row.Value)}</td><td>{H(row.Note)}</td></tr>");
            }
        }

        private static IList<IGrouping<string, CalculationStep>> GroupStepsByCategory(IList<CalculationStep> steps)
        {
            return steps
                .GroupBy(s => string.IsNullOrWhiteSpace(s.Category) ? "综合承载力验算" : s.Category.Trim())
                .ToList();
        }

        private static IList<IGrouping<string, ReviewFinding>> GroupFindingsByDomain(IList<ReviewFinding> findings)
        {
            return findings
                .GroupBy(f => string.IsNullOrWhiteSpace(f.Domain) ? "通用构造复核" : f.Domain.Trim())
                .ToList();
        }

        private static CalculationStep FindControllingStep(ConnectionCalculationResult calc)
        {
            if (calc?.Steps == null || calc.Steps.Count == 0) return null;
            return calc.Steps
                .OrderByDescending(s => s.UtilizationRatio)
                .FirstOrDefault();
        }

        private static IList<CalculationStep> SelectKeyStepsForSummary(ConnectionCalculationResult calc)
        {
            if (calc?.Steps == null || calc.Steps.Count == 0) return new List<CalculationStep>();

            // 保留全部不通过/警告项，并补充应力比最高的前 4 项作为控制工况
            var selected = new List<CalculationStep>();
            var seen = new HashSet<CalculationStep>();

            foreach (CalculationStep s in calc.Steps.Where(x => x.Status != CheckSeverity.Pass).OrderByDescending(x => x.UtilizationRatio))
            {
                if (seen.Add(s)) selected.Add(s);
            }

            foreach (CalculationStep s in calc.Steps.OrderByDescending(x => x.UtilizationRatio))
            {
                if (selected.Count >= 5) break;
                if (seen.Add(s)) selected.Add(s);
            }

            return selected;
        }

        private static IList<ReviewFinding> SelectIssueFindings(ConnectionReviewResult rev)
        {
            if (rev?.Findings == null || rev.Findings.Count == 0) return new List<ReviewFinding>();
            return rev.Findings
                .Where(f => f.Severity != CheckSeverity.Pass)
                .OrderByDescending(f => f.Severity)
                .ToList();
        }

        private static CheckSeverity ResolveOverallStatus(ConnectionCalculationResult calc, ConnectionReviewResult review)
        {
            CheckSeverity calcSeverity = CheckSeverity.Pass;
            if (calc != null)
            {
                if (!calc.IsStrengthSafe || calc.MaxUtilizationRatio > 1.0 + 1e-6 ||
                    (calc.Steps != null && calc.Steps.Any(s => s.Status == CheckSeverity.Fail)))
                {
                    calcSeverity = CheckSeverity.Fail;
                }
                else if (calc.MaxUtilizationRatio > 0.90 ||
                         (calc.Steps != null && calc.Steps.Any(s => s.Status == CheckSeverity.Warning)))
                {
                    calcSeverity = CheckSeverity.Warning;
                }
            }

            CheckSeverity revSeverity = review != null ? review.OverallStatus : CheckSeverity.Pass;
            if (review != null && review.FailCount > 0) revSeverity = CheckSeverity.Fail;
            else if (review != null && review.WarningCount > 0 && revSeverity == CheckSeverity.Pass) revSeverity = CheckSeverity.Warning;

            return (CheckSeverity)Math.Max((int)calcSeverity, (int)revSeverity);
        }

        private static DateTime ResolveReportLocalTime(ConnectionCalculationResult calc, ConnectionReviewResult review)
        {
            DateTime utc = DateTime.UtcNow;
            if (review != null && review.ReviewedAtUtc.Year > 2000) utc = review.ReviewedAtUtc;
            else if (calc != null && calc.CalculatedAtUtc.Year > 2000) utc = calc.CalculatedAtUtc;
            return utc.Kind == DateTimeKind.Utc ? utc.ToLocalTime() : utc;
        }

        private static double GetTotalPlateWeight(ConnectionCalculationResult calc)
        {
            if (calc == null) return 0.0;
            if (calc.TotalPlateWeightKg > 0) return calc.TotalPlateWeightKg;
            if (calc.PlateParts == null || calc.PlateParts.Count == 0) return 0.0;
            return calc.PlateParts.Sum(p => p.GrossWeightKg > 0 ? p.GrossWeightKg : p.NetWeightKg);
        }

        private static double GetTotalBoltWeight(ConnectionCalculationResult calc)
        {
            if (calc == null) return 0.0;
            if (calc.TotalBoltWeightKg > 0) return calc.TotalBoltWeightKg;
            if (calc.BoltBillItems == null || calc.BoltBillItems.Count == 0) return 0.0;
            return calc.BoltBillItems.Sum(b => b.TotalWeightKg);
        }

        private static string BuildFinalConclusionText(
            ConnectionDesignInput input,
            ConnectionCalculationResult calc,
            ConnectionReviewResult review,
            CheckSeverity overall)
        {
            switch (overall)
            {
                case CheckSeverity.Pass:
                    return $"节点 {input.ConnectionId}（{GetConnectionTypeName(input.ConnectionType)}）承载力验算与深化构造复核全部满足现行国标规范要求，最大应力比 η_max = {Fmt(calc.MaxUtilizationRatio, "F3")} ≤ 1.000，同意按本深化计算书出图加工。";
                case CheckSeverity.Warning:
                    return $"节点 {input.ConnectionId} 承载力基本满足要求（η_max = {Fmt(calc.MaxUtilizationRatio, "F3")}），但存在 {review.WarningCount} 项规范构造/富裕度警告意见，请设计人员结合第四章审查建议复核优化后再行出图。";
                default:
                    return $"节点 {input.ConnectionId} 存在承载力超限（η_max = {Fmt(calc.MaxUtilizationRatio, "F3")}）或 {review.FailCount} 项不满足规范强制构造要求，严禁直接出图施工，请依据第三、四章逐项整改后重新验算复核。";
            }
        }

        // =====================================================================
        // 4. 批量汇总数据结构与聚合逻辑
        // =====================================================================

        private sealed class BatchAggregateStats
        {
            public int NodeCount { get; set; }
            public int PassNodeCount { get; set; }
            public int WarningNodeCount { get; set; }
            public int FailNodeCount { get; set; }
            public int TotalReviewPass { get; set; }
            public int TotalReviewWarning { get; set; }
            public int TotalReviewFail { get; set; }
            public double MaxUtilizationRatio { get; set; }
            public string ControllingNodeId { get; set; } = "-";
            public double TotalPlateWeightKg { get; set; }
            public double TotalBoltWeightKg { get; set; }
            public CheckSeverity OverallStatus { get; set; } = CheckSeverity.Pass;
        }

        private sealed class PlateSummaryGroup
        {
            public SteelGrade SteelGrade { get; set; }
            public double ThicknessMm { get; set; }
            public int Quantity { get; set; }
            public double NetWeightKg { get; set; }
            public double GrossWeightKg { get; set; }
        }

        private sealed class BoltSummaryGroup
        {
            public string Specification { get; set; }
            public string Standard { get; set; }
            public BoltGrade Grade { get; set; }
            public int LengthMm { get; set; }
            public int Quantity { get; set; }
            public double TotalWeightKg { get; set; }
        }

        private static (ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review) NormalizeTuple(
            (ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review) item,
            int fallbackIndex)
        {
            ConnectionDesignInput inp = item.Input ?? item.Calc?.Input ?? new ConnectionDesignInput { ConnectionId = $"JD-{fallbackIndex:00}" };
            ConnectionCalculationResult calc = item.Calc ?? new ConnectionCalculationResult { Input = inp };
            ConnectionReviewResult rev = item.Review ?? new ConnectionReviewResult { ConnectionId = inp.ConnectionId };
            return (inp, calc, rev);
        }

        private static BatchAggregateStats ComputeBatchStats(
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items)
        {
            var stats = new BatchAggregateStats { NodeCount = items.Count };
            for (int i = 0; i < items.Count; i++)
            {
                (ConnectionDesignInput inp, ConnectionCalculationResult calc, ConnectionReviewResult rev) = NormalizeTuple(items[i], i + 1);
                CheckSeverity st = ResolveOverallStatus(calc, rev);

                if (st == CheckSeverity.Pass) stats.PassNodeCount++;
                else if (st == CheckSeverity.Warning) stats.WarningNodeCount++;
                else stats.FailNodeCount++;

                stats.TotalReviewPass += rev.PassCount;
                stats.TotalReviewWarning += rev.WarningCount;
                stats.TotalReviewFail += rev.FailCount;

                if (calc.MaxUtilizationRatio >= stats.MaxUtilizationRatio)
                {
                    stats.MaxUtilizationRatio = calc.MaxUtilizationRatio;
                    stats.ControllingNodeId = inp.ConnectionId;
                }

                stats.TotalPlateWeightKg += GetTotalPlateWeight(calc);
                stats.TotalBoltWeightKg += GetTotalBoltWeight(calc);
            }

            if (stats.FailNodeCount > 0) stats.OverallStatus = CheckSeverity.Fail;
            else if (stats.WarningNodeCount > 0) stats.OverallStatus = CheckSeverity.Warning;
            else stats.OverallStatus = CheckSeverity.Pass;

            return stats;
        }

        private static IList<PlateSummaryGroup> BuildProjectPlateSummary(
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items)
        {
            var map = new Dictionary<string, PlateSummaryGroup>();
            foreach (var item in items)
            {
                if (item.Calc?.PlateParts == null) continue;
                foreach (ConnectionPlatePart p in item.Calc.PlateParts)
                {
                    double tRounded = Math.Round(p.ThicknessMm, 1);
                    string key = $"{p.SteelGrade}|{Fmt(tRounded, "0.0")}";
                    PlateSummaryGroup grp;
                    if (!map.TryGetValue(key, out grp))
                    {
                        grp = new PlateSummaryGroup { SteelGrade = p.SteelGrade, ThicknessMm = tRounded };
                        map[key] = grp;
                    }
                    grp.Quantity += Math.Max(1, p.Quantity);
                    grp.NetWeightKg += p.NetWeightKg;
                    grp.GrossWeightKg += p.GrossWeightKg;
                }
            }

            return map.Values
                .OrderBy(g => g.SteelGrade)
                .ThenBy(g => g.ThicknessMm)
                .ToList();
        }

        private static IList<BoltSummaryGroup> BuildProjectBoltSummary(
            IList<(ConnectionDesignInput Input, ConnectionCalculationResult Calc, ConnectionReviewResult Review)> items)
        {
            var map = new Dictionary<string, BoltSummaryGroup>();
            foreach (var item in items)
            {
                if (item.Calc?.BoltBillItems == null) continue;
                foreach (ConnectionBoltBillItem b in item.Calc.BoltBillItems)
                {
                    string spec = b.Specification ?? $"M{b.DiameterMm}";
                    string std = b.Standard ?? string.Empty;
                    string key = $"{spec}|{std}|{b.Grade}|{b.LengthMm}";
                    BoltSummaryGroup grp;
                    if (!map.TryGetValue(key, out grp))
                    {
                        grp = new BoltSummaryGroup
                        {
                            Specification = spec,
                            Standard = std,
                            Grade = b.Grade,
                            LengthMm = b.LengthMm
                        };
                        map[key] = grp;
                    }
                    grp.Quantity += b.Quantity;
                    grp.TotalWeightKg += b.TotalWeightKg;
                }
            }

            return map.Values
                .OrderBy(g => g.Specification, StringComparer.OrdinalIgnoreCase)
                .ThenBy(g => g.LengthMm)
                .ToList();
        }

        // =====================================================================
        // 5. 枚举中文翻译、HTML 渲染片段与格式化工具
        // =====================================================================

        private static string GetConnectionTypeName(ConnectionType type)
        {
            switch (type)
            {
                case ConnectionType.BeamColumnEndPlateMoment: return "梁-柱端板高强螺栓刚接";
                case ConnectionType.BeamColumnWeldedBoltedMoment: return "梁-柱栓焊混合刚接";
                case ConnectionType.BeamToBeamShearPlate: return "主次梁剪力板铰接";
                case ConnectionType.BraceGussetPlate: return "支撑节点板连接";
                case ConnectionType.BeamSpliceBolted: return "梁现场高强螺栓拼接";
                case ConnectionType.ColumnBasePlate: return "外露式柱脚底板与锚栓连接";
                case ConnectionType.BeamColumnDoubleAngleShear: return "梁-柱双角钢高强螺栓铰接";
                case ConnectionType.ColumnSpliceBolted: return "钢柱现场高强螺栓拼接";
                case ConnectionType.PortalFrameRidgeEndPlate: return "门式刚架屋脊双坡外伸端板拼接";
                case ConnectionType.CantileverCorbelBracket: return "钢柱悬臂牛腿托座节点";
                case ConnectionType.TubularKTJointWelded: return "圆管/方管相贯焊接 K/T 管节点";
                case ConnectionType.ColumnBaseEmbedded: return "埋入式钢柱脚节点";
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

        private static string GetBoltKindName(BoltConnectionKind kind)
        {
            switch (kind)
            {
                case BoltConnectionKind.HighStrengthFriction: return "高强螺栓摩擦型连接";
                case BoltConnectionKind.HighStrengthBearing: return "高强螺栓承压型连接";
                case BoltConnectionKind.OrdinaryBolt: return "普通螺栓连接";
                case BoltConnectionKind.AnchorBolt: return "柱脚锚栓连接";
                default: return kind.ToString();
            }
        }

        private static string GetBoltGradeName(BoltGrade grade)
        {
            switch (grade)
            {
                case BoltGrade.Grade10_9S: return "10.9S";
                case BoltGrade.Grade8_8S: return "8.8S";
                case BoltGrade.Grade4_6: return "4.6 级";
                case BoltGrade.Grade4_8: return "4.8 级";
                case BoltGrade.Grade8_8: return "8.8 级";
                case BoltGrade.AnchorQ235: return "Q235 锚栓";
                case BoltGrade.AnchorQ355: return "Q355 锚栓";
                default: return grade.ToString();
            }
        }

        private static string GetSteelGradeName(SteelGrade grade)
        {
            switch (grade)
            {
                case SteelGrade.Q235: return "Q235B";
                case SteelGrade.Q355: return "Q355B";
                case SteelGrade.Q390: return "Q390B";
                case SteelGrade.Q420: return "Q420B";
                case SteelGrade.Q460: return "Q460C";
                default: return grade.ToString();
            }
        }

        private static string GetWeldElectrodeName(WeldElectrode electrode)
        {
            switch (electrode)
            {
                case WeldElectrode.E43: return "E43 系列";
                case WeldElectrode.E50: return "E50 系列";
                case WeldElectrode.E55: return "E55 系列";
                default: return electrode.ToString();
            }
        }

        private static string GetWeldQualityGradeName(WeldQualityGrade grade)
        {
            switch (grade)
            {
                case WeldQualityGrade.Grade1: return "一级焊缝";
                case WeldQualityGrade.Grade2: return "二级焊缝";
                case WeldQualityGrade.Grade3: return "三级焊缝";
                default: return grade.ToString();
            }
        }

        private static string GetSurfaceTreatmentName(SurfaceTreatment surface)
        {
            switch (surface)
            {
                case SurfaceTreatment.Sandblasted: return "喷砂（丸）处理";
                case SurfaceTreatment.SandblastedZincRich: return "喷砂（丸）后涂无机富锌漆";
                case SurfaceTreatment.SandblastedRust: return "喷砂（丸）后生赤锈";
                case SurfaceTreatment.WireBrushed: return "钢丝刷清除浮锈/干净轧制表面";
                default: return surface.ToString();
            }
        }

        private static string GetAxialStateText(double axialKn)
        {
            if (Math.Abs(axialKn) < 1e-4) return "无轴力（纯弯剪）";
            return axialKn > 0 ? "受拉（正值）" : "受压（负值）";
        }

        private static string FormatSectionDetail(SectionProfile sec, SteelGrade grade)
        {
            if (sec == null) return $"- ({GetSteelGradeName(grade)})";
            return $"{sec.Name}（{GetSteelGradeName(grade)}，{Fmt(sec.H, "0.#")}×{Fmt(sec.B, "0.#")}×{Fmt(sec.Tw, "0.#")}×{Fmt(sec.Tf, "0.#")} mm）";
        }

        private static string FormatSectionShort(SectionProfile sec, SteelGrade grade)
        {
            if (sec == null) return GetSteelGradeName(grade);
            return $"{sec.Name} ({GetSteelGradeName(grade)})";
        }

        private static string FormatDemandCapacity(CalculationStep step)
        {
            if (step == null) return "-";
            string unit = string.IsNullOrWhiteSpace(step.Unit) ? string.Empty : " " + step.Unit.Trim();
            return $"{Fmt(step.DemandValue, "F2")} / {Fmt(step.CapacityValue, "F2")}{unit}";
        }

        private static string GetSeverityBadgeMarkdown(CheckSeverity status)
        {
            switch (status)
            {
                case CheckSeverity.Pass: return "✅ 通过";
                case CheckSeverity.Warning: return "⚠️ 警告";
                case CheckSeverity.Fail: return "❌ 不通过";
                default: return status.ToString();
            }
        }

        private static string RenderStatusBadgeHtml(CheckSeverity status, bool large)
        {
            string sizeCls = large ? "badge-lg" : "badge-sm";
            switch (status)
            {
                case CheckSeverity.Pass:
                    return $"<span class=\"badge badge-pass {sizeCls}\">通过</span>";
                case CheckSeverity.Warning:
                    return $"<span class=\"badge badge-warn {sizeCls}\">警告</span>";
                case CheckSeverity.Fail:
                    return $"<span class=\"badge badge-fail {sizeCls}\">不通过</span>";
                default:
                    return $"<span class=\"badge {sizeCls}\">{H(status.ToString())}</span>";
            }
        }

        private static string RenderUtilizationBarHtml(double eta, CheckSeverity status)
        {
            double pct = Clamp(eta * 100.0, 0.0, 100.0);
            string barCls = GetUtilizationBarCssClass(eta, status);
            string txtCls = GetUtilizationCssClass(eta, status);
            return
                $"<div class=\"eta-cell\">" +
                $"<span class=\"eta-num {txtCls}\">{Fmt(eta, "F3")}</span>" +
                $"<div class=\"eta-track\"><div class=\"eta-fill {barCls}\" style=\"width:{Fmt(pct, "F1")}%;\"></div></div>" +
                $"</div>";
        }

        private static string GetUtilizationCssClass(double eta, CheckSeverity status)
        {
            if (status == CheckSeverity.Fail || eta > 1.0 + 1e-6) return "txt-fail";
            if (status == CheckSeverity.Warning || eta > 0.85) return "txt-warn";
            return "txt-pass";
        }

        private static string GetUtilizationBarCssClass(double eta, CheckSeverity status)
        {
            if (status == CheckSeverity.Fail || eta > 1.0 + 1e-6) return "bar-fail";
            if (status == CheckSeverity.Warning || eta > 0.85) return "bar-warn";
            return "bar-pass";
        }

        private static string GetCalloutCssClass(CheckSeverity status)
        {
            switch (status)
            {
                case CheckSeverity.Pass: return "callout-pass";
                case CheckSeverity.Warning: return "callout-warn";
                default: return "callout-fail";
            }
        }

        private static string H(string text)
        {
            return WebUtility.HtmlEncode(text ?? string.Empty);
        }

        private static string MdCell(string text)
        {
            if (string.IsNullOrEmpty(text)) return "-";
            return text
                .Replace("\r\n", " ")
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Replace("|", "\\|")
                .Trim();
        }

        private static string Fmt(double value, string format)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return "-";
            return value.ToString(format, Inv);
        }

        private static double Clamp(double value, double min, double max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        // =====================================================================
        // 6. 专业工程计算书内置 CSS（含 A4 打印优化 @media print）
        // =====================================================================

        private static string GetSharedCss()
        {
            return @"
* { box-sizing: border-box; }
html, body {
  margin: 0;
  padding: 0;
  background: #EEF2F7;
  color: #1E293B;
  font-family: 'Microsoft YaHei', 'PingFang SC', 'Noto Sans SC', 'Hiragino Sans GB', 'SimHei', sans-serif;
  font-size: 13px;
  line-height: 1.55;
  -webkit-font-smoothing: antialiased;
}
.report-sheet {
  max-width: 1060px;
  margin: 22px auto;
  background: #FFFFFF;
  padding: 28px 34px 32px 34px;
  border-radius: 6px;
  box-shadow: 0 4px 20px rgba(15, 23, 42, 0.08);
  border: 1px solid #D8E0EA;
}
.report-header {
  border-bottom: 2.5px solid #1B365D;
  padding-bottom: 16px;
  margin-bottom: 20px;
}
.header-top {
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 18px;
  margin-bottom: 14px;
}
.doc-tag {
  font-size: 11px;
  letter-spacing: 0.6px;
  color: #475569;
  font-weight: 600;
  margin-bottom: 4px;
}
.doc-title {
  margin: 0;
  font-size: 22px;
  color: #1B365D;
  font-weight: 700;
  line-height: 1.3;
}
.doc-subtitle {
  margin-top: 5px;
  font-size: 13px;
  color: #334155;
}
.header-status {
  text-align: right;
  flex-shrink: 0;
}
.eta-hero {
  margin-top: 6px;
  font-size: 13px;
  color: #334155;
  font-variant-numeric: tabular-nums;
}
.meta-grid {
  width: 100%;
  border-collapse: collapse;
  margin-bottom: 14px;
  font-size: 12.5px;
}
.meta-grid th, .meta-grid td {
  border: 1px solid #D8E0EA;
  padding: 6px 10px;
  text-align: left;
}
.meta-grid th {
  background: #F4F7FB;
  color: #1B365D;
  font-weight: 600;
  width: 11%;
  white-space: nowrap;
}
.meta-grid td {
  width: 22.3%;
}
.kpi-strip {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: 10px;
}
.kpi-card {
  background: #F8FAFC;
  border: 1px solid #D8E0EA;
  border-top: 3px solid #2B547E;
  border-radius: 4px;
  padding: 9px 12px;
}
.kpi-label {
  font-size: 11.5px;
  color: #64748B;
  font-weight: 600;
}
.kpi-value {
  font-size: 19px;
  font-weight: 700;
  color: #0F172A;
  margin: 2px 0;
  font-variant-numeric: tabular-nums;
}
.kpi-unit {
  font-size: 12px;
  font-weight: 500;
  color: #64748B;
}
.kpi-sub {
  font-size: 11px;
  color: #475569;
  white-space: nowrap;
  overflow: hidden;
  text-overflow: ellipsis;
}
.report-section {
  margin-top: 22px;
}
.section-title {
  font-size: 15.5px;
  font-weight: 700;
  color: #1B365D;
  margin: 0 0 10px 0;
  padding: 5px 10px;
  background: #F1F5F9;
  border-left: 4px solid #1B365D;
  border-radius: 0 3px 3px 0;
}
.subsection-title {
  font-size: 13.5px;
  font-weight: 700;
  color: #2B547E;
  margin: 14px 0 7px 0;
}
.data-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 12px;
  margin-bottom: 10px;
}
.data-table thead th {
  background: #EEF3F8;
  color: #1B365D;
  font-weight: 700;
  text-align: left;
  padding: 7px 8px;
  border: 1px solid #CBD5E1;
  white-space: nowrap;
}
.data-table tbody td, .data-table tbody th {
  padding: 6px 8px;
  border: 1px solid #D8E0EA;
  vertical-align: middle;
  word-break: break-word;
}
.data-table tbody tr:nth-child(even) {
  background: #FAFCFF;
}
.two-col-kv tbody th {
  background: #F6F9FC;
  color: #334155;
  font-weight: 600;
  text-align: left;
}
.compact-table thead th, .compact-table tbody td {
  padding: 5px 7px;
  font-size: 11.5px;
}
.total-row td {
  background: #EEF3F8 !important;
  border-top: 1.5px solid #94A3B8;
  color: #0F172A;
}
.row-fail td { background: #FFF5F5 !important; }
.row-warn td { background: #FFFBEB !important; }
.col-center { text-align: center !important; }
.col-right { text-align: right !important; }
.num {
  font-family: 'Cascadia Code', 'Consolas', 'SFMono-Regular', Menlo, monospace;
  font-variant-numeric: tabular-nums;
}
.formula-cell, .sub-cell {
  font-family: 'Cascadia Code', 'Consolas', 'SFMono-Regular', Menlo, monospace;
  font-size: 11.5px;
  color: #1E293B;
}
.code-inline {
  font-family: 'Cascadia Code', 'Consolas', 'SFMono-Regular', Menlo, monospace;
  font-size: 11.5px;
  background: #F1F5F9;
  color: #1B365D;
  padding: 1px 5px;
  border-radius: 3px;
  border: 1px solid #E2E8F0;
}
.clause-tag {
  display: inline-block;
  font-size: 11px;
  color: #1E40AF;
  background: #EFF6FF;
  border: 1px solid #BFDBFE;
  border-radius: 3px;
  padding: 1px 5px;
  white-space: nowrap;
}
.cell-note {
  font-size: 11px;
  color: #64748B;
  margin-top: 2px;
}
.muted { color: #64748B; }
.badge {
  display: inline-block;
  font-weight: 700;
  border-radius: 4px;
  white-space: nowrap;
  border: 1px solid transparent;
}
.badge-sm { font-size: 11px; padding: 2px 7px; }
.badge-lg { font-size: 14px; padding: 5px 14px; letter-spacing: 1px; }
.badge-pass { background: #DCFCE7; color: #166534; border-color: #86EFAC; }
.badge-warn { background: #FEF3C7; color: #92400E; border-color: #FCD34D; }
.badge-fail { background: #FEE2E2; color: #991B1B; border-color: #FCA5A5; }
.txt-pass { color: #15803D; font-weight: 700; }
.txt-warn { color: #B45309; font-weight: 700; }
.txt-fail { color: #B91C1C; font-weight: 700; }
.eta-cell {
  display: flex;
  flex-direction: column;
  gap: 3px;
}
.eta-num {
  font-family: 'Cascadia Code', 'Consolas', monospace;
  font-size: 11.5px;
}
.eta-track {
  width: 100%;
  height: 7px;
  background: #E2E8F0;
  border-radius: 4px;
  overflow: hidden;
}
.eta-fill {
  height: 100%;
  border-radius: 4px;
}
.bar-pass { background: #16A34A; }
.bar-warn { background: #D97706; }
.bar-fail { background: #DC2626; }
.callout {
  padding: 9px 12px;
  border-radius: 4px;
  margin-bottom: 12px;
  font-size: 12.5px;
  border: 1px solid #CBD5E1;
  border-left-width: 4px;
}
.callout-pass { background: #F0FDF4; border-color: #BBF7D0; border-left-color: #16A34A; }
.callout-warn { background: #FFFBEB; border-color: #FDE68A; border-left-color: #D97706; }
.callout-fail { background: #FEF2F2; border-color: #FECACA; border-left-color: #DC2626; }
.callout-info { background: #F8FAFC; border-color: #CBD5E1; border-left-color: #2B547E; }
.svg-container {
  background: #FFFFFF;
  border: 1px solid #CBD5E1;
  border-radius: 4px;
  padding: 8px;
  margin-bottom: 10px;
}
.plate-svg {
  width: 100%;
  height: auto;
  display: block;
}
.bom-grand-total {
  background: #F1F5F9;
  border: 1px solid #CBD5E1;
  border-radius: 4px;
  padding: 9px 14px;
  text-align: right;
  font-size: 13px;
  color: #1E293B;
}
.grand-num {
  font-size: 15px;
  color: #1B365D;
}
.signoff-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 12.5px;
}
.signoff-table th, .signoff-table td {
  border: 1px solid #CBD5E1;
  padding: 10px 10px;
}
.signoff-table th {
  background: #EEF3F8;
  color: #1B365D;
}
.sign-line {
  min-height: 28px;
}
.node-link {
  text-decoration: none;
}
.node-link:hover .code-inline {
  background: #DBEAFE;
  border-color: #93C5FD;
}
.node-summary-card {
  border: 1px solid #CBD5E1;
  border-radius: 5px;
  padding: 12px 14px;
  margin-bottom: 14px;
  background: #FFFFFF;
}
.node-card-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  border-bottom: 1px solid #E2E8F0;
  padding-bottom: 7px;
  margin-bottom: 8px;
}
.node-index {
  display: inline-block;
  background: #1B365D;
  color: #FFFFFF;
  font-size: 11px;
  font-weight: 700;
  padding: 1px 6px;
  border-radius: 3px;
  margin-right: 4px;
}
.node-card-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 8px 18px;
  font-size: 12px;
  color: #334155;
  margin-bottom: 8px;
}
.node-pass-note {
  margin-top: 6px;
  font-size: 12px;
  color: #166534;
  background: #F0FDF4;
  border: 1px solid #BBF7D0;
  border-radius: 3px;
  padding: 5px 9px;
}
.report-footer {
  margin-top: 24px;
  padding-top: 10px;
  border-top: 1px solid #CBD5E1;
  display: flex;
  justify-content: space-between;
  font-size: 11px;
  color: #64748B;
}
@media print {
  @page {
    size: A4 portrait;
    margin: 13mm 11mm 15mm 11mm;
  }
  html, body {
    background: #FFFFFF !important;
    font-size: 11px;
    -webkit-print-color-adjust: exact;
    print-color-adjust: exact;
  }
  .report-sheet {
    max-width: 100%;
    margin: 0;
    padding: 0;
    border: none;
    box-shadow: none;
  }
  .section-title, .subsection-title {
    break-after: avoid;
    page-break-after: avoid;
  }
  thead {
    display: table-header-group;
  }
  tr, .svg-container, .signoff-box, .node-summary-card, .kpi-strip {
    break-inside: avoid;
    page-break-inside: avoid;
  }
  .data-table {
    font-size: 10.5px;
  }
  .data-table thead th, .data-table tbody td {
    padding: 4px 6px;
  }
  .doc-title {
    font-size: 18px;
  }
  .kpi-value {
    font-size: 15px;
  }
}
";
        }
    }
}
