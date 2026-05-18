using Microsoft.Extensions.DependencyInjection;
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
/// The builder always registers <see cref="SensitiveFlowOptions"/> as a singleton,
/// so callers can configure profiles and policies via the <see cref="Options"/>
/// property even when nothing else is added.
/// </para>
/// </remarks>
public sealed class SensitiveFlowBuilder
{
    internal SensitiveFlowBuilder(IServiceCollection services)
    {
        Services = services ?? throw new ArgumentNullException(nameof(services));
        Options = new SensitiveFlowOptions();
        Services.AddSingleton(Options);
        Services.AddSensitiveFlowCore();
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
}
