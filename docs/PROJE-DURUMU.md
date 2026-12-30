# idmLite 0.13.0 · Test sürümü

[Kurulum](../README.md) · [Proje ağacı](PROJE-AGACI.md) · [Değişiklikler](../CHANGELOG.md) · [Windows doğrulaması](https://github.com/GodButDemi/idm-lite/actions/runs/52740754836)

Dağıtım, 92dd6231 kaynak kodundan üretilen imzasız Windows x64 ZIP’idir. ZIP 117.510.431 bayt, 387 dosya içerir. İç listede kendi dışındaki 386 dosyanın özeti vardır.

ZIP SHA-256

    19cc0df78635a293fa85f9ffdc57fb0fe297465ed8d8f95a1b966ac59a544a05

## Yerel Windows ve Chrome denemeleri

- Smart App Control açık kaldı. İlk paketlerde uygulama bileşenleri engellendi. ReadyToRun işlemi Microsoft.Data.Sqlite.dll üzerindeki üretici imzasını kaldırmıştı. Artık paketleme özgün Microsoft imzasını koruyor ve denetliyor. Bu değişiklik idmLite’ı imzalamaz.
- Son ZIP ayrı bir klasöre ayıklandı. WPF penceresi ve SAC uyarısı göründü. Manuel indirmede yerel sunucudan alınan 131.072 baytın SHA-256 özeti beklenen değerle eşleşti. Başka bir Windows bilgisayarında aynı kabul kararı garanti edilmez.
- Bu bilgisayarda Windows, imzasız IdmLite.NativeHost.exe dosyasının çalışmasını engelledi. KUR.cmd kaydı oluşturabilir, bu durum Windows’un yardımcıyı başlatacağını garanti etmez. Normal ZIP indirmesi Chrome’da tamamlandı. Tarayıcıdan masaüstüne otomatik teslim bu makinede doğrulanamadı. URL ekle kullanılabilir.
- Aynı Chrome profilinde eklenti güncellendi. Deneme ZIP’i 3.136.128 bayttı. SHA-256 değeri 5ba8df6e4a8ce8c833c78dc8b7f9da10e655d1e8f44d898eea35819fa36e2ac0 oldu.
- Yerel video yardımcısıyla oynatma başlatılmadan yapılan YouTube denemesinde 3840 × 2160 VP9 ve iki kanallı AAC çıktı alındı. Süre 125,225 saniye, boyut 230.785.178 bayt. Başından sonuna FFmpeg çözümlemesi sıfır hata koduyla bitti. Aktarım ve birleştirme 21,8 saniye, doğrulama dahil toplam 41,76 saniye sürdü. Bu ölçüm tek bağlantı ve cihaz içindir. Son Windows paketleme düzeltmesinde Chrome ve video yardımcısının kaynakları değişmedi.
- Windows ve Chrome konulu deneme mesajları form hizmeti üzerinden alıcıya ulaştı. Alıcı adresi yeni uygulama, eklenti ve web formuna yazılmıyor. Önceki herkese açık sürümlerde yer almış bilgiler geçmişten silinmedi.
- Bu bilgisayarda xUnit keşfi sırasında Windows test DLL’ini engelledi. Yerel testler ve GitHub Windows çalıştırıcısı ayrı değerlendirilmelidir. Windows Server üzerinde çalışan otomatik test, bağımsız bir Windows 10 veya 11 kullanıcısının ilk kurulumunu temsil etmez.

## Açık işler

1. Ayrı bir Windows 10 ve 11 bilgisayarında gerçekten ilk kez kuran kişilerle kullanım denemesi yapın. KUR.cmd ve tek seferlik Chrome geliştirici modu adımları hâlâ gerekir.
2. Windows’un izin verdiği bir ortamda Chrome’un otomatik dosya teslimini ve masaüstü video kuyruğunu birlikte sınayın. Uygulama açılmazsa güvenlik ayarlarını değiştirmeyin.
3. Bu turdaki gerçek site doğrulaması YouTube üzerindedir. X, Reels ve TikTok için yerel testler canlı sitelerin her zaman çalışacağını garanti etmez. Özellikle izin gerektiren içerikler, canlı yayınlar ve korumalı videolar kapsam dışıdır.
4. Video işini duraklatıp devam ettirmek aktarımı baştan başlatır. Kaynak boyutu bilinmediğinde yüzde ve kalan süre boş bırakılır. Yeni ZIP’e geçişte eski indirmeleri koruyun. Geçmiş otomatik taşınmaz.

Daha eski sürüm adını taşıyan doğrulama belgeleri tarihsel kayıtlardır.
