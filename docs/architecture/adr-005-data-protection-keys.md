# ADR-005 — ASP.NET Core Data Protection keys in the database, unencrypted

- **Status**: accepted (architect plan on issue #503, from a request of BarbeRouss after the production start-up logs).
- **Context owner**: architect. Written by dev.

## Context

No `AddDataProtection()` was configured: the default applied, keys in `/root/.aspnet/DataProtection-Keys` inside the container
(« may not be persisted outside of the container », « No XML encryptor configured »). A restart or a new revision created a new
key and anything protected with the previous one became unreadable. The production API runs one replica today
(`max_replicas = 1`), but the key ring must not depend on that.

## Decision

1. **The key ring is stored in PostgreSQL**: `AddDataProtection().SetApplicationName("HouseFlow").PersistKeysToDbContext<HouseFlowDbContext>()`
   (`DataProtectionSetup.AddHouseFlowDataProtection`), table `DataProtectionKeys` (`Id`, `FriendlyName`, `Xml`), migration
   `AddDataProtectionKeys` (additive). The application name is fixed, so every instance and every revision share the same keys.
2. **No encryption at rest of the keys.** They are stored in clear, like OpenIddict tokens and API-key hashes already in the
   database. The database is reachable only with an Entra identity and is encrypted at rest by Azure. Protecting the keys with a
   Key Vault key (`ProtectKeysWithAzureKeyVault`) would need one more RSA key, one more RBAC role for the app identity and a Key
   Vault call at every start (a Key Vault outage would become an API outage), for almost no gain: Data Protection protects next to
   nothing today (no authentication cookie, no session; the API is JWT, and OpenIddict does not use `UseDataProtection()`).
   To be revisited the day Data Protection protects durable data.
3. **The « No XML encryptor configured » warning is expected**: it is filtered (Serilog override at `Error` on the single category
   `Microsoft.AspNetCore.DataProtection.KeyManagement.XmlKeyManager`, `LoggingSetup`) rather than hidden behind a fake encryption.
   The « directory » warning disappears by itself.
4. **OpenIddict needs nothing**: since #304, `OpenIddictSetup.ConfigureKeys` signs and encrypts every token with symmetric keys
   derived from `Jwt:Key` (HKDF, `OAuthKeyDerivation`), stable across restarts and identical on every replica. The ephemeral RSA
   key only satisfies OpenIddict's start-up check (ID0086): HouseFlow never issues an identity token. No token is lost at a restart.

## Consequences

- **The keys are secrets stored in the database.** They never leave production: `dbtools/pseudonymize.sql` empties
  `DataProtectionKeys` (`verify.sql` checks it), so the nightly pseudonymized dump and the previews restored from it carry none; a
  preview creates its own key at its next start (harmless: it is disposable and protects nothing durable). They are not part of the
  account export (`UserAccountService` lists its data explicitly) and `HouseFlowDbContext` never writes them to the audit trail.
  A database backup (PITR) contains them, like every other secret of the database.
- The first deployment loses the container key one last time: no visible effect, nothing durable is protected.
- No personal data: nothing to add to `docs/gdpr/`.
