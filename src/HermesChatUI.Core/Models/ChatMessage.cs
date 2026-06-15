namespace HermesChatUI.Core.Models;

public enum MessageRole { User, Assistant, System }

public class ChatMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SessionId { get; set; }
    public MessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    // ── Token Counts ────────────────────────────────────────────
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public int CacheReadTokens { get; set; }
    public int CacheCreationTokens { get; set; }
    public decimal Cost { get; set; }

    public ChatSession Session { get; set; } = null!;
}
