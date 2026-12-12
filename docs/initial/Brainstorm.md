# ArturRios.Billing.Moneta — brainstorm

> Status: **idea only, no code yet.** Written on 2026-12-12, from the Stripe-first billing design
> (`moneta-docs/docs/superpowers/specs/2026-12-12-stripe-first-billing-design.md`), so that a later session
> (human or Claude) can pick the work up. Nothing here is decided until the owner confirms it. Read
> `dotnet-billing/docs/initial/Brainstorm.md` first: it describes the whole family and the contract this package
> implements.

## The idea

`ArturRios.Billing.Moneta` implements `ArturRios.Billing`'s `IBillingProvider` with **Moneta**, the owner's own
billing engine, through Moneta's App API (`/api/v1/`) and its signed webhooks. An app such as Heimdall registers
it like any other provider and never learns which payment company Moneta charged: Moneta holds the plans,
subscriptions, renewals, retries and payment accounts, and the app keeps only its own domain.

**The big difference from Paddle, Polar and Stripe: the provider is the owner's.** Moneta's App API and events are
specified in `moneta-docs`, so this package has no outside API to discover, only Moneta's to follow. Heimdall is
its first user, once Moneta's first release is live; Heimdall's Paddle work is replaced, with nothing to migrate.

Moneta's first release takes cards only, through Stripe accounts. That changes nothing here: the package sees
checkouts and subscriptions, never payment methods.

## What needs verifying first

From `moneta-docs`'s System Requirements Document (§5.9 *App API and Events*) at the time of writing. Check each
against the version of Moneta the package is built for:

- **Authentication:** an API key in a request header (moneta FR-AU-08), the seller taken from the key. Which header,
  and the key's format, so the package can check it at start-up.
- **Idempotency:** an `Idempotency-Key` header on every creating or changing request, a repeat within 24 hours
  answered with the first result (moneta FR-CK-02). `IBillingProvider`'s creating and changing operations now take
  the app's key (decision 3 below), and the package passes it on.
- **Envelope:** every answer is the owner's `DataOutput` with stable `moneta.*` message codes. The package maps
  those codes to `BillingResult`'s Rejected (with the code) and Unavailable.
- **Webhooks:** Standard Webhooks: `webhook-id`, `webhook-timestamp`, `webhook-signature` (`v1,` and a base64
  HMAC-SHA256 of `"{id}.{timestamp}.{body}"`), under the integration's secret (`whsec_…`) (moneta FR-EV-07). The same
  event id on every delivery (moneta FR-EV-08), retried up to 3 days (moneta FR-EV-09).
- **Prices:** `GET /api/v1/products` lists products and prices, each price with its amount in BRL, USD or both,
  which fits the new `Price` with one amount per currency.

## Mapping the contract onto Moneta (to confirm)

| `IBillingProvider` | Moneta (likely) |
|---|---|
| `CreateCheckoutAsync` | `POST /api/v1/checkouts`: the price the plan map names for the plan code and cycle, the quantity, the coupon code, the customer (its Moneta id, or its email), the reference, the expiry and the return addresses; answers the checkout's public identifier and page address. Hosted style only. |
| `GetCheckoutStateAsync` | `GET /api/v1/checkouts/{id}`: Open, Paid, Failed, Expired and Canceled map one to one; a payment still pending is Processing |
| `CancelCheckoutAsync` | `POST /api/v1/checkouts/{id}/cancel` |
| `ChangePlanAsync` | `POST /api/v1/subscriptions/{id}/change` with the new price |
| `ChangeQuantityAsync` | `POST /api/v1/subscriptions/{id}/change` with the new seats |
| `CancelSubscriptionAsync` | `POST /api/v1/subscriptions/{id}/cancel`, at once or at the end of the period, as the app asks |
| `GetSubscriptionStateAsync` | `GET /api/v1/subscriptions/{id}`: only Canceled answers Canceled |
| `CreatePortalSessionAsync` | `POST /api/v1/customers/{id}/session-links`: the customer area is Moneta's portal |
| `GetPricesAsync` | `GET /api/v1/products`: every price not archived, with its amount in each currency |
| `ReadWebhook` | Verify the Standard Webhooks signature against `now`, then map `checkout.*` and `subscription.*` events |

**Neutral states for Moneta's subscription states:**

| Moneta | `SubscriptionStates` | What the app does |
|---|---|---|
| Trialing | Trialing | Access |
| Active | Active | Access |
| PastDue | PastDue | Access while Moneta retries |
| Suspended | Unpaid | No access; the overdue bill is payable in the customer area, and paying it makes the subscription Active again |
| Canceled | Canceled | No access |

Moneta also states in every subscription whether it gives access (moneta FR-EV-13). The package could expose that flag
instead of leaving each app to derive it from the state.

## Scope

**In:**
- The provider, its settings under a prefix the app chooses:
  - Moneta's base address;
  - the integration's API key;
  - the webhook signing secret (`whsec_…`);
  - the plan map (plan code and cycle to Moneta's price identifier) and the coupon map.
- A typed `HttpClient` through `IHttpClientFactory`, never logging keys, ids, references or bodies.
- The Standard Webhooks verifier and reader, through the core's `SignatureComparison` and `WebhookClock`.
- Unit tests through `ArturRios.Billing.Testing`'s provider conformance kit, against a stub of Moneta's App API.
- A README for creating the integration in Moneta's seller area, its API key and its webhook endpoint.

**Out:**
- Embedded checkouts: Moneta's checkout is its own hosted page only.
- Moneta's payment methods, refunds, disputes and customers' data: Moneta handles them, and apps see them only
  through events they may ignore.
- Moneta's own UI and API, which live in `moneta-api` and `moneta-ui`.

## Decisions (2026-12-12)

The owner answered the open questions this brainstorm first ended with:

1. **Suspended** maps to `Unpaid`: no access, the overdue bill payable in the customer area. The core gains
   no state of its own.
2. **Customers:** the core's `CheckoutRequest` gains an optional `CustomerEmail` (dotnet-billing#19). The
   package sends Moneta the customer's id when it has one, else the email, else neither.
3. **Idempotency keys:** the core's creating and changing operations take a required key
   (dotnet-billing#19). The package sends it as Moneta's idempotency key.
4. **Changes Moneta schedules:** `ChangePlanAsync` answers true; the app learns that a downgrade is
   scheduled from the `subscription.updated` event.
5. **Cancellation:** the core's `CancelSubscriptionAsync` takes a timing, Immediately or AtPeriodEnd
   (dotnet-billing#19), and the package maps both.

The testing kit and the Stripe, Paddle and Polar specifications follow in their own pull requests.
