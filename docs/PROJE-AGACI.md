# idmLite · Proje ağacı

0.13.4 · **286 dosya** · [Proje durumu ve açık işler](PROJE-DURUMU.md) · [Kurulum](../README.md)

Bu liste Git'in izlediği kaynakları gösterir. Derleme çıktıları, kişisel indirmeler, tarayıcı profilleri, ZIP'ler, yerel SDK, ayarlar, veritabanları ve ham test kayıtları ağaca dahil değildir.

## Hangi iş için hangi dosya?

| İş | Başlangıç noktası | Görevi |
| --- | --- | --- |
| Windows uygulamasını açma | [App.xaml.cs](../src/IdmLite.App/App.xaml.cs) → [MainWindow.xaml.cs](../src/IdmLite.App/MainWindow.xaml.cs) | WPF başlangıcı, ayarlar ve ana pencere. `MainWindow.*.cs` dosyaları farklı ekran ve işlemleri ayırır. |
| URL, başlıklar ve dosya adı | [AddDialog.xaml.cs](../src/IdmLite.App/AddDialog.xaml.cs) → [HttpSession.cs](../src/IdmLite.Core/HttpSession.cs) → [FileLayout.cs](../src/IdmLite.Core/FileLayout.cs) | Form, sunucu yanıtı, güvenli hedef ve parça planı. |
| İndirme ve devam | [DownloadManager.cs](../src/IdmLite.Core/DownloadManager.cs) → [SegmentTransfer.cs](../src/IdmLite.Core/SegmentTransfer.cs) → [StateStore.cs](../src/IdmLite.Core/StateStore.cs) | Kuyruk, paralel yazma ve SQLite'a kalıcı ilerleme kaydı. |
| Ekran ve geçmiş | [TransferWindow.xaml](../src/IdmLite.App/TransferWindow.xaml) · [RecordManagement.cs](../src/IdmLite.Core/RecordManagement.cs) · [Strings](../src/IdmLite.App/Strings/) | Bağlantı grafiği, kayıt işlemleri ve Türkçe/İngilizce metinler. |
| Masaüstü eklentileri | [Chrome ve Edge](../extension/chrome/) · [Firefox](../extension/firefox/) → [NativeHost](../src/IdmLite.NativeHost/Program.cs) → [Browser](../src/IdmLite.Browser/) | Tarayıcı olayı, yerel mesaj çerçevesi, pipe, kimlik ve protokol kontrolü. |
| Windows video işi | [VideoDialog](../src/IdmLite.App/VideoDialog.xaml.cs) → [IVideoProvider](../src/IdmLite.Core/IVideoProvider.cs) → [IdmLite.Video](../src/IdmLite.Video/) | Onay, araçların doğrulanması, video işinin çalıştırılması ve kontrolü. |
| Birleşik Chrome eklentisi | [İşçi](../extension/browser-mode/chrome/worker.mjs) · [Yardımcı](../extension/browser-mode/yerel/video_job.py) · [Kurulum](../extension/browser-mode/yerel/kur.py) | Dosya ve video aktarımı, masaüstü kuyruğu ve gerektiğinde bağımsız video yolu. |
| Geri bildirim | [Windows](../src/IdmLite.Core/Feedback.cs) · [Chrome](download/feedback/) | Alıcı bilgisi FormSubmit’te saklanır. |
| Testler | [xUnit](../tests/IdmLite.Tests/) · [Masaüstü eklentisi](../tests/browser/) · [Bağımsız eklenti](../extension/browser-mode/test/) | `CrashWorker` yalnız çökme testi içindir. [VideoSmoke](../tests/VideoSmoke/) ayrı bir proje olarak [test-video.ps1](../scripts/test-video.ps1) ile çalışır. |
| Paket ve dağıtım | [package-portable.ps1](../scripts/package-portable.ps1) · [build.yml](../.github/workflows/build.yml) · [download.yml](../.github/workflows/download.yml) | Taşınabilir paket üretimi, Windows doğrulaması ve elle güncellenen indirme sayfası. `installer.iss` eski kurulum seçeneğidir. |

## Git'teki bütün dosyalar

```text
idm-lite/
├── .github/
│   ├── ISSUE_TEMPLATE/
│   │   ├── hata.md
│   │   └── oneri.md
│   └── workflows/
│       ├── build.yml
│       └── download.yml
├── docs/
│   ├── download/
│   │   ├── feedback/
│   │   │   ├── feedback.css
│   │   │   ├── feedback.js
│   │   │   ├── icon48.png
│   │   │   └── index.html
│   │   └── index.html
│   ├── BROWSER-VERIFICATION.md
│   ├── idmLite-setup.png
│   ├── idmLite.png
│   ├── PROJE-AGACI.md
│   ├── PROJE-DURUMU.md
│   ├── RELEASE-CHECK.md
│   ├── RELEASE-NOTES-0.11.0.md
│   ├── RELEASE-NOTES-0.12.0.md
│   ├── SIGNING-STEPS.md
│   ├── SIGNING.md
│   ├── signpath-application.md
│   ├── TARAYICI-0.12.6.md
│   ├── video-files.png
│   ├── video-popup.png
│   ├── WINDOWS-0.11.md
│   ├── WINDOWS-0.12.md
│   └── WINDOWS-VERIFICATION.md
├── extension/
│   ├── browser-mode/
│   │   ├── chrome/
│   │   │   ├── Apache-2.0.txt
│   │   │   ├── badge.js
│   │   │   ├── browser.css
│   │   │   ├── desktop-panel.mjs
│   │   │   ├── desktop.mjs
│   │   │   ├── disk.mjs
│   │   │   ├── GoogleVideo-LICENSE.txt
│   │   │   ├── googlevideo.mjs
│   │   │   ├── icon128.png
│   │   │   ├── icon16.png
│   │   │   ├── icon32.png
│   │   │   ├── icon48.png
│   │   │   ├── manifest.json
│   │   │   ├── media.js
│   │   │   ├── Mediabunny-LICENSE.txt
│   │   │   ├── mediabunny.min.mjs
│   │   │   ├── mux.mjs
│   │   │   ├── NOTICE.txt
│   │   │   ├── popup.html
│   │   │   ├── popup.js
│   │   │   ├── Protobuf-BSD.txt
│   │   │   ├── publisher.js
│   │   │   ├── result.css
│   │   │   ├── result.html
│   │   │   ├── result.js
│   │   │   ├── save.css
│   │   │   ├── save.html
│   │   │   ├── save.mjs
│   │   │   ├── social.mjs
│   │   │   ├── sources.mjs
│   │   │   ├── stream.mjs
│   │   │   ├── style.css
│   │   │   ├── version.mjs
│   │   │   ├── video-queue.mjs
│   │   │   ├── watch.js
│   │   │   └── worker.mjs
│   │   ├── test/
│   │   │   ├── browser.test.mjs
│   │   │   ├── desktop.test.mjs
│   │   │   ├── feedback.test.mjs
│   │   │   ├── loopback.cjs
│   │   │   ├── smoke_portable.py
│   │   │   ├── social.test.mjs
│   │   │   ├── sources.test.mjs
│   │   │   ├── test_dosya.py
│   │   │   ├── test_kaydet.py
│   │   │   ├── test_local.py
│   │   │   ├── test_native.py
│   │   │   ├── test_package.py
│   │   │   ├── test_setup.py
│   │   │   ├── test_reels.py
│   │   │   ├── test_unified.py
│   │   │   ├── test_video_job.py
│   │   │   ├── test_video_sources.py
│   │   │   ├── transfer.test.mjs
│   │   │   ├── update.test.mjs
│   │   │   └── worker.test.mjs
│   │   ├── yerel/
│   │   │   ├── baslat.cmd
│   │   │   ├── dosya.cmd
│   │   │   ├── dosya.py
│   │   │   ├── indir.py
│   │   │   ├── kaydet.py
│   │   │   ├── kur.py
│   │   │   ├── masaustu.py
│   │   │   ├── native.py
│   │   │   ├── social.py
│   │   │   ├── ui.html
│   │   │   ├── ui.js
│   │   │   └── video_job.py
│   │   ├── .gitignore
│   │   ├── BENI-OKU.txt
│   │   ├── package.py
│   │   ├── PAKET.txt
│   │   ├── README.md
│   │   ├── sabr-entry.mjs
│   │   ├── TEST-0.12.10.md
│   │   ├── TEST-0.12.12.md
│   │   ├── TEST-0.12.13.md
│   │   ├── TEST-0.12.7.md
│   │   ├── TEST-0.12.8.md
│   │   ├── TEST-0.12.9.md
│   │   ├── VIDEO-KALDIR.cmd
│   │   └── VIDEO-KUR.cmd
│   ├── chrome/
│   │   ├── background.js
│   │   ├── content.js
│   │   ├── formats.js
│   │   ├── icon128.png
│   │   ├── icon16.png
│   │   ├── icon32.png
│   │   ├── icon48.png
│   │   ├── links.html
│   │   ├── links.js
│   │   ├── manifest.json
│   │   ├── media.js
│   │   ├── popup.html
│   │   ├── popup.js
│   │   ├── setup.html
│   │   ├── setup.js
│   │   ├── style.css
│   │   └── video-list.js
│   └── firefox/
│       ├── background.js
│       ├── content.js
│       ├── formats.js
│       ├── icon128.png
│       ├── icon16.png
│       ├── icon32.png
│       ├── icon48.png
│       ├── links.html
│       ├── links.js
│       ├── manifest.json
│       ├── media.js
│       ├── popup.html
│       ├── popup.js
│       ├── setup.html
│       ├── setup.js
│       ├── style.css
│       └── video-list.js
├── licenses/
│   ├── Apache-2.0.txt
│   ├── dotnet-license.txt
│   ├── dotnet-third-party-notices.txt
│   ├── Inno-Setup-LICENSE.txt
│   ├── MIT-Libraries.txt
│   └── Newtonsoft.Json-LICENSE.md
├── scripts/
│   ├── browser-fixture.mjs
│   ├── browser-pipe-demo.mjs
│   ├── check-app-control.ps1
│   ├── classify-release-tests.ps1
│   ├── compare-windows.ps1
│   ├── finalize-windows.ps1
│   ├── local-signing-test.ps1
│   ├── package-portable.ps1
│   ├── package.ps1
│   ├── publish-windows.ps1
│   ├── sign-windows.ps1
│   ├── signature-check.ps1
│   ├── test-chrome-files.ps1
│   ├── test-manual-portable.ps1
│   ├── test-native-host.ps1
│   ├── test-portable.ps1
│   ├── test-video-portable.ps1
│   ├── test-video.ps1
│   ├── test-windows.ps1
│   └── verify-install.ps1
├── src/
│   ├── IdmLite.App/
│   │   ├── Assets/
│   │   │   └── idm.ico
│   │   ├── Strings/
│   │   │   ├── en.xaml
│   │   │   └── tr.xaml
│   │   ├── AboutDialog.xaml
│   │   ├── AboutDialog.xaml.cs
│   │   ├── AddDialog.xaml
│   │   ├── AddDialog.xaml.cs
│   │   ├── app.manifest
│   │   ├── App.xaml
│   │   ├── App.xaml.cs
│   │   ├── BrowserExtensionFiles.cs
│   │   ├── BrowserRegistration.cs
│   │   ├── BrowserSetupDialog.xaml
│   │   ├── BrowserSetupDialog.xaml.cs
│   │   ├── BrowserTransfers.cs
│   │   ├── DesktopPreferences.cs
│   │   ├── DetailsDialog.xaml
│   │   ├── DetailsDialog.xaml.cs
│   │   ├── DownloadRow.cs
│   │   ├── FeedbackDialog.xaml
│   │   ├── FeedbackDialog.xaml.cs
│   │   ├── HostHealthProbe.cs
│   │   ├── IdmLite.App.csproj
│   │   ├── MainWindow.Browser.cs
│   │   ├── MainWindow.BrowserTest.cs
│   │   ├── MainWindow.Desktop.cs
│   │   ├── MainWindow.ManualTest.cs
│   │   ├── MainWindow.Onboarding.cs
│   │   ├── MainWindow.Preview.cs
│   │   ├── MainWindow.Records.cs
│   │   ├── MainWindow.Transfer.cs
│   │   ├── MainWindow.VideoTest.cs
│   │   ├── MainWindow.xaml
│   │   ├── MainWindow.xaml.cs
│   │   ├── ManualCookieInput.cs
│   │   ├── OptionalBrowser.cs
│   │   ├── OptionalVideo.cs
│   │   ├── PortableSetup.cs
│   │   ├── Presentation.cs
│   │   ├── RemoveDialog.xaml
│   │   ├── RemoveDialog.xaml.cs
│   │   ├── SettingsDialog.xaml
│   │   ├── SettingsDialog.xaml.cs
│   │   ├── TransferWindow.xaml
│   │   ├── TransferWindow.xaml.cs
│   │   ├── VideoDialog.xaml
│   │   └── VideoDialog.xaml.cs
│   ├── IdmLite.Browser/
│   │   ├── BrowserPipe.cs
│   │   ├── BrowserProtocol.cs
│   │   ├── IdmLite.Browser.csproj
│   │   ├── NativeBridge.cs
│   │   ├── OnboardingState.cs
│   │   ├── PipeClientIdentity.cs
│   │   ├── PortableClientIdentity.cs
│   │   └── QueueVideoUrl.cs
│   ├── IdmLite.Core/
│   │   ├── AdaptiveConnections.cs
│   │   ├── BandwidthLimiter.cs
│   │   ├── DownloadManager.cs
│   │   ├── DownloadManager.Video.cs
│   │   ├── DownloadOrigin.cs
│   │   ├── DownloadState.cs
│   │   ├── Feedback.cs
│   │   ├── FeedbackLog.cs
│   │   ├── FileLayout.cs
│   │   ├── HttpSession.cs
│   │   ├── IdmLite.Core.csproj
│   │   ├── IVideoProvider.cs
│   │   ├── Models.cs
│   │   ├── RecordManagement.cs
│   │   ├── SegmentTransfer.cs
│   │   └── StateStore.cs
│   ├── IdmLite.NativeHost/
│   │   ├── IdmLite.NativeHost.csproj
│   │   └── Program.cs
│   └── IdmLite.Video/
│       ├── IdmLite.Video.csproj
│       ├── PortableVideoProvider.cs
│       ├── VideoDownload.cs
│       └── VideoTools.cs
├── tests/
│   ├── browser/
│   │   ├── chrome-fixture.cjs
│   │   ├── extension-capture.cjs
│   │   ├── extension.test.cjs
│   │   └── video-capture.cjs
│   ├── CrashWorker/
│   │   ├── CrashWorker.csproj
│   │   └── Program.cs
│   ├── IdmLite.Tests/
│   │   ├── AdaptiveConnectionTests.cs
│   │   ├── BandwidthLimiterTests.cs
│   │   ├── BrowserProtocolTests.cs
│   │   ├── BrowserTransferTests.cs
│   │   ├── CoreRulesTests.cs
│   │   ├── DesktopPreferencesTests.cs
│   │   ├── DownloadTests.cs
│   │   ├── FeedbackTests.cs
│   │   ├── FileNameTests.cs
│   │   ├── HostHealthTests.cs
│   │   ├── IdmLite.Tests.csproj
│   │   ├── LocalServer.cs
│   │   ├── ManualCookieInputTests.cs
│   │   ├── OnboardingTests.cs
│   │   ├── OptionalBrowserTests.cs
│   │   ├── PortableClientIdentityTests.cs
│   │   ├── RecordManagementTests.cs
│   │   ├── VideoQueueTests.cs
│   │   └── VideoTests.cs
│   └── VideoSmoke/
│       ├── Program.cs
│       └── VideoSmoke.csproj
├── .gitattributes
├── .gitignore
├── ARKADASLAR-ICIN.txt
├── Beni Oku.txt
├── CHANGELOG.md
├── CONTRIBUTING.md
├── Directory.Build.props
├── global.json
├── IdmLite.sln
├── installer.iss
├── LICENSE
├── README.md
├── SECURITY.md
└── THIRD-PARTY-NOTICES.md
```

## Güncel listeyi kontrol etme

Temiz bir çalışma kopyasında `git ls-tree -r --name-only HEAD` son commit'i, `git ls-files` ise Git dizinindeki dosyaları listeler. Yeni bir klasör veya proje eklerken yukarıdaki açıklamaları da güncelleyin.

```powershell
git ls-tree -r --name-only HEAD
(git ls-tree -r --name-only HEAD | Measure-Object).Count
git status --short
```
