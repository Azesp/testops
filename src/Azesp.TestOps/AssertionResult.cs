using System;
using System.Collections.Generic;
using System.Linq;
namespace Azesp.TestOps;

/// <summary>Outcome of a single API assertion.</summary>
public enum AssertionStatus { Passed, Failed, Cancelled, Unsafe }

/// <summary>
/// Result of running one <see cref="ApiAssertion"/>.
/// Body content is never stored; only redacted structural findings are recorded.
/// </summary>
public sealed record AssertionResult(
    string Name,
    AssertionStatus Status,
    int? ActualStatus = null,
    string? Failure = null,
    TimeSpan? Duration = null);

/// <summary>
/// Aggregated report from an <see cref="ApiRunner"/> execution.
/// </summary>
public sealed record RunReport(
    bool Success,
    IReadOnlyList<AssertionResult> Results,
    DateTimeOffset StartedAt,
    DateTimeOffset CompletedAt)
{
    public TimeSpan Duration => CompletedAt - StartedAt;
    public int PassedCount => Results.Count(r => r.Status == AssertionStatus.Passed);
    public int FailedCount => Results.Count(r => r.Status == AssertionStatus.Failed);
    public int CancelledCount => Results.Count(r => r.Status == AssertionStatus.Cancelled);
    public int UnsafeCount => Results.Count(r => r.Status == AssertionStatus.Unsafe);
}
