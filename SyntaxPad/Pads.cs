using System.Runtime.InteropServices;
using HidSharp;

namespace SyntaxPad;

public enum Kind { DualShock4, DualSense, Xbox }

public record PadSource(string Name, Kind Kind, HidDevice? Hid, uint Slot);

public struct Raw
{
    public float Lx, Ly, Rx, Ry;   // -1..1, Y nach oben positiv
    public byte Lt, Rt;
    public ushort Buttons;         // XInput-Bits
}

public static class XInput
{
    [StructLayout(LayoutKind.Sequential)]
    public struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte Lt, Rt;
        public short Lx, Ly, Rx, Ry;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    public static extern uint GetState(uint index, out State state);
}

public static class Pads
{
    const ushort Up = 1, Down = 2, Left = 4, Right = 8, Start = 0x10, Back = 0x20, L3 = 0x40, R3 = 0x80,
                 Lb = 0x100, Rb = 0x200, Guide = 0x400, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000;

    static readonly ushort[] Dpad = { Up, Up | Right, Right, Down | Right, Down, Down | Left, Left, Up | Left };

    static readonly (int Pid, Kind Kind, string Name)[] Sony =
    {
        (0x05C4, Kind.DualShock4, "DualShock 4"),
        (0x09CC, Kind.DualShock4, "DualShock 4"),
        (0x0CE6, Kind.DualSense, "DualSense"),
        (0x0DF2, Kind.DualSense, "DualSense Edge"),
    };

    /// <summary>Alle gefundenen Controller. Sony nur per USB (64-Byte-Report), Xbox über XInput-Slots.</summary>
    public static List<PadSource> Find()
    {
        var list = new List<PadSource>();
        foreach (var d in DeviceList.Local.GetHidDevices(0x054C))
        {
            var m = Sony.FirstOrDefault(s => s.Pid == d.ProductID);
            if (m.Name == null) continue;
            int len;
            try { len = d.GetMaxInputReportLength(); } catch { continue; }
            if (len == 64) list.Add(new PadSource($"{m.Name} (USB)", m.Kind, d, 0));
        }
        for (uint i = 0; i < 4; i++)
            if (XInput.GetState(i, out _) == 0) list.Add(new PadSource($"Xbox-Controller, Slot {i + 1}", Kind.Xbox, null, i));
        return list;
    }

    static float Axis(byte v) => (v - 127.5f) / 127.5f;

    /// <summary>Wandelt einen 64-Byte-USB-Report (Report-ID 1) in Raw. False bei fremdem Report.</summary>
    public static bool Parse(byte[] b, int n, Kind kind, out Raw r)
    {
        r = default;
        if (n < 11 || b[0] != 1) return false;
        r.Lx = Axis(b[1]); r.Ly = -Axis(b[2]); r.Rx = Axis(b[3]); r.Ry = -Axis(b[4]);
        byte face, sh, ps;
        if (kind == Kind.DualShock4) { face = b[5]; sh = b[6]; ps = (byte)(b[7] & 1); r.Lt = b[8]; r.Rt = b[9]; }
        else { face = b[8]; sh = b[9]; ps = (byte)(b[10] & 1); r.Lt = b[5]; r.Rt = b[6]; }

        int dp = face & 0x0F;
        ushort btn = dp < 8 ? Dpad[dp] : (ushort)0;
        if ((face & 0x10) != 0) btn |= X;   // Quadrat
        if ((face & 0x20) != 0) btn |= A;   // Kreuz
        if ((face & 0x40) != 0) btn |= B;   // Kreis
        if ((face & 0x80) != 0) btn |= Y;   // Dreieck
        if ((sh & 0x01) != 0) btn |= Lb;
        if ((sh & 0x02) != 0) btn |= Rb;
        if ((sh & 0x10) != 0) btn |= Back;  // Share / Create
        if ((sh & 0x20) != 0) btn |= Start; // Options
        if ((sh & 0x40) != 0) btn |= L3;
        if ((sh & 0x80) != 0) btn |= R3;
        if (ps != 0) btn |= Guide;
        r.Buttons = btn;
        return true;
    }
}
