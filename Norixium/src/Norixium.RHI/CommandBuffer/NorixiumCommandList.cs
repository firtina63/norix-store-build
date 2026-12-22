using System.Numerics;
using Norixium.Abstractions.Rhi;

namespace Norixium.RHI.CommandBuffer;

public enum RhiCmdOp : byte
{
    BeginPass, EndPass, SetScissor, SetPipeline,
    UniformInt, UniformFloat, UniformVec2, UniformVec3, UniformVec4, UniformMat4,
    BindTexture, BindUniformBuffer, DrawMesh, DrawMeshInstanced
}

public struct RhiCmdEntry
{
    public RhiCmdOp Op;
    public ulong SortKey;
    public RhiRenderPassDesc Pass;
    public PipelineHandle Pipeline;
    public TextureHandle Texture;
    public BufferHandle Buffer;
    public MeshHandle Mesh;
    public string? UniformName;
    public int IntArg, IntArg2, IntArg3, IntArg4;
    public float FloatArg;
    public Vector4 VecArg;
    public Matrix4x4 MatArg;
}

public sealed class NorixiumCommandList : INorixiumCommandList
{
    private readonly List<RhiCmdEntry> _commands = new(256);
    public int CommandCount => _commands.Count;
    public IReadOnlyList<RhiCmdEntry> Commands => _commands;

    public void Clear() => _commands.Clear();
    public void BeginRenderPass(in RhiRenderPassDesc pass) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.BeginPass, Pass = pass });
    public void EndRenderPass() => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.EndPass });
    public void SetScissor(int x, int y, int width, int height) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.SetScissor, IntArg = x, IntArg2 = y, IntArg3 = width, IntArg4 = height });
    public void SetPipeline(PipelineHandle pipeline) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.SetPipeline, Pipeline = pipeline });
    public void SetUniformInt(string name, int value) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformInt, UniformName = name, IntArg = value });
    public void SetUniformFloat(string name, float value) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformFloat, UniformName = name, FloatArg = value });
    public void SetUniformVec2(string name, Vector2 value) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformVec2, UniformName = name, VecArg = new Vector4(value, 0, 0) });
    public void SetUniformVec3(string name, Vector3 value) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformVec3, UniformName = name, VecArg = new Vector4(value, 0) });
    public void SetUniformVec4(string name, Vector4 value) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformVec4, UniformName = name, VecArg = value });
    public void SetUniformMatrix4(string name, in Matrix4x4 matrix) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.UniformMat4, UniformName = name, MatArg = matrix });
    public void BindTexture(int slot, TextureHandle texture) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.BindTexture, IntArg = slot, Texture = texture });
    public void BindUniformBuffer(int bindingIndex, BufferHandle buffer) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.BindUniformBuffer, IntArg = bindingIndex, Buffer = buffer });
    public void DrawMesh(MeshHandle mesh, ulong sortKey = 0) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.DrawMesh, Mesh = mesh, SortKey = sortKey });
    public void DrawMeshInstanced(MeshHandle mesh, int instanceCount, ulong sortKey = 0) => _commands.Add(new RhiCmdEntry { Op = RhiCmdOp.DrawMeshInstanced, Mesh = mesh, IntArg = instanceCount, SortKey = sortKey });
}
