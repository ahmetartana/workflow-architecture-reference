# ADR 002: Record a receipt with the state transition

**Status:** Accepted for this reference.

## Context

The server can record a decision while the response is lost. Repeating the POST should not create another state change. A different user action racing for the same request must also respect the rule that final states are terminal.

## Decision

The client assigns a key per decision intent and reuses it for retries. Under one lock the workflow looks up a prior receipt, checks the request state, then writes both the new state and a receipt containing the normalized command and response snapshot. A duplicate with the same command replays that snapshot; a duplicate key with a different command conflicts. Only successful decisions are stored.

## Trade-offs

Remembering only the last key on each request would not retain replay behavior across later updates if the domain grows to permit multiple transitions. A separate key cache risks losing consistency between state and receipts. This in-memory map is unbounded and not durable. For production, use a transaction and a unique constraint scoped to the caller or tenant, plus a retention policy matched to the advertised retry window.
