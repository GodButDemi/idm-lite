# 0.11.0 ilk imzasız Windows denemesi

Bu sayfa ilk denemenin arşividir. [Son Release testleri, yerel imzalama ve yayın kararı](RELEASE-CHECK.md) ayrı kaydedildi.

28 Aralık 2026 · Windows 11 x64 10.0.26300.0 · .NET SDK 8.0.428 · PowerShell 7 · Node.js 24.24.0

**Yayın kararı** — İmzalı paket üretilemedi. SAC açıkken imzasız masaüstü sürümü engellendi. Gerçek Chrome aktarımı ve canlı pencere davranışı doğrulanamadı. Bu adayın GitHub Release olarak yayımlanması uygun değildir.

## Windows uyarısının kaynağı

`CodeIntegrity/Operational` günlüğünde 3077 olayları için ilke `VerifiedAndReputableDesktop`, durum `0xc0e90002`. Yükleyici hatası `0x800711C7`. Aynı ActivityID değerine sahip 3089 olaylarında `TotalSignatureCount=0`. Bunlar Smart App Control engelleridir. SmartScreen uyarısında görülebilen “Yine de çalıştır” seçeneği burada geçerli değildir. [Microsoft olay açıklamaları](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/event-id-explanations) ve [SAC kuralları](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview).

| Deneme | İkili | 3077 kayıt no. | Eşleşen 3089 örneği | İmza sayısı |
| --- | --- | ---: | ---: | ---: |
| 0.10.0 Release, ilk 141 test | CrashWorker.dll | 6120510 | 6120511 | 0 |
| 0.11.0 Release testleri | IdmLite.Browser.dll | 6120525 | 6120526 | 0 |
| 0.11.0 Debug testleri | IdmLite.Core.dll | 6120550 | 6120551 | 0 |
| 0.11.0 ZIP’ten açılış | idmLite.dll | 6120560 | 6120561 | 0 |

Kayıt numaraları bu bilgisayara aittir. Yeni dosyalar için olaylardaki SHA-256, ilgili yapılandırmanın diskteki ikilisiyle karşılaştırıldı. İlk satırdaki eski test yardımcısının SHA-256 değeri `5f74679584906afedcd4412ea42cbc9b54dc4dadb9cb4f607bf9916759817bdc`. Önceki `IdmLite.NativeHost.dll` engeli 6119170 numaralı [arşiv kaydında](BROWSER-VERIFICATION.md) bulunuyor. Canlı günlük döndüğü için o eski kayda ait 3089 yeniden okunamadı. Eski dağıtım dizininde arşivleme öncesi Authenticode durumu `NotSigned` idi. Koruma düzeyinde veya istisnalarda değişiklik yapılmadı.

## Test ve dağıtım sonuçları

| Sınama | Kanıt ve kapsam |
| --- | --- |
| Önceki Release | İlk 141 test yeniden çalıştırıldı. 140 geçti. Tek hata `IdmLite.Tests.DownloadTests.ProcessExitAtFortyPercentResumesFromDisk` içinde imzasız `CrashWorker.dll` yüklenirken oluştu. |
| Yeni Release | Derleme 0 hata, 0 uyarı. 165 testten 114 geçti, 51 başarısız. Önceki çökme testi geçti. Dört uyarlama testi geçti. 51 testte `IdmLite.Browser.dll` yükleme engeli var. |
| Yeni Debug | Derleme başarılı. Keşif de etkilendi. 160 sonuçtan 48 geçti, 112 başarısız. 45 protokol testi ve üç süreç doğrulama senaryosu bu çalıştırmada geçti. `IdmLite.Core.dll` yükleme engeli var. 165 şartı sağlanmadı. |
| Tarayıcı olayları | Windows’ta Node ile 18/18 geçti. Gerçek tarayıcı API’leri taklit edildi. |
| Yerel HTTP | Referer gerektiren GET, 403, HEAD 200, Range 206 ve geçici test çereziyle tam dosya özeti sınandı. CSV 3.145.747 bayt. SHA-256 `ae80f910a9bea13abb8bc474606588afd6b3a58981d4ff1a97e898c677ecbbd3`. |
| Yerel araç | Tek `native-host/IdmLite.NativeHost.exe` üretildi. 67.615.953 bayt. Windows’ta bağımsız süreçte hatalı işlem, eksik yapılandırma ve büyük ileti kontrolleri geçti. Standart çıkış çerçeveleri okundu, işlem 0 ile kapandı. İmzasızdır. |
| Inno ve ZIP | Inno Setup kurucusu derlendi. ZIP’te 502 yayın dosyası karşılaştırıldı. `CrashWorker.*` ve ayrı yerel araç DLL’si yok. ZIP’ten WPF açılışı engellendi. Kurulum, kısayollar ve kaldırma bu adayda sınanamadı. |
| İmzalama | SignTool bulundu, dağıtım ve test planları listelendi. Sertifika olmadan imzalama güvenli şekilde durdu. Inno harici imza girdileri hazırlandı. Uygulama, kaldırıcı ve kurucu için geçerli imza ya da zaman damgası üretilmedi. GitHub iş akışı uzaktan çalıştırılmadı. |

Bu farklı çalıştırmaların sonuçları birleştirilemez. Önceki çökme testine atlama veya başarısızlığı gizleme eklenmedi. Yardımcı süreç yalnızca testte kullanılır. Testler için ayrıca imzalanabilir. Engelin bir derlemede görülmemesi yeni sürümlerin de kabul edileceği anlamına gelmez.

## Tekrar doğrulama

1. `scripts/check-app-control.ps1` ile SAC ve imza durumunu inceleyin. Betik, olay günlüğü okunamazsa veya eski kayıt yoksa bunu belirtir. Özet `TestResults/app-control.json` içindedir.
2. [İmzalama rehberine](SIGNING.md) göre güvenilir sertifika edinin veya onaylı SignPath projesi kullanın. Bu cihazda sertifika depolarında özel anahtarı olan geçerli kod imzalama sertifikası bulunmadı. Yerel SignPath belirteci ve yapılandırılmış Git uzak deposu yoktu.
3. SAC açıkken 165 testin aynı yapılandırmada geçtiğini, imzalı ZIP’te iki WPF kontrolünün çıkış kodunun sıfır olduğunu ve kayıtlı EXE ile dağıtımın aynı özete sahip olduğunu doğrulayın. `--smoke-test` sekiz satırın görünürlüğünü, iptali, işaretli ve işaretsiz kapanmayı kontrol eder. `--browser-smoke-test` geçici kayıt, gerçek stdio ve kaynak denetimli pipe üzerinden WPF’yi sınar.
4. [Tarayıcı matrisini](../README.md#elle-tarayıcı-testi) uygulayın. Yerel sunucudaki `session.csv` uygulamaya kendi geçici çerezini verir. Tarayıcının gerçek oturum çerezleri aktarılmaz. Bu deneme harici sitelerdeki kullanıcı oturumu kontrolünü kanıtlamaz.

## İmzasız adayların SHA-256 değerleri

| Dosya | SHA-256 |
| --- | --- |
| idmLite-0.11.0-win-x64-portable.zip | `bc9e9a1a6615dba2f5b7c1ef53c52cd99ceca2557cce310db80ad0de543e978d` |
| idmLite-0.11.0-win-x64-setup.exe | `ced0a456635a851880348c7f1bbc509e216999d03bb7cf953feac07fbdc541c6` |
| IdmLite.NativeHost.exe | `6936fd4f6846646ea11ec1515ebd0e2e4d87f24bbc9c07ebb5d9ef620ed357c1` |

İmzalama yapıldığında özetler değişir. Yeni kanıtlar imzalanan dosyalardan üretilmelidir.
