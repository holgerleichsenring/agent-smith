# Ticket Lifecycle

Every pipeline triggered from a ticket — webhook or poll — passes through the same lifecycle. The state is mirrored on the ticket itself (as a label or tag), so an operator can inspect status without touching Redis or logs.

The **database is the system of record** for run state. The tracker's status or lifecycle label is a best-effort projection, written after the database transition — a lost or delayed label update never changes what a run actually is. Re-running a ticket therefore means moving it back into one of the configured trigger statuses, not fiddling with lifecycle labels. Runs waiting on operator answers park in the configured `needs_clarification_status`; see [Spec Dialogue](../../how-it-works/spec-dialogue.md#the-clarification-gate).

## States

| State | Label/Tag | Meaning |
|-------|-----------|---------|
| **Pending** | _no lifecycle label_ or `codeably:pending` | Ticket is eligible to be claimed. Default for any new triggered ticket. |
| **Enqueued** | `codeably:enqueued` | A receiver has claimed the ticket and pushed a `PipelineRequest` onto the Redis job queue. |
| **InProgress** | `codeably:in-progress` | A consumer pulled the request and a pipeline is running. Heartbeat is being renewed in Redis. |
| **Waiting** | `codeably:waiting` | The run parked on a question and is waiting for a person to answer it. |
| **Done** | `codeably:done` | Pipeline finished successfully. |
| **Shortfall** | `codeably:shortfall` | The run delivered the specs it verified and fell short of the rest. A done that says so, never Failed. |
| **Failed** | `codeably:failed` | Pipeline failed. Error is posted as a comment on the ticket. |

When a run ends, the label is chosen in this order: Failed if the run failed, Waiting if it parked on a person, Shortfall if it delivered only part of the work, Done otherwise.

These are the framework's lifecycle labels. A tracker that existed before the rename to codeably keeps `agent-smith:<state>` through `label_names`, written on upgrade; both prefixes are read. Other labels, including other `codeably:` ones such as your trigger labels, are left untouched on every transition. A tracker can rename any of them with `label_names`, or carry the lifecycle as native statuses with `lifecycle_status_names`; see [Trigger it: labels](../../trigger-it/labels.md#labels-the-framework-writes).

## State diagram

```
       (operator/poll/webhook)
                │
                ▼
            ┌────────┐
            │ Pending│
            └────┬───┘
                 │ TicketClaimService.ClaimAsync
                 │  (SETNX claim-lock + atomic transition)
                 ▼
            ┌────────┐
            │Enqueued│◄──── EnqueuedReconciler re-enqueues
            └────┬───┘      if queue lost the request
                 │ PipelineQueueConsumer dequeues
                 │  → PipelineExecutor begins
                 ▼
            ┌────────┐
            │InProgr │──── StaleJobDetector reverts to Pending
            └─┬────┬─┘     if no heartbeat for 2min
              │    │
   (success)  │    │  (failure)
              ▼    ▼
          ┌────┐ ┌──────┐
          │Done│ │Failed│
          └────┘ └──────┘
```

## Who owns each transition

| Transition | Owner | When |
|------------|-------|------|
| Pending → Enqueued | `TicketClaimService.ClaimAsync` | Webhook or poll fires; pre-checks pass; SETNX claim-lock acquired. **Emits exactly one `ClaimRequest` per ticket** — multi-repo projects don't fan out at this layer. |
| Enqueued → InProgress | `PipelineExecutor` | Consumer dequeues a `PipelineRequest`, before the first command runs |
| InProgress → Done | `PipelineExecutor` (via `LifecycleScope.Dispose`) | All pipeline commands succeeded |
| InProgress → Failed | `PipelineExecutor` (via `LifecycleScope.MarkFailed` + Dispose) | Any command failed; error comment posted to ticket |
| InProgress → Pending | `StaleJobDetector` | No Redis heartbeat for the ticket and the consumer pod is gone — pipeline is presumed crashed |
| Enqueued → Enqueued (re-push) | `EnqueuedReconciler` | Ticket is Enqueued but the queue has no entry and no in-flight pipeline owns it |

!!! info "Code tickets are started by their series master"
    A webhook or poll that would start the `code` pipeline on a ticket claims nothing. It opens the ticket's series of one, or finds the series that holds it, and wakes the series master, which starts the run through the same claim. A start by name, a retry, a request in the ticket's conversation and a resume claim directly. See [Series run](../../how-it-works/series-run.md).

!!! info "Single ClaimRequest per ticket"
    `ClaimRequest` and `PipelineRequest` carry no `RepoName` field. For a multi-repo project, one claim → one pipeline run → N sandboxes routed by path-prefix → N pull requests. See [Multi-repo](../../how-it-works/multi-repo.md) for the run-side flow.

## Concurrency primitives

Three Redis primitives carry the contract:

| Key pattern | Purpose | TTL |
|-------------|---------|-----|
| `agentsmith:claim-lock:{platform}:{ticketId}` | SETNX mutex around the read-current-status → transition window. Prevents webhook + poll racing on the same ticket. | 30s |
| `agentsmith:heartbeat:{ticketId}` | Liveness signal from the running pipeline. Renewed every 30s. Absence after TTL means the pipeline is presumed dead. | 2min |
| `agentsmith:queue:jobs` | The job queue itself (Redis list, RPUSH/LPOP FIFO). | none — list is the queue |

For Jira's label mode (no atomic label PATCH), an additional `agentsmith:jira-label-lock:{ticketId}` (10s TTL) wraps the actual PATCH inside the global claim-lock window.

For the poller and housekeeping coordinator, two leader leases:

| Key | Holder responsibility |
|-----|----------------------|
| `agentsmith:leader:poller` | Runs the `PollerHostedService` for all configured pollers. Single replica polls. |
| `agentsmith:leader:housekeeping` | Runs `StaleJobDetector` and `EnqueuedReconciler`. Single replica reconciles. |

A single-replica deployment holds both leases. Leases use SETNX with CAS-checked renewal/release, so a GC-paused or partitioned holder cannot affect the new holder after TTL expiry.

## Atomic transitions per platform

Lifecycle labels are markers, and the active-run lease is what keeps a ticket to one run. Each platform writes them with what its API accepts:

| Platform | Mechanism | Failure mode |
|----------|-----------|--------------|
| **GitHub** | GET reads the labels; PATCH `/issues/{n}` with the full labels array, unconditionally (GitHub refuses `If-Match` on this write with 400) | Last-write-wins; a label a person adds between the GET and the PATCH can be lost |
| **Azure DevOps** | JSON Patch with explicit `test /rev` operation before the `add /fields/System.Tags` | 412/409 → `PreconditionFailed` (rev mismatch) |
| **GitLab** | `PUT /issues/{iid}` with `add_labels`/`remove_labels` (targets only lifecycle labels, leaves others untouched) | No ETag — last-write-wins at the platform; SETNX claim-lock is the primary race guard |
| **Jira (label mode)** | `PUT /rest/api/3/issue/{key}` with labels update operations, wrapped in an additional SETNX lock | Lock held → `PreconditionFailed`; otherwise success |

## What survives what

| Failure | What's lost | What recovers it |
|---------|-------------|------------------|
| Receiver pod crash mid-claim | Nothing — claim is atomic per ticket | Next webhook/poll re-claims; the lock TTL is 30s |
| Consumer pod crash mid-pipeline | Heartbeat stops renewing; ticket is left InProgress | StaleJobDetector reverts to Pending within 1 minute after TTL |
| Pipeline command fails mid-run | Working tree on the consumer's `/tmp` is gone when the pod restarts | `PersistWorkBranchHandler` pushes a `[wip]` commit on `codeably/{ticketId}` before MarkFailed; next run resumes from `origin/{branch}` — see [Branch Persistence](branch-persistence.md) |
| Redis loss + restart | Queue is empty, all heartbeats gone | EnqueuedReconciler re-enqueues every Enqueued ticket within 10 minutes; StaleJobDetector reverts orphaned InProgress within ~3 minutes |
| Network partition between receiver and consumer pods | Nothing — receiver only enqueues, consumer pulls when reachable | Self-heals once partition lifts |
| Operator manually deletes lifecycle label | Nothing — the run state is in the database | Whether the ticket triggers again depends on its status, not the label |

## When the ticket can't be moved

At the end of a run the framework moves the ticket to its configured done (or parked) status. If the tracker refuses that status, or the ticket's workflow has no transition to it, the ticket is not claimed again on the next poll: every later claim is refused with a message naming the status that couldn't be reached. The usual cause is the work-item type rather than the status. A tracker without a `work_item_kinds` map files every ticket as the provider's default type, and a status that type doesn't have can never be reached. Correct the status on the tracker or on the project; saving either releases the ticket. Resuming a parked run is not blocked by this.

## Observability

Every state transition logs at Information level with `ticketId`, `platform`, `outcome`. The reconciler logs every recovery action ("re-enqueued orphan ticket X"). For dashboards, OpenTelemetry counters land in a follow-up spec.

To inspect lifecycle state for a project at a glance, list issues by label in the platform's UI:

- GitHub: `is:issue label:codeably:in-progress`
- GitLab: filter by label `codeably:in-progress`
- Azure DevOps: WIQL `[System.Tags] CONTAINS 'codeably:in-progress'`
- Jira: `labels = "codeably:in-progress"`

## Related

- [Branch Persistence](branch-persistence.md) — how partial pipeline work survives mid-run failures
- [Polling](../../trigger-it/polling.md) — opt-in per project, and when to choose it over webhooks
- [Webhook Configuration](../configuration/webhooks.md) — claim flow and HTTP responses
- [Architecture Layers](../architecture/layers.md) — where the claim flow sits
