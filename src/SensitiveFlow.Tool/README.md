# SensitiveFlow.Tool

Command-line tool for analyzing projects and validating sensitive data protection setup.

## Commands

### Analyze Project
```bash
sensitiveflow analyze --project ./MyProject.csproj
```

**Checks**:
- All entities with `[PersonalData]` have `DataSubjectId`
- All sensitive properties have redaction rules
- Analyzer rules enabled in `.editorconfig`
- Packages properly installed

### Validate Configuration
```bash
sensitiveflow validate
```

**Validates**:
- DI registration is complete
- Interceptors registered
- Audit store configured
- Retention policies present

### List Sensitive Types
```bash
sensitiveflow list-types --project ./MyProject.csproj
```

**Output**:
```
Customer
  - DataSubjectId (key)
  - Email [PersonalData] → Mask (ApiResponse)
  - Phone [PersonalData] → Omit (ApiResponse)
  - InternalNotes [SensitiveData] → Redact (Logs)

Order
  - DataSubjectId (key)
  - ShippingAddress [PersonalData] → Mask (ApiResponse)
```

### Generate Report
```bash
sensitiveflow report --output compliance.html
```

**Generates**:
- Coverage report (what's protected)
- Risk assessment (unprotected fields)
- Configuration summary
- Audit trail status

## Installation

```bash
dotnet tool install --global SensitiveFlow.Tool

# Or local tool
dotnet tool install SensitiveFlow.Tool
```

## Usage Examples

### Check Project Health
```bash
sensitiveflow analyze --project src/MyApp.csproj --verbose
```

### Generate Compliance Report
```bash
sensitiveflow report \
  --project src/MyApp.csproj \
  --output compliance-$(date +%Y-%m-%d).html \
  --include-recommendations
```

### List All Sensitive Data
```bash
sensitiveflow list-types --all
```

## Advanced Features

### Interactive Wizard
- **`SetupWizardOptions`** & **`SetupWizardResult`** — Guided project setup
  - Database system selection (SqlServer, PostgreSQL, SQLite, MySQL)
  - Sample entity generation
  - Configuration scaffolding
  - Automatic package installation verification
  - File creation tracking and reporting

### CI/CD Integration
- **`CiCdExitCodePolicy`** & **`CiCdGateCheckResult`** — Pipeline gate integration
  - Configurable exit codes for different failure types
  - Severity-based filtering (Info, Warning, Error)
  - Failure report generation (JSON, XML, HTML, Markdown)
  - Issue categorization with recommendations
  - Gate check issue tracking

### Configuration Scaffolding
- **`ConfigurationScaffolder`** — Generate boilerplate code
  - Template types (Minimal, Standard, Full, Custom)
  - Service registration templates
  - Sample entity generation
  - DbContext configuration snippets
  - EditorConfig rule generation
  - JSON redaction configuration examples

### Diff Reports
- **`DiffReport`**, **`FieldChange`**, **`RedactionRuleChange`** — Compare snapshots
  - Entity addition/removal tracking
  - Field change detection
  - Redaction rule comparison
  - Configuration change detection
  - Risk level assessment (Low, Medium, High, Critical)
  - Breaking change identification

### Performance Analysis
- **`RedactionBenchmark`** & **`BenchmarkOptions`** — Measure redaction overhead
  - Multi-mode benchmarking (Mask, Redact, Omit, Pseudonymize)
  - Throughput calculation (records/sec)
  - Per-record timing in microseconds
  - Overhead percentage analysis
  - Performance impact classification
  - Memory usage measurement option
