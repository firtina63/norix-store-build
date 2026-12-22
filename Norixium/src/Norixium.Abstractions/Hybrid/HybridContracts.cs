using System.Collections.Generic;

namespace Norixium.Abstractions.Hybrid;

public enum NorixiumAsyncJobStatus : byte
{
    Queued = 0,
    Running = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4
}

public sealed record NorixiumAsyncJobSnapshot(
    string Id,
    string Name,
    string Category,
    NorixiumAsyncJobStatus Status,
    int ProgressPercent,
    string Stage,
    double ElapsedSeconds,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string? ResultJson,
    string? ErrorMessage);

public interface INorixiumAsyncJobQueue : IDisposable
{
    int ActiveJobCount { get; }
    string Enqueue(
        string name,
        string category,
        Func<Action<int, string>, CancellationToken, Task<object?>> work,
        bool gpuExclusive = false);
    NorixiumAsyncJobSnapshot? GetJob(string jobId);
    IReadOnlyList<NorixiumAsyncJobSnapshot> ListJobs(int maxCount = 30);
    bool Cancel(string jobId);
}

public enum NorixiumDiagnosticSeverity : byte
{
    Info = 0,
    Warning = 1,
    Error = 2,
    Critical = 3
}

public sealed record NorixiumDiagnosticEntry(
    string Id,
    NorixiumDiagnosticSeverity Severity,
    string Subsystem,
    string Title,
    string Message,
    string StackTrace,
    bool Resolved,
    DateTimeOffset TimestampUtc);

public sealed record NorixiumSelfTestItem(
    string Name,
    string Status,
    string Detail);

public sealed record NorixiumHardwareSnapshot(
    string OsDescription,
    string RuntimeVersion,
    int CpuCores,
    double DiskFreeGb,
    bool HasNvidiaGpu,
    string GpuName,
    double VramTotalGb,
    double VramFreeGb,
    string GpuDriverVersion,
    bool PythonFound,
    string PythonPath,
    DateTimeOffset CapturedAtUtc);

public interface INorixiumDiagnosticsHub
{
    int OpenErrorCount { get; }
    NorixiumDiagnosticEntry Record(
        NorixiumDiagnosticSeverity severity,
        string subsystem,
        string title,
        string message,
        string stackTrace = "");
    IReadOnlyList<NorixiumDiagnosticEntry> List(bool? onlyOpen = null, int limit = 100);
    bool SetResolved(string entryId, bool resolved);
    int Clear(bool onlyResolved = false);
    NorixiumHardwareSnapshot ProbeHardware(string? rootDir = null, string? preferredPython = null);
    IReadOnlyList<NorixiumSelfTestItem> RunSelfTest(string? rootDir = null, string? preferredPython = null);
    string ExportMarkdownReport(bool onlyOpen = true);
}

public sealed record NorixiumTokenRecord(
    string Id,
    string Name,
    IReadOnlyList<string> Scopes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? LastUsedUtc,
    bool Revoked);

public sealed record NorixiumIssuedToken(
    string Id,
    string Name,
    string RawToken,
    IReadOnlyList<string> Scopes);

public interface INorixiumTokenAuthority
{
    string EnsureMasterToken();
    NorixiumIssuedToken IssueToken(string name, IReadOnlyList<string>? scopes = null);
    bool Verify(string? rawToken, string requiredScope, out NorixiumTokenRecord? record);
    IReadOnlyList<NorixiumTokenRecord> ListTokens();
    bool Revoke(string tokenId);
}

public sealed record NorixiumAiTaskRequest(
    string TaskType,
    string? Prompt = null,
    string? InputFilePath = null,
    Dictionary<string, string>? Parameters = null);

public sealed record NorixiumAiTaskResult(
    bool Success,
    string TaskType,
    string Message,
    string? OutputFilePath = null,
    string? PayloadJson = null);

public interface INorixiumAiBackend : IDisposable
{
    string BackendName { get; }
    bool IsRunning { get; }
    Task<bool> CheckHealthAsync(CancellationToken ct = default);
    Task<NorixiumAiTaskResult> ExecuteAsync(
        NorixiumAiTaskRequest request,
        Action<int, string>? onProgress = null,
        CancellationToken ct = default);
}
