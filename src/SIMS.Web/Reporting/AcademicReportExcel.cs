using System.Globalization;
using System.IO.Compression;
using System.Xml;
using SIMS.Application.Reporting;
using SIMS.Web.Localization;

namespace SIMS.Web.Reporting;

internal static class AcademicReportExcel
{
    private const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Relationships = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";

    public static byte[] Write(AcademicReport report)
    {
        var sheets = new (string Name, IReadOnlyList<AcademicReportRow> Rows)[]
        {
            (UiText.T("Summary"), [report.Total with { Name = UiText.T(report.Total.Name) }]),
            (UiText.T("Faculties"), report.Faculties),
            (UiText.T("Administrative Classes"), report.Classes)
        };

        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteXml(archive, "[Content_Types].xml", xml =>
            {
                xml.WriteStartElement("Types", ContentTypes);
                WriteElement(xml, ContentTypes, "Default", ("Extension", "rels"), ("ContentType", Relationships + "+xml"));
                WriteElement(xml, ContentTypes, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
                WriteElement(xml, ContentTypes, "Override", ("PartName", "/xl/workbook.xml"),
                    ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"));
                for (var index = 1; index <= sheets.Length; index++)
                {
                    WriteElement(xml, ContentTypes, "Override", ("PartName", $"/xl/worksheets/sheet{index}.xml"),
                        ("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"));
                }
                xml.WriteEndElement();
            });

            WriteXml(archive, "_rels/.rels", xml =>
            {
                xml.WriteStartElement("Relationships", Relationships);
                WriteElement(xml, Relationships, "Relationship", ("Id", "rId1"), ("Type", OfficeRelationships + "/officeDocument"),
                    ("Target", "xl/workbook.xml"));
                xml.WriteEndElement();
            });

            WriteXml(archive, "xl/workbook.xml", xml =>
            {
                xml.WriteStartElement("workbook", Spreadsheet);
                xml.WriteStartElement("sheets", Spreadsheet);
                for (var index = 1; index <= sheets.Length; index++)
                {
                    xml.WriteStartElement("sheet", Spreadsheet);
                    xml.WriteAttributeString("name", sheets[index - 1].Name);
                    xml.WriteAttributeString("sheetId", index.ToString(CultureInfo.InvariantCulture));
                    xml.WriteAttributeString("r", "id", OfficeRelationships, $"rId{index}");
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
                xml.WriteEndElement();
            });

            WriteXml(archive, "xl/_rels/workbook.xml.rels", xml =>
            {
                xml.WriteStartElement("Relationships", Relationships);
                for (var index = 1; index <= sheets.Length; index++)
                {
                    WriteElement(xml, Relationships, "Relationship", ("Id", $"rId{index}"), ("Type", OfficeRelationships + "/worksheet"),
                        ("Target", $"worksheets/sheet{index}.xml"));
                }
                xml.WriteEndElement();
            });

            for (var index = 0; index < sheets.Length; index++)
            {
                var sheet = sheets[index];
                WriteXml(archive, $"xl/worksheets/sheet{index + 1}.xml", xml => WriteSheet(xml, sheet.Rows));
            }
        }

        return output.ToArray();
    }

    private static void WriteSheet(XmlWriter xml, IReadOnlyList<AcademicReportRow> rows)
    {
        xml.WriteStartElement("worksheet", Spreadsheet);
        xml.WriteStartElement("cols", Spreadsheet);
        WriteElement(xml, Spreadsheet, "col", ("min", "1"), ("max", "2"), ("width", "34"), ("customWidth", "1"));
        WriteElement(xml, Spreadsheet, "col", ("min", "3"), ("max", "5"), ("width", "23"), ("customWidth", "1"));
        xml.WriteEndElement();
        xml.WriteStartElement("sheetData", Spreadsheet);
        xml.WriteStartElement("row", Spreadsheet);
        foreach (var header in new[] { "Name", "Faculty", "Students", "Published scores", "Average score (0–10)" })
        {
            WriteText(xml, UiText.T(header));
        }
        xml.WriteEndElement();

        foreach (var row in rows)
        {
            xml.WriteStartElement("row", Spreadsheet);
            WriteText(xml, row.Name);
            WriteText(xml, row.Faculty ?? string.Empty);
            WriteNumber(xml, row.StudentCount);
            WriteNumber(xml, row.PublishedScoreCount);
            WriteNumber(xml, row.AverageScore is decimal average ? Math.Round(average, 2) : null);
            xml.WriteEndElement();
        }
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteText(XmlWriter xml, string text)
    {
        xml.WriteStartElement("c", Spreadsheet);
        xml.WriteAttributeString("t", "inlineStr");
        xml.WriteStartElement("is", Spreadsheet);
        xml.WriteStartElement("t", Spreadsheet);
        xml.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
        xml.WriteString(text);
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteNumber(XmlWriter xml, decimal? value)
    {
        xml.WriteStartElement("c", Spreadsheet);
        if (value is decimal number)
        {
            xml.WriteElementString("v", Spreadsheet, number.ToString(CultureInfo.InvariantCulture));
        }
        xml.WriteEndElement();
    }

    private static void WriteElement(XmlWriter xml, string ns, string name, params (string Key, string Value)[] attributes)
    {
        xml.WriteStartElement(name, ns);
        foreach (var (key, value) in attributes)
        {
            xml.WriteAttributeString(key, value);
        }
        xml.WriteEndElement();
    }

    private static void WriteXml(ZipArchive archive, string path, Action<XmlWriter> write)
    {
        using var entry = archive.CreateEntry(path).Open();
        using var xml = XmlWriter.Create(entry);
        write(xml);
    }
}
