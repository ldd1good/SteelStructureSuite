using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Modeling
{
    /// <summary>
    /// 扩展三维实体构建器（AutoCAD 2019–2026 .NET 4.8 / .NET 8 与 ZWCAD 2026 兼容）：
    /// 1. 8 类新增工业管道支吊架（ParametricStructureType ID 44–51），写入 AppName = "STEEL_SUPPORT" 的 XData 元数据；
    /// 2. 8 类新增特种与工业参数化构件（ParametricStructureType ID 52–59），写入 AppName = "STEEL_EXT_COMP" 的 XData 元数据。
    /// 所有实体均使用 ACIS 原生 Solid3d 原语（CreateBox / CreateFrustum / CreateSphere / TransformBy）构建。
    /// </summary>
    public static class Extended3DSolidBuilders
    {
        public const string PipeSupportXDataAppName = "STEEL_SUPPORT";
        public const string ExtendedComponentXDataAppName = "STEEL_EXT_COMP";

        public const string SupportLayerName = "SS_PIPE_SUPPORT";
        public const string SupportAccentLayerName = "SS_PIPE_SUPPORT_ACC";
        public const string ComponentLayerName = "SS_EXT_COMP";
        public const string ComponentAccentLayerName = "SS_EXT_COMP_ACC";

        private const short SupportLayerColorIndex = 3;         // Green（管道支吊架主体）
        private const short SupportAccentColorIndex = 2;        // Yellow（紧固件/管卡/PTFE/PIR）
        private const short ComponentLayerColorIndex = 4;       // Cyan（扩展钢结构主体）
        private const short ComponentAccentColorIndex = 2;      // Yellow（节点球/加劲肋/吊耳/锚栓）

        private sealed class SolidSpec
        {
            public Solid3d Solid;
            public string LayerName;
        }

        // =========================================================================
        // 一、8 类新增工业管道支吊架三维 Solid3d 构建（ID 44–51）
        // =========================================================================

        /// <summary>
        /// 为新增 8 类工业管道支吊架（ID 44–51）生成真实比例三维 Solid3d 实体，并附加 STEEL_SUPPORT XData 元数据。
        /// 坐标系约定：origin 为支吊架参考基点（管道中心或支座底面中心，依支吊架类型而定），管道轴线默认沿 +X（立管沿 +Z）。
        /// </summary>
        public static List<ObjectId> BuildPipeSupport3D(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            PipeSupportDesignInput input,
            PipeSupportEngineeringResult result = null)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (tr == null) throw new ArgumentNullException(nameof(tr));
            if (ms == null) throw new ArgumentNullException(nameof(ms));
            if (input == null) throw new ArgumentNullException(nameof(input));

            EnsureLayerExists(db, tr, SupportLayerName, SupportLayerColorIndex);
            EnsureLayerExists(db, tr, SupportAccentLayerName, SupportAccentColorIndex);
            EnsureRegAppExists(db, tr, PipeSupportXDataAppName);

            var specs = new List<SolidSpec>();
            double pipeOd = input.PipeOuterDiaMm > 10.0
                ? input.PipeOuterDiaMm
                : PipeSupportBuilder.ResolvePipeOuterDiameter(input.PipeDnMm);

            switch (input.SupportType)
            {
                case ParametricStructureType.PipeSpringHanger:
                    BuildVariableSpringHanger(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeConstantSpringHanger:
                    BuildConstantSpringHanger(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeGuideStopSupport:
                    BuildGuideStopSupport(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeAnchorFixedSupport:
                    BuildAnchorFixedSupport(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeSlidingPtfeShoe:
                    BuildSlidingPtfeShoe(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                    BuildCryogenicInsulatedSupport(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeRiserClampSupport:
                    BuildRiserClampSupport(specs, input, pipeOd);
                    break;
                case ParametricStructureType.PipeSwayBraceSnubber:
                    BuildSwayBraceSnubber(specs, input, pipeOd);
                    break;
                default:
                    return new List<ObjectId>();
            }

            Matrix3d shift = Matrix3d.Displacement(origin - Point3d.Origin);
            string supportId = string.IsNullOrWhiteSpace(input.SupportId) ? "PS-01" : input.SupportId.Trim();
            string lineNo = string.IsNullOrWhiteSpace(input.PipeLineNumber) ? "P-001" : input.PipeLineNumber.Trim();
            string modelCode = result != null && !string.IsNullOrWhiteSpace(result.SelectedModelCode)
                ? result.SelectedModelCode.Trim()
                : input.SupportType.ToString();
            double maxEta = result != null ? result.MaxUtilizationRatio : 0.0;

            var createdIds = new List<ObjectId>();
            for (int i = 0; i < specs.Count; i++)
            {
                SolidSpec spec = specs[i];
                if (spec == null || spec.Solid == null) continue;

                Solid3d solid = spec.Solid;
                solid.TransformBy(shift);
                solid.Layer = string.IsNullOrEmpty(spec.LayerName) ? SupportLayerName : spec.LayerName;
                solid.ColorIndex = 256; // ByLayer

                ObjectId id = ms.AppendEntity(solid);
                tr.AddNewlyCreatedDBObject(solid, true);
                AttachPipeSupportXData(solid, supportId, input.SupportType, lineNo, modelCode, input.PipeDnMm, maxEta);
                if (!id.IsNull) createdIds.Add(id);
            }

            // 将同一管道支吊架的全部三维零件自动编入可选中 AutoCAD Group，避免模型空间散落独立实体块（不改变 XData 格式）
            if (createdIds.Count > 1)
            {
                GroupCreatedEntities(db, tr, createdIds,
                    "SS_PS_" + supportId + "_" + Guid.NewGuid().ToString("N").Substring(0, 6),
                    $"管道支吊架 {supportId} ({modelCode})");
            }

            return createdIds;
        }

        private static void GroupCreatedEntities(
            Database db,
            Transaction tr,
            List<ObjectId> entityIds,
            string baseGroupName,
            string description)
        {
            if (db == null || tr == null || entityIds == null || entityIds.Count <= 1) return;
            try
            {
                DBDictionary groupDict = (DBDictionary)tr.GetObject(db.GroupDictionaryId, OpenMode.ForWrite);
                string safeName = SanitizeGroupName(baseGroupName);
                if (groupDict.Contains(safeName))
                {
                    safeName = safeName + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
                }

                var grp = new Group(description ?? safeName, true);
                groupDict.SetAt(safeName, grp);
                tr.AddNewlyCreatedDBObject(grp, true);

                var idCol = new ObjectIdCollection();
                for (int i = 0; i < entityIds.Count; i++)
                {
                    if (!entityIds[i].IsNull) idCol.Add(entityIds[i]);
                }
                if (idCol.Count > 0)
                {
                    grp.Append(idCol);
                }
            }
            catch
            {
                // 编组失败不影响已生成的三维实体提交
            }
        }

        private static string SanitizeGroupName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "SS_PS_GRP";
            var chars = new char[raw.Length];
            int idx = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-')
                    chars[idx++] = c;
                else
                    chars[idx++] = '_';
            }
            string s = new string(chars, 0, idx).Trim('_');
            return string.IsNullOrEmpty(s) ? "SS_PS_GRP" : s;
        }

        // 44. 可变弹簧支吊架 (VS/TD): 弹簧筒 + 顶底法兰 + 内部弹簧环 + 上下吊杆 + 花篮螺母 + 双螺栓管卡
        private static void BuildVariableSpringHanger(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double rodDia = Clamp(input.RodDiameterMm, 12.0, 48.0);
            double totalH = Clamp(input.SpanOrCantileverMm, 600.0, 2600.0);
            double pipeR = pipeOd * 0.5;
            double casingDia = Math.Max(rodDia * 4.8, 120.0);
            double casingR = casingDia * 0.5;
            double casingH = Clamp(totalH * 0.28, 200.0, 420.0);
            double flangeR = casingR + 22.0;
            double flangeT = Math.Max(12.0, input.PlateThicknessMm);

            // 管心位于 Z = 0，弹簧筒位于上方中部
            double casingCenterZ = pipeR + Math.Max(220.0, totalH * 0.48);
            double casingBotZ = casingCenterZ - casingH * 0.5;
            double casingTopZ = casingCenterZ + casingH * 0.5;
            double topAnchorZ = Math.Max(casingTopZ + 220.0, totalH);

            // 1. 圆柱弹簧筒壳体
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, casingCenterZ), casingR, Math.Max(casingR - 8.0, 20.0), casingH), SupportLayerName);

            // 2. 顶/底法兰端盖
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, casingTopZ + flangeT * 0.5), flangeR, flangeT), SupportLayerName);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, casingBotZ - flangeT * 0.5), flangeR, flangeT), SupportLayerName);

            // 3. 荷载刻度指示板与压板
            AddSpec(specs, CreateBoxAt(
                new Point3d(casingR + 8.0, 0, casingCenterZ), 12.0, 32.0, casingH * 0.72), SupportAccentLayerName);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, casingCenterZ), casingR - 10.0, 14.0), SupportAccentLayerName);

            // 4. 上部生根吊杆与顶板
            double topRodStart = casingTopZ + flangeT;
            double topRodLen = Math.Max(120.0, topAnchorZ - topRodStart);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, topRodStart + topRodLen * 0.5), rodDia * 0.5, topRodLen), SupportAccentLayerName);
            AddSpec(specs, CreateBoxAt(
                new Point3d(0, 0, topAnchorZ + flangeT * 0.5), flangeR * 2.2, flangeR * 2.2, flangeT), SupportLayerName);

            // 5. 下部吊杆与调节花篮螺母
            double clampTopZ = pipeR + Math.Max(45.0, rodDia * 2.0);
            double lowerRodLen = Math.Max(80.0, casingBotZ - flangeT - clampTopZ);
            double lowerRodMidZ = clampTopZ + lowerRodLen * 0.5;
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, lowerRodMidZ), rodDia * 0.5, lowerRodLen), SupportAccentLayerName);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, lowerRodMidZ), rodDia * 0.95, Math.Min(90.0, lowerRodLen * 0.5)), SupportLayerName);

            // 6. 底部双螺栓管卡（包覆水平管道，管轴沿 X）
            AddHorizontalPipeClamp(specs, Point3d.Origin, pipeOd, rodDia, clampTopZ);
        }

        // 45. 恒力弹簧支吊架 (PH/LH): 水平弹簧筒 + 框体侧板 + 凸轮杠杆 + 销轴 + 上下吊杆 + 管卡
        private static void BuildConstantSpringHanger(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double rodDia = Clamp(input.RodDiameterMm, 12.0, 48.0);
            double totalH = Clamp(input.SpanOrCantileverMm, 700.0, 2800.0);
            double pipeR = pipeOd * 0.5;
            double plateT = Clamp(input.PlateThicknessMm, 10.0, 24.0);
            double drumDia = Math.Max(rodDia * 5.2, 140.0);
            double drumR = drumDia * 0.5;
            double drumLen = Math.Max(drumDia * 2.2, 320.0);

            double frameCenterZ = pipeR + Math.Max(260.0, totalH * 0.50);
            double frameH = drumDia + 80.0;
            double frameW = drumDia + plateT * 2.0 + 30.0;
            double frameL = drumLen + 140.0;

            // 1. 恒力主弹簧筒（水平布置沿 X）
            Solid3d drum = CreateCylinderAlongAxis(
                new Point3d(-drumLen * 0.35, 0, frameCenterZ),
                new Point3d(drumLen * 0.65, 0, frameCenterZ),
                drumR);
            AddSpec(specs, drum, SupportLayerName);
            AddSpec(specs, CreateCylinderAlongAxis(
                new Point3d(-drumLen * 0.35 - plateT, 0, frameCenterZ),
                new Point3d(-drumLen * 0.35, 0, frameCenterZ),
                drumR + 18.0), SupportLayerName);
            AddSpec(specs, CreateCylinderAlongAxis(
                new Point3d(drumLen * 0.65, 0, frameCenterZ),
                new Point3d(drumLen * 0.65 + plateT, 0, frameCenterZ),
                drumR + 18.0), SupportLayerName);

            // 2. 两侧框架侧板与顶部生根横梁
            double cheekY = frameW * 0.5 - plateT * 0.5;
            AddSpec(specs, CreateBoxAt(new Point3d(0, cheekY, frameCenterZ), frameL, plateT, frameH), SupportLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(0, -cheekY, frameCenterZ), frameL, plateT, frameH), SupportLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, frameCenterZ + frameH * 0.5 + plateT * 0.5), frameL * 0.7, frameW, plateT), SupportLayerName);

            // 3. 凸轮杠杆臂与主销轴
            Point3d pivotPt = new Point3d(-frameL * 0.28, 0, frameCenterZ);
            AddSpec(specs, CreateCylinderAlongAxis(
                new Point3d(pivotPt.X, -frameW * 0.58, pivotPt.Z),
                new Point3d(pivotPt.X, frameW * 0.58, pivotPt.Z),
                Math.Max(14.0, rodDia * 0.7)), SupportAccentLayerName);
            AddSpec(specs, CreateBoxBetween(
                pivotPt,
                new Point3d(0, 0, frameCenterZ - frameH * 0.45),
                Math.Max(40.0, plateT * 2.5),
                plateT * 1.4), SupportAccentLayerName);

            // 4. 上部吊杆与顶板
            double topAnchorZ = Math.Max(frameCenterZ + frameH * 0.5 + 240.0, totalH);
            double topRodStart = frameCenterZ + frameH * 0.5 + plateT;
            double topRodLen = Math.Max(120.0, topAnchorZ - topRodStart);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, topRodStart + topRodLen * 0.5), rodDia * 0.5, topRodLen), SupportAccentLayerName);
            AddSpec(specs, CreateBoxAt(
                new Point3d(0, 0, topAnchorZ + plateT * 0.5), frameW * 1.4, frameW * 1.4, plateT), SupportLayerName);

            // 5. 下部荷载吊杆与双螺栓管卡
            double clampTopZ = pipeR + Math.Max(45.0, rodDia * 2.0);
            double lowerRodTop = frameCenterZ - frameH * 0.45;
            double lowerRodLen = Math.Max(80.0, lowerRodTop - clampTopZ);
            AddSpec(specs, CreateCylinderAt(
                new Point3d(0, 0, clampTopZ + lowerRodLen * 0.5), rodDia * 0.5, lowerRodLen), SupportAccentLayerName);
            AddHorizontalPipeClamp(specs, Point3d.Origin, pipeOd, rodDia, clampTopZ);
        }

        // 46. 导向与限位管架 (J1/J2/J3): 底板 + 管托腹板/弧形托 + 两侧限位挡块(留导向间隙) + 加劲肋 + 地脚螺栓
        private static void BuildGuideStopSupport(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double pipeR = pipeOd * 0.5;
            double shoeH = Clamp(input.SupportHeightMm, 100.0, 350.0);
            double shoeL = Clamp(input.ShoeLengthMm, 220.0, 600.0);
            double t = Clamp(input.PlateThicknessMm, 8.0, 24.0);
            double clearance = Clamp(input.GuideClearanceMm, 2.0, 10.0);

            double shoeBaseW = Math.Max(pipeOd * 0.72, 140.0);
            double stopL = shoeL * 0.72;
            double basePlateW = shoeBaseW + 2.0 * (clearance + t + 75.0);
            double basePlateL = shoeL + 120.0;

            // Z = 0 为支座底面，管心位于 Z = t + shoeH + pipeR
            double pipeCenterZ = t + shoeH + pipeR;

            // 导向挡块须从底板上表面一直升到管道弹簧线（管心），
            // 否则挡块停在 shoeH 高度、与上方的弧形托板脱开，三维图形会呈现"悬空屋顶"。
            double stopH = Math.Max(pipeCenterZ - t, 110.0);

            // 1. 公共底板
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t * 0.5), basePlateL, basePlateW, t), SupportLayerName);

            // 2. 管托底滑板与垂直腹板
            double soleZ = t + t * 0.5;
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, soleZ), shoeL, shoeBaseW, t), SupportLayerName);
            double webH = Math.Max(40.0, shoeH - t);
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t + t + webH * 0.5), shoeL * 0.92, t, webH), SupportLayerName);

            // 3. 弧形管托鞍板（托住管道下半弧）
            AddPipeSaddleCradle(specs, pipeCenterZ, pipeR, shoeL * 0.92, Math.Max(8.0, t * 0.8), SupportLayerName);

            // 4. 两侧导向限位挡块（带单侧间隙 clearance）与背侧三角形/矩形加劲肋
            double stopY = shoeBaseW * 0.5 + clearance + t * 0.5;
            foreach (int sign in new[] { -1, 1 })
            {
                AddSpec(specs, CreateBoxAt(
                    new Point3d(0, sign * stopY, t + stopH * 0.5),
                    stopL, t, stopH), SupportAccentLayerName);

                // 每个挡块背后 2 块加劲肋
                double ribW = 55.0;
                double ribY = sign * (stopY + t * 0.5 + ribW * 0.5);
                foreach (double rx in new[] { -stopL * 0.30, stopL * 0.30 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(rx, ribY, t + stopH * 0.42),
                        t, ribW, stopH * 0.84), SupportAccentLayerName);
                }
            }

            // 5. 四角紧固/锚固螺栓
            AddAnchorBoltsOnBasePlate(specs, basePlateL, basePlateW, t, Math.Max(12, input.BoltDiameterMm), Math.Max(4, input.BoltCount), SupportAccentLayerName);
        }

        // 47. 固定管架 (G1/G2/J8): 重型底板 + 双腹板 + 前后止推板 + 侧向加劲肋 + 重型双管卡
        private static void BuildAnchorFixedSupport(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double pipeR = pipeOd * 0.5;
            double shoeH = Clamp(input.SupportHeightMm, 100.0, 350.0);
            double shoeL = Clamp(input.ShoeLengthMm, 260.0, 650.0);
            double t = Clamp(input.PlateThicknessMm, 10.0, 28.0);
            double pipeCenterZ = t + shoeH + pipeR;

            double webSpacingY = Math.Max(pipeOd * 0.56, 110.0);
            double basePlateL = shoeL + 160.0;
            double basePlateW = Math.Max(pipeOd + 180.0, webSpacingY + 180.0);

            // 1. 重型固定底板
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t * 0.5), basePlateL, basePlateW, t), SupportLayerName);

            // 2. 双纵腹板
            double webH = Math.Max(50.0, shoeH);
            foreach (int sign in new[] { -1, 1 })
            {
                AddSpec(specs, CreateBoxAt(
                    new Point3d(0, sign * webSpacingY * 0.5, t + webH * 0.5),
                    shoeL, t, webH), SupportLayerName);
            }

            // 3. 前后双道轴向止推板（挡住轴向热推力）
            double thrustH = webH + pipeR * 0.55;
            foreach (int sign in new[] { -1, 1 })
            {
                AddSpec(specs, CreateBoxAt(
                    new Point3d(sign * (shoeL * 0.5 + t * 0.5), 0, t + thrustH * 0.5),
                    t, webSpacingY + t * 4.0, thrustH), SupportAccentLayerName);
            }

            // 4. 侧向抗剪加劲肋（左右各 2 块）
            double ribW = (basePlateW - webSpacingY) * 0.35;
            foreach (int signY in new[] { -1, 1 })
            {
                foreach (double rx in new[] { -shoeL * 0.32, shoeL * 0.32 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(rx, signY * (webSpacingY * 0.5 + t * 0.5 + ribW * 0.5), t + webH * 0.45),
                        t, ribW, webH * 0.9), SupportLayerName);
                }
            }

            // 5. 弧形鞍板与双道重型抱箍
            AddPipeSaddleCradle(specs, pipeCenterZ, pipeR, shoeL, t, SupportLayerName);
            foreach (double cx in new[] { -shoeL * 0.30, shoeL * 0.30 })
            {
                AddHorizontalPipeClamp(specs, new Point3d(cx, 0, pipeCenterZ), pipeOd, Math.Max(14.0, input.BoltDiameterMm), pipeCenterZ + pipeR + 25.0);
            }

            // 6. 生根锚栓
            AddAnchorBoltsOnBasePlate(specs, basePlateL, basePlateW, t, Math.Max(16, input.BoltDiameterMm), Math.Max(4, input.BoltCount), SupportAccentLayerName);
        }

        // 48. 聚四氟乙烯低摩擦滑动管托 (E1/E2): 下不锈钢滑板 + PTFE 滑片 + 上滑板 + 腹板 + 加劲肋 + 弧形托板
        private static void BuildSlidingPtfeShoe(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double pipeR = pipeOd * 0.5;
            double shoeH = Clamp(input.SupportHeightMm, 100.0, 350.0);
            double shoeL = Clamp(input.ShoeLengthMm, 260.0, 650.0);
            double t = Clamp(input.PlateThicknessMm, 8.0, 22.0);
            double ptfeT = 5.0;
            double ssPlateT = 4.0;
            double dispX = Math.Abs(input.ThermalDispXMm);

            double lowerPlateL = shoeL + Math.Max(120.0, dispX * 2.0);
            double lowerPlateW = Math.Max(pipeOd * 0.85, 180.0);
            double upperPlateW = Math.Max(pipeOd * 0.65, 130.0);

            // 1. 下部底板 + 镜面不锈钢滑板
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t * 0.5), lowerPlateL, lowerPlateW, t), SupportLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t + ssPlateT * 0.5), lowerPlateL * 0.94, lowerPlateW * 0.90, ssPlateT), SupportAccentLayerName);

            // 2. PTFE 聚四氟乙烯低摩擦滑片（位于上滑板底面）
            double ptfeZ = t + ssPlateT + ptfeT * 0.5;
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, ptfeZ), shoeL * 0.92, upperPlateW * 0.92, ptfeT), SupportAccentLayerName);

            // 3. 上部滑动底板
            double upperZ = t + ssPlateT + ptfeT + t * 0.5;
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, upperZ), shoeL, upperPlateW, t), SupportLayerName);

            // 4. 管托纵腹板（大管径采用双腹板，小管径采用单腹板）
            double webBotZ = t + ssPlateT + ptfeT + t;
            double webH = Math.Max(45.0, shoeH - t - ptfeT - ssPlateT);
            double pipeCenterZ = webBotZ + webH + pipeR;

            if (pipeOd >= 250.0)
            {
                double wy = upperPlateW * 0.30;
                AddSpec(specs, CreateBoxAt(new Point3d(0, -wy, webBotZ + webH * 0.5), shoeL * 0.95, t, webH), SupportLayerName);
                AddSpec(specs, CreateBoxAt(new Point3d(0, wy, webBotZ + webH * 0.5), shoeL * 0.95, t, webH), SupportLayerName);
            }
            else
            {
                AddSpec(specs, CreateBoxAt(new Point3d(0, 0, webBotZ + webH * 0.5), shoeL * 0.95, t, webH), SupportLayerName);
                // 横向加劲肋
                foreach (double rx in new[] { -shoeL * 0.35, 0.0, shoeL * 0.35 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(rx, 0, webBotZ + webH * 0.45),
                        t, upperPlateW * 0.85, webH * 0.90), SupportLayerName);
                }
            }

            // 5. 弧形托板
            AddPipeSaddleCradle(specs, pipeCenterZ, pipeR, shoeL * 0.95, Math.Max(8.0, t * 0.8), SupportLayerName);
        }

        // 49. 深冷/保冷 PIR 保冷管托 (E6/E7): 双半圆 PIR 保冷块 + 外钢壳 + 双道管卡 + 下部钢托座
        private static void BuildCryogenicInsulatedSupport(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double pipeR = pipeOd * 0.5;
            double insulT = Clamp(input.InsulationThicknessMm, 60.0, 220.0);
            double pirOuterR = pipeR + insulT;
            double shellT = Math.Max(4.0, Math.Min(10.0, input.PlateThicknessMm * 0.5));
            double shellOuterR = pirOuterR + shellT;
            double shoeL = Clamp(input.ShoeLengthMm, 300.0, 700.0);
            double shoeH = Clamp(input.SupportHeightMm, 100.0, 300.0);
            double t = Clamp(input.PlateThicknessMm, 10.0, 22.0);

            double baseW = Math.Max(shellOuterR * 1.35, 220.0);
            double pipeCenterZ = t + shoeH + shellOuterR;

            // 1. 下部钢支座底板与双腹板
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, t * 0.5), shoeL + 60.0, baseW, t), SupportLayerName);
            double webY = baseW * 0.32;
            AddSpec(specs, CreateBoxAt(new Point3d(0, -webY, t + shoeH * 0.5), shoeL, t, shoeH), SupportLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(0, webY, t + shoeH * 0.5), shoeL, t, shoeH), SupportLayerName);

            // 2. 上、下双半圆高密度 PIR 保冷块（沿 X 轴放置，上下留 4mm 装配缝隙）
            AddHorizontalHalfPipeShell(specs, pipeCenterZ, pipeR, pirOuterR, shoeL, true, SupportAccentLayerName);
            AddHorizontalHalfPipeShell(specs, pipeCenterZ, pipeR, pirOuterR, shoeL, false, SupportAccentLayerName);

            // 3. 外层防潮保护钢壳（上下两半）
            AddHorizontalHalfPipeShell(specs, pipeCenterZ, pirOuterR + 1.0, shellOuterR, shoeL * 0.98, true, SupportLayerName);
            AddHorizontalHalfPipeShell(specs, pipeCenterZ, pirOuterR + 1.0, shellOuterR, shoeL * 0.98, false, SupportLayerName);

            // 4. 双道重型紧固管卡（套在钢壳外径上）
            foreach (double cx in new[] { -shoeL * 0.32, shoeL * 0.32 })
            {
                AddHorizontalPipeClamp(specs, new Point3d(cx, 0, pipeCenterZ), shellOuterR * 2.0, Math.Max(14.0, input.BoltDiameterMm), pipeCenterZ + shellOuterR + 28.0);
            }
        }

        // 50. 立管承重管夹支架 (F1/F4): 沿 +Z 立管双抱箍 + 双侧加长支承臂 + 4 块焊接剪力耳板 + 紧固螺栓
        private static void BuildRiserClampSupport(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double pipeR = pipeOd * 0.5;
            double t = Clamp(input.PlateThicknessMm, 10.0, 24.0);
            double bandH = Clamp(Math.Max(pipeOd * 0.28, 60.0), 50.0, 140.0);
            double armHalfLen = Math.Max(input.SpanOrCantileverMm * 0.5, pipeR + 240.0);
            double boltDia = Math.Max(16.0, input.BoltDiameterMm);

            // 1. 立管双半圆抱箍（轴线沿 Z，中心在 Z = 0）
            AddSpec(specs, CreateHollowCylinderAt(
                Point3d.Origin, pipeR + t, pipeR, bandH), SupportLayerName);

            // 2. 沿 ±X 延伸的双片承重夹臂与紧固螺栓
            double armLen = Math.Max(160.0, armHalfLen - pipeR);
            foreach (int signX in new[] { -1, 1 })
            {
                foreach (int signY in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(signX * (pipeR + armLen * 0.5), signY * (t * 0.8 + 4.0), 0.0),
                        armLen, t, bandH), SupportLayerName);
                }

                // 夹臂紧固双螺栓（沿 Y 方向穿入）
                foreach (double frac in new[] { 0.32, 0.72 })
                {
                    double bx = signX * (pipeR + armLen * frac);
                    AddSpec(specs, CreateCylinderAlongAxis(
                        new Point3d(bx, -(t * 2.4 + 12.0), 0.0),
                        new Point3d(bx, t * 2.4 + 12.0, 0.0),
                        boltDia * 0.5), SupportAccentLayerName);
                }

                // 端部支承垫板
                AddSpec(specs, CreateBoxAt(
                    new Point3d(signX * (armHalfLen - 55.0), 0, -bandH * 0.5 - t * 0.5),
                    110.0, Math.Max(90.0, t * 5.0), t), SupportLayerName);
            }

            // 3. 4 块立管焊接剪力耳板（位于抱箍正上方，沿圆周 0°/90°/180°/270° 均布）
            double lugH = Math.Max(80.0, bandH * 1.1);
            double lugOut = Math.Max(45.0, t * 3.5);
            double lugZ = bandH * 0.5 + lugH * 0.5;
            for (int k = 0; k < 4; k++)
            {
                double ang = k * Math.PI * 0.5;
                Solid3d lug = CreateBoxAt(new Point3d(pipeR + lugOut * 0.5, 0, lugZ), lugOut, t, lugH);
                if (lug != null)
                {
                    lug.TransformBy(Matrix3d.Rotation(ang, Vector3d.ZAxis, Point3d.Origin));
                    AddSpec(specs, lug, SupportAccentLayerName);
                }
            }
        }

        // 51. 管道刚性拉撑/防振阻尼支架 (A6/B4): 圆管撑杆 + 两端过渡锥/螺杆 + 双剪耳板 + 销轴 + 管卡与生根底板
        private static void BuildSwayBraceSnubber(List<SolidSpec> specs, PipeSupportDesignInput input, double pipeOd)
        {
            double braceLen = Clamp(input.BraceLengthMm, 500.0, 3200.0);
            double braceOd = Clamp(input.BracePipeOdMm, 33.7, 168.3);
            double braceWall = Clamp(input.BracePipeWallMm, 3.0, braceOd * 0.25);
            double pinDia = Clamp(input.PinDiameterMm, 14.0, 48.0);
            double t = Clamp(input.PlateThicknessMm, 10.0, 24.0);
            double pipeR = pipeOd * 0.5;

            double pin1X = pipeR + 65.0;
            double pin2X = pin1X + braceLen;
            double tubeStartX = pin1X + 95.0;
            double tubeEndX = pin2X - 95.0;

            // 1. 管道端单抱箍（管轴沿 Y，拉撑沿 +X 拉住管道）
            AddSpec(specs, CreateHollowCylinderAlongAxis(
                new Point3d(0, -35.0, 0), new Point3d(0, 35.0, 0), pipeR + t, pipeR), SupportLayerName);

            // 2. 主圆管撑杆（中空钢管）
            AddSpec(specs, CreateHollowCylinderAlongAxis(
                new Point3d(tubeStartX, 0, 0), new Point3d(tubeEndX, 0, 0),
                braceOd * 0.5, Math.Max(4.0, braceOd * 0.5 - braceWall)), SupportLayerName);

            // 3. 两端调节螺纹杆与双剪销轴耳板
            foreach (int endIdx in new[] { 0, 1 })
            {
                double pinX = endIdx == 0 ? pin1X : pin2X;
                double rodFrom = endIdx == 0 ? pinX : tubeEndX;
                double rodTo = endIdx == 0 ? tubeStartX : pinX;
                AddSpec(specs, CreateCylinderAlongAxis(
                    new Point3d(rodFrom, 0, 0), new Point3d(rodTo, 0, 0), pinDia * 0.55), SupportAccentLayerName);

                // 双剪耳板（Y 两侧各一片）
                double earL = Math.Max(80.0, pinDia * 3.4);
                double earH = Math.Max(60.0, pinDia * 2.6);
                foreach (int signY in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(pinX, signY * (t + 4.0), 0),
                        earL, t, earH), SupportLayerName);
                }

                // 圆柱销轴（沿 Y 穿过双耳板）
                AddSpec(specs, CreateCylinderAlongAxis(
                    new Point3d(pinX, -(t * 2.2 + 12.0), 0),
                    new Point3d(pinX, t * 2.2 + 12.0, 0),
                    pinDia * 0.5), SupportAccentLayerName);
            }

            // 4. 结构生根端底板与螺栓
            double plateX = pin2X + 55.0;
            double plateSize = Math.Max(160.0, pinDia * 6.5);
            AddSpec(specs, CreateBoxAt(new Point3d(plateX, 0, 0), t, plateSize, plateSize), SupportLayerName);
            foreach (int sy in new[] { -1, 1 })
            {
                foreach (int sz in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateCylinderAlongAxis(
                        new Point3d(plateX - t, sy * plateSize * 0.34, sz * plateSize * 0.34),
                        new Point3d(plateX + t * 2.0, sy * plateSize * 0.34, sz * plateSize * 0.34),
                        Math.Max(8.0, input.BoltDiameterMm * 0.5)), SupportAccentLayerName);
                }
            }
        }

        // =========================================================================
        // 二、8 类新增特种与工业参数化构件三维 Solid3d 构建（ID 52–59）
        // =========================================================================

        /// <summary>
        /// 为新增 8 类特种与工业参数化构件（ID 52–59）生成真实比例三维 Solid3d 实体，并附加 STEEL_EXT_COMP XData 元数据。
        /// </summary>
        public static List<ObjectId> BuildParametricComponent3D(
            Database db,
            Transaction tr,
            BlockTableRecord ms,
            Point3d origin,
            ParametricComponentDesignInput input,
            ParametricComponentResult result = null)
        {
            if (db == null) throw new ArgumentNullException(nameof(db));
            if (tr == null) throw new ArgumentNullException(nameof(tr));
            if (ms == null) throw new ArgumentNullException(nameof(ms));
            if (input == null) throw new ArgumentNullException(nameof(input));

            EnsureLayerExists(db, tr, ComponentLayerName, ComponentLayerColorIndex);
            EnsureLayerExists(db, tr, ComponentAccentLayerName, ComponentAccentColorIndex);
            EnsureRegAppExists(db, tr, ExtendedComponentXDataAppName);

            var specs = new List<SolidSpec>();

            switch (input.ComponentType)
            {
                case ParametricStructureType.SpaceGridTruss:
                    BuildSpaceGridTruss(specs, input);
                    break;
                case ParametricStructureType.BoxGirderBeam:
                    BuildBoxGirderBeam(specs, input);
                    break;
                case ParametricStructureType.LatticeLacedColumn:
                    BuildLatticeLacedColumn(specs, input);
                    break;
                case ParametricStructureType.PurlinGirtSystem:
                    BuildPurlinGirtSystem(specs, input);
                    break;
                case ParametricStructureType.MonorailHoistBeam:
                    BuildMonorailHoistBeam(specs, input);
                    break;
                case ParametricStructureType.SteelChimneyStack:
                    BuildSteelChimneyStack(specs, input);
                    break;
                case ParametricStructureType.EquipmentSkidBase:
                    BuildEquipmentSkidBase(specs, input);
                    break;
                case ParametricStructureType.SteelSiloHopper:
                    BuildSteelSiloHopper(specs, input);
                    break;
                default:
                    if (BuildRound3ExtendedComponent(specs, input))
                        break;
                    return new List<ObjectId>();
            }

            Matrix3d shift = Matrix3d.Displacement(origin - Point3d.Origin);
            string compId = string.IsNullOrWhiteSpace(input.ComponentId) ? "GJ-01" : input.ComponentId.Trim();
            string compName = string.IsNullOrWhiteSpace(input.ComponentName) ? input.ComponentType.ToString() : input.ComponentName.Trim();
            string code = result != null && !string.IsNullOrWhiteSpace(result.GoverningCode)
                ? result.GoverningCode.Trim()
                : "GB 50017-2017";
            double weightKg = result != null ? result.TotalWeightKg : 0.0;
            double maxEta = result != null ? result.MaxUtilizationRatio : 0.0;

            var createdIds = new List<ObjectId>();
            for (int i = 0; i < specs.Count; i++)
            {
                SolidSpec spec = specs[i];
                if (spec == null || spec.Solid == null) continue;

                Solid3d solid = spec.Solid;
                solid.TransformBy(shift);
                solid.Layer = string.IsNullOrEmpty(spec.LayerName) ? ComponentLayerName : spec.LayerName;
                solid.ColorIndex = 256; // ByLayer

                ObjectId id = ms.AppendEntity(solid);
                tr.AddNewlyCreatedDBObject(solid, true);
                AttachExtendedComponentXData(solid, compId, input.ComponentType, compName, code, weightKg, maxEta);
                if (!id.IsNull) createdIds.Add(id);
            }

            return createdIds;
        }

        // 52. 正放四角锥空间网架单元 (JGJ 7-2010): 上弦管网 + 下弦管网 + 四角锥斜腹杆 + 焊接/螺栓球节点
        private static void BuildSpaceGridTruss(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double spanX = Clamp(input.SpanMm, 3000.0, 60000.0);
            double spanY = Clamp(input.WidthMm, 3000.0, 48000.0);
            double h = Clamp(input.HeightMm, 600.0, 4500.0);
            int nx = (int)Clamp(input.GridCountX, 2, 12);
            int ny = (int)Clamp(input.GridCountY, 2, 10);
            double dx = spanX / nx;
            double dy = spanY / ny;

            double chordR = Clamp(input.DiameterMm * 0.5, 25.0, 110.0);
            double webR = Math.Max(20.0, chordR * 0.78);
            double ballR = Math.Max(chordR * 2.1, input.UseBoltedBallNode ? 95.0 : 120.0);

            var topNodes = new Point3d[nx + 1, ny + 1];
            for (int ix = 0; ix <= nx; ix++)
            {
                for (int iy = 0; iy <= ny; iy++)
                {
                    topNodes[ix, iy] = new Point3d(ix * dx, iy * dy, h);
                    AddSpec(specs, CreateSphereAt(topNodes[ix, iy], ballR), ComponentAccentLayerName);
                }
            }

            var botNodes = new Point3d[nx, ny];
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iy = 0; iy < ny; iy++)
                {
                    botNodes[ix, iy] = new Point3d((ix + 0.5) * dx, (iy + 0.5) * dy, 0.0);
                    AddSpec(specs, CreateSphereAt(botNodes[ix, iy], ballR), ComponentAccentLayerName);
                }
            }

            // 上弦杆（X 向与 Y 向）
            for (int ix = 0; ix <= nx; ix++)
            {
                for (int iy = 0; iy <= ny; iy++)
                {
                    if (ix < nx)
                        AddSpec(specs, CreateCylinderAlongAxis(topNodes[ix, iy], topNodes[ix + 1, iy], chordR), ComponentLayerName);
                    if (iy < ny)
                        AddSpec(specs, CreateCylinderAlongAxis(topNodes[ix, iy], topNodes[ix, iy + 1], chordR), ComponentLayerName);
                }
            }

            // 下弦杆（X 向与 Y 向）与四角锥斜腹杆
            for (int ix = 0; ix < nx; ix++)
            {
                for (int iy = 0; iy < ny; iy++)
                {
                    Point3d bPt = botNodes[ix, iy];
                    if (ix < nx - 1)
                        AddSpec(specs, CreateCylinderAlongAxis(bPt, botNodes[ix + 1, iy], chordR), ComponentLayerName);
                    if (iy < ny - 1)
                        AddSpec(specs, CreateCylinderAlongAxis(bPt, botNodes[ix, iy + 1], chordR), ComponentLayerName);

                    AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix, iy], webR), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix + 1, iy], webR), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix, iy + 1], webR), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(bPt, topNodes[ix + 1, iy + 1], webR), ComponentLayerName);
                }
            }
        }

        // 53. 焊接箱形截面主梁 (GB 50017): 上下翼缘板 + 双腹板 + 端承压隔板 + 内部横向加劲隔板
        private static void BuildBoxGirderBeam(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double span = Clamp(input.SpanMm, 2000.0, 45000.0);
            double h = Clamp(input.SectionHeightMm, 250.0, 2600.0);
            double b = Clamp(input.SectionWidthMm, 180.0, 1400.0);
            double tw = Clamp(input.WebThicknessMm, 6.0, 40.0);
            double tf = Clamp(input.FlangeThicknessMm, 8.0, 60.0);
            double webH = Math.Max(80.0, h - 2.0 * tf);
            double overhang = Math.Min(35.0, b * 0.08);
            double webCenterY = Math.Max(tw, (b - 2.0 * overhang - tw) * 0.5);

            // 1. 下翼缘板与上翼缘板（沿 X 从 0 到 span，底面在 Z = 0）
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, tf * 0.5), span, b, tf), ComponentLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, h - tf * 0.5), span, b, tf), ComponentLayerName);

            // 2. 双侧垂直腹板
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, -webCenterY, tf + webH * 0.5), span, tw, webH), ComponentLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, webCenterY, tf + webH * 0.5), span, tw, webH), ComponentLayerName);

            // 3. 端部封口隔板与内部横向加劲隔板
            double clearInnerW = Math.Max(40.0, 2.0 * webCenterY - tw);
            double spacing = Clamp(input.StiffenerSpacingMm, 500.0, 3000.0);
            int panels = Math.Max(2, (int)Math.Round(span / spacing));
            double actualStep = span / panels;
            double diaT = Math.Max(8.0, tw);

            for (int i = 0; i <= panels; i++)
            {
                double x = i == 0 ? diaT * 0.5 : (i == panels ? span - diaT * 0.5 : i * actualStep);
                AddSpec(specs, CreateBoxAt(
                    new Point3d(x, 0, tf + webH * 0.5),
                    diaT, clearInnerW, webH), ComponentAccentLayerName);
            }
        }

        // 54. 双肢格构式缀条柱 (GB 50017): 双肢工字钢柱肢 + 前后两面斜缀条 + 柱脚底板/柱顶盖板/锚栓
        private static void BuildLatticeLacedColumn(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double colH = Clamp(input.SpanMm, 3000.0, 24000.0);
            double limbSpacing = Clamp(input.WidthMm, 260.0, 1600.0);
            double secH = Clamp(input.SectionHeightMm, 120.0, 500.0);
            double secB = Clamp(input.SectionWidthMm, 80.0, 320.0);
            double tw = Clamp(input.WebThicknessMm, 6.0, 24.0);
            double tf = Clamp(input.FlangeThicknessMm, 8.0, 32.0);
            double baseT = Math.Max(20.0, tf * 1.6);

            // 1. 底部柱脚底板与顶部盖板
            double plateX = limbSpacing + secH + 140.0;
            double plateY = secB + 140.0;
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, baseT * 0.5), plateX, plateY, baseT), ComponentLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(0, 0, colH + baseT * 1.5), plateX * 0.92, plateY * 0.92, baseT), ComponentLayerName);

            // 2. 左、右双肢 H 型钢柱肢（沿 +Z）
            double halfS = limbSpacing * 0.5;
            foreach (int signX in new[] { -1, 1 })
            {
                double cx = signX * halfS;
                AddVerticalHLimb(specs, new Point3d(cx, 0, baseT), colH, secH, secB, tw, tf, ComponentLayerName);
            }

            // 3. 前、后两面三角形斜缀条（Warren 布置）与上下端水平缀板
            double panelH = Clamp(input.StiffenerSpacingMm, 350.0, 1600.0);
            int nPanels = Math.Max(3, (int)Math.Round((colH - 300.0) / panelH));
            double stepZ = (colH - 300.0) / nPanels;
            double lacingW = Math.Max(45.0, secB * 0.35);
            double lacingT = Math.Max(8.0, tw);
            double faceY = secB * 0.5 + lacingT * 0.5;

            foreach (int signY in new[] { -1, 1 })
            {
                double y = signY * faceY;
                // 底部与顶部水平缀板
                AddSpec(specs, CreateBoxAt(new Point3d(0, y, baseT + 90.0), limbSpacing, lacingT, 120.0), ComponentAccentLayerName);
                AddSpec(specs, CreateBoxAt(new Point3d(0, y, baseT + colH - 90.0), limbSpacing, lacingT, 120.0), ComponentAccentLayerName);

                for (int i = 0; i < nPanels; i++)
                {
                    double z0 = baseT + 150.0 + i * stepZ;
                    double z1 = z0 + stepZ;
                    bool leftToRight = (i % 2) == 0;
                    Point3d p0 = new Point3d(leftToRight ? -halfS : halfS, y, z0);
                    Point3d p1 = new Point3d(leftToRight ? halfS : -halfS, y, z1);
                    AddSpec(specs, CreateBoxBetween(p0, p1, lacingW, lacingT), ComponentAccentLayerName);
                }
            }

            // 4. 柱脚锚栓
            AddAnchorBoltsOnBasePlate(specs, plateX, plateY, baseT, Math.Max(20, input.AnchorBoltDiameterMm > 0 ? input.AnchorBoltDiameterMm : 24), 4, ComponentAccentLayerName);
        }

        // 55. 冷弯薄壁 C/Z 型钢檩条与拉条系统 (GB 50018): 3 榀坡面卷边 C 型钢檩条 + 跨中/三分点拉条 + 端部隅撑/檩托
        private static void BuildPurlinGirtSystem(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double span = Clamp(input.SpanMm, 2000.0, 12000.0);
            double spacing = Clamp(input.WidthMm, 800.0, 2500.0);
            double h = Clamp(input.SectionHeightMm, 120.0, 350.0);
            double b = Clamp(input.SectionWidthMm, 50.0, 120.0);
            double lip = Clamp(input.LipLengthMm, 12.0, 35.0);
            double t = Clamp(input.WallThicknessMm, 2.0, 6.0);
            double slopeRad = Clamp(input.RoofSlopeDeg, 0.0, 35.0) * Math.PI / 180.0;
            int sagCount = (int)Clamp(input.SagRodCount, 0, 3);
            int purlinCount = 3;

            Matrix3d slopeRot = Matrix3d.Rotation(slopeRad, Vector3d.XAxis, Point3d.Origin);

            // 1. 生成 3 根平行卷边 C 型钢檩条（沿 X 从 0 到 span，沿屋面坡向 Y 间距 spacing）
            for (int i = 0; i < purlinCount; i++)
            {
                double py = i * spacing;
                var localParts = new List<Solid3d>
                {
                    // 腹板
                    CreateBoxAt(new Point3d(span * 0.5, py, h * 0.5), span, t, h),
                    // 上翼缘
                    CreateBoxAt(new Point3d(span * 0.5, py + b * 0.5, h - t * 0.5), span, b, t),
                    // 下翼缘
                    CreateBoxAt(new Point3d(span * 0.5, py + b * 0.5, t * 0.5), span, b, t),
                    // 上卷边
                    CreateBoxAt(new Point3d(span * 0.5, py + b - t * 0.5, h - lip * 0.5), span, t, lip),
                    // 下卷边
                    CreateBoxAt(new Point3d(span * 0.5, py + b - t * 0.5, lip * 0.5), span, t, lip)
                };

                for (int k = 0; k < localParts.Count; k++)
                {
                    if (localParts[k] == null) continue;
                    localParts[k].TransformBy(slopeRot);
                    AddSpec(specs, localParts[k], ComponentLayerName);
                }

                // 两端檩托角钢板
                foreach (double ex in new[] { 40.0, span - 40.0 })
                {
                    Solid3d cleat = CreateBoxAt(new Point3d(ex, py - 25.0, h * 0.45), 60.0, 50.0, h * 0.85);
                    if (cleat != null)
                    {
                        cleat.TransformBy(slopeRot);
                        AddSpec(specs, cleat, ComponentAccentLayerName);
                    }
                }
            }

            // 2. 拉条系统（圆钢拉条沿 Y 连接各檩条腹板中上部）
            double rodR = 7.0;
            for (int s = 1; s <= sagCount; s++)
            {
                double sx = span * s / (sagCount + 1.0);
                Point3d pStart = new Point3d(sx, 0.0, h * 0.65).TransformBy(slopeRot);
                Point3d pEnd = new Point3d(sx, (purlinCount - 1) * spacing, h * 0.65).TransformBy(slopeRot);
                AddSpec(specs, CreateCylinderAlongAxis(pStart, pEnd, rodR), ComponentAccentLayerName);
            }
        }

        // 56. 单轨电动葫芦悬挂工字钢梁: 悬挂工字钢主梁 + 两端防脱轨端挡板 + 腹板加劲肋 + 顶部悬挂吊板
        private static void BuildMonorailHoistBeam(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double span = Clamp(input.SpanMm, 2000.0, 18000.0);
            double h = Clamp(input.SectionHeightMm, 180.0, 650.0);
            double b = Clamp(input.SectionWidthMm, 90.0, 260.0);
            double tw = Clamp(input.WebThicknessMm, 6.0, 20.0);
            double tf = Clamp(input.FlangeThicknessMm, 8.0, 30.0);
            double webH = Math.Max(80.0, h - 2.0 * tf);

            // 1. 工字钢主梁（沿 X 从 0 到 span）
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, tf * 0.5), span, b, tf), ComponentLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, h - tf * 0.5), span, b, tf), ComponentLayerName);
            AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, tf + webH * 0.5), span, tw, webH), ComponentLayerName);

            // 2. 两端下翼缘防脱轨端挡板（端止挡器）
            double stopT = Math.Max(14.0, tf);
            double stopH = Math.Max(80.0, h * 0.42);
            foreach (double sx in new[] { stopT * 0.5, span - stopT * 0.5 })
            {
                AddSpec(specs, CreateBoxAt(new Point3d(sx, 0, stopH * 0.5), stopT, b + 40.0, stopH), ComponentAccentLayerName);
            }

            // 3. 支座处与中间腹板双侧加劲肋
            double stiffW = Math.Max(30.0, (b - tw) * 0.45);
            double stiffT = Math.Max(10.0, tw);
            int nSegs = Math.Max(3, (int)Math.Round(span / 2000.0));
            for (int i = 0; i <= nSegs; i++)
            {
                double x = i == 0 ? 180.0 : (i == nSegs ? span - 180.0 : span * i / nSegs);
                foreach (int signY in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateBoxAt(
                        new Point3d(x, signY * (tw * 0.5 + stiffW * 0.5), tf + webH * 0.5),
                        stiffT, stiffW, webH), ComponentLayerName);
                }
            }

            // 4. 两端顶部悬挂吊板与吊杆
            foreach (double hx in new[] { 180.0, span - 180.0 })
            {
                AddSpec(specs, CreateBoxAt(new Point3d(hx, 0, h + 10.0), 220.0, b + 80.0, 20.0), ComponentAccentLayerName);
                foreach (int signY in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateCylinderAt(
                        new Point3d(hx, signY * (b * 0.5 + 18.0), h + 150.0), 12.0, 280.0), ComponentAccentLayerName);
                }
            }
        }

        // 57. 自立式工业钢烟囱/火炬塔筒 (GB 50051): 中空圆筒壳 + 顶部抗风加强环 + 底部基础环板 + 径向加劲肋 + 地脚锚栓
        private static void BuildSteelChimneyStack(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double totalH = Clamp(input.SpanMm, 6000.0, 60000.0);
            double outerD = Clamp(input.DiameterMm, 600.0, 5000.0);
            double wallT = Clamp(input.WallThicknessMm, 6.0, 32.0);
            double outerR = outerD * 0.5;
            double innerR = Math.Max(outerR - wallT, 100.0);
            double baseRingW = Clamp(input.BaseRingWidthMm, 150.0, 600.0);
            double baseRingT = Clamp(input.BaseRingThicknessMm, 16.0, 60.0);
            int boltCount = (int)Clamp(input.AnchorBoltCount, 8, 36);
            double boltDia = Clamp(input.AnchorBoltDiameterMm, 20.0, 64.0);

            // 1. 底部基础环板（Z = 0 ~ baseRingT）
            double ringOuterR = outerR + baseRingW * 0.72;
            double ringInnerR = Math.Max(80.0, innerR - baseRingW * 0.28);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, baseRingT * 0.5), ringOuterR, ringInnerR, baseRingT), ComponentLayerName);

            // 2. 自立式钢烟囱主圆筒壳
            double shellH = Math.Max(1000.0, totalH - baseRingT);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, baseRingT + shellH * 0.5), outerR, innerR, shellH), ComponentLayerName);

            // 3. 顶部抗风加强环（及中部 1~2 道加劲环）
            double windRingW = Math.Max(80.0, outerD * 0.06);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, totalH - 120.0), outerR + windRingW, outerR - 2.0, 16.0), ComponentAccentLayerName);
            if (totalH >= 15000.0)
            {
                AddSpec(specs, CreateHollowCylinderAt(
                    new Point3d(0, 0, totalH * 0.55), outerR + windRingW * 0.85, outerR - 2.0, 14.0), ComponentAccentLayerName);
            }

            // 4. 底部锚栓座环、径向加劲肋与地脚锚栓
            double ribH = Math.Max(320.0, baseRingW * 1.45);
            double ribW = Math.Max(60.0, ringOuterR - outerR - 10.0);
            double ribT = Math.Max(12.0, wallT * 1.1);
            double boltPitchR = outerR + (ringOuterR - outerR) * 0.55;

            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, baseRingT + ribH + 10.0), ringOuterR, outerR - 2.0, 20.0), ComponentLayerName);

            for (int i = 0; i < boltCount; i++)
            {
                double ang = 2.0 * Math.PI * i / boltCount;
                double ribAng = ang + Math.PI / boltCount;

                // 径向加劲肋
                Solid3d rib = CreateBoxAt(new Point3d(outerR + ribW * 0.5, 0, baseRingT + ribH * 0.5), ribW, ribT, ribH);
                if (rib != null)
                {
                    rib.TransformBy(Matrix3d.Rotation(ribAng, Vector3d.ZAxis, Point3d.Origin));
                    AddSpec(specs, rib, ComponentAccentLayerName);
                }

                // 地脚锚栓
                double bx = boltPitchR * Math.Cos(ang);
                double by = boltPitchR * Math.Sin(ang);
                AddSpec(specs, CreateCylinderAt(
                    new Point3d(bx, by, baseRingT + ribH * 0.55), boltDia * 0.5, ribH + 140.0), ComponentAccentLayerName);
            }
        }

        // 58. 工业撬装设备钢结构底座/撬块 (SH/T 3070): 双纵主梁 + 横向次梁 + 顶花纹/铺板 + 四点起吊吊耳与销轴
        private static void BuildEquipmentSkidBase(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double len = Clamp(input.SpanMm, 2000.0, 18000.0);
            double wid = Clamp(input.WidthMm, 1200.0, 6000.0);
            double h = Clamp(input.SectionHeightMm, 160.0, 600.0);
            double b = Clamp(input.SectionWidthMm, 100.0, 300.0);
            double tw = Clamp(input.WebThicknessMm, 6.0, 20.0);
            double tf = Clamp(input.FlangeThicknessMm, 8.0, 28.0);
            double deckT = 10.0;
            int crossCount = (int)Clamp(input.GridCountY, 3, 12);
            double cantL = Clamp(input.CantileverLengthMm, 250.0, len * 0.25);

            // 1. 两侧纵向主工字梁（沿 X，位于 Y = ±(wid - b)/2）
            double mainY = Math.Max(b, (wid - b) * 0.5);
            foreach (int signY in new[] { -1, 1 })
            {
                AddHorizontalHBeamAlongX(specs, new Point3d(0, signY * mainY, 0), len, h, b, tw, tf, ComponentLayerName);
            }

            // 2. 横向主/次横梁（沿 Y，两端及中间均布）
            double clearY = Math.Max(200.0, 2.0 * mainY - b);
            double subH = Math.Max(120.0, h * 0.85);
            double subB = Math.Max(80.0, b * 0.80);
            for (int i = 0; i < crossCount; i++)
            {
                double x = (crossCount == 1) ? len * 0.5 : (subB * 0.5 + (len - subB) * i / (crossCount - 1.0));
                AddHorizontalHBeamAlongY(specs, new Point3d(x, -clearY * 0.5, h - subH), clearY, subH, subB, tw, tf, ComponentLayerName);
            }

            // 3. 顶部满铺钢板
            AddSpec(specs, CreateBoxAt(new Point3d(len * 0.5, 0, h + deckT * 0.5), len, wid, deckT), ComponentLayerName);

            // 4. 四点起吊重型吊耳（位于主梁两侧，距端部 cantL）
            double lugT = Clamp(input.LiftingLugThicknessMm, 14.0, 40.0);
            double pinDia = Clamp(input.LiftingPinDiameterMm, 20.0, 70.0);
            double lugH = Math.Max(140.0, pinDia * 3.8);
            double lugL = Math.Max(160.0, pinDia * 4.2);

            foreach (double lx in new[] { cantL, len - cantL })
            {
                foreach (int signY in new[] { -1, 1 })
                {
                    double ly = signY * (wid * 0.5 + lugT * 0.5);
                    AddSpec(specs, CreateBoxAt(new Point3d(lx, ly, h + deckT + lugH * 0.35), lugL, lugT, lugH), ComponentAccentLayerName);
                    // 销轴加强补强板与销轴示意
                    AddSpec(specs, CreateCylinderAlongAxis(
                        new Point3d(lx, ly - lugT * 1.2, h + deckT + lugH * 0.55),
                        new Point3d(lx, ly + lugT * 1.2, h + deckT + lugH * 0.55),
                        pinDia * 0.5), ComponentAccentLayerName);
                }
            }
        }

        // 59. 圆形钢筒仓与锥形漏斗 (GB 50077): 直筒仓壁 + 锥形漏斗 + 顶锥盖 + 过渡环梁 + 6/8 根支腿与底板
        private static void BuildSteelSiloHopper(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            double dia = Clamp(input.DiameterMm, 1800.0, 14000.0);
            double cylH = Clamp(input.HeightMm, 2500.0, 24000.0);
            double wallT = Clamp(input.WallThicknessMm, 6.0, 24.0);
            double hopperH = Clamp(input.HopperHeightMm, 1200.0, 8000.0);
            double outletD = Clamp(input.HopperOutletDiameterMm, 250.0, dia * 0.45);

            double outerR = dia * 0.5;
            double innerR = Math.Max(outerR - wallT, 100.0);
            double outletR = outletD * 0.5;
            double outletClearanceZ = Math.Max(1200.0, hopperH * 0.35);
            double ringBeamZ = outletClearanceZ + hopperH;

            // 1. 圆柱直筒仓壁（Z = ringBeamZ ~ ringBeamZ + cylH）
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, ringBeamZ + cylH * 0.5), outerR, innerR, cylH), ComponentLayerName);

            // 2. 顶部低坡锥形仓顶盖
            double roofH = Math.Max(450.0, outerR * 0.25);
            AddSpec(specs, CreateHollowFrustumAt(
                new Point3d(0, 0, ringBeamZ + cylH + roofH * 0.5),
                outerR + 80.0, Math.Max(200.0, outletR * 0.6), roofH, Math.Max(6.0, wallT)), ComponentLayerName);

            // 3. 底部锥形漏斗（Z = outletClearanceZ ~ ringBeamZ，倒锥：下小上大）
            AddSpec(specs, CreateHollowFrustumAt(
                new Point3d(0, 0, outletClearanceZ + hopperH * 0.5),
                outletR, outerR, hopperH, Math.Max(8.0, wallT + 2.0)), ComponentLayerName);

            // 4. 下料口法兰环
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, outletClearanceZ - 12.0), outletR + 85.0, Math.Max(40.0, outletR - wallT), 24.0), ComponentAccentLayerName);

            // 5. 仓壁-漏斗过渡环梁（双翼缘环板）
            double ringW = Math.Max(220.0, dia * 0.055);
            double ringH = Math.Max(300.0, dia * 0.065);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, ringBeamZ + ringH * 0.5), outerR + ringW, outerR - 4.0, 20.0), ComponentAccentLayerName);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, ringBeamZ - ringH * 0.5), outerR + ringW, outerR - 4.0, 20.0), ComponentAccentLayerName);
            AddSpec(specs, CreateHollowCylinderAt(
                new Point3d(0, 0, ringBeamZ), outerR + ringW, outerR + ringW - 16.0, ringH), ComponentAccentLayerName);

            // 6. 均布圆管支腿柱（Z = 0 ~ ringBeamZ）与柱脚底板
            int legCount = dia >= 5000.0 ? 8 : 6;
            double legR = Clamp(dia * 0.025, 80.0, 200.0);
            double legOrbitR = outerR + ringW * 0.55;
            double legH = Math.Max(1000.0, ringBeamZ - ringH * 0.5);
            double basePlateT = 24.0;
            double basePlateS = legR * 3.4;

            for (int i = 0; i < legCount; i++)
            {
                double ang = 2.0 * Math.PI * i / legCount;
                double lx = legOrbitR * Math.Cos(ang);
                double ly = legOrbitR * Math.Sin(ang);

                AddSpec(specs, CreateCylinderAt(
                    new Point3d(lx, ly, basePlateT + (legH - basePlateT) * 0.5),
                    legR, Math.Max(200.0, legH - basePlateT)), ComponentLayerName);
                AddSpec(specs, CreateBoxAt(
                    new Point3d(lx, ly, basePlateT * 0.5),
                    basePlateS, basePlateS, basePlateT), ComponentAccentLayerName);
            }
        }

        // =========================================================================
        // 二(续)、Round 3 扩展 37 类参数化构件三维 Solid3d 构建 (ID 79..115)
        // =========================================================================

        private static bool BuildRound3ExtendedComponent(List<SolidSpec> specs, ParametricComponentDesignInput input)
        {
            int code = (int)input.ComponentType;
            if (code < (int)ParametricStructureType.SingleSlopePortalFrame ||
                code > (int)ParametricStructureType.SteelBoxGirderBridgeStreamlined)
                return false;

            double span = Clamp(input.SpanMm > 100 ? input.SpanMm : 9000.0, 500.0, 80000.0);
            double width = Clamp(input.WidthMm > 50 ? input.WidthMm : 4500.0, 120.0, 50000.0);
            double height = Clamp(input.HeightMm > 50 ? input.HeightMm : 4500.0, 150.0, 80000.0);
            double secH = Clamp(input.SectionHeightMm > 20 ? input.SectionHeightMm : 350.0, 50.0, 1600.0);
            double secB = Clamp(input.SectionWidthMm > 20 ? input.SectionWidthMm : 180.0, 30.0, 800.0);
            double tw = Clamp(input.WebThicknessMm > 1 ? input.WebThicknessMm : 8.0, 3.0, 40.0);
            double tf = Clamp(input.FlangeThicknessMm > 1 ? input.FlangeThicknessMm : 12.0, 3.0, 60.0);
            double dia = Clamp(input.DiameterMm > 10 ? input.DiameterMm : 219.0, 12.0, 18000.0);
            double wall = Clamp(input.WallThicknessMm > 1 ? input.WallThicknessMm : 8.0, 2.5, 60.0);
            int nx = (int)Clamp(input.GridCountX > 0 ? input.GridCountX : 4, 1, 12);
            int ny = (int)Clamp(input.GridCountY > 0 ? input.GridCountY : 2, 1, 8);

            switch (input.ComponentType)
            {
                case ParametricStructureType.SingleSlopePortalFrame:
                {
                    double hRight = height + Clamp(span * 0.08, 400.0, 2400.0);
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), hRight, secH, secB, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, height), new Point3d(span, 0, hRight), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(0, 0, 12), secH + 140, secB + 140, 24), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span, 0, 12), secH + 140, secB + 140, 24), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.HighLowSpanPortalFrame:
                {
                    double lowSpan = span * 0.45;
                    double lowH = height * 0.72;
                    double ridgeHigh = height + Math.Min(1500.0, (span - lowSpan) * 0.08);
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span - lowSpan, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), lowH, secH * 0.85, secB * 0.85, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, height), new Point3d((span - lowSpan) * 0.5, 0, ridgeHigh), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d((span - lowSpan) * 0.5, 0, ridgeHigh), new Point3d(span - lowSpan, 0, height), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(span - lowSpan, 0, lowH + 300), new Point3d(span, 0, lowH), secB * 0.85, secH * 0.75, Vector3d.ZAxis), ComponentLayerName);
                    return true;
                }
                case ParametricStructureType.CranePortalFrame:
                {
                    double ridge = height + Math.Min(1800.0, span * 0.08);
                    double corbelZ = height * 0.68;
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, height), new Point3d(span * 0.5, 0, ridge), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(span * 0.5, 0, ridge), new Point3d(span, 0, height), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(secH * 0.5 + 350, 0, corbelZ), 700, secB, 420), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span - secH * 0.5 - 350, 0, corbelZ), 700, secB, 420), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.SkylightPortalFrame:
                {
                    double ridge = height + Math.Min(1600.0, span * 0.08);
                    double skyW = span * 0.24;
                    double skyH = Math.Max(900.0, height * 0.18);
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, height), new Point3d(span * 0.5, 0, ridge), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(span * 0.5, 0, ridge), new Point3d(span, 0, height), secB, secH * 0.85, Vector3d.ZAxis), ComponentLayerName);
                    double xL = span * 0.5 - skyW * 0.5, xR = span * 0.5 + skyW * 0.5;
                    double zBase = ridge - (skyW * 0.5) * (ridge - height) / (span * 0.5);
                    AddSpec(specs, CreateBoxBetween(new Point3d(xL, 0, zBase), new Point3d(xL, 0, zBase + skyH), 120, 120), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxBetween(new Point3d(xR, 0, zBase), new Point3d(xR, 0, zBase + skyH), 120, 120), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxBetween(new Point3d(xL, 0, zBase + skyH), new Point3d(span * 0.5, 0, zBase + skyH + 350), 120, 120), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxBetween(new Point3d(span * 0.5, 0, zBase + skyH + 350), new Point3d(xR, 0, zBase + skyH), 120, 120), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.GableEndColumn:
                {
                    AddVerticalHLimb(specs, Point3d.Origin, height, secH, secB, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(0, 0, 10), secH + 120, secB + 120, 20), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(0, 0, height - 10), secH + 60, secB + 60, 16), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.WallGirtBeam:
                {
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, 0, 0), span, Math.Min(secH, 260), Math.Min(secB, 90), Math.Min(tw, 6), Math.Min(tf, 6), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(10, 0, secH * 0.5), 14, 140, Math.Min(secH, 260) + 40), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span - 10, 0, secH * 0.5), 14, 140, Math.Min(secH, 260) + 40), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.RoofHorizontalBracing:
                {
                    double rBar = Clamp(dia * 0.5, 10.0, 32.0);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, 0, 0), new Point3d(span, width, 0), rBar), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, width, 0), new Point3d(span, 0, 0), rBar), ComponentLayerName);
                    AddSpec(specs, CreateSphereAt(new Point3d(span * 0.5, width * 0.5, 0), rBar * 2.2), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.LongitudinalTieStrut:
                {
                    double rOut = Clamp(dia * 0.5, 30.0, 150.0);
                    double rIn = Math.Max(10.0, rOut - wall);
                    AddSpec(specs, CreateHollowCylinderAlongAxis(new Point3d(0, 0, 0), new Point3d(span, 0, 0), rOut, rIn), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(8, 0, 0), 16, rOut * 2.6, rOut * 2.6), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span - 8, 0, 0), 16, rOut * 2.6, rOut * 2.6), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.KneeBraceStrut:
                {
                    double len = Clamp(span, 600.0, 3000.0);
                    double leg = Clamp(secH, 45.0, 125.0);
                    AddSpec(specs, CreateBoxBetween(Point3d.Origin, new Point3d(len * 0.707, 0, len * 0.707), leg, leg), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(Point3d.Origin, 160, 12, 160), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(len * 0.707, 0, len * 0.707), 160, 12, 160), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.SagRodBracing:
                {
                    double rRod = Clamp(dia * 0.5, 6.0, 16.0);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, 0, 0), new Point3d(span, 0, 0), rRod), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, 0, 0), new Point3d(span, width * 0.5, 0), rRod), ComponentLayerName);
                    return true;
                }
                case ParametricStructureType.RoofSteelGutter:
                {
                    double bG = Clamp(width, 200.0, 900.0);
                    double hG = Clamp(height, 120.0, 500.0);
                    double tG = Clamp(wall, 3.0, 12.0);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 0, tG * 0.5), span, bG, tG), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, -bG * 0.5 + tG * 0.5, hG * 0.5), span, tG, hG), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, bG * 0.5 - tG * 0.5, hG * 0.5), span, tG, hG), ComponentLayerName);
                    return true;
                }
                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                {
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), height, secH, secB, tw, tf, ComponentLayerName);
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, 0, height - secH), span, secH, secB, tw, tf, ComponentLayerName);
                    double ecc = input.ComponentType == ParametricStructureType.EccentricBracedFrame ? span * 0.10 : 0.0;
                    Point3d topL = new Point3d(span * 0.5 - ecc, 0, height - secH);
                    Point3d topR = new Point3d(span * 0.5 + ecc, 0, height - secH);
                    AddSpec(specs, CreateBoxBetween(new Point3d(0, 0, 0), topL, secB * 0.7, secB * 0.7), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxBetween(new Point3d(span, 0, 0), topR, secB * 0.7, secB * 0.7), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.CompositeFloorBeam:
                {
                    AddHorizontalHBeamAlongX(specs, Point3d.Origin, span, secH, secB, tw, tf, ComponentLayerName);
                    int studs = (int)Clamp(Math.Floor(span / 450.0), 4, 24);
                    for (int i = 1; i <= studs; i++)
                    {
                        double x = span * i / (studs + 1);
                        AddSpec(specs, CreateCylinderAt(new Point3d(x, -secB * 0.22, secH + 50), 10, 100), ComponentAccentLayerName);
                        AddSpec(specs, CreateCylinderAt(new Point3d(x, secB * 0.22, secH + 50), 10, 100), ComponentAccentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                {
                    int panels = Math.Max(3, nx);
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, 0, 0), span, secH, secB, tw, tf, ComponentLayerName);
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, 0, height - secH), span, secH, secB, tw, tf, ComponentLayerName);
                    double step = span / panels;
                    for (int i = 0; i <= panels; i++)
                    {
                        double x = i * step;
                        AddSpec(specs, CreateBoxBetween(new Point3d(x, 0, secH), new Point3d(x, 0, height - secH), secB * 0.65, secB * 0.65), ComponentLayerName);
                        if (i < panels)
                        {
                            Point3d p0 = (i % 2 == 0) ? new Point3d(x, 0, secH) : new Point3d(x, 0, height - secH);
                            Point3d p1 = (i % 2 == 0) ? new Point3d(x + step, 0, height - secH) : new Point3d(x + step, 0, secH);
                            AddSpec(specs, CreateBoxBetween(p0, p1, secB * 0.6, secB * 0.6), ComponentAccentLayerName);
                        }
                    }
                    return true;
                }
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                {
                    int gx = (int)Clamp(nx, 2, 8);
                    int gy = (int)Clamp(ny, 2, 6);
                    double dx = span / gx, dy = width / gy, hGrid = Clamp(height, 600.0, 3000.0);
                    double rC = Clamp(dia * 0.5, 32.0, 90.0);
                    double rW = Math.Max(22.0, rC * 0.72);
                    for (int ix = 0; ix <= gx; ix++)
                    {
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(ix * dx, 0, hGrid), new Point3d(ix * dx, width, hGrid), rC), ComponentLayerName);
                        if (ix < gx)
                            AddSpec(specs, CreateCylinderAlongAxis(new Point3d((ix + 0.5) * dx, 0.5 * dy, 0), new Point3d((ix + 0.5) * dx, (gy - 0.5) * dy, 0), rC), ComponentLayerName);
                    }
                    for (int iy = 0; iy <= gy; iy++)
                    {
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, iy * dy, hGrid), new Point3d(span, iy * dy, hGrid), rC), ComponentLayerName);
                        if (iy < gy)
                            AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0.5 * dx, (iy + 0.5) * dy, 0), new Point3d((gx - 0.5) * dx, (iy + 0.5) * dy, 0), rC), ComponentLayerName);
                    }
                    for (int ix = 0; ix < gx; ix++)
                    {
                        for (int iy = 0; iy < gy; iy++)
                        {
                            Point3d bot = new Point3d((ix + 0.5) * dx, (iy + 0.5) * dy, 0);
                            AddSpec(specs, CreateSphereAt(bot, rC * 2.1), ComponentAccentLayerName);
                            AddSpec(specs, CreateCylinderAlongAxis(bot, new Point3d(ix * dx, iy * dy, hGrid), rW), ComponentLayerName);
                            AddSpec(specs, CreateCylinderAlongAxis(bot, new Point3d((ix + 1) * dx, (iy + 1) * dy, hGrid), rW), ComponentLayerName);
                        }
                    }
                    return true;
                }
                case ParametricStructureType.SphericalDomeShell:
                {
                    double rDome = span * 0.5;
                    double rise = Clamp(height, rDome * 0.18, rDome * 0.85);
                    int rings = 4, segs = 12;
                    double rTube = Clamp(dia * 0.5, 40.0, 100.0);
                    for (int ir = 1; ir <= rings; ir++)
                    {
                        double frac = (double)ir / rings;
                        double rCur = rDome * frac;
                        double zCur = rise * (1.0 - frac * frac);
                        double fracPrev = (double)(ir - 1) / rings;
                        double rPrev = rDome * fracPrev;
                        double zPrev = rise * (1.0 - fracPrev * fracPrev);
                        for (int s = 0; s < segs; s++)
                        {
                            double a0 = 2.0 * Math.PI * s / segs;
                            double a1 = 2.0 * Math.PI * (s + 1) / segs;
                            Point3d p0 = new Point3d(rCur * Math.Cos(a0), rCur * Math.Sin(a0), zCur);
                            Point3d p1 = new Point3d(rCur * Math.Cos(a1), rCur * Math.Sin(a1), zCur);
                            Point3d pUp = new Point3d(rPrev * Math.Cos(a0), rPrev * Math.Sin(a0), zPrev);
                            AddSpec(specs, CreateCylinderAlongAxis(p0, p1, rTube * 0.85), ComponentLayerName);
                            AddSpec(specs, CreateCylinderAlongAxis(p0, pUp, rTube), ComponentLayerName);
                        }
                    }
                    AddSpec(specs, CreateSphereAt(new Point3d(0, 0, rise), rTube * 2.5), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.BeamStringStructure:
                {
                    int segs = Math.Max(4, nx);
                    double archRise = Clamp(height * 0.45, 500.0, 3500.0);
                    double sag = Clamp(height * 0.55, 500.0, 3500.0);
                    for (int i = 0; i < segs; i++)
                    {
                        double x0 = span * i / segs, x1 = span * (i + 1) / segs;
                        double zTop0 = sag + archRise * Math.Sin(Math.PI * i / segs);
                        double zTop1 = sag + archRise * Math.Sin(Math.PI * (i + 1) / segs);
                        double zBot0 = sag * (1.0 - Math.Sin(Math.PI * i / segs));
                        double zBot1 = sag * (1.0 - Math.Sin(Math.PI * (i + 1) / segs));
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x0, 0, zTop0), new Point3d(x1, 0, zTop1), secB, secH * 0.8, Vector3d.ZAxis), ComponentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, 0, zBot0), new Point3d(x1, 0, zBot1), Clamp(dia * 0.5, 18.0, 40.0)), ComponentAccentLayerName);
                        if (i > 0)
                            AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, 0, zBot0), new Point3d(x0, 0, zTop0), 48.0), ComponentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                {
                    int panels = Math.Max(4, nx);
                    double rChord = Clamp(dia * 0.5, 45.0, 130.0);
                    double rWeb = Math.Max(26.0, rChord * 0.58);
                    double topW = Clamp(width, 800.0, 3600.0);
                    double botW = input.ComponentType == ParametricStructureType.TriangularPipeTruss ? 0.0 : topW * 0.65;
                    double hTr = Clamp(height, 800.0, 3600.0);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, -topW * 0.5, hTr), new Point3d(span, -topW * 0.5, hTr), rChord), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, topW * 0.5, hTr), new Point3d(span, topW * 0.5, hTr), rChord), ComponentLayerName);
                    if (botW < 10.0)
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, 0, 0), new Point3d(span, 0, 0), rChord * 1.1), ComponentLayerName);
                    else
                    {
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, -botW * 0.5, 0), new Point3d(span, -botW * 0.5, 0), rChord), ComponentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, botW * 0.5, 0), new Point3d(span, botW * 0.5, 0), rChord), ComponentLayerName);
                    }
                    double step = span / panels;
                    for (int i = 0; i < panels; i++)
                    {
                        double x0 = i * step, x1 = (i + 1) * step;
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, -botW * 0.5, 0), new Point3d(x1, -topW * 0.5, hTr), rWeb), ComponentAccentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, botW * 0.5, 0), new Point3d(x1, topW * 0.5, hTr), rWeb), ComponentAccentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, -topW * 0.5, hTr), new Point3d(x0, topW * 0.5, hTr), rWeb), ComponentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                {
                    int bays = (int)Clamp(nx, 1, 5);
                    int tiers = (int)Clamp(ny, 2, 5);
                    double bayLen = width / bays;
                    for (int b = 0; b <= bays; b++)
                    {
                        double y = b * bayLen;
                        AddVerticalHLimb(specs, new Point3d(0, y, 0), height, secH, secB, tw, tf, ComponentLayerName);
                        AddVerticalHLimb(specs, new Point3d(span, y, 0), height, secH, secB, tw, tf, ComponentLayerName);
                        for (int t = 1; t <= tiers; t++)
                        {
                            double z = height * t / tiers - secH;
                            AddHorizontalHBeamAlongX(specs, new Point3d(0, y, Math.Max(200, z)), span, secH * 0.85, secB * 0.85, tw, tf, ComponentLayerName);
                        }
                    }
                    for (int t = 1; t <= tiers; t++)
                    {
                        double z = height * t / tiers - secH * 0.85;
                        AddHorizontalHBeamAlongY(specs, new Point3d(0, 0, Math.Max(200, z)), width, secH * 0.75, secB * 0.75, tw, tf, ComponentAccentLayerName);
                        AddHorizontalHBeamAlongY(specs, new Point3d(span, 0, Math.Max(200, z)), width, secH * 0.75, secB * 0.75, tw, tf, ComponentAccentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.StorageTankShell:
                {
                    double rOut = Clamp(dia * 0.5, 1000.0, 12000.0);
                    double rIn = Math.Max(rOut - Math.Max(10.0, wall), rOut * 0.96);
                    AddSpec(specs, CreateHollowCylinderAt(new Point3d(0, 0, height * 0.5), rOut, rIn, height), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, 0, 10), rOut + 80, 20), ComponentAccentLayerName);
                    AddSpec(specs, CreateHollowFrustumAt(
                        new Point3d(0, 0, height + rOut * 0.08),
                        rOut + 40,
                        rOut - 20,
                        Math.Max(300.0, rOut * 0.16),
                        12.0), ComponentLayerName);
                    return true;
                }
                case ParametricStructureType.PipeSaddleSupport:
                {
                    double dPipe = Clamp(dia, 200.0, 3200.0);
                    double bSad = Clamp(width, 200.0, 900.0);
                    double hSad = Clamp(height, 250.0, 1500.0);
                    AddSpec(specs, CreateBoxAt(new Point3d(0, 0, 10), dPipe * 0.9, bSad, 20), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(0, 0, hSad * 0.45), dPipe * 0.85, 16, hSad * 0.85), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(-dPipe * 0.3, 0, hSad * 0.4), 12, bSad * 0.85, hSad * 0.75), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(dPipe * 0.3, 0, hSad * 0.4), 12, bSad * 0.85, hSad * 0.75), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.AFrameSubstationGantry:
                {
                    double rLeg = Clamp(dia * 0.5, 80.0, 220.0);
                    double halfSpread = Clamp(width * 0.5, 700.0, 2200.0);
                    foreach (double xSide in new[] { 0.0, span })
                    {
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(xSide, -halfSpread, 0), new Point3d(xSide, 0, height), rLeg), ComponentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(xSide, halfSpread, 0), new Point3d(xSide, 0, height), rLeg), ComponentLayerName);
                    }
                    double beamZ = height * 0.82;
                    AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, beamZ), new Point3d(span, 0, beamZ), 450, 600, Vector3d.ZAxis), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                {
                    int posts = Math.Max(2, nx);
                    double postStep = span / (posts - 1);
                    for (int i = 0; i < posts; i++)
                    {
                        double x = i * postStep;
                        AddSpec(specs, CreateBoxBetween(new Point3d(x, 0, 0), new Point3d(x, 0, height), 100, 100), ComponentLayerName);
                    }
                    double tiltDz = width * 0.32;
                    AddSpec(specs, CreateBoxBetween(new Point3d(0, 0, height), new Point3d(span, 0, height), 110, 110), ComponentAccentLayerName);
                    for (int i = 0; i < posts; i++)
                    {
                        double x = i * postStep;
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, -width * 0.5, height - tiltDz * 0.5), new Point3d(x, width * 0.5, height + tiltDz * 0.5), 80, 120, Vector3d.ZAxis), ComponentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.WindTurbineTower:
                {
                    double rBot = Clamp(dia * 0.5, 1000.0, 4000.0);
                    double rTop = rBot * 0.62;
                    double tTower = Clamp(wall, 14.0, 60.0);
                    AddSpec(specs, CreateHollowFrustumAt(new Point3d(0, 0, height * 0.5), rBot, rTop, height, tTower), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, 0, 25), rBot + 180, 50), ComponentAccentLayerName);
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, 0, height - 20), rTop + 120, 40), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.EnergyStoragePlatform:
                {
                    AddVerticalHLimb(specs, new Point3d(0, 0, 0), height, secH * 0.7, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, 0, 0), height, secH * 0.7, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(0, width, 0), height, secH * 0.7, secB, tw, tf, ComponentLayerName);
                    AddVerticalHLimb(specs, new Point3d(span, width, 0), height, secH * 0.7, secB, tw, tf, ComponentLayerName);
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, 0, height - secH), span, secH, secB, tw, tf, ComponentLayerName);
                    AddHorizontalHBeamAlongX(specs, new Point3d(0, width, height - secH), span, secH, secB, tw, tf, ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, width * 0.5, height + 6), span, width, 12), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.PedestrianOverpassBridge:
                {
                    double deckZ = height;
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, width * 0.5, deckZ * 0.5), 300, deckZ), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAt(new Point3d(span, width * 0.5, deckZ * 0.5), 300, deckZ), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, width * 0.5, deckZ + 450), span, width, 900), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, 40, deckZ + 1450), span, 60, 1100), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(span * 0.5, width - 40, deckZ + 1450), span, 60, 1100), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.CurtainWallMullionFrame:
                {
                    int cols = Math.Max(2, nx + 1);
                    int rows = Math.Max(2, ny + 1);
                    for (int c = 0; c < cols; c++)
                    {
                        double x = width * c / (cols - 1);
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, 0, 0), new Point3d(x, 0, height), secB, secH, Vector3d.YAxis), ComponentLayerName);
                    }
                    for (int r = 0; r < rows; r++)
                    {
                        double z = height * r / (rows - 1);
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(0, 0, z), new Point3d(width, 0, z), secB * 0.8, secH * 0.6, Vector3d.YAxis), ComponentAccentLayerName);
                    }
                    return true;
                }
                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                {
                    bool isSingle = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeSingleCell;
                    bool isMulti = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeMultiCell;
                    bool isStream = input.ComponentType == ParametricStructureType.SteelBoxGirderBridgeStreamlined;
                    SteelBridgeGeometryHelper.ResolveBoxGirderCellAndWebCount(input.ComponentType, input.GridCountY, out int cellCount, out int webCount);

                    double L = Clamp(input.SpanMm > 1000 ? input.SpanMm : (isStream ? 90000.0 : (isMulti ? 45000.0 : 30000.0)), 6000.0, 180000.0);
                    double W = Clamp(input.WidthMm > 1000 ? input.WidthMm : (isStream ? 28000.0 : (isMulti ? 22000.0 : (isSingle ? 10000.0 : 12000.0))), 4000.0, 42000.0);
                    double H = Clamp(input.SectionHeightMm > 400 ? input.SectionHeightMm : (input.HeightMm > 400 ? input.HeightMm : (isStream ? 3000.0 : (isMulti ? 2000.0 : (isSingle ? 1400.0 : 1800.0)))), 600.0, 5500.0);
                    double defaultBoxRatio = isStream ? 0.78 : (isMulti ? 0.74 : (isSingle ? 0.56 : 0.68));
                    double boxTopW = Clamp(input.SectionWidthMm > 1000 ? input.SectionWidthMm : W * defaultBoxRatio, W * 0.42, W * 0.90);
                    double webT = Clamp(input.WebThicknessMm > 4 ? input.WebThicknessMm : (isMulti || isStream ? 16.0 : 14.0), 8.0, 60.0);
                    double topT = Clamp(input.FlangeThicknessMm > 4 ? input.FlangeThicknessMm : (isSingle ? 16.0 : 18.0), 12.0, 80.0);
                    double botT = Math.Max(12.0, Math.Min(topT, topT - 2.0));
                    double stiffSp = Clamp(input.StiffenerSpacingMm > 500 ? input.StiffenerSpacingMm : (isSingle ? 2000.0 : 2500.0), 1200.0, 6000.0);

                    // 三维预览可视板厚（保留顶/底板厚度差，避免长跨下 16mm 钢板在缩放后过薄）
                    double visTopT = Math.Max(topT * 3.0, H * 0.048);
                    double visBotT = Math.Max(botT * 2.5, H * 0.036);
                    double visWebT = Math.Max(webT * 3.0, Math.Min(120.0, boxTopW * 0.012));

                    double zBear = Math.Max(260.0, H * 0.16);
                    double zBot = zBear;
                    double zTop = zBear + H;
                    double hw = Math.Max(300.0, H - visTopT - visBotT);
                    double yC = W * 0.5;
                    double slopeInset = isStream ? Math.Min(boxTopW * 0.16, H * 0.95) : Math.Min(boxTopW * 0.10, hw / 5.0);
                    double yLTop = (W - boxTopW) * 0.5;
                    double yRTop = W - yLTop;
                    double yLBot = yLTop + slopeInset;
                    double yRBot = yRTop - slopeInset;
                    double botW = Math.Max(1200.0, yRBot - yLBot);

                    // 1) 支座垫板（每端 2~3 支座）
                    double bx0 = Math.Min(1400.0, L * 0.05);
                    double bx1 = L - bx0;
                    int bearingsPerEnd = webCount >= 5 ? 3 : 2;
                    foreach (double bx in new[] { bx0, bx1 })
                    {
                        for (int bi = 0; bi < bearingsPerEnd; bi++)
                        {
                            double by = bearingsPerEnd == 2
                                ? (bi == 0 ? yLBot + 450.0 : yRBot - 450.0)
                                : (yLBot + 450.0 + (botW - 900.0) * bi / (bearingsPerEnd - 1));
                            AddSpec(specs, CreateBoxAt(new Point3d(bx, by, zBear * 0.5), 750, 750, zBear), ComponentAccentLayerName);
                        }
                    }

                    // 2) 顶板（含双侧悬臂）与底板（底板窄于顶板，体现斜腹板/流线型梯形截面）
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, yC, zTop - visTopT * 0.5), L, W, visTopT), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, yC, zBot + visBotT * 0.5), L, botW, visBotT), ComponentLayerName);

                    // 3) 两侧斜外腹板（或流线型风嘴斜底板）+ 内部竖直腹板（严格按箱室数生成）
                    if (isStream)
                    {
                        // 扁平流线型箱梁：两侧风嘴上下斜板（形成尖角气动截面）
                        double zNose = zBot + H * 0.52;
                        double noseThick = Math.Max(visWebT, 70.0);
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, 0.0, zNose), new Point3d(L * 0.5, yLTop * 0.25, zTop - visTopT * 0.5), L, noseThick), ComponentLayerName);
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, 0.0, zNose), new Point3d(L * 0.5, yLBot, zBot + visBotT * 0.5), L, noseThick), ComponentLayerName);
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, W, zNose), new Point3d(L * 0.5, W - yLTop * 0.25, zTop - visTopT * 0.5), L, noseThick), ComponentLayerName);
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, W, zNose), new Point3d(L * 0.5, yRBot, zBot + visBotT * 0.5), L, noseThick), ComponentLayerName);
                        // 流线型箱内竖腹板（webCount 道）
                        for (int w = 0; w < webCount; w++)
                        {
                            double frac = (double)w / (webCount - 1);
                            double wy = yLBot + botW * frac;
                            AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, wy, zBot + visBotT + hw * 0.5), L, visWebT, hw), ComponentLayerName);
                        }
                    }
                    else
                    {
                        // 单室 / 双室 / 多室：两侧 1:5 倾斜外腹板 + (cellCount - 1) 道内部竖腹板
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, yLBot, zBot + visBotT * 0.5), new Point3d(L * 0.5, yLTop, zTop - visTopT * 0.5), L, visWebT), ComponentLayerName);
                        AddSpec(specs, CreateSlopedWebAlongX(new Point3d(L * 0.5, yRBot, zBot + visBotT * 0.5), new Point3d(L * 0.5, yRTop, zTop - visTopT * 0.5), L, visWebT), ComponentLayerName);
                        for (int w = 1; w < webCount - 1; w++)
                        {
                            double frac = (double)w / (webCount - 1);
                            double wy = yLBot + botW * frac;
                            AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, wy, zBot + visBotT + hw * 0.5), L, visWebT, hw), ComponentLayerName);
                        }
                    }

                    // 4) 顶板闭口 U 肋（间距约 700~900mm 缩略可视）与底板纵向加劲肋（通长，在敞口端清晰可见）
                    double ribHTop = Math.Max(180.0, Math.Min(300.0, hw * 0.17));
                    double ribHBot = Math.Max(140.0, Math.Min(220.0, hw * 0.13));
                    int uRibPerCell = Math.Max(2, Math.Min(5, (int)Math.Round((botW / cellCount) / 900.0)));
                    for (int c = 0; c < cellCount; c++)
                    {
                        double cY0 = yLBot + botW * c / cellCount;
                        double cY1 = yLBot + botW * (c + 1) / cellCount;
                        for (int r = 1; r <= uRibPerCell; r++)
                        {
                            double ry = cY0 + (cY1 - cY0) * r / (uRibPerCell + 1);
                            AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, ry, zTop - visTopT - ribHTop * 0.5), L, 110.0, ribHTop), ComponentAccentLayerName);
                            AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, ry, zBot + visBotT + ribHBot * 0.5), L, 55.0, ribHBot), ComponentAccentLayerName);
                        }
                    }

                    // 5) 内部横隔板与双侧悬臂挑檐横肋：
                    // 关键构造：起点 x = 0 保持完全敞口（不放封端隔板），从第 1 道内部横隔板开始布置，
                    // 使端部等轴测预览可以直视箱室数量、内部腹板、顶底板 U 肋与首道内横隔板！
                    int diaphCount = Math.Max(4, Math.Min(16, (int)Math.Round(L / stiffSp)));
                    for (int i = 1; i <= diaphCount; i++)
                    {
                        double x = L * i / diaphCount;
                        // 横隔板中间留人孔过道效果（上下横肋 + 两侧板，不把箱室画成实心块）
                        double dThick = Math.Max(36.0, webT * 2.2);
                        double dH = hw * 0.28;
                        AddSpec(specs, CreateBoxAt(new Point3d(x, yC, zTop - visTopT - dH * 0.5), dThick, botW - 2.0 * visWebT, dH), ComponentAccentLayerName);
                        AddSpec(specs, CreateBoxAt(new Point3d(x, yC, zBot + visBotT + dH * 0.5), dThick, botW - 2.0 * visWebT, dH), ComponentAccentLayerName);
                        // 两侧悬臂挑檐横肋（非流线型时显式绘制悬臂斜撑肋）
                        if (!isStream)
                        {
                            AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, yLTop, zBot + H * 0.42), new Point3d(x, 0.0, zTop - visTopT - 60.0), 48.0, Math.Max(160.0, H * 0.18), Vector3d.ZAxis), ComponentAccentLayerName);
                            AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, yRTop, zBot + H * 0.42), new Point3d(x, W, zTop - visTopT - 60.0), 48.0, Math.Max(160.0, H * 0.18), Vector3d.ZAxis), ComponentAccentLayerName);
                        }
                    }

                    // 6) 起点敞口端剖切边缘加劲框（薄边标记，不遮挡箱室内部）与双侧防撞护栏
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, 160.0, zTop + 300.0), L, 300.0, 600.0), ComponentAccentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W - 160.0, zTop + 300.0), L, 300.0, 600.0), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.SteelTiedArchBridge:
                {
                    double L = Clamp(input.SpanMm > 2000 ? input.SpanMm : 80000.0, 16000.0, 200000.0);
                    double W = Clamp(input.WidthMm > 1000 ? input.WidthMm : 12000.0, 4000.0, 40000.0);
                    double fRise = Clamp(input.HeightMm > 1000 ? input.HeightMm : 16000.0, 2500.0, 45000.0);
                    double archR = Clamp((input.DiameterMm > 100 ? input.DiameterMm : 800.0) * 0.5, 180.0, 1200.0);
                    double tieH = Clamp(input.SectionHeightMm > 200 ? input.SectionHeightMm : 1200.0, 400.0, 2800.0);
                    double tieB = Clamp(input.SectionWidthMm > 150 ? input.SectionWidthMm : 600.0, 250.0, 1600.0);
                    int hangers = (int)Clamp(input.GridCountX > 2 ? input.GridCountX : 17, 5, 25);
                    double zBear = 350.0;
                    double zDeck = zBear + tieH;

                    // 1) 四支座与拱脚锚固节点箱
                    foreach (double xEnd in new[] { 0.0, L })
                    {
                        double xIn = xEnd < L * 0.5 ? 600.0 : L - 600.0;
                        foreach (double ySide in new[] { 0.0, W })
                        {
                            AddSpec(specs, CreateBoxAt(new Point3d(xIn, ySide, zBear * 0.5), 1100, 1100, zBear), ComponentAccentLayerName);
                            AddSpec(specs, CreateBoxAt(new Point3d(xIn, ySide, zBear + tieH * 0.65), 2200, tieB * 1.45, tieH * 1.3), ComponentAccentLayerName);
                        }
                    }

                    // 2) 两侧系杆纵梁（封闭水平推力）
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, 0.0, zBear + tieH * 0.5), L, tieB, tieH), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W, zBear + tieH * 0.5), L, tieB, tieH), ComponentLayerName);

                    // 3) 两片抛物线钢管拱肋（24 段光滑圆管近似）
                    int archSegs = 24;
                    for (int i = 0; i < archSegs; i++)
                    {
                        double u0 = (double)i / archSegs;
                        double u1 = (double)(i + 1) / archSegs;
                        double x0 = L * u0;
                        double x1 = L * u1;
                        double z0 = zDeck + 4.0 * fRise * u0 * (1.0 - u0);
                        double z1 = zDeck + 4.0 * fRise * u1 * (1.0 - u1);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, 0.0, z0), new Point3d(x1, 0.0, z1), archR), ComponentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x0, W, z0), new Point3d(x1, W, z1), archR), ComponentLayerName);
                    }

                    // 4) 竖向吊杆 + 桥面横梁 + 拱顶风撑
                    double hangerR = Clamp(archR * 0.16, 45.0, 110.0);
                    double braceR = Clamp(archR * 0.52, 120.0, 420.0);
                    var bracePts = new List<Point3d>();
                    for (int i = 1; i <= hangers; i++)
                    {
                        double u = (double)i / (hangers + 1);
                        double x = L * u;
                        double zArch = zDeck + 4.0 * fRise * u * (1.0 - u);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x, 0.0, zDeck), new Point3d(x, 0.0, zArch), hangerR), ComponentAccentLayerName);
                        AddSpec(specs, CreateCylinderAlongAxis(new Point3d(x, W, zDeck), new Point3d(x, W, zArch), hangerR), ComponentAccentLayerName);
                        // 桥面横梁
                        AddSpec(specs, CreateBoxAt(new Point3d(x, W * 0.5, zBear + tieH * 0.55), 320, W - tieB, Math.Max(450.0, tieH * 0.65)), ComponentLayerName);

                        if (zArch - zDeck >= Math.Max(5200.0, fRise * 0.52))
                        {
                            bracePts.Add(new Point3d(x, 0.0, zArch));
                        }
                    }

                    // 拱顶横向风撑与 K/X 联结
                    int braceStride = Math.Max(1, bracePts.Count / 5);
                    Point3d? prevBrace = null;
                    for (int i = 0; i < bracePts.Count; i += braceStride)
                    {
                        Point3d pL = bracePts[i];
                        Point3d pR = new Point3d(pL.X, W, pL.Z);
                        AddSpec(specs, CreateCylinderAlongAxis(pL, pR, braceR), ComponentAccentLayerName);
                        if (prevBrace.HasValue)
                        {
                            Point3d prevL = prevBrace.Value;
                            Point3d prevR = new Point3d(prevL.X, W, prevL.Z);
                            AddSpec(specs, CreateCylinderAlongAxis(prevL, pR, braceR * 0.72), ComponentAccentLayerName);
                            AddSpec(specs, CreateCylinderAlongAxis(prevR, pL, braceR * 0.72), ComponentAccentLayerName);
                        }
                        prevBrace = pL;
                    }

                    // 5) 桥面纵梁与桥面板
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.33, zBear + tieH * 0.72), L, 260, Math.Max(360.0, tieH * 0.45)), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.67, zBear + tieH * 0.72), L, 260, Math.Max(360.0, tieH * 0.45)), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.5, zDeck - 70.0), L, W - tieB * 1.1, 140), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.SteelTrussGirderBridge:
                {
                    double L = Clamp(input.SpanMm > 2000 ? input.SpanMm : 60000.0, 12000.0, 160000.0);
                    double W = Clamp(input.WidthMm > 1000 ? input.WidthMm : 10000.0, 4000.0, 36000.0);
                    double H = Clamp(input.HeightMm > 1000 ? input.HeightMm : 8000.0, 2500.0, 20000.0);
                    double chH = Clamp(input.SectionHeightMm > 200 ? input.SectionHeightMm : 600.0, 250.0, 1400.0);
                    double chB = Clamp(input.SectionWidthMm > 150 ? input.SectionWidthMm : 450.0, 200.0, 1100.0);
                    int bays = (int)Clamp(input.GridCountX > 2 ? input.GridCountX : 8, 4, 20);
                    double zBear = 350.0;
                    double zBot = zBear + chH * 0.5;
                    double zTop = zBot + H;

                    // 1) 四支座
                    foreach (double xEnd in new[] { 400.0, L - 400.0 })
                    {
                        AddSpec(specs, CreateBoxAt(new Point3d(xEnd, 0.0, zBear * 0.5), 900, 900, zBear), ComponentAccentLayerName);
                        AddSpec(specs, CreateBoxAt(new Point3d(xEnd, W, zBear * 0.5), 900, 900, zBear), ComponentAccentLayerName);
                    }

                    // 2) 两片主桁上下弦杆
                    foreach (double ySide in new[] { 0.0, W })
                    {
                        AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, ySide, zBot), L, chB, chH), ComponentLayerName);
                        AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, ySide, zTop), L, chB, chH), ComponentLayerName);
                    }

                    // 3) 节间竖杆、斜腹杆、下横梁与上平联横向联结系
                    double webB = chB * 0.78;
                    double webH = chH * 0.78;
                    for (int i = 0; i <= bays; i++)
                    {
                        double x = L * i / bays;
                        foreach (double ySide in new[] { 0.0, W })
                        {
                            AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, ySide, zBot), new Point3d(x, ySide, zTop), webB, webH, Vector3d.XAxis), ComponentLayerName);
                        }
                        // 下横梁 + 上平联横撑
                        AddSpec(specs, CreateBoxAt(new Point3d(x, W * 0.5, zBot), 340, W - chB, chH * 0.95), ComponentLayerName);
                        AddSpec(specs, CreateBoxAt(new Point3d(x, W * 0.5, zTop), 300, W - chB, chH * 0.70), ComponentAccentLayerName);

                        if (i < bays)
                        {
                            double xNext = L * (i + 1) / bays;
                            bool rising = (i % 2 == 0);
                            double zA = rising ? zBot : zTop;
                            double zB = rising ? zTop : zBot;
                            foreach (double ySide in new[] { 0.0, W })
                            {
                                AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, ySide, zA), new Point3d(xNext, ySide, zB), webB * 0.9, webH * 0.9, Vector3d.ZAxis), ComponentLayerName);
                            }
                            // 上平联交叉斜撑
                            AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, 0.0, zTop), new Point3d(xNext, W, zTop), 220, 260, Vector3d.ZAxis), ComponentAccentLayerName);
                            AddSpec(specs, CreateBoxBetweenOriented(new Point3d(x, W, zTop), new Point3d(xNext, 0.0, zTop), 220, 260, Vector3d.ZAxis), ComponentAccentLayerName);
                        }
                    }

                    // 4) 端门架隅撑
                    foreach (double xEnd in new[] { 0.0, L })
                    {
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(xEnd, 0.0, zTop - H * 0.25), new Point3d(xEnd, W * 0.22, zTop), 220, 240, Vector3d.ZAxis), ComponentAccentLayerName);
                        AddSpec(specs, CreateBoxBetweenOriented(new Point3d(xEnd, W, zTop - H * 0.25), new Point3d(xEnd, W * 0.78, zTop), 220, 240, Vector3d.ZAxis), ComponentAccentLayerName);
                    }

                    // 5) 桥面纵梁与桥面板
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.33, zBot + chH * 0.15), L, 260, chH * 0.65), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.67, zBot + chH * 0.15), L, 260, chH * 0.65), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(L * 0.5, W * 0.5, zBot + chH * 0.45), L, W - chB * 1.1, 140), ComponentAccentLayerName);
                    return true;
                }
                case ParametricStructureType.BillboardTrafficPole:
                default:
                {
                    double rPole = Clamp(dia * 0.5, 90.0, 350.0);
                    double armLen = Clamp(span, 2000.0, 12000.0);
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, 0, height * 0.5), rPole, height), ComponentLayerName);
                    AddSpec(specs, CreateCylinderAt(new Point3d(0, 0, 18), rPole + 150, 36), ComponentAccentLayerName);
                    AddSpec(specs, CreateCylinderAlongAxis(new Point3d(0, 0, height * 0.85), new Point3d(armLen, 0, height * 0.85), rPole * 0.65), ComponentLayerName);
                    AddSpec(specs, CreateBoxAt(new Point3d(armLen * 0.65, 0, height * 0.85), armLen * 0.55, 80, Math.Max(900.0, width * 0.6)), ComponentAccentLayerName);
                    return true;
                }
            }
        }

        // =========================================================================
        // 三、通用装配子构件与 ACIS Solid3d 原语工具
        // =========================================================================

        private static void AddHorizontalPipeClamp(
            List<SolidSpec> specs,
            Point3d pipeCenter,
            double pipeOd,
            double boltDia,
            double earTopZ)
        {
            double r = pipeOd * 0.5;
            double bandT = Clamp(pipeOd * 0.04, 6.0, 14.0);
            double bandW = Clamp(pipeOd * 0.22, 32.0, 80.0);
            double earOut = Math.Max(45.0, boltDia * 2.8);

            // 圆环管卡（管轴沿 X）
            AddSpec(specs, CreateHollowCylinderAlongAxis(
                new Point3d(pipeCenter.X - bandW * 0.5, pipeCenter.Y, pipeCenter.Z),
                new Point3d(pipeCenter.X + bandW * 0.5, pipeCenter.Y, pipeCenter.Z),
                r + bandT, r), SupportAccentLayerName);

            // 顶部吊耳与底部紧固耳板
            double topEarH = Math.Max(36.0, earTopZ - (pipeCenter.Z + r));
            AddSpec(specs, CreateBoxAt(
                new Point3d(pipeCenter.X, pipeCenter.Y, pipeCenter.Z + r + topEarH * 0.5),
                bandW, bandT * 2.2, topEarH), SupportAccentLayerName);

            foreach (int signY in new[] { -1, 1 })
            {
                AddSpec(specs, CreateBoxAt(
                    new Point3d(pipeCenter.X, pipeCenter.Y + signY * (r + earOut * 0.5), pipeCenter.Z),
                    bandW, earOut, bandT * 2.2), SupportAccentLayerName);
                AddSpec(specs, CreateCylinderAt(
                    new Point3d(pipeCenter.X, pipeCenter.Y + signY * (r + earOut * 0.6), pipeCenter.Z),
                    Math.Max(5.0, boltDia * 0.45), bandT * 4.5), SupportLayerName);
            }
        }

        private static void AddPipeSaddleCradle(
            List<SolidSpec> specs,
            double pipeCenterZ,
            double pipeR,
            double lengthX,
            double thickness,
            string layerName)
        {
            // 120° 包角弧形托板：ACIS 原生 CreateRevolvedSolid 一次成型，零接缝、无折板台阶
            double arcHalfAng = Math.PI / 3.0;
            Solid3d cradle = PipeSupportBuilder.CreateRevolvedRectArcSolid(
                new Point3d(0, 0, pipeCenterZ),
                Vector3d.XAxis,
                Vector3d.YAxis,
                pipeR,
                thickness,
                lengthX,
                -Math.PI * 0.5 - arcHalfAng,
                arcHalfAng * 2.0);
            if (cradle != null)
            {
                AddSpec(specs, cradle, layerName);
                return;
            }

            // 严禁回退到多段折板拼接：旋转实体失败时宁可缺件并记录告警，也不生成带接缝的伪弧面。
            System.Diagnostics.Debug.WriteLine(
                $"[SteelStructureSuite] 弧形托板旋转实体创建失败（R={pipeR:0.###}, t={thickness:0.###}, L={lengthX:0.###}），已跳过该零件。");
        }

        private static void AddHorizontalHalfPipeShell(
            List<SolidSpec> specs,
            double pipeCenterZ,
            double innerR,
            double outerR,
            double lengthX,
            bool upperHalf,
            string layerName)
        {
            Solid3d shell = CreateHollowCylinderAlongAxis(
                new Point3d(-lengthX * 0.5, 0, pipeCenterZ),
                new Point3d(lengthX * 0.5, 0, pipeCenterZ),
                outerR, innerR);
            if (shell == null) return;

            double cutH = outerR + 30.0;
            double cutZ = upperHalf ? (pipeCenterZ - cutH * 0.5 - 2.0) : (pipeCenterZ + cutH * 0.5 + 2.0);
            try
            {
                using (Solid3d cutter = CreateBoxAt(new Point3d(0, 0, cutZ), lengthX + 40.0, outerR * 2.4, cutH))
                {
                    if (cutter != null)
                        shell.BooleanOperation(BooleanOperationType.BoolSubtract, cutter);
                }
            }
            catch
            {
                // 若布尔裁剪失败，保留完整壳体以保证不崩溃
            }
            AddSpec(specs, shell, layerName);
        }

        private static void AddAnchorBoltsOnBasePlate(
            List<SolidSpec> specs,
            double plateL,
            double plateW,
            double plateT,
            int boltDiaMm,
            int boltCount,
            string layerName)
        {
            double r = Clamp(boltDiaMm * 0.5, 6.0, 32.0);
            double boltH = plateT + Math.Max(55.0, boltDiaMm * 3.0);
            double ox = Math.Max(30.0, plateL * 0.5 - Math.Max(40.0, boltDiaMm * 2.2));
            double oy = Math.Max(30.0, plateW * 0.5 - Math.Max(40.0, boltDiaMm * 2.2));

            int perSide = Math.Max(2, (boltCount + 1) / 2);
            for (int i = 0; i < perSide; i++)
            {
                double x = perSide == 1 ? 0.0 : (-ox + 2.0 * ox * i / (perSide - 1.0));
                foreach (int signY in new[] { -1, 1 })
                {
                    AddSpec(specs, CreateCylinderAt(
                        new Point3d(x, signY * oy, boltH * 0.35), r, boltH), layerName);
                }
            }
        }

        private static void AddVerticalHLimb(
            List<SolidSpec> specs,
            Point3d baseCenter,
            double height,
            double secH,
            double secB,
            double tw,
            double tf,
            string layerName)
        {
            double webSpan = Math.Max(20.0, secH - 2.0 * tf);
            double cz = baseCenter.Z + height * 0.5;
            AddSpec(specs, CreateBoxAt(new Point3d(baseCenter.X - (secH - tf) * 0.5, baseCenter.Y, cz), tf, secB, height), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(baseCenter.X + (secH - tf) * 0.5, baseCenter.Y, cz), tf, secB, height), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(baseCenter.X, baseCenter.Y, cz), webSpan, tw, height), layerName);
        }

        private static void AddHorizontalHBeamAlongX(
            List<SolidSpec> specs,
            Point3d startBottomCenter,
            double length,
            double secH,
            double secB,
            double tw,
            double tf,
            string layerName)
        {
            double webH = Math.Max(20.0, secH - 2.0 * tf);
            double cx = startBottomCenter.X + length * 0.5;
            double cy = startBottomCenter.Y;
            double z0 = startBottomCenter.Z;

            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + tf * 0.5), length, secB, tf), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + secH - tf * 0.5), length, secB, tf), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + tf + webH * 0.5), length, tw, webH), layerName);
        }

        private static void AddHorizontalHBeamAlongY(
            List<SolidSpec> specs,
            Point3d startBottomCenter,
            double length,
            double secH,
            double secB,
            double tw,
            double tf,
            string layerName)
        {
            double webH = Math.Max(20.0, secH - 2.0 * tf);
            double cx = startBottomCenter.X;
            double cy = startBottomCenter.Y + length * 0.5;
            double z0 = startBottomCenter.Z;

            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + tf * 0.5), secB, length, tf), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + secH - tf * 0.5), secB, length, tf), layerName);
            AddSpec(specs, CreateBoxAt(new Point3d(cx, cy, z0 + tf + webH * 0.5), tw, length, webH), layerName);
        }

        private static Solid3d CreateBoxAt(Point3d center, double sizeX, double sizeY, double sizeZ)
        {
            double sx = Math.Max(2.0, sizeX);
            double sy = Math.Max(2.0, sizeY);
            double sz = Math.Max(2.0, sizeZ);
            var box = new Solid3d();
            box.CreateBox(sx, sy, sz);
            box.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            return box;
        }

        private static Solid3d CreateSphereAt(Point3d center, double radius)
        {
            var sphere = new Solid3d();
            sphere.CreateSphere(Math.Max(2.0, radius));
            sphere.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            return sphere;
        }

        private static Solid3d CreateCylinderAt(Point3d center, double radius, double height)
        {
            double r = Math.Max(2.0, radius);
            double h = Math.Max(2.0, height);
            var cyl = new Solid3d();
            cyl.CreateFrustum(h, r, r, r);
            cyl.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            return cyl;
        }

        private static Solid3d CreateHollowCylinderAt(Point3d center, double outerR, double innerR, double height)
        {
            double rOut = Math.Max(4.0, outerR);
            double rIn = Math.Max(0.0, Math.Min(innerR, rOut - 2.0));
            double h = Math.Max(2.0, height);

            var outer = new Solid3d();
            outer.CreateFrustum(h, rOut, rOut, rOut);
            if (rIn >= 2.0)
            {
                try
                {
                    using (var inner = new Solid3d())
                    {
                        inner.CreateFrustum(h + 20.0, rIn, rIn, rIn);
                        outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                    }
                }
                catch
                {
                    // 若布尔挖空失败，回退为实心圆柱
                }
            }
            outer.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            return outer;
        }

        private static Solid3d CreateHollowFrustumAt(
            Point3d center,
            double bottomOuterR,
            double topOuterR,
            double height,
            double wallThickness)
        {
            double rBot = Math.Max(4.0, bottomOuterR);
            double rTop = Math.Max(4.0, topOuterR);
            double h = Math.Max(4.0, height);
            double wt = Math.Max(2.0, wallThickness);

            var outer = new Solid3d();
            outer.CreateFrustum(h, rBot, rBot, rTop);

            double rBotIn = rBot - wt;
            double rTopIn = rTop - wt;
            if (rBotIn >= 4.0 && rTopIn >= 4.0)
            {
                try
                {
                    using (var inner = new Solid3d())
                    {
                        inner.CreateFrustum(h + 20.0, rBotIn, rBotIn, rTopIn);
                        outer.BooleanOperation(BooleanOperationType.BoolSubtract, inner);
                    }
                }
                catch
                {
                    // 回退为实心圆台
                }
            }

            outer.TransformBy(Matrix3d.Displacement(center - Point3d.Origin));
            return outer;
        }

        private static Solid3d CreateCylinderAlongAxis(Point3d p0, Point3d p1, double radius)
        {
            Vector3d delta = p1 - p0;
            double len = delta.Length;
            if (len < 2.0) return null;

            Vector3d zAxis = delta.GetNormal();
            BuildOrthogonalAxes(zAxis, out Vector3d xAxis, out Vector3d yAxis);
            Point3d mid = p0 + delta * 0.5;

            var cyl = new Solid3d();
            double r = Math.Max(2.0, radius);
            cyl.CreateFrustum(len, r, r, r);
            cyl.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, xAxis, yAxis, zAxis));
            return cyl;
        }

        private static Solid3d CreateHollowCylinderAlongAxis(Point3d p0, Point3d p1, double outerR, double innerR)
        {
            Vector3d delta = p1 - p0;
            double len = delta.Length;
            if (len < 2.0) return null;

            Vector3d zAxis = delta.GetNormal();
            BuildOrthogonalAxes(zAxis, out Vector3d xAxis, out Vector3d yAxis);
            Point3d mid = p0 + delta * 0.5;

            Solid3d cyl = CreateHollowCylinderAt(Point3d.Origin, outerR, innerR, len);
            cyl.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, xAxis, yAxis, zAxis));
            return cyl;
        }

        private static Solid3d CreateBoxBetween(Point3d p0, Point3d p1, double width, double thickness)
        {
            Vector3d delta = p1 - p0;
            double len = delta.Length;
            if (len < 2.0) return null;

            Vector3d zAxis = delta.GetNormal();
            BuildOrthogonalAxes(zAxis, out Vector3d xAxis, out Vector3d yAxis);
            Point3d mid = p0 + delta * 0.5;

            var box = new Solid3d();
            box.CreateBox(Math.Max(2.0, width), Math.Max(2.0, thickness), len);
            box.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, xAxis, yAxis, zAxis));
            return box;
        }

        private static Solid3d CreateBoxBetweenOriented(Point3d p0, Point3d p1, double width, double thickness, Vector3d upVector)
        {
            Vector3d delta = p1 - p0;
            double len = delta.Length;
            if (len < 2.0) return null;

            SectionOrientationMath.BuildOrientedAxes(
                delta.X, delta.Y, delta.Z,
                upVector.X, upVector.Y, upVector.Z,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out double zX, out double zY, out double zZ);

            var xAxis = new Vector3d(xX, xY, xZ);
            var yAxis = new Vector3d(yX, yY, yZ);
            var zAxis = new Vector3d(zX, zY, zZ);
            Point3d mid = p0 + delta * 0.5;

            var box = new Solid3d();
            box.CreateBox(Math.Max(2.0, width), Math.Max(2.0, thickness), len);
            box.TransformBy(Matrix3d.AlignCoordinateSystem(
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis,
                mid, xAxis, yAxis, zAxis));
            return box;
        }

        /// <summary>
        /// 沿 X 方向通长的斜腹板（箱梁外腹板/流线型风嘴）：长度固定为 lengthX，
        /// 截面在 Y-Z 平面内从 pBottom 倾斜到 pTop，厚度沿板法向。
        /// </summary>
        private static Solid3d CreateSlopedWebAlongX(Point3d pBottom, Point3d pTop, double lengthX, double thickness)
        {
            Vector3d delta = pTop - pBottom;
            double len = delta.Length;
            if (len < 2.0) return null;

            var box = new Solid3d();
            box.CreateBox(Math.Max(2.0, lengthX), Math.Max(2.0, thickness), len);
            double angle = Math.Atan2(delta.Y, delta.Z);
            Point3d mid = pBottom + delta * 0.5;
            box.TransformBy(Matrix3d.Rotation(angle, Vector3d.XAxis, Point3d.Origin));
            box.TransformBy(Matrix3d.Displacement(mid - Point3d.Origin));
            return box;
        }

        private static void BuildOrthogonalAxes(Vector3d zAxis, out Vector3d xAxis, out Vector3d yAxis)
        {
            SectionOrientationMath.BuildStableOrthogonalAxes(
                zAxis.X, zAxis.Y, zAxis.Z,
                out double xX, out double xY, out double xZ,
                out double yX, out double yY, out double yZ,
                out _, out _, out _);
            xAxis = new Vector3d(xX, xY, xZ);
            yAxis = new Vector3d(yX, yY, yZ);
        }

        private static void AddSpec(List<SolidSpec> specs, Solid3d solid, string layerName)
        {
            if (solid == null) return;
            specs.Add(new SolidSpec { Solid = solid, LayerName = layerName });
        }

        private static double Clamp(double val, double min, double max)
        {
            if (double.IsNaN(val) || double.IsInfinity(val)) return min;
            if (val < min) return min;
            if (val > max) return max;
            return val;
        }

        // =========================================================================
        // 四、图层、RegApp 与 XData 元数据工具
        // =========================================================================

        private static void AttachPipeSupportXData(
            Entity entity,
            string supportId,
            ParametricStructureType supportType,
            string pipeLineNumber,
            string modelCode,
            double pipeDnMm,
            double maxEta)
        {
            if (entity == null) return;
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, PipeSupportXDataAppName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"SupportId={supportId}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"SupportType={supportType}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"PipeLine={pipeLineNumber}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ModelCode={modelCode}"),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(pipeDnMm, 2)),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(maxEta, 4))))
            {
                entity.XData = rb;
            }
        }

        private static void AttachExtendedComponentXData(
            Entity entity,
            string componentId,
            ParametricStructureType componentType,
            string componentName,
            string governingCode,
            double totalWeightKg,
            double maxEta)
        {
            if (entity == null) return;
            using (var rb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, ExtendedComponentXDataAppName),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ComponentId={componentId}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ComponentType={componentType}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"ComponentName={componentName}"),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, $"GoverningCode={governingCode}"),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(totalWeightKg, 2)),
                new TypedValue((int)DxfCode.ExtendedDataReal, Math.Round(maxEta, 4))))
            {
                entity.XData = rb;
            }
        }


        /// <summary>
        /// 读取实体上的 STEEL_EXT_COMP XData 元数据（ComponentId / ComponentType / ComponentName）。
        /// 仅读取既有字段，不修改 XData 存储格式。
        /// </summary>
        public static bool TryReadExtendedComponentMeta(
            Entity entity,
            out string componentId,
            out string componentType,
            out string componentName)
        {
            componentId = string.Empty;
            componentType = string.Empty;
            componentName = string.Empty;
            if (entity == null) return false;

            ResultBuffer rb = null;
            try
            {
                rb = entity.GetXDataForApplication(ExtendedComponentXDataAppName);
                if (rb == null) return false;

                var asciiVals = new List<string>();
                foreach (TypedValue tv in rb)
                {
                    if (tv.TypeCode == (int)DxfCode.ExtendedDataAsciiString && tv.Value is string s)
                    {
                        asciiVals.Add(s);
                    }
                }
                return SteelBridgeGeometryHelper.TryParseExtendedComponentXDataValues(
                    asciiVals, out componentId, out componentType, out componentName);
            }
            catch
            {
                return false;
            }
            finally
            {
                rb?.Dispose();
            }
        }

        /// <summary>
        /// 清除实体上的 STEEL_EXT_COMP XData（保留几何、图层与其他数据，不可逆解除参数化组件绑定）。
        /// </summary>
        public static void StripExtendedComponentXData(Entity entity)
        {
            if (entity == null) return;
            using (var clearRb = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, ExtendedComponentXDataAppName)))
            {
                entity.XData = clearRb;
            }
        }

        private static void EnsureLayerExists(Database db, Transaction tr, string layerName, short colorIndex)
        {
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(layerName)) return;

            lt.UpgradeOpen();
            var ltr = new LayerTableRecord
            {
                Name = layerName,
                Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex)
            };
            lt.Add(ltr);
            tr.AddNewlyCreatedDBObject(ltr, true);
        }

        private static void EnsureRegAppExists(Database db, Transaction tr, string appName)
        {
            RegAppTable rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (rat.Has(appName)) return;

            rat.UpgradeOpen();
            var ratr = new RegAppTableRecord { Name = appName };
            rat.Add(ratr);
            tr.AddNewlyCreatedDBObject(ratr, true);
        }
    }
}
