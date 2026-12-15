using System.IO;
using System.Net.Http;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using Nefarius.ViGEm.Client;

namespace SyntaxPad;

public static class Drivers
{
    // Alternative: hidusbfn.zip (laut Autor die Variante ohne System-Patch für Full-Speed-Geräte, nicht von mir geprüft)
    const string HidUsbFZip = "https://github.com/LordOfMice/hidusbf/raw/master/hidusbf.zip";
    public const string ViGEmUrl = "https://github.com/nefarius/ViGEmBus/releases";
    public const string HidHideUrl = "https://github.com/nefarius/HidHide/releases";

    public static bool ViGEmAvailable()
    {
        try { using var c = new ViGEmClient(); return true; }
        catch { return false; }
    }

    public static void Open(string url) =>
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    /// <summary>Lädt HidUsbF, entpackt es und startet SETUP.EXE als Admin. Gibt den SHA256 des Downloads zurück.</summary>
    public static async Task<string> InstallHidUsbF()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SyntaxPad");
        var data = await http.GetByteArrayAsync(HidUsbFZip);
        var dir = Path.Combine(Path.GetTempPath(), "hidusbf");
        using (var ms = new MemoryStream(data)) new ZipArchive(ms).ExtractToDirectory(dir, true);
        var setup = Directory.EnumerateFiles(dir, "setup.exe", SearchOption.AllDirectories).FirstOrDefault()
            ?? throw new FileNotFoundException("SETUP.EXE nicht im Download gefunden: " + dir);
        Process.Start(new ProcessStartInfo(setup)
        {
            UseShellExecute = true,
            Verb = "runas",
            WorkingDirectory = Path.GetDirectoryName(setup)!,
        });
        return Convert.ToHexString(SHA256.HashData(data));
    }
}
