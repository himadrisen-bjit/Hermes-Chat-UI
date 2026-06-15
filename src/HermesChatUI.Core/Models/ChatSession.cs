namespace HermesChatUI.Core.Models;

public class ChatSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "New Chat";
    public string Model { get; set; } = "claude-sonnet-4";
    public string Provider { get; set; } = "copilot";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsTemporary { get; set; }

    // ── Token Totals ────────────────────────────────────────────
    public long TotalPromptTokens { get; set; }
    public long TotalCompletionTokens { get; set; }
    public long TotalCacheReadTokens { get; set; }
    public long TotalCacheCreationTokens { get; set; }
    public decimal TotalCost { get; set; }

    public string? HermesSessionId { get; set; }
    public List<ChatMessage> Messages { get; set; } = new();
}
