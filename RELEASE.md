# Release Process

## Versioning

SensitiveFlow follows [Semantic Versioning](https://semver.org).

While in preview (pre-v1), the version format is:

```
MAJOR.MINOR.PATCH-preview.N
```

| Version           | Meaning                                                             |
|-------------------|---------------------------------------------------------------------|
| `1.0.0-preview.1` | First preview with initial feature set                             |
| `1.0.0-preview.2` | Bug fixes, metadata, or doc updates — no API changes               |
| `1.0.0-preview.3` | Hardening: DB compatibility, fail-fast validation, DX              |
| `1.0.0-preview.4` | Code quality improvements: threading safety warnings, better docs  |
| `1.0.0`           | First stable release                                               |

**While in preview:**
- Bug fixes / metadata / docs / deprecations → bump preview number (e.g., `preview.3` → `preview.4`)
- New features or breaking changes → bump preview number
- Deprecation warnings (non-breaking) are shipped without major version bumps
- Do **not** republish the same version — NuGet rejects overwrites

## How to publish a release

The examples below use `<NEW_VERSION>` as a placeholder for the version you're shipping
(e.g. `1.0.0` for the stable release or `1.0.1` for the next patch).

### 1. Ensure everything is merged to `main`

```bash
git checkout main
git pull origin main
```

### 2. Update the version

Edit `Directory.Build.props`:

```xml
<Version><NEW_VERSION></Version>
```

### 3. Update CHANGELOG.md

Move changes from `[Unreleased]` to the new version section.

### 4. Commit and tag

```bash
git add Directory.Build.props CHANGELOG.md
git commit -m "release: v<NEW_VERSION>"
git tag v<NEW_VERSION>
git push origin main
git push origin v<NEW_VERSION>
```

### 5. Create GitHub Release

1. Go to **Releases → Draft a new release**
2. Choose the tag: `v<NEW_VERSION>`
3. Title: `SensitiveFlow v<NEW_VERSION>`
4. Description: copy the relevant section from `CHANGELOG.md`
5. Check **"Set as a pre-release"** *only* if the tag still carries a `-preview.N` suffix
6. Publish

The `release.yml` workflow will automatically build, test (including container tests), pack, and push to NuGet.

## Current version

`1.0.0-preview.3` — latest published preview. 

**In Development**: `1.0.0-preview.4` with comprehensive audit improvements, diagnostics enhancements, code quality improvements, and outbox/snapshot/EFCore/tool advanced features:

### Audit Features (New)
- **Async streaming** (`QueryStreamAsync`): Memory-efficient processing of large audit trails (100K+ records)
- **Anonymization workflow** (`IAnonymizationWorkflow`): Support for GDPR/LGPD right-to-be-forgotten and subject deletion
- **Multi-format export** (`IAuditExporter`): CSV, JSON export with optional integrity hashing
- **Full-text search** (`IAuditSearchIndex`): Query by actor, IP, entity with optional full-text capabilities
- **Anomaly detection** (`IAuditAlertingPolicy`): Detect bulk deletes, multiple IPs, suspicious patterns with custom rules

### Diagnostics Features (New)
- **Custom metrics** (`CustomMetricsProvider`): Domain-specific metrics (sensitive field access, redaction duration, violations)
- **Metric aggregations** (`MetricAggregationService`): Percentiles, statistics, histogram pre-computation
- **Alert rule templates** (`AlertRuleTemplates`): 6 pre-built Prometheus alert scenarios (high latency, bulk deletes, etc.)
- **Compliance reporting** (`ComplianceReportService`): Audit frequency, coverage, and retention compliance reports
- **Performance baselines** (`PerformanceBaselineService`): Regression detection with auto-recommendations
- **Query optimization** (`QueryOptimizationAdvisor`): Pattern analysis and index recommendations

### Logging Features (New)
- **Structured property redaction** (`StructuredPropertyRedactor`): Redact sensitive keys in log scope dictionaries
- **Audit trail correlation** (`AuditCorrelationScope`): Automatic injection of correlation IDs into log scopes
- **Redaction metrics** (`RedactionMetricsCollector`): OpenTelemetry counters and histograms for redaction tracking
- **Custom masking** (`IMaskingStrategy`, `MaskingStrategyRegistry`): Pluggable masking with built-in strategies (phone, creditcard, IP)
- **Log sampling** (`LogSamplingFilter`): Probabilistic sampling to reduce volume of sensitive logs

### Outbox Features (New)
- **Event filtering** (`EventRoutingOptions`): Route record types to different topics
- **Dead letter queue** (`DeadLetterQueueOptions`, `DeadLetterQueueEntry`): Handle permanently failed records with exponential backoff
- **Backpressure handling** (`BackpressurePolicy`, `BackpressureManager`): Adaptive rate limiting with water marks

### Snapshot Features (New)
- **Delta compression** (`DeltaCompressionOptions`, `SnapshotDelta`): Multi-algorithm compression for changed fields only
- **JSON Patch format** (`JsonPatchOperation`, `JsonPatchDocument`): RFC 6902-compliant change representation
- **Version control** (`SnapshotVersion`, `SnapshotBranch`): Git-like history with branching and merges

### EFCore Enhancements (New)
- **Raw SQL interceptor** (`RawSqlAuditOptions`, `RawSqlAuditRecord`): Audit SQL execution with deduplication
- **Migrations support** (`MigrationAuditOptions`, `MigrationAuditRecord`): Track schema and data migrations
- **Record compression** (`RecordCompressionOptions`, `CompressedAuditRecord`): Aggregate changes per subject/session
- **Replay testing** (`AuditReplayFixture`, `ReplayTestBuilder`): Capture and replay audit scenarios

### Tool Enhancements (New)
- **Interactive wizard** (`SetupWizardOptions`): Guided project setup
- **CI/CD integration** (`CiCdExitCodePolicy`): Pipeline gate integration with exit codes
- **Configuration scaffolding** (`ConfigurationScaffolder`): Generate boilerplate templates
- **Diff reports** (`DiffReport`): Compare before/after snapshots with risk assessment
- **Performance analysis** (`RedactionBenchmark`): Measure redaction overhead

### Code Quality Improvements
- Threading safety: `[Obsolete]` warnings on sync-over-async methods
- Enhanced documentation for deadlock-prone patterns
- Better exception guidance with concrete migration paths
- Comprehensive test coverage (750+ new tests in preview.4, total 1000+ tests)
- All "Possible Improvements" implemented in 4 packages (10 features)

### Core Features (Existing)
- `[CompositeDataSubjectId(...)]`: Multi-key entity identification
- Role-based redaction: AdminView, SupportView, CustomerView contexts
- SF0003 elevated to Error: Compile-time DataSubjectId validation

**Next release after preview.4**: `1.0.0` (first stable).
