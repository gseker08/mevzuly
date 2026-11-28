using System.Net.Http.Headers;
using System.Text.Json;

// Telegram botu: görsel + caption + "Onayla / Reddet" butonları.
// Yalnızca ayarlardaki ChatId'den gelen butonlar dikkate alınır.
public class TelegramApprovalChannel(HttpClient http, string botToken, long chatId) : IApprovalChannel
{
    readonly string _api = $"https://api.telegram.org/bot{botToken}";
    long _offset;

    public async Task SendForApprovalAsync(PendingPost post)
    {
        var buttons = JsonSerializer.Serialize(new
        {
            inline_keyboard = new[]
            {
                new object[]
                {
                    new { text = "✅ Onayla", callback_data = $"a:{post.Id}" },
                    new { text = "❌ Reddet", callback_data = $"r:{post.Id}" },
                }
            }
        });

        string caption = post.Draft.FullCaption;
        bool fits = caption.Length <= 1024; // Telegram fotoğraf açıklaması sınırı

        using (var form = new MultipartFormDataContent())
        {
            form.Add(new StringContent(chatId.ToString()), "chat_id");
            form.Add(new StringContent(fits ? caption : $"[{post.Draft.Category}] {post.Draft.Headline}"), "caption");
            if (fits) form.Add(new StringContent(buttons), "reply_markup");

            var photo = new ByteArrayContent(await File.ReadAllBytesAsync(post.ImagePath));
            photo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(photo, "photo", Path.GetFileName(post.ImagePath));

            await Call("sendPhoto", form);
        }

        if (!fits)
        {
            await Call("sendMessage", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["chat_id"] = chatId.ToString(),
                ["text"] = caption,
                ["reply_markup"] = buttons,
            }));
        }
    }

    public async Task<IReadOnlyList<ApprovalDecision>> GetDecisionsAsync()
    {
        var res = await Call("getUpdates", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["offset"] = _offset.ToString(),
            ["timeout"] = "0",
            ["allowed_updates"] = "[\"callback_query\"]",
        }));

        var decisions = new List<ApprovalDecision>();
        foreach (var update in res.GetProperty("result").EnumerateArray())
        {
            _offset = update.GetProperty("update_id").GetInt64() + 1;
            if (!update.TryGetProperty("callback_query", out var cb)) continue;

            string callbackId = cb.GetProperty("id").GetString()!;
            long fromChat = cb.GetProperty("message").GetProperty("chat").GetProperty("id").GetInt64();
            string data = cb.TryGetProperty("data", out var d) ? d.GetString() ?? "" : "";

            if (fromChat != chatId || data.Length < 3)
            {
                await Answer(callbackId, "Yetkisiz");
                continue;
            }

            bool approved = data.StartsWith("a:");
            decisions.Add(new ApprovalDecision(data[2..], approved));
            await Answer(callbackId, approved ? "Onaylandı, yayınlanıyor…" : "Reddedildi");

            // Butonları kaldır ki iki kez basılmasın
            await Call("editMessageReplyMarkup", new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["chat_id"] = chatId.ToString(),
                ["message_id"] = cb.GetProperty("message").GetProperty("message_id").GetInt64().ToString(),
                ["reply_markup"] = "{\"inline_keyboard\":[]}",
            }), throwOnError: false);
        }
        return decisions;
    }

    public Task NotifyAsync(string message) =>
        Call("sendMessage", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["chat_id"] = chatId.ToString(),
            ["text"] = message,
        }));

    // Kurulum yardımcısı: bota mesaj atan sohbetlerin id'lerini listeler
    public static async Task PrintChatIdsAsync(HttpClient http, string botToken)
    {
        var body = await http.GetStringAsync($"https://api.telegram.org/bot{botToken}/getUpdates");
        using var doc = JsonDocument.Parse(body);
        foreach (var u in doc.RootElement.GetProperty("result").EnumerateArray())
        {
            if (!u.TryGetProperty("message", out var m)) continue;
            var chat = m.GetProperty("chat");
            string name = chat.TryGetProperty("first_name", out var f) ? f.GetString() ?? "" : "";
            Console.WriteLine($"Chat id: {chat.GetProperty("id").GetInt64()}  ({name})");
        }
        Console.WriteLine("Liste boşsa önce Telegram'da botuna bir mesaj yaz (örn. /start) ve tekrar dene.");
    }

    Task Answer(string callbackId, string text) =>
        Call("answerCallbackQuery", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["callback_query_id"] = callbackId,
            ["text"] = text,
        }), throwOnError: false);

    async Task<JsonElement> Call(string method, HttpContent content, bool throwOnError = true)
    {
        using var res = await http.PostAsync($"{_api}/{method}", content);
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode && throwOnError)
            throw new Exception($"Telegram {method} hatası {(int)res.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }
}
