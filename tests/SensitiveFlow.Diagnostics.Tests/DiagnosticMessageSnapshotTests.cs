using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Anonymization.Pseudonymizers;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Diagnostics.Conflicts;
using SensitiveFlow.Diagnostics.Validation;

namespace SensitiveFlow.Diagnostics.Tests;

/// <summary>
/// Snapshot-style tests that lock down the user-visible message text emitted by the
/// configuration validator and the conflict detector. These strings are part of the
/// public contract — users grep for them in logs, link them in runbooks, and write
/// suppressors against them. Wording drift breaks those workflows silently.
/// </summary>
/// <remarks>
/// We use exact string assertions instead of a snapshot library to avoid pulling in
/// Verify (and its surrounding tooling). When a test fails here, update the asserted
/// string AND announce the change in the CHANGELOG under "Diagnostic message changes".
/// </remarks>
public sealed class DiagnosticMessageSnapshotTests
{
    [Fact]
    public void SF_CONFIG_001_MessageIsExact()
    {
        // Required-audit-store error: triggered when SensitiveFlowValidationOptions.RequireAuditStore=true
        // and no IAuditStore is registered.
        var validator = new SensitiveFlowConfigurationValidator(new SensitiveFlowValidationOptions
        {
            RequireAuditStore = true,
        });
        var services = new ServiceCollection().BuildServiceProvider();

        var report = validator.Validate(services);

        var diag = report.Diagnostics.Should().ContainSingle(d => d.Code == "SF-CONFIG-001").Subject;
        diag.Message.Should().Be(
            "No IAuditStore registration was found. " +
            "Register one via AddEfCoreAuditStore<TContext>() or AddInMemoryAuditStore() (dev only).");
        diag.Severity.Should().Be(SensitiveFlowDiagnosticSeverity.Error);
    }

    [Fact]
    public void SF_CONFIG_002_MessageIsExact()
    {
        var validator = new SensitiveFlowConfigurationValidator(new SensitiveFlowValidationOptions
        {
            RequireTokenStore = true,
        });
        var services = new ServiceCollection().BuildServiceProvider();

        var report = validator.Validate(services);

        var diag = report.Diagnostics.Should().ContainSingle(d => d.Code == "SF-CONFIG-002").Subject;
        diag.Message.Should().Be(
            "No durable ITokenStore registration was found. " +
            "Register one via AddEfCoreTokenStore<TContext>() or AddRedisTokenStore().");
        diag.Severity.Should().Be(SensitiveFlowDiagnosticSeverity.Error);
    }

    [Fact]
    public void SF_DI_001_MessageIsExact()
    {
        // Conflict path: host registered IPseudonymizer before our TryAdd. The detector must
        // record the conflict — its message text is documented in policies-discovery-health.md.
        var services = new ServiceCollection();
        services.AddSingleton<IPseudonymizer>(new HmacPseudonymizer("test-secret-key-32-bytes-minimum-!"));
        var report = new SensitiveFlowConflictReport();

        SensitiveFlowConflictDetector.Detect(services, report);

        var conflict = report.Conflicts.Should().ContainSingle(c => c.Code == "SF-DI-001").Subject;
        conflict.Message.Should().Be(
            "A pre-existing IPseudonymizer registration was found. SensitiveFlow will respect it (TryAdd) instead of registering its default. " +
            "If this is unintentional, remove the prior registration before composing SensitiveFlow.");
    }

    [Fact]
    public void DiagnosticCodesFollow_Naming_Convention()
    {
        // The SF-CONFIG- and SF-DI- prefixes are part of the contract. This guards against
        // accidental rename (e.g. someone introducing "SFCONFIG001") that would break greps.
        var validator = new SensitiveFlowConfigurationValidator(new SensitiveFlowValidationOptions
        {
            RequireAuditStore = true,
            RequireTokenStore = true,
        });
        var services = new ServiceCollection().BuildServiceProvider();
        var report = validator.Validate(services);

        report.Diagnostics
            .Should().OnlyContain(d => d.Code.StartsWith("SF-CONFIG-", StringComparison.Ordinal));
    }
}
