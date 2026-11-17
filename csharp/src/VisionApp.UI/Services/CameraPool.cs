using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;

namespace VisionApp.UI.Services
{
    /// <summary>
    /// Một camera dùng chung cho mọi nơi trong app (màn Run cũ, màn chỉnh VisionMaster, kênh sản xuất): camera MVS chỉ mở được
    /// từ một chỗ. Mỗi người dùng gọi Open / Close một lần (đếm tham chiếu); camera thật đóng khi người cuối cùng đóng.
    /// Chụp có khóa nên hai nơi chụp cùng lúc không đụng nhau.
    /// </summary>
    public sealed class SharedCamera : ICamera, ICameraIo
    {
        private readonly ICamera _inner;
        private readonly object _lock = new object();
        private int _refs;

        public SharedCamera(string id, string kind, ICamera inner) { Id = id; Kind = kind; _inner = inner; }

        public string Id { get; }
        /// <summary>Loại theo Cài đặt › Camera (sim / folder / mvs).</summary>
        public string Kind { get; }
        /// <summary>Đã thay bằng camera theo cấu hình mới: không cấp cho người dùng mới nữa.</summary>
        public bool Retired { get; set; }
        public string Name => _inner.Name;
        public bool IsConnected => _inner.IsConnected;
        public string StatusText => _inner.StatusText;
        public bool IsLive => _inner.IsLive;
        public string LastError { get; private set; }

        public bool Open()
        {
            lock (_lock)
            {
                _refs++;
                if (_inner.IsConnected) return true;
                try { var ok = _inner.Open(); LastError = ok ? null : _inner.StatusText; return ok; }
                catch (Exception ex) { LastError = ex.Message; throw; }
            }
        }

        public void Close()
        {
            lock (_lock)
            {
                if (_refs > 0) _refs--;
                if (_refs == 0) { try { _inner.Close(); } catch { } }
            }
        }

        /// <summary>Chụp: mở camera nếu chưa mở (lần mở này không tính tham chiếu — camera giữ mở tới khi đóng hết).</summary>
        public FrameInput Grab()
        {
            lock (_lock)
            {
                try
                {
                    if (!_inner.IsConnected && !_inner.Open()) throw new InvalidOperationException($"{Id}: không mở được camera — {_inner.StatusText}");
                    var f = _inner.Grab();
                    LastError = null;
                    return f;
                }
                catch (Exception ex) { LastError = ex.Message; throw; }
            }
        }

        /// <summary>Line output của camera thật (MVS). Camera giả lập / thư mục ảnh không có IO → báo lỗi.</summary>
        public void SetOutput(int line, bool on)
        {
            if (!(_inner is ICameraIo io)) throw new InvalidOperationException($"{Id}: camera {Kind} không có line output (chỉ camera MVS)");
            lock (_lock)
            {
                if (!_inner.IsConnected && !_inner.Open()) throw new InvalidOperationException($"{Id}: không mở được camera — {_inner.StatusText}");
                io.SetOutput(line, on);
            }
        }

        public bool StartLive(Action<FrameInput> onFrame) => _inner.StartLive(onFrame);
        public void StopLive() => _inner.StopLive();
        public void Dispose() => Close();

        /// <summary>Đóng hẳn (khi thay cấu hình), bất kể còn ai giữ.</summary>
        public void ForceClose()
        {
            lock (_lock) { _refs = 0; try { _inner.Close(); } catch { } }
        }
    }

    /// <summary>Bảng camera dùng chung theo mã (CAM1…).</summary>
    public sealed class CameraPool
    {
        private readonly Dictionary<string, SharedCamera> _cams = new Dictionary<string, SharedCamera>(StringComparer.OrdinalIgnoreCase);
        private readonly Func<string, ICamera> _factory;
        private readonly Func<string, string> _kind;

        public CameraPool(Func<string, ICamera> factory, Func<string, string> kind) { _factory = factory; _kind = kind; }

        public SharedCamera Get(string id)
        {
            lock (_cams)
            {
                if (!_cams.TryGetValue(id, out var c) || c.Retired)
                    _cams[id] = c = new SharedCamera(id, _kind(id), _factory(id));
                return c;
            }
        }

        /// <summary>Camera đã tạo (null nếu chưa ai dùng tới).</summary>
        public SharedCamera Peek(string id) { lock (_cams) return _cams.TryGetValue(id, out var c) ? c : null; }

        /// <summary>Sau khi đổi Cài đặt › Camera: đóng mọi camera; lần dùng sau tạo camera mới theo cấu hình mới.</summary>
        public void Reset()
        {
            List<SharedCamera> old;
            lock (_cams) { old = _cams.Values.ToList(); _cams.Clear(); }
            foreach (var c in old) { c.Retired = true; c.ForceClose(); }
        }
    }
}
