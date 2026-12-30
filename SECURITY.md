# Güvenlik politikası

0.13.0 imzasız test sürümüdür. Garanti veya belirli bir destek süresi verilmez. İlk Windows denemesinde Smart App Control ana programı engelledi. Windows güvenlik özelliklerini kapatmayın. [Paket özetini doğrulayın](README.md#sha-256-doğrulaması). Beklenen özeti ayrıca güvendiğiniz bir kanaldan teyit edin.

## Güvenlik açığı bildirimi

1. Depodaki [Security](https://github.com/GodButDemi/idm-lite/security) sekmesinde **Report a vulnerability** görünüyorsa özel bildirim gönderin. Görünmüyorsa [geri bildirim formundan](https://godbutdemi.github.io/idm-lite/feedback/) yalnızca güvenli bir iletişim kanalı talep edin. Form üçüncü taraf üzerinden çalışır. Hassas ayrıntıları forma, herkese açık issue’ya veya yoruma eklemeyin.
2. Özel kanalda etkilenen sürümü, Windows sürümünü, beklenen ve gözlenen davranışı ve olası etkiyi yazın. Yalnızca kendi denetiminizdeki verilerle hazırlanmış kısa bir örnek ekleyin.
3. Çerezleri, yetkilendirme başlıklarını, özel indirme URL’lerini ve kişisel dosya yollarını kaldırın. Veritabanı, ayar dosyası, gerçek oturum bilgisi veya sertifika göndermeyin.

## Veriler ve izinler

- Dağıtmak için temiz paket bağlantısını paylaşın. Kullanılmış klasör, yerel geçmişi, ayarları ve indirilmiş dosyaları içerebilir.
- Chrome’dan otomatik çerez aktarımı kapalı başlar. Oturum çerezleri hesabınıza erişim verebilir. Yalnız güvendiğiniz HTTPS sitelerine izin verin. Eklentinin **Oturum gerektiren dosyalar** bölümünden izni geri alın.
- 0.13.0 geri bildirimleri FormSubmit üzerinden gönderilir. İstemciler alıcı adresi yerine herkese açık form kimliğini kullanır. Bu değişiklik eski paketleri ve eski depo kayıtlarını geriye dönük olarak değiştirmez.
- Eski sürümlerdeki geri bildirim penceresi adres gösterebilir. Güncel web formunu kullanın. Hata raporlarına parola ve özel bağlantı eklemeyin.
