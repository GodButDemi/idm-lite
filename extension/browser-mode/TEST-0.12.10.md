# 0.12.10 • Windows’ta temiz ZIP deneyi

## Yardımcı kurulumu

Windows’ta Smart App Control durum değeri `VerifiedAndReputablePolicyState` kurulum öncesinde, sonrasında ve dosya kontrolünde 1 idi. Masaüstü uygulaması 0.11.0, bağımsız video eklentisi 0.12.10 sürümündedir. Windows güvenlik ayarları ve sistem PATH’i değiştirilmedi.

1. Tam ZIP daha önce bulunmayan bir klasöre çıkarıldı. 594 dosyanın 593’ü iç özet listesiyle doğrulandı. Son dosya özet listesinin kendisidir.
2. Test sürecinde PATH yalnızca Windows’ın sistem klasörlerini kapsadı. Harici Python, yt-dlp, FFmpeg ve FFprobe sayısı 0, hedef kurulum klasörü başlangıçta yoktu. Bu test ayrı bir Windows sanal makinesinde yapılmadı.
3. `VIDEO-KUR.cmd --no-open` çalıştırıldı. Bu seçenek testte Explorer penceresini açmayı ve son tuş beklemesini atlar. Aynı kurulum yolu, Python 3.14.11, yt-dlp 2026.12.12 ve FFmpeg ile FFprobe 8.1.1 Essentials kullanıldı. Python çalıştırılabilir dosyasının Windows imzası geçerliydi. Video araçlarının 109.282.242 baytlık arşivi ilk kurulumda alındı.
4. Kullanıcıya ait yeni Chrome kaydı ve tek izinli eklenti kimliği doğrulandı. Önceki 0.12.9 kaydı korunuyor. Chrome’a yüklenmesi gereken klasör `%LOCALAPPDATA%\idmLiteVideo\chrome`.
5. `test/smoke_portable.py`, kayıtlı komutu Chrome’un yerel mesaj biçimiyle çağırdı. YouTube üzerinden [herkese açık konuşmayı](https://www.youtube.com/watch?v=HY_utC-hrjI) indirdi. SHA-256 özeti doğrulandı. FFmpeg hem görüntüyü hem sesi baştan sona okudu. Bu deneyde Chrome’da yeni uzantı yükleme işlemi otomatikleştirilmedi. [Önceki sürümün gerçek Chrome simgesi deneyi](TEST-0.12.9.md) ayrı bir testtir.

| Ölçüm | Sonuç |
| --- | --- |
| Görüntü ve ses | 1280 × 720 H.264, AAC stereo |
| Süre | 215,179 saniye |
| Kaynağı bulma, indirme ve birleştirme | 6,51 saniye |
| Doğrulama dahil, yerel teslim öncesi | 8,15 saniye |
| Boyut | 22.782.686 bayt |
| SHA-256 | `ff2ee40db2388862528e2f9452b012a550b5227c859af441d3e42931f70fa48b` |

## Dosya yakalama

Paketin içinden alınan masaüstü eklentisinde altı senaryo sahte tarayıcı ve uygulama olaylarıyla geçti. Başarılı teslimden önce iptal etmemesi, yanıt gelmezse tarayıcıda bırakması, kapalı ve hariç tutulan durumlar, yinelenen istekler, Firefox davranışı ve video yardımcısının yerel dosyasını tekrar yakalamaması denetlendi. Bunlar gerçek masaüstü penceresine yapılan uçtan uca aktarımın yerine geçmez.

Kaynak ağacında ayrıca 76 JavaScript ve 18 Python testi geçti. Yerel HTTP test sunucusunda HttpOnly, çerezsiz istek, 403, HEAD ve Range sınandı. WPF veya xUnit bu deneyin kapsamında değildi.

## Yayın kontrolü

GitHub Pages iki ZIP’i kaynaklardan üretir. İçerideki dosya listelerinin SHA-256 özetleri test edilen paketlerle eşleşmezse yayın durur. Sıkıştırma farkları dış ZIP özetini değiştirebilir. İndirdiğiniz arşivi [yayındaki SHA256SUMS.txt](https://godbutdemi.github.io/idm-lite/SHA256SUMS.txt) ile karşılaştırın.

[İlk 0.12.10 yayını](https://github.com/GodButDemi/idm-lite/actions/runs/52617191897) sonrasında tam paket ve video paketi GitHub oturumu olmadan indirildi. Her iki adres HTTP 200 döndürdü. 594 ve 83 dosyalık paketlerin dış özetleri ve içlerindeki tüm dosyalar doğrulandı. İndirilen küçük ZIP’teki kurulum yeniden çalıştırıldı. FFmpeg araçlarının mevcut kopyaları doğrulanarak tekrar kullanıldı.
