# SensitiveFlow.Analyzers.CodeFixes

Roslyn code fixes for the diagnostics currently emitted by `SensitiveFlow.Analyzers`.

## What is implemented today

### Supported diagnostics

- `SF0001`
- `SF0002`

The bundled provider is `WrapWithMaskCodeFixProvider`.

## Current fix behavior

When the diagnostic span resolves to an expression, the provider chooses the masking call in this order:

1. custom `CodeFixConfiguration` pattern match
2. semantic/type-aware suggestion via `SemanticAnalysisHelper`
3. member-name heuristic fallback

That means the provider can now suggest methods such as:

- `MaskEmail()`
- `MaskPhone()`
- `MaskCreditCard()`
- `MaskIpAddress()`
- `MaskSsn()`
- `MaskName()`
- `Redact()`

Example:

```csharp
// Before
logger.LogInformation("User email: {Email}", customer.Email);

// After
logger.LogInformation("User email: {Email}", customer.Email.MaskEmail());
```

```csharp
// Before
return Ok(customer.Phone);

// After
return Ok(customer.Phone.MaskPhone());
```

## Fix-all support

The provider uses Roslyn's built-in `WellKnownFixAllProviders.BatchFixer`, so standard IDE "Fix all" flows work for the supported diagnostics.

## Included helper types

`WrapWithMaskCodeFixProvider` now uses `SemanticAnalysisHelper` and `CodeFixConfiguration` in its runtime selection path.

If you need to influence pattern-based suggestions, adjust `WrapWithMaskCodeFixProvider.Configuration`.

## Not implemented yet

- No bundled code fix for `SF0003`

## Installation

```bash
dotnet add package SensitiveFlow.Analyzers.CodeFixes
```
