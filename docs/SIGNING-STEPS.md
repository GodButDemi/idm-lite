# idmLite için ilk imzalı Windows sürümü

**Hedef**, kurucu ve taşınabilir paket içindeki idmLite bileşenlerini güvenilir bir sağlayıcının sertifikasıyla imzalayıp aynı dosyaları Windows’ta sınamaktır. İmzasız çıktılar yalnız test adayıdır. [Smart App Control](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/code-signing-for-smart-app-control) kendinden imzalı bir sertifikayı güvenilir bir sağlayıcının sertifikası saymaz. İmza, SmartScreen uyarısının hemen kaybolacağını veya her güvenlik ilkesinin çalıştırmaya izin vereceğini garanti etmez. [Windows imzalama seçenekleri ve sınırları](SIGNING.md).

Bu rehberdeki işlemleri depo sahibi veya yetkilendirdiği bakımcı yürütür. Başvuru gönderilmedi. Kabul ve sertifika tahsisi doğrulanmadı. Süreler iş yüküne ve sağlayıcı incelemesine göre değişir. İş akışının zaman aşımı, vakfın onay süresini göstermez.

## 1. Herkese açık kaynakları denetleyin

**Süre değişir.** [Depoyu](https://github.com/GodButDemi/idm-lite) oturum kapalıyken açın. [Lisansı](../LICENSE), [güvenlik politikasını](../SECURITY.md), [iş akışı sonuçlarını](https://github.com/GodButDemi/idm-lite/actions/workflows/build.yml) ve [sürüm notlarını](RELEASE-NOTES-0.11.0.md) kontrol edin. Kaynaklar açık olsa da taslak sürüm ve ekleri ziyaretçilere görünmez. Şimdi etiket oluşturmayın. Yerel Windows xUnit kontrolü engelli, gerçek sertifika bekleniyor.

**Önemli uygunluk koşulu.** [SignPath Foundation koşulları](https://signpath.org/terms) etkin bakım, uyumlu açık kaynak lisansları, doğrulanabilir kaynak geçmişi ve imzalanacak biçimde daha önce yayımlanmış bir ürün istiyor. İndirme sayfası yazılımın ne yaptığını açıklamalı. Kaynak deposunu açmak tek başına bu koşulları karşılamaz. Doğrulanmış kurucu ve taşınabilir ZIP geçmişi yoksa bu durumu açıkça belirtin. İlk sürümü güvenli biçimde çıkarmak için aşağıdaki Certum seçeneğini değerlendirin. Engellenen veya doğrulanmamış bir adayı başvuru için yayımlamayın.

## 2. Hesap açın ve kuruluş erişimini kontrol edin

**Süre değişir.** [SignPath.io](https://signpath.io/) üzerindeki **Login** bağlantısından [hesap ekranına](https://app.signpath.io/) gidin. Bakımcının yönettiği bir e-posta adresi kullanın. Mevcut kuruluş için daveti ilgili hesapla kabul edin. Henüz vakıf kuruluşu veya hesap erişimi sağlanmadıysa başvuruya aynı iletişim adresiyle devam edin. GitHub ve SignPath için çok faktörlü doğrulamayı etkinleştirin. Kuruluş seçicisinde mevcut daveti kontrol edin. Vakıf size kuruluş oluşturma yetkisi ve talimatı verirse yeni kuruluşu idmLite adına oluşturun. Vakıf kuruluşu kendisi tanımlarsa daveti kabul edin. Ücretli deneme kuruluşunun kimliğini kullanmayın. [Kullanıcılar ve davetler](https://docs.signpath.io/users/).

## 3. Başvuru metnini gözden geçirip uygunluğu sorun

**Süre değişir.** [İngilizce metni](signpath-application.md) gözden geçirin. Başvuru gönderilmedi. [SignPath Foundation formunda](https://signpath.org/apply) proje adını idmLite, depoyu https://github.com/GodButDemi/idm-lite ve lisansı [MIT](https://github.com/GodButDemi/idm-lite/blob/main/LICENSE) olarak belirtin. Bakımcı iletişim bilgilerini doğrudan forma yazın.

Herkese açık kurucu ve ZIP bulunmadığını açıklayın. Taslağı daha önce yayımlanmış paket olarak göstermeyin. Zorunlu bir indirme bağlantısı sağlayamıyorsanız önce uygunluk hakkında vakıftan bilgi alın. Onayladığınız metni yalnız siz gönderin. Başvuruya belirteç veya özel anahtar eklemeyin.

## 4. Vakıf kararını ve sorumlulukları doğrulayın

**Süre değişir.** [Vakıf](https://signpath.org/) proje geçmişini, depo kontrolünü ve yayın sürecini inceler. Eksik bilgileri doğrulanabilir bağlantılarla tamamlayın. Ücretsiz imzalamayı yalnız açık kabul ve erişim verildikten sonra etkinleştirin. Yayıncı sertifikası SignPath Foundation adına düzenlenir. Özel anahtar vakfın hizmetinde kalır.

Ana sayfada ve indirme ile sürüm sayfalarında **Code signing policy** başlığını veya bağlantısını kullanın. [Güncel koşullardaki](https://signpath.org/terms) atfı kabulden sonra ekleyin. Koda doğrudan değişiklik yapabilenleri, inceleyenleri ve imzalama isteklerini elle onaylayanları belirtin. Gizlilik politikasında tarayıcı izinlerini, yerel verileri, isteğe bağlı FormSubmit aktarımını ve ilgili üçüncü taraf hizmetlerini açıklayın. Kurulum sırasında kullanıcıya bildirilecek değişiklikleri ve gerekli izin seçeneklerini gözden geçirin.

## 5. Kuruluşu, projeyi ve yayın ilkesini bağlayın

**Süre değişir.** [Proje ayarlarında](https://docs.signpath.io/projects) kabul edilen kuruluşun kimliğini ve proje kısa adını kaydedin. Projeye herkese açık kaynak depo adresini girin. Kuruluşa **Trusted Build System → GitHub.com** ekleyip projeye bağlayın. Denetim kayıtları için SignPath GitHub App erişimini bu depoyla sınırlayın. İmzadan önceki tüm işleri GitHub’ın barındırdığı çalıştırıcılarda yürütün. [SignPath GitHub Actions bağlantısı](https://docs.signpath.io/trusted-build-systems/github).

Yayın ilkesinde **Release** amacını, kabul edilen sertifikayı, kaynak doğrulamasını ve elle onayı seçin. Yalnız bu projeye istek ileten ayrı bir CI kullanıcısına **Submitter** yetkisi verin. **Approver** rolünü sürümden sorumlu kişilere atayın. Sürüm etiketlerini ve iş akışı değişikliklerini incelemeye alın. Proje kısa adıyla birlikte ilkenin kısa adını kaydedin.

<a id="artifact-config"></a>

## 6. İki imzalama yapılandırması tanımlayın

**Süre değişir.** [Artifact Configuration](https://docs.signpath.io/artifact-configuration/reference) altında GitHub’ın gönderdiği iki ZIP için ayrı kurallar belirleyin. [Paketleme betiğinin](../scripts/package.ps1) ürettiği göreli yolları koruyun.

| Yapılandırma | İmzalanacak içerik |
| --- | --- |
| `SIGNPATH_APP_CONFIG` | Kökte `idmLite.exe`, `idmLite.dll`, `IdmLite.Core.dll`, `IdmLite.Browser.dll`, tek bir `uninst-*.e32` ve alt klasörde yalnız `native-host/IdmLite.NativeHost.exe` |
| `SIGNPATH_SETUP_CONFIG` | Kökte yalnız `idmLite-*-win-x64-setup.exe` |

İki yapılandırmada da zaman damgalı Authenticode imzasını ve beklenen dosya sayısını kontrol edin. Ürün adını `idmLite` ile ve ürün sürümünü aynı derlemenin sürümüyle sınırlandırın. .NET ve Inno Setup çıktılarının gerçek `VersionInfo.ProductVersion` değerlerini karşılaştırın. Sürüm eki veya biçimi farklıysa imzaya göndermeden önce düzeltin. [Inno kaldırıcı şablonunu](https://jrsoftware.org/ishelp/topic_setup_signeduninstaller.htm) ve tek dosyaya gömülen çalışma zamanını vakfa açıkça bildirin. Bu dosyalar için sağlayıcı onayı alın. Üçüncü taraf DLL’lerini kendi projeniz adına imzalamayın.

0.11.0 yerel denemesinde Inno kurucu ve kaldırıcı, metin alanlarının sonunu boşlukla doldurdu. Windows’ta bu alanların sonundaki boşluklar çıkarılınca yedi dosyanın tamamında `ProductName` değeri `idmLite`, `ProductVersion` değeri `0.11.0` oldu. SignPath’in alanları nasıl karşılaştırdığını ilk istekte doğrulayın. Kural eşleşmezse ürün ve sürüm denetimini kaldırmadan sağlayıcıyla çözün.

<a id="github-secrets"></a>

## 7. Onaydan sonra GitHub Secrets değerlerini ekleyin

**Süre değişir.** [Depo sırları](https://github.com/GodButDemi/idm-lite/settings/secrets/actions) ekranında **Settings → Secrets and variables → Actions → Secrets → New repository secret** yolunu açın. [GitHub’ın ilgili adımlarını](https://docs.github.com/en/actions/how-tos/write-workflows/choose-what-workflows-do/use-secrets) altı adın her biri için uygulayın. Her değeri ayrı bir **repository secret** olarak kaydedin.

| Ad | Kaynak |
| --- | --- |
| `SIGNPATH_ORGANIZATION_ID` | SignPath kuruluş sayfasındaki kimlik |
| `SIGNPATH_PROJECT_SLUG` | Onaylanan projenin kısa adı |
| `SIGNPATH_SIGNING_POLICY_SLUG` | Yayın için seçilen imzalama ilkesinin kısa adı |
| `SIGNPATH_APP_CONFIG` | Uygulama, yerel araç ve kaldırıcı için arşiv yapılandırmasının kısa adı |
| `SIGNPATH_SETUP_CONFIG` | Kurucu için arşiv yapılandırmasının kısa adı |
| `SIGNPATH_API_TOKEN` | [CI kullanıcısının](https://docs.signpath.io/users/) yalnız imzalama isteği gönderebilen belirteci |

Belirteci en son ekleyin. Oluşturulurken yalnız bir kez gösterilir. Değerleri kaynak koduna, ekran görüntüsüne, iş akışı dosyasına, iş günlüğüne veya hata kaydına yazmayın.

## 8. İmza erişimi hazır olduğunda iş akışını çalıştırın

Bugünkü taslak için etiket oluşturmayın. İmza hattı ve onaylayan kişiler hazır olunca aşağıdaki etiketli süreci kullanın. Altı sırrın herhangi biri eksikse yalnız `idmLite-vX.Y.Z-unsigned-candidate` oluşturulur. Release işi yalnız `idmLite-vX.Y.Z-signed-candidate` kabul eder. İki imza isteği de [SignPath eyleminin v1 sürümüne](https://raw.githubusercontent.com/SignPath/github-action-submit-signing-request/v1/action.yml) gider. Her biri için 40 dakika zaman aşımı tanımlıdır. Başvuru süresi değişir.

**Süre değişir.** [Windows iş akışında](../.github/workflows/build.yml) önce normal push ve pull request testlerini kontrol edin. Uygulamanın üç parçalı sürümüne karşılık gelen yeni `vX.Y.Z` etiketini incelenmiş commit’e gönderin. Örneğin sürüm `0.11.0` ise etiket `v0.11.0` olur. Geçmiş bir yayın etiketini taşımayın.

İmzalama sırrı yokken derleme ve testler çalışabilir. İmzalama atlandığında çıkan dosyalar test adayı olarak kalır. İmzalı akışta önce uygulama ve kaldırıcı isteğini, ardından bunları içeren kurucu isteğini SignPath’te inceleyin. Her iki istekte depo, etiket, commit ve dosya listesini doğrulayarak elle onaylayın. Hatalı imza veya zaman aşımında sorunu giderip yeni adayı yeniden doğrulayın. [Son özetler](../scripts/finalize-windows.ps1) kurucu imzalandıktan sonra oluşturulur.

<a id="windows-signatures"></a>

## 9. İmzalı adayı Windows’ta doğrulayın

**Süre değişir.** Başarılı etiket çalıştırmasından aday dosyaları ve `windows-evidence` raporlarını alın. Kurucu, ZIP ve `SHA256SUMS.txt` dosyasını aynı boş klasöre koyun. PowerShell 7 ile o klasörde aşağıdaki komutları çalıştırın. Manifest özetini güvenilir GitHub Actions çalıştırmasının özetiyle karşılaştırın. Beklenen yayıncıyı ayrıca SignPath’teki onaylı sertifika bilgileriyle eşleştirin. [Windows imza doğrulaması](https://learn.microsoft.com/en-us/powershell/module/microsoft.powershell.security/get-authenticodesignature).

```powershell
$ErrorActionPreference = 'Stop'
$version = '0.11.0' # Denetlenen etikete göre değiştirin.
$prefix = "idmLite-$version-win-x64"
$setup = "$prefix-setup.exe"
$zip = "$prefix-portable.zip"
$lines = @(Get-Content -LiteralPath .\SHA256SUMS.txt)
if ($lines.Count -ne 2) { throw 'Beklenmeyen özet dosyası' }
(Get-FileHash -LiteralPath .\SHA256SUMS.txt -Algorithm SHA256).Hash
foreach ($name in $setup, $zip) {
    $sum = (Get-FileHash -LiteralPath $name -Algorithm SHA256).Hash
    if ($lines -notcontains "$sum  $name") { throw "Özet eşleşmedi $name" }
}
$dest = Join-Path $PWD ("kontrol-" + [guid]::NewGuid())
Expand-Archive -LiteralPath $zip -DestinationPath $dest
$paths = @($setup)
foreach ($file in 'idmLite.exe','idmLite.dll','IdmLite.Core.dll','IdmLite.Browser.dll',
                  'native-host\IdmLite.NativeHost.exe') {
    $paths += Join-Path $dest $file
}
$publisher = $null
foreach ($path in $paths) {
    $sig = Get-AuthenticodeSignature -LiteralPath $path
    if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate) {
        throw "Geçerli zaman damgalı imza bulunamadı $path"
    }
    if (!$publisher) { $publisher = $sig.SignerCertificate.Thumbprint }
    if ($publisher -ne $sig.SignerCertificate.Thumbprint) { throw "Farklı yayıncı $path" }
    $sig.SignerCertificate | Select-Object Subject, Thumbprint
}
```

Temiz bir Windows hesabında [kurulum ve kaldırmayı](../README.md#kurulum-ve-kaldırma-kontrolü), [tarayıcı senaryolarını](BROWSER-VERIFICATION.md) ve [Windows kontrollerini](WINDOWS-VERIFICATION.md) uygulayın. Yüklenmiş kaldırıcıyı da kaldırmadan önce `Get-AuthenticodeSignature` ile denetleyin. SAC açıkken uygulamayı, ZIP’i ve yerel aracı deneyin. Bir bileşen engellenirse yayını durdurun. Güvenlik özelliklerini açık tutun.

Sonuçlar uygunsa aynı etiket için **Actions → Windows build and verification → Run workflow** ekranında `candidate_run` alanına başarılı çalıştırmanın kimliğini, `manifest_sha256` alanına denetlenen özet dosyasının SHA-256 değerini yazın. Yalnız elle kontrol ettiğiniz dosyalar için `verified` seçeneğini onaylayın. İmzalama veya yeniden paketleme özetleri değiştirirse kontrolleri tekrarlayın.

İş akışı yalnız taslak oluşturur. Aynı sürüm için imzasız bir taslak zaten varsa önce onun notlarını ve eklerini inceleyin. Doğrulanan imzalı paketler ve yeni özetler birlikte değiştirilmeden yayımlamayın.

## B planı — Certum Open Source Code Signing

**Süre değişir.** Başvuru kabul edilmezse veya henüz doğrulanmış bir yayın geçmişiniz yoksa düşük maliyetli, ücretli Certum seçeneğini değerlendirin. 28 Aralık 2026 kontrolünde [SimplySign bulut ürünü](https://shop.certum.eu/open-source-code-signing-on-simplysign.html) 49 €, [kart ve okuyuculu ürün](https://shop.certum.eu/open-source-code-signing.html) 69 € olarak listeleniyordu. Güncel fiyat, geçerlilik süresi, Türkiye’den doğrulama ve teslimat koşullarını satın almadan önce kontrol edin.

[Certum koşullarına](https://support.certum.eu/en/code-signing-required-documents/) göre ürün bireysel ve ticari olmayan açık kaynak dağıtımına yöneliktir. Kimliğinizi, adınıza düzenlenmiş hizmet faturasını ve katkınızı gösteren herkese açık proje bağlantısını hazırlayın. Sertifika Windows’ta erişilebilir olduğunda [yerel imzalama adımlarını](SIGNING.md#yerel-imzalama) ve yukarıdaki imza ile Windows kontrollerini uygulayın. [Store/MSIX seçeneğinin](SIGNING.md#microsoft-store-ve-msix) tarayıcı bağlantısı için ayrı uyumluluk testleri gerektirdiğini dikkate alın.
