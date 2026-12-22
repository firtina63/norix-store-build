using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Norixium.Abstractions.Handles;
using Norixium.Abstractions.Rhi;
using Norixium.RHI.CommandBuffer;
using static Norixium.RHI.OpenGL.NativeGL;

namespace Norixium.RHI.OpenGL;

public sealed unsafe class OpenGlRhiDevice : INorixiumRhiDevice
{
    private delegate void GlDebugProc(uint source, uint type, uint id, uint severity, int length, byte* message, void* userParam);

    private sealed record GlBufferObj(uint Id, uint Target, uint Usage);
    private sealed class GlTextureObj(uint id, uint target, int width, int height, int layers, RhiTextureFormat format)
    {
        public uint Id { get; } = id;
        public uint Target { get; } = target;
        public int Width { get; set; } = width;
        public int Height { get; set; } = height;
        public int Layers { get; } = layers;
        public RhiTextureFormat Format { get; } = format;
    }
    private sealed class GlShaderObj(uint programId) { public uint ProgramId = programId; public readonly Dictionary<string, int> Uniforms = new(StringComparer.Ordinal); }
    private sealed record GlPipelineObj(RhiPipelineDesc Desc);
    private sealed class GlMeshObj(uint vaoId, int indexCount) { public uint VaoId = vaoId; public int IndexCount = indexCount; }
    private sealed class GlFboObj(uint fboId, TextureHandle[] colorTex, TextureHandle depthTex, uint depthRbo, RhiFramebufferDesc desc)
    {
        public uint FboId = fboId;
        public TextureHandle[] ColorTextures = colorTex;
        public TextureHandle DepthTexture = depthTex;
        public uint DepthRbo = depthRbo;
        public RhiFramebufferDesc Desc = desc;
    }

    private readonly OpenGlContext _ctx;
    private readonly GenerationalPool<GlBufferObj> _buffers = new(128, 1, "GL.Buffers");
    private readonly GenerationalPool<GlTextureObj> _textures = new(128, 2, "GL.Textures");
    private readonly GenerationalPool<GlShaderObj> _shaders = new(32, 3, "GL.Shaders");
    private readonly GenerationalPool<GlPipelineObj> _pipelines = new(64, 4, "GL.Pipelines");
    private readonly GenerationalPool<GlMeshObj> _meshes = new(128, 5, "GL.Meshes");
    private readonly GenerationalPool<GlFboObj> _fbos = new(16, 6, "GL.FBOs");
    private readonly GlDebugProc? _debugDelegate;
    private readonly Action<string>? _debugSink;

    private PipelineHandle _boundPipeline = PipelineHandle.Invalid;
    private GlShaderObj? _boundShader;
    private uint _boundTopology = GL_TRIANGLES;
    private int _drawCalls, _pipeSwitches, _texBinds, _passes;
    private long _tris;

    public RhiGpuCapabilities Capabilities { get; }
    public RhiFrameStats LastFrameStats { get; private set; }
    public int BackbufferWidth { get; private set; } = 1;
    public int BackbufferHeight { get; private set; } = 1;
    public bool VSyncEnabled => _ctx.VSyncEnabled;

    public OpenGlRhiDevice(OpenGlContext context, Action<string>? debugMessageSink = null)
    {
        _ctx = context;
        _debugSink = debugMessageSink;
        _ctx.MakeCurrent();

        int maj = GetInt(GL_MAJOR_VERSION);
        int min = GetInt(GL_MINOR_VERSION);
        Capabilities = new RhiGpuCapabilities(
            GetStringSafe(GL_VENDOR), GetStringSafe(GL_RENDERER), GetStringSafe(GL_VERSION),
            maj, min,
            GetInt(GL_MAX_TEXTURE_SIZE), GetInt(GL_MAX_ARRAY_TEXTURE_LAYERS),
            GetInt(GL_MAX_UNIFORM_BUFFER_BINDINGS), GetInt(GL_MAX_COLOR_ATTACHMENTS),
            maj > 4 || (maj == 4 && min >= 5), glDebugMessageCallback != null, glDrawElementsInstanced != null, glDispatchCompute != null);

        if (_debugSink is not null && glDebugMessageCallback != null)
        {
            _debugDelegate = OnGlDebugMessage;
            glEnable(GL_DEBUG_OUTPUT);
            glEnable(GL_DEBUG_OUTPUT_SYNCHRONOUS);
            glDebugMessageCallback(Marshal.GetFunctionPointerForDelegate(_debugDelegate), null);
        }
    }

    private void OnGlDebugMessage(uint src, uint type, uint id, uint sev, int len, byte* msg, void* user)
    {
        if (sev == 0x826B) return;
        string text = msg == null ? string.Empty : (Marshal.PtrToStringUTF8((nint)msg, Math.Max(0, len)) ?? string.Empty);
        _debugSink?.Invoke($"[GL-DBG src=0x{src:X} type=0x{type:X} id={id}] {text}");
    }

    public void SetVSync(bool enabled) => _ctx.SetVSync(enabled);
    public void MakeCurrent() => _ctx.MakeCurrent();

    public void Present()
    {
        LastFrameStats = new RhiFrameStats(_drawCalls, _tris, _pipeSwitches, _texBinds, _passes,
            _buffers.ActiveCount, _textures.ActiveCount, _meshes.ActiveCount);
        _ctx.Swap();
        ResetFrameStats();
    }

    public void ResetFrameStats() { _drawCalls = 0; _tris = 0; _pipeSwitches = 0; _texBinds = 0; _passes = 0; }

    public void ResizeBackbuffer(int width, int height)
    {
        BackbufferWidth = Math.Max(1, width);
        BackbufferHeight = Math.Max(1, height);
        _ctx.MakeCurrent();
        glViewport(0, 0, BackbufferWidth, BackbufferHeight);
    }

    public BufferHandle CreateBuffer(in RhiBufferDesc desc, ReadOnlySpan<byte> initialData = default)
    {
        uint id = 0; glGenBuffers(1, &id);
        uint target = desc.Usage switch { RhiBufferUsage.Vertex => GL_ARRAY_BUFFER, RhiBufferUsage.Index => GL_ELEMENT_ARRAY_BUFFER, RhiBufferUsage.Uniform => GL_UNIFORM_BUFFER, _ => GL_SHADER_STORAGE_BUFFER };
        uint usage = desc.Access switch { RhiBufferAccess.Dynamic => GL_DYNAMIC_DRAW, RhiBufferAccess.Stream => GL_STREAM_DRAW, _ => GL_STATIC_DRAW };
        if (target == GL_ELEMENT_ARRAY_BUFFER) glBindVertexArray(0);
        glBindBuffer(target, id);
        int size = Math.Max(desc.SizeInBytes, initialData.Length);
        if (initialData.IsEmpty) glBufferData(target, size, null, usage);
        else { fixed (byte* p = initialData) glBufferData(target, size, p, usage); }
        glBindBuffer(target, 0);
        return new BufferHandle(_buffers.Allocate(new GlBufferObj(id, target, usage)));
    }

    public void UpdateBuffer(BufferHandle handle, int byteOffset, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty || !_buffers.TryGet(handle.Handle, out var buf)) return;
        if (buf.Target == GL_ELEMENT_ARRAY_BUFFER) glBindVertexArray(0);
        glBindBuffer(buf.Target, buf.Id);
        fixed (byte* p = data) glBufferSubData(buf.Target, byteOffset, data.Length, p);
        glBindBuffer(buf.Target, 0);
    }

    public void DestroyBuffer(BufferHandle handle) { if (_buffers.Free(handle.Handle, out var b)) { uint id = b.Id; glDeleteBuffers(1, &id); } }

    public MeshHandle CreateMesh(BufferHandle vertexBuffer, BufferHandle indexBuffer, RhiVertexLayoutDesc layout, int indexCount)
    {
        var vb = _buffers.GetRef(vertexBuffer.Handle);
        var ib = _buffers.GetRef(indexBuffer.Handle);
        uint vao = 0; glGenVertexArrays(1, &vao);
        glBindVertexArray(vao);
        glBindBuffer(GL_ARRAY_BUFFER, vb.Id);
        glBindBuffer(GL_ELEMENT_ARRAY_BUFFER, ib.Id);

        foreach (var a in layout.Attributes)
        {
            uint glType = a.Type switch { RhiAttribType.Int => GL_INT, RhiAttribType.UInt => GL_UNSIGNED_INT, RhiAttribType.Byte => GL_BYTE, RhiAttribType.UByte => GL_UNSIGNED_BYTE, RhiAttribType.Short => GL_SHORT, RhiAttribType.UShort => GL_UNSIGNED_SHORT, _ => GL_FLOAT };
            glEnableVertexAttribArray(a.Location);
            if (a.IsInteger) glVertexAttribIPointer(a.Location, a.Components, glType, layout.Stride, (void*)(nint)a.Offset);
            else glVertexAttribPointer(a.Location, a.Components, glType, a.Normalized ? (byte)1 : (byte)0, layout.Stride, (void*)(nint)a.Offset);
            if (a.InstanceDivisor > 0 && glVertexAttribDivisor != null) glVertexAttribDivisor(a.Location, a.InstanceDivisor);
        }
        glBindVertexArray(0);
        return new MeshHandle(_meshes.Allocate(new GlMeshObj(vao, indexCount)));
    }

    public void UpdateMeshIndexCount(MeshHandle handle, int indexCount) { if (_meshes.TryGet(handle.Handle, out var m)) m.IndexCount = indexCount; }
    public void DestroyMesh(MeshHandle handle) { if (_meshes.Free(handle.Handle, out var m)) { uint id = m.VaoId; glDeleteVertexArrays(1, &id); } }

    public TextureHandle CreateTexture(in RhiTextureDesc desc, ReadOnlySpan<byte> initialRgba = default)
    {
        uint id = 0; glGenTextures(1, &id);
        uint target = desc.Kind == RhiTextureKind.Texture2DArray ? GL_TEXTURE_2D_ARRAY : GL_TEXTURE_2D;
        var (intFmt, pxFmt, pxType) = MapFormat(desc.Format);
        int wrap = desc.Wrap == RhiWrapMode.Repeat ? GL_REPEAT : GL_CLAMP_TO_EDGE;
        int minF = desc.Filter switch { RhiFilterMode.Nearest => GL_NEAREST, RhiFilterMode.Linear => GL_LINEAR, RhiFilterMode.NearestMipmapLinear => GL_NEAREST_MIPMAP_LINEAR, _ => GL_LINEAR_MIPMAP_LINEAR };
        int magF = (desc.Filter == RhiFilterMode.Nearest || desc.Filter == RhiFilterMode.NearestMipmapLinear) ? GL_NEAREST : GL_LINEAR;

        glBindTexture(target, id);
        glTexParameteri(target, GL_TEXTURE_WRAP_S, wrap);
        glTexParameteri(target, GL_TEXTURE_WRAP_T, wrap);
        glTexParameteri(target, GL_TEXTURE_MIN_FILTER, minF);
        glTexParameteri(target, GL_TEXTURE_MAG_FILTER, magF);

        if (target == GL_TEXTURE_2D)
        {
            if (initialRgba.IsEmpty) glTexImage2D(GL_TEXTURE_2D, 0, intFmt, desc.Width, desc.Height, 0, pxFmt, pxType, null);
            else { fixed (byte* p = initialRgba) glTexImage2D(GL_TEXTURE_2D, 0, intFmt, desc.Width, desc.Height, 0, pxFmt, pxType, p); }
        }
        else glTexImage3D(GL_TEXTURE_2D_ARRAY, 0, intFmt, desc.Width, desc.Height, Math.Max(1, desc.Layers), 0, pxFmt, pxType, null);

        if (desc.GenerateMipmaps && glGenerateMipmap != null) glGenerateMipmap(target);
        glBindTexture(target, 0);
        return new TextureHandle(_textures.Allocate(new GlTextureObj(id, target, desc.Width, desc.Height, desc.Layers, desc.Format)));
    }

    public void UploadTextureLayer(TextureHandle handle, int layer, ReadOnlySpan<byte> rgbaPixels)
    {
        if (!_textures.TryGet(handle.Handle, out var t)) return;
        glBindTexture(t.Target, t.Id);
        fixed (byte* p = rgbaPixels)
        {
            if (t.Target == GL_TEXTURE_2D_ARRAY) glTexSubImage3D(GL_TEXTURE_2D_ARRAY, 0, 0, 0, layer, t.Width, t.Height, 1, GL_RGBA, GL_UNSIGNED_BYTE, p);
            else glTexImage2D(GL_TEXTURE_2D, 0, (int)GL_RGBA8, t.Width, t.Height, 0, GL_RGBA, GL_UNSIGNED_BYTE, p);
        }
        glBindTexture(t.Target, 0);
    }

    public void GenerateMipmaps(TextureHandle handle) { if (glGenerateMipmap != null && _textures.TryGet(handle.Handle, out var t)) { glBindTexture(t.Target, t.Id); glGenerateMipmap(t.Target); glBindTexture(t.Target, 0); } }
    public void DestroyTexture(TextureHandle handle) { if (_textures.Free(handle.Handle, out var t)) { uint id = t.Id; glDeleteTextures(1, &id); } }

    public ShaderHandle CreateShader(string vs, string fs, string? gs = null) => new(_shaders.Allocate(new GlShaderObj(BuildProgram(vs, fs, gs))));

    public ShaderHandle CreateComputeShader(string computeSource)
    {
        if (glDispatchCompute == null)
            throw new NotSupportedException("Active OpenGL context requires 4.3+ for Compute Shaders.");
        uint cs = Compile(GL_COMPUTE_SHADER, computeSource);
        uint prog = glCreateProgram();
        glAttachShader(prog, cs);
        glLinkProgram(prog);
        int ok = 0; glGetProgramiv(prog, GL_LINK_STATUS, &ok);
        glDeleteShader(cs);
        if (ok == 0)
        {
            byte* buf = stackalloc byte[1024]; int len = 0;
            glGetProgramInfoLog(prog, 1024, &len, buf);
            string err = Encoding.UTF8.GetString(buf, Math.Clamp(len, 0, 1024));
            glDeleteProgram(prog);
            throw new InvalidOperationException($"GL Compute shader link failed: {err}");
        }
        return new ShaderHandle(_shaders.Allocate(new GlShaderObj(prog)));
    }

    public void DispatchCompute(ShaderHandle computeShader, int groupsX, int groupsY, int groupsZ, uint memoryBarrierMask = 0xFFFFFFFFu)
    {
        if (glDispatchCompute == null || !_shaders.TryGet(computeShader.Handle, out var sh)) return;
        glUseProgram(sh.ProgramId);
        glDispatchCompute((uint)Math.Max(1, groupsX), (uint)Math.Max(1, groupsY), (uint)Math.Max(1, groupsZ));
        if (glMemoryBarrier != null && memoryBarrierMask != 0)
            glMemoryBarrier(memoryBarrierMask);
        _boundPipeline = PipelineHandle.Invalid;
        _boundShader = null;
    }

    public void ReloadShader(ShaderHandle handle, string vs, string fs, string? gs = null)
    {
        var sh = _shaders.GetRef(handle.Handle);
        uint next = BuildProgram(vs, fs, gs);
        glDeleteProgram(sh.ProgramId);
        sh.ProgramId = next;
        sh.Uniforms.Clear();
        _boundPipeline = PipelineHandle.Invalid;
        _boundShader = null;
    }

    public void DestroyShader(ShaderHandle handle)
    {
        if (_shaders.Free(handle.Handle, out var s))
        {
            glDeleteProgram(s.ProgramId);
            _boundPipeline = PipelineHandle.Invalid;
            _boundShader = null;
        }
    }

    public PipelineHandle CreatePipeline(RhiPipelineDesc desc) => new(_pipelines.Allocate(new GlPipelineObj(desc)));

    public void DestroyPipeline(PipelineHandle handle)
    {
        if (_pipelines.Free(handle.Handle, out _) && _boundPipeline == handle)
        {
            _boundPipeline = PipelineHandle.Invalid;
            _boundShader = null;
        }
    }

    public FramebufferHandle CreateFramebuffer(RhiFramebufferDesc desc)
    {
        int w = Math.Max(1, desc.Width), h = Math.Max(1, desc.Height);
        int colorCount = Math.Clamp(desc.ColorAttachmentCount, 0, Math.Max(1, Capabilities.MaxColorAttachments));
        uint fbo = 0; glGenFramebuffers(1, &fbo);
        glBindFramebuffer(GL_FRAMEBUFFER, fbo);

        var colorTex = new TextureHandle[colorCount];
        uint* drawBufs = stackalloc uint[Math.Max(1, colorCount)];
        for (int i = 0; i < colorCount; i++)
        {
            colorTex[i] = CreateTexture(new RhiTextureDesc(RhiTextureKind.Texture2D, w, h, 1, desc.ColorFormat, RhiFilterMode.Linear));
            var tObj = _textures.GetRef(colorTex[i].Handle);
            glFramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0 + (uint)i, GL_TEXTURE_2D, tObj.Id, 0);
            drawBufs[i] = GL_COLOR_ATTACHMENT0 + (uint)i;
        }
        if (colorCount > 0 && glDrawBuffers != null) glDrawBuffers(colorCount, drawBufs);
        else if (colorCount == 0) { glDrawBuffer(GL_NONE); glReadBuffer(GL_NONE); }

        TextureHandle depthTex = TextureHandle.Invalid;
        uint depthRbo = 0;
        if (desc.DepthTextureReadable)
        {
            depthTex = CreateTexture(new RhiTextureDesc(RhiTextureKind.Texture2D, w, h, 1, RhiTextureFormat.Depth32F, RhiFilterMode.Nearest));
            var dt = _textures.GetRef(depthTex.Handle);
            glFramebufferTexture2D(GL_FRAMEBUFFER, GL_DEPTH_ATTACHMENT, GL_TEXTURE_2D, dt.Id, 0);
        }
        else
        {
            glGenRenderbuffers(1, &depthRbo);
            glBindRenderbuffer(GL_RENDERBUFFER, depthRbo);
            glRenderbufferStorage(GL_RENDERBUFFER, GL_DEPTH24_STENCIL8, w, h);
            glFramebufferRenderbuffer(GL_FRAMEBUFFER, GL_DEPTH_STENCIL_ATTACHMENT, GL_RENDERBUFFER, depthRbo);
        }

        uint status = glCheckFramebufferStatus(GL_FRAMEBUFFER);
        glBindFramebuffer(GL_FRAMEBUFFER, 0);
        if (status != GL_FRAMEBUFFER_COMPLETE) throw new InvalidOperationException($"MRT Framebuffer incomplete: 0x{status:X}");
        return new FramebufferHandle(_fbos.Allocate(new GlFboObj(fbo, colorTex, depthTex, depthRbo, desc)));
    }

    public void ResizeFramebuffer(FramebufferHandle handle, int width, int height)
    {
        if (!_fbos.TryGet(handle.Handle, out var f)) return;
        width = Math.Max(1, width); height = Math.Max(1, height);
        foreach (var ch in f.ColorTextures)
        {
            var t = _textures.GetRef(ch.Handle);
            var (iF, pF, pT) = MapFormat(t.Format);
            glBindTexture(GL_TEXTURE_2D, t.Id);
            glTexImage2D(GL_TEXTURE_2D, 0, iF, width, height, 0, pF, pT, null);
            t.Width = width;
            t.Height = height;
        }
        if (f.DepthTexture.IsValid)
        {
            var dt = _textures.GetRef(f.DepthTexture.Handle);
            glBindTexture(GL_TEXTURE_2D, dt.Id);
            glTexImage2D(GL_TEXTURE_2D, 0, (int)GL_DEPTH_COMPONENT32F, width, height, 0, GL_DEPTH_COMPONENT, GL_FLOAT, null);
            dt.Width = width;
            dt.Height = height;
        }
        else if (f.DepthRbo != 0)
        {
            glBindRenderbuffer(GL_RENDERBUFFER, f.DepthRbo);
            glRenderbufferStorage(GL_RENDERBUFFER, GL_DEPTH24_STENCIL8, width, height);
            glBindRenderbuffer(GL_RENDERBUFFER, 0);
        }
        glBindTexture(GL_TEXTURE_2D, 0);
        f.Desc = f.Desc with { Width = width, Height = height };
    }

    public TextureHandle GetFramebufferColorTexture(FramebufferHandle handle, int idx = 0)
        => _fbos.TryGet(handle.Handle, out var f) && (uint)idx < (uint)f.ColorTextures.Length ? f.ColorTextures[idx] : TextureHandle.Invalid;

    public TextureHandle GetFramebufferDepthTexture(FramebufferHandle handle)
        => _fbos.TryGet(handle.Handle, out var f) ? f.DepthTexture : TextureHandle.Invalid;

    public void DestroyFramebuffer(FramebufferHandle handle)
    {
        if (_fbos.Free(handle.Handle, out var f))
        {
            foreach (var c in f.ColorTextures) DestroyTexture(c);
            if (f.DepthTexture.IsValid) DestroyTexture(f.DepthTexture);
            if (f.DepthRbo != 0) { uint r = f.DepthRbo; glDeleteRenderbuffers(1, &r); }
            uint id = f.FboId; glDeleteFramebuffers(1, &id);
        }
    }

    public void ExecuteCommandList(INorixiumCommandList commandList)
    {
        if (commandList is not NorixiumCommandList list) return;
        var cmds = list.Commands;
        for (int i = 0; i < cmds.Count; i++)
        {
            var c = cmds[i];
            switch (c.Op)
            {
                case RhiCmdOp.BeginPass:
                    _passes++;
                    uint fboId = c.Pass.Target.IsValid && _fbos.TryGet(c.Pass.Target.Handle, out var f) ? f.FboId : 0u;
                    glBindFramebuffer(GL_FRAMEBUFFER, fboId);
                    glDisable(GL_SCISSOR_TEST);
                    glViewport(c.Pass.ViewportX, c.Pass.ViewportY, c.Pass.ViewportWidth, c.Pass.ViewportHeight);
                    uint mask = 0;
                    if (c.Pass.ClearColor) { glClearColor(c.Pass.ClearRgba.X, c.Pass.ClearRgba.Y, c.Pass.ClearRgba.Z, c.Pass.ClearRgba.W); mask |= GL_COLOR_BUFFER_BIT; }
                    if (c.Pass.ClearDepth) { glDepthMask(1); mask |= GL_DEPTH_BUFFER_BIT; }
                    if (mask != 0) glClear(mask);
                    _boundPipeline = PipelineHandle.Invalid;
                    break;
                case RhiCmdOp.EndPass: glBindVertexArray(0); glBindFramebuffer(GL_FRAMEBUFFER, 0); break;
                case RhiCmdOp.SetScissor: glScissor(c.IntArg, c.IntArg2, c.IntArg3, c.IntArg4); break;
                case RhiCmdOp.SetPipeline: ApplyPipeline(c.Pipeline); break;
                case RhiCmdOp.UniformInt: if (TryUniform(c.UniformName, out int li)) glUniform1i(li, c.IntArg); break;
                case RhiCmdOp.UniformFloat: if (TryUniform(c.UniformName, out int lf)) glUniform1f(lf, c.FloatArg); break;
                case RhiCmdOp.UniformVec2: if (TryUniform(c.UniformName, out int l2)) glUniform2f(l2, c.VecArg.X, c.VecArg.Y); break;
                case RhiCmdOp.UniformVec3: if (TryUniform(c.UniformName, out int l3)) glUniform3f(l3, c.VecArg.X, c.VecArg.Y, c.VecArg.Z); break;
                case RhiCmdOp.UniformVec4: if (TryUniform(c.UniformName, out int l4)) glUniform4f(l4, c.VecArg.X, c.VecArg.Y, c.VecArg.Z, c.VecArg.W); break;
                case RhiCmdOp.UniformMat4: if (TryUniform(c.UniformName, out int lm)) { Matrix4x4 m = c.MatArg; glUniformMatrix4fv(lm, 1, 0, &m.M11); } break;
                case RhiCmdOp.BindTexture:
                    if (_textures.TryGet(c.Texture.Handle, out var tex)) { glActiveTexture(GL_TEXTURE0 + (uint)c.IntArg); glBindTexture(tex.Target, tex.Id); _texBinds++; }
                    break;
                case RhiCmdOp.BindUniformBuffer:
                    if (glBindBufferBase != null && _buffers.TryGet(c.Buffer.Handle, out var ubo)) glBindBufferBase(GL_UNIFORM_BUFFER, (uint)c.IntArg, ubo.Id);
                    break;
                case RhiCmdOp.DrawMesh:
                    if (_meshes.TryGet(c.Mesh.Handle, out var mesh) && mesh.IndexCount > 0)
                    {
                        glBindVertexArray(mesh.VaoId);
                        glDrawElements(_boundTopology, mesh.IndexCount, GL_UNSIGNED_INT, null);
                        _drawCalls++;
                        if (_boundTopology == GL_TRIANGLES) _tris += mesh.IndexCount / 3;
                    }
                    break;
                case RhiCmdOp.DrawMeshInstanced:
                    if (glDrawElementsInstanced != null && _meshes.TryGet(c.Mesh.Handle, out var mi) && mi.IndexCount > 0 && c.IntArg > 0)
                    {
                        glBindVertexArray(mi.VaoId);
                        glDrawElementsInstanced(_boundTopology, mi.IndexCount, GL_UNSIGNED_INT, null, c.IntArg);
                        _drawCalls++;
                        if (_boundTopology == GL_TRIANGLES) _tris += (long)(mi.IndexCount / 3) * c.IntArg;
                    }
                    break;
            }
        }
    }

    private void ApplyPipeline(PipelineHandle handle)
    {
        if (handle == _boundPipeline || !_pipelines.TryGet(handle.Handle, out var p)) return;
        _boundPipeline = handle;
        _pipeSwitches++;
        var d = p.Desc;

        _boundShader = _shaders.GetRef(d.Shader.Handle);
        glUseProgram(_boundShader.ProgramId);
        _boundTopology = d.Topology switch { RhiPrimitiveTopology.Lines => GL_LINES, RhiPrimitiveTopology.Points => GL_POINTS, _ => GL_TRIANGLES };

        if (d.DepthTest) glEnable(GL_DEPTH_TEST); else glDisable(GL_DEPTH_TEST);
        glDepthMask(d.DepthWrite ? (byte)1 : (byte)0);
        glDepthFunc(d.DepthCompare switch { RhiCompareOp.Always => GL_ALWAYS, RhiCompareOp.Less => GL_LESS, RhiCompareOp.Greater => GL_GREATER, RhiCompareOp.Equal => GL_EQUAL, _ => GL_LEQUAL });

        if (d.CullMode == RhiCullMode.None) glDisable(GL_CULL_FACE);
        else { glEnable(GL_CULL_FACE); glCullFace(d.CullMode == RhiCullMode.Front ? GL_FRONT : GL_BACK); glFrontFace(GL_CCW); }

        if (d.BlendMode == RhiBlendMode.Opaque) glDisable(GL_BLEND);
        else
        {
            glEnable(GL_BLEND);
            if (d.BlendMode == RhiBlendMode.Additive) glBlendFunc(GL_SRC_ALPHA, GL_ONE);
            else if (d.BlendMode == RhiBlendMode.PremultipliedAlpha) glBlendFunc(GL_ONE, GL_ONE_MINUS_SRC_ALPHA);
            else glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        }

        if (d.ScissorTest) glEnable(GL_SCISSOR_TEST); else glDisable(GL_SCISSOR_TEST);
        glPolygonMode(GL_FRONT_AND_BACK, d.Wireframe ? GL_LINE : GL_FILL);
    }

    private bool TryUniform(string? name, out int loc)
    {
        loc = -1;
        if (_boundShader is null || string.IsNullOrEmpty(name)) return false;
        if (_boundShader.Uniforms.TryGetValue(name, out loc)) return loc >= 0;
        byte[] utf8 = Encoding.UTF8.GetBytes(name + "\0");
        fixed (byte* p = utf8) loc = glGetUniformLocation(_boundShader.ProgramId, p);
        _boundShader.Uniforms[name] = loc;
        return loc >= 0;
    }

    private static (int InternalFmt, uint PixelFmt, uint PixelType) MapFormat(RhiTextureFormat fmt) => fmt switch
    {
        RhiTextureFormat.Srgb8Alpha8 => ((int)GL_SRGB8_ALPHA8, GL_RGBA, GL_UNSIGNED_BYTE),
        RhiTextureFormat.Rgba16F => ((int)GL_RGBA16F, GL_RGBA, GL_FLOAT),
        RhiTextureFormat.Depth32F => ((int)GL_DEPTH_COMPONENT32F, GL_DEPTH_COMPONENT, GL_FLOAT),
        _ => ((int)GL_RGBA8, GL_RGBA, GL_UNSIGNED_BYTE)
    };

    private static uint BuildProgram(string vsSrc, string fsSrc, string? gsSrc)
    {
        uint vs = Compile(GL_VERTEX_SHADER, vsSrc);
        uint fs = Compile(GL_FRAGMENT_SHADER, fsSrc);
        uint gs = gsSrc is not null ? Compile(GL_GEOMETRY_SHADER, gsSrc) : 0;
        uint prog = glCreateProgram();
        glAttachShader(prog, vs); glAttachShader(prog, fs); if (gs != 0) glAttachShader(prog, gs);
        glLinkProgram(prog);
        int ok = 0; glGetProgramiv(prog, GL_LINK_STATUS, &ok);
        if (ok == 0)
        {
            byte* buf = stackalloc byte[1024]; int len = 0;
            glGetProgramInfoLog(prog, 1024, &len, buf);
            string err = Encoding.UTF8.GetString(buf, Math.Clamp(len, 0, 1024));
            glDeleteShader(vs); glDeleteShader(fs); if (gs != 0) glDeleteShader(gs); glDeleteProgram(prog);
            throw new InvalidOperationException($"GL Program link failed: {err}");
        }
        glDeleteShader(vs); glDeleteShader(fs); if (gs != 0) glDeleteShader(gs);
        return prog;
    }

    private static uint Compile(uint type, string src)
    {
        uint s = glCreateShader(type);
        byte[] bytes = Encoding.UTF8.GetBytes(src); int len = bytes.Length;
        fixed (byte* p = bytes) { byte* ptr = p; glShaderSource(s, 1, &ptr, &len); }
        glCompileShader(s);
        int ok = 0; glGetShaderiv(s, GL_COMPILE_STATUS, &ok);
        if (ok == 0)
        {
            byte* buf = stackalloc byte[1024]; int l = 0;
            glGetShaderInfoLog(s, 1024, &l, buf);
            string err = Encoding.UTF8.GetString(buf, Math.Clamp(l, 0, 1024));
            glDeleteShader(s);
            throw new InvalidOperationException($"GL Shader compile failed: {err}");
        }
        return s;
    }

    public void Dispose()
    {
        _ctx.MakeCurrent();
        _meshes.ForEach((_, m) => { uint id = m.VaoId; glDeleteVertexArrays(1, &id); });
        _buffers.ForEach((_, b) => { uint id = b.Id; glDeleteBuffers(1, &id); });
        _textures.ForEach((_, t) => { uint id = t.Id; glDeleteTextures(1, &id); });
        _shaders.ForEach((_, s) => glDeleteProgram(s.ProgramId));
        _fbos.ForEach((_, f) => { if (f.DepthRbo != 0) { uint r = f.DepthRbo; glDeleteRenderbuffers(1, &r); } uint id = f.FboId; glDeleteFramebuffers(1, &id); });
        _ctx.Dispose();
    }
}
