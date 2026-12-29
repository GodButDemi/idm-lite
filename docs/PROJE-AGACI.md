# idmLite · Proje ağacı

29 Aralık 2026 · **226 dosya** · [Proje durumu ve açık işler](PROJE-DURUMU.md) · [Kurulum](../README.md)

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
| Bağımsız eklenti | [Tarayıcı modu](../extension/browser-mode/) → [popup.js](../extension/browser-mode/chrome/popup.js) → [sources.mjs](../extension/browser-mode/chrome/sources.mjs) → [save.mjs](../extension/browser-mode/chrome/save.mjs) | Seçenek bulma ve tarayıcı içinde aktarım. HTTP 403 incelemesi [stream.mjs](../extension/browser-mode/chrome/stream.mjs) dosyasında başlar. |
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
│   │   │   ├── save.css
│   │   │   ├── save.html
│   │   │   ├── save.mjs
│   │   │   ├── sources.mjs
│   │   │   ├── stream.mjs
│   │   │   ├── style.css
│   │   │   └── watch.js
│   │   ├── test/
│   │   │   ├── browser.test.mjs
│   │   │   ├── sources.test.mjs
│   │   │   └── transfer.test.mjs
│   │   ├── BENI-OKU.txt
│   │   ├── README.md
│   │   └── sabr-entry.mjs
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
│   │   └── PipeClientIdentity.cs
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
│   │   ├── RecordManagementTests.cs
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
