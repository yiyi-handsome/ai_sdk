using System.Net.Http.Json;
using LangCore.Abstractions;
using LangCore.Internal;
using LangCore.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LangCore.Providers.OpenAi;

/// <summary>
/// OpenAI 兼容 API 的嵌入向量生成客户端。
/// </summary>
public class OpenAiEmbeddingClient : IEmbeddingClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<OpenAiEmbeddingClient> _logger;

    public OpenAiEmbeddingClient(
        HttpClient httpClient,
        IOptions<OpenAiOptions> options,
        ILogger<OpenAiEmbeddingClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<EmbeddingResponse> GenerateEmbeddingsAsync(
        EmbeddingRequest request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Sending embedding request: model={Model}, inputs={Count}",
            request.Model, request.Inputs.Count);

        var response = await _httpClient.PostAsJsonAsync(
            "embeddings",
            request,
            JsonDefaults.Options,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogError("OpenAI Embeddings API error: status={Status}, body={Body}",
                (int)response.StatusCode, body);

            throw new AiException(
                $"OpenAI Embeddings API returned {(int)response.StatusCode}: {body}",
                response.StatusCode,
                body);
        }

        var result = await response.Content
            .ReadFromJsonAsync<EmbeddingResponse>(JsonDefaults.Options, cancellationToken);

        _logger.LogDebug("Embedding response received: model={Model}, count={Count}",
            result?.Model, result?.Embeddings.Count);

        return result ?? throw new InvalidOperationException("Failed to deserialize embedding response.");
    }
}
