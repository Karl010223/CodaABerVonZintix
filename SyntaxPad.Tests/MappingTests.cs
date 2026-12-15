using System.Text.Json;
using SyntaxPad.Core;
using Xunit;

public class MappingTests
{
    [Fact]
    public void UnmappedButtonsPassThrough()
    {
        var r = Remap.Apply(Buttons.Bit("A"), new Dictionary<string, string>(), 0);
        Assert.Equal(Buttons.Bit("A"), r.Buttons);
        Assert.Empty(r.Keys);
    }

    [Fact]
    public void RemapToButtonKeyAndNone()
    {
        var map = new Dictionary<string, string> { ["A"] = "B", ["X"] = "Key:F", ["Y"] = "None" };
        var r = Remap.Apply((ushort)(Buttons.Bit("A") | Buttons.Bit("X") | Buttons.Bit("Y")), map, 0);
        Assert.Equal(Buttons.Bit("B"), r.Buttons);
        Assert.Contains("F", r.Keys);
    }

    [Fact]
    public void BlockedTriggerButtonIsNotForwarded() =>
        Assert.Equal(0, Remap.Apply(Buttons.Bit("Y"), new Dictionary<string, string>(), Buttons.Bit("Y")).Buttons);

    [Fact]
    public void TriggerZonesSplitAtBoundary()
    {
        var z = new TriggerZone
        {
            Enabled = true, Boundary = 0.5f,
            Light = new ZoneAction { Mode = ZoneMode.Normal },
            Deep = new ZoneAction { Mode = ZoneMode.Button, Target = "A" },
        };
        Assert.Equal(((byte)100, (string?)null), TriggerMath.Apply(100, z));
        Assert.Equal(((byte)0, (string?)"A"), TriggerMath.Apply(200, z));
        Assert.Equal(((byte)0, (string?)null), TriggerMath.Apply(0, z));
    }

    [Fact]
    public void MacroParsesAndRejectsBadLines()
    {
        var ok = MacroParser.Parse("# Test\nButton Y 40\nWait 30\nKey F 20\nMouse Left 10");
        Assert.Null(ok.Error);
        Assert.Equal(4, ok.Steps!.Count);
        Assert.NotNull(MacroParser.Parse("Button Q 40").Error);
        Assert.NotNull(MacroParser.Parse("Wait 0").Error);
        Assert.NotNull(MacroParser.Parse("Dance").Error);
    }

    [Fact]
    public void ProfileRoundTripKeepsMacroSteps()
    {
        var p = new Profile();
        p.Macros.Add(new Macro { Name = "t", Trigger = "Y", Script = "Button A 10\nWait 5" });
        var back = JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p))!;
        Assert.Equal(2, back.Macros[0].Steps.Count);
    }
}
