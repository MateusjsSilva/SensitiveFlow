using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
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
