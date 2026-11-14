using System.Windows.Controls;

namespace VisionApp.UI.Views
{
    public partial class RunView : UserControl
    {
        public RunView()
        {
            InitializeComponent();
            IsVisibleChanged += (_, e) => { if ((bool)e.NewValue) Focus(); };
        }
    }
}
