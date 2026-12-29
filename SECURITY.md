# Güvenlik politikası

0.11.0 geliştirme aşamasında. Henüz desteklenen kararlı bir Windows sürümü yok. Bakımcı güvenlik düzeltmelerini önce `main` dalında doğrular.

## Güvenlik açığı bildirimi

1. Depodaki [Security](https://github.com/GodButDemi/idm-lite/security) sekmesinde **Report a vulnerability** düğmesi görünüyorsa özel bildirim gönderin. Bu seçenek yoksa [FeedbackConfig.Recipient](src/IdmLite.Core/Feedback.cs) adresine doğrudan e-posta gönderin. Hassas ayrıntıları herkese açık issue veya yorumlara eklemeyin.
2. Etkilenen sürümü veya commit kimliğini, Windows sürümünü, beklenen ve gözlenen davranışı ve olası etkiyi yazın. Yalnızca kendi denetiminizdeki verilerle hazırlanmış kısa bir örnek ekleyin.
3. Çerezleri, yetkilendirme başlıklarını, özel indirme URL’lerini ve kişisel dosya yollarını kaldırın. Veritabanı, ayar dosyası, gerçek oturum bilgisi veya sertifika göndermeyin.

Bakımcı bildirimi inceler, ek bilgi gerekirse özel kanaldan iletişime geçer ve uygun düzeltme sonrasında açıklamayı bildiren kişiyle koordine eder.

## Paket doğrulaması

Geçici imzalı test paketlerine güven vermeyin. Windows güvenlik ayarlarını açık tutun. Genel dağıtımdan önce [imza ve SHA-256 kontrollerini](docs/SIGNING-STEPS.md#windows-signatures) uygulayın. SHA-256 yalnızca dosyanın karşılaştırılan özetle eşleştiğini gösterir.
