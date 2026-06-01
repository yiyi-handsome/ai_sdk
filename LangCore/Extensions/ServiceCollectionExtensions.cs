using System.Net;
using LangCore.Abstractions;
using LangCore.Providers.Anthropic;
using LangCore.Providers.OpenAi;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Extensions.Http;
using Polly.Retry;

namespace LangCore.Extensions;

/// <summary>
/// LangCore 服务的 DI 注册扩展方法。
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// 注册 OpenAI 兼容聊天客户端。
    /// </summary>
    public static IServiceCollection AddOpenAiChatClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string configSection = "LangCore:OpenAi")
    {
        services.Configure<OpenAiOptions>(configuration.GetSection(configSection));

        services.AddHttpClient<IChatClient, OpenAiChatClient>("OpenAiChat", (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl.TrimEnd('/') + "/");
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {opts.ApiKey}");
        })
        .AddPolicyHandler(GetCombinedRetryPolicy());

        return services;
    }

    /// <summary>
    /// 注册 OpenAI 兼容嵌入向量客户端。
    /// </summary>
    public static IServiceCollection AddOpenAiEmbeddingClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string configSection = "LangCore:OpenAi")
    {
        services.Configure<OpenAiOptions>(configuration.GetSection(configSection));

        services.AddHttpClient<IEmbeddingClient, OpenAiEmbeddingClient>("OpenAiEmbedding", (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<OpenAiOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl.TrimEnd('/') + "/");
            client.DefaultRequestHeaders.Add("Authorization", $"Bearer {opts.ApiKey}");
        })
        .AddPolicyHandler(GetCombinedRetryPolicy());

        return services;
    }

    /// <summary>
    /// 注册 Anthropic Claude 聊天客户端。
    /// </summary>
    public static IServiceCollection AddAnthropicChatClient(
        this IServiceCollection services,
        IConfiguration configuration,
        string configSection = "LangCore:Anthropic")
    {
        services.Configure<AnthropicOptions>(configuration.GetSection(configSection));

        services.AddHttpClient<IChatClient, AnthropicChatClient>("AnthropicChat", (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<AnthropicOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl.TrimEnd('/') + "/");
            client.DefaultRequestHeaders.Add("x-api-key", opts.ApiKey);
            client.DefaultRequestHeaders.Add("anthropic-version", opts.Version);
        })
        .AddPolicyHandler(GetCombinedRetryPolicy());

        return services;
    }

    /// <summary>
    /// 组合重试策略：处理 5xx/408 临时错误 + 429 限流，指数退避最多 3 次。
    /// </summary>
    private static IAsyncPolicy<HttpResponseMessage> GetCombinedRetryPolicy()
    {
        return HttpPolicyExtensions
            .HandleTransientHttpError()
            .OrResult(r => r.StatusCode == HttpStatusCode.TooManyRequests)
            .WaitAndRetryAsync(
                retryCount: 3,
                sleepDurationProvider: attempt =>
                    TimeSpan.FromSeconds(Math.Pow(2, attempt)));
    }
}
