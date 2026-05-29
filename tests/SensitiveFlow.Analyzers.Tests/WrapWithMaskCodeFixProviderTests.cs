using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SensitiveFlow.Analyzers.CodeFixes;
using SensitiveFlow.Analyzers.CodeFixes.Configuration;
using Xunit;

namespace SensitiveFlow.Analyzers.Tests;

public sealed class WrapWithMaskCodeFixProviderTests
{
    [Fact]
    public void ChooseMaskMethod_UsesSemanticHelper_ForCreditCardLikeMembers()
    {
        const string source = """
public sealed class PaymentCard
{
    public string Value { get; set; } = string.Empty;
}

public sealed class Customer
{
    public PaymentCard CardNumber { get; set; } = new();
}

public sealed class Sample
{
    public object Execute(Customer customer)
    {
        return customer.CardNumber;
    }
}
""";

        var (expression, semanticModel) = CreateExpressionAndSemanticModel(source, "customer.CardNumber");

        var result = WrapWithMaskCodeFixProvider.ChooseMaskMethod(
            expression,
            semanticModel,
            CodeFixConfiguration.CreateDefault());

        result.Should().Be("MaskCreditCard");
    }

    [Fact]
    public void ChooseMaskMethod_UsesCustomConfiguration_BeforeSemanticAndHeuristicFallbacks()
    {
        const string source = """
public sealed class Customer
{
    public string SecretValue { get; set; } = string.Empty;
}

public sealed class Sample
{
    public object Execute(Customer customer)
    {
        return customer.SecretValue;
    }
}
""";

        var config = CodeFixConfiguration.CreateDefault();
        config.AddCustomPattern("SecretValue", "Hash");

        var (expression, semanticModel) = CreateExpressionAndSemanticModel(source, "customer.SecretValue");

        var result = WrapWithMaskCodeFixProvider.ChooseMaskMethod(expression, semanticModel, config);

        result.Should().Be("Hash");
    }

    [Fact]
    public void ChooseMaskMethod_PreservesLegacyFallback_WhenNoSemanticOrConfigMatchExists()
    {
        const string source = """
public sealed class Customer
{
    public string DisplayName { get; set; } = string.Empty;
}

public sealed class Sample
{
    public object Execute(Customer customer)
    {
        return customer.DisplayName;
    }
}
""";

        var config = CodeFixConfiguration.CreateDefault();
        config.EnableSemanticAnalysis = false;

        var (expression, semanticModel) = CreateExpressionAndSemanticModel(source, "customer.DisplayName");

        var result = WrapWithMaskCodeFixProvider.ChooseMaskMethod(expression, semanticModel, config);

        result.Should().Be("MaskName");
    }

    private static (ExpressionSyntax Expression, SemanticModel SemanticModel) CreateExpressionAndSemanticModel(
        string source,
        string expressionText)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);
        var references = AppDomain.CurrentDomain
            .GetAssemblies()
            .Where(a => !a.IsDynamic && !string.IsNullOrWhiteSpace(a.Location))
            .Select(a => MetadataReference.CreateFromFile(a.Location))
            .Cast<MetadataReference>()
            .DistinctBy(r => (r as PortableExecutableReference)?.FilePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        references.Add(MetadataReference.CreateFromFile(typeof(object).Assembly.Location));
        references.Add(MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location));

        var compilation = CSharpCompilation.Create(
            assemblyName: "WrapWithMaskCodeFixProviderTests",
            syntaxTrees: [syntaxTree],
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var root = syntaxTree.GetRoot();
        var expression = root.DescendantNodes()
            .OfType<ExpressionSyntax>()
            .First(node => node.ToString() == expressionText);

        return (expression, compilation.GetSemanticModel(syntaxTree));
    }
}
