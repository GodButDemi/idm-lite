# idmLite 0.10.0 · Windows doğrulama raporu

28 Aralık 2026 · Windows 11 x64, 10.0.26300.0 · .NET SDK 8.0.428 · Node.js 24.24.0 · protokol v1

**Dağıtım kararı** — Bu aday için yayın onayı yok. Windows’ta masaüstü uygulamasından gerçek bir indirme doğrulandı. Smart App Control yerel iletişim aracının kitaplığını engelledi. Tarayıcıdan otomatik aktarım bu bilgisayarda kullanıma hazır kabul edilemez. Güvenlik ayarları değiştirilmedi.

| Sınama | Sonuç |
| --- | --- |
| Release derlemesi | 0 hata, 0 uyarı |
| Windows xUnit Release | 141 testten 140 geçti, 1 başarısız, 0 atlanan. Protokol 27/27, rehber 4/4, önceki testler 109/110 |
| Windows xUnit Debug | İlke test kitaplığını yükletmedi. 0 test keşfi başarısız sayıldı |
| Node.js ile tarayıcı olayları | 12/12 geçti. Sahte API ve port ile tıklama, hata, aç/kapa, hariç tutma, tekrar, yönlendirme, Firefox ve Chromium kontrolleri |
| Yerel HTTP sınaması | Kaynak sayfasız GET 403, geçerli Referer ile HEAD 200, Range 206 ve tam GET için SHA-256 eşleşti |
| ZIP’in çıkarılması ve WPF | Yayımdaki 686 dosyanın tamamı birebir karşılaştırıldı. `--smoke-test` çıkış kodu 0. İki tema, iki dil, kurulum penceresi ve gerçek pipe ile doldurulan URL formu geçti |
| Geçici HKCU kaydı | Geçici dizine kopyalama ve üç kayıt ile iki izin listesinin kontrolleri geçildi. Gerçek tarayıcı kayıtları değiştirilmedi. Test sonunda test anahtarı kalmadı |
| ZIP’ten gerçek yerel araç | `--browser-smoke-test` çıkış kodu 1. Alt süreçte `IdmLite.NativeHost.dll` yüklemesi engellendi. Üst süreç stdio yanıtı alamadı |
| Inno Setup | Kurucu derlendi. Bu adayda yükleme, kısayollar, oturum açılışı ve kaldırma elle doğrulanmadı |
| Chrome, Edge ve Firefox | Gerçek profilde yükleme, kapalı uygulamayı tarayıcıdan başlatma, bildirim tıklamasından WPF’ye tam aktarım ve tarayıcı Downloads denetimleri bekliyor. [Elle test matrisi](../README.md#elle-tarayıcı-testi) |

## Windows’ta gözlenen pencere ve indirme davranışı

1. ZIP ayrı bir dizine çıkarıldı. İlk açılışta [kurulum rehberi](idmLite-setup.png) göründü. Kapatıp tekrar başlatınca yalnız ana pencere açıldı.
2. Açık WPF uygulamasına doğrudan `\\.\pipe\idmLite` üzerinden v1 ping gönderildi. Rehber yeniden açıldı. “Ping alındı” yeşile döndü. Gerçek tarayıcı kaydı olmadığı için “Kayıtlı değil” ve “Bağlı değil” kırmızı kaldı. Ayarlardaki iki sürüm alanına da 0.10.0 yazıldı.
3. İlk yerel sunucuya korumalı oturumun dışındaki uygulamadan bağlantı kurulamadı. Erişilebilir ikinci deneme sunucusu 127.0.0.1 üzerinde 18764 numaralı portta çalıştırıldı. Örnek `addDownload` iletisi açık WPF uygulamasına doğrudan gönderildi. URL, kaynak sayfa, test User-Agent değeri, dosya adı, türü ve boyutu formda görüldü. Kullanıcı onayı öncesinde indirme başlamadı.
4. “URL ekle” ile dosya üç parçada indi. Uygulamanın deneme hedefinde yalnız **idmLite-source.csv** vardı. Boyut 3.145.747 bayt, SHA-256 `ae80f910a9bea13abb8bc474606588afd6b3a58981d4ff1a97e898c677ecbbd3`. Sunucu özetiyle eşleşti. Boş veya kısmi dosya görülmedi. Bu klasör tarayıcıların gerçek Downloads klasörlerinden ayrıdır.
5. İlk bağlantı hâlâ beklerken bildirim tıklamasıyla aynı `ping, openSetup=true` mesajı doğrudan iletildi. “Eklenti kurulumu indirmeler bitince açılacak” göründü. Bekleyen istek duraklatılınca rehber açıldı. Deneme kopyası kapatıldı.

## İlke kayıtları

Windows CodeIntegrity/Operational 3077 olaylarında ilke `VerifiedAndReputableDesktop`, durum `0xc0e90002` ve yükleme hatası `0x800711C7` görüldü. [Microsoft ilke listesi](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/inbox-appcontrol-policies). Bu olaylar için SmartScreen’de “Yine de çalıştır” adımı uygulanamaz.

| Olay kayıt numarası | İlgili dosya | Etki |
| --- | --- | --- |
| 6119135 | CrashWorker.dll | %40’ta süreç kapatma testi başlatılamadı |
| 6119140 | idmLite.exe | Doğrudan derleme dizinindeki çalıştırılabilir dosya engellendi. Yayımlanan klasör uygulaması açıldı |
| 6119150 | IdmLite.Tests.dll | Debug test keşfi çalışmadı |
| 6119170 | IdmLite.NativeHost.dll | ZIP’teki kitaplığın SHA-256 değeri olayla eşleşti |

Engellenen yerel kitaplığın SHA-256 değeri `c4239f100759f17ed4c8790901763d2be21ef4bc29d641ffd4833bc18bb20675`. Bağımsız WPF kontrolü, yerel aracın başarılı çalıştığını kanıtlamaz. Yayın için [imzalama](SIGNING.md) sürecini ve aynı paketler üzerindeki Windows doğrulamasını uygulayın.

## Tekrarlama

Aşağıdaki komutlar Windows’ta proje kökünde PowerShell 7 ile çalışır. Son iki komut için tarayıcıdan bağımsız, açık bir idmLite test kopyası kullanın. Gerçek profilinizde açık işleriniz varsa önce ayrı bir test oturumuna geçin.

```powershell
dotnet build IdmLite.sln -c Release
.\scripts\test-windows.ps1 -Configuration Release
node --test tests/browser/extension.test.cjs
node scripts/browser-fixture.mjs --check
# ZIP ve eşleşen publish dizini hazırken, idmLite kapalıyken
.\scripts\test-portable.ps1
# Bir terminalde test sunucusunu açık bırakın
node scripts/browser-fixture.mjs
# İkinci terminalde, taşınabilir test kopyası açıkken
node scripts/browser-pipe-demo.mjs ping
node scripts/browser-pipe-demo.mjs download
node scripts/browser-pipe-demo.mjs setup
```

Sunucu ve göndericide aynı `IDMLITE_TEST_PORT` değeriyle farklı bir port seçilebilir. Varsayılan 18763’tür. Bu betikler tarayıcıya eklenti kurmaz ve kullanıcı çerezi okumaz.

## Denenen dosyalar

| Dosya | SHA-256 |
| --- | --- |
| idmLite-0.10.0-win-x64-portable.zip | `05809aee260b3ee4347b754da8aa20df0acd93c37bcc3ec6a3dce80da57b2f67` |
| idmLite-0.10.0-win-x64-setup.exe | `fc8ad13a7d3046b5165d3ee49390c86486d18ad4aba8fa7b9c8b5b7e2e73283e` |