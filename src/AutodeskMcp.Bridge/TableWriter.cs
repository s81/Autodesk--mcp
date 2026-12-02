using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace AutodeskMcp.Bridge;

/// <summary>
/// Writes rows of displayed text (a schedule) as CSV or as a minimal XLSX workbook. Hand-written because the
/// add-ins ship no third-party assemblies into Revit.
/// </summary>
public static class TableWriter
{
    /// <summary>UTF-8 with BOM and CRLF line ends, so Excel reads non-Latin text correctly.</summary>
    public static void WriteCsv(string path, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        using var writer = new StreamWriter(path, false, new UTF8Encoding(true));
        foreach (var row in rows)
        {
            writer.Write(string.Join(",", row.Select(CsvField)));
            writer.Write("\r\n");
        }
    }

    private static string CsvField(string value)
    {
        string s = value ?? "";
        // Spreadsheet programs run cells that look like formulas. Model text must stay text, but ordinary
        // values such as "-5 mm" must not change.
        if (s.Length > 0 && (s[0] is '=' or '@' or '\t' or '\r' ||
                             (s[0] is '+' or '-' && s.IndexOfAny(new[] { '=', '(', '|', '!' }) >= 0)))
            s = "'" + s;
        return s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }

    // Plain numbers only: no leading zeros ("007" is a mark, not seven).
    private static readonly Regex PlainNumber = new(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?\z", RegexOptions.CultureInvariant);

    /// <summary>One sheet. Plain numbers become numeric cells; everything else is an inline string (never a formula).</summary>
    public static void WriteXlsx(string path, string sheetName, IReadOnlyList<IReadOnlyList<string>> rows)
    {
        const int maxRows = 1_048_576, maxColumns = 16_384;
        if (rows.Count > maxRows || rows.Any(r => r.Count > maxColumns))
            throw new BridgeException("The table is too large for an XLSX sheet; export it as CSV.");

        using var file = new FileStream(path, FileMode.CreateNew);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);

        Part(zip, "[Content_Types].xml",
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
            "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
            "</Types>");
        Part(zip, "_rels/.rels",
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>");
        Part(zip, "xl/workbook.xml",
            "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
            "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
            $"<sheets><sheet name=\"{Xml(SheetName(sheetName))}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
        Part(zip, "xl/_rels/workbook.xml.rels",
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
            "</Relationships>");

        var sheet = new StringBuilder("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        for (int r = 0; r < rows.Count; r++)
        {
            sheet.Append("<row r=\"").Append(r + 1).Append("\">");
            for (int c = 0; c < rows[r].Count; c++)
            {
                string value = rows[r][c] ?? "";
                if (value.Length == 0) continue;
                string reference = Column(c) + (r + 1).ToString(CultureInfo.InvariantCulture);
                // Longer numbers would lose digits as a double.
                if (value.Length <= 15 && PlainNumber.IsMatch(value))
                    sheet.Append("<c r=\"").Append(reference).Append("\"><v>").Append(value).Append("</v></c>");
                else
                    sheet.Append("<c r=\"").Append(reference).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                        .Append(Xml(value.Length > 32_767 ? value.Substring(0, 32_767) : value))
                        .Append("</t></is></c>");
            }
            sheet.Append("</row>");
        }
        Part(zip, "xl/worksheets/sheet1.xml", sheet.Append("</sheetData></worksheet>").ToString());
    }

    private static void Part(ZipArchive zip, string name, string xml)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        writer.Write(xml);
    }

    private static string Column(int index)
    {
        string name = "";
        for (int n = index + 1; n > 0; n = (n - 1) / 26) name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    private static string SheetName(string name)
    {
        var sb = new StringBuilder();
        foreach (char c in name) sb.Append(c < 32 || "[]:*?/\\".IndexOf(c) >= 0 ? '_' : c);
        string s = sb.ToString();
        if (s.Length > 31) s = s.Substring(0, 31);
        s = s.Trim().Trim('\'');
        return s.Length == 0 ? "Sheet1" : s;
    }

    /// <summary>Escapes markup and drops characters XML 1.0 cannot hold.</summary>
    private static string Xml(string value)
    {
        var sb = new StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
            {
                sb.Append(c).Append(value[++i]);
                continue;
            }
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\r': sb.Append("&#13;"); break;
                case '\t' or '\n': sb.Append(c); break;
                default:
                    if (c >= 32 && !char.IsSurrogate(c) && c != '￾' && c != '￿') sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }
}
