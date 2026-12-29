# idmLite · Proje durumu ve sıradaki işler

29 Aralık 2026 · [Kullanım](../README.md) · [Tam proje ağacı](PROJE-AGACI.md) · [Tarayıcı deneyi](TARAYICI-0.12.6.md) · [Değişiklik günlüğü](../CHANGELOG.md)

**Şu an iki sorun üzerinde çalışıyoruz.** Windows bazı imzasız bileşenlerin yüklenmesini engelliyor. Bağımsız Chrome eklentisi ise son YouTube denemesinde görüntü ve sesi seçebildi, fakat medya sunucusu dosyayı göndermedi. Bu sorunların oluştuğu yerler ve başarı ölçütleri farklı.

## Hangi sürüm nerede?

| Sürüm | Kim kullanır? | Durum |
| --- | --- | --- |
| [0.11.0 · Windows ZIP](https://godbutdemi.github.io/idm-lite/idmLite.zip) | Yalnızca dosya indirmek isteyen kullanıcı | İndirme sayfasının dağıttığı imzasız, taşınabilir paket. ZIP'i tamamen ayıklayıp `idmLite.exe` dosyasını açın. Yeni video özelliklerini içermez. |
| [0.12.0 · Windows denemesi](WINDOWS-0.12.md) | Önceki denemenin sonuçlarına bakanlar | Video araçlarının eklendiği taslak. Temiz Windows ile SAC açık yerel bilgisayarda farklı sonuçlar alındı. |
| [0.12.1 · Windows kaynak kodu](../src/IdmLite.App/IdmLite.App.csproj) | Windows geliştiricileri | WPF uygulaması, HTTP motoru, masaüstüne bağlı eklentiler ve ayrı video bileşeni. Kaynak kodun sürümü indirme sayfasından ileride. |
| [0.12.6 · tarayıcı modu](../extension/browser-mode/README.md) | Chrome ve Edge'de deney yapmak isteyenler | Ayrı bir Manifest V3 eklentisi. Masaüstü uygulaması ve yerel yardımcı olmadan çalışır. YouTube'dan doğrudan sesli dosya aktarımı henüz doğrulanmadı. |

**Dağıtım kararı.** Kişisel kullanım için tek Windows indirme bağlantısı korunuyor. Ücretli lisans, kurucu zorunluluğu veya imza alma çalışması yok. [Windows iş akışı](../.github/workflows/build.yml) push ve PR sonucunda denetim yapar. [İndirme sayfası iş akışı](../.github/workflows/download.yml) ayrıca elle çalıştırılır ve belirli bir ZIP'in özetini doğrular. Kaynak kodu göndermek kullanıcıların ZIP'ini, sürüm etiketlerini veya taslağı değiştirmez.

## Hangi parçalar nasıl çalışıyor?

### 1. Masaüstünde bir dosyanın yolculuğu

1. **URL ekle** tek veya toplu HTTP/HTTPS adresi alır. [DownloadManager](../src/IdmLite.Core/DownloadManager.cs) sırayı, başlangıç saatini ve eşzamanlı işleri yönetir. Varsayılanlar üç eşzamanlı iş, iş başına sekiz bağlantıdır. Küresel ve dosya bazında hız sınırları ayrı uygulanır.
2. [HttpSession](../src/IdmLite.Core/HttpSession.cs) HEAD ile boyutu, aralık desteğini, türü, adı ve yönlendirmeleri inceler. Dosya adı için sunucu başlığı, tür ve URL bilgisi kullanılır. Kaynak sayfa, kullanıcı aracısı ve oturum boyunca alınan çerezler HTTP istemcisinde ele alınır. Elle girilen çerez başka bir kökene aktarılmaz.
3. [FileLayout](../src/IdmLite.Core/FileLayout.cs) disk boşluğunu ve dosya adını kontrol eder. Sunucu aralık destekliyorsa her parçayı en az 1 MiB tutarak 1–32 bağlantı planlar. Boyut belirsizse veya aralık desteği yoksa tek akış kullanır. Sunucunun gönderdiği aralık ayrıca doğrulanır.
4. [SegmentTransfer](../src/IdmLite.Core/SegmentTransfer.cs) işçileri aynı `.idmLite/<iş kimliği>/download.part` dosyasının ayrı konumlarına yazar. Yaklaşık her 1 MiB veya bir saniyede veri diske aktarılır, ardından [SQLite](../src/IdmLite.Core/StateStore.cs) konumu güncellenir. Önceki sürümün parça dosyaları devam sırasında içeri alınabilir.
5. Devam ederken boyut, aralık desteği ve sunucunun dosya doğrulayıcıları yeniden kontrol edilir. Dosya değişmişse eski parçalar kullanılamaz. Aralık desteklemeyen bir aktarım kesilirse baştan başlar. Tam dosyada SHA-256 hesaplanır ve var olan hedefin üzerine yazmadan taşıma yapılır.

**Sunucu hataları.** HTTP motoru 408, 429 ve 503 için artan beklemeyle toplam beş deneme yapar. Bağlantı koparsa üç kez yeniden dener. 429 veya 503 sonrasında [uyarlanabilir sınır](../src/IdmLite.Core/AdaptiveConnections.cs) aynı kaynakta yeni istekleri örneğin 8 → 4 → 2 → 1 azaltır. On ardışık başarıyla eski sınıra dönülür. 401 ve 403 için sınırlı Referer denemeleri vardır. Bağımsız tarayıcı modunda bu C# kodu çalışmaz.

### 2. Masaüstünde kullanıcı kontrolleri

- Türkçe ve İngilizce kaynaklar, açık ve koyu tema, kategoriler, arama, bildirim alanı, isteğe bağlı pano takibi ve Windows ile başlatma var.
- Satıra çift tıklayınca bağlantı tablosu, parça ilerlemesi ve son 60 saniyenin hız grafiği açılır. Pencere kapansa da iş sürer. Başarılı bitişte pencereyi kapatma seçilebilir.
- Çoklu seçim ve Delete destekleniyor. Listeden kaldırılan kayıt geçmişte kalır. Geçmişten silmek kaydı ve parça bilgisini kaldırır. Hedef dosyayı silmek ayrıca seçilir. Başarılı yeniden deneme kaydı geçmişten çıkarır.
- Hakkında penceresi sürüm ve kısa commit kimliğini gösterir. Geri bildirimde kullanıcı gönderilecek veriyi görür. Günlük ekleme kapalı başlar. Hata durumunda pano ve e-posta seçenekleri kalır.

### 3. Tarayıcıdan masaüstüne aktarım

`extension/chrome` veya `extension/firefox` → `IdmLite.NativeHost.exe` → `\\.\pipe\idmLite` → WPF onayı → indirme kuyruğu.

Chrome ve Edge aynı klasörü kullanır. Firefox'un ayrı manifesti vardır. Site istisnaları, dosya uzantıları, bağlantıya sağ tıklama ve isteğe bağlı Ekle düğmesi burada yönetilir. Dosya listesi gezinme bağlantılarını süzer. Uygulama aktarımı kabul etmezse tarayıcının kendi indirmesi korunur.

[Protokol v2](../src/IdmLite.Browser/BrowserProtocol.cs) istekleri 8 KiB ile sınırlar. `ping` bağlantıyı denetler, `addDownload` kullanıcı onayını açar, `list` son 50 görünür kaydı döndürür. Panel son beş kaydı gösterir. `action` duraklatma, sürdürme, iptal ve listeden kaldırma işlemlerini taşır. [Pipe kimlik denetimi](../src/IdmLite.Browser/PipeClientIdentity.cs) yerel işlem yolunu ve dosya özetini kontrol eder.

**Çerez aktarımı.** [Siteye özel izin](../README.md#dosya-indirmelerinde-otomatik-çerez-aktarımı) varsayılan olarak kapalıdır. Onaylanan dosya adresinin çerezleri masaüstü formunda otomatik doldurulur. Chrome ve Firefox ortak kodu kullanır. İsteğe bağlı `cookieTruncated` alanı v2 dosya mesajına eklendi. Eski 4.096 karakter sınırı 8.000 oldu. Tam JSON ileti sınırı 8.192 UTF-8 bayt olarak kaldı. Yardımcı alıcı yolunu denetler. Aktarılan değerler SQLite'a kaydedilmez. Bağımsız modun YouTube istekleri bu yolu kullanmaz.

### 4. İki video yolu

| | Windows 0.12.1 | Bağımsız tarayıcı 0.12.6 |
| --- | --- | --- |
| Başlangıç | Masaüstündeki Video indir penceresi veya eklentide algılanan video | Panelde URL, etkin sekme veya YouTube sayfasındaki düğme |
| Çalıştığı yer | [IdmLite.Video](../src/IdmLite.Video/) ve kullanıcı onayıyla alınan yt-dlp, FFmpeg, FFprobe, Deno | [Tarayıcı kodu](../extension/browser-mode/chrome/), Chrome indirme yöneticisi ve geçici tarayıcı dosya alanı |
| Kapsam | YouTube, X, TikTok ve Reels sayfalarını tanıyabilir. Her sitede canlı aktarım doğrulanmadı. | YouTube seçenekleri ve diğer sayfalarda aynı kaynaktan doğrudan HTTPS MP4, MOV, WebM dosyaları. Kategori filtresi yok. |
| Kontrol | Yerel iki çözünürlüklü HLS örneği ve paketlenmiş WPF formu | Otomatik kaynak seçimi ve hata testleri. Son gerçek YouTube aktarımı HTTP 403 ile durdu. |

İki mod da kullanıcının indirme izni olan içerikler için tasarlandı. Canlı yayın, korumalı içerik ve oturum gerektiren videolar kapsam dışı. Bağımsız mod NASA arşivine geçmez ve oynatma başlatmaz. [59. saniyeden doğrudan indirme denemesine kadar ölçümler](TARAYICI-0.12.6.md).

## Test sonuçlarını nasıl okumalı?

| Koşu | Sonuç | Kapsam |
| --- | --- | --- |
| [0.12.0 Windows raporu](WINDOWS-0.12.md) | Temiz Windows'ta 215 geçti. Yerelde 214 geçti, 1 engellendi. | Eski kaynakta çökme testi yardımcısı `CrashWorker.dll` engellendi. Yardımcı Windows ZIP'ine girmez. |
| [0.12.1 tabanı · c759692](https://github.com/GodButDemi/idm-lite/actions/runs/52528805479) | GitHub Actions Windows işi başarılı | Bu kaydın ait olduğu commit'te derleme, Windows testleri, ZIP, yerel yardımcı ve sentetik video adımları geçti. Kişisel bilgisayardaki SAC koşulunu veya canlı YouTube erişimini kanıtlamaz. |
| Önceki yerel 0.12.1 Release denemesi | 218 sonuçtan 79 geçti, 139 başarısız | 139 hata kaydında `IdmLite.Core.dll` ve `0x800711C7` görüldü. Yüklenemeyen kodun davranışı bu sonuçlardan anlaşılamaz. |
| Bu değişiklik için Git dizininden çıkarılan temiz kopya | .NET SDK 8.0.428 ile Release derlemesi 0 hata, 0 uyarı. Çıktıda 17 Chrome ve 17 Firefox dosyası var. | Bağımsız mod ve testleri Windows paketinin dosya listesinden çıkarıldı. Yeni bir Windows ZIP dağıtılmadı. |
| Aynı kopyada yerel xUnit | **Engelli. 0 test çalıştı.** | `IdmLite.Tests.dll` keşif sırasında yüklenemedi. SAC açık, hata `0x800711C7`. Code Integrity 3077, `VerifiedAndReputableDesktop`, `0xc0e90002`. Boş TRX başarı sayılmıyor. |
| Çerez güncellemesi · Node.js 24.24.0 | 34 masaüstü eklentisi testi ve 28 bağımsız mod testi geçti. 0 başarısız, 0 atlanan. Yerel HTTP denetimi de geçti. | [Video denemesi](TARAYICI-0.12.6.md) ayrı kaydedildi. |
| Çerez güncellemesi · Chrome for Testing 148 | 6 gerçek MV3 dosya senaryosu ve 1 video senaryosu geçti. Chrome 159 ile 3 ayrı sunucu kontrolü geçti. | MV3 test alıcısı açık izinde `oturum=ABC123`, kapalı izinde boş başlık gördü. Windows paket testi ayrıca gerçek yardımcı, WPF formu, HEAD, GET ve diskteki dosyayı sınar. |

**SAC açık kalıyor.** Sadece isteğe bağlı tarayıcı veya video bileşeni yüklenemediğinde manuel HTTP yolu bağımsız çalışacak şekilde ayrıldı. Windows zorunlu `IdmLite.Core.dll` dosyasını veya ana uygulamayı engellerse pencere açılamaz. Test keşfi engeli, dağıtılan EXE'nin de engellendiği anlamına gelmez. Her dosya ve derleme için kanıt ayrı tutulur.

## Kalan işler ve bitiş ölçütleri

| Öncelik | İş | Hangi kanıtla kapanır? |
| --- | --- | --- |
| 1 | YouTube medya sunucusunun HTTP 403 yanıtını araştırmak | İzinli bir videoda oynatmasız, harici arşivsiz aktarım. Kaynağı, en yüksek uyumlu kaliteyi, tam süreyi, sesi, dosya boyutunu, SHA-256'yı ve geçen süreyi belgelemek. Ret durumunda eksik dosya bırakmamak. |
| 1 | Güncel Windows adayını gerçek dağıtım koşullarında doğrulamak | Aynı commit için en az 229 benzersiz testin tamamının geçmesi, temiz ZIP'in SAC açık hedefte açılması, tarayıcı modülü varken ve yokken manuel indirme, dosya özeti ve video formu kontrolü. |
| 2 | Bağımsız modun dağıtımını tekrarlanabilir kılmak | 28 bağımsız testi CI'a eklemek. Temiz kaynak kopyasından sürümlü ZIP ve dosya özetlerini üreterek Chrome ve Edge'de ayrı doğrulamak. |
| 2 | Tarayıcı ve masaüstü birlikte çalışırken hataları doğrulamak | Temiz profillerde normal, kapalı, hariç tutulan, çift tıklanan ve reddedilen indirmeleri gerçek yardımcıyla denemek. Dosya sayısını ve kalıntıları kontrol etmek. |
| 3 | Genel indirme kanalını güncellemek | Aynı adayın testlerini ve özetini bağlantılı yayımlama notlarına eklemek. Yalnızca dağıtım kararı verildiğinde Pages'teki ZIP, sürüm ve özet bilgilerini birlikte değiştirmek. |

## Bir sonraki çalışma için

Temiz bir kaynak kopyasında Windows, .NET 8 SDK, PowerShell 7 ve Node.js 22+ kullanın. Aşağıdaki komutlar depo kökünden çalışır. Windows test betiği gerekli senaryoları ve sonuç sayısını denetler. Ham `dotnet test` komutunun çıkış koduna tek başına güvenmeyin.

```powershell
node --test tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs
node scripts/browser-fixture.mjs --check
dotnet build IdmLite.sln -c Release
./scripts/test-windows.ps1 -Configuration Release
```

- [Paket ve WPF testleri](../README.md#windows-testleri-ve-paket-üretimi) · [Elle tarayıcı matrisi](../README.md#elle-tarayıcı-testi) · [SAC teşhisi](../scripts/check-app-control.ps1)
- Taşınabilir modda `config.json` ve `state.db` uygulamanın yanında bulunur. Diğer durumda `%APPDATA%\idmLite` kullanılır. Günlükler `%APPDATA%\idmLite\logs` altındadır.
- Hata raporuna sürümü, commit'i, ortamı, tekrar adımlarını ve beklenen sonucu yazın. Kişisel yol, çerez, süreli medya adresi, ham veritabanı veya düzenlenmemiş test günlüğü göndermeyin. [Güvenlik bildirimi](../SECURITY.md).
