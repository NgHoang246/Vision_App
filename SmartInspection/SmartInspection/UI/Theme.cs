using System;
using System.Drawing;
using System.Windows.Forms;

namespace SmartInspection
{
    public static class Theme
    {
        public static readonly Color Header = Color.FromArgb(30, 42, 56);
        public static readonly Color Panel = Color.FromArgb(242, 244, 247);
        public static readonly Color Ok = Color.FromArgb(22, 163, 74);
        public static readonly Color Ng = Color.FromArgb(220, 38, 38);
        public static readonly Color Idle = Color.FromArgb(100, 116, 139);
        public static readonly Color Accent = Color.FromArgb(37, 99, 235);
        public static readonly Color Warn = Color.FromArgb(234, 88, 12);
        public static readonly Font Normal = new Font("Segoe UI", 9.5f);
        public static readonly Font Bold = new Font("Segoe UI", 10f, FontStyle.Bold);

        public static Button Button(string text, EventHandler click, int width = 110, Color? back = null)
        {
            var b = new Button
            {
                Text = text,
                Width = width,
                Height = 40,
                FlatStyle = FlatStyle.Flat,
                BackColor = back ?? Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Font = Bold,
                Margin = new Padding(4),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            if (click != null) b.Click += click;
            return b;
        }

        public static Button SmallButton(string text, EventHandler click, int width = 100)
        {
            var b = new Button { Text = text, Width = width, Height = 30, Margin = new Padding(3), Font = Normal };
            if (click != null) b.Click += click;
            return b;
        }

        public static FlowLayoutPanel ButtonBar(DockStyle dock = DockStyle.Top)
        {
            return new FlowLayoutPanel { Dock = dock, Height = 38, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(2), WrapContents = true };
        }
    }
}
