# idmLite’a katkı

Hata bildirimi veya öneri için deponun **Issues** bölümündeki uygun şablonu kullanın. Belgeler, Türkçe ve İngilizce çeviriler ile testler de katkı kapsamındadır.

## Değişiklik hazırlama

1. Depoyu çatallayın ve değişikliğiniz için kısa adlandırılmış bir dal açın.
2. Windows x64 üzerinde .NET 8 SDK ile [derleme adımlarını](README.md#kaynaktan-derleme) izleyin.
3. Bir sorunu çözen küçük bir değişiklik hazırlayın. Yeni kullanıcı metinlerini hem `src/IdmLite.App/Strings/tr.xaml` hem `en.xaml` içine ekleyin.
4. Davranış değişikliklerini xUnit ile sınayın. HTTP testlerinde `LocalServer`, geri bildirim testlerinde `IFeedbackSender` kullanın. Testler gerçek bir siteye veya e-posta adresine veri göndermemelidir.
5. `dotnet build -c Release` ve `dotnet test -c Release --no-build` çalıştırın. Çıktıda testlerin gerçekten keşfedildiğini, başarısız ya da atlanmış test bulunmadığını kontrol edin.
6. Görsel değişikliklerde örnek verili ekran görüntüsü ekleyin. Paketleme değişikliklerinde [taşınabilir ZIP testini](README.md#windows-testleri-ve-paket-üretimi) çalıştırın. Özetlerin eşleştiğini ve yeni bir klasörde pencerenin açıldığını kontrol edin.
7. Çekme isteğinde sorunu, çözümü, testleri ve varsa kalan sınırlamaları özetleyin. Kullanıcıyı etkileyen değişiklikleri `CHANGELOG.md` dosyasının `Unreleased` bölümüne yazın.

## Gizlilik ve lisans

- Gerçek çerezleri, erişim anahtarlarını, imzalı URL’leri, yerel kullanıcı adlarını, ayar dosyalarını veya indirme geçmişini paylaşmayın. Örneklerde `example.org` gibi ayrılmış alan adları kullanın.
- Günlüklere yalnızca tanımlı olaylar yazılır. Kişisel veri, kullanıcı tarafından girilen metin ve sunucu yanıtlarını günlüğe eklemeyin.
- Yeni bağımlılıklarda lisans uyumluluğunu kontrol edin. [Üçüncü taraf bildirimlerini](THIRD-PARTY-NOTICES.md) ve gerekiyorsa `licenses/` dizinini güncelleyin.
- SDK, çalışma zamanı, derlenmiş dosyalar ve kurucular kaynak deposuna eklenmez. Katkılar [MIT lisansı](LICENSE) kapsamında sunulur.
