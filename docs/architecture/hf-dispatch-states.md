# hf-dispatch: issue and PR lifecycle (target)

**Target** behaviour of the agent workflow driven by `hf-dispatch` (AI-free service on `houseflow-dev`, driven by
GitHub webhooks), defined by BarbeRouss (Julien) on this branch. Once agreed, it is the specification of
`hf-state` and of the `hf-dispatch` tests. The current behaviour is in the git history of this file (commit
`3df54bc` and earlier) and, for now, in [`hf-dispatch-flow.bpmn`](hf-dispatch-flow.bpmn).

Notation: the diagrams read from left to right, in areas (who holds the item). Arrows carry no text, everything
is in a box. Solid arrows go forward, dashed arrows are the trips back.

- **Entry** (dark, pill): an event that starts the flow.
- **Status** (blue, bold, rounded): the state of the item on GitHub (label, PR state, open or closed). The number
  is the row of the status table.
- **Question** (yellow, dashed, italic): the agent who decides and the question; it is followed by a diamond.
- **Action** (green, square): what someone does to move on; when it starts with brackets, it is taken only in
  that case.

`task <agent>` = turn handed to an agent by hf-dispatch.

## Statuses

An issue carries exactly **one** `status:*` label, and no other workflow label: there is no `needs:*`. Each status
names the one who must act, so the label alone tells who works on the issue. A PR carries no label: its status is
read on GitHub (draft, checks, reviews).

| # | Issue status | PR status | Who must act |
|---|---|---|---|
| 1 | `status:spec` | none, or draft | product |
| 2 | `status:architecture` | none, or draft | architect |
| 3 | `status:ready` | none, or draft | dev (queued, by priority) |
| 4 | `status:in-progress` | none, or draft | dev (implements, or resumes its PR) |
| 5 | `status:in-review` | CI running | GitHub Actions |
| 6 | `status:in-review` | To fix (checks red, conflict, changes requested) | dev |
| 7 | `status:in-review` | Waiting for the review slot | hf-dispatch |
| 8 | `status:in-review` | In review | review and product |
| 9 | `status:in-review` | Approved | GitHub auto-merge |
| 10 | Closed | Merged | nobody |
| — | Closed (duplicate, dropped) | none, or closed without merge | nobody |
| — | `status:waiting-dependency` | none | nobody; architect closes the parent once the sub-issues are closed |
| — | `status:waiting-decision` | none, or draft | BarbeRouss |
| — | no issue (Dependabot) | rows 5 to 9, or draft with `status:waiting-decision` on the PR | as above; BarbeRouss in draft |

Two rules keep the two columns consistent:

- **`status:in-review`**: the issue carries it if and only if its PR is open and not in draft.
- **Draft PR**: it exists only after a trip back (rows 1 to 4 and `status:waiting-decision`). Before the first
  `status:in-review` there is no PR.

## Issue lifecycle

Linear flow, rows 1 to 10: **product** (functional spec) → **architect** (technical review, the only one who
makes an issue ready) → **dev** (implementation, then the PR) → closed when the PR is merged. Every kind of issue
(feature, bug, tech debt) and every sub-issue goes through every step.

Trips back are a plain change of status, always to row 1 or 2: a functional question goes to `status:spec`, a
technical question to `status:architecture`. The issue then goes forward again through every step. A PR that is
already open goes to draft in the same move, and dev resumes it when the issue is back in `status:in-progress`.

```mermaid
flowchart LR
    subgraph Input
        eWith(["Issue opened<br/>with claude"])
        eWithout(["Issue opened<br/>without claude"])
        Outside("Outside the agent flow<br/>(no claude label)")
        aAddClaude["BarbeRouss adds claude"]
    end

    subgraph Product
        aTaskProduct["hf-dispatch: task product"]
        aSetSpec["[new]<br/>product sets status:spec"]
        aCloseDuplicate["[duplicate]<br/>product closes the issue"]
        S1("1 · status:spec<br/>product writes the spec,<br/>or answers a functional question")
        aSpecDone["spec written or question answered:<br/>product sets status:architecture"]
    end

    subgraph Architect
        S2("2 · status:architecture<br/>architect reviews,<br/>or answers a technical question")
        aSetReady["[agreed]<br/>architect sets status:ready"]
        aSplit["[too big]<br/>architect creates the sub-issues (with claude),<br/>sets status:waiting-dependency"]
        WaitingDependency("status:waiting-dependency<br/>split, no PR")
        aCloseParent["all sub-issues closed:<br/>hf-dispatch: task architect,<br/>architect closes the parent"]
    end

    subgraph Dev
        S3("3 · status:ready<br/>queued for dev, by priority")
        aTaskDev["hf-dispatch: task dev,<br/>dev sets status:in-progress"]
        S4("4 · status:in-progress<br/>dev implements,<br/>or resumes its draft PR")
        aOpenPr["dev opens the PR<br/>(or marks its draft PR ready for review),<br/>sets status:in-review"]
    end

    subgraph InReview ["status:in-review (PR open, not in draft)"]
        S5("5 · CI running<br/>GitHub Actions")
        aRed["[checks red or conflict]<br/>hf-dispatch: task dev"]
        S6("6 · To fix<br/>dev")
        aPush["dev fixes and pushes"]
        aGreen["[checks green]<br/>hf-dispatch queues the PR"]
        S7("7 · Waiting for the review slot<br/>hf-dispatch")
        aSlot["slot free:<br/>hf-dispatch: task review<br/>and task product"]
        S8("8 · In review<br/>review (code) and product (preview)")
        aChanges["[changes requested]<br/>hf-dispatch: task dev"]
        aApprove["[both approve]<br/>2 approvals on the PR"]
        S9("9 · Approved<br/>GitHub auto-merge")
        aAutoMerge["GitHub merges the PR,<br/>Closes #n closes the issue"]
    end

    subgraph Back ["Trips back"]
        bSpec["functional question, or spec wrong:<br/>the agent comments, puts the PR (if any) in draft,<br/>sets status:spec"]
        bArchitecture["technical question, or design wrong:<br/>the agent comments, puts the PR (if any) in draft,<br/>sets status:architecture"]
    end

    subgraph Decision ["Waiting for BarbeRouss (from any status)"]
        AnyStatus("Any status<br/>the agent of this step is not certain")
        aAsk["the agent asks in a comment on the issue,<br/>puts the PR (if any) in draft,<br/>sets status:waiting-decision"]
        WaitingDecision("status:waiting-decision<br/>BarbeRouss")
        aAnswer["BarbeRouss comments on the issue:<br/>hf-dispatch: task to the agent who asked<br/>(read in the issue history)"]
        aRestore["[answered]<br/>the agent sets the previous status again<br/>and resumes the step"]
        aDrop["[dropped]<br/>the agent closes the issue"]
    end

    subgraph Done ["Closed"]
        S10(("10 · Closed"))
    end

    eWithout --> Outside --> aAddClaude --> aTaskProduct
    eWith --> aTaskProduct
    aTaskProduct --> aSetSpec --> S1
    aTaskProduct --> aCloseDuplicate --> S10
    S1 --> aSpecDone --> S2

    S2 --> aSetReady --> S3
    S2 --> aSplit --> WaitingDependency --> aCloseParent --> S10

    S3 --> aTaskDev --> S4 --> aOpenPr --> S5

    S5 --> aRed --> S6 --> aPush --> S5
    S5 --> aGreen --> S7 --> aSlot --> S8
    S8 --> aChanges --> S6
    S8 --> aApprove --> S9 --> aAutoMerge --> S10

    S2 -.-> bSpec
    S4 -.-> bSpec
    S6 -.-> bSpec
    S8 -.-> bSpec
    bSpec -.-> S1
    S4 -.-> bArchitecture
    S6 -.-> bArchitecture
    S8 -.-> bArchitecture
    bArchitecture -.-> S2

    AnyStatus --> aAsk --> WaitingDecision --> aAnswer
    aAnswer --> aRestore -.-> AnyStatus
    aAnswer --> aDrop --> S10

    classDef entry fill:#1f2937,stroke:#111827,color:#ffffff,font-weight:bold
    classDef status fill:#dbeafe,stroke:#1d4ed8,stroke-width:2px,color:#0b2a6b,font-weight:bold
    classDef action fill:#e6f4ea,stroke:#2f855a,color:#14532d

    class eWith,eWithout entry
    class Outside,S1,S2,S3,S4,S5,S6,S7,S8,S9,S10,WaitingDependency,WaitingDecision,AnyStatus status
    class aAddClaude,aTaskProduct,aSetSpec,aCloseDuplicate,aSpecDone,aSetReady,aSplit,aCloseParent,aTaskDev,aOpenPr,aRed,aPush,aGreen,aSlot,aChanges,aApprove,aAutoMerge,bSpec,bArchitecture,aAsk,aAnswer,aRestore,aDrop action
```

Transitions, forward:

| From | To | Who | When |
|---|---|---|---|
| issue opened with `claude` | 1 `status:spec` | product | not a duplicate (a duplicate is closed) |
| 1 `status:spec` | 2 `status:architecture` | product | spec written, or question answered |
| 2 `status:architecture` | 3 `status:ready` | architect | spec and design agreed |
| 2 `status:architecture` | `status:waiting-dependency` | architect | too big: split in sub-issues |
| `status:waiting-dependency` | Closed | architect | all sub-issues closed |
| 3 `status:ready` | 4 `status:in-progress` | dev | dev takes the issue (highest priority first) |
| 4 `status:in-progress` | 5 `status:in-review`, CI running | dev | PR opened, or draft PR marked ready for review |
| 5 CI running | 6 To fix | hf-dispatch wakes dev | checks red, or conflict with main |
| 6 To fix | 5 CI running | dev | fix pushed |
| 5 CI running | 7 Waiting for the review slot | hf-dispatch | checks green |
| 7 Waiting for the review slot | 8 In review | hf-dispatch | slot free, PR up to date with main |
| 8 In review | 6 To fix | hf-dispatch wakes dev | changes requested |
| 8 In review | 9 Approved | review and product | both approve |
| 9 Approved | 10 Closed | GitHub | auto-merge, `Closes #n` |

Transitions, back (the PR, if any, goes to draft in the same move):

| From | To | Who | When |
|---|---|---|---|
| 2 `status:architecture` | 1 `status:spec` | architect | question for product |
| 4 `status:in-progress` | 1 `status:spec` | dev | functional gap |
| 4 `status:in-progress` | 2 `status:architecture` | dev | technical gap |
| 6 To fix | 1 `status:spec` or 2 `status:architecture` | dev | dev cannot fix without an answer |
| 8 In review | 1 `status:spec` | product | spec wrong |
| 8 In review | 2 `status:architecture` | review | design wrong |
| any status | `status:waiting-decision` | the agent of the step | not certain: asks BarbeRouss |
| `status:waiting-decision` | the previous status | the agent who asked | BarbeRouss answered |

After a trip back, dev resumes the existing branch and the draft PR (or reopens the closed PR) instead of starting
again. When BarbeRouss closes an issue whose PR is still open, hf-dispatch wakes dev, who closes the PR.

### Waiting for BarbeRouss (at any step)

At every step, an agent who is not certain asks BarbeRouss instead of guessing: it comments, sets
`status:waiting-decision` and stops.

**Questions and answers live on the issue only**, never on the PR, even when the question comes up during the
PR (dev fixing, review or product reviewing): BarbeRouss follows the issue and has one place to answer. The only
exception is a Dependabot PR, which has no issue: the question and the label go on the PR.

The label no longer tells which step the issue was at; the **history of the issue** does. The event that set
`status:waiting-decision` gives the agent who asked (its author: each agent acts under its own GitHub App) and
the previous status (the `status:*` label removed in the same move). Nothing else is stored. When BarbeRouss comments on the issue, hf-dispatch reads that
event and wakes the agent who asked: if the answer is there, it sets the previous status again and resumes the
step; if not, it asks again and keeps `status:waiting-decision`; if BarbeRouss drops the issue, it closes it.

During `status:in-review` the PR goes to draft in the same move, so it frees the review slot and dev is free for
another issue. Once answered, the agent who asked sets `status:in-review` again and marks the PR ready for
review; hf-dispatch re-evaluates it from the CI step.

## Labels

- `claude`: entry gate. Only issues carrying it are handled by the agents. Set by BarbeRouss, and by architect on
  the sub-issues it creates.
- Exactly one `status:*` at a time, among `status:spec`, `status:architecture`, `status:ready`,
  `status:in-progress`, `status:in-review`, `status:waiting-dependency`, `status:waiting-decision`. No
  combination: `needs:product`, `needs:architect`, `needs:BarbeRouss` and `decision:julien` are removed.
  `status:waiting-decision` covers everything BarbeRouss must answer, including any cost.
- A PR carries no workflow label. Only exception: a Dependabot PR, which has no issue, carries
  `status:waiting-decision` itself while it waits for BarbeRouss.

Who may set what:

- product: `status:spec` (new issue, or from a PR whose spec is wrong), `status:architecture`,
  `status:waiting-decision`; closes duplicates. Never `status:ready`.
- architect: `status:spec` (question for product), `status:ready`, `status:waiting-dependency`,
  `status:waiting-decision`; creates sub-issues (with `claude`); closes a parent whose sub-issues are all closed.
- dev: `status:in-progress`, `status:in-review` (PR opened or marked ready for review), `status:spec` or
  `status:architecture` (gap, or blocked on its PR), `status:waiting-decision`.
- review: `status:architecture` (from a PR whose design is wrong), `status:waiting-decision`.
- BarbeRouss: adds `claude`, otherwise only comments; the agent who asked sets the previous status again.

Enforcement: agents do not edit labels with raw `gh` commands. They use one command (in the `gh` wrapper of
`hf-agents`), e.g. `hf-state <n> <status> --reason "..."`, which checks the role and the transition from the
current status, swaps the old label for the new one in one go, puts the PR in draft when the issue leaves
`status:in-review` backwards, and posts the reason as a comment (reused by the Discord notification). Raw label
edits are refused by the wrapper. hf-dispatch also checks every labeled webhook and reports on Discord an issue
left with no status by a label removal, with several statuses, or with a status that does not match its PR; it
never fixes labels itself. A new issue with `claude` and no status yet is normal (product has not passed) and is
not reported.

### Transitions per role (spec of `hf-state`)

A state is the status without its `status:` prefix, `-` = no status yet. Leaving `in-review` backwards also puts
the PR in draft; entering `in-review` needs an open PR and marks it ready for review.

| Role | From | To |
|---|---|---|
| product | `-` | `spec` |
| product | `spec` | `architecture` |
| product | `in-review`, `ready` | `spec` (spec wrong, found during the PR) |
| product | `-`, `spec` | closed (duplicate, dropped) |
| architect | `architecture` | `spec`, `ready`, `waiting-dependency` |
| architect | `waiting-dependency` | `ready`, `architecture`, closed |
| dev | `ready` | `in-progress`, `spec`, `architecture` |
| dev | `in-progress` | `in-review`, `spec`, `architecture`, `ready` |
| dev | `in-review` | `spec`, `architecture`, `in-progress` |
| dev | `ready`, `in-progress`, `in-review` | closed (dropped by BarbeRouss) |
| review | `in-review` | `architecture` (design wrong) |
| the agent of the step | any status | `waiting-decision` |
| the agent who asked | `waiting-decision` | the status it replaced (read in the issue history), or closed |

`hf-state <n> --resume` is the return from `waiting-decision`: it reads the issue history and sets the status
that `status:waiting-decision` replaced, so the agent does not have to find it itself.

On a PR, dev, review and product may only put it in draft, mark it ready for review, or close it; they set no
label on it, except `status:waiting-decision` on a Dependabot PR. On the PR of an issue, `--draft` and `--ready`
are refused when they would break the invariant (`status:in-review` if and only if the PR is open and not in
draft): the agent changes the status of the issue, which puts the PR in draft or marks it ready for review. New issues (`hf-state new`) are created by
architect (sub-issues, linked with the GitHub sub-issues API) and product, with `claude` and no other workflow
label. The `gh` wrapper of `hf-agents` refuses any other write of `claude` or `status:*`.

## Who changes labels

Only the LLM agents and BarbeRouss change workflow labels. hf-dispatch changes none. Two non-LLM changes exist,
outside the workflow labels: the `preview` label set and removed by the preview workflow (GitHub Actions), and the
labels Dependabot puts on its own PRs. They are not notified.

More generally, **hf-dispatch stays dumb**: it reads GitHub (webhooks, API) and wakes agents, nothing else. It never
writes to GitHub: no label, no comment, no close, no `@dependabot rebase`. Every action on GitHub, even a
deterministic one (closing a parent whose sub-issues are closed, closing the PR of a closed issue), is a task given
to an agent, so that the agent's judgement applies and the change is notified like any other.

## hf-dispatch: triggers and actions

Every webhook follows the same path: it is stored in SQLite before hf-dispatch answers GitHub (a second copy of
the same delivery is ignored), then hf-dispatch reads the real state of the issue or PR on GitHub, then it
creates a task for an agent if one is needed. Each agent runs one turn at a time; its other tasks wait.

On an issue:

| Trigger | What hf-dispatch does |
|---|---|
| Issue opened with `claude`, or `claude` added | task product (close a duplicate, or set `status:spec`) |
| `status:spec` set | task product |
| `status:architecture` set | task architect |
| `status:ready` set | the issue enters dev's work list; task dev when dev is free |
| `status:in-progress`, `status:in-review`, `status:waiting-dependency` set | no task |
| `status:waiting-decision` set | no task; the Discord notification mentions BarbeRouss |
| Any workflow label change | Discord notification; report if a label removal left the issue with no status, or if it has several statuses or a status that does not match its PR |
| Comment from BarbeRouss on the issue | task to the agent that owns the issue (see *Comment routing*) |
| Sub-issue closed | if every sub-issue of the parent is closed: task architect, who closes the parent |
| Issue closed while its PR is open | task dev, who closes the PR |

On a PR:

| Trigger | What hf-dispatch does |
|---|---|
| PR opened, push, or PR marked ready for review | nothing: it waits for the end of the CI |
| CI finished, checks red | task dev `fix-ci` |
| CI finished, conflict with main | task dev `update-branch` |
| CI finished, checks green | the PR enters the queue of the review slot |
| Review slot free | the slot goes to the first PR of the queue; behind main: task dev `update-branch` (slot kept); up to date: task review and task product |
| Verdict from review or product | it waits until both verdicts are in on the same commit |
| Both verdicts in, changes requested | it frees the slot; task dev `fix-review` with both sets of comments |
| Both verdicts in, both approve | nothing if auto-merge is enabled on the PR (GitHub merges); otherwise task review `merge`, who enables it |
| review or product turn ended without a verdict | it asks for the verdict again |
| PR put in draft | it frees the slot and ignores the PR |
| PR merged or closed | it frees the slot, gives it to the next PR, re-evaluates dev's work list |
| Pipeline of `main` failed | task dev `fix-main` (its PR goes first in the slot queue); Discord message |

Outside GitHub:

| Trigger | What hf-dispatch does |
|---|---|
| Startup | processes the webhooks not processed yet; rebuilds dev's work list from GitHub |
| Every 30 minutes, and at startup | asks GitHub to redeliver the failed webhooks; retries the tasks in `error`; re-evaluates every open PR and every open issue with `claude` from GitHub, and frees the slot if its holder is no longer open |
| Agent turn ended, success | gives this agent its next task |
| Agent turn ended, failure (quota, timeout, crash) | task in `error`, Discord message, retried 30 minutes later |

There is no scheduled agent turn: the daily log of product is removed (BarbeRouss follows the work on Discord).

## Comment routing

A comment from BarbeRouss goes to the agent that owns the item in its current status: product in `status:spec`,
architect in `status:architecture` and `status:waiting-dependency`, dev in `status:ready` and
`status:in-progress`, the agent who asked in `status:waiting-decision`, and dev for a comment on a PR (dev owns
the PR). If that agent is busy, hf-dispatch waits for the end of its turn, then starts it again with the new
comment.

## Priority

dev takes ready issues by `priority:high`, then `priority:medium`, then `priority:low`, oldest first within a
level. No more hand-edited focus in the configuration.

## Delivery guarantees

At-least-once, event-driven, no polling of the agents' state:

1. hf-dispatch stores every received webhook in its SQLite database (table `webhooks`, see
   [the data model](hf-dispatch-data-model.md)) **before** answering GitHub. If it cannot, it answers an error.
   On startup, every webhook not processed yet is processed.
2. GitHub does not redeliver failed webhooks by itself, and a delivery can fail for reasons other than
   hf-dispatch being stopped (network, Traefik, timeout). The webhook is configured on the **Dispatch GitHub
   App**, so every 30 minutes, and at startup, hf-dispatch lists the app's recent deliveries
   (`GET /app/hook/deliveries`, authenticated as the app) and asks for a redelivery of every failed one
   (`POST /app/hook/deliveries/{id}/attempts`). GitHub keeps deliveries for 3 days.
3. Each delivery is processed once: the `X-GitHub-Delivery` id is the primary key of `webhooks`, so a second
   copy (a redelivery keeps the same id) is ignored.
4. A task whose agent turn fails (quota exhausted, timeout, crash) goes to `error`, BarbeRouss is told on
   Discord, and the task is retried after 30 minutes, or at the next start of hf-dispatch.
5. Agents are idempotent: a task delivered twice must not do the work twice (they check the GitHub state first).

## Discord notifications

Every workflow label change made by an agent (LLM) is posted in the Discord activity channel, so BarbeRouss sees
the workflow move without opening GitHub. One message per action (label events from the same actor on the same
item within a few seconds are grouped), with the actor, what changed, a link to the item and its title, and the
reason (first line of the comment the agent wrote with the change). Examples:

- **dev** set `status:architecture` on issue [#306 MCP 3/4: write tools](https://github.com/BarbeRouss/HouseFlow/issues/306):
  "the scope of update_device is unclear: which fields can be changed?"
- **architect** set `status:ready` (was `status:waiting-decision`) on issue #350: "BarbeRouss's answer applied,
  spec complete."

The label set on a Dependabot PR is notified the same way as labels set on an issue. `status:waiting-decision`
also mentions BarbeRouss, day and night.

## PR detail (rows 5 to 9)

Zoom on `status:in-review`: the same statuses as in the issue lifecycle, with the decisions hf-dispatch and the
agents take between them. Starts when dev opens the PR or marks it ready for review (issue in
`status:in-review`), or when Dependabot opens one (no issue). Autonomous:
BarbeRouss is not needed to merge, and never opens a PR. dev owns the PR until it is green: it runs the unit tests
locally and pushes, GitHub Actions run the E2E tests and deploy the preview (`https://<n>.pr.houseflow.cloud`).
Once the CI is green, the PR waits for the **review slot**; review (code) and product (functional, in a browser on
the preview) then review it in parallel. When both approve, GitHub auto-merge merges it, and the merge closes the
issue (`Closes #n`).

Whenever the PR needs dev again (CI red, conflict, changes requested), dev takes it back. When dev is blocked, the
PR goes to draft: it blocks nothing and dev is free to work on another issue.

```mermaid
flowchart LR
    subgraph Dev
        eOpened(["dev opened the PR<br/>issue in status:in-review"])
        eDependabot(["Dependabot opened a PR<br/>(no issue)"])
        aFixCi["[checks red]<br/>hf-dispatch: task dev fix-ci"]
        aConflict["[conflict with main]<br/>hf-dispatch: task dev update-branch<br/>(Dependabot PR: @dependabot rebase)"]
        aFixReview["[changes requested]<br/>hf-dispatch frees the slot,<br/>task dev fix-review<br/>(both sets of comments)"]
        qFixable["dev:<br/>can I fix it?"]
        cFixable{" "}
        aPush["[yes]<br/>dev runs the unit tests locally,<br/>pushes"]
        aPark["[no, blocked]<br/>dev puts the PR in draft,<br/>sets status:spec, status:architecture<br/>or status:waiting-decision on the issue"]
        aBehind["[behind main]<br/>hf-dispatch: task dev update-branch<br/>(slot kept)"]
        aUpdate["dev merges main,<br/>runs the unit tests, pushes"]
    end

    subgraph CI ["CI (GitHub Actions)"]
        CiRunning("5 · CI running<br/>build, unit, integration, E2E,<br/>preview deployed")
        qCi["hf-dispatch:<br/>checks and mergeability?"]
        cCi{" "}
    end

    subgraph Slot ["Review slot (one PR at a time)"]
        qSlot["hf-dispatch:<br/>review slot free,<br/>or already this PR?"]
        cSlot{" "}
        aWaitSlot["[held by another PR]<br/>queued: fix-main first,<br/>then issue priority, then oldest"]
        WaitSlot("7 · Waiting for the review slot<br/>dev free for another issue")
        aTakeSlot["[free]<br/>hf-dispatch gives the slot<br/>to this PR"]
        qBehind["hf-dispatch:<br/>up to date with main?"]
        cBehind{" "}
        aRequestReviews["[up to date]<br/>hf-dispatch: task review<br/>and task product"]
    end

    subgraph Reviews
        qReview["review:<br/>is the code right?"]
        cReview{" "}
        qProduct["product:<br/>does it work on the preview<br/>(browser)?"]
        cProduct{" "}
        aReviewVerdict["review approves,<br/>requests changes<br/>or sends back"]
        aProductVerdict["product approves,<br/>requests changes<br/>or sends back"]
        qBoth["hf-dispatch:<br/>both verdicts in<br/>on this commit?"]
        cBoth{" "}
        aWaitOther["[not yet]<br/>wait for the other verdict"]
        qVerdicts["hf-dispatch:<br/>what are the verdicts?"]
        cVerdicts{" "}
    end

    subgraph Merge
        Approved("9 · Approved<br/>by review and product")
        aAutoMerge["GitHub auto-merge<br/>(2 approvals, up to date,<br/>required checks green),<br/>slot freed"]
    end

    subgraph Parked ["Draft: blocks nothing"]
        aSendBack["[sent back]<br/>product (spec wrong) or review (design wrong)<br/>puts the PR in draft, sets status:spec (spec)<br/>or status:architecture (design) on the issue<br/>Dependabot PR: draft + status:waiting-decision<br/>on the PR, BarbeRouss decides"]
        Draft("PR in draft<br/>slot freed, dev free")
        aResume["issue back in status:ready:<br/>hf-dispatch: task dev resume,<br/>dev sets status:in-progress,<br/>then status:in-review"]
        aAnswered["BarbeRouss answered:<br/>the agent who asked<br/>sets status:in-review again"]
        aReadyForReview["the agent marks the PR<br/>ready for review"]
    end

    subgraph Done ["Closed"]
        Merged(("Merged<br/>issue closed"))
    end

    eOpened --> CiRunning
    eDependabot --> CiRunning
    CiRunning --> qCi --> cCi
    cCi --> aFixCi --> qFixable
    cCi --> aConflict --> qFixable
    cCi --> qSlot
    qFixable --> cFixable
    cFixable --> aPush --> CiRunning
    cFixable --> aPark --> Draft

    qSlot --> cSlot
    cSlot --> aWaitSlot --> WaitSlot --> qCi
    cSlot --> aTakeSlot --> qBehind --> cBehind
    cBehind --> aBehind --> aUpdate --> CiRunning
    cBehind --> aRequestReviews

    aRequestReviews --> qReview --> cReview --> aReviewVerdict --> qBoth
    aRequestReviews --> qProduct --> cProduct --> aProductVerdict --> qBoth
    qBoth --> cBoth
    cBoth --> aWaitOther
    cBoth --> qVerdicts --> cVerdicts
    cVerdicts --> Approved --> aAutoMerge --> Merged
    cVerdicts --> aFixReview --> qFixable
    cVerdicts --> aSendBack --> Draft

    Draft --> aResume --> aReadyForReview
    Draft --> aAnswered --> aReadyForReview
    aReadyForReview --> qCi

    classDef entry fill:#1f2937,stroke:#111827,color:#ffffff,font-weight:bold
    classDef status fill:#dbeafe,stroke:#1d4ed8,stroke-width:2px,color:#0b2a6b,font-weight:bold
    classDef action fill:#e6f4ea,stroke:#2f855a,color:#14532d
    classDef question fill:#fff4d6,stroke:#b7791f,stroke-dasharray:4 3,color:#5a3e00,font-style:italic
    classDef choice fill:#ffffff,stroke:#b7791f

    class eOpened,eDependabot entry
    class CiRunning,WaitSlot,Approved,Draft,Merged status
    class qFixable,qCi,qSlot,qBehind,qReview,qProduct,qBoth,qVerdicts question
    class cFixable,cCi,cSlot,cBehind,cReview,cProduct,cBoth,cVerdicts choice
    class aFixCi,aConflict,aFixReview,aPush,aPark,aBehind,aUpdate,aWaitSlot,aTakeSlot,aRequestReviews,aReviewVerdict,aProductVerdict,aWaitOther,aAutoMerge,aSendBack,aResume,aAnswered,aReadyForReview action
```

Rules:

- **Review slot**: only the review step is locked, one PR at a time. `main` requires up-to-date branches and
  updating a branch dismisses its approvals: without the lock, every merge would put the other PRs behind and send
  them back to review. The PR holding the slot is brought up to date first (the update is inside the slot), then
  reviewed, then merged. Quality first: throughput is limited to one PR per update + CI + reviews cycle.
- **Inside the slot**: there is one slot, and the PR holding it is in one of four states: being updated with
  main by dev (slot kept), CI running after that update (row 5), in review (row 8), approved and waiting for
  GitHub auto-merge (row 9). A PR to fix (row 6) never holds the slot.
- **Slot queue**: a PR that fixes a red `main` (`fix-main`) goes first, then issue priority (`priority:high` >
  `medium` > `low`; Dependabot PRs count as `low`), then oldest first.
- **The slot is freed** as soon as the PR no longer waits for its reviewers: merged, changes requested, CI red or
  conflict after an update, draft, closed. hf-dispatch then gives it to the next green PR. A
  PR that lost the slot after changes requested is reviewed again anyway, so losing its place costs nothing.
- **Safeguards on the slot**: no timeout and no priority given to the reviews of the slot holder. An event
  missed while hf-dispatch was down (PR closed, merged, put in draft) is replayed (see *Delivery guarantees*) and
  frees the slot then; the 30-minute re-evaluation from GitHub frees a slot whose holder is no longer open; a
  failed review or product turn is retried after 30 minutes. The slot can stay held while review or product are
  busy with another turn: accepted, the project is small and they have the capacity.
- **Auto-merge**: review enables GitHub auto-merge on the PR when it approves (dev's PRs and Dependabot PRs
  alike). If both approvals are on the head commit and auto-merge is not enabled, hf-dispatch gives review a
  `merge` task to enable it.
- **Verdicts**: a review or product turn on a PR always ends with a verdict: approve, request changes, or send
  back; a plain comment is not a verdict and hf-dispatch asks again. Verdicts are short turns: the reviewers
  unblock the slot quickly, they do not defer. hf-dispatch waits for **both** verdicts before acting, so dev gets
  both sets of comments in one `fix-review` and nobody reviews a commit that is about to change. Any send-back
  wins over the other verdict; otherwise any request changes wins over an approve.
- **Draft blocks nothing**: a PR in draft is ignored by hf-dispatch and never holds the slot. dev puts the PR in
  draft when it is blocked, and the issue leaves `status:in-review` in the same move: `status:spec`,
  `status:architecture` or `status:waiting-decision`. product (spec wrong) and review (design wrong) do the same.
  Leaving draft is always done by an agent (`ready for review`, with `status:in-review` on the issue), then
  hf-dispatch re-evaluates the PR from the CI step: it goes through the slot queue again.
- **status:waiting-decision**: dev, review and product may set it on the issue at any step of the PR (see
  *Waiting for BarbeRouss*), with the question on the issue, not on the PR; the PR goes to draft and frees the
  slot. Once answered, the agent who asked sets
  `status:in-review` again and marks the PR ready for review.
- **Loops**: no hard cap. The agent sets `status:waiting-decision` when it goes round in circles: the same check still red
  after 2 `fix-ci`, or a 3rd round of change requests. hf-dispatch counts them from GitHub (failed runs per head
  commit, `CHANGES_REQUESTED` reviews) and says it in the task.
- **New commit**: any push that changes the diff (fix-ci, fix-review, conflict) asks for both reviews again.
- **Closing without merge**: anyone (an agent or BarbeRouss) may close a PR, as long as the issue reflects it in
  the same move: `status:spec` or `status:architecture` (work to redo, branch kept) or the issue closed
  (dropped). If BarbeRouss closes the issue first, hf-dispatch wakes dev, who closes its PR. hf-dispatch
  reports on Discord an issue left in `status:in-review` with no open PR.
- **Dependabot PRs** follow the same lifecycle, without an issue: no `status:*` except
  `status:waiting-decision` on the PR itself while it waits for BarbeRouss. A Dependabot PR refused by review or
  product is never closed silently: the reviewer comments the reason, puts the PR in draft and sets
  `status:waiting-decision` on it, so BarbeRouss is mentioned on Discord and decides (close it, or have it fixed). dev never pushes on a Dependabot branch (Dependabot would stop maintaining it): dev's `update-branch`
  turn is a `@dependabot rebase` comment. product's functional review is a smoke test of the preview.

## dev work list

dev works on one turn at a time but can have several PRs in flight: while a PR waits (CI running, waiting for the
slot, in review, in draft), dev is free to start the next item. hf-dispatch keeps dev's work list (table `tasks`,
rebuilt from GitHub at startup, GitHub stays the source of truth), in this order:

1. PRs that need dev: CI red, conflict, behind main while holding the slot, changes requested. A PR already in
   flight always comes before new work.
2. Draft PRs to resume: issue back in `status:ready`.
3. New issues in `status:ready`: `priority:high`, then `priority:medium`, then `priority:low`, oldest first.

There is no limit on the number of PRs dev has open: the order above is enough, since a PR that needs dev always
comes before new work.

dev does not wait inside a turn: it pushes and ends its turn; hf-dispatch wakes it up again from the webhooks (CI
result, review verdict).

## Implementation status (2026-12-04)

Implemented in `hf-dispatch` v3 (`/opt/hf-dispatch/hf_dispatch.py` on `houseflow-dev`, in production since
2026-12-04 15:30; the v2 files are kept beside the new ones with the suffix `.bak_hermes_20261204`), `hf-state`,
the `gh` wrapper and the agents' SOUL files:

- one status per issue (`status:architecture` and `status:waiting-decision` added), no `needs:*` anywhere;
- a question raised during a PR puts the PR in draft and the issue in `status:waiting-decision`; no label on a
  PR, Dependabot PRs excepted;
- return from `status:waiting-decision` with `hf-state <n> --resume`: asker and previous status read from the
  issue history (the old `needs:julien` / `needs:BarbeRouss` events are still recognised);
- Discord report when an issue in `status:in-review` and its PR disagree (draft, or no open PR);
- no limit on dev's open PRs, product daily removed (schedule, `daily` task kind, `meta` table),
  `status:waiting-decision` mentions BarbeRouss day and night;
- GitHub labels migrated the same day: the 7 open issues moved to `status:waiting-decision` under the identity
  of the agent who had asked, `needs:BarbeRouss` removed from the 3 draft PRs, then `needs:product`,
  `needs:architect`, `needs:BarbeRouss` and `decision:julien` deleted from the repository.

Checked at the switch: 27 unit tests of hf-dispatch, a dry start on a copy of the database, `hf-state` in dry
mode on the real issues, the 24 webhooks received during the one-minute stop redelivered and processed.

Already in the code and kept:

- **Loop guards.** A PR task is given at most twice per head commit (`fix-review` once); an issue task is not
  given again if the agent already had a successful turn of that kind after the last label change. A stuck item
  is reported once on Discord instead.
- **Safety pass.** Every 30 minutes, with the redelivery, hf-dispatch re-evaluates the open PRs and `claude`
  issues from GitHub (same guards, so it only catches what a lost event left behind).
- **Before each turn** hf-dispatch re-reads GitHub and cancels the task if the item moved meanwhile.
- **Issue linked to a PR**: `Closes #n` in the PR body, else the number in the branch name (`feature/<n>-...`).
- **Caps**: a number of turns per agent and per day, and 45 minutes per turn (configuration of hf-dispatch).
- Not done: the BPMN (still the old flow), automatic tests of hf-dispatch.
