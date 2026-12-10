# Google Places kurulumu

Gerçek Places API bağlantısı henüz etkin değildir ve bu sürüm API çağrısı yapmaz. Gerçek entegrasyon öncesinde Google Cloud projesinde Places API (New) etkinleştirilmesi, faturalandırma/kota yapılandırılması ve uygulama başına kısıtlı bir anahtar oluşturulması gerekir. Anahtar kaynakta veya loglarda tutulmamalı, Windows Credential Manager veya DPAPI ile saklanmalıdır.

Places verilerinin saklanması, önbelleklenmesi ve satış amaçlı müşteri adayı kullanımına ilişkin güncel koşullar doğrulanmadan bu özellik etkinleştirilmemelidir. Google Cloud bütçe uyarıları kesin harcama limiti değildir. Yerel sayaç yalnızca uygulamanın kendi isteklerini görebilir.
