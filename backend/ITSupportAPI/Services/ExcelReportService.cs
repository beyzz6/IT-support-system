using ClosedXML.Excel;

namespace ITSupportAPI.Services;

public sealed class ExcelReportService
{
    private const int Header = 6;
    private static readonly XLColor Navy = XLColor.FromHtml("#193453");
    private static readonly XLColor Pale = XLColor.FromHtml("#E6F1FA");

    public byte[] Render(ReportDocument report, CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();
        foreach (var table in report.Tables)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sheet = workbook.AddWorksheet(table.Title);
            sheet.Style.Font.FontName = "Arial";
            var width = table.Columns.Length;
            Banner(1, "IT Support System", Navy, XLColor.White);
            Banner(2, report.Title, Pale, Navy);
            Banner(3, report.Filters, XLColor.White, Navy);
            sheet.Row(3).Style.Alignment.WrapText = true;
            sheet.Row(3).Height = 60;
            sheet.Cell(4, 1).Value = "Generated (UTC)";
            SetCell(sheet.Cell(4, 2), report.GeneratedAtUtc, "date");
            for (var col = 0; col < width; col++)
                sheet.Cell(Header, col + 1).Value = table.Columns[col].Label;
            StyleBand(sheet.Range(Header, 1, Header, width), Navy, XLColor.White);
            var row = Header;
            foreach (var values in table.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteRow(++row, values);
                if (row % 2 == 0) sheet.Range(row, 1, row, width).Style.Fill.BackgroundColor = XLColor.FromHtml("#F0F5FA");
                for (var col = 0; col < values.Length; col++)
                    if (values[col] is string value && ColorFor(value) is { } color)
                        sheet.Cell(row, col + 1).Style.Fill.BackgroundColor = color;
            }
            if (row > Header)
            {
                sheet.Range(Header, 1, row, width).SetAutoFilter();
                if (table.ChartColumn is { } chart)
                    sheet.Range(Header + 1, chart + 1, row, chart + 1)
                        .AddConditionalFormat().DataBar(XLColor.FromHtml("#72B5E8"), false)
                        .Minimum(XLCFContentType.Number, "0").HighestValue();
            }
            if (table.Total is { } total)
            {
                WriteRow(++row, total);
                StyleBand(sheet.Range(row, 1, row, width), Pale, Navy);
            }
            sheet.SheetView.FreezeRows(Header);
            for (var col = 1; col <= width; col++)
            {
                var column = sheet.Column(col);
                column.AdjustToContents(Header, Math.Min(row, Header + 60), 18, 55);
                if (col == 1 && width == 2) column.Width = Math.Max(column.Width, 27);
                if (table.Columns[col - 1].Unit == "date") column.Width = Math.Max(column.Width, 23);
            }
            if (row > Header)
            {
                var body = sheet.Range(Header + 1, 1, row, width);
                body.Style.Alignment.WrapText = true;
                body.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                sheet.Rows(Header + 1, row).AdjustToContents();
                for (var index = 0; index < table.Rows.Length; index++)
                {
                    var lines = table.Rows[index].Select((value, col) => value is string content
                        ? Math.Ceiling(content.Length / Math.Max(1, sheet.Column(col + 1).Width * 0.7)) : 1).Max();
                    var dataRow = sheet.Row(Header + 1 + index);
                    if (lines > 1) dataRow.Height = Math.Max(dataRow.Height, 15 * lines);
                }
            }

            void Banner(int index, string content, XLColor background, XLColor foreground)
            {
                var range = sheet.Range(index, 1, index, width).Merge();
                SetCell(range.FirstCell(), content, null);
                StyleBand(range, background, foreground);
            }
            void WriteRow(int index, object?[] values)
            {
                for (var col = 0; col < values.Length; col++)
                {
                    var unit = table.Title == "Summary" && col == 1 && values[0] is string label && label.EndsWith("(%)", StringComparison.Ordinal)
                        ? "%" : table.Columns[col].Unit;
                    SetCell(sheet.Cell(index, col + 1), values[col], unit);
                }
            }
        }
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetCell(IXLCell cell, object? value, string? unit)
    {
        switch (value)
        {
            case DateTime date when date.Year >= 1900:
                cell.Value = date;
                cell.Style.NumberFormat.Format = "yyyy-mm-dd hh:mm";
                break;
            case int count:
                cell.Value = count;
                cell.Style.NumberFormat.Format = "#,##0";
                break;
            case double number:
                cell.Value = unit == "%" ? number / 100 : number;
                cell.Style.NumberFormat.Format = unit == "%" ? "0.0%" : "0.##";
                break;
            default:
                cell.SetValue(value?.ToString() ?? "N/A");
                break;
        }
    }

    private static void StyleBand(IXLRange range, XLColor fill, XLColor font)
    {
        range.Style.Fill.BackgroundColor = fill;
        range.Style.Font.FontColor = font;
        range.Style.Font.Bold = true;
    }

    private static XLColor? ColorFor(string value) => value switch
    {
        "P1 - Critical" or "Breached" or "SLA Missed" => XLColor.FromHtml("#FADBD8"),
        "P2 - High" or "At Risk" or "Pending" => XLColor.FromHtml("#FCEAC2"),
        "P3 - Medium" or "In Progress" => XLColor.FromHtml("#DDEFFA"),
        "P4 - Low" or "Resolved" or "Closed" or "Within SLA" or "SLA Met" => XLColor.FromHtml("#DCEFE2"),
        _ => null
    };
}
