# Windows kod imzalama seçenekleri

Son kontrol 28 Aralık 2026. Fiyatlar sağlayıcıların yayımladığı tutarlardır. Sipariş tarihindeki ücretleri, vergi ve ülke koşullarını başvuru öncesinde yeniden kontrol edin.

**idmLite için dağıtım kararı.** Yeni bir dosyanın henüz olumlu itibarı olmayabilir. Bu nedenle Smart App Control (SAC) açıkken doğrudan dağıtılacak sürümler için güvenilir kod imzasını yayın şartı olarak ele alın. İmzasız CI çıktısı test adayıdır. Açık kaynak sürüm geçmişi oluştuğunda SignPath Foundation’a başvurun. Bu aşamaya kadar ticari olmayan bireysel dağıtım için Certum’u değerlendirin. Bu tabloda geliştiricinin kendi yayın sertifikasını edinmeden mağazadan dağıtım yapabildiği yol Microsoft Store üzerinden MSIX’tir. Bu belge başvuru, kabul veya imzalama kanıtı sunmaz.

| Seçenek | Maliyet | Türkiye açısından durum |
| --- | --- | --- |
| [SignPath Foundation](https://signpath.org/) | Kabul edilen açık kaynak projelerine ücretsiz | [Koşullarda](https://signpath.org/terms) ülke listesi belirtilmiyor. Proje için başvuru ve değerlendirme gerekiyor. |
| Certum Open Source Code Signing | [SimplySign bulut ürünü 49 €](https://shop.certum.eu/open-source-code-signing-on-simplysign.html), [kart ve okuyuculu set 69 €](https://shop.certum.eu/open-source-code-signing.html) | [Belge koşullarında](https://support.certum.eu/en/code-signing-required-documents/) Türkiye'ye özgü kabul güvencesi yok. Satın almadan önce kimlik ve adres doğrulamasını, fiziksel sette teslimatı teyit edin. |
| [Azure Artifact Signing](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-change-sku) (eski adıyla Trusted Signing) | Hesap başına aylık Basic 9,99 USD, Premium 99,99 USD | Türkiye, [Public Trust ülkeleri](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart) arasında bulunmuyor. |
| [Microsoft Store üzerinden MSIX](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) | Yeni [geliştirici hesabı kaydı](https://learn.microsoft.com/en-us/windows/apps/publish/partner-center/open-a-developer-account) ve MSIX imzalama ücretsiz | Türkiye [MSIX dağıtım pazarları](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/market-selection) arasında. Yayıncının hesap doğrulamasını ve uygulamanın mağaza incelemesini geçmesi gerekiyor. |

## Kabul ve kullanım koşulları

### SignPath Foundation’a adım adım başvuru

[Dokuz adımlı yayın rehberi](SIGNING-STEPS.md) herkese açık depodan başlayarak hesap, uygunluk, vakıf başvurusu, proje yetkileri, GitHub Secrets ve imzalı paket doğrulamasını kapsar. [İngilizce başvuru taslağındaki](signpath-application.md) alanları yalnız doğrulanmış bilgilerle tamamlayın.

[Vakıf koşulları](https://signpath.org/terms) etkin bakım, doğrulanabilir geçmiş, açık kaynak bileşenleri ve imzalanacak biçimde önceden yayımlanmış bir ürün istiyor. MIT lisansı tek başına kabul sağlamaz. Vakıf sertifikası kullanıldığında yayıncı SignPath Foundation’dır. Depo ve SignPath erişimlerinde çok faktörlü doğrulama, kaynak kökeninin doğrulanması ve her imzalama isteğinin yetkili bir bakımcı tarafından elle onaylanması gerekir. Kabul veya onay süresi garantisi yoktur.

### Certum Open Source Code Signing

Bu ürün gerçek kişilere yöneliktir. Kimlik doğrulaması, başvuru sahibi adına düzenlenmiş bir hizmet faturası ve devam eden açık kaynak projesinin herkese açık adresi istenir. Proje sayfasında başvuru sahibinin katkısı veya sorumluluğu doğrulanabilmelidir. Sertifikada geliştiricinin adı görünür. Ticari dağıtımda kullanılması sertifikanın iptaline yol açar. [Certum doğrulama belgeleri](https://support.certum.eu/en/code-signing-required-documents/).

Bulut seçeneğinde SimplySign mobil uygulaması, masaüstü istemcisi ve internet erişimi gerekir. Aylık sınır 5.000 imzadır. Tablodaki rakamlar ürün liste fiyatlarıdır. Geçerlilik ve yenileme süresini seçtiğiniz ürün üzerinden kontrol edin. [Certum teknik koşulları](https://shop.certum.eu/open-source-code-signing-on-simplysign.html).

### Azure Artifact Signing

Azure aboneliği, Microsoft Entra kiracısı ve kimlik doğrulaması gerekir. Public Trust bireysel geliştiriciler için ABD ve Kanada ile sınırlıdır. Kuruluşlar için Microsoft ayrıca AB, Birleşik Krallık, Avustralya, Yeni Zelanda, Japonya, Güney Kore, Singapur, İsviçre, Norveç ve İsrail'i listeliyor. Kaynağın bulunduğu Azure bölgesi ile başvuru sahibinin uygunluğu ayrı değerlendirilir. Private Trust, herkese açık Windows dağıtımında genel güven sağlamaz. [Microsoft ön koşulları](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart).

Basic aylık 5.000, Premium 100.000 imza içerir. Kota aşımında iki planda da imza başına 0,005 USD ücret uygulanır. [Microsoft fiyat ve kota tablosu](https://learn.microsoft.com/en-us/azure/artifact-signing/how-to-change-sku).

### Microsoft Store ve MSIX

Partner Center’da [hesap doğrulamasını](https://learn.microsoft.com/en-us/windows/apps/publish/prepare-developer-account) tamamlayın. idmLite için ayrıca MSIX paketi ve mağaza kaydı hazırlamak, tarayıcı bağlantısını bu dağıtım biçiminde yeniden sınamak gerekir. Microsoft, incelemeden geçen MSIX paketini imzalar. MSIX’i kendi sitenizde yayımlamak bu hizmeti sağlamaz. Mağaza imzası doğrudan sunduğunuz ZIP’e veya Inno Setup kurucusuna aktarılmaz. Mağazaya MSI/EXE sunarsanız kurucuyu ve içindeki yürütülebilir bileşenleri güvenilir bir sertifikayla imzalama sorumluluğu size aittir. [Microsoft’un paket türlerine göre imzalama rehberi](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options).

**Tarayıcı bağlantısı için uyumluluk riski.** [Chrome](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging), [Edge](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging) ve [Firefox](https://developer.mozilla.org/en-US/docs/Mozilla/Add-ons/WebExtensions/Native_manifests) Windows’ta yerel aracın bildirim dosyasını kayıt defterindeki yoldan bulur. idmLite bu yolları kullanıcının `HKCU` altındaki `NativeMessagingHosts` anahtarlarına yazar. [Varsayılan MSIX sanallaştırması](https://learn.microsoft.com/en-us/windows/msix/desktop/desktop-to-uwp-behind-the-scenes) bu kayıtları ve bazı AppData yazmalarını uygulamanın özel alanına yönlendirebilir. Bu nedenle idmLite kendi kaydını görse bile paket dışındaki tarayıcılar anahtara, bildirim dosyasına veya yerel araca erişemeyebilir.

Windows 11’de [belirli konumları paylaşma](https://learn.microsoft.com/en-us/windows/msix/desktop/flexible-virtualization) olanağı kısıtlı bir paket yeteneğine bağlıdır. Hedeflenen Windows 10 sürümlerinde aynı davranışı varsaymayın. Paylaşılan kayıtların kaldırmadan sonra kalabileceğini hesaba katın. MSIX için her iki Windows sürümünde gerçek tarayıcılardan ilk bağlantıyı, kapalı uygulamaya aktarımı, güncelleme sonrası yolları ve kaldırma temizliğini yeniden doğrulayın. Mevcut ZIP veya Inno testleri MSIX uyumluluğunu kanıtlamaz.

## Windows'ta imzadan ne beklenir?

**Smart App Control (Windows 11).** SAC, açıkken yüklenen dosyaları tek tek değerlendirir. Microsoft’un bulut hizmeti güvenli bulduğu imzasız bir dosyaya da izin verebilir. Güvenilir bir karar veremediğinde SAC, Microsoft Trusted Root Program kapsamındaki bir sertifika yetkilisine dayanan geçerli imza arar. Bu nedenle yeni sürümün çalışmasını yalnızca bulut itibarına bağlamayın. İmza, zararlı veya istenmeyen yazılım tespitlerini geçersiz kılmaz. Uygulamaya özel istisna yoktur. [Microsoft’un SAC karar akışı](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions) ve [güvenilen sertifika koşulları](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview).

**Kendi imzanızın sınırı.** Kendinden imzalı (self-signed) sertifika geliştirme ve testte kullanılabilir. Sertifikayı yerel güvenilen kökler deposuna eklemek ona SAC’nin aradığı sağlayıcı güvenini kazandırmaz. Kullanıcılardan kök sertifika yüklemelerini veya güvenliği kapatmalarını istemeyin. Doğrudan dağıtımda [SAC’nin tanıdığı bir sağlayıcının kod imzasını](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/code-signing-for-smart-app-control) kullanın.

**SmartScreen.** İndirilen dosyanın özeti ve yayıncının itibarı birlikte değerlendirilir. Geçerli imza yayıncıyı ve dosyanın bütünlüğünü doğrulamaya yardım eder. Yeni bir dosyada uyarı yine görülebilir. EV sertifikası da anında itibar sağlamaz. Microsoft sabit bir indirme eşiği belirtmiyor. [Microsoft SmartScreen itibar rehberi](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation).

**Windows doğrulaması.** SAC açık bir sistemde son kurucuyu, uygulamayı, taşınabilir ZIP’ten çıkarılmış sürümü, tarayıcı bağlantısını ve kaldırıcıyı ayrı ayrı çalıştırın. Kurucu imzası yüklenen her EXE ve DLL’yi kapsamaz. Sorun halinde Olay Görüntüleyicisi’nde **Microsoft → Windows → CodeIntegrity → Operational** kaydında ilgili dosya, zaman ve ilke adını eşleştirin. 3077 engellemeyi, 3076 denetim olayını gösterir. Değerlendirme modunda engel görülmemesi tek başına yeterli kanıt sağlamaz. [Microsoft’un SAC sınama rehberi](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/test-your-app-with-smart-app-control).

## GitHub Actions ve koşullu SignPath imzalaması

[Windows iş akışı](../.github/workflows/build.yml) sürüm etiketi gönderildiğinde imzalama isteği oluşturabilir. Normal testler için SignPath hesabı gerekmez. [GitHub Secrets adımında](SIGNING-STEPS.md#github-secrets) altı değerin her birini ayrı bir depo sırrı olarak ekleyin. Değerleri kaynak koduna veya günlük çıktısına yazmayın.

1. [SignPath GitHub bağlantısını](https://docs.signpath.io/trusted-build-systems/github) kurun. GitHub’ın barındırdığı çalıştırıcıları, doğrulanmış depoyu, imzalama için yetkilendirilmiş CI kullanıcısını ve elle onay veren kişileri belirleyin.
2. [İki arşiv kuralını](SIGNING-STEPS.md#artifact-config) uygulayın. İlk Inno derlemesi [SignedUninstaller](https://jrsoftware.org/ishelp/topic_setup_signeduninstaller.htm) için imzasız bir şablon üreterek beklenen çıkış kodu 2 ile durur. Betik yalnız tek bir beklenen şablon varsa ilerler. Tek dosyalı yerel araç `native-host/IdmLite.NativeHost.exe` yolundadır. Bu alt klasörde ayrıca DLL bulunmaz.
3. İmzalanmış bileşenlerin zaman damgası ve yayıncı sertifikası doğrulandıktan sonra aynı derleyiciyle kurucu ve ZIP hazırlanır. Kurucunun imzası da doğrulanınca son SHA-256 değerleri hesaplanır. [İmzalı dosyaları Windows’ta kontrol edin](SIGNING-STEPS.md#windows-signatures).
4. Altı sırdan herhangi biri eksikse imzalama atlanır. İmzasız adayın üretilmesi dağıtım onayı sağlamaz. İmzalama başlatıldıktan sonra hata veya zaman aşımı yaşanırsa yayın durur.

İş akışı iki istekte de [SignPath/github-action-submit-signing-request@v1](https://raw.githubusercontent.com/SignPath/github-action-submit-signing-request/v1/action.yml) kullanır. [Sağlayıcının güncel örneği](https://docs.signpath.io/trusted-build-systems/github) v3 kullanıyor. İstek alanları v1 tanımıyla karşılaştırıldı. Gerçek bağlantı ve onay henüz sınanmadı. Her istek için yapılandırılan 40 dakika teknik zaman aşımıdır. Vakfın başvuru inceleme süresi değişir.

### Yerel test imzası

Üretim sertifikası olmadan imzalama betiğini sınamak için aşağıdaki komutu yerel Windows PowerShell 7 oturumunda, `IDMLITE_CERT_SHA1` tanımlı değilken çalıştırın. Aşağıdaki **Yerel imzalama** bölümündeki derleme araçları gerekir.

```powershell
.\scripts\sign-windows.ps1 -SelfSignedTest
```

Betik ayrı bir `TestResults\selfsigned-<kimlik>` klasöründe derler. Bir günlük, dışa aktarılamayan anahtarı yalnızca `CurrentUser\My` içinde oluşturur. Güvenilen kök, güvenilen yayıncı ve SAC ayarlarını değiştirmez. Özel anahtarı ve sertifikayı `finally` içinde siler. Çevrimiçi zaman damgası istemez. Yerel deney CI’da kullanılamaz.

1. Windows SDK SignTool uygulamayı, üç DLL’yi, yerel aracı, kaldırıcı şablonunu, kurucuyu ve yalnız testlerde kullanılan dört ikiliyi imzalar. ZIP’in içinde imzalı dosyalar bulunur. ZIP’in kendisi için SHA-256 üretilir.
2. `Get-AuthenticodeSignature` çıktısında test sertifikasının parmak izi aranır. Yalnız geçici deneyde güvenilmeyen kök hatası beklenir. Gömülü CMS imzası ve SHA-256 algoritması ayrıca denetlenir. Üretim adımı bu dosyaları reddeder.
3. Deney klasöründeki `TestResults\signatures.json`, `SHA256-SIGNED.txt`, `signed-payload.json` ve `artifacts\windows\SHA256SUMS.txt` dosyaları çıktıları tanımlar. `TestResults\local-test.json` geçici sertifikanın kaldırıldığını kaydeder.
4. Release testleri, tek dosyalı araç ve ZIP’ten açılış ayrı çalışır. Bir testin engellenmesi diğer denemeleri durdurmaz. Başarısız sonuç varsa betik hata verir. Sonuçlar `TestResults\checks.json` ve `app-control.json` içindedir. [Windows deneyi ve iki koşunun sonuçları](RELEASE-CHECK.md).

Bu klasörden kurulum veya dağıtım yapmayın. Testlerin geçmesi, yayıncı güveni veya SAC uyumluluğu garantisi vermez.

## Yerel imzalama

Bu yol, **kendi kod imzalama sertifikanız** Windows sertifika deposunda ve özel anahtarı kullanıma hazır olduğunda çalışır. SignPath Foundation’ın anahtarı yerel bilgisayara indirilmez. SignPath onaylı proje için yukarıdaki CI yolunu kullanın.

1. Windows x64 üzerinde PowerShell 7, .NET 8 SDK, Inno Setup 6.7+ ve Windows SDK içindeki [SignTool](https://learn.microsoft.com/en-us/windows/win32/seccrypto/signtool) gerekir. Donanımsal anahtar veya sağlayıcı aracını kendi yönergelerine göre bağlayın. Betik varsayılan olarak kullanıcının `My` deposunda arar. Makine deposu için `-Store LocalMachine` kullanın.
2. İmzalanacak kaynak sürümünü ve sertifikanın yayıncı adını doğrulayın. Parmak izini `Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Select-Object Subject, Thumbprint, NotAfter` ile bulun. Özel anahtarı veya PIN’i betiğe vermeyin. `-Thumbprint` için kullanılan SHA-1 değeri yalnız sertifikayı seçer. Dosya özeti ve zaman damgası SHA-256’dır.
3. Eski paketleri ayrı yerde saklayın. Temiz bir kaynak kopyasında şu **tek komut** klasör yayınını üretir, uygulamayı, tek dosyalı yerel aracı, kaldırıcıyı ve kurucuyu imzalar, ZIP ve SHA-256 dosyasını oluşturur ve Windows kontrollerini çalıştırır. Yer tutucuyu kendi 40 haneli parmak izinizle değiştirin.

```powershell
.\scripts\sign-windows.ps1 -Thumbprint '<SERTIFIKA_PARMAK_IZI>'
```

- Önceden doğruladığınız ve henüz imzalanmamış temiz `publish\folder\win-x64` çıktısını kullanmak için `-UsePublished` ekleyin. Önceki `publish\sign-input`, `publish\signed-app` ve `publish\signed-setup` dizinleri mevcutsa betik durur. Tekrar denemeden önce bunları arşivleyin. İsterseniz parmak izini `IDMLITE_CERT_SHA1`, Inno derleyicisini `ISCC` ortam değişkeninden verebilirsiniz.
- Varsayılan RFC 3161 zaman damgası uç noktası `https://timestamp.digicert.com`. Sağlayıcınızın HTTPS uç noktasını `-TimestampUrl` ile seçebilirsiniz. Geçersiz sertifika, imza, eksik zaman damgası, beklenmeyen yayıncı veya işlem hatası yayın akışını durdurur. Yerel zincir doğrulaması SAC kabul garantisi vermez.
- `-Plan` imzalanacak adları listeler, sertifika kullanmaz. `-TestsOnly` ise test projesini yeniden derler, yalnız kendi dört test bağımlılığımızı test çıktı dizininde imzalar ve Windows sınamasını çalıştırır. Bu dosyalar dağıtım paketine eklenmez. Test ikililerini imzalamaya yetkili olduğunuz sertifikayı kullanın.

```powershell
.\scripts\sign-windows.ps1 -Plan
.\scripts\sign-windows.ps1 -TestsOnly -Thumbprint '<SERTIFIKA_PARMAK_IZI>'
.\scripts\check-app-control.ps1
```

### Yayın öncesi doğrulama

- Windows işinin TRX, taşınabilir ZIP ve kurulum raporlarını inceleyin. İki kurulum çeşidinde kısayollar ve HKCU kaydı denetlenir. Başlangıç kısayolunun varlığı gerçek bir oturum açma sınaması yerine geçmez.
- Adayı temiz bir Windows hesabında [elle sınayın](../README.md#kurulum-ve-kaldırma-kontrolü). Sonuçları dosya özetleriyle birlikte kaydedin. İmza değiştirilirse özetler de değişir ve kontroller yenilenmelidir.
- Aynı sürüm etiketinde `workflow_dispatch` çalıştırırken `candidate_run` için başarılı iş akışının kimliğini, `manifest_sha256` için `(Get-FileHash .\SHA256SUMS.txt -Algorithm SHA256).Hash` sonucunu girin. Yalnız elle doğrulama yapıldıysa `verified` onayını işaretleyin. İş akışı aynı depo, iş akışı, etiket ve commit’i denetler. Önceden doğrulanan dosyaları tekrar derlemeden yayımlar.
