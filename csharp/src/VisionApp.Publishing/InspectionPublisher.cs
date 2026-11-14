using System;
using System.Collections.Concurrent;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VisionApp.Publishing
{
    public sealed class PublishResult
    {
        public bool Ok { get; set; }
        public string InspectionId { get; set; }
        public string Status { get; set; }
        public bool RoutedToClaude { get; set; }
        public string RouteReason { get; set; }
        public string Error { get; set; }
        public override string ToString() => Ok
            ? $"{InspectionId}: {Status}" + (RoutedToClaude ? $" → Claude ({RouteReason})" : "")
            : $"Lỗi gửi: {Error}";
    }

    /// <summary>
    /// Gửi kết quả kiểm tra lên backend (Plan.md mục 3 "Bước publish phải bất đồng bộ và bỏ qua lỗi").
    /// <see cref="Enqueue"/> không bao giờ chặn hay ném lỗi: hàng đợi đầy thì bỏ message và tăng DroppedCount.
    /// </summary>
    public sealed class InspectionPublisher : IDisposable
    {
        private readonly HttpClient _http;
        private readonly BlockingCollection<(InspectionEventDto Event, byte[] Png)> _queue;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Thread _thread;
        private long _sent, _failed, _dropped;

        public InspectionPublisher(string baseUrl, string apiKey = null, int capacity = 200, HttpMessageHandler handler = null)
        {
            _http = handler == null ? new HttpClient() : new HttpClient(handler);
            _http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            _http.Timeout = TimeSpan.FromSeconds(15);
            if (!string.IsNullOrEmpty(apiKey)) _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
            _queue = new BlockingCollection<(InspectionEventDto, byte[])>(capacity);
            _thread = new Thread(Loop) { IsBackground = true, Name = "InspectionPublisher" };
            _thread.Start();
        }

        public long SentCount => Interlocked.Read(ref _sent);
        public long FailedCount => Interlocked.Read(ref _failed);
        public long DroppedCount => Interlocked.Read(ref _dropped);
        public int QueueLength => _queue.Count;

        /// <summary>Phát sinh trên luồng nền sau mỗi lần gửi (thành công hoặc bỏ cuộc).</summary>
        public event Action<PublishResult> Published;

        /// <summary>Đưa vào hàng đợi gửi nền. Trả false nếu hàng đợi đầy (message bị bỏ).</summary>
        public bool Enqueue(InspectionEventDto ev, byte[] png)
        {
            if (_queue.TryAdd((ev, png))) return true;
            Interlocked.Increment(ref _dropped);
            return false;
        }

        /// <summary>Gửi ngay và chờ kết quả (dùng trong editor để thử kết nối).</summary>
        public async Task<PublishResult> SendAsync(InspectionEventDto ev, byte[] png, CancellationToken ct = default)
        {
            try
            {
                using (var form = new MultipartFormDataContent())
                {
                    form.Add(new StringContent(JsonConvert.SerializeObject(ev), Encoding.UTF8), "event");
                    var img = new ByteArrayContent(png);
                    img.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    form.Add(img, "image", ev.InspectionId + ".png");
                    using (var resp = await _http.PostAsync("api/inspections", form, ct).ConfigureAwait(false))
                    {
                        var body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if (!resp.IsSuccessStatusCode)
                            return new PublishResult { InspectionId = ev.InspectionId, Error = $"HTTP {(int)resp.StatusCode}: {body}" };
                        var j = JObject.Parse(body);
                        return new PublishResult
                        {
                            Ok = true, InspectionId = (string)j["inspection_id"], Status = (string)j["status"],
                            RoutedToClaude = (bool?)j["routed_to_claude"] ?? false, RouteReason = (string)j["route_reason"],
                        };
                    }
                }
            }
            catch (Exception ex) when (!(ex is OperationCanceledException) || !ct.IsCancellationRequested)
            {
                return new PublishResult { InspectionId = ev.InspectionId, Error = ex.GetBaseException().Message };
            }
        }

        private void Loop()
        {
            try
            {
                foreach (var item in _queue.GetConsumingEnumerable(_cts.Token))
                {
                    PublishResult res = null;
                    for (var attempt = 1; attempt <= 3 && !_cts.IsCancellationRequested; attempt++)
                    {
                        res = SendAsync(item.Event, item.Png, _cts.Token).GetAwaiter().GetResult();
                        // 4xx (trừ 408/429) là lỗi dữ liệu: thử lại vô ích
                        if (res.Ok || (res.Error != null && res.Error.StartsWith("HTTP 4") && !res.Error.StartsWith("HTTP 408") && !res.Error.StartsWith("HTTP 429"))) break;
                        Thread.Sleep(500 * attempt);
                    }
                    if (res != null && res.Ok) Interlocked.Increment(ref _sent); else Interlocked.Increment(ref _failed);
                    try { Published?.Invoke(res); } catch { /* lỗi ở người nghe không được làm chết luồng gửi */ }
                }
            }
            catch (OperationCanceledException) { }
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _cts.CancelAfter(TimeSpan.FromSeconds(3));
            _thread.Join(TimeSpan.FromSeconds(5));
            _cts.Cancel();
            _http.Dispose();
        }
    }
}
