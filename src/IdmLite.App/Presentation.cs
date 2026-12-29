using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using IdmLite.Core;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace IdmLite.App;

internal static class Presentation
{
    private static ResourceDictionary? _strings;

    public static void Apply(AppSettings settings)
    {
        var resources = Application.Current.Resources;
        bool light = settings.LightTheme;
        ApplicationThemeManager.Apply(light ? ApplicationTheme.Light : ApplicationTheme.Dark,
            WindowBackdropType.None, false);

        var language = settings.Language == "en" ? "en" : "tr";
        CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(language == "en" ? "en-US" : "tr-TR");
        if (_strings != null)
            resources.MergedDictionaries.Remove(_strings);
        _strings = new ResourceDictionary { Source = new Uri($"pack://application:,,,/Strings/{language}.xaml") };
        resources.MergedDictionaries.Add(_strings);

        SetColor("Surface", "#1B1E23", "#FFFFFF");
        SetColor("Rail", "#15181D", "#F4F6F8");
        SetColor("Line", "#30353D", "#E0E5E8");
        SetColor("Subtle", "#252A31", "#EDF0F3");
        SetColor("Hover", "#313740", "#E4E9EC");
        SetColor("Selected", "#203C39", "#DDF3EF");
        SetColor("Ink", "#F5F6FA", "#19222C");
        SetColor("Muted", "#ADB6C2", "#546674");
        SetColor("Accent", "#61E1C7", "#017966");
        SetColor("OnAccent", "#102924", "#FFFFFF");
        SetColor("Problem", "#FFA69F", "#AF3935");
        SetColor("Waiting", "#F2C584", "#8B5604");
        SetColor("Running", "#8CC8FD", "#196DB6");

        void SetColor(string key, string darkColor, string lightColor)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? lightColor : darkColor));
            brush.Freeze();
            resources[key] = brush;
        }
    }

    public static string Text(string key) => (string)Application.Current.FindResource(key);
    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);

    public static string Size(double bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        int unit = 0;
        while (bytes >= 1024 && unit < units.Length - 1)
        {
            unit++;
            bytes /= 1024;
        }
        return $"{bytes:0.##} {units[unit]}";
    }

    public static string Speed(double value) => $"{Size(value)}/{Text("TxtSecond")}";
    public static string Limit(int kbps) => kbps > 0 ? Speed(kbps * 1024d) : Text("TxtUnlimited");

    public static bool ReadLimit(string value, out int limit) =>
        int.TryParse(value, out limit) && limit >= 0;

    public static bool IsLink(string input) =>
        Uri.TryCreate(input, UriKind.Absolute, out var url) && url.Scheme is "http" or "https"
        && url.UserInfo.Length == 0 && url.Host.Length > 0;
}
