# ArturRios.Billing.Moneta

`ArturRios.Billing.Moneta` implements `ArturRios.Billing`'s `IBillingProvider` with **Moneta**, the
owner's own billing engine, through Moneta's App API and its signed webhooks. An app registers it like any
other provider and never learns which payment company Moneta charged: Moneta holds the plans,
subscriptions, renewals, retries and payment accounts, and the app keeps only its own domain.

Unlike the Paddle, Polar and Stripe packages, this one follows an API the owner also specifies: Moneta's
App API is laid out in `moneta-docs`, and a gap between the two is fixed in whichever document is wrong.

> **Status:** every use case is built (UC-01 – UC-11): the provider registers from its settings, opens, reads
> and cancels checkouts, reads Moneta's webhooks, changes, cancels and reads subscriptions, opens the
> customer portal and reads prices. The first release, 0.1.0, comes next.

## What it does

- Implements every operation of `IBillingProvider` over Moneta's App API: checkouts, subscription
  changes and cancellation, subscription reads, the customer area as the portal, prices, and webhooks.
- Sells subscriptions and one-off purchases on Moneta's hosted checkout page, with trials, seats and
  coupons, naming the customer by Moneta's id or, for a first-time customer, by email.
- Sends the app's idempotency key as Moneta's `Idempotency-Key` on every call that creates or changes
  something, so a retry never opens two checkouts or applies a change twice.
- Cancels a subscription at once or at the end of its period, and reports a change Moneta schedules for
  the next renewal as accepted.
- Maps Moneta's checkout and subscription states to the neutral states, its Suspended to Unpaid.
- Verifies webhooks by the Standard Webhooks signature, and carries the app's reference and its proof in
  the checkout's metadata, reporting the reference only when the proof verifies.
- Reads prices with their amount in each currency Moneta sells them in, BRL, USD or both.
- Reads its settings under a prefix the app chooses; never logs ids, keys, secrets or bodies.
- Documents, under [Setting up Moneta](#setting-up-moneta), creating the integration in Moneta's seller
  area, its API key and webhook endpoint, the price and coupon maps, and the events the package reads.

## What it doesn't do

- Store anything, act on events, or hold billing policy: those stay in the app and in Moneta.
- Offer the embedded checkout style: Moneta's checkout is its own hosted page.
- Expose Moneta's payment methods, bills, payments, refunds, disputes, invoices or customers' data, which
  the app sees only as events it may ignore.
- Change Moneta itself, which lives in `moneta-api`, `moneta-ui` and `moneta-docs`.

## Family

`ArturRios.Billing` is one package of the family below, on Forgejo:

| Repository | Package | Role |
|---|---|---|
| [`dotnet-billing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing) | `ArturRios.Billing` | The provider contract: interface, neutral types, null provider and shared helpers |
| [`dotnet-billing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing) | `ArturRios.Billing.Gateway` | The payment-gateway contract a billing engine (Moneta) uses to move money |
| [`dotnet-billing-testing`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-testing) | `ArturRios.Billing.Testing` | The conformance kit every provider's and gateway's tests run, and the fake gateway |
| [`dotnet-billing-paddle`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-paddle) | `ArturRios.Billing.Paddle` | Paddle Billing, merchant of record; extracted from Heimdall |
| [`dotnet-billing-polar`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-polar) | `ArturRios.Billing.Polar` | Polar, merchant of record |
| [`dotnet-billing-stripe`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) | `ArturRios.Billing.Stripe` | Stripe Billing, as the seller or with Managed Payments |
| [`dotnet-billing-stripe`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-stripe) | `ArturRios.Billing.Stripe.Gateway` | Stripe behind the payment-gateway contract |
| [`dotnet-billing-moneta`](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta) | `ArturRios.Billing.Moneta` | Moneta, the owner's billing engine, behind the provider contract |

They are built in this order (decided on 2026-12-12, see the
[Stripe-first billing design](https://git.techcraftsmen.net/artur-rios/moneta-docs/src/branch/develop/docs/superpowers/specs/2026-12-12-stripe-first-billing-design.md)):

1. `dotnet-billing`'s two packages;
2. the conformance kit;
3. the Stripe gateway package;
4. Moneta, which charges through it;
5. `ArturRios.Billing.Moneta`;
6. Heimdall, which moves onto `ArturRios.Billing` and `ArturRios.Billing.Moneta`.

The Paddle, Polar and Stripe Billing provider packages come after. This package needs only
`ArturRios.Billing` and the conformance kit, and follows the Polar package's pattern for a provider
with no SDK.

## Specifications

The package is specified before it is built. Start with the `initial/` documents for context, then
the `requirements/` documents for the normative detail.

| Document | What's in it |
|---|---|
| [Brainstorm](docs/initial/Brainstorm.md) | The original free-form notes this package grew from, and the owner's decisions on them. |
| [Project Overview](docs/initial/Project%20Overview.md) | What the package is, who it's for, and how success is measured. |
| [Technology Stack](docs/initial/Technology%20Stack.md) | The informal stack decisions. |
| [Workflow](docs/initial/Workflow.md) | How one use case is delivered, step by step. |
| [Business Rules](docs/initial/Business%20Rules.md) | Domain entities, relationships, and the `BR-xx` rules. |
| [Vision Document](docs/requirements/Vision%20Document.md) | Stakeholders, positioning, and the `F-xx` features. |
| [System Requirements Document](docs/requirements/System%20Requirements%20Document.md) | The `FR-<AREA>-xx` and `NFR-xx` requirements, the public API, and traceability. |
| [Use Case Specification Document](docs/requirements/Use%20Case%20Specification%20Document.md) | The `UC-xx` use cases, their flows, and their `AF-xx` alternatives. |
| [Development Workflow Document](docs/requirements/Development%20Workflow%20Document.md) | The normative branch pattern, issue lifecycle, and Definition of Done. |
| [Testing Specification Document](docs/requirements/Testing%20Specification%20Document.md) | How tests are written, named, and run. |
| [Technology Stack Document](docs/requirements/Technology%20Stack%20Document.md) | The single source of truth for every technology and version. |
| [Operations & Infrastructure Document](docs/requirements/Operations%20%26%20Infrastructure%20Document.md) | Layout, configuration, logging, CI, and the `IR-xx` platform requirements. |

Moneta's side of the contract is in `moneta-docs`' System Requirements Document: §5.9 *App API and
Events* and §5.11 *App API Payloads*.

## Installation

Prerequisites: the .NET SDK listed in the [Technology Stack
Document](docs/requirements/Technology%20Stack%20Document.md).

Once `0.1.0` is published, add the package from nuget.org:

```bash
dotnet add package ArturRios.Billing.Moneta
```

Register it at start-up with the app's own settings prefix. With the prefix `MYAPP`, the settings
are read as `MYAPP_MONETA_*`:

```csharp
services.AddMonetaBilling(Environment.GetEnvironmentVariable, "MYAPP");
```

| Setting | Meaning |
|---|---|
| `{PREFIX}_MONETA_BASE_URL` | Moneta's address in the environment the app uses. |
| `{PREFIX}_MONETA_API_KEY` | The integration's API key. |
| `{PREFIX}_MONETA_WEBHOOK_SECRET` | The integration's webhook signing secret (`whsec_…`). |
| `{PREFIX}_MONETA_PRICE_IDS` | The price map: each plan code and cycle, and each one-off product, to its Moneta price id. |
| `{PREFIX}_MONETA_COUPON_IDS` | Optional: the coupon map, from the app's coupon codes to Moneta's. |
| `{PREFIX}_MONETA_SUCCESS_URL` | Where Moneta's checkout sends the customer after paying; needed for a checkout. |
| `{PREFIX}_MONETA_CANCEL_URL` | Where it sends a customer who leaves; needed for a checkout. |
| `{PREFIX}_MONETA_RETURN_URL` | Optional: where Moneta's customer area links back to. |

The [System Requirements Document](docs/requirements/System%20Requirements%20Document.md) gives every
setting's format and the overload that takes a ready options object.

A missing or malformed setting stops the app at start-up with an `InvalidOperationException` that names the
setting, never its value. An app that builds its settings itself passes a ready `MonetaOptions` to the other
overload, which checks it by the same rules; either overload takes a `MonetaRegistrationOptions` with the
app's plan codes, so start-up also fails when the price map lacks one, and its `ReferenceProofOptions`.

## Setting up Moneta

**Environments.** Moneta runs in development (`https://moneta-api-dev.techcraftsmen.net`), homologation
(`https://moneta-api-hml.techcraftsmen.net`), where payments go through Stripe's test mode, and production.
`{PREFIX}_MONETA_BASE_URL` is the environment's API address; the package calls its App API under
`/api/v1`. It must be `https`, or `http` on localhost, with no query or fragment.

**The integration and its API key.** In Moneta's seller area, an Owner or Admin creates an integration for
the app under *Integrations* and creates an API key for it. The key is shown in full only once: put it in
`{PREFIX}_MONETA_API_KEY` at once. A seller may hold several active keys, so a key is replaced by creating
the new one, deploying it, then revoking the old one.

**The webhook endpoint and its secret.** On the same integration, set the webhook endpoint to the app's
`https` address that passes requests to `ReadWebhook`. Moneta generates the signing secret and shows it in
full only once: put it in `{PREFIX}_MONETA_WEBHOOK_SECRET`. It has the Standard Webhooks form, `whsec_`
followed by base64, and also keys the proof that carries the app's reference. Replacing it in Moneta ends
the old one at once.

**The events the package reads.** Moneta sends every event of the seller's to the endpoint. The package
reads `subscription.*` events into the subscription they carry, and `checkout.paid` for a one-off product
into a purchase; every other event, `checkout.*` for a plan included, is reported with neither, for the app
to ignore or act on as it chooses.

**The price map.** Each plan the app sells needs a monthly and a yearly price in Moneta's catalogue, and
each one-off product one price. `{PREFIX}_MONETA_PRICE_IDS` maps the app's codes to Moneta's price ids
(UUIDs), comma-separated: `plan:monthlyPriceId:yearlyPriceId` for a plan, `product:priceId` for a one-off
product. The seller area does not show price ids: list them with the integration's key from Moneta's App API,
`GET /api/v1/products`, as CONTRIBUTING's homologation run does. For example:

```text
pro:5f0c…-0001:5f0c…-0002,team:5f0c…-0003:5f0c…-0004,ebook:5f0c…-0005
```

A code or a price id may appear only once.

**The coupon map.** `{PREFIX}_MONETA_COUPON_IDS` maps the app's coupon codes to the codes of Moneta's
coupons, `code:monetaCouponCode` entries, comma-separated, such as `launch:LAUNCH10`. Whether customers may
also type a code on Moneta's checkout page is the seller's setting in Moneta, not the package's.

**The return addresses.** `{PREFIX}_MONETA_SUCCESS_URL` and `{PREFIX}_MONETA_CANCEL_URL` are where Moneta's
checkout sends the customer after paying or leaving; without them the package refuses a checkout.
`{PREFIX}_MONETA_RETURN_URL` is where Moneta's customer area links back to; without it, the customer area
has no way back to the app. Each must be `https`, or `http` on localhost.

## Testing

To work on the package itself, clone it from Forgejo:

```bash
git clone https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta.git
cd dotnet-billing-moneta
```

`dotnet test src/ArturRios.Billing.Moneta.sln` runs the suite described in the [Testing Specification
Document](docs/requirements/Testing%20Specification%20Document.md):

```bash
dotnet test src/ArturRios.Billing.Moneta.sln
```

Every test carries a `Category` trait, so each kind can be run on its own:

| Kind | Command |
|---|---|
| Unit | `dotnet test src/ArturRios.Billing.Moneta.sln --filter "Category=Unit"` |

CI runs `ci/coverage.sh`, which first runs `ci/test.sh` (format check, Release build, no test without a
category), then every test once with coverage; [CONTRIBUTING.md](CONTRIBUTING.md) has the details.

The suite covers unit tests, the conformance kit included, all against a stubbed Moneta App API; manual
tests use Moneta's homologation environment only. Every use case is expected to ship with its tests
before its pull request is opened.

## Roadmap

| Milestone | Delivers | Depends on | Issues | Status |
|---|---|---|---|---|
| [M-01 — Foundation](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/milestone/137) | The repository, solution, test project wired to the conformance kit, CI scripts, `yggdrasil.yml` and documentation site. | — | 1 | 1 / 1 closed |
| [M-02 — Registration and checkouts](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/milestone/138) | An app can register the provider and sell through Moneta's checkout: start one, read its state, and cancel it. | M-01 | 4 | 4 / 4 closed |
| [M-03 — Webhooks](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/milestone/139) | The provider reads Moneta's signed webhooks into neutral subscription and purchase events. | M-01, M-02 | 1 | 1 / 1 closed |
| [M-04 — Subscription management](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/milestone/140) | An app can change a subscription's plan or seats, cancel it at once or at period end, and ask whether Moneta canceled it. | M-01, M-02 | 4 | 4 / 4 closed |
| [M-05 — Portal and prices](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/milestone/141) | An app can open Moneta's customer area and read the prices of its plans and products. | M-01, M-02 | 2 | 2 / 2 closed |

The counts are as of when the milestones were created. The milestone pages on Forgejo are the live
view.

## Backlog

### M-01 — Foundation

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#1](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/1) | Project scaffold and initial infrastructure | [Operations & Infrastructure](docs/requirements/Operations%20%26%20Infrastructure%20Document.md) | done |

### M-02 — Registration and checkouts

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#2](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/2) | UC-01 — Register the provider | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#3](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/3) | UC-02 — Start a checkout | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#4](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/4) | UC-03 — Read a checkout's state | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#5](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/5) | UC-04 — Cancel a checkout | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-03 — Webhooks

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#12](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/12) | UC-11 — Read a webhook | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-04 — Subscription management

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#6](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/6) | UC-05 — Change a subscription's plan | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#7](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/7) | UC-06 — Change a subscription's quantity | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#8](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/8) | UC-07 — Cancel a subscription | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#9](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/9) | UC-08 — Read whether a subscription is canceled | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

### M-05 — Portal and prices

| Issue | Work | Spec | Status |
|---|---|---|---|
| [#10](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/10) | UC-09 — Open the customer portal | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |
| [#11](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/issues/11) | UC-10 — Read prices | [Use Case Specification](docs/requirements/Use%20Case%20Specification%20Document.md) | done |

## Contributing

One use case = one branch = one issue = one pull request. The full process — branch naming, issue
status lifecycle, the testing gate, and the Definition of Done — is in the [Development Workflow
Document](docs/requirements/Development%20Workflow%20Document.md); building, testing and releasing are
in [CONTRIBUTING.md](CONTRIBUTING.md).

The home of this repository is Forgejo, at
https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta. A GitHub mirror, when there is one,
is read-only.

## Versioning

Releases follow [Semantic Versioning](https://semver.org/), starting at `0.1.0`, and notable changes
are recorded in `CHANGELOG.md` ([Keep a Changelog](https://keepachangelog.com/)). A release is
published to nuget.org as `ArturRios.Billing.Moneta` by the owner's version tag.

## Legal Details

This project is licensed under the [Artur Rios Attribution License](LICENSE). It is free and open source: you may view, use, fork, modify, and extend it,
provided you credit the author, Artur Rios, with a link to
[artur-rios.tech](https://artur-rios.tech) or
[github.com/artur-rios](https://github.com/artur-rios).
