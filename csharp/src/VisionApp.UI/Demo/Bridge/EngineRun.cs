using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Runtime;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>
    /// Phần chạy thật của màn VisionMaster: camera theo mã (hook FrameImaging.Grab cho module Nguồn ảnh), ảnh thử khi luồng không
    /// chọn camera, lần chạy gần nhất của từng luồng, ảnh hiển thị (ảnh ra / ảnh vào của module đang chọn).
    /// </summary>
    public sealed class EngineRun
    {
        // Camera dùng chung (AppServices.Cameras) mà màn này đã mở — đóng (bớt tham chiếu) khi đóng app
        private readonly HashSet<Services.SharedCamera> _opened = new HashSet<Services.SharedCamera>();
        private int _testIndex;

        public EngineRun()
        {
            FrameImaging.Grab = Grab;
            FrameImaging.SetOutput = (cam, line, on) => AppServices.Cameras.Get(cam).SetOutput(line, on);
        }

        /// <summary>Lần chạy gần nhất của từng luồng (theo mã luồng).</summary>
        public Dictionary<string, FlowRun> Last { get; } = new Dictionary<string, FlowRun>();

        /// <summary>
        /// Chụp từ camera CAMn theo Cài đặt › Camera (MVS / thư mục / giả lập). Camera dùng chung với kênh sản xuất và màn cũ
        /// (một chỗ mở duy nhất); sau khi đổi cài đặt, lần chụp sau tự lấy camera mới.
        /// </summary>
        public FrameInput Grab(string cam)
        {
            var c = AppServices.Cameras.Get(cam);
            lock (_opened)
            {
                if (!_opened.Contains(c)) { _opened.RemoveWhere(x => x.Retired); c.Open(); _opened.Add(c); }
            }
            return c.Grab();
        }

        /// <summary>Ảnh của lần chạy khi luồng không tự chụp (Nguồn ảnh không chọn camera): ảnh giả lập lần lượt.</summary>
        public FrameInput NextTestFrame(bool advance)
        {
            if (advance || _testIndex == 0) _testIndex = _testIndex % SimulatedImages.Count + 1;
            return SimulatedImages.Frame(_testIndex);
        }

        public void CloseCameras()
        {
            lock (_opened)
            {
                foreach (var c in _opened) { try { c.Close(); } catch { } }
                _opened.Clear();
            }
        }

        /// <summary>
        /// Ảnh để hiển thị cho luồng: module đang chọn có ảnh ra thì lấy ảnh ra, không thì ảnh vào của nó; không chọn module
        /// thì ảnh của module nguồn đầu tiên. null: ảnh giả lập (không có ảnh thật).
        /// </summary>
        public BitmapSource DisplayImage(FlowDocument doc, FlowRun run, string selectedId, Flow.Nodes.NodeRegistry reg)
        {
            if (doc == null || run == null) return null;
            object img = null;
            if (selectedId != null && doc.Find(selectedId) is FlowNode sel && run.Results.TryGetValue(selectedId, out var r))
            {
                img = r.Output("img");
                if (img == null) FlowEngine.InputsOf(reg, doc, sel, run.Results).TryGetValue("img", out img);
            }
            if (img == null)
                foreach (var id in run.Order)
                    if (run.Results.TryGetValue(id, out var x) && x.Output("img") is object o) { img = o; break; }
            return ToSource(img);
        }

        public static BitmapSource ToSource(object img) =>
            img == null ? null : Controls.ImageUtil.ToBitmapSource(img as FrameInput ?? new FrameInput(0, img), cache: img is FrameInput);
    }
}
