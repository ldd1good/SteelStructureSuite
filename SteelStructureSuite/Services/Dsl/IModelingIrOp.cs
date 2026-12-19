using System.Collections.Generic;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>无头建模 IR 指令类型（按拓扑阶段排序）。</summary>
    public enum ModelingIrOpKind
    {
        CreateAxisGrid = 0,
        GenerateGridMembers = 1,
        CreateStructure = 2,
        CreateZoneAssembly = 3,
        CreateConnection = 4,
        AssignAssemblyGroup = 5
    }

    /// <summary>无头建模 IR 单步指令接口。</summary>
    public interface IModelingIrOp
    {
        string OpId { get; }
        ModelingIrOpKind Kind { get; }
        string SourceNodeId { get; }
        IReadOnlyList<string> DependsOn { get; }
    }

    /// <summary>1. 创建结构轴网 IR（对应 AxisGridBuilder.Draw）。</summary>
    public sealed class CreateAxisGridOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateAxisGrid;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GridId { get; set; }
        public AxisGridParams GridParams { get; set; }
    }

    /// <summary>2. 基于轴网联动生成柱/梁/平台/支撑 IR（对应 AxisGridModelingService.Generate*）。</summary>
    public sealed class GenerateGridMembersOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.GenerateGridMembers;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GridId { get; set; }
        public string MemberKind { get; set; }
        public AxisGridColumnOptions ColumnOptions { get; set; }
        public AxisGridBeamOptions BeamOptions { get; set; }
        public AxisGridPlatformOptions PlatformOptions { get; set; }
        public AxisGridBraceOptions BraceOptions { get; set; }
    }

    /// <summary>
    /// 与 SteelStructureParams 一一对应的无 AutoCAD 依赖构建参数包（供 Phase 2 DslCadExecutor 直接映射到 SteelStructureParams）。
    /// </summary>
    public sealed class DslStructureBuildSpec
    {
        public string Tag { get; set; } = "ST-01";
        public ParametricStructureType StructureType { get; set; }
        public DslWorldPoint Origin { get; set; } = new DslWorldPoint();
        public double Span { get; set; } = 3000.0;
        public double Length { get; set; } = 1500.0;
        public double Height { get; set; } = 3600.0;
        public double SubHeight { get; set; } = 1800.0;
        public int BayCount { get; set; } = 2;
        public string ColumnSection { get; set; } = "HW200x200x8x12";
        public string BeamSection { get; set; } = "HN300x150x6.5x9";
        public string BraceSection { get; set; } = "L100x100x8";
        public string Material { get; set; } = "Q355B";
        public string SectionAlign { get; set; } = "Center";
        public string SectionOrientation { get; set; } = "Vertical";
        public string PlanAlign { get; set; } = "Center";
        public double PlateThicknessMm { get; set; } = 12.0;
    }

    /// <summary>3. 创建参数化构件或区域成套装配 IR。</summary>
    public sealed class CreateStructureOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => IsZoneAssembly ? ModelingIrOpKind.CreateZoneAssembly : ModelingIrOpKind.CreateStructure;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public ParametricStructureType StructureType { get; set; }
        public bool IsZoneAssembly { get; set; }
        public bool DecomposeToMembers { get; set; }
        public DslStructureBuildSpec BuildSpec { get; set; }
        public ParametricComponentDesignInput EngineeringInput { get; set; }
    }

    /// <summary>4. 创建深化节点 IR（对应 Connection3DSolidBuilder.BuildAndPersistConnectionGroup）。</summary>
    public sealed class CreateConnectionOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.CreateConnection;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public ConnectionType ConnectionType { get; set; }
        public ConnectionDesignInput DesignInput { get; set; }
        public DslWorldPoint Origin { get; set; } = new DslWorldPoint();
        public double[] MainAxis { get; set; } = new double[] { 0, 0, 1 };
        public double[] SecondaryAxis { get; set; } = new double[] { 1, 0, 0 };
        public string MainRefNodeId { get; set; }
        public string SecondaryRefNodeId { get; set; }
    }

    /// <summary>5. 自由组合编组 IR（对应 AssemblyGroupService.AssignGroup）。</summary>
    public sealed class AssignAssemblyGroupOp : IModelingIrOp
    {
        public string OpId { get; set; }
        public ModelingIrOpKind Kind => ModelingIrOpKind.AssignAssemblyGroup;
        public string SourceNodeId { get; set; }
        public IReadOnlyList<string> DependsOn { get; set; } = new List<string>();

        public string GroupName { get; set; }
        public List<string> MemberNodeIds { get; set; } = new List<string>();
    }
}
