namespace SensitiveFlow.AspNetCore.Diagnostics;

/// <summary>
/// Conflict diagnostics collected during DI registration and later replayed as warning
/// logs by <see cref="SensitiveFlowConflictWarningStartupFilter"/>.
/// </summary>
/// <remarks>
/// Conflicts are recorded at <c>Add*</c> time, when <see cref="Microsoft.Extensions.Logging.ILogger"/>
/// is not yet resolvable. The report is held as a singleton and consumed during pipeline
/// build, when logging is available.
/// </remarks>
public sealed class SensitiveFlowConflictReport
{
    private readonly List<SensitiveFlowConflict> _conflicts = [];

    /// <summary>Recorded conflicts in registration order.</summary>
    public IReadOnlyList<SensitiveFlowConflict> Conflicts => _conflicts;

    /// <summary>
    /// Records a conflict. Idempotent on <paramref name="code"/>: the same code is not
    /// reported twice (callers can blindly add without dedup).
    /// </summary>
    public void Add(string code, string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        if (_conflicts.Any(c => c.Code == code))
        {
            return;
        }

        _conflicts.Add(new SensitiveFlowConflict(code, message));
    }
}

/// <summary>A single conflict detected during DI registration.</summary>
public readonly record struct SensitiveFlowConflict(string Code, string Message);
