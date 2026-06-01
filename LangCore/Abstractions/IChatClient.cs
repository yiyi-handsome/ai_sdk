using LangCore.Models;

namespace LangCore.Abstractions;

/// <summary>
/// AI 对话补全客户端的标准接口。
/// 所有模型提供商必须实现此接口。
/// </summary>
public interface IChatClient
{
    /// <summary>
    /// 发送对话请求并获取完整响应。
    /// </summary>
    /// <param name="request">对话补全请求</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>完整的对话补全响应</returns>
    Task<ChatCompletionResponse> CompleteAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// 发送对话请求并以流式方式接收响应。
    /// </summary>
    /// <param name="request">对话补全请求</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>异步枚举的响应块</returns>
    IAsyncEnumerable<ChatCompletionChunk> CompleteStreamingAsync(
        ChatCompletionRequest request,
        CancellationToken cancellationToken = default);
}
