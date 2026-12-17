# Problemas da Auditoria de Pacotes

Registro histórico dos achados antes das correções. Para a configuração atual, consulte os READMEs dos pacotes em `src/` e os guias da biblioteca.

Auditoria inicial de documentação versus implementação real, atualizada em 2026-05-29.

Escopo desta passada:

- comparar os pacotes em `src/`
- verificar README local por pacote
- conferir a superfície pública e os exemplos principais
- registrar apenas problemas confirmados no código

Legenda:

- `Problema encontrado`: incompatibilidade confirmada entre documentação e implementação
- `Sem problema confirmado nesta passada`: não encontrei incompatibilidade concreta nesta revisão
- `README ausente`: o pacote ainda não possui documentação local

## Status dos Pacotes

| Pacote | Status | Observações |
|---|---|---|
| `SensitiveFlow.Analyzers` | Sem problema confirmado nesta passada | README e analyzers parecem coerentes nesta revisão |
| `SensitiveFlow.Analyzers.CodeFixes` | Sem problema confirmado nesta passada | Foi alinhado e parcialmente ampliado com implementação real |
| `SensitiveFlow.Anonymization` | Problema encontrado | README referencia abstrações e fluxos que não existem |
| `SensitiveFlow.AspNetCore` | Sem problema confirmado nesta passada | Nenhuma incompatibilidade concreta confirmada até aqui |
| `SensitiveFlow.AspNetCore.EFCore` | Problema encontrado | README descreve filtro e API antigos |
| `SensitiveFlow.Audit` | Sem problema confirmado nesta passada | Nenhuma incompatibilidade concreta confirmada até aqui |
| `SensitiveFlow.Audit.EFCore` | Sem problema confirmado nesta passada | Nenhuma incompatibilidade concreta confirmada até aqui |
| `SensitiveFlow.Audit.EFCore.Outbox` | Problema encontrado | README exagera atomicidade e cita tipo inexistente |
| `SensitiveFlow.Audit.Snapshots.EFCore` | Problema encontrado | README referencia interceptor inexistente e setup desatualizado |
| `SensitiveFlow.Core` | Problema encontrado | README referencia interface com nome que não existe |
| `SensitiveFlow.Diagnostics` | Sem problema confirmado nesta passada | Nenhuma incompatibilidade concreta confirmada até aqui |
| `SensitiveFlow.EFCore` | Sem problema confirmado nesta passada | Não houve evidência suficiente nesta primeira passada |
| `SensitiveFlow.HealthChecks` | Sem problema confirmado nesta passada | Já foi corrigido e revalidado |
| `SensitiveFlow.Json` | Sem problema confirmado nesta passada | Os símbolos do README bateram no spot-check |
| `SensitiveFlow.Logging` | Sem problema confirmado nesta passada | Nenhuma incompatibilidade concreta confirmada até aqui |
| `SensitiveFlow.Retention` | Problema encontrado | README descreve modelo de políticas/cron que não reflete a API atual |
| `SensitiveFlow.SourceGenerators` | Problema encontrado | README nomeia generators/features que não existem com esses nomes |
| `SensitiveFlow.TestKit` | Sem problema confirmado nesta passada | Helpers documentados foram implementados e revalidados |
| `SensitiveFlow.TokenStore.EFCore` | Problema encontrado | README referencia `TokenGenerator` inexistente |
| `SensitiveFlow.TokenStore.Redis` | README ausente | Ainda não existe README local no pacote |
| `SensitiveFlow.Tool` | Sem problema confirmado nesta passada | `analyze`, `report` e `list-types` foram implementados e alinhados |

## Problemas Confirmados

### 1. `SensitiveFlow.Anonymization`

Severidade: Alta

Problema:

- O README documenta `IDataSubjectExportService`, `DataSubjectExport` e um fluxo de exportação mais amplo do que a implementação real.
- A superfície atual usa `IDataSubjectExporter` e `DataSubjectExporter`.
- Os exemplos de controller do README falham do jeito que estão escritos.

Evidência:

- `src/SensitiveFlow.Anonymization/README.md`
- `src/SensitiveFlow.Anonymization/Extensions/AnonymizationServiceCollectionExtensions.cs`
- `src/SensitiveFlow.Anonymization/Export/IDataSubjectExporter.cs`
- `src/SensitiveFlow.Core/README.md`

Impacto:

- Consumidores seguindo a documentação vão programar contra tipos que não existem.

Correção recomendada:

- Reescrever o README em torno de `IDataSubjectExporter` e dos métodos reais de registro
- Só implementar a abstração antiga se ela realmente fizer sentido de produto, porque hoje ela parece descrever algo maior do que o pacote entrega

### 2. `SensitiveFlow.AspNetCore.EFCore`

Severidade: Alta

Problema:

- O README descreve `RedactingResultFilter` e `AddSensitiveFlowResponseRedaction()`.
- A implementação expõe `SensitiveFlowRedactionEndpointFilter` e extensões baseadas em endpoint filters.

Evidência:

- `src/SensitiveFlow.AspNetCore.EFCore/README.md`
- `src/SensitiveFlow.AspNetCore.EFCore/EndpointFilters/SensitiveFlowRedactionEndpointFilter.cs`
- `src/SensitiveFlow.AspNetCore.EFCore/EndpointFilters/EndpointFilterExtensions.cs`

Impacto:

- A documentação de integração com ASP.NET Core está materialmente errada para quem for adotar o pacote.

Correção recomendada:

- Reescrever o README do pacote em torno da API real de endpoint filters

### 3. `SensitiveFlow.Audit.EFCore.Outbox`

Severidade: Alta

Problema:

- O README descreve um `OutboxProcessor` genérico e fala de consistência transacional como se ela fosse sempre garantida.
- O tipo citado não existe; o processamento real gira em torno de `AuditOutboxDispatcher`.
- A atomicidade é condicional e depende de `ITransactionalAuditOutbox` mais um par compatível com transação.

Evidência:

- `src/SensitiveFlow.Audit.EFCore.Outbox/README.md`
- `src/SensitiveFlow.Audit/Outbox/AuditOutboxDispatcher.cs`
- `src/SensitiveFlow.Audit/Decorators/OutboxAuditStore.cs`
- `src/SensitiveFlow.Core/Interfaces/ITransactionalAuditOutbox.cs`

Impacto:

- O README promete mais garantias de entrega do que o código realmente oferece e ainda cita tipos inexistentes.

Correção recomendada:

- Reescrever o README em torno de `AuditOutboxDispatcher` e do modelo de atomicidade condicional

### 4. `SensitiveFlow.Audit.Snapshots.EFCore`

Severidade: Alta

Problema:

- O README instrui o usuário a registrar `SnapshotAuditInterceptor`.
- Esse interceptor não existe no pacote.
- O ponto de entrada público implementado é `AddEfCoreAuditSnapshotStore(...)`.

Evidência:

- `src/SensitiveFlow.Audit.Snapshots.EFCore/README.md`
- `src/SensitiveFlow.Audit.Snapshots.EFCore/Extensions/SnapshotEFCoreServiceCollectionExtensions.cs`

Impacto:

- O onboarding do pacote de snapshots está quebrado para quem seguir o README literalmente.

Correção recomendada:

- Substituir a documentação de setup baseada em interceptor pela superfície real de registro do store

### 5. `SensitiveFlow.Core`

Severidade: Média

Problema:

- O README documenta `IDataSubjectExportService`.
- O repositório implementa `IDataSubjectExporter` e `IDataSubjectExporter<T>`, não `IDataSubjectExportService`.

Evidência:

- `src/SensitiveFlow.Core/README.md`
- `src/SensitiveFlow.Core/Interfaces/IDataSubjectExporter.cs`
- `src/SensitiveFlow.Anonymization/Export/IDataSubjectExporter.cs`

Impacto:

- A documentação do pacote compartilhado usa o nome errado e aumenta a confusão entre pacotes.

Correção recomendada:

- Alinhar a terminologia do README com as interfaces reais

### 6. `SensitiveFlow.Retention`

Severidade: Alta

Problema:

- O README descreve um modelo de políticas centrado em `IRetentionPolicy`, cron e `RetentionScheduler`.
- A API implementada gira em torno de `RetentionEvaluator`, `RetentionExecutor`, `RetentionSchedulerHostedService`, `RetentionSchedulerOptions` e `AddRetentionScheduler(...)`.
- `IRetentionPolicy` não existe na superfície pública atual.

Evidência:

- `src/SensitiveFlow.Retention/README.md`
- `src/SensitiveFlow.Retention/Extensions/RetentionServiceCollectionExtensions.cs`
- `src/SensitiveFlow.Retention/Services/RetentionSchedulerHostedService.cs`

Impacto:

- A documentação de retenção descreve uma arquitetura diferente daquela que o usuário instala hoje.

Correção recomendada:

- Reescrever o README para refletir o modelo atual de executor + hosted service + opções reais

### 7. `SensitiveFlow.SourceGenerators`

Severidade: Média

Problema:

- O README cita `SensitiveFlowMetadataGenerator` e `RedactionSerializationGenerator`.
- O generator implementado é `SensitiveMemberGenerator`.
- A história de empacotamento descrita no README também não está clara no código atual.

Evidência:

- `src/SensitiveFlow.SourceGenerators/README.md`
- `src/SensitiveFlow.SourceGenerators/SensitiveMemberGenerator.cs`
- `src/SensitiveFlow.Analyzers/SensitiveFlow.Analyzers.csproj`

Impacto:

- A documentação parece aspiracional/desatualizada e pode levar o usuário a instalar o pacote errado ou esperar comportamento inexistente.

Correção recomendada:

- Trocar os nomes documentados para os nomes reais ou implementar os generators faltantes
- Esclarecer a história real de empacotamento/instalação

### 8. `SensitiveFlow.TokenStore.EFCore`

Severidade: Média

Problema:

- O README documenta `TokenGenerator`.
- Não existe nenhum tipo `TokenGenerator` no pacote; o token é criado inline dentro de `EfCoreTokenStore<TContext>`.

Evidência:

- `src/SensitiveFlow.TokenStore.EFCore/README.md`
- `src/SensitiveFlow.TokenStore.EFCore/Stores/EfCoreTokenStore.cs`

Impacto:

- A documentação sugere um ponto de extensão/customização que não existe.

Correção recomendada:

- Remover `TokenGenerator` da documentação ou extrair uma abstração real de geração de token

### 9. `SensitiveFlow.TokenStore.Redis`

Severidade: Média

Problema:

- O pacote não possui README local.

Evidência:

- ausência de `src/SensitiveFlow.TokenStore.Redis/README.md`

Impacto:

- Um dos pacotes consumíveis externamente não tem documentação local de uso e contrato.

Correção recomendada:

- Adicionar um README cobrindo registro, durabilidade, comportamento de TTL e health probe

## Áreas Corrigidas Nesta Auditoria

Estas áreas estavam inconsistentes e já foram corrigidas ou implementadas:

- `SensitiveFlow.HealthChecks`
- `SensitiveFlow.Analyzers.CodeFixes`
- `SensitiveFlow.TestKit`
- `SensitiveFlow.Tool`

## Próxima Passada Sugerida

1. Corrigir primeiro os READMEs com incompatibilidade de alta severidade:
   - `Anonymization`
   - `AspNetCore.EFCore`
   - `Audit.EFCore.Outbox`
   - `Audit.Snapshots.EFCore`
   - `Retention`
2. Adicionar documentação ausente para `TokenStore.Redis`
3. Reauditar os pacotes hoje marcados como “Sem problema confirmado nesta passada” com foco mais profundo em comportamento, não só em README/API
