# SteelStructureSuite AI 建模 DSL 架构设计文档（v1.0）

- **目标仓库**：`SteelStructureSuite`（基线版本 `v2.4.0`，基线提交 `ca9d0bc93bbac39f81525c8c8c26ae76938e6019`，分支 `main`）
- **文档定位**：AI 驱动参数化钢结构三维建模的领域特定语言（DSL）规范、元数据派生机制、分层解析管线与分阶段落地路线图
- **约束边界**：本轮仅输出架构与规范设计，不修改 C# 业务代码；设计严格遵循 `AGENTS.md`（不破坏既有 XData 格式、轴网 `SS_GRID` / `SS_GRID_EDIT` / `MOVE` 位移修正机制与 Ribbon 6 面板映射审计）

---

## 0. 源码基线核实

在进入设计前，先基于 `SteelStructureSuite v2.4.0` 真实源码核实以下关键事实（后续所有设计均严格绑定到真实类名、枚举值与方法签名）：

| 维度 | 源码核实结果 | 权威文件位置 |
|---|---|---|
| 目标框架与依赖 | `net48;net8.0-windows`（AutoCAD R23/R24/R25），主工程 **0 个第三方 NuGet 依赖**；测试工程 `SteelStructureSuite.Tests` 运行于无头 `net8.0`（`xunit.v3 1.1.0`），通过链接纯领域/服务文件实现零 AutoCAD 依赖单测 | `SteelStructureSuite/SteelStructureSuite.csproj`、`SteelStructureSuite.Tests/SteelStructureSuite.Tests.csproj` |
| 命令与注册表规模 | `[CommandMethod]` 共 **319** 个；`ComponentStandardRegistry.AllEntries` 共 **276** 条（其中 `ParametricStructureType` ID `0..155` 共 **156** 类、`ConnectionType` ID `0..50` 共 **51** 类、辅助命令 **69** 条） | `Domain/Enums/ParametricStructureType.cs`、`Domain/Connection/ConnectionEnums.cs`、`Domain/Standards/ComponentStandardRegistry.cs` |
| 型钢与螺栓标准库 | `DefaultSectionCatalog.csv` 共 **544** 条型钢（27 种 `SectionShapeType`）；`DefaultBoltCatalog.csv` 共 **22** 条螺栓规格 | `Data/DefaultSectionCatalog.csv`、`Data/DefaultBoltCatalog.csv`、`Services/Catalog/SectionCatalogService.cs`、`Services/Catalog/BoltCatalogService.cs` |
| 构造边界元数据 | `StandardCatalogEntry.ConstructionBounds`（`List<ConstructionBoundRule>`）已为 2.4.0 新增 10 类构件与 5 类节点登记 **30 条** `WithBound(...)` 规则 | `Domain/Standards/ComponentStandardRegistry.cs`（L17–61、L2445–2545） |
| 现有序列化机制 | `XmlSerializer`（`SteelStructureParams`、`AxisGridStorage`、`PlacementMemoryStore`）+ `DataContractJsonSerializer`（`StructureTemplateStore`、`AssemblyTemplateStore`） | `Services/Templates/StructureTemplateStore.cs`、`Services/Templates/AssemblyTemplateStore.cs` |
| 现有 XData 键名 | `STEEL_STRUCTURE_SUITE_PARAM_V2`、`STEEL_CONN_DATA_V1`、`SS_AXIS_GRID_PARAM_V1`、`SS_AXIS_GRID_ANCHOR_V1`、`SS_AXIS_GRID_SOURCE_V1`、`SS_AXIS_GRID_SOURCE_V2`、`SS_GRID_LINK_LEDGER`、`STEEL_BRACE_DATA_V1` | `Services/Modeling/SteelDataStorage.cs`、`ConnectionDataStorage.cs`、`AxisGridStorage.cs`、`BraceDataStorage.cs` |

> **基线注记**：背景描述中的“169 类参数化构件 / 50 类节点”经逐条核对源码，当前基线实际枚举为 **156 类** `ParametricStructureType`（`0..155`）与 **51 类** `ConnectionType`（`0..50`），合共 207 类可建模实体，外加 69 项辅助命令构成 276 条 Ribbon 规范注册项。本文档全部枚举引用均以源码为准。

---

## 1. DSL 形态选型

### 1.1 候选方案多维对比

| 评估维度 | **JSON + JSON Schema 2020-12（推荐）** | YAML | 自定义文本语法（ANTLR/手写解析器） | C# Fluent API / 脚本 |
|---|---|---|---|---|
| **AI 生成可靠性** | **极高**：主流大模型原生支持 Structured Outputs / Grammar Constrained Decoding，零缩进错误、括号严格闭合 | 中：缩进敏感，深层嵌套与多行数组易出现对齐错误；无原生受限解码约束 | 低：LLM 无预训练先验，需大量 Few-shot 仍频繁幻觉语法细节 | 中低：易生成不存在的重载或非法类型转换，且存在代码注入风险 |
| **人类可读与审阅** | 良：结构清晰，支持格式化与 Diff；配合工具可按需渲染为摘要表或只读 YAML 视图 | 优：无引号与大括号，人工手写体验好 | 良（需学习成本） | 仅开发者可读，结构工程师难以直接审阅 |
| **与现有 C# 服务层映射难度** | **极低**：`SteelStructureSuite` 已有 `DataContractJsonSerializer` 基础（`StructureTemplateStore` / `AssemblyTemplateStore`），`net8.0` 原生 `System.Text.Json`，无需额外解析器框架 | 中：`net48` 与 `net8.0` 均无内置 YAML 解析器，必须引入 `YamlDotNet` 第三方依赖 | 高：需维护词法/语法分析器、AST、错误恢复与 IDE 高亮 | 高：需要 Roslyn 动态编译或宿主解释器，大幅增加插件体积与安全面 |
| **版本演进与向前兼容** | **优**：原生支持 `dslVersion`、`$schema`、Additive-Only 字段扩展与静态 Schema 校验 | 良：依赖转成 JSON 后再跑 JSON Schema 校验 | 差：每次语法扩展需同步改 Grammar 与 Parser | 差：API 签名变更易引发编译破坏 |
| **安全与确定性** | **优**：纯声明式数据，无图灵完备执行风险，100% 可做无头干跑（Dry-Run）校核 | 优（需禁用自定义 Tag 反序列化） | 优 | 差：必须做沙箱隔离 |

### 1.2 选型结论与双框架序列化落地策略

**主契约格式选定为：`SteelStructureDSL`（标准 JSON + JSON Schema Draft 2020-12）**。

针对 `SteelStructureSuite.csproj` 同时编译 `net48`（AutoCAD 2019–2024）与 `net8.0-windows`（AutoCAD 2025/2026）且当前零第三方依赖的工程现状，序列化实现采用**无额外依赖优先**的分层策略：

1. **推荐方案（零外包依赖）**：在 `Services/Dsl/DslJsonCodec.cs` 中通过 `#if NET8_0_OR_GREATER` 使用 `System.Text.Json`，在 `#else`（`net48`）下复用 .NET Framework 内置的 `System.Runtime.Serialization.Json.DataContractJsonSerializer`（与现有 `StructureTemplateStore.cs`、`AssemblyTemplateStore.cs` 完全一致）并配轻量 `JsonDictionary` 读取器处理动态 `params` 字典。
2. **备选方案**：若后续允许引入单一微软官方基础包，可仅在 `net48` 条件引用 `System.Text.Json`，两端代码 100% 统一。
3. **人工审阅辅助**：DSL 契约永远以 JSON 为唯一权威输入，若需供工程师审阅，可由插件在报告窗口按需格式化展示为表格/摘要，绝不以 YAML 作为 AI 输出主格式。

---

## 2. 兼容现有全部模型的关键机制

### 2.1 核心洞察：为什么不需要为 156 + 51 类手写 207 份 Schema？

深入阅读源码可以发现，`SteelStructureSuite` 在领域层已经自然沉淀出**“外部驱动参数扁平化 + 内部几何确定性派生”**的架构特征：

1. **156 类 `ParametricStructureType` 共享统一的驱动模型**：
   - 三维造型入口 `SteelStructureBuilder.AppendToCurrentDatabase(Database db, SteelStructureParams p)` 与 `BuildDetailedParts(SteelStructureParams p)` 统一接收单一扁平 DTO `SteelStructureParams`（定义于 `Domain/Models/SteelStructureParams.cs`）。
   - 工程计算入口 `ParametricComponentEngineeringService.Execute(ParametricComponentDesignInput input)` 统一接收单一 DTO `ParametricComponentDesignInput`（定义于 `Domain/Engineering/ParametricComponentModels.cs`）。
   - 几乎所有复杂行业构件的内部子件拓扑，都是由极少数外部主控参数（`Span`、`Length`、`Height`、`SubHeight`、`BayCount` + 三组截面 `ColumnSection`/`BeamSection`/`BraceSection` + 局部专题属性）在构建器内部**确定性派生**的：
     - **斜拉桥钢索塔与钢锚箱（`CableStayedBridgePylonAnchor`）**：在 `SteelStructureBuilder.cs`（L6709–6787）中，外部只需提供 `Height`、`Length`（桥面跨宽 `wd`）、`Span`、`BayCount` 与基准截面；构建器内部自动执行箱形截面自适应（`minPylonH = Clamp(ht * 0.032, 1200, 2200)`、`minPylonB = Clamp(ht * 0.024, 900, 1600)`，强制升级为 `SectionShapeType.WeldedBox` 且 `Tw >= 28`、`Tf >= 32`），并在 `0.74 / 0.84 / 0.93 * pylonH` 自动布置左右塔柱三层钢锚箱承压板。
     - **高炉炉体框架与热风炉平台（`BlastFurnaceSteelFrame`）**：在 `ExtendedComponentGeometryHelper.cs`（L905–960）中，外部只需提供 `Span`（炉架宽 `fw`）、`Length`（炉架深 `fd`）、`Height`（炉架总高 `fh`）、`BayCount`（平台层数 `3~7`）与三组截面；构建器自动派生四角重型主柱、层间环梁与柱间 X 支撑、炉顶悬臂吊梁、热风炉外侧立柱与**热风炉平台靠炉立柱**（定位在 `x = fw, y = 0.2*fd / 0.8*fd`）、三层连廊主梁及下降管斜向支架。
     - **区域成套装配（`PlatformAssembly`、`PortalHallAssembly`、`PipeRackAssembly` 等 10 类）**：在 `ZoneAssemblyBuilder.cs` 中全部接收统一几何参数与三截面，并可通过 `SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers(db, zoneParams)` 拆解为独立可编辑的 `SteelColumn` / `LinearSteelMember` / `SteelPlate` 图元。

2. **51 类 `ConnectionType` 共享单一 `ConnectionDesignInput`**：
   - `ConnectionDesignInput`（`Domain/Connection/ConnectionModels.cs`）统一承载全部 51 类节点参数：通用基础字段（`MainSection`、`SecondarySection`、三类 `SteelGrade`、内力 `ShearKn`/`MomentKnM`/`AxialKn`、通用板/栓/焊参数）+ 按节点族划分的专题字段（如 KK 节点的 `KkOutOfPlaneAngleDeg`/`KkLongitudinalGapMm`/`KkTransverseGapMm`、U 肋切口的 `URibCutoutKind`/`URibCutoutRadiusMm`/`DeckPlateThicknessMm` 等）。
   - **圆管空间 KK 型节点（`TubularKKJointWelded`）**：`Connection3DSolidBuilder.BuildTubularKKJointWelded`（L959–995）接收主次圆管截面与 `IntersectionAngleDeg` / `KkOutOfPlaneAngleDeg` / `KkLongitudinalGapMm`，在三维构造阶段即执行 `rawBraceD <= chordD * 0.78` 的支主管径比控制并自动生成双平面 4 根斜向圆管支管与马鞍口相贯焊缝环。

因此，DSL 的类型系统无需按 207 个枚举值手写 207 份独立 Schema，而是采用**“统一核心信封 + 按功能族动态叠加参数包（ParamGroup）”**模型：全库仅需维护约 **18 个参数族**，即可 100% 覆盖全部 156 类构件 + 51 类节点 + 轴网 + 成套装配。

### 2.2 以 `ComponentStandardRegistry` 为单一事实来源（SSOT）自动派生参数定义

构建**三层元数据自动派生机制**，杜绝 DSL Schema 与 C# 代码双处维护：

1. **第 1 层 — 注册表权威元数据（已有 SSOT）**：
   直接遍历 `ComponentStandardRegistry.AllEntries`，自动提取每个条目的 `Key`、`DisplayName`、`Category`、`SubGroup`、`StructureType` / `ConnectionType`、`PrimaryStandardCode`、`ClauseOrAtlasRef`、`HasCalculationEngine` 与 `ConstructionBounds`（含 `Parameter`、`Min`、`Max`、`Unit`、`Basis`）。
2. **第 2 层 — DTO 反射 + 轻量族特性标注（约 18 个族，非 207 个类型）**：
   - 对 `SteelStructureParams`、`ParametricComponentDesignInput`、`ConnectionDesignInput`、`AxisGridParams` 四个既有 DTO 做一次性编译期/启动期反射，读取属性名、CLR 类型、默认值与枚举值集合；
   - 在 DTO 的专题属性上仅标注极少量的 `[DslParamGroup("PipeSupport")]`、`[DslParamGroup("SteelPlate")]`、`[DslParamGroup("Stair")]`、`[DslParamGroup("TubularKK")]`、`[DslParamGroup("URibCutout")]`、`[DslParamGroup("DamperEar")]` 等特性（核心几何字段默认属于 `"Core"` 族，所有类型共享）；
   - 将 `ParametricStructureType` / `ConnectionType` 按既有的 `CalculationFamily`（`ParametricComponentEngineeringService.GetFamily(type)`）与类别规则自动映射到对应 `ParamGroup` 集合。
3. **第 3 层 — 工程预设自动回填（已有 SSOT）**：
   自动调用 `SteelStructureParams.GetPresetsForType(type)`、`ParametricComponentDesignInput.CreateDefaultFor(type)` 与 `ParametricComponentEngineeringService.CreateDefaultInputForExtended(type)`，为能力清单自动附带每个构件的**合法默认参数与推荐型钢组合**。

### 2.3 参数校验 100% 复用现有引擎（严禁在 DSL 层重写规范公式）

DSL 校验管线分三级直接复用现有服务，不在 DSL 层硬编码任何国标公式：

| 校验层级 | 校验内容 | 直接复用的现有服务/方法 | 说明 |
|---|---|---|---|
| **L1：词法与目录校验** | JSON 结构、枚举合法性、544 条型钢库存在性、22 条螺栓库存在性、轴网基本合法性 | `SectionCatalogService.TryFindByName(name)`、`BoltCatalogService.GetByDesignation(desig)`、`AxisGridParams.Validate()` | 若截面名不在 544 条库中，直接返回候选近似截面建议，不触发 `GetSectionOrDefault` 静默回退 |
| **L2：构造边界校验（`BND-*`）** | `ComponentStandardRegistry.ConstructionBounds` 定义的 30+ 条构造上下限（`HeightMm`、`SpanMm`、`WidthMm`、`WallThicknessMm`、`KkTransverseGap`、`URibCutoutRadius` 等） | 构件侧：`ParametricComponentEngineeringService.Execute(input)` 内部已自动调用 `AppendStructureConstructionBoundCheck` 产出 `BND-01/BND-02`；节点侧：见下方**架构缺口补齐** | 单一事实来源：只需在 `ComponentStandardRegistry` 中增改 `.WithBound(...)`，校验与能力清单同步生效 |
| **L3：力学计算与专项构造复核** | 构件强度/刚度/稳定、节点螺栓间距（`EXT-DET-01/02`）、相贯管节点 `0.20 ≤ β ≤ 1.00`（`TJ-DET-01`）、`γ ≤ 25`（`TJ-DET-02`）、`β ≤ 0.78` 几何防截断校核 | `ParametricComponentEngineeringService.Execute(input)`、`ConnectionCalculationService.Calculate(input)`、`ConnectionReviewService.Review(input, calc)`（自动分派至 `ExtendedConnectionReviewService`） | 复核产生的 `ReviewFinding`（`FindingId`、`CodeClause`、`ActualValue`、`RequiredValue`、`Recommendation`）直接作为 AI 自修复反馈 |

> **源码核实发现的既有缺口与补齐建议**：
> 1. **节点侧 `ConstructionBounds` 尚未统一接入复核服务**：在 `ComponentStandardRegistry.cs`（L2516–2545）中已为 2.4.0 新增 5 类节点登记了 10 条 `ConstructionBounds`（例如 `TubularKKJointWelded` 的 `KkTransverseGap [20, 200]` 与 `KkOutOfPlaneAngleDeg [45, 120]`），但当前全库仅 `ParametricComponentEngineeringService.Families.cs`（L904）消费了 `entry.ConstructionBounds`，`ConnectionReviewService` 尚未消费。建议在 Phase 1 于 `ConnectionReviewService.Review` 末尾补充约 50 行通用的 `AppendConnectionConstructionBoundCheck`（与构件侧 `BND-*` 对称），彻底打通节点构造边界的 SSOT 复用。
> 2. **KK 节点 `β ≤ 0.78` 的显式前置校核**：`ExtendedConnectionReviewService.ReviewTubularKTJointDetailing`（L573）按 GB 50017 表 13.1.2 校核 `0.20 ≤ β ≤ 1.00`，而 `Connection3DSolidBuilder.BuildTubularKKJointWelded`（L963）在三维建模时对 `rawBraceD > chordD * 0.78` 会静默压缩为 `chordD * 0.58`。在 `AppendConnectionConstructionBoundCheck` 或 `ReviewTubularKTJointDetailing` 针对 `TubularKKJointWelded` 增加 `β ≤ 0.78` 的 `Warning/Fail` 提示后，AI 即可提前感知并调整支管规格，避免模型与预期截面不一致。

---

## 3. 分层架构设计（DSL → IR → 现有服务层）

### 3.1 总体架构与无头隔离边界

借鉴 `SteelStructureSuite.Tests.csproj` 已跑通的“领域/服务层零 AutoCAD 依赖”架构，DSL 引擎严格划分为**无头核心层（Headless Core，可运行于 `net8.0` 单测与外部 AI Agent 服务）**与**CAD 宿主执行层（CAD Host Adapter，运行于 AutoCAD `net48`/`net8.0-windows`）**：

```mermaid
flowchart TD
    A["AI / 用户输入<br/>SteelStructureDSL JSON"] --> B["1. 词法与结构解析层<br/>DslDocumentParser"]
    B --> C["2. 语义校验与展开层<br/>DslSemanticValidator + DslDefaultHydrator"]
    C --> D["3. 中间表示编译层<br/>DslIrCompiler -> ModelingExecutionPlan"]
    D --> E["4. 工程规范门禁层 (Dry-Run)<br/>DslEngineeringGate"]
    E -- "存在 Fail / Warning<br/>返回结构化 ReviewFinding" --> F["AI 自修复闭环<br/>修正参数重新生成"]
    E -- "门禁通过" --> G["5. CAD 事务执行层<br/>DslCadExecutor (AutoCAD Host)"]
    G --> H["现有建模与持久化服务<br/>AxisGridBuilder / AxisGridModelingService<br/>SteelStructureBuilder / Connection3DSolidBuilder<br/>AssemblyGroupService"]
    H --> I["既有 DWG 实体 + XData/XRecord<br/>100% 兼容双击改参 / 算量 / 出图"]
```

### 3.2 各层职责与现有类/方法精确对接点

| 架构层 | 新增模块（命名空间） | 核心职责 | 与现有源码的精确对接点 | 是否依赖 AutoCAD |
|---|---|---|---|---|
| **L1 解析层** | `SteelStructureSuite.Domain.Dsl`<br/>`DslDocument`、`DslDocumentParser` | 反序列化 JSON、校验 `dslVersion` 与节点 `id` 唯一性、解析 `$ref` 引用语法（`@grid:<id>`、`@struct:<id>`） | `ParametricStructureType`、`ConnectionType`、`AxisGridMode` 等全部领域枚举 | **否** |
| **L2 语义与展开层** | `SteelStructureSuite.Services.Dsl`<br/>`DslSemanticValidator`、`DslDefaultHydrator`、`DslPlacementResolver` | 校核型钢/螺栓代号、按 `ComponentStandardRegistry` 校核类型合法性、用 `AxisGridPlanner.Build(gridParams)` 把轴网交点定位（如 `xAxis: "2", yAxis: "B", level: "+4.500"`）解析为世界坐标 `(X, Y, Z)`，填充默认值 | `ComponentStandardRegistry.GetByStructureType` / `GetByConnectionType`<br/>`SectionCatalogService.TryFindByName`<br/>`BoltCatalogService.GetByDesignation`<br/>`AxisGridParams.Validate`<br/>`AxisGridPlanner.Build`<br/>`SteelStructureParams.GetPresetsForType` | **否** |
| **L3 IR 编译层** | `SteelStructureSuite.Services.Dsl`<br/>`DslIrCompiler`、`ModelingExecutionPlan`、`IModelingIrOp` | 按依赖图拓扑排序：`CreateAxisGridOp` → `GenerateGridMembersOp` → `CreateStructureOp` / `CreateZoneAssemblyOp` → `CreateConnectionOp` → `AssignAssemblyGroupOp`；将 DSL 字段下沉（Lowering）为强类型既有 DTO | 输出强类型：`AxisGridParams`、`AxisGridColumnOptions`/`BeamOptions`/`PlatformOptions`/`BraceOptions`、`SteelStructureParams`、`ParametricComponentDesignInput`、`ConnectionDesignInput` | **否** |
| **L4 工程门禁层** | `SteelStructureSuite.Services.Dsl`<br/>`DslEngineeringGate`、`DslValidationReport` | 在不打开 AutoCAD 的前提下对全部构件与节点执行国标计算与构造复核，汇总 `BND-*`、`TJ-DET-*`、`EXT-DET-*` 等全部审查项；支持 `strict`（任一 Fail 阻断）与 `warn`（仅警告放行）两种门禁模式 | `ParametricComponentEngineeringService.Execute`<br/>`ParametricComponentEngineeringService.Supports`<br/>`ConnectionCalculationService.Calculate`<br/>`ConnectionReviewService.Review` | **否** |
| **L5 CAD 执行层** | `SteelStructureSuite.Services.Dsl.Cad`<br/>`DslCadExecutor`、`DslCadExecutionResult`、`Commands/DslCommands.cs` | 在 `DocumentLock` 下按 IR 顺序执行建模，维护运行时符号表 `Dictionary<string, ObjectId>`（用于把上游刚创建的构件 `Handle` 注入下游 `Connection3DSolidBuilder` 的 `mainHandle`/`secondaryHandle`），失败时完整回滚事务并清理已生成轴网 | `AxisGridBuilder.Draw(doc, gridParams, gridId)`<br/>`AxisGridModelingService.GenerateColumns/Beams/PlatformFromGrid/Braces`<br/>`SteelStructureBuilder.AppendToCurrentDatabase(db, p)`<br/>`SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers(db, p)`<br/>`SteelStructureBuilder.BuildExtendedComponent3D(...)`<br/>`Connection3DSolidBuilder.BuildAndPersistConnectionGroup(...)`<br/>`AssemblyGroupService.AssignGroup(...)` | **是** |

### 3.3 文字版类图与核心接口定义

```mermaid
classDiagram
    class DslDocument {
        +string DslVersion
        +string MinSuiteVersion
        +DslMetadata Metadata
        +DslValidationPolicy ValidationPolicy
        +List~DslAxisGridSpec~ AxisGrids
        +List~DslGridModelingSpec~ GridModelings
        +List~DslStructureSpec~ Structures
        +List~DslConnectionSpec~ Connections
        +List~DslAssemblyGroupSpec~ AssemblyGroups
    }

    class DslDocumentParser {
        +Parse(string json) DslParseResult
    }

    class DslSemanticValidator {
        +ValidateAndHydrate(DslDocument doc) DslSemanticResult
    }

    class DslIrCompiler {
        +Compile(DslDocument hydratedDoc) ModelingExecutionPlan
    }

    class ModelingExecutionPlan {
        +string PlanId
        +List~IModelingIrOp~ Operations
    }

    class DslEngineeringGate {
        +Evaluate(ModelingExecutionPlan plan) DslValidationReport
    }

    class DslCadExecutor {
        +Execute(Document doc, ModelingExecutionPlan plan, DslValidationReport report) DslCadExecutionResult
    }

    class DslCapabilityCatalogExporter {
        +ExportIndexJson() string
        +ExportFamilySchemaJson(string familyId) string
        +ExportAllToDirectory(string outputDir) DslCatalogManifest
    }

    DslDocumentParser --> DslDocument : produces
    DslSemanticValidator --> DslDocument : validates & hydrates
    DslIrCompiler --> ModelingExecutionPlan : lowers to IR
    DslEngineeringGate --> ModelingExecutionPlan : dry-run checks
    DslCadExecutor --> ModelingExecutionPlan : executes in AutoCAD
```

---

## 4. DSL 语法定义与完整示例

### 4.1 顶层语法规范（`SteelStructureDSL v1.0`）

1. **单位与坐标系约定**：全文档统一采用毫米（`mm`）、角度（`deg`，在 IR 层自动转为 `SteelStructureParams.RotationRad`）、力（`kN`）、弯矩（`kN·m`）；右手世界坐标系（`Z` 轴向上）。
2. **定位机制（`placement`）支持两种互斥写法**：
   - **绝对坐标**：`{ "mode": "world", "origin": [x, y, z], "rotationDeg": 0 }`
   - **轴网交点绑定**：`{ "mode": "gridIntersection", "gridId": "G1", "xAxis": "1", "yAxis": "A", "level": 0, "offset": [0, 0, 0], "rotationDeg": 0 }`（由 `DslPlacementResolver` 调用 `AxisGridPlanner.Build` 解析出精确世界坐标）。
3. **拓扑引用语法**：
   - `connections[].members` 可通过 `mainRef` / `secondaryRef` 引用同一 DSL 内先前定义的 `structures[].id`（或显式提供 `mainAxis` / `secondaryAxis` 方向向量），CAD 执行层自动填充 `mainHandle` 与 `secondaryHandle` 写入 `STEEL_CONN_DATA_V1`。
4. **成套装配与自由编组**：
   - 既支持直接声明 10 类区域成套构件（如 `PlatformAssembly`、`PortalHallAssembly`），并通过 `"decomposeToMembers": true` 触发 `SteelStructureBuilder.AppendZoneAssemblyAsIndependentMembers`；
   - 也支持在 `assemblyGroups` 中把多个 `structures[].id` 逻辑编组，映射到 `AssemblyGroupService.AssignGroup`。

### 4.2 完整 DSL 实例（1 个三维轴网 + 3 类参数化构件 + 2 类深化节点）

以下示例已针对 `SteelStructureSuite v2.4.0` 真实源码完成逐字段核对：所有枚举名均与 `ParametricStructureType` / `ConnectionType` 一致，所有型钢代号均存在于 `DefaultSectionCatalog.csv`（544 条），螺栓代号存在于 `DefaultBoltCatalog.csv`（22 条），所有几何尺寸均满足 `ComponentStandardRegistry.ConstructionBounds` 及 KK 节点 `β ≤ 0.78`、`γ ≤ 25` 校核要求。

```json
{
  "$schema": "[https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json](https://steelstructuresuite.local/schemas/dsl-v1.0.schema.json)",
  "dslVersion": "1.0.0",
  "minSuiteVersion": "2.4.0",
  "metadata": {
    "projectName": "某冶金与桥梁钢结构综合示范工程",
    "designer": "AI-Modeling-Agent",
    "units": { "length": "mm", "angle": "deg", "force": "kN", "moment": "kN*m" }
  },
  "validationPolicy": {
    "mode": "strict",
    "enforceConstructionBounds": true,
    "enforceEngineeringReview": true,
    "allowSectionFallback": false
  },
  "axisGrids": [
    {
      "id": "GRID-MAIN",
      "mode": "ThreeDimensional",
      "origin": [0, 0, 0],
      "xAxis": {
        "startNumber": 1,
        "step": 1,
        "digits": 1,
        "spacings": [6000, 6000, 6000]
      },
      "yAxis": {
        "labelMode": "Alphabetic",
        "startLetter": "A",
        "step": 1,
        "skipIoZ": true,
        "spacings": [6000, 6000]
      },
      "levels": [0, 4500, 9000],
      "levelLabels": ["±0.000", "+4.500", "+9.000"],
      "slopePercent": 0,
      "slopeDirection": "AlongX",
      "drawBubbles": true,
      "bubbleRadius": 400,
      "labelTextHeight": 250,
      "extension": 1000
    }
  ],
  "gridModelings": [
    {
      "id": "GM-COL-01",
      "gridId": "GRID-MAIN",
      "kind": "Columns",
      "options": {
        "segmentedByStory": false,
        "sectionName": "HW350x350x12x19",
        "cornerSectionName": "HW400x400x13x21",
        "material": "Q355B",
        "tagPrefix": "GZ",
        "xIndices": [0, 1, 2, 3],
        "yIndices": [0, 1, 2]
      }
    }
  ],
  "structures": [
    {
      "id": "ST-PORTAL-01",
      "tag": "GJ-01",
      "structureType": "PortalFrame",
      "placement": {
        "mode": "gridIntersection",
        "gridId": "GRID-MAIN",
        "xAxis": "1",
        "yAxis": "A",
        "level": 0,
        "offset": [0, 0, 0],
        "rotationDeg": 0
      },
      "geometry": {
        "span": 18000,
        "length": 6000,
        "height": 9000,
        "subHeight": 1500,
        "bayCount": 3
      },
      "sections": {
        "columnSection": "HW350x350x12x19",
        "beamSection": "HN400x200x8x13",
        "braceSection": "L100x100x8"
      },
      "material": "Q355B",
      "options": {
        "sectionAlign": "Center",
        "sectionOrientation": "Vertical",
        "planAlign": "Center"
      }
    },
    {
      "id": "ST-BF-01",
      "tag": "GL-01",
      "structureType": "BlastFurnaceSteelFrame",
      "placement": {
        "mode": "world",
        "origin": [30000, 0, 0],
        "rotationDeg": 0
      },
      "geometry": {
        "span": 16000,
        "length": 16000,
        "height": 48000,
        "bayCount": 5
      },
      "sections": {
        "columnSection": "BOX600x600x22x26",
        "beamSection": "HN500x200x10x16",
        "braceSection": "SHS300x300x12"
      },
      "material": "Q355B",
      "engineering": {
        "steelGrade": "Q355",
        "importanceFactorGamma0": 1.1,
        "concentratedLoadKn": 2400.0,
        "windPressureKnPerM2": 0.65
      }
    },
    {
      "id": "ST-PYLON-01",
      "tag": "ST-BR-01",
      "structureType": "CableStayedBridgePylonAnchor",
      "placement": {
        "mode": "world",
        "origin": [75000, 0, 0],
        "rotationDeg": 0
      },
      "geometry": {
        "span": 18000,
        "length": 24000,
        "height": 90000,
        "bayCount": 3
      },
      "sections": {
        "columnSection": "BOX800x500x20x28",
        "beamSection": "BOX600x400x18x24",
        "braceSection": "P450x12"
      },
      "material": "Q355B",
      "engineering": {
        "steelGrade": "Q355",
        "importanceFactorGamma0": 1.1,
        "concentratedLoadKn": 6500.0,
        "windPressureKnPerM2": 0.85
      }
    }
  ],
  "connections": [
    {
      "id": "CN-EP-01",
      "connectionId": "JD-01",
      "nodeLabel": "1轴A列梁柱外伸端板刚接",
      "connectionType": "BeamColumnEndPlateMoment",
      "placement": {
        "mode": "gridIntersection",
        "gridId": "GRID-MAIN",
        "xAxis": "1",
        "yAxis": "A",
        "level": 4500
      },
      "frame": {
        "mainAxis": [0, 0, 1],
        "secondaryAxis": [1, 0, 0]
      },
      "members": {
        "mainRef": "ST-PORTAL-01",
        "mainSection": "HW350x350x12x19",
        "secondarySection": "HN400x200x8x13",
        "mainSteelGrade": "Q355",
        "secondarySteelGrade": "Q355",
        "plateSteelGrade": "Q355",
        "intersectionAngleDeg": 90.0
      },
      "loads": {
        "shearKn": 180.0,
        "momentKnM": 160.0,
        "axialKn": 0.0,
        "seismicIntensity": 7,
        "importanceFactorGamma0": 1.0,
        "seismicFactorGammaRE": 0.85
      },
      "detailing": {
        "plateThicknessMm": 20.0,
        "plateWidthMm": 220.0,
        "plateHeightMm": 560.0,
        "isExtendedEndPlate": true,
        "endPlateTopExtensionMm": 80.0,
        "endPlateBottomExtensionMm": 80.0,
        "hasColumnWebStiffener": true,
        "columnStiffenerThicknessMm": 14.0,
        "hasEndPlateStiffener": true,
        "endPlateStiffenerThicknessMm": 10.0,
        "boltKind": "HighStrengthFriction",
        "boltGrade": "Grade10_9S",
        "boltDesignation": "M20",
        "boltRows": 6,
        "boltColumns": 2,
        "boltPitchMm": 75.0,
        "boltGaugeMm": 110.0,
        "edgeDistanceMm": 45.0,
        "endDistanceMm": 45.0,
        "weldElectrode": "E50",
        "weldQualityGrade": "Grade2",
        "isFlangeFullPenetrationWeld": true
      }
    },
    {
      "id": "CN-KK-01",
      "connectionId": "JD-KK-01",
      "nodeLabel": "空间管桁架圆管KK型多平面相贯节点",
      "connectionType": "TubularKKJointWelded",
      "placement": {
        "mode": "world",
        "origin": [48000, 12000, 12000]
      },
      "frame": {
        "mainAxis": [1, 0, 0],
        "secondaryAxis": [0, 0, 1]
      },
      "members": {
        "mainSection": "P450x12",
        "secondarySection": "P245x8",
        "mainSteelGrade": "Q355",
        "secondarySteelGrade": "Q355",
        "plateSteelGrade": "Q355",
        "intersectionAngleDeg": 55.0
      },
      "loads": {
        "shearKn": 120.0,
        "momentKnM": 25.0,
        "axialKn": 420.0,
        "seismicIntensity": 7,
        "importanceFactorGamma0": 1.0,
        "seismicFactorGammaRE": 0.90
      },
      "detailing": {
        "isRectangularTubularJoint": false,
        "kkOutOfPlaneAngleDeg": 60.0,
        "kkLongitudinalGapMm": 50.0,
        "kkTransverseGapMm": 35.0,
        "weldElectrode": "E50",
        "weldQualityGrade": "Grade1"
      }
    }
  ],
  "assemblyGroups": [
    {
      "groupName": "ZH-DEMO-01",
      "memberRefs": ["ST-PORTAL-01", "ST-BF-01"]
    }
  ]
}
```

> **示例关键工程数值验证**：
> - `BlastFurnaceSteelFrame`：`Height=48000 mm ∈ [25000, 95000]`、`Span=16000 mm ∈ [10000, 26000]`，自动派生 5 层炉体环梁、热风炉三层平台与靠炉立柱；
> - `CableStayedBridgePylonAnchor`：`Height=90000 mm ∈ [35000, 260000]`、`Width=24000 mm ∈ [12000, 48000]`，内部自适应箱形塔柱截面并生成 3 道钢锚箱承压板；
> - `TubularKKJointWelded`：主管 `P450x12`（`D=450, T=12`）、支管 `P245x8`（`d=245, t=8`），实算 `β = d/D = 0.544 ∈ [0.20, 0.78]`、`γ = D/(2T) = 18.75 ≤ 25.0`、`D/T = 37.5 ≤ 50.0`、`KkOutOfPlaneAngleDeg = 60° ∈ [45°, 120°]`、`KkTransverseGapMm = 35 mm ∈ [20, 200]`，全部满足 GB 50017-2017 第 13.2 节与三维构造不截断要求。

---

## 5. AI 生成工作流与能力清单自动导出方案

### 5.1 为什么不能把全部能力直接塞进 System Prompt？

156 类构件 + 51 类节点 + 544 条型钢 + 22 条螺栓全量展开为 JSON Schema 超过 120 KB（约 35,000+ Tokens），直接塞进提示词会导致上下文浪费、选型混淆和型钢代号幻觉。因此采用**两阶段按需加载 + 无头自修复闭环**。

### 5.2 能力清单自动导出管线（`DslCapabilityCatalogExporter`）

在无头工具（CLI / 测试钩子 / AutoCAD 命令 `SS_DSL_EXPORT_CAP`）中提供确定性导出器，直接从源码 SSOT 生成以下 3 类产物（随每次发版在 CI 自动生成并做 diff 审计）：

1. **`capability-index.json`（轻量路由索引，约 20 KB）**：
   遍历 `ComponentStandardRegistry.AllEntries`，每条仅输出：
   ```json
   {
     "key": "STRUCT_BLAST_FURNACE_FRAME",
     "kind": "structure",
     "enumName": "BlastFurnaceSteelFrame",
     "displayName": "高炉炉体框架与热风炉平台",
     "category": "参数化构件",
     "subGroup": "化工电力与能源",
     "primaryStandard": "GB 50017",
     "paramGroups": ["Core", "EngineeringLoad"],
     "bounds": [
       { "parameter": "HeightMm", "min": 25000, "max": 95000, "unit": "mm" },
       { "parameter": "SpanMm", "min": 10000, "max": 26000, "unit": "mm" }
     ]
   }
   ```
2. **`capability-groups/<groupName>.schema.json`（按约 18 个参数族拆分的详细 Schema）**：
   由 DTO 反射 + `[DslParamGroup]` 自动生成，包含每个字段的数据类型、单位、默认值、枚举值与 `SteelStructureParams.GetPresetsForType` 预设样例。
3. **`catalog-sections.compact.json` 与 `catalog-bolts.compact.json`**：
   从 `DefaultSectionCatalog.csv` 与 `DefaultBoltCatalog.csv` 按 `SectionShapeType` 分组导出（例如 `HBeam`、`WeldedBox`、`PipeTube`），AI 仅在需要时按截面族检索，杜绝编造不存在的型钢代号。

### 5.3 AI 端到端闭环工作流

```mermaid
sequenceDiagram
    participant U as 工程师
    participant AI as AI 建模 Agent
    participant CAT as Capability Catalog (SSOT导出)
    participant GATE as 无头校验与工程门禁 (net8.0 CLI)
    participant CAD as AutoCAD 插件 (SS_DSL_APPLY)

    U->>AI: 自然语言描述结构需求（轴网/构件/节点）
    AI->>CAT: 阶段1：检索 capability-index.json 锁定目标 enumName 与截面族
    CAT-->>AI: 返回目标类型的 paramGroups、ConstructionBounds 与候选型钢子集
    AI->>AI: 阶段2：按 JSON Schema 2020-12 生成 SteelStructureDSL JSON
    AI->>GATE: 阶段3：调用无头校核（Parser + Validator + EngineeringGate）
    alt 存在 BND-* / β>0.78 / 型钢缺失等 Fail
        GATE-->>AI: 返回结构化 ReviewFinding（含 ActualValue/RequiredValue/Recommendation）
        AI->>AI: 自动修正参数并重试（上限 3 轮）
    end
    GATE-->>U: 输出 Dry-Run 工程校核报告与三维清单预览
    U->>CAD: 确认执行 SS_DSL_APPLY
    CAD->>CAD: DslCadExecutor 事务内依次调用现有 Builder 并写入既有 XData
    CAD-->>U: 完成真实三维建模（支持双击改参/算量/出图）
```

---

## 6. 演进、零改动扩展与 XData 持久化关系

### 6.1 DSL 版本化策略

- **语义化版本（SemVer）**：顶层必填 `dslVersion`（如 `"1.0.0"`）与可选 `minSuiteVersion`（如 `"2.4.0"`）。
- **Additive-Only 原则**：同主版本内（`1.x`）只允许新增可选字段与新枚举值，严禁重命名或删除已有字段。
- **迁移链（`IDslMigrator`）**：跨主版本（`1.x -> 2.0`）时，在 `DslDocumentParser` 之后执行纯 JSON 级迁移器，再进入语义层，旧 DSL 文件永久可重放。
- **前向安全失败**：若旧版插件读取到新版 `dslVersion` 或未识别的枚举值，必须明确报错提示升级插件，严禁静默忽略字段或回退为默认 `PortalFrame`。

### 6.2 新增构件/节点时如何实现 DSL 层“零改动”？

按照以下约定，后续版本（如 v2.5.0 / v2.6.0）每新增一类参数化构件或深化节点时，**DSL 解析层、校验层、IR 层、执行层均无需修改一行代码**：

1. 在 `ParametricStructureType` 或 `ConnectionType` 新增枚举项；
2. 在 `ComponentStandardRegistry.BuildAllEntries()` 登记 `StandardCatalogEntry` 并用 `.WithBound(...)` 声明构造边界；
3. 几何与计算逻辑继续复用现有 `SteelStructureParams` / `ConnectionDesignInput`（若确需新增专题字段，仅在对应 DTO 属性上加 `[DslParamGroup("NewFamily")]`）；
4. CI 构建时自动运行 `DslCapabilityCatalogExporter` 刷新 `capability-index.json` 与 Schema，AI 立即获得新构件能力。

### 6.3 XData 持久化与 DSL 的关系

**核心架构铁律：DSL 是“意图输入与批量生成协议”，不是“DWG 图元持久化格式”。**

- DSL 执行后创建的所有图元，必须 **100% 走现有存储链路**：
  - 参数化构件走 `SteelDataStorage.WriteParams`（写 `STEEL_STRUCTURE_SUITE_PARAM_V2`）；
  - 深化节点走 `ConnectionDataStorage.SaveConnectionGroupAndData`（写 `STEEL_CONN_DATA_V1` 与 `AcDbGroup`）；
  - 轴网走 `AxisGridStorage.WriteParams` + `WriteAnchor`（写 `SS_AXIS_GRID_PARAM_V1` / `SS_AXIS_GRID_ANCHOR_V1`），联动构件写 `SS_AXIS_GRID_SOURCE_V2` 与 `SS_GRID_LINK_LEDGER`。
- **工程收益**：AI 用 DSL 建出的模型与人工点按钮建出的模型在 DWG 数据库里**完全等价**，天然兼容双击改参、`SteelGripOverrule` 夹点拖拽、`SteelOsnapOverrule` 捕捉、`MaterialTakeoffService` 算量、`BatchDrawingService` 批量出图和 `DstvNcExportService` 数控导出。
- **可选溯源信息**：如需支持“修改 DSL 后增量更新”，仅在数据库命名对象字典（NOD）新增只读映射表 `SS_DSL_TRACE_V1`（记录 `dslNodeId -> Handle` 映射与 DSL Hash），绝不向任何既有实体的 XData 塞入 DSL 文本。

---

## 7. 风险与绝对不建议做的事

严格对照 `AGENTS.md` 与源码关键不变量，以下 6 项红线在 DSL 落地过程中**绝对不可触碰**：

1. **严禁修改或绕开现有 XData/XRecord 格式**：
   不得改动 `STEEL_STRUCTURE_SUITE_PARAM_V2`、`STEEL_CONN_DATA_V1`、`SS_AXIS_GRID_*`、`STEEL_BRACE_DATA_V1` 的键名或序列化结构；旧图向后兼容是硬红线。
2. **严禁绕开 `AxisGridBuilder.Draw` 与 `AxisGridStorage.WriteAnchor` 流程**：
   `AxisGridStorage.TryReadPlacedParams`（L84–114）依赖创建时写入的 `SS_AXIS_GRID_ANCHOR_V1` 锚点与当前实体的差值来修正用户 `MOVE` 轴网后的位移；若 DSL 自己画轴线而不走 `AxisGridBuilder.Draw`，将直接破坏 `SS_GRID_EDIT`、`MOVE` 位移修正及 `AxisGridModelingService.SyncGridMembers` 联动。
3. **严禁破坏 Ribbon 6 面板与 `ComponentStandardRegistry` 审计约束**：
   `MenuStandardsAndLinkageTests` 强制校验 `ComponentStandardRegistry.AuditMenuArchitecture().IsClean`（6 个面板、无重复命令、156 构件 + 51 节点全覆盖、无缺失规范依据），且 `AGENTS.md` 严禁更换 Ribbon 视觉风格或新增自定义图标。新增的 DSL 命令（如 `SS_DSL_APPLY`、`SS_DSL_EXPORT_CAP`）应仅作为纯文字命令条目挂入现有“库与管理”或“帮助与系统”面板。
4. **严禁通过 `SendStringToExecute` 拼接 AutoCAD 命令行脚本实现 DSL**：
   命令行方式无法保证事务原子性，极易被 `SteelPlacementJig` / `AssemblyPlacementJig` 交互拾取阻塞，且无法拿到精准 `ObjectId` 建立节点与主次构件的 `Handle` 关联。
5. **严禁允许 DSL 直接构造不完整的节点实体**：
   `AGENTS.md` 明确要求“新增节点必须包含主构件、连接板、螺栓等完整装配，不允许只画一块板”。DSL 节点建模必须统一走 `Connection3DSolidBuilder.BuildAndPersistConnectionGroup`。
6. **严禁在 DSL 中静默吞掉截面缺失或越界参数**：
   `SectionCatalogService.GetSectionOrDefault` 会在查不到截面时静默回退默认截面；DSL 语义层必须使用 `SectionCatalogService.TryFindByName`，遇到 AI 编造的截面名必须硬报错并给出最相近的真实规格列表，防止“画错截面却看似成功”。

---

## 8. 分阶段落地路线图（Phase 1 / Phase 2 / Phase 3）

### Phase 1：无头核心引擎、能力清单导出与节点边界补齐（纯 .NET，零 CAD 风险）

- **范围**：
  1. 在 `Domain/Dsl/` 与 `Services/Dsl/` 新增 `DslDocument`、`DslDocumentParser`、`DslSemanticValidator`、`DslIrCompiler`、`DslEngineeringGate`、`DslCapabilityCatalogExporter`；
  2. 在 `ConnectionReviewService.cs` 补充通用 `AppendConnectionConstructionBoundCheck`（消费 `ComponentStandardRegistry.ConstructionBounds`）及 `TubularKKJointWelded` 的 `β ≤ 0.78` 显式校核；
  3. 导出 `capability-index.json`、`catalog-sections.compact.json`、`catalog-bolts.compact.json` 与 `dsl-v1.0.schema.json`；
  4. 将全部无头 DSL 文件链接入 `SteelStructureSuite.Tests.csproj`，补齐单元测试。
- **验收标准**：
  - `dotnet test SteelStructureSuite.Tests` 全绿（原有单测 0 回归 + 新增 ≥ 40 条 DSL 解析/校验/边界/能力导出/端到端 Dry-Run 单测）；
  - 导出脚本自动覆盖全部 156 类 `ParametricStructureType`、51 类 `ConnectionType`、544 条型钢与 22 条螺栓，覆盖率 100%；
  - 本文档第 4.2 节完整示例 JSON 通过无头 `DslDocumentParser → DslSemanticValidator → DslIrCompiler → DslEngineeringGate` 全链路校核，0 Fail。

### Phase 2：CAD 事务执行器与全品类三维落图（AutoCAD R23/R24/R25）

- **范围**：
  1. 新增 `Services/Dsl/Cad/DslCadExecutor.cs` 与 `Commands/DslCommands.cs`（提供 `SS_DSL_APPLY`、`SS_DSL_DRYRUN`、`SS_DSL_EXPORT_CAP` 命令）；
  2. 打通 `AxisGridBuilder.Draw` → `AxisGridModelingService.Generate*` → `SteelStructureBuilder.AppendToCurrentDatabase` / `AppendZoneAssemblyAsIndependentMembers` / `BuildExtendedComponent3D` → `Connection3DSolidBuilder.BuildAndPersistConnectionGroup` → `AssemblyGroupService.AssignGroup` 全链路；
  3. 写入只读溯源字典 `SS_DSL_TRACE_V1`（NOD），并在异常时支持事务完整回滚。
- **验收标准**：
  - R23/R24/R25（`net48` ×2 + `net8.0-windows`）真实编译 0 Error；
  - `MenuStandardsAndLinkageTests` 中 `AuditMenuArchitecture().IsClean == true` 保持通过；
  - 在 AutoCAD 实机执行 `SS_DSL_APPLY` 加载第 4.2 节示例后：生成的轴网支持 `MOVE` 后 `SS_GRID_EDIT` 无偏移回归、3 类构件支持双击改参、2 类节点包含完整主构件/连接板/螺栓/焊缝实体，且 `MaterialTakeoffService` 与 `ConnectionBomTakeoffAggregator` 算量正常。

### Phase 3：AI 自修复闭环、增量更新与反向导出（生态成熟期）

- **范围**：
  1. 提供独立无头 CLI（`SteelStructureSuite.DslCli`，复用 `net8.0` 无头核心）作为 MCP Tool / Function Calling 后端，支持 AI Agent 自主执行“检索能力清单 → 生成 DSL → 无头工程校核 → 按 `ReviewFinding` 自动修正”；
  2. 基于 `SS_DSL_TRACE_V1` 实现 DSL 差分增量更新（仅更新变更参数对应的 `Handle`，复用 `SteelStructureBuilder.UpdateStructureInDatabase` 与 `AxisGridModelingService.SyncGridMembers`）；
  3. 提供 `SS_DSL_EXPORT_SELECTION`：从现有 DWG 选中图元的 XData 反向导出标准 DSL JSON，实现“既有工程图 → AI 理解与批量改图”的双向闭环。
- **验收标准**：
  - AI 端到端基准集（覆盖 20 个跨行业自然语言场景：厂房、管廊、高炉、斜拉桥索塔、KK 节点等）一次或经 ≤ 2 轮自修复后 Dry-Run 通过率 ≥ 95%；
  - 增量更新修改轴距或构件截面时，原未变更图元的 `Handle` 与既有 XData 保持不变，无孤儿图元残留；
  - 反向导出再导入（Round-Trip）的几何包围盒与 BOM 总重误差 < 0.1%。