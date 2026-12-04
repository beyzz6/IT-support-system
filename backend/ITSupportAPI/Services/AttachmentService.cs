using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

public sealed class AttachmentService(ApplicationDbContext db, AttachmentStorage storage, TimeProvider clock)
{
    public const long MaxFileSize = 10 * 1024 * 1024;
    public const long MaxRequestSize = MaxFileSize + 64 * 1024;
    public const int MaxFileCount = 10;
    public const long MaxTotalSize = 50 * 1024 * 1024;

    // All attachment mutations and ticket deletion acquire this lock inside a transaction.
    public Task<Ticket?> LockTicketAsync(int ticketId, CancellationToken cancellationToken) =>
        db.Tickets.FromSqlInterpolated($"SELECT * FROM [Tickets] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {ticketId}")
            .SingleOrDefaultAsync(cancellationToken);

    public IQueryable<TicketAttachment> ForTicket(int ticketId) =>
        db.TicketAttachments.Where(a => a.TicketId == ticketId);

    public async Task<bool> HasCapacityAsync(int ticketId, long incomingSize, CancellationToken cancellationToken)
    {
        var sizes = await ForTicket(ticketId).Select(a => a.FileSize).Take(MaxFileCount).ToListAsync(cancellationToken);
        return sizes.Count < MaxFileCount && sizes.Sum() + incomingSize <= MaxTotalSize;
    }

    public void Record(TicketAttachment attachment, int actor, bool upload)
    {
        if (upload) db.TicketAttachments.Add(attachment);
        else db.TicketAttachments.Remove(attachment);

        db.TicketHistories.Add(new TicketHistory
        {
            TicketId = attachment.TicketId,
            UserId = actor,
            CreatedAt = DateTime.UtcNow,
            Action = upload ? $"Attachment uploaded: {attachment.OriginalFileName}" : $"Attachment deleted: {attachment.OriginalFileName}"
        });
    }

    public async Task CleanOrphansAsync(CancellationToken cancellationToken)
    {
        foreach (var name in storage.CleanupCandidates(clock.GetUtcNow().UtcDateTime.AddHours(-1)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!await db.TicketAttachments.AnyAsync(a => a.StoredFileName == name, cancellationToken))
                storage.Delete(name);
        }
    }
}
