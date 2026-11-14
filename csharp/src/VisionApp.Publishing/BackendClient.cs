using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VisionApp.Publishing
{
    /// <summary>Khớp InspectionOut / ClaudeResultOut của backend (backend/visionapp/schemas.py).</summary>
    public sealed class InspectionDto
    {
        [JsonProperty("inspection_id")] public string InspectionId { get; set; }
        [JsonProperty("line_id")] public string LineId { get; set; }
        [JsonProperty("station_id")] public string StationId { get; set; }
        [JsonProperty("camera_id")] public string CameraId { get; set; }
        [JsonProperty("product_code")] public string ProductCode { get; set; }
        [JsonProperty("lot_no")] public string LotNo { get; set; }
        [JsonProperty("captured_at")] public DateTimeOffset CapturedAt { get; set; }
        [JsonProperty("fast_result")] public string FastResult { get; set; }
        [JsonProperty("fast_defect_type")] public string FastDefectType { get; set; }
        [JsonProperty("fast_score")] public double? FastScore { get; set; }
        [JsonProperty("fast_margin")] public double? FastMargin { get; set; }
        [JsonProperty("cycle_ms")] public double CycleMs { get; set; }
        [JsonProperty("status")] public string Status { get; set; }
        [JsonProperty("route_reason")] public string RouteReason { get; set; }
        [JsonProperty("final_result")] public string FinalResult { get; set; }
        [JsonProperty("final_source")] public string FinalSource { get; set; }
        [JsonProperty("claude")] public ClaudeDto Claude { get; set; }
    }

    public sealed class ClaudeDto
    {
        [JsonProperty("model")] public string Model { get; set; }
        [JsonProperty("prompt_version")] public string PromptVersion { get; set; }
        [JsonProperty("result")] public string Result { get; set; }
        [JsonProperty("defects")] public List<DefectDto> Defects { get; set; } = new List<DefectDto>();
        [JsonProperty("confidence")] public double? Confidence { get; set; }
        [JsonProperty("reason")] public string Reason { get; set; }
        [JsonProperty("agrees_with_fast_layer")] public bool? AgreesWithFastLayer { get; set; }
        [JsonProperty("cost_usd")] public double CostUsd { get; set; }
        [JsonProperty("latency_ms")] public double LatencyMs { get; set; }
        [JsonProperty("error")] public string Error { get; set; }
    }

    public sealed class DefectDto
    {
        [JsonProperty("type")] public string Type { get; set; }
        [JsonProperty("location")] public string Location { get; set; }
        [JsonProperty("severity")] public string Severity { get; set; }
    }

    public sealed class UserDto
    {
        [JsonProperty("id")] public string Id { get; set; }
        [JsonProperty("display_name")] public string DisplayName { get; set; }
        [JsonProperty("role")] public string Role { get; set; }
        [JsonProperty("has_card")] public bool HasCard { get; set; }
        [JsonProperty("active")] public bool Active { get; set; } = true;

        public static int Rank(string role) => role == "admin" ? 2 : role == "engineer" ? 1 : role == "operator" ? 0 : -1;
        public bool AtLeast(string role) => Rank(Role) >= Rank(role);
        public string RoleText => Role == "admin" ? "Quản trị" : Role == "engineer" ? "Kỹ sư" : "Vận hành";
    }

    public sealed class LoginDto
    {
        [JsonProperty("token")] public string Token { get; set; }
        [JsonProperty("user")] public UserDto User { get; set; }
        [JsonProperty("expires_in_s")] public int ExpiresInS { get; set; }
    }

    public sealed class InspectionQuery
    {
        public string CameraId { get; set; }
        public string FinalResult { get; set; }
        public string Status { get; set; }
        public string LotNo { get; set; }
        public DateTimeOffset? Since { get; set; }
        public DateTimeOffset? Until { get; set; }
        public int Limit { get; set; } = 200;
        public int Offset { get; set; }

        public string ToQueryString()
        {
            var p = new List<string>();
            void Add(string k, string v) { if (!string.IsNullOrEmpty(v)) p.Add(k + "=" + Uri.EscapeDataString(v)); }
            Add("camera_id", CameraId); Add("final_result", FinalResult); Add("status", Status); Add("lot_no", LotNo);
            Add("since", Since?.UtcDateTime.ToString("o")); Add("until", Until?.UtcDateTime.ToString("o"));
            p.Add("limit=" + Limit); p.Add("offset=" + Offset);
            return string.Join("&", p);
        }
    }

    public sealed class ApiResult<T>
    {
        public T Value { get; set; }
        public int StatusCode { get; set; }
        public string Error { get; set; }
        public bool Ok => Error == null;
        /// <summary>Không kết nối được máy chủ (khác với máy chủ trả lỗi).</summary>
        public bool Offline { get; set; }
    }

    /// <summary>Gọi API backend cho các màn Duyệt (S8), Lịch sử (S9), Thống kê (S10).</summary>
    public sealed class BackendClient : IDisposable
    {
        private readonly HttpClient _http;

        public BackendClient(string baseUrl, string apiKey = null, HttpMessageHandler handler = null)
        {
            _http = handler == null ? new HttpClient() : new HttpClient(handler);
            _http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
            _http.Timeout = TimeSpan.FromSeconds(10);
            if (!string.IsNullOrEmpty(apiKey)) _http.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        }

        public string BaseUrl => _http.BaseAddress.ToString();

        private readonly object _sessionLock = new object();

        /// <summary>Token phiên đăng nhập; gửi kèm mọi request qua header X-Session. null = chưa đăng nhập.</summary>
        public void SetSession(string token)
        {
            lock (_sessionLock)
            {
                _http.DefaultRequestHeaders.Remove("X-Session");
                if (!string.IsNullOrEmpty(token)) _http.DefaultRequestHeaders.Add("X-Session", token);
            }
        }

        public Task<ApiResult<LoginDto>> LoginCardAsync(string cardUid, CancellationToken ct = default) =>
            PostJsonAsync<LoginDto>("api/auth/card", new { card_uid = cardUid }, ct);

        public Task<ApiResult<LoginDto>> LoginPasswordAsync(string username, string password, CancellationToken ct = default) =>
            PostJsonAsync<LoginDto>("api/auth/password", new { username, password }, ct);

        public Task<ApiResult<JObject>> LogoutAsync(CancellationToken ct = default) =>
            PostJsonAsync<JObject>("api/auth/logout", new { }, ct);

        public Task<ApiResult<JObject>> PostAuditAsync(string action, string entity, object before, object after, CancellationToken ct = default) =>
            PostJsonAsync<JObject>("api/audit", new { action, entity, before, after }, ct);

        public Task<ApiResult<List<InspectionDto>>> ListInspectionsAsync(InspectionQuery q, CancellationToken ct = default) =>
            GetJsonAsync<List<InspectionDto>>("api/inspections?" + q.ToQueryString(), ct);

        private async Task<ApiResult<T>> PostJsonAsync<T>(string path, object body, CancellationToken ct) where T : class
        {
            try
            {
                using (var content = new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json"))
                using (var r = await _http.PostAsync(path, content, ct).ConfigureAwait(false))
                {
                    var text = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!r.IsSuccessStatusCode) return new ApiResult<T> { StatusCode = (int)r.StatusCode, Error = Detail(text) ?? $"HTTP {(int)r.StatusCode}" };
                    return new ApiResult<T> { StatusCode = (int)r.StatusCode, Value = string.IsNullOrWhiteSpace(text) ? null : JsonConvert.DeserializeObject<T>(text) };
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { return Offline<T>(ex); }
        }

        public Task<ApiResult<List<InspectionDto>>> GetReviewQueueAsync(string cameraId = null, CancellationToken ct = default) =>
            GetJsonAsync<List<InspectionDto>>("api/review/queue" + (cameraId == null ? "" : "?camera_id=" + Uri.EscapeDataString(cameraId)), ct);

        public Task<ApiResult<JObject>> GetStatsAsync(int hours = 24, CancellationToken ct = default) =>
            GetJsonAsync<JObject>($"api/stats/summary?hours={hours}", ct);

        public async Task<ApiResult<byte[]>> GetImageAsync(string inspectionId, bool sent = false, CancellationToken ct = default)
        {
            try
            {
                using (var r = await _http.GetAsync($"api/inspections/{Uri.EscapeDataString(inspectionId)}/image" + (sent ? "?sent=true" : ""), ct).ConfigureAwait(false))
                {
                    if (!r.IsSuccessStatusCode) return new ApiResult<byte[]> { StatusCode = (int)r.StatusCode, Error = $"HTTP {(int)r.StatusCode}" };
                    return new ApiResult<byte[]> { StatusCode = 200, Value = await r.Content.ReadAsByteArrayAsync().ConfigureAwait(false) };
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { return Offline<byte[]>(ex); }
        }

        /// <param name="decision">"OK" hoặc "NG"</param>
        /// <param name="reason">Bắt buộc khi quyết định ngược với Claude hoặc tầng nhanh (backend trả 422 nếu thiếu).</param>
        public async Task<ApiResult<InspectionDto>> DecideAsync(string inspectionId, string decision, string operatorId,
            string defectType, string reason, CancellationToken ct = default)
        {
            var body = JsonConvert.SerializeObject(new { decision, operator_id = operatorId, defect_type = defectType, reason });
            try
            {
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                using (var r = await _http.PostAsync($"api/review/{Uri.EscapeDataString(inspectionId)}/decision", content, ct).ConfigureAwait(false))
                {
                    var text = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!r.IsSuccessStatusCode) return new ApiResult<InspectionDto> { StatusCode = (int)r.StatusCode, Error = Detail(text) ?? $"HTTP {(int)r.StatusCode}" };
                    return new ApiResult<InspectionDto> { StatusCode = (int)r.StatusCode, Value = JsonConvert.DeserializeObject<InspectionDto>(text) };
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { return Offline<InspectionDto>(ex); }
        }

        private async Task<ApiResult<T>> GetJsonAsync<T>(string path, CancellationToken ct)
        {
            try
            {
                using (var r = await _http.GetAsync(path, ct).ConfigureAwait(false))
                {
                    var text = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!r.IsSuccessStatusCode) return new ApiResult<T> { StatusCode = (int)r.StatusCode, Error = Detail(text) ?? $"HTTP {(int)r.StatusCode}" };
                    return new ApiResult<T> { StatusCode = (int)r.StatusCode, Value = JsonConvert.DeserializeObject<T>(text) };
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { return Offline<T>(ex); }
        }

        private static ApiResult<T> Offline<T>(Exception ex) =>
            new ApiResult<T> { Offline = true, Error = "Không kết nối được máy chủ: " + ex.GetBaseException().Message };

        private static string Detail(string json)
        {
            try { return JObject.Parse(json)["detail"]?.ToString(); } catch { return null; }
        }

        public void Dispose() => _http.Dispose();
    }
}
