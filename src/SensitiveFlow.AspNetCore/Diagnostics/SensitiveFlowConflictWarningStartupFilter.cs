using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using SensitiveFlow.Diagnostics.Conflicts;

namespace SensitiveFlow.AspNetCore.Diagnostics;

/// <summary>
/// Startup filter that runs once when the request pipeline is built and emits warnings
/// about likely misconfigurations the user may not be aware of.
/// </summary>
/// <remarks>
/// Used to surface conflicts that the DI extensions intentionally avoid overwriting
/// (e.g. an <c>IPseudonymizer</c> the application registered before
/// <c>AddSensitiveFlowWeb</c> ran). The DI extensions use <c>TryAdd*</c> so existing
/// registrations win, which is the safer default — but without this warning the user
/// would have no signal that the library's intended registration was skipped.
/// </remarks>
internal sealed class SensitiveFlowConflictWarningStartupFilter : IStartupFilter
{
    private readonly SensitiveFlowConflictReport _report;
    private readonly ILogger<SensitiveFlowConflictWarningStartupFilter> _logger;

    public SensitiveFlowConflictWarningStartupFilter(
        SensitiveFlowConflictReport report,
        ILogger<SensitiveFlowConflictWarningStartupFilter> logger)
    {
        _report = report ?? throw new ArgumentNullException(nameof(report));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        foreach (var conflict in _report.Conflicts)
        {
            _logger.LogWarning(
                "[SensitiveFlow] {Code}: {Message}",
                conflict.Code,
                conflict.Message);
        }

        return next;
    }
}
