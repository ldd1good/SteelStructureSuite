using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>单个构件或节点的工程规范门禁评估明细。</summary>
    public sealed class DslGateNodeResult
    {
        public string OpId { get; set; } = string.Empty;
        public string NodeId { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public CheckSeverity Status { get; set; } = CheckSeverity.Pass;
        public double MaxUtilizationRatio { get; set; }
        public List<ReviewFinding> Findings { get; } = new List<ReviewFinding>();
    }

    /// <summary>DSL 全链路无头 Dry-Run 校验与工程规范门禁汇总报告。</summary>
    public sealed class DslValidationReport
    {
        public string PlanId { get; set; } = string.Empty;
        public string PolicyMode { get; set; } = "strict";
        public DateTime EvaluatedAtUtc { get; set; } = DateTime.UtcNow;
        public bool CanExecute { get; set; }
        public int PassCount { get; set; }
        public int WarningCount { get; set; }
        public int FailCount { get; set; }
        public List<DslDiagnostic> Diagnostics { get; } = new List<DslDiagnostic>();
        public List<DslGateNodeResult> NodeResults { get; } = new List<DslGateNodeResult>();
    }
}
