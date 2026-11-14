using System.Windows;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    /// <summary>
    /// Cửa sổ chỉnh tool của app (thay editor VisionPro cho các tool thường dùng): ảnh lớn có ROI sửa được,
    /// panel tham số đầy đủ (kể cả mục Nâng cao), bảng kết quả từng đối tượng tìm được. Dùng chung InspectorViewModel
    /// với hộp tham số nổi nên thay đổi đồng bộ hai bên; mọi thay đổi ghi thẳng vào tool và chạy lại trên ảnh đang xem.
    /// </summary>
    public partial class ToolEditorWindow : Window
    {
        public ToolEditorWindow(FlowEditorViewModel editor)
        {
            InitializeComponent();
            DataContext = editor;
            // Chưa có kết quả (chưa chạy) → chạy một lần trên ảnh đang xem để thấy ngay đồ họa của tool
            Loaded += (_, __) =>
            {
                if (editor.Inspector?.Details.Count == 0 && editor.Inspector.Outputs.Count == 0 && editor.RerunCommand.CanExecute(null))
                    editor.RerunCommand.Execute(null);
            };
        }

        private void OnFit(object sender, RoutedEventArgs e) => ImageView.ResetView();
    }
}
