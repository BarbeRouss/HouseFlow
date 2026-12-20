# Login throttling and the number of API replicas

Issue #539 (security audit 2026-12-20, fix F3). Two protections slow down password guessing; they do not
live in the same place, and that matters the day the API runs on more than one replica.

| Protection | Where | State | With N replicas |
|---|---|---|---|
| Per-IP rate limiter (`HttpEdge.cs`: login and registration 5/min, session 60/min, OAuth token 30/min, global 200/min; IPv6 per /64; Production and Staging only) | ASP.NET Core `RateLimiter` middleware | **In the memory of each process** | Each replica counts on its own: the effective ceilings are **multiplied by the number of replicas** (ceiling × N, spread by the ingress). Only coherent while `max_replicas = 1` (`infrastructure/.../apps.tf`). |
| Per-account failed-login throttle (`AuthService.LoginAsync`, `ILoginThrottle`) | Table `LoginThrottles` | **In the database**, one atomic `INSERT … ON CONFLICT DO UPDATE` per failure | Exact whatever the number of replicas, and across restarts. |

## What the per-account throttle does

- Key: HMAC-SHA256 of the normalized e-mail (`EmailNormalizer`) under an HKDF sub-key of `Jwt:Key`
  (info `houseflow/login-throttle`). The address itself is never stored; it may belong to nobody. Rotating
  `Jwt:Key` resets every counter, which is acceptable.
- The 5th consecutive failure locks the address for 1 minute, then 2, 4, 8 and 15 minutes (cap) for each further
  failure once the lock is over (`LoginThrottlePolicy`). While locked, `POST /auth/login` answers 429
  `login_throttled` (`Retry-After`, `retryAfter`) **before** reading the account or running BCrypt, so the answer
  is the same for an unknown address. A refused attempt neither counts nor extends the delay: the upsert's
  `WHERE` clause skips the update while `LockedUntil` is in the future (re-evaluated on the locked row under
  READ COMMITTED, so concurrent requests cannot count twice).
- A success (right password, even for an account under processing restriction) deletes the row; 24 hours without
  failure restarts from 1; `DataRetentionJob` deletes rows idle for 24 hours.

## If the number of replicas goes up

1. The per-account throttle needs nothing.
2. The per-IP ceilings must be considered ×N, or moved to a shared store (database, Redis), or enforced at the
   ingress. That is a separate decision (Azure resource, cost): not part of #539.
3. Unrelated and unchanged: an unknown address does not run BCrypt, so a timing difference between "unknown" and
   "wrong password" remains (audit follow-up, out of scope here).
