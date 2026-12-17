# Contributing

This repository lives at <https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta>; the GitHub repository is a read-only mirror of it, so
clone from there and open pull requests there:

```bash
git clone https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta.git
```

## Prerequisites

- [.NET SDK 10.0](https://dotnet.microsoft.com/download) or later
- Git

Use the official [.NET CLI](https://learn.microsoft.com/en-us/dotnet/core/tools/) to build, test and publish the project.
If you want, optional helper toolsets I built to facilitate these tasks are available:

- [Dotnet Tools](https://github.com/artur-rios/dotnet-tools)
- [Python Dotnet Tools](https://github.com/artur-rios/python-dotnet-tools)

## Build

```bash
dotnet build src/ArturRios.Billing.Moneta.sln
```

## Testing

The test suite is xUnit v3, and every test is named with the Given / When / Then pattern. Every test class
carries `[Trait("Category", "Unit")]`: the package has no host, so there are only unit tests, and the category
lets the run be reported apart:

```bash
dotnet test src/ArturRios.Billing.Moneta.sln --filter "Category=Unit"
```

The test project, `tests/ArturRios.Billing.Moneta.Tests.csproj`, mirrors the package's folders. Moneta's App API is
always a stub in the suite (`tests/Support/MonetaStub.cs`, on the conformance kit's programmable `HttpMessageHandler`):
no test needs a key or the network. `tests/Conformance/MonetaFixture.cs` holds the capability declaration the kit
checks the provider against; each use case fills in what it adds. The [Testing Specification
Document](./docs/requirements/Testing%20Specification%20Document.md) says how tests are written.

CI runs the suite once, in the `coverage` check (`ci/coverage.sh`): every test, with coverage collected, and the
HTML report that the docs site serves at `/coverage-report/`. Every test must pass, and none may skip, before a pull
request can be merged. You can run it on your machine as well.

Before the tests, `coverage` runs `ci/test.sh`, which fails when `dotnet format --verify-no-changes` finds a file to
reformat (run `dotnet format src/ArturRios.Billing.Moneta.sln` before pushing), when the solution does not build, and
when a test has no `Category` trait.

Registering the package reads every setting through the app's reader, under the app's prefix, and nothing else from
the environment (IR-10); it logs through `ILogger<T>` only, with the client factory's own loggers removed (IR-11).
UC-01's tests hold the registration to both.

## Branching and pull requests

`develop` is the integration branch and the base for all new work; `main` only holds released code.

Branch off `develop` — `feature/<name>` for features, `fix/<name>` for fixes (lowercase letters, digits, `.`, `_` and `-` in the
name) — and open a pull request back into `develop`. Renovate's `renovate/*` dependency-update branches are accepted into
`develop` too, and `main` only receives `release/<version>` pull requests.

Pull requests into `develop` and `main` must pass the `coverage` check and the branch policy check, which Jenkins runs
(`yggdrasil.yml` and `ci/` describe them).

Each use case of the [Use Case Specification
Document](./docs/requirements/Use%20Case%20Specification%20Document.md) is one issue, one `feature/uc-##-<name>` branch
and one pull request; the [Development Workflow
Document](./docs/requirements/Development%20Workflow%20Document.md) has the full flow.

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/) with a lowercase subject, e.g.
`feat: register the provider` or `fix: refuse a blank prefix`.

Record every change a package consumer would notice under `## [Unreleased]` in [CHANGELOG.md](./CHANGELOG.md), in the
same pull request that makes it.

## Versioning

The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html). As a library, its contract is the
public API and the documented behavior of the `ArturRios.Billing.Moneta` package:

- **Major**: a change that can break a consumer — a public type or member removed, renamed or given a different
  signature, or documented behavior changed in a way callers may rely on. Its CHANGELOG entry carries an
  `### Upgrading from <X>.x to <Y>.0` subsection telling consumers what to change.
- **Minor**: new public API, or a behavior change existing callers do not have to adapt to, dependency updates
  included.
- **Patch**: a fix or tweak that leaves the public API and the documented behavior as they are.

The version lives in `<Version>` in `src/ArturRios.Billing.Moneta.csproj`, which `dotnet pack` uses as the package
version. It is set by hand on `develop` just before a release (see [Releasing](#releasing)), and CI holds it to the
release: packing (`ci/pack.sh`) requires it to match the tag, and the branch policy check (`ci/branch-policy.sh`)
requires it to match the `release/<version>` branch name.

## Releasing

1. A release branch is a snapshot of `develop` and carries no commits of its own, so prepare the release on `develop` first, in a
   `feature/` or `fix/` branch merged like any other: set `<Version>` in the project file to the new version, rename
   `## [Unreleased]` in [CHANGELOG.md](./CHANGELOG.md) to `## [<version>] - <yyyy-mm-dd>` above a fresh, empty
   `## [Unreleased]`, and update the compare links at the bottom.
2. Once Moneta's first release is deployed, try the package by hand against Moneta's homologation environment, never
   production, from the updated `develop` (see [The by-hand homologation run](#the-by-hand-homologation-run)), and
   record the result in the release pull request.
3. Cut `release/<version>` from the updated `develop`, push it and open a pull request into `main`. Only `release/*`
   branches can be merged into `main`, and the branch policy check rejects a branch that carries a commit `develop`
   does not have or whose project's `<Version>` is not the branch's version.
4. Once its checks have passed, it is merged with a merge commit. Then tag the merge commit on `main` with the
   version, annotated. Pushing the tag publishes the packed package to nuget.org:

   ```bash
   git switch main && git pull
   git tag -a <version> -m <version> && git push origin <version>
   ```

   Tag with the bare version, e.g. `0.1.0`.

Only the repository owner can push version tags. Jenkins builds the tag, which must point at a commit on `main`,
packs the library with `ci/pack.sh` (it fails when the project's version differs from the tag) and pushes the packed
package to nuget.org. The release is confirmed when the version is listed at
<https://api.nuget.org/v3-flatcontainer/arturrios.billing.moneta/index.json>.

### The by-hand homologation run

[`tools/homologation/run.cs`](./tools/homologation/run.cs) drives the package the way an app would, against Moneta's
homologation environment (`https://moneta-api-hml.techcraftsmen.net`), whose payments go through Stripe's test mode.
It is outside the solution, so CI never runs it. It refuses Moneta's production address, and prints no key or secret.
It needs the .NET SDK and [cloudflared](https://developers.cloudflare.com/cloudflare-one/connections/connect-networks/downloads/):
Moneta delivers webhooks only to a public `https` address, and a Cloudflare quick tunnel gives the script one for as
long as it runs, with no account.

Homologation runs on demand: start it on the Application Server, as `ygg`, with `ygg env start homologation`, and stop
it afterwards with `ygg env stop homologation`.

1. Check out the updated `develop` (after the release preparation of step 1).
2. In one terminal, open the tunnel and note the `https://….trycloudflare.com` address it prints. The address changes
   each time the tunnel starts:

   ```bash
   cloudflared tunnel --url http://localhost:4243
   ```

3. In Moneta's homologation site (`https://moneta-hml.techcraftsmen.net`), in a seller you are an Owner of:
   - **Payment accounts**: connect Stripe with the account's test-mode secret and publishable keys, `BRL,USD` (or
     the currencies the account takes) as the currencies, and `whsec_placeholder` as the webhook signing secret:
     the notification address Stripe must call contains the payment account's id, so it exists only once the
     account is connected. Then register that address in Stripe's Dashboard, in test mode, under Developers →
     Webhooks, at API version `2026-11-18.endive`, with the fourteen events
     [`ArturRios.Billing.Stripe.Gateway`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) lists for
     its endpoint, and put the endpoint's real `whsec_` secret in with **Replace credentials**. Until then Moneta
     refuses Stripe's notifications, and no checkout becomes Paid.
   - **Catalogue**: a product of the kind **Plan** with a **Monthly** and a **Yearly** price, and a product of the
     kind **One-off** with one price, in currencies the payment account takes. They live in Moneta's catalogue:
     products made in Stripe's Dashboard are not used.
   - **Integrations**: a new integration with an API key (copy it at once), and its webhook endpoint set to the
     tunnel's address followed by `/webhook` (copy the signing secret at once). On a later run, **Change address**
     to the new tunnel: the secret stays the same.
4. In another terminal, give the script those settings and run it. An empty price list means the integration's
   seller has no catalogue: the integration and the products must be in the same seller. `read -rs` keeps the key and the secret out of
   the shell's history and off the screen:

   ```bash
   read -rs HML_MONETA_API_KEY && export HML_MONETA_API_KEY
   read -rs HML_MONETA_WEBHOOK_SECRET && export HML_MONETA_WEBHOOK_SECRET   # whsec_...
   export HML_PUBLIC_URL=https://….trycloudflare.com
   # The seller area does not show price ids: list them, one line per price (product, interval, id).
   curl -s -H "Authorization: Bearer $HML_MONETA_API_KEY" https://moneta-api-hml.techcraftsmen.net/api/v1/products \
     | jq -r '.data[] | .name as $n | .prices[] | "\($n)\t\(.interval // "one-off")\t\(.id)"'
   export HML_PLAN_MONTHLY_PRICE_ID=... HML_PLAN_YEARLY_PRICE_ID=... HML_PRODUCT_PRICE_ID=...
   export HML_CUSTOMER_EMAIL=...   # optional: fills the customer's email in on the checkout page
   dotnet run tools/homologation/run.cs
   ```

   It prints `PASS` or `FAIL` for each check, in this order:

   - the tunnel reaches the script, and the three prices are read with their amounts;
   - a subscription checkout opened, paid by hand (the script prints its address: pay with the card
     `4242 4242 4242 4242`, any future date and any CVC, then press Enter), and read back as paid; its subscription
     read from the webhooks, by its reference, and its `checkout.paid` read with neither a subscription nor a
     purchase;
   - a one-off checkout paid the same way, read back as paid, and read from its `checkout.paid` as a purchase;
   - a checkout canceled, canceled again, read back as canceled, and its `checkout.canceled` read;
   - the subscription read back, a customer area link, a change to the yearly cycle, a cancellation at period end and
     one at once, each with its webhook, and the subscription read back as canceled;
   - every webhook Moneta sent read, and none refused.

5. Record the summary line (`N of N checks passed`) and anything that failed in the release pull request. Then stop
   the tunnel, and the homologation environment if nothing else needs it.
