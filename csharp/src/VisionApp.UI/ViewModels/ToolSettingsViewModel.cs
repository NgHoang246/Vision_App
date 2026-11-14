using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Settings;
using VisionApp.UI.Controls;

namespace VisionApp.UI.ViewModels
{
    /// <summary>
    /// Panel cài đặt tool ngay trong Inspector: tham số, vùng (ROI vẽ trên khung ảnh), thao tác (Train).
    /// Mỗi thay đổi ghi thẳng vào tool; sau một nhịp ngắn thì lưu tool (.vpp) và chạy lại flow để thấy kết quả.
    /// </summary>
    public sealed class ToolSettingsViewModel : ObservableObject
    {
        private const int RerunDelayMs = 250;
        private readonly FlowEditorViewModel _editor;
        private readonly NodeViewModel _node;
        private readonly ToolSettings _settings;
        private readonly DispatcherTimer _timer;
        private bool _pending;
        private string _note;

        public ToolSettingsViewModel(FlowEditorViewModel editor, NodeViewModel node, ToolSettings settings, IReadOnlyList<ParamViewModel> legacy)
        {
            _editor = editor; _node = node; _settings = settings;
            Fields = settings.Fields.Select(f => new ToolFieldViewModel(this, f, legacy.FirstOrDefault(p => p.Spec.Id == f.Id))).ToList();
            Regions = new ObservableCollection<RoiItemViewModel>(settings.Regions.Select(r => new RoiItemViewModel(this, r)));
            AddRegionCommand = new RelayCommand(AddRegion);
            Actions = settings.Actions.Select(a => new ToolActionViewModel(this, a)).ToList();
            var first = Regions.FirstOrDefault(r => r.Editable && r.Geometry != null && r.Geometry.Shape != RoiShape.Whole) ?? Regions.FirstOrDefault(r => r.Editable);
            if (first != null) first.IsSelected = true;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(RerunDelayMs) };
            _timer.Tick += (s, e) => Flush(rerun: true);
        }

        public IReadOnlyList<ToolFieldViewModel> Fields { get; }
        public IReadOnlyList<ToolFieldViewModel> BasicFields => Fields.Where(f => !f.Field.Advanced).ToList();
        public IReadOnlyList<ToolFieldViewModel> AdvancedFields => Fields.Where(f => f.Field.Advanced).ToList();
        public bool HasAdvanced => Fields.Any(f => f.Field.Advanced);
        public ObservableCollection<RoiItemViewModel> Regions { get; }
        /// <summary>Tool cho thêm vùng (vd Mã vạch đọc nhiều mã theo vị trí).</summary>
        public bool CanAddRegion => _settings.AddRegion != null;
        public ICommand AddRegionCommand { get; }

        private void AddRegion()
        {
            ToolRegion added;
            try { added = _settings.AddRegion(); }
            catch (Exception ex) { _editor.Message = "Không thêm được vùng: " + ex.Message; return; }
            SyncRegions();
            var vm = Regions.FirstOrDefault(r => r.Model == added);
            if (vm != null) Select(vm);
            _editor.Message = $"Thêm \"{added?.Label}\" · kéo vùng trên ảnh tới đúng vị trí mã";
            Changed();
        }

        internal void RemoveRegion(RoiItemViewModel item)
        {
            try { item.Model.Remove?.Invoke(); }
            catch (Exception ex) { _editor.Message = "Không xóa được vùng: " + ex.Message; return; }
            SyncRegions();
            var next = Regions.FirstOrDefault(r => r.Editable);
            if (next != null) Select(next);
            Changed();
        }

        /// <summary>Đồng bộ danh sách VM với danh sách vùng của settings (sau khi thêm / xóa), giữ VM cũ để không mất trạng thái chọn.</summary>
        private void SyncRegions()
        {
            var old = Regions.ToDictionary(r => r.Model);
            Regions.Clear();
            foreach (var r in _settings.Regions) Regions.Add(old.TryGetValue(r, out var vm) ? vm : new RoiItemViewModel(this, r));
            foreach (var r in Regions) r.Reload();
            OnPropertyChanged(nameof(HasRegions));
        }
        public IReadOnlyList<ToolActionViewModel> Actions { get; }
        public bool HasFields => Fields.Count > 0;
        public bool HasRegions => Regions.Count > 0;
        public bool HasActions => Actions.Count > 0;
        public string Status => _settings.Status?.Invoke();
        public bool HasStatus => !string.IsNullOrEmpty(Status);
        internal FlowEditorViewModel Editor => _editor;
        internal NodeViewModel Node => _node;

        internal (double W, double H) ImageSize =>
            _settings.ImageWidth > 0 ? (_settings.ImageWidth, _settings.ImageHeight) : (_editor.DisplayFrame?.Width ?? 2448, _editor.DisplayFrame?.Height ?? 2048);

        /// <summary>Tool vừa đổi: hẹn lưu + chạy lại (gộp các thay đổi liên tiếp, vd kéo thanh trượt).</summary>
        internal void Changed()
        {
            _pending = true;
            _timer.Stop();
            _timer.Start();
            OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(HasStatus));
        }

        /// <summary>Lưu thay đổi đang chờ (rời node / đóng editor); chạy lại flow nếu <paramref name="rerun"/>.</summary>
        public void Flush(bool rerun)
        {
            _timer.Stop();
            if (!_pending) return;
            if (_editor.IsBusy && rerun) { _timer.Start(); return; } // đang chạy flow → đợi xong rồi chạy lại
            _pending = false;
            try { _settings.Save?.Invoke(); }
            catch (Exception ex) { _editor.Message = "Không lưu được cấu hình tool: " + ex.Message; return; }
            _editor.MarkDirty(true);
            if (rerun) _editor.RerunNow();
            if (_note != null) { _editor.Message = _note + " · " + _editor.Message; _note = null; } // giữ thông báo của thao tác (vd Train)
        }

        /// <summary>Thông báo của thao tác, hiện kèm kết quả lần chạy lại.</summary>
        internal void Note(string message) { _note = message; _editor.Message = message; }

        /// <summary>Sau mỗi lần chạy / khi editor VisionPro đóng: nhận ảnh vào mới và đọc lại giá trị từ tool.</summary>
        public void Refresh(IDictionary<string, object> inputs)
        {
            if (inputs != null) _settings.UpdateInputs?.Invoke(inputs);
            foreach (var f in Fields) f.Reload();
            foreach (var r in Regions) r.Reload();
            OnPropertyChanged(nameof(Status)); OnPropertyChanged(nameof(HasStatus));
        }

        internal void ReloadFields() { foreach (var f in Fields) f.Reload(); }

        internal void Select(RoiItemViewModel item)
        {
            foreach (var r in Regions) r.SetSelected(r == item);
        }
    }

    public sealed class ToolFieldViewModel : ObservableObject
    {
        private readonly ToolSettingsViewModel _owner;

        public ToolFieldViewModel(ToolSettingsViewModel owner, ToolField field, ParamViewModel link)
        {
            _owner = owner; Field = field; Link = link;
            if (link != null) link.PropertyChanged += OnLinkChanged;
        }

        public ToolField Field { get; }
        /// <summary>Tham số cũ cùng Id (ParamSpec.ToolOwned): dùng cho 🔗 liên kết giá trị lúc chạy.</summary>
        public ParamViewModel Link { get; }
        public string Label => Field.Label;
        public string Unit => Field.Unit;
        public string Tip => Field.Tip;
        public bool IsBound => Link?.IsBound == true;
        public bool CanBind => Link?.CanBind == true;
        public bool IsNumber => Field.Kind == FieldKind.Number && !IsBound;
        public bool IsChoice => Field.Kind == FieldKind.Choice && !IsBound;
        public bool IsBool => Field.Kind == FieldKind.Bool && !IsBound;
        public bool IsText => (Field.Kind == FieldKind.Text || Field.Kind == FieldKind.Number) && !IsBound;
        /// <summary>Thanh trượt cho số có khoảng giá trị vừa phải (vd ngưỡng 0–255, score 0–1).</summary>
        public bool HasSlider => IsNumber && Field.HasRange && (Field.Max - Field.Min) / Field.Step <= 2000;
        /// <summary>Ô nhập chiếm cả dòng (không có thanh trượt).</summary>
        public bool IsPlainText => IsText && !HasSlider;
        public double Min => Field.Min;
        public double Max => Field.Max;
        public double Step => Field.Step;
        public IReadOnlyList<string> Options => Field.Options;

        private object Raw
        {
            get { try { return Field.Get(); } catch { return null; } }
        }

        public double Number
        {
            get { try { return Convert.ToDouble(Raw, CultureInfo.InvariantCulture); } catch { return 0; } }
            set
            {
                value = Math.Round(value, Math.Max(Field.Decimals, 0));
                if (Math.Abs(Number - value) < 1e-9) return;
                Apply(value);
            }
        }

        /// <summary>Ô nhập: số theo dạng hiển thị (nhận cả dấu phẩy) hoặc chuỗi.</summary>
        public string Text
        {
            get
            {
                if (Field.Kind != FieldKind.Number) return Raw as string ?? "";
                return Number.ToString("0." + new string('#', Math.Max(Field.Decimals, 0)), CultureInfo.InvariantCulture);
            }
            set
            {
                if (Field.Kind != FieldKind.Number) { if ((Raw as string ?? "") != (value ?? "")) Apply(value ?? ""); return; }
                if (double.TryParse((value ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) Number = d;
                else OnPropertyChanged(); // nhập sai → hiện lại giá trị cũ
            }
        }

        public string Choice
        {
            get => Raw as string;
            set { if (value != null && value != Choice) Apply(value); }
        }

        public bool Flag
        {
            get => Raw is bool b && b;
            set { if (value != Flag) Apply(value); }
        }

        private void Apply(object value)
        {
            try { Field.Set(value); }
            catch (Exception ex) { _owner.Editor.Message = $"{Label}: {ex.Message}"; }
            _owner.ReloadFields(); // một tham số có thể kéo theo tham số khác (vd bật QR tự tắt DataMatrix)
            _owner.Changed();
            _owner.Node.RefreshDescription();
        }

        public void Reload() => OnPropertyChanged(string.Empty);

        private void OnLinkChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(ParamViewModel.IsBound)) return;
            // Bỏ liên kết: giá trị cuối cùng đã nằm trong tool; xóa hằng số cũ trong JSON để lần sau không bị chuyển đè lên tool
            if (!Link.IsBound) _owner.Node.Model.Params.Remove(Field.Id);
            Reload();
            _owner.Changed();
        }
    }

    public sealed class ToolActionViewModel
    {
        public ToolActionViewModel(ToolSettingsViewModel owner, ToolAction action)
        {
            Label = action.Label; Tip = action.Tip;
            Command = new RelayCommand(() =>
            {
                string msg;
                try { msg = action.Run(); }
                catch (Exception ex) { msg = $"{action.Label}: {ex.Message}"; }
                owner.Note(msg);
                owner.Changed();
                owner.Refresh(null);
            });
        }
        public string Label { get; }
        public string Tip { get; }
        public ICommand Command { get; }
    }

    /// <summary>Một ROI của tool: hiện trên khung ảnh (kéo / đổi cỡ / xoay) và trong panel (chọn hình).</summary>
    public sealed class RoiItemViewModel : ObservableObject, IRoiItem
    {
        private readonly ToolSettingsViewModel _owner;
        private readonly ToolRegion _region;
        private bool _isSelected;

        public RoiItemViewModel(ToolSettingsViewModel owner, ToolRegion region)
        {
            _owner = owner; _region = region;
            ShapeOptions = region.Shapes.Select(s => new ShapeOption(s)).ToList();
            SelectCommand = new RelayCommand(() => _owner.Select(this));
            RemoveCommand = new RelayCommand(() => _owner.RemoveRegion(this));
            Reload();
        }

        internal ToolRegion Model => _region;

        /// <summary>Tên vùng; sửa được khi tool cho đổi tên (vùng của node nhiều vùng).</summary>
        public string Label
        {
            get => _region.Label;
            set
            {
                if (_region.Rename == null || value == _region.Label) return;
                var before = _region.Label;
                _region.Rename(value);
                if (_region.Label == before) _owner.Editor.Message = "Tên vùng trống hoặc trùng với vùng khác";
                else _owner.Changed();
                OnPropertyChanged();
            }
        }
        public bool CanRename => _region.Rename != null && Editable;
        public bool FixedName => !CanRename;
        public bool CanRemove => _region.Remove != null && Editable;
        public ICommand RemoveCommand { get; }
        public string Tip => _region.Tip;
        public bool Editable => !_region.FromPort;
        public bool ShowDirection => _region.ShowDirection;
        public RoiGeometry Geometry { get; private set; }
        /// <summary>Vùng kiểu app chưa sửa được (đa giác, vành khuyên…) → chỉ sửa bằng editor VisionPro.</summary>
        public bool Unsupported => Geometry == null;
        public IReadOnlyList<ShapeOption> ShapeOptions { get; }
        public bool HasShapeChoice => Editable && ShapeOptions.Count > 1;
        public ICommand SelectCommand { get; }

        public bool IsSelected
        {
            get => _isSelected;
            set { if (value) _owner.Select(this); else SetSelected(false); }
        }

        internal void SetSelected(bool value)
        {
            if (_isSelected == value) return;
            _isSelected = value;
            OnPropertyChanged(nameof(IsSelected));
        }

        public ShapeOption Shape
        {
            get => ShapeOptions.FirstOrDefault(o => o.Shape == Geometry?.Shape);
            set
            {
                if (value == null || value.Shape == Geometry?.Shape) return;
                var (w, h) = _owner.ImageSize;
                Commit(RoiGeometry.Default(value.Shape, w, h));
                _owner.Select(this);
            }
        }

        public string Summary
        {
            get
            {
                var g = Geometry;
                if (g == null) return "Kiểu vùng khác (sửa bằng Nâng cao…)";
                switch (g.Shape)
                {
                    case RoiShape.Rectangle: return $"{g.W:0}×{g.H:0} px · {g.Angle * 180 / Math.PI:0.#}°";
                    case RoiShape.Circle: return $"R {g.R:0.#} px";
                    default: return "Cả ảnh";
                }
            }
        }

        public void Commit(RoiGeometry g)
        {
            if (!Editable) return;
            try { _region.Set(g); }
            catch (Exception ex) { _owner.Editor.Message = $"{Label}: {ex.Message}"; }
            Reload();
            _owner.Changed();
        }

        public void Reload()
        {
            try { Geometry = _region.Get(); } catch { Geometry = null; }
            OnPropertyChanged(nameof(Geometry)); OnPropertyChanged(nameof(Shape)); OnPropertyChanged(nameof(Summary)); OnPropertyChanged(nameof(Unsupported));
        }

        void IRoiItem.Select() => _owner.Select(this);

        public sealed class ShapeOption
        {
            public ShapeOption(RoiShape shape) { Shape = shape; }
            public RoiShape Shape { get; }
            public string Label => Shape == RoiShape.Rectangle ? "Chữ nhật" : Shape == RoiShape.Circle ? "Tròn" : "Cả ảnh";
            public override string ToString() => Label;
        }
    }
}
