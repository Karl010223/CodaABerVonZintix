using System.Runtime.InteropServices;
using System.Windows.Input;

namespace SyntaxPad;

/// <summary>Sendet Tastatur- und Mausereignisse über SendInput (normale Windows-Eingabe, keine Treiber-Tricks).</summary>
public static class Injector
{
    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int Dx, Dy; public uint Data, Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Sequential)]
    struct KeyInput { public ushort Vk, Scan; public uint Flags, Time; public IntPtr Extra; }

    [StructLayout(LayoutKind.Explicit)]
    struct Union { [FieldOffset(0)] public MouseInput Mi; [FieldOffset(0)] public KeyInput Ki; }

    [StructLayout(LayoutKind.Sequential)]
    struct Input { public uint Type; public Union U; }

    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, Input[] inputs, int size);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);

    const uint KeyUp = 2, Scancode = 8, Extended = 1;

    static readonly HashSet<Key> ExtendedKeys = new()
    {
        Key.Up, Key.Down, Key.Left, Key.Right, Key.Insert, Key.Delete, Key.Home, Key.End, Key.PageUp, Key.Next,
        Key.RightCtrl, Key.RightAlt, Key.Divide,
    };

    static bool TryKey(string name, out Key key) =>
        Enum.TryParse(name, true, out key) && !int.TryParse(name, out _) && key != Key.None && KeyInterop.VirtualKeyFromKey(key) != 0;

    public static bool IsKey(string name) => TryKey(name, out _);

    public static void SendKey(string name, bool down)
    {
        if (!TryKey(name, out var k)) return;
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(k);
        uint flags = Scancode | (down ? 0u : KeyUp) | (ExtendedKeys.Contains(k) ? Extended : 0u);
        Send(new Input { Type = 1, U = new Union { Ki = new KeyInput { Vk = 0, Scan = (ushort)MapVirtualKey(vk, 0), Flags = flags } } });
    }

    public static void Mouse(string button, bool down)
    {
        uint flags = (button, down) switch
        {
            ("left", true) => 0x02u, ("left", false) => 0x04u,
            ("right", true) => 0x08u, ("right", false) => 0x10u,
            ("middle", true) => 0x20u, ("middle", false) => 0x40u,
            _ => 0u,
        };
        if (flags != 0) Send(new Input { Type = 0, U = new Union { Mi = new MouseInput { Flags = flags } } });
    }

    static void Send(Input i) => SendInput(1, new[] { i }, Marshal.SizeOf<Input>());
}
