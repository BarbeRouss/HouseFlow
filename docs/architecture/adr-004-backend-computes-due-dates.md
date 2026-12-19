# ADR-004 — Only the backend computes due dates

- **Status**: accepted (decision of BarbeRouss: « Seul le backend doit calculer les échéances, ça me paraît une évidence »; architect plan, issue #479).
- **Context owner**: architect. Written by dev.
- **Follows**: #477 (`IntervalMonths`), #480 (`DateOnly`, « today » sent by the browser).

## Context

The due-date rules (next due date after a record, « À date fixe » grid, anchor year, « Je ne sais pas » rule, R1 status and its
« À faire » window) existed twice: in the backend (`MaintenanceSchedule`, `MaintenanceCalculatorService`) and, copied, in the
Blazor client (`IntervalRules.NextDue`, `InitialDueRules`, `StatusRules.Compute`, about 600 lines), to preview « Prochaine échéance »
in the forms (M4, P06), to colour a status and to word the « Prochain : … » toast. Two implementations to keep identical, with
the same cases tested on both sides.

## Decision

1. **The backend is the only implementation** of the rules of due date, status, grid, anchor and window. `HouseFlow.Web` keeps
   **presentation only**: formatting (« dans 5 j », « octobre 2027 »), colours, the wording of an interval, and the *input* checks
   that tell a user what to fix (a date not in the future, a day from 1 to 31); the API validates all of it anyway.
2. **Previews come from the API**: `POST /api/v1/maintenances/preview?today=` takes one to fifty items
   (`intervalMonths`, `scheduleMode`, `anchorDay` / `anchorMonth` / `anchorYear`, `lastIntervention`) and answers, in the same
   order, `{ nextDueDate, status }`. It reads and writes nothing. It goes through `MaintenanceFactory.Create` (validation, anchor-year
   normalisation, « Dernière intervention » rule) then through `MaintenanceCalculatorService`, so a preview and a creation made
   with the same values and the same `today` cannot disagree (contract test `MaintenancePreviewTests`).
3. **« Prochain : … » after an intervention is recorded**: `POST /maintenances/{id}/interventions` answers `InterventionCreated` (the intervention
   plus `maintenanceNextDueDate`, null without period).
4. **The front end never derives a status or a date from another**: a row without `status` from the API has no status. The public
   preview of the landing page (no API) writes its three demo statuses down.
5. **The year of a « À date fixe » anchor is always sent** by the date picker; the backend drops it when the grid does not need it
   (`NormalizeAnchorYear`), so the client holds no rule about which intervals use a year.

## Behaviour of the preview in the forms

- Debounce of 300 ms, the call in flight is cancelled and a late answer is ignored (`DuePreview`).
- While a call is pending the previous value stays, dimmed (`aria-busy`); the value sits in a polite live region (`aria-live`).
- On error or offline: no preview at all; typing and saving are never blocked.

## Consequences

- One round trip per stable edit of a form; the preview is absent offline (the form saving needs the network anyway).
- A rule change is made once, in `MaintenanceSchedule`, and tested once, in the backend unit tests.
- The `today` the API applies is the caller's (#480): the browser sends it as for every other operation.
- Alternatives rejected: keeping a copy of the rules in the client and testing both against shared cases (still two implementations);
  compiling the backend rules into the WebAssembly client (couples the client to `HouseFlow.Application` and its dependencies).
