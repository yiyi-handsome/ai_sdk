namespace LangCore;

/// <summary>
/// AI 服务调用异常。
/// </summary>
public class AiException : Exception
{
    /// <summary>HTTP 状态码。</summary>
    public System.Net.HttpStatusCode? StatusCode { get; }

    /// <summary>原始响应体。</summary>
    public string? ResponseBody { get; }

    public AiException(string message) : base(message) { }

    public AiException(
        string message,
        System.Net.HttpStatusCode statusCode,
        string? responseBody = null)
        : base(message)
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public AiException(string message, Exception innerException)
        : base(message, innerException) { }
}
