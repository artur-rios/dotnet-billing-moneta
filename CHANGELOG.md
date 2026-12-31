# Changelog

All notable changes to `ArturRios.Billing.Moneta` are recorded in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Security

- `MonetaOptions`' text no longer holds the API key or the webhook secret (#43). As a record it printed every
  member, so `options.ToString()`, an interpolated string or a logger given the options wrote both in clear; the
  package itself never printed them, but an app logging its configuration would have. The text now shows the
  addresses and both secrets as `[redacted]`.

## [0.1.0] - 2026-12-17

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
- Checkouts (UC-02, #3): `CreateCheckoutAsync` opens a checkout on Moneta's hosted page with
  `POST /checkouts`: the mapped price and coupon, the quantity, the customer id or else the email, the reference
  with its proof in the metadata, and the success and cancel addresses, under the app's idempotency key. A bad
  key, an invalid request, an unmapped plan, product or coupon, the embedded style, or missing return addresses
  are refused before Moneta is called. Moneta's answers become results the same way for every call: Rejected with
  Moneta's first error for a 4xx, Unavailable for a 429, a 5xx, a timeout, a network failure or an answer without
  what was asked; a failed call logs only its method, path template, status and code.
- Checkout states (UC-03, #4): `GetCheckoutStateAsync` reads a checkout with `GET /checkouts/{id}` and maps
  Moneta's `Open`, `Processing`, `Paid`, `Failed`, `Expired` and `Canceled` one to one, keeping the state as the
  raw status; a state Moneta does not document is Unavailable, logged with the path template.
- Checkout cancellation (UC-04, #5): `CancelCheckoutAsync` reads the checkout, then cancels an Open one with
  `POST /checkouts/{id}/cancel` under the app's idempotency key. An Expired, Paid or Canceled checkout is answered
  AlreadyExpired, AlreadyPaid or Canceled, and a Processing or Failed one NotCancelable with its expiry, sending
  Moneta no change.
- Webhooks (UC-11, #12): `ReadWebhook` authenticates Moneta's deliveries under Standard Webhooks (the
  `webhook-id`, `webhook-timestamp` and `webhook-signature` headers in any case, a 5-minute tolerance against the
  `now` given, every `v1` signature compared in constant time) and reads them without throwing: a
  `subscription.*` event into its subscription (Moneta's states mapped, `Suspended` as Unpaid, the plan and cycle
  from the price map, trial and period ends, cancellation at period end, the verified reference), a one-off
  `checkout.paid` into a purchase, and every other event with neither. A body the package cannot read is
  Unreadable.
- Plan changes (UC-05, #6): `ChangePlanAsync` resolves the plan code and cycle to its Moneta price and sends
  `POST /subscriptions/{id}/change` with `priceId` under the app's idempotency key, answering Ok whether Moneta
  applies the change at once or schedules a cheaper price for the next renewal; an unmapped plan is refused
  `billing.unknown_plan` before Moneta is called.
- Seat changes (UC-06, #7): `ChangeQuantityAsync` sends `POST /subscriptions/{id}/change` with `quantity` under
  the app's idempotency key, answering Ok whether Moneta applies an increase at once, waits for its payment
  (202), or schedules a decrease; a quantity below one is refused `billing.quantity_invalid` before Moneta is
  called.
- Subscription cancellation (UC-07, #8): `CancelSubscriptionAsync` sends `POST /subscriptions/{id}/cancel` with
  `timing` `Immediately` or `AtPeriodEnd` under the app's idempotency key and answers Ok; Moneta's refusal, such
  as an already canceled subscription, is Rejected with its code.
- Subscription cancellation reads (UC-08, #9): `GetSubscriptionStateAsync` reads `GET /subscriptions/{id}` and
  answers Canceled only for Moneta's `Canceled`, NotCanceled for its other documented states, and Unavailable for
  a state it does not document (logged with the path template), a refusal or a failure.
- The customer portal (UC-09, #10): `CreatePortalSessionAsync` sends `POST /customers/{id}/session-links`, with
  `MONETA_RETURN_URL` as `returnUrl` when it is set, and answers with the link that opens the customer's area
  once; a subscription id is accepted and not sent, since the area shows every subscription of the customer.
- Prices (UC-10, #11): `GetPricesAsync` reads `GET /products` once and reports each listed price the price map
  holds as a `Price` with its plan or product code, its cycle, and one amount per currency; a listed price the map
  does not hold is left out, and a mapped price whose amounts cannot be read makes the whole read Unavailable,
  logged with the path template. A mapped price Moneta no longer lists is left out without being logged: naming it
  needs `ArturRios.Billing`'s `PlanMap` to list its ids, which 0.3.0 cannot.
- The by-hand homologation run (`tools/homologation/run.cs`): it drives the package against Moneta's homologation
  environment, reads Moneta's webhooks through a tunnel, and prints a PASS or FAIL line for each check. It is
  outside the solution, so CI never runs it.

[Unreleased]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/compare/0.1.0...develop
[0.1.0]: https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/src/tag/0.1.0
