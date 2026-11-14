using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    public partial class ReviewView : UserControl
    {
        public ReviewView()
        {
            InitializeComponent();
            Loaded += (_, __) => Focus();
        }

        /// <summary>Phím tắt màn Duyệt: 1 = OK, 2 = NG, 3 = Bỏ qua, ←/→ chuyển ca. Bỏ qua khi đang gõ trong ô nhập.</summary>
        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            base.OnPreviewKeyDown(e);
            if (e.Handled || !(DataContext is ReviewViewModel vm)) return;
            if (Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is ComboBox) return;
            if (Keyboard.Modifiers != ModifierKeys.None) return;

            System.Windows.Input.ICommand cmd = null;
            switch (e.Key)
            {
                case Key.D1: case Key.NumPad1: cmd = vm.DecideOkCommand; break;
                case Key.D2: case Key.NumPad2: cmd = vm.DecideNgCommand; break;
                case Key.D3: case Key.NumPad3: cmd = vm.SkipCommand; break;
                case Key.Right: cmd = vm.NextCommand; break;
                case Key.Left: cmd = vm.PrevCommand; break;
            }
            if (cmd != null && cmd.CanExecute(null))
            {
                cmd.Execute(null);
                e.Handled = true;
            }
        }
    }
}
