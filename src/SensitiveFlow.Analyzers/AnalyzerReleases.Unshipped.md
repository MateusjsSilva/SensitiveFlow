; Shipped analyzer release tracking. New rules added to a release version go here,
; then move to AnalyzerReleases.Shipped.md once the release is published.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|------
SF0005 | Privacy | Warning | Sensitive data returned from endpoint without authorization attribute.
SF0006 | Privacy | Error | Sensitive data property is missing [Redaction] attribute.
SF1010 | Usage   | Warning | AddEfCoreAuditOutbox called before AddEfCoreAuditStore in the same method — outbox decorator depends on the audit store registration.
SF1011 | Usage   | Warning | AddCachingTokenStore called before AddTokenStore in the same method — caching decorator depends on the token store registration.
SF1012 | Usage   | Warning | AddAuditStoreRetry called before AddAuditStore in the same method — retry decorator depends on the audit store registration.
