# SensitiveFlow.Tool

CLI para inspecionar assemblies e projetos que usam anotações do SensitiveFlow.

## Comandos

### `analyze`

Analisa um assembly, projeto, solução ou diretório, gera os artefatos padrão e imprime um resumo no console.

```bash
sensitiveflow analyze --project ./MyProject.csproj
```

Saídas padrão:

- `sensitiveflow-report.json`
- `sensitiveflow-report.md`

Também aceita:

```bash
sensitiveflow analyze --project ./src/MyApp.csproj --output-directory ./artifacts
```

### `scan`

Alias compatível com a versão anterior da CLI. Faz o scan e grava os relatórios padrão, sem imprimir o resumo agregado.

```bash
sensitiveflow scan ./MyProject.csproj ./artifacts
```

### `list-types`

Lista os tipos e membros anotados encontrados no scan.

```bash
sensitiveflow list-types --project ./MyProject.csproj
```

Saída típica:

```text
Customer
  - Email [PersonalDataAttribute] category=Contact sensitivity=Medium
  - TaxId [SensitiveDataAttribute] category=GovernmentId sensitivity=High
```

### `report`

Gera um relatório único no formato solicitado.

```bash
sensitiveflow report --project ./MyProject.csproj --output ./compliance.html
```

Formatos suportados:

- `.json`
- `.md`
- `.html`

### `list-codes`

Lista os códigos documentados de configuração, DI, CLI e analyzer.

```bash
sensitiveflow list-codes
```

## O que a CLI verifica hoje

- descoberta de membros anotados com `PersonalDataAttribute`, `SensitiveDataAttribute` e retenção relacionada
- geração de inventário em JSON, Markdown e HTML
- alerta `SF-CLI-001` quando encontra `AddInMemoryAuditOutbox()` fora de `#if DEBUG`

## Limites atuais

- `validate` não existe como subcomando da CLI
  - a validação de configuração continua acontecendo na biblioteca, via `ValidateSensitiveFlow()`
- a CLI faz descoberta estrutural e geração de relatório
  - ela não sobe a aplicação nem valida o container de DI em runtime

## Recursos avançados do pacote

Além da CLI, este pacote contém helpers reutilizáveis usados pelos testes e pela evolução futura da ferramenta:

- `SetupWizardOptions` e `SetupWizardResult`
- `CiCdExitCodePolicy` e `CiCdGateCheckResult`
- `ConfigurationScaffolder`
- `DiffReport`
- `RedactionBenchmark`
