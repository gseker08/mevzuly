using Microsoft.Extensions.Configuration;

// Mevzuly komutları:
//   dotnet run -- serve                    Servis: 08-23 arası 3 saatte bir haber turu + onay/yayın
//   dotnet run -- round                    Tek bir haber turunu hemen çalıştır (onaya gönderir)
//   dotnet run -- list                     Onay bekleyen gönderiler
//   dotnet run -- approve <id> | reject <id>   Konsoldan onay/ret
//   dotnet run -- telegram-chatid          Telegram chat id'ni bulur
//   dotnet run -- whoami | refresh         Instagram token kontrol / yenileme
//   dotnet run -- publish <jpegUrl> <caption>  Tek görsel yayınlar

var config = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddUserSecrets<Program>(optional: true)
    .AddEnvironmentVariables()
    .Build();

using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("MevzulyBot/1.0");

var store = new StateStore(Path.Combine("data", "state.json"));
string command = args.Length > 0 ? args[0] : "";

switch (command)
{
    case "serve":
    {
        var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
        var channel = Channel();
        int[] hours = config.GetSection("Schedule:Hours").Get<int[]>() ?? [8, 11, 14, 17, 20, 23];
        var tz = Scheduler.FindTimeZone(config["Schedule:TimeZone"] ?? "Europe/Istanbul");
        await new Scheduler(Pipeline(channel), channel, hours, tz).RunAsync(cts.Token);
        break;
    }

    case "round":
    case "draft":
        await Pipeline(Channel()).RunRoundAsync();
        break;

    case "list":
        foreach (var p in store.Load().Posts.Where(p => p.Status == PostStatus.Pending))
            Console.WriteLine($"{p.Id}  [{p.Draft.Category}] {p.Draft.Headline}  ({p.ImagePath})");
        break;

    case "approve" when args.Length >= 2:
    case "reject" when args.Length >= 2:
    {
        bool ok = store.Update(s => MevzulyPipeline.SetDecision(s, args[1], command == "approve"));
        Console.WriteLine(ok ? $"{args[1]}: {command} kaydedildi. Servis çalışıyorsa 30 sn içinde işlenir."
                             : $"{args[1]} bulunamadı ya da zaten karara bağlanmış.");
        break;
    }

    case "telegram-chatid":
        await TelegramApprovalChannel.PrintChatIdsAsync(http, Required("Telegram:BotToken"));
        break;

    case "whoami":
        Console.WriteLine(await Instagram().WhoAmIAsync());
        break;

    case "refresh":
        Console.WriteLine("Yeni token (User Secrets'a kaydet): " + await Instagram().RefreshTokenAsync());
        break;

    case "publish" when args.Length >= 3:
        Console.WriteLine($"Yayınlandı! Media id: {await Instagram().PublishImageAsync(args[1], args[2])}");
        break;

    default:
        Console.WriteLine("Komutlar: serve | round | list | approve <id> | reject <id> | telegram-chatid | whoami | refresh | publish <jpegUrl> <caption>");
        break;
}

// ---- kurulum yardımcıları ----

string Required(string key) =>
    string.IsNullOrWhiteSpace(config[key]) ? throw new Exception($"Ayar eksik: {key} (dotnet user-secrets set \"{key}\" \"...\")") : config[key]!;

IApprovalChannel Channel() => (config["Approval:Channel"] ?? "Telegram") switch
{
    "Console" => new ConsoleApprovalChannel(),
    _ => new TelegramApprovalChannel(http, Required("Telegram:BotToken"), long.Parse(Required("Telegram:ChatId"))),
};

INewsEditor Editor() => (config["Editor:Provider"] ?? "Gemini") switch
{
    "Claude" => new ClaudeEditor(Required("Anthropic:ApiKey"), config["Anthropic:Model"] ?? "claude-opus-5-5"),
    _ => new GeminiEditor(http, Required("Gemini:ApiKey"), config["Gemini:Model"] ?? "gemini-2.5-flash"),
};

MevzulyPipeline Pipeline(IApprovalChannel channel) => new(
    new PipelineOptions
    {
        Feeds = config.GetSection("News:Feeds").Get<string[]>() ?? [],
        PostsPerRound = config.GetValue("News:PostsPerRound", 2),
        MaxAgeHours = config.GetValue("News:MaxAgeHours", 6),
        ApprovalExpireHours = config.GetValue("Schedule:ApprovalExpireHours", 6),
    },
    http,
    Editor(),
    new CardRenderer(config["Card:FontFamily"] ?? "Arial", config["Card:FontPath"]),
    channel,
    new ImgBBHost(http, config["ImgBB:ApiKey"] ?? ""),
    Instagram(),
    store);

InstagramClient Instagram()
{
    var ig = config.GetSection("Instagram");
    return new InstagramClient(http,
        $"{ig["BaseUrl"]}/{ig["ApiVersion"]}",
        ig["AccessToken"] ?? "",
        ig["IgUserId"] ?? "");
}
