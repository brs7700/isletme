# Değişiklik günlüğü

## Yayınlanmamış

- Çok ilçeli tarama: Ek ilçeler kutusu ve Tüm ilçeler düğmesi, sonuçlar tek listede birleşir
- Bugün ara: hatırlatması gelen ve satış potansiyeli yüksek adaylar, tek tıkla WhatsApp/Ara
- Veri güveni puanı, Teyitli/Kapanmış işaretleri
- Elenenleri göster: Google Maps Scraper aramasında elenen sonuçlar ve elenme sebepleri
- Harita karoları OSM tarafından engelleniyordu; WebView2'de tanımlayıcı başlık eklendi
- Pano, hatırlatma takvimi, benzer kayıt bulma ve birleştirme
- Teklif oluşturucu (yazdırılabilir HTML/PDF), web sitesinden e-posta ve sosyal medya bulma
- Hızlı hatırlatma (+1/+3/+7/+14 gün), WhatsApp kuyruğu, sektör paketleri
- Yeni sürüm kontrolü ve klavye kısayolları
- Arama sonuçlarında Potansiyel puanı (0-100) sütunu
- Açılışta geciken/bugünkü hatırlatma uyarısı
- Müşteri kartından WhatsApp (hazır mesaj şablonları) ve arama; işlem görüşme geçmişine yazılır
- Seçili müşterilerin sitelerini toplu analiz etme
- Yedek al / geri yükle ve günlük otomatik yedek (son 7)
- Kayıtlı aramalar: geçerli aramayı adla kaydetme, uygulama ve silme
- Harita uygulama içinde (WebView2) açılır; çalışma zamanı yoksa tarayıcıya düşer
- Arama sonuçlarında çoklu seçim, Tümünü seç / Seçimi temizle ve seçilenleri toplu CRM'e aktarma
- Sonuçları OpenStreetMap haritasında gösterme (tarayıcıda açılır, internet gerekir)
- Seçili müşterilere toplu durum ve etiket uygulama
- CSV/XLSX müşteri içe aktarma (mükerrer ve geçersiz satır raporu)
- Müşterilere etiket alanı, etiket filtresi ve dışa aktarmada Etiketler sütunu
- Mevcut crm.db dosyaları veri kaybı olmadan otomatik yükseltilir
- Müşteri listesi durum çubuğunda geciken/bugünkü hatırlatma sayısı ve satış hunisi özeti
- Google Maps Scraper sonuçları CRM'e kaydedilebilir ve dışa aktarılabilir
- Web analizinde IPv4 eşlemeli IPv6 özel adresleri engellendi
- Alan adı hız sınırı kayıtları eskidikçe temizlenir
- Scraper engel algılaması "forbidden" yerine "403 forbidden" ifadesine daraltıldı
- Geçici dizin silme hatası asıl hatayı gizlemez
- Test workflow'u push ve pull request ile otomatik çalışır

## v0.3.0-preview

- Overpass sunucu yedekleme, kontrollü tekrar deneme ve toplam zaman sınırı
- Kullanıcı iptali, ağ hatası, zaman aşımı ve boş sonuç için ayrı durum mesajları
- Daha geniş Türkçe sektör ve OSM etiket eşlemesi
- Farklı kaynakların telefon veya ad/konum eşleşen sonuçlarını birleştirme
- Açılır menüler için koyu arka plan ve okunabilir yazı
- Kaynak bağlantısı ve web sitesi bilgisi bulunmayan sonuçların açık işaretlenmesi

## v0.2.0-preview

- OpenStreetMap sağlayıcısı, kaynak atfı ve lisans kontrollü CRM aktarımı
- Ayrı SQLite CRM, görüşme geçmişi ve hatırlatma alanı
- Filtreli CSV/XLSX dışa aktarma ve temel web analizi

## v0.1.0-preview

- WPF başlangıç arayüzü, SQLite/DI altyapısı ve demo arama sağlayıcısı
