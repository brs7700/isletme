# Mimari

WPF sunum katmanı, MVVM görünüm modeli, DI ile kaydedilmiş arama servisi ve EF Core/SQLite veri katmanından oluşur. Arama sağlayıcısı `IBusinessSearchService` arayüzü ile ayrılmıştır. Mevcut `DemoBusinessSearchService` gerçek veri kaynağı değildir. Uygulama veritabanı LocalAppData altında açılır.

## Veri sağlayıcıları

`IBusinessSearchService` sağlayıcı kimliği, görünen adı ve sayfalı arama sözleşmesini tanımlar. Demo sağlayıcı varsayılandır. Google Places sınıfı ayrı tutulur ve lisans incelemesi bitene kadar DI kaydı yapılmaz. İleride OSM veya izinli web kaynakları aynı sözleşmeyi uygulayabilir; her birinin lisans, atıf, hız sınırı ve veri saklama kuralları ayrı değerlendirilmelidir. İl/ilçe veri kümesinin kaynağı ve lisansı `src/IsletmeBulucuPro/Resources/DATA_SOURCE.md` dosyasındadır.

OpenStreetMap sağlayıcısı Overpass üzerinden anlık sorgu yapar; verileri yerel SQLite veritabanına yazmaz. İstekler iptal edilebilir, 35 saniye HTTP zaman aşımı ve sağlayıcı içi üç saniye aralık uygulanır. Web kaynağı soyutlaması yalnızca yapılandırılmış HTTPS uç noktalarını kabul eder. Canlı web kaynağı bu sürümde kayıtlı değildir. Kaynaklar arası mükerrerlik için telefon veya ad/konum temelli kimlik üretilir.

Kaynak değiştirip yeniden arandığında sonuçlar mevcut listeye eklenir. Aynı kaynakta yeni arama listeyi sıfırlar. Böylece kaynaklar arası telefon veya ad/konum eşleşen tekrarlar ayıklanır.
