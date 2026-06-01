using System.Runtime.CompilerServices;
using System.Text;

namespace LangCore.Internal;

/// <summary>
/// Server-Sent Events 流解析器。
/// 用于解析 OpenAI 和 Anthropic 的流式响应。
/// </summary>
internal static class SseParser
{
    /// <summary>
    /// 从流中异步解析 SSE 事件。
    /// </summary>
    public static async IAsyncEnumerable<SseEvent> ParseAsync(
        Stream stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? eventType = null;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (line.Length == 0)
            {
                // 空行表示事件结束
                eventType = null;
            }
            else if (line.StartsWith("event: "))
            {
                eventType = line[7..];
            }
            else if (line.StartsWith("data: "))
            {
                var data = line[6..];
                if (data == "[DONE]")
                    yield break;

                yield return new SseEvent(eventType, data);
            }
        }
    }
}

/// <summary>
/// SSE 事件的轻量级记录结构。
/// </summary>
internal readonly record struct SseEvent(string? EventType, string Data);
