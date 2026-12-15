using SyntaxPad.Core;
using Xunit;

public class StickMathTests
{
    [Fact]
    public void InsideDeadzoneIsZero() =>
        Assert.Equal((0f, 0f), StickMath.Shape(0.04f, 0f, new StickSettings { Deadzone = 0.05f }, false, false));

    [Fact]
    public void FullDeflectionIsOne()
    {
        var (x, y) = StickMath.Shape(1f, 0f, new StickSettings(), false, false);
        Assert.Equal(1f, x, 3);
        Assert.Equal(0f, y, 3);
    }

    [Fact]
    public void AntiDeadzoneLiftsSmallMovements()
    {
        var s = new StickSettings { Deadzone = 0.05f, AntiDeadzone = 0.2f };
        var (x, _) = StickMath.Shape(0.06f, 0f, s, false, false);
        Assert.True(x >= 0.2f);
    }

    [Fact]
    public void CurvePassesThroughCustomPoint() =>
        Assert.Equal(0.1f, StickMath.Curve(new[] { new Pt(0.5f, 0.1f) }, 0.5f), 3);

    [Fact]
    public void EmptyCurveIsLinear() =>
        Assert.Equal(0.5f, StickMath.Curve(Array.Empty<Pt>(), 0.5f), 3);

    [Fact]
    public void AdsCurveOnlyUsedWhenEnabled()
    {
        var s = new StickSettings { UseAds = true, AdsCurve = { new Pt(0.5f, 0.1f) } };
        Assert.Equal(0.1f, StickMath.Response(s, 0.5f, true), 3);
        Assert.Equal(0.5f, StickMath.Response(s, 0.5f, false), 3);
    }

    [Fact]
    public void ParsePointsRoundTripsAndRejectsGarbage()
    {
        var pts = StickMath.ParsePoints("0.2:0.1 0.5:0.4");
        Assert.NotNull(pts);
        Assert.Equal("0.2:0.1 0.5:0.4", StickMath.FormatPoints(pts!));
        Assert.Null(StickMath.ParsePoints("abc"));
        Assert.Null(StickMath.ParsePoints("1.5:0.2"));
    }
}
