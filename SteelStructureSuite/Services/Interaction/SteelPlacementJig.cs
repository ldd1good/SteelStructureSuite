using System;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Diagnostics;
using SteelStructureSuite.Services.Modeling;

namespace SteelStructureSuite.Services.Interaction
{
    /// <summary>
    /// 单点动态跟随放置交互器（实时渲染构件三维轮廓，点击即落位）
    /// </summary>
    public class SteelSinglePointPlacementJig : DrawJig
    {
        private readonly SteelStructureParams _params;
        private Point3d _currentPt;
        private JigPromptPointOptions _cachedPromptOpts;
        private List<Tuple<Point3d, Point3d>> _cachedWireframe;
        private bool _wireframeDirty = true;

        public Point3d PickedPoint => _currentPt;
        public SteelStructureParams UpdatedParams => _params;

        public SteelSinglePointPlacementJig(SteelStructureParams p)
        {
            _params = p.Clone();
            _currentPt = p.Origin;
        }

        private JigPromptPointOptions GetPromptOptions()
        {
            if (_cachedPromptOpts == null)
            {
                _cachedPromptOpts = new JigPromptPointOptions(
                    $"\n请移动鼠标动态预览并拾取 [{_params.Tag}] {_params.StructureTypeDisplayName} 插入点: ")
                {
                    UserInputControls = UserInputControls.Accept3dCoordinates
                                      | UserInputControls.GovernedByOrthoMode
                                      | UserInputControls.GovernedByUCSDetect
                };
                _cachedPromptOpts.Keywords.Add("R", "R", "旋转90°(R)");
                if (_params.StructureType == ParametricStructureType.SteelColumn)
                {
                    _cachedPromptOpts.Keywords.Add("E", "E", "修改标高(E)");
                    _cachedPromptOpts.Keywords.Add("H", "H", "修改柱高(H)");
                }
            }
            return _cachedPromptOpts;
        }

        private static double NormalizeAngleRad(double rad)
        {
            double twoPi = Math.PI * 2.0;
            double v = rad % twoPi;
            return v < 0.0 ? v + twoPi : v;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            PromptPointResult res = prompts.AcquirePoint(GetPromptOptions());
            if (res.Status == PromptStatus.Keyword)
            {
                switch ((res.StringResult ?? string.Empty).ToUpperInvariant())
                {
                    case "R":
                        _params.RotationRad = NormalizeAngleRad(_params.RotationRad + Math.PI * 0.5);
                        _wireframeDirty = true;
                        return SamplerStatus.OK;
                    case "E":
                    {
                        JigPromptDistanceOptions zOpts = new JigPromptDistanceOptions("\n输入新的初始标高 Z (mm): ")
                        {
                            UseBasePoint = false,
                            DefaultValue = _params.OriginZ
                        };
                        PromptDoubleResult zr = prompts.AcquireDistance(zOpts);
                        if (zr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                        _params.OriginZ = zr.Value;
                        _params.LockBaseElevation = true;
                        _currentPt = new Point3d(_currentPt.X, _currentPt.Y, _params.OriginZ);
                        _params.Origin = _currentPt;
                        _wireframeDirty = true;
                        return SamplerStatus.OK;
                    }
                    case "H":
                    {
                        JigPromptDistanceOptions hOpts = new JigPromptDistanceOptions("\n输入新的柱高 H (mm): ")
                        {
                            UseBasePoint = false,
                            DefaultValue = _params.Height
                        };
                        PromptDoubleResult hr = prompts.AcquireDistance(hOpts);
                        if (hr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                        _params.Height = Math.Max(200.0, hr.Value);
                        _wireframeDirty = true;
                        return SamplerStatus.OK;
                    }
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status != PromptStatus.OK) return SamplerStatus.Cancel;

            Point3d picked = res.Value;
            if (_params.LockBaseElevation)
                picked = new Point3d(picked.X, picked.Y, _params.OriginZ);

            if (picked.DistanceTo(_currentPt) < 1e-2)
                return SamplerStatus.NoChange;

            _currentPt = picked;
            _params.Origin = _currentPt;
            _wireframeDirty = true;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            if (_wireframeDirty || _cachedWireframe == null)
            {
                // 法向/坐标系退化兜底：预览生成异常时回退为空线框，严禁异常逃逸到 AutoCAD 原生绘制回调导致闪退
                try { _cachedWireframe = SteelStructureBuilder.BuildFastPreviewWireframeLines(_params); }
                catch (System.Exception ex)
                {
                    PluginDiagnosticsLog.LogException("SteelSinglePointPlacementJig.WorldDraw", ex);
                    _cachedWireframe = new List<Tuple<Point3d, Point3d>>();
                }
                _wireframeDirty = false;
            }
            var segs = _cachedWireframe;
            short oldColor = draw.SubEntityTraits.Color;

            // 非零标高时绘制从 Z=0 地面到构件插入点的竖向标高投影参考线
            if (Math.Abs(_params.Origin.Z) > 1.0)
            {
                draw.SubEntityTraits.Color = 2; // 黄色标高投影引导线
                Point3d groundPt = new Point3d(_params.Origin.X, _params.Origin.Y, 0.0);
                draw.Geometry.WorldLine(groundPt, _params.Origin);
                double mk = 80.0;
                draw.Geometry.WorldLine(groundPt + new Vector3d(-mk, 0, 0), groundPt + new Vector3d(mk, 0, 0));
                draw.Geometry.WorldLine(groundPt + new Vector3d(0, -mk, 0), groundPt + new Vector3d(0, mk, 0));
            }

            draw.SubEntityTraits.Color = 3; // 亮绿色动态预览线，清晰且 0 卡顿

            for (int i = 0; i < segs.Count; i++)
            {
                var seg = segs[i];
                draw.Geometry.WorldLine(seg.Item1, seg.Item2);
            }

            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }

    /// <summary>
    /// 两点线性动态绘制交互器（拾取起点 -> 鼠标实时拉出栏杆、直跑斜梯、单根钢梁/斜撑、悬挑走道、管廊桁架、框架并自动旋转对齐）
    /// </summary>
    public class SteelTwoPointLinearJig : DrawJig
    {
        private readonly SteelStructureParams _params;
        private Point3d _startPt;
        private Point3d _endPt;
        private JigPromptPointOptions _cachedTwoPtOpts;
        private bool _cachedOptsLockState;
        private bool _cachedOptsAllowUndo;
        private bool _cachedOptsAllowClose;
        private bool _cachedOptsAcceptNull;
        private Point3d _cachedOptsBasePt;
        private double? _lockedSlopeAngleRad;
        private List<Tuple<Point3d, Point3d>> _cachedTwoPtWireframe;
        private bool _twoPtWireframeDirty = true;

        public SteelStructureParams UpdatedParams => _params;
        public bool AllowUndoKeyword { get; set; }
        public bool AllowCloseKeyword { get; set; }
        public bool AcceptNullToFinish { get; set; }
        public bool RequestedUndo { get; private set; }
        public bool RequestedClose { get; private set; }
        public bool RequestedFinish { get; private set; }
        /// <summary>连续绘制延迟建模模式下，已拾取历史段的路径线预览。</summary>
        public IReadOnlyList<Tuple<Point3d, Point3d>> PrecedingPathLines { get; set; }
        /// <summary>连续绘制延迟建模模式下，已拾取历史段的轻量截面线框预览。</summary>
        public IReadOnlyList<List<Tuple<Point3d, Point3d>>> PrecedingWireframes { get; set; }

        public SteelTwoPointLinearJig(SteelStructureParams baseParams, Point3d startPt)
        {
            _params = baseParams.Clone();
            if (baseParams.LockBaseElevation)
                startPt = new Point3d(startPt.X, startPt.Y, baseParams.OriginZ);
            _startPt = startPt;
            _endPt = startPt + new Vector3d(baseParams.Span, 0, baseParams.EndPointOffsetZ);
            _params.Origin = startPt;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            RequestedUndo = false;
            RequestedClose = false;
            RequestedFinish = false;

            if (_cachedTwoPtOpts == null ||
                _cachedOptsLockState != _params.LockBaseElevation ||
                _cachedOptsAllowUndo != AllowUndoKeyword ||
                _cachedOptsAllowClose != AllowCloseKeyword ||
                _cachedOptsAcceptNull != AcceptNullToFinish ||
                _cachedOptsBasePt.DistanceTo(_startPt) > 1e-6)
            {
                UserInputControls controls = UserInputControls.Accept3dCoordinates
                                           | UserInputControls.GovernedByOrthoMode
                                           | UserInputControls.GovernedByUCSDetect;
                if (AcceptNullToFinish)
                    controls |= UserInputControls.NullResponseAccepted;

                string promptText = AcceptNullToFinish
                    ? "\n拾取下一点（回车/右键确认生成实体）: "
                    : _params.TwoPointEndPrompt;

                _cachedTwoPtOpts = new JigPromptPointOptions(promptText)
                {
                    UseBasePoint = true,
                    BasePoint = _startPt,
                    Cursor = CursorType.RubberBand,
                    UserInputControls = controls
                };
                _cachedTwoPtOpts.Keywords.Add("E", "E", "修改标高(E)");
                _cachedTwoPtOpts.Keywords.Add("Z", "Z", "修改高差(Z)");
                _cachedTwoPtOpts.Keywords.Add("A", "A", "倾角(A)");
                _cachedTwoPtOpts.Keywords.Add("L", "L", _params.LockBaseElevation ? "解锁高差(L)" : "锁定水平(L)");
                if (AllowUndoKeyword)
                    _cachedTwoPtOpts.Keywords.Add("U", "U", "回退上段(U)");
                if (AllowCloseKeyword)
                    _cachedTwoPtOpts.Keywords.Add("C", "C", "闭合(C)");

                _cachedOptsLockState = _params.LockBaseElevation;
                _cachedOptsAllowUndo = AllowUndoKeyword;
                _cachedOptsAllowClose = AllowCloseKeyword;
                _cachedOptsAcceptNull = AcceptNullToFinish;
                _cachedOptsBasePt = _startPt;
            }

            PromptPointResult res = prompts.AcquirePoint(_cachedTwoPtOpts);
            if (res.Status == PromptStatus.Keyword)
            {
                switch ((res.StringResult ?? string.Empty).ToUpperInvariant())
                {
                    case "E":
                    {
                        JigPromptDistanceOptions zOpts = new JigPromptDistanceOptions("\n输入新的起点标高 Z (mm): ")
                        {
                            UseBasePoint = false,
                            DefaultValue = _params.OriginZ
                        };
                        PromptDoubleResult zr = prompts.AcquireDistance(zOpts);
                        if (zr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                        _params.OriginZ = zr.Value;
                        _startPt = new Point3d(_startPt.X, _startPt.Y, zr.Value);
                        _params.Origin = _startPt;
                        _twoPtWireframeDirty = true;
                        return SamplerStatus.OK;
                    }
                    case "Z":
                    {
                        JigPromptDistanceOptions dOpts = new JigPromptDistanceOptions("\n输入终点相对起点的高差 (mm，可为负): ")
                        {
                            UseBasePoint = false,
                            DefaultValue = _params.EndPointOffsetZ
                        };
                        PromptDoubleResult dr = prompts.AcquireDistance(dOpts);
                        if (dr.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                        _lockedSlopeAngleRad = null;
                        _params.LockBaseElevation = true;
                        _params.EndPointOffsetZ = dr.Value;
                        _endPt = new Point3d(_endPt.X, _endPt.Y, _startPt.Z + dr.Value);
                        _twoPtWireframeDirty = true;
                        return SamplerStatus.OK;
                    }
                    case "A":
                    {
                        JigPromptAngleOptions aOpts = new JigPromptAngleOptions("\n输入仰角/俯角度数 (°，正值向上、负值向下，如 45 或 -45): ")
                        {
                            DefaultValue = Math.PI * 0.25
                        };
                        PromptDoubleResult ar = prompts.AcquireAngle(aOpts);
                        if (ar.Status != PromptStatus.OK) return SamplerStatus.NoChange;
                        double deg = ar.Value * 180.0 / Math.PI;
                        if (Math.Abs(deg) > 85.0) deg = Math.Sign(deg) * 85.0;
                        double horiz = Math.Max(50.0, _params.Span);
                        _lockedSlopeAngleRad = deg * Math.PI / 180.0;
                        _params.LockBaseElevation = false;
                        _params.EndPointOffsetZ = Math.Round(horiz * Math.Tan(_lockedSlopeAngleRad.Value), 1);
                        _endPt = new Point3d(_endPt.X, _endPt.Y, _startPt.Z + _params.EndPointOffsetZ);
                        _twoPtWireframeDirty = true;
                        return SamplerStatus.OK;
                    }
                    case "L":
                        _lockedSlopeAngleRad = null;
                        _params.LockBaseElevation = !_params.LockBaseElevation;
                        if (_params.LockBaseElevation)
                            _params.EndPointOffsetZ = 0.0;
                        _twoPtWireframeDirty = true;
                        return SamplerStatus.OK;
                    case "U":
                        RequestedUndo = true;
                        return SamplerStatus.Cancel;
                    case "C":
                        RequestedClose = true;
                        return SamplerStatus.Cancel;
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status == PromptStatus.None && AcceptNullToFinish)
            {
                RequestedFinish = true;
                return SamplerStatus.Cancel;
            }
            if (res.Status != PromptStatus.OK) return SamplerStatus.Cancel;

            Point3d picked = res.Value;
            // 非有限坐标兜底，避免 NaN/Inf 进入法向计算
            if (double.IsNaN(picked.X + picked.Y + picked.Z) || double.IsInfinity(picked.X + picked.Y + picked.Z))
                return SamplerStatus.NoChange;
            if (_lockedSlopeAngleRad.HasValue)
            {
                double hTmp = Math.Sqrt(Math.Pow(picked.X - _startPt.X, 2.0) + Math.Pow(picked.Y - _startPt.Y, 2.0));
                double slopeDz = Math.Round(hTmp * Math.Tan(_lockedSlopeAngleRad.Value), 1);
                picked = new Point3d(picked.X, picked.Y, _startPt.Z + slopeDz);
            }
            else if (_params.LockBaseElevation)
                picked = new Point3d(picked.X, picked.Y, _startPt.Z + _params.EndPointOffsetZ);

            if (picked.DistanceTo(_endPt) < 1e-2)
                return SamplerStatus.NoChange;

            _endPt = picked;
            double dx = _endPt.X - _startPt.X;
            double dy = _endPt.Y - _startPt.Y;
            double dz = _endPt.Z - _startPt.Z;
            double horizDist = Math.Sqrt(dx * dx + dy * dy);

            if (_params.StructureType == ParametricStructureType.SteelPlate &&
                _params.PlateOrientation == SteelPlateOrientation.Horizontal)
            {
                _params.Origin = new Point3d(
                    (_startPt.X + _endPt.X) * 0.5,
                    (_startPt.Y + _endPt.Y) * 0.5,
                    _startPt.Z);
                _params.Span = Math.Max(10.0, Math.Round(Math.Abs(dx), 1));
                _params.Length = Math.Max(10.0, Math.Round(Math.Abs(dy), 1));
                _params.RotationRad = 0.0;
                _twoPtWireframeDirty = true;
                return SamplerStatus.OK;
            }

            if (horizDist >= 1.0)
            {
                _params.Span = Math.Round(horizDist, 1);
                _params.RotationRad = Math.Atan2(dy, dx);
            }

            if (_params.StructureType == ParametricStructureType.ArcSteelMember)
            {
                if (horizDist > 80.0)
                {
                    _params.Span = Math.Round(horizDist, 0);
                    _params.RotationRad = Math.Atan2(dy, dx);
                }
            }
            else if (_params.StructureType == ParametricStructureType.LinearSteelMember ||
                     _params.StructureType == ParametricStructureType.SpiralSteelMember)
            {
                if (!_params.LockBaseElevation)
                    _params.EndPointOffsetZ = Math.Round(dz, 1);
                if (horizDist < 1.0 && Math.Abs(dz) > 10.0)
                {
                    _params.Span = 1.0;
                }
            }
            else if (_params.StructureType == ParametricStructureType.StraightStair && Math.Abs(dz) > 300.0)
            {
                _params.Height = Math.Round(Math.Abs(dz), 0);
            }

            _twoPtWireframeDirty = true;
            return SamplerStatus.OK;
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            short oldColor = draw.SubEntityTraits.Color;
            if (PrecedingPathLines != null && PrecedingPathLines.Count > 0)
            {
                draw.SubEntityTraits.Color = 4; // 青色历史路径线
                foreach (var pl in PrecedingPathLines)
                    draw.Geometry.WorldLine(pl.Item1, pl.Item2);
            }
            if (PrecedingWireframes != null && PrecedingWireframes.Count > 0)
            {
                draw.SubEntityTraits.Color = 3; // 绿色历史截面示意线框
                foreach (var wf in PrecedingWireframes)
                {
                    if (wf == null) continue;
                    foreach (var seg in wf)
                        draw.Geometry.WorldLine(seg.Item1, seg.Item2);
                }
            }
            draw.SubEntityTraits.Color = 2; // 黄色基线
            draw.Geometry.WorldLine(_startPt, _endPt);

            draw.SubEntityTraits.Color = 3; // 绿色实时三维结构分格预览
            if (_twoPtWireframeDirty || _cachedTwoPtWireframe == null)
            {
                // 法向/坐标系退化兜底：预览生成异常时回退为空线框，严禁异常逃逸到 AutoCAD 原生绘制回调导致闪退
                try { _cachedTwoPtWireframe = SteelStructureBuilder.BuildFastPreviewWireframeLines(_params); }
                catch (System.Exception ex)
                {
                    PluginDiagnosticsLog.LogException("SteelTwoPointLinearJig.WorldDraw", ex);
                    _cachedTwoPtWireframe = new List<Tuple<Point3d, Point3d>>();
                }
                _twoPtWireframeDirty = false;
            }
            var segs = _cachedTwoPtWireframe;
            for (int i = 0; i < segs.Count; i++)
            {
                var seg = segs[i];
                draw.Geometry.WorldLine(seg.Item1, seg.Item2);
            }

            if (Math.Abs(_params.OriginZ) > 1e-6)
            {
                draw.SubEntityTraits.Color = 8;
                draw.Geometry.WorldLine(_startPt, new Point3d(_startPt.X, _startPt.Y, 0));
                draw.Geometry.WorldLine(_endPt, new Point3d(_endPt.X, _endPt.Y, 0));
            }

            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }

    /// <summary>
    /// 异形多边形钢板逐点轮廓拾取 Jig：支持实时闭合预览、U(回退上一点)、C(闭合完成)。
    /// </summary>
    public class SteelPlatePolygonJig : DrawJig
    {
        private readonly List<Point3d> _points = new List<Point3d>();
        private Point3d _currentPt;
        private readonly bool _isVertical;
        private readonly double _planeZ;
        private JigPromptPointOptions _cachedPolyOpts;
        private int _cachedPolyPointCount = -1;

        public bool CompletedByClose { get; private set; }
        public IReadOnlyList<Point3d> Points => _points;

        public SteelPlatePolygonJig(Point3d firstPoint, bool isVertical)
        {
            _points.Add(firstPoint);
            _currentPt = firstPoint;
            _isVertical = isVertical;
            _planeZ = firstPoint.Z;
        }

        protected override SamplerStatus Sampler(JigPrompts prompts)
        {
            if (_cachedPolyOpts == null || _cachedPolyPointCount != _points.Count)
            {
                string polyPrompt = _points.Count >= 3
                    ? "\n指定下一点 [回退(U)/闭合完成(C)]: "
                    : "\n指定下一点 [回退(U)]: ";
                _cachedPolyOpts = new JigPromptPointOptions(polyPrompt)
                {
                    UseBasePoint = _points.Count > 0,
                    BasePoint = _points[_points.Count - 1],
                    UserInputControls = UserInputControls.Accept3dCoordinates | UserInputControls.NullResponseAccepted
                };
                _cachedPolyOpts.Keywords.Add("U", "U", "回退(U)");
                if (_points.Count >= 3)
                    _cachedPolyOpts.Keywords.Add("C", "C", "闭合(C)");
                _cachedPolyPointCount = _points.Count;
            }

            PromptPointResult res = prompts.AcquirePoint(_cachedPolyOpts);
            if (res.Status == PromptStatus.Keyword)
            {
                string kw = (res.StringResult ?? string.Empty).ToUpperInvariant();
                if (kw == "U")
                {
                    if (_points.Count > 1)
                        _points.RemoveAt(_points.Count - 1);
                    return SamplerStatus.OK;
                }
                if (kw == "C" && _points.Count >= 3)
                {
                    CompletedByClose = true;
                    return SamplerStatus.Cancel;
                }
                return SamplerStatus.NoChange;
            }
            if (res.Status == PromptStatus.None)
            {
                if (_points.Count >= 3)
                    CompletedByClose = true;
                return SamplerStatus.Cancel;
            }
            if (res.Status != PromptStatus.OK)
                return SamplerStatus.Cancel;

            Point3d pt = _isVertical ? res.Value : new Point3d(res.Value.X, res.Value.Y, _planeZ);
            if (pt.DistanceTo(_currentPt) < 1e-2)
                return SamplerStatus.NoChange;

            _currentPt = pt;
            return SamplerStatus.OK;
        }

        public void CommitCurrentPoint()
        {
            if (_points.Count == 0 || _currentPt.DistanceTo(_points[_points.Count - 1]) >= 1.0)
                _points.Add(_currentPt);
        }

        protected override bool WorldDraw(WorldDraw draw)
        {
            short oldColor = draw.SubEntityTraits.Color;
            draw.SubEntityTraits.Color = 3; // 绿色轮廓
            for (int i = 0; i < _points.Count - 1; i++)
            {
                draw.Geometry.WorldLine(_points[i], _points[i + 1]);
            }
            if (_points.Count >= 1)
            {
                draw.SubEntityTraits.Color = 2; // 黄色当前橡皮筋边
                draw.Geometry.WorldLine(_points[_points.Count - 1], _currentPt);
            }
            if (_points.Count >= 2)
            {
                draw.SubEntityTraits.Color = 8; // 灰色预闭合线
                draw.Geometry.WorldLine(_currentPt, _points[0]);
            }
            draw.SubEntityTraits.Color = oldColor;
            return true;
        }
    }
}
