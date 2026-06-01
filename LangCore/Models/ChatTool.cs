using System.Text.Json;
using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 工具/函数定义，供模型调用。
/// </summary>
public class ChatTool
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "function";

    [JsonPropertyName("function")]
    public ChatToolFunction Function { get; set; } = new();
}

/// <summary>
/// 工具函数的名称、描述和 JSON Schema 参数。
/// </summary>
public class ChatToolFunction
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    /// <summary>
    /// JSON Schema 参数定义，使用 JsonElement 以获得最大灵活性。
    /// </summary>
    [JsonPropertyName("parameters")]
    public JsonElement? Parameters { get; set; }
}
