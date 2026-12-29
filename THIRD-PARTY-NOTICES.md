# Üçüncü taraf bileşenleri

Bu liste idmLite 0.12.1 Windows x64 ve geliştirme bağımlılıklarını kapsar. idmLite'ın kendi kodu [MIT](LICENSE) lisanslıdır. Aşağıdaki bileşenlerin her biri kendi lisansını korur. Dağıtım paketlerinde bu dosya ve [lisans metinleri](licenses/) birlikte yer alır.

## İsteğe bağlı video araçları

Bu araçlar ZIP içinde dağıtılmaz. Video indirmeyi seçen kullanıcı, ilk kullanımda GitHub üzerinden ayrı olarak alır. Her aracın kendi lisans koşulları geçerlidir. Sabit sürüm ve SHA-256 değerleri `src/IdmLite.Video/VideoTools.cs` içindedir.

- [yt-dlp 2026.12.12](https://github.com/yt-dlp/yt-dlp/releases/tag/2026.12.12) ve [dağıtım lisansları](https://github.com/yt-dlp/yt-dlp#licensing)
- [Gyan FFmpeg 9.1 essentials, FFmpeg ve FFprobe](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) ve [FFmpeg lisansları](https://ffmpeg.org/legal.html)
- [Deno 2.9.10](https://github.com/denoland/deno/releases/tag/v2.9.10) ve [lisansı](https://github.com/denoland/deno/blob/v2.9.10/LICENSE.md)

## Uygulama bağımlılıkları

| Bileşen | Sürüm | Lisans | Kullanım |
| --- | --- | --- | --- |
| [WPF-UI](https://www.nuget.org/packages/WPF-UI/3.0.5) | 3.0.5 | [MIT](licenses/MIT-Libraries.txt) | WPF temaları ve denetimleri |
| [Microsoft.Data.Sqlite](https://www.nuget.org/packages/Microsoft.Data.Sqlite/8.0.22) | 8.0.22 | [MIT](licenses/MIT-Libraries.txt) | Geçmiş ve indirme durumu |
| [Microsoft.Data.Sqlite.Core](https://www.nuget.org/packages/Microsoft.Data.Sqlite.Core/8.0.22) | 8.0.22 | [MIT](licenses/MIT-Libraries.txt) | SQLite veri sağlayıcısı |
| [System.Security.Cryptography.ProtectedData](https://www.nuget.org/packages/System.Security.Cryptography.ProtectedData/8.0.0) | 8.0.0 | [MIT](licenses/MIT-Libraries.txt) | Windows veri koruma hizmeti |
| [SQLitePCLRaw.bundle_e_sqlite3](https://www.nuget.org/packages/SQLitePCLRaw.bundle_e_sqlite3/2.1.6) | 2.1.6 | [Apache-2.0](licenses/Apache-2.0.txt) | SQLite başlatma |
| [SQLitePCLRaw.core](https://www.nuget.org/packages/SQLitePCLRaw.core/2.1.6) | 2.1.6 | [Apache-2.0](licenses/Apache-2.0.txt) | SQLite bağlayıcısı |
| [SQLitePCLRaw.provider.e_sqlite3](https://www.nuget.org/packages/SQLitePCLRaw.provider.e_sqlite3/2.1.6) | 2.1.6 | [Apache-2.0](licenses/Apache-2.0.txt) | Yerel çağrılar |
| [SQLitePCLRaw.lib.e_sqlite3](https://www.nuget.org/packages/SQLitePCLRaw.lib.e_sqlite3/2.1.6) | 2.1.6 | [Apache-2.0](licenses/Apache-2.0.txt) | Yerel SQLite kitaplığının paketi |
| [System.Memory](https://www.nuget.org/packages/System.Memory/4.5.3) | 4.5.3 | [MIT](licenses/MIT-Libraries.txt) | SQLitePCLRaw üzerinden gelen dolaylı bağımlılık |

- WPF UI — Copyright (C) 2021-2024 Leszek Pomianowski and WPF UI Contributors. WPF UI içindeki [Fluent System Icons](https://fluent2.microsoft.design/iconography) Microsoft Corporation tarafından [MIT](licenses/MIT-Libraries.txt) lisansıyla sunulur.
- Microsoft ve System kitaplıkları — © Microsoft Corporation. All rights reserved. Copyright (c) .NET Foundation and Contributors.
- SQLitePCLRaw — Copyright 2014-2023 SourceGear, LLC. Windows x64 paketindeki SQLite 3.41.2 motorunun kaynak kodu [kamu malıdır](https://sqlite.org/copyright.html).

## Windows çalışma zamanı

Kurucu ve taşınabilir ZIP, masaüstü uygulamasını .NET 8 çalışma zamanı, WPF ve Windows Forms ile aynı klasörde dağıtır. Yerel tarayıcı aracı kendi çalışma zamanını içeren tek dosyadır. [Çalışma zamanı lisansı](licenses/dotnet-license.txt) ve [.NET'in üçüncü taraf bildirimleri](licenses/dotnet-third-party-notices.txt) NuGet çalışma zamanı paketinden alınmıştır.

| NuGet paketi | Sürüm | Lisans |
| --- | --- | --- |
| [Microsoft.NETCore.App.Runtime.win-x64](https://www.nuget.org/packages/Microsoft.NETCore.App.Runtime.win-x64/8.0.34) | 8.0.34 | [MIT](licenses/dotnet-license.txt) |
| [Microsoft.WindowsDesktop.App.Runtime.win-x64](https://www.nuget.org/packages/Microsoft.WindowsDesktop.App.Runtime.win-x64/8.0.34) | 8.0.34 | [MIT](licenses/dotnet-license.txt) |

## Derleme ve test araçları

Bu bölüm geliştirme ortamının bağımlılıklarını da içerir. Uygulama çalışırken test araçlarına ihtiyaç duymaz.

| NuGet paketi | Sürüm | Lisans |
| --- | --- | --- |
| [Microsoft.NET.ILLink.Tasks](https://www.nuget.org/packages/Microsoft.NET.ILLink.Tasks/8.0.34) | 8.0.34 | [MIT](licenses/MIT-Libraries.txt) |
| [Microsoft.NETCore.App.Crossgen2.win-x64](https://www.nuget.org/packages/Microsoft.NETCore.App.Crossgen2.win-x64/8.0.34) | 8.0.34 | [MIT](licenses/dotnet-license.txt) |
| [Microsoft.AspNetCore.App.Runtime.win-x64](https://www.nuget.org/packages/Microsoft.AspNetCore.App.Runtime.win-x64/8.0.34) (SDK tarafından geri yüklenir) | 8.0.34 | [MIT](licenses/MIT-Libraries.txt) |
| [Microsoft.NET.Test.Sdk](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/17.12.0), [Microsoft.CodeCoverage](https://www.nuget.org/packages/Microsoft.CodeCoverage/17.12.0), [Microsoft.TestPlatform.ObjectModel](https://www.nuget.org/packages/Microsoft.TestPlatform.ObjectModel/17.12.0), [Microsoft.TestPlatform.TestHost](https://www.nuget.org/packages/Microsoft.TestPlatform.TestHost/17.12.0) | 17.12.0 | [MIT](licenses/MIT-Libraries.txt) |
| [Newtonsoft.Json](https://www.nuget.org/packages/Newtonsoft.Json/13.0.1) | 13.0.1 | [MIT](licenses/Newtonsoft.Json-LICENSE.md) |
| [System.Reflection.Metadata](https://www.nuget.org/packages/System.Reflection.Metadata/1.6.0) | 1.6.0 | [MIT](licenses/MIT-Libraries.txt) |
| [xunit](https://www.nuget.org/packages/xunit/2.9.3), [xunit.assert](https://www.nuget.org/packages/xunit.assert/2.9.3), [xunit.core](https://www.nuget.org/packages/xunit.core/2.9.3), [xunit.extensibility.core](https://www.nuget.org/packages/xunit.extensibility.core/2.9.3), [xunit.extensibility.execution](https://www.nuget.org/packages/xunit.extensibility.execution/2.9.3) | 2.9.3 | [Apache-2.0](licenses/Apache-2.0.txt) |
| [xunit.abstractions](https://www.nuget.org/packages/xunit.abstractions/2.0.3) | 2.0.3 | [Apache-2.0](licenses/Apache-2.0.txt) |
| [xunit.analyzers](https://www.nuget.org/packages/xunit.analyzers/1.18.0) | 1.18.0 | [Apache-2.0](licenses/Apache-2.0.txt) |
| [xunit.runner.visualstudio](https://www.nuget.org/packages/xunit.runner.visualstudio/2.8.2) | 2.8.2 | [Apache-2.0](licenses/Apache-2.0.txt) |

[xUnit.net](https://xunit.net/) — Copyright (C) .NET Foundation. Newtonsoft.Json — Copyright © James Newton-King 2008.

Windows kurulum programı [Inno Setup](https://jrsoftware.org/isinfo.php) ile oluşturulur. Copyright (C) 1997-2026 Jordan Russell. Portions Copyright (C) 2000-2026 Martijn Laan. All rights reserved. [Inno Setup lisansı](licenses/Inno-Setup-LICENSE.txt).

## Listeyi güncelleme

Sürüm hazırlarken `dotnet restore` ve `dotnet list IdmLite.sln package --include-transitive` ile paket listesini denetleyin. Uygulama projesinin `obj/project.assets.json` dosyasındaki çalışma zamanı paketlerini ve NuGet paketlerinin lisans bildirimlerini de kontrol edin. Sürüm değiştiğinde ilgili metinleri `licenses/` içinde yenileyin.

## Bağımsız tarayıcı modu

[Mediabunny 1.66.8](https://www.npmjs.com/package/mediabunny/v/1.66.8) · MPL-2.0 · © Vanilagy ve katkıda bulunanlar. [Kaynak ve paket bilgileri](extension/browser-mode/chrome/NOTICE.txt) · [Lisans metni](extension/browser-mode/chrome/Mediabunny-LICENSE.txt).

[GoogleVideo 5.2.0](https://www.npmjs.com/package/googlevideo/v/5.2.0) · [MIT](extension/browser-mode/chrome/GoogleVideo-LICENSE.txt). [@bufbuild/protobuf 2.17.0](https://www.npmjs.com/package/@bufbuild/protobuf/v/2.17.0) · [Apache 2.0](extension/browser-mode/chrome/Apache-2.0.txt) ve [BSD-3-Clause](extension/browser-mode/chrome/Protobuf-BSD.txt). Derleme bilgileri [NOTICE.txt](extension/browser-mode/chrome/NOTICE.txt) dosyasındadır.
