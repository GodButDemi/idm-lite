# idmLite

**[Windows için idmLite ZIP’ini indir (yaklaşık 114 MiB)](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.13)** · [Kullanım](https://godbutdemi.github.io/idm-lite/) · [SHA-256](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt?v=0.12.13)

Windows 10/11 x64 için çok bağlantılı indirme yöneticisi. **Tek Chrome eklentisi** dosya indirmelerini masaüstüne aktarır. YouTube, X, Instagram Reels ve TikTok’ta herkese açık videoları sesli kaydeder. Hesap, abonelik veya yönetici yetkisi gerekmez.

## ZIP’ten başlama

1. [ZIP’i indirin](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.13), [doğrulayın](#sha-256-doğrulaması) ve sağ tıklayıp **Tümünü ayıkla** seçin. Boş ve kalıcı bir klasör kullanın. GitHub’daki **Code → Download ZIP** yalnızca kaynak kodunu içerir.
2. Önceki idmLite açıksa indirmelerin bitmesini bekleyin. Saatin yanındaki simgeye sağ tıklayıp **Çıkış**’ı seçin. Yeni klasörde **KUR.cmd** dosyasına çift tıklayın. İlk kurulum video araçları için yaklaşık 109 MB indirir. Python, FFmpeg ve yt-dlp’yi ayrıca kurmanız gerekmez.
3. Chrome’da `chrome://extensions` sayfasını açın. **Geliştirici modu → Paketlenmemiş öğe yükle** yolunu izleyin. Kurulumun gösterdiği **`%LOCALAPPDATA%\idmLiteVideo\chrome`** klasörünü seçin ve idmLite simgesini sabitleyin.
4. Bu klasör zaten yüklüyse kartında **Yenile**’ye basın. Eski dosya veya video eklentisini farklı bir klasörden yüklediyseniz o kartı kapatın. Masaüstündeki kurulum menüsünden ikinci bir eklenti yüklemeyin. Klasörleri taşımayın.

| İstediğiniz işlem | Nasıl başlatılır? | Dosya nerede? |
| --- | --- | --- |
| Chrome’dan dosya indirmek | ZIP, PDF veya desteklenen başka bir dosyanın indirme bağlantısına tıklayın. idmLite açılınca **URL ekle** ile onaylayın. | Uygulamanın **Klasörü aç** düğmesini kullanın. Masaüstü yanıt vermezse Chrome indirmeyi sürdürür. |
| YouTube, X, Instagram Reels veya TikTok videosu kaydetmek | Kaydetme hakkınız olan tek bir videonun veya gönderinin kendi sayfasını açın. Oynatmadan **idmLite** simgesine bir kez tıklayın. | Chrome, erişilebilen en yüksek çözünürlükteki videoyu sesli kaydeder. **Ctrl+J** ile bulun. |
| Yalnızca masaüstünü kullanmak | Kurulum adımlarını atlayın. Ayıkladığınız klasörde **idmLite.exe** dosyasını açın. **URL ekle** ile adresi yapıştırıp onaylayın. | İlk indirmeler programın yanındaki `Downloads` klasörüne gider. |

Dosya yakalama varsayılan olarak 33 uzantıda açıktır. Video sayfası dışında simgeye tıklayarak **Dosyaları idmLite ile indir** veya **Bu sitede yakala** seçeneklerini değiştirin. Dosya türlerini düzenleyebilir ve masaüstü bağlıyken son beş indirmeyi yönetebilirsiniz. Eklenti tarayıcı çerezlerini masaüstüne göndermez.

**0.12.13 ile** YouTube’da tamamlanmış yayınların izlenebilir kayıtları da tanınır. Bazı HTTP 403 yanıtlarında yardımcı çözünürlüğü düşürmeden başka bir aktarım yolunu dener. Sunucu yine erişim vermeyebilir. [Desteklenen bağlantılar ve kullanım](extension/browser-mode/README.md#videoyu-sesli-kaydetme)

**Kişisel kullanım için yapıldı, garanti verilmez.** ZIP, 0.11.0 masaüstü uygulamasını ve [0.12.13 Chrome eklentisini](extension/browser-mode/README.md) içerir. Kısa yönerge `Beni Oku.txt` dosyasındadır. [Chrome test notları](extension/browser-mode/TEST-0.12.13.md) · [Windows sınırları](docs/WINDOWS-0.12.md)

**[Neler yaptık, neler kaldı?](docs/PROJE-DURUMU.md)** · **[Tam proje ağacı](docs/PROJE-AGACI.md)** · [Sürüm geçmişi](CHANGELOG.md) · [Bilinen sınırlar](#bilinen-sınırlar) · [Hata bildirimi](#hata-bildirimi-ve-günlükler)

![idmLite koyu temada indirme listesi ve kategori filtreleri](docs/idmLite.png)

### Eklentiyi kaldırma ve güncelleme

Güncellemeden önce açık işleri bitirin. İndirmelerinizi, `config.json` ve `state.db` dosyalarınızı yedekleyin. Eski klasörü koruyun. Windows ile başlatmayı açtıysanız klasörü taşımadan önce bu ayarı kapatın. Yeni ZIP’i boş bir klasöre ayıklayıp yukarıdaki adımları izleyin. Kurulum, uyumlu bir masaüstü kaydı varsa o konumu kullanır. [Bağlantı ve güncelleme ayrıntıları](extension/browser-mode/README.md#güncelleme-ve-kaldırma).

Kaldırmak için Chrome’da eklentiyi kaldırın ve **KALDIR.cmd** dosyasına çift tıklayın. Komut bu paketin Chrome bağlantılarını kaldırır. İndirmeleriniz korunur.

## SHA-256 doğrulaması

ZIP’in yanına [SHA256SUMS.txt](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt?v=0.12.13) dosyasını indirin. PowerShell’i bu klasörde açın. Beklenen özeti ayrıca gönderen kişiden güvenilir bir kanalla teyit edin.

```powershell
$zip = 'idmLite.zip'
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
if ((Get-Content -LiteralPath .\SHA256SUMS.txt -ErrorAction Stop) -notcontains "$hash  $zip") {
    throw 'ZIP doğrulanamadı. Dosyayı çalıştırmayın.'
}
"ZIP doğrulandı — $hash"
```

ZIP’in **içindeki** ikinci `SHA256SUMS.txt` kendi dışındaki her dosyanın özetini içerir. Ayıkladığınız klasörde ilk açılıştan önce denetleyin. İlk çalıştırmada ayarlar değişebilir.

```powershell
Get-Content -LiteralPath .\SHA256SUMS.txt -Encoding UTF8 -ErrorAction Stop | ForEach-Object {
    if ($_ -notmatch '^([0-9a-f]{64})  (.+)$') { throw 'Geçersiz özet satırı' }
    $expected, $file = $Matches[1], $Matches[2]
    if ((Get-FileHash -LiteralPath $file -Algorithm SHA256 -ErrorAction Stop).Hash -ne $expected) {
        throw "Dosya eşleşmedi — $file"
    }
}
'Dosyalar doğrulandı'
```

Özetler dosyanın beklenen kopyayla eşleştiğini gösterir. Yayıncı kimliğini doğrulamaz.

## Windows uyarısı

**SmartScreen** “Windows bilgisayarınızı korudu” uyarısı verebilir. Dosyayı bekliyorsanız, kaynağına güveniyorsanız ve özeti doğruladıysanız **Ek bilgi > Yine de çalıştır** seçeneğini kullanabilirsiniz. Seçenek görünmüyorsa zorlamayın. [Microsoft’un SmartScreen açıklaması](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/publish-first-app)

**Smart App Control (SAC)** Windows’un güvenilir bulmadığı bir programı veya bileşeni doğrudan engelleyebilir. Bu durumda SmartScreen adımları uygulanmaz. Windows güvenliğini kapatmayın. Ana uygulama engellenirse pencere açılmaz. Yalnızca eklenti yardımcısı engellenirse **URL ekle** ile devam edebilirsiniz. [Microsoft’un SAC açıklaması](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)

Uygulama açılabildiğinde SAC açıksa üstte sarı bir uyarı görürsünüz. **Kapat** o oturumda gizler. **Bir daha gösterme** tercihi ayarlara kaydedilir. İki seçenek de Windows politikasını değiştirmez.

Defender bir dosyayı karantinaya aldıysa Koruma geçmişindeki algılama adı ile dosya adını kaydedin. Yanlış algılama olduğunu düşünüyorsanız [Microsoft’a inceleme için gönderin](https://www.microsoft.com/en-us/wdsi/filesubmission). Ev kullanıcısı seçeneğini işaretleyin, etkilenen ürünü ve hatalı algılama seçeneğini seçip dosyayla birlikte sürüm ve SHA-256 bilgisini ekleyin.

## Kullanım

1. **URL ekle** veya `Ctrl+N` ile bir HTTP/HTTPS adresi ekleyin. Toplu ekleme için her satıra bir adres yapıştırın. İndirme bağlantısı kaynak sayfaya bağlıysa **İstek başlıkları → Kaynak sayfa** alanını doldurun.
2. Gerekirse bir başlangıç saati veya dosya başına hız sınırı belirleyin. Genel hız, eşzamanlı indirme sayısı ve dosya başına bağlantı sayısı Ayarlar’da bulunur. Hız için `0` sınırsızdır. Varsayılanlar 8 bağlantı ve 3 eşzamanlı indirmedir.
3. HTTP indirmelerinde **Duraklat** geçici dosyayı korur. **Devam et** uzak dosyayı yeniden kontrol eder. **İptal** geçici dosyayı siler. Tamamlanan dosyaların SHA-256 özetini **Özellikler** penceresinde görebilirsiniz.
4. Sol menüden durum veya Video, Müzik, Belge, Program, Diğer kategorilerini seçin. `Ctrl+F` ile ad ve URL arayın. `Ctrl` veya `Shift` ile birden çok satır seçin. Sağ tık menüsünden yeniden deneyin, klasörü açın veya adresleri kopyalayın.
5. `Delete` ana listede **Listeden kaldır**, Geçmiş’te **Geçmişten kaldır** onayını açar. İlki kaydı Geçmiş’te tutar, ikincisi kaydı ve segment bilgilerini SQLite’tan siler. **Dosyayı da sil** kapalı başlar. **Geçmişi temizle** arama dışında kalan geçmişi de kapsar.
6. **Panoyu izle** varsayılan olarak kapalıdır. Açarsanız kopyalanan adresleri onayınıza sunar. Pencereyi küçültmek uygulamayı bildirim alanına alır. Tamamen kapatmak için **Çıkış** seçeneğini kullanın.

### Canlı indirme penceresi

İndirme satırına çift tıklayın. Aynı dosyaya yeniden çift tıklamak açık pencereyi öne getirir. Üstte genel ilerleme ve bölüm çubuğu, ortada son 60 saniyenin hız grafiği, altta her bağlantı için numara, indirilen bayt, ilerleme, hız ve durum gösterilir. Pencereyi kapatmak indirmeyi durdurmaz. **Bitince pencereyi kapat** varsayılan olarak açıktır. İşareti kaldırırsanız tamamlanan işin penceresi açık kalır. İptal veya listeden kaldırma pencereyi kapatır.

### Uyarlanabilir bağlantı sayısı

Ayarlar’daki otomatik azaltma varsayılan olarak açıktır. Aynı kaynakta 429 veya 503 gelirse yeni istek sınırı örneğin 8 → 4 → 2 → 1 düşer. Açık akışlar tamamlanır. Bu yüzden bağlantı tablosunda sekiz parça görürken yalnız dört bağlantı etkin olabilir. On ardışık başarılı istekten sonra sınır eski değerine döner. 408 yeniden deneme beklemesini korur ve başarı serisini keser. Kaynak, ilk URL’nin şeması, sunucusu ve portuyla belirlenir. Uyarlama oturum belleğindedir. Kayıtlı parça sınırları değişmez.

## Geliştirme sürümünde video indir

Bu bölüm kaynaktan derlenen Windows uygulamasını (0.12.1) ve ona ait eklentileri anlatır. Hazır ZIP’ten videoyu oynatmadan indirmek için [tek Chrome eklentisi rehberini](extension/browser-mode/README.md) kullanın.

1. İndirme izniniz olan herkese açık videoyu açın ve oynatın. YouTube, Shorts, X, TikTok ve Instagram Reels bağlantıları tanınır. Akışta yanlış gönderi görünürse videonun kendi sayfasını açın.
2. Tarayıcıda idmLite simgesine tıklayın. Öne çıkan videonun adını kontrol edin. **En iyi kalitede indir** seçeneğine basın. Eklenti olmadan da idmLite içindeki **Video indir** penceresine bağlantıyı yapıştırabilirsiniz.
3. İlk kullanımda **Araçları al ve indir** düğmesiyle yaklaşık 187 MB indirmeyi onaylayın. [yt-dlp](https://github.com/yt-dlp/yt-dlp), [FFmpeg](https://github.com/GyanD/codexffmpeg) ve [Deno](https://github.com/denoland/deno) GitHub üzerinden alınır. Sabit SHA-256 değerleri doğrulanır. Araçlar kullanıcıya özel `%LOCALAPPDATA%\idmLite\VideoTools\012` dizininde tutulur. Silmek için uygulamayı kapatıp bu dizini kaldırabilirsiniz.
4. Sonraki videolarda **İndir** düğmesi yeterlidir. Video işini indirme listesinde izleyebilirsiniz. Uygulama erişilebilen en yüksek çözünürlüğü seçer, gerekiyorsa sesi ve görüntüyü FFmpeg ile birleştirir. Çıktıyı kontrol eder ve SHA-256 özetiyle Video klasörüne kaydeder.

Eklenti, görünür oynatıcıları ve son oynatmayı dikkate alır. **Dosyaları ve videoları göster** seçeneği yalnızca ayarladığınız uzantılara uyan tekil dosyaları gösterir. Gezinme ve öneri bağlantıları eklenmez. Dosya uzantısı, sunucunun isteği mutlaka kabul edeceğini garanti etmez.

![Yerel video denemesinde oynatılan videoyu gösteren eklenti](docs/video-popup.png)

### Başlangıç ve güncellemeler

**Ayarlar → Windows açıldığında bildirim alanında başlat** varsayılan olarak kapalıdır ve yalnız bu Windows hesabını etkiler. **Açılışta yeni sürümü kontrol et** açıksa oturum başında bir kez [sürüm bilgisi](https://godbutdemi.github.io/idm-lite/version.json) alınır. İndirme adresleriniz gönderilmez. Güncelleme mevcutsa özet gösterilir ve onayınızla indirme sayfası açılır. Uygulama kendiliğinden kurulmaz.

## Geliştirme sürümünde tarayıcı eklentisi

Bu bölümdeki **Araçlar** menüsü, çerez aktarımı, sabit eklenti kimliği ve elle test adımları kaynaktan derlenen sürüme aittir. Hazır Windows ZIP’i için [KUR.cmd adımlarını](#zipten-başlama) izleyin.

**Windows uygulama denetimi ana programı veya yerel aracı engelleyebilir.** Böyle bir durumda tarayıcının normal indirme özelliğini kullanın. Aşağıdaki adımlar uygulamanın çalışmasına izin verilen bir Windows kurulumu içindir. Güvenlik ayarlarını değiştirmeyin.

### Chrome ve Edge

1. Uygulamada **Araçlar → Tarayıcı eklentisini kur** seçeneğini kullanın. İsterseniz **Araçlar → Eklenti kurulumu** ile rehbere dönün.
2. Açılan klasörü not edin. Chrome’da adres çubuğuna `chrome://extensions`, Edge’de `edge://extensions` yazın. Rehberde Chrome adresini kopyalama ve klasörü yeniden açma düğmeleri vardır.
3. **Geliştirici modu** seçeneğini açın. **Geliştirici modu uyarısı normaldir.** Paketlenmemiş eklentiyi kullanırken bu modu kapatmayın.
4. **Paketlenmemiş öğe yükle** seçeneğini kullanın. Edge’de düğme adı sürüme göre farklı görünebilir.
5. Rehberin açtığı **`%LOCALAPPDATA%\idmLite\BrowserExtension\chrome`** klasörünü seçin. İçinde `manifest.json` olmalıdır. **Klasörü taşımayın**. Chrome ve Edge aynı klasörü kullanır. Açık sayfaları yenileyin.
6. idmLite açıkken rehberde yerel kayıt, ilk ping ve bağlantı durumlarını kontrol edin. Üçü de yeşil olmalıdır. Simgeden otomatik yakalamayı, **Bu sitede yakala** seçeneğini ve bağlantıların yanındaki **+ Ekle** düğmesini yönetebilirsiniz. Site istisnası alt alanları da kapsar.

İlk açılışta ana listede küçük bir eklenti önerisi gösterilir. Ping geldiğinde durum güncellenir. Rehber yalnızca siz istediğinizde açılır.

### Firefox

Firefox 140 ve üzerinde önce uygulamada **Eklenti kur** adımını uygulayın. `about:debugging#/runtime/this-firefox` → **Geçici eklenti yükle** ile `%LOCALAPPDATA%\idmLite\BrowserExtension\firefox\manifest.json` dosyasını seçin. Yeniden başlatınca geçici yükleme silinir. Firefox’un normal sürümünde kalıcı, mağaza dışında dağıtım için AMO üzerinden **unlisted** imzası gerekir. Bu paket imzalı XPI içermez. [Mozilla imzalama ve dağıtım belgesi](https://extensionworkshop.com/documentation/publish/signing-and-distribution-overview/).

### İndirme ve bağlantı uyarısı

- Bağlantıya sağ tıklayıp **idm-lite ile indir** seçin veya uygun bir dosya bağlantısının üstüne gelince **+ Ekle** düğmesini kullanın. Boş alandaki **Sayfadaki dosyaları ve videoları göster** yalnız açık belgedeki ilk 500 farklı dosyayı ve ayrı bir bölümde videoları gösterir. Başka sayfaları indirmez.
- Otomatik yakalama standart indirmelerde etkindir. Gizli pencereler, duraklatılmış ve bitmiş işler, `blob:` ve `data:` kaynakları atlanır. Sağ tık ve listeden elle ekleme açık kullanıcı işlemleridir. Ad, boyut ve MIME türü önizlemedir. Varsa son URL kullanılır. Sunucunun döndürdüğü ad geçerlidir.
- Masaüstü uygulaması kapalıysa aktarım uygulamayı başlatmayı dener. **URL ekle** penceresi görününce tarayıcının indirmesi iptal edilir. Dosyayı almak için pencerede **URL ekle** düğmesine basın. Bu aşamada vazgeçerseniz tarayıcı indirmesi otomatik olarak yeniden başlamaz.
- Yardımcı başlatılamazsa tarayıcı indirmeyi sürdürür. Eklenti bildirim verir ve simge menüsünde kırmızı bir satırla **Araçlar → Eklenti kurulumu** yolunu gösterir. Kurulum penceresi Windows ilke engelini, başladıktan hemen sonra kapanmayı ve diğer hataları ayrı gösterir. Erken kapanma tek başına bir engel kanıtı değildir. Uyarıya tıklamak kurulum isteğini uygulamaya iletir. Araç yanıt vermezse yerel yardım sayfası açılır ve yalnız `idmlite://setup` adresi denenir. Tarayıcı ikinci bir tıklama veya Windows uygulamasını açma onayı isteyebilir. Kayıt henüz hiç yapılmadıysa **idmLite.exe → Araçlar → Eklenti kurulumu** yolunu kullanın.
- Eklenti her 5 saniyede ping gönderir. Uygulama kapalıyken normal ping onu tekrar açmaz. Bağlantı kesilince 3 saniye sonra yeniden denenir. Üç ardışık kesintide simge kırmızı olur. Son beş kabul edilmiş aktarımın adı ve alan adı tarayıcıdaki yerel depoda görünür. Bu liste indirme sonucunu göstermez.

### Son beş indirme ve yakalanan dosyalar

Eklenti simgesine tıkladığınızda, açık uygulamadaki en yeni beş görünür kayıt yaklaşık 1,5 saniyede bir güncellenir. Her satırda duruma uygun **Duraklat**, **Sürdür**, **Başlat**, **Yeniden dene** veya **İptal** düğmeleri bulunur. İptal onay ister. Uygulama kapalıysa son beş yerel aktarım salt okunur görünür.

**Yakalanacak dosya uzantıları** bölümünde örneğin `zip, pdf, tar.gz` girip kaydedin. 1–128 uzantı desteklenir. **Varsayılana dön** ilk listeyi geri yükler. Liste tarayıcıda saklanır. Otomatik yakalama ve dosya listesi ve bağlantı üstündeki Ekle düğmesi için kullanılır. Sağ tıkla elle ekleme kullanılabilir.

### Dosya indirmelerinde otomatik çerez aktarımı

**Varsayılan olarak kapalıdır.** Kaynaktan derlenen Chrome, Edge ve Firefox eklentilerinde site başına açılır. Oturum çerezleri hesabınıza erişim verebilir. Yalnızca güvendiğiniz sitelerde ve kendi bilgisayarınızda kullanın. Hazır ZIP’teki birleşik Chrome eklentisi bu özelliği içermez.

1. Uygulamayı, yerel yardımcıyı ve eklentiyi aynı kaynak sürümünden güncelleyin. **Araçlar → Tarayıcı eklentisini kur** adımını uygulayın. Tarayıcıda eklentiyi yeniden yükleyin ve yeni izinleri inceleyin.
2. Dosyanın sunulduğu HTTPS sitesinde idmLite simgesini açın. **İndirmeleri yakala** ve **Bu sitede yakala** açıkken **Bu sitenin çerezlerini aktar** anahtarını açıp gösterilen adresi onaylayın. Aynı anahtardan kapatabilirsiniz.
3. Sitedeki bir dosyayı normal şekilde indirin. Uzantısı yakalama listesinde olmalıdır. Masaüstünde açılan **URL ekle → İstek başlıkları** bölümünde Cookie alanı maskelidir. İçeriği değiştirebilir veya temizleyebilirsiniz. Adresi değiştirmek alanı temizler. İndirmeyi başlatmak için formu onaylayın.

İzin son dosya adresinin protokolü, sunucu adı ve portuyla birebir eşleşmelidir. Sayfadan farklı bir dosya sunucusuna yönlendirme olursa sayfanın izni o sunucuya geçmez. HTTP yalnızca yerel deneme adreslerinde desteklenir. Gizli indirmeler, hariç tutulan siteler, video komutları, sağ tık ve **Ekle** düğmesi tarayıcı çerezlerini okumaz.

### İzinler ve protokol v2

Masaüstü eklentilerinin iki manifestinde de `cookies` ve `host_permissions: ["<all_urls>"]` izinleri vardır. Bunlar geniş izinlerdir. Eklenti onaylanan yakalamada yalnız son dosya URL’si için eşleşen çerezleri, varsa HttpOnly değerleriyle birlikte alır. Çerez yoksa veya API hata verirse `cookieHeader` boş kalır ve aktarım sürer. Eklenti günlüğüne değerler yazılmaz.

- `com.idmlite.bridge` aracının dosyaları ve `app.json` içindeki uygulama yolu `%LOCALAPPDATA%\idmLite\native` altında tutulur. Kayıtlar yönetici yetkisi gerektirmeden HKCU’da Chrome, Edge ve Mozilla’nın `NativeMessagingHosts` anahtarlarına yazılır. Kurulum bağlantısı için `HKCU\Software\Classes\idmlite` kullanılır. [Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) ve [Mozilla Native Messaging](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_messaging).
- Tarayıcı ile araç arasında 4 bayt little-endian uzunluk ve UTF-8 JSON, araç ile WPF arasında `\\.\pipe\idmLite` üzerinden bir satır UTF-8 JSON ve yanıt kullanılır. Windows hesabı, istemci işlem kimliği, çalıştırılabilir dosyanın yolu ve paketle aynı SHA-256 özeti denetlenir. Yardımcı, çerez içeren bir iletiyi aktarmadan önce karşıdaki uygulamanın kayıtlı EXE yolunu da kontrol eder.
- Dosya için `addDownload` isteğinde `cookieHeader` en fazla 8.000 karakterdir. Başlık, URL ve diğer tüm alanlarla birlikte JSON en fazla 8.192 UTF-8 bayt olabilir. Sınır aşılırsa ömrü en kısa çiftler bütünüyle çıkarılır. `cookieTruncated: true` formda uyarı gösterir. Alanı içermeyen eski v2 iletileri geçerlidir. Video ve kontrol komutları bu alanı kabul etmez.
- İsteklere `protocolVersion: 2` ve yanıtı eşleştirmek üzere `requestId` eklenir. Farklı sürüm, geçersiz tür, bilinmeyen eylem veya kimlik reddedilir. Liste yanıtı en fazla 256 KiB’tır. İstek sınırı 8 KiB olarak kalır.
- Yalnız v2 yerel araç üzerinden aşağıdaki örnek iletiler gönderilir. Üçüncü taraf doğrudan Node istemcisinin reddini sınamak için uygulama açıkken `node scripts/browser-pipe-demo.mjs` çalıştırın.

```jsonl
{"protocolVersion":2,"type":"list","requestId":"items"}
{"protocolVersion":2,"type":"action","requestId":"op","id":"7fef9748-c035-4022-a078-0f59396d793e","action":"pause"}
```

`addDownload` mesajındaki isteğe bağlı `video: true` alanı masaüstünde video onayını açar. Tek HTTP(S) adresi gerekir. Farklı bir son adres veya çerez gönderilemez. `ping` bağlantı kontrolü, `addDownload` kullanıcıya sunulacak URL formudur. `list` yanıtındaki `downloads` dizisi en yeni 50 görünür kaydı içerir. Alanlar `id`, `filename`, `state`, `progress` (%0–100), `speed` (bayt/sn) ve bilindiğinde `totalBytes` değerleridir. URL, tam yol ve başlıklar listelenmez. `action` için `pause`, `resume`, `cancel` ve `remove` geçerlidir. Sonuncusu listeden kaldırır, geçmişi ve tamamlanmış hedef dosyayı korur. Etkin kayıt kaldırılırsa işlem durur ve parçalar temizlenir.

- Chrome ve Edge kimliği `dedgkbcnjbhkjanolgffmdmjlamefpnc` olarak sabittir. [Manifest key](https://developer.chrome.com/docs/extensions/reference/manifest/key) alanında yalnız açık RSA anahtarı vardır. Bu alanı silmeyin. Dosya konumundan bağımsız kimlik ile yerel aracın tek izinli kaynağını eşleştirir. Firefox’un tek izinli kimliği `idmlite@idmlite.local` değeridir.

Yeni bir türev proje için ayrı açık anahtar üretmek isterseniz PowerShell 7’de aşağıdaki komutları kullanın. Mevcut kullanıcılar anahtar üretmez. Çıktıyı Chromium manifestindeki `key` alanına yazın. Yeni kimliği uzantılar sayfasından doğrulayın, `BrowserInstall.Origin` ile kimlik testini güncelleyin ve yerel aracı yeniden kaydedin.

```powershell
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
try { [Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()) }
finally { $rsa.Dispose() }
```

### Geliştirme eklentisini kaldırma ve güncelleme

Kaldırmak için tarayıcıdaki uzantılar sayfasından idmLite’ı kaldırıp uygulamada **Araçlar → Eklentiyi kaldır** seçeneğini onaylayın. Bu işlem uygulamanın kendi yardımcı dosyalarını ve kayıtlarını temizler. İndirmeler korunur. Aynı uygulama konumundaki güncellemelerde eklenti klasörü yenilenir. Tarayıcıda eklentiyi yeniden yükleyin. 0.11 sürümünden geçiyorsanız eski ZIP’in içinden yüklenen uzantıyı bir kez kaldırıp yeni sabit klasörü seçin. Uygulamayı taşıyorsanız önce eski kopyadan kaydı kaldırın, sonra yeni klasörden tekrar kurun.

### Elle tarayıcı testi

Her satırı Chrome, Edge ve Firefox’ta temiz bir test profiliyle tekrarlayın. Tarayıcının **Downloads** klasörüyle uygulamanın hedefini ayrı tutun. Her satırdan önce ve sonra her iki dizinde gizli dosyaları da denetleyin. **Her senaryoda** sıfır baytlık dosya, `.crdownload`, `.part`, mükerrer kopya veya beklenmeyen dosya kalırsa sonucu başarısız kaydedin. Testler kullanıcının klasörlerinden dosya silmez.

Proje kökünde Node.js 22 veya üstüyle `node scripts/browser-fixture.mjs` çalıştırın. `http://127.0.0.1:18763/start` sayfasını açın. Çıktıdaki SHA-256 ile indirilen dosyayı `Get-FileHash -Algorithm SHA256 -LiteralPath .\idmLite-normal.csv` komutuyla karşılaştırın. Her denemede boş bir hedef kullanın. Sunucuyu Ctrl+C ile kapatın.

| Senaryo | Beklenen davranış | Tarayıcı Downloads içinde yeni dosya |
| --- | --- | --- |
| Normal CSV, yakalama açık | Bir URL formu, onaydan sonra idmLite’ta tek CSV | Yok |
| Yakalama kapalı | Tarayıcı normal indirir, form açılmaz | Bir tam CSV |
| Uygulama kapalı, araç kayıtlı | Uygulama açılır ve bir form gösterir | Yok |
| 127.0.0.1 hariç | Yalnız tarayıcı indirir | Bir tam CSV |
| Aynı bağlantıya iki saniyede iki tıklama | Tek form ve tek indirme | Yok |
| Hover | **+ Ekle** form açar, ayar kapanınca düğme görünmez | Yok |
| Referer zorunlu CSV | Kaynak sayfa `/start`, sonuç `idmLite-source.csv`, özet eşleşir | Yok |
| Araç yok veya engelli | Tek uyarı, tıklayınca kurulum veya yerel yönerge, indirme kaybolmaz | Bir tam CSV |
| Referer ve deneme çerezi | Sayfayı yenileyin, 60 saniye içinde ilgili CSV’ye tıklayın. Tarayıcı ve uygulama test sunucusundan ayrı ayrı geçici çerez alır | Yok |
| Otomatik çerez | Yerel profilde `txt` uzantısını ekleyin. `/set-httponly` sayfasında aktarımı açın ve `/echo-cookie` bağlantısını indirin. WPF formunu onaylayın. idmLite’ın kaydettiği `fixture.txt` içinde yalnızca `oturum=ABC123` olmalı. Aktarımı kapatıp tekrar deneyince formdaki alan boş olmalı. | Yok |
| Popup işlemleri | Hız sınırı koyup duraklatın, sürdürün, iptali onaylayın. Ana liste aynı durumu gösterir | Yok |
| Uzantı ayarı | CSV’yi çıkarın, yeniden deneyin, ardından varsayılana dönün | Filtre kapalıyken bir tam CSV |

Bu tablo beklenen sonuçları gösterir. Bu paket için gerçek tarayıcı testi yapıldığı anlamına gelmez.

## Veriler ve gizlilik

ZIP’teki `config.json` taşınabilir modu etkinleştirir. Ayarlar ve `state.db` programın yanında, geçici parçalar indirme klasöründeki `.idmLite` altında tutulur. EXE’nin yanında `config.json` bulunmazsa uygulama `%APPDATA%\idmLite` dizinine döner. İndirmelerinizi veya kişiselleştirilmiş klasörünüzü paylaşmak yerine özgün ZIP’i iletin.

Geçmişte URL’ler, kaynak sayfalar ve yönlendirmeler bulunabilir. Veritabanını herkese açık paylaşmayın. Hazır ZIP’teki Chrome eklentisi çerez aktarmaz. Geliştirme sürümünde tarayıcıdan aktarılan çerezler yalnızca o işin belleğinde tutulur. İlk dosya adresi dışındaki yönlendirmelerde bu başlık kullanılmaz. Uygulama yeniden başlatılırsa oturum gerektiren iş için yeni bir yakalama gerekebilir. Elle URL eklerken girilen çerezler bekleyen işlerde Windows DPAPI ile geçerli kullanıcıya bağlı olarak saklanır.

## Hata bildirimi ve günlükler

**Yardım → Hakkında** penceresindeki sürüm ve sekiz karakterlik commit kimliğini, Windows sürümünü, tekrarlama adımlarını ve hata metnini yazın. Uygulama açılmıyorsa ZIP’in adını ve SHA-256 özetini paylaşın. Günlükler taşınabilir modda da `%APPDATA%\idmLite\logs` klasöründedir. Dosya adı `idmLite-yyyy-MM-dd.log` biçimindedir. Yalnızca gerekli satırları paylaşın. Güvenlik sorunları için [özel bildirim yolunu](SECURITY.md) kullanın.

## Geri bildirim

**Yardım → Geri bildirim** penceresinde Hata, Öneri veya Diğer kategorisini seçin. Açıklama zorunlu, yanıt e-postası isteğe bağlıdır. **Sürüm ve Windows bilgisini ekle** açık, **Günlük dosyasını ekle** kapalı başlar. Gönderilecek metni ve alıcıyı göndermeden önce kontrol edin. Parola, çerez veya özel bağlantı paylaşmayın.

Günlükler yalnızca saat ve tanımlı olay adları içerir. Günün ilk kaydında son yedi takvim gününden eski uygulama günlükleri temizlenir. Pencereden günlük klasörünü açabilirsiniz. Paylaşımı seçerseniz bugünkü dosyanın son 8 KiB’ındaki tanınan satırlar JSON içinde metin olarak eklenir.

**Gönder** düğmesi önizlemedeki içeriği HTTPS üzerinden FormSubmit’e iletir. Aynı uygulama oturumunda iki deneme arasında en az 30 saniye beklenir. Gönderim başarısız olursa yazdıklarınız pencerede kalır. Panoya kopyalayabilir veya varsayılan e-posta uygulamasını açabilirsiniz. Uzun iletilerde tam metin panoya alınır ve e-posta taslağına yapıştırmanız istenir.

### Geri bildirim servisini yapılandırma

1. [Feedback.cs](src/IdmLite.Core/Feedback.cs) içindeki `// BURAYI DOLDUR` yorumunun altındaki `FeedbackConfig` bölümünü açın. Kendi dağıtımınızda `Recipient` alanını yönettiğiniz e-posta adresine ayarlayın.
2. FormSubmit adresle çalışır. `ApiKey` boş kalabilir. İlk gerçek gönderimden sonra alıcıya gelen aktivasyon bağlantısını onaylayın. İsterseniz [FormSubmit’in sağladığı form kimliğini](https://formsubmit.co/documentation) `ApiKey` alanına yazın. Bu değer dağıtılan uygulamadan okunabilir. Gizli anahtar veya SMTP parolası koymayın.
3. Uygulamayı yeniden derleyin. [AJAX uç noktası](https://formsubmit.co/ajax-documentation) JSON kabul eder. Servisin olumlu yanıtı isteği kabul ettiğini gösterir. Posta kutusuna teslim ayrıca doğrulanmalıdır. Otomatik testler gerçek mesaj göndermez.

## Kaynaktan derleme

Windows x64 üzerinde [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) ve PowerShell 7 kullanın. SDK depoya dahil edilmez. İlk geri yükleme NuGet erişimi gerektirir. Proje kökünden çalıştırın.

```powershell
dotnet restore IdmLite.sln
dotnet build IdmLite.sln -c Release --no-restore
dotnet test IdmLite.sln -c Release --no-build
node --test tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs
node scripts/browser-fixture.mjs --check
# İsteğe bağlı. playwright-core, Playwright Chromium ve PATH üzerinde ffmpeg gerekir.
node --test tests/browser/extension-capture.cjs tests/browser/video-capture.cjs
dotnet run --project src/IdmLite.App -c Release --no-build
```

Eklenti testleri için Node.js 22+ yeterlidir. Tarayıcı olayları ve yerel port taklit edilir. Gerçek yerel araç ve uzantıların birlikte kullanımı için aşağıdaki **publish** adımıyla üretilen klasörden başlatın. Sıradan `dotnet run` çıktısı yerel araç paketini içermez.

Motor ve geri bildirim testlerini ayrı çalıştırmak için `dotnet test tests/IdmLite.Tests -c Release` komutunu kullanın. HTTP senaryoları yerel bir `HttpListener` ile 100 MiB indirmeyi, sekiz bağlantıyı, %40’ta süreç kapanmasını, yeniden başlatmayı ve SHA-256 eşleşmesini sınar. Geri bildirim testleri sahte gönderici ve HTTP işleyicisi kullanır.

### Windows testleri ve paket üretimi

Temiz bir çalışma dizininde, Release derlemesinden sonra aşağıdaki komutları çalıştırın. Test betiği eksik veya engellenmiş sonuçları başarısız sayar. Paket üretimi yalnız `artifacts\windows` altına taşınabilir ZIP ve dış özet dosyasını yazar.

```powershell
./scripts/test-windows.ps1 -Configuration Release
# İsteğe bağlı. İlk çalıştırmada video araçlarını indirir, yerel HLS örneğini sınar.
./scripts/test-video.ps1
./scripts/package-portable.ps1
./scripts/test-manual-portable.ps1
./scripts/test-manual-portable.ps1 -WithoutBrowser
./scripts/test-portable.ps1 -RequireManifest
./scripts/test-native-host.ps1
```

`test-portable.ps1` ZIP’i her seferinde yeni klasöre açar, özetleri karşılaştırır, WPF penceresini ve tarayıcı bağlantısını ayrı ayrı sınar. Sonuçlar `TestResults/windows-portable.json` dosyasına, oluşturulabildiyse örnek verili pencere görüntüsü `TestResults/idmLite-preview.png` dosyasına kaydedilir. CI sürüm yayımlamaz ve etiket oluşturmaz.

GitHub Pages, doğrulanmış Windows 0.11.0 paketini ve birleşik Chrome eklentisini [paket betiği](extension/browser-mode/package.py) ile tek `idmLite.zip` olarak sunar. Yalnızca depo sahibinin elle başlatabildiği [indirme iş akışı](.github/workflows/download.yml), oluşan arşivin dosya özetlerini Windows’ta hazırlanan listeyle karşılaştırır. Dağıtım değiştiğinde beklenen özetleri ve [indirme sayfasını](docs/download/index.html) birlikte güncelleyin.

`test-manual-portable.ps1` önce ZIP’i ve içindeki dosyaları doğrular. Yerel bir HTTP sunucusundan gerçek **URL ekle** penceresiyle 128 KiB indirir, dosyanın tamamını ve SHA-256 özetini karşılaştırır. `-WithoutBrowser` seçeneği yalnızca yeni test kopyasından eklenti DLL’sini ayırır. Windows güvenlik ilkeleri değişmez. Sonuçlar ve ekran görüntüleri `TestResults/manual-full.*` ve `TestResults/manual-without-browser.*` dosyalarındadır. Eksik dosya testi gerçek bir SAC engelini kanıtlamaz.

## Kararlar

- Her dağıtımda `native-host\IdmLite.NativeHost.exe` tek dosyadır. .NET 8 kendi çalışma zamanını içerir, kırpma kapalıdır. [Yerel kitaplıkların açılması](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) ilk çalıştırmada .NET tarafından yönetilir. `CrashWorker.dll` yalnız çökme testinde çalışır.
- Tek dağıtım biçimi taşınabilir ZIP’tir. Bu şekilde kurucu çalıştırmak gerekmez. `scripts/check-app-control.ps1` erişilebilen Windows olaylarını `TestResults/app-control.json` dosyasına yazar.
- Aktarım için kullanıcıya özel Windows pipe kullanılır. Tarayıcı, WPF formunun açıldığına dair yanıtı almadan kendi indirmesini iptal etmez. Böylece bağlantı hatasında dosya tarayıcıda kalır.
- Geliştirme sürümünde otomatik çerez aktarımı varsayılan olarak kapalıdır. [Siteye özel izin](#dosya-indirmelerinde-otomatik-çerez-aktarımı) tarayıcının yerel ayarlarında tutulur. Çerez değerlerini veya özel bağlantıları hata raporlarında paylaşmayın.
- HTTP isteklerini `HttpClient` yürütür. C# motoru segmentleri aynı `download.part` dosyasındaki ayrı konumlara yazar. Diske yazılan konumlar SQLite’a kaydedilir. Devam sırasında eski parça dosyaları içeri alınır. SHA-256 hesaplanır ve aynı diskte yeniden adlandırma yapılır. Destekleyen dosya sistemlerinde Windows İnternet bölgesi işareti (`ZoneId=3`) eklenir. Arayüz WPF ve WPF-UI kullanır.
- Çalışma zamanı pakete dahildir. WPF kaynaklarını korumak için kırpma kapalıdır. ReadyToRun açık olduğundan paket boyutu daha büyüktür.
- Tek indirme kaydı hem ana listede hem geçmişte kullanılır. Başarılı yeniden deneme ana listede kalır ve geçmişten çıkar. Toplu silme onay anında gösterilen kayıtlar ve dosya yollarıyla sınırlıdır.
- Geri bildirim, indirme oturumundan ayrı bir HTTP istemcisi kullanır. Çerezler aktarılmaz. Hata durumunda kendiliğinden tekrar gönderim yapılmaz.

## Bilinen sınırlar

- Windows yalnızca `IdmLite.Browser.dll` dosyasını engellerse veya dosya eksikse otomatik yakalama, eklenti rehberi ve kurulum devre dışı kalır. Ana pencere **URL ekle** ile indirmeye devam eder. Başka bir kopya açmaya çalışırsanız bildirim alanından mevcut pencereye geçmeniz gerekebilir.
- **Smart App Control** ana programı veya zorunlu bir bileşeni engellerse program açılamaz. Bu durumda güvenlik ayarlarını değiştirmeyin. İmzasız test bileşenleri de engellenirse Windows xUnit testleri çalışamayabilir.
- Giriş gerektiren sitelerde **URL ekle → İstek başlıkları** bölümünden çerezi elle girebilirsiniz. Çerezler hesap erişimi sağlayabilir. Yalnızca güvendiğiniz doğru hedefle kullanın. Bazı siteler yine 403 döndürebilir.
- Zamanlayıcı uygulama açıkken çalışır. Bilgisayarı uyandırmaz. Aralık veya boyut bilgisi sunmayan kaynaklarda kesinti sonrası indirme baştan başlayabilir.
- Eski parçaların taşınması ve video birleştirme işlemleri ek disk alanı gerektirebilir. Devam eden işlerin mutlak hedef yolları taşınabilir dizin değiştiğinde otomatik olarak güncellenmez.
- Site tarama ve torrent desteklenmez. Tek tıkla indirme yalnızca YouTube, X, Instagram Reels ve TikTok’ta herkese açık, kaydetme hakkınız olan tekil videolar içindir. Devam eden canlı yayınlar, DRM korumalı içerikler ve giriş veya ödeme gerektiren videolar desteklenmez. Site değişiklikleri ve Windows denetimleri indirmeyi engelleyebilir. Video yardımcısı Chrome oturumunu kullanmaz.
- Masaüstü geliştirme sürümünde video duraklatıldıktan sonra baştan başlar. Hız sınırı iş başlangıcında işlem başına uygulanır, ayrı ses ve görüntü indirilirken gösterge yeni akışa geçer.
- Firefox’ta küçük dosyalar yakalanmadan bitebilir. Tarayıcının iptal ettiği geçici dosyaları temizlemesi kendi sürümüne ve ayarlarına bağlıdır. Eklenti Downloads dizininden doğrudan dosya silmez.
- Araç için azami bağlantı süresi 5 saniyedir. İletiler 8 KiB’ı aşarsa, aynı anda sekiz URL penceresi açıksa veya uygulama yanıt vermezse otomatik yakalama başarısız olabilir. Birden fazla taşınabilir kurulumdan yalnız biri kayıtlı olabilir.

## Katkı ve lisans

[Katkı rehberi](CONTRIBUTING.md) ile başlayın. [Hata](.github/ISSUE_TEMPLATE/hata.md) ve [öneri](.github/ISSUE_TEMPLATE/oneri.md) şablonları ile [değişiklik günlüğü](CHANGELOG.md) depoda bulunur.

idmLite [MIT lisanslıdır](LICENSE). Bağımlılıkların lisansları [üçüncü taraf bildirimlerinde](THIRD-PARTY-NOTICES.md) listelenir.

[Teknik notlar ve imzalama](docs/SIGNING.md)
