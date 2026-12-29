# 0.12.8 • Chrome üzerinden YouTube indirme deneyi

[The President's Message to the Iranian People](https://www.youtube.com/watch?v=HY_utC-hrjI) — herkese açık konuşma, video kimliği `HY_utC-hrjI`. Windows'ta kullanıcının Chrome 159.0.8154.113 profili ve Smart App Control açıkken denendi. `VerifiedAndReputablePolicyState` test öncesinde ve sonrasında 1 idi. [Önceki sürümün sonuçları](TEST-0.12.7.md)

## 403 karşılaştırması

| Aynı video için deneme | Gözlem |
| --- | --- |
| 0.12.7, tarayıcıdaki 720p SABR aktarımı | Chrome oturumu açıkken de HTTP 403 |
| yt-dlp 2026.06.09, doğrudan medya dosyaları 136+140 | Kısa biçim kontrolü geçti. Tam aktarımda HTTP 403 |
| yt-dlp 2026.12.12, doğrudan medya dosyaları 136+140 | Tam aktarımda HTTP 403 |
| 0.12.8, yt-dlp 2026.12.12, HLS görüntü 232 ve AAC ses 140 | Tam aktarım ve birleştirme başarılı. Chrome kaydı doğrulandı |

Tarayıcıdaki biçim listesi ile doğrudan dosyalarla sınırlı denemeler YouTube'un kullanılabilir HLS seçeneğini kapsamıyordu. Yalnızca `protocol=https` biçimlerini seçmek, HTTPS üzerinden sunulan `m3u8_native` oynatma listelerini de eliyordu. Yeni yardımcı iki aktarım türünü de değerlendirir. Testte ayrı ses ve görüntüyü FFmpeg birleştirdi. Başka bir arşiv, Chrome oturumu, tarayıcı çerezleri veya harici JavaScript kullanılmadı.

Sunucunun ilk isteği hangi iç kuralla reddettiği yanıt kodundan belirlenemedi. Bu karşılaştırma, aktarım biçimi değişince aynı çözünürlükte başarılı sonuç alınabildiğini gösteriyor. Tek başına tarayıcı seçeneği hâlâ 403 alabilir. Başka bir video veya tarihte aynı biçimlerin sunulacağı garanti edilemez.

## Kişisel Chrome profiliyle doğrulama

1. `python .\yerel\indir.py --once` ile yerel yardımcı başlatıldı. Eklenti sürümü 0.12.8 olarak kontrol edildi.
2. Boş bir sekmede eklenti paneline izleme bağlantısı yapıştırıldı ve **Bul** seçildi. Video oynatılmadı. Panelin en yüksek seçeneği 720p idi.
3. Hak onayından sonra **En yüksek kalite · 720p · yt-dlp** seçildi. Yerel sayfada kimlik ve çözünürlük kontrol edilip **En yüksek kalitede indir** düğmesine basıldı.
4. Chrome İndirilenler'de tamamlanan dosyanın SHA-256 değeri yardımcıdakiyle karşılaştırıldı. Kayıt FFprobe ve FFmpeg ile yeniden denetlendi.

| Ölçüm | Sonuç |
| --- | --- |
| Biçim | MP4, H.264 1280×720, 29,97 kare/sn, AAC stereo 44,1 kHz |
| Dosya süresi | 215,179 sn |
| Dosya boyutu | 22.782.686 bayt |
| Kaynağı bulma, indirme ve birleştirme | 5,31 sn |
| Doğrulama dahil, Chrome'a teslim öncesi | 6,86 sn |
| Tam okuma | 6.447 görüntü karesi, sesle birlikte hatasız |
| 59–64 ve 205–210. saniyelerde ses tepe seviyeleri | −13,5 dB ve −22,3 dB |
| SHA-256 | `ff2ee40db2388862528e2f9452b012a550b5227c859af441d3e42931f70fa48b` |

71 JavaScript ve 4 Python testi geçti. Ayrı Chrome profiliyle yerel örnek dosya aktarımı da denendi. Bu sonuçlar bağımsız eklenti ile yerel yardımcı içindir. Masaüstü uygulamasının Windows testleri bu deneye dahil edilmedi.

## Kaynaklar

[IDM'nin video paneli yönergesi](https://www.internetdownloadmanager.com/register/new_faq/video5.html) oynatma başlayınca videonun algılanmasını anlatır. Bu deneyde oynatma gerektirmeyen [yt-dlp biçim seçimi](https://github.com/yt-dlp/yt-dlp#format-selection) kullanıldı. [Deneydeki yt-dlp paketi](https://pypi.org/project/yt-dlp/2026.12.12/) · [YouTube için yt-dlp notları](https://github.com/yt-dlp/yt-dlp/wiki/Extractors#youtube)
