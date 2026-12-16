using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Services.Engineering;
using System.Windows.Controls;
using System.Windows.Data;
using SteelStructureSuite.Commands;

using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Catalog;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using SteelStructureSuite.Services.Templates;
using SteelStructureSuite.Views.Controls;

namespace SteelStructureSuite.Views
{
    public partial class StructureEditWindow : Window
    {
        public SteelStructureParams Data { get; private set; }
        public bool IsEditMode { get; }
        public bool LockStructureType { get; }
        public bool UseTwoPointLinearDraw { get; private set; }
        public bool UseCurvePick { get; private set; }
        public bool UsePolygonDraw { get; private set; }
        public bool UsePolylinePick { get; private set; }
        public bool ChainPlacementMode { get; }
        public bool PlaceZoneAsIndependentMembers { get; private set; }
        public bool ContinuousPlacementEnabled { get; private set; } = true;

        /// <summary>打开窗口后直接展开「存为模板」输入区（供 SS_SAVETEMPLATE 使用）。</summary>
        public bool StartInTemplateSaveMode { get; set; }

        private bool _isInitializing = true;
        private readonly List<ParametricStructureType> _availableTypes = new List<ParametricStructureType>();
        private readonly List<ParametricTypeListItem> _typeItems = new List<ParametricTypeListItem>();
        private ICollectionView _typeView;
        private bool _suppressTypeSync;
        private List<StructureTemplate> _currentTemplates = new List<StructureTemplate>();

        private bool _suppressParamSync;
        private bool _pendingSaveAsAssembly;

        public StructureEditWindow(
            SteelStructureParams initialParams,
            bool isEditMode = false,
            bool lockStructureType = true,
            bool chainPlacementMode = false)
        {
            InitializeComponent();
            MinWidth = 900;
            MinHeight = 520;
            if (DgPreviewBom != null)
            {
                DgPreviewBom.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
                DgPreviewBom.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                foreach (var col in DgPreviewBom.Columns)
                {
                    if (col.MinWidth < 52) col.MinWidth = 52;
                }
            }

            Data = initialParams?.Clone() ?? new SteelStructureParams();
            IsEditMode = isEditMode;
            LockStructureType = lockStructureType;
            ChainPlacementMode = chainPlacementMode;

            Title = isEditMode
                ? $"编辑 {Data.StructureTypeDisplayName} - [{Data.Tag}]"
                : (chainPlacementMode ? $"连续绘制 - {Data.StructureTypeDisplayName}" : Data.StructureTypeDisplayName);

            BuildAvailableTypeList();
            foreach (ParametricStructureType t in _availableTypes)
                CmbStructureType.Items.Add(DisplayNameOf(t));

            int selectedIdx = _availableTypes.IndexOf(Data.StructureType);
            CmbStructureType.SelectedIndex = selectedIdx >= 0 ? selectedIdx : 0;
            if (selectedIdx < 0 && _availableTypes.Count > 0)
            {
                Data.StructureType = _availableTypes[0];
            }

            if (lockStructureType)
            {
                LblType.Visibility = Visibility.Collapsed;
                CmbStructureType.Visibility = Visibility.Collapsed;
            }

            TxtTag.Text = Data.Tag;
            foreach (string m in new[] { "Q235B", "Q355B", "Q355D", "Q420B", "S30408", "15CrMoR" })
                CmbMaterial.Items.Add(m);
            string lastMaterial = UserSettings.GetString("Edit.Material", null);
            CmbMaterial.SelectedItem =
                (!string.IsNullOrEmpty(lastMaterial) && CmbMaterial.Items.Contains(lastMaterial))
                    ? lastMaterial
                    : Data.Material ?? "Q355B";
            if (CmbMaterial.SelectedIndex < 0) CmbMaterial.SelectedIndex = 1;

            InitParamPropertyGrid();

            if (isEditMode)
            {
                SyncControlsFromData();
            }
            else
            {
                ApplyRememberedSections();
            }

            ReloadPresetsForCurrentType();

            if (isEditMode)
            {
                BtnUpdate.Visibility = Visibility.Visible;
                BtnUpdate.IsDefault = true;
                ApplyActionStyle(BtnUpdate, true);
            }
            else
            {
                BtnUpdate.Visibility = Visibility.Collapsed;
            }
            ContinuousPlacementEnabled = UserSettings.GetBool("Placement.ContinuousMode", true);
            if (ChkContinuousPlacement != null)
            {
                ChkContinuousPlacement.IsChecked = ContinuousPlacementEnabled;
                ChkContinuousPlacement.Visibility = !IsEditMode ? Visibility.Visible : Visibility.Collapsed;
            }
            UpdatePlacementButtons();

            SchematicView.Loaded += (s, e) => SchematicView.RenderSchematic(Data);
            SchematicView.SizeChanged += (s, e) =>
            {
                if (SchematicView.IsLoaded) SchematicView.RenderSchematic(Data);
            };

            _isInitializing = false;
            InitializeTypeCatalog();
            UpdatePerComponentFieldVisibilityAndLabels();
            RefreshLivePreview();

            UserSettings.RestoreWindowState(this, "StructureEditWindow");
            if (Width < MinWidth) Width = 1160;
            if (Height < MinHeight) Height = 700;
            RestoreColumnSplit();
            Closed += (s, e) =>
            {
                SaveColumnSplit();
                SaveLastSettings();
                UserSettings.SaveWindowState(this, "StructureEditWindow");
            };

            if (StartInTemplateSaveMode)
            {
                Loaded += (s, e) =>
                {
                    if (GridTemplateSave.Visibility != Visibility.Visible)
                        OnSaveAsTemplateClick(this, new RoutedEventArgs());
                };
            }
        }

        /// <summary>只恢复当前构件类型自己记住的截面，没有记录时用该类型的初始预设。</summary>
        private void ApplyRememberedSections()
        {
            ApplySectionChoice(ColTypePicker, ColSpecPicker, "ColSec", Data.ColumnSection, v => Data.ColumnSection = v);
            ApplySectionChoice(BeamTypePicker, BeamSpecPicker, "BeamSec", Data.BeamSection, v => Data.BeamSection = v);
            ApplySectionChoice(BraceTypePicker, BraceSpecPicker, "BraceSec", Data.BraceSection, v => Data.BraceSection = v);
            SyncControlsFromData();
        }

        private void RestoreColumnSplit()
        {
            double ratio = UserSettings.GetDouble("Edit.SplitRatio", 0.0);
            if (ratio >= 0.25 && ratio <= 0.75 && ColSchematic != null && ColParams != null)
            {
                ColSchematic.Width = new GridLength(ratio, GridUnitType.Star);
                ColParams.Width = new GridLength(1.0 - ratio, GridUnitType.Star);
            }
        }

        private void SaveColumnSplit()
        {
            if (ColSchematic == null || ColParams == null) return;
            double wL = ColSchematic.ActualWidth;
            double wR = ColParams.ActualWidth;
            double sum = wL + wR;
            if (sum > 100 && wL > 50 && wR > 50)
            {
                UserSettings.SetDouble("Edit.SplitRatio", wL / sum);
            }
        }

        private void ApplySectionChoice(SectionTypePickerControl typePicker, SectionPickerControl specPicker, string sectionPart, string fallback, Action<string> assign)
        {
            string saved = UserSettings.GetString(SectionSettingKey(sectionPart), null);
            string savedTypeStr = UserSettings.GetString(SectionSettingKey(sectionPart + "Type"), null);

            SectionProfile matched = null;
            if (!string.IsNullOrWhiteSpace(saved))
            {
                matched = SectionCatalogService.TryFindByName(saved);
                // 若同时记录了截面类型，优先确保类型一致
                if (matched != null &&
                    !string.IsNullOrWhiteSpace(savedTypeStr) &&
                    Enum.TryParse(savedTypeStr, true, out SectionShapeType savedShape) &&
                    matched.Shape != savedShape)
                {
                    var byType = SectionCatalogService.GetByShapeType(savedShape);
                    var sameInType = byType.FirstOrDefault(x => string.Equals(x.Name, saved, StringComparison.OrdinalIgnoreCase));
                    if (sameInType != null) matched = sameInType;
                }
            }

            string preferred = matched != null ? matched.Name : fallback;
            ApplySectionToPickers(typePicker, specPicker, preferred);
            if (!string.IsNullOrEmpty(preferred)) assign(preferred);
        }

        /// <summary>按截面代号反推所属类型，同时同步“类型”下拉与“规格”下拉的筛选。</summary>
        private static void ApplySectionToPickers(SectionTypePickerControl typePicker, SectionPickerControl specPicker, string sectionName)
        {
            SectionShapeType? shape = null;
            if (!string.IsNullOrWhiteSpace(sectionName))
            {
                SectionProfile profile = SectionCatalogService.TryFindByName(sectionName);
                if (profile != null)
                    shape = profile.Shape;
            }

            if (typePicker != null)
            {
                typePicker.SelectedShapeType = shape;
                typePicker.SelectedCategory = shape.HasValue ? SectionProfile.GetCategory(shape.Value) : (SectionCategory?)null;
            }
            if (specPicker != null)
            {
                specPicker.FilterShapeType = shape;
                specPicker.SelectedSectionName = sectionName;
            }
        }

        private string SectionSettingKey(string part)
        {
            return "Edit." + Data.StructureType.ToString() + "." + part;
        }

        /// <summary>按当前构件类型分别记住「类型 + 截面」，避免门架、栏杆、管托互相串用。</summary>
        private void SaveLastSettings()
        {
            UserSettings.SetString("Edit.Material", CmbMaterial.SelectedItem as string);
            SaveSectionPair("ColSec", Data?.ColumnSection ?? ColSpecPicker?.SelectedSectionName);
            SaveSectionPair("BeamSec", Data?.BeamSection ?? BeamSpecPicker?.SelectedSectionName);
            SaveSectionPair("BraceSec", Data?.BraceSection ?? BraceSpecPicker?.SelectedSectionName);
            UserSettings.Save();
        }

        private void SaveSectionPair(string part, string sectionName)
        {
            UserSettings.SetString(SectionSettingKey(part), sectionName);
            SectionProfile prof = SectionCatalogService.TryFindByName(sectionName);
            UserSettings.SetString(SectionSettingKey(part + "Type"), prof != null ? prof.Shape.ToString() : null);
        }

        /// <summary>初始化原生 WPF 可折叠参数属性网格。</summary>
        private void InitParamPropertyGrid()
        {
            if (ParamPropertyGrid == null) return;
            ParamPropertyGrid.PropertyValueChanged += OnParamValueChanged;
        }

        /// <summary>PropertyGrid 值变化：写回已在模型里完成，这里同步隐藏控件与预览。</summary>
        private void OnParamValueChanged(string changedLabel)
        {
            if (_suppressParamSync || _isInitializing) return;

            _isInitializing = true;
            SyncControlsFromData();
            _isInitializing = false;

            if (changedLabel == "柱脚类型" || changedLabel == "配套管卡" ||
                changedLabel == "附加参数化螺栓" || changedLabel == "螺栓规格" ||
                changedLabel == "楼梯形式")
            {
                RefreshParamGrid();
            }
            else if (changedLabel == "轮廓形态" || changedLabel == "放置姿态" || changedLabel == "表面板型")
            {
                UpdatePerComponentFieldVisibilityAndLabels();
                RefreshParamGrid();
            }

            RefreshLivePreview();
        }

        /// <summary>根据当前构件类型的标签/可见性重建 PropertyGrid 字段。</summary>
        private void RefreshParamGrid()
        {
            if (ParamPropertyGrid == null) return;

            _suppressParamSync = true;
            ParamPropertyGrid.BindFields(BuildParamFieldSpecs());
            _suppressParamSync = false;
        }

        private static string StripLabel(string text, string fallback = null)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback ?? "参数";
            string s = text.Trim().TrimEnd(':', '：').Trim();
            return string.IsNullOrEmpty(s) ? (fallback ?? "参数") : s;
        }

        private static bool IsShown(UIElement el)
        {
            return el != null && el.Visibility == Visibility.Visible;
        }

        /// <summary>由既有标签控制与显隐状态构建 PropertyGrid 字段（不重复 30 种类型的映射规则）。</summary>
        private List<StructureParameterModel.FieldSpec> BuildParamFieldSpecs()
        {
            const string catBasic = "基本参数";
            const string catGeo = "几何尺寸 (mm)";
            const string catSec = "截面规格";
            bool isSingleMember = Data.StructureType == ParametricStructureType.LinearSteelMember ||
                                  Data.StructureType == ParametricStructureType.ArcSteelMember ||
                                  Data.StructureType == ParametricStructureType.SpiralSteelMember ||
                                  Data.StructureType == ParametricStructureType.SteelColumn ||
                                  Data.StructureType == ParametricStructureType.SteelPlate;

            var list = new List<StructureParameterModel.FieldSpec>
            {
                new StructureParameterModel.FieldSpec
                {
                    Label = "构件位号", Category = catBasic, ValueType = typeof(string),
                    Get = () => Data.Tag, Set = v => Data.Tag = (v as string) ?? string.Empty
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "材质", Category = catBasic, ValueType = typeof(string), IsMaterial = true,
                    Get = () => Data.Material, Set = v => Data.Material = (v as string) ?? "Q355B"
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblSpan.Text), Category = catGeo, ValueType = typeof(double),
                    Visible = IsShown(LblSpan), Get = () => Data.Span, Set = v =>
                    {
                        Data.Span = Convert.ToDouble(v);
                        if (Data.StructureType == ParametricStructureType.SteelPlate &&
                            Data.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
                        {
                            var pts = Data.GetPlateContourPoints();
                            bool isSimpleHoriz = pts.Count < 2 ||
                                (pts.Count == 2 &&
                                 Math.Abs(pts[0].X) < 1e-3 && Math.Abs(pts[0].Y) < 1e-3 &&
                                 Math.Abs(pts[1].Y) < 1e-3);
                            if (isSimpleHoriz)
                            {
                                Data.SetPlateContourPoints(new[]
                                {
                                    new Autodesk.AutoCAD.Geometry.Point2d(0.0, 0.0),
                                    new Autodesk.AutoCAD.Geometry.Point2d(Math.Max(100.0, Data.Span), 0.0)
                                });
                            }
                        }
                    }
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblLength.Text), Category = catGeo, ValueType = typeof(double),
                    Visible = IsShown(LblLength), Get = () => Data.Length, Set = v => Data.Length = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblHeight.Text), Category = catGeo, ValueType = typeof(double),
                    Visible = IsShown(LblHeight), Get = () => Data.Height, Set = v => Data.Height = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblSubHeight.Text), Category = catGeo, ValueType = typeof(double),
                    Visible = IsShown(LblSubHeight), Get = () => Data.SubHeight, Set = v => Data.SubHeight = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblBayCount.Text), Category = catGeo, ValueType = typeof(int),
                    Visible = IsShown(LblBayCount), Get = () => Data.BayCount, Set = v => Data.BayCount = Convert.ToInt32(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "旋转角 (°)", Category = catGeo, ValueType = typeof(double),
                    Get = () => Data.RotationDeg, Set = v => Data.RotationDeg = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblEndDz.Text), Category = catGeo, ValueType = typeof(double),
                    Visible = IsShown(TxtEndOffsetZ), Get = () => Data.EndPointOffsetZ, Set = v => Data.EndPointOffsetZ = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "初始标高 Z (mm)", Category = catGeo, ValueType = typeof(double),
                    Description = "构件插入点的世界坐标 Z 标高；锁定后 Jig 只取鼠标 XY。",
                    Visible = isSingleMember, Get = () => Data.OriginZ, Set = v => Data.OriginZ = Convert.ToDouble(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "锁定标高平面", Category = catGeo, ValueType = typeof(bool),
                    Description = "勾选后拾取点强制投影到初始标高 Z。",
                    Visible = isSingleMember, Get = () => Data.LockBaseElevation, Set = v => Data.LockBaseElevation = Convert.ToBoolean(v)
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "截面标高对齐", Category = catGeo, ValueType = typeof(SectionAlignment),
                    ConverterType = typeof(SectionAlignmentConverter),
                    Description = "中心/顶面(TOS)/底面(BOS)相对目标标高的对齐基准。",
                    Visible = Data.StructureType == ParametricStructureType.LinearSteelMember,
                    Get = () => Data.SectionAlign, Set = v => Data.SectionAlign = v is SectionAlignment a ? a : SectionAlignment.Center
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "型钢放置方向", Category = catGeo, ValueType = typeof(SectionPlacementOrientation),
                    ConverterType = typeof(SectionPlacementOrientationConverter),
                    Description = "控制型钢绕纵轴的放置姿态：侧立 0°、平放 90° 及 180°/270° 翻转。",
                    Visible = Data.StructureType == ParametricStructureType.LinearSteelMember,
                    Get = () => Data.SectionOrientation, Set = v => Data.SectionOrientation = v is SectionPlacementOrientation o ? o : SectionPlacementOrientation.Vertical
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = "平面基线对齐", Category = catGeo, ValueType = typeof(PlanBaselineAlignment),
                    ConverterType = typeof(PlanBaselineAlignmentConverter),
                    Description = "控制型钢在平面内相对绘制基线的横向对齐：中心/左侧/右侧对齐。",
                    Visible = Data.StructureType == ParametricStructureType.LinearSteelMember,
                    Get = () => Data.PlanAlign, Set = v => Data.PlanAlign = v is PlanBaselineAlignment pa ? pa : PlanBaselineAlignment.Center
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblColSec.Text), Category = catSec, ValueType = typeof(string), IsSection = true,
                    Visible = IsShown(ColTypePicker), Get = () => Data.ColumnSection, Set = v => Data.ColumnSection = (v as string) ?? Data.ColumnSection
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblBeamSec.Text), Category = catSec, ValueType = typeof(string), IsSection = true,
                    Visible = IsShown(BeamTypePicker), Get = () => Data.BeamSection, Set = v => Data.BeamSection = (v as string) ?? Data.BeamSection
                },
                new StructureParameterModel.FieldSpec
                {
                    Label = StripLabel(LblBraceSec.Text), Category = catSec, ValueType = typeof(string), IsSection = true,
                    Visible = IsShown(BraceTypePicker), Get = () => Data.BraceSection, Set = v => Data.BraceSection = (v as string) ?? Data.BraceSection
                }
            };

            if (Data.StructureType == ParametricStructureType.StairAssembly)
            {
                bool isDoubleFlight = Data.StairLayout == StairLayoutMode.DoubleFlightParallel ||
                                      Data.StairLayout == StairLayoutMode.DoubleFlightLTurn;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "楼梯形式", Category = catGeo, ValueType = typeof(StairLayoutMode),
                    ConverterType = typeof(StairLayoutModeConverter),
                    Description = "支持单跑（带顶部平台）、一字单跑（带中间平台）、双跑平行折返（U形180°）与双跑转角（L形90°）。",
                    Visible = true,
                    Get = () => Data.StairLayout,
                    Set = v => Data.StairLayout = v is StairLayoutMode m ? m : StairLayoutMode.SingleFlight
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "向左折返/转角", Category = catGeo, ValueType = typeof(bool),
                    Description = "默认向右（顺时针）折返/转角；勾选后镜像为向左（逆时针）折返/转角。",
                    Visible = isDoubleFlight,
                    Get = () => Data.StairTurnLeft,
                    Set = v => Data.StairTurnLeft = v is bool b && b
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "梯井间隙 (mm)", Category = catGeo, ValueType = typeof(double),
                    Description = "双跑平行折返两梯段之间的净距；0 表示按梯宽×0.18 自动取值（150~300mm）。",
                    Visible = Data.StairLayout == StairLayoutMode.DoubleFlightParallel,
                    Get = () => Data.StairWellGap,
                    Set = v => Data.StairWellGap = Math.Max(0.0, Math.Min(1200.0, Convert.ToDouble(v)))
                });
            }

            if (Data.StructureType == ParametricStructureType.SteelPlate)
            {
                const string catPlate = "钢板参数";
                bool is3dPresetPlate = Data.PlateShapeMode == SteelPlateShapeMode.TriangularWeir ||
                                       Data.PlateShapeMode == SteelPlateShapeMode.RectangularTrough ||
                                       Data.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper ||
                                       Data.PlateShapeMode == SteelPlateShapeMode.PathExtruded;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "轮廓形态", Category = catPlate, ValueType = typeof(SteelPlateShapeMode),
                    ConverterType = typeof(SteelPlateShapeModeConverter),
                    Description = "支持矩形钢板、异形多边形、折板/瓦楞钢板及三角堰板、矩形水槽、锥形泥斗预设。",
                    Visible = true,
                    Get = () => Data.PlateShapeMode,
                    Set = v =>
                    {
                        Data.PlateShapeMode = v is SteelPlateShapeMode m ? m : SteelPlateShapeMode.Rectangle;
                        if (Data.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                        {
                            if (Data.Span < 400.0) Data.Span = 1200.0;
                            if (Data.Height < 150.0) Data.Height = 350.0;
                        }
                        else if (Data.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                        {
                            if (Data.Span < 400.0) Data.Span = 2000.0;
                            if (Data.Length < 150.0) Data.Length = 500.0;
                            if (Data.Height < 150.0) Data.Height = 400.0;
                        }
                        else if (Data.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                        {
                            if (Data.Span < 400.0) Data.Span = 1600.0;
                            if (Data.Length < 400.0) Data.Length = 1600.0;
                            if (Data.Height < 300.0) Data.Height = 1200.0;
                        }
                        else if (Data.PlateShapeMode == SteelPlateShapeMode.PathExtruded)
                        {
                            if (Data.Height < 150.0) Data.Height = 600.0;
                            if (Data.PlateWaveHeight <= 1.0) Data.PlateWaveHeight = 40.0;
                            if (Data.PlateWaveLength < 20.0) Data.PlateWaveLength = 160.0;
                            if (Data.GetPlateContourPoints().Count < 2)
                            {
                                Data.SetPlateContourPoints(new[]
                                {
                                    new Autodesk.AutoCAD.Geometry.Point2d(0.0, 0.0),
                                    new Autodesk.AutoCAD.Geometry.Point2d(Math.Max(100.0, Data.Span), 0.0)
                                });
                            }
                        }
                    }
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "放置姿态", Category = catPlate, ValueType = typeof(SteelPlateOrientation),
                    ConverterType = typeof(SteelPlateOrientationConverter),
                    Description = "水平板沿 Z 向挤出板厚；竖向板沿两点方向延伸，Z 向为板高。",
                    Visible = !is3dPresetPlate,
                    Get = () => Data.PlateOrientation,
                    Set = v => Data.PlateOrientation = v is SteelPlateOrientation o ? o : SteelPlateOrientation.Horizontal
                });
                bool isPathWave = Data.PlateShapeMode == SteelPlateShapeMode.PathExtruded;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "波高 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "瓦楞/折板波峰单侧高度（0 表示直壁板，建议 20~150 mm）。",
                    Visible = isPathWave,
                    Get = () => Data.PlateWaveHeight,
                    Set = v => Data.PlateWaveHeight = Math.Max(0.0, Math.Min(300.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "波长 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "瓦楞/折板完整周期长度（20~1000 mm）。",
                    Visible = isPathWave,
                    Get = () => Data.PlateWaveLength,
                    Set = v => Data.PlateWaveLength = Math.Max(20.0, Math.Min(1000.0, Convert.ToDouble(v)))
                });
                bool isWeir = Data.PlateShapeMode == SteelPlateShapeMode.TriangularWeir;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "缺口顶宽 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "三角堰单个 V 型缺口顶部开口宽度（40~600 mm）。",
                    Visible = isWeir,
                    Get = () => Data.PlateWeirNotchWidth,
                    Set = v => Data.PlateWeirNotchWidth = Math.Max(40.0, Math.Min(600.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "缺口深度 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "三角堰单个 V 型缺口竖向深度（20~400 mm）。",
                    Visible = isWeir,
                    Get = () => Data.PlateWeirNotchDepth,
                    Set = v => Data.PlateWeirNotchDepth = Math.Max(20.0, Math.Min(400.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "缺口数量", Category = catPlate, ValueType = typeof(int),
                    Description = "沿堰板顶边均布的 V 型缺口个数（1~20）。",
                    Visible = isWeir,
                    Get = () => Data.PlateWeirNotchCount,
                    Set = v => Data.PlateWeirNotchCount = Math.Max(1, Math.Min(20, Convert.ToInt32(v)))
                });
                bool isHopper = Data.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "底口长 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "锥形泥斗底部排泥口 X 向长度（60~4000 mm）。",
                    Visible = isHopper,
                    Get = () => Data.PlateBottomWidth,
                    Set = v => Data.PlateBottomWidth = Math.Max(60.0, Math.Min(4000.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "底口宽 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "锥形泥斗底部排泥口 Y 向宽度（60~4000 mm）。",
                    Visible = isHopper,
                    Get = () => Data.PlateBottomLength,
                    Set = v => Data.PlateBottomLength = Math.Max(60.0, Math.Min(4000.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "表面板型", Category = catPlate, ValueType = typeof(SteelPlateSurfaceType),
                    ConverterType = typeof(SteelPlateSurfaceTypeConverter),
                    Description = "普通光面钢板按理论厚度计重；花纹钢板按 GB/T 3277 分项统计。",
                    Visible = true,
                    Get = () => Data.PlateSurfaceType,
                    Set = v => Data.PlateSurfaceType = v is SteelPlateSurfaceType t ? t : SteelPlateSurfaceType.Plain
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "板厚 t (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "钢板厚度（2~200 mm）。",
                    Visible = true,
                    Get = () => Data.PlateThickness,
                    Set = v => Data.PlateThickness = Math.Max(2.0, Math.Min(200.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "附加参数化螺栓", Category = catPlate, ValueType = typeof(bool),
                    Description = "在钢板上按行列布置参数化高强螺栓，随板材一起生成并单独计入算量。",
                    Visible = true,
                    Get = () => Data.PlateBoltEnabled,
                    Set = v => Data.PlateBoltEnabled = v is bool b ? b : Convert.ToBoolean(v)
                });
                bool showPlateBolts = Data.PlateBoltEnabled;
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓规格", Category = catPlate, ValueType = typeof(string),
                    ConverterType = typeof(PlateBoltSpecConverter),
                    Description = "从标准螺栓库选择螺栓规格，自动同步公称直径与推荐最小边距。",
                    Visible = showPlateBolts,
                    Get = () => Data.PlateBoltDesignation,
                    Set = v =>
                    {
                        string raw = v as string;
                        string desig = BoltCatalogService.TryParseDesignationFromDisplay(raw) ?? raw;
                        if (string.IsNullOrWhiteSpace(desig)) return;

                        double prevRec = BoltCatalogService.GetRecommendedEdgeMarginMm(
                            BoltCatalogService.GetByDesignation(Data.PlateBoltDesignation));
                        bool wasDefaultMargin = Data.PlateBoltEdgeMargin <= 0 ||
                                                Math.Abs(Data.PlateBoltEdgeMargin - 50.0) < 0.01 ||
                                                Math.Abs(Data.PlateBoltEdgeMargin - prevRec) < 0.01;

                        Data.PlateBoltDesignation = desig;
                        var bolt = BoltCatalogService.GetByDesignation(desig);
                        if (bolt != null)
                        {
                            Data.PlateBoltDiameter = bolt.DiameterMm;
                            double recMargin = BoltCatalogService.GetRecommendedEdgeMarginMm(bolt);
                            if (wasDefaultMargin || Data.PlateBoltEdgeMargin < recMargin)
                            {
                                Data.PlateBoltEdgeMargin = recMargin;
                            }
                        }
                    }
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓等级", Category = catPlate, ValueType = typeof(string),
                    ConverterType = typeof(PlateBoltGradeConverter),
                    Description = "螺栓性能等级（4.8 / 8.8S / 10.9S / Q235B锚栓）。",
                    Visible = showPlateBolts,
                    Get = () => string.IsNullOrWhiteSpace(Data.PlateBoltGrade) ? "10.9S" : Data.PlateBoltGrade,
                    Set = v => Data.PlateBoltGrade = string.IsNullOrWhiteSpace(v as string) ? "10.9S" : ((string)v).Trim()
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓行数", Category = catPlate, ValueType = typeof(int),
                    Description = "沿板宽（水平板）或板高（竖向板）方向的螺栓排数。",
                    Visible = showPlateBolts,
                    Get = () => Data.PlateBoltRows,
                    Set = v => Data.PlateBoltRows = Math.Max(1, Math.Min(20, Convert.ToInt32(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓列数", Category = catPlate, ValueType = typeof(int),
                    Description = "沿板长方向的螺栓列数。",
                    Visible = showPlateBolts,
                    Get = () => Data.PlateBoltColumns,
                    Set = v => Data.PlateBoltColumns = Math.Max(1, Math.Min(20, Convert.ToInt32(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓边距 (mm)", Category = catPlate, ValueType = typeof(double),
                    Description = "最外排螺栓中心到板边的最小距离。",
                    Visible = showPlateBolts,
                    Get = () => Data.PlateBoltEdgeMargin,
                    Set = v => Data.PlateBoltEdgeMargin = Math.Max(10.0, Math.Min(500.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "螺栓长度 (mm，0=自动)", Category = catPlate, ValueType = typeof(double),
                    Description = "0 表示按板厚与螺栓规格自动计算长度。",
                    Visible = showPlateBolts,
                    Get = () => Data.PlateBoltLength,
                    Set = v => Data.PlateBoltLength = Math.Max(0.0, Math.Min(500.0, Convert.ToDouble(v)))
                });
            }

            // 仅型钢立柱、近竖直直线型钢或已附加柱脚的构件显示柱脚基础参数；斜撑与水平横梁不显示多余柱脚字段
            bool isVerticalLinear = Data.StructureType == ParametricStructureType.LinearSteelMember &&
                                    Data.Span <= 50.0 && Math.Abs(Data.EndPointOffsetZ) > 200.0;
            bool supportsBase = Data.StructureType == ParametricStructureType.SteelColumn ||
                                isVerticalLinear ||
                                Data.BaseType != ColumnBaseType.None;
            if (supportsBase)
            {
                const string catBase = "柱脚基础";
                ColumnBaseType bt = Data.BaseType;
                bool hasSteelBase = bt != ColumnBaseType.None;
                bool hasRibs = bt == ColumnBaseType.RigidStiffenedBase ||
                               bt == ColumnBaseType.ConcretePedestalBase ||
                               bt == ColumnBaseType.ShoeBoxBase;
                bool hasBolts = bt == ColumnBaseType.HingedBasePlate ||
                                bt == ColumnBaseType.RigidStiffenedBase ||
                                bt == ColumnBaseType.ShoeBoxBase ||
                                bt == ColumnBaseType.ConcretePedestalBase;
                bool hasPedestal = bt == ColumnBaseType.ConcretePedestalBase;

                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "柱脚类型", Category = catBase, ValueType = typeof(ColumnBaseType),
                    ConverterType = typeof(ColumnBaseTypeConverter),
                    Description = "与柱身关联的柱脚/垫板/基础墩形式；修改柱子尺寸或截面时自动随柱更新。",
                    Visible = true,
                    Get = () => Data.BaseType,
                    Set = v => Data.BaseType = v is ColumnBaseType t ? t : ColumnBaseType.None
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "底板厚度 t (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasSteelBase,
                    Get = () => Data.BasePlateThickness,
                    Set = v => Data.BasePlateThickness = Math.Max(6.0, Math.Min(80.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "底板外扩边距 (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasSteelBase,
                    Get = () => Data.BasePlateMargin,
                    Set = v => Data.BasePlateMargin = Math.Max(40.0, Math.Min(800.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "加劲肋/靴板高度 (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasRibs,
                    Get = () => Data.BaseStiffenerHeight,
                    Set = v => Data.BaseStiffenerHeight = Math.Max(60.0, Math.Min(1200.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "地脚螺栓直径 (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasBolts,
                    Get = () => Data.AnchorBoltDia,
                    Set = v => Data.AnchorBoltDia = Math.Max(12.0, Math.Min(64.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "地脚螺栓数量", Category = catBase, ValueType = typeof(int),
                    Visible = hasBolts,
                    Get = () => Data.AnchorBoltCount,
                    Set = v => Data.AnchorBoltCount = Math.Max(4, Math.Min(12, Convert.ToInt32(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "基础墩长度 L (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasPedestal,
                    Get = () => Data.PedestalLength,
                    Set = v => Data.PedestalLength = Math.Max(200.0, Math.Min(10000.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "基础墩宽度 B (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasPedestal,
                    Get = () => Data.PedestalWidth,
                    Set = v => Data.PedestalWidth = Math.Max(200.0, Math.Min(10000.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "基础墩埋深 H (mm)", Category = catBase, ValueType = typeof(double),
                    Visible = hasPedestal,
                    Get = () => Data.PedestalDepth,
                    Set = v => Data.PedestalDepth = Math.Max(100.0, Math.Min(6000.0, Convert.ToDouble(v)))
                });
            }

            // 管道支吊架：生根形式、安装方向与配套管卡参数
            if (Data.IsPipeSupport)
            {
                const string catSupport = "支吊架生根与管卡";
                bool selfPipeBound = Data.StructureType == ParametricStructureType.PipeSingleRodHanger ||
                                     Data.StructureType == ParametricStructureType.PipeTrunnionSupport ||
                                     Data.StructureType == ParametricStructureType.PipeAdjustableSupport;
                bool hasClamp = !selfPipeBound && Data.PipeClamp != PipeClampType.None;
                bool supportsInvert = Data.StructureType == ParametricStructureType.PipeTriangularSupport ||
                                      Data.StructureType == ParametricStructureType.PipeLFrameSupport ||
                                      Data.StructureType == ParametricStructureType.PipeTFrameSupport ||
                                      Data.StructureType == ParametricStructureType.PipePortalSupport;
                string invertLabel = Data.StructureType == ParametricStructureType.PipeTriangularSupport
                    ? "上斜拉模式(倒三角)"
                    : "倒装/吊装模式";

                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "生根形式", Category = catSupport, ValueType = typeof(SupportRootType),
                    ConverterType = typeof(SupportRootTypeConverter),
                    Description = "选择焊接生根、混凝土膨胀/化学锚板、地面底板或预埋钢板。",
                    Visible = true,
                    Get = () => Data.SupportRoot,
                    Set = v => Data.SupportRoot = v is SupportRootType rt ? rt : SupportRootType.WallExpansionPlate
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = invertLabel, Category = catSupport, ValueType = typeof(bool),
                    Description = "切换正装（落地/下撑）与倒装（顶板吊挂/上拉）。",
                    Visible = supportsInvert,
                    Get = () => Data.SupportInverted,
                    Set = v => Data.SupportInverted = Convert.ToBoolean(v)
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "配套管卡", Category = catSupport, ValueType = typeof(PipeClampType),
                    ConverterType = typeof(PipeClampTypeConverter),
                    Description = "横梁上附加的标准 U 型管卡、双螺栓管夹或导向限位块。",
                    Visible = !selfPipeBound,
                    Get = () => Data.PipeClamp,
                    Set = v => Data.PipeClamp = v is PipeClampType ct ? ct : PipeClampType.None
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "公称管径 DN (mm)", Category = catSupport, ValueType = typeof(double),
                    Description = "自动映射国标钢管外径与推荐管卡/抱箍/弧托规格。",
                    Visible = selfPipeBound || hasClamp,
                    Get = () => Data.PipeNominalDia,
                    Set = v => Data.PipeNominalDia = Math.Max(15.0, Math.Min(1200.0, Convert.ToDouble(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "并排管道数量", Category = catSupport, ValueType = typeof(int),
                    Description = "横梁上并排布置的管道/管卡数量（1~6）。",
                    Visible = hasClamp,
                    Get = () => Data.PipeCount,
                    Set = v => Data.PipeCount = Math.Max(1, Math.Min(6, Convert.ToInt32(v)))
                });
                list.Add(new StructureParameterModel.FieldSpec
                {
                    Label = "管道中心距 (mm, 0自动)", Category = catSupport, ValueType = typeof(double),
                    Description = "多管并排时的中心间距；填 0 按横梁净长自动均布。",
                    Visible = hasClamp,
                    Get = () => Data.PipeSpacing,
                    Set = v => Data.PipeSpacing = Math.Max(0.0, Math.Min(5000.0, Convert.ToDouble(v)))
                });
            }

            return list;
        }

        private void SyncControlsFromData()
        {
            TxtTag.Text = Data.Tag;
            if (!string.IsNullOrEmpty(Data.Material))
            {
                if (!CmbMaterial.Items.Contains(Data.Material)) CmbMaterial.Items.Add(Data.Material);
                CmbMaterial.SelectedItem = Data.Material;
            }
            TxtSpan.Text = Data.Span.ToString("0.#", CultureInfo.InvariantCulture);
            TxtLength.Text = Data.Length.ToString("0.#", CultureInfo.InvariantCulture);
            TxtHeight.Text = Data.Height.ToString("0.#", CultureInfo.InvariantCulture);
            TxtSubHeight.Text = Data.SubHeight.ToString("0.#", CultureInfo.InvariantCulture);
            TxtBayCount.Text = Data.BayCount.ToString(CultureInfo.InvariantCulture);
            TxtRotationDeg.Text = Data.RotationDeg.ToString("0.#", CultureInfo.InvariantCulture);
            TxtEndOffsetZ.Text = Data.EndPointOffsetZ.ToString("0.#", CultureInfo.InvariantCulture);

            ApplySectionToPickers(ColTypePicker, ColSpecPicker, Data.ColumnSection);
            ApplySectionToPickers(BeamTypePicker, BeamSpecPicker, Data.BeamSection);
            ApplySectionToPickers(BraceTypePicker, BraceSpecPicker, Data.BraceSection);
        }

        private const string PresetPlaceholder = "-- 选择参数模板快速套用 --";
        private readonly List<string> _currentPresetLabels = new List<string>();

        /// <summary>重新加载当前构件类型可用的参数模板（自带 3 种内置预设 + 真实用户模板）。</summary>
        private void ReloadPresetsForCurrentType()
        {
            _currentTemplates = StructureTemplateStore.GetForTypeWithBuiltIn(Data.StructureType);
            _currentPresetLabels.Clear();
            _currentPresetLabels.Add(PresetPlaceholder);
            foreach (StructureTemplate tpl in _currentTemplates)
            {
                string prefix = tpl.IsBuiltIn ? "[内置] " : (tpl.IsGeneric ? "[通用] " : "[模板] ");
                _currentPresetLabels.Add(prefix + tpl.Name);
            }

            _isInitializing = true;
            CmbPreset.ItemsSource = new List<string>(_currentPresetLabels);
            CmbPreset.SelectedItem = PresetPlaceholder;
            _isInitializing = false;
        }

        private void OnPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            string selectedLabel = CmbPreset.SelectedItem as string;
            int labelIdx = string.IsNullOrEmpty(selectedLabel) ? -1 : _currentPresetLabels.IndexOf(selectedLabel);
            int idx = labelIdx - 1;
            if (idx < 0 || idx >= _currentTemplates.Count) return;

            StructureTemplate tpl = _currentTemplates[idx];

            _isInitializing = true;
            // 模板整体套用（保留当前位号、插入点与坐标系）
            tpl.ApplyTo(Data);
            SyncControlsFromData();
            _isInitializing = false;

            UpdatePerComponentFieldVisibilityAndLabels();
            RefreshLivePreview();
            SetInlineHint($"已套用模板「{tpl.Name}」");
        }

        /// <summary>就地展开模板名称/备注输入区，不弹独立对话框。</summary>
        private void OnSaveAsTemplateClick(object sender, RoutedEventArgs e)
        {
            if (GridTemplateSave.Visibility == Visibility.Visible)
            {
                GridTemplateSave.Visibility = Visibility.Collapsed;
                return;
            }

            // 若当前构件隶属自由组合体，先明确询问“整组存为组合体模板”或“仅存当前单根”，避免用户误存
            if (Data != null && Data.HasAssemblyGroup)
            {
                MessageBoxResult choice = MessageBox.Show(
                    this,
                    $"当前构件属于自由组合体「{Data.AssemblyGroupName}」。\n\n" +
                    "· 选择「是」：将整组构件保存为「自由组合体模板」（可在「管理 → 自由组合体模板」一键跨图放置）。\n" +
                    "· 选择「否」：仅将当前单根构件的参数保存为单构件模板。\n" +
                    "· 选择「取消」：取消保存。",
                    "存为模板 — 检测到自由组合体",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                if (choice == MessageBoxResult.Cancel) return;
                _pendingSaveAsAssembly = (choice == MessageBoxResult.Yes);
            }
            else
            {
                _pendingSaveAsAssembly = false;
            }

            if (_pendingSaveAsAssembly)
            {
                string grpName = string.IsNullOrWhiteSpace(Data.AssemblyGroupName) ? "组合体" : Data.AssemblyGroupName;
                TxtTemplateName.Text = string.Format(CultureInfo.CurrentCulture, "{0} {1:MMdd-HHmm}", grpName, DateTime.Now);
                TxtTemplateNote.Text = $"源自组合体 {grpName}";
            }
            else
            {
                TxtTemplateName.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    "{0} {1:MMdd-HHmm}",
                    Data.StructureTypeDisplayName,
                    DateTime.Now);
                TxtTemplateNote.Text = Data != null && Data.HasAssemblyGroup ? $"单根参数（原属 {Data.AssemblyGroupName}）" : string.Empty;
            }

            GridTemplateSave.Visibility = Visibility.Visible;
            TxtTemplateName.Focus();
            TxtTemplateName.SelectAll();
        }

        /// <summary>确认保存模板（就地输入，保存结果写状态提示，不弹窗）。</summary>
        private void OnConfirmSaveTemplateClick(object sender, RoutedEventArgs e)
        {
            string name = (TxtTemplateName.Text ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                TxtTemplateName.Focus();
                return;
            }

            if (!TryReadFormToData(out string err))
            {
                SetInlineHint(err);
                return;
            }

            try
            {
                if (_pendingSaveAsAssembly && Data != null && Data.HasAssemblyGroup)
                {
                    var doc = Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument;
                    if (doc != null)
                    {
                        var members = AssemblyGroupService.CollectGroupMembers(doc.Database, Data.AssemblyGroupId);
                        if (members.Count > 0)
                        {
                            int currentIndex = members.FindIndex(m =>
                                string.Equals(m.Tag, Data.Tag, StringComparison.OrdinalIgnoreCase));
                            if (currentIndex >= 0)
                                members[currentIndex] = Data.Clone();
                            else
                                members.Add(Data.Clone());

                            AssemblyTemplate asmTpl = AssemblyTemplate.CreateFromStructures(
                                name, (TxtTemplateNote.Text ?? string.Empty).Trim(), members);
                            if (asmTpl != null)
                            {
                                AssemblyTemplateStore.SaveOrUpdate(asmTpl);
                                _pendingSaveAsAssembly = false;
                                GridTemplateSave.Visibility = Visibility.Collapsed;
                                SetInlineHint($"已将整组「{Data.AssemblyGroupName}」（{members.Count}件）存为自由组合体模板「{asmTpl.Name}」，请在「模板管理」(SS_TEMPLATES) 中跨图放置");
                                return;
                            }
                        }
                    }
                    _pendingSaveAsAssembly = false;
                    SetInlineHint("未能读取组合体成员，已改为保存当前单根构件模板");
                }

                StructureTemplate tpl = StructureTemplate.FromParams(
                    Data, name, TxtTemplateNote.Text);

                StructureTemplateStore.Save(tpl);
                ReloadPresetsForCurrentType();

                _pendingSaveAsAssembly = false;
                GridTemplateSave.Visibility = Visibility.Collapsed;
                SetInlineHint($"已存为模板「{tpl.Name}」");
            }
            catch (Exception ex)
            {
                SetInlineHint("保存失败：" + ex.Message);
            }
        }

        private void OnCancelSaveTemplateClick(object sender, RoutedEventArgs e)
        {
            _pendingSaveAsAssembly = false;
            GridTemplateSave.Visibility = Visibility.Collapsed;
        }

        /// <summary>在窗口底部就地显示一条提示，不弹窗。</summary>
        private void SetInlineHint(string text)
        {
            if (TxtHint == null) return;
            TxtHint.Text = text ?? string.Empty;
        }

        /// <summary>打开模板管理窗口（管理窗口内部不弹提示，全部走状态栏）。</summary>
        private void OnManageTemplatesClick(object sender, RoutedEventArgs e)
        {
            var win = new TemplateManagerWindow() { Owner = this };
            win.ShowDialog();

            StructureTemplateStore.Reload();
            AssemblyTemplateStore.Reload();
            ReloadPresetsForCurrentType();
            SetInlineHint("模板列表已刷新");
        }

        private void UpdatePlacementButtons()
        {
            if (BtnSinglePt == null || BtnLinearTwoPt == null) return;

            if (ZonePlacementPanel != null)
            {
                bool showZoneMode = !IsEditMode && !ChainPlacementMode && Data != null && Data.IsZoneAssembly;
                ZonePlacementPanel.Visibility = showZoneMode ? Visibility.Visible : Visibility.Collapsed;
            }

            if (IsEditMode)
            {
                BtnSinglePt.Visibility = Visibility.Collapsed;
                BtnLinearTwoPt.Visibility = Visibility.Collapsed;
                return;
            }

            BtnSinglePt.Visibility = Visibility.Visible;

            if (ChainPlacementMode)
            {
                BtnSinglePt.Content = "开始连续绘制";
                BtnSinglePt.IsDefault = true;
                BtnLinearTwoPt.Visibility = Visibility.Collapsed;
                return;
            }

            if (Data.RequiresPickedCurve)
            {
                BtnSinglePt.Visibility = Visibility.Collapsed;
                BtnLinearTwoPt.Visibility = Visibility.Visible;
                BtnLinearTwoPt.Content = Data.PickedCurveButtonText;
                BtnLinearTwoPt.IsDefault = true;
                BtnSinglePt.IsDefault = false;
                ApplyActionStyle(BtnSinglePt, false);
                ApplyActionStyle(BtnLinearTwoPt, true);
                return;
            }

            if (Data.StructureType == ParametricStructureType.SteelPlate &&
                Data.PlateShapeMode == SteelPlateShapeMode.Polygon)
            {
                BtnSinglePt.Content = "逐点绘制轮廓";
                BtnLinearTwoPt.Visibility = Visibility.Visible;
                BtnLinearTwoPt.Content = "拾取闭合多段线";
                BtnLinearTwoPt.IsDefault = true;
                BtnSinglePt.IsDefault = false;
                ApplyActionStyle(BtnSinglePt, false);
                ApplyActionStyle(BtnLinearTwoPt, true);
                return;
            }

            BtnSinglePt.Content = "单点放置";
            bool canLinear = Data.SupportsTwoPointDraw;
            BtnLinearTwoPt.Visibility = canLinear ? Visibility.Visible : Visibility.Collapsed;
            BtnLinearTwoPt.Content = Data.TwoPointButtonText;
            BtnLinearTwoPt.IsDefault = canLinear && Data.PrefersLinearTwoPointDraw;
            BtnSinglePt.IsDefault = !BtnLinearTwoPt.IsDefault;
            ApplyActionStyle(BtnSinglePt, BtnSinglePt.IsDefault);
            ApplyActionStyle(BtnLinearTwoPt, BtnLinearTwoPt.IsDefault);
        }

        private void BuildAvailableTypeList()
        {
            _availableTypes.Clear();
            foreach (ParametricStructureType t in Enum.GetValues(typeof(ParametricStructureType)))
            {
                var probe = new SteelStructureParams { StructureType = t };
                if (ChainPlacementMode && !probe.SupportsChainDraw) continue;
                _availableTypes.Add(t);
            }
        }

        private static string DisplayNameOf(ParametricStructureType t)
        {
            return new SteelStructureParams { StructureType = t }.StructureTypeDisplayName;
        }

        private sealed class ParametricTypeListItem
        {
            public ParametricStructureType Type { get; set; }
            public string DisplayName { get; set; }
            public string Category { get; set; }
        }

        /// <summary>
        /// 初始化左侧“构件类型”列表：所有类型可搜索、可选择；锁定类型的编辑场景隐藏列表。
        /// </summary>
        private void InitializeTypeCatalog()
        {
            if (LstParamTypes == null) return;

            if (LockStructureType)
            {
                PanelTypeList.Visibility = Visibility.Collapsed;
                SplitTypeList.Visibility = Visibility.Collapsed;
                ColTypeList.Width = new GridLength(0);
                ColTypeList.MinWidth = 0;
                return;
            }

            _typeItems.Clear();
            foreach (ParametricStructureType t in _availableTypes)
            {
                StandardCatalogEntry entry = ComponentStandardRegistry.GetByStructureType(t);
                _typeItems.Add(new ParametricTypeListItem
                {
                    Type = t,
                    DisplayName = DisplayNameOf(t),
                    Category = entry?.SubGroup ?? entry?.Category ?? string.Empty
                });
            }

            LstParamTypes.ItemsSource = _typeItems;
            _typeView = CollectionViewSource.GetDefaultView(_typeItems);
            _typeView.Filter = FilterTypeListItem;
            UpdateTypeCount();

            SyncTypeListFromCombo();
        }

        private bool FilterTypeListItem(object item)
        {
            if (!(item is ParametricTypeListItem typeItem)) return false;

            string keyword = (TxtTypeSearch?.Text ?? string.Empty).Trim();
            if (keyword.Length == 0) return true;

            return (typeItem.DisplayName?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0
                || (typeItem.Category?.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0;
        }

        private void UpdateTypeCount()
        {
            if (TxtTypeCount == null) return;
            int visible = _typeView?.Cast<object>().Count() ?? _typeItems.Count;
            TxtTypeCount.Text = $"显示 {visible} / {_typeItems.Count} 种";
        }

        private void OnTypeSearchChanged(object sender, TextChangedEventArgs e)
        {
            _typeView?.Refresh();
            UpdateTypeCount();
        }

        private void OnParamTypeListChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_suppressTypeSync || _isInitializing) return;
            if (!(LstParamTypes.SelectedItem is ParametricTypeListItem item)) return;

            int idx = _availableTypes.IndexOf(item.Type);
            if (idx >= 0 && CmbStructureType.SelectedIndex != idx)
            {
                _suppressTypeSync = true;
                CmbStructureType.SelectedIndex = idx;
                _suppressTypeSync = false;
            }
        }

        private void SyncTypeListFromCombo()
        {
            if (_suppressTypeSync || LstParamTypes == null || _typeItems.Count == 0) return;

            ParametricStructureType current = GetSelectedType();
            ParametricTypeListItem item = _typeItems.FirstOrDefault(x => x.Type == current);
            if (item == null) return;

            _suppressTypeSync = true;
            LstParamTypes.SelectedItem = item;
            LstParamTypes.ScrollIntoView(item);
            _suppressTypeSync = false;
        }

        private static void SetRowVisible(UIElement label, UIElement input, bool visible)
        {
            Visibility v = visible ? Visibility.Visible : Visibility.Collapsed;
            label.Visibility = v;
            input.Visibility = v;
        }

        private static void SetSectionRowVisible(TextBlock lbl, SectionTypePickerControl typePicker, SectionPickerControl specPicker, bool visible)
        {
            Visibility v = visible ? Visibility.Visible : Visibility.Collapsed;
            lbl.Visibility = v;
            if (typePicker != null) typePicker.Visibility = v;
            if (specPicker != null) specPicker.Visibility = v;
        }

        private void OnColTypeChanged(object sender, EventArgs e)
        {
            if (_isInitializing) return;
            ApplySectionType(ColTypePicker, ColSpecPicker);
        }

        private void OnBeamTypeChanged(object sender, EventArgs e)
        {
            if (_isInitializing) return;
            ApplySectionType(BeamTypePicker, BeamSpecPicker);
        }

        private void OnBraceTypeChanged(object sender, EventArgs e)
        {
            if (_isInitializing) return;
            ApplySectionType(BraceTypePicker, BraceSpecPicker);
        }

        /// <summary>“类型”变更后，把筛选同步到“规格”下拉，并保证规格选中项落在筛选结果内。</summary>
        private void ApplySectionType(SectionTypePickerControl typePicker, SectionPickerControl specPicker)
        {
            if (specPicker == null) return;
            specPicker.FilterCategory = typePicker?.SelectedCategory;
            specPicker.FilterShapeType = typePicker?.SelectedShapeType;
            specPicker.EnsureSelectionInFilteredList();
            RefreshLivePreview();
        }

        private void OnStructureTypeChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializing) return;
            SaveLastSettings();
            ParametricStructureType type = GetSelectedType();
            string tag = Data.Tag;
            string material = CmbMaterial.SelectedItem as string ?? Data.Material;
            double rotation = Data.RotationDeg;
            SteelStructureParams fresh = ModelingCommands.CreateDefaultParamsForType(type);
            fresh.Tag = tag;
            if (!string.IsNullOrEmpty(material)) fresh.Material = material;
            fresh.RotationDeg = rotation;
            if ((type == ParametricStructureType.SteelColumn || type == ParametricStructureType.LinearSteelMember) &&
                Data.BaseType != ColumnBaseType.None)
            {
                fresh.BaseType = Data.BaseType;
                fresh.BasePlateThickness = Data.BasePlateThickness;
                fresh.BasePlateMargin = Data.BasePlateMargin;
                fresh.BaseStiffenerHeight = Data.BaseStiffenerHeight;
                fresh.AnchorBoltDia = Data.AnchorBoltDia;
                fresh.AnchorBoltCount = Data.AnchorBoltCount;
                fresh.PedestalWidth = Data.PedestalWidth;
                fresh.PedestalLength = Data.PedestalLength;
                fresh.PedestalDepth = Data.PedestalDepth;
            }
            Data = fresh;
            if (!LockStructureType)
            {
                Title = ChainPlacementMode
                    ? $"连续绘制 - {Data.StructureTypeDisplayName}"
                    : Data.StructureTypeDisplayName;
            }
            _isInitializing = true;
            TxtTag.Text = Data.Tag;
            ApplyRememberedSections();
            ReloadPresetsForCurrentType();
            _isInitializing = false;
            UpdatePerComponentFieldVisibilityAndLabels();
            UpdatePlacementButtons();
            RefreshLivePreview();
            SyncTypeListFromCombo();
        }

        private ParametricStructureType GetSelectedType()
        {
            int idx = CmbStructureType.SelectedIndex;
            return idx >= 0 && idx < _availableTypes.Count ? _availableTypes[idx] : Data.StructureType;
        }

        private void UpdatePerComponentFieldVisibilityAndLabels()
        {
            ParametricStructureType st = Data.StructureType;

            SetRowVisible(LblSpan, TxtSpan, true);
            SetRowVisible(LblLength, TxtLength, true);
            SetRowVisible(LblHeight, TxtHeight, true);
            SetRowVisible(LblSubHeight, TxtSubHeight, true);
            SetRowVisible(LblBayCount, TxtBayCount, false);
            SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
            SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, true);
            SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, true);
            SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, true);

            switch (st)
            {
                case ParametricStructureType.PortalFrame:
                    LblSpan.Text = "跨度 B (mm):";
                    LblHeight.Text = "柱高 H (mm):";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    LblColSec.Text = "立柱截面:";
                    LblBeamSec.Text = "主梁截面:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.MultiSpanPortalFrame:
                    LblSpan.Text = "总跨度 B (mm):";
                    LblHeight.Text = "柱高 H (mm):";
                    LblBayCount.Text = "跨数 N (2~6):";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "立柱截面:";
                    LblBeamSec.Text = "主梁截面:";
                    LblBraceSec.Text = "隅撑截面:";
                    break;

                case ParametricStructureType.BracedFrame:
                    LblSpan.Text = "跨度 B (mm):";
                    LblHeight.Text = "总高 H (mm):";
                    LblSubHeight.Text = "中梁标高 h1:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "立柱截面:";
                    LblBeamSec.Text = "横梁截面:";
                    LblBraceSec.Text = "斜撑截面:";
                    break;

                case ParametricStructureType.DoubleTierFrame:
                    LblSpan.Text = "管廊跨度 B:";
                    LblHeight.Text = "顶层标高 H:";
                    LblSubHeight.Text = "一层标高 h1:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "立柱截面:";
                    LblBeamSec.Text = "横梁截面:";
                    LblBraceSec.Text = "隅撑截面:";
                    break;

                case ParametricStructureType.MultiBaySpaceFrame:
                    LblSpan.Text = "横向跨度 B:";
                    LblLength.Text = "纵向进深 L:";
                    LblHeight.Text = "顶层标高 H:";
                    LblSubHeight.Text = "一层标高 h1:";
                    LblColSec.Text = "框架柱截面:";
                    LblBeamSec.Text = "主梁截面:";
                    LblBraceSec.Text = "次梁/斜撑:";
                    break;

                case ParametricStructureType.CantileverBracket:
                    LblSpan.Text = "挑出长度 L:";
                    LblHeight.Text = "立柱高度 H:";
                    LblSubHeight.Text = "斜撑落差 h1:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "附墙柱截面:";
                    LblBeamSec.Text = "挑梁截面:";
                    LblBraceSec.Text = "斜撑截面:";
                    break;

                case ParametricStructureType.SpacePlatform:
                    LblSpan.Text = "平台跨度 B:";
                    LblLength.Text = "平台长度 L:";
                    LblHeight.Text = "平台标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblColSec.Text = "平台柱截面:";
                    LblBeamSec.Text = "主梁截面:";
                    LblBraceSec.Text = "次梁截面:";
                    break;

                case ParametricStructureType.CantileverWalkway:
                    LblSpan.Text = "走道总长 L:";
                    LblLength.Text = "走道宽度 W:";
                    LblHeight.Text = "安装标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblColSec.Text = "牛腿梁截面:";
                    LblBeamSec.Text = "走道边梁:";
                    LblBraceSec.Text = "三角斜撑:";
                    break;

                case ParametricStructureType.RoofTruss:
                    LblSpan.Text = "屋架跨度 B:";
                    LblHeight.Text = "柱顶檐高 H:";
                    LblSubHeight.Text = "屋脊矢高 h1:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "桁架柱截面:";
                    LblBeamSec.Text = "上下弦截面:";
                    LblBraceSec.Text = "腹杆截面:";
                    break;

                case ParametricStructureType.PipeBridgeTruss:
                    LblSpan.Text = "廊桥跨度 L:";
                    LblLength.Text = "廊桥净宽 W:";
                    LblHeight.Text = "桁架高度 H:";
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    LblColSec.Text = "弦杆截面:";
                    LblBeamSec.Text = "横梁截面:";
                    LblBraceSec.Text = "腹杆截面:";
                    break;

                case ParametricStructureType.SpiralStair:
                    LblSpan.Text = "盘梯外径 D:";
                    LblLength.Text = "踏步净宽 W:";
                    LblHeight.Text = "爬升总高 H:";
                    LblSubHeight.Text = "旋转角度 (°):";
                    LblColSec.Text = "螺旋斜梁:";
                    LblBeamSec.Text = "栏杆扶手:";
                    LblBraceSec.Text = "踏步板截面:";
                    break;

                case ParametricStructureType.StraightStair:
                    LblSpan.Text = "水平投影长 L:";
                    LblLength.Text = "梯段净宽 W:";
                    LblHeight.Text = "爬升层高 H:";
                    LblSubHeight.Text = "扶手高度 h1:";
                    LblColSec.Text = "梯梁(斜梁):";
                    LblBeamSec.Text = "栏杆扶手管:";
                    LblBraceSec.Text = "踏步板截面:";
                    break;

                case ParametricStructureType.SafetyCagedLadder:
                    LblSpan.Text = "直梯净宽 W:";
                    LblLength.Text = "护笼直径 D:";
                    LblHeight.Text = "爬升高度 H:";
                    LblSubHeight.Text = "起笼高度 h1:";
                    LblColSec.Text = "立管截面:";
                    LblBeamSec.Text = "踏棍/护笼:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.HandrailGuardrail:
                    LblSpan.Text = "栏杆总长 L:";
                    LblHeight.Text = "栏杆高度 H:";
                    LblSubHeight.Text = "立柱间距 S:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "立柱截面:";
                    LblBeamSec.Text = "扶手横杆:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.LinearSteelMember:
                    LblSpan.Text = "水平长度 L:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblHeight, TxtHeight, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, true);
                    LblColSec.Text = "型钢截面:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.SteelColumn:
                    LblHeight.Text = "柱高 H (mm):";
                    SetRowVisible(LblSpan, TxtSpan, false);
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "型钢截面:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.SteelPlate:
                    if (Data.PlateShapeMode == SteelPlateShapeMode.Polygon)
                    {
                        SetRowVisible(LblSpan, TxtSpan, false);
                        SetRowVisible(LblLength, TxtLength, false);
                        SetRowVisible(LblHeight, TxtHeight, false);
                    }
                    else if (Data.PlateShapeMode == SteelPlateShapeMode.TriangularWeir)
                    {
                        LblSpan.Text = "堰板长 L (mm):";
                        LblHeight.Text = "堰板高 H (mm):";
                        SetRowVisible(LblSpan, TxtSpan, true);
                        SetRowVisible(LblLength, TxtLength, false);
                        SetRowVisible(LblHeight, TxtHeight, true);
                    }
                    else if (Data.PlateShapeMode == SteelPlateShapeMode.RectangularTrough)
                    {
                        LblSpan.Text = "水槽长 L (mm):";
                        LblLength.Text = "水槽宽 B (mm):";
                        LblHeight.Text = "水槽深 H (mm):";
                        SetRowVisible(LblSpan, TxtSpan, true);
                        SetRowVisible(LblLength, TxtLength, true);
                        SetRowVisible(LblHeight, TxtHeight, true);
                    }
                    else if (Data.PlateShapeMode == SteelPlateShapeMode.ConicalSludgeHopper)
                    {
                        LblSpan.Text = "上口长 L (mm):";
                        LblLength.Text = "上口宽 B (mm):";
                        LblHeight.Text = "泥斗高 H (mm):";
                        SetRowVisible(LblSpan, TxtSpan, true);
                        SetRowVisible(LblLength, TxtLength, true);
                        SetRowVisible(LblHeight, TxtHeight, true);
                    }
                    else if (Data.PlateOrientation == SteelPlateOrientation.Vertical)
                    {
                        LblSpan.Text = "板长 L (mm):";
                        LblHeight.Text = "板高 H (mm):";
                        SetRowVisible(LblSpan, TxtSpan, true);
                        SetRowVisible(LblLength, TxtLength, false);
                        SetRowVisible(LblHeight, TxtHeight, true);
                    }
                    else
                    {
                        LblSpan.Text = "板长 L (mm):";
                        LblLength.Text = "板宽 B (mm):";
                        SetRowVisible(LblSpan, TxtSpan, true);
                        SetRowVisible(LblLength, TxtLength, true);
                        SetRowVisible(LblHeight, TxtHeight, false);
                    }
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, false);
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeCantileverSupport:
                    LblSpan.Text = "悬挑长度 L:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblHeight, TxtHeight, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, false);
                    LblBeamSec.Text = "悬臂横梁:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeTriangularSupport:
                    LblSpan.Text = "悬挑长度 L:";
                    LblHeight.Text = "支撑高度 H:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, false);
                    LblBeamSec.Text = "水平横梁:";
                    LblBraceSec.Text = "斜撑/斜拉杆:";
                    break;

                case ParametricStructureType.PipeLFrameSupport:
                    LblSpan.Text = "横担长度 L:";
                    LblHeight.Text = "立杆高度 H:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "立柱/立杆:";
                    LblBeamSec.Text = "悬挑横担:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeTFrameSupport:
                    LblSpan.Text = "横担总宽 B:";
                    LblHeight.Text = "立柱高度 H:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "中央立柱:";
                    LblBeamSec.Text = "顶部/底部横担:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipePortalSupport:
                    LblSpan.Text = "门架跨度 B:";
                    LblHeight.Text = "门架高度 H:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "门架立柱:";
                    LblBeamSec.Text = "门架横梁:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeSingleRodHanger:
                    LblHeight.Text = "吊杆高度 H:";
                    SetRowVisible(LblSpan, TxtSpan, false);
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, false);
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeDoubleRodHanger:
                    LblSpan.Text = "横担长度 B:";
                    LblHeight.Text = "吊杆高度 H:";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    SetSectionRowVisible(LblColSec, ColTypePicker, ColSpecPicker, false);
                    LblBeamSec.Text = "吊架横担:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeTrunnionSupport:
                    LblHeight.Text = "支腿高度 H:";
                    SetRowVisible(LblSpan, TxtSpan, false);
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "支腿圆管:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeAdjustableSupport:
                    LblHeight.Text = "支架总高 H:";
                    SetRowVisible(LblSpan, TxtSpan, false);
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "外套圆管:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.ArcSteelMember:
                    LblSpan.Text = "圆弧半径 R:";
                    LblSubHeight.Text = "扫掠角 (°):";
                    SetRowVisible(LblLength, TxtLength, false);
                    SetRowVisible(LblHeight, TxtHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, true);
                    LblColSec.Text = "型钢截面:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.SpiralSteelMember:
                    LblSpan.Text = "螺旋高度 H:";
                    LblLength.Text = "底部半径 R:";
                    LblSubHeight.Text = "螺旋圈数 n:";
                    SetRowVisible(LblHeight, TxtHeight, false);
                    SetRowVisible(LblEndDz, TxtEndOffsetZ, false);
                    LblColSec.Text = "型钢截面:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.VesselSupport:
                    LblSpan.Text = "容器外径 DN:";
                    LblLength.Text = "鞍座宽度 B:";
                    LblHeight.Text = "中心标高 H:";
                    LblSubHeight.Text = "包角 (°):";
                    LblColSec.Text = "底板/腹板:";
                    LblBeamSec.Text = "弧面板截面:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.TowerCircularPlatform:
                    LblSpan.Text = "塔体外径 DN:";
                    LblLength.Text = "平台环宽 W:";
                    LblHeight.Text = "牛腿高差 H:";
                    LblSubHeight.Text = "平台包角 (°):";
                    LblColSec.Text = "牛腿主梁:";
                    LblBeamSec.Text = "内外环梁:";
                    LblBraceSec.Text = "牛腿斜撑:";
                    break;

                case ParametricStructureType.VerticalVesselSkirt:
                    LblSpan.Text = "裙座外径 DN:";
                    LblLength.Text = "底环板宽 B:";
                    LblHeight.Text = "裙座总高 H:";
                    LblSubHeight.Text = "引出孔径 d:";
                    LblBayCount.Text = "座圈筋板数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "筒壁参考:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeShoeSupport:
                    LblSpan.Text = "管道外径 DN:";
                    LblLength.Text = "管托长度 L:";
                    LblHeight.Text = "管中心高 H:";
                    LblSubHeight.Text = "底板宽度 B:";
                    LblColSec.Text = "底板/腹板:";
                    LblBeamSec.Text = "弧形鞍板:";
                    LblBraceSec.Text = "双螺栓管卡:";
                    break;

                case ParametricStructureType.TankRoofHandrail:
                    LblSpan.Text = "储罐直径 D:";
                    LblHeight.Text = "栏杆高度 H:";
                    LblSubHeight.Text = "环绕包角 (°):";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "栏杆立柱:";
                    LblBeamSec.Text = "环形扶手管:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.SubstationGantryFrame:
                    LblSpan.Text = "构架跨度 B:";
                    LblLength.Text = "A字柱根开 L:";
                    LblHeight.Text = "横梁标高 H:";
                    LblSubHeight.Text = "避雷针高 h1:";
                    LblColSec.Text = "A字柱主材:";
                    LblBeamSec.Text = "格构梁弦杆:";
                    LblBraceSec.Text = "格构腹杆:";
                    break;

                case ParametricStructureType.CableTrenchSupport:
                    LblSpan.Text = "电缆沟总长 L:";
                    LblLength.Text = "托臂挑宽 W:";
                    LblHeight.Text = "立柱总高 H:";
                    LblSubHeight.Text = "层间净距 s:";
                    LblBayCount.Text = "托臂层数 (2~6):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "预埋槽钢柱:";
                    LblBeamSec.Text = "角钢托臂:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.CraneRunwayGirder:
                    LblSpan.Text = "吊车梁跨度 L:";
                    LblLength.Text = "制动板宽 B:";
                    LblHeight.Text = "吊车梁高 H:";
                    LblSubHeight.Text = "加劲肋间距 s:";
                    LblColSec.Text = "主梁参考:";
                    LblBeamSec.Text = "制动边梁:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.CrossBracingFrame:
                    LblSpan.Text = "厂房柱距 L:";
                    LblHeight.Text = "厂房柱高 H:";
                    LblSubHeight.Text = "牛腿标高 h1:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblColSec.Text = "厂房主柱:";
                    LblBeamSec.Text = "刚性系杆:";
                    LblBraceSec.Text = "交叉斜撑:";
                    break;

                case ParametricStructureType.SubstationLightningMast:
                    LblSpan.Text = "塔底根开 B:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblHeight.Text = "格构塔高 H:";
                    LblSubHeight.Text = "避雷针高 h1:";
                    LblBayCount.Text = "塔身分节数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "塔柱主材:";
                    LblBeamSec.Text = "顶部避雷针:";
                    LblBraceSec.Text = "塔身腹杆:";
                    break;

                case ParametricStructureType.SubstationEquipmentSupport:
                    LblSpan.Text = "支架柱距 B:";
                    LblLength.Text = "设备法兰宽 W:";
                    LblHeight.Text = "支架总高 H:";
                    LblSubHeight.Text = "顶梁悬挑:";
                    LblColSec.Text = "支架立柱:";
                    LblBeamSec.Text = "顶部承重梁:";
                    LblBraceSec.Text = "系杆与斜撑:";
                    break;

                case ParametricStructureType.SubstationBusbarBridge:
                    LblSpan.Text = "母线总长 L:";
                    LblLength.Text = "相间跨宽 W:";
                    LblHeight.Text = "横梁标高 H:";
                    LblSubHeight.Text = "绝缘子座高:";
                    LblBayCount.Text = "支架分跨数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "支撑立柱:";
                    LblBeamSec.Text = "支撑横梁:";
                    LblBraceSec.Text = "绝缘子底座:";
                    break;

                case ParametricStructureType.SubstationTransformerFirewallFrame:
                    LblSpan.Text = "防火墙长 L:";
                    LblLength.Text = "墙柱翼缘宽:";
                    LblHeight.Text = "防火墙高 H:";
                    LblSubHeight.Text = "墙梁间距 s:";
                    LblBayCount.Text = "柱距分跨数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "防火墙立柱:";
                    LblBeamSec.Text = "抗风横梁:";
                    LblBraceSec.Text = "柱间风撑:";
                    break;

                case ParametricStructureType.SubstationGISPlatform:
                    LblSpan.Text = "平台总长 L:";
                    LblLength.Text = "平台宽度 W:";
                    LblHeight.Text = "平台标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblBayCount.Text = "柱距分跨数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "平台立柱:";
                    LblBeamSec.Text = "平台主次梁:";
                    LblBraceSec.Text = "护栏与爬梯:";
                    break;

                case ParametricStructureType.SubstationTransformerGantry:
                    LblSpan.Text = "构架跨度 B:";
                    LblLength.Text = "格构柱宽 W:";
                    LblHeight.Text = "横梁标高 H:";
                    LblSubHeight.Text = "地线柱高 h1:";
                    LblBayCount.Text = "柱身分节数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "格构柱主材:";
                    LblBeamSec.Text = "格构横梁:";
                    LblBraceSec.Text = "柱梁腹杆:";
                    break;

                case ParametricStructureType.SubstationCapacitorRack:
                    LblSpan.Text = "台架总长 L:";
                    LblLength.Text = "台架宽度 W:";
                    LblHeight.Text = "台架总高 H:";
                    LblSubHeight.Text = "底层净高 h1:";
                    LblBayCount.Text = "构架层数 (2~4):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "台架立柱:";
                    LblBeamSec.Text = "单元支撑梁:";
                    LblBraceSec.Text = "托梁与斜撑:";
                    break;

                case ParametricStructureType.SubstationCableBridge:
                    LblSpan.Text = "桥架总长 L:";
                    LblLength.Text = "托臂总宽 W:";
                    LblHeight.Text = "顶层标高 H:";
                    LblSubHeight.Text = "层间净距 s:";
                    LblBayCount.Text = "桥架层数 (1~3):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "桥架立柱:";
                    LblBeamSec.Text = "托臂横担:";
                    LblBraceSec.Text = "纵向边槽钢:";
                    break;

                case ParametricStructureType.GableEndWindColumnFrame:
                    LblSpan.Text = "山墙跨度 B:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblHeight.Text = "檐口高度 H:";
                    LblSubHeight.Text = "屋脊矢高 f:";
                    LblBayCount.Text = "抗风柱间数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "边柱/抗风柱:";
                    LblBeamSec.Text = "屋面斜梁:";
                    LblBraceSec.Text = "墙梁/斜撑:";
                    break;

                case ParametricStructureType.MezzanineCompositeFrame:
                    LblSpan.Text = "夹层宽度 B:";
                    LblLength.Text = "夹层总长 L:";
                    LblHeight.Text = "夹层标高 H:";
                    SetRowVisible(LblSubHeight, TxtSubHeight, false);
                    LblBayCount.Text = "纵向跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "夹层立柱:";
                    LblBeamSec.Text = "主框架梁:";
                    LblBraceSec.Text = "次梁/斜撑:";
                    break;

                case ParametricStructureType.CrossoverStairBridge:
                    LblSpan.Text = "过桥顶跨度 B:";
                    LblLength.Text = "梯段净宽 W:";
                    LblHeight.Text = "桥面标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblColSec.Text = "平台柱/主梁:";
                    LblBeamSec.Text = "梯梁斜梁:";
                    LblBraceSec.Text = "护栏/斜撑:";
                    break;

                case ParametricStructureType.CantileverInspectionPlatform:
                    LblSpan.Text = "悬挑长度 B:";
                    LblLength.Text = "平台宽度 L:";
                    LblHeight.Text = "平台标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblColSec.Text = "附墙立柱:";
                    LblBeamSec.Text = "悬挑主梁:";
                    LblBraceSec.Text = "斜撑/护栏:";
                    break;

                case ParametricStructureType.HeatExchangerRackFrame:
                    LblSpan.Text = "框架宽度 B:";
                    LblLength.Text = "框架总长 L:";
                    LblHeight.Text = "框架总高 H:";
                    LblSubHeight.Text = "底层标高 h1:";
                    LblBayCount.Text = "换热器层数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "框架立柱:";
                    LblBeamSec.Text = "承重横梁/纵梁:";
                    LblBraceSec.Text = "抽芯吊梁/斜撑:";
                    break;

                case ParametricStructureType.FlareStackGuyedTower:
                    LblSpan.Text = "塔底根开 B:";
                    SetRowVisible(LblLength, TxtLength, false);
                    LblHeight.Text = "塔架总高 H:";
                    LblSubHeight.Text = "塔顶缩口 B1:";
                    LblBayCount.Text = "塔身节间数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "塔架主肢:";
                    LblBeamSec.Text = "水平横杆:";
                    LblBraceSec.Text = "交叉腹杆:";
                    break;

                case ParametricStructureType.ConveyorGalleryTruss:
                    LblSpan.Text = "通廊跨度 L:";
                    LblLength.Text = "通廊净宽 W:";
                    LblHeight.Text = "桁架高度 H:";
                    LblSubHeight.Text = "支腿高度 h1:";
                    LblBayCount.Text = "桁架节间数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "通廊支腿:";
                    LblBeamSec.Text = "桁架弦杆:";
                    LblBraceSec.Text = "腹杆/水平撑:";
                    break;

                case ParametricStructureType.SpaceBarrelVaultTruss:
                    LblSpan.Text = "拱壳跨度 B:";
                    LblLength.Text = "纵向总长 L:";
                    LblHeight.Text = "支座标高 H:";
                    LblSubHeight.Text = "拱壳矢高 f:";
                    LblBayCount.Text = "纵向分格数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "拱壳支座柱:";
                    LblBeamSec.Text = "拱向主肋:";
                    LblBraceSec.Text = "纵向系杆/斜杆:";
                    break;

                case ParametricStructureType.SubstationSwitchyardAssembly:
                    LblSpan.Text = "构架总宽 W:";
                    LblLength.Text = "区域进深 D:";
                    LblHeight.Text = "龙门顶高 H:";
                    LblSubHeight.Text = "母线标高 h1:";
                    LblBayCount.Text = "间隔跨数 (1~4):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "A字柱/母线柱:";
                    LblBeamSec.Text = "格构横梁:";
                    LblBraceSec.Text = "横腹杆/地线柱:";
                    break;

                case ParametricStructureType.IndustrialCorridorAssembly:
                    LblSpan.Text = "管廊总长 L:";
                    LblLength.Text = "管廊净宽 W:";
                    LblHeight.Text = "顶层标高 H:";
                    LblSubHeight.Text = "走道标高 h1:";
                    LblBayCount.Text = "纵向跨数 (2~8):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "管廊立柱:";
                    LblBeamSec.Text = "横梁/纵梁:";
                    LblBraceSec.Text = "托架/护栏/梯梁:";
                    break;

                case ParametricStructureType.PlatformAssembly:
                    LblSpan.Text = "平台总长 B:";
                    LblLength.Text = "平台宽度 L:";
                    LblHeight.Text = "平台标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblBayCount.Text = "柱距分格数:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "平台立柱:";
                    LblBeamSec.Text = "平台主梁:";
                    LblBraceSec.Text = "次梁/支撑:";
                    break;

                case ParametricStructureType.ColumnRowAssembly:
                    LblSpan.Text = "单跨柱距 B:";
                    LblLength.Text = "柱列总长 L:";
                    LblHeight.Text = "厂房柱高 H:";
                    LblSubHeight.Text = "吊车梁标高 h1:";
                    LblBayCount.Text = "立柱数量 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "厂房立柱:";
                    LblBeamSec.Text = "吊车梁/系杆:";
                    LblBraceSec.Text = "柱撑/牛腿:";
                    break;

                case ParametricStructureType.PipeRackAssembly:
                    LblSpan.Text = "管廊宽度 B:";
                    LblLength.Text = "管廊总长 L:";
                    LblHeight.Text = "顶层标高 H:";
                    LblSubHeight.Text = "层间净高 h1:";
                    LblBayCount.Text = "纵向跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "管廊立柱:";
                    LblBeamSec.Text = "横梁/纵梁:";
                    LblBraceSec.Text = "柱间支撑:";
                    break;

                case ParametricStructureType.StairAssembly:
                    LblSpan.Text = "水平投影 L:";
                    LblLength.Text = "梯段净宽 W:";
                    LblHeight.Text = "爬升高度 H:";
                    LblSubHeight.Text = "扶手高度 h1:";
                    LblBayCount.Text = "踏步数 (0自动):";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "梯梁/平台梁:";
                    SetSectionRowVisible(LblBeamSec, BeamTypePicker, BeamSpecPicker, false);
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PortalHallAssembly:
                    LblSpan.Text = "厂房跨度 B:";
                    LblLength.Text = "厂房总长 L:";
                    LblHeight.Text = "檐口高度 H:";
                    LblSubHeight.Text = "屋脊矢高 h1:";
                    LblBayCount.Text = "纵向跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "厂房钢柱:";
                    LblBeamSec.Text = "屋面斜梁:";
                    LblBraceSec.Text = "系杆/支撑:";
                    break;

                case ParametricStructureType.WalkwayBridgeAssembly:
                    LblSpan.Text = "通廊总长 L:";
                    LblLength.Text = "通廊净宽 W:";
                    LblHeight.Text = "桥面标高 H:";
                    LblSubHeight.Text = "护栏高度 h1:";
                    LblBayCount.Text = "支墩跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "支墩立柱:";
                    LblBeamSec.Text = "通廊主梁:";
                    LblBraceSec.Text = "次梁/支撑:";
                    break;

                case ParametricStructureType.EquipmentFrameAssembly:
                    LblSpan.Text = "横向总跨 B:";
                    LblLength.Text = "纵向进深 L:";
                    LblHeight.Text = "框架总高 H:";
                    LblSubHeight.Text = "单层层高 h1:";
                    LblBayCount.Text = "横向跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "框架立柱:";
                    LblBeamSec.Text = "各层主梁:";
                    LblBraceSec.Text = "次梁/支撑:";
                    break;

                case ParametricStructureType.CanopyAssembly:
                    LblSpan.Text = "雨棚总长 L:";
                    LblLength.Text = "悬挑宽度 W:";
                    LblHeight.Text = "檐口高度 H:";
                    LblSubHeight.Text = "坡度起拱 h1:";
                    LblBayCount.Text = "柱距跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "雨棚立柱:";
                    LblBeamSec.Text = "悬挑斜梁:";
                    LblBraceSec.Text = "檩条/斜撑:";
                    break;

                // ---- 扩展管道支吊架 (IDs 44..51) ----
                case ParametricStructureType.PipeSpringHanger:
                case ParametricStructureType.PipeConstantSpringHanger:
                case ParametricStructureType.PipeSwayBraceSnubber:
                    LblSpan.Text = "安装跨距 B:";
                    LblLength.Text = "套筒/行程 L:";
                    LblHeight.Text = "吊杆总高 H:";
                    LblSubHeight.Text = "管中心高 h1:";
                    LblColSec.Text = "吊杆/套筒:";
                    LblBeamSec.Text = "辅助横梁:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.PipeGuideStopSupport:
                case ParametricStructureType.PipeAnchorFixedSupport:
                case ParametricStructureType.PipeSlidingPtfeShoe:
                case ParametricStructureType.PipeCryogenicInsulatedSupport:
                case ParametricStructureType.PipeRiserClampSupport:
                    LblSpan.Text = "管托/限位宽 B:";
                    LblLength.Text = "支座长度 L:";
                    LblHeight.Text = "支座高度 H:";
                    LblSubHeight.Text = "隔热/板厚 h1:";
                    LblColSec.Text = "支座主型钢:";
                    LblBeamSec.Text = "底板/限位块:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                // ---- 扩展工业与特种构件 (IDs 52..59) ----
                case ParametricStructureType.SpaceGridTruss:
                case ParametricStructureType.DiagonalSquarePyramidGrid:
                case ParametricStructureType.TriangularPyramidGrid:
                case ParametricStructureType.HoneycombSpaceGrid:
                    LblSpan.Text = "网架 X 跨度 B:";
                    LblLength.Text = "网架 Y 跨度 L:";
                    LblHeight.Text = "网架厚度 H:";
                    LblSubHeight.Text = "支座高度 h1:";
                    LblBayCount.Text = "网格格数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "上下弦杆:";
                    LblBeamSec.Text = "斜腹杆:";
                    LblBraceSec.Text = "球节点/支座:";
                    break;

                case ParametricStructureType.BoxGirderBeam:
                case ParametricStructureType.CompositeFloorBeam:
                case ParametricStructureType.MonorailHoistBeam:
                    LblSpan.Text = "梁计算跨度 L:";
                    LblLength.Text = "截面宽度 B:";
                    LblHeight.Text = "截面高度 H:";
                    LblSubHeight.Text = "板厚/加劲 h1:";
                    LblColSec.Text = "主梁截面:";
                    LblBeamSec.Text = "翼缘/加劲:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.LatticeLacedColumn:
                case ParametricStructureType.GableEndColumn:
                    LblSpan.Text = "柱宽/肢距 B:";
                    LblLength.Text = "柱深/底板 L:";
                    LblHeight.Text = "柱总高度 H:";
                    LblSubHeight.Text = "缀条间距 h1:";
                    LblBayCount.Text = "缀条节数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "柱肢主截面:";
                    LblBeamSec.Text = "横缀条:";
                    LblBraceSec.Text = "斜缀条/柱脚:";
                    break;

                case ParametricStructureType.PurlinGirtSystem:
                case ParametricStructureType.WallGirtBeam:
                case ParametricStructureType.RoofHorizontalBracing:
                case ParametricStructureType.LongitudinalTieStrut:
                case ParametricStructureType.KneeBraceStrut:
                case ParametricStructureType.SagRodBracing:
                case ParametricStructureType.RoofSteelGutter:
                    LblSpan.Text = "跨度/柱距 L:";
                    LblLength.Text = "布设宽度 B:";
                    LblHeight.Text = "安装标高/深 H:";
                    LblSubHeight.Text = "间距/坡高 h1:";
                    LblBayCount.Text = "布置道数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "主构件截面:";
                    LblBeamSec.Text = "拉条/系杆:";
                    LblBraceSec.Text = "支撑/托架:";
                    break;

                case ParametricStructureType.SteelChimneyStack:
                case ParametricStructureType.WindTurbineTower:
                case ParametricStructureType.StorageTankShell:
                    LblSpan.Text = "底部直径 D1:";
                    LblLength.Text = "顶部直径 D2:";
                    LblHeight.Text = "筒体总高 H:";
                    LblSubHeight.Text = "壁厚/平台 h1:";
                    LblBayCount.Text = "筒节段数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "筒壁/法兰:";
                    LblBeamSec.Text = "加强圈/平台:";
                    SetSectionRowVisible(LblBraceSec, BraceTypePicker, BraceSpecPicker, false);
                    break;

                case ParametricStructureType.EquipmentSkidBase:
                case ParametricStructureType.EnergyStoragePlatform:
                case ParametricStructureType.PipeSaddleSupport:
                    LblSpan.Text = "底座宽度 B:";
                    LblLength.Text = "底座长度 L:";
                    LblHeight.Text = "底座高度 H:";
                    LblSubHeight.Text = "垫板/弧高 h1:";
                    LblBayCount.Text = "横梁道数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "主纵梁:";
                    LblBeamSec.Text = "横向次梁:";
                    LblBraceSec.Text = "吊耳/加劲:";
                    break;

                case ParametricStructureType.SteelSiloHopper:
                    LblSpan.Text = "筒仓直径 D:";
                    LblLength.Text = "出料口径 d:";
                    LblHeight.Text = "仓体总高 H:";
                    LblSubHeight.Text = "锥斗高度 h1:";
                    LblBayCount.Text = "支腿根数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "仓壁/支腿:";
                    LblBeamSec.Text = "环梁/加劲:";
                    LblBraceSec.Text = "柱间支撑:";
                    break;

                // ---- Round 3 厂房门架与多高层体系 (IDs 79..95) ----
                case ParametricStructureType.SingleSlopePortalFrame:
                case ParametricStructureType.HighLowSpanPortalFrame:
                case ParametricStructureType.CranePortalFrame:
                case ParametricStructureType.SkylightPortalFrame:
                    LblSpan.Text = "刚架跨度 B:";
                    LblLength.Text = "纵向总长 L:";
                    LblHeight.Text = "檐口高度 H:";
                    LblSubHeight.Text = "屋脊/高差 h1:";
                    LblBayCount.Text = "纵向跨数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "刚架钢柱:";
                    LblBeamSec.Text = "屋面钢梁:";
                    LblBraceSec.Text = "系杆/支撑:";
                    break;

                case ParametricStructureType.EccentricBracedFrame:
                case ParametricStructureType.BucklingRestrainedBraceFrame:
                case ParametricStructureType.MultiTierPipeRack:
                case ParametricStructureType.FurnaceSteelFrame:
                case ParametricStructureType.ColdBoxSteelFrame:
                    LblSpan.Text = "框架跨度 B:";
                    LblLength.Text = "框架进深 L:";
                    LblHeight.Text = "框架总高 H:";
                    LblSubHeight.Text = "标准层高 h1:";
                    LblBayCount.Text = "跨数/层数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "框架钢柱:";
                    LblBeamSec.Text = "框架钢梁:";
                    LblBraceSec.Text = "支撑/耗能杆:";
                    break;

                case ParametricStructureType.OutriggerTruss:
                case ParametricStructureType.BeltTruss:
                case ParametricStructureType.TransferTruss:
                case ParametricStructureType.BeamStringStructure:
                case ParametricStructureType.TriangularPipeTruss:
                case ParametricStructureType.TrapezoidalPipeTruss:
                case ParametricStructureType.PedestrianOverpassBridge:
                    LblSpan.Text = "桁架/主跨 L:";
                    LblLength.Text = "截面宽度 B:";
                    LblHeight.Text = "桁架高度 H:";
                    LblSubHeight.Text = "矢高/垂度 h1:";
                    LblBayCount.Text = "节间格数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "上下弦杆:";
                    LblBeamSec.Text = "腹杆/撑杆:";
                    LblBraceSec.Text = "拉索/联结系:";
                    break;

                case ParametricStructureType.SphericalDomeShell:
                    LblSpan.Text = "球壳跨度 D:";
                    LblLength.Text = "环向分段 L:";
                    LblHeight.Text = "矢高 H:";
                    LblSubHeight.Text = "支座标高 h1:";
                    LblBayCount.Text = "环向圈数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "径向肋杆:";
                    LblBeamSec.Text = "环向杆件:";
                    LblBraceSec.Text = "斜向腹杆:";
                    break;

                case ParametricStructureType.AFrameSubstationGantry:
                case ParametricStructureType.FixedPvMountingRack:
                case ParametricStructureType.TrackingPvMountingRack:
                case ParametricStructureType.CurtainWallMullionFrame:
                case ParametricStructureType.BillboardTrafficPole:
                    LblSpan.Text = "跨度/悬臂 B:";
                    LblLength.Text = "排架长度 L:";
                    LblHeight.Text = "结构总高 H:";
                    LblSubHeight.Text = "倾角/横梁高 h1:";
                    LblBayCount.Text = "跨数/柱数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "主立柱:";
                    LblBeamSec.Text = "横梁/檩条:";
                    LblBraceSec.Text = "斜撑/拉杆:";
                    break;

                case ParametricStructureType.SteelBoxGirderBridge:
                case ParametricStructureType.SteelBoxGirderBridgeSingleCell:
                case ParametricStructureType.SteelBoxGirderBridgeMultiCell:
                case ParametricStructureType.SteelBoxGirderBridgeStreamlined:
                    LblSpan.Text = "桥梁跨径 L:";
                    LblLength.Text = "桥面宽度 B:";
                    LblHeight.Text = "箱梁高度 h:";
                    LblSubHeight.Text = "横隔板间距 a:";
                    LblBayCount.Text = "横隔板节间数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "横隔板竖肋:";
                    LblBeamSec.Text = "箱梁主纵梁:";
                    LblBraceSec.Text = "加劲纵横肋:";
                    break;

                case ParametricStructureType.SteelTiedArchBridge:
                    LblSpan.Text = "拱桥跨径 L:";
                    LblLength.Text = "桥面宽度 B:";
                    LblHeight.Text = "拱肋矢高 f:";
                    LblSubHeight.Text = "系杆截面高 h1:";
                    LblBayCount.Text = "单侧吊杆数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "竖向吊杆:";
                    LblBeamSec.Text = "钢管拱肋/系杆:";
                    LblBraceSec.Text = "拱顶风撑/横梁:";
                    break;

                case ParametricStructureType.SteelTrussGirderBridge:
                    LblSpan.Text = "桁梁跨径 L:";
                    LblLength.Text = "桥面宽度 B:";
                    LblHeight.Text = "主桁高度 H:";
                    LblSubHeight.Text = "弦杆截面高 h1:";
                    LblBayCount.Text = "主桁节间数 N:";
                    SetRowVisible(LblBayCount, TxtBayCount, true);
                    LblColSec.Text = "主桁竖杆:";
                    LblBeamSec.Text = "主桁上下弦杆:";
                    LblBraceSec.Text = "斜腹杆/联结系:";
                    break;
            }
        
            RefreshParamGrid();
        }

        private void OnAnyParameterChanged(object sender, EventArgs e)
        {
            if (_isInitializing) return;
            RefreshLivePreview();
        }

        private bool TryReadFormToData(out string errorMsg)
        {
            errorMsg = null;
            if (!double.TryParse(TxtSpan.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double span) || span < 80)
            {
                errorMsg = "主尺寸必须大于 80 mm。";
                return false;
            }
            if (!double.TryParse(TxtLength.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double len) || len < 30)
            {
                len = Data.Length > 30 ? Data.Length : 1000;
            }
            if (!double.TryParse(TxtHeight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double h) || h < 80)
            {
                h = Data.Height > 80 ? Data.Height : 1000;
            }
            double minSub = Data.StructureType == ParametricStructureType.SpiralSteelMember ? 0.05 : 1.0;
            if (!double.TryParse(TxtSubHeight.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double subH) || subH < minSub)
            {
                subH = Data.SubHeight >= minSub ? Data.SubHeight : (Data.StructureType == ParametricStructureType.SpiralSteelMember ? 3.0 : 500);
            }
            if (int.TryParse(TxtBayCount.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bays) && bays >= 1 && bays <= 36)
            {
                Data.BayCount = bays;
            }
            if (double.TryParse(TxtRotationDeg.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rotDeg))
            {
                Data.RotationDeg = rotDeg;
            }
            if (double.TryParse(TxtEndOffsetZ.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out double dz))
            {
                Data.EndPointOffsetZ = dz;
            }

            Data.Tag = string.IsNullOrWhiteSpace(TxtTag.Text) ? "ST-101" : TxtTag.Text.Trim();
            if (!LockStructureType)
            {
                Data.StructureType = GetSelectedType();
            }
            Data.Material = (CmbMaterial.SelectedItem as string) ?? "Q355B";
            Data.Span = span;
            Data.Length = len;
            Data.Height = h;
            Data.SubHeight = subH;
            if (!string.IsNullOrWhiteSpace(ColSpecPicker?.SelectedSectionName)) Data.ColumnSection = ColSpecPicker.SelectedSectionName;
            if (!string.IsNullOrWhiteSpace(BeamSpecPicker?.SelectedSectionName)) Data.BeamSection = BeamSpecPicker.SelectedSectionName;
            if (!string.IsNullOrWhiteSpace(BraceSpecPicker?.SelectedSectionName)) Data.BraceSection = BraceSpecPicker.SelectedSectionName;
            return true;
        }

        private void RefreshLivePreview()
        {
            if (_isInitializing) return;
            if (!TryReadFormToData(out _)) return;

            if (SchematicView != null && SchematicView.IsLoaded)
            {
                SchematicView.RenderSchematic(Data);
            }

            var items = SteelStructureBuilder.CalculatePartBillItems(Data);
            DgPreviewBom.ItemsSource = items;

            double sumKg = items.Sum(x => x.TotalWeightKg);
            double sumM2 = items.Sum(x => x.TotalSurfaceAreaM2);
            double sumM3 = items.Sum(x => x.TotalVolumeM3);
            TxtLiveWeightSummary.Text =
                $"总重: {sumKg:0.00} kg  |  刷漆面积: {sumM2:0.00} m²  |  零件种数: {items.Count}" +
                (sumM3 > 0.0005 ? $"  |  混凝土: {sumM3:0.000} m³" : string.Empty);
            TbiBom.Header = $"材料清单 ({sumKg:0.#}kg)";
        }

        private void OnSinglePointConfirmClick(object sender, RoutedEventArgs e)
        {
            OnConfirmWithMode(useLinearDraw: false);
        }

        private void OnLinearDrawConfirmClick(object sender, RoutedEventArgs e)
        {
            OnConfirmWithMode(useLinearDraw: true);
        }


        private void ApplyActionStyle(System.Windows.Controls.Button button, bool primary)
        {
            // 主题样式已移除，统一使用 WPF 默认按钮外观。
        }
        internal static ParametricComponentDesignInput BuildDesignInputFromParams(SteelStructureParams p)
        {
            if (p == null)
                return ParametricComponentDesignInput.CreateDefaultFor(ParametricStructureType.PortalFrame);

            ParametricComponentDesignInput input = ParametricComponentDesignInput.CreateDefaultFor(p.StructureType);
            input.ComponentId = string.IsNullOrWhiteSpace(p.Tag) ? input.ComponentId : p.Tag.Trim();
            input.ComponentType = p.StructureType;
            input.SteelGrade = ParseSteelGradeFromMaterial(p.Material);

            if (p.Span > 10.0) input.SpanMm = p.Span;
            if (p.Length > 10.0) input.WidthMm = p.Length;
            if (p.Height > 10.0) input.HeightMm = p.Height;
            if (p.BayCount > 0) input.GridCountX = p.BayCount;
            if (p.PipeNominalDia > 10.0) input.DiameterMm = p.PipeNominalDia;
            if (p.PlateThickness > 1.0 && p.StructureType == ParametricStructureType.SteelPlate)
                input.WallThicknessMm = p.PlateThickness;

            string secName = !string.IsNullOrWhiteSpace(p.BeamSection) ? p.BeamSection : p.ColumnSection;
            if (!string.IsNullOrWhiteSpace(secName))
            {
                SectionProfile prof = SectionCatalogService.GetByName(secName);
                ParametricComponentEngineeringService.ApplySectionProfileIfEligible(input, prof);
            }

            return input;
        }

        private static SteelGrade ParseSteelGradeFromMaterial(string material)
        {
            if (string.IsNullOrWhiteSpace(material))
                return SteelGrade.Q355;

            string upper = material.Trim().ToUpperInvariant();
            if (upper.Contains("460")) return SteelGrade.Q460;
            if (upper.Contains("420")) return SteelGrade.Q420;
            if (upper.Contains("390")) return SteelGrade.Q390;
            if (upper.Contains("235")) return SteelGrade.Q235;
            return SteelGrade.Q355;
        }

        private static string SanitizeFileNameToken(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "GJ-01";
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                sb.Append(Array.IndexOf(invalid, c) >= 0 || char.IsWhiteSpace(c) ? '_' : c);
            }
            return sb.Length > 0 ? sb.ToString() : "GJ-01";
        }

        private void OnResetDefaultsClick(object sender, RoutedEventArgs e)
        {
            ParametricStructureType currentType = LockStructureType
                ? (Data != null ? Data.StructureType : ParametricStructureType.PortalFrame)
                : GetSelectedType();

            SteelStructureSuite.Services.Settings.PlacementMemoryStore.Reset(currentType);

            string keepTag = !string.IsNullOrWhiteSpace(TxtTag?.Text)
                ? TxtTag.Text.Trim()
                : (Data?.Tag ?? string.Empty);

            SteelStructureParams defaults = ModelingCommands.CreateDefaultParamsForType(currentType, queryExistingTags: false);
            if (defaults == null)
                return;

            defaults.StructureType = currentType;
            if (!string.IsNullOrWhiteSpace(keepTag))
                defaults.Tag = keepTag;

            _isInitializing = true;
            Data = defaults;
            SyncControlsFromData();
            _isInitializing = false;

            UpdatePerComponentFieldVisibilityAndLabels();
            RefreshLivePreview();
            SetInlineHint("已恢复默认参数");
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void OnConfirmWithMode(bool useLinearDraw)
        {
            if (!TryReadFormToData(out string err))
            {
                SetInlineHint(err);
                return;
            }

            if (!IsEditMode && ChkContinuousPlacement != null)
            {
                ContinuousPlacementEnabled = ChkContinuousPlacement.IsChecked == true;
                UserSettings.SetBool("Placement.ContinuousMode", ContinuousPlacementEnabled);
            }

            bool isPolyPlate = Data.StructureType == ParametricStructureType.SteelPlate &&
                               Data.PlateShapeMode == SteelPlateShapeMode.Polygon;
            UsePolylinePick = isPolyPlate && useLinearDraw;
            UsePolygonDraw = isPolyPlate && !useLinearDraw;
            UseCurvePick = Data.RequiresPickedCurve;
            UseTwoPointLinearDraw = !isPolyPlate && useLinearDraw && !UseCurvePick;
            PlaceZoneAsIndependentMembers = !IsEditMode && !ChainPlacementMode && Data != null && Data.IsZoneAssembly
                && RbZoneSplit != null && RbZoneSplit.IsChecked == true;
            DialogResult = true;
            Close();
        }
    }

    /// <summary>参数化钢板标准螺栓规格下拉转换器（动态读取 BoltCatalogService）。</summary>
    public sealed class PlateBoltSpecConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => true;

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            var designations = BoltCatalogService.GetAll()
                .Select(b => b.Designation)
                .ToList();
            return new StandardValuesCollection(designations);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is string s)
            {
                string desig = BoltCatalogService.TryParseDesignationFromDisplay(s) ?? s;
                var bolt = BoltCatalogService.GetByDesignation(desig);
                if (bolt != null)
                    return BoltCatalogService.FormatDisplayLabel(bolt);
            }
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                return BoltCatalogService.TryParseDesignationFromDisplay(s) ?? s.Trim();
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>参数化钢板螺栓性能等级下拉转换器。</summary>
    public sealed class PlateBoltGradeConverter : StringConverter
    {
        private static readonly string[] Grades = { "4.8", "8.8S", "10.9S", "Q235B锚栓" };

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            => new StandardValuesCollection(Grades);
    }
}

