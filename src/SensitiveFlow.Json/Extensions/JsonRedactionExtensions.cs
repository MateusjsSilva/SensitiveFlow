using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using SensitiveFlow.Audit.Extensions;
using SensitiveFlow.Core.Enums;
using SensitiveFlow.Json.Configuration;
using SensitiveFlow.Json.Converters;

namespace SensitiveFlow.Json.Extensions;

/// <summary>
/// Extension methods that wire SensitiveFlow JSON redaction into <see cref="JsonSerializerOptions"/>
/// and into the DI container.
/// </summary>
public static class JsonRedactionExtensions
{
    /// <summary>
    /// Adds the SensitiveFlow redaction modifier to <paramref name="options"/>.
    /// Properties annotated with <c>[PersonalData]</c> or <c>[SensitiveData]</c> will be
    /// redacted according to <paramref name="redactionOptions"/> for the specified <paramref name="context"/>.
    /// </summary>
    public static JsonSerializerOptions WithSensitiveDataRedaction(
        this JsonSerializerOptions options,
        JsonRedactionOptions? redactionOptions = null,
        RedactionContext context = RedactionContext.ApiResponse)
    {
        ArgumentNullException.ThrowIfNull(options);

        var redaction = redactionOptions ?? new JsonRedactionOptions();
        var resolver = options.TypeInfoResolver as DefaultJsonTypeInfoResolver
                       ?? new DefaultJsonTypeInfoResolver();

        resolver.Modifiers.Add(SensitiveJsonModifier.Create(redaction, context));
        options.TypeInfoResolver = resolver;
        return options;
    }

    /// <summary>
    /// Registers <see cref="JsonRedactionOptions"/> in DI. Resolve via
    /// <see cref="IOptions{TOptions}"/> to apply the configuration to your serializer.
    /// </summary>
    public static IServiceCollection AddSensitiveFlowJsonRedaction(
        this IServiceCollection services,
        Action<JsonRedactionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (configure is not null)
        {
            services.Configure(configure);
        }
        else
        {
            services.AddOptions<JsonRedactionOptions>();
        }

        // Fail-fast validator. TryAddEnumerable prevents duplicate registration when callers
        // compose this method through both the granular and Web-level entry points.
        services.TryAddEnumerable(ServiceDescriptor.Singleton<
            Microsoft.Extensions.Options.IValidateOptions<JsonRedactionOptions>,
            JsonRedactionOptionsValidator>());

        return services;
    }

    /// <summary>
    /// Registers <see cref="JsonRedactionOptions"/> in DI and binds them from the supplied
    /// configuration section. Resolve via <see cref="IOptions{TOptions}"/> to apply the
    /// configuration to your serializer.
    /// </summary>
    /// <example>
    /// <code>
    /// // appsettings.json
    /// // { "SensitiveFlow": { "JsonRedaction": { "DefaultMode": "Mask" } } }
    /// services.AddSensitiveFlowJsonRedaction(builder.Configuration.GetSection("SensitiveFlow:JsonRedaction"));
    /// </code>
    /// </example>
    public static IServiceCollection AddSensitiveFlowJsonRedaction(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.Configure<JsonRedactionOptions>(configuration);
        return services;
    }

    /// <summary>Builder shortcut for <see cref="AddSensitiveFlowJsonRedaction(IServiceCollection, Action{JsonRedactionOptions})"/>.</summary>
    public static SensitiveFlowBuilder UseJsonRedaction(
        this SensitiveFlowBuilder builder,
        Action<JsonRedactionOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddSensitiveFlowJsonRedaction(options =>
        {
            options.Policies = builder.Options.Policies;
            configure?.Invoke(options);
        });
        return builder;
    }
}
