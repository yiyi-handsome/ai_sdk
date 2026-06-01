using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 嵌入向量生成响应。
/// </summary>
public class EmbeddingResponse
{
    [JsonPropertyName("data")]
    public List<Embedding> Embeddings { get; set; } = new();

    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("usage")]
    public UsageInfo? Usage { get; set; }
}
