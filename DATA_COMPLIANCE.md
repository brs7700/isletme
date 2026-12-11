# Veri ve lisans uyumluluğu

Google Places lisans şartlarının güncel metni bu geliştirme ortamında çevrimiçi doğrulanamadı. Bu nedenle Google verisi alınmaz ve satışa yönelik veri dışa aktarımı sunulmaz. Google sağlayıcısı ancak kullanım amacı, alan saklama süresi, atıf ve dışa aktarma şartlarının resmi belgeler üzerinden hukuk ve ürün incelemesinden sonra devreye alınmalıdır. OSM veya başka veri sağlayıcıları için ayrı lisans incelemesi gerekir.

OpenStreetMap verileri ODbL koşulları ve © OpenStreetMap katkıda bulunanlar atfıyla gösterilir. Büyük ölçekli sorgular için herkese açık Overpass örneğinin kullanım kurallarına uyulmalı veya izinli bir örnek kullanılmalıdır. Google Places canlı sağlayıcısı lisans incelemesi tamamlanana kadar arayüzde seçilemez ve verileri dışa aktarılamaz. Web kaynakları yalnızca açıkça incelenip yapılandırıldığında etkinleştirilir; varsayılan izinli kaynak listesi boştur. Kaynak bazlı `CanExport` ve `Attribution` bilgileri sağlayıcı sözleşmesinde taşınır. Bu sürümde dışa aktarma arayüzü bulunmaz.

CRM'e aktarma yalnızca `CanExport` izni olan gerçek kaynaklar için açıktır. Demo ve Google Places API sonuçları kaydedilemez; Google Maps Scraper sonuçları kaydedilebilir. CSV/XLSX çıktıları yalnızca izinli kayıtları içerir ve OSM atfını taşır. Bağımsız manuel müşteri kayıtları `manual` kaynağıyla tutulur.

## v0.3 kaynak incelemesi

Yelp ve Yellow Pages robots.txt erişimi ile üç kamu Overpass sunucusunun durum uç noktası bu geliştirme ortamında ağ proxy'sinden 403 aldı (10 Aralık 2026). Bu yanıtlar sitelerin otomatik veri toplamaya izin verdiğini doğrulamaz. Bu nedenle herhangi bir HTML rehber sağlayıcısı etkinleştirilmedi. İzinli HTML sağlayıcı altyapısı ancak kaynak sahibinin koşulları ve robots kuralları doğrulanınca yapılandırılabilir. CAPTCHA ve erişim korumaları aşılmaz.
