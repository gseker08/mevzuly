using System.Text.Json;

// Instagram görseli herkese açık bir URL'den çeker. Bu arayüz görseli bir yere yükleyip URL döner.
public interface IImageHost
{
    Task<string> UploadAsync(string filePath);
}

// ImgBB: ücretsiz, api.imgbb.com'dan key alınır.
public class ImgBBHost(HttpClient http, string apiKey) : IImageHost
{
    public async Task<string> UploadAsync(string filePath)
    {
        var base64 = Convert.ToBase64String(await File.ReadAllBytesAsync(filePath));
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["image"] = base64 });
        using var res = await http.PostAsync($"https://api.imgbb.com/1/upload?key={apiKey}", form);
        var body = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode) throw new Exception($"ImgBB hatası {(int)res.StatusCode}: {body}");

        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").GetProperty("url").GetString()!;
    }
}
