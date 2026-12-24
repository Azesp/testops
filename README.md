# Azesp testops
API and database testing pipelines, assertions and evidence.

## Disconnected API assertions

Codex continues Kiro’s #13 implementation. Use [native validation](skills/dotnet-build-test.md). Construct ApiRunner with an absolute base URI and dispose it. The public transport never follows redirects or uses a proxy. The default fixture permits GET on loopback. ExecutionPolicy accepts case-sensitive method tokens including custom methods and optional explicit destination hosts. The base address fixes the origin. Only synthetic handlers are authorized here. Request body and custom headers are outside this milestone.

Use object paths such as product.id or $.product.id. Each segment starts with an ASCII letter or underscore and continues with letters, digits or underscores. Arrays and wildcards are unsupported. ExpectedValues uses JsonElement.DeepEquals including JSON types. Forbidden fields fail even when null. Empty suites fail, null suites throw ArgumentNullException, invalid cases fail before dispatch. Reports identify cases by one-based position to prevent leaking names. Caller cancellation stops the suite. A timeout fails the affected request.
