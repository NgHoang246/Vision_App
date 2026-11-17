using System;
using System.Collections.Generic;

namespace VisionApp.Flow.Model
{
    /// <summary>Kiểu dữ liệu của cổng. Chỉ nối được cổng cùng kiểu (Value nhận Number/Bool/String).</summary>
    public enum PortType { Image, Pose, Region, Number, Bool, String, List, Geometry, Flow, Value, Calib }

    public static class PortTypes
    {
        public static bool CanConnect(PortType output, PortType input) =>
            input == PortType.Value
                ? output == PortType.Number || output == PortType.Bool || output == PortType.String
                : output == input;

        public static string Label(PortType t)
        {
            switch (t)
            {
                case PortType.Image: return "Ảnh";
                case PortType.Pose: return "Pose";
                case PortType.Region: return "Vùng";
                case PortType.Number: return "Số";
                case PortType.Bool: return "Bool";
                case PortType.String: return "Chuỗi";
                case PortType.List: return "Danh sách";
                case PortType.Geometry: return "Hình học";
                case PortType.Flow: return "Luồng";
                case PortType.Calib: return "Hiệu chuẩn";
                default: return "Số / Bool / Chuỗi";
            }
        }
    }

    public sealed class PortSpec
    {
        public PortSpec(string id, string label, PortType type, bool optional = false)
        {
            Id = id; Label = label; Type = type; Optional = optional;
        }
        public string Id { get; }
        public string Label { get; }
        public PortType Type { get; }
        public bool Optional { get; }
    }

    public enum ParamKind { Number, Text, Choice }

    public sealed class ParamSpec
    {
        public ParamSpec(string id, string label, ParamKind kind, string defaultValue, string unit = null, params string[] options)
        {
            Id = id; Label = label; Kind = kind; Default = defaultValue; Unit = unit;
            Options = options ?? Array.Empty<string>();
        }
        public string Id { get; }
        public string Label { get; }
        public ParamKind Kind { get; }
        public string Default { get; }
        public string Unit { get; }
        public IReadOnlyList<string> Options { get; }
        /// <summary>Nút "…" chọn đường dẫn: "file:&lt;filter&gt;", "folder", hoặc "image" (file ảnh / thư mục theo tham số "src" của node).</summary>
        public string Browse { get; set; }
        /// <summary>
        /// Tham số thuộc về tool của engine (ngưỡng Blob, score PatMax…). Có engine thật thì tham số sửa trong panel cài đặt tool
        /// và lưu trong tool; giá trị trong flow JSON chỉ dùng cho node giả lập, hoặc là giá trị cũ chờ chuyển vào tool.
        /// Đang liên kết 🔗 thì vẫn ghi đè vào tool mỗi lần chạy.
        /// </summary>
        public bool ToolOwned { get; set; }
        /// <summary>Tham số Choice không liên kết được; Number/Text liên kết được qua 🔗.</summary>
        public bool Bindable => Kind != ParamKind.Choice;
        public PortType ValueType => Kind == ParamKind.Number ? PortType.Number : PortType.String;
    }
}
