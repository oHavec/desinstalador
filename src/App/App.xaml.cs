using System.Windows;

namespace Desinstalador;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, a) =>
        {
            MessageBox.Show("Algo deu errado: " + a.Exception.Message, "Desinstalador", MessageBoxButton.OK, MessageBoxImage.Warning);
            a.Handled = true;
        };
        base.OnStartup(e);
    }
}
