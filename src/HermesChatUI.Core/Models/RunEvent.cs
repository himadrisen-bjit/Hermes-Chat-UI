namespace HermesChatUI.Core.Models;

/// <summary>
/// Represents a structured lifecycle event from a Hermes run.
/// Maps to the SSE events emitted by GET /v1/runs/{run_id}/events.
/// </summary>
public class RunEvent
{
    public string Event { get; set; } = string.Empty;
    public string RunId { get; set; } = string.Empty;
    public double Timestamp { get; set; }

    // message.delta
    public string? Delta { get; set; }

    // tool.started / tool.completed
    public string? Tool { get; set; }
    public string? Preview { get; set; }
    public double? Duration { get; set; }
    public bool? Error { get; set; }

    // reasoning.available
    public string? Text { get; set; }

    // approval.request
    public string? ToolName { get; set; }
    public string? ToolArgs { get; set; }
    public string? ApprovalDescription { get; set; }
    public List<string>? Choices { get; set; }

    // approval.responded
    public string? Choice { get; set; }
    public int? Resolved { get; set; }

    // run.completed
    public string? Output { get; set; }
    public RunUsage? Usage { get; set; }

    // run.failed / run.cancelled
    public string? ErrorMessage { get; set; }

    // Computed
    public bool IsTerminal => Event is "run.completed" or "run.failed" or "run.cancelled";
    public bool IsTextDelta => Event == "message.delta";
    public bool IsToolEvent => Event is "tool.started" or "tool.completed";
    public bool IsApprovalRequest => Event == "approval.request";
    public bool IsApprovalResponded => Event == "approval.responded";
    public bool IsReasoning => Event == "reasoning.available";
}

public class RunUsage
{
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int TotalTokens { get; set; }

    // Cache token tracking
    public int CacheReadTokens { get; set; }
    public int CacheCreationTokens { get; set; }

    // Cost from Hermes (if available)
    public decimal? Cost { get; set; }
}
