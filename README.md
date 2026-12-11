# İşletme Bulucu Pro

Windows 10/11 için .NET 10 ve WPF ile geliştirilmiş Türkçe işletme araştırma uygulaması.

## v0.2.0-preview kapsamı

- Örnek arama ve OpenStreetMap Overpass üzerinden anlık işletme araması
- İl, ilçe, sektör ve anahtar kelime alanları; sayfalama ve sonuç filtreleri
- Ayrı SQLite CRM veritabanında müşteri ekleme, düzenleme, silme, görüşme geçmişi ve hatırlatma tarihi
- Müşteri listesi için filtreli CSV ve Excel dışa aktarma
- CRM kaydına bağlı temel web sitesi analizi
- Windows DPAPI ile Google API anahtarı saklama

Google Places canlı araması lisans doğrulamasına kadar kapalıdır. Demo sonuçları gerçek işletme verisi değildir. CRM'e demo ve Google Places API sonuçları aktarılamaz; Google Maps Scraper sonuçları aktarılabilir.

## Geliştirme

Windows üzerinde .NET 10 SDK ile `dotnet test tests/IsletmeBulucuPro.Tests/IsletmeBulucuPro.Tests.csproj -c Release` ve `dotnet run --project src/IsletmeBulucuPro` komutlarını kullanın. Veriler `%LocalAppData%/IsletmeBulucuPro` altında tutulur. Eski `isletme.db` dosyası ile yeni `crm.db` dosyası ayrıdır.

## v0.3.0-preview bağlantı durumu

Uygulama beş kamu Overpass sunucusunu sırayla dener. İstek başına 45 saniye, arama başına 90 saniye sınırı vardır. Bu sınırlar kullanıcı bilgisayarının ağ erişimine bağlıdır. 10 Aralık 2026'da GitHub Windows runner üzerinde testler başarılı olsa da kamu Overpass durum uç noktaları 400/500/502 veya ağ hatası döndürdü. Canlı işletme yanıtı doğrulanmadı. Google canlı araması kapalı kalır. HTML rehber kaynağı için kullanım izni doğrulanamadığından hiçbir rehber otomatik toplama için etkin değildir.
