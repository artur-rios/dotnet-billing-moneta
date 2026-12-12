# Development Workflow Document — ArturRios.Billing.Moneta

## 1. Purpose

This document defines **how a use case moves from backlog to merged** — the branch, the issue status
transitions, the testing gate, and the pull request. It is the standard every contributor (human or
agent) follows so that each use case in the
[Use Case Specification Document](Use%20Case%20Specification%20Document.md) is delivered the same way.
It is the normative form of [Workflow](../initial/Workflow.md); where the two could differ, that
document wins and this one is corrected.

It complements the [Testing Specification Document](Testing%20Specification%20Document.md), which
defines *how* the tests themselves are written; this document defines *when* they happen in the
delivery flow.

> **One use case = one branch = one issue = one pull request.**

The repository's home is Forgejo (`git.techcraftsmen.net/artur-rios/dotnet-billing-moneta`); issues,
milestones and pull requests are there. The GitHub mirror is read-only.

### 1.1 Order within the family

The package references `ArturRios.Billing` and, from its tests, `ArturRios.Billing.Testing`. It follows
the pattern `ArturRios.Billing.Polar` sets for a provider with no SDK — a typed `HttpClient` and Standard
Webhooks — and `ArturRios.Billing.Paddle`'s for options, results and logging. Its first use case starts
once `ArturRios.Billing` and `ArturRios.Billing.Testing` have versions it can reference. Only the billing
libraries are worked on here; moving an app onto them happens in that app's own repository, and changing
Moneta in Moneta's.

Moneta's App API is specified in `moneta-docs`. When implementing a use case shows that document and
this repository's specifications disagree, stop and ask which one changes; never code around the gap.

## 2. Workflow at a glance

```mermaid
flowchart TD
    A["Pick a use case<br/>(issue in Todo)"] --> S["Load the specifications"]
    S --> P["Refine the design and plan"]
    P --> G1{"Approved?"}
    G1 -->|No| P
    G1 -->|Yes| B["Create branch from develop<br/>feature/uc-##-use-case-name"]
    B --> C["Move issue → In Progress"]
    C --> D["Implement, test first"]
    D --> G2{"Approved for Testing?"}
    G2 -->|No| D
    G2 -->|Yes| E["Move issue → Testing"]
    E --> F["Complete the tests"]
    F --> G["Run the suite"]
    G --> H{All pass?}
    H -->|No| I["Fix code / tests"]
    I --> G
    H -->|Yes| G3{"Approved to open the PR?"}
    G3 -->|Yes| J["Open pull request into develop"]
    J --> K["Human review"]
    K --> L{Approved?}
    L -->|Changes requested| I
    L -->|Yes| M["Human merge into develop<br/>delete branch"]
    M --> G4{"Approved to close?"}
    G4 -->|Yes| N["Move issue → Done and close it"]
```

### 2.1 Review gates

The work is reviewed before it advances:

- The **only** status change made without asking is **Todo → In Progress**, right after the branch is
  created.
- Every other transition needs explicit approval first: the design and plan, the move to **Testing**,
  opening the **pull request**, and the move to **Done**. They are not batched.
- Review, merge and branch deletion are **human actions**. An agent may prepare and push the pull
  request, but never approves, merges, or deletes the branch.

## 3. Issue status lifecycle

| Order | Status | Set when |
| --- | --- | --- |
| 1 | **Todo** | The use case has not been started (default). |
| 2 | **In Progress** | The design and plan were approved, a branch exists, and implementation has begun. |
| 3 | **Testing** | Implementation is finished and approved; tests are being completed, run, and fixed until green. |
| 4 | **Done** | The pull request has been reviewed and merged; the issue is then **closed**. |

An issue only ever moves **forward** during normal flow. If review requests changes, work continues on
the same branch (still linked to the same issue) until tests pass again and the pull request is
re-reviewed.

## 4. Step-by-step

### Step 1 — Load the specifications

Read, for the use case named by its identifier (e.g. `UC-03`): its flows in the
[Use Case Specification Document](Use%20Case%20Specification%20Document.md); the `FR-xx` it cites in
the [System Requirements Document](System%20Requirements%20Document.md); this document; the
[Testing Specification Document](Testing%20Specification%20Document.md); and the
[Technology Stack Document](Technology%20Stack%20Document.md). Check every Moneta detail the use case
rests on against `moneta-docs` §5.9 and §5.11 now. Then locate the use case's issue. One pass
handles exactly one use case; if the identifier is missing or ambiguous, ask which one.

### Step 2 — Refine the design and plan

Turn the specification into a design for this codebase — which types, members and helpers, and how
each alternative flow maps to a billing result or a reading — grounded in the repository's patterns
and in `dotnet-billing-polar`. Write it up as a step-by-step plan, sequenced test-first. **Present it
and wait for approval before writing any code.**

### Step 3 — Branch from develop

Every use case is implemented on its own branch, created from an up-to-date `develop`:

```bash
git switch develop
git pull
git switch -c feature/uc-02-start-a-checkout
```

**Branch naming pattern:**

```
feature/uc-##-use-case-name
```

`##` is the zero-padded use case number; `use-case-name` is its name in lower-case kebab-case.

| Use case | Branch |
| --- | --- |
| UC-02: Start a checkout | `feature/uc-02-start-a-checkout` |
| UC-11: Read a webhook | `feature/uc-11-read-a-webhook` |

### Step 4 — Move the issue to **In Progress**

As soon as the branch exists, set the issue's status to **In Progress**. This is the one transition made
without asking.

### Step 5 — Implement

Implement the main flow and every alternative flow per the specification, the
[Technology Stack Document](Technology%20Stack%20Document.md) and the repository's patterns. Write the
failing test first, then the code. All commits go on the branch, in lowercase Conventional Commits.

### Step 6 — Pause, then move the issue to **Testing**

When the implementation is code-complete, stop, summarize what was built, and ask. After approval, set
the issue's status to **Testing**.

### Step 7 — Test until green

Following the [Testing Specification Document](Testing%20Specification%20Document.md):

1. Complete the tests for the main flow and each applicable `AF-xx` alternative flow.
2. **Run the suite** (`dotnet test src/ArturRios.Billing.Moneta.sln`).
3. **Fix** any failures — in the implementation or the tests.
4. **Re-run**, and repeat until every test passes.

A use case does not leave the Testing stage until the full suite is green. Report the passing results
and ask before opening the pull request.

### Step 8 — Open a pull request

With approval, push the branch and open a pull request into `develop`. The description references the
use case and its issue (e.g. `Closes #<issue-number>`). The use case's user-visible change is added to
`CHANGELOG.md` under `[Unreleased]`. Jenkins runs the repository's checks on the pull request.

### Step 9 — Human review and merge

- The pull request is **reviewed by a human**. Requested changes are addressed on the same branch (back
  to Step 7 whenever code changes, so the suite stays green).
- Once approved and every check is green, a human **merges** the pull request with a merge commit.
- The **branch is deleted** after the merge.

### Step 10 — Close the issue

After the merge, ask, then set the issue's status to **Done** and **close** it.

## 5. Releases

Releases are the owner's call and follow `CONTRIBUTING.md`: a CHANGELOG pull request into `develop`,
then a `release/x.y.z` branch and its pull request into `main`, and the owner's annotated version tag
on the merge commit, which publishes the package to nuget.org. A release is confirmed when its version
is listed in nuget.org's flat-container index for `arturrios.billing.moneta`.

## 6. Definition of Done

A use case is done only when **all** of the following hold:

- [ ] Implemented on a `feature/uc-##-use-case-name` branch created from `develop`.
- [ ] Main flow and every alternative flow from the specification are implemented.
- [ ] Tests cover it per the Testing Specification.
- [ ] The full test suite passes.
- [ ] `CHANGELOG.md` has the change under `[Unreleased]`.
- [ ] A pull request was reviewed by a human and merged.
- [ ] The branch was deleted.
- [ ] The issue is in **Done** and closed.

## 7. References

- [Workflow](../initial/Workflow.md) — the operational form of this process.
- [Use Case Specification Document](Use%20Case%20Specification%20Document.md) — the use case definitions and their flows.
- [Testing Specification Document](Testing%20Specification%20Document.md) — how the tests are written.
- [System Requirements Document](System%20Requirements%20Document.md) — functional/non-functional requirements.
- [Technology Stack Document](Technology%20Stack%20Document.md) — technologies and versions used.
