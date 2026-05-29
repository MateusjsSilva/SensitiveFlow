# SensitiveFlow.TestKit

Utilitários de teste para bibliotecas e aplicações que usam SensitiveFlow.

## Componentes principais

### `InMemoryAuditStore`

Implementação em memória de `IAuditStore` para testes unitários e cenários leves de integração.

- thread-safe
- suporta `AppendAsync`
- suporta `QueryAsync(...)`, `QueryByDataSubjectAsync(...)` e `QueryAsync(AuditQuery)`
- expõe `Records` para snapshot rápido
- possui `Clear()` para reset entre testes

### `AuditRecordBuilder`

Builder fluente para criar `AuditRecord` com pouco ruído:

```csharp
var record = new AuditRecordBuilder()
    .WithDataSubjectId("user-1")
    .WithEntity("Customer")
    .WithField("Email")
    .Build();
```

### `AuditQueryBuilder`

Wrapper fluente para montar `AuditQuery` de forma legível em asserts:

```csharp
var query = new AuditQueryBuilder()
    .ByEntity("Customer")
    .ByOperation("Update")
    .OrderByNewest()
    .WithPagination(0, 10)
    .Build();
```

### Contract tests e assertions

O pacote também continua oferecendo os componentes já existentes para validar implementações customizadas:

- `AuditStoreContractTests`
- `AuditSnapshotStoreContractTests`
- `TokenStoreContractTests`
- `MaskerContractTests`
- `PseudonymizerContractTests`
- `AnonymizerContractTests`
- `RetentionExpirationHandlerContractTests`
- `AuditAssertionExtensions`
- `SensitiveDataAssert`
- `ThreadSafeAuditStore` para cargas concorrentes com registros arbitrários

## Exemplo

```csharp
[Fact]
public async Task ShouldFilterByDataSubject()
{
    var store = new InMemoryAuditStore();

    await store.AppendAsync(new AuditRecordBuilder()
        .WithDataSubjectId("user-1")
        .WithField("Email")
        .Build());

    await store.AppendAsync(new AuditRecordBuilder()
        .WithDataSubjectId("user-2")
        .WithField("Phone")
        .Build());

    var records = await store.QueryByDataSubjectAsync("user-1");

    Assert.Single(records);
}
```

## Quando usar outra coisa

- para validar persistência real, prefira o audit store EF Core do pacote apropriado
- para stress tests genéricos sem depender de `AuditRecord`, `ThreadSafeAuditStore` continua sendo a opção mais flexível
