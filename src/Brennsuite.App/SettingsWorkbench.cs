using System.Windows;
using System.Windows.Controls;
using Brennsuite.Core;

namespace Brennsuite.App;

public sealed partial class MainWindow
{
    private void ShowSettings()
    {
        var dialog = CreateSettingsDialog(); dialog.ShowDialog();
    }

    private Window CreateSettingsDialog(Action<UserSettings>? persist = null)
    {
        var dialog = new Window
        {
            Title = "FilmDisk – Einstellungen", Width = 430, Height = 290, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = B("#101722"), Foreground = B("#E5EDF4"), FontFamily = FontFamily, FontSize = FontSize, ShowInTaskbar = false
        };
        if (IsVisible) dialog.Owner = this;
        foreach (var type in new[] { typeof(Button), typeof(ComboBox), typeof(TextBox), typeof(CheckBox), typeof(TabItem) })
            if (Resources[type] is Style style) dialog.Resources[type] = style;
        var panel = new StackPanel(); dialog.Content = new Border { Background = dialog.Background, Padding = new Thickness(22), Child = panel };
        panel.Children.Add(Heading("Einstellungen", "Die Oberfläche passt sich sofort an deine Auswahl an."));
        Choice(panel, "Oberfläche", new[] { new Option("Nachtblau · gebürstet", "NightBlue"), new Option("Silber · gebürstet", "Silver"), new Option("Schwarz · gebürstet", "Black") }, _userSettings.SurfaceTheme, value =>
        {
            var previous = _userSettings.SurfaceTheme;
            try
            {
                _userSettings.SurfaceTheme = (string)value; (persist ?? UserSettingsStore.Save)(_userSettings);
                MetalTheme.Apply(this, _userSettings.SurfaceTheme); MetalTheme.Apply(dialog, _userSettings.SurfaceTheme);
            }
            catch (Exception ex) { _userSettings.SurfaceTheme = previous; MessageBox.Show(dialog, "Die Einstellung konnte nicht gespeichert werden.\n" + ex.Message, "Einstellungen", MessageBoxButton.OK, MessageBoxImage.Error); }
        });
        var close = new Button { Content = "Schließen", HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 100, Margin = new Thickness(0, 14, 0, 0), IsCancel = true };
        close.Click += (_, _) => dialog.Close(); panel.Children.Add(close); MetalTheme.Apply(dialog, _userSettings.SurfaceTheme); return dialog;
    }
}
