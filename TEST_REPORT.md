# Test raporu

v0.2.0-preview öncesinde Windows Actions test workflow'u `0645c9b` commitinde başarılı tamamlandı. Testler mock HTTP yanıtlarıyla OpenStreetMap/Google hata akışı, günlük ve aylık kota, SQLite CRM işlemleri ve yeniden açılma, CSV/XLSX, SSRF engeli, temel web analizi ve WPF pencere oluşturmayı kapsar. WPF pencere oluşturma testi gerçek kullanıcı tıklamalarını veya ekranın görsel kalitesini doğrulamaz. Canlı Overpass yanıtı bulut ortamında ağ 403 nedeniyle doğrulanamadı.

v0.3 için alternatif Overpass sunucuları, geçici HTTP hatasında tekrar deneme, zaman aşımı/kullanıcı iptali ayrımı, kaynaklar arası alan birleştirme ve WPF açılır menü şablonunun koyu arka planı mock testlerle kontrol edilir. Bu bulut makinesinden üç Overpass durum adresi de proxy 403 döndürdü; gerçek sonuç yanıtı burada doğrulanamadı.

v0.3 için `c0fb644` kodu Windows test workflow'unda başarılıdır. Beş Overpass durum uç noktası Windows runner üzerinde başarılı yanıt vermedi; işlevsel canlı arama testi geçmedi. Koyu açılır menü şablonu WPF oluşturma testinde doğrulandı, gerçek masaüstü ekran görüntüsü ve tıklamalar doğrulanmadı.
