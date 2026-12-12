# System Requirements Document — ArturRios.Billing.Moneta

## 1. Introduction

### 1.1 Purpose

This document specifies the functional and non-functional requirements for
**ArturRios.Billing.Moneta**, the Moneta implementation of `ArturRios.Billing`'s `IBillingProvider`.

The concrete technology stack — platform and language versions, libraries, the Moneta App API and
tooling — is defined in the [Technology Stack Document](Technology%20Stack%20Document.md). This
document states requirements and refers to that one for specific technologies and versions rather than
restating them.

The rules of the contract (`ArturRios.Billing`'s `docs/initial/Business Rules.md`, cited here as
"core BR-xx") bind this package too; the requirements below realize them for Moneta, together with this
repository's own [Business Rules](../initial/Business%20Rules.md).

Moneta facts were checked against `moneta-docs`' System Requirements Document on 2026-12-12: §5.9
*App API and Events* for the endpoints and events, and §5.11 *App API Payloads* for every field, cited
here as "moneta §5.11". When implementing a use case shows `moneta-docs` and this document disagree, the
gap is fixed in the document that is wrong before the code is written.

### 1.2 Scope

The package covers six areas: registration and settings; checkouts (create, read, cancel); subscriptions
(plan change, seat change, cancel, cancellation read, state mapping); the customer portal and prices;
webhooks (authentication and reading); and the Moneta API client that every operation goes through.

### 1.3 Definitions

| Term | Definition |
| --- | --- |
| **The system** | The `ArturRios.Billing.Moneta` package: `AddMonetaBilling`, `MonetaOptions`, `MonetaBillingProvider` and `MonetaClient`. |
| **Prefix** | The app's own setting prefix; settings are read as `{PREFIX}_MONETA_{NAME}`. |
| **Start-up failure** | An `InvalidOperationException` thrown by registration, naming the setting and never its value. Registration is the only place the system throws. |
| **Library error code** | One of `ArturRios.Billing`'s `BillingErrorCodes`, prefixed `billing.`, used when the system refuses a request before calling Moneta. |
| **Moneta code** | A `moneta.*` code from the `errors` of Moneta's `DataOutput` answer. |
| **Path template** | A request path with its ids replaced by names, such as `/checkouts/{id}`, used in logs instead of the real path. |
| **Writing request** | A request that creates or changes something at Moneta, and so carries an idempotency key. |

Every other term is defined in the [Vision Document](Vision%20Document.md) §1.3.

---

## 2. System Overview

```mermaid
graph LR
    subgraph Clients
        APP[Consuming app]
        HOOK[App's webhook endpoint]
    end

    subgraph ArturRios.Billing.Moneta
        REG[AddMonetaBilling<br/>MonetaOptions]
        PROV[MonetaBillingProvider]
        READER[Webhook reader]
        CLIENT[MonetaClient]
    end

    subgraph Infrastructure
        CORE[ArturRios.Billing<br/>contract and helpers]
        MONETA[Moneta App API]
    end

    APP --> REG
    APP --> PROV
    HOOK --> READER
    PROV --> CLIENT
    CLIENT --> MONETA
    REG --> CORE
    PROV --> CORE
    READER --> CORE
```

---

## 3. Functional Requirements

### 3.1 Registration and Settings (RG)

| ID | Requirement |
| --- | --- |
| FR-RG-01 | The system shall register Moneta through `AddMonetaBilling(services, read, prefix, options)`, reading `{PREFIX}_MONETA_BASE_URL`, `_API_KEY`, `_WEBHOOK_SECRET`, `_PRICE_IDS`, `_COUPON_IDS`, `_SUCCESS_URL`, `_CANCEL_URL` and `_RETURN_URL` through `PrefixedSettings`. |
| FR-RG-02 | The system shall offer an `AddMonetaBilling` overload that takes a ready `MonetaOptions` object and validates it by the same rules as the settings. |
| FR-RG-03 | The system shall fail start-up when `_BASE_URL`, `_API_KEY`, `_WEBHOOK_SECRET` or `_PRICE_IDS` is missing or blank, naming every missing setting and no value. |
| FR-RG-04 | The system shall fail start-up when `_BASE_URL` is not an absolute `https` address, or `http` on localhost, with no query or fragment, and shall send every request to `{_BASE_URL}/api/v1/…`. |
| FR-RG-05 | The system shall read `_PRICE_IDS` with `PlanMap`: `plan:monthlyPriceId:yearlyPriceId` entries for plans and `product:priceId` entries for one-off products, comma-separated, each id a Moneta price's public identifier. |
| FR-RG-06 | The system shall fail start-up when `_PRICE_IDS` repeats a code or a price id, naming the repeated price id. |
| FR-RG-07 | The system shall fail start-up, naming the missing plan codes, when the app passes its plan codes and `_PRICE_IDS` lacks any of them. |
| FR-RG-08 | The system shall read the optional `_COUPON_IDS` with `CouponMap` (`code:monetaCouponCode` entries, comma-separated) and fail start-up when it repeats a code or a Moneta coupon code. |
| FR-RG-09 | The system shall fail start-up when `_SUCCESS_URL`, `_CANCEL_URL` or `_RETURN_URL` is set and is not an absolute `https` address, or `http` on localhost. |
| FR-RG-10 | The system shall fail start-up when `_WEBHOOK_SECRET` is not `whsec_` followed by valid base64, the form of Standard Webhooks secrets. |
| FR-RG-11 | The system shall register `MonetaBillingProvider` as `IBillingProvider`, with the name `moneta`, and make no network call while registering. |
| FR-RG-12 | The system shall sign and verify references with the `ReferenceProofOptions` the app passes in the registration options, or the library's defaults when it passes none. |
| FR-RG-13 | The system shall ship a README that explains Moneta's environments, creating the integration in Moneta's seller area, its API key, the price ids and coupon codes to map, and the `_PRICE_IDS` and `_COUPON_IDS` formats. |
| FR-RG-14 | The system's README shall explain the webhook endpoint and its signing secret, shown in full only once; the events the package reads (`checkout.*` and `subscription.*`); `_SUCCESS_URL`, `_CANCEL_URL` and `_RETURN_URL`; and that whether customers may type coupon codes is the seller's setting in Moneta. |

### 3.2 Checkouts (CK)

| ID | Requirement |
| --- | --- |
| FR-CK-01 | The system shall run `CheckoutRequestValidator` on every checkout request before calling Moneta, with the hosted style as the only supported style, and answer Rejected with the library error code it returns. |
| FR-CK-02 | The system shall resolve a subscription checkout's plan code and cycle to a price id through the price map, and answer Rejected `billing.unknown_plan`, without calling Moneta, when there is none. |
| FR-CK-03 | The system shall resolve a one-off checkout's product code to a price id, and answer Rejected `billing.unknown_product`, without calling Moneta, when there is none. |
| FR-CK-04 | The system shall resolve a coupon code to a Moneta coupon code through the coupon map, and answer Rejected `billing.unknown_coupon`, without calling Moneta, when the code is not in the map. |
| FR-CK-05 | The system shall answer Rejected `billing.style_not_configured`, without calling Moneta, when `_SUCCESS_URL` or `_CANCEL_URL` is not set. |
| FR-CK-06 | The system shall create the checkout with `POST /checkouts`, sending the resolved `priceId`, the request's `quantity`, the resolved `couponCode`, `_SUCCESS_URL` as `successUrl` and `_CANCEL_URL` as `cancelUrl`, and no `expiresAt`, so Moneta's default of 24 hours applies. |
| FR-CK-07 | The system shall put the reference and its proof in the checkout's `metadata`, under the field names of the `ReferenceProofOptions` in use, and send the reference as `reference` too. |
| FR-CK-08 | The system shall send the request's customer id as `customerId` when it has one; otherwise its customer email as `email` when it has one; otherwise neither. |
| FR-CK-09 | The system shall accept a request that allows customer coupons and send Moneta nothing for it, since whether customers may type a code on Moneta's checkout is the seller's setting in Moneta. |
| FR-CK-10 | The system shall answer a created checkout with a `CheckoutSession` in the hosted style, holding the checkout's `id`, its `url`, no client secret, and its `expiresAt`. |
| FR-CK-11 | The system shall read a checkout's state with `GET /checkouts/{id}`, mapping `Open`, `Processing`, `Paid`, `Failed`, `Expired` and `Canceled` one to one, and keeping the state as the raw status. |
| FR-CK-12 | The system shall answer Unavailable for a checkout state Moneta does not document, logging the path template and the state. |
| FR-CK-13 | The system shall answer a checkout cancellation by first reading the checkout with `GET /checkouts/{id}`, and answer AlreadyExpired for `Expired`, AlreadyPaid for `Paid` and Canceled for `Canceled`, sending Moneta no change. |
| FR-CK-14 | The system shall cancel an `Open` checkout with `POST /checkouts/{id}/cancel`, and answer Canceled. |
| FR-CK-15 | The system shall answer NotCancelable, with the checkout's `expiresAt`, for a `Processing` or `Failed` checkout, sending Moneta no change. |
| FR-CK-16 | The system shall answer Unavailable when asked to cancel a checkout whose state Moneta does not document. |
| FR-CK-17 | The system shall answer Rejected with Moneta's code when Moneta refuses to cancel a checkout that was `Open` when read. |

### 3.3 Subscriptions (SU)

| ID | Requirement |
| --- | --- |
| FR-SU-01 | The system shall resolve a plan change's plan code and cycle to a price id, and answer Rejected `billing.unknown_plan`, without calling Moneta, when there is none. |
| FR-SU-02 | The system shall change a subscription's plan with `POST /subscriptions/{id}/change` carrying `priceId`, answering Ok `true` whether Moneta applies the change at once or schedules it for the next renewal. |
| FR-SU-03 | The system shall answer Rejected `billing.quantity_invalid`, without calling Moneta, for a quantity change below one. |
| FR-SU-04 | The system shall change a subscription's seats with `POST /subscriptions/{id}/change` carrying `quantity`, answering Ok `true` whether Moneta applies the change at once or schedules it. |
| FR-SU-05 | The system shall cancel a subscription with `POST /subscriptions/{id}/cancel`, sending `timing` `Immediately` when asked Immediately and `AtPeriodEnd` when asked AtPeriodEnd, and answer Ok `true`. |
| FR-SU-06 | The system shall read whether a subscription is canceled with `GET /subscriptions/{id}`, answering Canceled for the state `Canceled`. |
| FR-SU-07 | The system shall answer NotCanceled for `Trialing`, `Active`, `PastDue` and `Suspended`. |
| FR-SU-08 | The system shall answer Unavailable, a 4xx included, when it cannot read a subscription whose cancellation it is asked about, and for a state Moneta does not document, logging the path template and the state. |
| FR-SU-09 | The system shall map Moneta's subscription states — `Trialing` Trialing, `Active` Active, `PastDue` PastDue, `Suspended` Unpaid, `Canceled` Canceled — and any other state to Unknown, keeping the state as the raw status. |
| FR-SU-10 | The system shall report a subscription with `cancelAtPeriodEnd` true as canceling at period end, with `currentPeriodEnd` as the cancellation date. |
| FR-SU-11 | The system shall report a subscription's `trialEnd` as its trial end and its `currentPeriodEnd` as its period end. |
| FR-SU-12 | The system shall report a subscription's `quantity` as its quantity. |
| FR-SU-13 | The system shall report the plan code and cycle its `priceId` maps to, and no plan code or cycle when the price id is not in the map. |
| FR-SU-14 | The system shall report a subscription's `id` and `customerId` as its id and customer id. |
| FR-SU-15 | The system shall report a subscription's reference only when the proof beside it in the subscription's `metadata` verifies with `ReferenceProof`. |

### 3.4 Portal and Prices (PP)

| ID | Requirement |
| --- | --- |
| FR-PP-01 | The system shall open the customer portal with `POST /customers/{id}/session-links`, the customer id in the path and `_RETURN_URL` as `returnUrl` when it is set, answering Ok with the link's `url`. |
| FR-PP-02 | The system shall accept a subscription id for the portal and not send it, since Moneta's customer area shows every subscription of the customer. |
| FR-PP-03 | The system shall read prices with one `GET /products`. |
| FR-PP-04 | The system shall report each listed price whose id is in the price map as a `Price` with the code and cycle the map gives it, and one `PriceAmount` for each entry of its `amounts`. |
| FR-PP-05 | The system shall leave out a listed price whose id is not in the price map. |
| FR-PP-06 | The system shall leave out a mapped price Moneta does not list, being archived, and log its plan or product code. |
| FR-PP-07 | The system shall answer Unavailable for the whole price read when a mapped price has no amount, or an amount or currency it cannot read, logging the path template. |

### 3.5 Webhooks (WH)

| ID | Requirement |
| --- | --- |
| FR-WH-01 | The system shall read the `webhook-id`, `webhook-timestamp` and `webhook-signature` headers whatever their case. |
| FR-WH-02 | The system shall read a request lacking any of the three headers as Invalid. |
| FR-WH-03 | The system shall read a request whose `webhook-timestamp` is not a whole number of Unix seconds as Invalid. |
| FR-WH-04 | The system shall read a request whose timestamp is more than 5 minutes from the `now` it is given, either way, as Invalid. |
| FR-WH-05 | The system shall compute the signature as the HMAC-SHA256 of `"{webhook-id}.{webhook-timestamp}.{body}"`, keyed by the base64-decoded part of the secret after `whsec_`. |
| FR-WH-06 | The system shall compare every space-separated `v1,<base64>` signature in the header in constant time, read the request as authentic when any matches, and ignore signatures of other versions. |
| FR-WH-07 | The system shall never throw while authenticating, reading a malformed signature header as Invalid. |
| FR-WH-08 | The system shall read an authentic request whose body is not JSON, or lacks `id`, `type`, `createdAt` or `data`, as Unreadable. |
| FR-WH-09 | The system shall report an event's id as the `webhook-id`, its type as the body's `type`, and its time as the body's `createdAt`. |
| FR-WH-10 | The system shall report every `subscription.*` event with the subscription its `data` holds, read by FR-SU-09 to FR-SU-15. |
| FR-WH-11 | The system shall report a `checkout.paid` event whose checkout has no `subscriptionId` as a purchase: the checkout's `id`, `customerId`, the product code its `priceId` maps to, `quantity`, `total`, `currency` and verified reference. |
| FR-WH-12 | The system shall report every other authentic event — `checkout.*` for a plan, and every bill, payment, refund, dispute, invoice and customer event — with neither a subscription nor a purchase. |
| FR-WH-13 | The system shall report a purchase's reference only when the proof beside it in the checkout's `metadata` verifies with `ReferenceProof`. |

### 3.6 Moneta API Client (HT)

| ID | Requirement |
| --- | --- |
| FR-HT-01 | The system shall send the API key as `Authorization: Bearer <key>` on every request. |
| FR-HT-02 | The system shall check a creating or changing call's idempotency key with the core's `IdempotencyKeys` before anything else, answering Rejected with its code without calling Moneta, and shall send the key unchanged as the `Idempotency-Key` header of the call's one writing request: `POST /checkouts`, `POST /checkouts/{id}/cancel`, `POST /subscriptions/{id}/change` or `POST /subscriptions/{id}/cancel`. The reads a call makes first carry no key. |
| FR-HT-03 | The system shall answer Ok, with the value read from `data`, for a 2xx `DataOutput` answer whose `success` is true and whose `data` holds what was asked. |
| FR-HT-04 | The system shall answer Rejected for a 4xx answer other than 429, carrying the first entry of the `DataOutput`'s `errors`, or no code when the body is not a `DataOutput` or its `errors` is empty. |
| FR-HT-05 | The system shall answer Unavailable for a 429 answer. |
| FR-HT-06 | The system shall answer Unavailable for a 5xx answer, a timeout or a network failure. |
| FR-HT-07 | The system shall answer Unavailable for a 2xx answer that is not a `DataOutput`, whose `success` is false, or whose `data` is not what was asked. |
| FR-HT-08 | The system shall time every call out after 15 seconds. |
| FR-HT-09 | The system shall log only the method, the path template, the status and the Moneta code of a failed call, and remove the client factory's own loggers. |
| FR-HT-10 | The system shall let an `OperationCanceledException` from the caller's own cancellation token propagate. |
| FR-HT-11 | The system shall write and read JSON with camelCase names, as moneta §5.11 lays out, and ignore fields it does not know. |

---

## 4. Data Model

### 4.0 Identifier Strategy

The package stores nothing and has no identifiers of its own. Moneta's public identifiers — checkout,
subscription, customer and price ids, all UUIDs — are carried as opaque strings, exactly as Moneta gives
them. The app's identifier is the reference, an opaque string of at most 200 characters, carried in the
checkout's metadata beside its proof and copied by Moneta onto the subscription the checkout creates.
Plan codes, product codes and coupon codes are the app's own; the two maps translate them to Moneta's
price ids and coupon codes, and back.

### 4.1 Entity Relationship Diagram

```mermaid
erDiagram
    MONETA_OPTIONS ||--|{ PRICE_MAP_ENTRY : holds
    MONETA_OPTIONS ||--o{ COUPON_MAP_ENTRY : holds
    PRICE_MAP_ENTRY ||--|| PRICE : "names"
    COUPON_MAP_ENTRY ||--|| COUPON : "names"
    CHECKOUT }o--|| PRICE : sells
    CHECKOUT ||--o| SUBSCRIPTION : creates
    WEBHOOK_DELIVERY ||--|| EVENT_BODY : carries
    EVENT_BODY }o--o| CHECKOUT : "is about"
    EVENT_BODY }o--o| SUBSCRIPTION : "is about"
```

### 4.2 MonetaOptions Fields

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| BaseUrl | `Uri` | required; `https`, or `http` on localhost | Moneta's address in the chosen environment. |
| ApiKey | string | required; never logged | The integration's API key. |
| WebhookSecret | string | required; `whsec_` + base64; never logged | The integration's signing secret. |
| Prices | `PlanMap` | required; unique codes and ids | Plan code + cycle, and product code, to Moneta price id. |
| Coupons | `CouponMap` | optional; unique codes | Coupon code to Moneta coupon code. |
| SuccessUrl | `Uri?` | optional; `https`, or `http` on localhost | Where Moneta returns the customer after paying. |
| CancelUrl | `Uri?` | optional; `https`, or `http` on localhost | Where Moneta returns the customer who leaves the checkout. |
| ReturnUrl | `Uri?` | optional; `https`, or `http` on localhost | Where the customer area links back to. |

### 4.3 Checkout Fields Used

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| id | uuid | required | The checkout id the app keeps. |
| url | text | required | Moneta's checkout page. |
| state | text | `Open`, `Processing`, `Paid`, `Failed`, `Expired`, `Canceled` | Mapped by FR-CK-11. |
| expiresAt | time | required | At most 24 hours after creation. |
| priceId | uuid | required | Mapped back to a product code for a purchase. |
| quantity | integer | at least 1 | Units bought. |
| customerId | uuid | set once paid | Moneta's customer id. |
| currency, total | text, integer | set with the billing country | The amount to pay, in minor units. |
| subscriptionId | uuid | set when a plan's checkout is paid | Tells a plan's checkout from a purchase. |
| metadata | object | at most 20 entries; keys at most 40 characters; values at most 500 | Carries the reference and its proof. |

### 4.4 Subscription Fields Used

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| id | uuid | required | Subscription id. |
| customerId | uuid | required | Moneta's customer id. |
| state | text | `Trialing`, `Active`, `PastDue`, `Suspended`, `Canceled` | Mapped by FR-SU-09. |
| priceId | uuid | required | Mapped back to a plan code and cycle. |
| quantity | integer | at least 1 | Seats. |
| cancelAtPeriodEnd | boolean | required | Canceling at period end. |
| currentPeriodEnd | time | required | Period end, and the cancellation date when canceling. |
| trialEnd | time | set while Trialing | Trial end. |
| metadata | object | copied from the checkout | Reference and proof. |

### 4.5 Price Fields Used

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| id | uuid | required | Matched against the price map. |
| amounts | list of `{ currency, amount }` | at least one | One amount per currency, in minor units. |

### 4.6 Answer and Webhook Fields Used

| Field | Type | Constraints | Description |
| --- | --- | --- | --- |
| data | answer object | `null` on a refusal | What was asked. |
| errors | answer list of text | empty on success | `moneta.*` codes, the main one first. |
| success | answer boolean | required | Whether `errors` is empty. |
| webhook-id | header | required | Event id, equal to the body's `id`. |
| webhook-timestamp | header | Unix seconds | Checked against `now`. |
| webhook-signature | header | one or more `v1,<base64>` | HMAC-SHA256 signatures. |
| type | body text | required | Event type, such as `subscription.updated` or `checkout.paid`. |
| createdAt | body time | required | When the event happened. |
| data | body object | required | The checkout, subscription or other object. |

---

## 5. Public API Surface

### 5.1 .NET API

| Member | Description | Requirement |
| --- | --- | --- |
| `AddMonetaBilling(IServiceCollection, Func<string,string?> read, string prefix, MonetaRegistrationOptions? options)` | Reads, validates and registers. | FR-RG-01, FR-RG-03 – FR-RG-12 |
| `AddMonetaBilling(IServiceCollection, MonetaOptions options, MonetaRegistrationOptions? registration)` | Registers ready options. | FR-RG-02 |
| `MonetaRegistrationOptions` | The app's plan codes and `ReferenceProofOptions`. | FR-RG-07, FR-RG-12 |
| `MonetaOptions` | The validated settings. | FR-RG-03 – FR-RG-10 |
| `MonetaBillingProvider : IBillingProvider` (`Name` = `moneta`) | Every contract operation. | FR-CK-*, FR-SU-*, FR-PP-*, FR-WH-* |

### 5.2 Moneta API Calls

| Method | Path | Description | Requirement |
| --- | --- | --- | --- |
| POST | `/checkouts` | Open a checkout. | FR-CK-06 |
| GET | `/checkouts/{id}` | Read a checkout, for its state or before a cancellation. | FR-CK-11, FR-CK-13 |
| POST | `/checkouts/{id}/cancel` | Cancel an open checkout. | FR-CK-14 |
| POST | `/subscriptions/{id}/change` | Change price or seats. | FR-SU-02, FR-SU-04 |
| POST | `/subscriptions/{id}/cancel` | Cancel at once or at period end. | FR-SU-05 |
| GET | `/subscriptions/{id}` | Read a subscription. | FR-SU-06 |
| POST | `/customers/{id}/session-links` | Open the customer area. | FR-PP-01 |
| GET | `/products` | Read products and their prices. | FR-PP-03 |

Paths are relative to `{_BASE_URL}/api/v1` (FR-RG-04). Webhooks are received by the app and passed to
`ReadWebhook`; the package exposes no endpoint.

---

## 6. Non-Functional Requirements

| ID | Category | Requirement |
| --- | --- | --- |
| NFR-01 | Security | The system shall never log the API key, the webhook secret, a request or response body, a reference, an email, or a path with real ids. |
| NFR-02 | Security | The system shall compare every signature in constant time. |
| NFR-03 | Reliability | The system shall never throw from a provider call or a webhook reading for anything Moneta or the network does. |
| NFR-04 | Performance | The system shall make at most one Moneta call per operation, except a checkout cancellation, which reads the checkout first. No other latency or throughput target is set for the first version. |
| NFR-05 | Compatibility | The system shall depend only on ArturRios.Billing, the .NET extension libraries and .NET itself, as listed in the [Technology Stack Document](Technology%20Stack%20Document.md). |
| NFR-06 | Maintainability | The system shall document every public member with XML documentation. |
| NFR-07 | Testability | The system shall verify webhooks against the `now` it is given, never the system clock. |
| NFR-08 | Operability | The system shall never retry a call itself; it answers Unavailable and leaves retrying, with the same idempotency key, to the app. |
| NFR-09 | Conformance | The system shall pass the ArturRios.Billing.Testing conformance kit, declaring the hosted style only, checkout cancellation, Moneta's documented subscription and checkout states, a 5-minute webhook tolerance, BRL and USD, and that its provider takes idempotency keys. |

---

## 7. Authorization Matrix

The package has no users or roles: the consuming app holds every operation. What stands in for
authorization is a credential check on each side.

| Operation | API key | Webhook secret | Reference proof |
| --- | --- | --- | --- |
| Checkout, subscription, portal and price calls | ✅ required on every call | ❌ not used | ⚠️ sent with every checkout |
| Reading a webhook | ❌ not used | ✅ required to authenticate | ⚠️ required to report a reference |

Legend: ✅ required · ⚠️ applies under the stated condition · ❌ not involved.

---

## 8. Checkout and Subscription Lifecycle

```mermaid
flowchart TD
    A[App starts a checkout] --> B{Request valid and codes mapped?}
    B -->|No| R[Rejected with a library error code]
    B -->|Yes| C[Moneta checkout: Open]
    C --> D{Customer pays?}
    D -->|Payment starts| E[Processing]
    E -->|Payment succeeds| F[Paid]
    E -->|Payment fails| G[Failed: the customer may try again]
    G --> E
    D -->|App cancels| X[Canceled]
    D -->|24 hours pass| H[Expired]
    F --> I{Kind}
    I -->|Plan| J[Subscription created, metadata copied]
    I -->|One-off| K[Purchase reported from checkout.paid]
    J --> L{Later}
    L -->|Plan or seat change| J
    L -->|App cancels at once| M[Canceled]
    L -->|App cancels at period end| N[Active, canceling, then Canceled]
    L -->|Renewal fails| P[PastDue, then Suspended: Unpaid, then Active or Canceled]
```

Moneta cancels only an Open checkout; a Processing or Failed one is reported NotCancelable with its
expiry. Nothing is deleted: the package stores nothing, and Moneta keeps its own records.

---

## 9. Traceability

| Feature | Requirements |
| --- | --- |
| F-01 Registration and settings | FR-RG-01 through FR-RG-14 |
| F-02 Checkouts | FR-CK-01 through FR-CK-17 |
| F-03 Subscriptions | FR-SU-01 through FR-SU-15 |
| F-04 Portal and prices | FR-PP-01 through FR-PP-07 |
| F-05 Webhooks | FR-WH-01 through FR-WH-13 |
| F-06 Moneta API client | FR-HT-01 through FR-HT-11 |

| Business Rule | Realized by |
| --- | --- |
| BR-01 | FR-RG-01, FR-RG-03 |
| BR-02 | FR-RG-04, FR-RG-09 |
| BR-03 | FR-RG-03, FR-HT-01 |
| BR-04 | FR-RG-10 |
| BR-05 | FR-RG-05, FR-RG-06, FR-RG-07, FR-RG-08, FR-CK-02, FR-CK-03, FR-CK-04, FR-SU-01 |
| BR-06 | FR-HT-03, FR-HT-04, FR-HT-05, FR-HT-06, FR-HT-07, FR-HT-08 |
| BR-07 | FR-HT-02 |
| BR-08 | FR-CK-01, FR-CK-05, FR-CK-06, FR-CK-09, FR-CK-10 |
| BR-09 | FR-CK-08 |
| BR-10 | FR-CK-07, FR-SU-15, FR-WH-13 |
| BR-11 | FR-CK-11, FR-CK-12 |
| BR-12 | FR-CK-13, FR-CK-14, FR-CK-15, FR-CK-16, FR-CK-17 |
| BR-13 | FR-SU-09 |
| BR-14 | FR-SU-10 |
| BR-15 | FR-SU-06, FR-SU-07, FR-SU-08 |
| BR-16 | FR-SU-02, FR-SU-04 |
| BR-17 | FR-SU-05 |
| BR-18 | FR-PP-01, FR-PP-02 |
| BR-19 | FR-PP-03, FR-PP-04, FR-PP-05, FR-PP-06, FR-PP-07 |
| BR-20 | FR-WH-01, FR-WH-02, FR-WH-03, FR-WH-04, FR-WH-05, FR-WH-06, FR-WH-07 |
| BR-21 | FR-WH-10, FR-WH-11, FR-WH-12 |
| BR-22 | FR-HT-04 |

| Area code | Area |
| --- | --- |
| RG | Registration and settings |
| CK | Checkouts |
| SU | Subscriptions |
| PP | Portal and prices |
| WH | Webhooks |
| HT | Moneta API client |
