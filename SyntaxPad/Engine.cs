using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using HidSharp;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;
using SyntaxPad.Core;

namespace SyntaxPad;

public record Snapshot(double InHz, double OutHz, double MaxGapMs);

record struct Out(ushort B, byte Lt, byte Rt, short Lx, short Ly, short Rx, short Ry);

/// <summary>Liest den echten Controller, formt die Sticks und gibt sie an ein virtuelles Xbox-360-Pad aus.</summary>
public sealed class Engine : IDisposable
{
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);

    ViGEmClient? client;
    IXbox360Controller? pad;
    HidStream? stream;
    Thread? thread;
    volatile bool stop;
    Out last;
    ushort prevButtons;
    int macroBits;
    readonly HashSet<string> held = new(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<Macro> running = new();
    long lastIn, inCount, outCount, maxGapTicks, lastSnap = Stopwatch.GetTimestamp();

    public Profile Profile { get; set; } = new();
    /// <summary>Abfragerate für Xbox-Controller (XInput wird in dieser Frequenz abgefragt).</summary>
    public int PollHz { get; set; } = 1000;
    public bool Running => thread is { IsAlive: true };
    public PadSource? Source { get; private set; }
    /// <summary>Wird am Ende der Eingabe aufgerufen: null bei normalem Stopp, sonst eine Meldung.</summary>
    public event Action<string?>? Stopped;

    // Für die Live-Anzeige (UI liest nur).
    public volatile float RawLx, RawLy, RawRx, RawRy, OutLx, OutLy, OutRx, OutRy;

    public void Start(PadSource src)
    {
        if (Running) return;
        try { client ??= new ViGEmClient(); }
        catch (Exception) { throw new InvalidOperationException("ViGEmBus fehlt. Im Reiter „System“ installieren und die App neu starten."); }

        if (src.Kind != Kind.Xbox)
        {
            try { stream = src.Hid!.Open(); stream.ReadTimeout = 500; }
            catch (Exception e) { throw new InvalidOperationException("Controller lässt sich nicht öffnen (benutzt ihn ein anderes Programm, z. B. Steam oder DS4Windows?): " + e.Message); }
        }

        pad = client.CreateXbox360Controller();
        pad.AutoSubmitReport = false;
        pad.Connect();
        stop = false; last = default; lastIn = 0; prevButtons = 0; macroBits = 0; Source = src;
        thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "SyntaxPad" };
        thread.Start();
    }

    public void Stop()
    {
        stop = true;
        thread?.Join(1500);
        thread = null;
    }

    void Run()
    {
        string? msg = null;
        timeBeginPeriod(1);
        try
        {
            if (Source!.Kind == Kind.Xbox) RunXInput(Source.Slot); else RunHid(Source);
        }
        catch (Exception e) when (!stop)
        {
            msg = e is IOException or ObjectDisposedException ? null : "Fehler: " + e.Message;
        }
        finally
        {
            timeEndPeriod(1);
            foreach (var k in held) Injector.SendKey(k, false); // nichts hängen lassen
            held.Clear();
            try { pad?.Disconnect(); } catch { /* Bus schon weg */ }
            stream?.Dispose(); stream = null; pad = null;
        }
        Stopped?.Invoke(stop ? null : msg ?? "Controller getrennt. Kabel prüfen, dann „Controller neu suchen“.");
    }

    void RunHid(PadSource src)
    {
        var buf = new byte[src.Hid!.GetMaxInputReportLength()];
        while (!stop)
        {
            int n;
            try { n = stream!.Read(buf, 0, buf.Length); }
            catch (TimeoutException) { continue; }
            if (Pads.Parse(buf, n, src.Kind, out var raw)) Handle(raw);
        }
    }

    static float Norm(short v) => Math.Clamp(v / 32767f, -1f, 1f);

    void RunXInput(uint slot)
    {
        long next = Stopwatch.GetTimestamp();
        while (!stop)
        {
            if (XInput.GetState(slot, out var s) != 0) return; // Controller weg
            Handle(new Raw { Lx = Norm(s.Lx), Ly = Norm(s.Ly), Rx = Norm(s.Rx), Ry = Norm(s.Ry), Lt = s.Lt, Rt = s.Rt, Buttons = s.Buttons });

            next += Stopwatch.Frequency / Math.Max(1, PollHz);
            long now;
            while ((now = Stopwatch.GetTimestamp()) < next)
            {
                if (next - now > Stopwatch.Frequency / 500) Thread.Sleep(1); else Thread.SpinWait(30);
            }
            if (now - next > Stopwatch.Frequency / 10) next = now; // nicht endlos aufholen
        }
    }

    static short S(float v) => (short)Math.Clamp((int)MathF.Round(v * 32767f), -32768, 32767);

    void Handle(Raw r)
    {
        long t = Stopwatch.GetTimestamp();
        if (lastIn != 0)
        {
            long gap = t - lastIn;
            if (gap > Interlocked.Read(ref maxGapTicks)) Interlocked.Exchange(ref maxGapTicks, gap);
        }
        lastIn = t;
        Interlocked.Increment(ref inCount);

        var p = Profile;
        bool ads = r.Lt > p.AdsThreshold * 255f;
        var (lx, ly) = StickMath.Shape(r.Lx, r.Ly, p.Left, ads, p.ForceCircular);
        var (rx, ry) = StickMath.Shape(r.Rx, r.Ry, p.Right, ads, p.ForceCircular);
        RawLx = r.Lx; RawLy = r.Ly; RawRx = r.Rx; RawRy = r.Ry;
        OutLx = lx; OutLy = ly; OutRx = rx; OutRy = ry;

        // Makros starten bei frischem Tastendruck; die Auslöser-Taste wird (optional) nicht durchgereicht.
        ushort rising = (ushort)(r.Buttons & ~prevButtons), block = 0;
        prevButtons = r.Buttons;
        foreach (var m in p.Macros)
        {
            ushort bit = Buttons.Bit(m.Trigger);
            if (bit == 0 || m.Steps.Count == 0) continue;
            if (m.BlockTrigger) block |= bit;
            if ((rising & bit) != 0) StartMacro(m);
        }

        var mapped = Remap.Apply(r.Buttons, p.Remap, block);
        var keys = mapped.Keys;
        ushort buttons = mapped.Buttons;
        var (lt, tl) = TriggerMath.Apply(r.Lt, p.LeftTrigger);
        var (rt, tr) = TriggerMath.Apply(r.Rt, p.RightTrigger);
        buttons = AddTarget(tl, buttons, keys);
        buttons = AddTarget(tr, buttons, keys);
        buttons |= (ushort)macroBits;
        SyncKeys(keys);

        var o = new Out(buttons, lt, rt, S(lx), S(ly), S(rx), S(ry));
        if (o == last) return; // nur senden, wenn sich etwas ändert
        last = o;

        var g = pad!;
        g.SetAxisValue(Xbox360Axis.LeftThumbX, o.Lx);
        g.SetAxisValue(Xbox360Axis.LeftThumbY, o.Ly);
        g.SetAxisValue(Xbox360Axis.RightThumbX, o.Rx);
        g.SetAxisValue(Xbox360Axis.RightThumbY, o.Ry);
        g.SetSliderValue(Xbox360Slider.LeftTrigger, o.Lt);
        g.SetSliderValue(Xbox360Slider.RightTrigger, o.Rt);
        g.SetButtonsFull(o.B);
        g.SubmitReport();
        Interlocked.Increment(ref outCount);
    }


    static ushort AddTarget(string? target, ushort buttons, HashSet<string> keys)
    {
        if (target == null) return buttons;
        if (target.StartsWith("Key:", StringComparison.OrdinalIgnoreCase)) keys.Add(target[4..]);
        else buttons |= Buttons.Bit(target);
        return buttons;
    }

    void SyncKeys(HashSet<string> now)
    {
        foreach (var k in now) if (held.Add(k)) Injector.SendKey(k, true);
        foreach (var k in held.Where(k => !now.Contains(k)).ToList()) { held.Remove(k); Injector.SendKey(k, false); }
    }

    void StartMacro(Macro m)
    {
        lock (running) if (!running.Add(m)) return; // läuft schon
        Task.Run(() =>
        {
            try { foreach (var step in m.Steps) { if (stop) break; RunStep(step); } }
            finally { lock (running) running.Remove(m); }
        });
    }

    void RunStep(MacroStep s)
    {
        switch (s.Kind)
        {
            case StepKind.Button:
                int bit = Buttons.Bit(s.Target);
                Interlocked.Or(ref macroBits, bit); Thread.Sleep(s.Ms); Interlocked.And(ref macroBits, ~bit);
                break;
            case StepKind.Key:
                Injector.SendKey(s.Target, true); Thread.Sleep(s.Ms); Injector.SendKey(s.Target, false);
                break;
            case StepKind.Mouse:
                Injector.Mouse(s.Target, true); Thread.Sleep(s.Ms); Injector.Mouse(s.Target, false);
                break;
            default:
                Thread.Sleep(s.Ms);
                break;
        }
    }

    /// <summary>Raten seit dem letzten Aufruf.</summary>
    public Snapshot GetSnapshot()
    {
        long now = Stopwatch.GetTimestamp();
        double sec = (now - lastSnap) / (double)Stopwatch.Frequency;
        lastSnap = now;
        long i = Interlocked.Exchange(ref inCount, 0), o = Interlocked.Exchange(ref outCount, 0), g = Interlocked.Exchange(ref maxGapTicks, 0);
        return new Snapshot(sec > 0 ? i / sec : 0, sec > 0 ? o / sec : 0, g * 1000.0 / Stopwatch.Frequency);
    }

    public void Dispose()
    {
        Stop();
        client?.Dispose();
    }
}
