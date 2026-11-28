using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;

// Ücretli seçenek: appsettings.json -> "Editor:Provider": "Claude"
public class ClaudeEditor(string apiKey, string model) : INewsEditor
{
    readonly AnthropicClient _client = new() { ApiKey = apiKey };

    static JsonElement El(object o) => JsonSerializer.SerializeToElement(o);

    static readonly Dictionary<string, JsonElement> Schema = new()
    {
        ["type"] = El("object"),
        ["properties"] = El(new
        {
            posts = new
            {
                type = "array",
                items = new
                {
                    type = "object",
                    properties = new
                    {
                        category = new { type = "string" },
                        headline = new { type = "string" },
                        card_text = new { type = "string" },
                        caption = new { type = "string" },
                        hashtags = new { type = "array", items = new { type = "string" } },
                        source_name = new { type = "string" },
                        source_url = new { type = "string" },
                    },
                    required = EditorPrompt.Required,
                    additionalProperties = false,
                },
            },
        }),
        ["required"] = El(new[] { "posts" }),
        ["additionalProperties"] = El(false),
    };

    public async Task<DraftBatch> CreateDraftsAsync(IReadOnlyList<NewsItem> items, int count, IReadOnlyList<string>? recentHeadlines = null)
    {
        var response = await _client.Messages.Create(new MessageCreateParams
        {
            Model = model,
            MaxTokens = 16000,
            System = EditorPrompt.System,
            OutputConfig = new OutputConfig
            {
                Effort = Effort.Medium,
                Format = new JsonOutputFormat { Schema = Schema },
            },
            Messages = [new UserMessageParam { Content = EditorPrompt.BuildUserMessage(items, count, recentHeadlines) }],
        });

        if (response.StopReason == "refusal")
            throw new Exception("Claude bu isteği reddetti; haber listesini kontrol et.");

        string json = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        return JsonSerializer.Deserialize<DraftBatch>(json) ?? new DraftBatch([]);
    }
}
