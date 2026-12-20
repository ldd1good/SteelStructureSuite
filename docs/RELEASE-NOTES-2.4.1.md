[简体中文](#简体中文) | [English](#english)

## 简体中文

发布 **SteelStructureSuite 2.4.1**：新增 **AI 建模 DSL（SteelStructureDSL v1.0）**——AI 通过一段 JSON 即可驱动全部 156 类参数化构件、51 类深化节点、轴网与成套装配的创建、批量生成与增量改图，产物与人工命令建模在 DWG 数据库完全等价；同步发布 **ZWCAD 2026** 版（DSL 全量同步）。

### 新增

- **无头 DSL 核心引擎**：JSON 解析（JSON Schema 2020-12 校验）、语义校验与默认值填充、IR 编译（按依赖拓扑排序）；工程门禁 100% 复用既有验算引擎（GB 50017 挠度/稳定/焊缝、BND-* 构造边界、KK 节点 β≤0.78），DSL 层不重写任何规范公式，参数定义由 `ComponentStandardRegistry` 元数据自动派生——新增构件类型时 DSL 层零改动。
- **CAD 事务执行器**：`SS_DSL_APPLY` 选 JSON 文件落图，`DocumentLock` 下按 IR 顺序调用与人工命令完全相同的建模服务，失败按"装配组→节点组→实体→轴网联动件→轴网"严格逆序原子回滚；溯源写入 NOD `SS_DSL_TRACE_V1`。
- **预检与能力清单**：`SS_DSL_DRYRUN` 不动图输出逐条校验报告（含规范条款与实际值/要求值）；`SS_DSL_EXPORT_CAP` 导出能力清单 4 件套（156+51 类选型索引、544 条型钢、22 条螺栓、JSON Schema），作为 AI 生成的参数边界与格式约束。
- **增量更新**：字段级差分（`ChangedFields` + `UnchangedNodeIds`），仅更新变更项——参数变更走 `UpdateStructureInDatabase` 原位更新、轴网走 `SyncGridMembers`、节点删除重建；**未变更图元 Handle 与 XData 保持不变**。
- **反向导出**：`SS_DSL_EXPORT_SELECTION` 框选既有图元，只读 XData 生成标准 DSL JSON（零修改图元），自动 Round-Trip 一致性自检——既有工程图可交给 AI 理解与批量改图。
- **自修复闭环**：校验失败时按建议自动修复（真实目录换相邻规格，不编造），≤2 轮收敛，无进展早停并明确提示需人工调整项。
- **无头 CLI**：`SteelStructureSuite.DslCli`（catalog / validate / apply / diff 四命令，net8.0，零第三方依赖），AI Agent 无需打开 CAD 即可完成"生成→校验→自修复→出执行计划"。
- **Agent Skill**：`skills/steelstructure-dsl/` 内置 AI 工作说明书、能力清单快照与 3 个经全闸门验证的场景示例。
- **双路径一致性保证**：DSL 与人工命令在服务层/存储层完全汇合，产物可被 `SS_EDIT`、算量 BOM、批量出图、DSTV 数控导出等全部下游流程正常处理，旧图向后兼容（XData 格式零改动）。

### 质量校验

- R23（AutoCAD 2019–2020）/ R24（2021–2024）/ R25（2025–2026）编译 **0 error**；ZWCAD 2026 编译 0 error。
- 单元测试 **573 / 573** 通过（较 2.4.0 的 471 条新增 102 条 DSL 测试）。
- 20 场景跨行业 AI 基准集（厂房/管廊/高炉/索塔/KK 节点/阻尼器等 20 个互不重复类型）经 ≤2 轮自修复后通过率 **≥ 95%**。
- 冷启动真实性验证：仅凭能力清单生成的厂房与索塔 DSL 通过类型/规格/边界/引用/CLI 五道验收闸门。

### 发布产物与校验

| 文件 | 平台 / 目标环境 | 说明 |
|---|---|---|
| `SteelStructureSuite-2.4.1-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup 安装程序 |
| `SteelStructureSuite-bundle-2.4.1.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | 绿色 Autodesk Bundle 压缩包 |
| `SteelStructureSuite-ZWCAD-2.4.1-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup 安装程序（含 DSL） |
| `SteelStructureSuite.DslCli/` | Windows x64 / .NET 8 | AI 无头 CLI（catalog/validate/apply/diff） |

```text
327106da47a5b934c631d263a5570e76b53a95cd2fb2f72420411e411a516a6b  SteelStructureSuite-2.4.1-setup.exe
7fa09553921c79cd5699c117439c4ce5fa5da0f8dbdbcc7ed341c74b677ee964  SteelStructureSuite-bundle-2.4.1.zip
b09a93c25057e8e801e92d6fd878e01e4a0b42f1046318b312353c4dac33361e  SteelStructureSuite-ZWCAD-2.4.1-setup.exe
```

**完整变更记录**：https://github.com/zly258/SteelStructureSuite/compare/v2.4.0...v2.4.1

---

## English

Releases **SteelStructureSuite 2.4.1**: introduces the **AI modeling DSL (SteelStructureDSL v1.0)** — a JSON document that drives creation, batch generation and incremental editing of all 156 parametric components, 51 deepened connections, axis grids and zone assemblies, producing DWG entities fully equivalent to manual command modeling. A matching **ZWCAD 2026** build with the full DSL is included.

### Added

- **Headless DSL core engine**: JSON parsing (JSON Schema 2020-12), semantic validation with default hydration and IR compilation (dependency-sorted execution plan). The engineering gate reuses the existing calculation engines (GB 50017 deflection/stability/weld, BND-* construction bounds, KK-joint β ≤ 0.78) without rewriting any code formula; parameter definitions derive automatically from `ComponentStandardRegistry` metadata — adding new component types requires zero DSL-layer changes.
- **Transactional CAD executor**: `SS_DSL_APPLY` applies a DSL file under `DocumentLock` by calling exactly the same modeling services as manual commands, rolling back in strict reverse order (assembly groups → connections → entities → grid members → grid) on failure; provenance is written to NOD `SS_DSL_TRACE_V1`.
- **Dry-run and capability catalog**: `SS_DSL_DRYRUN` validates without touching the drawing; `SS_DSL_EXPORT_CAP` exports the capability catalog (156+51 types, 544 sections, 22 bolts, JSON Schema) as the AI generation constraint.
- **Incremental update**: field-level diffing updates only changed items — in-place via `UpdateStructureInDatabase`, grids via `SyncGridMembers`, connections rebuilt; **unchanged entities keep their Handles and XData**.
- **Reverse export**: `SS_DSL_EXPORT_SELECTION` reads XData from selected entities (zero modification) and emits standard DSL JSON with an automatic Round-Trip consistency check.
- **Self-repair loop**: failures trigger automatic fixes using real catalog sections (≤2 rounds, early-stop on stagnation with explicit "needs manual adjustment" reporting).
- **Headless CLI**: `SteelStructureSuite.DslCli` (catalog / validate / apply / diff, net8.0, zero third-party dependencies) as the MCP/Function-Calling backend for AI agents.
- **Agent Skill**: `skills/steelstructure-dsl/` bundles the AI workflow guide, capability snapshots and three fully verified scenario examples.
- **Dual-path consistency**: DSL and manual commands converge on the same services and storage; outputs are fully compatible with `SS_EDIT`, BOM takeoff, batch drawings and DSTV NC export; legacy drawings remain compatible (XData formats untouched).

### Quality

- R23/R24/R25 (AutoCAD 2019–2026) builds with **0 errors**; ZWCAD 2026 build 0 errors.
- Unit tests **573 / 573** pass (102 new DSL tests over the 471 baseline of 2.4.0).
- A 20-scenario cross-industry AI benchmark reaches **≥ 95%** executable rate within two repair rounds.
- Cold-start verification: factory and pylon DSLs generated from the capability catalog alone passed all five acceptance gates.

### Release Assets

| File | Platform / Target | Note |
|---|---|---|
| `SteelStructureSuite-2.4.1-setup.exe` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Inno Setup installer |
| `SteelStructureSuite-bundle-2.4.1.zip` | Windows x64 / AutoCAD & Plant 3D 2019–2026 | Portable Autodesk Bundle |
| `SteelStructureSuite-ZWCAD-2.4.1-setup.exe` | Windows x64 / ZWCAD 2025–2026 | Inno Setup installer (with DSL) |
| `SteelStructureSuite.DslCli/` | Windows x64 / .NET 8 | Headless AI CLI |

```text
327106da47a5b934c631d263a5570e76b53a95cd2fb2f72420411e411a516a6b  SteelStructureSuite-2.4.1-setup.exe
7fa09553921c79cd5699c117439c4ce5fa5da0f8dbdbcc7ed341c74b677ee964  SteelStructureSuite-bundle-2.4.1.zip
b09a93c25057e8e801e92d6fd878e01e4a0b42f1046318b312353c4dac33361e  SteelStructureSuite-ZWCAD-2.4.1-setup.exe
```

**Full changelog**: https://github.com/zly258/SteelStructureSuite/compare/v2.4.0...v2.4.1
