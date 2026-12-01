# Server resilience

The server (`AgentSmith.Server.dll`, the one long-running deployment) always starts. A missing database, an unreachable Redis, a broken configuration or no reachable container backend don't crash the container. Each one becomes a **finding**: the server comes up, serves what still works, and tells you what doesn't and why. A server that crash-loops can't explain itself, and the explanation is the thing you need.

## Startup findings

Before the listener binds, the server asks each startup dependency whether it's there:

| Subsystem | Asks |
|---|---|
| `config-file` | Is the bootstrap file there? Without it the server falls back to built-in defaults, which is fine for a local run and serious in a container. |
| `configuration` | Does the configuration load and validate? |
| `database` | Is the database reachable? |
| `redis` | Is Redis reachable? Without it the job queue, leader election and the live run feed are down, so no run can be queued or picked up. |
| `sandbox-backend` | Does the sandbox backend (Kubernetes, Docker or in-process) answer? Every run creates its sandboxes through it. |
| `sandbox-agent` | Is a project's sandbox agent pinned to a different version than this server's release? Advisory only. |

Each probe gets ten seconds. A probe that doesn't answer in time, or throws, is recorded as a blocking finding that says its state is unknown. Other parts of the server add findings as they run into things, for example an `auth` finding when the [token authority is unreachable](../security/access-control.md#when-the-authority-is-unreachable) or a `build` finding when a dashboard tab and the server come from different builds.

A finding names the subsystem, a severity (`blocking` or `advisory`) and a reason, and where it applies, the project, trigger and field. Read them at `GET /api/config/findings`. The route answers without a token, because the channel that reports a broken authority can't depend on that authority. When sign-in is enforced, a caller without `diagnostics.read` (a signed-out browser, a monitor without a token, a person who only hosts PoCs) still gets `degraded` and the counts, but the list holds only the `auth` and `build` findings; findings naming a project are listed only to `config.read` holders:

```json
{
  "degraded": true,
  "blocking": 1,
  "advisory": 0,
  "findings": [
    {
      "subsystem": "redis",
      "severity": "blocking",
      "reason": "Redis is not reachable, so the job queue, leader election and the live run feed are down — no run can be queued or picked up. Cause: …",
      "project": null,
      "trigger": null,
      "field": "REDIS_URL"
    }
  ]
}
```

The server also logs one line at startup with the count and a pointer to this route. With any blocking finding, the dashboard shows an amber banner over every page, "Running degraded — 1 blocking finding. Everything not named below still runs.", followed by the findings. `agent-smith config validate` prints the same findings for a configuration file without starting a server.

## `GET /health`

Liveness. It answers `200` whenever the listener is alive, needs no token, and carries the startup preflight's verdict and the state of every background subsystem, so a `curl` shows what to fix without reading logs:

```json
{
  "status": "degraded",
  "timestamp": "2026-09-28T09:12:44Z",
  "preflight": {
    "status": "fail",
    "completed_at_utc": "2026-09-28T09:10:02.118Z",
    "passed": 11,
    "failed": 1,
    "skipped": 2,
    "failures": [
      { "name": "sign-in", "message": "…", "fix_hint": "…" }
    ]
  },
  "subsystems": [
    { "name": "queue_consumer", "state": "degraded", "reason": "waiting for Redis", "last_changed_utc": "2026-09-28T09:10:01.004Z" },
    { "name": "redis", "state": "degraded", "reason": "SocketFailure: …", "last_changed_utc": "2026-09-28T09:10:00.912Z" }
  ]
}
```

`preflight.status` is `pending` until the startup run finished, then `pass` or `fail`. The checks are the same ones `agent-smith doctor` runs, plus the server-only ones such as `sign-in`. Don't point probes here: reading the subsystem states can build a background worker on the spot, and that waits on Redis when Redis is gone.

`subsystems` lists each background subsystem the server runs (below) with its state, the reason it is not up, and when that last changed. `status` is `degraded` while any of them is `down` or `degraded`, and `ok` otherwise; a `disabled` subsystem was switched off on purpose and does not count against it. The code stays `200` either way.

## Probes: `/health/live` and `/health/ready`

`GET /health/live` answers `200` as soon as the port is bound. It reads nothing and resolves nothing, so the startup and liveness probes point here: Kubernetes and Docker should not restart the pod because Redis or the database is briefly gone.

`GET /health/ready` answers `503` until the first startup probe pass has finished, or 15 seconds have passed since the server started, and `200` from then on, degraded or not. This server is the only pod that can report the fault, so it is never taken out of the service for having one.

The server binds its port before anything else happens. Starting it changes no data: schema and data migrations belong to `database migrate`, which runs before it (the init container, the compose `migrate` service). `database migrate` applies each data migration once and records it, so running it again on every deploy repeats nothing. Background workers are built and started once the listener is up, and the startup probes run after that. The shipped manifests use both endpoints (`deploy/k8s/8-deployment-server.yaml`: a startup and a liveness probe on `/health/live`, a readiness probe on `/health/ready` every 2 seconds from 0; the compose healthcheck on `/health/live`).

For alerting, watch `degraded` on `/api/config/findings`, and `status` and `preflight.status` on `/health`.

## Runs a server stop broke off

When the server stops under a running run (a deploy, a node drain, a crash the liveness reaper finds), the run ends **cancelled** with the reason *interrupted*, not failed. Its run page offers Retry unchanged, and in a series its ticket reads *restarting*.

A code run interrupted this way is retried unchanged once by itself, through the same Retry a person's button takes. It is retried when it ended at most `preconditions.interrupted_restart_window_minutes` (default 60) before this server started; `0` turns the automatic restart off, and a person's Retry still works. The setting is **Restart interrupted runs (minutes before start)** in Settings > **Preconditions**. An attempt the restart itself started is not restarted again, and a ticket that already has a newer code attempt is left alone. The pass runs beside the precondition recheck, on its leader and its interval (`preconditions.recheck_interval_seconds`).

## The Redis-backed subsystems

Four background subsystems need Redis: `queue_consumer` (pulls queued runs and executes them), `housekeeping` (stale-job detection and reconciliation, leader-elected), `poller` (ticket polling per tracker, leader-elected) and `capacity_queue` (starts queued tickets as capacity frees, leader-elected). `/health` lists them beside `redis`, the connection itself. Webhook routes, the dashboard API and the config studio don't need Redis; they're served by the same listener regardless.

Each of them is in one of four states:

- **Up**: running normally.
- **Degraded**: Redis is configured but not connected, or the task crashed and is retrying.
- **Down**: fatal error.
- **Disabled**: `REDIS_URL` is not set. The subsystem won't start in this process; restart with `REDIS_URL` set.

The Redis connection is built not to abort on a failed connect, so it reconnects on its own once Redis is reachable. While degraded, each subsystem checks every `queue.redis_retry_interval_seconds` (default 30) and starts its work as soon as the connection is up. Each state change writes one log line, which keeps the log readable during an outage.

## When Redis is flushed

Redis holds working copies; the database holds what a flush would otherwise lose. You can flush Redis, or replace it with an empty one, while runs are live, and the server rebuilds what it needs from the database:

- A queued run's request is stored on its run row, ticketless and resumed runs included. A queue entry lost in the flush is enqueued again from that row, and a run that ends up queued twice still starts only once.
- The set of active runs is rebuilt from the database by the housekeeping leader, at start and every 30 seconds after, from the runs whose heartbeat is fresh and that are neither finished nor parked. The live event feed finds running runs from the database too, so no live run is read as dead.
- A chat command waiting for its **Confirm** is stored in the database with its expiry. Confirming one that expired, or one that's gone, answers "This request is no longer pending — please send it again."
- The last webhook received per platform is stored in the database, so the Connection check still shows it after a flush instead of "never seen".
- Each connection's discovery state (its repositories, its last success and its last error) is a database row too, shared by every replica.

## Webhooks while Redis is down

A webhook that carries an answer to a parked run's question needs Redis to route it. While Redis is not up, that delivery gets:

```
HTTP/1.1 503 Service Unavailable

redis_unavailable
```

and the trigger log records it as skipped with `redis-unavailable`. GitHub, GitLab, Azure DevOps and Jira retry deliveries on a 503, so the answer arrives once Redis is back.

## Next

- [Dashboard](dashboard.md): the degraded and build banners, and the Connection check.
- [Access control](../security/access-control.md): the `sign-in` preflight check and an unreachable authority.
- [Metrics](metrics.md): the counters the server exposes.
