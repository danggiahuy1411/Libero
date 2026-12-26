using System;
using System.Linq;
using System.IO;
using System.Windows.Media;
using MaterialDesignThemes.Wpf;
using System.Windows;

namespace Libero.Services;

public class ThemeService : IThemeService
{
    private readonly string file = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Libero", "appearance.txt");

    private readonly bool persist;
    public ThemeService() : this(true) { }

    public ThemeService(bool persist)
    {
        this.persist = persist;
        try { IsDarkMode = persist && File.Exists(file) && File.ReadAllText(file) == "dark"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        ApplyTheme();
    }

    public bool IsDarkMode { get; private set; }

    public void ToggleTheme()
    {
        IsDarkMode = !IsDarkMode;
        if (!persist) { ApplyTheme(); return; }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, IsDarkMode ? "dark" : "light");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Trace.TraceWarning("Cannot persist appearance.");
        }

        ApplyTheme();
    }

    private void ApplyTheme()
    {
        var palette = new PaletteHelper();
        var theme = palette.GetTheme();
        theme.SetBaseTheme(IsDarkMode ? BaseTheme.Dark : BaseTheme.Light);
        theme.SetPrimaryColor(IsDarkMode ? Color.FromRgb(231, 188, 134) : Color.FromRgb(104, 65, 43));
        theme.SetSecondaryColor(IsDarkMode ? Color.FromRgb(184, 207, 177) : Color.FromRgb(63, 102, 87));
        palette.SetTheme(theme);
        string themePath = IsDarkMode
            ? "Themes/DarkTheme.xaml"
            : "Themes/LightTheme.xaml";

        var newTheme = new ResourceDictionary
        {
            Source = new Uri("/Libero;component/" + themePath, UriKind.Relative)
        };

        var dictionaries =
            Application.Current.Resources.MergedDictionaries;

        var oldTheme = dictionaries.FirstOrDefault(d =>
            d.Source != null &&
            (d.Source.OriginalString.EndsWith(
                "LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.EndsWith(
                "DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        if (oldTheme != null)
        {
            int index = dictionaries.IndexOf(oldTheme);
            dictionaries[index] = newTheme;
        }
        else
        {
            dictionaries.Add(newTheme);
        }
    }
}
