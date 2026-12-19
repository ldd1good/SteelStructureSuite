using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Dsl;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>
    /// 编译后的无头建模执行计划（IR 序列，已按依赖关系拓扑排序）。
    /// </summary>
    public sealed class ModelingExecutionPlan
    {
        public string PlanId { get; set; } = Guid.NewGuid().ToString("N");
        public string DslVersion { get; set; } = "1.0.0";
        public string ProjectName { get; set; } = string.Empty;
        public DslValidationPolicy Policy { get; set; } = new DslValidationPolicy();
        public List<IModelingIrOp> Operations { get; } = new List<IModelingIrOp>();
    }
}
