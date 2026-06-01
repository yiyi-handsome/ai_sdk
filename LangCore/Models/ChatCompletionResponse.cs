using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 对话补全响应（非流式）。
/// </summary>
public class ChatCompletionResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("choices")]
    public List<ChatChoice> Choices { get; set; } = new();

    [JsonPropertyName("usage")]
    public UsageInfo? Usage { get; set; }

    /// <summary>便捷获取首个选择的消息。</summary>
    [JsonIgnore]
    public ChatMessage Message => Choices.FirstOrDefault()?.Message ?? new();

    /// <summary>便捷获取结束原因。</summary>
    [JsonIgnore]
    public string? FinishReason => Choices.FirstOrDefault()?.FinishReason;
}

/// <summary>
/// 响应中的一个选择项。
/// </summary>
public class ChatChoice
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("message")]
    public ChatMessage Message { get; set; } = new();

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; set; }

    [JsonPropertyName("delta")]
    public ChatDelta? Delta { get; set; }
}

/// <summary>
/// 流式响应中的增量内容。
/// </summary>
public class ChatDelta
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("tool_calls")]
    public List<ToolCall>? ToolCalls { get; set; }
}
