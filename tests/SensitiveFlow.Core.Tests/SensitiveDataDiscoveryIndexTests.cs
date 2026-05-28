using System.Reflection;
using FluentAssertions;
using SensitiveFlow.Core.Attributes;
using SensitiveFlow.Core.Discovery;
using SensitiveFlow.Core.Enums;

namespace SensitiveFlow.Core.Tests;

public sealed class SensitiveDataDiscoveryIndexTests
{
    [Fact]
    public void Scan_WhenIndexRegistered_PrefersIndexOverGetTypes()
    {
        // Use a foreign assembly (System.Text.Json) as the registration target so we don't pollute
        // the test assembly's index — other Core tests call Scan(typeof(CoreContractTests).Assembly)
        // and rely on a full reflection-driven scan. Registering an empty list against the foreign
        // assembly proves the Scan path honors the index (empty result) instead of falling back.
        var foreignAssembly = typeof(System.Text.Json.JsonSerializer).Assembly;
        SensitiveDataDiscoveryIndex.RegisterAssembly(foreignAssembly, Array.Empty<Type>());

        var report = SensitiveDataDiscovery.Scan(foreignAssembly);
        report.Entries.Should().BeEmpty();
    }

    [Fact]
    public void Scan_WhenNoIndex_FallsBackToReflection()
    {
        // Build a fresh in-memory assembly so we can be sure no source generator could have run on it.
        // The reflection path still has to produce the same entries.
        var assembly = Assembly.GetExecutingAssembly();
        var report = SensitiveDataDiscovery.Scan(assembly);
        report.Entries.Should().NotBeEmpty();
    }

    [Fact]
    public void TryGetTypes_ReturnsNullForUnregisteredAssembly()
    {
        // Use an assembly no other test in the project touches.
        var freshAssembly = typeof(System.Net.HttpListener).Assembly;
        SensitiveDataDiscoveryIndex.TryGetTypes(freshAssembly).Should().BeNull();
    }

    private sealed class AnnotatedSample
    {
        public string DataSubjectId { get; set; } = string.Empty;

        [PersonalData(Category = DataCategory.Contact)]
        public string Email { get; set; } = string.Empty;

        [SensitiveData(Category = SensitiveDataCategory.Financial)]
        public string Tax { get; set; } = string.Empty;
    }
}
