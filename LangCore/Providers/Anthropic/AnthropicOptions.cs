namespace LangCore.Providers.Anthropic;

/// <summary>
/// Anthropic Claude API 的配置选项。
/// </summary>
public class AnthropicOptions
{
    /// <summary>Anthropic API 密钥。</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>API 基础地址。</summary>
    public string BaseUrl { get; set; } = "https://api.anthropic.com/v1";

    /// <summary>Anthropic API 版本。</summary>
    public string Version { get; set; } = "2023-06-01";

    /// <summary>默认模型。</summary>
    public string DefaultModel { get; set; } = "claude-sonnet-4-20250514";
}
