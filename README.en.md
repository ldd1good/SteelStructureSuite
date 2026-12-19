<h1 align="center">SteelStructureSuite</h1>

<p align="center">Parametric steel structure modeling, BOM takeoff, and engineering detailing suite for AutoCAD / ZWCAD (x64).</p>

<p align="center">
  <a href="./README.md">简体中文</a> | <a href="./README.en.md">English</a>
</p>

> **Free & Open Source Notice**: This software is free and open source (GPL-3.0). The author has **never authorized any individual or organization to sell it**. Any paid sale of this software is unrelated to the author—please do not pay for it. The only official channels are this repository's source code and [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases).

<p align="center">
  <a href="https://github.com/zly258/SteelStructureSuite/releases/latest"><img src="https://img.shields.io/github/v/release/zly258/SteelStructureSuite?style=flat-square&color=F59E0B&label=Release" alt="Latest Release"></a> <img src="https://img.shields.io/badge/AutoCAD-2019--2026%20x64-3776AB?style=flat-square" alt="AutoCAD 2019-2026 x64"> <img src="https://img.shields.io/badge/.NET-4.8%20%7C%208.0-3776AB?style=flat-square" alt=".NET 4.8 and 8.0"> <img src="https://img.shields.io/badge/Platform-Windows%2010%2F11%20x64-4B5563?style=flat-square" alt="Windows 10/11 x64"> <a href="./docs/UserManual.md"><img src="https://img.shields.io/badge/Docs-User%20Manual-4F46E5?style=flat-square" alt="User Manual"></a> <a href="./LICENSE"><img src="https://img.shields.io/badge/License-GPL--3.0-22C55E?style=flat-square" alt="License: GPL-3.0"></a>
</p>

 **SteelStructureSuite** supports both AutoCAD (x64) via the Autodesk ApplicationPlugins Bundle (auto-loads on startup) and ZWCAD 2026 (x64) via `NETLOAD` / installer. It adds a dedicated Ribbon tab and ships **122 parametric structure types plus 32 detailing connections** across 9 industry categories, each built as a real AutoCAD 3D solid with full BOM takeoff.

<p align="center">
  <a href="./docs/MODEL-CATALOG.en.md"><img src="https://img.shields.io/badge/Catalog-122%20structures%20%2B%2032%20connections-F59E0B?style=for-the-badge" alt="Model catalog"></a>
  <a href="./docs/MODEL-CATALOG.en.md"><img src="https://img.shields.io/badge/Gallery-245%20real%203D%20images-3776AB?style=for-the-badge" alt="Gallery images"></a>
</p>

## Model Gallery

**9 industry categories · 156 parametric structures · 51 detailing connections · 245 real AutoCAD 3D images**

All 24 images below were captured from AutoCAD immediately after the plugin built the geometry (SW isometric, Realistic visual style) - no illustrative stand-ins.

| Single-Span Portal Frame | Multi-Span Portal Frame | Portal Hall Set | Chevron-Braced Frame |
|---|---|---|---|
| [<img src="./docs/images/components/PortalFrame.png" width="260" alt="Single-span portal frame">](./docs/images/components/PortalFrame.png) | [<img src="./docs/images/components/MultiSpanPortalFrame.png" width="260" alt="Multi-span portal frame">](./docs/images/components/MultiSpanPortalFrame.png) | [<img src="./docs/images/components/PortalHallAssembly.png" width="260" alt="Portal hall set">](./docs/images/components/PortalHallAssembly.png) | [<img src="./docs/images/components/BracedFrame.png" width="260" alt="Chevron-braced frame">](./docs/images/components/BracedFrame.png) |

| Four-Column Platform | Spiral Stair | Crossover Stair Bridge | Caged Ladder |
|---|---|---|---|
| [<img src="./docs/images/components/SpacePlatform.png" width="260" alt="Four-column platform">](./docs/images/components/SpacePlatform.png) | [<img src="./docs/images/components/SpiralStair.png" width="260" alt="Spiral stair">](./docs/images/components/SpiralStair.png) | [<img src="./docs/images/components/CrossoverStairBridge.png" width="260" alt="Crossover stair bridge">](./docs/images/components/CrossoverStairBridge.png) | [<img src="./docs/images/components/SafetyCagedLadder.png" width="260" alt="Caged ladder">](./docs/images/components/SafetyCagedLadder.png) |

| Pipe Rack Bay Set | Equipment Frame Set | Platform Set | Canopy Set |
|---|---|---|---|
| [<img src="./docs/images/components/PipeRackAssembly.png" width="260" alt="Pipe rack bay set">](./docs/images/components/PipeRackAssembly.png) | [<img src="./docs/images/components/EquipmentFrameAssembly.png" width="260" alt="Equipment frame set">](./docs/images/components/EquipmentFrameAssembly.png) | [<img src="./docs/images/components/PlatformAssembly.png" width="260" alt="Platform set">](./docs/images/components/PlatformAssembly.png) | [<img src="./docs/images/components/CanopyAssembly.png" width="260" alt="Canopy set">](./docs/images/components/CanopyAssembly.png) |

| Tower Circular Platform | Vessel Skirt | Substation Gantry | Space Grid Truss |
|---|---|---|---|
| [<img src="./docs/images/components/TowerCircularPlatform.png" width="260" alt="Tower circular platform">](./docs/images/components/TowerCircularPlatform.png) | [<img src="./docs/images/components/VerticalVesselSkirt.png" width="260" alt="Vessel skirt">](./docs/images/components/VerticalVesselSkirt.png) | [<img src="./docs/images/components/SubstationGantryFrame.png" width="260" alt="Substation gantry">](./docs/images/components/SubstationGantryFrame.png) | [<img src="./docs/images/components/SpaceGridTruss.png" width="260" alt="Space grid truss">](./docs/images/components/SpaceGridTruss.png) |

| Variable Spring Hanger | Constant Spring Hanger | Cryogenic Insulated Support | PTFE Sliding Shoe |
|---|---|---|---|
| [<img src="./docs/images/components/PipeSpringHanger.png" width="260" alt="Variable spring hanger">](./docs/images/components/PipeSpringHanger.png) | [<img src="./docs/images/components/PipeConstantSpringHanger.png" width="260" alt="Constant spring hanger">](./docs/images/components/PipeConstantSpringHanger.png) | [<img src="./docs/images/components/PipeCryogenicInsulatedSupport.png" width="260" alt="Cryogenic insulated support">](./docs/images/components/PipeCryogenicInsulatedSupport.png) | [<img src="./docs/images/components/PipeSlidingPtfeShoe.png" width="260" alt="PTFE sliding shoe">](./docs/images/components/PipeSlidingPtfeShoe.png) |

| Steel Chimney | Lattice Column | Conveyor Gallery Truss | Equipment Skid Base |
|---|---|---|---|
| [<img src="./docs/images/components/SteelChimneyStack.png" width="260" alt="Steel chimney">](./docs/images/components/SteelChimneyStack.png) | [<img src="./docs/images/components/LatticeLacedColumn.png" width="260" alt="Lattice column">](./docs/images/components/LatticeLacedColumn.png) | [<img src="./docs/images/components/ConveyorGalleryTruss.png" width="260" alt="Conveyor gallery truss">](./docs/images/components/ConveyorGalleryTruss.png) | [<img src="./docs/images/components/EquipmentSkidBase.png" width="260" alt="Equipment skid base">](./docs/images/components/EquipmentSkidBase.png) |

**[Browse the full catalog: 122 structures + 32 connections with categories, commands, and standards →](./docs/MODEL-CATALOG.en.md)**

## Catalog Breakdown

**18 pipe supports · 17 power & metallurgy · 20 special structures · 10 zone assemblies · 26 industrial frames · 9 platforms & stairs · 11 chemical equipment · 5 steel members · 32 detailing connections**

| Category | Structures | Representative types | Primary standards |
|---|---:|---|---|
| Pipe Supports & Hangers | 18 | Variable/constant spring hangers, PTFE shoe, cryogenic shoe, riser clamp | HG/T 21629, GB/T 17116.2, SH/T 3073 |
| Power & Metallurgy | 17 | Substation gantry, lightning mast, transformer gantry, cable trench rack, PV rack, wind tower | DL/T 5218, DL/T 5221, 16G519, 19G518, NB/T 10115, NB/T 10907 |
| Special Structures | 20 | Space grid, lattice column, steel chimney, silo, monorail beam, dome shell, pedestrian bridge | JGJ 7, GB 50017, GB 50051, GB 50077, JGJ 257, CJJ 69 |
| Zone Assemblies | 10 | Column row, pipe rack bay, portal hall, equipment frame, canopy | GB 50017, GB 51022, SH/T 3055 |
| Industrial Frames | 26 | Single/multi-span portal, high-low/crane/skylight portal, wall girt, knee brace, outrigger/belt/transfer truss | GB 51022, GB 50017, SH/T 3070, JGJ 99 |
| Platforms & Stairs | 9 | Four-column platform, spiral stair, straight stair, caged ladder | GB 4053.1/.2/.3, GB 50017 |
| Chemical Equipment | 11 | Vessel saddle, tower platform, vessel skirt, pipe shoe, tank railing, multi-tier pipe rack, furnace frame, storage tank, cold box | NB/T 47041, NB/T 47042, HG/T 21574, SH/T 3070, GB 50341 |
| Steel Members | 5 | Straight/arc/spiral member, steel column, parametric plate | GB 50017, GB/T 11263, GB/T 709 |
| Steel Bridges | 6 | Twin-cell/single-cell/multi-cell/streamlined flat steel box girder bridges, tied-arch bridge (steel tube), steel truss girder bridge | JTG D64-2015, JTG/T D64-01-2015, GB/T 714-2015, JTG/T 3650-2020, GB 50923-2013 |
| **Total** | **122** | Plus 32 detailing connections (moment/shear/splice/base/tubular) | 13 standard families |

> Counts and categories are generated from the source registry by `tools/Update-ModelCatalog.ps1`, so they stay in sync with the code.

## Highlights

| Highlight | Why it matters |
|---|---|
| 122 parametric structure types | 9 industry categories: 18 pipe supports & hangers, 17 power & metallurgy, 20 special structures, 10 zone assemblies, 26 industrial frames, 9 platforms & stairs, 11 chemical equipment, 5 steel members, 6 steel bridges - plus 32 detailing connections, all as real 3D solids with full BOM takeoff. |
| Compact 5-panel Ribbon + Tree Catalog | Compact 5-panel Ribbon layout keeping the `SS_PARAM_CATALOG` tree catalog button alongside direct 1-click shortcuts and 8 category dropdowns; `SS_PARAM_CATALOG` provides an industry category tree, favorites, search, and real 3D AutoCAD shaded previews before opening the parameter editor. |
| 5-category, 24-shape section catalog | Ships with 176 preset specifications in `DefaultSectionCatalog.csv`, stores section type + name pairs with global name uniqueness validation, 2D preview, manual weight overrides, and CSV/Excel import-export. |
| Parameter templates with tree manager | Keeps 3 built-in presets per structure type alongside a persistent JSON user template library; `SS_TEMPLATES` provides a left category tree, searchable right list, inline rename/notes, and JSON import/export. |
| BOM takeoff and clean engineering detailing | Aggregates member weights into `.xlsx` (built-in OpenXML) or native AutoCAD tables (`SS_BOM`); `SS_DRAWING` and `SS_BATCHDRAW` generate A1–A4 drawings with 3-view layout and BOM tables. |
| Unified HTML User Manual | `SS_HELP` opens the packaged offline 2.1 user manual (single-file HTML with TOC, search and print/PDF); the catalog windows keep the full command & standards index: [User Manual](./docs/UserManual.html). |
| Multi-version adaptive bundle | Bundles R23 (`2019–2020`, .NET 4.8), R24 (`2021–2024`, .NET 4.8), and R25 (`2025–2026`, .NET 8.0) runtimes in one `SteelStructureSuite.bundle` that matches the host AutoCAD version automatically. |

## Architecture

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

## Interface and Output (AutoCAD 2021)

### Main Windows

| Parametric Catalog (`SS_PARAM_CATALOG`) | Parameter Editor (`SS_EDIT`) | Material Takeoff (`SS_BOM`) |
|---|---|---|
| [<img src="./docs/images/ui-catalog.png" width="300" alt="Parametric Catalog">](./docs/images/ui-catalog.png) | [<img src="./docs/images/ui-structure-edit.png" width="300" alt="Parameter Editor">](./docs/images/ui-structure-edit.png) | [<img src="./docs/images/ui-takeoff.png" width="300" alt="Material Takeoff">](./docs/images/ui-takeoff.png) |

### Engineering Detail Drawing (`SS_DRAWING`)

![Generated A1-A4 engineering detail drawing with 3-tier orthographic dimensions, isometric circled MLeader callouts, and BOM table](./docs/images/detail-drawing.png)

### Material Takeoff Table (`SS_BOM`)

![AutoCAD BOM Summary Table](./docs/images/takeoff-sample.png)

## Quick Install

### Prerequisites

| Requirement | Supported Version | Notes |
|---|---|---|
| Operating System | Windows 10 / 11 x64 | 64-bit Windows required |
| Host CAD | AutoCAD / AutoCAD Plant 3D 2019–2026 (x64) | Series `R23.0` to `R25.x` |
| Host CAD (optional) | ZWCAD 2026 (x64) | Manual `NETLOAD`; no auto-load bundle |
| Runtime | .NET Framework 4.8 / .NET 8.0 | Provided by host AutoCAD (`2019–2024`: .NET 4.8; `2025–2026`: .NET 8.0) |
| Build Toolchain (source only) | Visual Studio 2022 (MSBuild) + PowerShell 7 (`pwsh`) | Optional Inno Setup 6.x for building the `.exe` installer |

### Option 1: Windows Installer (Recommended)

1. Close all running AutoCAD (`acad.exe`) instances.
2. Download `SteelStructureSuite-2.2.0-setup.exe` from the [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) page.
3. Run the installer. It installs the unified adaptive bundle into the trusted system plugin path (`SECURELOAD=1` compatible):

```text
C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\
```

4. Uninstall cleanly at any time from Windows **Settings > Apps** or Control Panel.

### Option 2: Portable Bundle (No Installer)

Extract `SteelStructureSuite-bundle-2.2.0.zip` from [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) to `C:\Program Files\Autodesk\ApplicationPlugins\`, preserving this layout:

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

### Option 3: Developer Load (`NETLOAD`)

For local debugging, open AutoCAD, run `NETLOAD`, select the compiled `SteelStructureSuite.dll` matching your AutoCAD version, and run `SS_RIBBON` if the tab is not already active.
### ZWCAD 2026 (Manual NETLOAD)

The ZWCAD build is maintained on the `feature/zwcad` branch. The AutoCAD DLL is **not** compatible with ZWCAD.

**Steps**

1. Download `SteelStructureSuite-ZWCAD-2.2.0-setup.exe` from [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases/latest) and run it,  
   or copy the ZWCAD DLL to any directory.
2. Open ZWCAD 2026, run NETLOAD, and select `SteelStructureSuite.dll` (ZWCAD build).
3. If the **Parametric Steel** Ribbon tab does not appear, run `SS_RIBBON`.

> **Note:** ZWCAD has no ApplicationPlugins Bundle auto-load mechanism. You must `NETLOAD` after each ZWCAD restart unless the installer has written a registry auto-load entry under  
> `HKLM\SOFTWARE\ZWSOFT\ZWCAD\2026\<lang>\Applications\SteelStructureSuite`.

## Quick Start

1. Launch AutoCAD (2019–2026, x64). On startup, `SteelStructureSuite` loads automatically, registers grip and double-click overrules, and displays the dedicated Ribbon tab. If the tab is hidden after a workspace switch, run:

```text
SS_RIBBON
```

2. Create a parametric structure from the Ribbon or command line, for example a single-span portal frame (`SS_PORTAL`) or a four-column platform (`SS_PLATFORM`), and pick an insertion point in model space.
3. Modify the generated structure by dragging its orthogonal length/width/height grips or double-clicking the entity (or running `SS_EDIT`) to open the parameter editor.
4. Manage all structures in the drawing, extract a BOM, or generate detailing views:

```text
SS_MANAGER    # Search, filter, and zoom-focus parametric structures
SS_RENUMBER   # Batch unify prefixes and sequentially renumber tags
SS_BOM        # Aggregate steel weights and export .xlsx or CAD tables
SS_DRAWING    # Generate A1-A4 hidden-line engineering drawings
```

## Commands

### Core Management and Detailing

| Command | Purpose |
|---|---|
| `SS_RIBBON` | Rebuild and activate the plugin Ribbon tab |
| `SS_MANAGER` | Open the drawing-wide model manager with category & assembly-group tree filter, search, zoom-focus, group/rename/ungroup, detailing, and delete |
| `SS_RENUMBER` | Batch renumber structure tags with prefix unification, digit padding, and before/after preview |
| `SS_SECTIONS` | Open the 5-category, 24-shape section catalog (type+section storage, unique names, 2D preview, Excel/CSV import-export) |
| `SS_BOM` | Extract material takeoff from selected entities or the entire drawing and export `.xlsx` or AutoCAD tables |
| `SS_DRAWING` | Generate A1–A4 drawings from a single member, any grouped member (auto-expands full assembly), or multi-selected members, with L-shape 3-view layout and collision-free Plan/Front callouts |
| `SS_BATCHDRAW` | Batch detailing: reuse identical members, consolidate grouped assemblies into one sheet, add index + summary BOM, progress bar with cancel |
| `SS_DRAWCFG` | Configure sheet size, scale, projection views, part-callout target view, and output target (current drawing or new DWG) |
| `SS_SETTINGS` | Configure 3D modeling and detailing layers, colors, linetypes, text heights, and dimension styles |
| `SS_HELP` | Open the built-in user manual window |
| `SS_ABOUT` | Display suite version, copyright, and GNU GPL v3.0 license information |

### Parameter Templates

Every structure type retains 3 built-in presets alongside a persistent JSON user template library at
`%LocalAppData%\SteelStructureSuite\Templates.json` (storing section type + section name, atomic write + `.bak` backup).
The template manager provides a left category tree, searchable right list, inline rename/notes, `MessageBox` delete confirmation, and JSON import/export.

| Command | Purpose |
|---|---|
| `SS_TEMPLATES` | Template manager with left category tree, search list, inline edit, delete, and JSON import/export |
| `SS_SAVETEMPLATE` | Save the selected structure's full parameter set as a named template |
| `SS_APPLYTEMPLATE` | Apply a template's parameters to the selected structure |
| `SS_CORNER_JOINT` | Join two straight members at a corner with a true swept arc solid (also invoked automatically when `SS_LINEAR_CHAIN` is confirmed) |
| `SS_LINE_TO_PLATE` | Convert planar lines / polylines / arcs into parametric 3D steel plates with material, thickness, height, base elevation and baseline alignment (supports corrugated plates) |
| `SS_PLATE_WEIR` / `SS_PLATE_TROUGH` / `SS_PLATE_HOPPER` / `SS_PLATE_WAVE` | Direct entry to triangular weir, rectangular trough, conical sludge hopper, and corrugated plate modeling |
| `SS_SECTION_DRAW` | Section drawing from a two-point cut line: closed cut outlines, `ANSI31` hatch, adaptive title block and axis-line toggle |
| `SS_SUPPORT_TO_2D` | Convert placed 3D pipe supports into a 2D plan view in place (optionally keep or delete the 3D objects with lossless XData migration) |

### Batch Drawing Tools

| Command | Purpose |
|---|---|
| `SS_DWGMERGE` | Batch merge multiple DWG/DXF files with automatic bounding-box spacing in horizontal or vertical layouts |
| `SS_DWG2DXF` | Batch convert DWG files to target AutoCAD DXF versions in an isolated out-of-process worker |

### Modeling Aids, Grouping, Array, and Overrule Utilities

| Command | Purpose |
|---|---|
| `SS_GROUP` | Group freely assembled columns, beams, and braces under an independent `ZH-xxx` ID while keeping per-member editing |
| `SS_UNGROUP` | Dissolve an assembly group or remove selected members from a group |
| `SS_LINE2STEEL` | Convert selected CAD `LINE` / `POLYLINE` geometry into parametric columns, beams, and braces with optional auto-grouping |
| `SS_LINEAR_CHAIN` | Draw chained multi-segment handrails, walkways, or linear steel members (single-`ESC` exit) |
| `SS_EDIT` | Edit parameters and section assignments of a selected parametric structure (also triggered by double-click) |
| `SS_ALIGN` | Align selected structures to an explicitly picked reference entity or spatial point (`P`) |
| `SS_ARRAY` | Open the 3D Array GUI supporting multi-selection, `+/-` X/Y/Z directions, uniform or discrete spacing sequences |
| `SS_DROPZ0` | Drop selected structures so their bottom elevation aligns to `Z = 0` |
| `SS_GRID` | Create a structural axis grid: switch between 2D/3D in one window and remember the last choice; custom X/Y spacings, numeric or letter labels, slope, 3D levels, and axis bubbles (`SS_GRID2D` / `SS_GRID3D` still force a mode) |
| `SS_OVERRULE_ON` | Enable orthogonal parametric grip and centerline OSNAP overrules (enabled by default) |
| `SS_OVERRULE_OFF` | Disable parametric grip and OSNAP overrules and revert to native AutoCAD grips |
| `SS_RESETSETTINGS` | Reset saved local UI preferences to factory defaults |

Structural axis grids (`SS_GRID2D` / `SS_GRID3D`) live on the dedicated `SS_AXIS_GRID` layer. Single and batch detail drawings automatically bring in axis grids within 6 m of the structure, clip them to the plan view, and add axis bubbles at the line ends; nothing is drawn when no grid is nearby. This can be disabled in `SS_DRAWCFG`.

### Parametric Structures and Connections

Every structure is grouped into one of 8 industry categories; counts and commands come from the source registry:

| Category | Count | Command prefix | Coverage |
|---|---:|---|---|
| Pipe Supports & Hangers | 18 | `SS_PS_*` | Cantilever, triangular, L/T/portal frames, single & double-rod hangers, trunnion, adjustable, spring & constant-spring hangers, guide/stop, anchor, PTFE shoe, cryogenic shoe, riser clamp, sway brace |
| Power & Metallurgy | 12 | `SS_GANTRY` etc. | Substation gantry, lightning mast, equipment support, busbar bridge, firewall frame, GIS platform, capacitor rack, cable bridge column |
| Special Structures | 10 | `SS_SPACEGRID` etc. | Space grid, box girder, lattice column, purlin system, monorail beam, steel chimney, skid base, silo, barrel vault, conveyor truss |
| Zone Assemblies | 10 | `SS_ZONE_*` | Platform, column row, pipe rack bay, stair, portal hall, walkway bridge, equipment frame, canopy, switchyard, industrial corridor |
| Industrial Frames | 9 | `SS_PORTAL` etc. | Single/multi-span portal, chevron-braced, double-tier rack, space frame, roof truss, pipe bridge, gable wind column, mezzanine |
| Platforms & Stairs | 9 | `SS_PLATFORM` etc. | Four-column platform, cantilever bracket, walkway, spiral stair, straight stair, caged ladder, handrail, crossover bridge, cantilever inspection platform |
| Chemical Equipment | 6 | `SS_SADDLE` etc. | Vessel saddle, tower platform, vessel skirt, pipe shoe, tank roof railing, exchanger rack, flare tower |
| Steel Members | 5 | `SS_MEMBER` etc. | Straight/arc/spiral member, steel column, parametric plate (rectangular/polygon, horizontal/vertical, plain/checkered) |
| Steel Bridges | 6 | Twin-cell/single-cell/multi-cell/streamlined flat steel box girder bridges, tied-arch bridge, steel truss girder bridge | JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 |
| **Total** | **122** | - | Plus 32 detailing connections: end-plate, welded-bolted, beam/column splice, ridge, corbel, shear plate, double angle, gusset, tubular K/T/Y, exposed/embedded base |

> Full names, preview images, commands, and clause references live in the [Model Catalog](./docs/MODEL-CATALOG.en.md); modeling options and placement modes are in the [User Manual](./docs/UserManual.md).

## Build and Packaging

Clone the repository:

```bash
git clone https://github.com/zly258/SteelStructureSuite.git
cd SteelStructureSuite
```

Build a specific AutoCAD target with MSBuild (always use `/t:Rebuild` to avoid stale output caching):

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

Build all installed targets, assemble the unified bundle, and generate `dist\SteelStructureSuite-bundle-2.2.0.zip` (and `dist\SteelStructureSuite-2.2.0-setup.exe` when Inno Setup 6 is installed):

```powershell
# Build and package into dist\
pwsh tools\Publish.ps1

# Build, package, and install into C:\Program Files\Autodesk\ApplicationPlugins\
pwsh tools\Publish.ps1 -Install
```

To invoke Inno Setup 6 directly:

```powershell
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=2.2.0 installer\SteelStructureSuite.iss
```

## Documentation

| Topic | What it covers | Link |
|---|---|---|
| Model Catalog | All 122 structures + 32 detailing connections with previews, commands, and standards | [docs/MODEL-CATALOG.en.md](./docs/MODEL-CATALOG.en.md) |
| Gallery & Scripts | Full inventory of all 99 documentation images (structures, connections, UI, drawing samples) plus `tools/` scripts and regeneration commands | [docs/SCRIPT-CATALOG.en.md](./docs/SCRIPT-CATALOG.en.md) |
| User Manual | Ribbon panel overview, model manager, renumbering, section catalog, BOM, and detailing workflows (Chinese) | [docs/UserManual.md](./docs/UserManual.md) |
| Release History | Versioned changes and feature additions | [CHANGELOG.md](./CHANGELOG.md) |
| 2.2.0 Feedback | Full 116-type calculation engine, unified sheet size, HTML + detail drawings, merged material-takeoff entry | [docs/FEEDBACK-2.2.0.md](./docs/FEEDBACK-2.2.0.md) |
| User Feedback & Log | Community feature requests and shipped status | [docs/FEEDBACK.md](./docs/FEEDBACK.md) |
| Sponsors | Supporters and acknowledgments list | [docs/SPONSORS.md](./docs/SPONSORS.md) |
| Bundle Manifest | AutoCAD R23/R24/R25 runtime loading and command registration | [installer/PackageContents.xml](./installer/PackageContents.xml) |
| Contributing | Development environment, branching, Conventional Commits, and build rules | [CONTRIBUTING.md](./CONTRIBUTING.md) |

## Contributing

Issues and pull requests are welcome. Please branch from `main`, follow [Conventional Commits](https://www.conventionalcommits.org/), keep each commit focused, and avoid committing build artifacts or local machine paths. See [CONTRIBUTING.md](./CONTRIBUTING.md) for full guidelines.

## Community & Support

- **Issues and Feature Requests**: [GitHub Issues](https://github.com/zly258/SteelStructureSuite/issues)
- **Releases**: [GitHub Releases](https://github.com/zly258/SteelStructureSuite/releases)
- **Sponsor the Author**: [Afdian Creator Page](https://ifdian.net/a/zhangly1403) | [Direct Support](https://ifdian.net/order/create?user_id=3db8e630e6dc11f1b37452540025c377)

### User Feedback & Delivered Features

Thanks to every engineer sharing practical suggestions from real projects—see the full log at [User Feedback & Iteration Log](./docs/FEEDBACK.md).

### Sponsors & Acknowledgments

This project is free and open-source. Sincere thanks to every supporter—see the full list at [Sponsors & Acknowledgments](./docs/SPONSORS.md).

### Standards and Engineering Disclaimer

- Parametric models implement geometric proportions based on publicly referenced national and industry standards (GB, HG/T, SH/T, DL/T, NB/T, and G-series standard atlases). This repository contains no copyrighted standard texts, scanned drawings, or proprietary third-party templates.
- Generated 3D geometry and material quantities are intended for conceptual layout, spatial coordination, clash checking, and preliminary estimation. Do not use outputs directly for fabrication or construction without independent structural engineering calculation and professional review.

## License

Licensed under the [GNU General Public License v3.0 (GPL-3.0)](./LICENSE).

Copyright (c) 2026 zhangly1403 · [zhangly1403@qq.com](mailto:zhangly1403@qq.com)
