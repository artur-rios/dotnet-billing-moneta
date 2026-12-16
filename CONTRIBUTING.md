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
   production, from the updated `develop`, and record the result in the release pull request.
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
