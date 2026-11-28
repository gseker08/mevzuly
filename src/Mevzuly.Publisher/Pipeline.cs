public class PipelineOptions
{
    public string[] Feeds { get; set; } = [];
    public int PostsPerRound { get; set; } = 2;
    public int MaxAgeHours { get; set; } = 6;
    public int ApprovalExpireHours { get; set; } = 6;
}

public class MevzulyPipeline(
    PipelineOptions options,
    HttpClient http,
    INewsEditor editor,
    CardRenderer renderer,
    IApprovalChannel channel,
    IImageHost imageHost,
    InstagramClient instagram,
    StateStore store)
{
    // 1) Haber turu: yeni haberleri çek, taslak + görsel üret, onaya gönder
    public async Task RunRoundAsync()
    {
        var state = store.Load();

        // 3 günden eski "görüldü" kayıtlarını temizle
        foreach (var old in state.SeenLinks.Where(kv => kv.Value < DateTimeOffset.UtcNow.AddDays(-3)).Select(kv => kv.Key).ToList())
            state.SeenLinks.Remove(old);

        var items = (await NewsFetcher.FetchAsync(options.Feeds, TimeSpan.FromHours(options.MaxAgeHours), http))
            .Where(i => !state.SeenLinks.ContainsKey(i.Link))
            .ToList();

        if (items.Count == 0)
        {
            await channel.NotifyAsync("Bu turda yeni haber yok.");
            return;
        }

        // Son 24 saatte hazırlanan başlıkları ver, aynı konuyu tekrar seçmesin
        var recent = state.Posts
            .Where(p => p.CreatedAt > DateTimeOffset.UtcNow.AddHours(-24))
            .Select(p => p.Draft.Headline)
            .ToList();

        var drafts = await editor.CreateDraftsAsync(items, options.PostsPerRound, recent);

        var created = new List<PendingPost>();
        foreach (var (draft, i) in drafts.Posts.Select((d, i) => (d, i + 1)))
        {
            string id = $"{DateTime.Now:MMddHHmm}-{i}";
            string imagePath = Path.Combine("data", "images", $"{id}.jpg");
            await renderer.RenderAsync(draft, imagePath);
            created.Add(new PendingPost { Id = id, Draft = draft, ImagePath = imagePath, CreatedAt = DateTimeOffset.UtcNow });
        }

        // Toplanan tüm linkleri "görüldü" işaretle ki sonraki turda tekrar gelmesin
        foreach (var item in items) state.SeenLinks[item.Link] = DateTimeOffset.UtcNow;

        // Kaydet (bu arada CLI'dan gelen onayları ezmemek için taze state üzerine ekle)
        store.Update(fresh =>
        {
            fresh.SeenLinks = state.SeenLinks;
            fresh.Posts.AddRange(created);
            return 0;
        });

        foreach (var post in created) await channel.SendForApprovalAsync(post);
    }

    // 2) Onay kontrolü + yayın: servis bunu ~30 sn'de bir çağırır
    public async Task ProcessApprovalsAsync()
    {
        var decisions = await channel.GetDecisionsAsync();
        if (decisions.Count > 0)
        {
            store.Update(s =>
            {
                foreach (var d in decisions) SetDecision(s, d.PostId, d.Approved);
                return 0;
            });
        }

        // Süresi dolanlar (haber bayatladı)
        var expired = store.Update(s =>
        {
            var list = s.Posts.Where(p => p.Status == PostStatus.Pending &&
                                          p.CreatedAt < DateTimeOffset.UtcNow.AddHours(-options.ApprovalExpireHours)).ToList();
            foreach (var p in list) p.Status = PostStatus.Expired;
            return list;
        });
        foreach (var p in expired) await channel.NotifyAsync($"{p.Id} onaylanmadığı için iptal edildi: {p.Draft.Headline}");

        // Onaylananları yayınla
        var approved = store.Load().Posts.Where(p => p.Status == PostStatus.Approved).ToList();
        foreach (var post in approved)
        {
            try
            {
                string url = await imageHost.UploadAsync(post.ImagePath);
                string mediaId = await instagram.PublishImageAsync(url, post.Draft.FullCaption);
                store.Update(s => { var p = s.Posts.First(x => x.Id == post.Id); p.Status = PostStatus.Published; p.MediaId = mediaId; return 0; });
                await channel.NotifyAsync($"Yayınlandı ✅ {post.Draft.Headline}");
            }
            catch (Exception ex)
            {
                store.Update(s => { var p = s.Posts.First(x => x.Id == post.Id); p.Status = PostStatus.Failed; p.Error = ex.Message; return 0; });
                await channel.NotifyAsync($"Yayınlanamadı ❌ {post.Id}: {ex.Message}");
            }
        }
    }

    public static bool SetDecision(AppState s, string postId, bool approved)
    {
        var p = s.Posts.FirstOrDefault(x => x.Id == postId && x.Status == PostStatus.Pending);
        if (p is null) return false;
        p.Status = approved ? PostStatus.Approved : PostStatus.Rejected;
        p.DecidedAt = DateTimeOffset.UtcNow;
        return true;
    }
}
