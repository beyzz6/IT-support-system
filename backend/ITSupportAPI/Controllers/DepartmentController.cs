using System.Data;
using System.Text.Json.Serialization;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/[controller]")]
public sealed class DepartmentController(ApplicationDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await db.Departments.AsNoTracking().OrderBy(d => d.Name).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create(DepartmentDetails input, CancellationToken ct)
    {
        var department = new Department();
        db.Departments.Add(department);
        return await SaveDetails(department, input, ct);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, DepartmentDetails input, CancellationToken ct)
    {
        var department = await db.Departments.FindAsync([id], ct);
        return department is null ? NotFound() : await SaveDetails(department, input, ct);
    }

    [HttpPut("{id:int}/active")]
    public async Task<IActionResult> SetActive(int id, DepartmentActivation input, CancellationToken ct)
    {
        var department = await db.Departments.FindAsync([id], ct);
        if (department is null) return NotFound();

        department.IsActive = input.IsActive;
        await db.SaveChangesAsync(ct);
        return Ok(department);
    }

    [HttpPut("users/{userId:int}")]
    public async Task<IActionResult> AssignUser(int userId, DepartmentAssignment input, CancellationToken ct)
    {
        // Keep activation validation and the membership change in the same transaction.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (input.DepartmentId is { } id)
        {
            var department = await db.Departments.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
            if (department is null) return NotFound();
            if (!department.IsActive) return Conflict(new { message = "Inactive departments cannot accept new assignments." });
        }

        var user = await db.Users.FindAsync([userId], ct);
        if (user is null) return NotFound();

        user.DepartmentId = input.DepartmentId;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { user.Id, user.DepartmentId });
    }

    [HttpGet("{id:int}/users")]
    public async Task<IActionResult> Users(int id, CancellationToken ct)
    {
        if (id != 0 && !await db.Departments.AnyAsync(d => d.Id == id, ct)) return NotFound();

        int? departmentId = id == 0 ? null : id;
        return Ok(await db.Users.AsNoTracking().Where(u => u.DepartmentId == departmentId)
            .OrderBy(u => u.FullName).ThenBy(u => u.Id)
            .Select(u => new { u.Id, u.FullName, u.Role }).ToListAsync(ct));
    }

    [HttpGet("statistics")]
    public async Task<IActionResult> Statistics(CancellationToken ct)
    {
        var departments = await db.Departments.AsNoTracking().OrderBy(d => d.Name)
            .Select(d => new { d.Id, d.Name }).ToListAsync(ct);
        var users = await db.Users.AsNoTracking().GroupBy(u => u.DepartmentId ?? 0)
            .Select(group => new { Id = group.Key, Count = group.Count() }).ToDictionaryAsync(x => x.Id, x => x.Count, ct);
        var totals = new Dictionary<int, (IncidentMetrics Metrics, int Met, int Missed)>();
        var now = DateTime.UtcNow;
        var tickets = db.Tickets.AsNoTracking().Select(t =>
            new { t.DepartmentId, t.Status, t.Priority, t.CreatedAt, t.ResolvedAt, t.SlaTargetHours });

        await foreach (var ticket in tickets.AsAsyncEnumerable().WithCancellation(ct))
        {
            var id = ticket.DepartmentId ?? 0;
            if (!totals.TryGetValue(id, out var total)) total = (new IncidentMetrics(), 0, 0);
            total.Metrics.Add(ticket.Status, ticket.Priority, ticket.CreatedAt, ticket.ResolvedAt);
            var outcome = SlaService.Evaluate(ticket.CreatedAt, ticket.ResolvedAt, ticket.Status, ticket.SlaTargetHours, now).Status;
            if (outcome == SlaService.Met) total.Met++;
            if (outcome == SlaService.Missed) total.Missed++;
            totals[id] = total;
        }

        return Ok(departments.Append(new { Id = 0, Name = "Unassigned" }).Select(department =>
        {
            var total = totals.GetValueOrDefault(department.Id);
            var metrics = total.Metrics ?? new IncidentMetrics();
            return new
            {
                DepartmentId = department.Id == 0 ? (int?)null : department.Id,
                department.Name,
                TotalUsers = users.GetValueOrDefault(department.Id),
                TotalIncidents = metrics.TotalAssigned,
                metrics.OpenIncidents,
                metrics.ResolvedIncidents,
                metrics.CriticalIncidents,
                metrics.ResolutionRate,
                metrics.AverageResolutionHours,
                SlaComplianceRate = SlaService.ComplianceRate(total.Met, total.Missed)
            };
        }));
    }

    private async Task<IActionResult> SaveDetails(Department department, DepartmentDetails input, CancellationToken ct)
    {
        var name = input.Name?.Trim();
        var description = input.Description?.Trim();
        if (string.IsNullOrEmpty(name) || name.Length > 100 || name.Any(char.IsControl))
            return BadRequest(new { message = "Enter a department name of 1 to 100 characters." });
        if (description?.Length > 500)
            return BadRequest(new { message = "Description cannot exceed 500 characters." });

        department.Name = name;
        department.Description = description;
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Conflict(new { message = "A department with that name already exists." });
        }
        return Ok(department);
    }

    public sealed record DepartmentDetails(string? Name, string? Description);
    public sealed record DepartmentActivation([property: JsonRequired] bool IsActive);
    public sealed record DepartmentAssignment([property: JsonRequired] int? DepartmentId);
}
