using System.Data;
using System.Security.Claims;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/Incident/{ticketId:int}/attachments")]
public sealed class TicketAttachmentsController(
    ApplicationDbContext db,
    AttachmentService attachments,
    AttachmentStorage storage,
    NotificationService notifications,
    ILogger<TicketAttachmentsController> logger) : ControllerBase
{
    private int Actor => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private string? Role => User.FindFirstValue(ClaimTypes.Role);

    [HttpGet]
    public async Task<IActionResult> List(int ticketId, CancellationToken cancellationToken)
    {
        var ticket = await ReadTicketAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound();
        if (!CanAccess(ticket)) return Forbid();

        var role = Role;
        var actor = Actor;
        var rows = await attachments.ForTicket(ticketId).AsNoTracking()
            .Where(a => role == "Admin" || (role == "Employee" && a.Ticket.UserId == actor) ||
                (role == "Technician" && a.Ticket.AssignedToId == actor))
            .OrderBy(a => a.CreatedAt).ThenBy(a => a.Id)
            .ToListAsync(cancellationToken);
        Response.Headers.CacheControl = "no-store";
        return Ok(rows.Select(Describe));
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("attachment-upload")]
    [RequestSizeLimit(AttachmentService.MaxRequestSize)]
    [RequestFormLimits(MultipartBodyLengthLimit = AttachmentService.MaxRequestSize, ValueCountLimit = 4,
        MultipartHeadersLengthLimit = 4096, MultipartBoundaryLengthLimit = 128)]
    public async Task<IActionResult> Upload(int ticketId, CancellationToken cancellationToken)
    {
        var initialTicket = await ReadTicketAsync(ticketId, cancellationToken);
        if (initialTicket is null) return NotFound();
        if (!CanAccess(initialTicket)) return Forbid();

        var keepFile = false;
        TicketAttachment? attachment = null;
        FileStream? lease = null;
        try
        {
            var form = await Request.ReadFormAsync(cancellationToken);
            if (form.Files.Count != 1 || form.Files[0].Name != "file" || form.Count != 0)
                return BadRequest(new { message = "Send exactly one file in the file field." });

            (attachment, lease) = await storage.StageAsync(form.Files[0], cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var ticket = await attachments.LockTicketAsync(ticketId, cancellationToken);
            if (ticket is null) return NotFound();
            if (!CanAccess(ticket) || !await IsCurrentRoleAsync(cancellationToken)) return Forbid();
            if (!await attachments.HasCapacityAsync(ticketId, attachment.FileSize, cancellationToken))
                return Conflict(new { message = "An incident can hold at most 10 files and 50 MiB in total." });

            attachment.TicketId = ticket.Id;
            attachment.UploadedById = Actor;
            attachment.CreatedAt = DateTime.UtcNow;
            attachments.Record(attachment, Actor, upload: true);
            await notifications.AttachmentUploadedAsync(ticket, Actor, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            // If the connection drops during commit, the orphan worker resolves the uncertain outcome.
            keepFile = true;
            await transaction.CommitAsync(CancellationToken.None);
        }
        catch (AttachmentValidationException ex) { return BadRequest(new { message = ex.Message }); }
        catch (AttachmentScanUnavailableException)
        {
            logger.LogWarning("Attachment upload blocked because the scanner was unavailable.");
            return Problem(statusCode: 503, title: "Attachment scanning is unavailable.");
        }
        catch (InvalidDataException) { return BadRequest(new { message = "Invalid multipart upload." }); }
        catch (BadHttpRequestException ex) { return StatusCode(ex.StatusCode, new { message = "Invalid upload request." }); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Attachment upload storage failure ({ErrorType}).", ex.GetType().Name);
            return Problem(statusCode: 503, title: "Attachment storage is unavailable.");
        }
        finally
        {
            if (lease is not null) await lease.DisposeAsync();
            if (!keepFile && attachment is not null) storage.Delete(attachment.StoredFileName);
        }

        await notifications.PublishAsync();
        return CreatedAtAction(nameof(Download), new { ticketId, attachmentId = attachment!.Id }, Describe(attachment));
    }

    [HttpGet("{attachmentId:int}/download")]
    [EnableRateLimiting("attachment-download")]
    public async Task<IActionResult> Download(int ticketId, int attachmentId, CancellationToken cancellationToken)
    {
        var attachment = await attachments.ForTicket(ticketId).AsNoTracking().Include(a => a.Ticket)
            .SingleOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);
        if (attachment is null) return NotFound();
        if (!CanAccess(attachment.Ticket)) return Forbid();
        Stream? file;
        try { file = await storage.OpenVerifiedAsync(attachment, cancellationToken); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Attachment download storage failure ({ErrorType}).", ex.GetType().Name);
            return Problem(statusCode: 503, title: "Attachment storage is unavailable.");
        }
        if (file is null) return NotFound();
        try
        {
            var currentTicket = await ReadTicketAsync(ticketId, cancellationToken);
            if (currentTicket is null || !CanAccess(currentTicket) || !await IsCurrentRoleAsync(cancellationToken))
            {
                await file.DisposeAsync();
                return Forbid();
            }
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(file, attachment.ContentType, attachment.OriginalFileName);
    }

    [HttpDelete("{attachmentId:int}")]
    public async Task<IActionResult> Delete(int ticketId, int attachmentId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var ticket = await attachments.LockTicketAsync(ticketId, cancellationToken);
        if (ticket is null) return NotFound();
        if (!CanAccess(ticket) || !await IsCurrentRoleAsync(cancellationToken)) return Forbid();
        var attachment = await attachments.ForTicket(ticketId)
            .SingleOrDefaultAsync(a => a.Id == attachmentId, cancellationToken);
        if (attachment is null) return NotFound();
        if (Role != "Admin" && attachment.UploadedById != Actor) return Forbid();

        attachments.Record(attachment, Actor, upload: false);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(CancellationToken.None);
        storage.Delete(attachment.StoredFileName);
        return NoContent();
    }

    private Task<Ticket?> ReadTicketAsync(int id, CancellationToken cancellationToken) =>
        db.Tickets.AsNoTracking().SingleOrDefaultAsync(t => t.Id == id, cancellationToken);

    private Task<bool> IsCurrentRoleAsync(CancellationToken cancellationToken)
    {
        var actor = Actor;
        var role = Role;
        var version = Guid.ParseExact(User.FindFirstValue(JwtSettings.SessionClaim)!, "N");
        return db.Users.AnyAsync(u => u.Id == actor && u.Role == role && u.SessionVersion == version, cancellationToken);
    }

    private bool CanAccess(Ticket ticket) =>
        Role == "Admin" || (Role == "Technician" && ticket.AssignedToId == Actor) ||
        (Role == "Employee" && ticket.UserId == Actor);

    private object Describe(TicketAttachment a) => new
    {
        a.Id, a.OriginalFileName, a.ContentType, a.FileSize,
        CreatedAt = DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc),
        CanDelete = Role == "Admin" || a.UploadedById == Actor
    };
}
