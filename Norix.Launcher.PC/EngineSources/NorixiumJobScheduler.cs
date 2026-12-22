using System.Collections.Concurrent;
using System.Diagnostics;
using Norixium.Abstractions.Jobs;

namespace Norixium.Core.Jobs;

/// <summary>
/// Production DAG Dependency Job Scheduler with 4 priority lanes, ParallelFor slicing,
/// barrier joins, work-helping Complete() with deadlock timeout guard, fault capture, and MainThread dispatch.
/// </summary>
public sealed class NorixiumJobScheduler : INorixiumJobScheduler
{
    private sealed class JobNode
    {
        public Action? Work;
        public JobPriority Priority;
        public int UnmetDeps;
        public int RemainingItems = 1;
        public readonly object Lock = new();
        public List<JobNode>? Dependents;
        public volatile bool Completed;
    }

    private readonly ConcurrentQueue<JobNode>[] _lanes =
    [
        new ConcurrentQueue<JobNode>(),
        new ConcurrentQueue<JobNode>(),
        new ConcurrentQueue<JobNode>(),
        new ConcurrentQueue<JobNode>()
    ];
    private readonly ConcurrentQueue<Action> _mainQueue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Thread[] _workers;
    private int _pending;
    private long _completed;
    private long _faulted;

    public int WorkerCount { get; }
    public int PendingJobs => Volatile.Read(ref _pending);
    public long CompletedJobs => Volatile.Read(ref _completed);
    public long FaultedJobs => Volatile.Read(ref _faulted);
    public event Action<Exception>? JobFaulted;

    public NorixiumJobScheduler(int? workerCount = null)
    {
        WorkerCount = Math.Max(2, workerCount ?? Math.Max(2, Environment.ProcessorCount - 2));
        _workers = new Thread[WorkerCount];
        for (int i = 0; i < WorkerCount; i++)
        {
            _workers[i] = new Thread(WorkerLoop)
            {
                IsBackground = true,
                Name = $"NorixiumWorker-{i}"
            };
            _workers[i].Start();
        }
    }

    public JobHandle Schedule(Action work, JobHandle dependency = default, JobPriority priority = JobPriority.Normal)
    {
        var node = new JobNode { Work = work, Priority = priority };
        if (dependency.Node is JobNode dep) AttachDependency(dep, node);
        else EnqueueReady(node);
        return new JobHandle(node);
    }

    public JobHandle ScheduleParallelFor(int count, int batchSize, Action<int, int> rangeWork, JobHandle dependency = default, JobPriority priority = JobPriority.Normal)
    {
        if (count <= 0) return dependency;
        batchSize = Math.Max(1, batchSize);
        int batches = (count + batchSize - 1) / batchSize;

        var barrier = new JobNode { Priority = priority, RemainingItems = batches };
        for (int b = 0; b < batches; b++)
        {
            int start = b * batchSize;
            int end = Math.Min(count, start + batchSize);
            var slice = new JobNode
            {
                Priority = priority,
                Work = () =>
                {
                    try { rangeWork(start, end); }
                    finally
                    {
                        if (Interlocked.Decrement(ref barrier.RemainingItems) == 0)
                            MarkCompleted(barrier);
                    }
                }
            };
            if (dependency.Node is JobNode dep) AttachDependency(dep, slice);
            else EnqueueReady(slice);
        }
        return new JobHandle(barrier);
    }

    public JobHandle CombineDependencies(params JobHandle[] dependencies)
    {
        var barrier = new JobNode { Priority = JobPriority.Critical, Work = null };
        int attached = 0;
        foreach (var h in dependencies)
        {
            if (h.Node is JobNode dep && !dep.Completed)
            {
                lock (dep.Lock)
                {
                    if (!dep.Completed)
                    {
                        Interlocked.Increment(ref barrier.UnmetDeps);
                        dep.Dependents ??= new List<JobNode>(2);
                        dep.Dependents.Add(barrier);
                        attached++;
                    }
                }
            }
        }
        if (attached == 0) barrier.Completed = true;
        return new JobHandle(barrier);
    }

    public bool IsCompleted(JobHandle handle) => handle.Node is not JobNode n || n.Completed;

    public bool Complete(JobHandle handle, int timeoutMilliseconds = -1)
    {
        if (handle.Node is not JobNode target) return true;
        long startTicks = timeoutMilliseconds >= 0 ? Stopwatch.GetTimestamp() : 0;
        double ticksPerMs = Stopwatch.Frequency / 1000.0;
        var spin = new SpinWait();

        while (!target.Completed)
        {
            if (TryDequeueReady(out var ready))
                ExecuteNode(ready!);
            else
                spin.SpinOnce();

            if (timeoutMilliseconds >= 0 && (Stopwatch.GetTimestamp() - startTicks) / ticksPerMs >= timeoutMilliseconds)
                return target.Completed;
        }
        return true;
    }

    public void PostToMainThread(Action action) => _mainQueue.Enqueue(action);

    public int DrainMainThread(double budgetMilliseconds = 4.0)
    {
        long t0 = Stopwatch.GetTimestamp();
        double ticksPerMs = Stopwatch.Frequency / 1000.0;
        int ran = 0;
        while (_mainQueue.TryDequeue(out var act))
        {
            act();
            ran++;
            if (budgetMilliseconds > 0 && (Stopwatch.GetTimestamp() - t0) / ticksPerMs >= budgetMilliseconds)
                break;
        }
        return ran;
    }

    private void AttachDependency(JobNode dep, JobNode child)
    {
        bool readyNow = false;
        lock (dep.Lock)
        {
            if (dep.Completed) readyNow = true;
            else
            {
                Interlocked.Increment(ref child.UnmetDeps);
                dep.Dependents ??= new List<JobNode>(2);
                dep.Dependents.Add(child);
            }
        }
        if (readyNow) EnqueueReady(child);
    }

    private void EnqueueReady(JobNode node)
    {
        if (node.Work is null) { MarkCompleted(node); return; }
        Interlocked.Increment(ref _pending);
        _lanes[(int)node.Priority].Enqueue(node);
        _signal.Release();
    }

    private void WorkerLoop()
    {
        var ct = _cts.Token;
        while (!ct.IsCancellationRequested)
        {
            try { _signal.Wait(ct); }
            catch (OperationCanceledException) { break; }
            if (TryDequeueReady(out var node)) ExecuteNode(node!);
        }
    }

    private bool TryDequeueReady(out JobNode? node)
    {
        for (int i = 0; i < _lanes.Length; i++)
            if (_lanes[i].TryDequeue(out node)) return true;
        node = null;
        return false;
    }

    private void ExecuteNode(JobNode node)
    {
        try
        {
            node.Work?.Invoke();
            Interlocked.Increment(ref _completed);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _faulted);
            JobFaulted?.Invoke(ex);
        }
        finally
        {
            Interlocked.Decrement(ref _pending);
            MarkCompleted(node);
        }
    }

    private void MarkCompleted(JobNode node)
    {
        List<JobNode>? wake;
        lock (node.Lock)
        {
            if (node.Completed) return;
            node.Completed = true;
            wake = node.Dependents;
            node.Dependents = null;
        }
        if (wake is null) return;
        for (int i = 0; i < wake.Count; i++)
        {
            var child = wake[i];
            if (Interlocked.Decrement(ref child.UnmetDeps) == 0)
                EnqueueReady(child);
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        foreach (var w in _workers) w.Join(300);
        _signal.Dispose();
        _cts.Dispose();
    }
}
