using System.Globalization;
using System.Text;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

public sealed record ReportFilters(string? Type, DateOnly? From, DateOnly? To, int? TechnicianId,
    string? Priority, string? Status, string? Category, int? DepartmentId = null);
public sealed record ReportColumn(string Label, string? Unit = null, int Width = 1);
public sealed record ReportTable(string Title, ReportColumn[] Columns, object?[][] Rows,
    int? ChartColumn = null, object?[]? Total = null);
public sealed record ReportDocument(string Type, string Title, DateTime GeneratedAtUtc, string Filters,
    int RecordCount, ReportTable[] Tables);

public sealed class ReportInputException(string message) : Exception(message);

public sealed class ReportService(ApplicationDbContext db)
{
    public const int MaxRecords = 2000;
    public const int PreviewRows = 50;
    public static readonly IReadOnlyDictionary<string, string> Types = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["incidents"] = "Incident Report",
        ["technician-performance"] = "Technician Performance Report",
        ["sla-compliance"] = "SLA Compliance Report",
        ["workload"] = "Workload Report",
        ["priority-distribution"] = "Priority Distribution Report",
        ["category-distribution"] = "Category Distribution Report",
        ["executive-summary"] = "Executive Summary"
    };
    public static readonly string[] Priorities = ["P1 - Critical", "P2 - High", "P3 - Medium", "P4 - Low"];
    public static readonly string[] Statuses = ["New", "Pending", "In Progress", "Resolved", "Closed"];

    public async Task<object> OptionsAsync(CancellationToken cancellationToken)
    {
        var technicians = await db.Users.AsNoTracking().Where(u => u.Role == "Technician")
            .OrderBy(u => u.FullName).ThenBy(u => u.Id).Take(MaxRecords + 1)
            .Select(u => new { u.Id, u.FullName }).ToListAsync(cancellationToken);
        var categories = await db.Tickets.Select(t => t.Category.Trim() == "" ? "General IT" : t.Category.Trim())
            .Distinct().OrderBy(c => c).Take(MaxRecords + 1).ToListAsync(cancellationToken);
        CheckSize(technicians.Count);
        CheckSize(categories.Count);
        var departments = await db.Departments.AsNoTracking().OrderBy(d => d.Name)
            .Take(MaxRecords + 1).Select(d => new { d.Id, d.Name }).ToListAsync(cancellationToken);
        CheckSize(departments.Count);
        return new { Technicians = technicians, Departments = departments, Categories = categories.Where(c => c.Length <= 100 && !c.Any(char.IsControl)),
            Priorities, Statuses };
    }

    public async Task<ReportDocument> BuildAsync(ReportFilters filter, CancellationToken cancellationToken)
    {
        if (filter.Type is null || !Types.TryGetValue(filter.Type, out var title))
            throw new ReportInputException("Select a valid report type.");
        if (filter.From > filter.To) throw new ReportInputException("The start date must be on or before the end date.");
        var priority = ValidateChoice(filter.Priority, Priorities, "priority");
        var status = ValidateChoice(filter.Status, Statuses, "status");
        var category = filter.Category?.Trim();
        if (category is { Length: > 100 } || category?.Any(char.IsControl) == true)
            throw new ReportInputException("Invalid category.");
        var techQuery = db.Users.AsNoTracking().Where(u => u.Role == "Technician");
        if (filter.TechnicianId is int technicianId) techQuery = techQuery.Where(t => t.Id == technicianId);
        var technicians = await techQuery.OrderBy(t => t.FullName).ThenBy(t => t.Id).Take(MaxRecords + 1)
            .Select(t => new { t.Id, t.FullName }).ToListAsync(cancellationToken);
        if (filter.TechnicianId.HasValue && technicians.Count == 0) throw new ReportInputException("Invalid technician.");
        CheckSize(technicians.Count);

        var departmentName = filter.DepartmentId switch
        {
            null => "Any",
            0 => "Unassigned",
            _ => await db.Departments.Where(d => d.Id == filter.DepartmentId)
                .Select(d => d.Name).SingleOrDefaultAsync(cancellationToken)
                ?? throw new ReportInputException("Invalid department.")
        };
        var query = db.Tickets.AsNoTracking().ForDepartment(filter.DepartmentId);
        if (filter.From is { } from)
            query = query.Where(t => t.CreatedAt >= from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (filter.To is { } to && to < DateOnly.MaxValue)
            query = query.Where(t => t.CreatedAt < to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        if (filter.TechnicianId.HasValue) query = query.Where(t => t.AssignedToId == filter.TechnicianId);
        if (!string.IsNullOrEmpty(category))
        {
            if (category != "General IT" && !await db.Tickets.AnyAsync(t => t.Category.Trim() == category, cancellationToken))
                throw new ReportInputException("Invalid category.");
            query = query.Where(t => (t.Category.Trim() == "" ? "General IT" : t.Category.Trim()) == category);
        }

        // Limit SQL candidates before normalizing legacy status and priority values in memory.
        var candidates = await query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new
            {
                t.Id, Title = t.Title.Length > 200 ? t.Title.Substring(0, 200) + "…" : t.Title,
                t.Status, t.Priority, t.Category, t.AssignedToId,
                Assignee = t.AssignedTo != null ? t.AssignedTo.FullName : null,
                Department = t.Department != null ? t.Department.Name : null,
                t.CreatedAt, t.ResolvedAt, t.SlaTargetHours
            }).Take(MaxRecords + 1).ToListAsync(cancellationToken);
        CheckSize(candidates.Count);

        var now = DateTime.UtcNow;
        var rows = candidates.Select(t => new Incident(t.Id, Label(t.Title), Ticket.NormalizeStatus(t.Status),
            Ticket.NormalizePriority(t.Priority), string.IsNullOrWhiteSpace(t.Category) ? "General IT" : Label(t.Category),
            t.AssignedToId, Label(t.Assignee ?? "Unassigned"), DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc),
            t.ResolvedAt, t.SlaTargetHours, Label(t.Department ?? "Unassigned")))
            .Where(r => (priority is null || priority == r.Priority) && (status is null || status == r.Status)).ToArray();
        var all = Metrics(rows);
        var outcomes = rows.ToLookup(t => SlaService.Evaluate(t.Created, t.Resolved, t.Status, t.Target, now).Status);
        var met = outcomes[SlaService.Met].Count();
        var missed = outcomes[SlaService.Missed].Count();
        var rate = SlaService.ComplianceRate(met, missed);
        var unknown = outcomes[SlaService.Unknown].Count();
        var groups = rows.ToLookup(t => t.AssignedToId);
        var staff = technicians.Select(t => (Name: Label(t.FullName), Metrics: Metrics(groups[t.Id]))).ToArray();
        var team = new IncidentMetrics();
        foreach (var member in staff) team.Merge(member.Metrics);
        var work = new ReportTable("Technician Workload", [new("Technician", Width: 3), new("Open"), new("Open critical"), new("Workload share", "%")],
            staff.Select(t => new object?[] { t.Name, t.Metrics.OpenIncidents, t.Metrics.OpenCriticalIncidents,
                IncidentMetrics.Percentage(t.Metrics.OpenIncidents, team.OpenIncidents) }).ToArray(), 1,
            ["Total", team.OpenIncidents, team.OpenCriticalIncidents, IncidentMetrics.Percentage(team.OpenIncidents, team.OpenIncidents)]);
        var performance = new ReportTable("Technician Performance",
            [new("Technician", Width: 3), new("Assigned"), new("Open"), new("Resolved"), new("Resolution rate", "%"), new("Avg. resolution", "h")],
            staff.Select(t => new object?[] { t.Name, t.Metrics.TotalAssigned, t.Metrics.OpenIncidents,
                t.Metrics.ResolvedIncidents, t.Metrics.ResolutionRate, t.Metrics.AverageResolutionHours }).ToArray(),
            Total: ["Total", team.TotalAssigned, team.OpenIncidents, team.ResolvedIncidents, team.ResolutionRate, team.AverageResolutionHours]);

        List<object?[]> overview = [["Total incidents", rows.Length]];
        if (filter.Type is "executive-summary" or "incidents")
        {
            overview.AddRange([
                ["New / Pending", rows.Count(r => r.Status is "New" or "Pending")],
                ["In Progress", rows.Count(r => r.Status == "In Progress")],
                ["Resolved / Closed", all.ResolvedIncidents],
                ["Critical incidents", rows.Count(r => r.Priority == "P1 - Critical")],
                ["Resolution rate (%)", rows.Length == 0 ? null : all.ResolutionRate],
                ["Average resolution time (h)", all.AverageResolutionHours]
            ]);
        }
        if (filter.Type is "executive-summary" or "sla-compliance")
            overview.AddRange([["SLA compliance rate (%)", rate], ["SLA Met", met], ["SLA Missed", missed], ["SLA Unknown", unknown]]);
        if (filter.Type is "technician-performance" or "workload")
            overview.AddRange([["Technicians", staff.Length], ["Assigned to technicians", team.TotalAssigned], ["Open technician assignments", team.OpenIncidents]]);

        ReportTable[] tables = filter.Type switch
        {
            "incidents" => [new("Detailed Records", [new("ID"), new("Title", Width: 5), new("Priority", Width: 2), new("Status", Width: 2),
                    new("Category", Width: 3), new("Department", Width: 3), new("Assignee", Width: 3), new("Created (UTC)", "date", 3), new("Resolved (UTC)", "date", 3)],
                rows.Select(r => new object?[] { r.Id, r.Title, Label(r.Priority), Label(r.Status), r.Category, r.Department, r.Assignee, r.Created, AsUtc(r.Resolved) }).ToArray())],
            "technician-performance" => [performance],
            "sla-compliance" => [
                new("SLA Statistics", [new("Outcome", Width: 3), new("Incidents")],
                    new[] { SlaService.Within, SlaService.AtRisk, SlaService.Breached, SlaService.Met, SlaService.Missed, SlaService.Unknown }
                        .Select(name => new object?[] { name, outcomes[name].Count() }).ToArray(), 1, ["Total", rows.Length]),
                new("Detailed Records", [new("ID"), new("Title", Width: 5), new("Priority", Width: 2), new("SLA outcome", Width: 2), new("Target", "h"),
                    new("Department", Width: 3), new("Created (UTC)", "date", 3)],
                    outcomes.SelectMany(group => group.Select(r => new object?[] { r.Id, r.Title, Label(r.Priority), group.Key, r.Target, r.Department, r.Created })).ToArray())],
            "workload" => [work],
            "priority-distribution" => [Distribution("Priority Distribution", rows.Select(r => r.Priority))],
            "category-distribution" => [Distribution("Category Distribution", rows.Select(r => r.Category))],
            _ => [work, Distribution("Category Distribution", rows.Select(r => r.Category)),
                Distribution("Priority Distribution", rows.Select(r => r.Priority))]
        };

        var filterLabel = $"CreatedAt (UTC, inclusive dates) | From: {filter.From?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Any"} | To: {filter.To?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "Any"} | Technician: {(filter.TechnicianId.HasValue ? Label(technicians[0].FullName) : "Any")} | Priority: {priority ?? "Any"} | Status: {status ?? "Any"} | Category: {Label(string.IsNullOrEmpty(category) ? "Any" : category)}";
        return new ReportDocument(filter.Type, title, now, filterLabel + $" | Department: {Label(departmentName)}", rows.Length,
            [new("Summary", [new("Metric", Width: 3), new("Value")], overview.ToArray()), ..tables]);
    }

    private static ReportTable Distribution(string name, IEnumerable<string> labels)
    {
        var rows = labels.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
            .Select(g => new object?[] { Label(g.Key), g.Count() }).ToArray();
        return new(name, [new("Group", Width: 3), new("Incidents")], rows, 1, ["Total", rows.Sum(r => (int)r[1]!)]);
    }

    private static IncidentMetrics Metrics(IEnumerable<Incident> rows)
    {
        var metrics = new IncidentMetrics();
        foreach (var row in rows) metrics.Add(row.Status, row.Priority, row.Created, row.Resolved);
        return metrics;
    }

    private static DateTime? AsUtc(DateTime? value) => value is DateTime date ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : null;

    private static string? ValidateChoice(string? value, string[] choices, string field)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return choices.FirstOrDefault(c => c.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new ReportInputException($"Invalid {field}.");
    }

    private static void CheckSize(int count)
    {
        if (count > MaxRecords)
            throw new ReportInputException($"The report exceeds the {MaxRecords.ToString("N0", CultureInfo.InvariantCulture)}-record processing limit. Narrow the date range, technician, or category and try again.");
    }

    private static string Label(string value)
    {
        // Bound layout work and remove nonprinting characters from untrusted text.
        var result = new StringBuilder();
        var count = 0;
        foreach (var character in value.EnumerateRunes())
        {
            if (count++ == 200) { result.Append('…'); break; }
            if (Rune.GetUnicodeCategory(character) is UnicodeCategory.Control or UnicodeCategory.Format)
                result.Append(' ');
            else
                result.Append(character.ToString());
        }
        return result.ToString();
    }

    private sealed record Incident(int Id, string Title, string Status, string Priority, string Category, int? AssignedToId,
        string Assignee, DateTime Created, DateTime? Resolved, int? Target, string Department);
}
