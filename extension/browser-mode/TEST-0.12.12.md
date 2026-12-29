# Tek Chrome eklentisinin Windows testi

30 Aralık 2026 · Birleşik Chrome eklentisi 0.12.12 · Masaüstü 0.11.0

Test makinesinde Smart App Control açık kaldı. Windows’taki `VerifiedAndReputablePolicyState` değeri kurulumdan önce ve iki indirmeden sonra `1` idi. Test boyunca güvenlik ayarları değiştirilmedi. Paket imzasızdır. Başka Windows kurulumlarında aynı sonucun alınacağı garanti edilmez.

## ZIP ve kurulum

- [Windows ZIP’i](https://godbutdemi.github.io/idm-lite/idmLite.zip?v=0.12.12) için hazırlanan arşiv boş bir klasöre ayıklandı. İçindeki 582 dosyanın biri `SHA256SUMS.txt` listesidir. Listedeki 581 dosyanın özeti eşleşti. Listenin SHA-256 değeri `f82fcc01b5348fffb7f92c371995e4a3f5773edffd27f3fbb167ee88df580801`. GitHub Pages iş akışı aynı değeri doğrular.
- Tek Chrome manifesti `extension/chrome/manifest.json`. Normal dosya ve video yardımcılarının her biri yalnızca aynı eklenti kimliğine izin verdi.
- Gerçek kullanıcı profilinde, paketten doğrulanan dosyalar daha önce yüklü olan eklentinin dizinine aktarıldı. Kurulum modülü `--existing-chrome` seçeneğiyle bu dizini denetledi. Eklenti yenilendi. Kurucu aynı özete sahip, önceden kayıtlı 0.11.0 masaüstü uygulamasını kullandı.
- Ek olarak boş bir dizinde ZIP’teki Python ile ilk kurulum işlevi çalıştırıldı. PATH yalnız Windows dizinlerini içeriyordu. FFmpeg ve FFprobe 8.1.1 indirildi ve kontrol edildi. yt-dlp 2026.12.12 paketten çalıştı. Bu ayrı denemede kayıt defteri bellekte taklit edildi ve yeni uygulama yolu kontrol edildi.

### Herkese açık bağlantının doğrulanması

GitHub oturumu olmadan indirilen ZIP, HTTP 200 döndürdü. Dosya 119.433.234 bayt (113,9 MiB). SHA-256 değeri `0c14bb16c9a1a2b0889d4abfeacb46df29c940034ac52c1ab49e6b6d06d4e9c1` ve [yayımlanan liste](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt?v=0.12.12) ile eşleşiyor. GitHub ve Windows farklı oranlarda sıkıştırdı. İki arşivin dosya adları, iç doğrulama listeleri ve listedeki her dosyanın özeti aynıydı. Eski video bağlantısı da aynı pakete yönlendirildi.

## Normal dosya

1. Kullanıcının Chrome profilinde yerel HTTP sayfasındaki `idmLite-Birlesik-01212.zip` indirme bağlantısına tıklandı. Masaüstü başlangıçta kapalıydı.
2. idmLite açıldı. İndirme ekle penceresi adresi, dosya adını, kaynak sayfayı, `application/zip` türünü ve boyutu gösterdi. **URL ekle** ile onaylandı.
3. Sunucu, tarayıcının ilk isteğinden sonra masaüstü motorunun boyut sorgusunu ve iki ayrı parçayı kaydetti.

```text
00:51:14 GET 200 0..2687089
00:51:32 HEAD 200 0..2687089
00:51:32 GET 206 0..1343544
00:51:32 GET 206 1343545..2687089
```

Masaüstünde **%100 · Tamamlandı** görüldü. `Downloads/Diğer` altındaki 2.687.090 baytlık ZIP’in SHA-256 özeti sunucuda oluşturulan dosyayla eşleşti. Chrome’un İndirilenler klasöründe bu adla ikinci kopya ve masaüstü uygulamasında yarım parça bulunmadı.

```text
f89171fb875c1831da17a0e8ade2000a3fd4752a0db115161bd34c5208b26d00  idmLite-Birlesik-01212.zip
```

## YouTube videosu

Aynı profilde [konuşma videosu](https://www.youtube.com/watch?v=HY_utC-hrjI) 0:00 konumunda duraklatılmışken aynı araç çubuğu simgesine bir kez tıklandı. Sonuç sekmesinde **Sesli video kaydedildi** görüldü. Chrome MP4’ü İndirilenler’e yazdı. Masaüstü kuyruğunda yalnızca önceki ZIP kaldı.

| Ölçüm | Sonuç |
| --- | --- |
| Bu video için bildirilen en yüksek çözünürlük | 1280 × 720 |
| Görüntü | H.264, 6.447 kare, 215,115 sn |
| Ses | AAC, stereo, 44,1 kHz, 215,179 sn |
| İndirme ve birleştirme | 7,02 sn |
| Yardımcının doğrulama dahil süresi | 8,88 sn |
| Dosya boyutu | 22.782.686 bayt |
| MP4 SHA-256 | `ff2ee40db2388862528e2f9452b012a550b5227c859af441d3e42931f70fa48b` |

FFmpeg ile iki akışın tamamı hatasız çözüldü. 59. ve 205. saniyelerden başlayan beşer saniyelik örneklerde ses ölçüldü. Bu süreler tek bir video ve bağlantıya aittir.

## İlk denemede görülen sorunlar

- Önceki 0.12.1 masaüstü süreci arka planda açıkken yeni uygulama “idmLite zaten çalışıyor” uyarısı verdi. Onay gelmeyince dosyayı Chrome tamamladı. Eski örnekte kayıtlı indirme olmadığı doğrulandı ve süreç kapatıldı. Yukarıdaki deneme farklı ad ve özete sahip yeni bir ZIP ile yapıldı.
- Ara sürümde Chrome dosya adı dinleyicisi videoyu uzantısız kaydetti. 0.12.12 etkin video isteği için önerilen MP4 adını koruyor. İndirilen dosyanın adı, içeriği ve boyutu tekrar kontrol edildi.

## Tekrarlanabilir kontroller

Depo kökünde çalıştırılan 84 JavaScript ve 23 Python testi geçti. Ayrı bir geçici Chromium profilinde yerel HTTP sunucusuyla yapılan denemede oturum kapsamı ve yapay ses ile görüntünün birleştirilmesi de doğrulandı.

```powershell
node --test tests/browser/extension.test.cjs extension/browser-mode/test/*.test.mjs
python -B -X utf8 -m unittest discover -s extension/browser-mode/test -p "test_*.py"
node extension/browser-mode/test/loopback.cjs
```

[Son komutun geliştirme bağımlılıkları](README.md#yerel-geliştirme) yalnızca test için gerekir.
