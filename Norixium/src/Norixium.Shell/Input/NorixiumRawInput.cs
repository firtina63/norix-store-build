using System;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using Norixium.Abstractions.Systems;

namespace Norixium.Shell.Input;

public sealed class NorixiumRawInput : INorixiumInputState
{
    private readonly bool[] _curr = new bool[256];
    private readonly bool[] _prev = new bool[256];
    private readonly Dictionary<string, int[]> _actionBindings = new(StringComparer.OrdinalIgnoreCase);
    private nint _hwnd;
    private int _rawX, _rawY, _wheel;

    public bool PointerLocked { get; private set; }
    public float MouseDeltaX { get; private set; }
    public float MouseDeltaY { get; private set; }
    public int MouseWheelDelta { get; private set; }

    public void BindAction(string actionName, params int[] virtualKeys) => _actionBindings[actionName] = virtualKeys;

    public bool IsKeyDown(int vk) => (uint)vk < 256 && _curr[vk];
    public bool IsKeyPressed(int vk) => (uint)vk < 256 && _curr[vk] && !_prev[vk];
    public bool IsKeyReleased(int vk) => (uint)vk < 256 && !_curr[vk] && _prev[vk];

    public bool IsActionDown(string actionName)
    {
        if (!_actionBindings.TryGetValue(actionName, out var keys)) return false;
        for (int i = 0; i < keys.Length; i++) if (IsKeyDown(keys[i])) return true;
        return false;
    }

    public bool IsActionPressed(string actionName)
    {
        if (!_actionBindings.TryGetValue(actionName, out var keys)) return false;
        for (int i = 0; i < keys.Length; i++) if (IsKeyPressed(keys[i])) return true;
        return false;
    }

    public void BindWindow(nint hwnd)
    {
        _hwnd = hwnd;
        var rid = new RAWINPUTDEVICE { usUsagePage = 0x01, usUsage = 0x02, dwFlags = 0, hwndTarget = hwnd };
        RegisterRawInputDevices(ref rid, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());
    }

    public void HandleWmInput(nint lParam)
    {
        uint size = 0, hdrSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
        GetRawInputData(lParam, 0x10000003u, 0, ref size, hdrSize);
        if (size == 0 || size > 256) return;
        nint buf = Marshal.AllocHGlobal((int)size);
        try
        {
            if (GetRawInputData(lParam, 0x10000003u, buf, ref size, hdrSize) == size)
            {
                var h = Marshal.PtrToStructure<RAWINPUTHEADER>(buf);
                if (h.dwType == 0)
                {
                    var m = Marshal.PtrToStructure<RAWMOUSE>(buf + (int)hdrSize);
                    if ((m.usFlags & 1) == 0) { Interlocked.Add(ref _rawX, m.lLastX); Interlocked.Add(ref _rawY, m.lLastY); }
                }
            }
        }
        finally { Marshal.FreeHGlobal(buf); }
    }

    public void PushWheel(int delta) => Interlocked.Add(ref _wheel, delta);

    public void SetPointerLock(bool locked)
    {
        if (PointerLocked == locked) return;
        PointerLocked = locked;
        if (locked && _hwnd != 0 && GetClientRect(_hwnd, out RECT rc))
        {
            var tl = new POINT { X = rc.Left, Y = rc.Top }; var br = new POINT { X = rc.Right, Y = rc.Bottom };
            ClientToScreen(_hwnd, ref tl); ClientToScreen(_hwnd, ref br);
            var clip = new RECT { Left = tl.X, Top = tl.Y, Right = br.X, Bottom = br.Y };
            ClipCursor(ref clip); SetCursorPos((tl.X + br.X) / 2, (tl.Y + br.Y) / 2);
            while (ShowCursor(false) >= 0) { }
        }
        else { ClipCursor(0); while (ShowCursor(true) < 0) { } }
        Interlocked.Exchange(ref _rawX, 0); Interlocked.Exchange(ref _rawY, 0);
    }

    public void BeginFrame(bool focused)
    {
        Array.Copy(_curr, _prev, 256);
        if (focused) { for (int i = 1; i < 256; i++) _curr[i] = (GetAsyncKeyState(i) & 0x8000) != 0; }
        else { Array.Clear(_curr); if (PointerLocked) SetPointerLock(false); }
        MouseDeltaX = PointerLocked ? Interlocked.Exchange(ref _rawX, 0) : 0f;
        MouseDeltaY = PointerLocked ? Interlocked.Exchange(ref _rawY, 0) : 0f;
        MouseWheelDelta = Interlocked.Exchange(ref _wheel, 0);
    }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct RAWINPUTDEVICE { public ushort usUsagePage, usUsage; public uint dwFlags; public nint hwndTarget; }
    [StructLayout(LayoutKind.Sequential)] private struct RAWINPUTHEADER { public uint dwType, dwSize; public nint hDevice, wParam; }
    [StructLayout(LayoutKind.Explicit)] private struct RAWMOUSE { [FieldOffset(0)] public ushort usFlags; [FieldOffset(12)] public int lLastX; [FieldOffset(16)] public int lLastY; }
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(ref RAWINPUTDEVICE d, uint n, uint sz);
    [DllImport("user32.dll")] private static extern uint GetRawInputData(nint h, uint cmd, nint d, ref uint sz, uint hdrSz);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern int ShowCursor(bool show);
    [DllImport("user32.dll")] private static extern bool ClipCursor(ref RECT rc);
    [DllImport("user32.dll")] private static extern bool ClipCursor(nint rc);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint h, out RECT rc);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint h, ref POINT p);
}
