using System.Windows;

namespace Brennsuite.App;

public sealed class App : Application
{
    [STAThread]
    public static void Main()
    {
        var app = new App();
        app.DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "FilmDisk – Fehler", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        app.Run(new MainWindow());
    }
}
