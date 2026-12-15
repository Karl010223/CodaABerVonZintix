using System.Runtime.InteropServices;
using System.Windows;

namespace SyntaxPad;

public partial class App : Application
{
    [StructLayout(LayoutKind.Sequential)]
    struct ThrottleState { public uint Version, ControlMask, StateMask; }

    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern bool SetProcessInformation(IntPtr h, int cls, ref ThrottleState s, int size);

    public App()
    {
        // Windows 11 drosselt sonst Programme ohne sichtbares Fenster (Energiesparmodus, grobe Timer): würde die Abfragerate drücken.
        var st = new ThrottleState { Version = 1, ControlMask = 0x1 | 0x4, StateMask = 0 };
        SetProcessInformation(GetCurrentProcess(), 4, ref st, Marshal.SizeOf<ThrottleState>());

        // Unerwartete Fehler zeigen statt das Fenster still zu schließen.
        DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "Syntax", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        };
    }
}
