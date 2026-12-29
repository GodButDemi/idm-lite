# idmLite 0.11.0 — imzasız taşınabilir ZIP

Windows 10/11 x64 için kişisel kullanım sürümü. Garanti verilmez. Kurucu yoktur. .NET çalışma zamanı pakettedir.

## Nasıl kullanılır?

1. `idmLite-0.11.0-win-x64-portable.zip` dosyasının SHA-256 özetini yanındaki `SHA256SUMS.txt` ile karşılaştırın. [PowerShell komutları](https://github.com/GodButDemi/idm-lite#sha-256-doğrulaması)
2. Tümünü yazılabilir boş bir klasöre ayıklayın. `ARKADASLAR-ICIN.txt` kısa rehberi içerir. ZIP’in içindeki `SHA256SUMS.txt` ayıklanan dosyaları doğrular.
3. `idmLite.exe` dosyasını açın. **URL ekle** ile bir veya birden fazla HTTP/HTTPS bağlantısı girin. Eklenti isteğe bağlıdır.

## Çalışan işlevler ve sınırlar

- Kuyruk, çok bağlantılı indirme, duraklatma, sunucu destekliyorsa sürdürme, hız sınırı, geçmiş ve SHA-256 denetimi kullanılabilir. Bağlantı ayrıntıları için bir kayda çift tıklayın.
- Chrome, Edge ve Firefox bağlantısı yerel yardımcıya bağlıdır. Başlatılamazsa eklenti uyarır ve otomatik indirme tarayıcıda kalır. Ana uygulama açıkken manuel URL ekleyebilirsiniz. Oturum gerektiren sitelerde çerez gerekirse elle girilir.
- **Smart App Control** imzasız uygulamayı veya yardımcısını engelleyebilir. Ana uygulama engellenirse pencere açılmaz. Yalnızca yardımcı engellenirse eklenti çalışmaz. Güvenlik ayarlarını kapatmayın.
- SAC açık yerel Windows makinesinde imzasız bileşenler nedeniyle xUnit testlerinin tamamı çalıştırılamadı. Yerel denemede `0x800711C7` hatası görüldü. Başka bir Windows ortamındaki başarı bu engeli ortadan kaldırmaz.
- Gerçek tarayıcılarda bütün yakalama senaryoları bu pakette doğrulanmadı. Firefox eklentisi geçici yüklenir.

Hata bildirirken **Yardım → Hakkında** bölümündeki sürüm ve commit bilgisini, Windows sürümünü ve hata metnini ekleyin. Günlükler `%APPDATA%\idmLite\logs` klasöründedir. Özel URL veya çerez göndermeyin.
