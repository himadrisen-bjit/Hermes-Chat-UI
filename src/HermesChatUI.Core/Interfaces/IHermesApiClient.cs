using HermesChatUI.Core.Models;

namespace HermesChatUI.Core.Interfaces;

public interface IHermesApiClient
{
    Task<IReadOnlyList<LlmModel>> GetModelsAsync(CancellationToken ct = default);
    Task<ChatCompletionResponse> SendChatAsync(
        string message, string model, string? sessionId = null, CancellationToken ct = default);
    IAsyncEnumerable<string> StreamChatAsync(
        string message, string model, string? sessionId = null, CancellationToken ct = default);

    // ── Runs API (real-time with approval support) ──────────────
    Task<RunStartResponse> StartRunAsync(RunStartRequest request, CancellationToken ct = default);
    IAsyncEnumerable<RunEvent> StreamRunEventsAsync(string runId, CancellationToken ct = default);
    Task<RunApprovalResponse> SubmitApprovalAsync(string runId, string choice, bool resolveAll = false, CancellationToken ct = default);
    Task StopRunAsync(string runId, CancellationToken ct = default);
    Task<RunStatusResponse?> GetRunStatusAsync(string runId, CancellationToken ct = default);
}

public record ChatCompletionResponse(
    string Content,
    int PromptTokens,
    int CompletionTokens,
    decimal? Cost);

public record RunStartRequest(
    string Input,
    string? Model = null,
    string? SessionId = null,
    string? Instructions = null,
    List<Dictionary<string, string>>? ConversationHistory = null);

public record RunStartResponse(string RunId, string Status);

public record RunApprovalResponse(string RunId, string Choice, int Resolved);

public record RunStatusResponse(string RunId, string Status, string? Output = null);
