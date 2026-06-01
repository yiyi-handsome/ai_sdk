using System.Text.Json;
using LangCore.Models;

namespace LangCore.Tools;

/// <summary>
/// 工具执行委托：接收 JSON 格式的参数字符串，返回执行结果字符串。
/// </summary>
public delegate Task<string> ToolHandler(string argumentsJson);

/// <summary>
/// 工具调度器——管理工具注册、生成模型定义、执行真实的工具调用。
/// </summary>
public class ToolDispatcher
{
    private readonly Dictionary<string, ToolEntry> _tools = new();

    /// <summary>已注册的工具数量。</summary>
    public int Count => _tools.Count;

    /// <summary>
    /// 注册一个工具。
    /// </summary>
    /// <param name="name">工具名称（模型看到的函数名）</param>
    /// <param name="description">工具描述（告诉模型何时调用）</param>
    /// <param name="parametersSchema">JSON Schema 参数定义</param>
    /// <param name="handler">真正执行工具逻辑的委托</param>
    public void Register(
        string name,
        string description,
        JsonElement parametersSchema,
        ToolHandler handler)
    {
        _tools[name] = new ToolEntry(name, description, parametersSchema, handler);
    }

    /// <summary>
    /// 便捷注册：直接传 JSON Schema 字符串。
    /// </summary>
    public void Register(
        string name,
        string description,
        string parametersSchemaJson,
        ToolHandler handler)
    {
        var schema = JsonSerializer.Deserialize<JsonElement>(parametersSchemaJson);
        Register(name, description, schema, handler);
    }

    /// <summary>
    /// 获取所有已注册工具的 ChatTool 定义，用于发送给模型。
    /// </summary>
    public List<ChatTool> GetDefinitions()
    {
        return _tools.Values.Select(t => new ChatTool
        {
            Function = new ChatToolFunction
            {
                Name = t.Name,
                Description = t.Description,
                Parameters = t.ParametersSchema
            }
        }).ToList();
    }

    /// <summary>
    /// 执行指定的工具调用。
    /// </summary>
    /// <param name="toolName">工具名称</param>
    /// <param name="argumentsJson">JSON 格式的参数</param>
    /// <returns>工具执行返回的结果字符串</returns>
    public async Task<string> ExecuteAsync(string toolName, string argumentsJson)
    {
        if (!_tools.TryGetValue(toolName, out var entry))
            return $"错误: 未找到工具 '{toolName}'";

        try
        {
            return await entry.Handler(argumentsJson);
        }
        catch (Exception ex)
        {
            return $"工具执行错误: {ex.Message}";
        }
    }

    /// <summary>
    /// 执行一批工具调用，返回每个调用的结果。
    /// </summary>
    public async Task<List<ToolResult>> ExecuteAllAsync(List<ToolCall> toolCalls)
    {
        var results = new List<ToolResult>();
        foreach (var call in toolCalls)
        {
            var result = await ExecuteAsync(call.Function.Name, call.Function.Arguments);
            results.Add(new ToolResult(call.Id, call.Function.Name, result));
        }
        return results;
    }

    private record ToolEntry(
        string Name,
        string Description,
        JsonElement ParametersSchema,
        ToolHandler Handler);
}

/// <summary>
/// 工具执行结果。
/// </summary>
public record ToolResult(string ToolCallId, string ToolName, string Content);
