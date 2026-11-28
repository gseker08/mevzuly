# Mevzuly

Instagram haber sayfası için otomatik içerik hattı (.NET 10):

RSS haberleri → Gemini (ücretsiz) veya Claude ile seçme/özetleme → 1080x1080 haber kartı (SkiaSharp) → Instagram Graph API ile yayın.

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
| `dotnet run -- serve` | Servis: 08:00-23:00 arası 3 saatte bir haber turu, Telegram'dan onay, onaylananı Instagram'a yayın |
| `dotnet run -- round` | Tek haber turunu hemen çalıştırır ve taslakları onaya gönderir |
| `dotnet run -- list` / `approve <id>` / `reject <id>` | Konsoldan onay yönetimi |
| `dotnet run -- telegram-chatid` | Telegram chat id'ni bulur |
| `dotnet run -- publish <jpegUrl> <caption>` | Tek görsel yayınlar |
| `dotnet run -- whoami` | Instagram hesabını kontrol eder |
| `dotnet run -- refresh` | 60 günlük Instagram token'ını yeniler |

API anahtarlarını `appsettings.json` dosyasına yazma; `dotnet user-secrets` kullan.

## Telegram onayı

1. Telegram'da `@BotFather` → `/newbot` → bot token'ını al.
2. Botuna `/start` yaz, sonra `dotnet user-secrets set "Telegram:BotToken" "<token>"` ve `dotnet run -- telegram-chatid`.
3. `dotnet user-secrets set "Telegram:ChatId" "<chat id>"`
4. Görsel barındırma için api.imgbb.com'dan ücretsiz key: `dotnet user-secrets set "ImgBB:ApiKey" "<key>"`
5. `dotnet run -- serve`
