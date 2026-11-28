using System.Text.Json;

public class InstagramClient(HttpClient http, string baseUrl, string token, string igUserId)
{
    public async Task<JsonElement> WhoAmIAsync() =>
        await GetJson($"{baseUrl}/me?fields=user_id,username,account_type&access_token={token}");

    // Instagram Login tokenları için
    public async Task<string> RefreshTokenAsync()
    {
        var r = await GetJson($"https://graph.instagram.com/refresh_access_token?grant_type=ig_refresh_token&access_token={token}");
        return r.GetProperty("access_token").GetString()!;
    }

    public async Task<string> PublishImageAsync(string imageUrl, string caption)
    {
        if (string.IsNullOrWhiteSpace(igUserId)) throw new Exception("Instagram:IgUserId eksik (önce 'whoami' çalıştır)");

        // 1) Container
        var container = await PostForm($"{baseUrl}/{igUserId}/media", new()
        {
            ["image_url"] = imageUrl,
            ["caption"] = caption,
            ["access_token"] = token
        });
        string creationId = container.GetProperty("id").GetString()!;

        // 2) Hazır olana kadar bekle
        for (int i = 0; i < 20; i++)
        {
            var s = await GetJson($"{baseUrl}/{creationId}?fields=status_code&access_token={token}");
            string status = s.GetProperty("status_code").GetString()!;
            if (status == "FINISHED") break;
            if (status is "ERROR" or "EXPIRED") throw new Exception($"Container başarısız: {s}");
            await Task.Delay(TimeSpan.FromSeconds(3));
        }

        // 3) Yayınla
        var published = await PostForm($"{baseUrl}/{igUserId}/media_publish", new()
        {
            ["creation_id"] = creationId,
            ["access_token"] = token
        });
        return published.GetProperty("id").GetString()!;
    }

    async Task<JsonElement> GetJson(string url) => await Read(await http.GetAsync(url));

    async Task<JsonElement> PostForm(string url, Dictionary<string, string> form) =>
        await Read(await http.PostAsync(url, new FormUrlEncodedContent(form)));

    static async Task<JsonElement> Read(HttpResponseMessage res)
    {
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Exception($"Instagram API hatası {(int)res.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.Clone();
    }
}
