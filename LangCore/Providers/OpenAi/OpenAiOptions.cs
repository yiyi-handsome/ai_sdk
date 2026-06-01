namespace LangCore.Providers.OpenAi;

/// <summary>
/// OpenAI 兼容 API 的配置选项。
/// 可用于 OpenAI 官方 API、Azure OpenAI 或任何兼容服务（如 Ollama、LocalAI、DeepSeek 等）。
/// </summary>
public class OpenAiOptions
{
    /// <summary>API 密钥。</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>API 基础地址，默认为 OpenAI 官方端点。</summary>
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    /// <summary>默认模型名称。</summary>
    public string DefaultModel { get; set; } = "gpt-4o";
}
