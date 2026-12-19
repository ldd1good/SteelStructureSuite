# Model Catalog

> Generated from the source registry by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: 2026-12-19

SteelStructureSuite ships **156 parametric structure types** and **51 detailing connections**, every one built as a real AutoCAD 3D solid and browsable from the tree catalog (`SS_PARAM_CATALOG`).

<img src="images/ui-catalog.png" width="820" alt="Parametric catalog window">

## Categories

| Category | Structures | Share |
|---|---:|---:|
| Steel Members | 5 | 3.2% |
| Industrial Frames & Roofs | 33 | 21.2% |
| Platforms, Stairs & Handrails | 12 | 7.7% |
| Pipe Supports & Hangers | 18 | 11.5% |
| Chemical & Storage Equipment | 13 | 8.3% |
| Power, Metallurgy & New Energy | 35 | 22.4% |
| Space & Special Structures | 20 | 12.8% |
| Steel Bridges | 10 | 6.4% |
| Zone Assemblies | 10 | 6.4% |
| **Total** | **156** | **100.0%** |

| Metric | Count |
|---|---:|
| Parametric structure types | 156 |
| Detailing connections | 51 |
| Catalog images | 211 |
| Referenced standards | 22 families |

## Standards Distribution

| Standard family | Structures |
|---|---:|
| GB | 49 |
| DL/T | 24 |
| SH/T | 16 |
| JGJ | 14 |
| HG/T | 14 |
| JTG | 10 |
| NB/T | 8 |
| GB/T | 4 |
| 15J401 | 3 |
| 25S402 | 2 |
| CJJ | 1 |
| 05G511 | 1 |
| 22G522-1 | 1 |
| 19G518 | 1 |
| 18J621-3 | 1 |
| 16G519 | 1 |
| 05G514-4 | 1 |
| 05G514 | 1 |
| 05G513 | 1 |
| 05G512 | 1 |
| CECS | 1 |
| YB/T | 1 |

## Structures

Each name links to its real AutoCAD 3D catalog image.

### Steel Members (5)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 1 | 直线型钢 | [<img src="images/components/LinearSteelMember.png" width="132" alt="直线型钢">](images/components/LinearSteelMember.png) | `SS_MEMBER` | GB 50017-2017 |
| 2 | 弧形型钢 | [<img src="images/components/ArcSteelMember.png" width="132" alt="弧形型钢">](images/components/ArcSteelMember.png) | `SS_ARC` | GB 50017-2017 |
| 3 | 螺旋型钢 | [<img src="images/components/SpiralSteelMember.png" width="132" alt="螺旋型钢">](images/components/SpiralSteelMember.png) | `SS_SPIRAL` | GB 50017-2017 |
| 4 | 型钢立柱 | [<img src="images/components/SteelColumn.png" width="132" alt="型钢立柱">](images/components/SteelColumn.png) | `SS_COLUMN` | GB 50017-2017 |
| 5 | 钢板 | [<img src="images/components/SteelPlate.png" width="132" alt="钢板">](images/components/SteelPlate.png) | `SS_PLATE` | GB/T 709-2019 |

### Industrial Frames & Roofs (33)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 6 | 单跨门架 | [<img src="images/components/PortalFrame.png" width="132" alt="单跨门架">](images/components/PortalFrame.png) | `SS_PORTAL` | GB 51022-2015 |
| 7 | 多跨门架 | [<img src="images/components/MultiSpanPortalFrame.png" width="132" alt="多跨门架">](images/components/MultiSpanPortalFrame.png) | `SS_MULTIPORTAL` | GB 51022-2015 |
| 8 | 人字撑架 | [<img src="images/components/BracedFrame.png" width="132" alt="人字撑架">](images/components/BracedFrame.png) | `SS_BRACED` | GB 50017-2017 |
| 9 | 双层管廊 | [<img src="images/components/DoubleTierFrame.png" width="132" alt="双层管廊">](images/components/DoubleTierFrame.png) | `SS_DOUBLE` | SH/T 3055-2017 |
| 10 | 装置框架 | [<img src="images/components/MultiBaySpaceFrame.png" width="132" alt="装置框架">](images/components/MultiBaySpaceFrame.png) | `SS_SPACEFRAME` | SH/T 3070-2016 |
| 11 | 屋面桁架 | [<img src="images/components/RoofTruss.png" width="132" alt="屋面桁架">](images/components/RoofTruss.png) | `SS_TRUSS` | GB 50017-2017 |
| 12 | 管廊桁桥 | [<img src="images/components/PipeBridgeTruss.png" width="132" alt="管廊桁桥">](images/components/PipeBridgeTruss.png) | `SS_PIPEBRIDGE` | SH/T 3055-2017 |
| 13 | 山墙抗风柱 | [<img src="images/components/GableEndWindColumnFrame.png" width="132" alt="山墙抗风柱">](images/components/GableEndWindColumnFrame.png) | `SS_WIND_COLUMN` | GB 51022-2015 |
| 14 | 钢夹层框架 | [<img src="images/components/MezzanineCompositeFrame.png" width="132" alt="钢夹层框架">](images/components/MezzanineCompositeFrame.png) | `SS_MEZZANINE` | GB 50017-2017 |
| 15 | 单坡门式刚架 | [<img src="images/components/SingleSlopePortalFrame.png" width="132" alt="单坡门式刚架">](images/components/SingleSlopePortalFrame.png) | `SS_SINGLE_SLOPE_PORTAL` | GB 51022-2015 |
| 16 | 高低跨门式刚架 | [<img src="images/components/HighLowSpanPortalFrame.png" width="132" alt="高低跨门式刚架">](images/components/HighLowSpanPortalFrame.png) | `SS_HIGHLOW_PORTAL` | GB 51022-2015 |
| 17 | 带吊车门式刚架 | [<img src="images/components/CranePortalFrame.png" width="132" alt="带吊车门式刚架">](images/components/CranePortalFrame.png) | `SS_CRANE_PORTAL` | GB 51022-2015 |
| 18 | 带天窗门式刚架 | [<img src="images/components/SkylightPortalFrame.png" width="132" alt="带天窗门式刚架">](images/components/SkylightPortalFrame.png) | `SS_SKYLIGHT_PORTAL` | GB 51022-2015 |
| 19 | 山墙柱 | [<img src="images/components/GableEndColumn.png" width="132" alt="山墙柱">](images/components/GableEndColumn.png) | `SS_GABLE_COLUMN` | GB 51022-2015 |
| 20 | 墙梁 | [<img src="images/components/WallGirtBeam.png" width="132" alt="墙梁">](images/components/WallGirtBeam.png) | `SS_WALL_GIRT` | GB 51022-2015 |
| 21 | 屋面水平支撑 | [<img src="images/components/RoofHorizontalBracing.png" width="132" alt="屋面水平支撑">](images/components/RoofHorizontalBracing.png) | `SS_ROOF_BRACING` | GB 51022-2015 |
| 22 | 纵向系杆 | [<img src="images/components/LongitudinalTieStrut.png" width="132" alt="纵向系杆">](images/components/LongitudinalTieStrut.png) | `SS_TIE_STRUT` | GB 51022-2015 |
| 23 | 隅撑 | [<img src="images/components/KneeBraceStrut.png" width="132" alt="隅撑">](images/components/KneeBraceStrut.png) | `SS_KNEE_BRACE` | GB 51022-2015 |
| 24 | 檩条拉条 | [<img src="images/components/SagRodBracing.png" width="132" alt="檩条拉条">](images/components/SagRodBracing.png) | `SS_SAG_ROD` | GB 51022-2015 |
| 25 | 钢天沟 | [<img src="images/components/RoofSteelGutter.png" width="132" alt="钢天沟">](images/components/RoofSteelGutter.png) | `SS_STEEL_GUTTER` | GB 51022-2015 |
| 26 | 偏心支撑钢框架 | [<img src="images/components/EccentricBracedFrame.png" width="132" alt="偏心支撑钢框架">](images/components/EccentricBracedFrame.png) | `SS_EBF_FRAME` | GB 50011-2010(2016年版) |
| 27 | 屈曲约束支撑框架 | [<img src="images/components/BucklingRestrainedBraceFrame.png" width="132" alt="屈曲约束支撑框架">](images/components/BucklingRestrainedBraceFrame.png) | `SS_BRB_FRAME` | JGJ 99-2015 |
| 28 | 组合楼板钢梁 | [<img src="images/components/CompositeFloorBeam.png" width="132" alt="组合楼板钢梁">](images/components/CompositeFloorBeam.png) | `SS_COMPOSITE_BEAM` | GB 50017-2017 |
| 29 | 伸臂桁架 | [<img src="images/components/OutriggerTruss.png" width="132" alt="伸臂桁架">](images/components/OutriggerTruss.png) | `SS_OUTRIGGER_TRUSS` | JGJ 99-2015 |
| 30 | 腰桁架 | [<img src="images/components/BeltTruss.png" width="132" alt="腰桁架">](images/components/BeltTruss.png) | `SS_BELT_TRUSS` | JGJ 99-2015 |
| 31 | 转换桁架 | [<img src="images/components/TransferTruss.png" width="132" alt="转换桁架">](images/components/TransferTruss.png) | `SS_TRANSFER_TRUSS` | JGJ 99-2015 |
| 32 | 双角钢钢屋架 | [<img src="images/components/AngleSteelRoofTruss.png" width="132" alt="双角钢钢屋架">](images/components/AngleSteelRoofTruss.png) | `SS_ANGLE_ROOF_TRUSS` | 05G511 |
| 33 | 抽柱大跨钢托架 | [<img src="images/components/SteelTransferGirderTruss.png" width="132" alt="抽柱大跨钢托架">](images/components/SteelTransferGirderTruss.png) | `SS_TRANSFER_GIRDER` | 05G513 |
| 34 | 纵向/横向钢天窗架 | [<img src="images/components/RoofSkylightFrame.png" width="132" alt="纵向/横向钢天窗架">](images/components/RoofSkylightFrame.png) | `SS_ROOF_SKYLIGHT` | 05G512 |
| 35 | 冶金格构式阶形柱 | [<img src="images/components/SteppedLatticeColumn.png" width="132" alt="冶金格构式阶形柱">](images/components/SteppedLatticeColumn.png) | `SS_STEPPED_LATTICE_COL` | 05G514-4 |
| 36 | 桁架式钢吊车梁与制动桁架 | [<img src="images/components/CraneTrussGirderBrake.png" width="132" alt="桁架式钢吊车梁与制动桁架">](images/components/CraneTrussGirderBrake.png) | `SS_CRANE_TRUSS_BRAKE` | 05G514 |
| 37 | 钢筋桁架楼承板单元 | [<img src="images/components/RebarTrussDeckUnit.png" width="132" alt="钢筋桁架楼承板单元">](images/components/RebarTrussDeckUnit.png) | `SS_REBAR_DECK` | 22G522-1 |
| 38 | 屋脊/顺坡自然通风气楼骨架 | [<img src="images/components/RidgeVentilatorFrame.png" width="132" alt="屋脊/顺坡自然通风气楼骨架">](images/components/RidgeVentilatorFrame.png) | `SS_RIDGE_VENT` | 18J621-3 |

### Platforms, Stairs & Handrails (12)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 39 | 悬臂托架 | [<img src="images/components/CantileverBracket.png" width="132" alt="悬臂托架">](images/components/CantileverBracket.png) | `SS_BRACKET` | GB 50017-2017 |
| 40 | 四柱平台 | [<img src="images/components/SpacePlatform.png" width="132" alt="四柱平台">](images/components/SpacePlatform.png) | `SS_PLATFORM` | GB 50017-2017 |
| 41 | 悬挑走道 | [<img src="images/components/CantileverWalkway.png" width="132" alt="悬挑走道">](images/components/CantileverWalkway.png) | `SS_WALKWAY` | GB 4053.3-2009 |
| 42 | 螺旋盘梯 | [<img src="images/components/SpiralStair.png" width="132" alt="螺旋盘梯">](images/components/SpiralStair.png) | `SS_STAIR` | SH/T 3070-2016 |
| 43 | 直跑斜梯 | [<img src="images/components/StraightStair.png" width="132" alt="直跑斜梯">](images/components/StraightStair.png) | `SS_STAIR_STRAIGHT` | GB 4053.2-2009 |
| 44 | 护笼直梯 | [<img src="images/components/SafetyCagedLadder.png" width="132" alt="护笼直梯">](images/components/SafetyCagedLadder.png) | `SS_LADDER` | GB 4053.1-2009 |
| 45 | 安全栏杆 | [<img src="images/components/HandrailGuardrail.png" width="132" alt="安全栏杆">](images/components/HandrailGuardrail.png) | `SS_HANDRAIL` | GB 4053.3-2009 |
| 46 | 跨线过桥梯 | [<img src="images/components/CrossoverStairBridge.png" width="132" alt="跨线过桥梯">](images/components/CrossoverStairBridge.png) | `SS_CROSSOVER_BRIDGE` | GB 4053.2-2009 |
| 47 | 高空悬挑平台 | [<img src="images/components/CantileverInspectionPlatform.png" width="132" alt="高空悬挑平台">](images/components/CantileverInspectionPlatform.png) | `SS_CANTILEVER_PLAT` | GB 4053.3-2009 |
| 48 | 无中柱板式钢螺旋梯 | [<img src="images/components/SlabSpiralStair.png" width="132" alt="无中柱板式钢螺旋梯">](images/components/SlabSpiralStair.png) | `SS_SLAB_SPIRAL_STAIR` | 15J401 |
| 49 | 平台钢格栅板排板 | [<img src="images/components/GratingPlateLayout.png" width="132" alt="平台钢格栅板排板">](images/components/GratingPlateLayout.png) | `SS_GRATING_LAYOUT` | 15J401 |
| 50 | 屋面/上吊车钢直梯与斜梯 | [<img src="images/components/RoofAccessLadder.png" width="132" alt="屋面/上吊车钢直梯与斜梯">](images/components/RoofAccessLadder.png) | `SS_ROOF_LADDER` | 15J401 |

### Pipe Supports & Hangers (18)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 51 | 加劲管托 | [<img src="images/components/PipeShoeSupport.png" width="132" alt="加劲管托">](images/components/PipeShoeSupport.png) | `SS_PIPESHOE` | HG/T 21629-2021 |
| 52 | 悬臂管架 | [<img src="images/components/PipeCantileverSupport.png" width="132" alt="悬臂管架">](images/components/PipeCantileverSupport.png) | `SS_PS_CANTILEVER` | HG/T 21629-2021 |
| 53 | 三角管架 | [<img src="images/components/PipeTriangularSupport.png" width="132" alt="三角管架">](images/components/PipeTriangularSupport.png) | `SS_PS_TRIANGLE` | HG/T 21629-2021 |
| 54 | L形/倒L架 | [<img src="images/components/PipeLFrameSupport.png" width="132" alt="L形/倒L架">](images/components/PipeLFrameSupport.png) | `SS_PS_LFRAME` | HG/T 21629-2021 |
| 55 | T形/倒T架 | [<img src="images/components/PipeTFrameSupport.png" width="132" alt="T形/倒T架">](images/components/PipeTFrameSupport.png) | `SS_PS_TFRAME` | HG/T 21629-2021 |
| 56 | 门形/倒门架 | [<img src="images/components/PipePortalSupport.png" width="132" alt="门形/倒门架">](images/components/PipePortalSupport.png) | `SS_PS_PORTAL` | HG/T 21629-2021 |
| 57 | 单杆吊架 | [<img src="images/components/PipeSingleRodHanger.png" width="132" alt="单杆吊架">](images/components/PipeSingleRodHanger.png) | `SS_PS_RODHANGER` | 25S402 |
| 58 | 双杆吊架 | [<img src="images/components/PipeDoubleRodHanger.png" width="132" alt="双杆吊架">](images/components/PipeDoubleRodHanger.png) | `SS_PS_DOUBLEROD` | 25S402 |
| 59 | 耳轴支腿 | [<img src="images/components/PipeTrunnionSupport.png" width="132" alt="耳轴支腿">](images/components/PipeTrunnionSupport.png) | `SS_PS_TRUNNION` | HG/T 21629-2021 |
| 60 | 可调支架 | [<img src="images/components/PipeAdjustableSupport.png" width="132" alt="可调支架">](images/components/PipeAdjustableSupport.png) | `SS_PS_ADJUSTABLE` | HG/T 21629-2021 |
| 61 | 可变弹簧 | [<img src="images/components/PipeSpringHanger.png" width="132" alt="可变弹簧">](images/components/PipeSpringHanger.png) | `SS_PS_SPRING` | GB/T 17116.2-2018 |
| 62 | 恒力弹簧 | [<img src="images/components/PipeConstantSpringHanger.png" width="132" alt="恒力弹簧">](images/components/PipeConstantSpringHanger.png) | `SS_PS_CONSTSPRING` | GB/T 17116.2-2018 |
| 63 | 导向限位 | [<img src="images/components/PipeGuideStopSupport.png" width="132" alt="导向限位">](images/components/PipeGuideStopSupport.png) | `SS_PS_GUIDE` | HG/T 21629-2021 |
| 64 | 固定管架 | [<img src="images/components/PipeAnchorFixedSupport.png" width="132" alt="固定管架">](images/components/PipeAnchorFixedSupport.png) | `SS_PS_ANCHOR` | HG/T 21629-2021 |
| 65 | PTFE滑托 | [<img src="images/components/PipeSlidingPtfeShoe.png" width="132" alt="PTFE滑托">](images/components/PipeSlidingPtfeShoe.png) | `SS_PS_PTFE` | HG/T 21629-2021 |
| 66 | 保冷管托 | [<img src="images/components/PipeCryogenicInsulatedSupport.png" width="132" alt="保冷管托">](images/components/PipeCryogenicInsulatedSupport.png) | `SS_PS_CRYO` | SH/T 3073-2016 |
| 67 | 立管管夹 | [<img src="images/components/PipeRiserClampSupport.png" width="132" alt="立管管夹">](images/components/PipeRiserClampSupport.png) | `SS_PS_RISER` | HG/T 21629-2021 |
| 68 | 刚性拉撑 | [<img src="images/components/PipeSwayBraceSnubber.png" width="132" alt="刚性拉撑">](images/components/PipeSwayBraceSnubber.png) | `SS_PS_SWAYBRACE` | GB/T 17116.1-2018 |

### Chemical & Storage Equipment (13)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 69 | 容器鞍座 | [<img src="images/components/VesselSupport.png" width="132" alt="容器鞍座">](images/components/VesselSupport.png) | `SS_SADDLE` | NB/T 47042-2014 |
| 70 | 塔器平台 | [<img src="images/components/TowerCircularPlatform.png" width="132" alt="塔器平台">](images/components/TowerCircularPlatform.png) | `SS_TOWER_PLAT` | HG/T 21574-2018 |
| 71 | 塔器裙座 | [<img src="images/components/VerticalVesselSkirt.png" width="132" alt="塔器裙座">](images/components/VerticalVesselSkirt.png) | `SS_SKIRT` | NB/T 47041-2014 |
| 72 | 罐顶栏杆 | [<img src="images/components/TankRoofHandrail.png" width="132" alt="罐顶栏杆">](images/components/TankRoofHandrail.png) | `SS_TANK_RAIL` | SH/T 3070-2016 |
| 73 | 换热器抽芯架 | [<img src="images/components/HeatExchangerRackFrame.png" width="132" alt="换热器抽芯架">](images/components/HeatExchangerRackFrame.png) | `SS_EXCHANGER_RACK` | SH/T 3070-2016 |
| 74 | 火炬支撑塔架 | [<img src="images/components/FlareStackGuyedTower.png" width="132" alt="火炬支撑塔架">](images/components/FlareStackGuyedTower.png) | `SS_FLARE_TOWER` | SH/T 3070-2016 |
| 75 | 多层综合管廊 | [<img src="images/components/MultiTierPipeRack.png" width="132" alt="多层综合管廊">](images/components/MultiTierPipeRack.png) | `SS_MULTI_PIPERACK` | SH/T 3055-2017 |
| 76 | 工业炉体框架 | [<img src="images/components/FurnaceSteelFrame.png" width="132" alt="工业炉体框架">](images/components/FurnaceSteelFrame.png) | `SS_FURNACE_FRAME` | SH/T 3070-2016 |
| 77 | 钢制立式储罐 | [<img src="images/components/StorageTankShell.png" width="132" alt="钢制立式储罐">](images/components/StorageTankShell.png) | `SS_STORAGE_TANK` | GB 50341-2014 |
| 78 | 卧式管道鞍座 | [<img src="images/components/PipeSaddleSupport.png" width="132" alt="卧式管道鞍座">](images/components/PipeSaddleSupport.png) | `SS_PIPE_SADDLE` | NB/T 47042-2014 |
| 79 | 空分冷箱框架 | [<img src="images/components/ColdBoxSteelFrame.png" width="132" alt="空分冷箱框架">](images/components/ColdBoxSteelFrame.png) | `SS_COLDBOX_FRAME` | HG/T 20679-2014 |
| 80 | 球形储罐支柱与拉杆体系 | [<img src="images/components/SphericalTankLegSupport.png" width="132" alt="球形储罐支柱与拉杆体系">](images/components/SphericalTankLegSupport.png) | `SS_SPHERICAL_TANK_LEG` | SH/T 3077-2012 |
| 81 | 汽车/火车鹤管装卸栈台 | [<img src="images/components/LoadingRackPlatform.png" width="132" alt="汽车/火车鹤管装卸栈台">](images/components/LoadingRackPlatform.png) | `SS_LOADING_RACK` | SH/T 3007-2014 |

### Power, Metallurgy & New Energy (35)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 82 | 变电构架 | [<img src="images/components/SubstationGantryFrame.png" width="132" alt="变电构架">](images/components/SubstationGantryFrame.png) | `SS_GANTRY` | DL/T 5218-2012 |
| 83 | 电缆支架 | [<img src="images/components/CableTrenchSupport.png" width="132" alt="电缆支架">](images/components/CableTrenchSupport.png) | `SS_CABLE_RACK` | DL/T 5221-2016 |
| 84 | 重型吊车梁 | [<img src="images/components/CraneRunwayGirder.png" width="132" alt="重型吊车梁">](images/components/CraneRunwayGirder.png) | `SS_CRANE_BEAM` | 16G519 |
| 85 | 柱间支撑 | [<img src="images/components/CrossBracingFrame.png" width="132" alt="柱间支撑">](images/components/CrossBracingFrame.png) | `SS_XBRACE` | 19G518 |
| 86 | 独立避雷针 | [<img src="images/components/SubstationLightningMast.png" width="132" alt="独立避雷针">](images/components/SubstationLightningMast.png) | `SS_LIGHTNING_MAST` | DL/T 5218-2012 |
| 87 | 一次设备支架 | [<img src="images/components/SubstationEquipmentSupport.png" width="132" alt="一次设备支架">](images/components/SubstationEquipmentSupport.png) | `SS_EQUIP_SUPPORT` | DL/T 5218-2012 |
| 88 | 管母线支撑架 | [<img src="images/components/SubstationBusbarBridge.png" width="132" alt="管母线支撑架">](images/components/SubstationBusbarBridge.png) | `SS_BUSBAR_SUPPORT` | DL/T 5218-2012 |
| 89 | 主变防火墙骨架 | [<img src="images/components/SubstationTransformerFirewallFrame.png" width="132" alt="主变防火墙骨架">](images/components/SubstationTransformerFirewallFrame.png) | `SS_FIREWALL_FRAME` | DL/T 5218-2012 |
| 90 | GIS检修钢平台 | [<img src="images/components/SubstationGISPlatform.png" width="132" alt="GIS检修钢平台">](images/components/SubstationGISPlatform.png) | `SS_GIS_PLATFORM` | DL/T 5218-2012 |
| 91 | 主变门型构架 | [<img src="images/components/SubstationTransformerGantry.png" width="132" alt="主变门型构架">](images/components/SubstationTransformerGantry.png) | `SS_XFMR_GANTRY` | DL/T 5218-2012 |
| 92 | 电容器钢构架 | [<img src="images/components/SubstationCapacitorRack.png" width="132" alt="电容器钢构架">](images/components/SubstationCapacitorRack.png) | `SS_CAPACITOR_RACK` | DL/T 5218-2012 |
| 93 | 架空电缆桥架柱 | [<img src="images/components/SubstationCableBridge.png" width="132" alt="架空电缆桥架柱">](images/components/SubstationCableBridge.png) | `SS_CABLE_BRIDGE` | DL/T 5221-2016 |
| 94 | 变电人字柱构架 | [<img src="images/components/AFrameSubstationGantry.png" width="132" alt="变电人字柱构架">](images/components/AFrameSubstationGantry.png) | `SS_AFRAME_GANTRY` | DL/T 5218-2012 |
| 95 | 固定式光伏支架 | [<img src="images/components/FixedPvMountingRack.png" width="132" alt="固定式光伏支架">](images/components/FixedPvMountingRack.png) | `SS_PV_FIXED` | NB/T 10115-2018 |
| 96 | 可调/跟踪光伏支架 | [<img src="images/components/TrackingPvMountingRack.png" width="132" alt="可调/跟踪光伏支架">](images/components/TrackingPvMountingRack.png) | `SS_PV_TRACKER` | NB/T 10115-2018 |
| 97 | 风机钢塔筒 | [<img src="images/components/WindTurbineTower.png" width="132" alt="风机钢塔筒">](images/components/WindTurbineTower.png) | `SS_WIND_TOWER` | NB/T 10907-2021 |
| 98 | 储能舱/箱变基础平台 | [<img src="images/components/EnergyStoragePlatform.png" width="132" alt="储能舱/箱变基础平台">](images/components/EnergyStoragePlatform.png) | `SS_ESS_PLATFORM` | GB 50017-2017 |
| 99 | 架空输电线路铁塔 | [<img src="images/components/TransmissionLineTower.png" width="132" alt="架空输电线路铁塔">](images/components/TransmissionLineTower.png) | `SS_TRANSMISSION_TOWER` | DL/T 5154-2012 |
| 100 | 散料输送转运站钢结构框架 | [<img src="images/components/BulkTransferStationFrame.png" width="132" alt="散料输送转运站钢结构框架">](images/components/BulkTransferStationFrame.png) | `SS_BULK_TRANSFER_FRAME` | GB 50017-2017 |
| 101 | 火电大型锅炉钢架 | [<img src="images/components/BoilerSteelFrame.png" width="132" alt="火电大型锅炉钢架">](images/components/BoilerSteelFrame.png) | `SS_BOILER_STEEL_FRAME` | DL/T 5047 |
| 102 | 海上风电导管架基础与过渡段 | [<img src="images/components/OffshoreJacketFoundation.png" width="132" alt="海上风电导管架基础与过渡段">](images/components/OffshoreJacketFoundation.png) | `SS_OFFSHORE_JACKET` | NB/T 10105-2018 |
| 103 | 500kV双回路直线钢管塔 | [<img src="images/components/TubularTransmissionTower500kV.png" width="132" alt="500kV双回路直线钢管塔">](images/components/TubularTransmissionTower500kV.png) | `SS_TOWER_500KV` | DL/T 5154-2012 |
| 104 | 500kV变电站多跨联合构架 | [<img src="images/components/SubstationGantry500kV.png" width="132" alt="500kV变电站多跨联合构架">](images/components/SubstationGantry500kV.png) | `SS_GANTRY_500KV` | DL/T 5457-2012 |
| 105 | 500kV构架三肢钢管端柱(GZ-1) | [<img src="images/components/GantryEndColumn500kV.png" width="132" alt="500kV构架三肢钢管端柱(GZ-1)">](images/components/GantryEndColumn500kV.png) | `SS_GANTRY_GZ1` | DL/T 5457-2012 |
| 106 | 500kV构架双肢人字中柱(GZ-2) | [<img src="images/components/GantryMidColumn500kV.png" width="132" alt="500kV构架双肢人字中柱(GZ-2)">](images/components/GantryMidColumn500kV.png) | `SS_GANTRY_GZ2` | DL/T 5457-2012 |
| 107 | 500kV三角形格构挂线横梁(GL-1) | [<img src="images/components/GantryLatticeBeam500kV.png" width="132" alt="500kV三角形格构挂线横梁(GL-1)">](images/components/GantryLatticeBeam500kV.png) | `SS_GANTRY_GL1` | DL/T 5457-2012 |
| 108 | 构架梁上格栅检修走道(GDB) | [<img src="images/components/GantryBeamWalkway500kV.png" width="132" alt="构架梁上格栅检修走道(GDB)">](images/components/GantryBeamWalkway500kV.png) | `SS_GANTRY_GDB` | YB/T 4001.1-2007 |
| 109 | 500kV构架柱顶避雷线柱(DZ-1) | [<img src="images/components/GantryGroundWirePost500kV.png" width="132" alt="500kV构架柱顶避雷线柱(DZ-1)">](images/components/GantryGroundWirePost500kV.png) | `SS_GANTRY_DZ1` | DL/T 5457-2012 |
| 110 | 500kV多段变径法兰避雷针(BLZ-1) | [<img src="images/components/TaperedLightningRod500kV.png" width="132" alt="500kV多段变径法兰避雷针(BLZ-1)">](images/components/TaperedLightningRod500kV.png) | `SS_GANTRY_BLZ1` | DL/T 5457-2012 |
| 111 | 500kV构架爬梯与防坠落装置(GT) | [<img src="images/components/GantryAccessLadder500kV.png" width="132" alt="500kV构架爬梯与防坠落装置(GT)">](images/components/GantryAccessLadder500kV.png) | `SS_GANTRY_GT` | GB 4053.1-2009 |
| 112 | 直接空冷岛ACC A型钢平台 | [<img src="images/components/DirectAirCoolingPlatform.png" width="132" alt="直接空冷岛ACC A型钢平台">](images/components/DirectAirCoolingPlatform.png) | `SS_ACC_PLATFORM` | DL/T 5094-2012 |
| 113 | 火电厂原煤斗(上方下圆钢煤斗) | [<img src="images/components/CoalBunkerSteelHopper.png" width="132" alt="火电厂原煤斗(上方下圆钢煤斗)">](images/components/CoalBunkerSteelHopper.png) | `SS_COAL_BUNKER` | DL/T 5047-2018 |
| 114 | 高炉炉体框架与热风炉平台 | [<img src="images/components/BlastFurnaceSteelFrame.png" width="132" alt="高炉炉体框架与热风炉平台">](images/components/BlastFurnaceSteelFrame.png) | `SS_BLAST_FURNACE` | GB 50017-2017 |
| 115 | 除尘器/脱硫脱硝反应器钢架 | [<img src="images/components/EspScrReactorSteelFrame.png" width="132" alt="除尘器/脱硫脱硝反应器钢架">](images/components/EspScrReactorSteelFrame.png) | `SS_ESP_SCR_FRAME` | DL/T 5094-2012 |
| 116 | 柔性索光伏支架 | [<img src="images/components/FlexibleCablePvSupport.png" width="132" alt="柔性索光伏支架">](images/components/FlexibleCablePvSupport.png) | `SS_FLEX_PV` | NB/T 10115-2018 |

### Space & Special Structures (20)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 117 | 空间网架 | [<img src="images/components/SpaceGridTruss.png" width="132" alt="空间网架">](images/components/SpaceGridTruss.png) | `SS_SPACEGRID` | JGJ 7-2010 |
| 118 | 箱形主梁 | [<img src="images/components/BoxGirderBeam.png" width="132" alt="箱形主梁">](images/components/BoxGirderBeam.png) | `SS_BOXGIRDER` | GB 50017-2017 |
| 119 | 格构式柱 | [<img src="images/components/LatticeLacedColumn.png" width="132" alt="格构式柱">](images/components/LatticeLacedColumn.png) | `SS_LATTICECOL` | GB 50017-2017 |
| 120 | 檩条拉条 | [<img src="images/components/PurlinGirtSystem.png" width="132" alt="檩条拉条">](images/components/PurlinGirtSystem.png) | `SS_PURLIN` | GB 50018-2002 |
| 121 | 单轨吊梁 | [<img src="images/components/MonorailHoistBeam.png" width="132" alt="单轨吊梁">](images/components/MonorailHoistBeam.png) | `SS_MONORAIL` | GB 50017-2017 |
| 122 | 工业烟囱 | [<img src="images/components/SteelChimneyStack.png" width="132" alt="工业烟囱">](images/components/SteelChimneyStack.png) | `SS_CHIMNEY` | GB 50051-2021 |
| 123 | 撬装底座 | [<img src="images/components/EquipmentSkidBase.png" width="132" alt="撬装底座">](images/components/EquipmentSkidBase.png) | `SS_SKID` | SH/T 3070-2016 |
| 124 | 钢制筒仓 | [<img src="images/components/SteelSiloHopper.png" width="132" alt="钢制筒仓">](images/components/SteelSiloHopper.png) | `SS_SILO` | GB 50077-2017 |
| 125 | 皮带机通廊桁架 | [<img src="images/components/ConveyorGalleryTruss.png" width="132" alt="皮带机通廊桁架">](images/components/ConveyorGalleryTruss.png) | `SS_CONVEYOR_TRUSS` | GB 50017-2017 |
| 126 | 柱面网壳屋盖 | [<img src="images/components/SpaceBarrelVaultTruss.png" width="132" alt="柱面网壳屋盖">](images/components/SpaceBarrelVaultTruss.png) | `SS_BARREL_VAULT` | JGJ 7-2010 |
| 127 | 斜放四角锥网架 | [<img src="images/components/DiagonalSquarePyramidGrid.png" width="132" alt="斜放四角锥网架">](images/components/DiagonalSquarePyramidGrid.png) | `SS_DIAG_GRID` | JGJ 7-2010 |
| 128 | 三角锥网架 | [<img src="images/components/TriangularPyramidGrid.png" width="132" alt="三角锥网架">](images/components/TriangularPyramidGrid.png) | `SS_TRI_GRID` | JGJ 7-2010 |
| 129 | 蜂窝形网架 | [<img src="images/components/HoneycombSpaceGrid.png" width="132" alt="蜂窝形网架">](images/components/HoneycombSpaceGrid.png) | `SS_HONEYCOMB_GRID` | JGJ 7-2010 |
| 130 | 球面网壳 | [<img src="images/components/SphericalDomeShell.png" width="132" alt="球面网壳">](images/components/SphericalDomeShell.png) | `SS_SPHERICAL_DOME` | JGJ 7-2010 |
| 131 | 张弦梁 | [<img src="images/components/BeamStringStructure.png" width="132" alt="张弦梁">](images/components/BeamStringStructure.png) | `SS_BEAM_STRING` | JGJ 257-2012 |
| 132 | 三角形管桁架 | [<img src="images/components/TriangularPipeTruss.png" width="132" alt="三角形管桁架">](images/components/TriangularPipeTruss.png) | `SS_TRI_PIPE_TRUSS` | JGJ 7-2010 |
| 133 | 梯形管桁架 | [<img src="images/components/TrapezoidalPipeTruss.png" width="132" alt="梯形管桁架">](images/components/TrapezoidalPipeTruss.png) | `SS_TRAP_PIPE_TRUSS` | JGJ 7-2010 |
| 134 | 市政人行天桥 | [<img src="images/components/PedestrianOverpassBridge.png" width="132" alt="市政人行天桥">](images/components/PedestrianOverpassBridge.png) | `SS_FOOTBRIDGE` | CJJ 69-1995 |
| 135 | 幕墙钢龙骨 | [<img src="images/components/CurtainWallMullionFrame.png" width="132" alt="幕墙钢龙骨">](images/components/CurtainWallMullionFrame.png) | `SS_CURTAIN_WALL` | JGJ 102-2003 |
| 136 | 广告牌/信号灯杆 | [<img src="images/components/BillboardTrafficPole.png" width="132" alt="广告牌/信号灯杆">](images/components/BillboardTrafficPole.png) | `SS_SIGN_GANTRY` | CECS 148:2003 |

### Steel Bridges (10)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 137 | 单箱双室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridge.png" width="132" alt="单箱双室钢箱梁桥">](images/components/SteelBoxGirderBridge.png) | `SS_BRIDGE_BOXGIRDER` | JTG D64-2015 |
| 138 | 系杆拱桥（钢管拱） | [<img src="images/components/SteelTiedArchBridge.png" width="132" alt="系杆拱桥（钢管拱）">](images/components/SteelTiedArchBridge.png) | `SS_BRIDGE_TIEDARCH` | JTG D64-2015 |
| 139 | 钢桁梁桥 | [<img src="images/components/SteelTrussGirderBridge.png" width="132" alt="钢桁梁桥">](images/components/SteelTrussGirderBridge.png) | `SS_BRIDGE_TRUSSGIRDER` | JTG D64-2015 |
| 140 | 单箱单室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeSingleCell.png" width="132" alt="单箱单室钢箱梁桥">](images/components/SteelBoxGirderBridgeSingleCell.png) | `SS_BRIDGE_BOXGIRDER_SINGLE` | JTG D64-2015 |
| 141 | 单箱多室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeMultiCell.png" width="132" alt="单箱多室钢箱梁桥">](images/components/SteelBoxGirderBridgeMultiCell.png) | `SS_BRIDGE_BOXGIRDER_MULTI` | JTG D64-2015 |
| 142 | 扁平流线型钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeStreamlined.png" width="132" alt="扁平流线型钢箱梁桥">](images/components/SteelBoxGirderBridgeStreamlined.png) | `SS_BRIDGE_BOXGIRDER_STREAM` | JTG D64-2015 |
| 143 | 钢混叠合梁桥 | [<img src="images/components/SteelConcreteCompositeGirderBridge.png" width="132" alt="钢混叠合梁桥">](images/components/SteelConcreteCompositeGirderBridge.png) | `SS_COMPOSITE_GIRDER_BRIDGE` | JTG D64-2015 |
| 144 | 独柱/门式钢桥墩与钢盖梁 | [<img src="images/components/SteelBridgePierCapBeam.png" width="132" alt="独柱/门式钢桥墩与钢盖梁">](images/components/SteelBridgePierCapBeam.png) | `SS_BRIDGE_PIER_CAP` | JTG D64-2015 |
| 145 | 斜拉桥钢索塔与钢锚箱 | [<img src="images/components/CableStayedBridgePylonAnchor.png" width="132" alt="斜拉桥钢索塔与钢锚箱">](images/components/CableStayedBridgePylonAnchor.png) | `SS_CABLE_PYLON` | JTG D64-2015 |
| 146 | 高速跨线门架(ETC/情报板) | [<img src="images/components/HighwaySignGantry.png" width="132" alt="高速跨线门架(ETC/情报板)">](images/components/HighwaySignGantry.png) | `SS_ETC_GANTRY` | JTG D60-2015 |

### Zone Assemblies (10)

| # | Structure | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 147 | 钢平台成套 | [<img src="images/components/PlatformAssembly.png" width="132" alt="钢平台成套">](images/components/PlatformAssembly.png) | `SS_ZONE_PLATFORM` | GB 50017-2017 |
| 148 | 厂房柱列成套 | [<img src="images/components/ColumnRowAssembly.png" width="132" alt="厂房柱列成套">](images/components/ColumnRowAssembly.png) | `SS_ZONE_COLROW` | GB 50017-2017 |
| 149 | 管廊成套 | [<img src="images/components/PipeRackAssembly.png" width="132" alt="管廊成套">](images/components/PipeRackAssembly.png) | `SS_ZONE_PIPERACK` | SH/T 3055-2017 |
| 150 | 楼梯成套 | [<img src="images/components/StairAssembly.png" width="132" alt="楼梯成套">](images/components/StairAssembly.png) | `SS_ZONE_STAIR` | GB 4053.2-2009 |
| 151 | 轻钢厂房成套 | [<img src="images/components/PortalHallAssembly.png" width="132" alt="轻钢厂房成套">](images/components/PortalHallAssembly.png) | `SS_ZONE_HALL` | GB 51022-2015 |
| 152 | 连廊通廊成套 | [<img src="images/components/WalkwayBridgeAssembly.png" width="132" alt="连廊通廊成套">](images/components/WalkwayBridgeAssembly.png) | `SS_ZONE_WALKWAY` | GB 50017-2017 |
| 153 | 设备框架成套 | [<img src="images/components/EquipmentFrameAssembly.png" width="132" alt="设备框架成套">](images/components/EquipmentFrameAssembly.png) | `SS_ZONE_EQFRAME` | SH/T 3070-2016 |
| 154 | 钢雨棚成套 | [<img src="images/components/CanopyAssembly.png" width="132" alt="钢雨棚成套">](images/components/CanopyAssembly.png) | `SS_ZONE_CANOPY` | GB 50017-2017 |
| 155 | 变电配电区成套 | [<img src="images/components/SubstationSwitchyardAssembly.png" width="132" alt="变电配电区成套">](images/components/SubstationSwitchyardAssembly.png) | `SS_ZONE_SWITCHYARD` | DL/T 5218-2012 |
| 156 | 管廊走道梯道成套 | [<img src="images/components/IndustrialCorridorAssembly.png" width="132" alt="管廊走道梯道成套">](images/components/IndustrialCorridorAssembly.png) | `SS_ZONE_CORRIDOR` | SH/T 3055-2017 |

## Detailing Connections (51)

| # | Connection | Preview | Command | Primary standard |
|---:|---|---|---|---|
| 1 | 端板刚接 | [<img src="images/connections/BeamColumnEndPlateMoment.png" width="132" alt="端板刚接">](images/connections/BeamColumnEndPlateMoment.png) | `SS_CONN_ENDPLATE` | GB 51022-2015 |
| 2 | 栓焊刚接 | [<img src="images/connections/BeamColumnWeldedBoltedMoment.png" width="132" alt="栓焊刚接">](images/connections/BeamColumnWeldedBoltedMoment.png) | `SS_CONN_WELDBOLT` | GB 50017-2017 |
| 3 | 钢梁拼接 | [<img src="images/connections/BeamSpliceBolted.png" width="132" alt="钢梁拼接">](images/connections/BeamSpliceBolted.png) | `SS_CONN_BEAMSPLICE` | GB 50017-2017 |
| 4 | 钢柱拼接 | [<img src="images/connections/ColumnSpliceBolted.png" width="132" alt="钢柱拼接">](images/connections/ColumnSpliceBolted.png) | `SS_CONN_COLSPLICE` | GB 50017-2017 |
| 5 | 门架屋脊端板 | [<img src="images/connections/PortalFrameRidgeEndPlate.png" width="132" alt="门架屋脊端板">](images/connections/PortalFrameRidgeEndPlate.png) | `SS_CONN_RIDGE` | GB 51022-2015 |
| 6 | 钢柱牛腿托座 | [<img src="images/connections/CantileverCorbelBracket.png" width="132" alt="钢柱牛腿托座">](images/connections/CantileverCorbelBracket.png) | `SS_CONN_CORBEL` | GB 50017-2017 |
| 7 | 主次梁剪力板 | [<img src="images/connections/BeamToBeamShearPlate.png" width="132" alt="主次梁剪力板">](images/connections/BeamToBeamShearPlate.png) | `SS_CONN_SHEARPLATE` | 16G519 |
| 8 | 双角钢铰接 | [<img src="images/connections/BeamColumnDoubleAngleShear.png" width="132" alt="双角钢铰接">](images/connections/BeamColumnDoubleAngleShear.png) | `SS_CONN_DBLANGLE` | GB 50017-2017 |
| 9 | 支撑节点板 | [<img src="images/connections/BraceGussetPlate.png" width="132" alt="支撑节点板">](images/connections/BraceGussetPlate.png) | `SS_CONN_GUSSET` | GB 50017-2017 |
| 10 | 管相贯K/T/Y节点 | [<img src="images/connections/TubularKTJointWelded.png" width="132" alt="管相贯K/T/Y节点">](images/connections/TubularKTJointWelded.png) | `SS_CONN_KTJOINT` | GB 50017-2017 |
| 11 | 外露式柱脚节点 | [<img src="images/connections/ColumnBasePlate.png" width="132" alt="外露式柱脚节点">](images/connections/ColumnBasePlate.png) | `SS_CONN_BASEPLATE` | GB 50017-2017 |
| 12 | 埋入/插入式柱脚节点 | [<img src="images/connections/ColumnBaseEmbedded.png" width="132" alt="埋入/插入式柱脚节点">](images/connections/ColumnBaseEmbedded.png) | `SS_CONN_EMBEDBASE` | GB 50017-2017 |
| 13 | 平齐端板刚接 | [<img src="images/connections/BeamColumnFlushEndPlate.png" width="132" alt="平齐端板刚接">](images/connections/BeamColumnFlushEndPlate.png) | `SS_CONN_FLUSH_EP` | GB 51022-2015 |
| 14 | 翼缘盖板刚接 | [<img src="images/connections/BeamColumnFlangePlateMoment.png" width="132" alt="翼缘盖板刚接">](images/connections/BeamColumnFlangePlateMoment.png) | `SS_CONN_FLANGE_PL` | GB 50017-2017 |
| 15 | 狗骨式削弱节点 | [<img src="images/connections/BeamColumnRbsDogbone.png" width="132" alt="狗骨式削弱节点">](images/connections/BeamColumnRbsDogbone.png) | `SS_CONN_RBS_DOGBONE` | GB 50011-2010(2016年版) |
| 16 | 铰接平板柱脚节点 | [<img src="images/connections/ColumnBasePinned.png" width="132" alt="铰接平板柱脚节点">](images/connections/ColumnBasePinned.png) | `SS_CONN_BASE_PIN` | GB 50017-2017 |
| 17 | 外包式钢柱脚节点 | [<img src="images/connections/ColumnBaseEncased.png" width="132" alt="外包式钢柱脚节点">](images/connections/ColumnBaseEncased.png) | `SS_CONN_BASE_ENCASED` | GB 50017-2017 |
| 18 | 杯口式钢柱脚节点 | [<img src="images/connections/ColumnBaseSocket.png" width="132" alt="杯口式钢柱脚节点">](images/connections/ColumnBaseSocket.png) | `SS_CONN_BASE_SOCKET` | GB 50017-2017 |
| 19 | 抗剪键柱脚节点 | [<img src="images/connections/ColumnBaseShearKey.png" width="132" alt="抗剪键柱脚节点">](images/connections/ColumnBaseShearKey.png) | `SS_CONN_BASE_SKEY` | GB 50017-2017 |
| 20 | 钢梁端板拼接 | [<img src="images/connections/BeamSpliceEndPlate.png" width="132" alt="钢梁端板拼接">](images/connections/BeamSpliceEndPlate.png) | `SS_CONN_BEAM_EP_SPL` | GB 50017-2017 |
| 21 | 悬挑梁刚接 | [<img src="images/connections/BeamCantileverSplice.png" width="132" alt="悬挑梁刚接">](images/connections/BeamCantileverSplice.png) | `SS_CONN_CANTILEVER` | GB 50017-2017 |
| 22 | 支撑销轴连接 | [<img src="images/connections/BracePinConnection.png" width="132" alt="支撑销轴连接">](images/connections/BracePinConnection.png) | `SS_CONN_BRACE_PIN` | GB 50017-2017 |
| 23 | BRB支撑节点 | [<img src="images/connections/BraceBrbConnection.png" width="132" alt="BRB支撑节点">](images/connections/BraceBrbConnection.png) | `SS_CONN_BRACE_BRB` | JGJ 99-2015 |
| 24 | 檩条搭接节点 | [<img src="images/connections/PurlinCzLapConnection.png" width="132" alt="檩条搭接节点">](images/connections/PurlinCzLapConnection.png) | `SS_CONN_PURLIN_LAP` | GB 51022-2015 |
| 25 | 隅撑连接节点 | [<img src="images/connections/PurlinKneeBraceConnection.png" width="132" alt="隅撑连接节点">](images/connections/PurlinKneeBraceConnection.png) | `SS_CONN_KNEE_BRACE` | GB 51022-2015 |
| 26 | 吊车制动板节点 | [<img src="images/connections/CraneBrakePlateConnection.png" width="132" alt="吊车制动板节点">](images/connections/CraneBrakePlateConnection.png) | `SS_CONN_CRANE_BRAKE` | GB 50017-2017 |
| 27 | 轨道压板车挡 | [<img src="images/connections/CraneRailClampStop.png" width="132" alt="轨道压板车挡">](images/connections/CraneRailClampStop.png) | `SS_CONN_CRANE_CLAMP` | GB 50017-2017 |
| 28 | 管桁架Y/X相贯 | [<img src="images/connections/TubularYXJointWelded.png" width="132" alt="管桁架Y/X相贯">](images/connections/TubularYXJointWelded.png) | `SS_CONN_TUBE_YX` | GB 50017-2017 |
| 29 | 网架球节点 | [<img src="images/connections/SpaceGridSphereNode.png" width="132" alt="网架球节点">](images/connections/SpaceGridSphereNode.png) | `SS_CONN_SPHERE_NODE` | JGJ 7-2010 |
| 30 | 圆管法兰螺栓 | [<img src="images/connections/PipeFlangeBolted.png" width="132" alt="圆管法兰螺栓">](images/connections/PipeFlangeBolted.png) | `SS_CONN_PIPE_FLANGE` | GB 50017-2017 |
| 31 | 腹板加劲肋深化 | [<img src="images/connections/WebStiffenerRibDetail.png" width="132" alt="腹板加劲肋深化">](images/connections/WebStiffenerRibDetail.png) | `SS_CONN_STIFFENER` | GB 50017-2017 |
| 32 | 预埋件锚栓节点 | [<img src="images/connections/EmbeddedAnchorPlate.png" width="132" alt="预埋件锚栓节点">](images/connections/EmbeddedAnchorPlate.png) | `SS_CONN_EMBED_ANCHOR` | JGJ 145-2013 |
| 33 | 箱形柱隔板贯通刚接节点 | [<img src="images/connections/BoxColumnThroughDiaphragm.png" width="132" alt="箱形柱隔板贯通刚接节点">](images/connections/BoxColumnThroughDiaphragm.png) | `SS_CONN_BOX_THRU_DIA` | GB 50017-2017 |
| 34 | 箱形柱内隔板(电渣焊)节点 | [<img src="images/connections/BoxColumnInternalDiaphragmESW.png" width="132" alt="箱形柱内隔板(电渣焊)节点">](images/connections/BoxColumnInternalDiaphragmESW.png) | `SS_CONN_BOX_INT_DIA` | GB 50017-2017 |
| 35 | H形柱弱轴梁柱刚接节点 | [<img src="images/connections/BeamColumnWeakAxisMoment.png" width="132" alt="H形柱弱轴梁柱刚接节点">](images/connections/BeamColumnWeakAxisMoment.png) | `SS_CONN_H_WEAK_AXIS` | GB 50017-2017 |
| 36 | 梁端加腋加强型刚接节点 | [<img src="images/connections/BeamColumnHaunchedMoment.png" width="132" alt="梁端加腋加强型刚接节点">](images/connections/BeamColumnHaunchedMoment.png) | `SS_CONN_BEAM_HAUNCH` | GB 50011-2010 |
| 37 | 梁腹板开洞补强节点 | [<img src="images/connections/BeamWebOpeningReinforced.png" width="132" alt="梁腹板开洞补强节点">](images/connections/BeamWebOpeningReinforced.png) | `SS_CONN_WEB_OPENING` | GB 50017-2017 |
| 38 | 钢管混凝土柱环板/牛腿节点 | [<img src="images/connections/CfstColumnRingPlate.png" width="132" alt="钢管混凝土柱环板/牛腿节点">](images/connections/CfstColumnRingPlate.png) | `SS_CONN_CFST_RING` | GB 50017-2017 |
| 39 | 柱截面转换拼接节点 | [<img src="images/connections/ColumnSectionTransitionSplice.png" width="132" alt="柱截面转换拼接节点">](images/connections/ColumnSectionTransitionSplice.png) | `SS_CONN_COL_TRANSITION` | GB 50017-2017 |
| 40 | 方矩形管直接相贯焊接节点 | [<img src="images/connections/RhsDirectWeldedJoint.png" width="132" alt="方矩形管直接相贯焊接节点">](images/connections/RhsDirectWeldedJoint.png) | `SS_CONN_RHS_JOINT` | GB 50017-2017 |
| 41 | 焊接空心球网架节点 | [<img src="images/connections/SpaceGridWeldedHollowSphere.png" width="132" alt="焊接空心球网架节点">](images/connections/SpaceGridWeldedHollowSphere.png) | `SS_CONN_WELDED_SPHERE` | JGJ 7-2010 |
| 42 | 螺栓球网架节点 | [<img src="images/connections/SpaceGridBoltedSphere.png" width="132" alt="螺栓球网架节点">](images/connections/SpaceGridBoltedSphere.png) | `SS_CONN_BOLTED_SPHERE` | JGJ 7-2010 |
| 43 | 主次梁切角与高差支托节点 | [<img src="images/connections/BeamToBeamCopeSupport.png" width="132" alt="主次梁切角与高差支托节点">](images/connections/BeamToBeamCopeSupport.png) | `SS_CONN_BEAM_COPE` | GB 50017-2017 |
| 44 | 偏心支撑耗能梁段节点 | [<img src="images/connections/EccentricBraceLinkStiffener.png" width="132" alt="偏心支撑耗能梁段节点">](images/connections/EccentricBraceLinkStiffener.png) | `SS_CONN_ECC_LINK` | GB 50011-2010 |
| 45 | 钢支座节点(平板/弧形/球/盆) | [<img src="images/connections/SteelBearingPlateSupport.png" width="132" alt="钢支座节点(平板/弧形/球/盆)">](images/connections/SteelBearingPlateSupport.png) | `SS_CONN_BEARING` | GB 50017-2017 |
| 46 | 檩托板与墙梁托板节点 | [<img src="images/connections/PurlinGirtBracketPlate.png" width="132" alt="檩托板与墙梁托板节点">](images/connections/PurlinGirtBracketPlate.png) | `SS_CONN_PURLIN_BRACKET` | GB 51022-2015 |
| 47 | 铸钢多肢汇交节点 | [<img src="images/connections/CastSteelMultiLegJoint.png" width="132" alt="铸钢多肢汇交节点">](images/connections/CastSteelMultiLegJoint.png) | `SS_CONN_CAST_HUB` | JGJ 7-2010 |
| 48 | 粘滞阻尼器双耳板销轴连接节点 | [<img src="images/connections/ViscousDamperDoubleEarPlate.png" width="132" alt="粘滞阻尼器双耳板销轴连接节点">](images/connections/ViscousDamperDoubleEarPlate.png) | `SS_CONN_DAMPER_EAR` | JGJ 297-2013 |
| 49 | 圆管空间KK型多平面相贯焊接节点 | [<img src="images/connections/TubularKKJointWelded.png" width="132" alt="圆管空间KK型多平面相贯焊接节点">](images/connections/TubularKKJointWelded.png) | `SS_CONN_TUBE_KK` | GB 50017-2017 |
| 50 | 钢桥正交异性桥面板U肋过横隔板切口节点 | [<img src="images/connections/OrthotropicDeckURibDiaphragmCutout.png" width="132" alt="钢桥正交异性桥面板U肋过横隔板切口节点">](images/connections/OrthotropicDeckURibDiaphragmCutout.png) | `SS_CONN_URIB_CUTOUT` | JTG D64-2015 |
| 51 | X形交叉支撑中心过板节点 | [<img src="images/connections/XBraceCrossingGussetNode.png" width="132" alt="X形交叉支撑中心过板节点">](images/connections/XBraceCrossingGussetNode.png) | `SS_CONN_XBRACE_CROSS` | GB 50017-2017 |

## Related Documents

- [Project Home](../README.en.md)
- [HTML User Manual](./UserManual.html)
- [User Manual (Markdown)](./UserManual.md)
- [Gallery & Scripts](./SCRIPT-CATALOG.en.md)
- [中文模型库清单](./MODEL-CATALOG.md)

## Gallery and Scripts

**245 images** in total: 160 structures, 51 detailing connections, and 34 UI/drawing samples. Full image inventory and 	ools/ script descriptions: **[Gallery & Scripts](./SCRIPT-CATALOG.en.md)**.

```powershell
pwsh tools\Update-DocImages.ps1      # re-render every image
pwsh tools\Update-ModelCatalog.ps1  # regenerate all catalogs
```

