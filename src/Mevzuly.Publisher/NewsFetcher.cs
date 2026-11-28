using System.Net;
using System.ServiceModel.Syndication;
using System.Text.RegularExpressions;
using System.Xml;

public record NewsItem(string Source, string Title, string Summary, string Link, DateTimeOffset Published);

public static class NewsFetcher
{
    public static async Task<List<NewsItem>> FetchAsync(IEnumerable<string> feeds, TimeSpan maxAge, HttpClient http)
    {
        var list = new List<NewsItem>();
        foreach (var url in feeds)
        {
            try
            {
                using var stream = await http.GetStreamAsync(url);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
                var feed = SyndicationFeed.Load(reader);
                string source = feed.Title?.Text ?? new Uri(url).Host;

                foreach (var item in feed.Items)
                {
                    var published = item.PublishDate != default ? item.PublishDate : item.LastUpdatedTime;
                    if (published != default && DateTimeOffset.UtcNow - published > maxAge) continue;

                    list.Add(new NewsItem(
                        source,
                        item.Title?.Text?.Trim() ?? "",
                        Truncate(StripHtml(item.Summary?.Text ?? ""), 400),
                        item.Links.FirstOrDefault()?.Uri?.ToString() ?? "",
                        published));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RSS] {url} okunamadı: {ex.Message}");
            }
        }

        // Aynı linki tekrar alma, en yeni 60 haberi Claude'a gönder
        return list
            .Where(x => !string.IsNullOrWhiteSpace(x.Title))
            .GroupBy(x => x.Link)
            .Select(g => g.First())
            .OrderByDescending(x => x.Published)
            .Take(60)
            .ToList();
    }

    static string StripHtml(string s) =>
        Regex.Replace(WebUtility.HtmlDecode(s), "<.*?>", " ").Replace("  ", " ").Trim();

    static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
