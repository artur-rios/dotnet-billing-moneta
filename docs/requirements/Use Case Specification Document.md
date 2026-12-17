# Use Case Specification Document — ArturRios.Billing.Moneta

## 1. Introduction

### 1.1 Purpose

This document specifies the use cases for **ArturRios.Billing.Moneta**. Each use case describes actor
interactions, preconditions, postconditions, main flows, and alternative/exception flows.

Every id in these flows — checkout, subscription, customer, price — is Moneta's public identifier,
carried as an opaque string; the reference is the app's own identifier (see
[System Requirements Document](System%20Requirements%20Document.md) §4.0). Every request and answer has
the shape `moneta-docs` §5.11 *App API Payloads* lays out. Where implementing a step shows that
`moneta-docs` and this document disagree, the gap is fixed in the document that is wrong before the code
is written.

Every call that creates or changes something first checks the app's idempotency key, refusing a missing
or over-long one with the core's code and no Moneta call, and then sends it as Moneta's
`Idempotency-Key` (FR-HT-02). Every call answers Unavailable when Moneta fails, times out, rate-limits or
cannot be reached, and Rejected with Moneta's code when Moneta refuses (FR-HT-03 to FR-HT-07); these
flows are not repeated in each use case below unless something else follows from them.

The numbering UC-01 to UC-11 is the same in the Paddle, Polar, Stripe and Moneta packages.

### 1.2 Actors

| Actor | Description |
| --- | --- |
| **Consuming app** | The .NET API that registers the package and calls `IBillingProvider`. It holds every operation; there are no roles. |
| **App operator** | Whoever sets the app's `{PREFIX}_MONETA_*` settings and creates the integration in Moneta's seller area, following the README. |
| **Moneta** | The owner's billing engine: answers the package's App API calls and sends signed webhooks to the app. |

### 1.3 Use Case Overview

```mermaid
graph LR
    subgraph Actors
        APP(("Consuming app"))
        OPS(("App operator"))
        MONETA(("Moneta"))
    end

    subgraph "Registration and settings"
        UC01[UC-01: Register the provider]
    end

    subgraph "Checkouts"
        UC02[UC-02: Start a checkout]
        UC03["UC-03: Read a checkout's state"]
        UC04[UC-04: Cancel a checkout]
    end

    subgraph "Subscriptions"
        UC05["UC-05: Change a subscription's plan"]
        UC06["UC-06: Change a subscription's quantity"]
        UC07[UC-07: Cancel a subscription]
        UC08[UC-08: Read whether a subscription is canceled]
    end

    subgraph "Portal and prices"
        UC09[UC-09: Open the customer portal]
        UC10[UC-10: Read prices]
    end

    subgraph "Webhooks"
        UC11[UC-11: Read a webhook]
    end

    OPS --> UC01
    APP --> UC01
    APP --> UC02
    APP --> UC03
    APP --> UC04
    APP --> UC05
    APP --> UC06
    APP --> UC07
    APP --> UC08
    APP --> UC09
    APP --> UC10
    APP --> UC11
    UC02 --> MONETA
    UC03 --> MONETA
    UC04 --> MONETA
    UC05 --> MONETA
    UC06 --> MONETA
    UC07 --> MONETA
    UC08 --> MONETA
    UC09 --> MONETA
    UC10 --> MONETA
    MONETA --> UC11
```

---

## 2. Use Case Specifications

---

### UC-01: Register the provider

| Field | Value |
| --- | --- |
| **ID** | UC-01 |
| **Name** | Register the provider |
| **Actors** | Consuming app, App operator |
| **Description** | The app registers Moneta as its `IBillingProvider` at start-up, from settings read under its own prefix, so a wrong setting stops the app before any customer reaches a checkout. |
| **Preconditions** | The operator has created the app's integration in Moneta, following the README, and set the app's `{PREFIX}_MONETA_*` settings. |
| **Postconditions** | `MonetaBillingProvider` is registered as `IBillingProvider` with the name `moneta`; no call was made to Moneta. |
| **Requirements** | FR-RG-01, FR-RG-02, FR-RG-03, FR-RG-04, FR-RG-05, FR-RG-06, FR-RG-07, FR-RG-08, FR-RG-09, FR-RG-10, FR-RG-11, FR-RG-12, FR-RG-13, FR-RG-14 |

**Main Flow**

1. The app calls `AddMonetaBilling` with its setting reader, its prefix and, optionally, its plan codes
   and `ReferenceProofOptions` — or with a ready `MonetaOptions`.
2. The system reads `{PREFIX}_MONETA_BASE_URL`, `_API_KEY`, `_WEBHOOK_SECRET`, `_PRICE_IDS`,
   `_COUPON_IDS`, `_SUCCESS_URL`, `_CANCEL_URL` and `_RETURN_URL`.
3. The system checks the base address and the webhook secret's form.
4. The system reads the price map and the coupon map, checking that no code or id repeats and that the
   app's plan codes are all present.
5. The system checks the success, cancel and return addresses that are set.
6. The system registers the typed Moneta client, without the factory's loggers, and
   `MonetaBillingProvider` as `IBillingProvider`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A required setting is missing or blank | Start-up fails, naming every missing setting and no value. |
| AF-02 | The base address is not absolute `https`, or `http` on localhost, or has a query or fragment | Start-up fails, naming the setting. |
| AF-03 | The webhook secret is not `whsec_` followed by base64 | Start-up fails, naming the setting. |
| AF-04 | The price map is malformed, or repeats a code or a price id | Start-up fails, naming the setting and the repeated price id. |
| AF-05 | The app passed plan codes and the map lacks some | Start-up fails, naming the missing plan codes. |
| AF-06 | The coupon map is malformed, or repeats a code or a Moneta coupon code | Start-up fails, naming the setting. |
| AF-07 | A success, cancel or return address is set and malformed | Start-up fails, naming the setting. |

---

### UC-02: Start a checkout

| Field | Value |
| --- | --- |
| **ID** | UC-02 |
| **Name** | Start a checkout |
| **Actors** | Consuming app, Moneta |
| **Description** | The app opens a checkout on Moneta's hosted page for a subscription plan and cycle, or for a one-off product, with an optional quantity, coupon and customer, carrying its signed reference, and sends the customer to the page. |
| **Preconditions** | The provider is registered (UC-01), with `_SUCCESS_URL` and `_CANCEL_URL` set. |
| **Postconditions** | An Open Moneta checkout exists, carrying the reference and its proof in its metadata; the app holds its id, page address and expiry. |
| **Requirements** | FR-CK-01, FR-CK-02, FR-CK-03, FR-CK-04, FR-CK-05, FR-CK-06, FR-CK-07, FR-CK-08, FR-CK-09, FR-CK-10, FR-HT-01, FR-HT-02, FR-HT-03, FR-HT-04, FR-HT-05, FR-HT-06, FR-HT-07, FR-HT-08, FR-HT-09, FR-HT-10, FR-HT-11 |

**Main Flow**

1. The app calls `CreateCheckoutAsync` with a `CheckoutRequest` in the hosted style and an idempotency
   key.
2. The system checks the key, then validates the request with `CheckoutRequestValidator`.
3. The system resolves the plan code and cycle, or the product code, to a Moneta price id, and the coupon
   code, if any, to a Moneta coupon code.
4. The system signs the reference and builds the metadata.
5. The system sends `POST /checkouts` with the API key and the idempotency key: the price, quantity,
   coupon, customer id or email, reference, metadata, and the success and cancel addresses.
6. Moneta answers with the checkout, Open.
7. The system answers Ok with a hosted `CheckoutSession`: the checkout's id, its page address and its
   expiry.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The idempotency key is missing or longer than 255 characters | Rejected with the core's code; Moneta is not called. |
| AF-02 | The request is invalid (reference missing or over 200 characters, quantity below one, kind and cycle incoherent, malformed email) | Rejected with the validator's `billing.` code; Moneta is not called. |
| AF-03 | The request asks for the embedded style | Rejected `billing.style_not_supported`; Moneta is not called. |
| AF-04 | The plan code and cycle, or the product code, is not in the price map | Rejected `billing.unknown_plan` or `billing.unknown_product`; Moneta is not called. |
| AF-05 | The coupon code is not in the coupon map | Rejected `billing.unknown_coupon`; Moneta is not called. |
| AF-06 | `_SUCCESS_URL` or `_CANCEL_URL` is not set | Rejected `billing.style_not_configured`; Moneta is not called. |
| AF-07 | The request carries a customer id | It is sent as `customerId`, and no email is sent. |
| AF-08 | The request carries an email and no customer id | It is sent as `email`; when the checkout is paid, Moneta uses the seller's customer with that email or creates one. |
| AF-09 | The request allows customer coupons | Nothing more is sent; the seller's setting in Moneta decides whether the page takes a code. |
| AF-10 | Moneta refuses the checkout: a quantity above one for a price not per seat, an archived price, an unusable coupon, a customer of another seller, a suspended seller | Rejected with Moneta's code. |
| AF-11 | Moneta fails, times out, rate-limits or cannot be reached | Unavailable; the method, path template and status are logged. |
| AF-12 | The app repeats the call with the same key after a timeout | Moneta answers the first checkout and opens no other. |
| AF-13 | Moneta answers 2xx without a usable checkout | Unavailable. |
| AF-14 | The caller cancels its token | The `OperationCanceledException` propagates. |

---

### UC-03: Read a checkout's state

| Field | Value |
| --- | --- |
| **ID** | UC-03 |
| **Name** | Read a checkout's state |
| **Actors** | Consuming app, Moneta |
| **Description** | The app reads where a checkout stands, for instance when the customer returns to the success address before the webhook arrives. |
| **Preconditions** | The app holds a checkout id from UC-02. |
| **Postconditions** | The app holds the checkout's neutral state and Moneta's raw state. |
| **Requirements** | FR-CK-11, FR-CK-12 |

**Main Flow**

1. The app calls `GetCheckoutStateAsync` with the checkout id.
2. The system sends `GET /checkouts/{id}`.
3. The system maps the state one to one: Open, Processing, Paid, Failed, Expired or Canceled.
4. The system answers Ok with the `CheckoutStatus`, the state kept as the raw status.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The state is one Moneta does not document | Unavailable; the path template and the state are logged. |
| AF-02 | Moneta knows no such checkout, or it is another seller's | Rejected with Moneta's code. |
| AF-03 | Moneta fails, times out or cannot be reached | Unavailable. |

---

### UC-04: Cancel a checkout

| Field | Value |
| --- | --- |
| **ID** | UC-04 |
| **Name** | Cancel a checkout |
| **Actors** | Consuming app, Moneta |
| **Description** | The app cancels a checkout the customer should no longer pay, and learns whether it was canceled, had already ended, or cannot be canceled yet. |
| **Preconditions** | The app holds a checkout id from UC-02. |
| **Postconditions** | An Open checkout is Canceled at Moneta; any other is unchanged, and the app knows why. |
| **Requirements** | FR-CK-13, FR-CK-14, FR-CK-15, FR-CK-16, FR-CK-17, FR-HT-02 |

**Main Flow**

1. The app calls `CancelCheckoutAsync` with the checkout id and an idempotency key.
2. The system checks the key, then reads the checkout with `GET /checkouts/{id}`.
3. The checkout is Open, so the system sends `POST /checkouts/{id}/cancel` with the idempotency key.
4. The system answers Ok with Canceled.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The idempotency key is missing or longer than 255 characters | Rejected with the core's code; Moneta is not called. |
| AF-02 | The checkout is Expired | Ok with AlreadyExpired; no change is sent. |
| AF-03 | The checkout is Paid | Ok with AlreadyPaid; no change is sent. |
| AF-04 | The checkout is already Canceled | Ok with Canceled; no change is sent. |
| AF-05 | The checkout is Processing or Failed | Ok with NotCancelable and the checkout's expiry; no change is sent. |
| AF-06 | The checkout's state is one Moneta does not document | Unavailable. |
| AF-07 | Moneta refuses the cancel because the checkout left Open in between | Rejected with Moneta's code; the app may read it again with UC-03. |
| AF-08 | The read or the cancel fails, times out or cannot reach Moneta | Unavailable; the app may retry with the same key. |

---

### UC-05: Change a subscription's plan

| Field | Value |
| --- | --- |
| **ID** | UC-05 |
| **Name** | Change a subscription's plan |
| **Actors** | Consuming app, Moneta |
| **Description** | The app moves a subscription to another plan or cycle; Moneta applies a rise at once and schedules a cheaper price for the next renewal. |
| **Preconditions** | The app holds a subscription id, from a webhook (UC-11). |
| **Postconditions** | Moneta has applied or scheduled the change; the app learns which from the `subscription.updated` event. |
| **Requirements** | FR-SU-01, FR-SU-02, FR-HT-02 |

**Main Flow**

1. The app calls `ChangePlanAsync` with the subscription id, the plan code, the cycle and an idempotency
   key.
2. The system checks the key, then resolves the plan code and cycle to a Moneta price id.
3. The system sends `POST /subscriptions/{id}/change` with `priceId` and the idempotency key.
4. The system answers Ok `true`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The idempotency key is missing or longer than 255 characters | Rejected with the core's code; Moneta is not called. |
| AF-02 | The plan code and cycle are not in the price map | Rejected `billing.unknown_plan`; Moneta is not called. |
| AF-03 | The new price is cheaper per period | Ok `true`; Moneta schedules the change for the next renewal and shows it in `scheduledPriceId`. |
| AF-04 | Moneta refuses: an archived price, no amount in the subscription's currency, a canceled subscription | Rejected with Moneta's code. |
| AF-05 | Moneta fails, times out or cannot be reached | Unavailable; the app may retry with the same key. |

---

### UC-06: Change a subscription's quantity

| Field | Value |
| --- | --- |
| **ID** | UC-06 |
| **Name** | Change a subscription's quantity |
| **Actors** | Consuming app, Moneta |
| **Description** | The app changes a subscription's seats; Moneta applies an increase at once and schedules a decrease for the next renewal. |
| **Preconditions** | The app holds a subscription id whose price is per seat. |
| **Postconditions** | Moneta has applied or scheduled the new quantity. |
| **Requirements** | FR-SU-03, FR-SU-04, FR-HT-02 |

**Main Flow**

1. The app calls `ChangeQuantityAsync` with the subscription id, the quantity and an idempotency key.
2. The system checks the key and the quantity.
3. The system sends `POST /subscriptions/{id}/change` with `quantity` and the idempotency key.
4. The system answers Ok `true`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The idempotency key is missing or longer than 255 characters | Rejected with the core's code; Moneta is not called. |
| AF-02 | The quantity is below one | Rejected `billing.quantity_invalid`; Moneta is not called. |
| AF-03 | The quantity is lower than the current one | Ok `true`; Moneta schedules it for the next renewal and shows it in `scheduledQuantity`. |
| AF-04 | Moneta refuses: a price not per seat, a canceled subscription | Rejected with Moneta's code. |
| AF-05 | Moneta fails, times out or cannot be reached | Unavailable; the app may retry with the same key. |

---

### UC-07: Cancel a subscription

| Field | Value |
| --- | --- |
| **ID** | UC-07 |
| **Name** | Cancel a subscription |
| **Actors** | Consuming app, Moneta |
| **Description** | The app cancels a subscription at once, so Moneta takes no further payment, or at the end of its period, so the customer keeps what was paid for. |
| **Preconditions** | The app holds a subscription id. |
| **Postconditions** | The subscription is Canceled, or set to cancel at the end of its period. |
| **Requirements** | FR-SU-05, FR-HT-02 |

**Main Flow**

1. The app calls `CancelSubscriptionAsync` with the subscription id, Immediately, and an idempotency key.
2. The system checks the key.
3. The system sends `POST /subscriptions/{id}/cancel` with `timing` `Immediately` and the idempotency
   key.
4. The system answers Ok `true`.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The idempotency key is missing or longer than 255 characters | Rejected with the core's code; Moneta is not called. |
| AF-02 | The app asks AtPeriodEnd | The system sends `timing` `AtPeriodEnd` and answers Ok `true`; the subscription stays in its state, canceling at the end of its period. |
| AF-03 | Moneta refuses: already canceled, unknown, another seller's | Rejected with Moneta's code; the app may confirm with UC-08. |
| AF-04 | Moneta fails, times out or cannot be reached | Unavailable; the app may retry with the same key or confirm with UC-08. |

---

### UC-08: Read whether a subscription is canceled

| Field | Value |
| --- | --- |
| **ID** | UC-08 |
| **Name** | Read whether a subscription is canceled |
| **Actors** | Consuming app, Moneta |
| **Description** | The app asks Moneta whether a subscription is canceled, for instance to reconcile its own records, and believes only Moneta's own word. |
| **Preconditions** | The app holds a subscription id. |
| **Postconditions** | The app knows whether Moneta says the subscription is canceled, or that it could not tell. |
| **Requirements** | FR-SU-06, FR-SU-07, FR-SU-08 |

**Main Flow**

1. The app calls `GetSubscriptionStateAsync` with the subscription id.
2. The system sends `GET /subscriptions/{id}`.
3. The state is Canceled, so the system answers Ok with Canceled.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The state is Trialing, Active, PastDue or Suspended | Ok with NotCanceled. |
| AF-02 | The state is one Moneta does not document | Unavailable; the path template and the state are logged. |
| AF-03 | Moneta refuses the read (4xx), fails, times out or cannot be reached | Unavailable: a subscription that cannot be read is never reported canceled. |

---

### UC-09: Open the customer portal

| Field | Value |
| --- | --- |
| **ID** | UC-09 |
| **Name** | Open the customer portal |
| **Actors** | Consuming app, Moneta |
| **Description** | The app sends a signed-in customer to Moneta's customer area, where they manage their subscriptions, bills and payment methods without a password. |
| **Preconditions** | The app holds the customer's Moneta id, from a webhook (UC-11). |
| **Postconditions** | The app holds a link that opens the customer area once, within 15 minutes. |
| **Requirements** | FR-PP-01, FR-PP-02 |

**Main Flow**

1. The app calls `CreatePortalSessionAsync` with the customer id.
2. The system sends `POST /customers/{id}/session-links`, with `_RETURN_URL` as `returnUrl` when it is
   set.
3. The system answers Ok with the link's address, which the app sends the customer to at once.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | The app passes a subscription id too | It is not sent; the customer area shows every subscription of the customer. |
| AF-02 | `_RETURN_URL` is not set | No return address is sent; the customer area has no link back to the app. |
| AF-03 | Moneta knows no such customer, or it is another seller's | Rejected with Moneta's code. |
| AF-04 | Moneta fails, times out or cannot be reached | Unavailable. |

---

### UC-10: Read prices

| Field | Value |
| --- | --- |
| **ID** | UC-10 |
| **Name** | Read prices |
| **Actors** | Consuming app, Moneta |
| **Description** | The app reads what every configured plan and cycle, and every one-off product, costs in each currency, to show it before the checkout. |
| **Preconditions** | The provider is registered (UC-01). |
| **Postconditions** | The app holds a `Price` for every mapped price Moneta lists. |
| **Requirements** | FR-PP-03, FR-PP-04, FR-PP-05, FR-PP-06, FR-PP-07 |

**Main Flow**

1. The app calls `GetPricesAsync`.
2. The system sends `GET /products`.
3. For each listed price whose id is in the price map, the system builds a `Price` with the code and
   cycle the map gives it, and one amount for each currency the price has.
4. The system answers Ok with the list.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A listed price is not in the price map | It is left out. |
| AF-02 | A mapped price is not listed, being archived | It is left out, and its plan or product code is logged. |
| AF-03 | A mapped price has no amount, or an amount or currency the system cannot read | Unavailable for the whole read; the path template is logged. |
| AF-04 | Moneta fails, times out or cannot be reached | Unavailable. |

---

### UC-11: Read a webhook

| Field | Value |
| --- | --- |
| **ID** | UC-11 |
| **Name** | Read a webhook |
| **Actors** | Consuming app, Moneta |
| **Description** | The app passes a request from Moneta to the package, which authenticates it and reads it as one neutral event, with the verified reference, for the app to act on. |
| **Preconditions** | The provider is registered (UC-01); Moneta delivers to the app's endpoint, signed with the integration's secret. |
| **Postconditions** | The app holds an Invalid, Unreadable or Event reading; the package acted on nothing. |
| **Requirements** | FR-WH-01, FR-WH-02, FR-WH-03, FR-WH-04, FR-WH-05, FR-WH-06, FR-WH-07, FR-WH-08, FR-WH-09, FR-WH-10, FR-WH-11, FR-WH-12, FR-WH-13, FR-SU-09, FR-SU-10, FR-SU-11, FR-SU-12, FR-SU-13, FR-SU-14, FR-SU-15 |

**Main Flow**

1. The app calls `ReadWebhook` with the request's headers, its body and the current time.
2. The system reads the `webhook-id`, `webhook-timestamp` and `webhook-signature` headers, whatever
   their case.
3. The system checks the timestamp is within 5 minutes of the time given.
4. The system computes the HMAC-SHA256 of `"{webhook-id}.{webhook-timestamp}.{body}"` and finds a
   matching `v1` signature, in constant time.
5. The system reads the body: a `subscription.*` event.
6. The system maps the subscription: state, plan code and cycle, quantity, trial and period ends,
   cancellation at period end, customer id, and the reference when its proof verifies.
7. The system answers an Event with the `webhook-id`, the type, the `createdAt` time and the
   subscription.

**Alternative Flows**

| ID | Condition | Outcome |
| --- | --- | --- |
| AF-01 | A header is missing, the timestamp is malformed or outside the tolerance, or no signature matches | Invalid; nothing throws. |
| AF-02 | The request is authentic but its body is not JSON, or lacks `id`, `type`, `createdAt` or `data` | Unreadable. |
| AF-03 | The event is `checkout.paid` for a checkout with no subscription | An Event with a purchase: checkout id, customer id, product code, quantity, total, currency and verified reference. |
| AF-04 | The event is any other type: `checkout.*` for a plan, or a bill, payment, refund, dispute, invoice or customer event | An Event with neither a subscription nor a purchase. |
| AF-05 | The metadata has no proof, or a proof that does not verify | The event is reported with no reference. |
| AF-06 | The subscription's price id is not in the map | The subscription is reported with no plan code or cycle. |
| AF-07 | The subscription's state is Suspended | It is reported Unpaid, with the raw status `Suspended`. |
| AF-08 | The subscription's state is one Moneta does not document | It is reported Unknown, with its raw status. |

---

## 3. Use Case — Requirements Traceability

| Use Case | Requirements |
| --- | --- |
| UC-01: Register the provider | FR-RG-01 through FR-RG-14 |
| UC-02: Start a checkout | FR-CK-01 through FR-CK-10, FR-HT-01 through FR-HT-11 |
| UC-03: Read a checkout's state | FR-CK-11, FR-CK-12 |
| UC-04: Cancel a checkout | FR-CK-13 through FR-CK-17, FR-HT-02 |
| UC-05: Change a subscription's plan | FR-SU-01, FR-SU-02, FR-HT-02 |
| UC-06: Change a subscription's quantity | FR-SU-03, FR-SU-04, FR-HT-02 |
| UC-07: Cancel a subscription | FR-SU-05, FR-HT-02 |
| UC-08: Read whether a subscription is canceled | FR-SU-06, FR-SU-07, FR-SU-08 |
| UC-09: Open the customer portal | FR-PP-01, FR-PP-02 |
| UC-10: Read prices | FR-PP-03 through FR-PP-07 |
| UC-11: Read a webhook | FR-WH-01 through FR-WH-13, FR-SU-09 through FR-SU-15 |

The Moneta API client requirements (FR-HT-01 to FR-HT-11) are built with UC-02, the first use case that
calls Moneta, and every later use case that calls Moneta goes through them.

---

## 4. State Diagrams

### 4.1 Checkout Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Open : POST /checkouts
    Open --> Processing : a payment starts
    Processing --> Paid : payment succeeds
    Processing --> Failed : payment fails
    Failed --> Processing : the customer tries again
    Open --> Canceled : the app cancels
    Open --> Expired : the expiry passes
    Failed --> Expired : the expiry passes
    Paid --> [*]
    Canceled --> [*]
    Expired --> [*]
```

Moneta cancels only an Open checkout; for a Processing or Failed one the package reports NotCancelable
with the expiry.

### 4.2 Subscription Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Trialing : the price has a trial
    [*] --> Active : paid at checkout
    Trialing --> Active : trial converts
    Active --> PastDue : renewal fails
    PastDue --> Active : retry succeeds
    PastDue --> Suspended : unpaid for the seller's period
    Suspended --> Active : the overdue bill is paid
    Suspended --> Canceled : still unpaid at the suspension's end
    Active --> Canceled : canceled at once, or the period ends after a cancellation at period end
    Trialing --> Canceled : canceled
    Canceled --> [*]
```

Suspended is reported as the neutral Unpaid. A subscription set to cancel at the end of its period keeps
its state, reported as canceling at period end, until Moneta ends it.
