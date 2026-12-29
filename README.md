# idmLite

**0.11.0 — imza bekleniyor, kararlı sürüm değil**

Windows xUnit doğrulaması **engelli — gerçek sertifika bekleniyor**. Smart App Control açıkken geçici imza yeterli olmadı. Kurucu ve taşınabilir ZIP henüz yayımlanmadı. [Sürüm notları](docs/RELEASE-NOTES-0.11.0.md) · [Güvenlik bildirimleri](SECURITY.md) · [İmzalama adımları](docs/SIGNING-STEPS.md)

Windows 10 ve 11 x64 için açık kaynaklı, çok bağlantılı HTTP/HTTPS indirme yöneticisi. Türkçe ve İngilizce arayüz, açık ve koyu tema sunar. Hesap ve abonelik gerekmez.

![idmLite koyu temada indirme listesi ve kategori filtreleri](docs/idmLite.png)

*Windows 11’de klasör sürümünün örnek kayıtlarla oluşturduğu görüntü.*

## Kurulum

Windows 10/11 x64 için paketler .NET 8 masaüstü çalışma zamanını içerir. Ayrı .NET kurulumu gerekmez. Yayımlanmış sürümler [Releases](../../releases) bölümünde yer alır. Deneme paketlerinde önce aşağıdaki özeti kontrol edin.

| Paket | Kullanım |
| --- | --- |
| **Taşınabilir ZIP** | `idmLite-0.11.0-win-x64-portable.zip` arşivinin **tamamını** boş ve yazılabilir bir klasöre çıkarın. `idmLite.exe` dosyasını bu klasörden açın. DLL’leri, alt klasörleri ve `config.json` dosyasını EXE’nin yanında tutun. İlk indirmeler buradaki `Downloads` klasörüne gider. |
| Kurucu | `idmLite-0.11.0-win-x64-setup.exe` yalnızca mevcut kullanıcı için `%LOCALAPPDATA%\idmLite` altına kurulum yapacak şekilde yapılandırılmıştır. Başlat menüsü kısayolu otomatik, masaüstü ve oturum açma kısayolları isteğe bağlıdır. Bu adayın kurulum kontrolü tamamlanmadı. |

**Güncelleme.** Protokol v1’den geçerken önce eski programda **Araçlar → Eklentiyi kaldır** ile yerel aracı kaldırın. Tarayıcıdan eski eklentiyi kaldırıp uygulamayı kapatın. Yeni uygulama, yerel araç ve iki eklentiyi birlikte güncelleyin. Taşınabilir sürümün yeni paketini ayrı bir klasöre açın. Mevcut `config.json`, `state.db`, varsa veritabanı yan dosyaları ve indirme dizinini yedekleyin. Eski çalışma zamanı dosyalarını yeni paketle karıştırmayın. Yarım kalan indirmelerin kayıtlı hedeflerini ve `.idmLite` klasörünü koruyun.

**Kaldırma.** Kurulu sürümü Windows Ayarları → Uygulamalar bölümünden kaldırın. Kaldırıcı programı ve kısayolları temizler. Ayarlar için ayrıca onay ister. Varsayılan yanıt **Hayır**. Sessiz kaldırmada ayarlar korunur. İndirmeler, parçalar, günlükler ve geçmiş veritabanı silinmez. Taşınabilir klasörü silmeden önce içindeki indirilen dosyaları başka yere alın.

## Tarayıcı eklentisi

**Windows uygulama denetimi ana programı veya yerel aracı engelleyebilir.** Böyle bir durumda tarayıcının normal indirme özelliğini kullanın. Aşağıdaki adımlar uygulamanın çalışmasına izin verilen bir Windows kurulumu içindir. Güvenlik ayarlarını değiştirmeyin.

### Chrome ve Edge

1. ZIP’in tamamını kalıcı bir klasöre çıkarın. **idmLite.exe** dosyasını çalıştırın. İlk açılıştaki rehberde **Eklenti kur** düğmesine tıklayın. Rehbere **Araçlar → Eklenti kurulumu** ile dönülebilir. **Araçlar → Tarayıcı eklentisini kur** da aynı kayıt işlemini başlatır.
2. Açılan klasörü not edin. Chrome’da adres çubuğuna `chrome://extensions`, Edge’de `edge://extensions` yazın. Rehberde Chrome adresini kopyalama ve klasörü yeniden açma düğmeleri vardır.
3. **Geliştirici modu** seçeneğini açın. **Geliştirici modu uyarısı normaldir.** Paketlenmemiş eklentiyi kullanırken bu modu kapatmayın.
4. **Paketlenmemiş öğe yükle** seçeneğini kullanın. Edge’de düğme adı sürüme göre farklı görünebilir.
5. EXE’nin yanındaki **`extension\chrome`** klasörünü seçin. İçinde `manifest.json` olmalıdır. **Klasörü taşımayın**. Chrome ve Edge aynı klasörü kullanır. Açık sayfaları yenileyin.
6. idmLite açıkken rehberde yerel kayıt, ilk ping ve bağlantı durumlarını kontrol edin. Üçü de yeşil olmalıdır. Simgeden otomatik yakalamayı, **Bu sitede yakala** seçeneğini ve bağlantıların yanındaki **+ Ekle** düğmesini yönetebilirsiniz. Site istisnası alt alanları da kapsar.

![Windows üzerinde çalışan eklenti kurulum rehberi, ilk kayıt öncesi](docs/idmLite-setup.png)

İlk çalıştırma ve ilk eklenti ping’i sürüm başına ayrı ayrı birer kez rehberi tetikler. İkisi çakışırsa tek pencere kullanılır. İndirme sürüyorsa yeni pencere bekler. **Bir daha gösterme** sonraki sürümler dahil otomatik açılışı kapatır. Elle açılış çalışmaya devam eder.

### Firefox

Firefox 140 ve üzerinde önce uygulamada **Eklenti kur** adımını uygulayın. `about:debugging#/runtime/this-firefox` → **Geçici eklenti yükle** ile `extension\firefox\manifest.json` dosyasını seçin. Yeniden başlatınca geçici yükleme silinir. Firefox’un normal sürümünde kalıcı, mağaza dışında dağıtım için AMO üzerinden **unlisted** imzası gerekir. Bu aday imzalı XPI içermez. [Mozilla imzalama ve dağıtım belgesi](https://extensionworkshop.com/documentation/publish/signing-and-distribution-overview/).

### İndirme ve bağlantı uyarısı

- Bağlantıya sağ tıklayıp **idm-lite ile indir** seçin veya uygun bir dosya bağlantısının üstüne gelince **+ Ekle** düğmesini kullanın. Boş alandaki **Sayfadaki linkleri listele** yalnız açık belgedeki ilk 500 farklı HTTP/HTTPS bağlantısını tarar. Başka sayfaları indirmez.
- Otomatik yakalama standart indirmelerde etkindir. Gizli pencereler, duraklatılmış ve bitmiş işler, `blob:` ve `data:` kaynakları atlanır. Sağ tık ve listeden elle ekleme açık kullanıcı işlemleridir. Ad, boyut ve MIME türü önizlemedir. Varsa son URL kullanılır. Sunucunun döndürdüğü ad geçerlidir.
- Masaüstü uygulaması kapalıysa aktarım uygulamayı başlatmayı dener. **URL ekle** penceresi görününce tarayıcının indirmesi iptal edilir. Dosyayı almak için pencerede **URL ekle** düğmesine basın. Bu aşamada vazgeçerseniz tarayıcı indirmesi otomatik olarak yeniden başlamaz.
- Araç erişilemezse tarayıcı indirmeyi sürdürür. Uyarıya tıklamak kurulum isteğini uygulamaya iletir. Araç yanıt vermezse yerel yardım sayfası açılır ve yalnız `idmlite://setup` adresi denenir. Tarayıcı ikinci bir tıklama veya Windows uygulamasını açma onayı isteyebilir. Kayıt henüz hiç yapılmadıysa **idmLite.exe → Araçlar → Eklenti kurulumu** yolunu kullanın.
- Eklenti her 5 saniyede ping gönderir. Uygulama kapalıyken normal ping onu tekrar açmaz. Bağlantı kesilince 3 saniye sonra yeniden denenir. Üç ardışık kesintide simge kırmızı olur. Son beş kabul edilmiş aktarımın adı ve alan adı tarayıcıdaki yerel depoda görünür. Bu liste indirme sonucunu göstermez.

### Son beş indirme ve yakalanan dosyalar

Eklenti simgesine tıkladığınızda, açık uygulamadaki en yeni beş görünür kayıt yaklaşık 1,5 saniyede bir güncellenir. Her satırda duruma uygun **Duraklat**, **Sürdür**, **Başlat**, **Yeniden dene** veya **İptal** düğmeleri bulunur. İptal onay ister. Uygulama kapalıysa son beş yerel aktarım salt okunur görünür.

**Yakalanacak dosya uzantıları** bölümünde örneğin `zip, pdf, tar.gz` girip kaydedin. 1–128 uzantı desteklenir. **Varsayılana dön** ilk listeyi geri yükler. Liste tarayıcıda saklanır. Otomatik yakalama ve bağlantı üstündeki Ekle düğmesi için kullanılır. Sağ tıkla elle ekleme kullanılabilir.

### İzinler ve protokol v2

İki manifestte de `host_permissions: ["<all_urls>"]` bulunur. Bu, geniş bir site iznidir. İçerik kodu yalnız HTTP/HTTPS sayfalarında bağlantı listesi ve Ekle düğmesi için çalışır. Eklenti **çerez okuma izni istemez ve tarayıcı oturumlarını aktarmaz**. `cookieHeader` boş gelir. Kaynak sayfa belli olduğunda Referer doldurulur. Çerez gerekiyorsa yalnız güvendiğiniz tek hedef için uygulamada elle girebilirsiniz. URL’yi düzenleyince bu alan temizlenir.

- `com.idmlite.bridge` aracının dosyaları ve `app.json` içindeki uygulama yolu `%LOCALAPPDATA%\idmLite\native` altında tutulur. Kayıtlar yönetici yetkisi gerektirmeden HKCU’da Chrome, Edge ve Mozilla’nın `NativeMessagingHosts` anahtarlarına yazılır. Kurulum bağlantısı için `HKCU\Software\Classes\idmlite` kullanılır. [Chrome Native Messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging) ve [Mozilla Native Messaging](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_messaging).
- Tarayıcı ile araç arasında 4 bayt little-endian uzunluk ve UTF-8 JSON, araç ile WPF arasında `\\.\pipe\idmLite` üzerinden bir satır UTF-8 JSON ve yanıt kullanılır. İleti en fazla 8192 bayt, isteğe bağlı Cookie alanı en fazla 4096 karakterdir. Windows hesabı denetlenir. Ana pipe için işletim sisteminden istemci işlem kimliği, çalıştırılabilir dosyanın yolu ve paketle aynı SHA-256 özeti doğrulanır. Bu denetim, uygulamanın iki kopyasını da değiştirebilen bir saldırgana karşı imza güvencesi sağlamaz.
- İsteklere `protocolVersion: 2` ve yanıtı eşleştirmek üzere `requestId` eklenir. Farklı sürüm, geçersiz tür, bilinmeyen eylem veya kimlik reddedilir. Liste yanıtı en fazla 256 KiB’tır. İstek sınırı 8 KiB olarak kalır.
- Yalnız v2 yerel araç üzerinden aşağıdaki örnek iletiler gönderilir. Üçüncü taraf doğrudan Node istemcisinin reddini sınamak için uygulama açıkken `node scripts/browser-pipe-demo.mjs` çalıştırın.

```jsonl
{"protocolVersion":2,"type":"list","requestId":"items"}
{"protocolVersion":2,"type":"action","requestId":"op","id":"7fef9748-c035-4022-a078-0f59396d793e","action":"pause"}
```

`ping` bağlantı kontrolü, `addDownload` kullanıcıya sunulacak URL formudur. `list` yanıtındaki `downloads` dizisi en yeni 50 görünür kaydı içerir. Alanlar `id`, `filename`, `state`, `progress` (%0–100), `speed` (bayt/sn) ve bilindiğinde `totalBytes` değerleridir. URL, tam yol ve başlıklar listelenmez. `action` için `pause`, `resume`, `cancel` ve `remove` geçerlidir. Sonuncusu listeden kaldırır, geçmişi ve tamamlanmış hedef dosyayı korur. Etkin kayıt kaldırılırsa işlem durur ve parçalar temizlenir.

- Chrome ve Edge kimliği `dedgkbcnjbhkjanolgffmdmjlamefpnc` olarak sabittir. [Manifest key](https://developer.chrome.com/docs/extensions/reference/manifest/key) alanında yalnız açık RSA anahtarı vardır. Bu alanı silmeyin. Dosya konumundan bağımsız kimlik ile yerel aracın tek izinli kaynağını eşleştirir. Firefox’un tek izinli kimliği `idmlite@idmlite.local` değeridir.

Yeni bir türev proje için ayrı açık anahtar üretmek isterseniz PowerShell 7’de aşağıdaki komutları kullanın. Mevcut kullanıcılar anahtar üretmez. Çıktıyı Chromium manifestindeki `key` alanına yazın. Yeni kimliği uzantılar sayfasından doğrulayın, `BrowserInstall.Origin` ile kimlik testini güncelleyin ve yerel aracı yeniden kaydedin.

```powershell
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
try { [Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()) }
finally { $rsa.Dispose() }
```

### Eklentiyi kaldırma ve güncelleme

Önce tarayıcıdaki uzantılar sayfasından idmLite’ı kaldırın. Sonra **Araçlar → Eklentiyi kaldır** seçeneğini onaylayın. Uygulama kendi yerel aracı ile Windows kayıtlarını temizler. İndirmeler ve geçmiş korunur. Taşınabilir sürümü taşımadan önce bu işlemi eski klasörde yapın. Yeni klasörden yeniden kaydedin. Başka bir kopyanın sahip olduğu kaydın üzerine yazılmaz.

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
| Popup işlemleri | Hız sınırı koyup duraklatın, sürdürün, iptali onaylayın. Ana liste aynı durumu gösterir | Yok |
| Uzantı ayarı | CSV’yi çıkarın, yeniden deneyin, ardından varsayılana dönün | Filtre kapalıyken bir tam CSV |

Bu tablo beklenen sonuçları gösterir. Gerçek tarayıcılardaki doğrulama durumu [Windows raporunda](docs/WINDOWS-0.11.md) belirtilmiştir.

## Smart App Control

Windows 11’in Akıllı Uygulama Denetimi (SAC), dosyanın çalışmasına izin verirken Microsoft’un uygulama değerlendirmesini ve kod imzasını kullanır. Yeterince tanınmayan ve güvenilir bir yayıncı imzası bulunmayan EXE veya DLL dosyalarını engelleyebilir. Bu proje için geçerli, zaman damgalı yayıncı imzası **yayın şartıdır**. Kendinden imzalı test sertifikası bu şartı karşılamaz. [Microsoft’un SAC açıklaması](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview).

Ana uygulama açılabilirse başlangıçta SAC durumunu salt okunur olarak kontrol eder. Koruma açıksa **Araçlar → Eklenti kurulumu** ekranında “İmzalı sürüm gelene kadar eklenti çalışmayabilir” notunu gösterir. Yerel araç başlatılamazsa eklenti bir bildirim verir, açılır pencerede bağlantı sorununu gösterir ve indirmeyi tarayıcıya bırakır. Ana uygulamanın kendisi engellenirse bu ekran da açılamaz.

**Ayarın yeri, yalnızca bilgi için** — Windows Güvenliği → Uygulama ve tarayıcı denetimi → Akıllı Uygulama Denetimi ayarları. Buradaki **Kapalı** seçeneği tüm bilgisayardaki SAC korumasını etkiler. Tek uygulama için izin verilemez. idmLite kurulumu bu seçimi gerektirmez. Korumayı açık tutun. [Microsoft’un ayarlar ve yeniden etkinleştirme açıklaması](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).

## Windows uyarısı

### Önce SHA-256 doğrulaması

Paketi ve aynı sürümün `SHA256SUMS.txt` dosyasını güvenilir yayın kanalından aynı dizine indirin. Dosya adını doğruladığınız pakete göre değiştirin. PowerShell’de o dizinde çalıştırın.

```powershell
$paket = 'idmLite-0.11.0-win-x64-portable.zip'
$desen = '^([0-9a-fA-F]{64})  ' + [regex]::Escape($paket) + '$'
$satirlar = @(Get-Content -LiteralPath '.\SHA256SUMS.txt' -ErrorAction Stop | Where-Object { $_ -match $desen })
if ($satirlar.Count -ne 1) { throw 'Tek bir doğrulama kaydı bulunamadı.' }
$beklenen = $satirlar[0].Substring(0, 64)
$gercek = (Get-FileHash -LiteralPath $paket -Algorithm SHA256 -ErrorAction Stop).Hash
if ($gercek -ne $beklenen) { throw 'Özet uyuşmuyor. Dosyayı açmayın.' }
"SHA-256 doğrulandı  $gercek"
```

Eşleşme, dosyanın belirtilen özetle tutarlı olduğunu gösterir. Aynı kaynaktan sahte bir özet de indirilebilir. Mümkünse farklı bir güvenilir kanaldaki özetle karşılaştırın. İmzalı dağıtımda yayıncıyı ve imzanın geçerliliğini de kontrol edin. Kaynak veya dosya şüpheliyse çalıştırmayın.

### Hangi uyarı göründü?

- **SmartScreen** yeni veya az indirilmiş uygulamalarda “Windows bilgisayarınızı korudu” uyarısı gösterebilir. Kaynağını doğruladığınız dosya için, Windows bu seçeneği sunuyorsa **Ek bilgi → Yine de çalıştır** yalnız o açılışa yönelik seçimdir. Kuruluş politikası bunu engelleyebilir. Bu bilgisayarda görülen engelde bu seçenek yoktu. Geçerli imza yayıncının kimliğini doğrulamaya yardımcı olur. SmartScreen itibarı kullanımla oluşur. EV sertifikası da anında itibar kazandırmaz. [Microsoft açıklaması](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) ve [uyarı seçenekleri](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/publish-first-app).
- **Smart App Control / Akıllı Uygulama Denetimi** yerel olarak oluşturulan imzasız dosyaları da durdurabilir. Olay Görüntüleyicisi → Uygulama ve Hizmet Günlükleri → Microsoft → Windows → CodeIntegrity → Operational altında dosya yolu, saat ve SHA-256 ile eşleşen **3077** kaydında `VerifiedAndReputableDesktop` ilkesi bu korumayı gösterir. Burada tek uygulamaya özel istisna yoktur. Güvenlik özelliklerini açık tutun ve doğrulanmış, tercihen güvenilir bir yayıncı tarafından imzalanmış sürümü kullanın. Defender dışlaması bu ilkenin kararını değiştirmez. [Microsoft ilkeleri](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/inbox-appcontrol-policies) ve [Smart App Control SSS](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).
- **Defender karantinası** için Windows Güvenliği → Virüs ve tehdit koruması → Koruma geçmişi bölümünde dosya adını, algılama adını ve alınan eylemi inceleyin. Yanlış pozitif doğrulanana kadar dosyayı karantinada tutun. Bu cihazda idmLite için Defender algılaması bulunmadı.

### Yalnız bir dosya için izin

Bu makinedeki Smart App Control kararı için desteklenen tek dosyalık izin adımı bulunmuyor. Başka bir bilgisayarda gerçekten Defender algılaması varsa, ancak Microsoft yanlış pozitifi doğruladıktan ve dosya ile yayıncıyı kontrol ettikten sonra [Koruma geçmişi](https://support.microsoft.com/en-us/windows/security/windows-security/protection-history-in-the-windows-security-app) ekranında ilgili kaydın **Eylemler** bölümünü inceleyin. **Cihazda izin ver** bir algılamaya uygulanabilir ve yalnız tek dosya özetiyle sınırlı olacağı garanti edilmez. Tek dosya sınırı sağlanamıyorsa izin vermeyin. Klasör, uzantı veya işlem için kalıcı dışlama oluşturmayın.

**Defender için tek dosya seçeneği** yalnızca doğrulanmış bir Defender yanlış pozitifinde ve kendi cihazınızda değerlendirilebilir. Önce imzayı ve güvenilir kaynaktan alınan SHA-256 değerini doğrulayın. Windows Güvenliği → Virüs ve tehdit koruması → Ayarları yönet → Dışlamalar → Dışlama ekle veya kaldır → Dışlama ekle → **Dosya** yolunda yalnızca doğrulanan dosyayı seçin. Düzeltme gelince aynı kaydı **Kaldır** ile silin. Bu seçenek dosya yoluna bağlıdır. Dosya değişirse o yola gelen yeni içerik de tarama dışında kalabilir. Bu yüzden indirilenler klasörünü veya bir uzantıyı seçmeyin. Bu işlem burada uygulanmadı ve Smart App Control engelini çözmez. [Microsoft’un kapsam ve risk açıklaması](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/virus-and-threat-protection-in-the-windows-security-app).

### Microsoft’a inceleme bildirimi

1. [Microsoft Security Intelligence dosya gönderim formunu](https://www.microsoft.com/en-us/wdsi/filesubmission) açın. Geliştiriciyseniz **Software developer**, ev kullanıcısıysanız **Home customer** seçin.
2. Gerçek engeli oluşturan ürünü seçin. Bu denemede ürün **Smart App Control**. Yalnızca gerçek bir antivirüs algılamasında yanlış algılama türünü ve koruma geçmişindeki gerçek tehdit adını girin.
3. Yalnızca ilgili dosyayı ve paylaşmaya yetkili olduğunuz bilgileri ekleyin. Formdaki boyut sınırını kontrol edin. İnceleme anındaki 50 MB sınırı bu kurucunun ve ZIP’in boyutundan küçük. Limit aşılırsa farklı bir dosyayı aynı örnekmiş gibi yüklemeyin. Microsoft’un güncel gönderim yönergelerine başvurun.
4. Açıklamaya sürüm, SHA-256, indirme kaynağı, Windows sürümü, olay numarası ve yeniden üretim adımlarını İngilizce yazın. Çerez, kişisel yol, ayar dosyası veya geçmiş eklemeyin. Gönderim kimliğini saklayın. Başvuru otomatik izin veya SmartScreen itibarı sağlamaz.

## Kullanım

1. **URL ekle** veya `Ctrl+N` ile bir HTTP/HTTPS adresi ekleyin. Toplu ekleme için her satıra bir adres yapıştırın. İndirme bağlantısı kaynak sayfaya bağlıysa **İstek başlıkları → Kaynak sayfa** alanını doldurun.
2. Gerekirse bir başlangıç saati veya dosya başına hız sınırı belirleyin. Genel hız, eşzamanlı indirme sayısı ve dosya başına bağlantı sayısı Ayarlar’da bulunur. Hız için `0` sınırsızdır. Varsayılanlar 8 bağlantı ve 3 eşzamanlı indirmedir.
3. **Duraklat** parçaları korur. **Devam et** uzak dosyayı yeniden kontrol eder. **İptal** parçaları siler. Tamamlanan dosyaların SHA-256 özetini **Özellikler** penceresinde görebilirsiniz.
4. Sol menüden durum veya Video, Müzik, Belge, Program, Diğer kategorilerini seçin. `Ctrl+F` ile ad ve URL arayın. `Ctrl` veya `Shift` ile birden çok satır seçin. Sağ tık menüsünden yeniden deneyin, klasörü açın veya adresleri kopyalayın.
5. `Delete` ana listede **Listeden kaldır**, Geçmiş’te **Geçmişten kaldır** onayını açar. İlki kaydı Geçmiş’te tutar, ikincisi kaydı ve segment bilgilerini SQLite’tan siler. **Dosyayı da sil** kapalı başlar. **Geçmişi temizle** arama dışında kalan geçmişi de kapsar.
6. **Panoyu izle** varsayılan olarak kapalıdır. Açarsanız kopyalanan adresleri onayınıza sunar. Pencereyi küçültmek uygulamayı bildirim alanına alır. Tamamen kapatmak için **Çıkış** seçeneğini kullanın.

### Canlı indirme penceresi

İndirme satırına çift tıklayın. Aynı dosyaya yeniden çift tıklamak açık pencereyi öne getirir. Üstte genel ilerleme ve bölüm çubuğu, ortada son 60 saniyenin hız grafiği, altta her bağlantı için numara, indirilen bayt, ilerleme, hız ve durum gösterilir. Pencereyi kapatmak indirmeyi durdurmaz. **Bitince pencereyi kapat** varsayılan olarak açıktır. İşareti kaldırırsanız tamamlanan işin penceresi açık kalır. İptal veya listeden kaldırma pencereyi kapatır.

### Uyarlanabilir bağlantı sayısı

Ayarlar’daki otomatik azaltma varsayılan olarak açıktır. Aynı kaynakta 429 veya 503 gelirse yeni istek sınırı örneğin 8 → 4 → 2 → 1 düşer. Açık akışlar tamamlanır. Bu yüzden bağlantı tablosunda sekiz parça görürken yalnız dört bağlantı etkin olabilir. On ardışık başarılı istekten sonra sınır eski değerine döner. 408 yeniden deneme beklemesini korur ve başarı serisini keser. Kaynak, ilk URL’nin şeması, sunucusu ve portuyla belirlenir. Uyarlama oturum belleğindedir. Kayıtlı parça sınırları değişmez.

## Veriler ve gizlilik

| Veri | Kurulu sürüm | Taşınabilir sürüm |
| --- | --- | --- |
| Ayarlar ve geçmiş | `%APPDATA%\idmLite\config.json` ve `state.db` | EXE’nin yanındaki `config.json` ve `state.db` |
| İndirmeler | Kullanıcının `Downloads\idmLite` klasörü | İlk ayarda EXE’nin yanındaki `Downloads` |
| Geçici parçalar | Hedef kökünde `.idmLite` | Hedef kökünde `.idmLite` |
| Günlükler | `%APPDATA%\idmLite\logs` | `%APPDATA%\idmLite\logs` |

Geçmişte URL’ler, kaynak sayfalar ve yönlendirmeler bulunabilir. Veritabanını herkese açık paylaşmayın. Elle verilen çerezler bekleyen işlerde Windows DPAPI ile geçerli kullanıcıya bağlı olarak saklanır. Uygulama tarayıcıdaki oturumları otomatik almaz.

## Geri bildirim

**Yardım → Geri bildirim** penceresinde Hata, Öneri veya Diğer kategorisini seçin. Açıklama zorunlu, yanıt e-postası isteğe bağlıdır. **Sürüm ve Windows bilgisini ekle** açık, **Günlük dosyasını ekle** kapalı başlar. Gönderilecek metni ve alıcıyı göndermeden önce kontrol edin. Parola, çerez veya özel bağlantı paylaşmayın.

Günlükler yalnızca saat ve tanımlı olay adları içerir. Günün ilk kaydında son yedi takvim gününden eski uygulama günlükleri temizlenir. Pencereden günlük klasörünü açabilirsiniz. Paylaşımı seçerseniz bugünkü dosyanın son 8 KiB’ındaki tanınan satırlar JSON içinde metin olarak eklenir.

**Gönder** düğmesi önizlemedeki içeriği HTTPS üzerinden FormSubmit’e iletir. Aynı uygulama oturumunda iki deneme arasında en az 30 saniye beklenir. Gönderim başarısız olursa yazdıklarınız pencerede kalır. Panoya kopyalayabilir veya varsayılan e-posta uygulamasını açabilirsiniz. Uzun iletilerde tam metin panoya alınır ve e-posta taslağına yapıştırmanız istenir.

### Geri bildirim servisini yapılandırma

1. [Feedback.cs](src/IdmLite.Core/Feedback.cs) içindeki `// BURAYI DOLDUR` yorumunun altındaki `FeedbackConfig` bölümünü açın. Kendi dağıtımınızda `Recipient` alanını yönettiğiniz e-posta adresine ayarlayın.
2. FormSubmit adresle çalışır. `ApiKey` boş kalabilir. İlk gerçek gönderimden sonra alıcıya gelen aktivasyon bağlantısını onaylayın. İsterseniz [FormSubmit’in sağladığı form kimliğini](https://formsubmit.co/documentation) `ApiKey` alanına yazın. Bu değer dağıtılan uygulamadan okunabilir. Gizli anahtar veya SMTP parolası koymayın.
3. Uygulamayı yeniden derleyin. [AJAX uç noktası](https://formsubmit.co/ajax-documentation) JSON kabul eder. Servisin olumlu yanıtı isteği kabul ettiğini gösterir. Posta kutusuna teslim ayrıca doğrulanmalıdır. Otomatik testler gerçek mesaj göndermez.

## Kaynaktan derleme

Windows x64 üzerinde [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) ve PowerShell kullanın. SDK depoya dahil edilmez. İlk geri yükleme NuGet erişimi gerektirir. Proje kökünden çalıştırın.

```powershell
dotnet restore IdmLite.sln
dotnet build IdmLite.sln -c Release --no-restore
dotnet test IdmLite.sln -c Release --no-build
node --test tests/browser/extension.test.cjs
node scripts/browser-fixture.mjs --check
dotnet run --project src/IdmLite.App -c Release --no-build
```

Eklenti testleri için Node.js 22+ yeterlidir. Tarayıcı olayları ve yerel port taklit edilir. Gerçek yerel araç ve uzantıların birlikte kullanımı için aşağıdaki **publish** adımıyla üretilen klasörden başlatın. Sıradan `dotnet run` çıktısı yerel araç paketini içermez.

Motor ve geri bildirim testlerini ayrı çalıştırmak için `dotnet test tests/IdmLite.Tests -c Release` komutunu kullanın. HTTP senaryoları yerel bir `HttpListener` ile 100 MiB indirmeyi, sekiz bağlantıyı, %40’ta süreç kapanmasını, yeniden başlatmayı ve SHA-256 eşleşmesini sınar. Geri bildirim testleri sahte gönderici ve HTTP işleyicisi kullanır.

### Windows testleri ve paket üretimi

Windows üzerinde PowerShell 7 ve [Inno Setup](https://jrsoftware.org/isdl.php) 6.7 veya 7 kullanın. `ISCC.exe` bulunamazsa `package.ps1` için `-Iscc` yolunu belirtin. Temiz çalışma kopyasında iki biçimi karşılaştırmak için aşağıdaki komutları çalıştırın.

```powershell
dotnet build IdmLite.sln -c Debug
.\scripts\test-windows.ps1 -Configuration Debug
.\scripts\test-windows.ps1 -Configuration Release
.\scripts\publish-windows.ps1 -Variant both
.\scripts\compare-windows.ps1
.\scripts\package.ps1 -UsePublished
.\scripts\test-native-host.ps1
.\scripts\test-portable.ps1
```

Test betiği Windows’ta taze bir TRX üretir. Gerekli testler yoksa, keşif 0 test döndürürse veya herhangi bir test atlanırsa başarısız olur. Test sonuçları ve açılış raporları `TestResults/` dizinindedir. Yerel TRX paylaşmadan önce kişisel bilgileri ayıklayın.

- İki derleme de win-x64, self-contained, ReadyToRun açık ve kırpma kapalıdır. `publish/single/win-x64` ana uygulamanın tek EXE karşılaştırması, `publish/folder/win-x64` dağıtım klasörüdür. İki biçimde de `native-host` ve `extension` yan dizinleri bulunur. Betik eski dosyaları pakete almamak için daha önce oluşturulan çıktı dizinini kullanmaz.
- `--smoke-test` geçici profilde Türkçe ve İngilizceyi, iki temayı ve sahte geri bildirim göndericisini kontrol eder. `--screenshot` örnek kayıtlarla `idmLite-preview.png`, `idmLite-setup.png` ve `idmLite-transfer.png` oluşturur. `--smoke-test` sekiz bağlantı satırını ve pencere kapanma koşullarını da sınar. `--browser-smoke-test` için idmLite’ı kapatın. Test, geçici bir HKCU alt anahtarında kurulum yapar, geçici kopyadaki gerçek yerel aracı başlatır, stdio → pipe → WPF aktarımını ve temizliği denetler.
- Temiz bir çalışma kopyasında yalnız klasör paketleri için `.\scripts\package.ps1` yeterlidir. Betik [installer.iss](installer.iss) ile kurucuyu ve tüm çalışma zamanı dosyalarını içeren ZIP’i oluşturur. Dosyalar ve `SHA256SUMS.txt`, `artifacts/windows/` dizinindedir.
- [Windows iş akışı](.github/workflows/build.yml) push ve çekme isteklerinde derler ve test eder. `v0.11.0` biçimindeki sürüm etiketi, başarı halinde denetlenebilir aday paketleri üretir. Bir etiket tek başına Release yayımlamaz. Son dosyalarla kurulum, oturum açma ve kaldırma elle doğrulandıktan sonra aynı etikette **Run workflow** seçilir. Başarılı çalıştırma kimliği, denetlenen `SHA256SUMS.txt` dosyasının SHA-256 değeri ve doğrulama onayı gerekir. Bu adım yalnızca taslak hazırlayabilir. Mevcut bir taslağı otomatik olarak yayımlamaz veya değiştirmez.
- [İmzalama seçenekleri ve SignPath ayarları](docs/SIGNING.md) maliyet, kimlik doğrulama ve bölge koşullarını içerir. Altı sırrın herhangi biri eksikse imzalama atlanır. İmzasız test çıktısı Release işine alınmaz. İmzalı adayın kurucusu ve ZIP içindeki beş proje dosyası aynı yayıncıya ait geçerli ve zaman damgalı imzaları taşımalıdır. Başlatılmış bir imzalama işlemi başarısız olursa yayın durur.

Hakkında penceresi yerel derlemelerde [proje deposunu](https://github.com/GodButDemi/idm-lite) açar. Çatallarda `RepositoryUrl` MSBuild özelliğini ayarlayabilirsiniz. GitHub Actions ortamında `GITHUB_REPOSITORY` kullanılır.

### Kurulum ve kaldırma kontrolü

1. Temiz bir Windows 10/11 x64 test profilinde kurucuyu başlatın. Yönetici izni istenmediğini ve iki ek seçeneğin ilk kurulumda kapalı olduğunu doğrulayın.
2. Varsayılan ayarlarla kurun. `%LOCALAPPDATA%\idmLite` içindeki uygulamayı ve Başlat menüsü kısayolunu kontrol edin. **Yardım → Hakkında** penceresinde sürüm ve MIT bilgisini denetleyin.
3. Masaüstü ve oturum açılışı seçenekleriyle kurulumu tekrarlayın. İki kısayolun da aynı EXE’yi hedeflediğini kontrol edin. Deneme hesabından çıkıp yeniden oturum açın. idmLite’ın otomatik olarak bir kez açıldığını kaydedin. Test amaçlı bir dosya indirin, SHA-256 değerini kaydedin ve uygulamayı kapatın.
4. Kaldırıcıyı çalıştırın. Ayarları temizleme sorusuna **Hayır** deyin. Program, kısayollar ve kaldırma kaydı kalkmalı. Yapılandırma, geçmiş ve indirilen dosyanın özeti aynı kalmalı.
5. Ayrı bir deneme profilinde **Evet** seçeneğini sınayın. Yalnızca `config.json` ve varsa `config.json.tmp` temizlenmeli. İndirilen dosyalar korunmalı.
6. Taşınabilir ZIP’i boş klasöre çıkarın. Ayarı değiştirip yeniden açın ve geçmişin EXE yanında tutulduğunu doğrulayın.

## Kararlar

- Her dağıtımda `native-host\IdmLite.NativeHost.exe` tek dosyadır. .NET 8 kendi çalışma zamanını içerir, kırpma kapalıdır. [Yerel kitaplıkların açılması](https://learn.microsoft.com/en-us/dotnet/core/deploying/single-file/overview) ilk çalıştırmada .NET tarafından yönetilir. `CrashWorker.dll` yalnız çökme testinde çalışır.
- Testler ve doğrudan dağıtım için [imza planı](docs/SIGNING.md) ayrıdır. `scripts/check-app-control.ps1` imza durumu ve erişilebilen Windows olaylarını `TestResults/app-control.json` dosyasına yazar.

- Aktarım için kullanıcıya özel Windows pipe kullanılır. Tarayıcı, WPF formunun açıldığına dair yanıtı almadan kendi indirmesini iptal etmez. Böylece bağlantı hatasında dosya tarayıcıda kalır.
- Çerezlerin otomatik aktarımı kapalıdır. Eklenti isteğe bağlı kaynak adresi ve dosya bilgilerini iletir. Adresin içindeki özel sorgu parametrelerini günlüklerde paylaşmayın.
- HTTP isteklerini `HttpClient` yürütür. Segmentler, kuyruk, hız sınırları ve birleştirme C# ile uygulanır. Arayüz WPF ve WPF-UI kullanır.
- Çalışma zamanı pakete dahildir. WPF kaynaklarını korumak için kırpma kapalıdır. ReadyToRun açık olduğundan paket boyutu daha büyüktür.
- Tek indirme kaydı hem ana listede hem geçmişte kullanılır. Başarılı yeniden deneme ana listede kalır ve geçmişten çıkar. Toplu silme onay anında gösterilen kayıtlar ve dosya yollarıyla sınırlıdır.
- Geri bildirim, indirme oturumundan ayrı bir HTTP istemcisi kullanır. Çerezler aktarılmaz. Hata durumunda kendiliğinden tekrar gönderim yapılmaz.

## Bilinen sınırlar

- Genel kullanıma hazır, güvenilir imzalı bir dağıtım henüz yoktur. Windows uygulama denetimi çalıştırmayı engelleyebilir. Güvenlik politikasını değiştirmeden kuruluşunuzun onayladığı bir dağıtımı kullanın.
- Zamanlayıcı uygulama açıkken çalışır. Bilgisayarı uyandırmaz. Aralık veya boyut bilgisi sunmayan kaynaklarda kesinti sonrası indirme baştan başlayabilir.
- Birleştirme sırasında dosya boyutunun yaklaşık iki katı boş alan gerekebilir. Devam eden işlerin mutlak hedef yolları taşınabilir dizin değiştiğinde otomatik olarak güncellenmez.
- Bazı siteler tarayıcı oturumu, özel izin veya JavaScript ister. Eklenti oturum çerezlerini otomatik taşımaz. Bazı oturumlu sitelerde 403 sürebilir. Site tarama, video yakalama, torrent ve mağaza yayını kapsam dışındadır.
- Firefox’ta küçük dosyalar yakalanmadan bitebilir. Tarayıcının iptal ettiği geçici dosyaları temizlemesi kendi sürümüne ve ayarlarına bağlıdır. Eklenti Downloads dizininden doğrudan dosya silmez.
- Araç için azami bağlantı süresi 5 saniyedir. İletiler 8 KiB’ı aşarsa, aynı anda sekiz URL penceresi açıksa veya uygulama yanıt vermezse otomatik yakalama başarısız olabilir. Birden fazla taşınabilir kurulumdan yalnız biri kayıtlı olabilir.

## Code signing policy

Kaynak kodu ve sürüm incelemesinden [depo sahibi](https://github.com/GodButDemi) sorumludur. Henüz bir imza onaylayıcısı atanmadı. Her imza isteğinde kaynak commit, dosya listesi ve derleme kaynağı incelenecek. Yayımdan önce güvenilir imza ve Windows doğrulaması gerekiyor.

[İmza politikası ve seçenekler](docs/SIGNING.md) · [Başvuru ve doğrulama](docs/SIGNING-STEPS.md) · [Veriler ve gizlilik](#veriler-ve-gizlilik). SignPath Foundation onayı henüz alınmadı.

<!-- Vakıf onayından sonra buradaki atfı görünür yapın. Yayın ve indirme sayfalarına da ekleyin.
Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).
Koşullara uygun olarak yazar, incelemeci ve onaylayıcıları ve gizlilik politikası bağlantısını doğrulayın.
-->

## Katkı ve lisans

[Katkı rehberi](CONTRIBUTING.md) ile başlayın. [Hata](.github/ISSUE_TEMPLATE/hata.md) ve [öneri](.github/ISSUE_TEMPLATE/oneri.md) şablonları ile [değişiklik günlüğü](CHANGELOG.md) depoda bulunur.

idmLite [MIT lisanslıdır](LICENSE). Bağımlılıkların lisansları [üçüncü taraf bildirimlerinde](THIRD-PARTY-NOTICES.md) listelenir.
