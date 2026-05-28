using System.Collections.Concurrent;
using System.Reflection;

namespace SensitiveFlow.Core.Discovery;

/// <summary>
/// Process-wide registry of types contributed by per-assembly source generators. Lets
/// <see cref="SensitiveDataDiscovery.Scan(System.Reflection.Assembly)"/> skip the reflection scan
/// when the assembly's generator already enumerated its annotated types at compile time.
/// </summary>
/// <remarks>
/// <para>
/// The source generator emits a <c>ModuleInitializer</c> that calls
/// <see cref="RegisterAssembly"/> with an <see cref="Assembly"/> and the list of types it
/// found. The runtime then prefers this list over the reflection-based discovery.
/// </para>
/// <para>
/// Assemblies that don't ship the generator (or are scanned before their module initializer
/// runs) still work — <see cref="SensitiveDataDiscovery.Scan(Assembly)"/> falls back to
/// reflection. This is purely an optimization layer.
/// </para>
/// </remarks>
public static class SensitiveDataDiscoveryIndex
{
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyList<Type>> Assemblies = new();

    /// <summary>
    /// Registers the list of annotated types contributed by an assembly's compile-time scan.
    /// Idempotent on (assembly, types) — subsequent calls for the same assembly are ignored.
    /// </summary>
    public static void RegisterAssembly(Assembly assembly, IReadOnlyList<Type> annotatedTypes)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(annotatedTypes);

        Assemblies.TryAdd(assembly, annotatedTypes);
    }

    /// <summary>
    /// Returns the source-generated list of annotated types for <paramref name="assembly"/>,
    /// or <see langword="null"/> if the assembly didn't contribute a generator entry.
    /// </summary>
    public static IReadOnlyList<Type>? TryGetTypes(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        return Assemblies.TryGetValue(assembly, out var types) ? types : null;
    }
}
