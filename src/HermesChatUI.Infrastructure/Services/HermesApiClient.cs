using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using HermesChatUI.Core.Interfaces;
using HermesChatUI.Core.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HermesChatUI.Infrastructure.Services;

public class HermesApiClient : IHermesApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<HermesApiClient> _logger;

    public HermesApiClient(HttpClient http, ILogger<HermesApiClient> logger, IConfiguration config)
    {
        _http = http;
        _logger = logger;
        var baseUrl = config["Hermes:ApiBaseUrl"] ?? "http://localhost:8080";
        var authToken = config["Hermes:ApiToken"] ?? "hermes-api-token-2026";

        _http.BaseAddress = new Uri(baseUrl);
        _http.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", authToken);
        _http.Timeout = TimeSpan.FromMinutes(10);
    }

    // ── Models ──────────────────────────────────────────────────

    public async Task<IReadOnlyList<LlmModel>> GetModelsAsync(CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync("/v1/models", ct);
            resp.EnsureSuccessStatusCode();
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var models = new List<LlmModel>();

            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                foreach (var m in data.EnumerateArray())
                {
                    var id = m.GetProperty("id").GetString() ?? "";
                    var provider = m.TryGetProperty("owned_by", out var ob) ? ob.GetString() ?? "" : "";

                    models.Add(new LlmModel
                    {
                        Id = id,
                        Name = FormatModelName(id),
                        Provider = provider,
                        ContextWindow = m.TryGetProperty("context_window", out var cw) ? cw.GetInt32() : 0,
                        Description = m.TryGetProperty("description", out var desc) ? desc.GetString() : null,
                        InputCostPer1K = m.TryGetProperty("pricing", out var p) && p.TryGetProperty("input", out var inp) ? inp.GetDecimal() : 0,
                        OutputCostPer1K = m.TryGetProperty("pricing", out var p2) && p2.TryGetProperty("output", out var outp) ? outp.GetDecimal() : 0,
                    });
                }
            }

            return models.Count > 0 ? models.OrderBy(m => m.Provider).ThenBy(m => m.Name).ToList() : GetFallbackModels();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch models from Hermes API, using fallback");
            return GetFallbackModels();
        }
    }

    // ── Chat Completions (simple) ───────────────────────────────

    public async Task<ChatCompletionResponse> SendChatAsync(
        string message, string model, string? sessionId = null, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["model"] = model,
            ["messages"] = new[] { new { role = "user", content = message } },
            ["stream"] = false
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions")
        {
            Content = JsonContent(payload)
        };
        if (!string.IsNullOrEmpty(sessionId))
            req.Headers.Add("X-Hermes-Session-Id", sessionId);

        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        var choice = doc.RootElement.GetProperty("choices")[0];
        var content = choice.GetProperty("message").GetProperty("content").GetString() ?? "";

        int promptTokens = 0, completionTokens = 0;
        if (doc.RootElement.TryGetProperty("usage", out var usage))
        {
            promptTokens = usage.TryGetProperty("prompt_tokens", out var pt) ? pt.GetInt32() : 0;
            completionTokens = usage.TryGetProperty("completion_tokens", out var ct2) ? ct2.GetInt32() : 0;
        }

        return new ChatCompletionResponse(content, promptTokens, completionTokens, null);
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        string message, string model, string? sessionId = null,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["model"] = model,
            ["messages"] = new[] { new { role = "user", content = message } },
            ["stream"] = true
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "/v1/chat/completions")
        {
            Content = JsonContent(payload)
        };
        if (!string.IsNullOrEmpty(sessionId))
            req.Headers.Add("X-Hermes-Session-Id", sessionId);

        var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ")) continue;
            var data = line[6..];
            if (data == "[DONE]") break;

            string? content = null;
            try
            {
                using var doc = JsonDocument.Parse(data);
                content = doc.RootElement.GetProperty("choices")[0]
                    .GetProperty("delta").TryGetProperty("content", out var c) ? c.GetString() : null;
            }
            catch { continue; }

            if (!string.IsNullOrEmpty(content))
                yield return content;
        }
    }

    // ── Runs API (real-time with approvals) ─────────────────────

    public async Task<RunStartResponse> StartRunAsync(RunStartRequest request, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["input"] = request.Input,
        };
        if (!string.IsNullOrEmpty(request.Model))
            payload["model"] = request.Model;
        if (!string.IsNullOrEmpty(request.SessionId))
            payload["session_id"] = request.SessionId;
        if (!string.IsNullOrEmpty(request.Instructions))
            payload["instructions"] = request.Instructions;
        if (request.ConversationHistory is { Count: > 0 })
            payload["conversation_history"] = request.ConversationHistory;

        using var req = new HttpRequestMessage(HttpMethod.Post, "/v1/runs")
        {
            Content = JsonContent(payload)
        };

        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        return new RunStartResponse(
            doc.RootElement.GetProperty("run_id").GetString() ?? "",
            doc.RootElement.GetProperty("status").GetString() ?? "");
    }

    public async IAsyncEnumerable<RunEvent> StreamRunEventsAsync(
        string runId, [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/v1/runs/{runId}/events");

        var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        while (!reader.EndOfStream && !ct.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line)) continue;
            if (!line.StartsWith("data: ")) continue;
            var data = line[6..];

            RunEvent? evt = null;
            try
            {
                evt = JsonSerializer.Deserialize<RunEvent>(data, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                });
            }
            catch { continue; }

            if (evt is not null)
                yield return evt;
        }
    }

    public async Task<RunApprovalResponse> SubmitApprovalAsync(
        string runId, string choice, bool resolveAll = false, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["choice"] = choice };
        if (resolveAll) payload["all"] = true;

        using var req = new HttpRequestMessage(HttpMethod.Post, $"/v1/runs/{runId}/approval")
        {
            Content = JsonContent(payload)
        };

        var resp = await _http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);

        return new RunApprovalResponse(
            doc.RootElement.GetProperty("run_id").GetString() ?? "",
            doc.RootElement.GetProperty("choice").GetString() ?? "",
            doc.RootElement.TryGetProperty("resolved", out var r) ? r.GetInt32() : 0);
    }

    public async Task StopRunAsync(string runId, CancellationToken ct = default)
    {
        var resp = await _http.PostAsync($"/v1/runs/{runId}/stop", null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task<RunStatusResponse?> GetRunStatusAsync(string runId, CancellationToken ct = default)
    {
        try
        {
            var resp = await _http.GetAsync($"/v1/runs/{runId}", ct);
            if (!resp.IsSuccessStatusCode) return null;
            var json = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return new RunStatusResponse(
                root.GetProperty("run_id").GetString() ?? "",
                root.GetProperty("status").GetString() ?? "",
                root.TryGetProperty("output", out var o) ? o.GetString() : null);
        }
        catch { return null; }
    }

    // ── Helpers ─────────────────────────────────────────────────

    private static StringContent JsonContent(object obj) =>
        new(JsonSerializer.Serialize(obj), Encoding.UTF8, "application/json");

    private static string FormatModelName(string id) => id switch
    {
        var s when s.Contains("claude-sonnet") => "Claude Sonnet",
        var s when s.Contains("claude-opus") => "Claude Opus",
        var s when s.Contains("claude-haiku") => "Claude Haiku",
        var s when s.Contains("gpt-4o-mini") => "GPT-4o Mini",
        var s when s.Contains("gpt-4o") => "GPT-4o",
        var s when s.Contains("gpt-4-turbo") => "GPT-4 Turbo",
        var s when s.Contains("gpt-4") => "GPT-4",
        var s when s.Contains("deepseek") => "DeepSeek",
        var s when s.Contains("gemini") => "Gemini",
        var s when s.Contains("mimo") => "MiMo",
        var s when s.Contains("qwen") => "Qwen",
        _ => id
    };

    private static IReadOnlyList<LlmModel> GetFallbackModels() => new List<LlmModel>
    {
        new() { Id = "claude-sonnet-4",        Name = "Claude Sonnet 4",    Provider = "copilot",    InputCostPer1K = 0.003m,  OutputCostPer1K = 0.015m,  ContextWindow = 200000 },
        new() { Id = "claude-opus-4",           Name = "Claude Opus 4",      Provider = "copilot",    InputCostPer1K = 0.015m,  OutputCostPer1K = 0.075m,  ContextWindow = 200000 },
        new() { Id = "claude-haiku-3-5",        Name = "Claude Haiku 3.5",   Provider = "copilot",    InputCostPer1K = 0.001m,  OutputCostPer1K = 0.005m,  ContextWindow = 200000 },
        new() { Id = "gpt-4o",                  Name = "GPT-4o",             Provider = "openai",     InputCostPer1K = 0.005m,  OutputCostPer1K = 0.015m,  ContextWindow = 128000 },
        new() { Id = "gpt-4o-mini",             Name = "GPT-4o Mini",        Provider = "openai",     InputCostPer1K = 0.00015m,OutputCostPer1K = 0.0006m, ContextWindow = 128000 },
        new() { Id = "gpt-4-turbo",             Name = "GPT-4 Turbo",        Provider = "openai",     InputCostPer1K = 0.01m,   OutputCostPer1K = 0.03m,   ContextWindow = 128000 },
        new() { Id = "deepseek/deepseek-chat",  Name = "DeepSeek Chat",      Provider = "openrouter", InputCostPer1K = 0.00014m,OutputCostPer1K = 0.00028m,ContextWindow = 64000  },
        new() { Id = "gemini-2.0-flash",        Name = "Gemini 2.0 Flash",   Provider = "google",     InputCostPer1K = 0.0001m, OutputCostPer1K = 0.0004m, ContextWindow = 1000000 },
    };
}
