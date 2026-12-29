# idmLite 0.12.0 · Windows doğrulaması

29 Aralık 2026. [Kaynak f11e8783](https://github.com/GodButDemi/idm-lite/tree/f11e8783d2826fb1cdfdefb0107490defacd7440). İmzasız deneme paketi. Etiket yok. Herkese açık indirme kanalı 0.11.0 sürümünde tutuldu.

| Deneme | Sonuç |
|---|---|
| [GitHub Actions · temiz Windows](https://github.com/GodButDemi/idm-lite/actions/runs/52523804857) | Release derlemesi 0 hata, 0 uyarı. 215 xUnit testi geçti, 0 başarısız, 0 atlandı. Node 28/28. WPF, native host ve ilk video kurulumu geçti. |
| [Aynı taslak ZIP’in Windows testi](https://github.com/GodButDemi/idm-lite/actions/runs/52524250302) | 314 dosya, özet listesi dışındaki 313 dosya doğrulandı. Tarayıcı modülü varken ve yokken URL formundan 131.072 bayt alındı. WPF, ekran görüntüsü ve tarayıcı köprüsü çıkış kodları 0. Bu ortamda SAC durumu raporlanmadı. |
| SAC açık yerel Windows x64 | Son temiz kaynak testinde 214 geçti, 1 engellendi. `ProcessExitAtFortyPercentResumesFromDisk` için `CrashWorker.dll` yüklenemedi. Bu bileşen ZIP’e dahil değildir. |
| SAC açık yerel Windows, taslaktan geri alınan ZIP | Ana uygulama başlatılamadı. Code Integrity 3077, `VerifiedAndReputableDesktop`, `0xc0e90002`, `IdmLite.Core.dll`, eşleşen 3089 olayında imza sayısı 0. Eklentisiz test kopyası da engellendi. Windows güvenlik ayarları değiştirilmedi. |
| Chromium 148.0.7778.96 | Beş normal MV3 senaryosu ve bir video senaryosu temiz profillerde geçti. Sentetik WebM oynatıldı. 620 menü bağlantısı elendi, tekrarlı PDF yalnız bir kez gösterildi. |
| En yüksek görüntü kalitesi | Araçlar boş geçici klasöre indirildi ve doğrulandı. Yerel HLS testinde 320×180 ve 640×360 arasından 640×360 seçildi. FFprobe, dosya boyutu ve SHA-256 kontrolü geçti. Geçici dosya kalmadı. |

**ZIP SHA-256**
`bf08f7c3b4964ace71c9031af9be7184ffacc4d35c5640020c70b61370f9bc44`

**Engellenen Core DLL SHA-256**
`B7D476A1783BD875316409CE488FFB24B743F8FB459A55D3014EB7B2092D2606`

## Denemenin kapsamı

Chromium testi gerçek eklenti sayfasını açtı. Başsız tarayıcı araç çubuğu penceresini Playwright’a sunmadığından `popup.html` arka plan sekmesinde açıldı. Test alıcısı, `video:true` mesajının doğru tek adrese gittiğini denetledi. Windows testi ayrıca gerçek native host üzerinden masaüstü video formunu doğruladı. HLS indirmesi indirme yöneticisiyle yerel sunucuda yapıldı. Bunlar ayrı denemelerdir. YouTube, X, TikTok ve Instagram üzerinde canlı uçtan uca indirme doğrulanmadı.

![Chromium video seçimi](video-popup.png)

![Gezinme bağlantıları elendikten sonraki sonuç](video-files.png)

## Tekrarlama

Windows, .NET 8 SDK ve PowerShell 7 kullanın. Video testi ağ üzerinden araç indirir, medyayı yerelde üretir. Çevrimdışı çalıştırma için `./scripts/test-video.ps1 -ToolDirectory <dizin>` ile dört doğrulanmış aracı içeren klasörü belirtin. Tarayıcı testleri Node.js, Playwright Chromium, `playwright-core` ve PATH üzerinde FFmpeg gerektirir.

```powershell
dotnet build IdmLite.sln -c Release
./scripts/test-windows.ps1
./scripts/test-video.ps1
node --test tests/browser/extension.test.cjs
node --test tests/browser/extension-capture.cjs tests/browser/video-capture.cjs
```

SAC temel uygulama bileşenlerini engellerse program çalışamaz. Bu durumda güvenlik denetimlerini kapatmayın. Manuel deneme sonuçları ve yerel olaylar her Windows kurulumunda aynı olmayabilir.
