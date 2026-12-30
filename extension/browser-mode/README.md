# idmLite • Chrome için dosyalar ve video 0.12.13

**[Windows ZIP’ini indir (yaklaşık 114 MiB)](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.13)** · [Kullanım](https://godbutdemi.github.io/idm-lite/) · [Chrome test notları](TEST-0.12.13.md)

**Tek eklenti, tek simge.** Chrome’daki normal dosya indirmelerini idmLite 0.11.0’a aktarabilir, YouTube, X, Instagram Reels ve TikTok videolarını sesli kaydedebilirsiniz. Masaüstü uygulaması ve eklenti aynı ZIP’te bulunur.

## İlk kurulum

1. Önceki idmLite çalışıyorsa indirmelerin bitmesini bekleyin. Windows’ta saatin yanındaki simgesine sağ tıklayıp **Çıkış**’ı seçin.
2. Windows 10/11 x64 üzerinde ZIP’e sağ tıklayıp **Tümünü ayıkla** seçin. Kalıcı bir klasör kullanın. **idmLite.exe** ve yanındaki dosyaları bir arada tutun.
3. **KUR.cmd** dosyasına çift tıklayın. Windows uzantıları gizliyorsa adı **KUR** olarak görünür. İlk kurulum video araçları için yaklaşık 109 MB indirir. Python, yt-dlp ve FFmpeg’i ayrıca kurmanız veya yönetici olmanız gerekmez.
4. Chrome’da `chrome://extensions` sayfasını açın. **Geliştirici modu → Paketlenmemiş öğe yükle** yolunu izleyin. Kurulumun gösterdiği **`%LOCALAPPDATA%\idmLiteVideo\chrome`** klasörünü seçin. Geliştirici modu uyarısı normaldir. Bu klasörü taşımayın. [Chrome’un yükleme adımları](https://developer.chrome.com/docs/extensions/get-started/tutorial/hello-world#load-unpacked)
5. Uzantılar menüsünden **idmLite** simgesini sabitleyin. Önceki bir sürüm aynı klasörden yüklüyse kartındaki **Yenile** düğmesine basın. Başka bir klasörden yüklenen eski dosya veya video eklentisini kapatın. Masaüstü uygulamasının kurulum menüsünü kullanmanıza gerek yoktur.

## Dosyaları masaüstüne aktarma

Chrome’da bir dosyanın indirme bağlantısına tıklayın. ZIP ve PDF dahil 33 dosya türü varsayılan olarak açıktır. Eklenti gerekirse uygulamayı başlatır. **İndirme ekle** penceresinde dosya adını ve adresi kontrol edip **URL ekle** ile onaylayın.

Chrome, pencerenin açıldığına dair yanıtı aldıktan sonra kendi indirmesini iptal eder. Uygulama yanıt vermezse dosyayı Chrome indirir. Formda vazgeçerseniz Chrome indirmeyi kendiliğinden yeniden başlatmaz. Gizli pencereler, `blob:` ve `data:` bağlantıları ile eklentilerin başlattığı indirmeler bu aktarıma dahil edilmez.

Ayarlar için video bağlantısı içermeyen bir sekmede, örneğin bu kılavuz açıkken simgeye tıklayın.

- **Dosyaları idmLite ile indir** tüm otomatik dosya aktarımlarını açıp kapatır. **Bu sitede yakala** açık siteyi ve alt alanlarını yönetir.
- **Dosya türleri** bölümünde uzantıları virgülle ayırıp **Kaydet**’i seçin. **Varsayılana dön** ilk listeyi geri getirir. Ayarlar bu Chrome profilinde tutulur.
- **Masaüstü hazır** yerel aracın yanıt verdiği anlamına gelir. **Masaüstü bağlı** görünüyorsa **Son masaüstü indirmeleri** altında en yeni beş işi izleyebilir, duraklatabilir, sürdürebilir veya iptal edebilirsiniz.
- **Masaüstü bağlı değil** görünüyorsa diğer idmLite sürümlerinden çıkın. Doğru Chrome klasörünün yüklü olduğunu kontrol edin. Gerekirse **KUR.cmd** dosyasını tekrar çalıştırın. Windows güvenliğini kapatmayın.

Eklenti, dosya adresini, varsa yönlendirilen son adresi, kaynak sayfayı, tarayıcı bilgisini ve dosya bilgilerini yerel uygulamaya gönderir. Tarayıcı çerezlerini aktarmaz. Kaynak sayfa ve indirme adresleri özel bilgiler içerebilir.

## Videoyu sesli kaydetme

1. Kaydetme hakkınız olan herkese açık videonun kendi sayfasını açın. Ana akıştaysanız gönderiyi ayrı bir sekmede açın.
2. Oynatmayı başlatmadan araç çubuğundaki **idmLite** simgesine **bir kez** tıklayın. Yardımcı erişilebilen en yüksek çözünürlükteki görüntüyü sesle birlikte alır. Chrome oturumunuz yardımcıya aktarılmaz.
3. Sonuç sekmesinde çözünürlük, ses ve süreyi kontrol edin. Dosyayı **Klasörde göster** veya **Ctrl+J** ile bulun.

| Platform | Hangi sayfayı açmalıyım? |
| --- | --- |
| YouTube | Tek bir video, Shorts veya bitmiş bir yayının izlenebilir kaydı. `/watch?v=…`, `/shorts/…`, `/live/…` ve `youtu.be/…` bağlantıları tanınır. |
| X | Videolu gönderinin `x.com/kullanıcı/status/numara` biçimindeki adresini açın. Eski `twitter.com` bağlantıları ve gönderinin `/video/1` bağlantısı tanınır. Çoklu gönderide yalnızca ilk video hedeflenir. |
| Instagram Reels | Tek bir Reel’in `instagram.com/reel/kod/` bağlantısını açın. |
| TikTok | Videonun `tiktok.com/@kullanıcı/video/numara` biçimindeki adresini açın. Kısa paylaşım bağlantısını önce tarayıcıda açıp yönlendirmenin bitmesini bekleyin. |

Bağlantıyı elle girmek için başka bir sayfada simgeyi açın. Tam video adresini yapıştırıp **Bul**’a basın. Kaydetme hakkınız varsa kutuyu işaretleyip sesli indirme düğmesini seçin.

Bu indirmeyi Chrome kaydeder. Aynı video masaüstü kuyruğuna eklenmez. Dosyaların otomatik yakalanmasını kapatsanız bile video komutunu kullanabilirsiniz.

## Güncelleme ve kaldırma

Yeni ZIP’i ayrı bir klasöre ayıklayın. Hem yardımcıyı hem eklentiyi güncellemek için **KUR.cmd** dosyasını çalıştırın. Chrome’da `chrome://extensions` sayfasında kurulumun gösterdiği klasöre ait idmLite kartını yenileyin. Kartta **0.12.13** göründüğünü kontrol edin. Başka bir klasörden yüklenmiş eski sürüm varsa o kartı kapatıp kurulumun gösterdiği klasörü yükleyin.

Mevcut FFmpeg ve FFprobe özetleri uyuşuyorsa araçlar tekrar indirilmez. Kurulum, daha önce kayıtlı ve doğrulanmış bir 0.11.0 uygulaması bulursa aynı uygulamayı kullanır. O klasörü silmeyin. Önceki uygulama taşınmışsa veya sürümü farklıysa kurulum bu kaydı korur. Masaüstü bağlantısı kurulamazsa dosyalar Chrome’da kalır, video özelliği ayrı çalışabilir.

Kaldırmak için Chrome’dan idmLite’ı kaldırın ve ZIP’ten çıkan **KALDIR.cmd** dosyasına çift tıklayın. Komut bu paketin iki Chrome bağlantısını kaldırır. Yardımcıyı da silmek isterseniz sonrasında `%LOCALAPPDATA%\idmLiteVideo` klasörünü kaldırabilirsiniz. Masaüstü uygulaması, ortak yerel araç ve indirilen dosyalar korunur.

## Nasıl çalışır?

Kurulum, [Python 3.14.11 taşınabilir dağıtımını](https://www.python.org/downloads/release/python-31411/) ve [yt-dlp 2026.12.12 paketini](https://pypi.org/project/yt-dlp/2026.12.12/) kendi klasörüne koyar. [FFmpeg 8.1.1 Essentials](https://github.com/GyanD/codexffmpeg/releases/tag/8.1.1) arşivini üreticiden alır. SHA-256 değerlerini ve sürümleri denetlemeden kaydı oluşturmaz. Sistem PATH’i değişmez. Lisanslar kurulumun `runtime` ve `tools` klasörlerindedir.

[Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) bağlantıları `HKCU\Software\Google\Chrome\NativeMessagingHosts` altında aynı eklenti kimliğiyle sınırlıdır. `com.idmlite.files.portable` masaüstü uygulamasına dosya ve durum iletir. `com.idmlite.video.portable` YouTube için video kimliğini ve istenen çözünürlüğü alır. X, Instagram Reels ve TikTok için yalnızca platform adı ve tekil gönderinin adresi gönderilir. Eklenti bu adreslerden sorgu parametrelerini ve `#` sonrasını çıkarır. Bu üç site için ek Chrome izni gerekmez. Windows başlangıcına görev veya hizmet eklenmez. Kurulum yalnızca Chrome’a kayıt yapar.

Doğrulanan dosya, yalnızca bu bilgisayarda rastgele bir bağlantı noktasından tek kullanımlık bir adresle Chrome'a aktarılır. İşlem bitince yardımcı kapanır. Teslim isteği gelmezse iki dakika sonra bağlantı kapanır.

Yardımcı ilgili platformdaki kaynakları yt-dlp ile bulur. YouTube için doğrudan medya dosyalarını ve HLS akışlarını değerlendirebilir. Çözünürlük istenen alt sınırdan düşükse, bir parça eksikse veya ses ve görüntü doğrulanamazsa işlem durur. Yardımcı geçici dizin kullanır. Dosya Chrome’a iletildikten sonra geçici kopyayı siler. Diskte geçici parçalar, birleştirilmiş dosya ve Chrome’un kaydı için yeterli boş alan bulunmalıdır. Tekrar başlatmak için videonun sekmesine dönüp simgeye tıklayın. Sonuç sayfasını yenilemek yeni iş başlatmaz.

Tek tıkla çalışan yardımcı, Chrome oturumunu ve çerezleri kullanmaz. Bazı videoların biçimleri bu koşullarda sunulmayabilir. Windows güvenlik ayarlarını değiştirmeyin.

## Chrome oturumuyla arama

1. Başka bir sayfada simgeye tıklayıp bir YouTube video bağlantısı yapıştırın. **Bul** izleme sayfasını oturumsuz sorgular. **YouTube oturumuyla bul** önce videonun herkese açık olduğunu doğrular, ardından aynı sayfayı Chrome oturumuyla sorgular. Bu seçenek gizli pencerelerde kapalıdır.
2. **Dosya** sesli tek dosyayı, **İki dosya** ayrı ses ve görüntü adreslerini, **Akış** ise sunucunun parça parça ilettiği SABR kaynağını gösterir. En yüksek uyumlu kalite başta gelir. Kalite değişikliği kullanıcıya aittir.
3. İçeriği kaydetme hakkınız varsa kutuyu işaretleyip **Tarayıcıyla indir** düğmesine basın. İlerleme sekmesinde oturum seçimini ve sunucu yanıtını görebilirsiniz. İstek reddedilirse otomatik olarak başka kalite denenmez.

Chrome yalnızca hedef adresle eşleşen ve tarayıcı kurallarının izin verdiği çerezleri gönderir. YouTube çerezleri medya alanına kopyalanmaz. Eklenti çerez değerlerini okuyamaz, günlüğe yazmaz ve masaüstüne göndermez. [Chrome çerez kuralları](https://developer.chrome.com/docs/extensions/develop/concepts/storage-and-cookies)

Oturum tercihi kaydedilmez. İlerleme sekmesine geçiş için yalnız bir kez kullanılabilen, videoya ve seçilen biçime bağlı bir izin oluşturulur. Bu izin 30 saniye içinde kullanılmalıdır. Bu süre başladıktan sonra indirmeyi sınırlamaz. Medya sunucusu için Chrome'un verdiği site erişim izni ise kalıcı olabilir.

## Kaynak ve sınırlar

- YouTube’da **Tarayıcıyla indir** seçeneği herkese açık izleme sayfasının sunduğu medya sunucularını kullanır. Tek tıkla indirmede yardımcı, gönderinin bulunduğu platforma başvurur. Başka arşivlere veya video dönüştürme sitelerine istek gitmez.
- Kategori videonun indirilip indirilemeyeceğini belirlemez. İçeriği kaydetme hakkınız olduğunu kontrol edin. Devam eden canlı yayınlar, DRM korumalı, giriş veya ödeme gerektiren, gizli ve liste dışı içerikler desteklenmez. Video ses içermiyorsa yardımcı sessiz dosya teslim etmez.
- Eklenti sesli tek dosyayı, ayrı görüntü ve ses bağlantılarını veya YouTube’un herkese açık SABR akışını arar. Kaliteler çözünürlük, kare hızı ve ardından bit hızına göre sıralanır. Listede bir kalitenin görünmesi, sunucunun aktarıma izin verdiğini garanti etmez.
- Tek dosya indirmesini [Chrome](https://developer.chrome.com/docs/extensions/reference/api/downloads) yönetir. Ayrı akışlar için yalnızca ilgili medya sunucusuna erişim istenir. Kullanıcının çerezleri alınmaz. Kaynağın sunduğu adresin süresi geçerse sayfadan yeni adres istenir. Yetki reddedilirse video kaydı başlatılmaz. Eksik akış dosya olarak teslim edilmez.
- [GoogleVideo](https://www.ytjs.dev/googlevideo/) kütüphanesi herkese açık akışın ses ve görüntü parçalarını ayırır. İki akış geçici OPFS dizinine yazılır. Mediabunny, zaman damgalarını ve sonucu denetleyerek parçaları yeniden kodlamadan birleştirir. İlerleme sekmesini açık tutun. Windows uygulamasındaki bağlantı sayısı bu mod için geçerli değildir.
- Diğer web sayfalarında görünür video öğesinde aynı kaynaktan gelen doğrudan HTTPS MP4, MOV ve WebM dosyaları aranır.
- YouTube Premium'un [çevrimdışı indirmesi](https://support.google.com/youtube/answer/11977233?co=GENIE.Platform%3DDesktop&hl=tr) YouTube içinden izlenir. Eklentinin dosya olarak indirme sayacına dahil edilmez.

## Hata teşhisi

- **Canlı yayın uyarısı** alırsanız kaydın yayımlandığını kontrol edin. 0.12.13, bitmiş yayınlarda veya eski ilk gösterimlerde kalan canlı yayın işaretini tek başına engel saymaz. Yayın sürüyorsa ya da kayıt henüz işleniyorsa daha sonra deneyin.
- **HTTP 403** sunucunun aktarımı reddettiğini gösterir. YouTube’da yardımcı belirli aktarım hatalarında aynı çözünürlükteki alternatif kaynağı bir kez dener. Sunucu yine izin vermeyebilir. Yardımcı oturum açmaz ve kaliteyi kendiliğinden düşürmez.
- **İndirilebilir sesli video bulunamadı** uyarısında tekil video bağlantısını kontrol edin. Bir gönderiyi oturumunuz açıkken görebilmeniz sitenin herkese açık bir indirme kaynağı sunduğunu garanti etmez.

Hata bildiriminde eklenti sürümünü, platformu ve hata metnini yazın. Süreli medya adreslerini veya oturum bilgilerini eklemeyin.

## Yerel geliştirme

`python package.py --desktop DOSYA --cache paketler --output cikti` komutunda DOSYA, ilk Windows paketinin yoludur. Betik sabitlenmiş girdi özetlerini denetler. GitHub Pages aynı betiği çalıştırır ve tek ZIP’in içindeki dosya özetlerini Windows’ta hazırlanan listeyle karşılaştırır. Bu yayın bir GitHub Release veya etiket oluşturmaz.

Kaynaktan geliştirmede `python -m venv .venv`, `.\.venv\Scripts\python.exe -m pip install yt-dlp==2026.12.12` ve `python .\yerel\kaydet.py` kullanılabilir. FFmpeg ve FFprobe PATH üzerinde bulunmalıdır. Elle test için `python .\yerel\indir.py` önceki yerel sayfayı açmaya hazırlar. Aynı anda kaynak kurulumunu ve dağıtım kurulumunu kaydetmeyin. Başka bir paketin anahtarı varsa kayıt aracı durur.

Yardımcının doğrulama, kayıt, kaynak denetimi, tek kullanım ve dosya testlerini `python -B -m unittest discover -s test -p "test_*.py"` ile çalıştırın.

Bu dizinde Node.js 22 veya üstünde `node --test test/*.test.mjs` çalıştırın. Testler sahte yanıtlar kullanır. Chrome'da ayrı bir kontrol için boş sekmeden eklentiye yetkili olduğunuz bir YouTube adresi girin. İndirme sonucu için Chrome kaydını, hedef dosyanın oluştuğunu ve ses ile görüntünün tam uzunlukta olduğunu ayrıca doğrulayın.

Yerel entegrasyon testi için `playwright-core`, uyumlu Playwright Chromium, `ffmpeg` ve `ffprobe` ile `node test/loopback.cjs` çalıştırın. Test yeni bir profilde, geçici bir eklenti kopyası ve yerel HTTP sunucusu kullanır. Çerezlerin kapsamını kontrol eder, yapay görüntüyle test tonunu birleştirir ve indirilen MP4'ü baştan sona çözer. Bu test YouTube'daki erişimi ölçmez.

`chrome/` kullanıma hazırdır. Paketlenmiş SABR modülünü yeniden oluşturmak için npm ile googlevideo 5.2.0, @bufbuild/protobuf 2.17.0 ve esbuild 0.28.2 sürümlerini bir geliştirme dizinine kurun. `sabr-entry.mjs` yanında kurulu bağımlılıklar ile `npx --no-install esbuild sabr-entry.mjs --bundle --platform=browser --format=esm --minify --legal-comments=inline --outfile=chrome/googlevideo.mjs` komutunu çalıştırın. [Lisanslar ve sürümler](chrome/NOTICE.txt).
