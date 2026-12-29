# Tarayıcı modu 0.12.7 test kaydı

29 Aralık 2026 · Windows · **YouTube'dan MP4 alınamadı.**

## Kişisel Chrome profili

- Windows'ta yüklü Chrome sürümü `159.0.8154.113`. Eklenti araç çubuğundan yenilendi ve panelin alt satırında `idmLite 0.12.7` görüldü.
- `VerifiedAndReputablePolicyState` değeri denemeden önce ve sonra `1` idi. Smart App Control açık kaldı. Masaüstü uygulaması ve yerel yardımcı program kullanılmadı.
- Test için [The President's Message to the Iranian People](https://www.youtube.com/watch?v=HY_utC-hrjI) bağlantısı boş sekmedeki eklentiye girildi. **YouTube oturumuyla bul** seçildi. Oynatıcı açılmadı.
- Panel oturumlu aramada beş seçenek gösterdi. Bunlar 720p MP4 akışı, 360p MP4 dosyası, 360p MP4 akışı, 360p WebM akışı ve 144p MP4 akışıydı. Önceki [0.12.6 denemesinde](../../docs/TARAYICI-0.12.6.md) aynı video için yalnız dört akış görünüyordu. Bu farkın tek nedeni belirlenmedi.

| Deneme | Gözlem | Çıktı |
| --- | --- | --- |
| En yüksek sesli seçenek | 1280 × 720, 215 sn, 136 + 140. Panelde 21,6 MiB beklenen boyut gösterildi. İlerleme sekmesinde `YouTube · SABR · Chrome oturumu` ve `googlevideo.com · HTTP 403` görüldü. | Dosya yok |
| Ayrı tanı denemesi | Doğrudan sunulan tek sesli MP4 olan 360p elle seçildi. Chrome 0,5 sn sonra `Sunucu erişimi reddetti` bildirdi. Bu yolda HTTP durum kodu gösterilmedi. | Dosya yok |

İndirilenler klasöründe bu başlıkla eşleşen idmLite dosyası sayısı sıfırdı. YouTube çıktısı için çözünürlük, ses, süre, SHA-256 veya oynatma doğrulaması yapılamadı. Tablodaki kalite ve süre, kaynağın ilan ettiği değerlerdir.

### Teşhis

Oturumlu arama, seçilen kaynağa yönelik tarayıcı isteklerinde uygun çerezlerin gönderilmesine izin veriyor. Kişisel çerez içerikleri veya süreli medya URL'leri kaydedilmedi. Gerçek istekte hangi çerezlerin mevcut olduğu ve sunucunun hangi kuralla erişimi reddettiği bilinmiyor. 720p isteği medya sunucusundan HTTP yanıtı aldı. Bu denemede Windows uygulama engeli gözlenmedi.

## Tekrarlanabilir yerel kontroller

- Depo kökünde `node --test tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs` komutuyla toplam 70 test geçti. Hata ve atlanan test sayısı sıfır. Buna 403'te iki akışın durması, tek kullanımlık izin, URL sınırları, adres yenileme ve önceki eklenti testleri dahildir.
- `node extension/browser-mode/test/loopback.cjs` ile boş profilde Chrome for Testing 148.0.7778.96 kullanıldı. Test kopyasında ağ hedefleri ve site izin kontrolü yerel sunucuya uyarlandı. Gerçek indirme ve dosya birleştirme kodu çalıştı.
- Çerezsiz istekler boş kaldı. Sunucu test çerezlerini verdikten sonra normal aramada çerez gitmedi. Oturumlu aramada `/watch` için tanımlı HttpOnly çerezi, ses ve görüntü isteklerinde yalnız `/media` için tanımlı test çerezi ulaştı.
- Son yerel denemede indirilen 218.787 baytlık yapay MP4 dosyasının iki izi doğrulandı. H.264 görüntü 640 × 360 ve 2,000 saniye, AAC stereo ses 2,021 saniye. FFmpeg tüm dosyayı hatasız çözdü. Geçici profil ve yerel örnek test sonunda silindi.

Bu kontroller yerel çerez davranışını ve dosya oluşturmayı doğrular. YouTube'dan indirme için kabul ölçütü, en yüksek sesli dosyanın gerçekten kaydedilip baştan sona doğrulanmasıdır. Bu ölçüt halen karşılanmadı.
