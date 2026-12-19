using System;
using System.Collections.Generic;
using SteelStructureSuite.Domain.Dsl;
using SteelStructureSuite.Domain.Models;

namespace SteelStructureSuite.Services.Dsl
{
    /// <summary>无 AutoCAD 依赖的世界坐标点与水平转角（弧度）。</summary>
    public sealed class DslWorldPoint
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double RotationRad { get; set; }

        public DslWorldPoint() { }

        public DslWorldPoint(double x, double y, double z, double rotationRad = 0.0)
        {
            X = x;
            Y = y;
            Z = z;
            RotationRad = rotationRad;
        }
    }

    /// <summary>
    /// 定位解析器：将 world 绝对坐标或 gridIntersection 轴网交点定位展开为精确世界坐标（复用 AxisGridPlanner.Build）。
    /// </summary>
    public static class DslPlacementResolver
    {
        public static bool TryResolve(
            DslPlacementSpec placement,
            IReadOnlyDictionary<string, AxisGridParams> axisGridMap,
            out DslWorldPoint worldPoint,
            out string error)
        {
            worldPoint = new DslWorldPoint();
            error = string.Empty;

            if (placement == null)
            {
                return true;
            }

            double rotRad = (placement.RotationDeg ?? 0.0) * Math.PI / 180.0;
            string mode = string.IsNullOrWhiteSpace(placement.Mode) ? "world" : placement.Mode.Trim();

            if (string.Equals(mode, "world", StringComparison.OrdinalIgnoreCase))
            {
                double x = placement.Origin != null && placement.Origin.Count > 0 ? placement.Origin[0] : 0.0;
                double y = placement.Origin != null && placement.Origin.Count > 1 ? placement.Origin[1] : 0.0;
                double z = placement.Origin != null && placement.Origin.Count > 2 ? placement.Origin[2] : 0.0;
                worldPoint = new DslWorldPoint(x, y, z, rotRad);
                return true;
            }

            if (string.Equals(mode, "gridIntersection", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(placement.GridId) ||
                    axisGridMap == null ||
                    !axisGridMap.TryGetValue(placement.GridId.Trim(), out AxisGridParams gridParams) ||
                    gridParams == null)
                {
                    error = $"轴网交点定位引用了未解析的 gridId：{placement.GridId ?? "(空)"}。";
                    return false;
                }

                // 复用既有 AxisGridPlanner.Build 计算轴号列表与规则
                AxisGridGeometry geom = AxisGridPlanner.Build(gridParams);

                int xIdx = FindAxisIndex(geom.XLabels, placement.XAxis);
                if (xIdx < 0)
                {
                    error = $"轴网 {placement.GridId} 中不存在 X 轴号 \"{placement.XAxis}\"（可用：{string.Join(", ", geom.XLabels)}）。";
                    return false;
                }

                int yIdx = FindAxisIndex(geom.YLabels, placement.YAxis);
                if (yIdx < 0)
                {
                    error = $"轴网 {placement.GridId} 中不存在 Y 轴号 \"{placement.YAxis}\"（可用：{string.Join(", ", geom.YLabels)}）。";
                    return false;
                }

                double x = gridParams.OriginX;
                for (int i = 0; i < xIdx && i < gridParams.XSpacings.Count; i++) x += gridParams.XSpacings[i];

                double y = gridParams.OriginY;
                for (int i = 0; i < yIdx && i < gridParams.YSpacings.Count; i++) y += gridParams.YSpacings[i];

                double levelOffset = 0.0;
                if (!string.IsNullOrWhiteSpace(placement.LevelLabel))
                {
                    int lvlIdx = FindLevelIndexByLabel(gridParams, placement.LevelLabel);
                    if (lvlIdx < 0)
                    {
                        error = $"轴网 {placement.GridId} 中不存在标高标签 \"{placement.LevelLabel}\"。";
                        return false;
                    }
                    levelOffset = gridParams.Levels[lvlIdx];
                }
                else if (placement.Level.HasValue)
                {
                    levelOffset = placement.Level.Value;
                }

                double slopeZ = 0.0;
                if (Math.Abs(gridParams.SlopeRatio) > 1e-9)
                {
                    slopeZ = gridParams.SlopeDirection == AxisGridSlopeDirection.AlongX
                        ? (x - gridParams.OriginX) * gridParams.SlopeRatio
                        : (y - gridParams.OriginY) * gridParams.SlopeRatio;
                }

                double ox = placement.Offset != null && placement.Offset.Count > 0 ? placement.Offset[0] : 0.0;
                double oy = placement.Offset != null && placement.Offset.Count > 1 ? placement.Offset[1] : 0.0;
                double oz = placement.Offset != null && placement.Offset.Count > 2 ? placement.Offset[2] : 0.0;

                worldPoint = new DslWorldPoint(
                    x + ox,
                    y + oy,
                    gridParams.OriginZ + levelOffset + slopeZ + oz,
                    rotRad);
                return true;
            }

            error = $"不支持的定位模式 placement.mode = \"{mode}\"（仅支持 world 或 gridIntersection）。";
            return false;
        }

        private static int FindAxisIndex(List<string> labels, string target)
        {
            if (labels == null || string.IsNullOrWhiteSpace(target)) return -1;
            string t = target.Trim();
            for (int i = 0; i < labels.Count; i++)
            {
                if (string.Equals(labels[i], t, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static int FindLevelIndexByLabel(AxisGridParams gridParams, string label)
        {
            if (gridParams.Levels == null || gridParams.Levels.Count == 0) return -1;
            string t = label.Trim();
            for (int i = 0; i < gridParams.Levels.Count; i++)
            {
                string lbl = (gridParams.LevelLabels != null && i < gridParams.LevelLabels.Count &&
                              !string.IsNullOrWhiteSpace(gridParams.LevelLabels[i]))
                    ? gridParams.LevelLabels[i].Trim()
                    : AxisGridParams.FormatElevation(gridParams.Levels[i]);
                if (string.Equals(lbl, t, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }
    }
}
