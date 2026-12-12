# Business Rules — ArturRios.Billing.Moneta

The rules of `ArturRios.Billing` (its `docs/initial/Business Rules.md`) all apply here. These are the
rules specific to Moneta. The Moneta facts below come from `moneta-docs`'s System Requirements Document
(§5.9 *App API and Events*), and each is checked against it again before it becomes a requirement.

## Domain Entities

| Entity | What it represents |
|---|---|
| **Moneta settings** | Moneta's base address, the integration's API key and webhook signing secret, the price map, the coupon map and the return addresses, read under the app's prefix. |
| **Integration** | Moneta's record of one app of one seller: its API key, its webhook endpoint and its signing secret. Created by the seller in Moneta's seller area. |
| **Price** | Moneta's price, known by its public identifier: for a plan, a monthly or yearly interval and amounts in BRL, USD or both; for a one-off product, amounts only. |
| **Checkout** | Moneta's hosted checkout page for one price, known by its public identifier, with a state and an expiry. |
| **Subscription** | Moneta's subscription, known by its public identifier, with a state, a quantity of seats, and whether it cancels at the end of its period. |
| **Customer** | Moneta's customer of the seller, known by its public identifier, unique by email within the seller. |
| **Session link** | A one-time link into Moneta's customer area, Moneta's equivalent of a customer portal. |
| **Coupon** | Moneta's coupon, known by its code. |
| **Event** | Moneta's signed webhook event, carrying the object it concerns as the App API returns it. |
| **Metadata** | Key-value data on a checkout, copied to the subscription it creates, carrying the reference and its proof (BR-10). |

## Relationships

| From | To | Cardinality |
|---|---|---|
| Plan code + cycle, or product code | Moneta price id | exactly one, each way |
| Checkout | Price | one; a quantity |
| Checkout | Customer | zero or one until paid, then one |
| Checkout | Subscription | zero (one-off product) or one (plan), once paid |
| Subscription | Customer | one |
| Event | Checkout or subscription | zero or one |

## Rules

| ID | Rule | Rationale |
|---|---|---|
| BR-01 | Settings are read under the app's prefix: `{PREFIX}_MONETA_BASE_URL`, `_API_KEY`, `_WEBHOOK_SECRET`, `_PRICE_IDS`, `_COUPON_IDS`, `_SUCCESS_URL`, `_CANCEL_URL` and `_RETURN_URL`. | The core's prefix rule. |
| BR-02 | The base address and every return address are absolute `https` addresses, or `http` on localhost. | Moneta's App API and pages are served over HTTPS; localhost is for development. |
| BR-03 | The API key is required, sent as `Authorization: Bearer <key>` (moneta-docs §5.11), and never logged. The package does not check its form: Moneta's "seller-visible prefix" is the start of each key, shown so the seller can tell keys apart, not a fixed marker. | A missing key fails at start-up; a wrong one is Rejected by Moneta at the first call. |
| BR-04 | The webhook signing secret starts `whsec_`. | A wrong secret fails at start-up, not at the first webhook. |
| BR-05 | Each plan code and cycle maps to one Moneta price id for a plan price of that interval, each one-off product code to one price id of a one-off product, and each Moneta coupon code appears once in the coupon map. | The core's plan-map and coupon-map rules. |
| BR-06 | A Moneta answer maps to the contract's outcomes as the Polar package's does: a 2xx `DataOutput` carrying what was asked is Ok; a 4xx other than 429 is Rejected with the first code in the answer's `errors`, or none; a 429, a 5xx, a timeout after 15 seconds, a network failure, or an answer that is not a `DataOutput` or not what was asked is Unavailable. The package never retries on its own. | The family's outcome rule, over Moneta's own envelope. |
| BR-07 | Every creating or changing call sends the app's idempotency key unchanged as Moneta's `Idempotency-Key` header, on its one writing request; the reads a call makes first carry none. Moneta answers a repeat within 24 hours with the first result (moneta FR-CK-02), so an app's retries of one call must fall within 24 hours. | The core's BR-47, on Moneta's own mechanism. |
| BR-08 | A checkout is opened on Moneta's hosted page for the mapped price, the quantity, the coupon's Moneta code, the customer, the reference, an expiry of 24 hours (Moneta's longest), `_SUCCESS_URL` and `_CANCEL_URL`. The embedded style is Rejected with `billing.style_not_supported`; the hosted style without both addresses set is Rejected with `billing.style_not_configured`. | Moneta's checkout is its own page only, and needs both addresses (moneta FR-CK-01). |
| BR-09 | A checkout names its customer by Moneta's public identifier when the request carries a customer id, otherwise by the request's email when it carries one, otherwise not at all: Moneta's page asks for the email, and when the checkout is paid Moneta uses the seller's customer with that email or creates one with the app's reference (moneta FR-CK-22). | The core's BR-48; a first-time customer has no Moneta id. |
| BR-10 | The reference and its proof travel in the checkout's metadata, under the field names of `ReferenceProofOptions`. Moneta copies a checkout's metadata to the subscription it creates and returns it in both objects and their events (moneta FR-CK-34, moneta FR-CK-35 and moneta BR-56, added on 2026-12-12), so the package reports a reference only when its proof verifies. The reference also goes in Moneta's own reference field, for the customer Moneta creates. | The core's BR-05 and BR-06: a reference is believed only with its proof, whoever the provider is. |
| BR-11 | A checkout's state maps one to one: Open, Processing, Paid, Failed, Expired and Canceled. Any other state is Unavailable, never a guess. | Moneta's checkout states are the core's (moneta FR-CK-21). |
| BR-12 | Cancelling a checkout reads it first: Expired answers AlreadyExpired, Paid answers AlreadyPaid and Canceled answers Canceled, with no change; Open is cancelled through Moneta and answers Canceled; Processing and Failed answer NotCancelable with the checkout's expiry, since Moneta cancels only an Open checkout (moneta FR-CK-29). | The core's cancellation states, within what Moneta allows. |
| BR-13 | Moneta's subscription states map: Trialing to Trialing, Active to Active, PastDue to PastDue, Suspended to Unpaid, Canceled to Canceled; any other state to Unknown. The raw state is kept. | Suspended means 14 days unpaid, no access, the overdue bill still payable in the customer area: what the core's Unpaid means. A state of its own would make every other provider map something it never reports. |
| BR-14 | A subscription set to cancel at the end of its period is reported with its state, canceling at period end, and the period's end as the date. | Moneta keeps it Active until the period ends. |
| BR-15 | Only Moneta's Canceled answers Canceled when the app asks whether a subscription is canceled. | The core's BR-13. |
| BR-16 | A plan change sends the new mapped price, and a quantity change the new seats, through Moneta's change request. Moneta applies a rise at once and schedules a cheaper price or fewer seats for the next renewal (moneta FR-SB-23); both answer Ok with `true`, and the app learns of a scheduled change from the `subscription.updated` event. | The contract's change answers whether Moneta accepted it, not when it applies. |
| BR-17 | A subscription is cancelled at once when the app asks Immediately, and at the end of its period when it asks AtPeriodEnd, through Moneta's cancel request. | The core's BR-49; Moneta supports both (moneta FR-SB-26). |
| BR-18 | The customer portal is a session link into Moneta's customer area for the customer's public identifier, returning to `_RETURN_URL` when it is set. The link works once, for 15 minutes (moneta FR-AU-10). A subscription id is accepted and not sent: the customer area shows all the customer's subscriptions. | Moneta's customer area is its portal. |
| BR-19 | Prices are read from Moneta's product list. Each mapped price is reported under its plan code and cycle, or its product code, with one amount for each currency it has; a listed price not in the map is left out, and a mapped price Moneta does not list (archived) is left out and logged by its code. | The core's `Price`, with one amount per currency. |
| BR-20 | A webhook is authentic only when one of the `webhook-signature` signatures equals the HMAC-SHA256 of `"{webhook-id}.{webhook-timestamp}.{body}"` under the signing secret, compared in constant time, and `webhook-timestamp` is within 5 minutes of the `now` the caller passes. | The Standard Webhooks scheme Moneta signs with (moneta FR-EV-07), and the Polar package's tolerance. |
| BR-21 | `checkout.*` events are read with the checkout, a paid one-off checkout as a purchase; `subscription.*` events with the subscription; every other Moneta event (bills, payments, refunds, disputes, invoices, customers) as an event carrying neither, which the app may ignore. | The contract's events concern checkouts, subscriptions and purchases only. |
| BR-22 | Moneta's own refusals are answered as Rejected with Moneta's code, never checked again by the package: a quantity above one for a price not per seat, an archived price, a price with no amount in the subscription's currency. | Moneta owns its catalog's rules; repeating them here would let the two drift. |

## Validation Constraints

| Field | Constraints |
|---|---|
| `_BASE_URL` | Required; absolute `https`, or `http` on localhost. |
| `_API_KEY` | Required; never logged. |
| `_WEBHOOK_SECRET` | Required; `whsec_`; never logged. |
| `_PRICE_IDS` | Required; well-formed entries; no repeated plan code, product code or price id; covers the app's plan codes when given. |
| `_COUPON_IDS` | Optional; well-formed entries; no repeated code. |
| `_SUCCESS_URL`, `_CANCEL_URL` | Required for the hosted style; absolute `https`, or `http` on localhost. |
| `_RETURN_URL` | Optional; absolute `https`, or `http` on localhost. |

## Permissions

None beyond the core's: the API key, the webhook signature and the reference proof. Moneta answers a
record of another seller as if it did not exist (moneta FR-AU-07), which the package reports as Moneta's
refusal.

## Lifecycle

- **Checkout:** Open → Processing while a payment is pending → Paid, or Failed, from which the
  customer may try again until it expires; Expired at its expiry; Canceled by the app. Each is
  reported, never acted on, by the package.
- **Subscription:** Trialing → Active; Active ⇄ PastDue while Moneta retries → Suspended → Active when
  the overdue bill is paid, or Canceled; any → Canceled, at once or at the end of its period.
- **Deletion:** not applicable; the package stores nothing.

## Prohibitions

- Never log the API key, the signing secret, a body, a reference, an email or a real path with ids.
- Never verify a webhook against the system clock.
- Never retry a call on its own: the app retries, with the same idempotency key.
- Never report a reference whose proof does not verify.
- Never reach past Moneta's App API to the payment companies behind it.
