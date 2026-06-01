using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// Token 使用量统计。
/// </summary>
public class UsageInfo
{
    [JsonPropertyName("prompt_tokens")]
    public int PromptTokens { get; set; }

    [JsonPropertyName("completion_tokens")]
    public int CompletionTokens { get; set; }

    [JsonPropertyName("total_tokens")]
    public int TotalTokens { get; set; }
}
