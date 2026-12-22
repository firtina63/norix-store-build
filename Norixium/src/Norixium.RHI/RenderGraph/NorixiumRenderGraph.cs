using Norixium.Abstractions.Rhi;
using Norixium.RHI.CommandBuffer;

namespace Norixium.RHI.RenderGraph;

public sealed class RenderPassNode(
    string name,
    string[] reads,
    string[] writes,
    bool hasSideEffects,
    Action<INorixiumCommandList, INorixiumRhiDevice> record)
{
    public string Name { get; } = name;
    public string[] Reads { get; } = reads;
    public string[] Writes { get; } = writes;
    public bool HasSideEffects { get; } = hasSideEffects;
    public Action<INorixiumCommandList, INorixiumRhiDevice> Record { get; } = record;
}

public sealed class NorixiumRenderGraph
{
    public const string BackbufferResource = "Backbuffer";

    private readonly List<RenderPassNode> _passes = new();
    private readonly List<RenderPassNode> _compiled = new();
    private readonly NorixiumCommandList _cmd = new();
    private bool _dirty = true;

    public IReadOnlyList<string> CompiledPassNames => _compiled.Select(p => p.Name).ToArray();
    public int CulledPassCount { get; private set; }

    public void AddPass(string name, string[] reads, string[] writes, Action<INorixiumCommandList, INorixiumRhiDevice> record, bool hasSideEffects = false)
    {
        _passes.Add(new RenderPassNode(name, reads, writes, hasSideEffects, record));
        _dirty = true;
    }

    public void Clear() { _passes.Clear(); _compiled.Clear(); CulledPassCount = 0; _dirty = true; }

    public void Compile(string finalTargetResource = BackbufferResource)
    {
        _compiled.Clear();
        int n = _passes.Count;
        if (n == 0) { CulledPassCount = 0; _dirty = false; return; }

        var writerOf = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < n; i++)
            foreach (var w in _passes[i].Writes) writerOf[w] = i;

        var alive = new bool[n];
        var revQueue = new Queue<int>();
        for (int i = 0; i < n; i++)
        {
            if (_passes[i].HasSideEffects || _passes[i].Writes.Contains(finalTargetResource, StringComparer.Ordinal))
            {
                alive[i] = true;
                revQueue.Enqueue(i);
            }
        }
        while (revQueue.Count > 0)
        {
            int cur = revQueue.Dequeue();
            foreach (var r in _passes[cur].Reads)
            {
                if (writerOf.TryGetValue(r, out int prod) && !alive[prod])
                {
                    alive[prod] = true;
                    revQueue.Enqueue(prod);
                }
            }
        }

        var adj = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
        var indeg = new int[n];
        int aliveCount = 0;
        for (int i = 0; i < n; i++)
        {
            if (!alive[i]) continue;
            aliveCount++;
            foreach (var r in _passes[i].Reads)
            {
                if (writerOf.TryGetValue(r, out int prod) && prod != i && alive[prod])
                {
                    adj[prod].Add(i);
                    indeg[i]++;
                }
            }
        }

        var q = new Queue<int>();
        for (int i = 0; i < n; i++) if (alive[i] && indeg[i] == 0) q.Enqueue(i);

        while (q.Count > 0)
        {
            int u = q.Dequeue();
            _compiled.Add(_passes[u]);
            foreach (int v in adj[u])
                if (--indeg[v] == 0) q.Enqueue(v);
        }

        if (_compiled.Count != aliveCount)
            throw new InvalidOperationException("NorixiumRenderGraph cycle detected among active render passes.");

        CulledPassCount = n - aliveCount;
        _dirty = false;
    }

    public void Execute(INorixiumRhiDevice device, string finalTargetResource = BackbufferResource)
    {
        if (_dirty) Compile(finalTargetResource);
        _cmd.Clear();
        for (int i = 0; i < _compiled.Count; i++) _compiled[i].Record(_cmd, device);
        device.ExecuteCommandList(_cmd);
    }
}
