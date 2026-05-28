using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Policies;
using SensitiveFlow.Core.Profiles;
using SensitiveFlow.Logging.Configuration;
using SensitiveFlow.Logging.Extensions;
using SensitiveFlow.Logging.Loggers;
using SensitiveFlow.Logging.Redaction;

namespace SensitiveFlow.Logging.Tests;

public sealed class LoggingExtensionsTests
{
    [Fact]
    public void AddSensitiveFlowLogging_RegistersDefaultRedactor()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging();

        var provider = services.BuildServiceProvider();

        provider.GetService<ISensitiveValueRedactor>().Should().BeOfType<DefaultSensitiveValueRedactor>();
    }

    [Fact]
    public void AddSensitiveFlowLogging_RegistersAsSingleton()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging();

        var provider = services.BuildServiceProvider();

        var a = provider.GetRequiredService<ISensitiveValueRedactor>();
        var b = provider.GetRequiredService<ISensitiveValueRedactor>();

        a.Should().BeSameAs(b);
    }

    [Fact]
    public void AddSensitiveFlowLogging_DefaultMarker_IsRedacted()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging();

        var provider = services.BuildServiceProvider();
        var redactor = provider.GetRequiredService<ISensitiveValueRedactor>();

        redactor.Redact("anything").Should().Be("[REDACTED]");
    }

    [Fact]
    public void AddSensitiveFlowLogging_CustomMarker_UsedByRedactor()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging("***");

        var provider = services.BuildServiceProvider();
        var redactor = provider.GetRequiredService<ISensitiveValueRedactor>();

        redactor.Redact("anything").Should().Be("***");
    }

    [Fact]
    public void AddSensitiveFlowLogging_Options_RegistersPolicyRegistry()
    {
        var services = new ServiceCollection();
        var policies = new SensitiveFlowPolicyRegistry();
        policies.ForCategory(DataCategory.Contact).MaskInLogs();

        services.AddSensitiveFlowLogging(options =>
        {
            options.Policies = policies;
        });

        var provider = services.BuildServiceProvider();

        provider.GetRequiredService<SensitiveLoggingOptions>().Policies.Should().BeSameAs(policies);
    }

    [Fact]
    public void UseLoggingRedaction_BuilderShortcut_InheritsBuilderPolicies()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.Options.Policies.ForCategory(DataCategory.Contact).MaskInLogs();
            sf.UseLoggingRedaction();
        });
        using var provider = services.BuildServiceProvider();

        var sensitiveFlowOptions = provider.GetRequiredService<SensitiveFlowOptions>();
        provider.GetRequiredService<SensitiveLoggingOptions>()
            .Policies.Should().BeSameAs(sensitiveFlowOptions.Policies);
    }

    [Fact]
    public void AddSensitiveFlowLogging_ReturnsSameServiceCollection()
    {
        var services = new ServiceCollection();
        var result = services.AddSensitiveFlowLogging();
        result.Should().BeSameAs(services);
    }

    [Fact]
    public void AddSensitiveFlowLogging_LoggingBuilder_RegistersRedactingProvider()
    {
        var services = new ServiceCollection();
        var builder = new LoggingBuilderStub(services);

        var result = builder.AddSensitiveFlowLogging<FakeLoggerProvider>();

        result.Should().BeSameAs(builder);
        using var provider = services.BuildServiceProvider();
        provider.GetServices<ILoggerProvider>()
            .Should()
            .ContainSingle(p => p is RedactingLoggerProvider);
    }

    private sealed class LoggingBuilderStub : ILoggingBuilder
    {
        public LoggingBuilderStub(IServiceCollection services) => Services = services;

        public IServiceCollection Services { get; }
    }

    private sealed class FakeLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => Substitute.For<ILogger>();

        public void Dispose()
        {
        }
    }
}

public sealed class RedactingLoggerProviderTests
{
    [Fact]
    public void CreateLogger_ReturnsRedactingLogger()
    {
        var innerProvider = NSubstitute.Substitute.For<Microsoft.Extensions.Logging.ILoggerProvider>();
        innerProvider.CreateLogger(Arg.Any<string>()).Returns(NSubstitute.Substitute.For<Microsoft.Extensions.Logging.ILogger>());
        var redactor = new DefaultSensitiveValueRedactor();
        var provider = new SensitiveFlow.Logging.Loggers.RedactingLoggerProvider(innerProvider, redactor);

        var logger = provider.CreateLogger("TestCategory");

        logger.Should().BeOfType<SensitiveFlow.Logging.Loggers.RedactingLogger>();
    }

    [Fact]
    public void Dispose_DisposesInnerProvider()
    {
        var innerProvider = new DisposableProvider();
        var redactor = new DefaultSensitiveValueRedactor();
        var provider = new SensitiveFlow.Logging.Loggers.RedactingLoggerProvider(innerProvider, redactor);

        provider.Dispose();

        innerProvider.Disposed.Should().BeTrue();
    }

    [Fact]
    public void AddSensitiveFlowLogging_WithIConfiguration_BindsRedactedPlaceholder()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RedactedPlaceholder"] = "[CUSTOM_REDACTED]",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging(configuration);

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<SensitiveLoggingOptions>().RedactedPlaceholder
            .Should().Be("[CUSTOM_REDACTED]");
    }

    [Fact]
    public void AddSensitiveFlowLogging_CalledTwice_ReusesOptionsInstance()
    {
        // Two registrations from different module boundaries must accumulate, not duplicate.
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging(opt => opt.RedactedPlaceholder = "[FIRST]");
        services.AddSensitiveFlowLogging(opt => opt.RedactedPlaceholder = "[SECOND]");

        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<SensitiveLoggingOptions>().RedactedPlaceholder
            .Should().Be("[SECOND]");
        // Single descriptor for the options POCO — no orphan singletons left behind.
        services.Where(d => d.ServiceType == typeof(SensitiveLoggingOptions)).Should().HaveCount(1);
    }

    [Fact]
    public void AddSensitiveFlowLogging_ExposesIOptionsForBindingFromConfiguration()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlowLogging(opt => opt.RedactedPlaceholder = "[X]");

        var provider = services.BuildServiceProvider();
        var direct = provider.GetRequiredService<SensitiveLoggingOptions>();
        var wrapped = provider.GetRequiredService<IOptions<SensitiveLoggingOptions>>();

        wrapped.Value.Should().BeSameAs(direct);
    }

    private sealed class DisposableProvider : Microsoft.Extensions.Logging.ILoggerProvider
    {
        public bool Disposed { get; private set; }

        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName)
            => NSubstitute.Substitute.For<Microsoft.Extensions.Logging.ILogger>();

        public void Dispose() => Disposed = true;
    }
}
