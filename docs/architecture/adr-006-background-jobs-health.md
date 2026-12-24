# ADR-006 — Liveness checks the process only; background jobs are watched by freshness

- **Status**: accepted (architect plan on issue #595, from a decision of BarbeRouss on Discord, 2026-12-24).
- **Context owner**: architect. Written by dev.
- **Replaces**: the Hangfire liveness check of #504.

## Context

Since #504, `/alive` (the Container Apps liveness probe) and `/health` evaluated `HangfireHealthCheck`: ten minutes without a
heartbeat of the Hangfire server turned both into 503 and Container Apps restarted the container. The production API has one
replica (`min_replicas = max_replicas = 1`), so each restart cuts the API for the users, although only the nightly GDPR purge
(`data-retention`, the only job) was down. If the cause persisted, the cycle restarted every ten minutes, and `/health`
oscillated, so a probe every five minutes saw it only by chance.

## Decision

1. **`/alive` checks nothing.** It answers 200 while the process answers. A background-job (or database) problem never restarts
   the API. A Hangfire check must not come back into `/alive`.
2. **`/health` checks the database** (`DbContext`), nothing about Hangfire.
3. **`/health/jobs` watches the purge by freshness**: 200 while the last *fully successful* `data-retention` pass is under 36 h
   old, 503 otherwise (plain text, no detail). With Hangfire disabled (everything but production) there is no check: 200.
4. **The date of the last success is written by us, in the Hangfire storage** (hash `houseflow:job-watch`, public API, no table,
   no migration): Hangfire keeps the last trigger and the state of the last job, not the last success, and succeeded jobs expire
   after 24 h. A global `IApplyStateFilter` (`RecurringJobSuccessFilter`) writes it, in the transaction that moves the job to
   `Succeeded`, for jobs started by a recurring job. The storage is persistent: a deployment or restart neither raises a false
   alarm nor hides a failure. At boot, a start marker is written if the job has no date yet (fresh storage, or first deployment
   of this check), which gives 36 h before the first alert.
5. **A pass succeeds only if every rule succeeded.** `DataRetentionJob.ExecuteAsync` still runs all the rules, then throws if one
   failed: Hangfire marks the pass `Failed` and replays it (the job is idempotent). A rule broken for good ends up alerting, which
   is the purpose of the job.

## Consequences

- A Hangfire failure that only a restart cures waits for the alert (36 h after the last success at the latest, about 12 h after
  the first missed night) and a manual restart of the revision. Accepted: the purge is idempotent and the known cause (#502) is fixed.
- One more external probe (UptimeRobot, `https://api.houseflow.cloud/health/jobs`, 5 min).
- Restoring the database (PITR) brings the marker back to its earlier value; an alert may follow, rightly, until the next pass.
