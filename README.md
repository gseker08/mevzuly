# Mevzuly

Instagram haber sayfası için otomatik içerik hattı (.NET 8):

RSS haberleri → Gemini (ücretsiz) veya Claude ile seçme/özetleme → 1080x1080 haber kartı (ImageSharp) → Instagram Graph API ile yayın.

## Kurulum

```bash
cd src/Mevzuly.Publisher
dotnet user-secrets set "Gemini:ApiKey" "<aistudio.google.com key>"
dotnet user-secrets set "Instagram:AccessToken" "<instagram token>"
dotnet run -- whoami          # IG user id'yi öğren
dotnet user-secrets set "Instagram:IgUserId" "<user_id>"
```

`appsettings.json` içindeki `News:Feeds` listesine RSS adreslerini ekle.

## Komutlar

| Komut | Açıklama |
|---|---|
| `dotnet run -- draft` | Haberleri toplar, taslak caption + kart görselleri üretir (`drafts/`) |
| `dotnet run -- publish <jpegUrl> <caption>` | Tek görsel yayınlar |
| `dotnet run -- whoami` | Instagram hesabını kontrol eder |
| `dotnet run -- refresh` | 60 günlük Instagram token'ını yeniler |

API anahtarlarını `appsettings.json` dosyasına yazma; `dotnet user-secrets` kullan.
