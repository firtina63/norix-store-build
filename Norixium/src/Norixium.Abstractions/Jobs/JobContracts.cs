namespace Norixium.Abstractions.Jobs;

public enum JobPriority : byte
{
    Critical = 0,
    High = 1,
    Normal = 2,
    Background = 3
}

public readonly struct JobHandle
{
    public readonly object? Node;
    public bool IsValid => Node is not null;
    public static readonly JobHandle Completed = default;
    public JobHandle(object? node) => Node = node;
}

public interface INorixiumJobScheduler : IDisposable
{
    int WorkerCount { get; }
    int PendingJobs { get; }
    long CompletedJobs { get; }
    long FaultedJobs { get; }

    event Action<Exception>? JobFaulted;

    JobHandle Schedule(Action work, JobHandle dependency = default, JobPriority priority = JobPriority.Normal);
    JobHandle ScheduleParallelFor(int count, int batchSize, Action<int, int> rangeWork, JobHandle dependency = default, JobPriority priority = JobPriority.Normal);
    JobHandle CombineDependencies(params JobHandle[] dependencies);
    bool IsCompleted(JobHandle handle);
    bool Complete(JobHandle handle, int timeoutMilliseconds = -1);
    void PostToMainThread(Action action);
    int DrainMainThread(double budgetMilliseconds = 4.0);
}
