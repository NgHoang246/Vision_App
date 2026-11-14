using System;
using System.Threading;
using System.Threading.Tasks;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Versioning;

namespace VisionApp.UI.ViewModels
{
    /// <summary>
    /// Một luồng đang sửa, nhìn từ cửa sổ Kích hoạt / So sánh. Flow editor cũ (FlowEditorViewModel) và luồng của màn
    /// VisionMaster (Demo/Bridge/VmVersionHost) cùng cài đặt, để dùng chung hai cửa sổ.
    /// </summary>
    public interface IFlowVersionHost
    {
        /// <summary>Tên luồng hiện trên tiêu đề cửa sổ.</summary>
        string FlowLabel { get; }
        string Recipe { get; }
        int DraftVersion { get; }
        /// <summary>Nội dung đang mở (sẽ được kích hoạt).</summary>
        FlowDocument Document { get; }
        NodeRegistry Registry { get; }
        /// <summary>Bản đang chạy (null: luồng chưa kích hoạt lần nào).</summary>
        FlowVersionInfo ActiveInfo { get; }
        /// <summary>Kết quả so sánh gần nhất còn đúng với nội dung đang mở (null: chưa so sánh / đã sửa sau đó).</summary>
        CompareResult LastCompare { get; }
        bool IsDirty { get; }
        /// <summary>Bộ ảnh để so sánh (null: không có / người dùng không chọn).</summary>
        IFrameSource FrameSource { get; }

        Task<CompareResult> CompareAsync(int maxImages, IProgress<(int Done, int Total)> progress, CancellationToken ct);
        Task<FlowVersionInfo> ActivateAsync(string note, bool applyNow);
        /// <summary>Mở ảnh thứ <paramref name="index"/> (1..) của bộ ảnh so sánh trong màn chỉnh và chạy lại.</summary>
        void OpenImage(int index);
    }
}
