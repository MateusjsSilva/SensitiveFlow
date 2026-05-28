using Microsoft.Extensions.DependencyInjection;

namespace SensitiveFlow.Diagnostics.Conflicts;

/// <summary>
/// Inspects an <see cref="IServiceCollection"/> for host-owned registrations the
/// library's <c>TryAdd*</c> extensions intentionally skip, and writes the findings
/// into a <see cref="SensitiveFlowConflictReport"/>.
/// </summary>
/// <remarks>
/// Lives in the diagnostics package — same neighbourhood as the
/// <c>SensitiveFlowConfigurationValidator</c> — so the full picture of "what's
/// wrong with this DI graph" sits in one place. Composition packages call
/// <see cref="Detect"/> and forward the result to their startup logging filter.
/// </remarks>
public static class SensitiveFlowConflictDetector
{
    /// <summary>
    /// Scans <paramref name="services"/> for known conflict patterns and appends each
    /// finding to <paramref name="report"/>. Idempotent on conflict code.
    /// </summary>
    /// <remarks>
    /// Types are resolved by string-qualified name so the detector can run from a
    /// package that does not directly reference <c>SensitiveFlow.Core</c> or
    /// <c>StackExchange.Redis</c>. Missing types are treated as "no conflict possible"
    /// — they simply aren't checked.
    /// </remarks>
    public static void Detect(IServiceCollection services, SensitiveFlowConflictReport report)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(report);

        var pseudonymizerType = Type.GetType("SensitiveFlow.Core.Interfaces.IPseudonymizer, SensitiveFlow.Core");
        if (pseudonymizerType is not null
            && services.Any(d => d.ServiceType == pseudonymizerType))
        {
            report.Add(
                "SF-DI-001",
                "A pre-existing IPseudonymizer registration was found. SensitiveFlow will respect it (TryAdd) instead of registering its default. " +
                "If this is unintentional, remove the prior registration before composing SensitiveFlow.");
        }

        var multiplexerType = Type.GetType("StackExchange.Redis.IConnectionMultiplexer, StackExchange.Redis");
        if (multiplexerType is not null
            && services.Any(d => d.ServiceType == multiplexerType))
        {
            report.Add(
                "SF-DI-002",
                "A pre-existing IConnectionMultiplexer registration was found. SensitiveFlow will reuse it (TryAdd) instead of opening a second Redis connection. " +
                "This is the recommended pattern — no action needed unless the prior connection was intended for a different cluster.");
        }

        var auditContextType = Type.GetType("SensitiveFlow.Core.Interfaces.IAuditContext, SensitiveFlow.Core");
        if (auditContextType is not null)
        {
            var nullContextType = Type.GetType("SensitiveFlow.EFCore.Context.NullAuditContext, SensitiveFlow.EFCore");
            // Existing audit context is fine if it is the library's NullAuditContext fallback —
            // AddSensitiveFlowAspNetCore unconditionally replaces it later. Only warn on third-party impls.
            var existing = services.FirstOrDefault(d => d.ServiceType == auditContextType);
            if (existing is not null
                && existing.ImplementationType != nullContextType
                && existing.ImplementationInstance?.GetType() != nullContextType)
            {
                report.Add(
                    "SF-DI-003",
                    "A pre-existing IAuditContext registration was found. AddSensitiveFlowAspNetCore() will REPLACE it with HttpAuditContext. " +
                    "If you wanted to keep your custom context, do not enable AspNetCoreContext on AddSensitiveFlowWeb().");
            }
        }
    }
}
