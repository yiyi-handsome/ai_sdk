using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 嵌入向量生成请求。
/// </summary>
public class EmbeddingRequest
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("input")]
    public List<string> Inputs { get; set; } = new();
}
