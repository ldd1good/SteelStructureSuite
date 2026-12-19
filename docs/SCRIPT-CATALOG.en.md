# Gallery & Scripts

> Generated from the source registry and image folders by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: 2026-12-19

Every image is captured directly in AutoCAD right after the plugin builds the geometry (SW isometric, Realistic visual style, light background): **245 images** total - 160 structures, 51 detailing connections, and 34 UI/drawing samples.

| Metric | Count |
|---|---:|
| Structure images | 160 |
| Connection images | 51 |
| UI screenshots | 16 |
| Drawing and BOM samples | 18 |
| **Total** | **245** |

## Scripts

| Script | Purpose | Input / Output |
|---|---|---|
| `tools/Update-DocImages.ps1` | Builds the plugin, drives AutoCAD 2021 to re-render all documentation images, then crops whitespace and syncs them for release | source → `docs/images/**` |
| `tools/Update-ModelCatalog.ps1` | Parses the source registry to generate both catalogs and validates image completeness | `ComponentStandardRegistry.cs`, `ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`, `docs/SCRIPT-CATALOG*.md` |
| `tools/Publish.ps1` | Multi-version build, unified bundle assembly, zip and Inno Setup installer | `SteelStructureSuite.sln` → `dist/**` |
| `tools/Check-XamlResources.ps1` | Static check for undefined StaticResource/DynamicResource keys | `Views/**/*.xaml` → console report |
| `SteelStructureSuite/Commands/GalleryCommands.cs` | In-AutoCAD gallery automation commands (`SS_GALLERY_*`) for modeling, light background, capture, and manifests | AutoCAD session → `_gallery/**` |

Regenerate every image and catalog:

```powershell
# 1. Re-render all images (91 real 3D images plus 8 UI and drawing samples)
pwsh tools\Update-DocImages.ps1

# 2. Regenerate both catalogs
pwsh tools\Update-ModelCatalog.ps1

# 3. Structures only, skip connections (optional)
pwsh tools\Update-DocImages.ps1 -SkipConnections
```

## Structure Images (160)

### Steel Members (5)

| # | Structure | Image | File |
|---:|---|---|---|
| 1 | 直线型钢 | [<img src="images/components/LinearSteelMember.png" width="120" alt="直线型钢">](images/components/LinearSteelMember.png) | `docs/images/components/LinearSteelMember.png` |
| 2 | 弧形型钢 | [<img src="images/components/ArcSteelMember.png" width="120" alt="弧形型钢">](images/components/ArcSteelMember.png) | `docs/images/components/ArcSteelMember.png` |
| 3 | 螺旋型钢 | [<img src="images/components/SpiralSteelMember.png" width="120" alt="螺旋型钢">](images/components/SpiralSteelMember.png) | `docs/images/components/SpiralSteelMember.png` |
| 4 | 型钢立柱 | [<img src="images/components/SteelColumn.png" width="120" alt="型钢立柱">](images/components/SteelColumn.png) | `docs/images/components/SteelColumn.png` |
| 5 | 钢板 | [<img src="images/components/SteelPlate.png" width="120" alt="钢板">](images/components/SteelPlate.png) | `docs/images/components/SteelPlate.png` |

### Industrial Frames & Roofs (33)

| # | Structure | Image | File |
|---:|---|---|---|
| 6 | 单跨门架 | [<img src="images/components/PortalFrame.png" width="120" alt="单跨门架">](images/components/PortalFrame.png) | `docs/images/components/PortalFrame.png` |
| 7 | 多跨门架 | [<img src="images/components/MultiSpanPortalFrame.png" width="120" alt="多跨门架">](images/components/MultiSpanPortalFrame.png) | `docs/images/components/MultiSpanPortalFrame.png` |
| 8 | 人字撑架 | [<img src="images/components/BracedFrame.png" width="120" alt="人字撑架">](images/components/BracedFrame.png) | `docs/images/components/BracedFrame.png` |
| 9 | 双层管廊 | [<img src="images/components/DoubleTierFrame.png" width="120" alt="双层管廊">](images/components/DoubleTierFrame.png) | `docs/images/components/DoubleTierFrame.png` |
| 10 | 装置框架 | [<img src="images/components/MultiBaySpaceFrame.png" width="120" alt="装置框架">](images/components/MultiBaySpaceFrame.png) | `docs/images/components/MultiBaySpaceFrame.png` |
| 11 | 屋面桁架 | [<img src="images/components/RoofTruss.png" width="120" alt="屋面桁架">](images/components/RoofTruss.png) | `docs/images/components/RoofTruss.png` |
| 12 | 管廊桁桥 | [<img src="images/components/PipeBridgeTruss.png" width="120" alt="管廊桁桥">](images/components/PipeBridgeTruss.png) | `docs/images/components/PipeBridgeTruss.png` |
| 13 | 山墙抗风柱 | [<img src="images/components/GableEndWindColumnFrame.png" width="120" alt="山墙抗风柱">](images/components/GableEndWindColumnFrame.png) | `docs/images/components/GableEndWindColumnFrame.png` |
| 14 | 钢夹层框架 | [<img src="images/components/MezzanineCompositeFrame.png" width="120" alt="钢夹层框架">](images/components/MezzanineCompositeFrame.png) | `docs/images/components/MezzanineCompositeFrame.png` |
| 15 | 单坡门式刚架 | [<img src="images/components/SingleSlopePortalFrame.png" width="120" alt="单坡门式刚架">](images/components/SingleSlopePortalFrame.png) | `docs/images/components/SingleSlopePortalFrame.png` |
| 16 | 高低跨门式刚架 | [<img src="images/components/HighLowSpanPortalFrame.png" width="120" alt="高低跨门式刚架">](images/components/HighLowSpanPortalFrame.png) | `docs/images/components/HighLowSpanPortalFrame.png` |
| 17 | 带吊车门式刚架 | [<img src="images/components/CranePortalFrame.png" width="120" alt="带吊车门式刚架">](images/components/CranePortalFrame.png) | `docs/images/components/CranePortalFrame.png` |
| 18 | 带天窗门式刚架 | [<img src="images/components/SkylightPortalFrame.png" width="120" alt="带天窗门式刚架">](images/components/SkylightPortalFrame.png) | `docs/images/components/SkylightPortalFrame.png` |
| 19 | 山墙柱 | [<img src="images/components/GableEndColumn.png" width="120" alt="山墙柱">](images/components/GableEndColumn.png) | `docs/images/components/GableEndColumn.png` |
| 20 | 墙梁 | [<img src="images/components/WallGirtBeam.png" width="120" alt="墙梁">](images/components/WallGirtBeam.png) | `docs/images/components/WallGirtBeam.png` |
| 21 | 屋面水平支撑 | [<img src="images/components/RoofHorizontalBracing.png" width="120" alt="屋面水平支撑">](images/components/RoofHorizontalBracing.png) | `docs/images/components/RoofHorizontalBracing.png` |
| 22 | 纵向系杆 | [<img src="images/components/LongitudinalTieStrut.png" width="120" alt="纵向系杆">](images/components/LongitudinalTieStrut.png) | `docs/images/components/LongitudinalTieStrut.png` |
| 23 | 隅撑 | [<img src="images/components/KneeBraceStrut.png" width="120" alt="隅撑">](images/components/KneeBraceStrut.png) | `docs/images/components/KneeBraceStrut.png` |
| 24 | 檩条拉条 | [<img src="images/components/SagRodBracing.png" width="120" alt="檩条拉条">](images/components/SagRodBracing.png) | `docs/images/components/SagRodBracing.png` |
| 25 | 钢天沟 | [<img src="images/components/RoofSteelGutter.png" width="120" alt="钢天沟">](images/components/RoofSteelGutter.png) | `docs/images/components/RoofSteelGutter.png` |
| 26 | 偏心支撑钢框架 | [<img src="images/components/EccentricBracedFrame.png" width="120" alt="偏心支撑钢框架">](images/components/EccentricBracedFrame.png) | `docs/images/components/EccentricBracedFrame.png` |
| 27 | 屈曲约束支撑框架 | [<img src="images/components/BucklingRestrainedBraceFrame.png" width="120" alt="屈曲约束支撑框架">](images/components/BucklingRestrainedBraceFrame.png) | `docs/images/components/BucklingRestrainedBraceFrame.png` |
| 28 | 组合楼板钢梁 | [<img src="images/components/CompositeFloorBeam.png" width="120" alt="组合楼板钢梁">](images/components/CompositeFloorBeam.png) | `docs/images/components/CompositeFloorBeam.png` |
| 29 | 伸臂桁架 | [<img src="images/components/OutriggerTruss.png" width="120" alt="伸臂桁架">](images/components/OutriggerTruss.png) | `docs/images/components/OutriggerTruss.png` |
| 30 | 腰桁架 | [<img src="images/components/BeltTruss.png" width="120" alt="腰桁架">](images/components/BeltTruss.png) | `docs/images/components/BeltTruss.png` |
| 31 | 转换桁架 | [<img src="images/components/TransferTruss.png" width="120" alt="转换桁架">](images/components/TransferTruss.png) | `docs/images/components/TransferTruss.png` |
| 32 | 双角钢钢屋架 | [<img src="images/components/AngleSteelRoofTruss.png" width="120" alt="双角钢钢屋架">](images/components/AngleSteelRoofTruss.png) | `docs/images/components/AngleSteelRoofTruss.png` |
| 33 | 抽柱大跨钢托架 | [<img src="images/components/SteelTransferGirderTruss.png" width="120" alt="抽柱大跨钢托架">](images/components/SteelTransferGirderTruss.png) | `docs/images/components/SteelTransferGirderTruss.png` |
| 34 | 纵向/横向钢天窗架 | [<img src="images/components/RoofSkylightFrame.png" width="120" alt="纵向/横向钢天窗架">](images/components/RoofSkylightFrame.png) | `docs/images/components/RoofSkylightFrame.png` |
| 35 | 冶金格构式阶形柱 | [<img src="images/components/SteppedLatticeColumn.png" width="120" alt="冶金格构式阶形柱">](images/components/SteppedLatticeColumn.png) | `docs/images/components/SteppedLatticeColumn.png` |
| 36 | 桁架式钢吊车梁与制动桁架 | [<img src="images/components/CraneTrussGirderBrake.png" width="120" alt="桁架式钢吊车梁与制动桁架">](images/components/CraneTrussGirderBrake.png) | `docs/images/components/CraneTrussGirderBrake.png` |
| 37 | 钢筋桁架楼承板单元 | [<img src="images/components/RebarTrussDeckUnit.png" width="120" alt="钢筋桁架楼承板单元">](images/components/RebarTrussDeckUnit.png) | `docs/images/components/RebarTrussDeckUnit.png` |
| 38 | 屋脊/顺坡自然通风气楼骨架 | [<img src="images/components/RidgeVentilatorFrame.png" width="120" alt="屋脊/顺坡自然通风气楼骨架">](images/components/RidgeVentilatorFrame.png) | `docs/images/components/RidgeVentilatorFrame.png` |

### Platforms, Stairs & Handrails (12)

| # | Structure | Image | File |
|---:|---|---|---|
| 39 | 悬臂托架 | [<img src="images/components/CantileverBracket.png" width="120" alt="悬臂托架">](images/components/CantileverBracket.png) | `docs/images/components/CantileverBracket.png` |
| 40 | 四柱平台 | [<img src="images/components/SpacePlatform.png" width="120" alt="四柱平台">](images/components/SpacePlatform.png) | `docs/images/components/SpacePlatform.png` |
| 41 | 悬挑走道 | [<img src="images/components/CantileverWalkway.png" width="120" alt="悬挑走道">](images/components/CantileverWalkway.png) | `docs/images/components/CantileverWalkway.png` |
| 42 | 螺旋盘梯 | [<img src="images/components/SpiralStair.png" width="120" alt="螺旋盘梯">](images/components/SpiralStair.png) | `docs/images/components/SpiralStair.png` |
| 43 | 直跑斜梯 | [<img src="images/components/StraightStair.png" width="120" alt="直跑斜梯">](images/components/StraightStair.png) | `docs/images/components/StraightStair.png` |
| 44 | 护笼直梯 | [<img src="images/components/SafetyCagedLadder.png" width="120" alt="护笼直梯">](images/components/SafetyCagedLadder.png) | `docs/images/components/SafetyCagedLadder.png` |
| 45 | 安全栏杆 | [<img src="images/components/HandrailGuardrail.png" width="120" alt="安全栏杆">](images/components/HandrailGuardrail.png) | `docs/images/components/HandrailGuardrail.png` |
| 46 | 跨线过桥梯 | [<img src="images/components/CrossoverStairBridge.png" width="120" alt="跨线过桥梯">](images/components/CrossoverStairBridge.png) | `docs/images/components/CrossoverStairBridge.png` |
| 47 | 高空悬挑平台 | [<img src="images/components/CantileverInspectionPlatform.png" width="120" alt="高空悬挑平台">](images/components/CantileverInspectionPlatform.png) | `docs/images/components/CantileverInspectionPlatform.png` |
| 48 | 无中柱板式钢螺旋梯 | [<img src="images/components/SlabSpiralStair.png" width="120" alt="无中柱板式钢螺旋梯">](images/components/SlabSpiralStair.png) | `docs/images/components/SlabSpiralStair.png` |
| 49 | 平台钢格栅板排板 | [<img src="images/components/GratingPlateLayout.png" width="120" alt="平台钢格栅板排板">](images/components/GratingPlateLayout.png) | `docs/images/components/GratingPlateLayout.png` |
| 50 | 屋面/上吊车钢直梯与斜梯 | [<img src="images/components/RoofAccessLadder.png" width="120" alt="屋面/上吊车钢直梯与斜梯">](images/components/RoofAccessLadder.png) | `docs/images/components/RoofAccessLadder.png` |

### Pipe Supports & Hangers (18)

| # | Structure | Image | File |
|---:|---|---|---|
| 51 | 加劲管托 | [<img src="images/components/PipeShoeSupport.png" width="120" alt="加劲管托">](images/components/PipeShoeSupport.png) | `docs/images/components/PipeShoeSupport.png` |
| 52 | 悬臂管架 | [<img src="images/components/PipeCantileverSupport.png" width="120" alt="悬臂管架">](images/components/PipeCantileverSupport.png) | `docs/images/components/PipeCantileverSupport.png` |
| 53 | 三角管架 | [<img src="images/components/PipeTriangularSupport.png" width="120" alt="三角管架">](images/components/PipeTriangularSupport.png) | `docs/images/components/PipeTriangularSupport.png` |
| 54 | L形/倒L架 | [<img src="images/components/PipeLFrameSupport.png" width="120" alt="L形/倒L架">](images/components/PipeLFrameSupport.png) | `docs/images/components/PipeLFrameSupport.png` |
| 55 | T形/倒T架 | [<img src="images/components/PipeTFrameSupport.png" width="120" alt="T形/倒T架">](images/components/PipeTFrameSupport.png) | `docs/images/components/PipeTFrameSupport.png` |
| 56 | 门形/倒门架 | [<img src="images/components/PipePortalSupport.png" width="120" alt="门形/倒门架">](images/components/PipePortalSupport.png) | `docs/images/components/PipePortalSupport.png` |
| 57 | 单杆吊架 | [<img src="images/components/PipeSingleRodHanger.png" width="120" alt="单杆吊架">](images/components/PipeSingleRodHanger.png) | `docs/images/components/PipeSingleRodHanger.png` |
| 58 | 双杆吊架 | [<img src="images/components/PipeDoubleRodHanger.png" width="120" alt="双杆吊架">](images/components/PipeDoubleRodHanger.png) | `docs/images/components/PipeDoubleRodHanger.png` |
| 59 | 耳轴支腿 | [<img src="images/components/PipeTrunnionSupport.png" width="120" alt="耳轴支腿">](images/components/PipeTrunnionSupport.png) | `docs/images/components/PipeTrunnionSupport.png` |
| 60 | 可调支架 | [<img src="images/components/PipeAdjustableSupport.png" width="120" alt="可调支架">](images/components/PipeAdjustableSupport.png) | `docs/images/components/PipeAdjustableSupport.png` |
| 61 | 可变弹簧 | [<img src="images/components/PipeSpringHanger.png" width="120" alt="可变弹簧">](images/components/PipeSpringHanger.png) | `docs/images/components/PipeSpringHanger.png` |
| 62 | 恒力弹簧 | [<img src="images/components/PipeConstantSpringHanger.png" width="120" alt="恒力弹簧">](images/components/PipeConstantSpringHanger.png) | `docs/images/components/PipeConstantSpringHanger.png` |
| 63 | 导向限位 | [<img src="images/components/PipeGuideStopSupport.png" width="120" alt="导向限位">](images/components/PipeGuideStopSupport.png) | `docs/images/components/PipeGuideStopSupport.png` |
| 64 | 固定管架 | [<img src="images/components/PipeAnchorFixedSupport.png" width="120" alt="固定管架">](images/components/PipeAnchorFixedSupport.png) | `docs/images/components/PipeAnchorFixedSupport.png` |
| 65 | PTFE滑托 | [<img src="images/components/PipeSlidingPtfeShoe.png" width="120" alt="PTFE滑托">](images/components/PipeSlidingPtfeShoe.png) | `docs/images/components/PipeSlidingPtfeShoe.png` |
| 66 | 保冷管托 | [<img src="images/components/PipeCryogenicInsulatedSupport.png" width="120" alt="保冷管托">](images/components/PipeCryogenicInsulatedSupport.png) | `docs/images/components/PipeCryogenicInsulatedSupport.png` |
| 67 | 立管管夹 | [<img src="images/components/PipeRiserClampSupport.png" width="120" alt="立管管夹">](images/components/PipeRiserClampSupport.png) | `docs/images/components/PipeRiserClampSupport.png` |
| 68 | 刚性拉撑 | [<img src="images/components/PipeSwayBraceSnubber.png" width="120" alt="刚性拉撑">](images/components/PipeSwayBraceSnubber.png) | `docs/images/components/PipeSwayBraceSnubber.png` |

### Chemical & Storage Equipment (13)

| # | Structure | Image | File |
|---:|---|---|---|
| 69 | 容器鞍座 | [<img src="images/components/VesselSupport.png" width="120" alt="容器鞍座">](images/components/VesselSupport.png) | `docs/images/components/VesselSupport.png` |
| 70 | 塔器平台 | [<img src="images/components/TowerCircularPlatform.png" width="120" alt="塔器平台">](images/components/TowerCircularPlatform.png) | `docs/images/components/TowerCircularPlatform.png` |
| 71 | 塔器裙座 | [<img src="images/components/VerticalVesselSkirt.png" width="120" alt="塔器裙座">](images/components/VerticalVesselSkirt.png) | `docs/images/components/VerticalVesselSkirt.png` |
| 72 | 罐顶栏杆 | [<img src="images/components/TankRoofHandrail.png" width="120" alt="罐顶栏杆">](images/components/TankRoofHandrail.png) | `docs/images/components/TankRoofHandrail.png` |
| 73 | 换热器抽芯架 | [<img src="images/components/HeatExchangerRackFrame.png" width="120" alt="换热器抽芯架">](images/components/HeatExchangerRackFrame.png) | `docs/images/components/HeatExchangerRackFrame.png` |
| 74 | 火炬支撑塔架 | [<img src="images/components/FlareStackGuyedTower.png" width="120" alt="火炬支撑塔架">](images/components/FlareStackGuyedTower.png) | `docs/images/components/FlareStackGuyedTower.png` |
| 75 | 多层综合管廊 | [<img src="images/components/MultiTierPipeRack.png" width="120" alt="多层综合管廊">](images/components/MultiTierPipeRack.png) | `docs/images/components/MultiTierPipeRack.png` |
| 76 | 工业炉体框架 | [<img src="images/components/FurnaceSteelFrame.png" width="120" alt="工业炉体框架">](images/components/FurnaceSteelFrame.png) | `docs/images/components/FurnaceSteelFrame.png` |
| 77 | 钢制立式储罐 | [<img src="images/components/StorageTankShell.png" width="120" alt="钢制立式储罐">](images/components/StorageTankShell.png) | `docs/images/components/StorageTankShell.png` |
| 78 | 卧式管道鞍座 | [<img src="images/components/PipeSaddleSupport.png" width="120" alt="卧式管道鞍座">](images/components/PipeSaddleSupport.png) | `docs/images/components/PipeSaddleSupport.png` |
| 79 | 空分冷箱框架 | [<img src="images/components/ColdBoxSteelFrame.png" width="120" alt="空分冷箱框架">](images/components/ColdBoxSteelFrame.png) | `docs/images/components/ColdBoxSteelFrame.png` |
| 80 | 球形储罐支柱与拉杆体系 | [<img src="images/components/SphericalTankLegSupport.png" width="120" alt="球形储罐支柱与拉杆体系">](images/components/SphericalTankLegSupport.png) | `docs/images/components/SphericalTankLegSupport.png` |
| 81 | 汽车/火车鹤管装卸栈台 | [<img src="images/components/LoadingRackPlatform.png" width="120" alt="汽车/火车鹤管装卸栈台">](images/components/LoadingRackPlatform.png) | `docs/images/components/LoadingRackPlatform.png` |

### Power, Metallurgy & New Energy (35)

| # | Structure | Image | File |
|---:|---|---|---|
| 82 | 变电构架 | [<img src="images/components/SubstationGantryFrame.png" width="120" alt="变电构架">](images/components/SubstationGantryFrame.png) | `docs/images/components/SubstationGantryFrame.png` |
| 83 | 电缆支架 | [<img src="images/components/CableTrenchSupport.png" width="120" alt="电缆支架">](images/components/CableTrenchSupport.png) | `docs/images/components/CableTrenchSupport.png` |
| 84 | 重型吊车梁 | [<img src="images/components/CraneRunwayGirder.png" width="120" alt="重型吊车梁">](images/components/CraneRunwayGirder.png) | `docs/images/components/CraneRunwayGirder.png` |
| 85 | 柱间支撑 | [<img src="images/components/CrossBracingFrame.png" width="120" alt="柱间支撑">](images/components/CrossBracingFrame.png) | `docs/images/components/CrossBracingFrame.png` |
| 86 | 独立避雷针 | [<img src="images/components/SubstationLightningMast.png" width="120" alt="独立避雷针">](images/components/SubstationLightningMast.png) | `docs/images/components/SubstationLightningMast.png` |
| 87 | 一次设备支架 | [<img src="images/components/SubstationEquipmentSupport.png" width="120" alt="一次设备支架">](images/components/SubstationEquipmentSupport.png) | `docs/images/components/SubstationEquipmentSupport.png` |
| 88 | 管母线支撑架 | [<img src="images/components/SubstationBusbarBridge.png" width="120" alt="管母线支撑架">](images/components/SubstationBusbarBridge.png) | `docs/images/components/SubstationBusbarBridge.png` |
| 89 | 主变防火墙骨架 | [<img src="images/components/SubstationTransformerFirewallFrame.png" width="120" alt="主变防火墙骨架">](images/components/SubstationTransformerFirewallFrame.png) | `docs/images/components/SubstationTransformerFirewallFrame.png` |
| 90 | GIS检修钢平台 | [<img src="images/components/SubstationGISPlatform.png" width="120" alt="GIS检修钢平台">](images/components/SubstationGISPlatform.png) | `docs/images/components/SubstationGISPlatform.png` |
| 91 | 主变门型构架 | [<img src="images/components/SubstationTransformerGantry.png" width="120" alt="主变门型构架">](images/components/SubstationTransformerGantry.png) | `docs/images/components/SubstationTransformerGantry.png` |
| 92 | 电容器钢构架 | [<img src="images/components/SubstationCapacitorRack.png" width="120" alt="电容器钢构架">](images/components/SubstationCapacitorRack.png) | `docs/images/components/SubstationCapacitorRack.png` |
| 93 | 架空电缆桥架柱 | [<img src="images/components/SubstationCableBridge.png" width="120" alt="架空电缆桥架柱">](images/components/SubstationCableBridge.png) | `docs/images/components/SubstationCableBridge.png` |
| 94 | 变电人字柱构架 | [<img src="images/components/AFrameSubstationGantry.png" width="120" alt="变电人字柱构架">](images/components/AFrameSubstationGantry.png) | `docs/images/components/AFrameSubstationGantry.png` |
| 95 | 固定式光伏支架 | [<img src="images/components/FixedPvMountingRack.png" width="120" alt="固定式光伏支架">](images/components/FixedPvMountingRack.png) | `docs/images/components/FixedPvMountingRack.png` |
| 96 | 可调/跟踪光伏支架 | [<img src="images/components/TrackingPvMountingRack.png" width="120" alt="可调/跟踪光伏支架">](images/components/TrackingPvMountingRack.png) | `docs/images/components/TrackingPvMountingRack.png` |
| 97 | 风机钢塔筒 | [<img src="images/components/WindTurbineTower.png" width="120" alt="风机钢塔筒">](images/components/WindTurbineTower.png) | `docs/images/components/WindTurbineTower.png` |
| 98 | 储能舱/箱变基础平台 | [<img src="images/components/EnergyStoragePlatform.png" width="120" alt="储能舱/箱变基础平台">](images/components/EnergyStoragePlatform.png) | `docs/images/components/EnergyStoragePlatform.png` |
| 99 | 架空输电线路铁塔 | [<img src="images/components/TransmissionLineTower.png" width="120" alt="架空输电线路铁塔">](images/components/TransmissionLineTower.png) | `docs/images/components/TransmissionLineTower.png` |
| 100 | 散料输送转运站钢结构框架 | [<img src="images/components/BulkTransferStationFrame.png" width="120" alt="散料输送转运站钢结构框架">](images/components/BulkTransferStationFrame.png) | `docs/images/components/BulkTransferStationFrame.png` |
| 101 | 火电大型锅炉钢架 | [<img src="images/components/BoilerSteelFrame.png" width="120" alt="火电大型锅炉钢架">](images/components/BoilerSteelFrame.png) | `docs/images/components/BoilerSteelFrame.png` |
| 102 | 海上风电导管架基础与过渡段 | [<img src="images/components/OffshoreJacketFoundation.png" width="120" alt="海上风电导管架基础与过渡段">](images/components/OffshoreJacketFoundation.png) | `docs/images/components/OffshoreJacketFoundation.png` |
| 103 | 500kV双回路直线钢管塔 | [<img src="images/components/TubularTransmissionTower500kV.png" width="120" alt="500kV双回路直线钢管塔">](images/components/TubularTransmissionTower500kV.png) | `docs/images/components/TubularTransmissionTower500kV.png` |
| 104 | 500kV变电站多跨联合构架 | [<img src="images/components/SubstationGantry500kV.png" width="120" alt="500kV变电站多跨联合构架">](images/components/SubstationGantry500kV.png) | `docs/images/components/SubstationGantry500kV.png` |
| 105 | 500kV构架三肢钢管端柱(GZ-1) | [<img src="images/components/GantryEndColumn500kV.png" width="120" alt="500kV构架三肢钢管端柱(GZ-1)">](images/components/GantryEndColumn500kV.png) | `docs/images/components/GantryEndColumn500kV.png` |
| 106 | 500kV构架双肢人字中柱(GZ-2) | [<img src="images/components/GantryMidColumn500kV.png" width="120" alt="500kV构架双肢人字中柱(GZ-2)">](images/components/GantryMidColumn500kV.png) | `docs/images/components/GantryMidColumn500kV.png` |
| 107 | 500kV三角形格构挂线横梁(GL-1) | [<img src="images/components/GantryLatticeBeam500kV.png" width="120" alt="500kV三角形格构挂线横梁(GL-1)">](images/components/GantryLatticeBeam500kV.png) | `docs/images/components/GantryLatticeBeam500kV.png` |
| 108 | 构架梁上格栅检修走道(GDB) | [<img src="images/components/GantryBeamWalkway500kV.png" width="120" alt="构架梁上格栅检修走道(GDB)">](images/components/GantryBeamWalkway500kV.png) | `docs/images/components/GantryBeamWalkway500kV.png` |
| 109 | 500kV构架柱顶避雷线柱(DZ-1) | [<img src="images/components/GantryGroundWirePost500kV.png" width="120" alt="500kV构架柱顶避雷线柱(DZ-1)">](images/components/GantryGroundWirePost500kV.png) | `docs/images/components/GantryGroundWirePost500kV.png` |
| 110 | 500kV多段变径法兰避雷针(BLZ-1) | [<img src="images/components/TaperedLightningRod500kV.png" width="120" alt="500kV多段变径法兰避雷针(BLZ-1)">](images/components/TaperedLightningRod500kV.png) | `docs/images/components/TaperedLightningRod500kV.png` |
| 111 | 500kV构架爬梯与防坠落装置(GT) | [<img src="images/components/GantryAccessLadder500kV.png" width="120" alt="500kV构架爬梯与防坠落装置(GT)">](images/components/GantryAccessLadder500kV.png) | `docs/images/components/GantryAccessLadder500kV.png` |
| 112 | 直接空冷岛ACC A型钢平台 | [<img src="images/components/DirectAirCoolingPlatform.png" width="120" alt="直接空冷岛ACC A型钢平台">](images/components/DirectAirCoolingPlatform.png) | `docs/images/components/DirectAirCoolingPlatform.png` |
| 113 | 火电厂原煤斗(上方下圆钢煤斗) | [<img src="images/components/CoalBunkerSteelHopper.png" width="120" alt="火电厂原煤斗(上方下圆钢煤斗)">](images/components/CoalBunkerSteelHopper.png) | `docs/images/components/CoalBunkerSteelHopper.png` |
| 114 | 高炉炉体框架与热风炉平台 | [<img src="images/components/BlastFurnaceSteelFrame.png" width="120" alt="高炉炉体框架与热风炉平台">](images/components/BlastFurnaceSteelFrame.png) | `docs/images/components/BlastFurnaceSteelFrame.png` |
| 115 | 除尘器/脱硫脱硝反应器钢架 | [<img src="images/components/EspScrReactorSteelFrame.png" width="120" alt="除尘器/脱硫脱硝反应器钢架">](images/components/EspScrReactorSteelFrame.png) | `docs/images/components/EspScrReactorSteelFrame.png` |
| 116 | 柔性索光伏支架 | [<img src="images/components/FlexibleCablePvSupport.png" width="120" alt="柔性索光伏支架">](images/components/FlexibleCablePvSupport.png) | `docs/images/components/FlexibleCablePvSupport.png` |

### Space & Special Structures (20)

| # | Structure | Image | File |
|---:|---|---|---|
| 117 | 空间网架 | [<img src="images/components/SpaceGridTruss.png" width="120" alt="空间网架">](images/components/SpaceGridTruss.png) | `docs/images/components/SpaceGridTruss.png` |
| 118 | 箱形主梁 | [<img src="images/components/BoxGirderBeam.png" width="120" alt="箱形主梁">](images/components/BoxGirderBeam.png) | `docs/images/components/BoxGirderBeam.png` |
| 119 | 格构式柱 | [<img src="images/components/LatticeLacedColumn.png" width="120" alt="格构式柱">](images/components/LatticeLacedColumn.png) | `docs/images/components/LatticeLacedColumn.png` |
| 120 | 檩条拉条 | [<img src="images/components/PurlinGirtSystem.png" width="120" alt="檩条拉条">](images/components/PurlinGirtSystem.png) | `docs/images/components/PurlinGirtSystem.png` |
| 121 | 单轨吊梁 | [<img src="images/components/MonorailHoistBeam.png" width="120" alt="单轨吊梁">](images/components/MonorailHoistBeam.png) | `docs/images/components/MonorailHoistBeam.png` |
| 122 | 工业烟囱 | [<img src="images/components/SteelChimneyStack.png" width="120" alt="工业烟囱">](images/components/SteelChimneyStack.png) | `docs/images/components/SteelChimneyStack.png` |
| 123 | 撬装底座 | [<img src="images/components/EquipmentSkidBase.png" width="120" alt="撬装底座">](images/components/EquipmentSkidBase.png) | `docs/images/components/EquipmentSkidBase.png` |
| 124 | 钢制筒仓 | [<img src="images/components/SteelSiloHopper.png" width="120" alt="钢制筒仓">](images/components/SteelSiloHopper.png) | `docs/images/components/SteelSiloHopper.png` |
| 125 | 皮带机通廊桁架 | [<img src="images/components/ConveyorGalleryTruss.png" width="120" alt="皮带机通廊桁架">](images/components/ConveyorGalleryTruss.png) | `docs/images/components/ConveyorGalleryTruss.png` |
| 126 | 柱面网壳屋盖 | [<img src="images/components/SpaceBarrelVaultTruss.png" width="120" alt="柱面网壳屋盖">](images/components/SpaceBarrelVaultTruss.png) | `docs/images/components/SpaceBarrelVaultTruss.png` |
| 127 | 斜放四角锥网架 | [<img src="images/components/DiagonalSquarePyramidGrid.png" width="120" alt="斜放四角锥网架">](images/components/DiagonalSquarePyramidGrid.png) | `docs/images/components/DiagonalSquarePyramidGrid.png` |
| 128 | 三角锥网架 | [<img src="images/components/TriangularPyramidGrid.png" width="120" alt="三角锥网架">](images/components/TriangularPyramidGrid.png) | `docs/images/components/TriangularPyramidGrid.png` |
| 129 | 蜂窝形网架 | [<img src="images/components/HoneycombSpaceGrid.png" width="120" alt="蜂窝形网架">](images/components/HoneycombSpaceGrid.png) | `docs/images/components/HoneycombSpaceGrid.png` |
| 130 | 球面网壳 | [<img src="images/components/SphericalDomeShell.png" width="120" alt="球面网壳">](images/components/SphericalDomeShell.png) | `docs/images/components/SphericalDomeShell.png` |
| 131 | 张弦梁 | [<img src="images/components/BeamStringStructure.png" width="120" alt="张弦梁">](images/components/BeamStringStructure.png) | `docs/images/components/BeamStringStructure.png` |
| 132 | 三角形管桁架 | [<img src="images/components/TriangularPipeTruss.png" width="120" alt="三角形管桁架">](images/components/TriangularPipeTruss.png) | `docs/images/components/TriangularPipeTruss.png` |
| 133 | 梯形管桁架 | [<img src="images/components/TrapezoidalPipeTruss.png" width="120" alt="梯形管桁架">](images/components/TrapezoidalPipeTruss.png) | `docs/images/components/TrapezoidalPipeTruss.png` |
| 134 | 市政人行天桥 | [<img src="images/components/PedestrianOverpassBridge.png" width="120" alt="市政人行天桥">](images/components/PedestrianOverpassBridge.png) | `docs/images/components/PedestrianOverpassBridge.png` |
| 135 | 幕墙钢龙骨 | [<img src="images/components/CurtainWallMullionFrame.png" width="120" alt="幕墙钢龙骨">](images/components/CurtainWallMullionFrame.png) | `docs/images/components/CurtainWallMullionFrame.png` |
| 136 | 广告牌/信号灯杆 | [<img src="images/components/BillboardTrafficPole.png" width="120" alt="广告牌/信号灯杆">](images/components/BillboardTrafficPole.png) | `docs/images/components/BillboardTrafficPole.png` |

### Steel Bridges (10)

| # | Structure | Image | File |
|---:|---|---|---|
| 137 | 单箱双室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridge.png" width="120" alt="单箱双室钢箱梁桥">](images/components/SteelBoxGirderBridge.png) | `docs/images/components/SteelBoxGirderBridge.png` |
| 138 | 系杆拱桥（钢管拱） | [<img src="images/components/SteelTiedArchBridge.png" width="120" alt="系杆拱桥（钢管拱）">](images/components/SteelTiedArchBridge.png) | `docs/images/components/SteelTiedArchBridge.png` |
| 139 | 钢桁梁桥 | [<img src="images/components/SteelTrussGirderBridge.png" width="120" alt="钢桁梁桥">](images/components/SteelTrussGirderBridge.png) | `docs/images/components/SteelTrussGirderBridge.png` |
| 140 | 单箱单室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeSingleCell.png" width="120" alt="单箱单室钢箱梁桥">](images/components/SteelBoxGirderBridgeSingleCell.png) | `docs/images/components/SteelBoxGirderBridgeSingleCell.png` |
| 141 | 单箱多室钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeMultiCell.png" width="120" alt="单箱多室钢箱梁桥">](images/components/SteelBoxGirderBridgeMultiCell.png) | `docs/images/components/SteelBoxGirderBridgeMultiCell.png` |
| 142 | 扁平流线型钢箱梁桥 | [<img src="images/components/SteelBoxGirderBridgeStreamlined.png" width="120" alt="扁平流线型钢箱梁桥">](images/components/SteelBoxGirderBridgeStreamlined.png) | `docs/images/components/SteelBoxGirderBridgeStreamlined.png` |
| 143 | 钢混叠合梁桥 | [<img src="images/components/SteelConcreteCompositeGirderBridge.png" width="120" alt="钢混叠合梁桥">](images/components/SteelConcreteCompositeGirderBridge.png) | `docs/images/components/SteelConcreteCompositeGirderBridge.png` |
| 144 | 独柱/门式钢桥墩与钢盖梁 | [<img src="images/components/SteelBridgePierCapBeam.png" width="120" alt="独柱/门式钢桥墩与钢盖梁">](images/components/SteelBridgePierCapBeam.png) | `docs/images/components/SteelBridgePierCapBeam.png` |
| 145 | 斜拉桥钢索塔与钢锚箱 | [<img src="images/components/CableStayedBridgePylonAnchor.png" width="120" alt="斜拉桥钢索塔与钢锚箱">](images/components/CableStayedBridgePylonAnchor.png) | `docs/images/components/CableStayedBridgePylonAnchor.png` |
| 146 | 高速跨线门架(ETC/情报板) | [<img src="images/components/HighwaySignGantry.png" width="120" alt="高速跨线门架(ETC/情报板)">](images/components/HighwaySignGantry.png) | `docs/images/components/HighwaySignGantry.png` |

### Zone Assemblies (10)

| # | Structure | Image | File |
|---:|---|---|---|
| 147 | 钢平台成套 | [<img src="images/components/PlatformAssembly.png" width="120" alt="钢平台成套">](images/components/PlatformAssembly.png) | `docs/images/components/PlatformAssembly.png` |
| 148 | 厂房柱列成套 | [<img src="images/components/ColumnRowAssembly.png" width="120" alt="厂房柱列成套">](images/components/ColumnRowAssembly.png) | `docs/images/components/ColumnRowAssembly.png` |
| 149 | 管廊成套 | [<img src="images/components/PipeRackAssembly.png" width="120" alt="管廊成套">](images/components/PipeRackAssembly.png) | `docs/images/components/PipeRackAssembly.png` |
| 150 | 楼梯成套 | [<img src="images/components/StairAssembly.png" width="120" alt="楼梯成套">](images/components/StairAssembly.png) | `docs/images/components/StairAssembly.png` |
| 151 | 轻钢厂房成套 | [<img src="images/components/PortalHallAssembly.png" width="120" alt="轻钢厂房成套">](images/components/PortalHallAssembly.png) | `docs/images/components/PortalHallAssembly.png` |
| 152 | 连廊通廊成套 | [<img src="images/components/WalkwayBridgeAssembly.png" width="120" alt="连廊通廊成套">](images/components/WalkwayBridgeAssembly.png) | `docs/images/components/WalkwayBridgeAssembly.png` |
| 153 | 设备框架成套 | [<img src="images/components/EquipmentFrameAssembly.png" width="120" alt="设备框架成套">](images/components/EquipmentFrameAssembly.png) | `docs/images/components/EquipmentFrameAssembly.png` |
| 154 | 钢雨棚成套 | [<img src="images/components/CanopyAssembly.png" width="120" alt="钢雨棚成套">](images/components/CanopyAssembly.png) | `docs/images/components/CanopyAssembly.png` |
| 155 | 变电配电区成套 | [<img src="images/components/SubstationSwitchyardAssembly.png" width="120" alt="变电配电区成套">](images/components/SubstationSwitchyardAssembly.png) | `docs/images/components/SubstationSwitchyardAssembly.png` |
| 156 | 管廊走道梯道成套 | [<img src="images/components/IndustrialCorridorAssembly.png" width="120" alt="管廊走道梯道成套">](images/components/IndustrialCorridorAssembly.png) | `docs/images/components/IndustrialCorridorAssembly.png` |

## Detailing Connection Images (51)

| # | Connection | Image | File |
|---:|---|---|---|
| 1 | 端板刚接 | [<img src="images/connections/BeamColumnEndPlateMoment.png" width="120" alt="端板刚接">](images/connections/BeamColumnEndPlateMoment.png) | `docs/images/connections/BeamColumnEndPlateMoment.png` |
| 2 | 栓焊刚接 | [<img src="images/connections/BeamColumnWeldedBoltedMoment.png" width="120" alt="栓焊刚接">](images/connections/BeamColumnWeldedBoltedMoment.png) | `docs/images/connections/BeamColumnWeldedBoltedMoment.png` |
| 3 | 钢梁拼接 | [<img src="images/connections/BeamSpliceBolted.png" width="120" alt="钢梁拼接">](images/connections/BeamSpliceBolted.png) | `docs/images/connections/BeamSpliceBolted.png` |
| 4 | 钢柱拼接 | [<img src="images/connections/ColumnSpliceBolted.png" width="120" alt="钢柱拼接">](images/connections/ColumnSpliceBolted.png) | `docs/images/connections/ColumnSpliceBolted.png` |
| 5 | 门架屋脊端板 | [<img src="images/connections/PortalFrameRidgeEndPlate.png" width="120" alt="门架屋脊端板">](images/connections/PortalFrameRidgeEndPlate.png) | `docs/images/connections/PortalFrameRidgeEndPlate.png` |
| 6 | 钢柱牛腿托座 | [<img src="images/connections/CantileverCorbelBracket.png" width="120" alt="钢柱牛腿托座">](images/connections/CantileverCorbelBracket.png) | `docs/images/connections/CantileverCorbelBracket.png` |
| 7 | 主次梁剪力板 | [<img src="images/connections/BeamToBeamShearPlate.png" width="120" alt="主次梁剪力板">](images/connections/BeamToBeamShearPlate.png) | `docs/images/connections/BeamToBeamShearPlate.png` |
| 8 | 双角钢铰接 | [<img src="images/connections/BeamColumnDoubleAngleShear.png" width="120" alt="双角钢铰接">](images/connections/BeamColumnDoubleAngleShear.png) | `docs/images/connections/BeamColumnDoubleAngleShear.png` |
| 9 | 支撑节点板 | [<img src="images/connections/BraceGussetPlate.png" width="120" alt="支撑节点板">](images/connections/BraceGussetPlate.png) | `docs/images/connections/BraceGussetPlate.png` |
| 10 | 管相贯K/T/Y节点 | [<img src="images/connections/TubularKTJointWelded.png" width="120" alt="管相贯K/T/Y节点">](images/connections/TubularKTJointWelded.png) | `docs/images/connections/TubularKTJointWelded.png` |
| 11 | 外露式柱脚节点 | [<img src="images/connections/ColumnBasePlate.png" width="120" alt="外露式柱脚节点">](images/connections/ColumnBasePlate.png) | `docs/images/connections/ColumnBasePlate.png` |
| 12 | 埋入/插入式柱脚节点 | [<img src="images/connections/ColumnBaseEmbedded.png" width="120" alt="埋入/插入式柱脚节点">](images/connections/ColumnBaseEmbedded.png) | `docs/images/connections/ColumnBaseEmbedded.png` |
| 13 | 平齐端板刚接 | [<img src="images/connections/BeamColumnFlushEndPlate.png" width="120" alt="平齐端板刚接">](images/connections/BeamColumnFlushEndPlate.png) | `docs/images/connections/BeamColumnFlushEndPlate.png` |
| 14 | 翼缘盖板刚接 | [<img src="images/connections/BeamColumnFlangePlateMoment.png" width="120" alt="翼缘盖板刚接">](images/connections/BeamColumnFlangePlateMoment.png) | `docs/images/connections/BeamColumnFlangePlateMoment.png` |
| 15 | 狗骨式削弱节点 | [<img src="images/connections/BeamColumnRbsDogbone.png" width="120" alt="狗骨式削弱节点">](images/connections/BeamColumnRbsDogbone.png) | `docs/images/connections/BeamColumnRbsDogbone.png` |
| 16 | 铰接平板柱脚节点 | [<img src="images/connections/ColumnBasePinned.png" width="120" alt="铰接平板柱脚节点">](images/connections/ColumnBasePinned.png) | `docs/images/connections/ColumnBasePinned.png` |
| 17 | 外包式钢柱脚节点 | [<img src="images/connections/ColumnBaseEncased.png" width="120" alt="外包式钢柱脚节点">](images/connections/ColumnBaseEncased.png) | `docs/images/connections/ColumnBaseEncased.png` |
| 18 | 杯口式钢柱脚节点 | [<img src="images/connections/ColumnBaseSocket.png" width="120" alt="杯口式钢柱脚节点">](images/connections/ColumnBaseSocket.png) | `docs/images/connections/ColumnBaseSocket.png` |
| 19 | 抗剪键柱脚节点 | [<img src="images/connections/ColumnBaseShearKey.png" width="120" alt="抗剪键柱脚节点">](images/connections/ColumnBaseShearKey.png) | `docs/images/connections/ColumnBaseShearKey.png` |
| 20 | 钢梁端板拼接 | [<img src="images/connections/BeamSpliceEndPlate.png" width="120" alt="钢梁端板拼接">](images/connections/BeamSpliceEndPlate.png) | `docs/images/connections/BeamSpliceEndPlate.png` |
| 21 | 悬挑梁刚接 | [<img src="images/connections/BeamCantileverSplice.png" width="120" alt="悬挑梁刚接">](images/connections/BeamCantileverSplice.png) | `docs/images/connections/BeamCantileverSplice.png` |
| 22 | 支撑销轴连接 | [<img src="images/connections/BracePinConnection.png" width="120" alt="支撑销轴连接">](images/connections/BracePinConnection.png) | `docs/images/connections/BracePinConnection.png` |
| 23 | BRB支撑节点 | [<img src="images/connections/BraceBrbConnection.png" width="120" alt="BRB支撑节点">](images/connections/BraceBrbConnection.png) | `docs/images/connections/BraceBrbConnection.png` |
| 24 | 檩条搭接节点 | [<img src="images/connections/PurlinCzLapConnection.png" width="120" alt="檩条搭接节点">](images/connections/PurlinCzLapConnection.png) | `docs/images/connections/PurlinCzLapConnection.png` |
| 25 | 隅撑连接节点 | [<img src="images/connections/PurlinKneeBraceConnection.png" width="120" alt="隅撑连接节点">](images/connections/PurlinKneeBraceConnection.png) | `docs/images/connections/PurlinKneeBraceConnection.png` |
| 26 | 吊车制动板节点 | [<img src="images/connections/CraneBrakePlateConnection.png" width="120" alt="吊车制动板节点">](images/connections/CraneBrakePlateConnection.png) | `docs/images/connections/CraneBrakePlateConnection.png` |
| 27 | 轨道压板车挡 | [<img src="images/connections/CraneRailClampStop.png" width="120" alt="轨道压板车挡">](images/connections/CraneRailClampStop.png) | `docs/images/connections/CraneRailClampStop.png` |
| 28 | 管桁架Y/X相贯 | [<img src="images/connections/TubularYXJointWelded.png" width="120" alt="管桁架Y/X相贯">](images/connections/TubularYXJointWelded.png) | `docs/images/connections/TubularYXJointWelded.png` |
| 29 | 网架球节点 | [<img src="images/connections/SpaceGridSphereNode.png" width="120" alt="网架球节点">](images/connections/SpaceGridSphereNode.png) | `docs/images/connections/SpaceGridSphereNode.png` |
| 30 | 圆管法兰螺栓 | [<img src="images/connections/PipeFlangeBolted.png" width="120" alt="圆管法兰螺栓">](images/connections/PipeFlangeBolted.png) | `docs/images/connections/PipeFlangeBolted.png` |
| 31 | 腹板加劲肋深化 | [<img src="images/connections/WebStiffenerRibDetail.png" width="120" alt="腹板加劲肋深化">](images/connections/WebStiffenerRibDetail.png) | `docs/images/connections/WebStiffenerRibDetail.png` |
| 32 | 预埋件锚栓节点 | [<img src="images/connections/EmbeddedAnchorPlate.png" width="120" alt="预埋件锚栓节点">](images/connections/EmbeddedAnchorPlate.png) | `docs/images/connections/EmbeddedAnchorPlate.png` |
| 33 | 箱形柱隔板贯通刚接节点 | [<img src="images/connections/BoxColumnThroughDiaphragm.png" width="120" alt="箱形柱隔板贯通刚接节点">](images/connections/BoxColumnThroughDiaphragm.png) | `docs/images/connections/BoxColumnThroughDiaphragm.png` |
| 34 | 箱形柱内隔板(电渣焊)节点 | [<img src="images/connections/BoxColumnInternalDiaphragmESW.png" width="120" alt="箱形柱内隔板(电渣焊)节点">](images/connections/BoxColumnInternalDiaphragmESW.png) | `docs/images/connections/BoxColumnInternalDiaphragmESW.png` |
| 35 | H形柱弱轴梁柱刚接节点 | [<img src="images/connections/BeamColumnWeakAxisMoment.png" width="120" alt="H形柱弱轴梁柱刚接节点">](images/connections/BeamColumnWeakAxisMoment.png) | `docs/images/connections/BeamColumnWeakAxisMoment.png` |
| 36 | 梁端加腋加强型刚接节点 | [<img src="images/connections/BeamColumnHaunchedMoment.png" width="120" alt="梁端加腋加强型刚接节点">](images/connections/BeamColumnHaunchedMoment.png) | `docs/images/connections/BeamColumnHaunchedMoment.png` |
| 37 | 梁腹板开洞补强节点 | [<img src="images/connections/BeamWebOpeningReinforced.png" width="120" alt="梁腹板开洞补强节点">](images/connections/BeamWebOpeningReinforced.png) | `docs/images/connections/BeamWebOpeningReinforced.png` |
| 38 | 钢管混凝土柱环板/牛腿节点 | [<img src="images/connections/CfstColumnRingPlate.png" width="120" alt="钢管混凝土柱环板/牛腿节点">](images/connections/CfstColumnRingPlate.png) | `docs/images/connections/CfstColumnRingPlate.png` |
| 39 | 柱截面转换拼接节点 | [<img src="images/connections/ColumnSectionTransitionSplice.png" width="120" alt="柱截面转换拼接节点">](images/connections/ColumnSectionTransitionSplice.png) | `docs/images/connections/ColumnSectionTransitionSplice.png` |
| 40 | 方矩形管直接相贯焊接节点 | [<img src="images/connections/RhsDirectWeldedJoint.png" width="120" alt="方矩形管直接相贯焊接节点">](images/connections/RhsDirectWeldedJoint.png) | `docs/images/connections/RhsDirectWeldedJoint.png` |
| 41 | 焊接空心球网架节点 | [<img src="images/connections/SpaceGridWeldedHollowSphere.png" width="120" alt="焊接空心球网架节点">](images/connections/SpaceGridWeldedHollowSphere.png) | `docs/images/connections/SpaceGridWeldedHollowSphere.png` |
| 42 | 螺栓球网架节点 | [<img src="images/connections/SpaceGridBoltedSphere.png" width="120" alt="螺栓球网架节点">](images/connections/SpaceGridBoltedSphere.png) | `docs/images/connections/SpaceGridBoltedSphere.png` |
| 43 | 主次梁切角与高差支托节点 | [<img src="images/connections/BeamToBeamCopeSupport.png" width="120" alt="主次梁切角与高差支托节点">](images/connections/BeamToBeamCopeSupport.png) | `docs/images/connections/BeamToBeamCopeSupport.png` |
| 44 | 偏心支撑耗能梁段节点 | [<img src="images/connections/EccentricBraceLinkStiffener.png" width="120" alt="偏心支撑耗能梁段节点">](images/connections/EccentricBraceLinkStiffener.png) | `docs/images/connections/EccentricBraceLinkStiffener.png` |
| 45 | 钢支座节点(平板/弧形/球/盆) | [<img src="images/connections/SteelBearingPlateSupport.png" width="120" alt="钢支座节点(平板/弧形/球/盆)">](images/connections/SteelBearingPlateSupport.png) | `docs/images/connections/SteelBearingPlateSupport.png` |
| 46 | 檩托板与墙梁托板节点 | [<img src="images/connections/PurlinGirtBracketPlate.png" width="120" alt="檩托板与墙梁托板节点">](images/connections/PurlinGirtBracketPlate.png) | `docs/images/connections/PurlinGirtBracketPlate.png` |
| 47 | 铸钢多肢汇交节点 | [<img src="images/connections/CastSteelMultiLegJoint.png" width="120" alt="铸钢多肢汇交节点">](images/connections/CastSteelMultiLegJoint.png) | `docs/images/connections/CastSteelMultiLegJoint.png` |
| 48 | 粘滞阻尼器双耳板销轴连接节点 | [<img src="images/connections/ViscousDamperDoubleEarPlate.png" width="120" alt="粘滞阻尼器双耳板销轴连接节点">](images/connections/ViscousDamperDoubleEarPlate.png) | `docs/images/connections/ViscousDamperDoubleEarPlate.png` |
| 49 | 圆管空间KK型多平面相贯焊接节点 | [<img src="images/connections/TubularKKJointWelded.png" width="120" alt="圆管空间KK型多平面相贯焊接节点">](images/connections/TubularKKJointWelded.png) | `docs/images/connections/TubularKKJointWelded.png` |
| 50 | 钢桥正交异性桥面板U肋过横隔板切口节点 | [<img src="images/connections/OrthotropicDeckURibDiaphragmCutout.png" width="120" alt="钢桥正交异性桥面板U肋过横隔板切口节点">](images/connections/OrthotropicDeckURibDiaphragmCutout.png) | `docs/images/connections/OrthotropicDeckURibDiaphragmCutout.png` |
| 51 | X形交叉支撑中心过板节点 | [<img src="images/connections/XBraceCrossingGussetNode.png" width="120" alt="X形交叉支撑中心过板节点">](images/connections/XBraceCrossingGussetNode.png) | `docs/images/connections/XBraceCrossingGussetNode.png` |

## UI and Drawing Samples (34)

| Image | File |
|---|---|
| [<img src="images/detail-drawing.png" width="260" alt="detail-drawing">](images/detail-drawing.png) | `docs/images/detail-drawing.png` |
| [<img src="images/manual-2.1.0-commands.png" width="260" alt="manual-2.1.0-commands">](images/manual-2.1.0-commands.png) | `docs/images/manual-2.1.0-commands.png` |
| [<img src="images/manual-2.1.0-options.png" width="260" alt="manual-2.1.0-options">](images/manual-2.1.0-options.png) | `docs/images/manual-2.1.0-options.png` |
| [<img src="images/manual-2.1.0-top.png" width="260" alt="manual-2.1.0-top">](images/manual-2.1.0-top.png) | `docs/images/manual-2.1.0-top.png` |
| [<img src="images/manual-card-joint-axis.png" width="260" alt="manual-card-joint-axis">](images/manual-card-joint-axis.png) | `docs/images/manual-card-joint-axis.png` |
| [<img src="images/manual-card-placement.png" width="260" alt="manual-card-placement">](images/manual-card-placement.png) | `docs/images/manual-card-placement.png` |
| [<img src="images/manual-card-sections.png" width="260" alt="manual-card-sections">](images/manual-card-sections.png) | `docs/images/manual-card-sections.png` |
| [<img src="images/manual-card-support.png" width="260" alt="manual-card-support">](images/manual-card-support.png) | `docs/images/manual-card-support.png` |
| [<img src="images/manual-section-joint.png" width="260" alt="manual-section-joint">](images/manual-section-joint.png) | `docs/images/manual-section-joint.png` |
| [<img src="images/manual-section-placement.png" width="260" alt="manual-section-placement">](images/manual-section-placement.png) | `docs/images/manual-section-placement.png` |
| [<img src="images/manual-section-sections.png" width="260" alt="manual-section-sections">](images/manual-section-sections.png) | `docs/images/manual-section-sections.png` |
| [<img src="images/manual-section-support.png" width="260" alt="manual-section-support">](images/manual-section-support.png) | `docs/images/manual-section-support.png` |
| [<img src="images/model-overview-2.1.0-wide.png" width="260" alt="model-overview-2.1.0-wide">](images/model-overview-2.1.0-wide.png) | `docs/images/model-overview-2.1.0-wide.png` |
| [<img src="images/model-overview-2.1.0.png" width="260" alt="model-overview-2.1.0">](images/model-overview-2.1.0.png) | `docs/images/model-overview-2.1.0.png` |
| [<img src="images/node-groups-5up.png" width="260" alt="node-groups-5up">](images/node-groups-5up.png) | `docs/images/node-groups-5up.png` |
| [<img src="images/release-2.1.0-plates.png" width="260" alt="release-2.1.0-plates">](images/release-2.1.0-plates.png) | `docs/images/release-2.1.0-plates.png` |
| [<img src="images/section-2.1.0-a-a.png" width="260" alt="section-2.1.0-a-a">](images/section-2.1.0-a-a.png) | `docs/images/section-2.1.0-a-a.png` |
| [<img src="images/takeoff-sample.png" width="260" alt="takeoff-sample">](images/takeoff-sample.png) | `docs/images/takeoff-sample.png` |
| [<img src="images/ui-cad-settings.png" width="260" alt="ui-cad-settings">](images/ui-cad-settings.png) | `docs/images/ui-cad-settings.png` |
| [<img src="images/ui-catalog.png" width="260" alt="ui-catalog">](images/ui-catalog.png) | `docs/images/ui-catalog.png` |
| [<img src="images/ui-connection-detail.png" width="260" alt="ui-connection-detail">](images/ui-connection-detail.png) | `docs/images/ui-connection-detail.png` |
| [<img src="images/ui-help.png" width="260" alt="ui-help">](images/ui-help.png) | `docs/images/ui-help.png` |
| [<img src="images/ui-line2steel.png" width="260" alt="ui-line2steel">](images/ui-line2steel.png) | `docs/images/ui-line2steel.png` |
| [<img src="images/ui-linear-chain.png" width="260" alt="ui-linear-chain">](images/ui-linear-chain.png) | `docs/images/ui-linear-chain.png` |
| [<img src="images/ui-plate-2.1.0-radios.png" width="260" alt="ui-plate-2.1.0-radios">](images/ui-plate-2.1.0-radios.png) | `docs/images/ui-plate-2.1.0-radios.png` |
| [<img src="images/ui-plate-hopper-preset.png" width="260" alt="ui-plate-hopper-preset">](images/ui-plate-hopper-preset.png) | `docs/images/ui-plate-hopper-preset.png` |
| [<img src="images/ui-plate-panel-2.1.0.png" width="260" alt="ui-plate-panel-2.1.0">](images/ui-plate-panel-2.1.0.png) | `docs/images/ui-plate-panel-2.1.0.png` |
| [<img src="images/ui-plate-trough-preset.png" width="260" alt="ui-plate-trough-preset">](images/ui-plate-trough-preset.png) | `docs/images/ui-plate-trough-preset.png` |
| [<img src="images/ui-plate-wave-preset.png" width="260" alt="ui-plate-wave-preset">](images/ui-plate-wave-preset.png) | `docs/images/ui-plate-wave-preset.png` |
| [<img src="images/ui-plate-weir-preset.png" width="260" alt="ui-plate-weir-preset">](images/ui-plate-weir-preset.png) | `docs/images/ui-plate-weir-preset.png` |
| [<img src="images/ui-sections.png" width="260" alt="ui-sections">](images/ui-sections.png) | `docs/images/ui-sections.png` |
| [<img src="images/ui-structure-edit.png" width="260" alt="ui-structure-edit">](images/ui-structure-edit.png) | `docs/images/ui-structure-edit.png` |
| [<img src="images/ui-takeoff.png" width="260" alt="ui-takeoff">](images/ui-takeoff.png) | `docs/images/ui-takeoff.png` |
| [<img src="images/ui-wave-3d.png" width="260" alt="ui-wave-3d">](images/ui-wave-3d.png) | `docs/images/ui-wave-3d.png` |

## Related Documents

- [Project Home](../README.en.md)
- [Model Catalog](./MODEL-CATALOG.en.md)
- [中文图库与脚本清单](./SCRIPT-CATALOG.md)

