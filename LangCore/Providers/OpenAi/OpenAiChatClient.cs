using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using LangCore.Abstractions;
using LangCore.Internal;
using LangCore.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangCore.Providers.OpenAi;

/// <summary>
/// OpenAI 兼容 API 的对话补全客户端实现。
/// </summary>
public class OpenAiChatClient : IChatClient
{
    private readonly HttpClient _httpClient;
    private readonly OpenAiOptions _options;
    private readonly ILogger<OpenAiChatClient> _logger;

    public OpenAiChatClient(
        HttpClient httpClient,
        IOptions<OpenAiOptions> options,
        ILogger<OpenAiChatClient> logger)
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
        var payload = new
        {
            model,
            messages = request.Messages,
            tools = request.Tools,
            temperature = request.Temperature,
            top_p = request.TopP,
            max_tokens = request.MaxTokens,
            stop = request.Stop,
        };

        _logger.LogDebug("Sending chat completion request to OpenAI: model={Model}, messages={Count}",
            model, request.Messages.Count);

        var response = await _httpClient.PostAsJsonAsync(
            "chat/completions",
            payload,
            JsonDefaults.Options,
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var result = await response.Content
            .ReadFromJsonAsync<ChatCompletionResponse>(JsonDefaults.Options, cancellationToken);

        _logger.LogDebug("Chat completion response received: id={Id}, tokens={Tokens}",
            result?.Id, result?.Usage?.TotalTokens);

        return result ?? throw new InvalidOperationException("Failed to deserialize chat completion response.");
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ChatCompletionChunk> CompleteStreamingAsync(
        ChatCompletionRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var model = string.IsNullOrEmpty(request.Model) ? _options.DefaultModel : request.Model;
        var payload = new
        {
            model,
            messages = request.Messages,
            tools = request.Tools,
            temperature = request.Temperature,
            top_p = request.TopP,
            max_tokens = request.MaxTokens,
            stop = request.Stop,
            stream = true
        };

        _logger.LogDebug("Starting streaming chat completion: model={Model}", model);

        var json = JsonSerializer.Serialize(payload, JsonDefaults.Options);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = content
        };

        var response = await _httpClient.SendAsync(
            httpRequest,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        await foreach (var sseEvent in SseParser.ParseAsync(stream, cancellationToken))
        {
            var chunk = JsonSerializer.Deserialize<ChatCompletionChunk>(
                sseEvent.Data,
                JsonDefaults.Options);

            if (chunk != null)
                yield return chunk;
        }
    }

    /// <summary>
    /// 检查 HTTP 响应是否成功，失败时抛出异常。
    /// </summary>
    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("OpenAI API error: status={Status}, body={Body}",
                (int)response.StatusCode, body);

            throw new AiException(
                $"OpenAI API returned {(int)response.StatusCode}: {body}",
                response.StatusCode,
                body);
        }
    }
}
