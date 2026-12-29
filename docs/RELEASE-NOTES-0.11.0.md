# idmLite 0.11.0 — imzasız taşınabilir ZIP

Windows 10/11 x64 için kişisel kullanım sürümü. Garanti verilmez. Kurucu yoktur. .NET çalışma zamanı pakettedir.

## Nasıl kullanılır?

1. [Windows için idmLite.zip dosyasını indirin](https://godbutdemi.github.io/idm-lite/idmLite.zip). GitHub hesabı gerekmez. [SHA-256 özetini](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt) kontrol etmek için [PowerShell komutlarını](https://github.com/GodButDemi/idm-lite#sha-256-doğrulaması) kullanabilirsiniz.
2. Tümünü yazılabilir boş bir klasöre ayıklayın. `Beni Oku.txt` kısa rehberi içerir. ZIP’in içindeki `SHA256SUMS.txt` ayıklanan dosyaları doğrular.
3. `idmLite.exe` dosyasını açın. **URL ekle** ile bir veya birden fazla HTTP/HTTPS bağlantısı girin. Eklenti isteğe bağlıdır.

## Çalışan işlevler ve sınırlar

- Kuyruk, çok bağlantılı indirme, duraklatma, sunucu destekliyorsa sürdürme, hız sınırı, geçmiş ve SHA-256 denetimi kullanılabilir. Bağlantı ayrıntıları için bir kayda çift tıklayın.
- Chrome, Edge ve Firefox bağlantısı yerel yardımcıya bağlıdır. Başlatılamazsa eklenti uyarır ve otomatik indirme tarayıcıda kalır. Ana uygulama açıkken manuel URL ekleyebilirsiniz. Oturum gerektiren sitelerde çerez gerekirse elle girilir.
- **Tarayıcı eklentisi zorunlu değildir.** Windows yalnızca `IdmLite.Browser.dll` dosyasını engellerse veya dosya eksikse ana pencere açılır. Tarayıcıda dosyanın bağlantı adresini kopyalayıp **URL ekle** ile yapıştırın. İndirme bitince satırı seçip **Klasörü aç** düğmesine basın.
- **Smart App Control** ana uygulama veya zorunlu bir bileşeni engellerse pencere açılmaz. Güvenlik ayarlarını kapatmayın. İmzasız Windows test bileşenleri de engellenebilir.
- Gerçek tarayıcılarda bütün yakalama senaryoları bu pakette doğrulanmadı. Firefox eklentisi geçici yüklenir.

Hata bildirirken **Yardım → Hakkında** bölümündeki sürüm ve commit bilgisini, Windows sürümünü ve hata metnini ekleyin. Günlükler `%APPDATA%\idmLite\logs` klasöründedir. Özel URL veya çerez göndermeyin.
