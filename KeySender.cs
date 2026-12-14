using System.Runtime.InteropServices;

namespace PasswordVault;

/// <summary>Types into whatever window has focus using SendInput (never touches the clipboard).</summary>
internal static class KeySender
{
    const uint InputKeyboard = 1, KeyUp = 0x0002, Unicode = 0x0004;
    const ushort VkControl = 0x11, VkA = 0x41;

    [StructLayout(LayoutKind.Sequential)]
    struct MouseInput { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    struct KeybdInput { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion { [FieldOffset(0)] public MouseInput mi; [FieldOffset(0)] public KeybdInput ki; }
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public uint type; public InputUnion u; }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint n, Input[] inputs, int size);

    static Input Key(ushort vk, ushort scan, uint flags) =>
        new() { type = InputKeyboard, u = new InputUnion { ki = new KeybdInput { wVk = vk, wScan = scan, dwFlags = flags } } };

    public static void TypeText(string text)
    {
        var list = new List<Input>(text.Length * 2);
        foreach (var ch in text)
        {
            list.Add(Key(0, ch, Unicode));
            list.Add(Key(0, ch, Unicode | KeyUp));
        }
        Send(list);
    }

    public static void Tab(bool shift)
    {
        const ushort VkTab = 0x09, VkShift = 0x10;
        var list = new List<Input>();
        if (shift) list.Add(Key(VkShift, 0, 0));
        list.Add(Key(VkTab, 0, 0)); list.Add(Key(VkTab, 0, KeyUp));
        if (shift) list.Add(Key(VkShift, 0, KeyUp));
        Send(list);
    }

    public static void SelectAll() =>
        Send([Key(VkControl, 0, 0), Key(VkA, 0, 0), Key(VkA, 0, KeyUp), Key(VkControl, 0, KeyUp)]);

    static void Send(List<Input> inputs) =>
        SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<Input>());
}
