using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Norixium.Abstractions.Hybrid;

namespace Norixium.HybridAI.Jobs;

/// <summary>
/// Uzun suren AI / GPU / 3D / dosya gorevleri icin non-blocking asenkron is kuyrugu.
/// Norixium'un gercek zamanli 60+ FPS kare dongusunu ve UI thread'ini asla kilitlemez.
/// </summary>
public sealed class NorixiumAsyncJobQueue : INorixiumAsyncJobQueue
{
    private sealed class JobState : IDisposable
    {
        public required string Id { get; init; }
        public required string Name { get; init; }
        public required string Category { get; init; }
        public DateTimeOffset CreatedAtUtc { get; } = DateTimeOffset.UtcNow;
        public CancellationTokenSource Cts { get; } = new();
        public Stopwatch Watch { get; } = Stopwatch.StartNew();
        public readonly object Sync = new();

        public NorixiumAsyncJobStatus Status = NorixiumAsyncJobStatus.Queued;
        public int ProgressPercent;
        public string Stage = "Kuyruğa alındı...";
        public DateTimeOffset UpdatedAtUtc = DateTimeOffset.UtcNow;
        public string? ResultJson;
        public string? ErrorMessage;
        public double FinalElapsedSeconds;

        public NorixiumAsyncJobSnapshot ToSnapshot()
        {
            lock (Sync)
            {
                double elapsed = Status is NorixiumAsyncJobStatus.Queued or NorixiumAsyncJobStatus.Running
                    ? Math.Round(Watch.Elapsed.TotalSeconds, 2)
                    : FinalElapsedSeconds;
                return new NorixiumAsyncJobSnapshot(
                    Id, Name, Category, Status, ProgressPercent, Stage,
                    elapsed, CreatedAtUtc, UpdatedAtUtc, ResultJson, ErrorMessage);
            }
        }

        public void Dispose() => Cts.Dispose();
    }

    private readonly ConcurrentDictionary<string, JobState> _jobs = new();
    private readonly SemaphoreSlim _generalGate;
    private readonly SemaphoreSlim _gpuGate = new(1, 1);
    private readonly INorixiumDiagnosticsHub? _diagnostics;
    private readonly CancellationTokenSource _shutdownCts = new();
    private int _disposed;
    private static readonly JsonSerializerOptions CamelJsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public int ActiveJobCount
        => _jobs.Values.Count(j => j.Status is NorixiumAsyncJobStatus.Queued or NorixiumAsyncJobStatus.Running);

    public NorixiumAsyncJobQueue(int maxConcurrentJobs = 4, INorixiumDiagnosticsHub? diagnostics = null)
    {
        _generalGate = new SemaphoreSlim(Math.Max(1, maxConcurrentJobs), Math.Max(1, maxConcurrentJobs));
        _diagnostics = diagnostics;
    }

    public string Enqueue(
        string name,
        string category,
        Func<Action<int, string>, CancellationToken, Task<object?>> work,
        bool gpuExclusive = false)
    {
        ObjectDisposedException.ThrowIf(_disposed != 0, this);
        ArgumentNullException.ThrowIfNull(work);

        string id = "job_" + Guid.NewGuid().ToString("N")[..10];
        var st = new JobState
        {
            Id = id,
            Name = string.IsNullOrWhiteSpace(name) ? "Norixium Job" : name.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "general" : category.Trim()
        };

        TrimOldJobs();
        _jobs[id] = st;

        _ = Task.Run(() => ExecuteJobAsync(st, work, gpuExclusive));
        return id;
    }

    public NorixiumAsyncJobSnapshot? GetJob(string jobId)
        => _jobs.TryGetValue(jobId, out var st) ? st.ToSnapshot() : null;

    public IReadOnlyList<NorixiumAsyncJobSnapshot> ListJobs(int maxCount = 30)
        => _jobs.Values
            .OrderByDescending(j => j.CreatedAtUtc)
            .Take(Math.Max(1, maxCount))
            .Select(j => j.ToSnapshot())
            .ToArray();

    public bool Cancel(string jobId)
    {
        if (!_jobs.TryGetValue(jobId, out var st)) return false;
        lock (st.Sync)
        {
            if (st.Status is not (NorixiumAsyncJobStatus.Queued or NorixiumAsyncJobStatus.Running))
                return false;
            st.Stage = "İptal ediliyor...";
            st.UpdatedAtUtc = DateTimeOffset.UtcNow;
        }
        try { st.Cts.Cancel(); } catch { }
        return true;
    }

    private async Task ExecuteJobAsync(
        JobState st,
        Func<Action<int, string>, CancellationToken, Task<object?>> work,
        bool gpuExclusive)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(st.Cts.Token, _shutdownCts.Token);
        CancellationToken ct = linked.Token;

        bool acquiredGeneral = false;
        bool acquiredGpu = false;
        try
        {
            await _generalGate.WaitAsync(ct).ConfigureAwait(false);
            acquiredGeneral = true;

            if (gpuExclusive)
            {
                lock (st.Sync) { st.Stage = "GPU sırası bekleniyor..."; st.UpdatedAtUtc = DateTimeOffset.UtcNow; }
                await _gpuGate.WaitAsync(ct).ConfigureAwait(false);
                acquiredGpu = true;
            }

            lock (st.Sync)
            {
                st.Status = NorixiumAsyncJobStatus.Running;
                st.ProgressPercent = 5;
                st.Stage = "Başlatıldı...";
                st.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }

            void Report(int pct, string stage)
            {
                lock (st.Sync)
                {
                    if (st.Status != NorixiumAsyncJobStatus.Running) return;
                    st.ProgressPercent = Math.Clamp(pct, 0, 100);
                    st.Stage = string.IsNullOrWhiteSpace(stage) ? st.Stage : stage;
                    st.UpdatedAtUtc = DateTimeOffset.UtcNow;
                }
            }

            object? result = await work(Report, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            string? resultJson = result is null
                ? null
                : (result is string s ? s : JsonSerializer.Serialize(result, CamelJsonOpts));

            lock (st.Sync)
            {
                st.Status = NorixiumAsyncJobStatus.Completed;
                st.ProgressPercent = 100;
                st.Stage = "Tamamlandı.";
                st.ResultJson = resultJson;
                st.Watch.Stop();
                st.FinalElapsedSeconds = Math.Round(st.Watch.Elapsed.TotalSeconds, 2);
                st.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
        }
        catch (OperationCanceledException)
        {
            lock (st.Sync)
            {
                st.Status = NorixiumAsyncJobStatus.Cancelled;
                st.Stage = "İptal edildi.";
                st.Watch.Stop();
                st.FinalElapsedSeconds = Math.Round(st.Watch.Elapsed.TotalSeconds, 2);
                st.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
        }
        catch (Exception ex)
        {
            _diagnostics?.Record(
                NorixiumDiagnosticSeverity.Error,
                $"AsyncJob:{st.Category}",
                $"Görev Hatası: {st.Name}",
                ex.Message,
                ex.ToString());

            lock (st.Sync)
            {
                st.Status = NorixiumAsyncJobStatus.Failed;
                st.ErrorMessage = ex.Message;
                st.Stage = $"Hata: {ex.Message}";
                st.Watch.Stop();
                st.FinalElapsedSeconds = Math.Round(st.Watch.Elapsed.TotalSeconds, 2);
                st.UpdatedAtUtc = DateTimeOffset.UtcNow;
            }
        }
        finally
        {
            if (acquiredGpu) _gpuGate.Release();
            if (acquiredGeneral) _generalGate.Release();
        }
    }

    private void TrimOldJobs()
    {
        if (_jobs.Count <= 60) return;
        var finishedOld = _jobs.Values
            .Where(j => j.Status is NorixiumAsyncJobStatus.Completed or NorixiumAsyncJobStatus.Failed or NorixiumAsyncJobStatus.Cancelled)
            .OrderBy(j => j.CreatedAtUtc)
            .Take(20)
            .ToArray();
        foreach (var j in finishedOld)
        {
            if (_jobs.TryRemove(j.Id, out var rem)) rem.Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _shutdownCts.Cancel(); } catch { }
        foreach (var j in _jobs.Values)
        {
            try { j.Cts.Cancel(); j.Dispose(); } catch { }
        }
        _jobs.Clear();
        _generalGate.Dispose();
        _gpuGate.Dispose();
        _shutdownCts.Dispose();
    }
}
