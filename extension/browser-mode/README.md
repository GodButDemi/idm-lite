# idmLite • Chrome video yardımcısı 0.12.10

[Video ZIP’ini indir](https://godbutdemi.github.io/idm-lite/idmLite-Video.zip) · [Tam Windows paketi](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.10) · [Temiz kurulum testi](TEST-0.12.10.md) · [Önceki Chrome testi](TEST-0.12.9.md)

## İlk kurulum

1. Windows 10/11 x64 üzerinde ZIP’e sağ tıklayıp **Tümünü ayıkla** seçin. Dosyaları arşivin içinden çalıştırmayın.
2. **VIDEO-KUR.cmd** dosyasına çift tıklayın. Windows uzantıları gizliyorsa adı **VIDEO-KUR** olarak görünür. İlk kurulum yaklaşık 109 MB indirir. Yardımcı için yönetici yetkisi veya ayrı Python, FFmpeg ve yt-dlp kurulumu gerekmez.
3. Chrome’da `chrome://extensions` sayfasını açın. **Geliştirici modu → Paketlenmemiş öğe yükle** yolunu kullanın. Seçiciye `%LOCALAPPDATA%\idmLiteVideo\chrome` yazıp Enter’a basın. Bu, kurulumun açtığı klasörün içindeki **chrome** klasörüdür. Chrome’un [elle uzantı yükleme adımları](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world#load-unpacked) kullanıcıya aittir.
4. **idmLite · Tarayıcı modu** simgesini sabitleyin. Kaydetme hakkınız olan herkese açık bir YouTube videosunun veya Shorts bağlantısının sekmesinde simgeye bir kez tıklayın. Sonucu **Ctrl+J** ile bulun.

Kurulum videoları kaydetmez. Yalnızca simgeye tıkladığınızda aktarım başlar. Gizli sekmelerde otomatik indirme yapılmaz. Normal dosyaları uygulamaya aktarmak için masaüstü eklentisine ihtiyaç vardır. Bu eklenti tam ZIP’in `extension\chrome` klasöründedir.

## Güncelleme ve kaldırma

**VIDEO-KUR.cmd** yeniden çalıştırıldığında mevcut FFmpeg ve FFprobe özetleri uyuşuyorsa bu araçlar tekrar indirilmez. Güncelleme sonrası Chrome’daki kartta **Yenile** seçin. Daha önce farklı bir dizinden yüklediğiniz bağımsız video eklentisini karışıklığı önlemek için kapatın. Eski 0.12.9 bağlantısı üzerine yazılmaz.

Chrome’dan video eklentisini kaldırın ve ZIP’ten çıkan **VIDEO-KALDIR.cmd** dosyasına çift tıklayın. Bu komut yalnız bu paketin Chrome bağlantısını kaldırır. Sonrasında `%LOCALAPPDATA%\idmLiteVideo` klasörünü silebilirsiniz. Kayıtlı videolarınız ve masaüstü uygulamasının dosyaları korunur.

## Nasıl çalışır?

Kurulum, [Python 3.14.11 taşınabilir dağıtımını](https://www.python.org/downloads/release/python-31411/) ve [yt-dlp 2026.12.12 paketini](https://pypi.org/project/yt-dlp/2026.12.12/) kendi klasörüne koyar. [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) arşivini üreticiden alır. SHA-256 değerlerini ve sürümleri denetlemeden kaydı oluşturmaz. Sistem PATH’i değişmez. Lisanslar kurulumun `runtime` ve `tools` klasörlerindedir.

[Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) kullanıcı hesabında yalnızca kurulu eklenti kimliğine açılır. `HKCU\Software\Google\Chrome\NativeMessagingHosts\com.idmlite.video.portable` girdisi yerel manifesti gösterir. Chrome, yardımcıyı her iş için başlatır. Windows başlangıcına görev veya hizmet eklenmez. Eklenti yalnızca video kimliğini ve istenen çözünürlüğü iletir. Chrome oturumu ve çerezler paylaşılmaz.

Doğrulanan dosya, yalnızca bu bilgisayarda rastgele bir bağlantı noktasından tek kullanımlık bir adresle Chrome'a aktarılır. İşlem bitince yardımcı kapanır. Teslim isteği gelmezse iki dakika sonra bağlantı kapanır. Edge için otomatik kayıt yoktur.

yt-dlp yeniden YouTube'a başvurur. Kaynak seçimi, doğrudan medya dosyalarını ve HLS akışlarını kapsar. Çözünürlük panelde belirtilen alt sınırdan düşükse, bir parça eksikse veya ses ve görüntü doğrulanamazsa işlem durur. Yardımcı geçici dizin kullanır. Dosya Chrome'a iletildikten sonra geçici kopyayı siler. Diskte geçici parçalar, birleştirilmiş dosya ve Chrome'un kaydı için yeterli boş alan bulunmalıdır. Tekrar başlatmak için eklentiyi açın. Eki kaydetme sayfasını yenilemek yeni iş başlatmaz.

Deneme sırasında harici JavaScript, tarayıcı çerezleri, yt-dlp eklentileri ve kişisel yapılandırma kullanılmadı. Bazı videoların biçimleri bu koşullarda sunulmayabilir. Windows güvenlik ayarlarını değiştirmeyin.

## Chrome oturumuyla arama

1. Eklentiyi açıp bir YouTube video bağlantısı yapıştırın. **Bul** izleme sayfasını oturumsuz sorgular. **YouTube oturumuyla bul** önce videonun herkese açık olduğunu doğrular, ardından aynı sayfayı Chrome oturumuyla sorgular. Bu seçenek gizli pencerelerde kapalıdır.
2. **Dosya** sesli tek dosyayı, **İki dosya** ayrı ses ve görüntü adreslerini, **Akış** ise sunucunun parça parça ilettiği SABR kaynağını gösterir. En yüksek uyumlu kalite başta gelir. Kalite değişikliği kullanıcıya aittir.
3. İçeriği kaydetme hakkınız varsa kutuyu işaretleyip **Tarayıcıyla indir** düğmesine basın. İlerleme sekmesinde oturum seçimini ve sunucu yanıtını görebilirsiniz. İstek reddedilirse otomatik olarak başka kalite denenmez.

Chrome yalnızca hedef adresle eşleşen ve tarayıcı kurallarının izin verdiği çerezleri gönderir. YouTube çerezleri medya alanına kopyalanmaz. Eklenti çerez değerlerini okuyamaz, günlüğe yazmaz ve masaüstüne göndermez. [Chrome çerez kuralları](https://developer.chrome.com/docs/extensions/develop/concepts/storage-and-cookies)

Oturum tercihi kaydedilmez. İlerleme sekmesine geçiş için yalnız bir kez kullanılabilen, videoya ve seçilen biçime bağlı bir izin oluşturulur. Bu izin 30 saniye içinde kullanılmalıdır. Bu süre başladıktan sonra indirmeyi sınırlamaz. Medya sunucusu için Chrome'un verdiği site erişim izni ise kalıcı olabilir.

## Kaynak ve sınırlar

- Tarayıcı yolu herkese açık YouTube sayfasının sunduğu medya sunucularını kullanır. Yerel yardımcı kaynakları yt-dlp ile YouTube’dan alır. Başka arşivlere veya video dönüştürme sitelerine istek gitmez.
- Kategori videonun indirilip indirilemeyeceğini belirlemez. İçeriği kaydetme hakkınız olduğunu kontrol edin. Canlı yayınlar, DRM, giriş isteyen, gizli ve liste dışı içerikler desteklenmez.
- Eklenti sesli tek dosyayı, ayrı görüntü ve ses bağlantılarını veya YouTube’un herkese açık SABR akışını arar. Kaliteler çözünürlük, kare hızı ve ardından bit hızına göre sıralanır. Listede bir kalitenin görünmesi, sunucunun aktarıma izin verdiğini garanti etmez.
- Tek dosya indirmesini [Chrome](https://developer.chrome.com/docs/extensions/reference/api/downloads) yönetir. Ayrı akışlar için yalnızca ilgili medya sunucusuna erişim istenir. Kullanıcının çerezleri alınmaz. Kaynağın sunduğu adresin süresi geçerse sayfadan yeni adres istenir. Yetki reddedilirse video kaydı başlatılmaz. Eksik akış dosya olarak teslim edilmez.
- [GoogleVideo](https://www.ytjs.dev/googlevideo/) kütüphanesi herkese açık akışın ses ve görüntü parçalarını ayırır. İki akış geçici OPFS dizinine yazılır. Mediabunny, zaman damgalarını ve sonucu denetleyerek parçaları yeniden kodlamadan birleştirir. İlerleme sekmesini açık tutun. Windows uygulamasındaki bağlantı sayısı bu mod için geçerli değildir.
- Diğer web sayfalarında görünür video öğesinde aynı kaynaktan gelen doğrudan HTTPS MP4, MOV ve WebM dosyaları aranır.
- YouTube Premium'un [çevrimdışı indirmesi](https://support.google.com/youtube/answer/11977233?co=GENIE.Platform%3DDesktop&hl=tr) YouTube içinden izlenir. Eklentinin dosya olarak indirme sayacına dahil edilmez.

## Hata teşhisi

İzleme sayfasının reddedilmesi, doğrudan dosya adresi bulunmaması, Chrome alan adı izni ve medya sunucusunun reddi farklı durumlardır. Özellikle geçerli bir sayfa yanıtından sonra bile video sunucusu HTTP 403 döndürebilir. İzin verilmeyen akışlar için kimlik doğrulama verisi üretilmez ve sunucu yetkileri aşılmaz. Hata raporuna süreli medya adreslerini veya oturum bilgilerini eklemeyin.

## Yerel geliştirme

`python package.py --desktop DOSYA --cache paketler --output cikti` komutunda DOSYA, ilk Windows paketinin yoludur. Betik sabitlenmiş girdi özetlerini denetler. GitHub Pages aynı betiği çalıştırır ve iki ZIP’in içindeki dosya listelerini Windows testindeki özetlerle karşılaştırır. Bu yayın bir GitHub Release veya etiket oluşturmaz.

Kaynaktan geliştirmede `python -m venv .venv`, `.\.venv\Scripts\python.exe -m pip install yt-dlp==2026.12.12` ve `python .\yerel\kaydet.py` kullanılabilir. FFmpeg ve FFprobe PATH üzerinde bulunmalıdır. Elle test için `python .\yerel\indir.py` önceki yerel sayfayı açmaya hazırlar. Aynı anda kaynak kurulumunu ve dağıtım kurulumunu kaydetmeyin. Başka bir paketin anahtarı varsa kayıt aracı durur.

Yardımcının doğrulama, kayıt, kaynak denetimi, tek kullanım ve dosya testlerini `python -B -m unittest discover -s test -p "test_*.py"` ile çalıştırın.

Bu dizinde Node.js 22 veya üstünde `node --test test/*.test.mjs` çalıştırın. Testler sahte yanıtlar kullanır. Chrome'da ayrı bir kontrol için boş sekmeden eklentiye yetkili olduğunuz bir YouTube adresi girin. İndirme sonucu için Chrome kaydını, hedef dosyanın oluştuğunu ve ses ile görüntünün tam uzunlukta olduğunu ayrıca doğrulayın.

Yerel entegrasyon testi için `playwright-core`, uyumlu Playwright Chromium, `ffmpeg` ve `ffprobe` ile `node test/loopback.cjs` çalıştırın. Test yeni bir profilde, geçici bir eklenti kopyası ve yerel HTTP sunucusu kullanır. Çerezlerin kapsamını kontrol eder, yapay görüntüyle test tonunu birleştirir ve indirilen MP4'ü baştan sona çözer. Bu test YouTube'daki erişimi ölçmez.

`chrome/` kullanıma hazırdır. Paketlenmiş SABR modülünü yeniden oluşturmak için npm ile googlevideo 5.2.0, @bufbuild/protobuf 2.17.0 ve esbuild 0.28.2 sürümlerini bir geliştirme dizinine kurun. `sabr-entry.mjs` yanında kurulu bağımlılıklar ile `npx --no-install esbuild sabr-entry.mjs --bundle --platform=browser --format=esm --minify --legal-comments=inline --outfile=chrome/googlevideo.mjs` komutunu çalıştırın. [Lisanslar ve sürümler](chrome/NOTICE.txt).
