# Chrome 0.12.13 ile dört sitede sesli indirme

30 Aralık 2026 · Windows · Masaüstü 0.11.0 · [Birleşik ZIP](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.13)

Smart App Control kurulum öncesinde ve test sonunda açıktı. Windows’taki `VerifiedAndReputablePolicyState` değeri her iki okumada da `1` idi. Güvenlik ayarları değiştirilmedi. İmzasız paketin her bilgisayarda çalışacağı garanti edilmez.

## Gerçek Chrome profili

ZIP boş bir dizine ayıklandı. `SHA256SUMS.txt` ve listedeki 583 dosya dahil 584 dosya vardı. Her dosya özeti doğrulandı. İç listenin SHA-256 değeri `6de2b523413dd225189927d07dc61daff861bca5a5b3412e174edec4431719a1`. GitHub Pages paketleme işlemi bu değeri de denetler.

Önceden kurulu Chrome eklentisi bu kopyadan aynı kimlikle güncellendi. Kurulum modülü `--existing-chrome` ile doğrulandı. Chrome’da yeni sürüm uygulandı. Her denemede aşağıdaki tekil gönderi açıldı, araç çubuğundaki aynı idmLite simgesine bir kez tıklandı ve sonuç sekmesindeki kaydetme durumu kontrol edildi. Süreler yardımcı tarafından ölçülür. İkinci süre indirme, birleştirme ve doğrulamayı kapsar.

| Kaynak | Kaydedilen dosya | Video süresi | Aktarım ve birleştirme | Doğrulama dahil | Bayt |
| --- | --- | ---: | ---: | ---: | ---: |
| [YouTube konuşması](https://www.youtube.com/watch?v=HY_utC-hrjI) | MKV · 1280 × 720 · stereo | 215,133 sn | 14,46 sn | 15,93 sn | 22 685 984 |
| [X · NASA Perseverance](https://x.com/NASAPersevere/status/1390685833007484928) | MKV · 1280 × 720 · mono | 164,885 sn | 8,97 sn | 9,83 sn | 7 502 464 |
| [Instagram Reels · Mosseri](https://www.instagram.com/reel/DPRA3qyEgWw/) | MP4 · 720 × 1280 · stereo | 112,105 sn | 4,56 sn | 5,80 sn | 25 411 311 |
| [TikTok · Hank Green](https://www.tiktok.com/@hankgreen1/video/7047596209028074758) | MP4 · 576 × 1024 · stereo | 21,268 sn | 2,20 sn | 2,46 sn | 5 076 682 |

YouTube oynatıcısı tıklama sırasında 0:00’da duraklatılmıştı. Kaynak sekmesi kapatıldıktan sonra sonuç ekranında aynı kalitede ikinci kaynak denemesi ve ardından başarı görüldü. TikTok sayfasında oynatıcı yüklenmedi. Instagram kendi kendine oynatmaya başladı. Eklentinin indirmeye başlaması için oynatma komutu gerekmedi. Kaynak sayfa otomatik oynatmayı kendisi başlatabilir.

FFprobe dört dosyada da H.264 görüntü ve AAC ses gösterdi. FFmpeg ile her dosyanın iki izi baştan sona `-xerror` kullanılarak hatasız çözüldü. Sırasıyla −9,6, −8,9, −0,7 ve −0,4 dBFS tepe seviyeleri ölçüldü. Bu dosyaların SHA-256 değerleri aşağıdadır. Yeni indirmelerde kapsayıcı üst verileri değişebilir.

```text
e7a64869bb9f80fc4c4b13778fb3772db5fc240a94b1b4ca5dddd1b7ca99377f  YouTube
2b76602ae930d39ef53cddeb6cd30f80a11f2d15ea5915e232894c567121d2ed  X
86bc2c6edb274ced358bec69bacb617dccc5330e5c24f60ae7f1b9e42d8256e1  Reels
6b985797e4652524f49d506f284f3168a2bba91e440ecf12ecb4e6abc1055558  TikTok
```

## İki YouTube hatası

- Bitmiş yayın ve prömiyer kayıtlarında `isLiveContent` ve `liveBroadcastDetails` kalabiliyor. Artık bunlar tek başına ret sebebi olmuyor. Süre ve yayın zamanları inceleniyor. Yardımcı `was_live` durumundaki hazır kaydı kabul ediyor. Devam eden, bekleyen ve henüz işlenmekte olan yayınlar desteklenmiyor. Bu ayrım yerel test verisiyle sınandı. İlk hata bildiriminin bağlantısı mevcut değildi.
- Aynı YouTube konuşmasının ayrı aktarım denemesinde `136+140` doğrudan HTTPS isteği gerçek HTTP 403 döndürdü. Kısa biçim kontrolünün geçmesi tüm aktarımın başarılı olacağını garanti etmiyor. Yardımcı aynı 720p çözünürlükte `232+234` HLS akışlarını kullanarak dosyayı aldı. Chrome’da da ilk ret sonrası otomatik ikinci aktarım tamamlandı. İkinci kaynak da reddedilirse işlem durur. Çözünürlük düşürülmez.
- Kalite seçimi sunucunun o anda herkese açık olarak sunduğu kullanılabilir sesli biçimlerle sınırlıdır. Özel içerik, oturum gerektiren video ve DRM desteklenmez. Birden fazla videolu X gönderisinde yalnız ilk video hedeflenir.

## Tekrarlanabilir kontroller

Depo kökünde 91 JavaScript ve 30 Python testi geçti.

```powershell
node --test --test-reporter=spec tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs
python -B -X utf8 -m unittest discover -s extension/browser-mode/test -p "test_*.py"
```

Ek olarak `node extension/browser-mode/test/loopback.cjs` geçici bir Chromium profili, yerel sunucu ve sentetik görüntü ile geçti. Test makinesinde Playwright, Chromium ve FFmpeg hazırdı. Bu kontrol sosyal sitelerin gerçek Chrome testinden bağımsızdır.
