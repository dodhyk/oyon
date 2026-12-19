namespace Oyon.ComparisonEngine;

/// <summary>
/// Boundary for the future Data Change Detection / Diff Checker engine.
/// Decoupled from key management and credential storage details.
/// </summary>
public interface IComparisonEngine
{
    Task<ComparisonSummary> CompareAsync(
        Guid sourceConnectionId,
        Guid targetConnectionId,
        CancellationToken cancellationToken = default);
}

public sealed record ComparisonSummary(
    Guid SourceConnectionId,
    Guid TargetConnectionId,
    DateTimeOffset ExecutedAtUtc,
    int DifferenceCount);
