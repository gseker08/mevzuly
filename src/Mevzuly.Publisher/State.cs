using System.Text.Json;
using System.Text.Json.Serialization;

public enum PostStatus { Pending, Approved, Rejected, Published, Expired, Failed }

public class PendingPost
{
    public string Id { get; set; } = "";
    public PostDraft Draft { get; set; } = default!;
    public string ImagePath { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public PostStatus Status { get; set; } = PostStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public string? MediaId { get; set; }
    public string? Error { get; set; }
}

public class AppState
{
    public Dictionary<string, DateTimeOffset> SeenLinks { get; set; } = new();
    public List<PendingPost> Posts { get; set; } = new();
}

// Basit JSON dosyası: data/state.json
public class StateStore(string path)
{
    static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public AppState Load()
    {
        if (!File.Exists(path)) return new AppState();
        return JsonSerializer.Deserialize<AppState>(File.ReadAllText(path), Options) ?? new AppState();
    }

    public void Save(AppState state)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(state, Options));
        File.Move(tmp, path, overwrite: true);
    }

    // Dosyayı oku, değiştir, hemen yaz (CLI ve servis aynı dosyayı kullandığı için kısa tutuluyor)
    public T Update<T>(Func<AppState, T> change)
    {
        var state = Load();
        var result = change(state);
        Save(state);
        return result;
    }
}
