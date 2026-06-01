using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 单个嵌入向量。
/// </summary>
public class Embedding
{
    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("embedding")]
    public float[] Vector { get; set; } = Array.Empty<float>();
}
