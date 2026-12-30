# idmLite · Chrome eklentisi

**[Önerilen uyumluluk ZIP’ini indir](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.14.0)** · [Kurulum ve doğrulama](../../README.md) · [Geri bildirim ver](https://godbutdemi.github.io/idm-lite/feedback/)

Önerilen ZIP’te eklenti ve video yardımcısı **0.14.0**, Windows uygulaması **0.13.1** sürümündedir. Eklenti sürümünü Chrome kartından kontrol edin. [Deneysel tam ZIP](https://godbutdemi.github.io/idm-lite/idmLite-tam.zip?v=0.14.0) masaüstü 0.14.0 içerir. Smart App Control açık test bilgisayarında tam sürümün çalışması engellendi.

Bu paket imzasızdır. Windows, bu imzasız paketin çalışmasını engelleyebilir. Güvenlik ayarlarınızı kapatmayın. Bu belge 0.14.0 kullanımını anlatır. Bu klasördeki 0.12.x test raporları önceki sürümlere aittir.

## Sayfadaki video ve sesi indirme · 0.14.1

Bu bölüm yerel 0.14.1 sürümü içindir. Yukarıdaki indirme bağlantısı 0.14.0 paketine aittir.

Sayfada **idmLite** simgesine tıklayın. İstediğiniz videonun veya sesin yanındaki **İndir** düğmesine basın. Oynatmanız gerekmez. İndirme bitince **Göster** ile dosyayı bulabilirsiniz. Sayfaya sonradan eklenen bir kayıt için sağ üstteki **Yeniden tara** simgesini kullanın.

- Eklenti açıldığında erişebildiği oynatıcıları, doğrudan medya bağlantılarını ve gömülü YouTube videolarını tarar. Tarama sırasında dosya indirmez. Aynı bağlantı bir kez görünür. Oynatıcı birkaç çözünürlük bildirirse en yükseği seçilir.
- Doğrudan dosyaları Chrome indirir. Desteklenen video platformlarının kendi video sayfasında araç çubuğu simgesi indirmeyi tek tıkla başlatır.
- Normal dosya yakalama, site izinleri, **Bağlantıdan indir**, geri bildirim ve güncelleme sağ üstteki **Ayarlar** simgesindedir.
- Başka bir sitedeki erişilemeyen çerçeveler, kapalı oynatıcılar, yalnızca `blob:` sunan oynatıcılar, canlı ve korumalı yayınlar ile HLS/DASH parçaları genel dosya listesinde görünmez. Geçici bağlantılar zaman aşımına uğrayabilir.

## İlk kurulum

1. Önceki idmLite çalışıyorsa indirmelerin bitmesini bekleyin. Saatin yanındaki simgesinden **Çıkış**’ı seçin.
2. Windows’ta ZIP’e sağ tıklayıp **Tümünü ayıkla** ile boş bir klasör seçin. **idmLite.exe** ve yanındaki dosyaları bir arada tutun.
3. İlk kurulumda **00-BASLA.cmd → 2** seçin. Güncelleme yapıyorsanız yeni uygulamayı açmadan **3** ile geçmişi aktarın. Uzantılar gizliyse adı **00-BASLA** olarak görünür. Aynı işlemi uygulamadaki **Araçlar → Eklenti kurulumu → Kur veya onar** üzerinden başlatabilirsiniz. İlk kurulum video araçları için yaklaşık 109 MB indirir. Python, yt-dlp ve FFmpeg’i ayrıca kurmanız gerekmez.
4. Chrome’da `chrome://extensions` sayfasını açın. **Geliştirici modu → Paketlenmemiş öğe yükle** ile **`%LOCALAPPDATA%\idmLiteVideo\chrome`** klasörünü seçin. Geliştirici modu uyarısı normaldir. Bu klasörü taşımayın.
5. idmLite simgesini sabitleyin. Daha önce başka bir klasörden yüklenen eski idmLite eklentilerini kapatın.

## Dosyaları masaüstüne aktarma

Bir ZIP veya PDF bağlantısına tıklayın. Açılan pencerede adresi ve adı kontrol edip **URL ekle** ile onaylayın. Eklenti, masaüstü formunun açıldığı doğrulandıktan sonra Chrome’un indirmesini iptal eder. Formdan vazgeçerseniz Chrome indirmeyi yeniden başlatmaz. Aktarım kurulamazsa dosyayı Chrome indirir.

Video olmayan bir sekmede idmLite simgesini açın. 0.14.1 kullanıyorsanız **Ayarlar**’a tıklayın.

- **Dosyaları idmLite ile indir** otomatik dosya yakalamayı açar veya kapatır. **Bu sitede yakala** açık siteyi ve alt alanlarını yönetir. Gizli pencere, `blob:`, `data:` ve diğer eklentilerin başlattığı indirmeler atlanır.
- **Dosya türleri ve hariç tutulan siteler** bölümünde istediğiniz uzantıları virgülle ayırıp kaydedin. İlk liste için **Varsayılana dön**’ü kullanın.
- **Masaüstü hazır** yerel bağlantının yanıt verdiğini gösterir. **Masaüstü bağlı** görünüyorsa **Son masaüstü indirmeleri** altında en yeni beş işi yönetebilirsiniz.
- **Masaüstü bağlı değil** görünüyorsa diğer kopyaları kapatın, doğru eklenti klasörünü kontrol edin ve **KUR.cmd**’yi yeniden açın.

İlk ve son adres, kaynak sayfa, tarayıcı ve dosya bilgileri yerel uygulamaya iletilir. Özel adresleri hata raporlarına eklemeyin. İki saniye içinde aynı ilk adres, son adres ve adla gelen tekrarlı istekler birleştirilir.

### Oturum gerektiren dosyalar

Çerez aktarımı varsayılan olarak kapalıdır. Yalnız güvendiğiniz HTTPS sitesinde **Oturum gerektiren dosyalar** bölümünü açın. Gösterilen siteyi kontrol edip izin verin. Aynı bölümden izni geri alabilirsiniz. İlk ve son dosya adresleri izinli kaynakla eşleşmelidir. Farklı sunucuya yönlendirmede izin geçmez.

Eşleşen oturum çerezleri, varsa HttpOnly değerleri dahil, yerel masaüstü formuna aktarılabilir. Maskeli alanı düzenleyebilir veya silebilirsiniz. En fazla 8.000 karakter ve toplam 8 KiB ileti sınırı uygulanır. Sığmayan çerezler atıldığında formda uyarı görünür. Çerez okunamazsa alan boş kalır. Bu özellik video yardımcısına tarayıcı oturumu aktarmaz.

## Videoyu sesli kaydetme

Kaydetme hakkınız olan herkese açık videonun kendi sayfasını açın. Oynatmayı başlatmadan idmLite simgesine bir kez tıklayın. Ana akışta bir gönderi görüyorsanız önce gönderiyi ayrı sekmede açın.

| Platform | Hangi sayfayı açmalıyım? |
| --- | --- |
| YouTube | Tek bir video, Shorts veya bitmiş bir yayının izlenebilir kaydı. `/watch?v=…`, `/shorts/…`, `/live/…` ve `youtu.be/…` bağlantıları tanınır. |
| X | Videolu gönderinin `x.com/kullanıcı/status/numara` biçimindeki adresini açın. Eski `twitter.com` bağlantıları ve gönderinin `/video/1` bağlantısı tanınır. Çoklu gönderide yalnızca ilk video hedeflenir. |
| Instagram Reels | Tek bir Reel’in `instagram.com/reel/kod/` veya `instagram.com/reels/kod/` bağlantısını açın. |
| TikTok | Videonun `tiktok.com/@kullanıcı/video/numara` biçimindeki adresini açın. Kısa paylaşım bağlantısını önce tarayıcıda açıp yönlendirmenin bitmesini bekleyin. |

Sonuç sekmesi indirme durumunu gösterir. Boyut ve hız biliniyorsa yüzde ve kalan süreyi izleyebilirsiniz. Masaüstü kuyruğundaki işleri uygulamadan yönetebilirsiniz. Video duraklatıldıktan sonra baştan başlar. Masaüstünde **Klasörü aç**, Chrome’a kaydedilen dosyalarda **Ctrl+J** kullanın.

Uyumluluk paketinde Chrome, masaüstündeki son 50 kaydı görebilir. Video bu listeden çıkarsa önce masaüstü kuyruğuna ve Geçmiş’e bakın. Aktif iş yoksa **Yeniden indirmeye izin ver** ile eski takibi sonlandırıp simgeye tekrar tıklayın. Devam eden bir iş varsa ikinci kopya başlatmayın. Tam sürüm, işi doğrudan kimliğiyle sorgular ve birleşik kuyruğa ortak hız sınırı uygular.

Özellikle kısa paylaşım bağlantılarını Chrome’da açın. Önceki masaüstünün URL formu bazı video adresleri için ikinci bir araç kurulumu önerebilir. Her iki pakette de videoyu duraklatmak ilerlemeyi siler. Chrome önce onay ister. Masaüstü uyarısı yalnız tam pakette bulunur.

- **Kuyruktan onay alınamadı** mesajında tekrar tıklamadan önce uygulamadaki listeyi kontrol edin. İki kopya başlamaması için belirsiz aktarım yeniden gönderilmez.
- **Video araçları eksikse** internet bağlantısını kontrol edip **KUR.cmd**’yi çalıştırın. Dosya aktarımı ayrı kurulur.
- **HTTP 403** sunucunun erişimi reddettiğini gösterir. Videoyu tarayıcıda görebilmeniz aynı çözünürlüğün yardımcıya sunulacağını garanti etmez. Erişilebilen en iyi sesli kalite hedeflenir.
- Yardımcı, Instagram’ın doğrudan sunduğu MP4 dosyalarının başlıklarını çerez göndermeden denetler. Yanlış veya eksik çözünürlük etiketlerini kontrol eder, ilk dört seçeneğin ötesine bakar ve ölçülen boyutları DASH akışlarıyla karşılaştırır. Başlık okunamazsa çözünürlük doğrulanamayabilir. [4K dışa aktarma](https://creators.instagram.com/blog/best-camera-settings-instagram-reels) aynı kalitede oynatma garantisi vermez.
- TikTok birden fazla ses izi sunarsa yardımcı görüntüyle uyumlu tek bir iz seçer. Ses ve görüntüyü yeniden kodlamadan birleştirir ve dosyanın tamamını kontrol eder.
- Devam eden canlı yayınlar, özel, giriş veya ödeme gerektiren ve DRM korumalı videolar desteklenmez. Eski canlı yayınların herkese açık kayıtları denenebilir. Ses ve görüntü için yeterli geçici disk alanı gerekir.

Video olmayan bir sayfada simgeyi açıp bağlantıyı elle de girebilirsiniz. 0.14.1’de **Ayarlar → Bağlantıdan indir** yolunu kullanın. **YouTube oturumuyla bul** tarayıcı içindeki ayrı bir seçenektir. İzin istenirse medya sunucusunu kontrol edin. Tarayıcıyla aktarımlarda ilerleme sekmesini açık tutun.

## Güncelleme ve kaldırma

Güncellemeden önce eski uygulamadan çıkın. Yeni ZIP’i boş bir klasöre ayıklayın. 00-BASLA → 3 ile eski verileri doğrulayıp aktarın. 2 ile Chrome’u bağlayın ve eklenti kartını yenileyin. Önceki klasörü doğrulama bitene kadar saklayın.

Kaldırmak için indirmeleri bitirin, Chrome’dan eklentiyi kaldırın, uygulamadan çıkın ve **KALDIR.cmd**’yi çalıştırın. Kurulum bu paketin Chrome kayıtlarını ve doğrulanan yardımcı dosyalarını temizler. Değiştirilen dosyalar ile indirmeler korunur. Ana klasörü silmeden önce indirmelerinizi yedekleyin.

## Nasıl çalışır?

Kurulum Windows hesabına özel `%LOCALAPPDATA%\idmLiteVideo` klasörünü ve Chrome’un `HKCU\Software\Google\Chrome\NativeMessagingHosts` kayıtlarını kullanır. İki yerel aracın izinleri aynı eklenti kimliğiyle sınırlıdır.

- `com.idmlite.files.portable` dosya isteklerini, video kuyruğunu ve durum komutlarını masaüstüne iletir. Aynı paketli Python ortamında çalışan `dosya.cmd` ve `dosya.py` kullanılır. Chrome’un dosya aktarımı için ayrı bir NativeHost EXE’si veya FFmpeg gerekmez. Uygulama bağlantıyı açan işlemi, çağrı seçeneklerini, eklenti kimliğini ve yardımcı dosyalarının özetlerini denetler. Yardımcı da istek göndermeden önce çalışan uygulamanın yolunu doğrular.
- `com.idmlite.video.portable` desteklenen yedek akışta doğrulanan videoyu yalnız bu bilgisayarda tek kullanımlık bir adresle Chrome’a sunar. Bu işlem masaüstü geçmişine eklenmez.

Paket Python ve yt-dlp içerir. Kurulum FFmpeg ve FFprobe arşivinin ve araçlarının SHA-256 özetlerini denetler. Sistem PATH’i değiştirilmez. Menü ve sonuç sayfasındaki **Geri bildirim ver** bağlantısı [web formunu](https://godbutdemi.github.io/idm-lite/feedback/) açar. Mesajınıza çerez, özel adres veya parola eklemeyin.

## Yerel geliştirme

[Windows derlemesi ve birleşik ZIP](../../README.md#windows-testleri-ve-paket-üretimi) için iki aşamalı paketleme adımlarını izleyin. Bu klasörde Node.js 22+ ve Python 3.11+ ile aşağıdaki testleri çalıştırın.

```powershell
node --test test/*.test.mjs
python -B -X utf8 -m unittest discover -s test -p "test_*.py"
```

Yerel entegrasyon testi için `playwright-core`, uyumlu Playwright Chromium, `ffmpeg` ve `ffprobe` ile `node test/loopback.cjs` çalıştırın. Test yeni bir profilde, geçici bir eklenti kopyası ve yerel HTTP sunucusu kullanır. İki medya satırını ve indirilen dosyaların SHA-256 değerlerini doğrular. Çerezlerin kapsamını kontrol eder, yapay görüntüyle test tonunu birleştirir ve indirilen MP4'ü baştan sona çözer. Bu test YouTube'daki erişimi ölçmez.

`chrome/` kullanıma hazırdır. Paketlenmiş SABR modülünü yeniden oluşturmak için npm ile googlevideo 5.2.0, @bufbuild/protobuf 2.17.0 ve esbuild 0.28.2 sürümlerini bir geliştirme dizinine kurun. `sabr-entry.mjs` yanında kurulu bağımlılıklar ile `npx --no-install esbuild sabr-entry.mjs --bundle --platform=browser --format=esm --minify --legal-comments=inline --outfile=chrome/googlevideo.mjs` komutunu çalıştırın. [Lisanslar ve sürümler](chrome/NOTICE.txt).
