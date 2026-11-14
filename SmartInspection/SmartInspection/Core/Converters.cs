using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;

namespace SmartInspection
{
    // Danh sách gợi ý cho PropertyGrid: form cài đặt cập nhật các danh sách này
    // (camera tìm thấy, tên camera, Output của ToolBlock đang chọn).
    public static class EditorContext
    {
        public static List<string> DetectedSerials = new List<string>();
        public static List<string> CameraNames = new List<string>();
        public static List<string> CurrentToolBlockOutputs = new List<string>();
    }

    public abstract class SuggestionConverter : StringConverter
    {
        protected abstract IEnumerable<string> Values();
        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            return new StandardValuesCollection(Values().Distinct().ToList());
        }
    }

    public class CameraSerialConverter : SuggestionConverter
    {
        protected override IEnumerable<string> Values() { return EditorContext.DetectedSerials; }
    }

    public class CameraNameConverter : SuggestionConverter
    {
        protected override IEnumerable<string> Values() { return EditorContext.CameraNames; }
    }

    public class ToolBlockOutputConverter : SuggestionConverter
    {
        protected override IEnumerable<string> Values() { return EditorContext.CurrentToolBlockOutputs; }
    }

    // Hiển thị enum bằng [Description] tiếng Việt.
    public class EnumDescriptionConverter : EnumConverter
    {
        private readonly Type enumType;
        public EnumDescriptionConverter(Type type) : base(type) { enumType = type; }

        public static string GetText(Enum value)
        {
            var fi = value.GetType().GetField(value.ToString());
            var attr = fi == null ? null : (DescriptionAttribute)Attribute.GetCustomAttribute(fi, typeof(DescriptionAttribute));
            return attr != null ? attr.Description : value.ToString();
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is Enum) return GetText((Enum)value);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            var s = value as string;
            if (s != null)
            {
                foreach (Enum v in Enum.GetValues(enumType))
                    if (GetText(v) == s || v.ToString() == s) return v;
            }
            return base.ConvertFrom(context, culture, value);
        }
    }
}
