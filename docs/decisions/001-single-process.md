# ADR 001: Keep the workflow in one deployable API

**Status:** Accepted for this reference.

## Context

A single screen reads mock requests and records a final decision. The main risk is contradictory decisions; this example does not need separately owned teams or a long-running orchestration engine.

## Decision

Keep one API process and a framework-independent workflow library. Use HTTP for the UI boundary and an in-memory store inside the workflow. Keep state transitions visible in the domain code instead of embedding them in the React client or HTTP route.

## Trade-offs

A separate workflow service or queue would introduce duplicate delivery and operational overhead without independent scaling or ownership benefits. A single process simplifies the example but cannot survive process failure or scale horizontally with this store. Revisit the deployment decision if independent ownership, long-running operations, or independently scaled workers become real requirements. Introduce durable storage before adding a second replica.
