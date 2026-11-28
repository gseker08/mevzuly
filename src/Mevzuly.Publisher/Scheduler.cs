// 08:00-23:00 arası belirlenen saatlerde haber turu, arada onay kontrolü.
public class Scheduler(MevzulyPipeline pipeline, IApprovalChannel channel, int[] hours, TimeZoneInfo tz)
{
    public async Task RunAsync(CancellationToken ct)
    {
        DateTimeOffset next = NextRun(DateTimeOffset.UtcNow);
        await channel.NotifyAsync($"Mevzuly servisi başladı. İlk tur: {TimeZoneInfo.ConvertTime(next, tz):dd.MM HH:mm}");

        while (!ct.IsCancellationRequested)
        {
            if (DateTimeOffset.UtcNow >= next)
            {
                try { await pipeline.RunRoundAsync(); }
                catch (Exception ex) { await channel.NotifyAsync($"Haber turu hatası: {ex.Message}"); }
                next = NextRun(DateTimeOffset.UtcNow);
            }

            try { await pipeline.ProcessApprovalsAsync(); }
            catch (Exception ex) { await channel.NotifyAsync($"Onay/yayın hatası: {ex.Message}"); }

            try { await Task.Delay(TimeSpan.FromSeconds(30), ct); }
            catch (TaskCanceledException) { break; }
        }
    }

    DateTimeOffset NextRun(DateTimeOffset nowUtc)
    {
        var local = TimeZoneInfo.ConvertTime(nowUtc, tz);
        for (int day = 0; day < 2; day++)
        {
            foreach (int h in hours.Order())
            {
                var candidateLocal = new DateTime(local.Year, local.Month, local.Day, h, 0, 0).AddDays(day);
                var candidate = new DateTimeOffset(candidateLocal, tz.GetUtcOffset(candidateLocal));
                if (candidate > nowUtc) return candidate;
            }
        }
        throw new InvalidOperationException("Schedule:Hours boş olamaz");
    }

    public static TimeZoneInfo FindTimeZone(string id)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); } // eski Windows
    }
}
