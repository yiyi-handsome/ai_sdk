using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using LangCore.Abstractions;
using LangCore.Internal;
using LangCore.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangCore.Providers.Anthropic;

/// <summary>
/// Anthropic Claude API 的对话补全客户端。
/// 负责在 Anthropic 的 content block 格式与内部 OpenAI 格式之间进行转换。
/// </summary>
public class AnthropicChatClient : IChatClient
{
    private readonly HttpClient _httpClient;
    private readonly AnthropicOptions _options;
    private readonly ILogger<AnthropicChatClient> _logger;

    public AnthropicChatClient(
        HttpClient httpClient,
        IOptions<AnthropicOptions> options,
        ILogger<AnthropicChatClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ChatCompletionResponse> CompleteAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken = default)
    {
        var model = string.IsNullOrEmpty(request.Model) ? _options.DefaultModel : request.Model;
        var payload = BuildRequestPayload(request, model, stream: false);

        _logger.LogDebug("Sending chat request to Anthropic: model={Model}, messages={Count}",
            model, request.Messages.Count);

        var json = JsonSerializer.Serialize(payload, JsonDefaults.Options);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync("messages", content, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        var wireResponse = await response.Content
            .ReadFromJsonAsync<AnthropicWireResponse>(JsonDefaults.Options, cancellationToken);

        if (wireResponse == null)
            throw new InvalidOperationException("Failed to deserialize Anthropic response.");

        return ConvertToChatCompletionResponse(wireResponse, model);
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ChatCompletionChunk> CompleteStreamingAsync(
        ChatCompletionRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var model = string.IsNullOrEmpty(request.Model) ? _options.DefaultModel : request.Model;
        var payload = BuildRequestPayload(request, model, stream: true);

        var json = JsonSerializer.Serialize(payload, JsonDefaults.Options);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "messages")
        {
            Content = content
        };

        var response = await _httpClient.SendAsync(
            httpRequest,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        // Skip non-data events for Anthropic streaming
        string? currentToolId = null;
        string? currentToolName = null;
        var toolArgsBuilder = new StringBuilder();
        bool isCollectingTool = false;

        await foreach (var sseEvent in SseParser.ParseAsync(stream, cancellationToken))
        {
            var wireEvent = JsonSerializer.Deserialize<AnthropicWireEvent>(
                sseEvent.Data,
                JsonDefaults.Options);

            if (wireEvent?.Type == "message_start")
            {
                yield return new ChatCompletionChunk
                {
                    Id = wireEvent.Message?.Id ?? string.Empty,
                    Model = wireEvent.Message?.Model ?? model,
                    Usage = new UsageInfo
                    {
                        PromptTokens = wireEvent.Message?.Usage?.InputTokens ?? 0,
                        TotalTokens = wireEvent.Message?.Usage?.InputTokens ?? 0,
                    }
                };
            }
            else if (wireEvent?.Type == "content_block_delta")
            {
                var delta = wireEvent.Delta;
                if (delta?.Type == "text_delta")
                {
                    yield return new ChatCompletionChunk
                    {
                        Id = string.Empty,
                        Model = model,
                        Choices = new List<ChatChoice>
                        {
                            new()
                            {
                                Delta = new ChatDelta { Content = delta.Text }
                            }
                        }
                    };
                }
                else if (delta?.Type == "input_json_delta")
                {
                    isCollectingTool = true;
                    currentToolId = currentToolId ?? wireEvent.Index.ToString();
                    toolArgsBuilder.Append(delta.PartialJson ?? string.Empty);
                }
            }
            else if (wireEvent?.Type == "content_block_start")
            {
                var block = wireEvent.ContentBlock;
                if (block?.Type == "tool_use")
                {
                    currentToolId = block.Id;
                    currentToolName = block.Name;
                }
            }
            else if (wireEvent?.Type == "content_block_stop")
            {
                if (isCollectingTool && currentToolId != null)
                {
                    yield return new ChatCompletionChunk
                    {
                        Id = string.Empty,
                        Model = model,
                        Choices = new List<ChatChoice>
                        {
                            new()
                            {
                                Delta = new ChatDelta
                                {
                                    ToolCalls = new List<ToolCall>
                                    {
                                        new()
                                        {
                                            Id = currentToolId,
                                            Type = "function",
                                            Function = new ToolCallFunction
                                            {
                                                Name = currentToolName ?? string.Empty,
                                                Arguments = toolArgsBuilder.ToString()
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    };

                    // Reset tool collection state
                    currentToolId = null;
                    currentToolName = null;
                    toolArgsBuilder.Clear();
                    isCollectingTool = false;
                }
            }
            else if (wireEvent?.Type == "message_delta")
            {
                yield return new ChatCompletionChunk
                {
                    Id = string.Empty,
                    Model = model,
                    Choices = new List<ChatChoice>
                    {
                        new()
                        {
                            FinishReason = MapStopReason(wireEvent.Delta?.StopReason),
                        }
                    },
                    Usage = wireEvent.Usage != null ? new UsageInfo
                    {
                        CompletionTokens = wireEvent.Usage.OutputTokens,
                        TotalTokens = wireEvent.Usage.OutputTokens,
                    } : null
                };
            }
        }
    }

    /// <summary>
    /// 构建 Anthropic 请求载荷。
    /// 将内部的 OpenAI 格式转换为 Anthropic 格式。
    /// </summary>
    private static object BuildRequestPayload(
        ChatCompletionRequest request,
        string model,
        bool stream)
    {
        // 提取 system 消息并转换为 Anthropic 的顶层 system 参数
        string? systemPrompt = null;
        var messages = new List<object>();

        foreach (var msg in request.Messages)
        {
            if (msg.Role == ChatRole.System)
            {
                systemPrompt = msg.Content;
            }
            else if (msg.Role == ChatRole.Assistant && msg.ToolCalls?.Count > 0)
            {
                // 助手消息含工具调用 -> Anthropic 的 tool_use content blocks
                var content = new List<object>();
                if (msg.Content != null)
                {
                    content.Add(new { type = "text", text = msg.Content });
                }
                foreach (var tc in msg.ToolCalls)
                {
                    content.Add(new
                    {
                        type = "tool_use",
                        id = tc.Id,
                        name = tc.Function.Name,
                        input = JsonSerializer.Deserialize<JsonElement>(tc.Function.Arguments)
                    });
                }

                messages.Add(new { role = "assistant", content });
            }
            else if (msg.Role == ChatRole.Tool)
            {
                // Tool 结果 -> Anthropic 的 tool_result content block
                messages.Add(new
                {
                    role = "user",
                    content = new[]
                    {
                        new
                        {
                            type = "tool_result",
                            tool_use_id = msg.ToolCallId ?? string.Empty,
                            content = msg.Content ?? string.Empty
                        }
                    }
                });
            }
            else
            {
                // User / simple Assistant 消息
                messages.Add(new
                {
                    role = msg.Role == ChatRole.Assistant ? "assistant" : "user",
                    content = msg.Content ?? string.Empty
                });
            }
        }

        // 转换工具定义
        object? toolsParam = null;
        if (request.Tools?.Count > 0)
        {
            toolsParam = request.Tools.Select(t => new
            {
                name = t.Function.Name,
                description = t.Function.Description,
                input_schema = t.Function.Parameters
            }).ToList();
        }

        var payload = new Dictionary<string, object?>
        {
            ["model"] = model,
            ["max_tokens"] = request.MaxTokens ?? 4096,
            ["messages"] = messages,
            ["stream"] = stream,
        };

        if (systemPrompt != null)
            payload["system"] = systemPrompt;

        if (toolsParam != null)
            payload["tools"] = toolsParam;

        if (request.Temperature.HasValue)
            payload["temperature"] = request.Temperature;

        if (request.TopP.HasValue)
            payload["top_p"] = request.TopP;

        if (request.Stop?.Count > 0)
            payload["stop_sequences"] = request.Stop;

        // 返回匿名对象以便 JsonSerializer 序列化
        return payload;
    }

    /// <summary>
    /// 将 Anthropic 响应转换为内部格式。
    /// </summary>
    private static ChatCompletionResponse ConvertToChatCompletionResponse(
        AnthropicWireResponse wireResponse,
        string model)
    {
        string? textContent = null;
        var toolCalls = new List<ToolCall>();

        foreach (var block in wireResponse.Content)
        {
            if (block.Type == "text" && block.Text != null)
            {
                textContent = block.Text;
            }
            else if (block.Type == "tool_use")
            {
                toolCalls.Add(new ToolCall
                {
                    Id = block.Id ?? string.Empty,
                    Type = "function",
                    Function = new ToolCallFunction
                    {
                        Name = block.Name ?? string.Empty,
                        Arguments = JsonSerializer.Serialize(block.Input, JsonDefaults.Options)
                    }
                });
            }
        }

        var message = toolCalls.Count > 0
            ? ChatMessage.AssistantWithTools(toolCalls)
            : ChatMessage.Assistant(textContent ?? string.Empty);

        return new ChatCompletionResponse
        {
            Id = wireResponse.Id ?? string.Empty,
            Model = wireResponse.Model ?? model,
            Choices = new List<ChatChoice>
            {
                new()
                {
                    Index = 0,
                    Message = message,
                    FinishReason = MapStopReason(wireResponse.StopReason)
                }
            },
            Usage = new UsageInfo
            {
                PromptTokens = wireResponse.Usage?.InputTokens ?? 0,
                CompletionTokens = wireResponse.Usage?.OutputTokens ?? 0,
                TotalTokens = (wireResponse.Usage?.InputTokens ?? 0) +
                              (wireResponse.Usage?.OutputTokens ?? 0)
            }
        };
    }

    private static string? MapStopReason(string? anthropicReason) => anthropicReason switch
    {
        "end_turn" => FinishReasons.Stop,
        "max_tokens" => FinishReasons.Length,
        "tool_use" => FinishReasons.ToolCalls,
        "stop_sequence" => FinishReasons.Stop,
        _ => anthropicReason
    };

    /// <summary>
    /// 检查 HTTP 响应是否成功。
    /// </summary>
    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("Anthropic API error: status={Status}, body={Body}",
                (int)response.StatusCode, body);

            throw new AiException(
                $"Anthropic API returned {(int)response.StatusCode}: {body}",
                response.StatusCode,
                body);
        }
    }
}

// ============================================================
// Anthropic 专用 JSON 模型（仅用于反序列化 API 返回）
// ============================================================

internal class AnthropicWireResponse
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("stop_reason")]
    public string? StopReason { get; set; }

    [JsonPropertyName("content")]
    public List<AnthropicContentBlock> Content { get; set; } = new();

    [JsonPropertyName("usage")]
    public AnthropicWireUsage? Usage { get; set; }
}

internal class AnthropicContentBlock
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("input")]
    public JsonElement? Input { get; set; }
}

internal class AnthropicWireUsage
{
    [JsonPropertyName("input_tokens")]
    public int InputTokens { get; set; }

    [JsonPropertyName("output_tokens")]
    public int OutputTokens { get; set; }
}

internal class AnthropicWireEvent
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("index")]
    public int Index { get; set; }

    [JsonPropertyName("message")]
    public AnthropicWireMessage? Message { get; set; }

    [JsonPropertyName("content_block")]
    public AnthropicContentBlock? ContentBlock { get; set; }

    [JsonPropertyName("delta")]
    public AnthropicWireDelta? Delta { get; set; }

    [JsonPropertyName("usage")]
    public AnthropicWireUsage? Usage { get; set; }
}

internal class AnthropicWireMessage
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("usage")]
    public AnthropicWireUsage? Usage { get; set; }
}

internal class AnthropicWireDelta
{
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("partial_json")]
    public string? PartialJson { get; set; }

    [JsonPropertyName("stop_reason")]
    public string? StopReason { get; set; }
}
