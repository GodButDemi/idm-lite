# Değişiklik günlüğü

Bu dosya [Keep a Changelog](https://keepachangelog.com/tr/1.1.0/) düzenini ve [Semantik Sürümleme](https://semver.org/lang/tr/) kurallarını izler.

## [Unreleased]

## [0.14.0] · İlk kullanım ve güvenilirlik

[Önerilen uyumluluk ZIP’i](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.14.0) 0.14.0 eklentisi ve yardımcısını 0.13.1 masaüstüyle birleştirir. [Deneysel tam ZIP](https://godbutdemi.github.io/idm-lite/idmLite-tam.zip?v=0.14.0) tüm bileşenleri 0.14.0 olarak içerir. İki paket de imzasızdır. Smart App Control açık test bilgisayarında uyumluluk paketi açıldı, tam paketin idmLite.exe dosyası engellendi. [Doğrulama kaydı](docs/PROJE-DURUMU.md)

### Added

- 00-BASLA menüsünden ilk indirme, Chrome kurulumu veya önceki klasörden onaylı geçiş. Doğrulanan dosya kopyaları ve yerel yedek.
- Yalnız tam pakette URL eklerken dosya adı ve klasör seçimi. Süresi dolan oturumu yenileme ve yarım işi koruma.
- İki paket için Chrome bağlantısını sınayan küçük deneme arşivi. Tam pakette masaüstü kurulum ekranı video araçlarının durumunu da gösterir.

### Fixed

- İki pakette de Chrome geri bildirimi çalışan eklentinin sürümünü ekler. Tam pakette masaüstü ve Chrome sürümleri ayrı izlenir.
- Tam pakette sürüm doğrulayıcısı bulunmayan bir kaynak koptuğunda aktarım baştan başlar.
- Chrome çözünürlüğü en × boy olarak gösterir ve video duraklatılmadan önce kullanıcıyı uyarır. Tam sürüm kayıtları kimlikle sorgular. Önceki masaüstünde son 50 işten düşen kayıt için yeniden indirme onayı sunulur.
- Tam sürümün masaüstünde kısa paylaşım adresleri tanınır. Video duraklatmadan önce yeniden başlatma uyarısı gösterilir.
- Video yardımcısı iki saatlik sabit süre yerine hareketsizliği denetler. Tam sürümün birleşik masaüstü video kuyruğu genel hız bütçesini paylaşır.

## [0.13.4] · Instagram Reels çözünürlük seçimi

Chrome eklentisi ve video yardımcısı 0.13.4, Windows uygulaması 0.13.1 sürümündedir.

### Fixed

- Yardımcı, Instagram’da çözünürlüğü yanlış belirtilen veya ilk dört seçenekten sonra gelen MP4 dosyalarını gözden kaçırabiliyordu. Artık dosya başlıklarından ölçtüğü çözünürlükleri DASH seçenekleriyle birlikte değerlendirir.
- Reels kaynak süresini bildirmediğinde MKV içindeki görüntü ve ses izlerinin süre etiketleri de okunur. Böylece sağlam dosyalar yanlışlıkla reddedilmez. Eksik ses, uyumsuz süre ve bozuk dosya kontrolleri korunur.
- Chrome, sonucu kesinleşmiş başarısız veya iptal edilmiş bir videoyu arka plan işlemi yeniden başladığında etkin bir indirme gibi açmaz.

## [0.13.3] · TikTok ses seçimi

Chrome eklentisi ve video yardımcısı 0.13.3, Windows uygulaması 0.13.1 sürümündedir.

### Fixed

- Birden fazla ses izi içeren TikTok videolarında yardımcı artık görüntüyle uyumlu bir ses izi seçer. Görüntüyü ve seçilen sesi yeniden kodlamadan birleştirir, ardından dosyanın tamamını kontrol eder.

## [0.13.2] · Instagram Reels kalitesi

Bu paket Chrome eklentisini ve video yardımcısını günceller. Windows uygulaması 0.13.1 sürümündedir.

### Fixed

- Instagram’ın çözünürlüğünü belirtmediği MP4 seçenekleri artık kalite sıralamasından önce incelenir. Bu, sesli 1080 × 1920 seçeneği varken 720 × 1280 seçilmesi sorununu giderir.
- Kurulum ve masaüstü, kalite kontrol modülünün dosya özetini de doğrular. Güncelleme için yeni ZIP’teki KUR.cmd dosyasını çalıştırıp Chrome’da idmLite kartını yenileyin.

## [0.13.1] · Chrome dosya aktarımı

### Fixed

- Chrome dosya bağlantılarını video yardımcısının paketli Python ortamından masaüstüne aktarır. Önceden gereken ayrı Windows EXE’si Chrome kurulumuna kopyalanmaz. Video araçlarının eksik olması dosya aktarımını durdurmaz.
- Yardımcı ve masaüstü birbirlerinin kimliğini denetler. Formun açıldığı doğrulanamazsa Chrome dosya indirmeye devam eder.
- 0.13.0 kurulumunu güncellemek için yeni klasörde **KUR.cmd**’yi çalıştırın ve Chrome’da idmLite kartını yenileyin. Smart App Control açık kalabilir. Başka bir bilgisayarda Windows’un paketi kabul edeceği garanti edilmez.

## [0.13.0] · İmzasız test paketi

### Added

- Masaüstü ve Chrome’da **Geri bildirim ver** düğmesi. Chrome web formunu açar. İletiler `[idmLite]` ve kaynak bilgisiyle ayrılır. Yeni istemcilerde alıcı adresinin yerini herkese açık FormSubmit kimliği aldı.
- Chrome’dan masaüstü video kuyruğuna aktarım, ilerleme, hız, kalan süre, iptal ve geçmiş desteği.
- Birleşik Chrome eklentisinde dosya indirmeleri için isteğe bağlı HTTPS site izni ve çerezlerin sığmadığı durumlarda uyarı.

### Changed

- Masaüstü ve Chrome aynı sürümde, tek ZIP içinde. Uygulamadaki **Kur veya onar** ve `KUR.cmd` aynı kurulumu kullanır. Kaldırma bu paketin sahip olduğu bağlantılarla ve doğrulanabilir dosyalarla sınırlıdır.
- Video araçları kurulamazsa dosya bağlantısı bağımsız çalışabilir. Aynı sürücüde taşıma sonrası doğrulanmış yardımcı yeni konuma bağlanabilir.
- Windows internet bölgesi işaretini destekleyen masaüstü bileşenleri pakete dahil edildi.

### Fixed

- Aynı kaynaktan gelen farklı hedef veya farklı dosya adı artık mükerrer istek sayılmıyor.

### Bilinen engel

- İlk Windows denemesinde Smart App Control imzasız ana programı engelledi. Bu paket tüm Windows kurulumlarında doğrulanmış sayılmaz. Güvenlik ayarlarınızı kapatmayın.

## [0.12.13] · Önceki paket

- 0.11.0 masaüstü ve 0.12.13 Chrome eklentisi bir arada sunuldu. YouTube’da geçmiş canlı yayın kayıtlarını ayırt etme ve aynı kalitede alternatif aktarım denemesi eklendi.

## [0.12.x] · Önceki geliştirme notları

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
