---
title: Documentation
linkTitle: Documentation
weight: 20
description: >-
  Moneta for ArturRios.Billing: the billing provider .NET apps sell through Moneta with.
---

`ArturRios.Billing.Moneta` is `ArturRios.Billing`'s `IBillingProvider` on Moneta's App API: checkouts on Moneta's
hosted page, subscriptions, the customer area and Moneta's signed webhooks, for an app whose seller bills through
Moneta.

> The package has no code yet: its first use case, registering the provider, comes next, and it is not on nuget.org
> until its first release. The
> [specifications](https://git.techcraftsmen.net/artur-rios/dotnet-billing-moneta/src/branch/develop/docs/requirements)
> are the reference for how it behaves.

## Requirements

- .NET 10.0 or later
- An integration of the app in Moneta, with its API key and webhook secret

## Installation

Once released:

```bash
dotnet add package ArturRios.Billing.Moneta
```
