# idmLite 0.11.0 yayın öncesi Windows kontrolü

> **Windows xUnit engelli — gerçek sertifika bekleniyor.** Açık kaynak adayı için yerel Windows denemesinde 173 xUnit testinin 122’si geçti, 51’i `IdmLite.Browser.dll` yüklenemediği için engellendi. CodeIntegrity 3077 olayları aynı dosya özetlerini doğruladı. Yerel araç ve taşınabilir uygulama da engellendi. 22 JS, 5 MV3 ve 3 Chrome testi geçti. MV3 testlerinde yerel test alıcısı kullanıldı. [0.11.0 notları](RELEASE-NOTES-0.11.0.md)

## Geçmiş denemeler

Aşağıdaki 165 testlik tablo eski bir derlemeye ait. Daha sonra farklı derlemelerle yapılan iki denemenin ilkinde 6 test geçti, 167 testin bağımlılıkları engellendi. İkincisinde test derlemesi keşif sırasında engellendi ve hiçbir test çalışmadı.

**Yayın bekliyor.** Windows 11 x64 10.0.26300.0 üzerinde SAC açık kaldı. .NET SDK 8.0.428 ve Inno Setup 6.7.4 kullanıldı. Koşular 28 Aralık 2026 UTC tarihinde yapıldı. Geçici test sertifikasıyla imza üretildi. Güvenilir yayıncı imzası, zaman damgası ve genel dağıtım onayı yok.

## Release testleri

| Ayrı Windows koşuları | Geçti | Başarısız | Atlandı | SAC kaynaklı | Bağımsız test hatası |
| --- | ---: | ---: | ---: | ---: | ---: |
| İlk imzasız koşu | 114 | 51 | 0 | 51 | 0 |
| Güncel kaynak, imzasız | 114 | 51 | 0 | 51 | 0 |
| Yerel test imzası, ilk koşu | 165 | 0 | 0 | 0 | 0 |
| Aynı imzalı dosyalarla tekrar | 165 | 0 | 0 | 0 | 0 |

Derleme 0 hata ve 0 uyarı verdi. İlk TRX ile son TRX’teki 165 test kimliği bire bir eşleşti. Engellenen 51 testin her biri son koşuda geçti. Uygulama mantığında bu 51 sonuçla ilişkili bağımsız bir hata saptanmadı. Testler atlanmadı ve geçme ölçütleri gevşetilmedi.

| İlk koşuda etkilenen sınıf | Doğrudan yükleme hatası | Assert.Throws içindeki yükleme hatası | Son koşuda geçti |
| --- | ---: | ---: | ---: |
| IdmLite.Tests.BrowserProtocolTests | 44 | 1 | 45 |
| IdmLite.Tests.BrowserTransferTests | 2 | 0 | 2 |
| IdmLite.Tests.OnboardingTests | 4 | 0 | 4 |

**Testhost başlatma engeli 0.** Windows test yürütücüsü çalıştı. Ortak bağımlılık `IdmLite.Browser.dll` yüklenemedi. İlk koşudaki 3077 olayları 6120520 ve 6120525. İlke `VerifiedAndReputableDesktop`, durum `0xc0e90002`. Eşleşen 3089 kayıtları sıfır imza bildiriyor. Dosyanın SHA-256 değeri `C818F2EA76EAD31039862539A5D237BF9D8E60F622EC422A39AB46E8A0364F9B`.

Güncel kaynağın imzasız tekrarında 6120565 ve 6120570 numaralı 3077 kayıtları aynı bağımlılığı gösterdi. 50 testin ortak hata iletisi, kişisel yollar çıkarılarak aşağıda verildi.

```text
System.IO.FileLoadException : Could not load file or assembly 'IdmLite.Browser.dll'. Uygulama Denetimi ilkesi bu dosyayı engelledi. (0x800711C7)
```

`BrowserProtocolTests.ProductionPipeRequiresExplicitTrustedImagePaths` aynı yükleme hatasını beklenen istisnayı sınarken bildirdi.

```text
Assert.Throws() Failure: Exception type was not an exact match
Expected: typeof(System.ArgumentNullException)
Actual:   typeof(System.IO.FileLoadException)
---- System.IO.FileLoadException : Could not load file or assembly 'IdmLite.Browser.dll'. Uygulama Denetimi ilkesi bu dosyayı engelledi. (0x800711C7)
```

İki TRX ve ilgili `app-control.json` kopyalarını her koşu için ayrı klasörde saklayın. [Sınıflandırma betiği](../scripts/classify-release-tests.ps1) sınıf, yöntem, hata metni, olay kimliği ve test kimliğiyle Markdown ve JSON karşılaştırması çıkarır.

```powershell
.\scripts\classify-release-tests.ps1 -BeforeTrx .\once\ilk.trx -AfterTrx .\sonra\son.trx
```

## Yerel imza deneyi

[Deney komutu](SIGNING.md#yerel-test-imzası) ile 11 dosya imzalandı. Sertifika parmak izi `0FE49AC8592F491FC28E3F4B3F026B6E8B0E30D4`. Gömülü CMS imzaları SHA-256 ile doğrulandı. `Get-AuthenticodeSignature` hepsinde aynı sertifikayı buldu ve `UnknownError` bildirdi. Windows açıklaması “Bir sertifika zinciri doğru olarak işlendi ancak güven sağlayıcısı tarafından güvenilmeyen bir kök sertifikasında sona erdi.” Bu sonuç `CERT_E_UNTRUSTEDROOT` ile eşleşti. Üretim doğrulaması 11 dosyanın tümünü reddetti. Geçici anahtar silindi. Kişisel ve güvenilen sertifika depolarında test sertifikasının kalmadığı kontrol edildi.

**Yalnız bu deneyin özetleri.** Bunlar genel dağıtım için kullanılmamalıdır. ZIP imzalı dosyaları içerir. Arşivin bütünlüğü ayrıca SHA-256 ile kontrol edilir.

| Dosya | SHA-256 |
| --- | --- |
| `idmLite.exe` | `D8E3CABD4E5C8CDC0286905CB80A847ADEAEBF1D035E5AAD4C1D586CF28B7166` |
| `idmLite.dll` | `098B08DC8064BDCDDA0E616D767546A16E88BA0483A13B7D6611EEE94D22C5E8` |
| `IdmLite.Core.dll` | `DF666C0C7B82FC8525FD6874B69489B965A6EEABBC1C1F16CB54E396A3D3B083` |
| `IdmLite.Browser.dll` | `8F5F3A23755CE9645A111AD66DC8BDCF106938905CF2F492588CDCADFCABC339` |
| `native-host/IdmLite.NativeHost.exe` | `2C6D0FE89CC05715A58A6E002DA8389BA706221D2F8D65D97AF487FA419096AA` |
| `uninst-6.7.4-76783ef2d3.e32` | `2A8068907745C74ED7263FA776ED0EC857D92AD27C56110F56246E6F3A4B390F` |
| `idmLite-0.11.0-win-x64-setup.exe` | `A4DD3EAE72C150C038FCCEC42E82A9CE25A1A123D26786036707791336C13A1E` |
| `test/IdmLite.Tests.dll` | `CA4EB4677234D91C40C63C65DB151413E5C159B98B3C979AB173E3AFAACB15C2` |
| `test/IdmLite.Browser.dll` | `DF042D4E9DA8C343746BC087D79D2513EB469E9F4B8F155CA049246F943E9D2E` |
| `test/IdmLite.Core.dll` | `3E2A29C88D5A751B3C5204FDE63080030CDBA24DFADB024612482ABB007B20C7` |
| `test/CrashWorker.dll` | `723166C53E7A5D874AED464C61723325897946C43F18803FCC215F8044C0EAFF` |
| `idmLite-0.11.0-win-x64-portable.zip` | `3665135A9AAADD7CE37E2BE635C87B0D87005460E29E0DBE005D2AD196D859F9` |

## Çalıştırma sonuçları ve sınırlar

- İlk bağımsız host testi SAC engeliyle durdu. 3077 kaydı **6120575**, `IdmLite.NativeHost.exe` için yukarıdaki aynı dosya özeti, `VerifiedAndReputableDesktop` ve `0xc0e90002` değerlerini içeriyor. 3089 kayıtları 6120574 ve 6120576 bir imza ve doğrulama kodu 18 bildirdi. İlk betik bu yüzden hata döndürdü. Aynı EXE bağımsız tekrarda ve ikinci tam koşuda çalıştı. Geçersiz işlem, eksik yapılandırma ve büyük ileti reddedildi. Çıkış kodu 0. Kararın neden değiştiği bilinmiyor.
- Her iki ZIP kontrolünde de 502 dosya eşleşti. WPF açılışı ve geçici kayıt üzerinden gerçek native messaging → pipe → WPF testi 0 ile kapandı. Kurulum penceresinin SAC uyarısı, görünür ve gizli durumlarıyla sınandı. Gerçek Chrome, Edge veya Firefox kullanıcı profili kullanılmadı.
- Node ile 19 eklenti testi geçti. Host hatası bildirimi, popup durumu, kurtarma ve boş `cookieHeader` denetlendi. HTTP test sunucusunda 403, HEAD 200, Range 206 ve tam indirmenin SHA-256 değeri doğrulandı. Tarayıcı oturum çerezlerini otomatik okuma, aktarma ve kırpma uygulanmadı. Elde girilen değer korunuyor.
- GitHub Actions YAML dosyası ve 19 PowerShell bloğu yerelde ayrıştırıldı. Sırlar tamamen yokken ve altı sırdan her biri tek tek eksikken imzalama atlandı. Altısı örnek değerlerle tanımlandığında imzalama seçildi. Doğru SHA-256 özetlerine sahip geçici imzalı kurucu, Release denetimi tarafından reddedildi. Uzak iş akışı veya yayın komutu çalıştırılmadı.

## Bekleyen doğrulama

[Başvuru ve imzalama rehberine](SIGNING-STEPS.md) göre herkese açık depo, uygunluk ve onay gerekiyor. Geçerli, zaman damgalı imza alınca aynı dosyalarla SAC açık bir Windows sisteminde tüm kontrolleri, gerçek tarayıcı matrisini, kurulum, kısayol, oturum açma ve kaldırma denemelerini yeniden yapın. Bu denemede kurucu çalıştırılmadı. [Önceki imzasız deneme](WINDOWS-0.11.md) ayrı bir kayıttır.
