# Operations & Infrastructure Document — ArturRios.Billing.Moneta

## 1. Introduction

### 1.1 Purpose

This document captures **cross-cutting platform concerns** for **ArturRios.Billing.Moneta** that fall
outside the billing domain modeled in the [Vision Document](Vision%20Document.md),
[System Requirements Document](System%20Requirements%20Document.md), and
[Use Case Specification Document](Use%20Case%20Specification%20Document.md).

These are capabilities of the *repository and its delivery* rather than the domain, so they are
documented here to keep the domain documents focused while still tracking the work formally. The
specific technologies and versions are defined once in the
[Technology Stack Document](Technology%20Stack%20Document.md) and referenced from here rather than
duplicated.

### 1.2 Scope

- The technical foundation: solution, projects and repository layout, copied from `dotnet-jwt`.
- Configuration: the settings an app supplies, and how.
- Logging: what the package logs and never logs.
- Environments: where the package is built, tested and used.
- Build and delivery: CI checks, packaging, publishing and the documentation site.

A library has no runtime surface to probe, so there are no health endpoints.

---

## 2. Technical Foundation

### 2.1 Overview

The package is one .NET class library and one test project in one solution, laid out like `dotnet-jwt`
and every other `ArturRios.*` library. The foundation establishes the projects, their references to
`ArturRios.Billing` and `ArturRios.Billing.Testing`, the repository's house files, the CI scripts and
pipeline file, and the documentation site, so each use case only adds code and tests.

### 2.2 Solution Architecture

```mermaid
graph TD
    subgraph "ArturRios.Billing.Moneta.sln"
        PKG[ArturRios.Billing.Moneta<br/>class library, packed]
        TESTS[ArturRios.Billing.Moneta.Tests<br/>xUnit test project]
    end

    subgraph "NuGet dependencies"
        CORE[ArturRios.Billing<br/>contract]
        KIT[ArturRios.Billing.Testing<br/>conformance kit]
        EXT[.NET extension libraries]
    end

    PKG --> CORE
    PKG --> EXT
    TESTS --> PKG
    TESTS --> KIT
    KIT --> CORE
```

### 2.3 Repository Layout

```
dotnet-billing-moneta/
├── src/
│   ├── ArturRios.Billing.Moneta.sln
│   └── ArturRios.Billing.Moneta.csproj
├── tests/
│   └── ArturRios.Billing.Moneta.Tests.csproj
├── ci/
│   ├── test.sh
│   ├── coverage.sh
│   ├── pack.sh
│   └── branch-policy.sh
├── docs/
│   ├── initial/          the brainstorm and the initial documents
│   ├── requirements/     these documents
│   ├── hugo.toml         the documentation site
│   └── content/
├── yggdrasil.yml
├── Dockerfile            the documentation site's image
├── README.md
├── CONTRIBUTING.md
├── CHANGELOG.md
├── LICENSE
├── .editorconfig
└── renovate.json
```

### 2.4 Platform Requirements

| ID | Requirement |
| --- | --- |
| IR-01 | The repository shall hold `src/ArturRios.Billing.Moneta.csproj` and `src/ArturRios.Billing.Moneta.sln`, targeting the platform in the Technology Stack Document, with nullable reference types and an XML documentation file. |
| IR-02 | The project shall be packable as `ArturRios.Billing.Moneta`, with its `<Version>` in the project file, referencing `ArturRios.Billing` and the .NET extension libraries the Technology Stack Document lists. |
| IR-03 | The repository shall hold `tests/ArturRios.Billing.Moneta.Tests.csproj`, in the solution, referencing the package and `ArturRios.Billing.Testing`, with the test tools the Technology Stack Document lists. |
| IR-04 | The test project shall hold `Support/MonetaStub`, built on the conformance kit's programmable `HttpMessageHandler`, and the conformance test class with an empty-but-compiling capability declaration, so the first use case only fills them in. |
| IR-05 | The repository shall hold `ci/test.sh` (restore, format check, Release build, no test without a category; run first by `ci/coverage.sh`), `ci/coverage.sh` (every test once with coverage, none skipped, the HTML report), `ci/pack.sh` (pack with the tag's version) and `ci/branch-policy.sh` (a `release/x.y.z` pull request carries that version), adapted from `dotnet-jwt`. |
| IR-06 | The repository shall hold `yggdrasil.yml` with the `coverage` check alone, which runs `ci/test.sh` before the tests (there is no separate `test` check, as in `dotnet-jwt`), the branch policy, the docs site's deploy input, and `publish.nuget`, as in `dotnet-jwt`. |
| IR-07 | The repository shall hold `CONTRIBUTING.md` (branching, commits, tests, releases), `CHANGELOG.md` (Keep a Changelog), `LICENSE` (Artur Rios Attribution License), `.editorconfig` and `renovate.json`, from `dotnet-jwt`. |
| IR-08 | The repository shall hold a Hugo documentation site under `docs/`, with its `Dockerfile`, serving the coverage report at `/coverage-report/`, as `dotnet-jwt` does. |
| IR-09 | The repository shall hold a `README.md` stating what the package is, how to install and register it, and linking the specifications. |
| IR-10 | Registering the package shall read every setting through the app's reader under the app's prefix, and read nothing else from the environment. |
| IR-11 | The package shall log through `ILogger<T>` only, with the client factory's own loggers removed. |

Adding the repository to the yggdrasil catalog, so Jenkins runs `yggdrasil.yml`, and setting up the
GitHub mirror are the owner's steps.

---

## 3. Configuration

The app supplies its settings through a reader (`Func<string, string?>`, usually over environment
variables) and a prefix; the package reads `{PREFIX}_MONETA_{NAME}`. An app may instead pass a ready
`MonetaOptions`.

| Setting | Required | Secret | Purpose |
| --- | --- | --- | --- |
| `{PREFIX}_MONETA_BASE_URL` | yes | no | Moneta's address in the environment the app uses. |
| `{PREFIX}_MONETA_API_KEY` | yes | **yes** | The integration's API key, sent as a bearer token. |
| `{PREFIX}_MONETA_WEBHOOK_SECRET` | yes | **yes** | The integration's Standard Webhooks signing secret (`whsec_…`), shown in full once in Moneta's seller area. |
| `{PREFIX}_MONETA_PRICE_IDS` | yes | no | `plan:monthlyPriceId:yearlyPriceId` and `product:priceId` entries. |
| `{PREFIX}_MONETA_COUPON_IDS` | no | no | `code:monetaCouponCode` entries. |
| `{PREFIX}_MONETA_SUCCESS_URL` | for a checkout | no | Where Moneta returns the customer after paying. |
| `{PREFIX}_MONETA_CANCEL_URL` | for a checkout | no | Where Moneta returns the customer who leaves the checkout. |
| `{PREFIX}_MONETA_RETURN_URL` | no | no | Where Moneta's customer area links back to. |

Secrets are supplied by the app's own secret mechanism and never written into a document, a log, a
test or the repository. Tests use made-up values.

---

## 4. Logging & Monitoring

| Concern | Approach |
| --- | --- |
| What is logged | A failed or unexpected Moneta call: the method, the path template (such as `/subscriptions/{id}`), the status and the `moneta.*` code, at warning level; an undocumented state, with the state value; a mapped price Moneta no longer lists, with its plan or product code. |
| Format | Structured, through `ILogger<T>` message templates; the app chooses the sink. |
| Destination | Wherever the app's logging is configured. |
| Never logged | The API key, the webhook secret, an idempotency key, any request or response body, a reference or its proof, an email, and any real path or id of a checkout, subscription, customer or price. |
| Factory logging | Removed from the typed client, since it writes whole request addresses with their ids. |

---

## 5. Environments

| Environment | Purpose | Differences |
| --- | --- | --- |
| Local | Development and running the suite | No Moneta access needed; every test runs against stubs. |
| CI (Jenkins) | The repository's checks on every pull request and the release tag | Runs in the .NET SDK image the Technology Stack Document pins; no Moneta credential. |
| Moneta homologation | Manual checks before a release, once Moneta's first release is deployed | Moneta's homologation environment, over Stripe's test mode; an integration and key of its own; never a production key. |
| Moneta production | The consuming apps' live billing | The app's production integration and key; the package itself is unchanged. |

---

## 6. Build & Delivery

1. **Pull requests** into `develop` and `main` run the `coverage` check (`ci/test.sh` first: restore, `dotnet format
   --verify-no-changes`, Release build, every test categorized; then every test once with coverage, none
   skipped, the HTML report) and the branch policy check, on Jenkins through
   `yggdrasil.yml`; the results are posted to Forgejo as commit statuses.
2. **Releases** follow `CONTRIBUTING.md`: the CHANGELOG pull request into `develop`, then
   `release/x.y.z` into `main`, whose branch policy check requires `<Version>` to be `x.y.z`.
3. **Publishing** happens on the owner's annotated version tag on the merge commit: `publish.nuget` runs
   `ci/pack.sh`, and the package is pushed to nuget.org. A release is confirmed when its version is
   listed in nuget.org's flat-container index.
4. **The documentation site** is deployed with the `coverage` check's archive, so it serves the
   coverage report.

---

## 7. Traceability

| Platform capability | Requirements |
| --- | --- |
| Solution, projects and house files | IR-01 through IR-04 |
| CI scripts and pipeline file | IR-05 through IR-06 |
| Repository documents and documentation site | IR-07 through IR-09 |
| Configuration and logging | IR-10 through IR-11 |
