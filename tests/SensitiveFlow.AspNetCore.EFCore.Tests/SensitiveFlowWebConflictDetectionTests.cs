using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SensitiveFlow.Anonymization.Pseudonymizers;
using SensitiveFlow.AspNetCore.EFCore.Extensions;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Diagnostics.Conflicts;

namespace SensitiveFlow.AspNetCore.EFCore.Tests;

/// <summary>
/// Tests for the SF-DI-00x conflict warnings emitted when AddSensitiveFlowWeb detects
/// that a host-owned registration will prevent the library from registering its default.
/// </summary>
public sealed class SensitiveFlowWebConflictDetectionTests
{
    [Fact]
    public void AddSensitiveFlowWeb_WithPreExistingPseudonymizer_RecordsSF_DI_001()
    {
        // App registered its own pseudonymizer before composing SensitiveFlow.
        // The library's TryAdd skips silently — the report makes that visible at startup.
        var services = new ServiceCollection();
        services.AddSingleton<IPseudonymizer>(new HmacPseudonymizer("preexisting-secret-key-32-bytes!!!"));

        services.AddSensitiveFlowWeb(opts => opts.EnableAspNetCoreContext());

        var provider = services.BuildServiceProvider();
        var report = provider.GetRequiredService<SensitiveFlowConflictReport>();
        report.Conflicts.Should().Contain(c => c.Code == "SF-DI-001");
    }

    [Fact]
    public void AddSensitiveFlowWeb_WithoutConflicts_RecordsNothing()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowWeb(opts => opts.EnableAspNetCoreContext());

        var provider = services.BuildServiceProvider();
        // The report singleton is registered by AddSensitiveFlowAspNetCore (TryAdd), but stays empty
        // when there are no conflicts to surface.
        var report = provider.GetService<SensitiveFlowConflictReport>();
        report?.Conflicts.Should().BeEmpty();
    }

    [Fact]
    public void SensitiveFlowConflictReport_DeduplicatesByCode()
    {
        var report = new SensitiveFlowConflictReport();
        report.Add("SF-DI-001", "first message");
        report.Add("SF-DI-001", "second message — should not be added");
        report.Add("SF-DI-002", "different code");

        report.Conflicts.Should().HaveCount(2);
        report.Conflicts.Should().Contain(c => c.Code == "SF-DI-001" && c.Message == "first message");
    }

    [Fact]
    public void AddSensitiveFlowWeb_WithIConfiguration_BindsProfile()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Profile"] = "Strict" })
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlowWeb(configuration, _ => { });

        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }

    [Fact]
    public void AddSensitiveFlowWeb_ConfigureCallbackOverridesProfileFromConfig()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Profile"] = "Development" })
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlowWeb(configuration, opts => opts.UseProfile(SensitiveFlowProfile.Strict));

        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }
}
