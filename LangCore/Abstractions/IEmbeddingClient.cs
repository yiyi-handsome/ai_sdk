using LangCore.Models;

namespace LangCore.Abstractions;

/// <summary>
/// 文本嵌入向量生成接口。
/// 部分提供商不支持嵌入（如 Anthropic），只实现聊天的提供商可不实现此接口。
/// </summary>
public interface IEmbeddingClient
{
    /// <summary>
    /// 为输入文本生成嵌入向量。
    /// </summary>
    /// <param name="request">嵌入请求</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>嵌入向量响应</returns>
    Task<EmbeddingResponse> GenerateEmbeddingsAsync(
        EmbeddingRequest request,
        CancellationToken cancellationToken = default);
}
