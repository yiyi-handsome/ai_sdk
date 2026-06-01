using LangCore.Abstractions;
using LangCore.Models;

namespace LangCore.Tools;

/// <summary>
/// IChatClient 的工具调用扩展方法——封装完整的工具调用循环。
/// </summary>
public static class ChatClientToolExtensions
{
    /// <summary>
    /// 发送对话请求，自动处理工具调用循环，直到模型返回最终文本回答。
    ///
    /// 流程：
    /// 1. 发送请求（带工具定义）
    /// 2. 如果模型返回 tool_calls → 执行工具 → 把结果加回对话 → 继续
    /// 3. 如果模型返回文本 → 返回最终响应
    /// </summary>
    /// <param name="client">聊天客户端</param>
    /// <param name="request">请求（会自动附加工具定义）</param>
    /// <param name="dispatcher">工具调度器</param>
    /// <param name="maxRounds">最大工具调用轮次，防止死循环</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>最终的文本响应</returns>
    public static async Task<ChatCompletionResponse> CompleteWithToolsAsync(
        this IChatClient client,
        ChatCompletionRequest request,
        ToolDispatcher dispatcher,
        int maxRounds = 5,
        CancellationToken cancellationToken = default)
    {
        // 自动附加工具定义
        if (request.Tools == null || request.Tools.Count == 0)
        {
            request.Tools = dispatcher.GetDefinitions();
        }

        var messages = request.Messages;

        for (int round = 0; round < maxRounds; round++)
        {
            var response = await client.CompleteAsync(request, cancellationToken);

            // 检查是否有工具调用
            if (response.Message.ToolCalls?.Count > 0)
            {
                // 把助手消息加入对话
                messages.Add(response.Message);

                // 执行所有工具调用
                var results = await dispatcher.ExecuteAllAsync(response.Message.ToolCalls);

                // 把工具结果加入对话
                foreach (var r in results)
                {
                    messages.Add(ChatMessage.ToolResult(r.ToolCallId, r.Content));
                }

                // 继续下一轮
                continue;
            }

            // 没有工具调用 → 这是最终文本回答
            return response;
        }

        // 超过最大轮次
        throw new InvalidOperationException(
            $"工具调用超过最大轮次限制 ({maxRounds})，可能存在循环调用。");
    }
}
