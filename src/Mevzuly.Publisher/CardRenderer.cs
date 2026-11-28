using SkiaSharp;

// 1080x1080 haber kartı (SkiaSharp, MIT lisans):
// MEVZULY logo, kategori etiketi, büyük başlık, 2 satır özet, altta kaynak + tarih.
public class CardRenderer
{
    const int Size = 1080;
    const float Pad = 80;
    const float TextWidth = Size - 2 * Pad;

    static readonly SKColor BgTop = SKColor.Parse("#0B1220");
    static readonly SKColor BgBottom = SKColor.Parse("#1C2541");
    static readonly SKColor Accent = SKColor.Parse("#FF4D4D");
    static readonly SKColor TextMain = SKColors.White;
    static readonly SKColor TextSoft = SKColor.Parse("#C9D1E3");
    static readonly SKColor TextMuted = SKColor.Parse("#8A94AD");
    static readonly SKColor Divider = SKColor.Parse("#2E3A5C");

    readonly SKTypeface _regular;
    readonly SKTypeface _bold;

    public CardRenderer(string fontFamily, string? fontPath)
    {
        if (!string.IsNullOrWhiteSpace(fontPath))
        {
            _regular = SKTypeface.FromFile(fontPath) ?? SKTypeface.Default;
            _bold = _regular;
        }
        else
        {
            _regular = SKTypeface.FromFamilyName(fontFamily, SKFontStyle.Normal) ?? SKTypeface.Default;
            _bold = SKTypeface.FromFamilyName(fontFamily, SKFontStyle.Bold) ?? _regular;
        }
    }

    public async Task RenderAsync(PostDraft post, string outputPath)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Size, Size));
        var canvas = surface.Canvas;

        // Arka plan (dikey gradyan)
        using (var bg = new SKPaint())
        {
            bg.Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0), new SKPoint(0, Size),
                [BgTop, BgBottom], SKShaderTileMode.Clamp);
            canvas.DrawRect(SKRect.Create(0, 0, Size, Size), bg);
        }

        using var paint = new SKPaint { IsAntialias = true };

        // Logo (sol üst)
        using var logoFont = new SKFont(_bold, 44);
        DrawTop(canvas, "MEVZULY", Pad, 70, logoFont, paint, TextMain);
        Fill(canvas, paint, Accent, SKRect.Create(Pad, 128, 70, 6));

        // Kategori etiketi
        string cat = (string.IsNullOrWhiteSpace(post.Category) ? "GÜNDEM" : post.Category)
            .ToUpper(new System.Globalization.CultureInfo("tr-TR"));
        using var catFont = new SKFont(_bold, 30);
        float catY = 300;
        float catW = catFont.MeasureText(cat);
        float catH = LineHeight(catFont);
        Fill(canvas, paint, Accent, SKRect.Create(Pad, catY, catW + 40, catH + 24));
        DrawTop(canvas, cat, Pad + 20, catY + 12, catFont, paint, TextMain);

        // Başlık (sığana kadar küçült, en fazla 4 satır)
        float headY = catY + catH + 60;
        var (headFont, headLines) = Fit(post.Headline, _bold, start: 84, min: 52, maxLines: 4);
        float headLineH = LineHeight(headFont) * 1.05f;
        for (int i = 0; i < headLines.Count; i++)
            DrawTop(canvas, headLines[i], Pad, headY + i * headLineH, headFont, paint, TextMain);
        float headBottom = headY + headLines.Count * headLineH;

        // Özet (en fazla 2 satır)
        float sumY = headBottom + 40;
        var (sumFont, sumLines) = Fit(post.CardText, _regular, start: 38, min: 28, maxLines: 2);
        float sumLineH = LineHeight(sumFont) * 1.25f;
        for (int i = 0; i < sumLines.Count; i++)
            DrawTop(canvas, sumLines[i], Pad, sumY + i * sumLineH, sumFont, paint, TextSoft);

        // Alt bilgi
        Fill(canvas, paint, Divider, SKRect.Create(Pad, Size - 140, TextWidth, 2));
        using var footFont = new SKFont(_regular, 28);
        DrawTop(canvas, $"Kaynak: {post.SourceName}", Pad, Size - 110, footFont, paint, TextMuted);
        string date = DateTime.Now.ToString("dd.MM.yyyy");
        DrawTop(canvas, date, Size - Pad - footFont.MeasureText(date), Size - 110, footFont, paint, TextMuted);

        headFont.Dispose();
        sumFont.Dispose();

        // JPEG olarak kaydet (Instagram JPEG istiyor)
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
        await using var file = File.Create(outputPath);
        data.SaveTo(file);
    }

    // y = metnin üst kenarı (Skia'da DrawText y'yi taban çizgisi kabul eder)
    static void DrawTop(SKCanvas canvas, string text, float x, float y, SKFont font, SKPaint paint, SKColor color)
    {
        paint.Color = color;
        canvas.DrawText(text, x, y - font.Metrics.Ascent, font, paint);
    }

    static void Fill(SKCanvas canvas, SKPaint paint, SKColor color, SKRect rect)
    {
        paint.Color = color;
        canvas.DrawRect(rect, paint);
    }

    static float LineHeight(SKFont font) => font.Metrics.Descent - font.Metrics.Ascent;

    // Yazı boyutunu küçülterek maxLines satıra sığdır; en küçük boyutta da sığmazsa "…" ile kes.
    static (SKFont font, List<string> lines) Fit(string text, SKTypeface typeface, float start, float min, int maxLines)
    {
        text = (text ?? "").Trim();
        for (float size = start; ; size -= 2)
        {
            var font = new SKFont(typeface, size);
            var lines = Wrap(text, font);
            if (lines.Count <= maxLines) return (font, lines);
            if (size <= min) return (font, Truncate(lines, maxLines, font));
            font.Dispose();
        }
    }

    static List<string> Wrap(string text, SKFont font)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : $"{current} {word}";
            if (font.MeasureText(candidate) <= TextWidth || current.Length == 0)
                current = candidate;
            else
            {
                lines.Add(current);
                current = word;
            }
        }
        if (current.Length > 0) lines.Add(current);
        return lines;
    }

    static List<string> Truncate(List<string> lines, int maxLines, SKFont font)
    {
        var result = lines.Take(maxLines).ToList();
        var last = result[^1] + "…";
        while (font.MeasureText(last) > TextWidth && last.Length > 1)
            last = last[..^2] + "…";
        result[^1] = last;
        return result;
    }
}
