# Değişiklik günlüğü

Bu dosya [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) düzenini ve [Semantik Sürümleme](https://semver.org/lang/tr/) kurallarını izler.

## [Unreleased]

### Added

- 0.11.0 adayında protokol v2 ile son 50 kayıt, duraklatma, sürdürme, iptal ve listeden kaldırma. Windows pipe sunucusu bağlı işlemin yolunu ve dağıtılan EXE ile aynı dosya özetini denetler.
- Eklentide son beş kaydın canlı durumu, işlem düğmeleri ve dosya uzantısı ayarları.
- Satıra çift tıklayarak açılan bağlantı tablosu, segment çubuğu, son 60 saniyenin hız grafiği ve isteğe bağlı otomatik kapanış.
- 429/503 yanıtlarına göre uyarlanabilir bağlantı sınırı. Varsayılan açık, art arda on başarılı istekte eski sınıra döner.
- Windows olay denetimi, yerel SignTool imzalama akışı ve tek dosyalı yerel araç sınaması.
- 0.10.0 adayında Chrome, Edge ve Firefox için Manifest V3 eklentileri, yerel iletişim protokolü v1 ve kullanıcı bazında kurulan Windows aracı.
- Araçlar menüsünde kurulum ve kaldırma, sürüme bağlı ilk açılış rehberi, canlı bağlantı kontrolü, bildirimden kurulum isteği ve URL formu.
- Bağlantı menüsü, isteğe bağlı Ekle düğmesi, site istisnaları ve son beş aktarım. Oturum çerezleri tarayıcıdan okunmaz.
- Windows pipe ve WPF kontrolleri, tarayıcı olay testleri ve Referer isteyen yerel sınama sunucusu.

### Changed

- Yerel araç tek dosyalı, .NET çalışma zamanını içeren win-x64 EXE olarak dağıtılır. V1 eklentileri ve kayıtları yeni sürümle birlikte güncellenmelidir.
- Windows dağıtımında çalışma zamanı dosyaları EXE yanında taşınır. Tek dosyalı çıktı karşılaştırma amacıyla üretilebilir.
- Yerel Windows testleri artık TRX sonuçlarını ve beklenen test sayılarını denetler. ZIP, kurucu ve kısayol kontrolleri yayın öncesi ayrı adımlardır.
- Sürüm etiketlerinde isteğe bağlı SignPath imzalaması ve elle doğrulanmış paketler için ayrı yayın adımı eklendi.

## [0.9.0] - 2026-12-28

### Added

- Windows 10/11 x64 için MIT lisanslı ilk açık kaynak dağıtımı.
- HTTP ve HTTPS indirmelerinde 1–32 bağlantı, kuyruk, zamanlama, hız sınırları ve SHA-256 hesaplama.
- SQLite ile geçmiş ve parça takibi, duraklatma ve kesintiden sonra devam etme.
- Türkçe ve İngilizce arayüz, koyu ve açık temalar, bildirim alanı, arama ve çoklu kayıt yönetimi.
- Kullanıcı hesabına kurulum, isteğe bağlı kısayollar, kaldırıcı ve taşınabilir ZIP.
- Hakkında ve Geri bildirim pencereleri, isteğe bağlı tanılama verisi, pano ve e-posta yedekleri.
- Yerel HTTP sunucusu ve sahte göndericiyle xUnit testleri. Windows CI ve sürüm etiketlerinden paket üretimi.

### Changed

- Windows çalışma zamanı tek EXE içine alındı. Kurulum için ayrı .NET kurulumu ve başlatma betiği gerekmiyor.

### Fixed

- İptal edilmiş kayıtlar geçmişten kalıcı kaldırılabiliyor. İndirilen dosyalar varsayılan olarak korunuyor.
- HEAD ve Range isteklerinde kaynak sayfa, çerez ve tarayıcı başlıkları birlikte kullanılıyor.
