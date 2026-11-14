using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace VisionApp.UI.Views
{
    /// <summary>Hộp nhập một dòng có kiểm tra (vd biểu thức 🔗). validate trả null = hợp lệ, hoặc trả thông báo lỗi/xem trước.</summary>
    public sealed class PromptWindow : Window
    {
        private readonly TextBox _box;
        private readonly TextBlock _hint;
        private readonly Func<string, (bool Ok, string Text)> _validate;

        private PromptWindow(string title, string label, string value, string help, Func<string, (bool Ok, string Text)> validate)
        {
            _validate = validate;
            Title = title;
            Width = 480; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            Background = (System.Windows.Media.Brush)Application.Current.FindResource("PanelBrush");
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("FgBrush");

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            _box = new TextBox { Text = value ?? "", FontFamily = (System.Windows.Media.FontFamily)Application.Current.FindResource("MonoFont"), Padding = new Thickness(4) };
            _box.TextChanged += (_, __) => Check();
            root.Children.Add(_box);
            _hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0), FontSize = 12 };
            root.Children.Add(_hint);
            if (!string.IsNullOrEmpty(help))
                root.Children.Add(new TextBlock { Text = help, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), FontSize = 11.5,
                    Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("MutedBrush") });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Style = (Style)Application.Current.FindResource("PrimaryButton") };
            ok.Click += (_, __) => { if (Check()) DialogResult = true; };
            var cancel = new Button { Content = "Hủy", IsCancel = true, MinWidth = 80, Margin = new Thickness(8, 0, 0, 0) };
            buttons.Children.Add(ok); buttons.Children.Add(cancel);
            root.Children.Add(buttons);
            Content = root;
            Loaded += (_, __) => { _box.Focus(); _box.SelectAll(); Check(); };
        }

        public string Value => _box.Text;

        private bool Check()
        {
            if (_validate == null) { _hint.Text = ""; return true; }
            var (ok, text) = _validate(_box.Text);
            _hint.Text = text ?? "";
            _hint.Foreground = (System.Windows.Media.Brush)Application.Current.FindResource(ok ? "OkBrush" : "NgBrush");
            return ok;
        }

        /// <summary>Trả chuỗi đã nhập, hoặc null nếu hủy.</summary>
        public static string Ask(string title, string label, string value, string help = null, Func<string, (bool Ok, string Text)> validate = null)
        {
            var w = new PromptWindow(title, label, value, help, validate);
            var owner = Application.Current.Windows.Count > 0 ? Application.Current.MainWindow : null;
            foreach (Window x in Application.Current.Windows) if (x.IsActive) owner = x;
            if (owner != null && owner != w) w.Owner = owner;
            return w.ShowDialog() == true ? w.Value : null;
        }
    }
}
