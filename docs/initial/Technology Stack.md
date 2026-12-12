# Technology Stack — ArturRios.Billing.Moneta

## Platform & Language

C# on .NET 10 (`net10.0`), matching `ArturRios.Billing` and the other `ArturRios.*` libraries.

## Application Type

A class library, shipped as one NuGet package, `ArturRios.Billing.Moneta`, which references
`ArturRios.Billing`. An app registers it with `AddMonetaBilling(...)`.

## Data Storage

None.

## Data Access

None. The package talks to Moneta's App API over HTTPS with a typed `HttpClient` from
`IHttpClientFactory`, the factory's default loggers removed, reading and writing JSON with
`System.Text.Json`. Moneta has no SDK, and the Polar package, which also has none, is the pattern.

## Authentication

- **To Moneta:** the integration's API key, in the request header Moneta's App API names (FR-AU-08).
  Moneta gives its keys a seller-visible prefix; the header's name and the prefix are not yet named in
  `moneta-docs`, and are settled there before the package checks them.
- **From Moneta:** webhooks are signed under the Standard Webhooks specification (`webhook-id`,
  `webhook-timestamp`, `webhook-signature`), an HMAC-SHA256 of `"{id}.{timestamp}.{body}"` under the
  integration's signing secret (`whsec_…`).
- **Reference proof:** the core's signing feature, keyed from the webhook signing secret.

## Testing

xUnit v3, `[Trait("Category", ...)]` and Given-When-Then names, as in the other billing packages. Unit
tests run with recorded payloads and a stubbed HTTP client; the `ArturRios.Billing.Testing` conformance
kit runs against the same stub. Trying the package by hand against a running Moneta is undecided until
Moneta's first release is deployed.

## External Dependencies

- **Moneta's App API and events** — as specified in `moneta-docs`.
- **`ArturRios.Billing`** — the contract.
- **`ArturRios.Billing.Testing`** — test-only.
- The .NET extension libraries for dependency injection, `IHttpClientFactory` and logging.

## Deployment

Published to **nuget.org** from `0.1.0`, by the owner's version tag, through the yggdrasil catalog's
`publish.nuget` step. CI on Jenkins through `yggdrasil.yml`; adding the repository to the catalog is the
owner's step. A Hugo documentation site under `docs/`, as in the other billing packages. Home on Forgejo
(`git.techcraftsmen.net/artur-rios/dotnet-billing-moneta`), with a read-only GitHub mirror the owner
sets up.
