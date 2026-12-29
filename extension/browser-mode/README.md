# idmLite • Tarayıcı modu 0.12.6

Chrome ve Edge için bağımsız eklenti. Eklenti Windows uygulamasını veya native host'u başlatmaz. Kurulum için [BENI-OKU.txt](BENI-OKU.txt) dosyasına bakın.

**Deneysel sürüm.** Son Chrome denemesinde YouTube kalite seçeneklerini gösterdi, ancak medya sunucusu HTTP 403 döndürdü. MP4 oluşmadı. [Deneme adımları ve doğrulama ölçütleri](../../docs/TARAYICI-0.12.6.md) · [Proje durumu](../../docs/PROJE-DURUMU.md)

## Kaynak ve sınırlar

- YouTube bağlantılarında yalnızca www.youtube.com üzerindeki herkese açık sayfa ile o sayfanın sunduğu googlevideo.com medya sunucuları kullanılır. Başka arşivlere veya video dönüştürme sitelerine istek gitmez.
- Kategori videonun indirilip indirilemeyeceğini belirlemez. İçeriği kaydetme hakkınız olduğunu kontrol edin. Canlı yayınlar, DRM, giriş isteyen, gizli ve liste dışı içerikler desteklenmez.
- Eklenti sesli tek dosyayı, ayrı görüntü ve ses bağlantılarını veya YouTube’un herkese açık SABR akışını arar. Kaliteler çözünürlük, kare hızı ve ardından bit hızına göre sıralanır. Listede bir kalitenin görünmesi, sunucunun aktarıma izin verdiğini garanti etmez.
- Tek dosya indirmesini [Chrome](https://developer.chrome.com/docs/extensions/reference/api/downloads) yönetir. Ayrı akışlar için yalnızca ilgili medya sunucusuna erişim istenir. Kullanıcının çerezleri alınmaz. Kaynağın sunduğu adresin süresi geçerse sayfadan yeni adres istenir. Yetki reddedilirse video kaydı başlatılmaz. Eksik akış dosya olarak teslim edilmez.
- [GoogleVideo](https://www.ytjs.dev/googlevideo/) kütüphanesi herkese açık akışın ses ve görüntü parçalarını ayırır. İki akış geçici OPFS dizinine yazılır. Mediabunny, zaman damgalarını ve sonucu denetleyerek parçaları yeniden kodlamadan birleştirir. İlerleme sekmesini açık tutun. Windows uygulamasındaki bağlantı sayısı bu mod için geçerli değildir.
- Diğer web sayfalarında görünür video öğesinde aynı kaynaktan gelen doğrudan HTTPS MP4, MOV ve WebM dosyaları aranır.
- YouTube Premium'un [çevrimdışı indirmesi](https://support.google.com/youtube/answer/11977233?co=GENIE.Platform%3DDesktop&hl=tr) YouTube içinden izlenir. Eklentinin dosya olarak indirme sayacına dahil edilmez.

## Hata teşhisi

İzleme sayfasının reddedilmesi, doğrudan dosya adresi bulunmaması, Chrome alan adı izni ve medya sunucusunun reddi farklı durumlardır. Özellikle geçerli bir sayfa yanıtından sonra bile video sunucusu HTTP 403 döndürebilir. İzin verilmeyen akışlar için kimlik doğrulama verisi üretilmez ve sunucu yetkileri aşılmaz. Hata raporuna süreli medya adreslerini veya oturum bilgilerini eklemeyin.

## Yerel geliştirme

Bu dizinde Node.js 22 veya üstünde `node --test test/*.test.mjs` çalıştırın. Testler sahte yanıtlar kullanır. Chrome'da ayrı bir kontrol için boş sekmeden eklentiye yetkili olduğunuz bir YouTube adresi girin. İndirme sonucu için Chrome kaydını, hedef dosyanın oluştuğunu ve ses ile görüntünün tam uzunlukta olduğunu ayrıca doğrulayın.

`chrome/` kullanıma hazırdır. Paketlenmiş SABR modülünü yeniden oluşturmak için npm ile googlevideo 5.2.0, @bufbuild/protobuf 2.17.0 ve esbuild 0.28.2 sürümlerini bir geliştirme dizinine kurun. `sabr-entry.mjs` yanında kurulu bağımlılıklar ile `npx --no-install esbuild sabr-entry.mjs --bundle --platform=browser --format=esm --minify --legal-comments=inline --outfile=chrome/googlevideo.mjs` komutunu çalıştırın. [Lisanslar ve sürümler](chrome/NOTICE.txt).
