using System.Globalization;
using System.Text;
using SIMS.Application.Reporting;
using SIMS.Web.Localization;

namespace SIMS.Web.Reporting;

internal static class AcademicReportPdf
{
    public static byte[] Write(AcademicReport report)
    {
        var lines = new List<string>();
        AppendRows(lines, "Summary", [report.Total with { Name = UiText.T(report.Total.Name) }]);
        AppendRows(lines, "Faculties", report.Faculties);
        AppendRows(lines, "Administrative Classes", report.Classes);
        var pages = lines.Chunk(43).ToArray();

        using var output = new MemoryStream();
        var offsets = new List<long> { 0 };

        void Append(string value) => output.Write(Encoding.ASCII.GetBytes(value));
        void AddObject(string content)
        {
            var objectId = offsets.Count;
            offsets.Add(output.Position);
            Append($"{objectId} 0 obj\n{content}\nendobj\n");
        }

        Append("%PDF-1.4\n");
        AddObject("<< /Type /Catalog /Pages 2 0 R >>");
        var pageReferences = string.Join(" ", Enumerable.Range(0, pages.Length).Select(index => $"{4 + index * 2} 0 R"));
        AddObject($"<< /Type /Pages /Count {pages.Length} /Kids [{pageReferences}] >>");
        AddObject("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");

        for (var index = 0; index < pages.Length; index++)
        {
            var streamId = offsets.Count + 1;
            AddObject($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {streamId} 0 R >>");
            var content = new StringBuilder();
            AddText(content, $"SIMS | {UiText.T("Academic Reports")}", 18, 794);
            AddText(content, UiText.T("Averages use published component scores on a 0–10 scale."), 9, 770);
            var y = 741;
            foreach (var line in pages[index])
            {
                AddText(content, line, 10, y);
                y -= 15;
            }
            AddText(content, $"{index + 1} / {pages.Length}", 9, 40);
            AddObject($"<< /Length {content.Length} >>\nstream\n{content}endstream");
        }

        var crossReferenceOffset = output.Position;
        Append($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach (var offset in offsets.Skip(1))
        {
            Append($"{offset:D10} 00000 n \n");
        }
        Append($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{crossReferenceOffset}\n%%EOF\n");
        return output.ToArray();
    }

    private static void AppendRows(List<string> lines, string title, IReadOnlyList<AcademicReportRow> rows)
    {
        lines.Add(UiText.T(title));
        if (rows.Count == 0)
        {
            lines.Add(UiText.T("No data available."));
        }
        foreach (var row in rows)
        {
            var name = row.Faculty is null ? row.Name : $"{row.Name} ({row.Faculty})";
            lines.AddRange(Wrap(name));
            var average = row.AverageScore?.ToString("0.00", CultureInfo.CurrentUICulture) ?? "-";
            lines.Add($"  {UiText.T("Students")}: {row.StudentCount}   |   {UiText.T("Published scores")}: {row.PublishedScoreCount}   |   {UiText.T("Average score")}: {average}");
        }
        lines.Add(string.Empty);
    }

    private static IEnumerable<string> Wrap(string text)
    {
        // Keep the longest supported line within the page at 10 pt, even with wide glyphs.
        const int maxLength = 54;
        var remaining = ToAscii(text).Trim();
        while (remaining.Length > maxLength)
        {
            var split = remaining.LastIndexOf(' ', maxLength);
            if (split <= 0)
            {
                split = maxLength;
            }
            yield return remaining[..split];
            remaining = remaining[split..].TrimStart();
        }
        yield return remaining;
    }

    private static void AddText(StringBuilder content, string text, int size, int y)
    {
        var escaped = ToAscii(text).Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
        content.Append($"BT /F1 {size} Tf 44 {y} Td ({escaped}) Tj ET\n");
    }

    private static string ToAscii(string text)
    {
        var ascii = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            ascii.Append(character switch
            {
                'đ' => 'd',
                'Đ' => 'D',
                '–' or '—' => '-',
                '\r' or '\n' or '\t' => ' ',
                >= ' ' and <= '~' => character,
                _ => '?'
            });
        }
        return ascii.ToString();
    }
}
