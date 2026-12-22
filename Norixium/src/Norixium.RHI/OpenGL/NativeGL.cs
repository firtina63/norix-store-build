using System.Runtime.InteropServices;

namespace Norixium.RHI.OpenGL;

public static unsafe class NativeGL
{
    public const uint GL_COLOR_BUFFER_BIT = 0x00004000;
    public const uint GL_DEPTH_BUFFER_BIT = 0x00000100;
    public const uint GL_POINTS = 0x0000;
    public const uint GL_LINES = 0x0001;
    public const uint GL_TRIANGLES = 0x0004;

    public const uint GL_DEPTH_TEST = 0x0B71;
    public const uint GL_CULL_FACE = 0x0B44;
    public const uint GL_BLEND = 0x0BE2;
    public const uint GL_SCISSOR_TEST = 0x0C11;
    public const uint GL_MULTISAMPLE = 0x809D;
    public const uint GL_DEBUG_OUTPUT = 0x92E0;
    public const uint GL_DEBUG_OUTPUT_SYNCHRONOUS = 0x8242;
    public const uint GL_SRC_ALPHA = 0x0302;
    public const uint GL_ONE_MINUS_SRC_ALPHA = 0x0303;
    public const uint GL_ONE = 1;
    public const uint GL_FRONT = 0x0404;
    public const uint GL_BACK = 0x0405;
    public const uint GL_CCW = 0x0901;
    public const uint GL_ALWAYS = 0x0207;
    public const uint GL_LESS = 0x0201;
    public const uint GL_LEQUAL = 0x0203;
    public const uint GL_GREATER = 0x0204;
    public const uint GL_EQUAL = 0x0202;
    public const uint GL_FRONT_AND_BACK = 0x0408;
    public const uint GL_LINE = 0x1B01;
    public const uint GL_FILL = 0x1B02;

    public const uint GL_BYTE = 0x1400;
    public const uint GL_UNSIGNED_BYTE = 0x1401;
    public const uint GL_SHORT = 0x1402;
    public const uint GL_UNSIGNED_SHORT = 0x1403;
    public const uint GL_INT = 0x1404;
    public const uint GL_UNSIGNED_INT = 0x1405;
    public const uint GL_FLOAT = 0x1406;

    public const uint GL_ARRAY_BUFFER = 0x8892;
    public const uint GL_ELEMENT_ARRAY_BUFFER = 0x8893;
    public const uint GL_UNIFORM_BUFFER = 0x8A11;
    public const uint GL_SHADER_STORAGE_BUFFER = 0x90D2;
    public const uint GL_STATIC_DRAW = 0x88E4;
    public const uint GL_DYNAMIC_DRAW = 0x88E8;
    public const uint GL_STREAM_DRAW = 0x88E0;

    public const uint GL_FRAGMENT_SHADER = 0x8B30;
    public const uint GL_VERTEX_SHADER = 0x8B31;
    public const uint GL_GEOMETRY_SHADER = 0x8DD9;
    public const uint GL_COMPUTE_SHADER = 0x91B9;
    public const uint GL_NONE = 0;
    public const uint GL_COMPILE_STATUS = 0x8B81;
    public const uint GL_LINK_STATUS = 0x8B82;

    public const uint GL_TEXTURE_2D = 0x0DE1;
    public const uint GL_TEXTURE_2D_ARRAY = 0x8C1A;
    public const uint GL_TEXTURE0 = 0x84C0;
    public const uint GL_RGBA = 0x1908;
    public const uint GL_DEPTH_COMPONENT = 0x1902;
    public const uint GL_RGBA8 = 0x8058;
    public const uint GL_SRGB8_ALPHA8 = 0x8C43;
    public const uint GL_RGBA16F = 0x881A;
    public const uint GL_DEPTH_COMPONENT32F = 0x8CAC;
    public const uint GL_DEPTH24_STENCIL8 = 0x88F0;
    public const uint GL_TEXTURE_MIN_FILTER = 0x2801;
    public const uint GL_TEXTURE_MAG_FILTER = 0x2800;
    public const uint GL_TEXTURE_WRAP_S = 0x2802;
    public const uint GL_TEXTURE_WRAP_T = 0x2803;
    public const int  GL_NEAREST = 0x2600;
    public const int  GL_LINEAR = 0x2601;
    public const int  GL_NEAREST_MIPMAP_LINEAR = 0x2702;
    public const int  GL_LINEAR_MIPMAP_LINEAR = 0x2703;
    public const int  GL_CLAMP_TO_EDGE = 0x812F;
    public const int  GL_REPEAT = 0x2901;

    public const uint GL_FRAMEBUFFER = 0x8D40;
    public const uint GL_RENDERBUFFER = 0x8D41;
    public const uint GL_COLOR_ATTACHMENT0 = 0x8CE0;
    public const uint GL_DEPTH_ATTACHMENT = 0x8D00;
    public const uint GL_DEPTH_STENCIL_ATTACHMENT = 0x821A;
    public const uint GL_FRAMEBUFFER_COMPLETE = 0x8CD5;

    public const uint GL_VENDOR = 0x1F00;
    public const uint GL_RENDERER = 0x1F01;
    public const uint GL_VERSION = 0x1F02;
    public const uint GL_MAJOR_VERSION = 0x821B;
    public const uint GL_MINOR_VERSION = 0x821C;
    public const uint GL_MAX_TEXTURE_SIZE = 0x0D33;
    public const uint GL_MAX_ARRAY_TEXTURE_LAYERS = 0x88FF;
    public const uint GL_MAX_UNIFORM_BUFFER_BINDINGS = 0x8A2F;
    public const uint GL_MAX_COLOR_ATTACHMENTS = 0x8CDF;

    public const int WGL_CONTEXT_MAJOR_VERSION_ARB = 0x2091;
    public const int WGL_CONTEXT_MINOR_VERSION_ARB = 0x2092;
    public const int WGL_CONTEXT_FLAGS_ARB = 0x2094;
    public const int WGL_CONTEXT_DEBUG_BIT_ARB = 0x0001;
    public const int WGL_CONTEXT_PROFILE_MASK_ARB = 0x9126;
    public const int WGL_CONTEXT_CORE_PROFILE_BIT_ARB = 0x0001;
    public const int WGL_DRAW_TO_WINDOW_ARB = 0x2001;
    public const int WGL_SUPPORT_OPENGL_ARB = 0x2010;
    public const int WGL_DOUBLE_BUFFER_ARB = 0x2011;
    public const int WGL_PIXEL_TYPE_ARB = 0x2013;
    public const int WGL_TYPE_RGBA_ARB = 0x202B;
    public const int WGL_COLOR_BITS_ARB = 0x2014;
    public const int WGL_DEPTH_BITS_ARB = 0x2022;
    public const int WGL_STENCIL_BITS_ARB = 0x2023;
    public const int WGL_SAMPLE_BUFFERS_ARB = 0x2041;
    public const int WGL_SAMPLES_ARB = 0x2042;

    [DllImport("opengl32.dll")] public static extern nint wglCreateContext(nint hdc);
    [DllImport("opengl32.dll")] public static extern int wglDeleteContext(nint hglrc);
    [DllImport("opengl32.dll")] public static extern int wglMakeCurrent(nint hdc, nint hglrc);
    [DllImport("opengl32.dll", CharSet = CharSet.Ansi)] public static extern nint wglGetProcAddress(string lpszProc);

    [DllImport("opengl32.dll")] public static extern void glViewport(int x, int y, int width, int height);
    [DllImport("opengl32.dll")] public static extern void glScissor(int x, int y, int width, int height);
    [DllImport("opengl32.dll")] public static extern void glClearColor(float r, float g, float b, float a);
    [DllImport("opengl32.dll")] public static extern void glClear(uint mask);
    [DllImport("opengl32.dll")] public static extern void glEnable(uint cap);
    [DllImport("opengl32.dll")] public static extern void glDisable(uint cap);
    [DllImport("opengl32.dll")] public static extern void glDepthMask(byte flag);
    [DllImport("opengl32.dll")] public static extern void glDepthFunc(uint func);
    [DllImport("opengl32.dll")] public static extern void glCullFace(uint mode);
    [DllImport("opengl32.dll")] public static extern void glFrontFace(uint mode);
    [DllImport("opengl32.dll")] public static extern void glBlendFunc(uint sfactor, uint dfactor);
    [DllImport("opengl32.dll")] public static extern void glPolygonMode(uint face, uint mode);
    [DllImport("opengl32.dll")] public static extern void glDrawElements(uint mode, int count, uint type, void* indices);
    [DllImport("opengl32.dll")] public static extern void glDrawBuffer(uint mode);
    [DllImport("opengl32.dll")] public static extern void glReadBuffer(uint mode);
    [DllImport("opengl32.dll")] public static extern void glGenTextures(int n, uint* textures);
    [DllImport("opengl32.dll")] public static extern void glBindTexture(uint target, uint texture);
    [DllImport("opengl32.dll")] public static extern void glDeleteTextures(int n, uint* textures);
    [DllImport("opengl32.dll")] public static extern void glTexImage2D(uint target, int level, int internalformat, int width, int height, int border, uint format, uint type, void* pixels);
    [DllImport("opengl32.dll")] public static extern void glTexParameteri(uint target, uint pname, int param);
    [DllImport("opengl32.dll")] public static extern void glGetIntegerv(uint pname, int* data);
    [DllImport("opengl32.dll")] public static extern uint glGetError();
    [DllImport("opengl32.dll")] public static extern byte* glGetString(uint name);

    public static delegate* unmanaged[Stdcall]<nint, nint, int*, nint> wglCreateContextAttribsARB;
    public static delegate* unmanaged[Stdcall]<nint, int*, float*, uint, int*, uint*, int> wglChoosePixelFormatARB;
    public static delegate* unmanaged[Stdcall]<int, int> wglSwapIntervalEXT;

    public static delegate* unmanaged[Stdcall]<int, uint*, void> glGenVertexArrays;
    public static delegate* unmanaged[Stdcall]<uint, void> glBindVertexArray;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glDeleteVertexArrays;

    public static delegate* unmanaged[Stdcall]<int, uint*, void> glGenBuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint, void> glBindBuffer;
    public static delegate* unmanaged[Stdcall]<uint, uint, uint, void> glBindBufferBase;
    public static delegate* unmanaged[Stdcall]<uint, nint, void*, uint, void> glBufferData;
    public static delegate* unmanaged[Stdcall]<uint, nint, nint, void*, void> glBufferSubData;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glDeleteBuffers;

    public static delegate* unmanaged[Stdcall]<uint, void> glEnableVertexAttribArray;
    public static delegate* unmanaged[Stdcall]<uint, int, uint, byte, int, void*, void> glVertexAttribPointer;
    public static delegate* unmanaged[Stdcall]<uint, int, uint, int, void*, void> glVertexAttribIPointer;
    public static delegate* unmanaged[Stdcall]<uint, uint, void> glVertexAttribDivisor;
    public static delegate* unmanaged[Stdcall]<uint, int, uint, void*, int, void> glDrawElementsInstanced;

    public static delegate* unmanaged[Stdcall]<uint, uint> glCreateShader;
    public static delegate* unmanaged[Stdcall]<uint, int, byte**, int*, void> glShaderSource;
    public static delegate* unmanaged[Stdcall]<uint, void> glCompileShader;
    public static delegate* unmanaged[Stdcall]<uint, uint, int*, void> glGetShaderiv;
    public static delegate* unmanaged[Stdcall]<uint, int, int*, byte*, void> glGetShaderInfoLog;
    public static delegate* unmanaged[Stdcall]<uint, void> glDeleteShader;

    public static delegate* unmanaged[Stdcall]<uint> glCreateProgram;
    public static delegate* unmanaged[Stdcall]<uint, uint, void> glAttachShader;
    public static delegate* unmanaged[Stdcall]<uint, void> glLinkProgram;
    public static delegate* unmanaged[Stdcall]<uint, uint, int*, void> glGetProgramiv;
    public static delegate* unmanaged[Stdcall]<uint, int, int*, byte*, void> glGetProgramInfoLog;
    public static delegate* unmanaged[Stdcall]<uint, void> glUseProgram;
    public static delegate* unmanaged[Stdcall]<uint, void> glDeleteProgram;

    public static delegate* unmanaged[Stdcall]<uint, byte*, int> glGetUniformLocation;
    public static delegate* unmanaged[Stdcall]<int, int, void> glUniform1i;
    public static delegate* unmanaged[Stdcall]<int, float, void> glUniform1f;
    public static delegate* unmanaged[Stdcall]<int, float, float, void> glUniform2f;
    public static delegate* unmanaged[Stdcall]<int, float, float, float, void> glUniform3f;
    public static delegate* unmanaged[Stdcall]<int, float, float, float, float, void> glUniform4f;
    public static delegate* unmanaged[Stdcall]<int, int, byte, float*, void> glUniformMatrix4fv;

    public static delegate* unmanaged[Stdcall]<uint, void> glActiveTexture;
    public static delegate* unmanaged[Stdcall]<uint, void> glGenerateMipmap;
    public static delegate* unmanaged[Stdcall]<uint, int, int, int, int, int, int, uint, uint, void*, void> glTexImage3D;
    public static delegate* unmanaged[Stdcall]<uint, int, int, int, int, int, int, int, uint, uint, void*, void> glTexSubImage3D;

    public static delegate* unmanaged[Stdcall]<int, uint*, void> glGenFramebuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint, void> glBindFramebuffer;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glDeleteFramebuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint, uint, uint, int, void> glFramebufferTexture2D;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glDrawBuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint> glCheckFramebufferStatus;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glGenRenderbuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint, void> glBindRenderbuffer;
    public static delegate* unmanaged[Stdcall]<int, uint*, void> glDeleteRenderbuffers;
    public static delegate* unmanaged[Stdcall]<uint, uint, int, int, void> glRenderbufferStorage;
    public static delegate* unmanaged[Stdcall]<uint, uint, uint, uint, void> glFramebufferRenderbuffer;
    public static delegate* unmanaged[Stdcall]<nint, void*, void> glDebugMessageCallback;
    public static delegate* unmanaged[Stdcall]<uint, uint, uint, void> glDispatchCompute;
    public static delegate* unmanaged[Stdcall]<uint, void> glMemoryBarrier;

    public static void LoadExtensions()
    {
        wglCreateContextAttribsARB = (delegate* unmanaged[Stdcall]<nint, nint, int*, nint>)Proc("wglCreateContextAttribsARB");
        wglChoosePixelFormatARB = (delegate* unmanaged[Stdcall]<nint, int*, float*, uint, int*, uint*, int>)Proc("wglChoosePixelFormatARB");
        wglSwapIntervalEXT = (delegate* unmanaged[Stdcall]<int, int>)Proc("wglSwapIntervalEXT");

        glGenVertexArrays = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glGenVertexArrays");
        glBindVertexArray = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glBindVertexArray");
        glDeleteVertexArrays = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glDeleteVertexArrays");

        glGenBuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glGenBuffers");
        glBindBuffer = (delegate* unmanaged[Stdcall]<uint, uint, void>)Proc("glBindBuffer");
        glBindBufferBase = (delegate* unmanaged[Stdcall]<uint, uint, uint, void>)Proc("glBindBufferBase");
        glBufferData = (delegate* unmanaged[Stdcall]<uint, nint, void*, uint, void>)Proc("glBufferData");
        glBufferSubData = (delegate* unmanaged[Stdcall]<uint, nint, nint, void*, void>)Proc("glBufferSubData");
        glDeleteBuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glDeleteBuffers");

        glEnableVertexAttribArray = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glEnableVertexAttribArray");
        glVertexAttribPointer = (delegate* unmanaged[Stdcall]<uint, int, uint, byte, int, void*, void>)Proc("glVertexAttribPointer");
        glVertexAttribIPointer = (delegate* unmanaged[Stdcall]<uint, int, uint, int, void*, void>)Proc("glVertexAttribIPointer");
        glVertexAttribDivisor = (delegate* unmanaged[Stdcall]<uint, uint, void>)Proc("glVertexAttribDivisor");
        glDrawElementsInstanced = (delegate* unmanaged[Stdcall]<uint, int, uint, void*, int, void>)Proc("glDrawElementsInstanced");

        glCreateShader = (delegate* unmanaged[Stdcall]<uint, uint>)Proc("glCreateShader");
        glShaderSource = (delegate* unmanaged[Stdcall]<uint, int, byte**, int*, void>)Proc("glShaderSource");
        glCompileShader = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glCompileShader");
        glGetShaderiv = (delegate* unmanaged[Stdcall]<uint, uint, int*, void>)Proc("glGetShaderiv");
        glGetShaderInfoLog = (delegate* unmanaged[Stdcall]<uint, int, int*, byte*, void>)Proc("glGetShaderInfoLog");
        glDeleteShader = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glDeleteShader");

        glCreateProgram = (delegate* unmanaged[Stdcall]<uint>)Proc("glCreateProgram");
        glAttachShader = (delegate* unmanaged[Stdcall]<uint, uint, void>)Proc("glAttachShader");
        glLinkProgram = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glLinkProgram");
        glGetProgramiv = (delegate* unmanaged[Stdcall]<uint, uint, int*, void>)Proc("glGetProgramiv");
        glGetProgramInfoLog = (delegate* unmanaged[Stdcall]<uint, int, int*, byte*, void>)Proc("glGetProgramInfoLog");
        glUseProgram = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glUseProgram");
        glDeleteProgram = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glDeleteProgram");

        glGetUniformLocation = (delegate* unmanaged[Stdcall]<uint, byte*, int>)Proc("glGetUniformLocation");
        glUniform1i = (delegate* unmanaged[Stdcall]<int, int, void>)Proc("glUniform1i");
        glUniform1f = (delegate* unmanaged[Stdcall]<int, float, void>)Proc("glUniform1f");
        glUniform2f = (delegate* unmanaged[Stdcall]<int, float, float, void>)Proc("glUniform2f");
        glUniform3f = (delegate* unmanaged[Stdcall]<int, float, float, float, void>)Proc("glUniform3f");
        glUniform4f = (delegate* unmanaged[Stdcall]<int, float, float, float, float, void>)Proc("glUniform4f");
        glUniformMatrix4fv = (delegate* unmanaged[Stdcall]<int, int, byte, float*, void>)Proc("glUniformMatrix4fv");

        glActiveTexture = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glActiveTexture");
        glGenerateMipmap = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glGenerateMipmap");
        glTexImage3D = (delegate* unmanaged[Stdcall]<uint, int, int, int, int, int, int, uint, uint, void*, void>)Proc("glTexImage3D");
        glTexSubImage3D = (delegate* unmanaged[Stdcall]<uint, int, int, int, int, int, int, int, uint, uint, void*, void>)Proc("glTexSubImage3D");

        glGenFramebuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glGenFramebuffers");
        glBindFramebuffer = (delegate* unmanaged[Stdcall]<uint, uint, void>)Proc("glBindFramebuffer");
        glDeleteFramebuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glDeleteFramebuffers");
        glFramebufferTexture2D = (delegate* unmanaged[Stdcall]<uint, uint, uint, uint, int, void>)Proc("glFramebufferTexture2D");
        glDrawBuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glDrawBuffers");
        glCheckFramebufferStatus = (delegate* unmanaged[Stdcall]<uint, uint>)Proc("glCheckFramebufferStatus");
        glGenRenderbuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glGenRenderbuffers");
        glBindRenderbuffer = (delegate* unmanaged[Stdcall]<uint, uint, void>)Proc("glBindRenderbuffer");
        glDeleteRenderbuffers = (delegate* unmanaged[Stdcall]<int, uint*, void>)Proc("glDeleteRenderbuffers");
        glRenderbufferStorage = (delegate* unmanaged[Stdcall]<uint, uint, int, int, void>)Proc("glRenderbufferStorage");
        glFramebufferRenderbuffer = (delegate* unmanaged[Stdcall]<uint, uint, uint, uint, void>)Proc("glFramebufferRenderbuffer");
        glDebugMessageCallback = (delegate* unmanaged[Stdcall]<nint, void*, void>)Proc("glDebugMessageCallback");
        glDispatchCompute = (delegate* unmanaged[Stdcall]<uint, uint, uint, void>)Proc("glDispatchCompute");
        glMemoryBarrier = (delegate* unmanaged[Stdcall]<uint, void>)Proc("glMemoryBarrier");
    }

    public static string GetStringSafe(uint name) { byte* p = glGetString(name); return p == null ? "Unknown" : (Marshal.PtrToStringAnsi((nint)p) ?? "Unknown"); }
    public static int GetInt(uint pname) { int v = 0; glGetIntegerv(pname, &v); return v; }
    private static nint Proc(string name) { nint p = wglGetProcAddress(name); return (p == 0 || p == 1 || p == 2 || p == 3 || p == -1) ? 0 : p; }
}
