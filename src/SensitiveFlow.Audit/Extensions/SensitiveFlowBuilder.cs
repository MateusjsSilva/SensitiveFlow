using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SensitiveFlow.Core.Profiles;

namespace SensitiveFlow.Audit.Extensions;

/// <summary>
/// Fluent builder that bundles SensitiveFlow service registrations into a single
/// entry point. Obtain one via
/// <see cref="AuditServiceCollectionExtensions.AddSensitiveFlow(IServiceCollection, Action{SensitiveFlowBuilder})"/>.
/// </summary>
/// <remarks>
/// <para>
/// Each SensitiveFlow package contributes its own extension methods on this builder
/// (e.g. <c>UseEfCoreAuditStore&lt;TContext&gt;()</c>, <c>UseHashChaining()</c>,
/// <c>UseHmacPseudonymizer(secret)</c>), so IntelliSense surfaces only what the
/// referenced packages support — no need to remember which <c>Add*</c> call lives
/// in which package.
/// </para>
/// <para>
/// The builder is idempotent: calling
/// <see cref="AuditServiceCollectionExtensions.AddSensitiveFlow(IServiceCollection, Action{SensitiveFlowBuilder})"/>
/// multiple times reuses the same <see cref="SensitiveFlowOptions"/> instance and
/// merges configuration cumulatively. Apps composed of multiple modules can each
/// register the bits they own without overwriting earlier registrations.
/// </para>
/// <para>
/// Both <see cref="Options"/> and <c>IOptions&lt;SensitiveFlowOptions&gt;</c> resolve
/// to the same instance, so consumers can pick the style they prefer (and bind from
/// <see cref="Microsoft.Extensions.Configuration.IConfiguration"/> if desired).
/// </para>
/// </remarks>
public sealed class SensitiveFlowBuilder
{
    internal SensitiveFlowBuilder(IServiceCollection services, SensitiveFlowOptions options)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
        Options = options ?? throw new ArgumentNullException(nameof(options));
    }

    /// <summary>The underlying service collection. Use for advanced scenarios or to call
    /// extensions that haven't been adapted onto the builder yet.</summary>
    public IServiceCollection Services { get; }

    /// <summary>The shared <see cref="SensitiveFlowOptions"/> instance used by policies,
    /// profiles, and diagnostics across packages.</summary>
    public SensitiveFlowOptions Options { get; }

    /// <summary>Applies the supplied security profile to <see cref="Options"/>.</summary>
    public SensitiveFlowBuilder UseProfile(SensitiveFlowProfile profile)
    {
        Options.UseProfile(profile);
        return this;
    }

    /// <summary>
    /// Resolves (or creates) the shared <see cref="SensitiveFlowOptions"/> instance for
    /// the supplied <see cref="IServiceCollection"/>. The instance is registered as a
    /// singleton and is also exposed via <c>IOptions&lt;SensitiveFlowOptions&gt;</c>.
    /// </summary>
    internal static SensitiveFlowOptions GetOrCreateOptions(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(SensitiveFlowOptions));
        if (existing?.ImplementationInstance is SensitiveFlowOptions existingOptions)
        {
            return existingOptions;
        }

        var options = new SensitiveFlowOptions();
        services.AddSingleton(options);
        services.TryAddSingleton<IOptions<SensitiveFlowOptions>>(_ => Microsoft.Extensions.Options.Options.Create(options));
        return options;
    }
}
