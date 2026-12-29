# 0.12.9 • Chrome araç çubuğundan tek tıkla indirme

Windows üzerinde kullanıcının mevcut Chrome profili ve [herkese açık test videosu](https://www.youtube.com/watch?v=HY_utC-hrjI) ile denendi. Önceki sürümle karşılaştırma için aynı video seçildi.

## Gerçek deneme

1. Windows'ta Smart App Control durum değeri `VerifiedAndReputablePolicyState` 1 idi. Test öncesi bu paketin `indir.py` veya `native.py` süreci yoktu. Chrome kullanıcı kaydındaki tek izinli kimlik, yüklü eklentinin kimliğiyle eşleşti.
2. Kurulu eklentide **0.12.9 sürümünü uygula** seçildi. Araç çubuğu eylemi **YouTube videosunu en yüksek kalitede sesli indir** olarak değişti.
3. YouTube sayfayı açarken otomatik oynatmayı başlattı. Oynatıcı yaklaşık 6. saniyede duraklatıldı ve başlangıca alındı. Eklentiye basılmadan hemen önce oynatıcı 0:00 konumunda duruyordu.
4. Chrome araç çubuğundaki idmLite simgesine bir kez tıklandı. Yardımcı elle açılmadı. Adres yapıştırılmadı, ikinci bir indirme onayı verilmedi. Sonuç sekmesi `HY_utC-hrjI` kimliğini, doğru video başlığını, 720p çözünürlüğünü ve ses ile görüntünün indirildiğini gösterdi. Ardından sekme başlığı **idmLite · Tamamlandı** oldu.
5. İndirilenler'de önceki dosya korundu. Chrome yeni MP4'ü `(1)` ekiyle kaydetti. FFprobe ve FFmpeg denetimleri yeni dosya üzerinde yürütüldü. Testten sonra çalışan yardımcı sayısı 0, SAC durum değeri 1 idi.

| Ölçüm | Yeni dosya |
| --- | --- |
| En yüksek bildirilen çözünürlük | 1280 × 720, H.264 |
| Ses | AAC, 44,1 kHz, 2 kanal |
| Dosya süresi | 215,179 saniye |
| Dosya boyutu | 22.782.686 bayt |
| Baştan sona çözme | 6.447 görüntü karesi, 9.267 ses karesi, hata yok |
| 59–64 ve 205–210. saniyelerde ses tepe düzeyleri | −13,5 dB ve −22,3 dB |
| SHA-256 | `ff2ee40db2388862528e2f9452b012a550b5227c859af441d3e42931f70fa48b` |

SHA-256 değeri önceki elle başlatma deneyinin çıktısıyla aynı. 0.12.8 ölçümünün süresi bu deneme için kullanılmadı. Tek tıklama, açılan videonun oynatılmasına bağlı olmadan çalıştı. Bu deneme tüm videoların erişilebilir olduğu veya YouTube'un kendi otomatik oynatmasının kapalı kalacağı anlamına gelmez.

## Otomatik testler

- 75 JavaScript testi geçti. Yeni testler araç çubuğunu, gizli pencereyi, sayfa mesajlarını, çift tıklamayı, eksik yardımcıyı ve düşük çözünürlüğün reddedilmesini kapsıyor.
- 13 Python testi geçti. Gerçek kayıt defterini değiştirmeden kayıt ve kaldırma, mesaj doğrulama, dosya teslimi ve kaynak denetimi sınandı.
- Ayrı, temiz Chromium profilinde yerel örnek dosyanın HttpOnly çerezleri ve sesli video birleştirme deneyi geçti. Bu deneme otomatik başlatmadan ayrı olarak önceki tarayıcı yolunu denetler.

Bu sonuçlar bağımsız video eklentisine aittir. WPF ve Windows xUnit çalıştırılmadı. Yeni otomatik kayıt bu sürümde Windows ve Chrome içindir.
