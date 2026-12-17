# Project Overview — ArturRios.Billing.Moneta

## What This Is

`ArturRios.Billing.Moneta` implements `ArturRios.Billing`'s `IBillingProvider` with **Moneta**, the
owner's own billing engine, through Moneta's App API (`/api/v1/`) and its Standard Webhooks events. An
app registers it like any other provider and never learns which payment company Moneta charged: Moneta
holds the plans, subscriptions, renewals, retries and payment accounts, and the app keeps only its own
domain.

Unlike Paddle, Polar and Stripe, the provider is the owner's. Moneta's App API and events are specified
in `moneta-docs`, so this package follows a specification the owner controls instead of discovering an
outside API, and a gap between the two is fixed in whichever document is wrong.

## The Problem

The owner sells as an individual, with no CNPJ, and wants card billing that needs neither a merchant of
record nor notas fiscais. Moneta does that over the owner's Stripe Brasil account, but an app that
talks to Moneta directly would tie its billing code to Moneta. Behind `IBillingProvider`, Moneta is one
provider among four: an app can move between Moneta, Paddle, Polar and Stripe by changing its
registration, and Heimdall can drop its Paddle-specific code.

## Who It's For

| Consumer | What it needs |
|---|---|
| **Heimdall** | Its first user, once Moneta's first release is live: its plans sold through Moneta, replacing its Paddle work, with nothing to migrate. |
| **The owner's other .NET APIs** (Fortuna, Cerberus and the ones after them) | Moneta behind `IBillingProvider`, under their own setting prefix. |
| **App authors** | A README that says how to create the integration in Moneta's seller area, get its API key, register the webhook endpoint, and fill the price map. |

## What It Does

- Implements every operation of `IBillingProvider` over Moneta's App API: checkouts (open, read,
  cancel), subscription changes and cancellation, subscription reads, the customer area as the
  portal, prices, and webhooks.
- Opens Moneta's own **hosted** checkout page, for a subscription or a one-off purchase, with a
  quantity (seats), an optional coupon, and the customer named by Moneta's public identifier or by
  email, for a customer Moneta does not know yet.
- Sends the app's idempotency key as Moneta's idempotency key on every call that creates or changes
  something, so a retry after a timeout never opens two checkouts or applies a change twice.
- Cancels a subscription at once or at the end of its period, as the app asks.
- Maps Moneta's checkout and subscription states to the neutral states, Moneta's Suspended to Unpaid.
- Verifies Moneta's Standard Webhooks signature against the `now` the caller passes, and reads
  `checkout.*` and `subscription.*` events as neutral events.
- Reads prices with their amount in each currency Moneta sells them in, BRL, USD or both.
- Reads its settings under a prefix the app chooses; never logs ids, keys, secrets or bodies.

## What It Doesn't Do

- Store anything, act on events, or hold billing policy: those stay in the app and in Moneta.
- Offer the embedded checkout style: Moneta's checkout is its own hosted page only.
- Expose Moneta's payment methods, bills, refunds, disputes or customers' data. Moneta handles them;
  the app sees them only as events it may ignore.
- Expose anything only Moneta has, such as its "gives access" flag: the app reads access from the
  neutral state, as with every other provider.
- Build or change Moneta itself, which lives in `moneta-api`, `moneta-ui` and `moneta-docs`.
- Take Pix: Moneta's first release takes cards only, and this package never sees payment methods
  anyway.

## How Success Is Measured

- Every fact about Moneta's App API the package rests on is checked against `moneta-docs`, and each
  difference is fixed in `moneta-docs` or here before the code is written.
- The package passes the `ArturRios.Billing.Testing` conformance kit.
- Heimdall sells its plans through Moneta with only this package, checkout and webhooks included.
- `0.1.0` is published on nuget.org with every capability above.
