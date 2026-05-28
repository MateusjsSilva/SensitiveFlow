namespace SensitiveFlow.Diagnostics.Conflicts;

/// <summary>
/// Conflict diagnostics collected during DI registration and later replayed as
/// warning logs (e.g. by the AspNetCore startup filter) when an
/// <see cref="Microsoft.Extensions.Logging.ILogger"/> becomes available.
/// </summary>
/// <remarks>
/// <para>
/// Sits alongside <c>SensitiveFlowConfigurationValidator</c> in the diagnostics
/// package because both surface registration issues. The distinction:
/// <list type="bullet">
/// <item><c>SF-CONFIG-***</c> codes describe <i>invalid</i> configuration discovered
/// when <c>ValidateSensitiveFlow()</c> runs.</item>
/// <item><c>SF-DI-***</c> codes describe <i>registration-order</i> situations where
/// the library's <c>TryAdd*</c> calls intentionally skipped because the host owned
/// the service first — silent without this report.</item>
/// </list>
/// </para>
/// <para>
/// Held as a DI singleton. Producers add conflicts at registration time; consumers
/// (typically an <c>IStartupFilter</c>) read them after the provider is built.
/// </para>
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
