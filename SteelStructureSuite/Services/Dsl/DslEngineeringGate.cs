using System;
using System.Collections.Generic;
using System.Globalization;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Engineering;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 工程规范门禁层（无头 Dry-Run）：
    /// 100% 复用 ParametricComponentEngineeringService.Execute、ConnectionCalculationService.Calculate、
    /// ConnectionReviewService.Review 及 ComponentStandardRegistry.ConstructionBounds，不重复编写任何国标公式。
    /// </summary>
    public static class DslEngineeringGate
    {
        public static DslValidationReport Evaluate(ModelingExecutionPlan plan)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));

            string mode = string.IsNullOrWhiteSpace(plan.Policy?.Mode) ? "strict" : plan.Policy.Mode.Trim();
            bool enforceBounds = plan.Policy?.EnforceConstructionBounds ?? true;
            bool enforceReview = plan.Policy?.EnforceEngineeringReview ?? true;

            var report = new DslValidationReport
            {
                PlanId = plan.PlanId,
                PolicyMode = mode
            };

            for (int i = 0; i < plan.Operations.Count; i++)
            {
                IModelingIrOp op = plan.Operations[i];
                if (op is CreateStructureOp stOp)
                {
                    EvaluateStructure(stOp, enforceBounds, enforceReview, report);
                }
                else if (op is CreateConnectionOp cnOp)
                {
                    EvaluateConnection(cnOp, enforceBounds, enforceReview, report);
                }
            }

            for (int i = 0; i < report.NodeResults.Count; i++)
            {
                var nr = report.NodeResults[i];
                for (int f = 0; f < nr.Findings.Count; f++)
                {
                    var finding = nr.Findings[f];
                    if (finding.Severity == CheckSeverity.Fail) report.FailCount++;
                    else if (finding.Severity == CheckSeverity.Warning) report.WarningCount++;
                    else report.PassCount++;
                }
            }

            bool isWarnMode = string.Equals(mode, "warn", StringComparison.OrdinalIgnoreCase);
            report.CanExecute = isWarnMode || report.FailCount == 0;
            return report;
        }

        /// <summary>便捷全链路无头 Dry-Run 入口：Parse → ValidateAndHydrate → Compile → Evaluate。</summary>
        public static DslValidationReport DryRun(string json, out ModelingExecutionPlan plan)
        {
            plan = null;
            var parse = DslDocumentParser.Parse(json);
            if (!parse.IsSuccess)
            {
                var failReport = new DslValidationReport { CanExecute = false, PolicyMode = "strict" };
                failReport.Diagnostics.AddRange(parse.Diagnostics);
                failReport.FailCount = parse.Diagnostics.Count;
                return failReport;
            }

            var semantic = DslSemanticValidator.ValidateAndHydrate(parse.Document);
            if (!semantic.IsValid)
            {
                var failReport = new DslValidationReport
                {
                    CanExecute = false,
                    PolicyMode = semantic.HydratedDocument?.ValidationPolicy?.Mode ?? "strict"
                };
                failReport.Diagnostics.AddRange(semantic.Diagnostics);
                for (int i = 0; i < semantic.Diagnostics.Count; i++)
                {
                    if (semantic.Diagnostics[i].Severity == CheckSeverity.Fail) failReport.FailCount++;
                    else if (semantic.Diagnostics[i].Severity == CheckSeverity.Warning) failReport.WarningCount++;
                }
                return failReport;
            }

            plan = DslIrCompiler.Compile(semantic);
            DslValidationReport report = Evaluate(plan);
            report.Diagnostics.AddRange(semantic.Diagnostics);
            return report;
        }

        private static void EvaluateStructure(
            CreateStructureOp op,
            bool enforceBounds,
            bool enforceReview,
            DslValidationReport report)
        {
            var nodeResult = new DslGateNodeResult
            {
                OpId = op.OpId,
                NodeId = op.SourceNodeId,
                Kind = op.IsZoneAssembly ? "ZoneAssembly" : "Structure",
                TypeName = op.StructureType.ToString()
            };

            if (op.EngineeringInput != null && ParametricComponentEngineeringService.Supports(op.StructureType))
            {
                ParametricComponentResult engRes = ParametricComponentEngineeringService.Execute(op.EngineeringInput);
                nodeResult.MaxUtilizationRatio = engRes.MaxUtilizationRatio;

                // 收集由 ParametricComponentEngineeringService.AppendStructureConstructionBoundCheck 生成的 BND-* 步骤
                if (enforceBounds && engRes.Steps != null)
                {
                    for (int i = 0; i < engRes.Steps.Count; i++)
                    {
                        var step = engRes.Steps[i];
                        if (step == null) continue;
                        if (step.StepId != null && step.StepId.StartsWith("BND-", StringComparison.OrdinalIgnoreCase))
                        {
                            nodeResult.Findings.Add(new ReviewFinding
                            {
                                FindingId = step.StepId,
                                Domain = "构造边界",
                                CodeClause = step.ClauseReference ?? string.Empty,
                                Severity = step.Status,
                                Title = step.Name ?? step.StepId,
                                ActualValue = step.Substitution ?? string.Empty,
                                RequiredValue = step.Formula ?? string.Empty,
                                Recommendation = step.Remark ?? string.Empty
                            });
                        }
                    }
                }

                // 收集工程复核审查意见
                if (enforceReview && engRes.Review?.Findings != null)
                {
                    for (int i = 0; i < engRes.Review.Findings.Count; i++)
                    {
                        var f = engRes.Review.Findings[i];
                        if (f != null) nodeResult.Findings.Add(f);
                    }
                }
            }

            nodeResult.Status = ComputeWorstSeverity(nodeResult.Findings);
            report.NodeResults.Add(nodeResult);
        }

        private static void EvaluateConnection(
            CreateConnectionOp op,
            bool enforceBounds,
            bool enforceReview,
            DslValidationReport report)
        {
            var nodeResult = new DslGateNodeResult
            {
                OpId = op.OpId,
                NodeId = op.SourceNodeId,
                Kind = "Connection",
                TypeName = op.ConnectionType.ToString()
            };

            if (op.DesignInput != null)
            {
                ConnectionCalculationResult calc = ConnectionCalculationService.Calculate(op.DesignInput);
                nodeResult.MaxUtilizationRatio = calc.MaxUtilizationRatio;

                if (enforceReview)
                {
                    ConnectionReviewResult review = ConnectionReviewService.Review(op.DesignInput, calc);
                    if (review?.Findings != null)
                    {
                        for (int i = 0; i < review.Findings.Count; i++)
                        {
                            var f = review.Findings[i];
                            if (f != null) nodeResult.Findings.Add(f);
                        }
                    }
                }

                // 消费 ComponentStandardRegistry.ConstructionBounds 中登记的节点构造边界（SSOT 复用）
                if (enforceBounds)
                {
                    AppendConnectionRegistryBounds(op.DesignInput, nodeResult.Findings);
                }
            }

            nodeResult.Status = ComputeWorstSeverity(nodeResult.Findings);
            report.NodeResults.Add(nodeResult);
        }

        private static void AppendConnectionRegistryBounds(ConnectionDesignInput input, List<ReviewFinding> findings)
        {
            StandardCatalogEntry entry = ComponentStandardRegistry.GetByConnectionType(input.ConnectionType);
            if (entry?.ConstructionBounds != null)
            {
                int idx = 0;
                for (int i = 0; i < entry.ConstructionBounds.Count; i++)
                {
                    var rule = entry.ConstructionBounds[i];
                    if (rule == null || string.IsNullOrWhiteSpace(rule.Parameter)) continue;
                    if (!TryResolveConnectionBoundValue(input, rule.Parameter, out double actual)) continue;

                    idx++;
                    bool ok = actual >= rule.Min - 1e-6 && actual <= rule.Max + 1e-6;
                    findings.Add(new ReviewFinding
                    {
                        FindingId = $"CONN-BND-{idx:D2}",
                        Domain = "构造边界",
                        CodeClause = rule.Basis ?? string.Empty,
                        Severity = ok ? CheckSeverity.Pass : CheckSeverity.Fail,
                        Title = $"{rule.Parameter} 构造边界复核",
                        ActualValue = string.Format(CultureInfo.InvariantCulture, "{0:F2} {1}", actual, rule.Unit),
                        RequiredValue = string.Format(CultureInfo.InvariantCulture, "[{0:F2}, {1:F2}] {2}", rule.Min, rule.Max, rule.Unit),
                        Recommendation = ok
                            ? $"{rule.Parameter} 满足注册表构造边界要求。"
                            : $"请调整 {rule.Parameter} 至 [{rule.Min:F2}, {rule.Max:F2}] {rule.Unit} 范围内。"
                    });
                }
            }

            // KK 节点 3D 构造防静默截断门禁（与 Connection3DSolidBuilder.BuildTubularKKJointWelded L963 保持一致：β <= 0.78）
            if (input.ConnectionType == ConnectionType.TubularKKJointWelded &&
                input.MainSection != null && input.SecondarySection != null && input.MainSection.H > 1e-6)
            {
                double beta = input.SecondarySection.H / input.MainSection.H;
                bool beta3dOk = beta <= 0.78 + 1e-6;
                findings.Add(new ReviewFinding
                {
                    FindingId = "KK-3D-BETA",
                    Domain = "三维构造边界",
                    CodeClause = "GB 50017-2017 第 13.2 节 / Connection3DSolidBuilder",
                    Severity = beta3dOk ? CheckSeverity.Pass : CheckSeverity.Fail,
                    Title = "KK 节点支主管径比 β ≤ 0.78 三维相贯构造校核",
                    ActualValue = string.Format(CultureInfo.InvariantCulture, "β = {0:F3}", beta),
                    RequiredValue = "β ≤ 0.780",
                    Recommendation = beta3dOk
                        ? "支主管径比满足空间 KK 节点三维相贯构造要求，无需截断压缩。"
                        : "β > 0.78 将触发三维构造压缩，请增大主管外径或减小支管外径。"
                });
            }
        }

        private static bool TryResolveConnectionBoundValue(ConnectionDesignInput input, string parameter, out double value)
        {
            value = 0.0;
            switch (parameter)
            {
                case "CastLegCount":
                    value = input.CastLegCount;
                    return true;
                case "CastTransitionRadius":
                    value = input.CastTransitionRadiusMm;
                    return true;
                case "DamperPinClearance":
                    value = input.DamperPinHoleDiameterMm - input.DamperPinDiameterMm;
                    return true;
                case "DamperEarEndDistRatio":
                    if (input.DamperPinHoleDiameterMm <= 1e-6) return false;
                    value = input.DamperEarEndDistMm / input.DamperPinHoleDiameterMm;
                    return true;
                case "KkTransverseGap":
                    value = input.KkTransverseGapMm;
                    return true;
                case "KkOutOfPlaneAngleDeg":
                    value = input.KkOutOfPlaneAngleDeg;
                    return true;
                case "URibCutoutRadius":
                    value = input.URibCutoutRadiusMm;
                    return true;
                case "URibDeckThickness":
                    value = input.DeckPlateThicknessMm;
                    return true;
                case "XBraceCrossingClearance":
                    value = input.XBraceCrossingClearanceMm;
                    return true;
                case "XBraceCrossingAngleDeg":
                    value = input.XBraceCrossingAngleDeg;
                    return true;
                default:
                    return false;
            }
        }

        private static CheckSeverity ComputeWorstSeverity(List<ReviewFinding> findings)
        {
            CheckSeverity worst = CheckSeverity.Pass;
            for (int i = 0; i < findings.Count; i++)
            {
                if (findings[i].Severity == CheckSeverity.Fail) return CheckSeverity.Fail;
                if (findings[i].Severity == CheckSeverity.Warning) worst = CheckSeverity.Warning;
            }
            return worst;
        }
    }
}
