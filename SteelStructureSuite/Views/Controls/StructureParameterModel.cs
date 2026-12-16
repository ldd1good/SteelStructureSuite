using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;
using System.Linq;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Views.Controls
{
    /// <summary>
    /// 构件参数 PropertyGrid 模型。
    ///
    /// 它本身不决定哪些字段可见、中文标签叫什么——那些由建模窗口里既有的
    /// 按构件类型的显隐/标签逻辑计算后，通过 <see cref="FieldSpec"/> 传进来。
    /// 这样避免把那 30 种构件类型的映射规则在新旧两处各维护一份。
    ///
    /// 每个字段的读写都直接作用在窗口的 <see cref="SteelStructureParams"/> 上，
    /// PropertyGrid 改完即写入真值对象。
    /// </summary>
    public sealed class StructureParameterModel : ICustomTypeDescriptor
    {
        /// <summary>一个字段的说明：标签、分组、类型、读写委托、是否可见、编辑器类型。</summary>
        public sealed class FieldSpec
        {
            public string Label;
            public string Category;
            public Type ValueType;
            public Func<object> Get;
            public Action<object> Set;
            public bool Visible = true;
            /// <summary>截面字段：使用自定义两级截面选择编辑器。</summary>
            public bool IsSection;
            /// <summary>材质字段：使用标准值下拉。</summary>
            public bool IsMaterial;
            /// <summary>可选自定义类型转换器（用于枚举中文下拉）。</summary>
            public Type ConverterType;
            /// <summary>只读字段。</summary>
            public bool ReadOnly;
            /// <summary>说明文字。</summary>
            public string Description;
        }

        private readonly List<FieldSpec> _fields;

        public StructureParameterModel(List<FieldSpec> fields)
        {
            _fields = fields ?? new List<FieldSpec>();
        }

        public void ReplaceFields(List<FieldSpec> fields)
        {
            _fields.Clear();
            if (fields != null) _fields.AddRange(fields);
        }

        // ---------------- ICustomTypeDescriptor ----------------

        public PropertyDescriptorCollection GetProperties(Attribute[] attributes)
        {
            var props = _fields
                .Where(f => f.Visible && f.Get != null && f.Set != null)
                .Select(f => (PropertyDescriptor)new FieldDescriptor(f))
                .ToArray();
            return new PropertyDescriptorCollection(props);
        }

        public PropertyDescriptorCollection GetProperties() => GetProperties(null);

        public object GetPropertyOwner(PropertyDescriptor pd) => this;
        public string GetClassName() => "构件参数";
        public string GetComponentName() => "构件参数";
        public AttributeCollection GetAttributes() => AttributeCollection.Empty;
        public EventDescriptorCollection GetEvents(Attribute[] attributes) => EventDescriptorCollection.Empty;
        public EventDescriptorCollection GetEvents() => EventDescriptorCollection.Empty;
        public TypeConverter GetConverter() => null;
        public object GetEditor(Type editorBaseType) => null;
        public PropertyDescriptor GetDefaultProperty() => null;
        public EventDescriptor GetDefaultEvent() => null;

        // ---------------- 字段描述符 ----------------

        private sealed class FieldDescriptor : PropertyDescriptor
        {
            private readonly FieldSpec _spec;

            public FieldDescriptor(FieldSpec spec)
                : base(spec.Label, BuildAttributes(spec))
            {
                _spec = spec;
            }

            private static Attribute[] BuildAttributes(FieldSpec spec)
            {
                var attrs = new List<Attribute>
                {
                    new DisplayNameAttribute(spec.Label),
                    new CategoryAttribute(spec.Category ?? "参数"),
                    new ReadOnlyAttribute(spec.ReadOnly)
                };

                if (!string.IsNullOrEmpty(spec.Description))
                    attrs.Add(new DescriptionAttribute(spec.Description));

                if (spec.IsSection)
                    attrs.Add(new EditorAttribute(typeof(SectionSelectEditor), typeof(UITypeEditor)));
                else if (spec.IsMaterial)
                    attrs.Add(new TypeConverterAttribute(typeof(MaterialConverter)));
                else if (spec.ConverterType != null)
                    attrs.Add(new TypeConverterAttribute(spec.ConverterType));

                return attrs.ToArray();
            }

            public override string DisplayName => _spec.Label;
            public override string Category => _spec.Category ?? "参数";
            public override Type ComponentType => typeof(StructureParameterModel);
            public override Type PropertyType => _spec.ValueType;
            public override bool IsReadOnly => _spec.ReadOnly;
            public override bool CanResetValue(object component) => false;
            public override object GetValue(object component) => _spec.Get();
            public override void SetValue(object component, object value)
            {
                if (_spec.ReadOnly) return;
                _spec.Set(value);
            }
            public override void ResetValue(object component) { }
            public override bool ShouldSerializeValue(object component) => true;
        }
    }

    /// <summary>材质标准值下拉（PropertyGrid 自动渲染为下拉框）。</summary>
    public sealed class MaterialConverter : StringConverter
    {
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) => true;
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) => false;
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
            => new StandardValuesCollection(MaterialCatalogService.GetMaterialNames());
    }

    /// <summary>柱脚类型中文下拉转换器。</summary>
    public sealed class ColumnBaseTypeConverter : EnumConverter
    {
        public ColumnBaseTypeConverter() : base(typeof(ColumnBaseType)) { }

        public static string ToDisplayName(ColumnBaseType t)
        {
            switch (t)
            {
                case ColumnBaseType.None: return "无基础/垫板";
                case ColumnBaseType.SimplePadPlate: return "简易垫板";
                case ColumnBaseType.HingedBasePlate: return "铰接柱脚";
                case ColumnBaseType.RigidStiffenedBase: return "刚接加劲柱脚";
                case ColumnBaseType.ShoeBoxBase: return "靴座柱脚";
                case ColumnBaseType.ConcretePedestalBase: return "基础墩+刚接柱脚";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is ColumnBaseType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (ColumnBaseType t in Enum.GetValues(typeof(ColumnBaseType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>截面标高对齐基准中文下拉转换器。</summary>
    public sealed class SectionAlignmentConverter : EnumConverter
    {
        public SectionAlignmentConverter() : base(typeof(SectionAlignment)) { }

        public static string ToDisplayName(SectionAlignment a)
        {
            switch (a)
            {
                case SectionAlignment.Top: return "顶对齐 TOS";
                case SectionAlignment.Bottom: return "底对齐 BOS";
                default: return "中心对齐";
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is SectionAlignment a)
                return ToDisplayName(a);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SectionAlignment a in Enum.GetValues(typeof(SectionAlignment)))
                {
                    if (string.Equals(ToDisplayName(a), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return a;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>型钢放置方向中文转换器。</summary>
    public sealed class SectionPlacementOrientationConverter : EnumConverter
    {
        public SectionPlacementOrientationConverter() : base(typeof(SectionPlacementOrientation)) { }

        public static string ToDisplayName(SectionPlacementOrientation o)
        {
            switch (o)
            {
                case SectionPlacementOrientation.Flat90: return "平放 90°";
                case SectionPlacementOrientation.Vertical180: return "侧立翻转 180°";
                case SectionPlacementOrientation.Flat270: return "平放翻转 270°";
                default: return "侧立 0°";
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is SectionPlacementOrientation o)
                return ToDisplayName(o);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SectionPlacementOrientation o in Enum.GetValues(typeof(SectionPlacementOrientation)))
                {
                    if (string.Equals(ToDisplayName(o), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(o.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return o;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>平面基线横向对齐中文转换器。</summary>
    public sealed class PlanBaselineAlignmentConverter : EnumConverter
    {
        public PlanBaselineAlignmentConverter() : base(typeof(PlanBaselineAlignment)) { }

        public static string ToDisplayName(PlanBaselineAlignment a)
        {
            switch (a)
            {
                case PlanBaselineAlignment.Left: return "左侧对齐";
                case PlanBaselineAlignment.Right: return "右侧对齐";
                default: return "中心对齐";
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is PlanBaselineAlignment a)
                return ToDisplayName(a);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (PlanBaselineAlignment a in Enum.GetValues(typeof(PlanBaselineAlignment)))
                {
                    if (string.Equals(ToDisplayName(a), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return a;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>管道支吊架生根形式中文下拉转换器。</summary>
    public sealed class SupportRootTypeConverter : EnumConverter
    {
        public SupportRootTypeConverter() : base(typeof(SupportRootType)) { }

        public static string ToDisplayName(SupportRootType t)
        {
            switch (t)
            {
                case SupportRootType.WeldedToSteel: return "焊接生根";
                case SupportRootType.WallExpansionPlate: return "墙面锚板 G2";
                case SupportRootType.WallChemicalPlate: return "墙面锚板 G3";
                case SupportRootType.GroundAnchorPlate: return "地面底板 G1";
                case SupportRootType.EmbeddedPlate: return "预埋钢板+锚筋";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is SupportRootType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SupportRootType t in Enum.GetValues(typeof(SupportRootType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>管道支吊架配套管卡类型中文下拉转换器。</summary>
    public sealed class PipeClampTypeConverter : EnumConverter
    {
        public PipeClampTypeConverter() : base(typeof(PipeClampType)) { }

        public static string ToDisplayName(PipeClampType t)
        {
            switch (t)
            {
                case PipeClampType.None: return "无管卡";
                case PipeClampType.UBolt: return "U型管卡";
                case PipeClampType.DoubleBoltClamp: return "双螺栓管夹";
                case PipeClampType.GuideStop: return "导向限位块";
                default: return t.ToString();
            }
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is PipeClampType t)
                return ToDisplayName(t);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (PipeClampType t in Enum.GetValues(typeof(PipeClampType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>楼梯成套布置形式中文下拉转换器。</summary>
    public sealed class StairLayoutModeConverter : EnumConverter
    {
        public StairLayoutModeConverter() : base(typeof(StairLayoutMode)) { }

        public static string ToDisplayName(StairLayoutMode m) =>
            m == StairLayoutMode.DoubleFlightParallel ? "双跑平行折返（U形180°）" :
            m == StairLayoutMode.DoubleFlightLTurn ? "双跑转角（L形90°）" :
            m == StairLayoutMode.SingleFlightMidLanding ? "一字单跑（带中间平台）" :
            "单跑（带顶部平台）";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is StairLayoutMode m
                ? ToDisplayName(m)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (StairLayoutMode m in Enum.GetValues(typeof(StairLayoutMode)))
                {
                    if (string.Equals(ToDisplayName(m), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return m;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>钢板轮廓形态中文下拉转换器。</summary>
    public sealed class SteelPlateShapeModeConverter : EnumConverter
    {
        public SteelPlateShapeModeConverter() : base(typeof(SteelPlateShapeMode)) { }

        public static string ToDisplayName(SteelPlateShapeMode m) =>
            m == SteelPlateShapeMode.ConicalSludgeHopper ? "锥形泥斗" :
            m == SteelPlateShapeMode.RectangularTrough ? "矩形水槽" :
            m == SteelPlateShapeMode.TriangularWeir ? "三角堰板" :
            m == SteelPlateShapeMode.PathExtruded ? "折板/瓦楞钢板" :
            m == SteelPlateShapeMode.Polygon ? "异形多边形钢板" : "矩形钢板";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is SteelPlateShapeMode m
                ? ToDisplayName(m)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SteelPlateShapeMode m in Enum.GetValues(typeof(SteelPlateShapeMode)))
                {
                    if (string.Equals(ToDisplayName(m), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return m;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>钢板空间放置姿态中文下拉转换器。</summary>
    public sealed class SteelPlateOrientationConverter : EnumConverter
    {
        public SteelPlateOrientationConverter() : base(typeof(SteelPlateOrientation)) { }

        public static string ToDisplayName(SteelPlateOrientation o) =>
            o == SteelPlateOrientation.Vertical ? "竖向板 (立面)" : "水平板 (XY平面)";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is SteelPlateOrientation o
                ? ToDisplayName(o)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SteelPlateOrientation o in Enum.GetValues(typeof(SteelPlateOrientation)))
                {
                    if (string.Equals(ToDisplayName(o), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(o.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return o;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>钢板表面型式中文下拉转换器。</summary>
    public sealed class SteelPlateSurfaceTypeConverter : EnumConverter
    {
        public SteelPlateSurfaceTypeConverter() : base(typeof(SteelPlateSurfaceType)) { }

        public static string ToDisplayName(SteelPlateSurfaceType t) =>
            t == SteelPlateSurfaceType.Checkered ? "花纹钢板 (GB/T 3277)" : "普通光面钢板 (PL)";

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
            destinationType == typeof(string) && value is SteelPlateSurfaceType t
                ? ToDisplayName(t)
                : base.ConvertTo(context, culture, value, destinationType);

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (SteelPlateSurfaceType t in Enum.GetValues(typeof(SteelPlateSurfaceType)))
                {
                    if (string.Equals(ToDisplayName(t), s, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(t.ToString(), s, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return base.ConvertFrom(context, culture, value);
        }
    }
}
