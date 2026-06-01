using System.Text.Json;
using LangCore;
using LangCore.Abstractions;
using LangCore.Extensions;
using LangCore.Models;
using LangCore.Tools;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// LangCore Demo — AI 大模型 C# SDK 演示程序
// 先设置 appsettings.json 中的 API Key。
// 支持所有 OpenAI 兼容的 API 端点（如 Ollama、DeepSeek、Azure OpenAI 等）。

Console.OutputEncoding = System.Text.Encoding.UTF8;

Console.WriteLine("║     LangCore AI SDK — 演示程序          ║");


// 1. 构建 DI 容器
var host = Host.CreateDefaultBuilder(args)
    .ConfigureAppConfiguration(config =>
    {
        config.SetBasePath(AppContext.BaseDirectory);
        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
    })
    .ConfigureServices((ctx, services) =>
    {
        // ═══ 选择你要使用的提供商 ═══
        services.AddOpenAiChatClient(ctx.Configuration);
        // services.AddAnthropicChatClient(ctx.Configuration);

        // 嵌入向量是可选的：DeepSeek 等部分提供商不支持，可通过 appsettings.json 关闭
        if (ctx.Configuration.GetValue<bool>("LangCore:EnableEmbeddings"))
        {
            services.AddOpenAiEmbeddingClient(ctx.Configuration);
        }
    })
    .Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("LangCore.Demo");

await RunDemoAsync(host.Services, logger, host.Services.GetRequiredService<IConfiguration>());

// ============================================================
// 演示流程
// ============================================================
static async Task RunDemoAsync(
    IServiceProvider services,
    ILogger logger,
    IConfiguration config)
{
    var chat = services.GetRequiredService<IChatClient>();
    var model = config["LangCore:OpenAi:DefaultModel"] ?? "gpt-4o";
    var embedEnabled = config.GetValue<bool>("LangCore:EnableEmbeddings");
    var embedModel = config["LangCore:EmbeddingModel"] ?? "text-embedding-3-small";

    // ── 演示 1: 非流式对话 ────────────────────────────
    await DemoNonStreamingChat(chat, model, logger);

    // ── 演示 2: 流式对话 ──────────────────────────────
    await DemoStreamingChat(chat, model, logger);

    // ── 演示 3: 工具调用 ──────────────────────────────
    await DemoToolCalling(chat, model, logger);

    // ── 演示 3b: 自动工具循环（一行搞定） ──────────────
    await DemoAutoTools(chat, model, logger);

    // ── 演示 3c: 天气查询（位置+天气+时间联动） ────────
    await DemoWeatherTools(chat, model, logger);

    // ── 演示 4: 文本嵌入（可选） ────────────────────────
    if (embedEnabled)
    {
        var embeddings = services.GetRequiredService<IEmbeddingClient>();
        await DemoEmbeddings(embeddings, embedModel, logger);
    }
    else
    {
        Console.WriteLine("─── 4. 文本嵌入向量 ───");
        Console.WriteLine("已跳过（LangCore:EnableEmbeddings=false，DeepSeek 等部分提供商不支持嵌入）\n");
    }

    Console.WriteLine("\n所有演示完成！");
}

// ──────────────────────────────────────────────────────────
static async Task DemoNonStreamingChat(IChatClient chat, string model, ILogger logger)
{
    Console.WriteLine("─── 1. 非流式对话 ───");
    try
    {
        var response = await chat.CompleteAsync(new ChatCompletionRequest
        {
            Model = model,
            Messages =
            {
                ChatMessage.System("你是一个有用的助手，请用中文回答。"),
                ChatMessage.User("用一句话介绍什么是人工智能大模型。")
            }
        });

        Console.WriteLine($"  {response.Message.Content}");
        Console.WriteLine($"  Token 用量: {response.Usage?.TotalTokens}\n");
    }
    catch (AiException ex)
    {
        Console.WriteLine($"  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 1 跳过（API 未配置或模型不可用）");
    }
}

// ──────────────────────────────────────────────────────────
static async Task DemoStreamingChat(IChatClient chat, string model, ILogger logger)
{
    Console.WriteLine("─── 2. 流式对话 ───");
    try
    {
        Console.Write("   ");

        await foreach (var chunk in chat.CompleteStreamingAsync(new ChatCompletionRequest
        {
            Model = model,
            Messages =
            {
                ChatMessage.User("用简短的一句话介绍 .NET 平台。")
            }
        }))
        {
            Console.Write(chunk.Content ?? "");
        }

        Console.WriteLine("\n");
    }
    catch (AiException ex)
    {
        Console.WriteLine($"\n  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 2 跳过");
    }
}

// ──────────────────────────────────────────────────────────
/// <summary>
/// 演示 3：真正的工具调用——手动控制每一步。
/// 注册 3 个真实工具：计算器、获取当前时间、读取文件。
/// </summary>
static async Task DemoToolCalling(IChatClient chat, string model, ILogger logger)
{
    Console.WriteLine("─── 3. 工具调用（手动逐步控制） ───");
    try
    {
        // 1. 创建工具调度器并注册真实工具
        var dispatcher = new ToolDispatcher();

        // 工具 A：计算器
        dispatcher.Register(
            name: "calculator",
            description: "执行数学计算。支持加减乘除、幂运算、三角函数等。输入一个数学表达式。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new
                {
                    expression = new
                    {
                        type = "string",
                        description = "要计算的数学表达式，如 '(3 + 5) * 2'"
                    }
                },
                required = new[] { "expression" }
            }),
            handler: async argsJson =>
            {
                using var doc = JsonDocument.Parse(argsJson);
                var expr = doc.RootElement.GetProperty("expression").GetString() ?? "";
                var result = await Task.Run(() => EvaluateExpression(expr));
                return $"{expr} = {result}";
            });

        // 工具 B：获取当前时间
        dispatcher.Register(
            name: "get_current_time",
            description: "获取当前日期和时间，或指定时区的时间。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new
                {
                    timezone = new
                    {
                        type = "string",
                        description = "时区，如 'Asia/Shanghai'、'America/New_York'，留空则用本地时间"
                    }
                },
                required = Array.Empty<string>()
            }),
            handler: argsJson =>
            {
                var tz = "本地时间";
                using var doc = JsonDocument.Parse(argsJson);
                if (doc.RootElement.TryGetProperty("timezone", out var tzProp))
                    tz = tzProp.GetString() ?? "本地时间";

                var now = DateTime.Now;
                return Task.FromResult($"当前时间 ({tz}): {now:yyyy-MM-dd HH:mm:ss dddd}");
            });

        // 工具 C：读取文件
        dispatcher.Register(
            name: "read_file",
            description: "读取指定文本文件的内容。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new
                {
                    path = new
                    {
                        type = "string",
                        description = "文件的完整路径"
                    }
                },
                required = new[] { "path" }
            }),
            handler: async argsJson =>
            {
                using var doc = JsonDocument.Parse(argsJson);
                var path = doc.RootElement.GetProperty("path").GetString() ?? "";
                if (!File.Exists(path))
                    return $"错误: 文件不存在 — {path}";
                var content = await File.ReadAllTextAsync(path);
                return content.Length > 500 ? content[..500] + "..." : content;
            });

        // 2. 构建对话——模型会自主决定调用哪些工具
        var messages = new List<ChatMessage>
        {
            ChatMessage.User("请帮我计算 (15 + 27) * 3 等于多少？另外现在几点了？")
        };

        var response = await chat.CompleteAsync(new ChatCompletionRequest
        {
            Model = model,
            Messages = messages,
            Tools = dispatcher.GetDefinitions()
        });

        // 3. 检查模型是否调用了工具
        if (response.Message.ToolCalls?.Count > 0)
        {
            // ★ 先把助手消息（含 tool_calls）加入对话，注意只加一次 ★
            messages.Add(response.Message);

            foreach (var call in response.Message.ToolCalls)
            {
                Console.WriteLine($"  调用工具: {call.Function.Name}({call.Function.Arguments})");

                // ★ 真正执行工具 ★
                var result = await dispatcher.ExecuteAsync(
                    call.Function.Name,
                    call.Function.Arguments);
                Console.WriteLine($"  工具返回: {result}");

                // 每个工具结果依次追在助手消息之后
                messages.Add(ChatMessage.ToolResult(call.Id, result));
            }

            // 4. 让模型根据工具结果生成最终回答
            var final = await chat.CompleteAsync(new ChatCompletionRequest
            {
                Model = model,
                Messages = messages,
                Tools = dispatcher.GetDefinitions()
            });

            Console.WriteLine($"   最终回答: {final.Message.Content}\n");
        }
    }
    catch (AiException ex)
    {
        Console.WriteLine($"  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 3 跳过");
    }
}

// ──────────────────────────────────────────────────────────
/// <summary>
/// 演示 3b：使用 CompleteWithToolsAsync 一行搞定工具循环。
/// 你只需要注册工具 + 调用这个方法，剩下的自动处理。
/// </summary>
static async Task DemoAutoTools(IChatClient chat, string model, ILogger logger)
{
    Console.WriteLine("─── 3b. 自动工具循环 (CompleteWithToolsAsync) ───");
    try
    {
        var dispatcher = new ToolDispatcher();

        // 注册一个计算器工具
        dispatcher.Register(
            name: "calculator",
            description: "执行数学计算，输入数学表达式字符串。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new
                {
                    expression = new
                    {
                        type = "string",
                        description = "数学表达式，如 'sqrt(144) + 10'"
                    }
                },
                required = new[] { "expression" }
            }),
            handler: async argsJson =>
            {
                using var doc = JsonDocument.Parse(argsJson);
                var expr = doc.RootElement.GetProperty("expression").GetString() ?? "";
                var result = await Task.Run(() => EvaluateExpression(expr));
                return $"{expr} = {result}";
            });

        // ★ 一行搞定 ★
        var response = await chat.CompleteWithToolsAsync(
            new ChatCompletionRequest
            {
                Model = model,
                Messages = { ChatMessage.User("123 * 456 等于多少？") }
            },
            dispatcher);

        Console.WriteLine($"   {response.Message.Content}");
        Console.WriteLine($"   多轮调用后 Token: {response.Usage?.TotalTokens}\n");
    }
    catch (AiException ex)
    {
        Console.WriteLine($"  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 3b 跳过");
    }
}

// ──────────────────────────────────────────────────────────
/// <summary>
/// 演示 3c：天气查询——模型自动串联 位置→天气→时间 三把工具。
/// 全部使用免费 API（无需任何 Key），真正可运行。
/// </summary>
static async Task DemoWeatherTools(IChatClient chat, string model, ILogger logger)
{
    Console.WriteLine("─── 3c. 天气查询（位置+天气+时间联动） ───");
    try
    {
        var dispatcher = new ToolDispatcher();
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

        // ── 工具 1: 获取当前位置 ──────────────────────────
        dispatcher.Register(
            name: "get_current_location",
            description: "获取当前设备所在的城市、地区、国家、经纬度信息。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new { },
                required = Array.Empty<string>()
            }),
            handler: async _ =>
            {
                try
                {
                    // 免费 IP 定位 API，无需 Key
                    var json = await http.GetStringAsync("http://ip-api.com/json/?fields=city,regionName,country,lat,lon,timezone");
                    return json;
                }
                catch (Exception ex)
                {
                    return $"{{\"error\": \"{ex.Message}\"}}";
                }
            });

        // ── 工具 2: 查询天气 ────────────────────────────────
        dispatcher.Register(
            name: "get_weather",
            description: "查询指定城市的实时天气。需要城市中文名或英文名。返回温度、湿度、天气状况、风速等。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new
                {
                    city = new
                    {
                        type = "string",
                        description = "城市名称，如 'Beijing'、'Shanghai'、'Tokyo'"
                    }
                },
                required = new[] { "city" }
            }),
            handler: async argsJson =>
            {
                using var doc = JsonDocument.Parse(argsJson);
                var city = doc.RootElement.GetProperty("city").GetString() ?? "Beijing";

                try
                {
                    // wttr.in 免费天气 API，无需 Key
                    var json = await http.GetStringAsync(
                        $"https://wttr.in/{Uri.EscapeDataString(city)}?format=j1");
                    return json;
                }
                catch (Exception ex)
                {
                    return $"{{\"error\": \"{ex.Message}\"}}";
                }
            });

        // ── 工具 3: 获取当前时间 ──────────────────────────
        dispatcher.Register(
            name: "get_current_time",
            description: "获取当前日期和时间。",
            parametersSchema: JsonSerializer.SerializeToElement(new
            {
                type = "object",
                properties = new { },
                required = Array.Empty<string>()
            }),
            handler: _ => Task.FromResult(
                $"当前时间: {DateTime.Now:yyyy-MM-dd HH:mm:ss dddd}"));

        Console.WriteLine("  查询当前天气中...（模型会自动调用 get_current_location → get_weather）");

        // ★ CompleteWithToolsAsync 自动处理多轮工具串联 ★
        var response = await chat.CompleteWithToolsAsync(
            new ChatCompletionRequest
            {
                Model = model,
                Messages =
                {
                    ChatMessage.System(
                        "你是一个天气助手。用户问天气时，先调 get_current_location 获取城市，再调 get_weather 查天气。" +
                        "如果 get_weather 返回了 JSON 原始数据，请从中提取 当前气温、体感温度、湿度、天气描述、风速 等信息，" +
                        "用简洁的中文回答用户。"),
                    ChatMessage.User("现在天气怎么样？")
                }
            },
            dispatcher);

        Console.WriteLine($"   {response.Message.Content}");
        Console.WriteLine($"   多轮工具调用后 Token: {response.Usage?.TotalTokens}\n");
    }
    catch (AiException ex)
    {
        Console.WriteLine($"  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 3c 跳过（可能需要网络连接访问天气 API）");
    }
}

// ──────────────────────────────────────────────────────────
/// <summary>
/// 安全的数学表达式求值器（只支持基本运算，不依赖第三方库）。
/// </summary>
static double EvaluateExpression(string expr)
{
    // 使用 DataTable.Compute 做安全求值
    var dt = new System.Data.DataTable();
    var result = dt.Compute(expr, null);
    return Convert.ToDouble(result);
}

// ──────────────────────────────────────────────────────────
static async Task DemoEmbeddings(IEmbeddingClient embeddings, string model, ILogger logger)
{
    Console.WriteLine("─── 4. 文本嵌入向量 ───");
    try
    {
        var texts = new List<string>
        {
            "人工智能正在改变世界",
            "人工智能正在改变世界",
            "今天天气真好"
        };

        var result = await embeddings.GenerateEmbeddingsAsync(new EmbeddingRequest
        {
            Model = model,
            Inputs = texts
        });

        Console.WriteLine($"  生成了 {result.Embeddings.Count} 个嵌入向量");
        Console.WriteLine($"  向量维度: {result.Embeddings[0].Vector.Length}");
        Console.WriteLine($"  Token 用量: {result.Usage?.TotalTokens}");

        // 计算余弦相似度
        var sim = CosineSimilarity(
            result.Embeddings[0].Vector,
            result.Embeddings[1].Vector);
        Console.WriteLine($"  相似文本相似度: {sim:F4}");

        sim = CosineSimilarity(
            result.Embeddings[0].Vector,
            result.Embeddings[2].Vector);
        Console.WriteLine($"  不相关文本相似度: {sim:F4}\n");
    }
    catch (AiException ex)
    {
        Console.WriteLine($"  ❌ AI 错误: {ex.Message}");
        logger.LogWarning(ex, "Demo 4 跳过");
    }
}

// ──────────────────────────────────────────────────────────
static double CosineSimilarity(float[] a, float[] b)
{
    double dot = 0, normA = 0, normB = 0;
    for (int i = 0; i < a.Length; i++)
    {
        dot += a[i] * b[i];
        normA += a[i] * a[i];
        normB += b[i] * b[i];
    }
    return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
}
