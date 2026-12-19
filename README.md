<h1 align="center">SteelStructureSuite</h1>

<p align="center">面向 AutoCAD / ZWCAD (x64) 的参数化钢结构三维建模、材料统计与施工详图套件。</p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

> **开源免费声明**：本软件开源免费（GPL-3.0），作者**从未授权任何人或机构售卖本软件**。任何通过付费渠道获取本软件的售卖行为均与作者无关，请勿购买。官方获取渠道只有本仓库源码与 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)。

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a> <img src="https://img.shields.io/badge/AutoCAD-2019--2026%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2026 x64"> <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 and 8.0"> <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64"> <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a> <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

 **SteelStructureSuite（参数化钢结构套件）** 在 AutoCAD (x64) 上基于 Autodesk ApplicationPlugins Bundle 规范集成，随宿主启动自动加载并在顶部生成专属「参数化钢结构」功能区；在 ZWCAD 2026 (x64) 上通过 `NETLOAD` 手动加载 `SteelStructureSuite.dll` 即可使用（Ribbon 随即激活）。套件内置 **156 类参数化钢结构构件 + 51 类深化节点**，覆盖 9 大行业分类，每一类都生成 AutoCAD 真实三维实体并附带完整算量。

<p align="center">
  <a href="./docs/MODEL-CATALOG.md"><img src="https://img.shields.io/badge/模型库-156%20类构件%20%2B%2051%20类节点-F59E0B?style=for-the-badge" alt="模型库清单"></a>
  <a href="./docs/MODEL-CATALOG.md"><img src="https://img.shields.io/badge/图库图片-245%20张真实三维图-3776AB?style=for-the-badge" alt="图库图片"></a>
</p>

## 模型库概览

**9 大行业分类 · 156 类参数化构件 · 51 类深化节点 · 245 张 AutoCAD 实拍三维图**

以下 24 张图全部由插件在 AutoCAD 中实时建模后直接截图（西南等轴测 · 真实视觉样式），未使用任何示意贴图。

| 单跨门式刚架 | 多跨连续门架 | 轻钢厂房成套 | 人字斜撑框架 |
|---|---|---|---|
| [<img src="./docs/images/components/PortalFrame.png" width="260" alt="单跨门式刚架">](./docs/images/components/PortalFrame.png) | [<img src="./docs/images/components/MultiSpanPortalFrame.png" width="260" alt="多跨连续门架">](./docs/images/components/MultiSpanPortalFrame.png) | [<img src="./docs/images/components/PortalHallAssembly.png" width="260" alt="轻钢厂房成套">](./docs/images/components/PortalHallAssembly.png) | [<img src="./docs/images/components/BracedFrame.png" width="260" alt="人字斜撑框架">](./docs/images/components/BracedFrame.png) |

| 四柱空间平台 | 螺旋盘梯 | 跨线过桥梯 | 护笼钢直梯 |
|---|---|---|---|
| [<img src="./docs/images/components/SpacePlatform.png" width="260" alt="四柱空间平台">](./docs/images/components/SpacePlatform.png) | [<img src="./docs/images/components/SpiralStair.png" width="260" alt="螺旋盘梯">](./docs/images/components/SpiralStair.png) | [<img src="./docs/images/components/CrossoverStairBridge.png" width="260" alt="跨线过桥梯">](./docs/images/components/CrossoverStairBridge.png) | [<img src="./docs/images/components/SafetyCagedLadder.png" width="260" alt="护笼钢直梯">](./docs/images/components/SafetyCagedLadder.png) |

| 管廊成套区段 | 设备框架成套 | 钢平台成套 | 钢雨棚成套 |
|---|---|---|---|
| [<img src="./docs/images/components/PipeRackAssembly.png" width="260" alt="管廊成套区段">](./docs/images/components/PipeRackAssembly.png) | [<img src="./docs/images/components/EquipmentFrameAssembly.png" width="260" alt="设备框架成套">](./docs/images/components/EquipmentFrameAssembly.png) | [<img src="./docs/images/components/PlatformAssembly.png" width="260" alt="钢平台成套">](./docs/images/components/PlatformAssembly.png) | [<img src="./docs/images/components/CanopyAssembly.png" width="260" alt="钢雨棚成套">](./docs/images/components/CanopyAssembly.png) |

| 塔器环形平台 | 立式塔器裙座 | 变电站龙门构架 | 空间网架单元 |
|---|---|---|---|
| [<img src="./docs/images/components/TowerCircularPlatform.png" width="260" alt="塔器环形平台">](./docs/images/components/TowerCircularPlatform.png) | [<img src="./docs/images/components/VerticalVesselSkirt.png" width="260" alt="立式塔器裙座">](./docs/images/components/VerticalVesselSkirt.png) | [<img src="./docs/images/components/SubstationGantryFrame.png" width="260" alt="变电站龙门构架">](./docs/images/components/SubstationGantryFrame.png) | [<img src="./docs/images/components/SpaceGridTruss.png" width="260" alt="空间网架单元">](./docs/images/components/SpaceGridTruss.png) |

| 可变弹簧支吊架 | 恒力弹簧支吊架 | 保冷深冷管托 | 聚四氟乙烯滑托 |
|---|---|---|---|
| [<img src="./docs/images/components/PipeSpringHanger.png" width="260" alt="可变弹簧支吊架">](./docs/images/components/PipeSpringHanger.png) | [<img src="./docs/images/components/PipeConstantSpringHanger.png" width="260" alt="恒力弹簧支吊架">](./docs/images/components/PipeConstantSpringHanger.png) | [<img src="./docs/images/components/PipeCryogenicInsulatedSupport.png" width="260" alt="保冷深冷管托">](./docs/images/components/PipeCryogenicInsulatedSupport.png) | [<img src="./docs/images/components/PipeSlidingPtfeShoe.png" width="260" alt="聚四氟乙烯滑托">](./docs/images/components/PipeSlidingPtfeShoe.png) |

| 工业钢烟囱 | 格构式柱 | 皮带机通廊桁架 | 撬装设备底座 |
|---|---|---|---|
| [<img src="./docs/images/components/SteelChimneyStack.png" width="260" alt="工业钢烟囱">](./docs/images/components/SteelChimneyStack.png) | [<img src="./docs/images/components/LatticeLacedColumn.png" width="260" alt="格构式柱">](./docs/images/components/LatticeLacedColumn.png) | [<img src="./docs/images/components/ConveyorGalleryTruss.png" width="260" alt="皮带机通廊桁架">](./docs/images/components/ConveyorGalleryTruss.png) | [<img src="./docs/images/components/EquipmentSkidBase.png" width="260" alt="撬装设备底座">](./docs/images/components/EquipmentSkidBase.png) |

**[查看全部 156 类构件 + 51 类节点的完整图库清单（含分类、命令、规范来源）→](./docs/MODEL-CATALOG.md)**

## 构件库分类与数量

**18 管道支吊架 · 17 电力冶金 · 20 特种构件 · 10 区域组合 · 26 厂房框架 · 9 平台梯道 · 11 化工设备 · 5 型钢绘制 · 32 深化节点**

| 行业分类 | 构件数量 | 代表构件 | 主要规范依据 |
|---|---:|---|---|
| 管道支吊架 | 18 | 可变/恒力弹簧吊架、PTFE 滑托、保冷管托、立管管夹 | HG/T 21629、GB/T 17116.2、SH/T 3073 |
| 电力冶金 | 17 | 变电站龙门构架、独立避雷针、主变门型构架、电缆沟支架、光伏支架、风机塔筒 | DL/T 5218、DL/T 5221、16G519、19G518、NB/T 10115、NB/T 10907 |
| 特种构件 | 20 | 空间网架、格构柱、钢烟囱、钢筒仓、单轨吊梁、球面网壳、人行天桥 | JGJ 7、GB 50017、GB 50051、GB 50077、JGJ 257、CJJ 69 |
| 区域组合 | 10 | 厂房柱列、管廊区段、轻钢厂房、设备框架、钢雨棚成套 | GB 50017、GB 51022、SH/T 3055 |
| 厂房框架 | 26 | 单/多跨门架、高低跨/吊车/天窗门架、墙梁、隅撑、拉条、伸臂/腰/转换桁架 | GB 51022、GB 50017、SH/T 3070、JGJ 99 |
| 平台梯道 | 9 | 四柱平台、螺旋盘梯、直跑斜梯、护笼直梯、跨线过桥梯 | GB 4053.1/.2/.3、GB 50017 |
| 化工设备 | 11 | 容器鞍座、塔器环形平台、塔器裙座、加劲管托、罐顶栏杆、多层管廊、工业炉框架、储罐、冷箱 | NB/T 47041、NB/T 47042、HG/T 21574、SH/T 3070、GB 50341 |
| 型钢绘制 | 5 | 直线型钢、弧形型钢、螺旋型钢、型钢立柱、参数化钢板 | GB 50017、GB/T 11263、GB/T 709 |
| 钢桥工程 | 6 | 单箱双室/单箱单室/单箱多室/扁平流线型钢箱梁桥、系杆拱桥（钢管拱）、钢桁梁桥 | JTG D64-2015、JTG/T D64-01-2015、GB/T 714-2015、JTG/T 3650-2020、GB 50923-2013 |
| **合计** | **156** | 另含 51 类深化节点（刚接/铰接/柱脚/管相贯） | 13 个标准系列 |

> 数量与分类由 `tools/Update-ModelCatalog.ps1` 直接从源码注册表统计生成，随代码同步更新。

## 核心亮点

| 亮点能力 | 工程价值 |
|---|---|
| 156 类行业参数化构件 | 9 大行业分类：管道支吊架 18、电力冶金 17、特种构件 20、区域组合 10、厂房框架 26、平台梯道 9、化工设备 11、型钢绘制 5、钢桥工程 6；另含 51 类深化节点，全部生成 AutoCAD 真实三维实体并支持完整算量。 |
| 5 大紧凑功能区 + 行业树形图库 | 顶部 Ribbon 按「模型管理 / 参数化构件 / 建模辅助 / 算量出图 / 帮助与规范」5 大面板紧凑排布；保留 `构件库`（`SS_PARAM_CATALOG`）大按钮（支持行业分类树、常用收藏、真实三维图库预览与搜索），同时在 Ribbon 直接提供常用快捷入口与 8 大专业分类下拉。 |
| 5 大类 24 种型钢截面库 | 内置 `DefaultSectionCatalog.csv` 共 176 条预置规格，成对保存「类型 + 截面」并校验全局名称唯一，支持 2D 实时轮廓预览、手册单重修正及 CSV/Excel 导入导出。 |
| 真实参数与自由组合体模板库 | 每种构件内置 3 种常用预设，并接入本地 JSON 模板库（`Templates.json`）与自由组合体模板库（`AssemblyTemplates.json`）；模板管理支持分类树、模糊检索、JSON 导入导出及组合体 `DrawJig` 旋转预览放置。 |
| 材料统计与高精度施工详图 | 按截面规格、材质、单长及组合体分项统计累重并导出 `.xlsx`（`SS_BOM`）；`SS_DRAWING`（单个出图）与 `SS_BATCHDRAW`（批量出图）输出国标 A1–A4 施工详图。 |
| 自由组合、节点切平与立面斜撑 | 支持 `SS_GROUP`/`SS_UNGROUP` 逻辑编组、`SS_BRACE` 选柱一键布置标准立面斜撑、`SS_TRIM_MEMBER` 多类型规范节点切平，以及 `SS_LINE2STEEL`（直线/LWPOLYLINE，自动补转角圆弧）与 `SS_ARRAY` 三维阵列。 |
| 统一 HTML 用户手册 | `SS_HELP` 直接打开随包发布的 2.1 版离线用户手册（单文件 HTML，支持目录跳转、搜索、打印/存 PDF）；构件库/节点库内的“帮助与规范速查”仍保留完整命令与规范索引：[用户操作手册](./docs/UserManual.html)。 |

## 系统架构

```text
┌────────────────────────────────────────────────────────────────────────────┐
│                   AutoCAD / Plant 3D (2019-2026, x64)                      │
│          PackageContents.xml  ──▶  R23 (.NET 4.8) / R24 / R25 (.NET 8)     │
└────────────────────────────────────┬───────────────────────────────────────┘
                                     │ Load on Startup / Command
                                     ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                      Core & Presentation Layer                             │
│  ┌──────────────────────┐   ┌──────────────────────┐   ┌────────────────┐  │
│  │ Core/                │   │ Ribbon/              │   │ Views/ + Theme │  │
│  │ PluginApplication    │──▶│ SteelRibbonBuilder   │   │ WPF Windows &  │  │
│  │ (Overrules, Events)  │   │ RibbonIconFactory    │   │ Preview Ctrls  │  │
│  └──────────┬───────────┘   └──────────┬───────────┘   └───────┬────────┘  │
└─────────────┼──────────────────────────┼───────────────────────┼───────────┘
              │                          ▼                       │
              │             ┌────────────────────────┐           │
              └────────────▶│   Commands/ (SS_*)     │◀──────────┘
                            │ Modeling / Layout /    │
                            │ DrawingExchange        │
                            └────────────┬───────────┘
                                         │
                                         ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                            Services Layer                                  │
│  ┌────────────┐  ┌────────────┐  ┌─────────────┐  ┌──────────┐  ┌───────┐  │
│  │ Catalog    │  │ Modeling   │  │ Interaction │  │ Takeoff  │  │Drawing│  │
│  │ (24 shapes)│  │ (3D Solid) │  │ (Jig/Grips) │  │ (BOM/XLS)│  │(HLR)  │  │
│  └──────┬─────┘  └──────┬─────┘  └──────┬──────┘  └────┬─────┘  └───┬───┘  │
└─────────┼───────────────┼───────────────┼──────────────┼────────────┼──────┘
          └───────────────┴───────┬───────┴──────────────┴────────────┘
                                  ▼
┌────────────────────────────────────────────────────────────────────────────┐
│                         Domain & Data Layer                                │
│  Domain/ (Enums, Models)  ◀───▶  Data/DefaultSectionCatalog.csv (176 rows) │
│  Services/Settings/ (UserSettings & %LocalAppData%\SteelStructureSuite)    │
└────────────────────────────────────────────────────────────────────────────┘
```

## 界面与出图效果（AutoCAD 2021 实测）

### 主要业务界面

| 参数化构件库（`SS_PARAM_CATALOG`） | 参数面板与轴测示意（`SS_EDIT`） | 材料统计与套裁（`SS_BOM`） |
|---|---|---|
| [<img src="./docs/images/ui-catalog.png" width="300" alt="参数化构件库">](./docs/images/ui-catalog.png) | [<img src="./docs/images/ui-structure-edit.png" width="300" alt="参数面板与轴测示意">](./docs/images/ui-structure-edit.png) | [<img src="./docs/images/ui-takeoff.png" width="300" alt="材料统计与套裁">](./docs/images/ui-takeoff.png) |

### 国标 A1–A4 施工详图输出（`SS_DRAWING`）

![施工详图输出效果，含三视图详细尺寸标注、轴测图带圆圈 MLeader 件号引线与材料明细表](./docs/images/detail-drawing.png)

### 材料统计汇总表（`SS_BOM`）

![钢结构材料统计汇总表，自动归并截面规格、材质、件数、总重与防腐面积](./docs/images/takeoff-sample.png)

## 快速安装

### 环境要求

| 配置项 | 支持版本 | 说明 |
|---|---|---|
| 操作系统 | Windows 10 / 11 x64 | 仅支持 64 位 Windows |
| CAD 宿主 | AutoCAD / AutoCAD Plant 3D 2019–2026 (x64) | 对应 `R23.0` 至 `R25.x` 系列 |
| CAD 宿主（可选） | ZWCAD 2026 (x64) | 通过 `NETLOAD` 手动加载，无自动加载 |
| 目标框架 | .NET Framework 4.8 / .NET 8.0 | 由宿主 AutoCAD 自带（`2019–2024` 为 .NET 4.8，`2025–2026` 为 .NET 8.0） |
| 编译工具链（仅源码构建） | Visual Studio 2022 (MSBuild) + PowerShell 7 (`pwsh`) | 如需打包 `.exe` 安装程序，另需 Inno Setup 6.x |

### 方式一：Windows 安装包（推荐）

1. 先关闭所有正在运行的 AutoCAD（`acad.exe`）进程，避免 DLL 被占用。
2. 前往 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载最新版本的 `SteelStructureSuite-2.2.0-setup.exe`。
3. 运行安装向导，插件将自动安装到受 `SECURELOAD=1` 默认信任的系统插件目录：

```text
C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\
```

4. 需要卸载时，可通过 Windows「设置 > 应用」或控制面板一键卸载。

### 方式二：绿色免安装 Bundle

从 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载 `SteelStructureSuite-bundle-2.2.0.zip`，解压至 `C:\Program Files\Autodesk\ApplicationPlugins\`，保持如下目录结构：

```text
C:\Program Files\Autodesk\ApplicationPlugins\
└─ SteelStructureSuite.bundle\
   ├─ PackageContents.xml
   └─ Contents\
      ├─ 2019\SteelStructureSuite.dll   # AutoCAD 2019-2020 (R23, .NET 4.8)
      ├─ 2021\SteelStructureSuite.dll   # AutoCAD 2021-2024 (R24, .NET 4.8)
      ├─ 2026\SteelStructureSuite.dll   # AutoCAD 2025-2026 (R25, .NET 8.0)
      ├─ Data\DefaultSectionCatalog.csv
      └─ Help\UserManual.md
```

### 方式三：开发者手工加载（`NETLOAD`）

调试源码时，在 AutoCAD 命令行执行 `NETLOAD`，选中与当前 AutoCAD 版本匹配的编译产物 `SteelStructureSuite.dll`，若顶部选项卡未自动出现，执行 `SS_RIBBON` 激活。
### ZWCAD 2026 安装（NETLOAD 手动加载）

ZWCAD 版在 `feature/zwcad` 分支单独维护，主分支 AutoCAD 版 DLL **不可**用于 ZWCAD。

**安装步骤**

1. 从 [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) 下载 `SteelStructureSuite-ZWCAD-2.2.0-setup.exe` 并运行；  
   或手动将 ZWCAD 版 DLL 放置到任意目录。
2. 启动 ZWCAD 2026，在命令行执行 `NETLOAD`，选择 `SteelStructureSuite.dll`（ZWCAD 版）。
3. 若顶部「参数化钢结构」选项卡未出现，执行 `SS_RIBBON` 激活。

> **说明：** ZWCAD 无 ApplicationPlugins Bundle 自动加载机制，每次重启 ZWCAD 均需重新 `NETLOAD`，  
> 或通过安装包在 `HKLM\SOFTWARE\ZWSOFT\ZWCAD\2026\<语言>\Applications\SteelStructureSuite` 写入注册表自动加载项。

## 快速上手

1. 启动 AutoCAD（2019–2026，64 位）。插件会自动加载、启用夹点与双击复写，并在顶部显示「参数化钢结构」选项卡。若切换工作空间后选项卡未显示，在命令行执行：

```text
SS_RIBBON
```

2. 在功能区点击构件按钮或直接输入命令创建模型，例如单跨门式刚架（`SS_PORTAL`）或四柱空间平台（`SS_PLATFORM`），在模型空间拾取插入点即可生成三维实体。
3. 选中已生成的构件，可直接拖动正交长宽高夹点调整尺寸，或双击实体（及执行 `SS_EDIT`）打开参数编辑窗口修改截面与几何参数。
4. 进行全图管理、材料算量与施工详图输出：

```text
SS_MANAGER    # 树状分类与关键字检索，双击行聚焦高亮构件
SS_RENUMBER   # 按构件类型统一前缀并批量顺号
SS_BOM        # 汇总钢材重量并导出 .xlsx 或插入 CAD 表格
SS_DRAWING    # 生成国标 A1-A4 消隐施工详图
```

## 命令速查

### 综合管理与出图

| 命令 | 说明 |
|---|---|
| `SS_RIBBON` | 重新生成并激活顶部「参数化钢结构」功能区选项卡 |
| `SS_MANAGER` | 打开全图模型管理器，支持分类树/自由组合体分组过滤、关键字搜索、居中高亮、编组/重命名/解组、出图与删除 |
| `SS_RENUMBER` | 按构件类型前缀与编号位数批量顺号重排，支持统一前缀与前后对比预览 |
| `SS_SECTIONS` | 打开**截面管理**（截面 / 螺栓 / 材质三页签）：维护 5 大类 24 种型钢截面库、高强/普通螺栓库与钢材材质库（碳钢 7850 / 不锈钢 7930 kg/m³，旧图缺失自动回退 `Q355B`） |
| `SS_BOM` | 框选或全图提取构件材料明细（含「组合体分项」统计），导出 3 页 `.xlsx` 报表或插入 CAD 原生表格 |
| `SS_DRAWING` | 单个出图：点选单件或组内任意成员（自动整组出单张图）生成国标 A1–A4 施工详图，支持无轴测三视图 L 形绕排与件号自动避让 |
| `SS_BATCHDRAW` | 批量出图：框选多个构件或组合体批量出详图，同规格单件与组合体自动归并复用，附图纸目录与汇总材料表 |
| `SS_DRAWCFG` | 配置详图图幅、比例、投影视图、件号目标视图与输出目标（当前图纸或独立新 DWG） |
| `SS_SETTINGS` | 配置建模与详图图层、颜色、线型、文字字高与标注样式 |
| `SS_HELP` | 打开插件内置使用说明窗口 |
| `SS_ABOUT` | 查看版本、版权与 GNU GPL v3.0 许可证信息 |

### 参数模板与自由组合体模板

插件同时维护两套本地 JSON 模板库（向后兼容，均位于 `%LocalAppData%\SteelStructureSuite\`）：

1. **单构件参数模板**（`%LocalAppData%\SteelStructureSuite\Templates.json`，带 `.bak` 备份）：保存单个参数化构件的截面、材质、尺寸与姿态参数，在任意同类型构件编辑窗顶部下拉栏一键套用，或通过 `SS_APPLYTEMPLATE` 套用到已放置构件。
2. **自由组合体模板**（`%LocalAppData%\SteelStructureSuite\AssemblyTemplates.json`）：保存由 `SS_GROUP` 编组的多根构件（含各自相对三维坐标、旋转角、截面、材质、放置方向、平面基线对齐、钢板形态/板厚及管卡位置），支持跨图纸整组 `DrawJig` 动态预览并按 `R` 旋转 90° 一键放置。

**自由组合体模板完整使用步骤：**
1. 使用 `SS_GROUP` 将多根已布置构件编为同一组合体（例如 `ZH-001`）。
2. 保存模板（两种等价入口）：
   - 运行 `SS_SAVETEMPLATE` 并单击组合体任一成员，默认选「整组存为组合体模板(G)」并输入名称；
   - 或双击组合体成员打开编辑窗口点击「存为模板」，弹窗选择「是」直接整组存为自由组合体模板（选「否」则仅存当前单根）。
3. 跨图放置：运行 `SS_TEMPLATES` 打开「参数模板管理」，在左侧选择「自由组合体模板」，选中模板后点击「放置组合体」，移动鼠标预览并可按 `R` 旋转 90° 落位。
4. 备份与共享：在「参数模板管理」点击「导出 / 导入」会同时导出/恢复单构件与自由组合体两类模板，导入按 Id 与名称自动去重、不覆盖已有模板。

| 命令 | 说明 |
|---|---|
| `SS_TEMPLATES` | 模板管理窗口：左侧分类树（区分单构件与自由组合体计数）、模糊检索、在线重命名、删除、合包导入导出及组合体动态放置 |
| `SS_SAVETEMPLATE` | 选中单构件存为参数模板；若属于组合体，提示「整组存为组合体模板(G) / 仅存当前单根(S)」 |
| `SS_APPLYTEMPLATE` | 把单构件模板参数套用到选中构件 |
| `SS_CORNER_JOINT` | 将两根转角处直线型钢用真实圆弧扫掠实体无缝连接（连续绘制 `SS_LINEAR_CHAIN` 确认时自动调用） |
| `SS_LINE_TO_PLATE` | 选平面直线/多段线/圆弧，按材质、板厚、高度、底标高与基线对齐生成参数化三维钢板（支持瓦楞/折板） |
| `SS_PLATE_WEIR` / `SS_PLATE_TROUGH` / `SS_PLATE_HOPPER` / `SS_PLATE_WAVE` | 分别直达三角堰板、矩形水槽、锥形泥斗、折板/瓦楞钢板参数化建模 |
| `SS_SECTION_DRAW` | 指定两点剖切线，对选中三维钢板/构件生成带闭合切口轮廓、`ANSI31` 金属填充与自适应标题栏的剖面图 |
| `SS_SUPPORT_TO_2D` | 将已布置三维管道支吊架原位转为二维俯视图（可选保留/删除三维，删除时无损迁移 XData） |

### 图纸批处理工具

| 命令 | 说明 |
|---|---|
| `SS_DWGMERGE` | 批量合并多张 DWG/DXF 图纸，按实际边界自动计算间距并水平或垂直排布 |

### 建模辅助、编组与阵列对齐

| 命令 | 说明 |
|---|---|
| `SS_GROUP` | 将自由搭建的立柱、横杆、斜撑编为逻辑组合体（独立编号 `ZH-xxx`，仍支持单根参数编辑） |
| `SS_UNGROUP` | 解散组合体或仅将选中构件移出当前编组 |
| `SS_TRIM_MEMBER` | 节点切平：支持自动判定、贴面平切（GB 50017）、对角斜切（45°/角平分）、单杆定角斜切（15°~75°）与水平切平 |
| `SS_LINE2STEEL` | 框选 CAD 直线/LWPOLYLINE，自动识别立柱/横杆/斜撑并批量生成参数化构件；相邻杆件自动补转角圆弧，可选自动编组 |
| `SS_LINEAR_CHAIN` | 连续折线绘制栏杆、走道或直线型钢（支持 F8 正交/F10 极轴吸附、倾角 `A`、水平锁 `L`、回退上段 `U`、闭合 `C`） |
| `SS_EDIT` | 修改选中构件的参数与截面（也可直接双击实体唤起） |
| `SS_ALIGN` | 选中构件后明确单击基准构件或按 `P` 拾取空间基准点快速对齐 |
| `SS_ARRAY` | 弹出三维阵列 GUI，支持多选/整组、X/Y/Z 正负方向、等距复制或离散间距序列 |
| `SS_DROPZ0` | 将选中构件底标高整体归零对齐至 `Z = 0` 平面 |
| `SS_GRID` | 新建结构轴网：同一窗口内切换二维/三维并记住上次选择；自定义 X/Y 轴距、数字或字母轴号、坡度、三维楼层标高与轴号气泡（`SS_GRID2D` / `SS_GRID3D` 仍可直接指定模式） |
| `SS_OVERRULE_ON` | 启用自主正交参数夹点与型钢中心点捕捉复写（默认开启） |
| `SS_OVERRULE_OFF` | 关闭参数夹点与中心捕捉复写，回退为原生夹点 |
| `SS_RESETSETTINGS` | 清除本地界面记忆，恢复默认预设值 |

结构轴网（`SS_GRID2D` / `SS_GRID3D`）绘制在独立图层 `SS_AXIS_GRID`；单件与批量详图的平面图会自动带入构件附近 6m 内的轴网，裁剪后在轴线端部补轴号气泡，附近无轴网时不绘制，可在 `SS_DRAWCFG` 中关闭。

### 参数化构件与深化节点

全部构件按 8 大行业分类组织，数量与命令均由源码注册表统计：

| 行业分类 | 数量 | 命令前缀 | 说明 |
|---|---:|---|---|
| 管道支吊架 | 18 | `SS_PS_*` | 悬臂/三角/L 形/T 形/门形管架、单双杆吊架、耳轴、可调支架、弹簧吊架、导向限位、固定管架、PTFE 滑托、保冷管托、立管管夹、刚性拉撑 |
| 电力冶金 | 12 | `SS_GANTRY` 等 | 变电站龙门/门型构架、独立避雷针、设备支架、管母线架、防火墙骨架、GIS 平台、电容器架、电缆桥架柱 |
| 特种构件 | 10 | `SS_SPACEGRID` 等 | 空间网架、箱形主梁、格构柱、檩条拉条、单轨吊梁、工业烟囱、撬装底座、钢筒仓、柱面网壳、皮带机通廊 |
| 区域组合 | 10 | `SS_ZONE_*` | 钢平台、厂房柱列、管廊区段、楼梯、轻钢厂房、连廊、设备框架、钢雨棚、变电配电区、管廊走道梯道 |
| 厂房框架 | 9 | `SS_PORTAL` 等 | 单/多跨门架、人字撑架、双层管廊、装置框架、屋面桁架、管廊桁桥、山墙抗风柱、钢夹层 |
| 平台梯道 | 9 | `SS_PLATFORM` 等 | 四柱平台、悬臂托架、悬挑走道、螺旋盘梯、直跑斜梯、护笼直梯、安全栏杆、跨线过桥梯、高空悬挑平台 |
| 化工设备 | 6 | `SS_SADDLE` 等 | 容器鞍座、塔器环形平台、塔器裙座、加劲管托、罐顶栏杆、换热器抽芯架、火炬支撑塔架 |
| 型钢绘制 | 5 | `SS_MEMBER` 等 | 直线/弧形/螺旋型钢、型钢立柱、参数化钢板（矩形/异形，水平/竖向，普通/花纹） |
| 钢桥工程 | 6 | 单箱双室/单箱单室/单箱多室/扁平流线型钢箱梁桥、系杆拱桥（钢管拱）、钢桁梁桥 | JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 |
| **合计** | **156** | — | 另有 51 类深化节点：端板刚接、栓焊刚接、梁柱拼接、屋脊端板、牛腿托座、剪力板、双角钢、节点板、管相贯、外露/埋入柱脚 |

> 完整构件名称、预览图、命令与规范条文索引见 [模型库清单](./docs/MODEL-CATALOG.md)；单构件建模命令、绘制模式与参数说明见 [用户手册](./docs/UserManual.md)。

## 源码编译与打包

克隆仓库：

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
cd SteelStructureSuite
```

使用 MSBuild 编译指定 AutoCAD 版本（请始终使用 `/t:Rebuild` 避免增量编译缓存残留）：

```powershell
# AutoCAD 2019-2020 (R23, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2019" /p:TargetFramework=net48

# AutoCAD 2021-2024 (R24, net48)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2021" /p:TargetFramework=net48

# AutoCAD 2025-2026 (R25, net8.0-windows)
msbuild SteelStructureSuite.sln /t:Rebuild /p:Configuration=Release /p:Platform=x64 `
        /p:AutoCADDir="C:\Program Files\Autodesk\AutoCAD 2026" /p:TargetFramework=net8.0-windows
```

使用发布脚本一键编译本机已安装的各版本目标、组装统一 Bundle 并生成 `dist\SteelStructureSuite-bundle-2.2.0.zip`（检测到 Inno Setup 6 时同步生成 `dist\SteelStructureSuite-2.2.0-setup.exe`）：

```powershell
# 仅编译并在 dist\ 目录生成发布产物
pwsh tools\Publish.ps1

# 编译打包并直接安装到 C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

单独调用 Inno Setup 6 构建安装包：

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=2.2.0 installer\SteelStructureSuite.iss
```

## 文档导航

| 主题 | 内容说明 | 文档链接 |
|---|---|---|
| 模型库清单 | 156 类构件 + 51 类深化节点完整图库，含分类、预览图、命令与规范来源 | [docs/MODEL-CATALOG.md](./docs/MODEL-CATALOG.md) |
| 图库与脚本清单 | 全部 245 张文档图片清单（构件 160、节点 51、界面与出图样例 34）与 `tools/` 脚本用途、重绘命令 | [docs/SCRIPT-CATALOG.md](./docs/SCRIPT-CATALOG.md) |
| 详细使用说明 | 功能区面板说明、模型管理、位号顺号、截面库与出图操作指引 | [docs/UserManual.md](./docs/UserManual.md) |
| 版本更新日志 | 各版本新增功能与缺陷修复记录 | [CHANGELOG.md](./CHANGELOG.md) |
| 2.2.0 反馈清单 | 116 类全量计算引擎、图幅统一、计算书 HTML + 详图、材料统计合并入口逐项处理记录 | [docs/FEEDBACK-2.2.0.md](./docs/FEEDBACK-2.2.0.md) |
| 2.1.0 反馈清单 | 1210 反馈 17 条 + 2.1.0 UI/交互改造 9 条逐项处理记录 | [docs/FEEDBACK-2.1.0.md](./docs/FEEDBACK-2.1.0.md) |
| 历史反馈与迭代 | 社区早期反馈建议与版本上线进度 | [docs/FEEDBACK.md](./docs/FEEDBACK.md) |
| 打赏与赞助名单 | 开源赞助支持者鸣谢名单 | [docs/SPONSORS.md](./docs/SPONSORS.md) |
| Bundle 加载清单 | AutoCAD R23/R24/R25 运行时自适应配置与命令注册表 | [installer/PackageContents.xml](./installer/PackageContents.xml) |
| 开源贡献指南 | 开发环境、分支策略、Conventional Commits 提交规范与构建要求 | [CONTRIBUTING.md](./CONTRIBUTING.md) |

## 参与贡献

欢迎提交 Issue 与 Pull Request。请从 `main` 分支切出特性或修复分支，遵循 [Conventional Commits](https://www.conventionalcommits.org/zh-hans/) 提交规范，保持单次提交职责单一，且不提交构建产物或本机路径。详见 [CONTRIBUTING.md](./CONTRIBUTING.md)。

## 社区与支持

- **问题反馈与需求建议**：[GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **版本下载**：[GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)
- **赞助作者**：[爱发电创作者主页](https://ifdian.net/a/zhangly1403) | [直达支持页](https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377)

### 2.1.0 交互与命令选项更新摘要

- **控件规范统一**：全仓库固定枚举（≤ 6 项）改为水平单选按钮组一点即选；截面、材质、模板、比例、DXF 版本等大列表统一采用可搜索下拉框（`SearchableComboBox`）。
- **截面管理与材质库**（`SS_SECTIONS`）：由「截面与螺栓管理」更名为「截面管理」，提供「截面 / 螺栓 / 材质」三页签；参数窗材质绑定材质库，旧图缺失材质平滑回退 `Q355B`。
- **连续绘制记忆与自动连接**：`SS_LINEAR_CHAIN` 与 `SS_LINE2STEEL` 自动记忆上次构件类型、截面、材质、方向与对齐；新增自动连接模式（默认圆弧 `R=0` 自动 / 自动切分 / 直角），可在 `SS_SETTINGS` 统一配置并在 `SS_CORNER_JOINT` 中通过 `[模式(M)/半径(R)/切分(S)]` 实时切换。
- **节点五分组与柱脚节点修正**：Ribbon 节点面板拆分为「梁柱连接节点 / 柱脚节点 / 支撑与斜撑节点 / 管桁架与网架节点 / 预埋与附属节点」5 个下拉组，并统一修复 6 类柱脚节点 `+Z` 朝向与工作点基准（构件「柱脚基础」保持独立不变）。

### 用户反馈与迭代记录

感谢在实际工程中使用并提出改进建议的同行，2.1.0 完整反馈与处理清单请查看：[2.1.0 用户反馈与处理清单](./docs/FEEDBACK-2.1.0.md)（历史记录见 [FEEDBACK.md](./docs/FEEDBACK.md)）。

### 鸣谢与赞助者

本项目开源免费，感谢每一位打赏与赞助支持的朋友。完整名单请查看：[打赏与赞助鸣谢名单](./docs/SPONSORS.md)。

### 规范标准与工程免责声明

- 本项目构件模型依据公开的国家标准（GB）、化工/石化行业标准（HG/T、SH/T）、电力行业标准（DL/T）、容器标准（NB/T）及 G 系列标准图集的公开几何构造形式进行参数化实现，不包含任何受版权保护的标准原文、扫描件或第三方专有底图。
- 本项目生成的三维构件几何与材料统计结果仅供方案设计、空间布置、碰撞校核与初步算量参考，不可未经独立结构受力计算与专业工程校审直接用于施工制造。

## 开源许可证

本项目基于 [GNU General Public License v3.0 (GPL-3.0)](./LICENSE) 协议开源。

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
