# GitHub Issue #1 缺陷分析与修复报告

- **关联 Issue**: `zly258/SteelStructureSuite#1`
- **基线版本**: `v2.4.1` (`main` @ `98041efbfc67105808d354f6ad4d8e5ebe6ff649`)
- **问题摘要**: 管道支吊架放置失败、识别不出对应型号、行业分类打开错误、支吊架生成分散的三维块，以及优化支吊架分类（增加支吊架细分子分类）。

---

## 一、8 类扩展管道支吊架（ID 44–51）全链路缺陷溯源

涉及的 8 类扩展工业管道支吊架（`ParametricStructureType` ID 44–51）：
1. `PipeSpringHanger` (44) — 可变弹簧支吊架 (`VS/TD`)
2. `PipeConstantSpringHanger` (45) — 恒力弹簧支吊架 (`PH/LH`)
3. `PipeGuideStopSupport` (46) — 导向与限位管架 (`J1/J2/J3`)
4. `PipeAnchorFixedSupport` (47) — 刚性固定管架 (`G1/G2/J8`)
5. `PipeSlidingPtfeShoe` (48) — PTFE 聚四氟乙烯滑动管托 (`E1/E2`)
6. `PipeCryogenicInsulatedSupport` (49) — 保冷隔热管托 (`E6/E7`)
7. `PipeRiserClampSupport` (50) — 垂直立管承重管夹 (`F1/F4`)
8. `PipeSwayBraceSnubber` (51) — 刚性拉撑/防振阻尼支架 (`A6/B4`)

### 缺陷 1：经由构件库（`SS_PARAM_CATALOG` / `SS_CAT_PIPE`）放置 8 类扩展支吊架 100% 失败，且无交互预览与算量

- **故障链路**：
  1. `ModelingCommands.OpenCatalogForGroup` (`ModelingCommands.cs:4464`) 与 `OpenParametricCatalogModal` (`4442`) 判断 `catalog.SelectedStructureType.HasValue` 为真，统一路由至 `CreateStructureInteractive(type, lockType: true)`。
  2. `CreateStructureInteractive` 调用 `SteelStructureBuilder.BuildCombinedSolid(p)` → `BuildDetailedParts(p)`。
  3. `SteelStructureBuilder.BuildDetailedParts` (`SteelStructureBuilder.cs:1820–1830`) 仅将旧 9 类支吊架（ID 35–43：`PipeCantileverSupport`..`PipeAdjustableSupport`）分派给 `PipeSupportBuilder.BuildParts`，**完全遗漏 ID 44–51**；而 `default:` 分支 (`1956–1959`) 仅检查 `IsRound3ExtendedComponent`（ID 79–155），导致 `parts` 为空、`BuildCombinedSolid(p)` 返回 `null`，放置 100% 失败。
  4. 同源遗漏还存在于 `SteelStructureBuilder.BuildFastPreviewWireframeLines` (`764–774`，交互拖拽无预览)、`SteelStructureBuilder.CalculateBillItems` (`5517–5527`，算量为空) 与 `PipeSupportBuilder.BuildParts` / `BuildPreviewWireframe` / `CalculateBillItems`。
  5. `ModelingCommands.CreateDefaultParamsForType` (`5651–5713`) 未初始化 ID 44–51 默认参数，落入通用门式刚架默认尺寸（`Span=12000, Length=24000, Height=6000, PipeNominalDia=0`）。

### 缺陷 2：参数窗口识别不出对应型号与分类

- **故障链路**：
  1. `SteelStructureParams.IsPipeSupport` (`SteelStructureParams.cs:208–217`) 仅判断旧 9 类支吊架，对 ID 44–51 返回 `false`，导致 `StructureEditWindow` (`StructureEditWindow.xaml.cs:797`) 隐藏整个管道支吊架专属参数区（公称管径 DN、生根形式、配套管卡、管道数量与中心距）。
  2. `SteelStructureParams.StructureTypeDisplayName` (`299–307`) 遗漏 ID 44–51，界面与图元摘要回退为裸英文枚举名（如 `PipeSpringHanger`），无法识别并展示对应国标/行标型号系列（`VS/TD`、`PH/LH`、`J1/J2/J3`、`G1/G2/J8`、`E1/E2`、`E6/E7`、`F1/F4`、`A6/B4`）。
  3. `SteelStructureParams.CategoryDisplayName` (`442–451`)、`BuildSummary` (`744–758`)、`GetPresets` (`874–936`) 同样遗漏 ID 44–51，预设型号列表回退为通用门刚工况。

### 缺陷 3：支吊架直接生成分散的三维块

- **故障链路**：
  1. `ConnectionDetailingCommands.ExecutePipeSupportCommand` (`ConnectionDetailingCommands.cs:822–830`) 调用 `Extended3DSolidBuilders.BuildPipeSupport3D(db, tr, ms, origin, input, result)` 后直接丢弃返回的 `List<ObjectId>`。
  2. `Extended3DSolidBuilders.BuildPipeSupport3D` (`Extended3DSolidBuilders.cs:107–125`) 将 10–20 个独立 `Solid3d`（弹簧筒、法兰、吊杆、管卡、螺母、底板等）逐个写入模型空间，未执行 AutoCAD `Group` 编组，导致 CAD 中表现为彼此分离的散落三维实体块。

### 缺陷 4：行业分类打开错误与支吊架分类扁平

- **故障链路**：
  1. `SteelRibbonBuilder.CreateMergedCascadeDropdown` (`SteelRibbonBuilder.cs:259–287`) 构建「行业分类」下拉菜单时，一级行业项 `catItem` 未绑定 `CommandParameter` 与 `CommandHandler`（点击行业名称无响应或触发异常），且 `GRP_BRIDGES`（钢桥工程）缺少对应的行业入口映射；在 AutoCAD `RibbonMenuButton` 控件下，含数十项子菜单的深层嵌套易出现展开/点击错位。
  2. `ComponentStandardRegistry` (`370–398`, `1379–1468`) 中 18 类管道支吊架全部平铺在同一 `SubGroup = "管道支吊架"` 下，`ParametricCatalogWindow` 左侧行业树也不支持展开二级子分类，导致选型查找效率低。

---

## 二、修复与优化方案总览

1. **补齐 ID 44–51 参数识别、默认参数与型号体系**（`SteelStructureParams.cs`、`ModelingCommands.cs`）：
   - `IsPipeSupport`、`StructureTypeDisplayName`、`CategoryDisplayName`、`BuildSummary`、`GetPresets` 全面覆盖 ID 44–51，显式展示标准型号系列与 DN 规格预设；`CreateDefaultParamsForType` 为 8 类支吊架提供工程合理的默认尺寸与管径。
2. **打通构件库 3D 一体化实体构建、实时线框预览与材料算量**（`PipeSupportBuilder.cs`、`SteelStructureBuilder.cs`）：
   - `SteelStructureBuilder` 的 `BuildDetailedParts`、`BuildFastPreviewWireframeLines`、`CalculateBillItems` 统一路由全部 17 类（ID 35–51）至 `PipeSupportBuilder`。
   - `PipeSupportBuilder` 补齐 ID 44–51 的真实三维零件构建、线框预览与 BOM 算量，经 `BuildCombinedSolid` 生成一体化参数化三维实体（不改动既有 XData 格式）。
3. **解决 `SS_PS_*` 分散三维块问题**（`Extended3DSolidBuilders.cs`）：
   - 在 `BuildPipeSupport3D` 写入实体后，调用 `GroupCreatedEntities(db, tr, createdIds, groupName, description)` 自动在 `db.GroupDictionaryId` 中创建 `Selectable = true` 的 AutoCAD `Group`（零 XData 格式变动），实现整套支吊架单点整选、整体移动与删除。
4. **修复行业分类入口并细化管道支吊架 5 大子分类**（`SteelRibbonBuilder.cs`、`ComponentStandardRegistry.cs`、`ParametricCatalogWindow.xaml.cs`）：
   - `SteelRibbonBuilder` 为「行业分类」各一级行业项绑定对应 `SS_CAT_*` 命令（`GRP_BRIDGES` 回退至 `SS_PARAM_CATALOG`），并在子菜单顶部增加「在构件库中打开该行业分类」快捷入口。
   - `ComponentStandardRegistry` 保留 `GRP_PIPE_SUPPORTS` 顶层分组与全部既有命令映射（零增删、100% 通过 `AuditMenuArchitecture().IsClean`），通过 `SubGroup` 将 18 类管道支吊架细分为 **5 大子分类**：
     - `弹簧支吊架`（可变弹簧、恒力弹簧）
     - `刚性型钢管架`（悬臂管架、三角管架、L形/倒L架、T形/倒T架、门形/倒门架）
     - `吊架与立管支架`（单杆吊架、双杆吊架、立管管夹、耳轴支腿）
     - `导向与固定支座`（导向限位、固定管架）
     - `管托滑移与拉撑防振`（管道管托、PTFE滑托、保冷管托、可调支架、刚性拉撑）
   - `ParametricCatalogWindow` 左侧树在具备多子分类的行业节点（如管道支吊架）下自动展开二级子分类节点，支持点击子分类精准筛选卡片。
