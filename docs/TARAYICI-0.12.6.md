# Tarayıcı modu 0.12.6 · Doğrudan video indirme deneyi

29 Aralık 2026 · Windows · Kişisel Chrome profili · Smart App Control açık

**Sonuç başarısız.** Eklenti dört görüntü ve ses seçeneği buldu. En yüksek seçenekte YouTube medya sunucusu iki denemede de HTTP 403 döndürdü. Hedef dosya sayısı sıfır. Bu deney için indirme süresi, çıktı özeti veya çevrimdışı oynatma sonucu yok.

[Proje durumu](PROJE-DURUMU.md) · [Kodun yerleşimi](PROJE-AGACI.md) · [Eklenti kurulumu](../extension/browser-mode/README.md)

## Neyi ölçüyoruz?

Kullanıcı panelde bir bağlantı verince eklenti, izleme sayfasında oynatmayı başlatmadan en yüksek uyumlu sesli seçeneği bulmalı. Kullanıcı indirmeyi seçtiğinde dosya YouTube'un kendi medya sunucusundan gelmeli. Bir arşivdeki kopyayı bulmak, oynatıcı çalışırken kayıt almak veya YouTube içinde çevrimdışı izlemek bu ölçütü karşılamıyor.

## Sürümler arasında ne değişti?

| Deneme | Gözlenen sonuç | Çıkarım |
| --- | --- | --- |
| 0.12.3 · oynatıcı | İki uzun videoda yaklaşık 59. saniyede veri akışı durdu. Yerel 12 dakikalık, 321.191.641 baytlık sentetik örnek temiz ZIP ile de geçti. | Diskte büyük dosya işlenebildi. Kesintinin sabit bir dosya boyutu sınırından kaynaklandığı gösterilemedi. |
| 0.12.4 · oynatıcı | Ayrı Chromium profilinde NASA söyleşisi 688,061 saniye, 52.069.947 bayt olarak kaydedildi. Yerel MP4 çevrimdışı kontrolde 55–63. saniyeleri geçti. Bazı otomatik oturumlarda veri yine 60. saniye civarında kesildi. | Bu yöntem oynatıcıya bağlıydı. Deneme, her oturumda sorunun giderildiğini göstermiyor. |
| 0.12.5 · arşiv eşleştirme | Chrome bir YouTube adresi aldı. YouTube isteği 403 verdi. Eşleşen 894.986.479 baytlık sesli dosya **NASA arşivinden** 66,5 saniyede geldi. | Ölçülen süre yalnızca arşiv aktarımına ait. Bu seçenek 0.12.6'dan çıkarıldı. |
| 0.12.6 · doğrudan aktarım | Oynatıcı kullanılmadan YouTube seçenekleri bulundu. Medya isteği reddedildi. | Kalite tespiti çalışıyor. Sesli dosyanın ağdan alınıp kaydedilmesi açık iş. |

0.12.4 ve 0.12.5'te aynı [Expedition 65 söyleşisi](https://www.youtube.com/watch?v=B1sl_1Jro8k) kullanıldı. Önceki denemelerin kayıtları yerel test arşivinden özetlendi. Eski sürümlerin oynatıcı ve arşiv kodları güncel eklentinin parçası değildir.

## 0.12.6 denemesinin kaydı

[The President's Message to the Iranian People](https://www.youtube.com/watch?v=HY_utC-hrjI) başlıklı konuşma seçildi. Açıklamasında harici indirme bağlantısı yoktu. Başka sitelerde kopyası bulunup bulunmadığı araştırmanın kapsamı dışında.

| Aşama | Gözlem |
| --- | --- |
| Başlangıç | Chrome araç çubuğundan idmLite 0.12.6 açıldı. Boş sekmedeyken bağlantı panele girildi. SAC değeri başlangıç ve bitişte 1 idi. |
| İzleme sayfası | Altı biçim tanımı alındı. Bağımsız dosya URL'si sayısı sıfır. Eklenti dört uyumlu SABR akış çifti çıkardı. |
| En yüksek seçenek | Görüntü 136, 1280 × 720, 30 kare/sn. Ses 140, iki kanal. Beklenen süre 215 sn, beklenen toplam 22.654.810 bayt. Bunlar sayfadaki bilgiler. |
| İzin | Chrome'da yalnızca isteğin gideceği tek medya sunucusu için izin adımı geçildi. Başka bir alan adı için izin verilmedi. |
| Ağ | İki eklenti denemesinde de `googlevideo.com` üzerindeki medya isteği HTTP 403 aldı. Ayrı HTTP kontrolünde de 403 ve sıfır baytlık yanıt geldi. |
| Adres kontrolü | İncelenen adresin süresi geçerliydi. İstek hazırlanırken adresin kodlaması korunmuştu. Son Chrome denemesi yerel saatle 22.06.41'de başladı. |
| Dosya | Eklenti hata gösterdi. İndirilenler klasöründe denemeye ait MP4 bulunmadı. Birleştirme ve dosya oynatma aşamasına ulaşılamadı. |

Eklenti oynatmayı başlatmadı. Arama sonucunun ayrıca incelenmesi sırasında YouTube kısa bir sessiz önizleme gösterdi. Eklenti bu önizlemeden veri almadı.

**Teşhis sınırı.** Chrome alan adı izni, eklentinin o sunucuya istek yapabilmesini sağlar. Sunucunun hangi isteği kabul edeceği ayrı bir karardır. Burada isteğe HTTP yanıtı geldi. 403'ün hangi sunucu kuralından kaynaklandığı bilinmiyor. Windows'ta bir DLL yüklenirken görülen SAC engeli ayrı bir olaydır.

## Kodda izlenecek sıra

1. [popup.js](../extension/browser-mode/chrome/popup.js) paneldeki URL'yi veya etkin sekmeyi okur. [sources.mjs](../extension/browser-mode/chrome/sources.mjs) herkese açık sayfanın JSON verisini ayrıştırır. Site kodunu çalıştırmaz. Kaliteyi çözünürlük, kare hızı ve bit hızına göre sıralar.
2. Tek, sesli bir dosya varsa Chrome indirme yöneticisi kullanılır. Ayrı medya akışları için [save.mjs](../extension/browser-mode/chrome/save.mjs) seçimi yeniden denetler ve gereken sunucu iznini kontrol eder. Süresi dolmuş veya en çok 10 saniyesi kalmış adres bir kez yenilenir. Aynı biçim, çözünürlük ve kare hızı korunur.
3. Ayrı dosyaları [disk.mjs](../extension/browser-mode/chrome/disk.mjs), YouTube'un sunucu tarafından yönlendirilen uyarlanabilir akışını (SABR) [stream.mjs](../extension/browser-mode/chrome/stream.mjs) işler. Deneme bu ikinci yolda durdu. Sunucu ret verdiğinde aktarım kesilir. Çerez, oturum aktarımı veya ikinci bir arşiv kullanılmaz.
4. Akışlar gelirse tarayıcının eklentiye ayrılmış geçici dosya alanına (OPFS) yazılır. [mux.mjs](../extension/browser-mode/chrome/mux.mjs) ses ve görüntüyü yeniden kodlamadan birleştirir. Süre, izler, çözünürlük ve kaydedilen boyut doğrulanır. Başarısız sonuç tamamlandı olarak gösterilmez.

## Sonraki denemenin kabul ölçütleri

- [ ] İndirme izni olan, açıklamasında dosya bağlantısı bulunmayan bir konuşma seç. Chrome sürümünü, eklenti sürümünü, kaynak commit'ini ve SAC durumunu kaydet.
- [ ] Boş sekmeden eklentiye URL gir. Oynatma olmadan en yüksek uyumlu kaliteyi, süreyi ve ses izini kaydet. Sayfadaki en yüksek çözünürlük ile indirilebilir en yüksek seçeneği ayrı yaz.
- [ ] Doğrudan dosya, ayrı ses ve görüntü, SABR sonuçlarını ayrı ayrı raporla. İstek reddedilirse dur. Raporda alan adı, yöntem, HTTP durumu ve alınan bayt sayısı yeterli. Süreli adresleri, çerezleri veya oturum bilgilerini ekleme.
- [ ] Başarı için Chrome indirme kaydını ve diskteki dosyayı eşleştir. Süreyi ilk medya isteğinden dosya kapanana kadar ölç. Dosyanın SHA-256 özetini al. Ses ve görüntüyü baştan sona çöz, süreleri karşılaştır, 59. saniyeyi ve son bölümü çevrimdışı denetle.
- [ ] Başarı, iptal ve hata sonrasında yarım dosya, mükerrer çıktı veya boşta kalan geçici dizin bulunmadığını kontrol et. İptal ya da 403 sonrası dosya yoksa bunu başarılı video indirmesi olarak sayma.

### Yerel kontroller

Depo kökünde Node.js 22 veya daha yeni bir sürümle çalıştırılır.

```powershell
node --test extension/browser-mode/test/*.test.mjs
node --test tests/browser/extension.test.cjs
node scripts/browser-fixture.mjs --check
```

İlk komut bağımsız moddaki 28 testi, ikincisi masaüstü eklentilerinin 28 testini çalıştırır. Son komut yerel HTTP sunucusunun davranışını sınar. Bu kontroller canlı YouTube aktarımını veya gerçek Windows bağlantısını doğrulamaz.
