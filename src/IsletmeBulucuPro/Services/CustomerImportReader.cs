using System.IO;
using ClosedXML.Excel;
using Microsoft.VisualBasic.FileIO;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// Reads files written by CustomerExportService (or any CSV/XLSX with the same Turkish headers).
public static class CustomerImportReader
{
    private static readonly string[] Headers = ["İşletme", "Telefon", "Sektör", "İlçe", "Adres", "Web sitesi", "Durum", "Notlar", "Etiketler"];

    public static IReadOnlyList<Customer> Read(string path)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var rows = extension switch
        {
            ".csv" => ReadCsv(path),
            ".xlsx" => ReadXlsx(path),
            _ => throw new InvalidDataException("Yalnızca CSV veya XLSX dosyası içe aktarılabilir.")
        };
        if (rows.Count == 0) return [];
        var header = rows[0].Select(x => x.Trim().TrimStart('\uFEFF')).ToArray();
        var index = Headers.ToDictionary(h => h, h => Array.FindIndex(header, x => string.Equals(x, h, StringComparison.OrdinalIgnoreCase)));
        if (index["İşletme"] < 0) throw new InvalidDataException("Dosyada \"İşletme\" başlığı bulunamadı.");
        var result = new List<Customer>();
        foreach (var row in rows.Skip(1))
        {
            string Get(string name) => index[name] >= 0 && index[name] < row.Count ? Clean(row[index[name]]) : "";
            var name = Get("İşletme");
            if (name.Length == 0 || IsAttributionFooter(name)) continue;
            result.Add(new Customer
            {
                Name = name, Phone = Get("Telefon"), Sector = Get("Sektör"), District = Get("İlçe"), Address = Get("Adres"),
                Website = Get("Web sitesi"), Notes = Get("Notlar"), Tags = Get("Etiketler"),
                Status = Enum.TryParse<CustomerStatus>(Get("Durum"), true, out var status) ? status : CustomerStatus.Yeni,
                SourceId = "import", CanExport = true
            });
        }
        return result;
    }

    // Exported files end with an attribution line in the first column; it is not a customer.
    private static bool IsAttributionFooter(string value) =>
        value.StartsWith("Kaynak atfı:", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("OpenStreetMap verileri ©", StringComparison.OrdinalIgnoreCase);

    // Undo the formula-injection guard the exporter adds.
    private static string Clean(string value)
    {
        value = value.Trim();
        return value.Length > 1 && value[0] == '\'' && "=+-@".Contains(value[1]) ? value[1..] : value;
    }

    private static List<List<string>> ReadCsv(string path)
    {
        var firstLine = File.ReadLines(path).FirstOrDefault() ?? "";
        var delimiter = firstLine.Count(c => c == ';') >= firstLine.Count(c => c == ',') ? ";" : ",";
        using var parser = new TextFieldParser(path, System.Text.Encoding.UTF8) { HasFieldsEnclosedInQuotes = true };
        parser.SetDelimiters(delimiter);
        var rows = new List<List<string>>();
        while (!parser.EndOfData)
        {
            try { rows.Add((parser.ReadFields() ?? []).ToList()); }
            catch (MalformedLineException) { rows.Add([]); }
        }
        return rows;
    }

    private static List<List<string>> ReadXlsx(string path)
    {
        using var workbook = new XLWorkbook(path);
        var sheet = workbook.Worksheet(1);
        var last = sheet.LastRowUsed()?.RowNumber() ?? 0;
        var columns = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var rows = new List<List<string>>();
        for (var r = 1; r <= last; r++)
            rows.Add(Enumerable.Range(1, columns).Select(c => sheet.Cell(r, c).GetString()).ToList());
        return rows;
    }
}
