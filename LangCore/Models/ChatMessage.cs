using System.Text.Json.Serialization;

namespace LangCore.Models;

/// <summary>
/// 单条对话消息。
/// </summary>
public class ChatMessage
{
    private string? _roleString;

    /// <summary>
    /// 角色字符串（用于 JSON 序列化/反序列化）。
    /// 写入时同步更新 <see cref="Role"/> 枚举。
    /// </summary>
    [JsonPropertyName("role")]
    public string RoleString
    {
        get => _roleString ?? Role switch
        {
            ChatRole.System => "system",
            ChatRole.User => "user",
            ChatRole.Assistant => "assistant",
            ChatRole.Tool => "tool",
            _ => "user"
        };
        set
        {
            _roleString = value;
            Role = value switch
            {
                "system" => ChatRole.System,
                "user" => ChatRole.User,
                "assistant" => ChatRole.Assistant,
                "tool" => ChatRole.Tool,
                _ => ChatRole.User
            };
        }
    }

    /// <summary>
    /// 消息角色（不会被直接序列化，由 <see cref="RoleString"/> 代理）。
    /// </summary>
    [JsonIgnore]
    public ChatRole Role { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("tool_calls")]
    public List<ToolCall>? ToolCalls { get; set; }

    [JsonPropertyName("tool_call_id")]
    public string? ToolCallId { get; set; }

    /// <summary>创建系统消息。</summary>
    public static ChatMessage System(string content) => new()
    {
        Role = ChatRole.System,
        Content = content
    };

    /// <summary>创建用户消息。</summary>
    public static ChatMessage User(string content) => new()
    {
        Role = ChatRole.User,
        Content = content
    };

    /// <summary>创建助手消息。</summary>
    public static ChatMessage Assistant(string content) => new()
    {
        Role = ChatRole.Assistant,
        Content = content
    };

    /// <summary>创建工具调用结果消息。</summary>
    public static ChatMessage ToolResult(string toolCallId, string content) => new()
    {
        Role = ChatRole.Tool,
        Content = content,
        ToolCallId = toolCallId
    };

    /// <summary>创建含工具调用的助手消息。</summary>
    public static ChatMessage AssistantWithTools(List<ToolCall> toolCalls) => new()
    {
        Role = ChatRole.Assistant,
        Content = null,
        ToolCalls = toolCalls
    };
}
