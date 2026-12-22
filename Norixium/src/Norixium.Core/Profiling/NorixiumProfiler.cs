using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Norixium.Abstractions.Systems;

namespace Norixium.Core.Profiling;

public readonly record struct ProfilerStat(string Name, long CallCount, double LastMs, double AverageMs, double MaxMs);

/// <summary>
/// Thread-safe hierarchical CPU scope profiler with rolling metrics and Chrome Trace (chrome://tracing) JSON export.
/// </summary>
public sealed class NorixiumProfiler : INorixiumProfiler
{
    private sealed class Bucket
    {
        public readonly object Sync = new();
        public long Calls;
        public double LastMs;
        public double TotalMs;
        public double MaxMs;
    }

    private readonly record struct TraceEvent(string Name, int ThreadId, double StartUs, double DurationUs);

    private sealed class ScopeToken(NorixiumProfiler profiler, string name, long startTicks) : IDisposable
    {
        private int _done;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) != 0) return;
            long end = Stopwatch.GetTimestamp();
            double durMs = (end - startTicks) * 1000.0 / Stopwatch.Frequency;
            double startUs = (startTicks - profiler._originTicks) * 1_000_000.0 / Stopwatch.Frequency;
            profiler.RecordInternal(name, Environment.CurrentManagedThreadId, startUs, durMs);
        }
    }

    private readonly long _originTicks = Stopwatch.GetTimestamp();
    private readonly ConcurrentDictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<TraceEvent> _traceRing = new();
    private const int MaxTraceEvents = 8192;

    public bool CaptureTraceEvents { get; set; } = true;

    public IDisposable BeginScope(string name) => new ScopeToken(this, name, Stopwatch.GetTimestamp());

    public void RecordSample(string name, double milliseconds)
        => RecordInternal(name, Environment.CurrentManagedThreadId, (Stopwatch.GetTimestamp() - _originTicks) * 1_000_000.0 / Stopwatch.Frequency, milliseconds);

    private void RecordInternal(string name, int tid, double startUs, double durMs)
    {
        var b = _buckets.GetOrAdd(name, _ => new Bucket());
        lock (b.Sync)
        {
            b.Calls++;
            b.LastMs = durMs;
            b.TotalMs += durMs;
            if (durMs > b.MaxMs) b.MaxMs = durMs;
        }
        if (CaptureTraceEvents)
        {
            _traceRing.Enqueue(new TraceEvent(name, tid, startUs, durMs * 1000.0));
            while (_traceRing.Count > MaxTraceEvents && _traceRing.TryDequeue(out _)) { }
        }
    }

    public IReadOnlyList<ProfilerStat> GetSnapshot()
    {
        var list = new List<ProfilerStat>(_buckets.Count);
        foreach (var kv in _buckets)
        {
            lock (kv.Value.Sync)
            {
                double avg = kv.Value.Calls > 0 ? kv.Value.TotalMs / kv.Value.Calls : 0;
                list.Add(new ProfilerStat(kv.Key, kv.Value.Calls, kv.Value.LastMs, avg, kv.Value.MaxMs));
            }
        }
        list.Sort((a, b) => b.AverageMs.CompareTo(a.AverageMs));
        return list;
    }

    public string ExportChromeTraceJson()
    {
        var sb = new StringBuilder(4096);
        sb.Append("{\"traceEvents\":[");
        bool first = true;
        foreach (var ev in _traceRing)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append("{\"name\":\"");
            sb.Append(ev.Name.Replace("\\", "\\\\").Replace("\"", "\\\""));
            sb.Append("\",\"ph\":\"X\",\"pid\":1,\"tid\":");
            sb.Append(ev.ThreadId);
            sb.Append(",\"ts\":");
            sb.Append(ev.StartUs.ToString("F2", CultureInfo.InvariantCulture));
            sb.Append(",\"dur\":");
            sb.Append(ev.DurationUs.ToString("F2", CultureInfo.InvariantCulture));
            sb.Append('}');
        }
        sb.Append("]}");
        return sb.ToString();
    }
}
