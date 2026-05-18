using SensitiveFlow.Audit;
using SensitiveFlow.Audit.EFCore;
using SensitiveFlow.Audit.EFCore.Alerts;

namespace ECommerce.Production.Sample.Services;

/// <summary>
/// Service for real-time alerting on suspicious patterns.
/// </summary>
public class AlertingService
{
    private readonly List<RealTimeAlertPolicy> _policies;
    private readonly ILogger<AlertingService> _logger;

    /// <summary>Initializes a new instance of the <see cref="AlertingService"/> class.</summary>
    public AlertingService(
        List<RealTimeAlertPolicy> policies,
        ILogger<AlertingService> logger)
    {
        _policies = policies;
        _logger = logger;
    }

    /// <summary>
    /// Check for bulk delete pattern (suspicious).
    /// </summary>
    public bool CheckBulkDeletePattern(int deleteCount, TimeSpan timeWindow)
    {
        var policy = _policies.FirstOrDefault(p => p.PatternType == AlertPatternType.BulkDelete);
        if (policy == null || !policy.Enabled)
            return false;

        if (deleteCount >= policy.Threshold && timeWindow <= policy.TimeWindow)
        {
            _logger.LogCritical(
                "ALERT: Bulk delete detected! {DeleteCount} deletes in {TimeWindow}",
                deleteCount, timeWindow);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Check for multiple IP addresses per subject (suspicious access).
    /// </summary>
    public bool CheckMultipleIpsPattern(int uniqueIpCount, TimeSpan timeWindow)
    {
        var policy = _policies.FirstOrDefault(p => p.PatternType == AlertPatternType.MultipleIps);
        if (policy == null || !policy.Enabled)
            return false;

        if (uniqueIpCount >= policy.Threshold && timeWindow <= policy.TimeWindow)
        {
            _logger.LogWarning(
                "ALERT: Multiple IPs detected! {UniqueIpCount} unique IPs in {TimeWindow}",
                uniqueIpCount, timeWindow);
            return true;
        }

        return false;
    }
}
