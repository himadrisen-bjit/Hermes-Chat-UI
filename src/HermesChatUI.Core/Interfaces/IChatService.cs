using HermesChatUI.Core.Models;

namespace HermesChatUI.Core.Interfaces;

public interface IChatService
{
    Task<ChatSession> CreateSessionAsync(string? title = null, string? model = null, string? provider = null, bool isTemporary = false);
    Task<IEnumerable<ChatSession>> GetSessionsAsync(bool includeTemporary = false);
    Task<ChatSession?> GetSessionAsync(Guid sessionId);
    Task<ChatMessage> SendMessageAsync(Guid sessionId, string content, CancellationToken ct = default);
    Task DeleteSessionAsync(Guid sessionId);
    Task RenameSessionAsync(Guid sessionId, string newTitle);
    Task UpdateSessionModelAsync(Guid sessionId, string model, string provider);
    Task<IReadOnlyList<LlmModel>> GetAvailableModelsAsync(CancellationToken ct = default);

    // ── Real-time runs ──────────────────────────────────────────
    Task<string> StartRunAsync(Guid sessionId, string content, CancellationToken ct = default);
    IAsyncEnumerable<RunEvent> StreamRunEventsAsync(string runId, CancellationToken ct = default);
    Task SubmitApprovalAsync(string runId, string choice, CancellationToken ct = default);
    Task StopRunAsync(string runId, CancellationToken ct = default);
    Task FinalizeRunAsync(Guid sessionId, RunEvent completedEvent, CancellationToken ct = default);
}
