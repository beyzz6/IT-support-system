using System.Globalization;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ITSupportAPI.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[EnableRateLimiting("reports")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/[controller]")]
public sealed class ReportsController(ReportService reports, ExcelReportService excel, PdfReportService pdf) : ControllerBase
{
    [HttpGet("options")]
    public Task<IActionResult> Options(CancellationToken cancellationToken) =>
        Handle(async () => Ok(await reports.OptionsAsync(cancellationToken)));

    [HttpGet("preview")]
    public Task<IActionResult> Preview([FromQuery] ReportFilters filters, CancellationToken cancellationToken) =>
        Handle(async () =>
        {
            var report = await reports.BuildAsync(filters, cancellationToken);
            return Ok(new
            {
                report.Title, report.GeneratedAtUtc, report.Filters, report.RecordCount,
                Tables = report.Tables.Select(table => new
                {
                    table.Title, table.Columns, table.ChartColumn, table.Total,
                    RowCount = table.Rows.Length, Rows = table.Rows.Take(ReportService.PreviewRows)
                })
            });
        });

    [HttpGet("export/excel")]
    public Task<IActionResult> Excel([FromQuery] ReportFilters filters, CancellationToken cancellationToken) =>
        Export(filters, "xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", excel.Render, cancellationToken);

    [HttpGet("export/pdf")]
    public Task<IActionResult> Pdf([FromQuery] ReportFilters filters, CancellationToken cancellationToken) =>
        Export(filters, "pdf", "application/pdf", pdf.Render, cancellationToken);

    private Task<IActionResult> Export(ReportFilters filters, string extension, string mime,
        Func<ReportDocument, CancellationToken, byte[]> render, CancellationToken cancellationToken) => Handle(async () =>
    {
        var report = await reports.BuildAsync(filters, cancellationToken);
        var payload = render(report, cancellationToken);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var stamp = report.GeneratedAtUtc.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return File(payload, mime, $"{report.Type}-{stamp}Z.{extension}");
    });

    private async Task<IActionResult> Handle(Func<Task<IActionResult>> action)
    {
        try { return await action(); }
        catch (ReportInputException ex) { return BadRequest(new { message = ex.Message }); }
    }
}
