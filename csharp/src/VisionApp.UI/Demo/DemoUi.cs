using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using VisionApp.UI.Controls;

namespace VisionApp.UI.Demo
{
    /// <summary>Hàm dựng giao diện dùng chung (tương ứng các mẫu HTML trong demo).</summary>
    public static class DemoUi
    {
        private static readonly Dictionary<string, SolidColorBrush> Cache = new Dictionary<string, SolidColorBrush>();

        public static SolidColorBrush Hex(string hex)
        {
            if (Cache.TryGetValue(hex, out var b)) return b;
            b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze();
            Cache[hex] = b; return b;
        }
        public static Brush R(string key) => (Brush)Application.Current.FindResource(key);
        public static Brush Accent => R("AccentBrush");
        public static Brush AccentSoft => R("AccentSoftBrush");
        public static Brush Fg => R("FgBrush");
        public static Brush Muted => R("MutedBrush");
        public static Brush Line => R("LineBrush");
        public static Brush Line2 => R("Line2Brush");
        public static Brush PanelBg => R("PanelBrush");
        public static Brush Panel2 => R("Panel2Brush");
        public static Brush Ok => R("OkBrush");
        public static Brush Ng => R("NgBrush");
        public static Style St(string key) => (Style)Application.Current.FindResource(key);
        public static readonly FontFamily Mono = new FontFamily("Consolas");

        public static TextBlock Txt(string s, double size = 12, Brush color = null, bool bold = false, bool mono = false, bool wrap = false)
        {
            var t = new TextBlock { Text = s, FontSize = size, VerticalAlignment = VerticalAlignment.Center };
            if (color != null) t.Foreground = color;
            if (bold) t.FontWeight = FontWeights.SemiBold;
            if (mono) t.FontFamily = Mono;
            if (wrap) t.TextWrapping = TextWrapping.Wrap; else t.TextTrimming = TextTrimming.CharacterEllipsis;
            return t;
        }
        public static TextBlock Mut(string s, double size = 12, bool wrap = false) => Txt(s, size, Muted, wrap: wrap);

        public static IconView Icon(string kind, double size = 16, Brush brush = null, bool filled = false)
        {
            var i = new IconView { Kind = kind, Width = size, Height = size, Filled = filled, VerticalAlignment = VerticalAlignment.Center };
            if (brush != null) i.Brush = brush;
            return i;
        }

        /// <summary>Tiêu đề nhóm kiểu VisionMaster: chữ trắng đậm + đường kẻ.</summary>
        public static FrameworkElement Section(string title)
        {
            var g = new Grid { Margin = new Thickness(14, 10, 14, 4) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(Txt(title, 12.5, Brushes.White, true));
            var l = new Border { Height = 1, Background = Line, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(l, 1); g.Children.Add(l);
            return g;
        }

        /// <summary>Dòng "nhãn | nội dung" của hộp tham số.</summary>
        public static FrameworkElement Row(string label, UIElement content, double labelWidth = 150, double left = 24)
        {
            var g = new Grid { Margin = new Thickness(left, 3, 14, 3), MinHeight = 30 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(labelWidth) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var l = Txt(label, 12, Hex("#BDBDBD")); l.Margin = new Thickness(0, 0, 8, 0);
            g.Children.Add(l);
            if (content is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(content, 1); g.Children.Add(content);
            return g;
        }

        public static StackPanel HStack(params UIElement[] items)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var i in items) if (i != null) s.Children.Add(i);
            return s;
        }

        /// <summary>Hàng ngang: phần tử cuối giãn hết chiều rộng.</summary>
        public static DockPanel Fill(params UIElement[] items)
        {
            var d = new DockPanel { LastChildFill = true };
            for (var i = 0; i < items.Length; i++) { if (i < items.Length - 1) DockPanel.SetDock(items[i], Dock.Left); d.Children.Add(items[i]); }
            return d;
        }

        public static CheckBox Switch(bool on, Action<bool> changed = null, string text = null)
        {
            var c = new CheckBox { Style = St("Switch"), IsChecked = on, Content = text, Margin = new Thickness(0) };
            if (changed != null) { c.Checked += (_, __) => changed(true); c.Unchecked += (_, __) => changed(false); }
            return c;
        }

        public static ComboBox Combo(IEnumerable<string> options, string value, Action<string> changed = null, double width = double.NaN)
        {
            var c = new ComboBox { ItemsSource = options.ToList(), SelectedItem = value, Width = width };
            if (c.SelectedIndex < 0 && c.Items.Count > 0) c.SelectedIndex = 0;
            if (changed != null) c.SelectionChanged += (_, __) => changed(c.SelectedItem as string);
            return c;
        }

        public static TextBox Input(string value, Action<string> changed = null, double width = double.NaN, bool mono = false)
        {
            var t = new TextBox { Text = value ?? "", Width = width };
            if (mono) t.FontFamily = Mono;
            if (changed != null) t.TextChanged += (_, __) => changed(t.Text);
            return t;
        }

        public static FrameworkElement Range(double min, double max, double step, double value, Action<double> changed = null)
        {
            var s = new Slider { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step, TickFrequency = step, IsSnapToTickEnabled = true, Value = value, VerticalAlignment = VerticalAlignment.Center };
            var t = new TextBox { Text = Fmt(value), Width = 52, Margin = new Thickness(6, 0, 0, 0) };
            var busy = false;
            s.ValueChanged += (_, __) => { if (busy) return; busy = true; t.Text = Fmt(s.Value); busy = false; changed?.Invoke(s.Value); };
            t.TextChanged += (_, __) =>
            {
                if (busy || !double.TryParse(t.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return;
                busy = true; s.Value = v; busy = false; changed?.Invoke(v);
            };
            var d = new DockPanel();
            DockPanel.SetDock(t, Dock.Right); d.Children.Add(t); d.Children.Add(s);
            return d;
        }
        public static string Fmt(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        public static Button Btn(string text, Action click = null, bool primary = false, bool small = false, string icon = null, Brush iconBrush = null)
        {
            var b = new Button();
            if (primary) b.Style = St("PrimaryButton");
            if (small) { b.Height = 22; b.Padding = new Thickness(8, 0, 8, 0); }
            b.Content = icon == null ? (object)text : HStack(Icon(icon, 12, iconBrush, icon == "play"), Txt(" " + text));
            System.Windows.Automation.AutomationProperties.SetName(b, text); // nút có icon: tên cho trình đọc màn hình / UI Automation
            if (click != null) b.Click += (_, __) => click();
            return b;
        }

        public static Button IconBtn(string kind, string tip, Action click = null, double w = 24, double h = 22, Brush fg = null)
        {
            var b = new Button { Style = St("IconButton"), Tag = kind, ToolTip = tip, Width = w, Height = h };
            System.Windows.Automation.AutomationProperties.SetName(b, tip);
            if (fg != null) b.Foreground = fg;
            if (click != null) b.Click += (_, __) => click();
            return b;
        }

        public static ToggleButton IconToggle(string kind, string tip, bool on, Action<bool> changed = null)
        {
            var b = new ToggleButton { Style = St("IconToggle"), Tag = kind, ToolTip = tip, IsChecked = on };
            if (changed != null) { b.Checked += (_, __) => changed(true); b.Unchecked += (_, __) => changed(false); }
            return b;
        }

        public static Border Sep(double h = 22) => new Border { Style = St("ToolbarSeparator"), Height = h };

        /// <summary>Chip OK / NG / — như demo.</summary>
        public static FrameworkElement Badge(bool? v)
        {
            if (v == null) return Txt("—", 11, Muted);
            var ok = v.Value;
            return new Border
            {
                MinWidth = 34, Padding = new Thickness(6, 1, 6, 1), CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center,
                Background = new SolidColorBrush(ok ? Color.FromArgb(33, 46, 204, 113) : Color.FromArgb(33, 255, 77, 79)),
                BorderBrush = new SolidColorBrush(ok ? Color.FromArgb(102, 46, 204, 113) : Color.FromArgb(115, 255, 77, 79)), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = ok ? "OK" : "NG", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = ok ? Ok : Ng, HorizontalAlignment = HorizontalAlignment.Center },
            };
        }

        /// <summary>Tab kiểu VisionMaster; trả về StackPanel chứa các tab, gọi changed(index) khi đổi.</summary>
        public static StackPanel Tabs(IList<string> labels, int selected, Action<int> changed, double height = 30)
        {
            var s = new StackPanel { Orientation = Orientation.Horizontal };
            var group = "t" + Guid.NewGuid().ToString("N");
            for (var i = 0; i < labels.Count; i++)
            {
                var idx = i;
                var r = new RadioButton { Style = St("TabRadio"), GroupName = group, Content = labels[i], Height = height, IsChecked = i == selected };
                r.Checked += (_, __) => changed(idx);
                s.Children.Add(r);
            }
            return s;
        }

        // ---------------- bảng ----------------

        /// <summary>Bảng kiểu demo: tiêu đề nền tối, dòng kẻ mảnh. Cột: số = px, "*" / "2*" = tỷ lệ, "auto".</summary>
        public sealed class Table
        {
            public readonly Grid Grid = new Grid();
            private int _rows;
            private readonly int _cols;

            public Table(string[] headers, string[] widths, bool[] center = null)
            {
                _cols = headers.Length;
                for (var i = 0; i < _cols; i++)
                {
                    var w = widths[i];
                    Grid.ColumnDefinitions.Add(new ColumnDefinition
                    {
                        Width = w == "auto" ? GridLength.Auto : w.EndsWith("*") ? new GridLength(w == "*" ? 1 : double.Parse(w.TrimEnd('*'), CultureInfo.InvariantCulture), GridUnitType.Star) : new GridLength(double.Parse(w, CultureInfo.InvariantCulture)),
                    });
                }
                Grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
                var hb = new Border { Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1) };
                Grid.SetColumnSpan(hb, _cols); Grid.Children.Add(hb);
                for (var i = 0; i < _cols; i++)
                {
                    var t = Txt(headers[i], 12, Fg, true); t.Margin = new Thickness(10, 0, 10, 0);
                    if (center != null && center[i]) t.HorizontalAlignment = HorizontalAlignment.Center;
                    Grid.SetColumn(t, i); Grid.Children.Add(t);
                }
                _rows = 1;
            }

            public Border AddRow(object[] cells, Action click = null, Brush background = null, bool bold = false, bool[] center = null)
            {
                Grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 0 });
                var bg = new Border { Background = background ?? Brushes.Transparent, BorderBrush = Hex("#2E2E30"), BorderThickness = new Thickness(0, 0, 0, 1), MinHeight = 24 };
                Grid.SetRow(bg, _rows); Grid.SetColumnSpan(bg, _cols); Grid.Children.Add(bg);
                var normal = bg.Background;
                bg.MouseEnter += (_, __) => bg.Background = Hex("#2A2D33");
                bg.MouseLeave += (_, __) => bg.Background = normal;
                for (var i = 0; i < cells.Length && i < _cols; i++)
                {
                    var el = cells[i] as UIElement ?? Txt(cells[i]?.ToString() ?? "", 12, null, bold);
                    if (el is FrameworkElement fe)
                    {
                        fe.Margin = new Thickness(10, 3, 10, 3); fe.VerticalAlignment = VerticalAlignment.Center;
                        if (center != null && center[i]) fe.HorizontalAlignment = HorizontalAlignment.Center;
                        // Chỉ control (ô nhập, nút) và phần tử đánh dấu Tag = "hit" nhận chuột; còn lại để dòng nhận hover / bấm
                        fe.IsHitTestVisible = fe is Control || (fe.Tag as string) == "hit";
                    }
                    Grid.SetRow(el, _rows); Grid.SetColumn(el, i); Grid.Children.Add(el);
                }
                if (click != null) { bg.Cursor = Cursors.Hand; bg.MouseLeftButtonUp += (_, __) => click(); }
                _rows++;
                return bg;
            }
        }

        public static ScrollViewer Scroll(UIElement content, Thickness? pad = null) =>
            new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = pad ?? new Thickness(0) };

        public static StackPanel VStack(params UIElement[] items)
        {
            var s = new StackPanel();
            foreach (var i in items) if (i != null) s.Children.Add(i);
            return s;
        }

        public static FrameworkElement Empty(string text) => new TextBlock { Text = text, Margin = new Thickness(16), Foreground = Muted, TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
    }
}
