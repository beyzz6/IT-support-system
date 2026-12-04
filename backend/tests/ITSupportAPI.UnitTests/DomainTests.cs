using System.Security.Cryptography;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Http;

namespace ITSupportAPI.UnitTests;

public class DomainTests
{
    private static readonly DateTime Start = new(2026, 1, 2, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(2.99, SlaService.Within)]
    [InlineData(3, SlaService.AtRisk)]
    [InlineData(4, SlaService.AtRisk)]
    [InlineData(4.01, SlaService.Breached)]
    public void Open_sla_respects_risk_and_deadline(double hours, string expected) =>
        Assert.Equal(expected, SlaService.Evaluate(Start, null, "New", 4, Start.AddHours(hours)).Status);

    [Theory]
    [InlineData(4, SlaService.Met)]
    [InlineData(4.01, SlaService.Missed)]
    public void Resolution_at_deadline_counts_as_met(double hours, string expected) =>
        Assert.Equal(expected, SlaService.Evaluate(Start, Start.AddHours(hours), "Resolved", 4, Start.AddHours(6)).Status);

    [Fact]
    public void Unknown_duration_and_no_measurable_sla_have_no_rate()
    {
        Assert.Equal(SlaService.Unknown, SlaService.Evaluate(Start, null, "Closed", 4, Start.AddHours(6)).Status);
        Assert.Equal(SlaService.Unknown, SlaService.Evaluate(Start, Start.AddHours(-1), "Resolved", 4, Start).Status);
        Assert.Null(SlaService.ComplianceRate(0, 0));
        Assert.Equal(66.7, SlaService.ComplianceRate(2, 1));
    }

    [Fact]
    public void Sla_report_rate_excludes_open_and_unmeasurable_incidents()
    {
        var met = new Ticket { CreatedAt = Start, SlaTargetHours = 4, Status = "New" };
        met.ChangeStatus("Resolved", Start.AddHours(4));
        var missed = new Ticket { CreatedAt = Start, SlaTargetHours = 4, Status = "New" };
        missed.ChangeStatus("Resolved", Start.AddHours(4).AddTicks(1));
        var open = new Ticket { CreatedAt = Start, SlaTargetHours = 4, Status = "New" };
        var unknown = new Ticket { CreatedAt = Start, SlaTargetHours = 4, Status = "Closed" };

        Assert.Equal(50, SlaService.ComplianceRate([met, missed, open, unknown], Start.AddHours(12)));
        Assert.Null(SlaService.ComplianceRate([open, unknown], Start.AddHours(12)));
    }

    [Fact]
    public void Reopening_clears_resolution_and_preserves_assigned_sla()
    {
        var ticket = new Ticket { CreatedAt = Start, Status = "New", SlaTargetHours = 4, Priority = "P1 - Critical" };
        ticket.ChangeStatus("Resolved", Start.AddHours(2));
        ticket.ChangeStatus("Closed", Start.AddHours(3));
        Assert.Equal(Start.AddHours(2), ticket.ResolvedAt);
        ticket.ChangeStatus("In Progress", Start.AddHours(4));
        Assert.Null(ticket.ResolvedAt);
        ticket.Priority = "P4 - Low";
        Assert.Equal(4, ticket.SlaTargetHours);
        ticket.ChangeStatus("Resolved", Start.AddHours(5));
        Assert.Equal(Start.AddHours(5), ticket.ResolvedAt);
    }

    [Fact]
    public void Direct_closure_does_not_invent_a_resolution_timestamp()
    {
        var ticket = new Ticket { Status = "New" };
        ticket.ChangeStatus("Closed", Start);
        Assert.Null(ticket.ResolvedAt);
    }

    [Theory]
    [InlineData(" Bekliyor ", "New")]
    [InlineData("Devam Ediyor", "In Progress")]
    [InlineData("Tamamlandı", "Resolved")]
    [InlineData("Kapalı", "Closed")]
    public void Legacy_status_is_normalized(string input, string expected) => Assert.Equal(expected, Ticket.NormalizeStatus(input));

    [Theory]
    [InlineData("Yüksek", "P1 - Critical", 4)]
    [InlineData("High", "P2 - High", 8)]
    [InlineData("Orta", "P3 - Medium", 24)]
    [InlineData("Düşük", "P4 - Low", 72)]
    public void Priority_and_sla_target_stay_consistent(string input, string expected, int hours)
    {
        Assert.Equal(expected, Ticket.NormalizePriority(input));
        Assert.Equal(hours, SlaService.TargetHours(input));
    }

    [Fact]
    public void Incident_metrics_ignore_unknown_resolution_and_weight_team_totals()
    {
        var team = new IncidentMetrics();
        var group = new IncidentMetrics();
        team.Add("Resolved", "P1", Start, Start.AddHours(2));
        team.Add("Closed", "Low", Start, null);
        group.Add("New", "Critical", Start, null);
        group.Add("Resolved", "Low", Start, Start.AddHours(6));
        team.Merge(group);
        Assert.Equal(4, team.TotalAssigned);
        Assert.Equal(1, team.OpenCriticalIncidents);
        Assert.Equal(3, team.ResolvedIncidents);
        Assert.Equal(75, team.ResolutionRate);
        Assert.Equal(4, team.AverageResolutionHours);
    }

    [Theory]
    [InlineData(" Operations ", "Operations")]
    [InlineData(" ", null)]
    [InlineData("Line\nBreak", null)]
    public void Department_names_are_validated_before_storage(string name, string? expected) =>
        Assert.Equal(expected, Department.ValidateName(name));

    [Theory]
    [InlineData("notes.txt", "text/plain")]
    [InlineData("incident.log", "application/octet-stream")]
    public async Task Attachment_validator_accepts_utf8_text(string name, string contentType)
    {
        using var bytes = new MemoryStream("SLA kayıtları"u8.ToArray());
        var file = new FormFile(bytes, 0, bytes.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = contentType };
        Assert.Equal("text/plain", AttachmentContent.Describe(file).Type);
        await AttachmentContent.CheckAsync(bytes, "text/plain", default);
    }

    [Fact]
    public async Task Attachment_validator_rejects_content_that_does_not_match_type()
    {
        using var bytes = new MemoryStream("ordinary text"u8.ToArray());
        await Assert.ThrowsAsync<AttachmentValidationException>(() => AttachmentContent.CheckAsync(bytes, "application/pdf", default));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Server=localhost;Database=ITSupportDB;Integrated Security=True")]
    [InlineData("Server=localhost;Integrated Security=True")]
    [InlineData("Server=localhost;Database=ITSupport_Test_invalid;Integrated Security=True")]
    public void Test_connection_fails_closed(string? connection) =>
        Assert.Throws<InvalidOperationException>(() => TestIsolation.Parse(connection));

    [Fact]
    public void Test_catalog_and_storage_are_bound_to_the_same_identity()
    {
        var isolation = TestIsolation.Parse("Server=localhost;Database=ITSupport_Test_0123456789abcdef0123456789abcdef;Integrated Security=True");
        Assert.Equal(isolation.Catalog, Path.GetFileName(isolation.StoragePath));
        Assert.StartsWith(Path.GetTempPath(), isolation.StoragePath);
    }

    [Fact]
    public void Jwt_settings_reject_missing_and_weak_keys()
    {
        Assert.Throws<InvalidOperationException>(() => JwtSettings.Create("issuer", "audience", null));
        Assert.Throws<InvalidOperationException>(() => JwtSettings.Create("issuer", "audience", Convert.ToBase64String(new byte[32])));
        Assert.Equal(384, JwtSettings.Create("issuer", "audience",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))).SigningKey.KeySize);
    }

    [Fact]
    public async Task Uploads_fail_closed_without_production_scanner()
    {
        var environment = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Production" };
        var scanner = new AttachmentScanner(environment, new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        using var bytes = new MemoryStream("fixture"u8.ToArray());
        await Assert.ThrowsAsync<AttachmentScanUnavailableException>(() => scanner.ScanAsync(bytes, default));
    }
}
