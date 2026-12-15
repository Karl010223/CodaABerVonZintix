using System.Text.Json.Serialization;

namespace SyntaxPad.Core;

public static class Buttons
{
    /// <summary>Xbox-360-Namen und XInput-Bits. PlayStation: Kreuz=A, Kreis=B, Quadrat=X, Dreieck=Y, L1/R1=LB/RB, Share=Back, Options=Start.</summary>
    public static readonly (string Name, ushort Bit)[] All =
    {
        ("Up", 0x0001), ("Down", 0x0002), ("Left", 0x0004), ("Right", 0x0008), ("Start", 0x0010), ("Back", 0x0020),
        ("L3", 0x0040), ("R3", 0x0080), ("LB", 0x0100), ("RB", 0x0200), ("Guide", 0x0400),
        ("A", 0x1000), ("B", 0x2000), ("X", 0x4000), ("Y", 0x8000),
    };

    /// <summary>Bit zum Namen, 0 bei unbekanntem Namen.</summary>
    public static ushort Bit(string? name) =>
        All.FirstOrDefault(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Bit;
}

public static class Remap
{
    public record struct Result(ushort Buttons, HashSet<string> Keys);

    /// <summary>Wendet die Umbelegung an. Ziel: Tastenname, "None" oder "Key:Name". blockMask sind Tasten, die gar nicht durchgereicht werden.</summary>
    public static Result Apply(ushort physical, IReadOnlyDictionary<string, string> map, ushort blockMask)
    {
        ushort buttons = 0;
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, bit) in Buttons.All)
        {
            if ((physical & bit) == 0 || (blockMask & bit) != 0) continue;
            var target = map.TryGetValue(name, out var t) && !string.IsNullOrWhiteSpace(t) ? t.Trim() : name;
            if (target.Equals("None", StringComparison.OrdinalIgnoreCase)) continue;
            if (target.StartsWith("Key:", StringComparison.OrdinalIgnoreCase)) keys.Add(target[4..]);
            else buttons |= Buttons.Bit(target);
        }
        return new Result(buttons, keys);
    }
}

public enum ZoneMode { Normal, Full, Button, Key }

public class ZoneAction
{
    public ZoneMode Mode { get; set; }
    public string Target { get; set; } = "";
}

public class TriggerZone
{
    public bool Enabled { get; set; }
    public float Boundary { get; set; } = 0.5f;
    public ZoneAction Light { get; set; } = new();
    public ZoneAction Deep { get; set; } = new();
}

public static class TriggerMath
{
    const float Rest = 0.04f; // darunter gilt der Trigger als losgelassen

    /// <summary>Ausgabewert des Triggers und optional ein Ziel ("A" oder "Key:F"), das in der Zone ausgelöst wird.</summary>
    public static (byte Value, string? Target) Apply(byte v, TriggerZone z)
    {
        if (!z.Enabled || v / 255f <= Rest) return (v, null);
        var a = v / 255f < z.Boundary ? z.Light : z.Deep;
        return a.Mode switch
        {
            ZoneMode.Full => ((byte)255, null),
            ZoneMode.Button => ((byte)0, a.Target),
            ZoneMode.Key => ((byte)0, "Key:" + a.Target),
            _ => (v, null),
        };
    }
}

public enum StepKind { Button, Key, Mouse, Wait }

public record MacroStep(StepKind Kind, string Target, int Ms);

public class Macro
{
    string script = "";
    public string Name { get; set; } = "Makro";
    /// <summary>Echte Controller-Taste, die das Makro auslöst (Xbox-Name).</summary>
    public string Trigger { get; set; } = "";
    public bool BlockTrigger { get; set; } = true;
    public string Script
    {
        get => script;
        set { script = value; Steps = MacroParser.Parse(value).Steps ?? new(); }
    }
    [JsonIgnore] public List<MacroStep> Steps { get; private set; } = new();
}

public static class MacroParser
{
    public const int MaxSteps = 500;

    /// <summary>Eine Zeile pro Schritt: "Button Y 40", "Key F 40", "Mouse Left 40", "Wait 30". '#' beginnt einen Kommentar.</summary>
    public static (List<MacroStep>? Steps, string? Error) Parse(string text)
    {
        var steps = new List<MacroStep>();
        int n = 0;
        foreach (var raw in text.Split('\n'))
        {
            n++;
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var t = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var kind = t[0].ToLowerInvariant();
            int ms;
            switch (kind)
            {
                case "wait":
                    if (t.Length != 2 || !Ms(t[1], out ms)) return (null, $"Zeile {n}: erwartet „Wait <ms>“.");
                    steps.Add(new MacroStep(StepKind.Wait, "", ms));
                    break;
                case "button":
                    if (t.Length != 3 || Buttons.Bit(t[1]) == 0 || !Ms(t[2], out ms)) return (null, $"Zeile {n}: erwartet „Button <Taste> <ms>“, z. B. Button Y 40.");
                    steps.Add(new MacroStep(StepKind.Button, t[1], ms));
                    break;
                case "key":
                    if (t.Length != 3 || !Ms(t[2], out ms)) return (null, $"Zeile {n}: erwartet „Key <Taste> <ms>“, z. B. Key F 40.");
                    steps.Add(new MacroStep(StepKind.Key, t[1], ms));
                    break;
                case "mouse":
                    if (t.Length != 3 || !new[] { "left", "right", "middle" }.Contains(t[1].ToLowerInvariant()) || !Ms(t[2], out ms))
                        return (null, $"Zeile {n}: erwartet „Mouse Left|Right|Middle <ms>“.");
                    steps.Add(new MacroStep(StepKind.Mouse, t[1].ToLowerInvariant(), ms));
                    break;
                default:
                    return (null, $"Zeile {n}: unbekannter Schritt „{t[0]}“.");
            }
            if (steps.Count > MaxSteps) return (null, $"Zu viele Schritte (max. {MaxSteps}).");
        }
        return (steps, null);
    }

    static bool Ms(string s, out int ms) => int.TryParse(s, out ms) && ms >= 1 && ms <= 60000;
}
