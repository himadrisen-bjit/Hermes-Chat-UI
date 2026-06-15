namespace HermesChatUI.Core.Models;

public class LlmModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public decimal InputCostPer1K { get; set; }
    public decimal OutputCostPer1K { get; set; }
    public decimal CacheReadCostPer1K { get; set; }
    public int ContextWindow { get; set; }
    public string? Description { get; set; }
}
