# Windows doğrulama raporu · idmLite 0.9.0

**28 Aralık 2026 · Windows 11 Home x64, 10.0.26300.0 · .NET SDK 8.0.428 · Inno Setup 6.7.4.**

**Taşınabilir klasör paketi bu bilgisayarda çalıştı.** Kurucu Windows ilkesiyle durduruldu. Son kurulum, oturum açma ve kaldırma sınamaları yapılamadığı için bu çalışma bir yayın adayıdır. GitHub Release oluşturulmadı.

## Engelin kaynağı

Smart App Control açıktı. Windows CodeIntegrity/Operational kanalındaki 3077 olaylarının **SHA256 Flat Hash** alanları, ilgili dosyaların `Get-FileHash` sonuçlarıyla eşleşti. İlke `VerifiedAndReputableDesktop`, durum `0xc0e90002`. Bu eşleşme, yalnız dosya adından yapılan bir tahminden daha güçlüdür. [Microsoft ilke listesi](https://learn.microsoft.com/en-us/windows/security/application-security/application-control/app-control-for-business/operations/inbox-appcontrol-policies) ve [uygulama istisnası kısıtı](https://support.microsoft.com/en-us/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions).

Defender pasif moddaydı. Algılama geçmişinde ve o günkü Defender olaylarında projeyle eşleşen kayıt sayısı sıfırdı. Bildirilecek bir karantina dosyası veya tehdit adı yok. Bu, dosyaya güvenlik sertifikası verildiği anlamına gelmez. Klasik SmartScreen uyarısı gözlenmedi. **Ek bilgi → Yine de çalıştır** seçeneği bu engel için doğrulanmadı. Güvenlik ayarı, dışlama veya sertifika deposu değiştirilmedi.

Önceki tek dosya ve kurucunun olay kayıt numaraları sırasıyla 6118314 ve 6118319. Aşağıdaki karşılaştırma yeni derlemelere aittir.

## Aynı kaynakla paket karşılaştırması

İki varyant da x64, self-contained, Release, ReadyToRun açık, kırpma kapalı ve imzasız. İkisinde de geçici profilde aynı `--smoke-test` komutu çalıştırıldı. Her biçim için ilk karşılaştırmada bir deneme yapıldı.

| Ölçüm | Tek EXE | Klasör |
| --- | ---: | ---: |
| Uygulama dosyası sayısı | 1 | 470 |
| Toplam bayt | 187381733 | 176678023 |
| EXE boyutu, bayt | 187381733 | 179200 |
| Engellenen ilk çalıştırma | 1/1 | 0/1 |
| WPF denetimi | Süreç başlamadı | Çıkış kodu 0 |
| Eşleşen 3077 kaydı | 6118349 | Yok |

- Tek dosya SHA-256 `F1C636EB632F85BA00A3DB04F5E3839816308C41A90F67E2DC6FB90BD4BF4BF4`
- Klasördeki EXE SHA-256 `B65860C1A08B406AD6CDEB8C80D29759F3B78F45CEBBA4EEF2495D046BFD8F15`

Sonuç aynı bilgisayardaki bu iki derleme için geçerlidir. Başka cihazlarda veya yeni dosya özetleriyle aynı karar garanti edilemez. Dağıtım için klasör seçildi. `--screenshot` komutu da bu sürümle çalıştı. [Gerçek WPF görünümü](idmLite.png) örnek indirmeler kullanır.

## Windows testleri

Windows’ta `dotnet build IdmLite.sln -c Release` sıfır uyarı ve sıfır hatayla geçti. Windows Debug test koşusunda **110/110 geçti**, sıfır başarısız, sıfır atlanan test. Süre 43 saniye. Aynı test kaynaklarının Release DLL’si 3077 olaylarıyla engellendi ve VSTest 0 test keşfetti. Bu koşu başarısız sayıldı. Bu raporda WSL test sonucu kullanılmadı.

| Windows denetimi | Sonuç |
| --- | --- |
| `LongUnicodeTargetPathSupportsPartFilesAndFinalMove` | 1/1 geçti. Uzunluk 260 karakterden fazla, Unicode dizinler, parça yazımı ve son taşıma. |
| `RemoteNamesCannotSelectDevicesOrEscapeTheirDirectory` | 8/8 geçti. Windows aygıt adları, yol ayırıcıları, iki nokta ve yönlendirme karakteri. |
| `FileNameTests` | 20/20 geçti. Sunucudan gelen adlar ve güvenli ad seçimi. |
| `RedirectPreservesHeadersAndUsesSanitizedDispositionName` | 1/1 geçti. Yönlendirmede başlıklar ve dosya adı. |
| `ProcessExitAtFortyPercentResumesFromDisk` | 1/1 geçti. Ayrı Windows süreci kapatılıp diskten devam edildi. |
| Kayıt defteri ve kısayollar | Bu 110 testin parçası değil. Kuruluma bağlı kontroller aşağıda. |

Uzun yol ve ad temizleme testlerinde işletim sistemine bağlı bir atlama koşulu bulunmuyor. Bu kez Windows dosya sistemi üzerinde çalıştılar. Ham Debug TRX dosyası yerel `TestResults/windows-Debug-9e7a437a7e7147f48e6335411af5dbbe.trx` konumundadır. Paylaşılan CSV, makine adı ve kullanıcı yolları olmadan bu TRX’in sonuç satırlarından üretildi. Yön denetim karakteri görüntüleme güvenliği için `[BIDI]` olarak yazıldı.

## Son dosyalar ve elle kontrol

- **Taşınabilir ZIP** · `C8A68E5C1ED3B2509FF47E6CED4CFF871C073C4E3F09052E92115C686724E659`. Boş dizine çıkarıldı. Yayın klasörüyle 470 dosyanın tamamı SHA-256 ile karşılaştırıldı. Çıkan EXE’nin WPF sınaması 0 döndürdü. Normal açılışta Yardım → Hakkında penceresinde **Sürüm 0.9.0 · MIT Lisansı** görüldü. Uygulama kapatıldı, taşınabilir `state.db` dosyasının EXE yanında oluştuğu doğrulandı.
- **Kurucu** · `CE378512C0C7D8BA17C5853817547445B0B7A495257834B52FC4A3CF88193DF9`. Aynı dosya için 6118354 ve 6119115 numaralı engeller gözlendi. Süreç kuruluma başlamadı. HKCU kaldırma anahtarı, program klasörü ve Başlat, masaüstü, oturum açma kısayolları oluşmadı. Mevcut profilin ayar ve geçmiş özetleri değişmedi.
- **Doğrulanamayanlar** · Son kurucu ile yükleme ve kaldırma, HKCU anahtarının oluşması ve silinmesi, kısayolların hedefleri ve oturum açılışında gerçek başlatma. Önceki bir sürümle yapılan deneme son pakete kanıt sayılmadı. Kullanıcı oturumu kapatılmadı.

[Kontrol adımları](../README.md#kurulum-ve-kaldırma-kontrolü) ile temiz Windows hesabında elle doğrulama gerekir. [CI](../.github/workflows/build.yml) kurulumun varsayılan ve isteğe bağlı ayarlarını, kayıt defterini, dosya özetlerini ve kaldırmayı yalıtılmış Windows çalıştırıcısında sınar. Oturum açma denemesi ayrıca elle yapılır. CI yapılandırması yerel olarak denetlendi, uzak GitHub işi ve SignPath imzalama başlatılmadı.
