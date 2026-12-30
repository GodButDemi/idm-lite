using System;
using System.Linq;
using System.Windows;
using IdmLite.Core;

namespace IdmLite.App;

public partial class RenewSessionDialog : Window
{
    private readonly bool _english;
    internal string Value => Cookie.Password.Trim();

    internal RenewSessionDialog(Window owner, DownloadSnapshot item, bool english)
    {
        InitializeComponent();
        Owner = owner;
        _english = english;
        var source = new Uri(item.Url);
        Title = english ? "Check site access" : "Site erişimini kontrol et";
        Source.Text = source.GetLeftPart(UriPartial.Authority);
        Explanation.Text = english
            ? "The site denied access. Sign in again in Chrome and start the same file from the site. When session sharing is enabled for this site, idmLite can offer to resume this download. Retry here to check access without Chrome."
            : "Site erişimi reddetti. Chrome’da tekrar giriş yapıp aynı dosyayı siteden indirin. Bu site için oturum paylaşımı açıksa idmLite mevcut indirmeye devam etmeyi önerebilir. Erişimi Chrome olmadan kontrol etmek için Yeniden dene’yi seçin.";
        ProgressHint.Text = Presentation.Size(item.DownloadedBytes) + (english
            ? " downloaded. If the server cannot confirm the same file, the download restarts from zero."
            : " indirildi. Sunucu aynı dosyayı doğrulayamazsa indirme baştan başlar.");
        Advanced.Visibility = source.Scheme == Uri.UriSchemeHttps ? Visibility.Visible : Visibility.Collapsed;
        Advanced.Header = english ? "Advanced · Session header" : "Gelişmiş · Oturum başlığı";
        Privacy.Text = english
            ? "Optional Cookie header for this file only. Kept in memory. Never share it with anyone."
            : "Yalnız bu dosya için isteğe bağlı Cookie başlığı. Yalnız bellekte tutulur. Kimseyle paylaşmayın.";
    }

    private void OnSubmit(object sender, RoutedEventArgs e)
    {
        if (Value.Any(char.IsControl) || ManualCookieInput.IsTooLong(Value))
        {
            MessageBox.Show(this, _english ? "Enter one line of up to 8 KB." : "En fazla 8 KB uzunluğunda tek satır girin.", Title);
            return;
        }
        DialogResult = true;
    }
}
