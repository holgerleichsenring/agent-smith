# Sandbox Architecture

The server gives each pipeline run one **workspace**: one pod (Kubernetes), one volume set
(Docker) or one directory (in-process), with a container per toolchain image the run needs.
Every container mounts the same `/work`, and the run's repositories sit side by side in it at
`/work/<repo>`, so a script in one repository can reach `../OtherRepo`. A container runs an
upstream toolchain image (e.g. `mcr.microsoft.com/dotnet/sdk:10.0`) with
`AgentSmith.Sandbox.Agent` injected as its entry point by an init container; each container
has its own agent, job id and bus credential. Server and agent communicate via Redis — no
`kubectl exec`, no SSH.

This is the only layout; nothing switches it off. What it means for a project, and how to
configure images, resources, secrets and private feeds for it, is on
[The run's workspace](../../connect-your-stuff/repos-multi.md#the-runs-workspace).

## Pieces

- **Server-Pod** — `AgentSmith.Server` orchestrates the pipeline. Creates the run's
  workspace for the repos in its scope, pushes Steps to Redis, reads Results.
- **Workspace pod** — one toolchain container per image, each with the agent binary
  mounted via a shared `emptyDir`, all over one `/work`. Each agent polls Redis,
  executes Steps, streams events back.
- **Wire** — `AgentSmith.Sandbox.Wire` defines the Step / StepEvent / StepResult
  records and the Redis key conventions. Both Server and Agent reference Wire
  so the on-the-wire format has a single source of truth.

## Step kinds

| Kind | Purpose | Notes |
| ---- | ------- | ----- |
| `Run` | Execute a shell command | `run_command` wraps in `sh -c` |
| `ReadFile` | Read a UTF-8 file | 1 MB cap, binary content rejected |
| `WriteFile` | Atomic temp+rename write | 10 MB cap |
| `ListFiles` | Enumerate file-system entries | 1000-entry cap, MaxDepth supported |
| `Grep` | Regex search across a directory | 200-match cap default, ripgrep when present + managed fallback |
| `DirectoryTree` | Nested listing of a directory | Standard noisy directories skipped |
| `Shutdown` | Graceful agent termination | Server pushes on Sandbox dispose |

An agent that receives a kind it doesn't know (an older agent, a newer server)
answers with a result naming the protocol mismatch instead of exiting, so the
server can report the skew.

Limits live in `AgentSmith.Sandbox.Wire/SizeLimits.cs` so Agent and InProcessSandbox
enforce identical numbers.

## Pod spec

```text
Pod (RestartPolicy=Never)
│   labels: app, pipeline-id (the first container's job id), owner (this deployment), run-id, conversation-id
│   annotations: agentsmith.io/job-ids (every container's job id, comma-separated)
│   imagePullSecrets: sandbox.image_pull_secrets
├── initContainer agent-loader     image: <agent_registry>/codeably-sandbox-agent:<tag>
│   args: --inject /shared/agent
│   volumeMounts: /shared
├── container toolchain-0          image: <first toolchain image>
│   command: [/shared/agent]
│   args: --job-id $JOB_ID [--run-id $RUN_ID]
│   env: REDIS_URL, JOB_ID (its own), sandbox.secrets.env and repo_env under scoped names (secretKeyRef)
│   volumeMounts: /shared (ro), /work, its own home (hardened), sandbox.secrets.files (ro)
│   workingDir: /work
└── container toolchain-1 …        one per further image, same shape
```

A single-repo sandbox (a read-only source scope, a probe) is the one-container case. The
containers share no process namespace. Kubernetes cannot add a container to a running pod:
when a repository brought in mid-run (`ensure_repo_sandbox`) needs an image the workspace
lacks, every repository's work is pushed to its branch, the pod is replaced with the extra
container, and every repository is cloned again at the commit it stood at. A repository whose
image is already there is just cloned beside the others.

The Redis URL reaches the agent through `REDIS_URL` only, never on its command line, where
every process in the container could read it. A command the agent runs (a build, a test, a
shell line the model wrote) doesn't inherit `REDIS_URL` or `JOB_ID` unless the step sets
them itself. That keeps them out of `env` and `ps`; it doesn't make them unreachable for a
process that goes looking.

`sandbox.secrets.repo_env` variables travel as `CODEABLY_REPO_SECRET_<HEX>__<NAME>`, HEX being
the repository name's UTF-8 bytes in uppercase hex. Every step a repository's sandbox sends
names that repository (`SecretScope`, wire protocol 3; the `CODEABLY_REPO_SECRET_` names from protocol 4); the agent drops every scoped
variable from a command's environment and adds back the step's repository's under their
plain names, unless the step sets the name itself. On Linux the agent makes itself
non-dumpable at startup, so a command cannot read the full set from the agent's
`/proc/<pid>/environ`. That does not stop root with `CAP_SYS_PTRACE`. A design turn's work clone carries
only its own repository's `repo_env`; a read-only source scope carries none.

The agent image tag is derived from the release the server is, unless
`sandbox.agent_version` (or `deployment.version`) pins one. A pin is reported as an
advisory finding, never refused, and the installation page shows per project whether
the tag was derived or pinned. Image pull secrets and `sandbox.secrets` are
Kubernetes-only; see [Kubernetes](../../host-it/kubernetes.md#sandbox-pods).

The pod-level `securityContext.fsGroup=1000` makes `/shared/agent` group-readable
+ executable from non-root toolchain images (e.g. `node:20`). Operators with
unusual UIDs override via `SandboxSpec.SecurityContext`.

## Three backends

`SandboxServiceCollectionExtensions.AddSandbox()` (Server) auto-detects:

1. `SANDBOX_TYPE=kubernetes` or `KUBERNETES_SERVICE_HOST` set → `KubernetesWorkspaceFactory`
   (and `KubernetesSandboxFactory` for single-repo sandboxes)
2. `SANDBOX_TYPE=docker` or `/var/run/docker.sock` exists → `DockerWorkspaceFactory`
   (mirrors the K8s shape: the `agent-loader` container exits, then one toolchain
   container per image, `agentsmith-sandbox-<slug>-<n>`, starts over one volume set —
   shared agent binary RO, work tree RW, a home volume per container; the volumes are
   removed with the workspace)
3. Otherwise → `InProcessWorkspaceFactory` (no container isolation — single-tenant
   developer machine; every toolchain runs on the host). The CLI always uses this backend.

`DOCKER_HOST` overrides the default socket URI when set.

> ⚠️ **Detection caveat**: `KUBERNETES_SERVICE_HOST` is set in *every* pod
> (including dev / debug pods). Operators in unusual environments should set
> `SANDBOX_TYPE` explicitly.

## Lifecycle

1. The run's scope is the repos an approved spec names, otherwise the project's; `ScopeRepos` does not narrow it.
2. For each repo the coordinator reads its contexts and resolves a toolchain image per
   context, in this order: `projects.<name>.sandbox.toolchain_image`,
   `projects.<name>.sandbox.images.<language>`, the context's `stack.image` (only if it
   passes `sandbox.allowed_registries`), a built-in per-language table, and a generic
   image with git and no toolchain. One log line names the link that decided.
3. Contexts that resolve to the same image share one container of the workspace, across
   repositories, sized to the largest resource envelope among them. The capacity footprint
   is the workspace pod: the sum of its containers' limits. The Kubernetes capacity probe
   counts each container at its limit for the request keys too, and as one unit of `pods`;
   the Docker probe counts each container against `max_concurrent_sandboxes`.
4. `IWorkspaceFactory.CreateAsync` creates the workspace and waits until every container is ready.
5. `CheckoutSource` clones each repository once into `/work/<repo>`. An image without git
   fails here with an error saying so. A local repository (`type: local`) whose sandbox holds
   no checkout is cloned the same way, from its `url`, else its `path`; a bind-mounted one is
   used as it is. `SetupRegistryAuth` then stages the project's private-feed credentials in
   every container (see [private package feeds](../../connect-your-stuff/repos-multi.md#private-package-feeds)).
6. Before a declared `verify` stage runs, its binary is looked up on the image's
   `PATH`; a missing one is a warning naming image, binary, stage and context.
7. Handlers push their Steps through the sandbox. A `run_command` without its own
   timeout gets `run_command_timeout_seconds` (default 300); a command may ask for
   more, up to `step_timeout_seconds` (default 900), which caps every step. A command
   killed at the cap is reported as timed out.
8. `await using` triggers `DisposeAsync` at pipeline end → a Shutdown step to every
   container + 10 s grace + one pod delete.

A server crash can leave sandboxes behind. On Kubernetes a corpse reaper deletes this
deployment's pods whose run is no longer live, on a timer and at admission; on Docker
the orphan reaper does the same for containers. Both select by an owner label, whose
value is derived from the Redis endpoint (or set with `SANDBOX_OWNER_ID`), so two
deployments sharing a host or namespace never touch each other's sandboxes.

## Read-only source sandboxes

A design conversation in the dashboard, and a project template a run reads, reach
repositories through read-only source sandboxes instead of run sandboxes. One is
created lazily on the first read, on a generic git-bearing image, and clones one branch
at one commit (or a named revision). Content reads (`ReadFile`, `ListFiles`, `Grep`,
`DirectoryTree`) are served. A process step is served only when the server itself built
it (the clone, a file search, an HTTP transfer); a model-authored command never reaches
a shell. Writes are refused everywhere.

A design conversation holds its source sandboxes between turns for `sandbox.hold_seconds`
(default 180, `0` holds nothing; per project `projects.<name>.sandbox.hold_seconds`;
`SANDBOX_HOLD_SECONDS` when the configuration store names none), so only the first
message pays for the spawn and clone. The reapers spare a held sandbox, and every
capacity check releases holds before it probes, so a hold never costs a run its slot.

A held sandbox may still go while a turn reads through it: it keeps the label of the turn
that spawned it, and past the window a reaper removes it. That frees capacity and is
intended. The turn notices through the agent's heartbeat, confirmed by the sandbox's own
exit state, removes what is left, opens one fresh sandbox and repeats the read, so the cost
is a clone rather than a step timeout per read. The fresh sandbox carries the live run's
label and the reapers spare it. If it cannot be opened, or a second one is lost in the same
turn, reads of that repository are refused at once for the rest of the turn with the reason,
and the next turn tries again. The dashboard's reading line shows the repository as reopening,
then ready or could not be opened. On an upload's container the reads are repeated and a command
is not: it answers that the container was replaced and earlier setup is gone.

## RBAC

The Server's `ServiceAccount` needs:

- `pods` — `create`, `delete`, `get`, `list`, `watch`
- `pods/log` — `get`
- `pods/status` — `get`

`pods/exec` is **not required**. See [`deploy/k8s/2-rbac.yaml`](https://github.com/codeably-ai/codeably/blob/main/deploy/k8s/2-rbac.yaml).

## Stream bounds

`StreamLimits.EventStreamMaxLength = 10_000` (Wire). Agent's `RedisEventChannel`
sends every `XADD` with `MAXLEN ~` so a single chatty step (`npm install`,
verbose builds) cannot balloon a stream past ~10500 events. Combined with
`DEL`-on-dispose this caps both per-step and per-pipeline Redis pressure.

## Known limitations

- **Mid-step cancellation** — pod-delete works as a hammer; there is no granular
  cancel of a running step.
- **`LocalSourceProvider` in Kubernetes** — throws `NotSupportedException` with an
  operator-facing message. The sandbox pod runs on a different node / filesystem, so
  a host-disk source is unreachable. Use a remote source provider instead.

See [sandbox-agent.md](./sandbox-agent.md) for the Agent-side view.
