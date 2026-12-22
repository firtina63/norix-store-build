using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Norixium.Abstractions.Rhi;
using Norixium.RHI.OpenGL;
using Norixium.Shell.Input;

namespace Norixium.Shell.Host;

public sealed class NorixiumViewportHost : HwndHost
{
    private const string ClassName = "NorixiumV1NativeHostWnd";
    private static bool _registered;
    private static readonly WndProcDelegate _proc = StaticWndProc;
    private static readonly ConcurrentDictionary<nint, NorixiumViewportHost> _map = new();

    private nint _hwnd;
    private OpenGlRhiDevice? _rhi;

    public int MsaaSamples { get; init; } = 4;
    public bool EnableGpuDebug { get; init; }
    public bool EnableVSync { get; init; } = true;
    public Action<string>? GpuDebugSink { get; init; }
    public NorixiumRawInput Input { get; } = new();
    public INorixiumRhiDevice? RhiDevice => _rhi;

    public event Action<INorixiumRhiDevice>? RhiReady;
    public event Action<INorixiumRhiDevice>? FrameTick;
    public event Action<int, int>? Resized;
    public event Action? LeftClicked;
    public event Action? RightClicked;

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        RegisterClass();
        _hwnd = CreateWindowExW(0, ClassName, "NorixiumViewport", 0x56000000u, 0, 0, 640, 360, hwndParent.Handle, 0, GetModuleHandleW(null), 0);
        _map[_hwnd] = this;

        var ctx = new OpenGlContext(_hwnd, hwndParent.Handle, MsaaSamples, EnableGpuDebug, EnableVSync);
        _rhi = new OpenGlRhiDevice(ctx, GpuDebugSink);
        Input.BindWindow(_hwnd);

        UpdateSize();
        RhiReady?.Invoke(_rhi);
        CompositionTarget.Rendering += OnRender;
        return new HandleRef(this, _hwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        CompositionTarget.Rendering -= OnRender;
        Input.SetPointerLock(false);
        if (_hwnd != 0) _map.TryRemove(_hwnd, out _);
        _rhi?.Dispose(); _rhi = null;
        if (_hwnd != 0) { DestroyWindow(_hwnd); _hwnd = 0; }
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo) { base.OnRenderSizeChanged(sizeInfo); UpdateSize(); }

    private void UpdateSize()
    {
        if (_rhi is null || _hwnd == 0) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        int w = Math.Max(1, (int)Math.Round(ActualWidth * dpi.DpiScaleX));
        int h = Math.Max(1, (int)Math.Round(ActualHeight * dpi.DpiScaleY));
        _rhi.ResizeBackbuffer(w, h);
        Resized?.Invoke(w, h);
    }

    private void OnRender(object? sender, EventArgs e)
    {
        if (_rhi is null || !IsVisible) return;
        _rhi.MakeCurrent();
        FrameTick?.Invoke(_rhi);
        _rhi.Present();
    }

    private static void RegisterClass()
    {
        if (_registered) return;
        var wc = new WNDCLASSEXW { cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(), style = 0x0020u, lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_proc), hInstance = GetModuleHandleW(null), lpszClassName = ClassName };
        RegisterClassExW(ref wc); _registered = true;
    }

    private static nint StaticWndProc(nint hwnd, uint msg, nint wParam, nint lParam)
    {
        if (_map.TryGetValue(hwnd, out var host))
        {
            switch (msg)
            {
                case 0x00FF: host.Input.HandleWmInput(lParam); break;
                case 0x0201: SetFocus(hwnd); host.LeftClicked?.Invoke(); break;
                case 0x0204: host.RightClicked?.Invoke(); break;
                case 0x020A: host.Input.PushWheel((short)((wParam.ToInt64() >> 16) & 0xFFFF)); break;
            }
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private delegate nint WndProcDelegate(nint hwnd, uint msg, nint wParam, nint lParam);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct WNDCLASSEXW { public uint cbSize, style; public nint lpfnWndProc; public int cbClsExtra, cbWndExtra; public nint hInstance, hIcon, hCursor, hbrBackground; public string? lpszMenuName; public string lpszClassName; public nint hIconSm; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int h, nint p, nint m, nint i, nint pr);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] private static extern nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] private static extern nint SetFocus(nint h);
}

public sealed class NorixiumOverlayHost : Window
{
    private readonly Window _owner; private readonly FrameworkElement _target; private bool _clickThrough;
    public bool IsClickThrough { get => _clickThrough; set { if (_clickThrough != value) { _clickThrough = value; ApplyStyle(); } } }

    public NorixiumOverlayHost(Window owner, FrameworkElement target)
    {
        _owner = owner; _target = target;
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Owner = owner;
        SourceInitialized += (_, _) => ApplyStyle();
        _owner.LocationChanged += (_, _) => SyncBounds(); _owner.SizeChanged += (_, _) => SyncBounds();
        _owner.StateChanged += (_, _) => { if (_owner.WindowState == WindowState.Minimized) Hide(); else { Show(); SyncBounds(); } };
        _owner.Closed += (_, _) => Close();
        _target.SizeChanged += (_, _) => SyncBounds(); _target.LayoutUpdated += (_, _) => SyncBounds();
    }

    public void AttachAndShow() { SyncBounds(); if (!IsVisible && _owner.WindowState != WindowState.Minimized) Show(); }

    public void SyncBounds()
    {
        if (!_owner.IsVisible || !_target.IsVisible || _target.ActualWidth <= 1 || _target.ActualHeight <= 1) return;
        try
        {
            var src = PresentationSource.FromVisual(_target); if (src?.CompositionTarget is null) return;
            var tl = src.CompositionTarget.TransformFromDevice.Transform(_target.PointToScreen(new Point(0, 0)));
            if (Math.Abs(Left - tl.X) > 0.5) Left = tl.X; if (Math.Abs(Top - tl.Y) > 0.5) Top = tl.Y;
            if (Math.Abs(Width - _target.ActualWidth) > 0.5) Width = _target.ActualWidth; if (Math.Abs(Height - _target.ActualHeight) > 0.5) Height = _target.ActualHeight;
        }
        catch { }
    }

    private void ApplyStyle()
    {
        var hwnd = new WindowInteropHelper(this).Handle; if (hwnd == 0) return;
        long ex = (IntPtr.Size == 8 ? GetWindowLongPtrW(hwnd, -20) : GetWindowLongW(hwnd, -20)).ToInt64() | 0x80L;
        ex = _clickThrough ? (ex | 0x20L) : (ex & ~0x20L);
        if (IntPtr.Size == 8) SetWindowLongPtrW(hwnd, -20, (nint)ex); else SetWindowLongW(hwnd, -20, (nint)ex);
    }

    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint h, int i);
    [DllImport("user32.dll")] private static extern nint SetWindowLongPtrW(nint h, int i, nint v);
    [DllImport("user32.dll")] private static extern nint GetWindowLongW(nint h, int i);
    [DllImport("user32.dll")] private static extern nint SetWindowLongW(nint h, int i, nint v);
}

public enum SystemBackdropKind { None = 1, Mica = 2, Acrylic = 3, Tabbed = 4 }

public class NorixiumShellWindow : Window
{
    private WindowStyle _st = WindowStyle.SingleBorderWindow; private WindowState _ws = WindowState.Normal; private ResizeMode _rm = ResizeMode.CanResize;
    public bool IsFullscreen { get; private set; }
    public SystemBackdropKind SystemBackdrop { get; set; } = SystemBackdropKind.None;

    public NorixiumShellWindow()
    {
        Background = new SolidColorBrush(Color.FromRgb(14, 16, 24)); Foreground = Brushes.White; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle; if (hwnd == 0) return;
            int dark = 1; DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            if (SystemBackdrop != SystemBackdropKind.None) { int b = (int)SystemBackdrop; DwmSetWindowAttribute(hwnd, 38, ref b, sizeof(int)); }
        };
        KeyDown += (_, e) => { if (e.Key == Key.F11) { ToggleFullscreen(); e.Handled = true; } };
    }

    public void ToggleFullscreen()
    {
        if (!IsFullscreen) { _st = WindowStyle; _ws = WindowState; _rm = ResizeMode; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; WindowState = WindowState.Maximized; IsFullscreen = true; }
        else { WindowStyle = _st; ResizeMode = _rm; WindowState = _ws; IsFullscreen = false; }
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int val, int size);
}

public sealed record ThemePalette(int Id, string Name, Color Surface, Color Panel, Color Accent, Color TextPrimary, Color TextSecondary, Color Border);

public sealed class NorixiumThemeManager
{
    public const int TotalThemeCount = 1304;
    private readonly ThemePalette[] _core =
    [
        new(0, "Norixium Obsidian", Color.FromRgb(14, 16, 24), Color.FromRgb(22, 26, 38), Color.FromRgb(68, 206, 255), Colors.White, Color.FromRgb(166, 178, 204), Color.FromRgb(44, 52, 74)),
        new(1, "Norixium Graphite", Color.FromRgb(24, 25, 29), Color.FromRgb(38, 40, 46), Color.FromRgb(86, 198, 108), Colors.White, Color.FromRgb(186, 190, 200), Color.FromRgb(74, 78, 88)),
        new(2, "Norixium Crimson", Color.FromRgb(20, 13, 18), Color.FromRgb(34, 21, 30), Color.FromRgb(232, 74, 110), Colors.White, Color.FromRgb(202, 178, 190), Color.FromRgb(80, 46, 66)),
        new(3, "Norixium Emerald", Color.FromRgb(12, 20, 18), Color.FromRgb(20, 34, 30), Color.FromRgb(66, 224, 152), Colors.White, Color.FromRgb(166, 204, 188), Color.FromRgb(40, 74, 62))
    ];

    private readonly List<ThemePalette> _custom = new();
    public int CustomThemeCount => _custom.Count;
    public int AvailableThemeCount => TotalThemeCount + _custom.Count;

    public ThemePalette Current { get; private set; }
    public event Action<ThemePalette>? ThemeChanged;
    public NorixiumThemeManager() => Current = _core[0];

    public int RegisterCustomTheme(ThemePalette palette)
    {
        int id = TotalThemeCount + _custom.Count;
        _custom.Add(palette with { Id = id });
        return id;
    }

    public ThemePalette GetTheme(int index)
    {
        int total = TotalThemeCount + _custom.Count;
        int i = ((index % total) + total) % total;
        if (i >= TotalThemeCount) return _custom[i - TotalThemeCount];
        if (i < _core.Length) return _core[i];
        double hue = (i * 137.508) % 360.0;
        return new(i, $"Norixium Spectrum #{i:D4}", Hsv(hue, 0.24, 0.09), Hsv(hue, 0.26, 0.14), Hsv(hue, 0.72, 0.95), Colors.White, Color.FromRgb(176, 184, 202), Hsv(hue, 0.35, 0.28));
    }

    public void ApplyTheme(int index, ResourceDictionary? target = null)
    {
        Current = GetTheme(index);
        if (target is not null)
        {
            target["NorixiumSurfaceBrush"] = new SolidColorBrush(Current.Surface);
            target["NorixiumPanelBrush"] = new SolidColorBrush(Current.Panel);
            target["NorixiumAccentBrush"] = new SolidColorBrush(Current.Accent);
            target["NorixiumTextPrimaryBrush"] = new SolidColorBrush(Current.TextPrimary);
            target["NorixiumTextSecondaryBrush"] = new SolidColorBrush(Current.TextSecondary);
            target["NorixiumBorderBrush"] = new SolidColorBrush(Current.Border);
        }
        ThemeChanged?.Invoke(Current);
    }

    private static Color Hsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs((h / 60.0) % 2 - 1)), m = v - c;
        (double r, double g, double b) = h switch { < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x), < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x) };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}
