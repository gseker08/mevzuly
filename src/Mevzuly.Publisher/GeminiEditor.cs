using System.Net.Http.Json;
using System.Text.Json;

// Google Gemini API (ücretsiz katman) - REST ile, ek paket gerekmez.
public class GeminiEditor(HttpClient http, string apiKey, string model) : INewsEditor
{
    public async Task<DraftBatch> CreateDraftsAsync(IReadOnlyList<NewsItem> items, int count, IReadOnlyList<string>? recentHeadlines = null)
    {
        var body = new
        {
            systemInstruction = new { parts = new[] { new { text = EditorPrompt.System } } },
            contents = new[]
            {
                new { role = "user", parts = new[] { new { text = EditorPrompt.BuildUserMessage(items, count, recentHeadlines) } } }
            },
            generationConfig = new
            {
                temperature = 0.7,
                responseMimeType = "application/json",
                responseSchema = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        posts = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    category = new { type = "STRING" },
                                    headline = new { type = "STRING" },
                                    card_text = new { type = "STRING" },
                                    caption = new { type = "STRING" },
                                    hashtags = new { type = "ARRAY", items = new { type = "STRING" } },
                                    source_name = new { type = "STRING" },
                                    source_url = new { type = "STRING" },
                                },
                                required = EditorPrompt.Required,
                            },
                        },
                    },
                    required = new[] { "posts" },
                },
            },
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("x-goog-api-key", apiKey);

        using var res = await http.SendAsync(req);
        var raw = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
            throw new Exception($"Gemini API hatası {(int)res.StatusCode}: {raw}");

        using var doc = JsonDocument.Parse(raw);
        var candidate = doc.RootElement.GetProperty("candidates")[0];
        if (candidate.TryGetProperty("finishReason", out var fr) && fr.GetString() is "SAFETY" or "RECITATION")
            throw new Exception($"Gemini yanıtı engelledi ({fr.GetString()}).");

        string json = string.Concat(candidate.GetProperty("content").GetProperty("parts")
            .EnumerateArray().Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : ""));

        return JsonSerializer.Deserialize<DraftBatch>(json) ?? new DraftBatch([]);
    }
}
