# Vision Document — ArturRios.Billing.Moneta

## 1. Introduction

### 1.1 Purpose

This document establishes why `ArturRios.Billing.Moneta` exists and what it must achieve.
`ArturRios.Billing.Moneta` is a .NET class library that implements `ArturRios.Billing`'s
`IBillingProvider` with **Moneta**, the owner's own billing engine, so that an app coded against the
neutral billing contract can sell through Moneta by registering this package and its settings, and never
learn which payment company Moneta charged.

### 1.2 Scope

The package covers every operation of the contract over Moneta's App API: starting a checkout on
Moneta's hosted page for a subscription or a one-off purchase (with seats, coupons, the price's trial and
the customer's email), reading and cancelling a checkout, changing a subscription's plan or seats,
cancelling a subscription at once or at the end of its period, reading whether it is canceled, opening
Moneta's customer area, reading prices, and reading Moneta's webhooks. Every call that creates or changes
something carries the app's idempotency key to Moneta. It reads its settings under a prefix the app
chooses, and ships a README for setting the integration up in Moneta.

It does **not**:

- store anything — customers, subscriptions, checkouts and processed events stay in the app and in Moneta;
- act on events, or hold billing policy: Moneta holds renewals, retries, suspension and refunds;
- offer the embedded checkout style — Moneta's checkout is its own hosted page;
- expose Moneta's payment methods, bills, payments, refunds, disputes, invoices or customers' data, which
  apps see only as events they may ignore;
- expose anything only Moneta has, such as its "gives access" flag: access is read from the neutral state;
- change Moneta itself, which lives in `moneta-api`, `moneta-ui` and `moneta-docs`.

### 1.3 Definitions and Acronyms

| Term | Definition |
| --- | --- |
| **Moneta** | The owner's billing engine: plans, checkouts, subscriptions, renewals and retries, over the payment companies its sellers connect (Stripe in its first release). |
| **App API** | Moneta's API for apps, under `/api/v1/`, specified in `moneta-docs` §5.9 and §5.11. |
| **Integration** | Moneta's record of one app of one seller: its API key, webhook endpoint and signing secret. |
| **Contract** | `ArturRios.Billing`: `IBillingProvider` and the neutral records and enums it uses. |
| **Consuming app** | A .NET API that registers this package and calls `IBillingProvider`. |
| **Moneta environment** | The Moneta the package talks to: development, homologation or production, each with its own address and integrations. |
| **Price** | Moneta's price, known by its public identifier: for a plan, a monthly or yearly interval; for a one-off product, none; amounts in BRL, USD or both. |
| **Plan code** | The app's own name for a subscription plan; with a cycle (Monthly or Yearly) it maps to one Moneta price. |
| **Product code** | The app's own name for a one-off product; it maps to one Moneta price. |
| **Price map** | The `_PRICE_IDS` setting: plan codes and cycles, and product codes, to Moneta price ids. |
| **Coupon map** | The `_COUPON_IDS` setting: the app's coupon codes to Moneta's coupon codes. |
| **Checkout** | Moneta's hosted checkout for one price, with a page address and an expiry of at most 24 hours. |
| **Seats** | Moneta's quantity, accepted by per-seat prices only. |
| **Session link** | A one-time link into Moneta's customer area, Moneta's customer portal. |
| **Metadata** | Key-value data on a Moneta checkout, copied to the subscription it creates; it carries the reference and its proof. |
| **Idempotency key** | The app's key for one creating or changing call, sent to Moneta so a repeat does nothing twice. |
| **Reference** | The app's own opaque identifier for whoever pays, at most 200 characters. |
| **Reference proof** | An HMAC of the reference, sent with it so an event is credited only to a reference the app itself sent. |
| **Standard Webhooks** | The webhook signing specification Moneta follows: `webhook-id`, `webhook-timestamp`, `webhook-signature`. |
| **`DataOutput`** | The owner's answer envelope, which every App API answer uses, with `moneta.*` codes in its `errors`. |
| **Conformance kit** | `ArturRios.Billing.Testing`: contract tests every provider package runs. |

---

## 2. Problem Statement

The owner sells as an individual, with no CNPJ, and wants card billing that needs neither a merchant of
record nor notas fiscais. Moneta provides it, over the owner's Stripe Brasil account. But an app that
talked to Moneta's App API directly would tie its billing code to Moneta, while Paddle, Polar and Stripe
already sit behind `IBillingProvider`. Heimdall, Moneta's first user, would replace one provider-specific
billing with another. Behind the same interface, Moneta is one provider among four: an app moves between
them by changing its registration and settings.

---

## 3. Product Position Statement

| Attribute | Description |
| --- | --- |
| **For** | the owner's .NET APIs, and any other .NET app that uses `ArturRios.Billing` |
| **Who** | sell through Moneta, the owner's billing engine |
| **The ArturRios.Billing.Moneta** | Is a .NET class library published on nuget.org |
| **That** | implements the neutral billing contract with Moneta, so selling through Moneta is a package and settings change |
| **Unlike** | calling Moneta's App API by hand in each app |
| **Our product** | maps every Moneta state, checkout and event to the contract's neutral terms, carries the app's idempotency keys, proves the reference, and passes the same conformance kit as every other provider |

---

## 4. Stakeholders

| Stakeholder | Role | Concern |
| --- | --- | --- |
| Owner (Artur Rios) | Builds and releases the package and Moneta; runs the apps that use them | The package and Moneta agree, and a gap between them is fixed in the document that is wrong. |
| Consuming apps (Heimdall first, then Fortuna, Cerberus and others) | Call `IBillingProvider` | The same outcomes, states and events whichever provider is registered. |
| App authors | Configure the integration and the package | A README that says how to create the integration, its key and webhook endpoint, and fill the price map. |
| Customers | Pay on Moneta's checkout; manage billing in its customer area | A checkout that charges what the app showed, with the discount and trial they were offered. |
| Moneta | The billing engine behind the package | Correct use of its App API, with idempotency keys on every change. |
| Maintainers of ArturRios.Billing and ArturRios.Billing.Testing | Own the contract and the kit | The package honours the contract and passes the kit. |

---

## 5. High-Level Architecture

```mermaid
C4Context
    title ArturRios.Billing.Moneta — Context Diagram

    Person(customer, "Customer", "Buys a plan or a one-off product")
    System_Ext(app, "Consuming app", ".NET API coded against IBillingProvider")
    System(pkg, "ArturRios.Billing.Moneta", "IBillingProvider over Moneta's App API and webhooks")
    System_Ext(core, "ArturRios.Billing", "The neutral contract and shared helpers")
    System_Ext(moneta, "Moneta", "Billing engine: App API, hosted checkout, customer area")
    System_Ext(company, "Payment company", "Stripe in Moneta's first release")

    Rel(customer, moneta, "Pays on Moneta's checkout; manages billing in the customer area")
    Rel(app, pkg, "Starts checkouts, changes subscriptions, reads webhooks")
    Rel(pkg, core, "Implements the contract; uses its helpers")
    Rel(pkg, moneta, "Calls the App API with the integration's key")
    Rel(moneta, company, "Charges cards")
    Rel(moneta, app, "Sends signed webhooks")
```

---

## 6. Core Features

| ID | Feature | Description |
| --- | --- | --- |
| F-01 | Registration and settings | Registers Moneta as the app's provider from settings read under the app's prefix, checked at start-up. |
| F-02 | Checkouts | Starts checkouts on Moneta's hosted page for subscriptions and one-off purchases, with seats, coupons and the customer's id or email; reads their state; cancels an open one, or reports why it cannot. |
| F-03 | Subscriptions | Changes a subscription's plan or seats, cancels it at once or at the end of its period, reads whether it is canceled, and maps every Moneta state to the neutral states. |
| F-04 | Portal and prices | Opens Moneta's customer area for a customer, and reads every configured price with its amount in each currency. |
| F-05 | Webhooks | Authenticates Moneta's Standard Webhooks requests and reads checkout and subscription events, with the verified reference. |
| F-06 | Moneta API client | Calls the App API with the integration's key and the app's idempotency keys, maps every `DataOutput` answer to the contract's outcomes, and logs nothing sensitive. |

---

## 7. Domain Model Overview

```mermaid
erDiagram
    PRICE_MAP_ENTRY ||--|| PRICE : "maps to"
    COUPON_MAP_ENTRY ||--|| COUPON : "maps to"
    CHECKOUT }o--|| PRICE : "sells"
    CHECKOUT }o--o| COUPON : "applies"
    CHECKOUT }o--o| CUSTOMER : "names"
    CHECKOUT ||--o| SUBSCRIPTION : "creates"
    CUSTOMER ||--o{ SUBSCRIPTION : "holds"
    WEBHOOK_EVENT }o--o| CHECKOUT : "reports"
    WEBHOOK_EVENT }o--o| SUBSCRIPTION : "reports"
    PRICE_MAP_ENTRY {
        string Code
        string Cycle
        string PriceId
    }
    CHECKOUT {
        string Id
        string State
        string Url
        datetime ExpiresAt
        json Metadata
    }
    SUBSCRIPTION {
        string Id
        string State
        string PriceId
        int Quantity
        bool CancelAtPeriodEnd
        json Metadata
    }
```

The checkout's metadata — the reference and its proof — is copied by Moneta onto the subscription it
creates, which is how events carry the reference back. A paid checkout for a one-off product is a
purchase. The package stores none of these entities; it reads them from Moneta and reports them in the
contract's neutral records.

---

## 8. Roles Hierarchy

The package has a single kind of actor — the consuming app — and no roles; what stands in for access
control is the API key, the webhook signature and the reference proof.

---

## 9. Constraints

- The package implements `ArturRios.Billing`'s contract exactly, and depends on no app.
- It is built on the platform and libraries in the
  [Technology Stack Document](Technology%20Stack%20Document.md), and on Moneta's App API as `moneta-docs`
  specifies it.
- No provider call throws for anything Moneta or the network does; every call returns a billing result.
- Nothing sensitive is logged: no key, secret, body, reference, email, or real path with ids.
- Moneta's checkout is hosted only; an embedded checkout is refused, never faked.
- Where the package and `moneta-docs` disagree, the gap is fixed in the document that is wrong, never
  coded around.
- Tests run against stubs only; manual tests use Moneta's homologation environment, with Stripe's test
  mode; no production key is ever used in a test.
- Published on nuget.org.

---

## 10. Success Criteria

- Every Moneta fact a requirement rests on is checked against `moneta-docs` when the use case is
  implemented, and any difference is fixed in `moneta-docs` or here.
- The package passes the `ArturRios.Billing.Testing` conformance kit.
- Every use case in the [Use Case Specification Document](Use%20Case%20Specification%20Document.md)
  has tests for its main flow and each alternative flow, and the full suite passes.
- A manual run against Moneta's homologation environment starts, pays and reads a subscription checkout
  and a one-off checkout, and reads their webhooks.
- Heimdall sells its plans through Moneta with only this package.
- The first version is published on nuget.org and listed at its flat-container index.
