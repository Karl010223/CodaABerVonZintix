using System.Globalization;

namespace SyntaxPad.Core;

public static class StickMath
{
    /// <summary>Kurve über t in [0,1]; (0,0) und (1,1) sind immer dabei, Zwischenpunkte werden linear verbunden.</summary>
    public static float Curve(IReadOnlyList<Pt> pts, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float px = 0f, py = 0f;
        foreach (var p in pts.OrderBy(p => p.X))
        {
            float x = Math.Clamp(p.X, 0f, 1f), y = Math.Clamp(p.Y, 0f, 1f);
            if (x <= px) continue;
            if (t <= x) return py + (y - py) * (t - px) / (x - px);
            px = x; py = y;
        }
        return px >= 1f ? py : py + (1f - py) * (t - px) / (1f - px);
    }

    /// <summary>Ausgabe für eine normierte Auslenkung t nach Kurve, Anti-Deadzone und Empfindlichkeit.</summary>
    public static float Response(StickSettings s, float t, bool ads)
    {
        if (t <= 0f) return 0f;
        float o = Curve(ads && s.UseAds ? s.AdsCurve : s.Curve, t);
        o = s.AntiDeadzone + o * (1f - s.AntiDeadzone);
        return Math.Clamp(o * s.Sensitivity, 0f, 1f);
    }

    /// <summary>Formt einen Stick (x,y in [-1,1]) radial: Deadzone, Maxzone, Kurve, Anti-Deadzone.</summary>
    public static (float X, float Y) Shape(float x, float y, StickSettings s, bool ads, bool circular)
    {
        float m = MathF.Sqrt(x * x + y * y);
        if (circular && m > 1f) { x /= m; y /= m; m = 1f; }
        if (m <= s.Deadzone || m == 0f) return (0f, 0f);
        float max = MathF.Max(s.MaxZone, s.Deadzone + 0.01f);
        float t = Math.Clamp((m - s.Deadzone) / (max - s.Deadzone), 0f, 1f);
        float o = Response(s, t, ads);
        return (x / m * o, y / m * o);
    }

    /// <summary>"0.2:0.1 0.5:0.4" -> Punkte. Trenner zwischen Punkten: Leerzeichen, Komma oder Semikolon. Null bei Fehler.</summary>
    public static List<Pt>? ParsePoints(string text)
    {
        var list = new List<Pt>();
        foreach (var part in text.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var xy = part.Split(':');
            if (xy.Length != 2
                || !float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                || !float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
                || x < 0 || x > 1 || y < 0 || y > 1) return null;
            list.Add(new Pt(x, y));
        }
        return list.Count <= 10 ? list : null; // Maximal 10 Punkte
    }

    public static string FormatPoints(IEnumerable<Pt> pts) =>
        string.Join(" ", pts.Select(p => $"{p.X.ToString(CultureInfo.InvariantCulture)}:{p.Y.ToString(CultureInfo.InvariantCulture)}"));
}
