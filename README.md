# idmLite 0.14.0 · Test sürümü

**[Önerilen 0.14.0 uyumluluk ZIP’ini indir](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.14.0)** · [Kısa kullanım rehberi](https://godbutdemi.github.io/idm-lite/) · [SHA-256](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt?v=0.14.0) · [Sürüm notları](CHANGELOG.md)

Windows 10/11 x64 için ücretsiz, çok bağlantılı indirme yöneticisi. Bağlantıları kendiniz ekleyebilir veya tek Chrome eklentisiyle dosya ve video indirmelerini masaüstü kuyruğuna gönderebilirsiniz. GitHub hesabı ve yönetici yetkisi gerekmez.

**İlk kez kullanıyorsanız yukarıdaki uyumluluk paketini seçin.** Chrome eklentisi ve video yardımcısı 0.14.0, Windows uygulaması 0.13.1 sürümünde. Hakkında ekranında 0.13.1 görmeniz normal. Smart App Control açık test bilgisayarında bu ZIP’ten uygulama açıldı ve yerel dosya indirme testi geçti.

[Deneysel tam paket](https://godbutdemi.github.io/idm-lite/idmLite-tam.zip?v=0.14.0) masaüstü 0.14.0 özelliklerini içerir. GitHub’daki Windows testlerini geçti. Aynı kişisel bilgisayarda Smart App Control bu paketin idmLite.exe dosyasını engelledi. İki paketi ayrı klasörlerde tutun. Güvenliği kapatmayın. [Paket farkları ve test sonuçları](docs/PROJE-DURUMU.md)

**Chrome’da ZIP veya PDF bağlantısına tıklayın.** idmLite kapalıysa açılır. Adresi kontrol edip **URL ekle** ile onaylayın. Pencere arkada kalırsa görev çubuğundaki idmLite simgesine tıklayın. [Smart App Control açıkken test sonuçları](docs/PROJE-DURUMU.md) · [Windows uyarısı](#windows-uyarısı)

Paket imzasız ve kişisel kullanım içindir. Garanti verilmez. Windows engellerse güvenliği kapatmayın.

## ZIP’ten başlama

1. ZIP’i indirin ve [özetini kontrol edin](#sha-256-doğrulaması). GitHub’daki **Code → Download ZIP** kaynak kodunu içerir.
2. ZIP’e sağ tıklayıp **Tümünü ayıkla** ile boş bir klasöre çıkarın. Dosyaları bir arada tutun. **00-BASLA.cmd**’ye çift tıklayın. Uzantılar gizliyse adı **00-BASLA** olur.
3. Seçtiğiniz numarayı yazıp Enter’a basın. **Önceki sürümden geçiyorsanız ilk işlem olarak 3’ü seçin.**

| Seçenek | Ne yapar? |
|---|---|
| 1 · Dosya indir | **URL ekle** ile bağlantıyı yapıştırıp onaylayın. Doğrudan **idmLite.exe** de kullanılabilir. |
| 2 · Chrome’u bağla | Dosya ve video araçlarını hazırlar. Aşağıdaki Chrome adımlarını tamamlayın. |
| 3 · Güncelle | [Eski geçmişi, ayarları ve indirmeleri taşıyın](#güncelleme-ve-kaldırma). |

Yeni kurulumda dosyalar kullanıcı klasörünüzdeki **Downloads / idmLite** içinde kategorilere ayrılır. Ayarlar’dan varsayılan klasörü değiştirebilirsiniz. Yalnızca tam pakette tek bir iş için dosya adı ve hedef de seçilebilir. **Klasörü aç** ile dosyanızı bulun. Kullandığınız klasör özel bağlantılar içerebilir. Arkadaşlarınıza yalnız [indirme sayfasını](https://godbutdemi.github.io/idm-lite/) iletin.

![idmLite koyu temada indirme listesi ve kategori filtreleri](docs/idmLite.png)

### Chrome’u bağlama

1. **00-BASLA → 2** veya **Araçlar → Eklenti kurulumu → Kur veya onar**’ı seçin. Aynı işlemi ZIP’ten çıkan **KUR.cmd** dosyasına çift tıklayarak da başlatabilirsiniz. İkisini birden çalıştırmayın. İlk kurulum video araçları için yaklaşık 109 MB indirir. Python, FFmpeg veya yt-dlp’yi ayrıca kurmanız gerekmez.
2. Chrome’da `chrome://extensions` sayfasını açın. **Geliştirici modu → Paketlenmemiş öğe yükle** ile kurulumun gösterdiği **`%LOCALAPPDATA%\idmLiteVideo\chrome`** klasörünü seçin. Geliştirici modu uyarısı normaldir. Bu klasörü taşımayın.
3. idmLite simgesini sabitleyin. Aynı klasör yüklüyse eklenti kartını yenileyin. Daha önce başka bir klasörden kurduğunuz idmLite eklentilerini kapatın.

| Ne yapmak istiyorum? | Nasıl yaparım? |
| --- | --- |
| Chrome’dan dosya indirmek | ZIP, PDF gibi desteklenen bir dosyanın bağlantısına tıklayın. idmLite açılınca **URL ekle** ile onaylayın. Masaüstü aktarımı onaylamazsa Chrome indirmeyi sürdürür. |
| Video kaydetmek | YouTube, X, Instagram Reels veya TikTok’ta kaydetme hakkınız olan herkese açık videonun kendi sayfasını açın. Oynatmadan idmLite simgesine bir kez tıklayın. |
| İlerlemeyi görmek | Masaüstündeki listeden veya videonun sonuç sekmesinden izleyin. Boyut ve hız biliniyorsa yüzde ve tahmini süre görünür. Masaüstünde **Klasörü aç**’ı kullanın. Chrome’a kaydedilen dosyaları **Ctrl+J** ile bulun. |
| Yakalamayı ayarlamak | Video olmayan bir sekmede idmLite simgesini açın. Genel anahtarı, site istisnalarını veya dosya türlerini değiştirin. **Son masaüstü indirmeleri** bölümünde açık uygulamanın son beş kaydını yönetebilirsiniz. |

Video araçları yüklenemezse dosya aktarımı yine kurulabilir. Video yardımcısı erişebildiği en yüksek çözünürlükteki görüntüyü sesle kaydetmeyi dener. Oynatıcıda görünen her kaliteye erişim garanti edilmez. [Desteklenen sayfalar, izinler ve sorun giderme](extension/browser-mode/README.md)

### Dosya indirmelerinde otomatik çerez aktarımı

**Varsayılan olarak kapalıdır.** Oturum çerezleri hesabınıza erişim verebilir. Yalnız güvendiğiniz sitelerde ve kendi bilgisayarınızda kullanın.

1. Dosyanın geldiği HTTPS sitesinde eklenti menüsünü açın. **Oturum gerektiren dosyalar** bölümünden yalnız o siteye izin verin. İzni aynı bölümden geri alabilirsiniz.
2. Dosyayı normal şekilde indirin. İlk ve son dosya adresleri, izin verilen HTTPS kaynağıyla eşleşmelidir. Başka bir sunucuya yönlendirmede izin taşınmaz.
3. Masaüstünde **URL ekle → İstek başlıkları** bölümünde maskeli değeri kontrol edin. Değiştirebilir, silebilir veya elle girebilirsiniz. Sığmayan çerezler atıldığında uyarı gösterilir. Bu izin video yardımcısına oturum aktarmaz.

## Kullanım

- Birden çok adres için **Ctrl+N** ile formu açıp satır başına bir adres yapıştırın. İndirme başına hız sınırı veya başlangıç saati belirleyebilirsiniz. Zamanlayıcı uygulama açıkken çalışır.
- Ayarlar’da genel hız, eşzamanlı indirme ve bağlantı sayısını belirleyin. Hız için `0` sınırsızdır. Varsayılan 8 bağlantı ve 3 eşzamanlı indirmedir.
- Devam eden indirmeye çift tıklayarak bağlantı durumunu, ilerlemeyi ve hız grafiğini görün. Pencereyi kapatmak indirmeyi durdurmaz. **Özellikler** üzerinden tamamlanan dosyanın SHA-256 özetine ulaşın.
- Güncel kaynak koddan derlenen masaüstü uygulamasında tamamlanmış bir videoya çift tıklamak dosyayı varsayılan oynatıcıda açar. Satırın sağındaki klasör simgesi tamamlanmış dosyayı Explorer’da seçer. Dosya taşındıysa veya indirme sürüyorsa mevcut hedef klasörü açar. Bu kısayollar eski 0.13.1 masaüstü paketinde bulunmaz.
- **Ctrl+F** ile arayın. **Ctrl** veya **Shift** ile çoklu seçim yapın. **Delete** ana listede kaydı geçmişe taşır, Geçmiş’te silme onayı açar. **Dosyayı da sil** varsayılan olarak kapalıdır.
- Tamamen kapatmak için saatin yanındaki idmLite simgesine sağ tıklayıp **Çıkış**’ı seçin.

## Güncelleme ve kaldırma

Güncelleme otomatik kurulmaz. Uyumluluk paketinde **Hakkında** ekranında 0.13.1, Chrome’daki eklenti kartında 0.14.0 görmelisiniz. Güncel [sürüm bilgisinde](https://godbutdemi.github.io/idm-lite/version.json) `packageVersion` paketi, `extensionVersion` eklentiyi ve `version` önceki masaüstü uygulamasını belirtir. Tam paketin Hakkında ekranı bileşen sürümlerini ayrı gösterir.

1. İşleri bitirin. Eski uygulamayı saat simgesinden **Çıkış** ile kapatın. Eski klasörü saklayın.
2. Yeni ZIP’i ayrı ve boş klasöre ayıklayın. **Uygulamayı ilk kez açmadan 00-BASLA → 3** ile kendi eski klasörünüzü onaylayın veya eski idmLite.exe dosyasını seçin.
3. Onay verdiğinizde geçmiş ve ayarlar yedeklenir. Eski uygulamanın Downloads klasörü ve yarım işler kişisel indirme dizinine kopyalanıp doğrulanır. Kopyalar için boş alan gerekir. Özel hedefler yerinde kalır. Çakışma varsa ayrı bir alt klasör oluşturulur. Onceki-surum-yedegi içindeki verileri paylaşmayın. Açık işler kendiliğinden başlamaz.
4. **2** ile yeni bağlantıyı kurup Chrome’daki idmLite kartını yenileyin. Yeni uygulamanın geçmişini ve dosyalarını doğrulayın. Yanlışlıkla boş bir veritabanı açtıysanız üzerine yazmayın. Temiz bir klasörden yeniden başlayın.
5. Kaldırırken önce Chrome’dan eklentiyi kaldırın. Uygulamadan çıkıp **KALDIR.cmd**’yi açın. Dosyalarınızın ve yedeklerinizin nerede olduğunu kontrol edin. Program klasörünü silmek o klasörün içindeki dosyaları da siler.

## Hata bildirimi ve günlükler

Uygulamada veya Chrome’da **Geri bildirim ver** düğmesini kullanın. Chrome, [web formunu](https://godbutdemi.github.io/idm-lite/feedback/) açar. Ne beklediğinizi ve gördüğünüz hata metnini yazın. Parola, çerez, geçici medya adresi veya özel bağlantı eklemeyin. Güvenlik açıkları için [özel bildirim yolunu](SECURITY.md) izleyin.

**Gönder** seçildiğinde FormSubmit’e kategori, mesaj ve varsa yanıt adresiniz gönderilir. Eklenti bağlantısı, çalışan eklentinin sürümünü forma ekler. Doğrudan açılan web formunda sürüm bilinmiyor görünür. Windows’ta sürüm ve sistem bilgisi ile günlük özeti seçeneklerini önizlemeden kontrol edebilirsiniz. Günlük paylaşımı varsayılan olarak kapalıdır. Gönderim doğrulanamazsa metni kopyalayıp daha sonra tekrar deneyin. Hizmetin kabul yanıtı posta kutusuna teslimi garanti etmez.

Olay günlükleri `%APPDATA%\idmLite\logs` altında yedi gün tutulur. Taşınabilir pakette ayarlar ve geçmiş programın yanındadır. İndirme geçmişi özel adresler içerebilir.

## SHA-256 doğrulaması

| ZIP | SHA-256 |
| --- | --- |
| Önerilen `idmLite.zip` | `c147429c572409c64f0b99871d1fbb4d9d3bc685cdc69c6004cf36f1babfbfcb` |
| Deneysel `idmLite-tam.zip` | `12953dbdd0bd33f552727b34f291aeaecd6e1a7ff4412d872d80eeec41924feb` |

ZIP’in yanına [SHA256SUMS.txt](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt?v=0.14.0) dosyasını indirin. PowerShell’i bu klasörde açın. Beklenen özeti ayrıca gönderen kişiden güvenilir bir kanalla teyit edin. Tam pakette aşağıdaki dosya adını `idmLite-tam.zip` olarak değiştirin.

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

Paket imzasızdır. SmartScreen uyarısında dosyanın kaynağını ve özetini doğrulayın. [Smart App Control](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions) uygulamayı veya bir yardımcıyı engelleyebilir. Güvenliği kapatmayın. Ana program engellenirse pencere açılmaz. Yalnızca tarayıcı bağlantısı etkilenmişse **URL ekle** ile devam edebilirsiniz.

Defender karantinası varsa Koruma geçmişindeki algılama adını ve dosya adını kaydedin. Yanlış algılama olduğunu düşünüyorsanız [Microsoft’a inceleme için gönderin](https://www.microsoft.com/en-us/wdsi/filesubmission). Sürüm ve SHA-256 bilgisini ekleyin.

## Bilinen sınırlar

- Hazır ZIP’in birleşik kurulumu Chrome içindir. Kaynak depodaki ayrı Edge ve Firefox bileşenleri bu kurulumun kapsamı dışındadır.
- **Uyumluluk paketi** önceki indirme motorunu kullanır. Sunucudaki dosya bağlantı kesildiği sırada değişirse ve sunucu bir sürüm bilgisi vermiyorsa otomatik tekrarda eski ve yeni parçalar karışabilir. Önemli dosyalarda yayıncının SHA-256 özetiyle karşılaştırın. Oturum yenileme ve videoları da kapsayan ortak hız sınırı bu masaüstü sürümünde yoktur.
- **Deneysel tam paket** bu durumlar için ek kontroller içerir. Dosyanın sürümünü doğrulayacak ETag veya Last-Modified bulunmazsa tek aktarım kullanılır ve kesilince baştan başlanır. Oturumu sona eren yarım işte **Devam et** ile yeni oturum bilgisi girilebilir. Yenilenen bilgi bellekte tutulur.
- Tam pakette genel hız sınırı normal dosyalar ve birleşik masaüstü video kuyruğunda paylaşılır. Bağımsız Chrome indirmesi ve eski genel adres aracı bu sınırı paylaşmaz.
- Aralık isteklerini desteklemeyen kaynaklarda devam işlemi baştan başlayabilir. Duraklatılan videolar yeniden başlar. Ayrı ses ve görüntü akışları arasında ilerleme değişebilir. Birleştirme için ek disk alanı gerekir.
- Devam eden canlı yayınlar, DRM korumalı içerikler, giriş veya ödeme gerektiren videolar desteklenmez. Site değişiklikleri, HTTP 403 yanıtı veya bölge sınırları indirmeyi engelleyebilir.
- Windows denetimleri imzasız test bileşenlerini de engelleyebilir. Eksik sonuçları veya çalıştırılmamış kontrolleri başarılı saymayın.

## Kaynaktan derleme

Windows x64, .NET 8 SDK, PowerShell 7, Node.js 22+ ve Python 3.11+ kullanın. İlk derleme paket kaynaklarına erişim gerektirir. Temiz çalışma klasöründe şu komutları çalıştırın.

```powershell
dotnet restore IdmLite.sln
dotnet build IdmLite.sln -c Release --no-restore
dotnet test IdmLite.sln -c Release --no-build
node --test tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs
python -B -X utf8 -m unittest discover -s extension/browser-mode/test -p "test_*.py"
node scripts/browser-fixture.mjs --check
```

### Windows testleri ve paket üretimi

```powershell
./scripts/test-windows.ps1 -Configuration Release
./scripts/package-portable.ps1
./scripts/test-manual-portable.ps1
./scripts/test-manual-portable.ps1 -WithoutBrowser
./scripts/test-portable.ps1 -RequireManifest
./scripts/test-native-host.ps1
$zip = 'artifacts/windows/idmLite-0.14.0-win-x64-portable.zip'
python -B extension/browser-mode/package.py --desktop $zip --desktop-sha256 (Get-FileHash -LiteralPath $zip).Hash --cache artifacts/tools --output artifacts/public
```

İlk ZIP, Windows uygulaması ve yerel aracı sınamak için ara çıktıdır. Son komut tam sürümün birleşik **`artifacts/public/idmLite.zip`** ve dış SHA-256 listesini oluşturur. `dotnet run` kurulu Chrome yardımcısını içermez. Son ZIP’i ayrıca temiz klasörde sınayın. [Eklenti testleri](extension/browser-mode/README.md#yerel-geliştirme)

Uyumluluk paketi için `package.py` komutuna `--compat-desktop` eklenir. Girdi yalnızca SHA-256 değeri `3362eabdf810e4a2390abe1bfa0918167f0c0ea85bc34c704a0cb410257f7da4` olan özgün 0.13.1 Windows ara ZIP’idir. Bu seçenek masaüstü ikili dosyalarını değiştirmez. Çıktıyı farklı bir klasöre yazın.

### Kurulum ve kaldırma kontrolü

Ayrı bir Windows hesabında ZIP’i ayıklayın. Chrome bağlantısını kurun, uygulamadan çıkın, klasörü aynı sürücüde taşıyıp tekrar açın. Bağlantıyı ve örnek dosyanın özetini kontrol edin. Kaldırdıktan sonra indirdiğiniz dosyaların yerinde kaldığını doğrulayın.

### Elle tarayıcı testi

| Senaryo | Beklenen sonuç |
| --- | --- |
| Uygulama açık veya kapalıyken ZIP bağlantısı | URL formu açılır. Onaydan sonra tek dosya kaydedilir. |
| Yakalama kapalı, site hariç veya bağlantı yok | Chrome kendi indirmesini sürdürür. |
| Aynı bağlantıya çift tıklama, ardından farklı dosya | Tekrarlanan istek birleştirilir. Farklı hedef veya ad ayrı iş açar. |
| İzinli HTTPS kaynağı ve başka sunucuya yönlendirme | İlkinde maskeli çerez alanını, ikincisinde boş alanı kontrol edin. |
| Video araçları yüklenemedi | Dosya aktarımı kullanılabilir. Video için onarım önerilir. |
| Herkese açık, izinli video | Kuyrukta ilerleme ve iptali sınayın. Tamamlanan örnekte süre, ses ve çözünürlüğü denetleyin. |

Her senaryoda hem Chrome’un hem masaüstünün hedef klasörünü inceleyin. Mükerrer, boş veya yarım dosya kalmadığını kontrol edin.

### Geri bildirim servisini yapılandırma

Kendi dağıtımınızda [FormSubmit](https://formsubmit.co/documentation) üzerinde kendi formunuzu etkinleştirin. Herkese açık form kimliğini [Windows](src/IdmLite.Core/Feedback.cs) ve [web formu](docs/download/feedback/feedback.js) uç noktalarında birlikte değiştirin. Web formunu kendi HTTPS sitenizde yayımlayın. Eklentinin menüsündeki ve sonuç sayfasındaki bağlantıları bu adrese yönlendirin. Alıcı adresi, SMTP parolası veya gizli anahtar eklemeyin. İki kanaldan gelen `[idmLite]` konulu deneme mesajlarını kendi posta kutunuzda doğrulayın.

## Kararlar

- WPF uygulaması .NET çalışma zamanını ZIP içinde taşır. Kaynakları korumak için kırpma kapalıdır. Tarayıcı bağlantısı, tek dosya olarak yayımlanan yerel araç ve kullanıcıya özel Windows kanalını kullanır.
- HTTP motoru `HttpClient` ile parçaları tek geçici dosyanın ayrı konumlarına yazar. SQLite kaldığı konumu tutar. 429 veya 503 yanıtlarında uyarlanabilir bağlantı sınırı azalır ve on başarılı isteğin ardından eski düzeye döner.
- Tamamlanan dosyalarda SHA-256 hesaplanır. Destekleyen dosya sistemlerinde Windows İnternet bölgesi işareti eklenir. Video araçları ayrı hazırlanır, böylece video kurulumu başarısız olsa da dosya aktarımı kullanılabilir.

## Katkı ve lisans

[Katkı rehberi](CONTRIBUTING.md) ile başlayın. [Hata](.github/ISSUE_TEMPLATE/hata.md) ve [öneri](.github/ISSUE_TEMPLATE/oneri.md) şablonları ile [değişiklik günlüğü](CHANGELOG.md) depoda bulunur.

idmLite [MIT lisanslıdır](LICENSE). Bağımlılıkların lisansları [üçüncü taraf bildirimlerinde](THIRD-PARTY-NOTICES.md) listelenir.

[Teknik notlar ve imzalama](docs/SIGNING.md)
