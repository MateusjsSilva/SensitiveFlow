using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using SensitiveFlow.Analyzers.Diagnostics;

namespace SensitiveFlow.Analyzers.Analyzers;

/// <summary>
/// Catches decorator-extension calls that happen before the registration they wrap,
/// in the same method body. Decorator extensions throw <see cref="System.InvalidOperationException"/>
/// at startup when the underlying service isn't registered yet — this analyzer surfaces the
/// mistake at compile time instead.
/// </summary>
/// <remarks>
/// <para>
/// Detects the patterns:
/// <list type="bullet">
///   <item>SF1010 — <c>AddEfCoreAuditOutbox</c> before <c>AddEfCoreAuditStore</c> / <c>AddAuditStore</c></item>
///   <item>SF1011 — <c>AddCachingTokenStore</c> before <c>AddTokenStore</c> / <c>AddEfCoreTokenStore</c></item>
///   <item>SF1012 — <c>AddAuditStoreRetry</c> before <c>AddAuditStore</c> / <c>AddEfCoreAuditStore</c></item>
/// </list>
/// </para>
/// <para>
/// Scope: analysis is per-method-body. We treat each method declaration as a registration block
/// and walk its invocations in source order. Cross-method flows (e.g. one helper registers the
/// store, another adds the decorator) are out of scope — handling them would require
/// inter-procedural analysis with no clear correctness ceiling.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DiCallOrderAnalyzer : DiagnosticAnalyzer
{
    private static readonly IReadOnlyDictionary<string, DecoratorRule> Rules = new Dictionary<string, DecoratorRule>
    {
        ["AddEfCoreAuditOutbox"] = new DecoratorRule(
            DiagnosticDescriptors.DecoratorBeforeStore,
            ["AddEfCoreAuditStore", "AddAuditStore"],
            "outbox"),
        ["AddCachingTokenStore"] = new DecoratorRule(
            DiagnosticDescriptors.CachingTokenStoreBeforeTokenStore,
            ["AddTokenStore", "AddEfCoreTokenStore", "AddRedisTokenStore"],
            "caching"),
        ["AddAuditStoreRetry"] = new DecoratorRule(
            DiagnosticDescriptors.RetryBeforeStore,
            ["AddAuditStore", "AddEfCoreAuditStore"],
            "retry"),
    };

    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        [
            DiagnosticDescriptors.DecoratorBeforeStore,
            DiagnosticDescriptors.CachingTokenStoreBeforeTokenStore,
            DiagnosticDescriptors.RetryBeforeStore,
        ];

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        // Block-level analysis: SyntaxKinds for both BaseMethodDeclaration and lambda/local function bodies
        // would broaden the surface, but real-world misuse lives in Program.cs / Startup configure methods,
        // so MethodDeclaration covers the vast majority of cases without false-positive risk from lambdas
        // returning IServiceCollection.
        context.RegisterSyntaxNodeAction(
            AnalyzeMethodBody,
            Microsoft.CodeAnalysis.CSharp.SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethodBody(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;
        // Walk every invocation expression in source order. Anything not matching a rule
        // name is ignored, so this is cheap even on long Program.cs files.
        var invocationsBySimpleName = new List<(string Name, InvocationExpressionSyntax Node, int Position)>();

        var index = 0;
        foreach (var node in method.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            var name = ExtractInvokedSimpleName(node);
            if (name is null)
            {
                continue;
            }

            invocationsBySimpleName.Add((name, node, index++));
        }

        if (invocationsBySimpleName.Count == 0)
        {
            return;
        }

        foreach (var kvp in Rules)
        {
            var decoratorName = kvp.Key;
            var rule = kvp.Value;

            // For each decorator invocation, look for a matching store invocation earlier in the method.
            // If none, report on the decorator call.
            foreach (var call in invocationsBySimpleName)
            {
                if (call.Name != decoratorName)
                {
                    continue;
                }

                var position = call.Position;
                var storeFoundBefore = invocationsBySimpleName
                    .Take(position)
                    .Any(other => rule.RequiredPredecessors.Contains(other.Name));

                if (storeFoundBefore)
                {
                    continue;
                }

                // No matching store call before the decorator — report. The first matching predecessor
                // name is what we show in the message (most common: AddEfCoreAuditStore).
                var suggestedStore = rule.RequiredPredecessors[0];
                context.ReportDiagnostic(Diagnostic.Create(
                    rule.Descriptor,
                    call.Node.GetLocation(),
                    decoratorName,
                    suggestedStore,
                    rule.DecoratorLabel));
            }
        }
    }

    /// <summary>
    /// Extracts the rightmost identifier of an invocation (e.g. <c>services.AddFoo()</c> → <c>AddFoo</c>).
    /// Returns <see langword="null"/> for invocations that don't look like extension calls.
    /// </summary>
    private static string? ExtractInvokedSimpleName(InvocationExpressionSyntax invocation)
    {
        return invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            _ => null,
        };
    }

    private sealed class DecoratorRule
    {
        public DecoratorRule(
            DiagnosticDescriptor descriptor,
            IReadOnlyList<string> requiredPredecessors,
            string decoratorLabel)
        {
            Descriptor = descriptor;
            RequiredPredecessors = requiredPredecessors;
            DecoratorLabel = decoratorLabel;
        }

        public DiagnosticDescriptor Descriptor { get; }
        public IReadOnlyList<string> RequiredPredecessors { get; }
        public string DecoratorLabel { get; }
    }
}
