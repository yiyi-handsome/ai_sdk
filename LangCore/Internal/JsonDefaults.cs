using System.Text.Json;
using System.Text.Json.Serialization;

namespace LangCore.Internal;

/// <summary>
/// 内部共享的 JSON 序列化配置。
/// 使用 SnakeCase 命名策略以兼容 OpenAI 和 Anthropic 的 API 格式。
/// </summary>
internal static class JsonDefaults
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };
}
