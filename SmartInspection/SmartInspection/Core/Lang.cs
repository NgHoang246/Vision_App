using System;
using System.ComponentModel;

namespace SmartInspection
{
    public enum AppLanguage
    {
        [LocDescription("Tiếng Việt", "Tiếng Việt (Vietnamese)")] Vietnamese,
        [LocDescription("English (Tiếng Anh)", "English")] English
    }

    // =========================================================================
    // Đa ngôn ngữ: mỗi chuỗi ghi cả tiếng Việt và tiếng Anh ngay tại chỗ dùng.
    // Ngôn ngữ chọn trong Cài đặt > Chung, áp dụng khi khởi động lại phần mềm.
    // =========================================================================
    public static class L
    {
        public static AppLanguage Current = AppLanguage.Vietnamese;
        public static bool En => Current == AppLanguage.English;

        public static string T(string vi, string en) { return En ? en : vi; }

        public static string F(string vi, string en, params object[] args)
        {
            return string.Format(En ? en : vi, args);
        }
    }

    public class LocDisplayNameAttribute : DisplayNameAttribute
    {
        private readonly string en;
        public LocDisplayNameAttribute(string vi, string en) : base(vi) { this.en = en; }
        public override string DisplayName => L.En ? en : base.DisplayName;
    }

    public class LocDescriptionAttribute : DescriptionAttribute
    {
        private readonly string en;
        public LocDescriptionAttribute(string vi, string en) : base(vi) { this.en = en; }
        public override string Description => L.En ? en : base.Description;
    }

    public class LocCategoryAttribute : CategoryAttribute
    {
        private readonly string en;
        public LocCategoryAttribute(string vi, string en) : base(vi) { this.en = en; }
        protected override string GetLocalizedString(string value) { return L.En ? en : value; }
    }
}
