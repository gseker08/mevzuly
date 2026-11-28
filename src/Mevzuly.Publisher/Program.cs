using System.Text.Json;
using Microsoft.Extensions.Configuration;

// Mevzuly komutları:
//   dotnet run -- whoami                     Instagram token ve user id kontrolü
//   dotnet run -- refresh                    60 günlük Instagram token'ını yeniler
//   dotnet run -- draft                      RSS -> Gemini/Claude -> taslak + 1080x1080 kart görselleri (drafts/ klasörüne)
//   dotnet run -- publish <jpegUrl> <caption>  Tek görsel yayınlar

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables()
    .Build();

using var http = new HttpClient();
http.DefaultRequestHeaders.UserAgent.ParseAdd("MevzulyBot/1.0");

string command = args.Length > 0 ? args[0] : "";

switch (command)
{
    case "whoami":
        Console.WriteLine(await Instagram().WhoAmIAsync());
        break;

    case "refresh":
        Console.WriteLine("Yeni token (User Secrets'a kaydet): " + await Instagram().RefreshTokenAsync());
        break;

    case "publish" when args.Length >= 3:
        var mediaId = await Instagram().PublishImageAsync(args[1], args[2]);
        Console.WriteLine($"Yayınlandı! Media id: {mediaId}");
        break;

    case "draft":
        await DraftAsync();
        break;

    default:
        Console.WriteLine("Komutlar: whoami | refresh | draft | publish <jpegUrl> <caption>");
        break;
}

async Task DraftAsync()
{
    var news = config.GetSection("News");
    string[] feeds = news.GetSection("Feeds").Get<string[]>() ?? [];
    int postsPerRun = news.GetValue("PostsPerRun", 5);
    int maxAgeHours = news.GetValue("MaxAgeHours", 12);

    var items = await NewsFetcher.FetchAsync(feeds, TimeSpan.FromHours(maxAgeHours), http);
    Console.WriteLine($"{items.Count} haber toplandı.");
    if (items.Count == 0) return;

    INewsEditor editor = (config["Editor:Provider"] ?? "Gemini") switch
    {
        "Claude" => new ClaudeEditor(
            config["Anthropic:ApiKey"] ?? throw new Exception("Anthropic:ApiKey eksik"),
            config["Anthropic:Model"] ?? "claude-opus-5-5"),
        _ => new GeminiEditor(http,
            config["Gemini:ApiKey"] ?? throw new Exception("Gemini:ApiKey eksik"),
            config["Gemini:Model"] ?? "gemini-2.5-flash"),
    };

    var drafts = await editor.CreateDraftsAsync(items, postsPerRun);

    string folder = Path.Combine("drafts", $"{DateTime.Now:yyyy-MM-dd_HHmm}");
    Directory.CreateDirectory(folder);
    string path = Path.Combine(folder, "posts.json");
    await File.WriteAllTextAsync(path, JsonSerializer.Serialize(drafts,
        new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));

    var renderer = new CardRenderer(config["Card:FontFamily"] ?? "Arial", config["Card:FontPath"]);
    foreach (var (d, i) in drafts.Posts.Select((d, i) => (d, i + 1)))
    {
        string imagePath = Path.Combine(folder, $"post{i}.jpg");
        await renderer.RenderAsync(d, imagePath);
        Console.WriteLine($"\n#{i} [{d.Category}] {d.Headline}\n   Görsel: {imagePath}\n---\n{d.FullCaption}");
    }
    Console.WriteLine($"\nTaslaklar kaydedildi: {path}");
}

InstagramClient Instagram()
{
    var ig = config.GetSection("Instagram");
    return new InstagramClient(http,
        $"{ig["BaseUrl"]}/{ig["ApiVersion"]}",
        ig["AccessToken"] ?? throw new Exception("Instagram:AccessToken eksik"),
        ig["IgUserId"] ?? "");
}
