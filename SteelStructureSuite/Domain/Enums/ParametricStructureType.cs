namespace SteelStructureSuite.Domain.Enums
{
    public enum ParametricStructureType
    {
        // 一、厂房框架与桁架 (Frames & Trusses)
        PortalFrame = 0,            // 1. 单跨门式刚架
        MultiSpanPortalFrame = 1,   // 2. 多跨连续门式刚架
        BracedFrame = 2,            // 3. 带人字斜撑框架
        DoubleTierFrame = 3,        // 4. 双层管廊支架
        MultiBaySpaceFrame = 4,     // 5. 多层空间装置钢框架
        RoofTruss = 8,              // 6. 双坡屋面钢桁架
        PipeBridgeTruss = 9,        // 7. 空间管廊桁架桥(支持线性绘制)

        // 二、平台、托架与梯道栏杆 (Platforms, Stairs & Handrails)
        CantileverBracket = 5,      // 8. 悬臂三角托架
        SpacePlatform = 6,          // 9. 四柱空间检修钢平台(带护栏)
        CantileverWalkway = 7,      // 10. 悬挑走道平台(带护栏，支持线性绘制)
        SpiralStair = 10,           // 11. 储罐连续螺旋盘梯
        StraightStair = 11,         // 12. 直跑钢斜梯(带双侧扶手，支持线性绘制)
        SafetyCagedLadder = 12,     // 13. 带安全护笼钢直梯(GB 4053.1)
        HandrailGuardrail = 13,     // 14. 平台连续安全栏杆/扶手(GB 4053.3，支持线性绘制)

        // 三、单根型钢构件 (Single Profile Members)
        LinearSteelMember = 14,     // 15. 直线单根型钢(梁/柱/撑，支持两点三维动态绘制)
        ArcSteelMember = 16,        // 16. 弧形单根型钢(选择圆弧后截面扫掠)
        SpiralSteelMember = 17,     // 17. 螺旋单根型钢(选择螺旋线后截面扫掠)

        // 四、化工行业标准组件 (Chemical & Petrochemical - HG/T 21574, HG/T 21629, NB/T 47041, SH/T 3070)
        VesselSupport = 15,         // 18. 卧式容器鞍式钢支座(NB/T 47042)
        TowerCircularPlatform = 18, // 19. 塔器环形检修平台(HG/T 21574)
        VerticalVesselSkirt = 19,   // 20. 立式塔器/容器钢裙座(NB/T 47041)
        PipeShoeSupport = 20,       // 21. 化工管道加劲管托/支座(HG/T 21629)
        TankRoofHandrail = 21,      // 22. 储罐拱顶环形安全栏杆(SH/T 3070)

        // 五、电力与冶金行业标准组件 (Electric Power & Metallurgy - DL/T 5218, DL/T 5221, 16G519, 19G518)
        SubstationGantryFrame = 22, // 23. 变电站A字型龙门构架(DL/T 5218)
        CableTrenchSupport = 23,    // 24. 电力电缆沟多层支架(DL/T 5221，支持线性绘制)
        CraneRunwayGirder = 24,     // 25. 冶金厂房重型吊车梁系统(16G519，支持线性绘制)
        CrossBracingFrame = 25,     // 26. 冶金厂房柱间交叉支撑(19G518，支持线性绘制)

        // 六、区域组合构件 (Zone Assemblies - 一次布置一整片区域，内部复用单构件构建器)
        PlatformAssembly = 26,      // 27. 钢平台成套(柱+主次梁+铺板+栏杆+斜梯)
        ColumnRowAssembly = 27,     // 28. 厂房柱列(柱+柱间支撑+吊车梁+系杆，按柱距阵列)
        PipeRackAssembly = 28,      // 29. 管廊成套区段(多层管廊按跨数生成)
        StairAssembly = 29,         // 30. 楼梯成套(梯梁+踏步+扶手+平台)
        PortalHallAssembly = 30,    // 31. 轻钢厂房成套(多榀门架+屋面檩条+系杆+柱间支撑)
        WalkwayBridgeAssembly = 31, // 32. 连廊通廊成套(支墩柱+纵横梁+花纹板+双侧栏杆+支撑)
        EquipmentFrameAssembly = 32,// 33. 设备框架成套(多层多跨框架柱+各层主次梁+顶板+护栏+支撑)
        CanopyAssembly = 33,        // 34. 钢雨棚成套(多榀立柱+悬挑斜梁+斜撑+纵向檩条)

        // 七、独立三维构件
        SteelColumn = 34,           // 35. 型钢立柱(单点放置，沿 +Z 拉伸)

        // 八、管道支吊架 (Pipe Supports - HG/T 21629, 25S402, GB/T 17116, SH/T 3073)
        PipeCantileverSupport = 35, // 36. 悬臂管架 (D2/D3/G11)
        PipeTriangularSupport = 36, // 37. 三角管架 (D5/D6/G12)
        PipeLFrameSupport = 37,     // 38. L形/倒L形管架 (D7/G13)
        PipeTFrameSupport = 38,     // 39. T形/倒T形管架 (D12/G4)
        PipePortalSupport = 39,     // 40. 门形/倒门形管架 (D8/D13/D20/G5/G6/G14)
        PipeSingleRodHanger = 40,   // 41. 单杆管道吊架 (25S402 / C1)
        PipeDoubleRodHanger = 41,   // 42. 双杆管道吊架 (25S402 / C7)
        PipeTrunnionSupport = 42,   // 43. 直管/弯头耳轴支腿 (F2/F3)
        PipeAdjustableSupport = 43, // 44. 可调管道支架 (H1/H2)
        PipeSpringHanger = 44,      // 45. 可变弹簧支吊架 (VS/TD, GB/T 17116.2 / NB/T 47039)
        PipeConstantSpringHanger = 45, // 46. 恒力弹簧支吊架 (PH/LH, GB/T 17116.2)
        PipeGuideStopSupport = 46,  // 47. 导向与限位管架 (J1/J2/J3, HG/T 21629)
        PipeAnchorFixedSupport = 47,// 48. 固定管架 (G1/G2/J8, HG/T 21629)
        PipeSlidingPtfeShoe = 48,   // 49. 聚四氟乙烯低摩擦滑动管托 (E1/E2, HG/T 21629)
        PipeCryogenicInsulatedSupport = 49, // 50. 保冷/深冷PIR保冷管托 (E6/E7, SH/T 3073)
        PipeRiserClampSupport = 50, // 51. 立管承重管夹支架 (F1/F4, HG/T 21629 / 25S402)
        PipeSwayBraceSnubber = 51,  // 52. 管道刚性拉撑/防振阻尼支架 (A6/B4, GB/T 17116.1)

        // 九、扩展特种与工业参数化构件 (Extended Industrial & Special Structures - JGJ 7, GB 50017, GB 50018, GB 50051, GB 50077)
        SpaceGridTruss = 52,        // 53. 正放四角锥空间网架单元 (JGJ 7-2010)
        BoxGirderBeam = 53,         // 54. 焊接箱形截面主梁 (GB 50017-2017 第6章)
        LatticeLacedColumn = 54,    // 55. 双肢格构式缀条/缀板柱 (GB 50017-2017 第7.2节)
        PurlinGirtSystem = 55,      // 56. 冷弯薄壁C/Z型钢檩条与拉条系统 (GB 50018 / GB 51022)
        MonorailHoistBeam = 56,     // 57. 单轨电动葫芦悬挂工字钢梁 (GB 50017 / 钢结构设计手册)
        SteelChimneyStack = 57,     // 58. 自立式工业钢烟囱/火炬塔筒 (GB 50051-2021)
        EquipmentSkidBase = 58,     // 59. 工业撬装设备钢结构底座/撬块 (SH/T 3070)
        SteelSiloHopper = 59,       // 60. 圆形钢筒仓与锥形漏斗 (GB 50077-2017)

        // 九、变电站钢结构专题扩展 (Substation Steel Structures - DL/T 5218 / DL/T 5457)
        SubstationLightningMast = 60,           // 61. 变电站独立避雷针塔(格构/钢管组合杆, DL/T 5218)
        SubstationEquipmentSupport = 61,        // 62. 变电站一次设备支架(CT/PT/断路器支柱, DL/T 5218)
        SubstationBusbarBridge = 62,            // 63. 变电站管母线支撑架(A型/门型支柱, 支持线性绘制)
        SubstationTransformerFirewallFrame = 63, // 64. 主变防火墙钢骨架(防爆隔墙框架, 支持线性绘制)
        SubstationGISPlatform = 64,             // 65. GIS室检修钢平台(DL/T 5218)
        SubstationTransformerGantry = 65,       // 66. 主变门型出线构架(四肢格构柱+格构横梁, DL/T 5218)
        SubstationCapacitorRack = 66,           // 67. 电容器组多层钢构架(DL/T 5218)
        SubstationCableBridge = 67,             // 68. 变电站架空电缆桥架柱(支持线性绘制, DL/T 5221)

        // 十、各行业扩展构件与成套区域组合 (Cross-Industry & Zone Assemblies)
        GableEndWindColumnFrame = 68,           // 69. 门式刚架山墙抗风柱框架(支持线性绘制, GB 51022)
        MezzanineCompositeFrame = 69,           // 70. 工业厂房钢结构夹层楼盖框架(GB 50017)
        CrossoverStairBridge = 70,              // 71. 跨线过桥双侧钢斜梯(GB 4053.2/3)
        CantileverInspectionPlatform = 71,      // 72. 设备高空双撑悬挑检修平台(GB 4053.3)
        HeatExchangerRackFrame = 72,            // 73. 炼化管壳换热器重叠抽芯框架(SH/T 3070)
        FlareStackGuyedTower = 73,              // 74. 化工格构式火炬支撑塔架(SH/T 3070)
        ConveyorGalleryTruss = 74,              // 75. 皮带机封闭/半封闭通廊钢桁架(支持线性绘制, GB 50017)
        SpaceBarrelVaultTruss = 75,             // 76. 柱面网壳拱形大跨屋盖单元(JGJ 7)
        SubstationSwitchyardAssembly = 76,      // 77. 变电站配电区成套构架组合(DL/T 5218)
        IndustrialCorridorAssembly = 77,        // 78. 装置双层管廊+悬挑走道+直跑梯组合(SH/T 3070)
        SteelPlate = 78,                        // 79. 参数化钢板(矩形/异形多边形，支持水平/竖向及普通/花纹钢板)

        // 十一、Round 3 行业全场景扩展构件 (IDs 79..115，共 37 类，总计 116 类)
        SingleSlopePortalFrame = 79,            // 80. 单坡门式刚架 (GB 51022)
        HighLowSpanPortalFrame = 80,            // 81. 高低跨门式刚架 (GB 51022)
        CranePortalFrame = 81,                  // 82. 带吊车门式刚架 (GB 51022 / 16G519)
        SkylightPortalFrame = 82,               // 83. 带天窗门式刚架 (GB 51022)
        GableEndColumn = 83,                    // 84. 山墙柱 (GB 51022)
        WallGirtBeam = 84,                      // 85. 墙梁 (GB 50018 / GB 51022)
        RoofHorizontalBracing = 85,             // 86. 屋面水平支撑 (GB 51022)
        LongitudinalTieStrut = 86,              // 87. 纵向系杆 (GB 51022)
        KneeBraceStrut = 87,                    // 88. 隅撑 (GB 51022)
        SagRodBracing = 88,                     // 89. 檩条拉条 (GB 51022)
        RoofSteelGutter = 89,                   // 90. 钢天沟 (GB 51022)
        EccentricBracedFrame = 90,              // 91. 偏心支撑钢框架 (GB 50011 / GB 50017)
        BucklingRestrainedBraceFrame = 91,      // 92. 屈曲约束支撑框架 (JGJ 99 / GB 50011)
        CompositeFloorBeam = 92,                // 93. 组合楼板钢梁 (GB 50017 第14章)
        OutriggerTruss = 93,                    // 94. 伸臂桁架 (JGJ 99)
        BeltTruss = 94,                         // 95. 腰桁架 (JGJ 99)
        TransferTruss = 95,                     // 96. 转换桁架 (GB 50017 / JGJ 99)
        DiagonalSquarePyramidGrid = 96,         // 97. 斜放四角锥网架 (JGJ 7)
        TriangularPyramidGrid = 97,             // 98. 三角锥网架 (JGJ 7)
        HoneycombSpaceGrid = 98,                // 99. 蜂窝形网架 (JGJ 7)
        SphericalDomeShell = 99,                // 100. 球面网壳 (JGJ 7)
        BeamStringStructure = 100,              // 101. 张弦梁 (JGJ 257)
        TriangularPipeTruss = 101,              // 102. 三角形管桁架 (GB 50017 / JGJ 7)
        TrapezoidalPipeTruss = 102,             // 103. 梯形管桁架 (GB 50017 / JGJ 7)
        MultiTierPipeRack = 103,                // 104. 多层综合管廊 (SH/T 3070)
        FurnaceSteelFrame = 104,                // 105. 工业炉体框架 (SH/T 3070)
        StorageTankShell = 105,                 // 106. 钢制立式储罐 (GB 50341)
        PipeSaddleSupport = 106,                // 107. 卧式管道鞍座 (HG/T 21629 / NB/T 47042)
        ColdBoxSteelFrame = 107,                // 108. 空分冷箱框架 (SH/T 3070 / GB 50017)
        AFrameSubstationGantry = 108,           // 109. 变电人字柱构架 (DL/T 5218)
        FixedPvMountingRack = 109,              // 110. 固定式光伏支架 (NB/T 10115)
        TrackingPvMountingRack = 110,           // 111. 可调/跟踪光伏支架 (NB/T 10115)
        WindTurbineTower = 111,                 // 112. 风机钢塔筒 (NB/T 10907 / GB 50017)
        EnergyStoragePlatform = 112,            // 113. 储能舱/箱变基础平台 (GB 50017 / DL/T 5218)
        PedestrianOverpassBridge = 113,         // 114. 市政人行天桥 (CJJ 69)
        CurtainWallMullionFrame = 114,          // 115. 幕墙钢龙骨 (JGJ 102 / GB 50017)
        BillboardTrafficPole = 115,             // 116. 广告牌/信号灯杆 (CECS 148 / GB 50017)

        // 十二、2.4.0~2.5.0 钢桥工程构件 (IDs 116..121，共 6 类，总计 122 类)
        SteelBoxGirderBridge = 116,             // 117. 单箱双室钢箱梁桥 (JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017)
        SteelTiedArchBridge = 117,              // 118. 系杆拱桥（钢管拱） (JTG D64-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50923-2013)
        SteelTrussGirderBridge = 118,           // 119. 钢桁梁桥 (JTG D64-2015 / GB/T 714-2015 / JTG/T 3650-2020 / GB 50017-2017)
        SteelBoxGirderBridgeSingleCell = 119,   // 120. 单箱单室钢箱梁桥 (JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020)
        SteelBoxGirderBridgeMultiCell = 120,    // 121. 单箱多室钢箱梁桥 (JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020)
        SteelBoxGirderBridgeStreamlined = 121,  // 122. 扁平流线型钢箱梁桥 (JTG D64-2015 / JTG/T D64-01-2015 / GB/T 714-2015 / JTG/T 3650-2020)

        // 十三、2.6.0 工业厂房、平台梯道、化工电力与桥梁扩展构件 (IDs 122..136，共 15 类，总计 137 类)
        SlabSpiralStair = 122,                  // 123. 无中柱板式钢螺旋梯 (15J401 / GB 4053.2)
        GratingPlateLayout = 123,               // 124. 平台钢格栅板排板 (15J401 / YB/T 4001.1)
        RoofAccessLadder = 124,                 // 125. 屋面/上吊车钢直梯与斜梯 (15J401 / GB 4053.1)
        AngleSteelRoofTruss = 125,              // 126. 双角钢钢屋架 (05G511 / GB 50017)
        SteelTransferGirderTruss = 126,         // 127. 抽柱大跨钢托架 (05G513 / GB 50017)
        RoofSkylightFrame = 127,                // 128. 纵向/横向钢天窗架 (05G512)
        SteppedLatticeColumn = 128,             // 129. 冶金格构式阶形柱 (05G514-4 / GB 50017)
        CraneTrussGirderBrake = 129,            // 130. 桁架式钢吊车梁与制动桁架 (05G514 / GB 50017)
        SphericalTankLegSupport = 130,          // 131. 球形储罐支柱与拉杆体系 (SH/T 3077 / GB/T 12337)
        TransmissionLineTower = 131,            // 132. 架空输电线路铁塔 (DL/T 5154 / DL/T 5486)
        SteelConcreteCompositeGirderBridge = 132, // 133. 钢混叠合梁桥 (JTG D64 / JTG/T D64-01)
        SteelBridgePierCapBeam = 133,           // 134. 独柱/门式钢桥墩与钢盖梁 (JTG D64)
        BulkTransferStationFrame = 134,         // 135. 散料输送转运站钢结构框架 (GB 50017)
        BoilerSteelFrame = 135,                 // 136. 火电大型锅炉钢架 (DL/T 5047 / DL/T 5094)
        OffshoreJacketFoundation = 136,         // 137. 海上风电导管架基础与过渡段 (NB/T 10105)

        // 十四、500kV 电力特高压专项参数化构件 (IDs 137..145，含 2 类整装组合 + 7 类单体构件，总计 146 类)
        TubularTransmissionTower500kV = 137,    // 138. 500kV双回路直线钢管塔 (V3-5G2W9A-ZG6 / DL/T 5154 / DL/T 5486)
        SubstationGantry500kV = 138,            // 139. 500kV变电站多跨联合构架 (B7382S-T0302 / DL/T 5457 / DL/T 5218)
        GantryEndColumn500kV = 139,             // 140. 500kV构架三肢钢管格构端柱 GZ-1 (B7382S-T0302-03)
        GantryMidColumn500kV = 140,             // 141. 500kV构架双肢人字格构中柱 GZ-2 (B7382S-T0302-04)
        GantryLatticeBeam500kV = 141,           // 142. 500kV三角形空间格构挂线横梁 GL-1 (B7382S-T0302-05)
        GantryBeamWalkway500kV = 142,           // 143. 构架梁上格栅检修走道 GDB (B7382S-T0302-06)
        GantryGroundWirePost500kV = 143,        // 144. 500kV构架柱顶避雷线柱 DZ-1 (B7382S-T0302-07)
        TaperedLightningRod500kV = 144,         // 145. 500kV多段变径法兰避雷针 BLZ-1 (B7382S-T0302-08)
        GantryAccessLadder500kV = 145,          // 146. 500kV构架爬梯与防坠落装置 GT (B7382S-T0302-09/10)

        // 十五、2.4.0 行业专项补缺参数化构件 (IDs 146..155，共 10 类，总计 156 类)
        DirectAirCoolingPlatform = 146,         // 147. 直接空冷岛 ACC A 型钢平台 (DL/T 5094)
        CoalBunkerSteelHopper = 147,            // 148. 火电厂原煤斗(上方下圆钢煤斗) (DL/T 5047 / DL/T 5094)
        LoadingRackPlatform = 148,              // 149. 汽车/火车鹤管装卸栈台 (SH/T 3007 / GB 4053)
        BlastFurnaceSteelFrame = 149,           // 150. 高炉炉体框架与热风炉平台 (GB 50017 / 冶金工业钢结构设计手册)
        EspScrReactorSteelFrame = 150,          // 151. 除尘器/脱硫脱硝反应器钢架 (GB 50017 / DL/T 5094)
        CableStayedBridgePylonAnchor = 151,     // 152. 斜拉桥钢索塔与钢锚箱 (JTG D64-2015)
        HighwaySignGantry = 152,                // 153. 高速跨线门架(ETC/情报板) (JTG D60 / JT/T 交通标志门架)
        RebarTrussDeckUnit = 153,               // 154. 钢筋桁架楼承板单元 (22G522-1 / GB/T 12755)
        RidgeVentilatorFrame = 154,             // 155. 屋脊/顺坡自然通风气楼骨架 (05J621-3 / 18J621-3)
        FlexibleCablePvSupport = 155            // 156. 柔性索光伏支架 (NB/T 10115-2018)
    }

    /// <summary>钢板轮廓形态</summary>
    public enum SteelPlateShapeMode
    {
        /// <summary>矩形钢板</summary>
        Rectangle = 0,
        /// <summary>异形多边形钢板</summary>
        Polygon = 1,
        /// <summary>沿平面路径（直线/多段线/圆弧/瓦楞折板）带板厚拉伸竖向钢板</summary>
        PathExtruded = 2,
        /// <summary>三角堰板（顶部带 V 型溢流三角缺口的竖向异形钢板）</summary>
        TriangularWeir = 3,
        /// <summary>矩形水槽（底板+前后侧壁+左右封板组成的 U 型开口钢板水槽）</summary>
        RectangularTrough = 4,
        /// <summary>锥形泥斗（上大下小四棱台排泥斗钢板壳体）</summary>
        ConicalSludgeHopper = 5
    }

    /// <summary>钢板空间放置姿态</summary>
    public enum SteelPlateOrientation
    {
        /// <summary>水平放置（轮廓位于 XY 平面，沿 Z 向挤出板厚）</summary>
        Horizontal = 0,
        /// <summary>竖向放置（两点方向为长度，Z 向为高度，法向为板厚）</summary>
        Vertical = 1
    }

    /// <summary>钢板表面型式</summary>
    public enum SteelPlateSurfaceType
    {
        /// <summary>普通光面钢板 (GB/T 709)</summary>
        Plain = 0,
        /// <summary>花纹钢板 (GB/T 3277)</summary>
        Checkered = 1
    }

    /// <summary>楼梯成套布置形式（单跑 / 一字单跑带中间平台 / 双跑平行折返 / 双跑L形转角）</summary>
    public enum StairLayoutMode
    {
        /// <summary>单跑钢楼梯（带顶部落地休息平台）</summary>
        SingleFlight = 0,
        /// <summary>双跑平行折返钢楼梯（U形180°双跑）</summary>
        DoubleFlightParallel = 1,
        /// <summary>双跑转角钢楼梯（L形90°双跑）</summary>
        DoubleFlightLTurn = 2,
        /// <summary>一字单跑钢楼梯（带中间休息平台，适用于大层高）</summary>
        SingleFlightMidLanding = 3
    }
}
