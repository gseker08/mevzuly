using System.Text;
using System.Text.Json.Serialization;

public record PostDraft(
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("headline")] string Headline,
    [property: JsonPropertyName("card_text")] string CardText,
    [property: JsonPropertyName("caption")] string Caption,
    [property: JsonPropertyName("hashtags")] List<string> Hashtags,
    [property: JsonPropertyName("source_name")] string SourceName,
    [property: JsonPropertyName("source_url")] string SourceUrl)
{
    // Instagram'a gidecek son metin
    [JsonIgnore]
    public string FullCaption => $"{Caption}\n\n{string.Join(' ', Hashtags)}";
}

public record DraftBatch([property: JsonPropertyName("posts")] List<PostDraft> Posts);

// Gemini / Claude ortak arayüz
public interface INewsEditor
{
    Task<DraftBatch> CreateDraftsAsync(IReadOnlyList<NewsItem> items, int count, IReadOnlyList<string>? recentHeadlines = null);
}

public static class EditorPrompt
{
    public const string System = """
        Sen "Mevzuly" adlı Türkçe Instagram haber sayfasının editörüsün.
        Sana son saatlerde yayınlanmış haberlerin listesi verilecek. Görevin:

        1. Takipçiler için en önemli ve ilgi çekici haberleri seç. Aynı olayı anlatan haberlerden yalnızca birini al, konuları çeşitlendir.
        2. Her haberi kendi cümlelerinle yaz. Kaynak metni birebir kopyalama.
        3. Yalnızca verilen metinde olan bilgiyi kullan. Tahmin, yorum veya doğrulanmamış iddia ekleme. Tarafsız ol.
        4. Kurbanların isimleri, çocuklar, şiddet detayları gibi hassas içeriklerde temkinli ol; gerekirse o haberi seçme.

        Her gönderi için:
        - category: Tek kelimelik kategori, BÜYÜK harfle (GÜNDEM, EKONOMİ, DÜNYA, SPOR, TEKNOLOJİ, SAĞLIK, MAGAZİN, KÜLTÜR gibi).
        - headline: En fazla 8 kelimelik, merak uyandıran ama clickbait olmayan başlık.
        - card_text: Görsel karta yazılacak, en fazla 20 kelimelik (2 satır) özet.
        - caption: Şu düzende yaz:
            1. satır: 1 emoji + dikkat çekici kısa cümle
            Boş satır
            2-3 cümlelik özgün özet
            Boş satır
            Takipçilere kısa bir soru (örn. "Sizce ...?")
            Boş satır
            "Kaynak: <kaynak adı>"
          Toplam en fazla 3 emoji kullan. Hashtag'leri caption'a yazma.
        - hashtags: 5 adet, Türkçe, konuyla doğrudan ilgili, # işaretiyle. Biri her zaman #mevzuly olsun.
        - source_name ve source_url: Haberin verilen kaynağı ve linki, değiştirmeden.
        """;

    public static string BuildUserMessage(IReadOnlyList<NewsItem> items, int count, IReadOnlyList<string>? recentHeadlines = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Bugün {DateTime.Now:dd MMMM yyyy HH:mm}. Aşağıdaki haberlerden en fazla {count} gönderi hazırla.\n");
        if (recentHeadlines is { Count: > 0 })
        {
            sb.AppendLine("Son 24 saatte zaten hazırlanan başlıklar (aynı olayı tekrar seçme):");
            foreach (var h in recentHeadlines) sb.AppendLine($"- {h}");
            sb.AppendLine();
        }
        for (int i = 0; i < items.Count; i++)
        {
            var n = items[i];
            sb.AppendLine($"[{i + 1}] Kaynak: {n.Source} | {n.Published:dd.MM HH:mm}");
            sb.AppendLine($"Başlık: {n.Title}");
            sb.AppendLine($"Özet: {n.Summary}");
            sb.AppendLine($"Link: {n.Link}\n");
        }
        return sb.ToString();
    }

    public static readonly string[] Required =
        ["category", "headline", "card_text", "caption", "hashtags", "source_name", "source_url"];
}
