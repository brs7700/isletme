using System.IO;
using System.Text;
using ClosedXML.Excel;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

public sealed class CustomerExportService(CrmService crm)
{
    public async Task ExportCsvAsync(string path, CustomerFilter filter, CancellationToken token = default)
    {
        var customers = await crm.ListAsync(filter, token);
        await using var writer = new StreamWriter(path, false, new UTF8Encoding(true));
        await writer.WriteLineAsync("İşletme;Telefon;Sektör;İlçe;Adres;Web sitesi;Durum;Notlar;Kayıt tarihi;Kaynak;Etiketler");
        foreach (var customer in customers.Where(x => x.CanExport && x.SourceId != "google-places"))
        {
            token.ThrowIfCancellationRequested();
            var values = Values(customer).Select(Csv);
            await writer.WriteLineAsync(string.Join(';', values));
        }
        await writer.WriteLineAsync("Kaynak atfı: OpenStreetMap verileri © OpenStreetMap katkıda bulunanlar, ODbL");
    }

    public async Task ExportXlsxAsync(string path, CustomerFilter filter, CancellationToken token = default)
    {
        var customers = await crm.ListAsync(filter, token);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Müşteriler");
        var headers = new[] { "İşletme", "Telefon", "Sektör", "İlçe", "Adres", "Web sitesi", "Durum", "Notlar", "Kayıt tarihi", "Kaynak", "Etiketler" };
        for (var column = 0; column < headers.Length; column++) sheet.Cell(1, column + 1).Value = headers[column];
        var row = 2;
        foreach (var customer in customers.Where(x => x.CanExport && x.SourceId != "google-places"))
        {
            token.ThrowIfCancellationRequested();
            var values = Values(customer);
            for (var column = 0; column < values.Length; column++) sheet.Cell(row, column + 1).Value = values[column];
            row++;
        }
        sheet.Cell(row + 1, 1).Value = "OpenStreetMap verileri © OpenStreetMap katkıda bulunanlar, ODbL";
        sheet.Row(1).Style.Font.Bold = true;
        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
    }

    private static string[] Values(Customer customer) =>
    [customer.Name, customer.Phone, customer.Sector, customer.District, customer.Address,
     customer.Website, customer.Status.ToString(), customer.Notes, customer.CreatedUtc.ToString("yyyy-MM-dd"), customer.SourceId, customer.Tags];

    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
