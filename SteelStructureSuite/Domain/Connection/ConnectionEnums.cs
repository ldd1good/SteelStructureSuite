namespace SteelStructureSuite.Domain.Connection
{
    /// <summary>钢结构深化节点类型（32 类全覆盖，参照 16G519 / GB 50017-2017 / GB 51022-2015 / JGJ 82 / JGJ 99 / JGJ 7 / JGJ 145）</summary>
    public enum ConnectionType
    {
        /// <summary>1. 梁-柱外伸/平齐端板高强螺栓刚接（16G519 / GB 51022）</summary>
        BeamColumnEndPlateMoment = 0,

        /// <summary>2. 梁-柱栓焊混合刚接（翼缘全熔透焊 + 腹板高强螺栓剪力板，16G519）</summary>
        BeamColumnWeldedBoltedMoment = 1,

        /// <summary>3. 主梁-次梁剪力板高强螺栓铰接（含次梁翼缘切角，16G519）</summary>
        BeamToBeamShearPlate = 2,

        /// <summary>4. 支撑节点板高强螺栓/焊接连接（16G519 / GB 50017）</summary>
        BraceGussetPlate = 3,

        /// <summary>5. 梁现场高强螺栓拼接节点（翼缘+腹板双面拼接板，16G519）</summary>
        BeamSpliceBolted = 4,

        /// <summary>6. 外露式柱脚底板、加劲肋、抗剪键与锚栓深化节点（GB 50017 / GB 51022）</summary>
        ColumnBasePlate = 5,

        /// <summary>7. 梁-柱双角钢高强螺栓铰接节点（16G519 / GB 50017 第 11.4 节）</summary>
        BeamColumnDoubleAngleShear = 6,

        /// <summary>8. 钢柱现场高强螺栓拼接节点（含变截面填板，16G519 / GB 50017 第 12.2 节）</summary>
        ColumnSpliceBolted = 7,

        /// <summary>9. 门式刚架屋脊双坡外伸端板高强螺栓拼接节点（GB 51022-2015 第 10.2 节）</summary>
        PortalFrameRidgeEndPlate = 8,

        /// <summary>10. 钢柱悬臂牛腿/托座深化节点（GB 50017-2017 / 16G519）</summary>
        CantileverCorbelBracket = 9,

        /// <summary>11. 圆管/方管直接相贯焊接 K/T/Y 型管节点（GB 50017-2017 第 13 章）</summary>
        TubularKTJointWelded = 10,

        /// <summary>12. 埋入式/插入式钢柱脚深化节点（GB 50017-2017 第 12.7 节 / JGJ 99-2015）</summary>
        ColumnBaseEmbedded = 11,

        /// <summary>13. 梁柱平齐端板节点（SS_CONN_FLUSH_EP，GB 50017 / GB 51022）</summary>
        BeamColumnFlushEndPlate = 12,

        /// <summary>14. 梁柱翼缘盖板刚接（SS_CONN_FLANGE_PL，GB 50017 / 16G519）</summary>
        BeamColumnFlangePlateMoment = 13,

        /// <summary>15. 梁柱狗骨式削弱节点（SS_CONN_RBS_DOGBONE，GB 50011 / GB 50017 第 17 章）</summary>
        BeamColumnRbsDogbone = 14,

        /// <summary>16. 铰接平板柱脚（SS_CONN_BASE_PIN，GB 50017 第 12.7 节 / GB 51022）</summary>
        ColumnBasePinned = 15,

        /// <summary>17. 外包式钢柱脚（SS_CONN_BASE_ENCASED，JGJ 99-2015 第 8.6 节）</summary>
        ColumnBaseEncased = 16,

        /// <summary>18. 杯口式钢柱脚（SS_CONN_BASE_SOCKET，GB 50017 第 12.7.5 条）</summary>
        ColumnBaseSocket = 17,

        /// <summary>19. 锚栓+抗剪键柱脚（SS_CONN_BASE_SKEY，GB 50017 第 12.7.3 条）</summary>
        ColumnBaseShearKey = 18,

        /// <summary>20. 钢梁端板拼接节点（SS_CONN_BEAM_EP_SPL，GB 50017 / GB 51022）</summary>
        BeamSpliceEndPlate = 19,

        /// <summary>21. 悬挑梁刚接节点（SS_CONN_CANTILEVER，GB 50017 / 16G519）</summary>
        BeamCantileverSplice = 20,

        /// <summary>22. 支撑销轴连接节点（SS_CONN_BRACE_PIN，GB 50017 第 11.4.4 条）</summary>
        BracePinConnection = 21,

        /// <summary>23. BRB屈曲约束支撑节点（SS_CONN_BRACE_BRB，GB 50011 / JGJ 99）</summary>
        BraceBrbConnection = 22,

        /// <summary>24. C/Z型檩条搭接节点（SS_CONN_PURLIN_LAP，GB 51022）</summary>
        PurlinCzLapConnection = 23,

        /// <summary>25. 檩条/墙梁隅撑节点（SS_CONN_KNEE_BRACE，GB 51022）</summary>
        PurlinKneeBraceConnection = 24,

        /// <summary>26. 吊车梁制动板节点（SS_CONN_CRANE_BRAKE，GB 50017 第 12.6 节）</summary>
        CraneBrakePlateConnection = 25,

        /// <summary>27. 吊车轨道压板与车挡节点（SS_CONN_CRANE_CLAMP，GB 50017 / 05G525）</summary>
        CraneRailClampStop = 26,

        /// <summary>28. 管桁架Y/X相贯节点（SS_CONN_TUBE_YX，GB 50017 第 13 章）</summary>
        TubularYXJointWelded = 27,

        /// <summary>29. 网架螺栓球/焊接空心球节点（SS_CONN_SPHERE_NODE，JGJ 7-2010）</summary>
        SpaceGridSphereNode = 28,

        /// <summary>30. 圆管法兰螺栓节点（SS_CONN_PIPE_FLANGE，GB 50017 / JGJ 82）</summary>
        PipeFlangeBolted = 29,

        /// <summary>31. 腹板加劲肋深化节点（SS_CONN_STIFFENER，GB 50017 第 6.3/6.4 节）</summary>
        WebStiffenerRibDetail = 30,

        /// <summary>32. 预埋件/化学及后扩底锚栓节点（SS_CONN_EMBED_ANCHOR，JGJ 145-2013）</summary>
        EmbeddedAnchorPlate = 31,

        /// <summary>33. 箱形柱隔板贯通式梁柱刚接节点（SS_CONN_BOX_THRU_DIA，16G519 / JGJ 99 / GB 50017）</summary>
        BoxColumnThroughDiaphragm = 32,

        /// <summary>34. 箱形柱内隔板（电渣焊）梁柱刚接节点（SS_CONN_BOX_INT_DIA，16G519 / JGJ 99）</summary>
        BoxColumnInternalDiaphragmESW = 33,

        /// <summary>35. H 形柱弱轴梁柱刚接节点（SS_CONN_H_WEAK_AXIS，16G519 / GB 50017 第 12 章）</summary>
        BeamColumnWeakAxisMoment = 34,

        /// <summary>36. 梁端加腋加强型刚接节点（SS_CONN_BEAM_HAUNCH，16G519 / GB 50011 第 8 章）</summary>
        BeamColumnHaunchedMoment = 35,

        /// <summary>37. 梁腹板开洞补强节点（SS_CONN_WEB_OPENING，16G519 / GB 50017 第 6.5 节）</summary>
        BeamWebOpeningReinforced = 36,

        /// <summary>38. 钢管混凝土柱加强环板与穿心牛腿节点（SS_CONN_CFST_RING，GB 50017 第 14 章 / 16G519）</summary>
        CfstColumnRingPlate = 37,

        /// <summary>39. 柱截面转换拼接节点（SS_CONN_COL_TRANSITION，16G519）</summary>
        ColumnSectionTransitionSplice = 38,

        /// <summary>40. 矩形/方钢管直接相贯焊接节点（SS_CONN_RHS_JOINT，GB 50017 第 13 章）</summary>
        RhsDirectWeldedJoint = 39,

        /// <summary>41. 焊接空心球网架节点（SS_CONN_WELDED_SPHERE，JGJ 7-2010）</summary>
        SpaceGridWeldedHollowSphere = 40,

        /// <summary>42. 螺栓球网架节点（SS_CONN_BOLTED_SPHERE，JGJ 7-2010）</summary>
        SpaceGridBoltedSphere = 41,

        /// <summary>43. 主次梁切角与高差支托节点（SS_CONN_BEAM_COPE，16G519）</summary>
        BeamToBeamCopeSupport = 42,

        /// <summary>44. 偏心支撑耗能梁段加劲肋与斜撑节点（SS_CONN_ECC_LINK，16G519 / 23G518-1）</summary>
        EccentricBraceLinkStiffener = 43,

        /// <summary>45. 钢支座节点（平板/弧形/球型/盆式，SS_CONN_BEARING，GB 50017 第 12.6 节）</summary>
        SteelBearingPlateSupport = 44,

        /// <summary>46. 檩托板与墙梁托板节点（SS_CONN_PURLIN_BRACKET，23G518-1）</summary>
        PurlinGirtBracketPlate = 45,

        /// <summary>47. 铸钢多肢汇交节点（SS_CONN_CAST_HUB，JGJ 7-2010 / 钢结构连接节点设计手册）</summary>
        CastSteelMultiLegJoint = 46,

        /// <summary>48. 粘滞阻尼器双耳板销轴连接节点（SS_CONN_DAMPER_EAR，JGJ 297-2013 / GB 50017 第 12.5 节）</summary>
        ViscousDamperDoubleEarPlate = 47,

        /// <summary>49. 圆管空间 KK 型多平面相贯焊接节点（SS_CONN_TUBE_KK，GB 50017-2017 第 13.2 节）</summary>
        TubularKKJointWelded = 48,

        /// <summary>50. 钢桥正交异性桥面板 U 肋过横隔板切口节点（SS_CONN_URIB_CUTOUT，JTG D64-2015 第 7 章 / TB 10091-2017）</summary>
        OrthotropicDeckURibDiaphragmCutout = 49,

        /// <summary>51. X 形交叉支撑中心过板节点（SS_CONN_XBRACE_CROSS，GB 50017-2017 / 16G519）</summary>
        XBraceCrossingGussetNode = 50
    }

    /// <summary>钢桥正交异性桥面板 U 肋过横隔板切口型式（JTG D64-2015 第 7 章）</summary>
    public enum URibCutoutKind
    {
        Apple = 0,
        Keyhole = 1
    }

    /// <summary>梁端加腋形式（16G519）</summary>
    public enum HaunchMode
    {
        Bottom = 0,
        Top = 1,
        Both = 2
    }

    /// <summary>梁腹板开洞形状（GB 50017 第 6.5 节）</summary>
    public enum WebOpeningShape
    {
        Circular = 0,
        Rectangular = 1
    }

    /// <summary>钢管混凝土柱节点形式（GB 50017 第 14 章）</summary>
    public enum CfstRingMode
    {
        ExternalRing = 0,
        InternalRing = 1,
        ThroughCorbel = 2
    }

    /// <summary>柱截面转换拼接类型（16G519）</summary>
    public enum ColumnTransitionKind
    {
        BoxToH = 0,
        BoxToCross = 1,
        HVariableDepth = 2
    }

    /// <summary>方钢管相贯节点布置形式（间隙/搭接）</summary>
    public enum RhsJointLayout
    {
        Gap = 0,
        Overlap = 1
    }

    /// <summary>钢支座类型（平板/弧形/球型/盆式橡胶）</summary>
    public enum BearingSupportKind
    {
        FlatPlate = 0,
        Curved = 1,
        Spherical = 2,
        PotRubber = 3
    }

    /// <summary>螺栓连接类型（GB 50017-2017 第 11.4 节）</summary>
    public enum BoltConnectionKind
    {
        HighStrengthFriction = 0,
        HighStrengthBearing = 1,
        OrdinaryBolt = 2,
        AnchorBolt = 3
    }

    /// <summary>螺栓性能等级</summary>
    public enum BoltGrade
    {
        Grade10_9S = 0,
        Grade8_8S = 1,
        Grade4_6 = 2,
        Grade4_8 = 3,
        Grade8_8 = 4,
        AnchorQ235 = 5,
        AnchorQ355 = 6
    }

    /// <summary>钢材牌号（GB 50017-2017 表 4.4.1）</summary>
    public enum SteelGrade
    {
        Q235 = 0,
        Q355 = 1,
        Q390 = 2,
        Q420 = 3,
        Q460 = 4
    }

    /// <summary>焊条型号（GB 50017-2017 表 4.4.5）</summary>
    public enum WeldElectrode
    {
        E43 = 0,
        E50 = 1,
        E55 = 2
    }

    /// <summary>摩擦面处理方式（GB 50017-2017 表 11.4.2-2）</summary>
    public enum SurfaceTreatment
    {
        Sandblasted = 0,
        SandblastedZincRich = 1,
        SandblastedRust = 2,
        WireBrushed = 3
    }

    /// <summary>焊缝质量等级（GB 50661-2011 / GB 50205-2020）</summary>
    public enum WeldQualityGrade
    {
        Grade1 = 1,
        Grade2 = 2,
        Grade3 = 3
    }

    /// <summary>复核与验算结论状态</summary>
    public enum CheckSeverity
    {
        Pass = 0,
        Warning = 1,
        Fail = 2
    }
}
