using System.ComponentModel;
using VisionApp.Flow.Settings;

namespace VisionApp.UI.Controls
{
    /// <summary>ROI sửa được trên <see cref="VisionImageView"/>. Hình theo pixel ảnh; Commit khi thả chuột.</summary>
    public interface IRoiItem : INotifyPropertyChanged
    {
        string Label { get; }
        RoiGeometry Geometry { get; }
        bool IsSelected { get; }
        bool Editable { get; }
        bool ShowDirection { get; }
        void Select();
        void Commit(RoiGeometry geometry);
    }
}
