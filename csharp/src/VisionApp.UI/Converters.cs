using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.UI
{
    /// <summary>PortType → brush "Port.{Type}" trong theme.</summary>
    public sealed class PortTypeToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is PortType t ? Application.Current.TryFindResource("Port." + t) as Brush ?? Brushes.Gray : Brushes.Gray;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>NodeStatus → màu viền node / chip trạng thái.</summary>
    public sealed class StatusToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string key;
            switch (value is NodeStatus s ? s : NodeStatus.Idle)
            {
                case NodeStatus.Ok: key = "OkBrush"; break;
                case NodeStatus.Ng: key = "NgBrush"; break;
                case NodeStatus.Error: key = "ErrBrush"; break;
                case NodeStatus.Running: key = "AccentBrush"; break;
                default: key = "Line2Brush"; break;
            }
            return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    public sealed class VerdictToBrushConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var key = value is FlowVerdict v
                ? v == FlowVerdict.Ok ? "OkBrush" : v == FlowVerdict.Ng ? "NgBrush" : v == FlowVerdict.Error ? "ErrBrush" : "RaiseBrush"
                : "RaiseBrush";
            return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Node bị bỏ qua / tắt thì mờ đi.</summary>
    public sealed class StatusToOpacityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is NodeStatus s && (s == NodeStatus.Skipped || s == NodeStatus.Disabled) ? 0.45 : 1.0;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>Nhãn tiếng Việt cho CompareOp / JoinMode trong bảng điều kiện.</summary>
    public sealed class EnumLabelConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            switch (value)
            {
                case CompareOp.InRange: return "∈ khoảng";
                case CompareOp.Equal: return "=";
                case CompareOp.NotEqual: return "≠";
                case CompareOp.Greater: return ">";
                case CompareOp.Less: return "<";
                case JoinMode.And: return "VÀ";
                case JoinMode.Or: return "HOẶC";
                default: return value?.ToString();
            }
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>true khi hai giá trị là cùng một đối tượng (tab luồng = camera đang chọn).</summary>
    public sealed class SameObjectConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values != null && values.Length == 2 && values[0] != null && ReferenceEquals(values[0], values[1]);
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    public sealed class BoolToVisibilityConverter : IValueConverter
    {
        public bool Invert { get; set; }
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if ((parameter as string) == "zero") // hiện khi số bằng 0 (thông báo "chưa có dữ liệu")
                return (value is int i && i == 0) ^ Invert ? Visibility.Visible : Visibility.Collapsed;
            var b = value is bool x && x;
            if (value != null && !(value is bool)) b = !(value is string s) || s.Length > 0; // null / chuỗi rỗng → ẩn, object khác → hiện
            return b ^ Invert ? Visibility.Visible : Visibility.Collapsed;
        }
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }
}
