using System.Numerics;
using Norixium.Abstractions.Handles;
using Norixium.Abstractions.Systems;

namespace Norixium.Abstractions.Rhi;

public readonly record struct BufferHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly BufferHandle Invalid = new(GenerationalHandle.Invalid); }
public readonly record struct TextureHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly TextureHandle Invalid = new(GenerationalHandle.Invalid); }
public readonly record struct ShaderHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly ShaderHandle Invalid = new(GenerationalHandle.Invalid); }
public readonly record struct PipelineHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly PipelineHandle Invalid = new(GenerationalHandle.Invalid); }
public readonly record struct FramebufferHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly FramebufferHandle Invalid = new(GenerationalHandle.Invalid); }
public readonly record struct MeshHandle(GenerationalHandle Handle) { public bool IsValid => Handle.IsValid; public static readonly MeshHandle Invalid = new(GenerationalHandle.Invalid); }

public enum RhiBufferUsage : byte { Vertex, Index, Uniform, Storage }
public enum RhiBufferAccess : byte { Static, Dynamic, Stream }
public enum RhiTextureKind : byte { Texture2D, Texture2DArray }
public enum RhiTextureFormat : byte { Rgba8, Srgb8Alpha8, Rgba16F, Depth24Stencil8, Depth32F }
public enum RhiFilterMode : byte { Nearest, Linear, NearestMipmapLinear, LinearMipmapLinear }
public enum RhiWrapMode : byte { ClampToEdge, Repeat }
public enum RhiPrimitiveTopology : byte { Triangles, Lines, Points }
public enum RhiCullMode : byte { None, Back, Front }
public enum RhiCompareOp : byte { Always, Less, LessOrEqual, Greater, Equal }
public enum RhiBlendMode : byte { Opaque, AlphaBlend, Additive, PremultipliedAlpha }
public enum RhiAttribType : byte { Float, Int, UInt, Byte, UByte, Short, UShort }

public readonly record struct RhiBufferDesc(RhiBufferUsage Usage, RhiBufferAccess Access, int SizeInBytes);

public readonly record struct RhiTextureDesc(
    RhiTextureKind Kind,
    int Width,
    int Height,
    int Layers = 1,
    RhiTextureFormat Format = RhiTextureFormat.Rgba8,
    RhiFilterMode Filter = RhiFilterMode.Nearest,
    RhiWrapMode Wrap = RhiWrapMode.ClampToEdge,
    bool GenerateMipmaps = false);

public readonly record struct RhiVertexAttribute(
    uint Location,
    int Components,
    RhiAttribType Type,
    int Offset,
    bool IsInteger = false,
    bool Normalized = false,
    uint InstanceDivisor = 0);

public sealed record RhiVertexLayoutDesc(int Stride, RhiVertexAttribute[] Attributes);

public sealed record RhiPipelineDesc(
    ShaderHandle Shader,
    RhiPrimitiveTopology Topology = RhiPrimitiveTopology.Triangles,
    RhiCullMode CullMode = RhiCullMode.Back,
    RhiCompareOp DepthCompare = RhiCompareOp.LessOrEqual,
    bool DepthTest = true,
    bool DepthWrite = true,
    RhiBlendMode BlendMode = RhiBlendMode.Opaque,
    bool Wireframe = false,
    bool ScissorTest = false);

public readonly record struct RhiRenderPassDesc(
    FramebufferHandle Target,
    int ViewportX,
    int ViewportY,
    int ViewportWidth,
    int ViewportHeight,
    bool ClearColor,
    bool ClearDepth,
    Vector4 ClearRgba);

public sealed record RhiFramebufferDesc(
    int Width,
    int Height,
    int ColorAttachmentCount = 1,
    RhiTextureFormat ColorFormat = RhiTextureFormat.Rgba8,
    bool DepthTextureReadable = false);

public sealed record RhiGpuCapabilities(
    string Vendor,
    string Renderer,
    string ApiVersion,
    int MajorVersion,
    int MinorVersion,
    int MaxTextureSize,
    int MaxArrayTextureLayers,
    int MaxUniformBufferBindings,
    int MaxColorAttachments,
    bool SupportsDirectStateAccess,
    bool SupportsDebugOutput,
    bool SupportsInstancing,
    bool SupportsComputeShaders = false);

public readonly record struct RhiFrameStats(
    int DrawCalls,
    long TrianglesSubmitted,
    int PipelineSwitches,
    int TextureBinds,
    int RenderPasses,
    int ActiveBuffers,
    int ActiveTextures,
    int ActiveMeshes);

public interface INorixiumCommandList
{
    int CommandCount { get; }
    void Clear();
    void BeginRenderPass(in RhiRenderPassDesc pass);
    void EndRenderPass();
    void SetScissor(int x, int y, int width, int height);
    void SetPipeline(PipelineHandle pipeline);
    void SetUniformInt(string name, int value);
    void SetUniformFloat(string name, float value);
    void SetUniformVec2(string name, Vector2 value);
    void SetUniformVec3(string name, Vector3 value);
    void SetUniformVec4(string name, Vector4 value);
    void SetUniformMatrix4(string name, in Matrix4x4 matrix);
    void BindTexture(int slot, TextureHandle texture);
    void BindUniformBuffer(int bindingIndex, BufferHandle buffer);
    void DrawMesh(MeshHandle mesh, ulong sortKey = 0);
    void DrawMeshInstanced(MeshHandle mesh, int instanceCount, ulong sortKey = 0);
}

public interface INorixiumRhiDevice : IDisposable
{
    RhiGpuCapabilities Capabilities { get; }
    RhiFrameStats LastFrameStats { get; }
    int BackbufferWidth { get; }
    int BackbufferHeight { get; }
    bool VSyncEnabled { get; }

    void SetVSync(bool enabled);
    void ResizeBackbuffer(int width, int height);
    void MakeCurrent();
    void Present();
    void ResetFrameStats();

    BufferHandle CreateBuffer(in RhiBufferDesc desc, ReadOnlySpan<byte> initialData = default);
    void UpdateBuffer(BufferHandle handle, int byteOffset, ReadOnlySpan<byte> data);
    void DestroyBuffer(BufferHandle handle);

    MeshHandle CreateMesh(BufferHandle vertexBuffer, BufferHandle indexBuffer, RhiVertexLayoutDesc layout, int indexCount);
    void UpdateMeshIndexCount(MeshHandle handle, int indexCount);
    void DestroyMesh(MeshHandle handle);

    TextureHandle CreateTexture(in RhiTextureDesc desc, ReadOnlySpan<byte> initialRgba = default);
    void UploadTextureLayer(TextureHandle handle, int layer, ReadOnlySpan<byte> rgbaPixels);
    void GenerateMipmaps(TextureHandle handle);
    void DestroyTexture(TextureHandle handle);

    ShaderHandle CreateShader(string vertexSource, string fragmentSource, string? geometrySource = null);
    ShaderHandle CreateComputeShader(string computeSource);
    void DispatchCompute(ShaderHandle computeShader, int groupsX, int groupsY, int groupsZ, uint memoryBarrierMask = 0xFFFFFFFFu);
    void ReloadShader(ShaderHandle handle, string vertexSource, string fragmentSource, string? geometrySource = null);
    void DestroyShader(ShaderHandle handle);

    PipelineHandle CreatePipeline(RhiPipelineDesc desc);
    void DestroyPipeline(PipelineHandle handle);

    FramebufferHandle CreateFramebuffer(RhiFramebufferDesc desc);
    void ResizeFramebuffer(FramebufferHandle handle, int width, int height);
    TextureHandle GetFramebufferColorTexture(FramebufferHandle handle, int attachmentIndex = 0);
    TextureHandle GetFramebufferDepthTexture(FramebufferHandle handle);
    void DestroyFramebuffer(FramebufferHandle handle);

    void ExecuteCommandList(INorixiumCommandList commandList);
}

public interface INorixiumGameHost : IDisposable
{
    string Title { get; set; }
    int FramebufferWidth { get; }
    int FramebufferHeight { get; }
    bool IsFullscreen { get; }
    bool VSync { get; set; }
    INorixiumRhiDevice RhiDevice { get; }
    INorixiumInputState Input { get; }

    void ToggleFullscreen();
    void RequestClose();
}
