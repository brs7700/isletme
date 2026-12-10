# İşletme Bulucu Pro

Windows 10/11 için .NET 10 ve WPF ile geliştirilen Türkçe masaüstü uygulaması.

## Durum

İlk geliştirme aşamasıdır. Şu an işletme arama ekranı, bağımlılık enjeksiyonu, SQLite başlangıç şeması ve açıkça etiketlenmiş örnek arama sağlayıcısı bulunur. Gerçek Places entegrasyonu, güvenli API anahtarı saklama, CRM, teklifler, harita, analiz, kota koruması ve raporlar henüz uygulanmamıştır. Örnek sonuçlar gerçek işletme verisi değildir.

## Geliştirme

Visual Studio 2026 veya .NET 10 SDK ve Windows Desktop workload ile `dotnet run --project src/IsletmeBulucuPro` çalıştırın. Testler `dotnet test tests/IsletmeBulucuPro.Tests` ile çalıştırılır. Veritabanı `%LocalAppData%/IsletmeBulucuPro/isletme.db` konumunda oluşturulur. Bu başlangıç sürümü EnsureCreated kullanır. Şema değişiklikleri için EF migration sistemi tamamlanmalıdır.

## Yayın

GitHub Actions yalnızca manuel tetikleme veya `v*` etiketiyle Windows runner üzerinde çalışır. Yayın paketlerinin oluşturulması CI doğrulamasına bağlıdır.
