# Technology Stack Document — ArturRios.Billing.Moneta

## 1. Purpose

This document is the **single source of truth for the technologies used to build
ArturRios.Billing.Moneta** — the runtime platform, language, libraries, the Moneta App API it talks to,
cross-cutting concerns, and testing tools, together with the version each is pinned to and the role it
plays.

Every other document in this folder **references this document** for technical choices instead of
restating them, so that:

- The domain documents ([Vision](Vision%20Document.md),
  [System Requirements](System%20Requirements%20Document.md),
  [Use Case Specification](Use%20Case%20Specification%20Document.md)) stay focused on *what* the
  package does.
- The [Operations & Infrastructure Document](Operations%20%26%20Infrastructure%20Document.md) stays
  focused on the repository's structure, CI and delivery.
- The [Testing Specification Document](Testing%20Specification%20Document.md) stays focused on *how*
  to test.
- Technology versions and roles are maintained in exactly **one** place.

> **Rule:** when a technology choice changes, it changes here first. Other documents link to this one
> rather than duplicating the detail.

Versions were taken on 2026-12-12 from `dotnet-billing-polar`'s Technology Stack Document, itself taken
from `dotnet-jwt`, the house reference for `ArturRios.*` libraries, and from `moneta-docs`. Renovate (`renovate.json`) keeps the pinned versions current after
that; a version recorded as "latest stable at implementation time" is pinned by the foundation work and
recorded here when it is.

---

## 2. Platform & Language

| Concern | Choice | Notes |
| --- | --- | --- |
| Runtime / framework | **.NET 10** | The package targets `net10.0`, like every `ArturRios.*` library. |
| SDK | **.NET SDK 10.0.404** | The SDK of the CI image `mcr.microsoft.com/dotnet/sdk:10.0.404`; local builds use the same major version. |
| Language | **C#, `LangVersion` `latest`** | Tracks the newest language version the SDK supports, as in `dotnet-jwt`. |
| Language features | Nullable reference types; XML documentation file generated | Project-wide, in `src/ArturRios.Billing.Moneta.csproj`. Every public member is documented. |

---

## 3. Libraries

### 3.1 First-party

| Package | Version | Used by | Role |
| --- | --- | --- | --- |
| **ArturRios.Billing** | `0.1.0` | the package | The contract: `IBillingProvider`, the neutral records and enums, `CheckoutRequestValidator`, `ReferenceProof`, `PrefixedSettings`, `PlanMap`, `CouponMap`, `SignatureComparison`, `WebhookHeaders`, `BillingErrorCodes`. |
| **ArturRios.Billing.Testing** | `0.1.0` | the test project only | The conformance kit and its helpers: the programmable `HttpMessageHandler`, the log capture, the fixed clock. |

Both are the first versions of their packages, built before this one (see the family order in the
[Development Workflow Document](Development%20Workflow%20Document.md)).

### 3.2 Third-party

| Package | Version | Used by | Role |
| --- | --- | --- | --- |
| **Microsoft.Extensions.DependencyInjection.Abstractions** | latest stable at implementation time | registration | `IServiceCollection`, for `AddMonetaBilling`. |
| **Microsoft.Extensions.Http** | latest stable at implementation time | `MonetaClient` | `IHttpClientFactory` and typed clients; `RemoveAllLoggers()` on the client. |
| **Microsoft.Extensions.Logging.Abstractions** | latest stable at implementation time | `MonetaClient` | `ILogger<T>`, for path-template logs. |

Moneta has no SDK: the package talks to Moneta's App API through its own typed `HttpClient`, as the
`dotnet-billing-polar` package does with Polar's API. JSON is read and written with `System.Text.Json`, part of .NET.

---

## 4. External Service — Moneta App API

| Concern | Choice | Notes |
| --- | --- | --- |
| API | **Moneta App API, `/api/v1/`** | As `moneta-docs`' System Requirements Document specifies it: §5.9 *App API and Events* for the endpoints and events, §5.11 *App API Payloads* for every field. The requirements were checked against `moneta-docs` on 2026-12-12. |
| Base address | The app's `_BASE_URL` | Moneta's address in the environment the app runs against: development, homologation or production. |
| Authentication | The integration's API key, as `Authorization: Bearer <key>` | One key per integration; the seller is taken from it. |
| Idempotency | `Idempotency-Key` header, at most 255 characters | A repeat within 24 hours is answered with the first result. |
| Answers | The owner's `DataOutput` envelope | `data`, `messages`, `errors` (`moneta.*` codes), `success`, `timestamp`. |
| Webhooks | **Standard Webhooks** specification | `webhook-id`, `webhook-timestamp`, `webhook-signature`; HMAC-SHA256 under the integration's `whsec_…` secret; retried for up to 3 days. |
| Checkout page | Moneta's own hosted page | The app sends the customer to the checkout's `url`; there is no embedded checkout. |
| Rate limits | None documented | A 429, should Moneta answer one, is Unavailable; the package does not retry. |

---

## 5. Cross-Cutting Technologies

| Concern | Technology | Version | How it is used |
| --- | --- | --- | --- |
| Result model | `BillingResult<T>` from ArturRios.Billing | `0.1.0` | Every provider call returns Ok, Rejected or Unavailable; nothing throws for Moneta or the network. |
| Input validation | `CheckoutRequestValidator` from ArturRios.Billing | `0.1.0` | Run before any call; refusals carry the `billing.` error codes. |
| Logging | Microsoft.Extensions.Logging | latest stable at implementation time | `ILogger<MonetaClient>`, with method, path template and status only. The client factory's own loggers are removed. |
| Cryptography | `System.Security.Cryptography` (.NET) | .NET 10 | HMAC-SHA256 for webhook signatures and, through ArturRios.Billing, the reference proof; constant-time comparison. |
| Serialization | `System.Text.Json` (.NET) | .NET 10 | Request bodies, Moneta's answers and webhook payloads, in camelCase. |
| Configuration | `Func<string, string?>` reader under a prefix | — | The app passes its own reader (environment variables in practice); `PrefixedSettings` reads `{PREFIX}_MONETA_*`. |

---

## 6. Testing Technologies

These are the technologies mandated for tests. **How** they are applied (naming, structure, coverage,
the per-use-case workflow) is defined in the
[Testing Specification Document](Testing%20Specification%20Document.md); this section is the
canonical list of the tools and versions.

| Concern | Technology | Version | How it is used |
| --- | --- | --- | --- |
| Test framework | xUnit v3 (`xunit.v3.mtp-off`) | `4.0.3` | Facts and theories, `[Trait("Category", "Unit")]`. |
| Test runner | `xunit.runner.visualstudio` | `4.0.1` | `dotnet test` discovery and execution. |
| Test SDK | `Microsoft.NET.Test.Sdk` | `18.12.0` | The test host. |
| Coverage collection | `coverlet.collector` | `10.1.1` | `--collect:"XPlat Code Coverage"` in `ci/coverage.sh`. |
| Coverage report | ReportGenerator (`dotnet-reportgenerator-globaltool`) | `5.6.0` | HTML report, published by the docs site at `/coverage-report/`. |
| Conformance | ArturRios.Billing.Testing | `0.1.0` | The shared contract tests, run against the stubbed Moneta App API. |
| Test doubles | The kit's programmable `HttpMessageHandler` | `0.1.0` | `MonetaStub` is built on it. No mocking library is used. |
| Sample payloads | Recorded JSON files | — | Moneta answers and webhook bodies, written from `moneta-docs` §5.11 and, once Moneta's first release is deployed, checked against its homologation environment. |

---

## 7. Version Summary

| Category | Package / Tool | Version |
| --- | --- | --- |
| Platform | .NET (target `net10.0`) | `10` |
| SDK | .NET SDK (CI image `mcr.microsoft.com/dotnet/sdk`) | `10.0.404` |
| Language | C# | `latest` |
| First-party | ArturRios.Billing | `0.1.0` |
| First-party (tests) | ArturRios.Billing.Testing | `0.1.0` |
| Third-party | Microsoft.Extensions.DependencyInjection.Abstractions | latest stable at implementation time |
| Third-party | Microsoft.Extensions.Http | latest stable at implementation time |
| Third-party | Microsoft.Extensions.Logging.Abstractions | latest stable at implementation time |
| External API | Moneta App API | `/api/v1/` |
| Tests | xunit.v3.mtp-off | `4.0.3` |
| Tests | xunit.runner.visualstudio | `4.0.1` |
| Tests | Microsoft.NET.Test.Sdk | `18.12.0` |
| Tests | coverlet.collector | `10.1.1` |
| CI tool | ReportGenerator | `5.6.0` |
| Docs site | Hugo and Dart Sass | the versions `dotnet-jwt`'s docs site pins |
