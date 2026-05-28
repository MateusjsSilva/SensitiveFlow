using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SensitiveFlow.Audit.Decorators;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Core.Interfaces;
using SensitiveFlow.Core.Models;
using SensitiveFlow.Core.Profiles;

namespace SensitiveFlow.Audit.Tests;

public sealed class SensitiveFlowBuilderTests
{
    [Fact]
    public void AddSensitiveFlow_RejectsNullConfigure()
    {
        var services = new ServiceCollection();

        var act = () => services.AddSensitiveFlow((Action<SensitiveFlowBuilder>)null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AddSensitiveFlow_RegistersSensitiveFlowOptionsSingleton()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf => { });

        var provider = services.BuildServiceProvider();
        provider.GetService<SensitiveFlowOptions>().Should().NotBeNull();
    }

    [Fact]
    public void AddSensitiveFlow_ExposesUnderlyingServicesViaBuilder()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.Services.Should().BeSameAs(services);
        });
    }

    [Fact]
    public void UseProfile_AppliesToOptions()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf => sf.UseProfile(SensitiveFlowProfile.Strict));

        var options = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        options.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }

    [Fact]
    public void UseAuditStore_RegistersStoreAsScoped()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf => sf.UseAuditStore<FakeAuditStore>());

        var descriptor = services.Single(d => d.ServiceType == typeof(IAuditStore));
        descriptor.Lifetime.Should().Be(ServiceLifetime.Scoped);
        descriptor.ImplementationType.Should().Be(typeof(FakeAuditStore));
    }

    [Fact]
    public void UseRetry_WrapsRegisteredStore()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.UseAuditStore<FakeAuditStore>();
            sf.UseRetry();
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IAuditStore>();
        store.Should().BeOfType<RetryingAuditStore>();
    }

    [Fact]
    public void UseHashChaining_WrapsRegisteredStore()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.UseAuditStore<FakeAuditStore>();
            sf.UseHashChaining();
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IAuditStore>();
        store.Should().BeOfType<HashChainingAuditStore>();
    }

    [Fact]
    public void UseHashChaining_StacksOverUseRetry()
    {
        // Hash chaining should sit at the outermost layer when registered after retry,
        // so retries happen on the chained appends (not the other way around).
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.UseAuditStore<FakeAuditStore>();
            sf.UseRetry();
            sf.UseHashChaining();
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IAuditStore>();
        store.Should().BeOfType<HashChainingAuditStore>();
    }

    [Fact]
    public void AddSensitiveFlow_CalledTwice_ReusesSameOptionsInstance()
    {
        // Modular composition: two startup paths register SensitiveFlow. The second call must
        // see (and accumulate into) the same options registered by the first.
        var services = new ServiceCollection();

        SensitiveFlowOptions? first = null;
        SensitiveFlowOptions? second = null;

        services.AddSensitiveFlow(sf =>
        {
            first = sf.Options;
            sf.UseProfile(SensitiveFlowProfile.Balanced);
        });
        services.AddSensitiveFlow(sf =>
        {
            second = sf.Options;
            sf.UseProfile(SensitiveFlowProfile.Strict);
        });

        first.Should().NotBeNull();
        second.Should().BeSameAs(first);

        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Should().BeSameAs(first);
        // Last write wins on Profile, but the SAME instance carries it — no orphaned singleton.
        resolved.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }

    [Fact]
    public void AddSensitiveFlow_RegistersIOptionsForSensitiveFlowOptions()
    {
        var services = new ServiceCollection();
        services.AddSensitiveFlow(sf => sf.UseProfile(SensitiveFlowProfile.Strict));

        var provider = services.BuildServiceProvider();
        var direct = provider.GetRequiredService<SensitiveFlowOptions>();
        var wrapped = provider.GetRequiredService<IOptions<SensitiveFlowOptions>>();

        // Both resolution styles must yield the same instance. This lets apps that already use
        // IOptions<T> pattern keep doing so without diverging from the singleton.
        wrapped.Value.Should().BeSameAs(direct);
    }

    [Fact]
    public void AddSensitiveFlow_WithIConfiguration_BindsProfile()
    {
        var configData = new Dictionary<string, string?>
        {
            ["Profile"] = "Strict",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlow(configuration);

        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }

    [Fact]
    public void AddSensitiveFlow_WithIConfiguration_RunsConfigureCallbackAfterBind()
    {
        // The configure callback must run AFTER the configuration bind, so manual overrides win
        // and the user can build on top of a profile loaded from appsettings.
        var configData = new Dictionary<string, string?>
        {
            ["Profile"] = "Balanced",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlow(configuration, sf => sf.UseProfile(SensitiveFlowProfile.Strict));

        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Profile.Should().Be(SensitiveFlowProfile.Strict);
    }

    [Fact]
    public void AddSensitiveFlow_WithIConfiguration_IgnoresUnknownProfile()
    {
        var configData = new Dictionary<string, string?>
        {
            ["Profile"] = "Nonsense",
        };
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configData)
            .Build();

        var services = new ServiceCollection();
        services.AddSensitiveFlow(configuration);

        // A bad value should not throw at startup — it just keeps the default profile.
        // (Validation is a separate concern handled by AddSensitiveFlowValidation.)
        var resolved = services.BuildServiceProvider().GetRequiredService<SensitiveFlowOptions>();
        resolved.Profile.Should().Be(SensitiveFlowDefaults.Profile);
    }

    [Fact]
    public void Builder_ReturnsItselfForFluentChaining()
    {
        var services = new ServiceCollection();

        services.AddSensitiveFlow(sf =>
        {
            sf.UseProfile(SensitiveFlowProfile.Balanced)
              .UseAuditStore<FakeAuditStore>()
              .UseHashChaining();
        });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<IAuditStore>().Should().BeOfType<HashChainingAuditStore>();
    }

    private sealed class FakeAuditStore : IAuditStore
    {
        public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AuditRecord>>([]);

        public Task<IReadOnlyList<AuditRecord>> QueryByDataSubjectAsync(
            string dataSubjectId,
            DateTimeOffset? from = null, DateTimeOffset? to = null,
            int skip = 0, int take = 100, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AuditRecord>>([]);

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AuditRecord>>([]);
    }
}
