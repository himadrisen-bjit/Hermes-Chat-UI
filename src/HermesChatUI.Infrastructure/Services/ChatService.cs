using System.Runtime.CompilerServices;
using HermesChatUI.Core.Interfaces;
using HermesChatUI.Core.Models;
using Microsoft.Extensions.Logging;

namespace HermesChatUI.Infrastructure.Services;

public class ChatService : IChatService
{
    private readonly IChatSessionRepository _sessions;
    private readonly IChatMessageRepository _messages;
    private readonly IHermesApiClient _hermes;
    private readonly ILogger<ChatService> _logger;

    public ChatService(
        IChatSessionRepository sessions,
        IChatMessageRepository messages,
        IHermesApiClient hermes,
        ILogger<ChatService> logger)
    {
        _sessions = sessions;
        _messages = messages;
        _hermes = hermes;
        _logger = logger;
    }

    public async Task<ChatSession> CreateSessionAsync(
        string? title = null, string? model = null, string? provider = null, bool isTemporary = false)
    {
        var session = new ChatSession
        {
            Title = title ?? "New Chat",
            Model = model ?? "claude-sonnet-4",
            Provider = provider ?? "copilot",
            IsTemporary = isTemporary
        };
        return await _sessions.AddAsync(session);
    }

    public async Task<IEnumerable<ChatSession>> GetSessionsAsync(bool includeTemporary = false)
    {
        var all = await _sessions.GetAllAsync();
        return includeTemporary ? all : all.Where(s => !s.IsTemporary);
    }

    public async Task<ChatSession?> GetSessionAsync(Guid sessionId) =>
        await _sessions.GetByIdWithMessagesAsync(sessionId);

    public async Task<ChatMessage> SendMessageAsync(Guid sessionId, string content, CancellationToken ct = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId)
            ?? throw new InvalidOperationException($"Session {sessionId} not found");

        var userMsg = new ChatMessage
        {
            SessionId = sessionId,
            Role = MessageRole.User,
            Content = content
        };
        await _messages.AddAsync(userMsg);

        try
        {
            var response = await _hermes.SendChatAsync(content, session.Model, session.HermesSessionId, ct);

            var assistantMsg = new ChatMessage
            {
                SessionId = sessionId,
                Role = MessageRole.Assistant,
                Content = response.Content,
                PromptTokens = response.PromptTokens,
                CompletionTokens = response.CompletionTokens,
            };

            var models = await _hermes.GetModelsAsync(ct);
            var modelInfo = models.FirstOrDefault(m => m.Id == session.Model);
            if (modelInfo is not null)
            {
                assistantMsg.Cost =
                    (response.PromptTokens / 1000m * modelInfo.InputCostPer1K) +
                    (response.CompletionTokens / 1000m * modelInfo.OutputCostPer1K);
            }

            await _messages.AddAsync(assistantMsg);

            session.TotalPromptTokens += response.PromptTokens;
            session.TotalCompletionTokens += response.CompletionTokens;
            session.TotalCost += assistantMsg.Cost;
            session.UpdatedAt = DateTime.UtcNow;

            if (session.Title == "New Chat" && content.Length > 0)
                session.Title = content.Length > 50 ? content[..50] + "..." : content;

            await _sessions.UpdateAsync(session);
            return assistantMsg;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get response from Hermes for session {SessionId}", sessionId);
            var errorMsg = new ChatMessage
            {
                SessionId = sessionId,
                Role = MessageRole.Assistant,
                Content = $"⚠️ Error communicating with Hermes: {ex.Message}"
            };
            await _messages.AddAsync(errorMsg);
            return errorMsg;
        }
    }

    // ── Session Management ──────────────────────────────────────

    public async Task DeleteSessionAsync(Guid id) =>
        await _sessions.DeleteAsync(id);

    public async Task RenameSessionAsync(Guid sessionId, string newTitle)
    {
        var session = await _sessions.GetByIdAsync(sessionId)
            ?? throw new InvalidOperationException($"Session {sessionId} not found");
        session.Title = newTitle;
        await _sessions.UpdateAsync(session);
    }

    // ── Real-time Runs ──────────────────────────────────────────

    public async Task<string> StartRunAsync(Guid sessionId, string content, CancellationToken ct = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId)
            ?? throw new InvalidOperationException($"Session {sessionId} not found");

        // Save user message immediately
        var userMsg = new ChatMessage
        {
            SessionId = sessionId,
            Role = MessageRole.User,
            Content = content
        };
        await _messages.AddAsync(userMsg);

        // Auto-title
        if (session.Title == "New Chat" && content.Length > 0)
        {
            session.Title = content.Length > 50 ? content[..50] + "..." : content;
            await _sessions.UpdateAsync(session);
        }

        // Build conversation history from existing messages
        var history = new List<Dictionary<string, string>>();
        foreach (var msg in session.Messages.OrderBy(m => m.Timestamp))
        {
            history.Add(new Dictionary<string, string>
            {
                ["role"] = msg.Role == MessageRole.User ? "user" : "assistant",
                ["content"] = msg.Content
            });
        }

        var request = new RunStartRequest(
            Input: content,
            Model: session.Model,
            SessionId: session.HermesSessionId,
            ConversationHistory: history.Count > 0 ? history : null);

        var response = await _hermes.StartRunAsync(request, ct);

        // Store the Hermes session ID if we got one
        if (!string.IsNullOrEmpty(response.RunId))
        {
            session.HermesSessionId = response.RunId;
            await _sessions.UpdateAsync(session);
        }

        return response.RunId;
    }

    public IAsyncEnumerable<RunEvent> StreamRunEventsAsync(string runId, CancellationToken ct = default) =>
        _hermes.StreamRunEventsAsync(runId, ct);

    public async Task SubmitApprovalAsync(string runId, string choice, CancellationToken ct = default) =>
        await _hermes.SubmitApprovalAsync(runId, choice, ct: ct);

    public async Task StopRunAsync(string runId, CancellationToken ct = default) =>
        await _hermes.StopRunAsync(runId, ct);

    public async Task FinalizeRunAsync(Guid sessionId, RunEvent completedEvent, CancellationToken ct = default)
    {
        var session = await _sessions.GetByIdAsync(sessionId)
            ?? throw new InvalidOperationException($"Session {sessionId} not found");

        var usage = completedEvent.Usage;
        var promptTokens = usage?.InputTokens ?? 0;
        var completionTokens = usage?.OutputTokens ?? 0;
        var cacheReadTokens = usage?.CacheReadTokens ?? 0;
        var cacheCreationTokens = usage?.CacheCreationTokens ?? 0;

        var assistantMsg = new ChatMessage
        {
            SessionId = sessionId,
            Role = MessageRole.Assistant,
            Content = completedEvent.Output ?? "",
            PromptTokens = promptTokens,
            CompletionTokens = completionTokens,
            CacheReadTokens = cacheReadTokens,
            CacheCreationTokens = cacheCreationTokens,
        };

        // Use cost from Hermes if available, otherwise calculate
        if (usage?.Cost.HasValue == true)
        {
            assistantMsg.Cost = usage.Cost.Value;
        }
        else
        {
            var models = await _hermes.GetModelsAsync(ct);
            var modelInfo = models.FirstOrDefault(m => m.Id == session.Model);
            if (modelInfo is not null)
            {
                assistantMsg.Cost =
                    (promptTokens / 1000m * modelInfo.InputCostPer1K) +
                    (completionTokens / 1000m * modelInfo.OutputCostPer1K) +
                    (cacheReadTokens / 1000m * modelInfo.CacheReadCostPer1K);
            }
        }

        await _messages.AddAsync(assistantMsg);

        session.TotalPromptTokens += promptTokens;
        session.TotalCompletionTokens += completionTokens;
        session.TotalCacheReadTokens += cacheReadTokens;
        session.TotalCacheCreationTokens += cacheCreationTokens;
        session.TotalCost += assistantMsg.Cost;
        session.UpdatedAt = DateTime.UtcNow;
        await _sessions.UpdateAsync(session);
    }

    public async Task UpdateSessionModelAsync(Guid sessionId, string model, string provider)
    {
        var session = await _sessions.GetByIdAsync(sessionId)
            ?? throw new InvalidOperationException($"Session {sessionId} not found");
        session.Model = model;
        session.Provider = provider;
        await _sessions.UpdateAsync(session);
    }

    public async Task<IReadOnlyList<LlmModel>> GetAvailableModelsAsync(CancellationToken ct = default) =>
        await _hermes.GetModelsAsync(ct);
}
