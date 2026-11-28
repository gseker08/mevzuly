public record ApprovalDecision(string PostId, bool Approved);

// Onay kanalı: şimdilik konsol. WhatsApp / Telegram aynı arayüzle eklenecek.
public interface IApprovalChannel
{
    Task SendForApprovalAsync(PendingPost post);
    Task<IReadOnlyList<ApprovalDecision>> GetDecisionsAsync();
    Task NotifyAsync(string message);
}

public class ConsoleApprovalChannel : IApprovalChannel
{
    public Task SendForApprovalAsync(PendingPost post)
    {
        Console.WriteLine($"""

            ===== ONAY BEKLİYOR: {post.Id} =====
            [{post.Draft.Category}] {post.Draft.Headline}
            Görsel: {post.ImagePath}
            ---
            {post.Draft.FullCaption}
            ---
            Onay:  dotnet run -- approve {post.Id}
            Ret:   dotnet run -- reject {post.Id}
            """);
        return Task.CompletedTask;
    }

    // Konsolda kararlar 'approve/reject' komutlarıyla doğrudan state dosyasına yazılır.
    public Task<IReadOnlyList<ApprovalDecision>> GetDecisionsAsync() =>
        Task.FromResult<IReadOnlyList<ApprovalDecision>>([]);

    public Task NotifyAsync(string message)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm}] {message}");
        return Task.CompletedTask;
    }
}
