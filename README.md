# Approval Workflow
A small architecture reference for a decision that must be applied once, even if the client retries. It uses React and ASP.NET Core, two fictional approval requests, and no external services.

## Run it
Requirements: .NET 8 SDK and Node.js 22.12+ (or Node.js 24).

In one terminal from the repo root:
```sh
dotnet run --project src/Workflow.Api -- --urls http://127.0.0.1:5080
```

In another:
```sh
cd web
npm ci
npm run dev
```
Open the localhost URL printed by Vite. Restarting the API resets the demo.

## Architecture

```mermaid
flowchart LR
    Browser["React UI"] -->|"GET approvals or POST a decision + key"| API["ASP.NET Core HTTP boundary"]
    API -->|"Validate and decode command"| Core["Approval workflow"]
    Core -->|"One critical section"| Store["In-memory state and decision receipts"]
```

An approval moves from `pending` to `approved` or `rejected`. Final states are terminal. The HTTP boundary validates the command, the workflow applies the state rule, and the in-memory store records the state change and receipt under one lock.

| Case | Result |
| --- | --- |
| First valid decision | `200`; state changes, version increases to 1 |
| Same key, same request and decision | `200`; returns the stored snapshot with `replay: true` |
| Same key, different request or decision | `409`; the key cannot be repurposed |
| Different key after the request has been decided | `409`; final state is unchanged |
| Unknown request | `404` |
| Missing key or invalid decision | `400` |

The browser retains its command key if a network or server failure leaves the outcome uncertain. Retrying from the screen resends the same command. The key does not survive a page reload.

## Verify

```sh
dotnet run --project tests/Workflow.Tests
npm --prefix web ci
npm --prefix web run build
```

The dependency-free .NET test runner exits nonzero on failure. It covers replay, changed payloads, concurrent retries, and competing decisions. The frontend command checks the production build; it does not replace browser-level tests.

## Decisions and limits

- [ADR 001: Keep the workflow in one deployable API](docs/decisions/001-single-process.md)
- [ADR 002: Record a receipt with the state transition](docs/decisions/002-idempotency.md)

This is a local demo, not a production approval service. State and receipts are process-local; restarting erases them. There is no authentication, durable audit log, or shared database. A production system should scope keys by caller or tenant, persist the receipt and state change in one transaction, and authorize each decision. The Vite proxy is for local development only.
