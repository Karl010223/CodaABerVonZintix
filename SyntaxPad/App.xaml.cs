using System.Windows;

namespace SyntaxPad;

public partial class App : Application
{
    public App()
    {
        // Unerwartete Fehler zeigen statt das Fenster still zu schließen.
        DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "Syntax", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        };
    }
}
