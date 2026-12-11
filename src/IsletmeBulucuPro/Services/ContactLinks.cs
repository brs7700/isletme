using System.Text;

namespace IsletmeBulucuPro.Services;

public static class ContactLinks
{
    public static readonly IReadOnlyList<(string Name, string Text)> Templates =
    [
        ("İlk tanışma", "Merhaba, {isletme} için yazıyorum. İşletmenizin internette daha kolay bulunması için kısa bir önerim var. Uygun olduğunuzda konuşabilir miyiz?"),
        ("Web sitesi teklifi", "Merhaba, {isletme} için web sitesi hazırlama konusunda size özel bir teklifim var. Detayları paylaşmamı ister misiniz?"),
        ("Takip", "Merhaba, daha önce {isletme} için paylaştığım teklifle ilgili dönüşünüzü bekliyordum. Sorularınız varsa yardımcı olurum."),
        ("Teşekkür", "Merhaba, görüşme için teşekkür ederim. {isletme} için konuştuklarımızı özetleyip gönderebilirim.")
    ];

    // Returns digits in international form without '+', or "" when the number cannot be a Turkish/intl number.
    public static string NormalizePhone(string? phone)
    {
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00")) digits = digits[2..];
        else if (digits.StartsWith('0')) digits = "90" + digits[1..];
        else if (digits.Length == 10) digits = "90" + digits;
        return digits.Length is >= 11 and <= 15 ? digits : "";
    }

    public static string? WhatsAppUrl(string? phone, string message)
    {
        var number = NormalizePhone(phone);
        return number.Length == 0 ? null : $"https://wa.me/{number}?text={Uri.EscapeDataString(message)}";
    }

    public static string? TelUrl(string? phone)
    {
        var number = NormalizePhone(phone);
        return number.Length == 0 ? null : $"tel:+{number}";
    }

    public static string Fill(string template, string businessName) =>
        template.Replace("{isletme}", string.IsNullOrWhiteSpace(businessName) ? "işletmeniz" : businessName.Trim());
}
