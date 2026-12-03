using System.Globalization;
using System.Text;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using PdfSharp.Drawing;

namespace ITSupportAPI.Services;

public sealed class PdfReportService(IConfiguration configuration)
{
    private const string Typeface = "IT Support Report";
    private static readonly Color Navy = Color.FromRgb(25, 52, 83);
    private static readonly Color Pale = Color.FromRgb(230, 241, 250);
    private readonly Lazy<bool> fonts = new(() =>
    {
        GlobalFontSettings.FontResolver = new ReportFontResolver(configuration["Reports:FontDirectory"]);
        MigraDoc.PredefinedFontsAndChars.ErrorFontName = Typeface;
        return true;
    });

    public byte[] Render(ReportDocument report, CancellationToken cancellationToken)
    {
        _ = fonts.Value;
        var document = new Document();
        using var measure = XGraphics.CreateMeasureContext(new XSize(840, 595), XGraphicsUnit.Point, XPageDirection.Downwards);
        var regular = new XFont(Typeface, 9, XFontStyleEx.Regular);
        var bold = new XFont(Typeface, 9, XFontStyleEx.Bold);
        document.Info.Title = report.Title;
        document.Info.Author = "IT Support System";
        document.Styles[StyleNames.Normal]!.Font.Name = Typeface;
        document.Styles[StyleNames.Normal]!.Font.Size = 9;
        document.Styles[StyleNames.Heading1]!.Font.Color = Navy;
        document.Styles[StyleNames.Heading1]!.Font.Size = 18;
        document.Styles[StyleNames.Heading1]!.Font.Bold = true;
        document.Styles[StyleNames.Heading2]!.Font.Color = Navy;
        document.Styles[StyleNames.Heading2]!.Font.Size = 12;
        document.Styles[StyleNames.Heading2]!.Font.Bold = true;
        var section = document.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = Orientation.Landscape;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.4);
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.8);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.HeaderDistance = Unit.FromCentimeter(0.8);
        section.PageSetup.FooterDistance = Unit.FromCentimeter(0.65);

        var top = section.Headers.Primary.AddParagraph("IT Support System");
        top.Format.Font.Bold = true;
        top.Format.Font.Color = Navy;
        var bottom = section.Footers.Primary.AddParagraph("Page ");
        bottom.Format.Alignment = ParagraphAlignment.Right;
        bottom.AddPageField();
        bottom.AddText(" / ");
        bottom.AddNumPagesField();

        section.AddParagraph(report.Title, StyleNames.Heading1);
        section.AddParagraph($"Generated (UTC): {report.GeneratedAtUtc:yyyy-MM-dd HH:mm:ss}");
        var filters = section.AddParagraph();
        filters.Format.SpaceAfter = 10;
        foreach (var line in BreakText(report.Filters, measure, regular, Unit.FromCentimeter(26).Point))
        {
            if (filters.Elements.Count > 0) filters.AddLineBreak();
            filters.AddText(line);
        }
        foreach (var data in report.Tables)
        {
            cancellationToken.ThrowIfCancellationRequested();
            section.AddParagraph(data.Title, StyleNames.Heading2).Format.KeepWithNext = true;
            if (data.ChartColumn is { } chart) AddChart(section, data, chart, measure, regular);
            if (data.Rows.Length == 0) section.AddParagraph("No matching records.").Format.SpaceAfter = 6;
            AddTable(section, data, measure, regular, bold, cancellationToken);
        }
        cancellationToken.ThrowIfCancellationRequested();
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var stream = new MemoryStream();
        renderer.PdfDocument.Save(stream, false);
        return stream.ToArray();
    }

    private static void AddTable(Section section, ReportTable data, XGraphics measure, XFont regular, XFont bold,
        CancellationToken cancellationToken)
    {
        const double available = 26.5;
        var table = section.AddTable();
        table.Borders.Width = 0.35;
        table.Borders.Color = Color.FromRgb(201, 213, 225);
        var totalWeight = data.Columns.Sum(c => c.Width);
        foreach (var column in data.Columns)
            table.AddColumn(Unit.FromCentimeter(available * column.Width / totalWeight));

        Write(data.Columns.Select(c => (object?)c.Label).ToArray(), header: true);
        foreach (var row in data.Rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Write(row);
        }
        if (data.Total is { } total) Write(total, footer: true);
        section.AddParagraph().Format.SpaceAfter = 3;

        void Write(object?[] values, bool header = false, bool footer = false)
        {
            var row = table.AddRow();
            row.HeadingFormat = header;
            row.TopPadding = 3;
            row.BottomPadding = 3;
            if (header) row.Shading.Color = Navy;
            else if (footer || table.Rows.Count % 2 == 0) row.Shading.Color = Pale;
            for (var i = 0; i < values.Length; i++)
            {
                var p = row.Cells[i].AddParagraph();
                if (header) p.Format.Font.Color = Colors.White;
                p.Format.Font.Bold = header || footer;
                var text = Display(values[i], header ? null : data.Columns[i].Unit);
                var columnWidth = available * data.Columns[i].Width / totalWeight;
                var font = header || footer ? bold : regular;
                foreach (var part in BreakText(text, measure, font, Unit.FromCentimeter(columnWidth).Point - 12))
                {
                    if (p.Elements.Count > 0) p.AddLineBreak();
                    p.AddText(part);
                }
            }
        }
    }

    private static IEnumerable<string> BreakText(string text, XGraphics measure, XFont font, double width)
    {
        if (measure.MeasureString(text, font).Width <= width)
        {
            yield return text;
            yield break;
        }

        var current = new StringBuilder();
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            current.Append(elements.GetTextElement());
            var line = current.ToString();
            if (measure.MeasureString(line, font).Width <= width || current.Length == elements.GetTextElement().Length) continue;
            var split = line.LastIndexOf(' ');
            if (split <= 0) split = line.Length - elements.GetTextElement().Length;
            yield return line[..split].TrimEnd();
            current.Clear();
            current.Append(line[split..].TrimStart());
        }
        if (current.Length > 0) yield return current.ToString();
    }

    private static void AddChart(Section section, ReportTable data, int index, XGraphics measure, XFont font)
    {
        var rows = data.Rows.OrderByDescending(r => (int)r[index]!).Take(8).ToArray();
        if (rows.Length == 0 || (int)rows[0][index]! == 0) return;
        var max = (int)rows[0][index]!;
        var chart = section.AddTable();
        chart.AddColumn(Unit.FromCentimeter(8.4));
        for (var i = 0; i < 14; i++) chart.AddColumn(Unit.FromCentimeter(1.1));
        chart.AddColumn(Unit.FromCentimeter(2));
        foreach (var values in rows)
        {
            var value = (int)values[index]!;
            var row = chart.AddRow();
            var label = row.Cells[0].AddParagraph();
            foreach (var part in BreakText(values[0]?.ToString() ?? "N/A", measure, font, Unit.FromCentimeter(8.4).Point - 12))
            {
                if (label.Elements.Count > 0) label.AddLineBreak();
                label.AddText(part);
            }
            var filled = value == 0 ? 0 : Math.Max(1, (int)Math.Round(value * 14.0 / max));
            for (var i = 1; i <= filled; i++) row.Cells[i].Shading.Color = Color.FromRgb(114, 181, 232);
            row.Cells[15].AddParagraph(value.ToString(CultureInfo.InvariantCulture));
        }
        chart.Rows[0].KeepWith = rows.Length - 1;
        section.AddParagraph(data.Rows.Length > rows.Length ? "Largest 8 groups shown. Full counts are listed below." : "")
            .Format.SpaceAfter = 5;
    }

    private static string Display(object? value, string? unit) => value switch
    {
        null => "N/A",
        DateTime date => date.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        double number => number.ToString("0.##", CultureInfo.InvariantCulture) + (unit == "%" ? "%" : unit == "h" ? " h" : ""),
        int count => count.ToString(CultureInfo.InvariantCulture) + (unit == "h" ? " h" : ""),
        _ => value.ToString() ?? "N/A"
    };

    private sealed class ReportFontResolver : IFontResolver
    {
        private readonly string regular;
        private readonly string bold;
        public ReportFontResolver(string? configured)
        {
            var paths = configured is { Length: > 0 } ? new[] { configured } : new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
                "/usr/share/fonts/truetype/liberation2", "/usr/share/fonts/truetype/liberation"
            };
            foreach (var path in paths.Where(p => !string.IsNullOrEmpty(p)))
            foreach (var pair in new[] { ("arial.ttf", "arialbd.ttf"), ("LiberationSans-Regular.ttf", "LiberationSans-Bold.ttf") })
            {
                var first = Path.Combine(path, pair.Item1);
                var second = Path.Combine(path, pair.Item2);
                if (!File.Exists(first) || !File.Exists(second)) continue;
                regular = first;
                bold = second;
                return;
            }
            throw new InvalidOperationException("Report fonts are unavailable.");
        }
        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) =>
            new(isBold ? "ReportBold" : "ReportRegular");
        public byte[] GetFont(string faceName) => File.ReadAllBytes(faceName == "ReportBold" ? bold : regular);
    }
}
