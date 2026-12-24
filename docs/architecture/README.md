# Architecture

Architecture diagrams of HouseFlow and of its agent team.

- [`adr-001-product-analytics-posthog.md`](adr-001-product-analytics-posthog.md): ADR — product analytics with PostHog EU
  (consent, production only through the runtime key, anonymous masked sessions, URL stripping), #439.
- [`adr-002-server-logs-posthog.md`](adr-002-server-logs-posthog.md): ADR — API logs to PostHog Logs over OTLP (Serilog sink, production
  only, scrubbed), #450.
- [`adr-003-api-versioning.md`](adr-003-api-versioning.md): ADR — API versioning and breaking-change policy (SemVer on
  `info.version`, deprecation with `Sunset`, support durations, public/internal routes, `HouseFlow-Api-Version` header), #424.
- [`adr-004-backend-computes-due-dates.md`](adr-004-backend-computes-due-dates.md): ADR — only the backend computes due dates, statuses and
  the « À date fixe » grid; the form previews call `POST /maintenances/preview`, #479.
- [`adr-005-data-protection-keys.md`](adr-005-data-protection-keys.md): ADR — ASP.NET Data Protection keys stored in the database,
  unencrypted, purged from the pseudonymized dumps; OpenIddict signing keys unchanged, #503.
- [`adr-006-background-jobs-health.md`](adr-006-background-jobs-health.md): ADR — the liveness probe checks the process only; background
  jobs are watched by the freshness of the last successful purge (`/health/jobs`), no automatic restart, #595.
- [`login-throttle-and-replicas.md`](login-throttle-and-replicas.md): per-account failed-login throttle (in the database) vs the
  per-IP rate limiter (in memory, ceilings multiplied by the number of replicas), #539.
- [`hf-dispatch-states.md`](hf-dispatch-states.md): the workflow of the agent team (Mermaid, rendered by GitHub):
  issue lifecycle, labels and the transitions allowed per role (`hf-state`), comment routing, priority, delivery
  guarantees, Discord notifications, PR lifecycle with the review slot, dev work list, implementation status.
- [`hf-dispatch-data-model.md`](hf-dispatch-data-model.md): SQLite data model of hf-dispatch (Mermaid ER diagram).
- [`hf-dispatch-flow.bpmn`](hf-dispatch-flow.bpmn): BPMN 2.0 process, one lane per actor. **Outdated**: it still
  shows the workflow before 2026-11-23; [`hf-dispatch-states.md`](hf-dispatch-states.md) is the reference. Open and edit it with [bpmn.io](https://demo.bpmn.io), the bpmn-io VS Code
  extension ("BPMN Editor") or Camunda Modeler.

Conventions: Mermaid for state diagrams, bpmn.io for BPMN, everything in English.
