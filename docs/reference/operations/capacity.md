# Capacity, queueing and cancel

What happens when more runs arrive than your host or cluster can carry. Short version: nothing fails — runs queue in arrival order, and the numbers you see are the numbers you pay for.

## Admission: check before you claim

Before a triggered ticket is even claimed, the server asks the capacity probe one question: does this run's *whole footprint* fit right now? The footprint is the workspace the run will actually start: one pod holding one toolchain container per **distinct image** across all the run's repos, and its size is the sum of those containers' limits. Kubernetes schedules the whole pod on one node. The pipeline itself runs in the server, so it adds no pod of its own; a browser pod, for a project whose runs may render, stays a pod of its own and is added. Contexts that build on the same image share one container, across repos, sized to the largest resource envelope among them; a repo that mixes SDKs adds one container per image it brings. No fit means the run is recorded as **queued**, without claiming the ticket and without spawning anything that would then die. The queued run shows up in the list right away, not once something tries to launch it.

The same question is asked at three doors: the ticket spawn, a manual project init, and a mid-run sandbox escalation.

Per backend:

- **Docker** (compose / single host): a proactive bound, `max_concurrent_sandboxes`, counted against the labelled sandbox containers of this deployment that are actually running. It counts containers, not runs: a run whose repos need two toolchain images needs two free places. A real out-of-memory on the host still fails honestly — the bound exists so you stop before that point. It lives in the `sandbox:` settings and is read at the moment of the decision, so changing it applies to the next run rather than the next restart; see [where the bound is set](#where-the-concurrent-sandbox-bound-is-set).
- **Kubernetes**: the probe reads the namespace `ResourceQuota` and compares against the keys present in its `status.hard`. Each toolchain container of the workspace is counted at its limit, for the `requests.*` keys too, and as one `pods` unit, so the probe is stricter than the scheduler for a run with several images. Quota exceeded is a structured queue event, never a crash-looping pod. The quota shape you want (requests-based, plus a `pods` cap) is worked through on the [Kubernetes host page](../../host-it/kubernetes.md#capacity-quota-count-requests-not-limits).

## The queue: strict FIFO, one entry per ticket

Queued runs go into a persistent FIFO. The properties that matter:

- **One entry per ticket.** A ticket that triggers while queued does not multiply into N run rows.
- **Strict arrival order.** Nothing overtakes; a small run does not jump a big one.
- **A server-side pump** launches the head of the queue the moment capacity frees — no polling delay, no operator action.
- **Re-launch reuses the run row.** The queued run and the eventually-executed run are the same run in the history, not a failed one plus a mystery duplicate.

Resumed runs (a run that checkpointed on a question and got its answer — see [durable dialogue](../../how-it-works/expectations.md)) ride the same queue with the same rules.

In the [dashboard](dashboard.md) a queued run sits in the **Queued** bucket with its place in line (`pos 3`) and the reason it's waiting. A parked run whose answer is in and whose relaunch waits for a slot moves there too, as `resuming · pos 2`, rather than still showing under **Waiting for input**. Position also comes back on `/api/runs`.

Cancelling or deleting a queued or parked run takes it out of the queue and disarms its ticket, so the next poll doesn't file it again at the back of the line. An entry whose run is missing, finished or cancelled can be dropped, and an entry moved to the back, by an admin's [repair](../../connect-your-stuff/mcp.md#repairs).

## Sizing: pipeline-aware, clamped

What a sandbox asks for is not one global number:

- **The code-changing pipeline** (`code`) uses the repo's declared `stack.resources` from its `.agentsmith/contexts/<name>/context.yaml` — the LLM proposes them during init, you can edit them, and the framework clamps them to a hard ceiling either way.
- **Non-build pipelines** (init-project, scans, legal analysis, mad-discussion) get a light fixed profile. A security scan reads code; it doesn't need a build box.

And before sizing even matters, `ScopeRepos` does not narrow the run: every repository in scope (an approved spec's, otherwise the project's) is provisioned, so size the cluster for all of them. The master scopes itself and opens a repository's sandbox with `ensure_repo_sandbox` as needed.

## What a run costs, honestly

Every finished run shows two costs side by side:

- **LLM cost** — tokens and dollars, per call, with the cached share (see [cost tracking](../concepts/cost-tracking.md)).
- **Reserved capacity-time** — memory request × pod lifetime, in Gi·minutes, summed over the run's pods. Reservation, not measured usage: it's what your cluster had to hold free for the run, which is what capacity planning and cloud bills are made of.

A run can be cheap in tokens and expensive in pods (a big build that thinks little) or the reverse. With both side by side you can see which.

## Cancel is a state, not a wish

Cancelling a run (dashboard button or `POST /api/runs/{runId}/cancel`) writes a persistent cancel state that is enforced everywhere:

- A run that hasn't started yet is cancelled before it ever spawns.
- A running run gets a graceful window (30 seconds) for its pipeline to stop, then the server records it cancelled whether it has stopped or not — its capacity is released, its workspace pod goes with it (the corpse reaper removes one that lingers), and the ticket is terminalized on the tracker.
- Cancelled is its own terminal status in the history, distinct from failed.

## The knobs, in one place

| Knob | Where | What it bounds |
|---|---|---|
| `queue.max_parallel_jobs` | Settings → Queue | Concurrent runs the consumer will execute (default 4). |
| `max_concurrent_sandboxes` | Settings → Sandbox (Docker backend) | Sandbox containers on one host. Live — no restart. |
| `hold_seconds` | Settings → Sandbox, or per project | How long a design conversation keeps its sandboxes between turns (default 180). Never denies a run. |
| `ResourceQuota` (`requests.cpu` / `requests.memory` / `pods`) | your namespace | Whole-cluster footprint; the `pods` key is the deterministic backpressure knob. |
| `stack.resources` | per-repo `context.yaml` | Build-sandbox size for code-changing pipelines (clamped). |
| `projects.X.sandbox.resources` | the project's sandbox settings | Per-project sandbox sizing override. |
| `max_concurrent_runs` | the agent's Provider tab (**runs at a time on this model**) | Runs that use one model deployment at once, across replicas (default no limit); see [runs at a time on one model](../../connect-your-stuff/ai-providers.md#runs-at-a-time-on-one-model). |
| `pipeline_cost_cap` | Settings → Pipeline cost cap | USD / token budget per run — the other half of "bounded". See [pipeline cost cap](../configuration/pipeline-cost-cap.md). |

## Where the concurrent-sandbox bound is set

`max_concurrent_sandboxes` is a field of the process-wide `sandbox:` block, edited in
**Settings → Sandbox** like the rest of that block. The Docker capacity probe reads it
through the configuration loader each time it decides, so a saved change reaches the next
decision — the ticket spawn funnel, a manual project init, and a mid-run sandbox
escalation — without restarting the server. The capacity queue's dequeue is the one
decision it does not reach: the queue admits against the capacity ledger and never asks
the probe.

One field, four spellings, all of them the same field:

| Where | Spelling |
|---|---|
| `agentsmith.yml` (the bootstrap/export file) | `max_concurrent_sandboxes` |
| the stored configuration document | `MaxConcurrentSandboxes` |
| the HTTP API and the dashboard | `maxConcurrentSandboxes` |
| the C# model | `MaxConcurrentSandboxes` |

Resolution order, every time the probe decides:

1. the stored `sandbox:` settings, when they name a bound;
2. otherwise the `SANDBOX_MAX_CONCURRENT` environment variable — the fallback for an
   installation whose configuration store is still empty;
3. otherwise the built-in default, **2**.

`0` means unbounded, so it cannot double as "unset": leaving the field empty is how you
hand the decision back to the environment variable. The resolved value and where it came
from are logged once, and again whenever the resolution changes, so a bound that did not
take effect is answerable from one line. A refused manual init quotes the resolved number
in its refusal.

The bound is a **Docker** setting. A Kubernetes installation bounds sandboxes through its
namespace `ResourceQuota`, and the in-process backend is unbounded — on either, the number
does nothing.

## Held sandboxes never cost a run its place

A design conversation in the dashboard keeps the source sandboxes it opened for a while after each turn, so the next question doesn't pay for the clone again. That hold is the one place sandboxes outlive the work that made them, and it never denies a run: before any of the three doors turns a run away for lack of capacity, it releases the sandboxes this server is holding and asks again. A run that fits without them leaves them alone. Pipeline runs never reuse a sandbox; the hold covers design conversations only.

How long a hold lasts is `hold_seconds` in the `sandbox:` settings (**Sandbox hold (seconds)** in Settings → Sandbox), overridable on a project. Resolution runs project, then the global setting, then the `SANDBOX_HOLD_SECONDS` environment variable, then 180 seconds. `0` holds nothing. A wrong number costs idle resources, never a refused run.

## Next

- [Kubernetes host page](../../host-it/kubernetes.md) — the quota worked example.
- [Dashboard](dashboard.md) — where queued/cancelled/waiting states are visible.
- [Cost tracking](../concepts/cost-tracking.md) — the token side of the bill.
