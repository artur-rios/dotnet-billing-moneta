# Changelog

All notable changes to `ArturRios.Billing.Moneta` are recorded in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- The repository's foundation (#1): the solution, the package project referencing `ArturRios.Billing` 0.3.0, the
  test project with the conformance kit (`ArturRios.Billing.Testing` 0.4.0), Moneta's stub and the capability
  declaration, the CI scripts and `yggdrasil.yml`, and the documentation site.
- Registration (UC-01, #2): `AddMonetaBilling` reads the `{PREFIX}_MONETA_*` settings, or takes a ready
  `MonetaOptions`, checks them, and registers `MonetaBillingProvider` as `IBillingProvider` under the name
  `moneta`, with Moneta's App API client (the API key as a bearer token, a 15-second timeout, no logging by the
  client factory). A missing or malformed setting fails start-up, naming it and never its value. The README
  explains setting up Moneta: environments, the integration's API key and webhook secret, the price and coupon
  maps, and the return addresses.

[Unreleased]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/commits/branch/develop
