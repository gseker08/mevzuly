using SixLabors.Fonts;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Drawing.Processing;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

// 1080x1080 haber kartı: MEVZULY logo, kategori etiketi, büyük başlık, 2 satır özet, altta kaynak + tarih.
public class CardRenderer
{
    const int Size = 1080;
    const int Pad = 80;
    const float TextWidth = Size - 2 * Pad;

    static readonly Color BgTop = Color.ParseHex("#0B1220");
    static readonly Color BgBottom = Color.ParseHex("#1C2541");
    static readonly Color Accent = Color.ParseHex("#FF4D4D");
    static readonly Color TextMain = Color.White;
    static readonly Color TextSoft = Color.ParseHex("#C9D1E3");
    static readonly Color TextMuted = Color.ParseHex("#8A94AD");

    readonly FontFamily _family;

    public CardRenderer(string fontFamily, string? fontPath)
    {
        if (!string.IsNullOrWhiteSpace(fontPath))
            _family = new FontCollection().Add(fontPath);
        else if (SystemFonts.TryGet(fontFamily, out var ff))
            _family = ff;
        else
            _family = SystemFonts.Families.First(); // son çare
    }

    public async Task RenderAsync(PostDraft post, string outputPath)
    {
        using var img = new Image<Rgba32>(Size, Size);

        img.Mutate(ctx =>
        {
            // Arka plan
            ctx.Fill(new LinearGradientBrush(new PointF(0, 0), new PointF(0, Size),
                GradientRepeatMode.None, new ColorStop(0, BgTop), new ColorStop(1, BgBottom)));

            // Logo (sol üst)
            var logoFont = _family.CreateFont(44, FontStyle.Bold);
            ctx.DrawText("MEVZULY", logoFont, TextMain, new PointF(Pad, 70));
            ctx.Fill(Accent, new RectangleF(Pad, 128, 70, 6));

            // Kategori etiketi
            var catFont = _family.CreateFont(30, FontStyle.Bold);
            string cat = (post.Category ?? "GÜNDEM").ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            var catSize = TextMeasurer.MeasureSize(cat, new TextOptions(catFont));
            float catY = 300;
            ctx.Fill(Accent, new RectangleF(Pad, catY, catSize.Width + 40, catSize.Height + 24));
            ctx.DrawText(cat, catFont, TextMain, new PointF(Pad + 20, catY + 12));

            // Başlık (sığana kadar küçült)
            float headY = catY + catSize.Height + 60;
            var headOpts = FitText(post.Headline, FontStyle.Bold, start: 84, min: 52, maxHeight: 330, origin: new PointF(Pad, headY), lineSpacing: 1.05f);
            ctx.DrawText(headOpts, post.Headline, TextMain);
            float headHeight = TextMeasurer.MeasureBounds(post.Headline, headOpts).Height;

            // Özet (2 satır hedef)
            float sumY = headY + headHeight + 45;
            var sumOpts = FitText(post.CardText, FontStyle.Regular, start: 38, min: 28, maxHeight: 110, origin: new PointF(Pad, sumY), lineSpacing: 1.25f);
            ctx.DrawText(sumOpts, post.CardText, TextSoft);

            // Alt bilgi
            ctx.Fill(Color.ParseHex("#2E3A5C"), new RectangleF(Pad, Size - 140, TextWidth, 2));
            var footFont = _family.CreateFont(28, FontStyle.Regular);
            ctx.DrawText($"Kaynak: {post.SourceName}", footFont, TextMuted, new PointF(Pad, Size - 110));
            string date = DateTime.Now.ToString("dd.MM.yyyy");
            float dateW = TextMeasurer.MeasureSize(date, new TextOptions(footFont)).Width;
            ctx.DrawText(date, footFont, TextMuted, new PointF(Size - Pad - dateW, Size - 110));
        });

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        await img.SaveAsJpegAsync(outputPath, new JpegEncoder { Quality = 92 });
    }

    RichTextOptions FitText(string text, FontStyle style, float start, float min, float maxHeight, PointF origin, float lineSpacing)
    {
        for (float size = start; ; size -= 2)
        {
            var opts = new RichTextOptions(_family.CreateFont(size, style))
            {
                Origin = origin,
                WrappingLength = TextWidth,
                LineSpacing = lineSpacing,
            };
            if (size <= min || TextMeasurer.MeasureBounds(text, opts).Height <= maxHeight)
                return opts;
        }
    }
}
