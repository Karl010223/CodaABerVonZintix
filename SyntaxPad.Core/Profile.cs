namespace SyntaxPad.Core;

public class Pt
{
    public float X { get; set; }
    public float Y { get; set; }
    public Pt() { }
    public Pt(float x, float y) { X = x; Y = y; }
}

public class StickSettings
{
    public float Deadzone { get; set; } = 0.05f;
    public float MaxZone { get; set; } = 1f;
    public float AntiDeadzone { get; set; }
    public float Sensitivity { get; set; } = 1f;
    public List<Pt> Curve { get; set; } = new();
    public bool UseAds { get; set; }
    public List<Pt> AdsCurve { get; set; } = new();
}

public class Profile
{
    public string Name { get; set; } = "Standard";
    public StickSettings Left { get; set; } = new();
    public StickSettings Right { get; set; } = new();
    public bool ForceCircular { get; set; }
    public float AdsThreshold { get; set; } = 0.5f;
    public int PollHz { get; set; } = 1000;
}
