# Değişiklik günlüğü

Bu dosya [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) düzenini ve [Semantik Sürümleme](https://semver.org/lang/tr/) kurallarını izler.

## [Unreleased]

### 0.12.6 · Bağımsız tarayıcı modu

- Chrome ve Edge için masaüstü uygulaması gerektirmeyen deneysel eklenti, kaynak seçimi, geçici disk alanı, ses ve görüntü birleştirme ve 28 yerel test eklendi.
- YouTube için arşive geçiş ve kategori filtresi kaldırıldı. Son canlı denemede seçenekler bulundu, HTTP 403 nedeniyle medya alınamadı. [Denemenin kapsamı](docs/TARAYICI-0.12.6.md)

### 0.12.1 · Windows

- Masaüstü eklentilerine site onaylı otomatik çerez aktarımı eklendi. V2 mesajı kırpma uyarısını destekliyor. Tarayıcıdan alınan değerler yalnızca ilgili iş için bellekte kalıyor.
- Video sağlayıcısı ayrı bir bileşene taşındı. İsteğe bağlı bileşen yüklenemediğinde manuel HTTP indirmeleri bağımsız devam edebilir. Paketlenmiş video penceresi için yerel örnekli Windows kontrolü eklendi.
- Bağımsız tarayıcı modu Windows uygulamasının paketine eklenmiyor. [Proje durumu ve açık işler](docs/PROJE-DURUMU.md)

### 0.12.0 · Windows

#### Added

- 0.12.0 için oynatılan videoyu seçme, en iyi kaliteyle indirme, isteğe bağlı video araçları ve indirme öncesi kullanıcı onayı.
- Windows oturumunda başlatma tercihi, sürüm denetimi ve İnternet bölgesi işareti.

#### Changed

- Tek HTTP geçici dosyası, eski parçaların aktarımı, daha sıkı ZIP sıkıştırması ve Türkçe/İngilizce kaynakları.
- Sabit tarayıcı eklentisi klasörü, sade ilk açılış ve dosya türüyle süzülen bağlantı listesi.

## [0.11.0]

### Added

- Smart App Control açıkken kapatılabilir uyarı şeridi, eklenti yardımcısı için ayrı hata durumları ve Hakkında penceresinde kısa commit kimliği.
- Taşınabilir ZIP içinde ilk kullanım rehberi ve dosya başına SHA-256 özetleri.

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

- Tarayıcı bileşeni yüklenemediğinde ana pencere ve manuel URL ile indirme çalışmaya devam eder. Taşınabilir ZIP testi, eklenti dosyası olan ve olmayan iki ayrı klasörde gerçek bir dosya indirir.

- Yerel araç tek dosyalı, .NET çalışma zamanını içeren win-x64 EXE olarak dağıtılır. V1 eklentileri ve kayıtları yeni sürümle birlikte güncellenmelidir.
- Windows dağıtımında çalışma zamanı dosyaları EXE yanında taşınır. Tek dosyalı çıktı karşılaştırma amacıyla üretilebilir.
- Dağıtım yalnız imzasız taşınabilir ZIP olarak hazırlanır. Windows iş akışı test sonuçlarını, temiz klasöre açılan paketi ve pencere görüntüsünü denetler. Otomatik yayın yoktur.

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
