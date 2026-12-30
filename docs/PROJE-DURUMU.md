# idmLite 0.14.0 · Windows paketleri ve doğrulama

**Arkadaşlarınızla [ilk kullanım rehberini](https://godbutdemi.github.io/idm-lite/) paylaşın.** Her iki ZIP de imzasızdır. İki paketi ayrı klasörlerde tutun. Windows engellerse güvenliği kapatmayın.

| Özellik | [Önerilen uyumluluk ZIP’i](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.14.0) | [Deneysel tam ZIP](https://godbutdemi.github.io/idm-lite/idmLite-tam.zip?v=0.14.0) |
| --- | --- | --- |
| Masaüstü | 0.13.1 · 2097cd78 | 0.14.0 · c37b2ba |
| Chrome ve yardımcı | 0.14.0 | 0.14.0 |
| 00-BASLA menüsü, yedekli geçiş, yeni varsayılan indirme klasörü | Var | Var |
| Dikey video boyutu, Chrome’da duraklatma onayı, eklenti geri bildiriminde sürüm | Var | Var |
| Video işini yeniden bulma | Son 50 kayıt ve elle yeniden indirme onayı | İş kimliğiyle sorgulama |
| Masaüstünde dosya adı ve klasör seçimi, oturum yenileme | Yok | Var |
| Doğrulayıcı bulunmayan dosyada kopunca başa dönme, videolarla paylaşılan hız sınırı | Yok | Var |
| Sürüm denetimi | Eski uygulama yalnız masaüstü sürümünü karşılaştırır | Bileşenler ayrı izlenir |
| Test bilgisayarında Smart App Control açıkken | Temiz ZIP’ten yerel indirme geçti | idmLite.exe engellendi |

### Windows doğrulaması

**Uyumluluk paketi.** Smart App Control kayıt değeri 1 iken ZIP boş bir klasöre ayıklandı. Uygulamanın geçici profil testi URL formu üzerinden 131.072 bayt indirdi. Dosya içeriği kaynakla birebir eşleşti. SHA-256 değeri `feb1e4409d009e0ec502eaabe321f86b5197a881e9b765252ec8a75d6957596d`. Bu test tek bir Windows bilgisayarındaki yerel dosya indirmesini kapsar.

Önceki motor, bağlantı kesildiği sırada dosya aynı boyutta değişirse ve sunucu ETag veya Last-Modified sağlamıyorsa değişimi fark etmeyebilir. Önemli dosyalarda yayıncının verdiği SHA-256 değerini karşılaştırın. Hakkında ekranında 0.13.1 görünmesi beklenir.

**Tam paket.** [GitHub Actions Windows çalıştırması](https://github.com/GodButDemi/idm-lite/actions/runs/52781210671) sırasında [c37b2ba](https://github.com/GodButDemi/idm-lite/commit/c37b2ba684f63b510e4eb184e2a95e664d29832e) için 291/291 xUnit, 110/110 JavaScript ve 84/84 Python testi geçti. Test bilgisayarında Smart App Control bu tam paketteki idmLite.exe dosyasının çalışmasına izin vermedi. CI sonuçları o bilgisayardaki engeli ortadan kaldırmaz.

### İndirme dosyalarının SHA-256 değerleri

- `idmLite.zip` — `c147429c572409c64f0b99871d1fbb4d9d3bc685cdc69c6004cf36f1babfbfcb`
- `idmLite-tam.zip` — `12953dbdd0bd33f552727b34f291aeaecd6e1a7ff4412d872d80eeec41924feb`

## 0.13.4 · Instagram Reels çözünürlük seçimi

ZIP'te Chrome eklentisi ve video yardımcısı 0.13.4, Windows uygulaması 0.13.1 sürümündedir. Smart App Control açık test bilgisayarında yeni masaüstü derlemesi engellendi. Bu nedenle çalışan 0.13.1 Windows dosyaları değiştirilmeden kullanıldı. Kurulum hem masaüstü hem eklenti sürümünü doğrular.

Yardımcı, doğrudan sunulan MP4 dosyalarında yanlış çözünürlük etiketlerini kontrol eder ve ilk dört seçeneğin ötesine bakar. Ölçülen boyutları DASH akışlarıyla karşılaştırır. Çözünürlüğü yapay olarak artırmaz.

[Instagram’ın rehberi](https://creators.instagram.com/blog/best-camera-settings-instagram-reels) Edits’te 4K dışa aktarma ile oynatma kalitesini ayrı ele alır. Herkese açık bir gönderide 2160 × 3840 seçeneği bulunacağı garanti edilmez.

### 0.13.4 Windows denemesi

Smart App Control açıkken temiz ZIP’ten kurulan yardımcıyı Chrome’da iki Reels ile denedik. Otomatik oynatmayı önlemek için sayfanın yüklenmesini durdurduk. Her iki sekmede de oynatıcı sayısı sıfırken idmLite simgesine bir kez tıkladık. Masaüstü kuyruğu iki işlemi de Geçmiş’e kaydetti.

| Gönderi | Doğrudan MP4’ün en yüksek boyutu | En yüksek DASH | İnen dosya | İndirme süresi |
| --- | --- | --- | --- | --- |
| DFBIzLAynIQ | 720 × 1280 | 1080 × 1920 | 1080 × 1920 · VP9 · AAC stereo | 8,41 sn |
| DPRA3qyEgWw | 1080 × 1920 | 720 × 1280 | 1080 × 1920 · H.264 · AAC stereo | 7,49 sn |

FFmpeg iki dosyanın görüntü ve sesini baştan sona hatasız çözdü. Ses düzeyleri sırasıyla −17,2 ve −17,9 dB çıktı. İki SHA-256 değeri de Geçmiş’teki kayıtla eşleşti. İlk gönderide MKV süre etiketlerini okuma düzeltmesi, sağlam bir dosyanın reddedilmesini önledi.

**4K sınaması.** Herkese açık 12 gönderide Instagram’ın bildirdiği DASH boyutlarını ve doğrudan MP4 başlıklarındaki boyutları yardımcının seçimiyle karşılaştırdık. 12 seçim de gözlenen en yüksek çözünürlükle eşleşti. Altı gönderide 1080 × 1920, dördünde 720 × 1280, ikisinde 360 × 640 gördük. Bu sonuç yalnızca test edilen oturumsuz web yanıtlarını kapsıyor. Instagram’dan 2160 × 3840 indirmeyi doğrulayamadık.

Yerel testte sesli 2160 × 3840 dosyayı beşinci seçenek olarak ve hatalı etiketle ayrı ayrı sunduk. 0.13.3 iki durumda da 1080 × 1920 seçti. 0.13.4 iki durumda da 2160 × 3840 dosyayı seçip doğruladı. Yardımcı gönderi başına en fazla 12 farklı doğrudan MP4 başlığını inceler.

## 0.13.3 · TikTok ses seçimi

Önceki yardımcı, TikTok birden fazla ses izi sunduğunda dosyayı reddediyordu. Yeni yardımcı görüntüyle uyumlu bir ses izini ve görüntüyü yeniden kodlamadan tek dosyaya aktarır. Çıktıyı baştan sona kontrol eder. Kaynağın çözünürlüğünü yapay olarak artırmaz.

### 0.13.3 Windows denemesi

Temiz ZIP’ten kurulan yardımcıyla Chrome’daki idmLite simgesine her gönderi için bir kez tıklandı. Kaynak sekmelerinde oynatıcı yüklenmemişti. Smart App Control açıktı. İki indirme de masaüstü kuyruğundan Geçmiş’e geçti. Dosyaların SHA-256 değerleri geçmişle eşleşti ve FFmpeg her iki dosyayı da baştan sona hatasız çözdü.

| Gönderi | Kaydedilen görüntü | Ses | Kare | Toplam süre |
| --- | --- | --- | ---: | ---: |
| [TikTok kamera testi](https://www.tiktok.com/@riuyuan/video/7689526049910066433) | 2160 × 3840 HEVC | AAC stereo | 483 | 13,53 sn |
| [Instagram Reels](https://www.instagram.com/reel/DPRA3qyEgWw/) | 1080 × 1920 H.264 | AAC stereo | 3.363 | 7,10 sn |

TikTok dosyasındaki ikinci ses izi bozuktu. Kaydedilen görüntü ve ilk ses izinin ayrı ayrı SHA-256 değerleri kaynakla aynıydı. Reels gönderisinin erişilebilen en yüksek seçeneği 1080 × 1920 idi. Instagram'da 2160 × 3840 aktarımı henüz doğrulanmadı.

## 0.13.2 · Instagram Reels

Chrome'daki denemede aynı herkese açık Reels videosu önce 720 × 1280, düzeltmeden sonra 1080 × 1920 indi. Tek tıklamayla başlatılan yeni işlem 11,2 saniye sürdü. FFmpeg, 3.363 kareyi ve 44,1 kHz stereo AAC sesi hatasız çözdü. İndirme geçmişi ile dosyanın SHA-256 değeri eşleşti. Testte SAC açıktı. Bu sonuç tüm videolarda 1080p bulunacağı anlamına gelmez.

Temiz ZIP'te 388 dosyanın özeti ve masaüstü indirme testi doğrulandı. Yerel JavaScript ve Python testleri geçti. Yerel Windows xUnit keşfi uygulama denetimi tarafından engellendi. [GitHub Actions sonuçları](https://github.com/GodButDemi/idm-lite/actions/workflows/build.yml)

## 0.13.1 · Chrome dosya aktarımı

[İndirme ve kurulum](../README.md) · [Kaynak kodu](https://github.com/GodButDemi/idm-lite/commit/2097cd78eca72dfe5b153bbacf01714d8946e6a7) · [Windows test kaydı](https://github.com/GodButDemi/idm-lite/actions/runs/52744766542/job/163246612296)

## Smart App Control açıkken Chrome denemesi

0.13.0’da Chrome normal dosyalar için ayrı bir `IdmLite.NativeHost.exe` başlatıyordu. Windows bu dosyayı engelledi. 0.13.1 kurulumu Chrome için video yardımcısının paketli Python ortamını ve ayrı bir dosya işleyicisini kullanıyor. Dosya aktarımı için ek sunucu açılmıyor. Windows güvenlik ayarları değiştirilmedi, sertifika yüklenmedi.

Temiz klasöre ayıklanan ZIP 117.523.500 bayt, içindekiler listesiyle birlikte 389 dosya. SHA-256 özeti aşağıdadır.

    5607106fa1a6d23dcf74a153ddc9ce55c7193400cecbfb32364d6effbee026c8

Chrome 159’da mevcut profil güncellendi ve yüklenen 36 eklenti dosyasının paketle eşleştiği doğrulandı. Yerel HTTP sunucusunda iki farklı bağlantı aynı 10.485.878 baytlık geçerli ZIP’i sundu. İkisinde de kullanıcı yalnız onay düğmesine bastı.

| Başlangıç | Chrome’dan sonra görülen işlem | Sonuç |
| --- | --- | --- |
| idmLite kapalı | Uygulama açıldı ve adres ile dosya adı doldu | `idmLite-0131-ilk.zip` tamamlandı |
| idmLite açık | Aynı pencere ikinci isteği aldı | `idmLite-0131-acik.zip` tamamlandı |

Her bağlantıda Chrome’un ilk GET isteğinden sonra idmLite bir HEAD ve sekiz Range isteği gönderdi. İstekler dosyanın ilk baytından son baytına kadar boşluksuzdu ve SQLite’taki sekiz parçayla eşleşti. Her iki dosya `Downloads/Diğer` altında, arşiv bütünlüğü doğrulandı. Chrome’un İndirilenler klasöründe bu adlarla başka kopya yoktu. Uygulamada yarım parça kalmadı. Sunucu, dosya ve SQLite için ortak deneme verisi özeti aşağıdadır.

    ae69b30bf7316a09214b00192f3c8eda9bf6130ca70b16a7a1a8fd7a5a3b0963

GitHub Windows ortamında 269 xUnit, 106 JavaScript ve 52 Python testi geçti. Temiz kurulumda ve taşınmış klasörde dosya aktarımının onay aldığı, geçersiz adresin reddedildiği ve kaldırmanın çalıştığı ayrıca sınandı. Yerel Release derlemesinde sıfır hata ve sıfır uyarı vardı. Bu bilgisayarda xUnit test klasöründeki `IdmLite.Browser.dll` dosyasını Windows engelledi (`0x800711C7`). 165 test geçti, 104 test başarısız oldu, atlanan yok. Paketlenmiş masaüstü kopyasında iki gerçek Chrome aktarımı da başarılı oldu.

Deneme tek bir kişisel bilgisayar ve herkese açık oturum gerektirmeyen dosya akışı içindir. Farklı bilgisayarlarda Windows uygulamayı veya bir bağımlılığını engelleyebilir. Eklenti indirmeyi uygulamaya iletemezse Chrome devam eder. Form açıldıktan sonra **İptal** seçilirse Chrome yeniden başlamaz. Canlı video siteleri bu sürümde yeniden sınanmadı.

## 0.13.0 · Önceki sürümün test kaydı

[Kurulum](../README.md) · [Proje ağacı](PROJE-AGACI.md) · [Değişiklikler](../CHANGELOG.md) · [Windows doğrulaması](https://github.com/GodButDemi/idm-lite/actions/runs/52740754836)

Dağıtım, 92dd6231 kaynak kodundan üretilen imzasız Windows x64 ZIP’idir. ZIP 117.510.431 bayt, 387 dosya içerir. İç listede kendi dışındaki 386 dosyanın özeti vardır.

ZIP SHA-256

    19cc0df78635a293fa85f9ffdc57fb0fe297465ed8d8f95a1b966ac59a544a05

### 0.13.0 yerel Windows ve Chrome denemeleri

- Smart App Control açık kaldı. İlk paketlerde uygulama bileşenleri engellendi. ReadyToRun işlemi Microsoft.Data.Sqlite.dll üzerindeki üretici imzasını kaldırmıştı. Artık paketleme özgün Microsoft imzasını koruyor ve denetliyor. Bu değişiklik idmLite’ı imzalamaz.
- Son ZIP ayrı bir klasöre ayıklandı. WPF penceresi ve SAC uyarısı göründü. Manuel indirmede yerel sunucudan alınan 131.072 baytın SHA-256 özeti beklenen değerle eşleşti. Başka bir Windows bilgisayarında aynı kabul kararı garanti edilmez.
- Bu bilgisayarda Windows, imzasız IdmLite.NativeHost.exe dosyasının çalışmasını engelledi. KUR.cmd kaydı oluşturabilir, bu durum Windows’un yardımcıyı başlatacağını garanti etmez. Normal ZIP indirmesi Chrome’da tamamlandı. Tarayıcıdan masaüstüne otomatik teslim bu makinede doğrulanamadı. URL ekle kullanılabilir.
- Aynı Chrome profilinde eklenti güncellendi. Deneme ZIP’i 3.136.128 bayttı. SHA-256 değeri 5ba8df6e4a8ce8c833c78dc8b7f9da10e655d1e8f44d898eea35819fa36e2ac0 oldu.
- Kullanıcının Chrome profilinde oynatma başlatılmadan yapılan YouTube denemesinde 3840 × 2160 VP9 görüntü ve iki kanallı AAC ses alındı. Aktarım ve birleştirme 21,8 saniye, doğrulama dahil toplam 41,76 saniye sürdü. Bu süre tek bir videoda ölçüldü. Chrome denemesinde kullanılan 36 eklenti ve 49 video yardımcısı dosyasının özetleri son ZIP ve kurulu kopyayla birebir eşleşti.
- Son ZIP’ten açılan masaüstü video kuyruğunda aynı indirme ayrıca denendi. İki çıktı da 125,225 saniye, 230.785.178 bayt ve 3840 × 2160 piksel. Her iki dosyanın görüntü ve ses akışları FFmpeg ile sonuna kadar hatasız çözüldü. Ortalama ses seviyesi ikisinde de −22,7 dB.
- [Windows derleme ve test kaydı](https://github.com/GodButDemi/idm-lite/actions/runs/52740754836/job/163233125214) 260 xUnit, 106 JavaScript ve 42 Python testinin geçtiğini gösteriyor. Paket kurulumu, taşıma, onarım ve kaldırma da çalıştırıldı.
- Windows ve Chrome konulu deneme mesajları form hizmeti üzerinden alıcıya ulaştı. Alıcı adresi yeni uygulama, eklenti ve web formuna yazılmıyor. Önceki herkese açık sürümlerde yer almış bilgiler geçmişten silinmedi.
- Bu bilgisayarda Release derlemesi sıfır uyarı ve sıfır hatayla bitti. Son yerel xUnit çalıştırmasında 260 testten 252’si geçti. 8 test Windows’un test klasöründeki `IdmLite.Video.dll` dosyasını engellemesi nedeniyle başarısız oldu (`0x800711C7`). Atlanan test yok. Windows Server üzerindeki otomatik testler, farklı bir Windows 10 veya 11 bilgisayarındaki ilk kurulum deneyimini garanti etmez.

### 0.13.0 sırasında kaydedilen açık işler

1. Ayrı bir Windows 10 ve 11 bilgisayarında gerçekten ilk kez kuran kişilerle kullanım denemesi yapın. KUR.cmd ve tek seferlik Chrome geliştirici modu adımları hâlâ gerekir.
2. Chrome’un dosya aktarımı 0.13.1’de sınandı. Açık bir video kuyruğuyla eşzamanlı aktarım ayrıca denenebilir.
3. Bu turdaki gerçek site doğrulaması YouTube üzerindedir. X, Reels ve TikTok için yerel testler canlı sitelerin her zaman çalışacağını garanti etmez. Özellikle izin gerektiren içerikler, canlı yayınlar ve korumalı videolar kapsam dışıdır.
4. Video işini duraklatıp devam ettirmek aktarımı baştan başlatır. Kaynak boyutu bilinmediğinde yüzde ve kalan süre boş bırakılır. Yeni ZIP’e geçişte eski indirmeleri koruyun. Geçmiş otomatik taşınmaz.

Daha eski sürüm adını taşıyan doğrulama belgeleri tarihsel kayıtlardır.
