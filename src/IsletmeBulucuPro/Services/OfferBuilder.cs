using System.Net;
using System.Text;
using IsletmeBulucuPro.Models;

namespace IsletmeBulucuPro.Services;

// Printable HTML offer (open in browser, Ctrl+P → "PDF olarak kaydet").
public static class OfferBuilder
{
    public static string BuildHtml(Customer customer, WebsiteAudit? audit, DateTime? date = null)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "");
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\"><title>Teklif - ").Append(E(customer.Name)).Append("</title>")
            .Append("<style>body{font:15px/1.6 'Segoe UI',sans-serif;max-width:760px;margin:40px auto;color:#1b2430}h1{font-size:26px}h2{margin-top:28px;font-size:18px;border-bottom:2px solid #71d5c2;padding-bottom:4px}")
            .Append("li{margin:4px 0}.ok{color:#1a7f4b}.bad{color:#b3261e}.score{font-size:40px;font-weight:700}table{width:100%;border-collapse:collapse}td{padding:6px 0;border-bottom:1px solid #e3e8ef}@media print{body{margin:0}}</style></head><body>");
        html.Append("<h1>Dijital Varlık Değerlendirmesi ve Teklif</h1><p>Hazırlandığı işletme: <b>").Append(E(customer.Name)).Append("</b><br>")
            .Append("Tarih: ").Append((date ?? DateTime.Today).ToString("dd.MM.yyyy")).Append("</p>");
        if (!string.IsNullOrWhiteSpace(customer.Address)) html.Append("<p>").Append(E(customer.Address)).Append("</p>");
        if (string.IsNullOrWhiteSpace(customer.Website))
        {
            html.Append("<h2>Mevcut durum</h2><p class=\"bad\">İşletmeniz için kayıtlı bir web sitesi bulunamadı. Bugün müşterilerin büyük bölümü satın almadan önce internette araştırma yapıyor; web sitesi olmayan işletmeler bu müşterilere görünmez kalıyor.</p>");
        }
        else if (audit is null)
        {
            html.Append("<h2>Mevcut durum</h2><p>").Append(E(customer.Website)).Append(" adresi için henüz teknik analiz yapılmadı.</p>");
        }
        else
        {
            html.Append("<h2>Web sitesi teknik puanı</h2><p class=\"score\">").Append(audit.Score).Append("/100</p><table>");
            void Row(string label, bool ok, string fix) =>
                html.Append("<tr><td>").Append(E(label)).Append("</td><td class=\"").Append(ok ? "ok" : "bad").Append("\">").Append(ok ? "Uygun" : E(fix)).Append("</td></tr>");
            Row("Güvenli bağlantı (HTTPS)", audit.Https, "Eksik: SSL sertifikası ekleyin");
            Row("Sayfa başlığı", audit.HasTitle, "Eksik: arama sonuçlarında görünen başlık yok");
            Row("Açıklama (meta description)", audit.HasDescription, "Eksik: arama sonucu açıklaması yok");
            Row("Ana başlık (H1)", audit.HasH1, "Eksik: sayfada ana başlık yok");
            Row("Mobil uyumluluk", audit.HasViewport, "Eksik: mobil görünüm ayarı yok");
            html.Append("</table>");
        }
        html.Append("<h2>Önerilen çalışma</h2><ul>");
        if (string.IsNullOrWhiteSpace(customer.Website)) html.Append("<li>Mobil uyumlu, hızlı kurumsal web sitesi</li><li>Google işletme profili ve harita kaydı düzenlemesi</li>");
        else html.Append("<li>Teknik eksiklerin giderilmesi ve arama motoru uyumu</li><li>Mobil görünümün iyileştirilmesi</li>");
        html.Append("<li>İletişim ve WhatsApp butonları</li><li>Yayın sonrası kısa eğitim ve destek</li></ul>");
        html.Append("<h2>Fiyat ve süre</h2><p>Fiyat: ____________ &nbsp;&nbsp; Teslim süresi: ____________</p>");
        html.Append("<p style=\"margin-top:40px\">Hazırlayan: ____________________ &nbsp;&nbsp; İletişim: ____________________</p></body></html>");
        return html.ToString();
    }
}
