using System.Runtime.InteropServices;

namespace Norixium.RHI.OpenGL;

public sealed unsafe class OpenGlContext : IDisposable
{
    private nint _hwnd, _hdc, _hglrc;
    public nint WindowHandle => _hwnd;
    public bool VSyncEnabled { get; private set; }

    public OpenGlContext(nint targetHwnd, nint bootstrapParentHwnd, int msaaSamples = 4, bool enableDebug = false, bool enableVSync = true)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("WGL OpenGlContext requires Windows; use Norixium.Platform.OpenTK on Linux/macOS.");
        _hwnd = targetHwnd;
        Initialize(bootstrapParentHwnd, msaaSamples, enableDebug, enableVSync);
    }

    public void MakeCurrent() { if (_hdc != 0 && _hglrc != 0) NativeGL.wglMakeCurrent(_hdc, _hglrc); }
    public void Swap() { if (_hdc != 0) SwapBuffers(_hdc); }

    public void SetVSync(bool enabled)
    {
        VSyncEnabled = enabled;
        MakeCurrent();
        if (NativeGL.wglSwapIntervalEXT != null)
            NativeGL.wglSwapIntervalEXT(enabled ? 1 : 0);
    }

    private void Initialize(nint parentHwnd, int msaaSamples, bool enableDebug, bool enableVSync)
    {
        nint dummy = CreateWindowExW(0, "STATIC", "", 0x40000000u, 0, 0, 1, 1, parentHwnd, 0, GetModuleHandleW(null), 0);
        nint dummyDc = GetDC(dummy);
        var pfd = BasePfd();
        int dpf = ChoosePixelFormat(dummyDc, ref pfd);
        SetPixelFormat(dummyDc, dpf, ref pfd);
        nint dCtx = NativeGL.wglCreateContext(dummyDc);
        NativeGL.wglMakeCurrent(dummyDc, dCtx);
        NativeGL.LoadExtensions();

        var choosePfArb = NativeGL.wglChoosePixelFormatARB;
        var createCtxArb = NativeGL.wglCreateContextAttribsARB;

        NativeGL.wglMakeCurrent(0, 0);
        NativeGL.wglDeleteContext(dCtx);
        ReleaseDC(dummy, dummyDc);
        DestroyWindow(dummy);

        _hdc = GetDC(_hwnd);
        int pf = 0;
        if (choosePfArb != null && msaaSamples > 1)
        {
            int* attribs = stackalloc int[]
            {
                NativeGL.WGL_DRAW_TO_WINDOW_ARB, 1, NativeGL.WGL_SUPPORT_OPENGL_ARB, 1, NativeGL.WGL_DOUBLE_BUFFER_ARB, 1,
                NativeGL.WGL_PIXEL_TYPE_ARB, NativeGL.WGL_TYPE_RGBA_ARB, NativeGL.WGL_COLOR_BITS_ARB, 32,
                NativeGL.WGL_DEPTH_BITS_ARB, 24, NativeGL.WGL_STENCIL_BITS_ARB, 8,
                NativeGL.WGL_SAMPLE_BUFFERS_ARB, 1, NativeGL.WGL_SAMPLES_ARB, msaaSamples, 0
            };
            uint count = 0; int outPf = 0;
            if (choosePfArb(_hdc, attribs, null, 1, &outPf, &count) != 0 && count > 0) pf = outPf;
        }
        if (pf == 0) pf = ChoosePixelFormat(_hdc, ref pfd);
        if (pf == 0 || !SetPixelFormat(_hdc, pf, ref pfd)) throw new InvalidOperationException("Failed to set OpenGL pixel format.");

        if (createCtxArb != null)
        {
            (int Maj, int Min)[] versions = [(4, 6), (4, 5), (4, 3), (3, 3)];
            int flags = enableDebug ? NativeGL.WGL_CONTEXT_DEBUG_BIT_ARB : 0;
            int* ctxAttribs = stackalloc int[9];
            ctxAttribs[0] = NativeGL.WGL_CONTEXT_MAJOR_VERSION_ARB;
            ctxAttribs[2] = NativeGL.WGL_CONTEXT_MINOR_VERSION_ARB;
            ctxAttribs[4] = NativeGL.WGL_CONTEXT_PROFILE_MASK_ARB;
            ctxAttribs[5] = NativeGL.WGL_CONTEXT_CORE_PROFILE_BIT_ARB;
            ctxAttribs[6] = NativeGL.WGL_CONTEXT_FLAGS_ARB;
            ctxAttribs[7] = flags;
            ctxAttribs[8] = 0;

            foreach (var (maj, min) in versions)
            {
                ctxAttribs[1] = maj;
                ctxAttribs[3] = min;
                _hglrc = createCtxArb(_hdc, 0, ctxAttribs);
                if (_hglrc != 0) break;
            }
        }
        if (_hglrc == 0) _hglrc = NativeGL.wglCreateContext(_hdc);
        if (_hglrc == 0 || NativeGL.wglMakeCurrent(_hdc, _hglrc) == 0) throw new InvalidOperationException("Failed to activate OpenGL context.");

        NativeGL.LoadExtensions();
        SetVSync(enableVSync);
        if (msaaSamples > 1) NativeGL.glEnable(NativeGL.GL_MULTISAMPLE);
    }

    private static PIXELFORMATDESCRIPTOR BasePfd() => new()
    {
        nSize = (ushort)Marshal.SizeOf<PIXELFORMATDESCRIPTOR>(), nVersion = 1, dwFlags = 0x25u,
        cColorBits = 32, cDepthBits = 24, cStencilBits = 8
    };

    public void Dispose()
    {
        if (_hglrc != 0) { NativeGL.wglMakeCurrent(0, 0); NativeGL.wglDeleteContext(_hglrc); _hglrc = 0; }
        if (_hdc != 0 && _hwnd != 0) { ReleaseDC(_hwnd, _hdc); _hdc = 0; }
        _hwnd = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PIXELFORMATDESCRIPTOR
    {
        public ushort nSize, nVersion; public uint dwFlags;
        public byte iPixelType, cColorBits, cRedBits, cRedShift, cGreenBits, cGreenShift, cBlueBits, cBlueShift;
        public byte cAlphaBits, cAlphaShift, cAccumBits, cAccumRedBits, cAccumGreenBits, cAccumBlueBits, cAccumAlphaBits;
        public byte cDepthBits, cStencilBits, cAuxBuffers, iLayerType, bReserved;
        public uint dwLayerMask, dwVisibleMask, dwDamageMask;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern nint GetModuleHandleW(string? n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int h, nint p, nint m, nint i, nint pr);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] private static extern nint GetDC(nint h);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] private static extern int ChoosePixelFormat(nint dc, ref PIXELFORMATDESCRIPTOR p);
    [DllImport("gdi32.dll")] private static extern bool SetPixelFormat(nint dc, int f, ref PIXELFORMATDESCRIPTOR p);
    [DllImport("gdi32.dll")] private static extern bool SwapBuffers(nint dc);
}
