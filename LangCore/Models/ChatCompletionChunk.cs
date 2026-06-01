using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 流式对话补全的一个数据块。
/// </summary>
public class ChatCompletionChunk
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("choices")]
    public List<ChatChoice> Choices { get; set; } = new();

    [JsonPropertyName("usage")]
    public UsageInfo? Usage { get; set; }

    /// <summary>本次增量中的文本内容。</summary>
    [JsonIgnore]
    public string? Content => Choices.FirstOrDefault()?.Delta?.Content;

    /// <summary>结束原因（仅在最后一个块中有效）。</summary>
    [JsonIgnore]
    public string? FinishReason => Choices.FirstOrDefault()?.FinishReason;

    /// <summary>工具调用增量。</summary>
    [JsonIgnore]
    public List<ToolCall>? ToolCalls => Choices.FirstOrDefault()?.Delta?.ToolCalls;
}
