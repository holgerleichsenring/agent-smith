# Repos: multi-repo

One product, multiple repos. One ticket, one run, multiple pull requests. This is what made us build codeably the way it is — most real products we've worked on span two or three repos and a "fix the auth flow" ticket touches all of them.

## What multi-repo means here

A multi-repo project is one entry under `projects:` with more than one repo in its `repos:` list. When a ticket targeted at that project comes in, codeably:

- Spawns **one workspace for the run**, with one toolchain container per image the repos need (a .NET repo gets a .NET SDK image, a Node repo a Node image). Repos that need the same image share one container; a repo whose contexts need different toolchains adds a container per toolchain.
- Clones each repo once into the shared `/work`, side by side at `/work/<repo>`, so a script in one repo can reach `../OtherRepo`.
- Cuts a branch named `agent-smith/{ticket}` in every repo so reviewers see the same branch name across all sibling PRs.
- Works from **one specification and one agent conversation** across the whole set. The file-tool calls dispatch by path prefix — `TodoList.Api/src/Auth.cs` ends up in the api repo, `TodoList.Web/src/auth/login.ts` in the web repo, each in the container that runs its image.
- Opens **one pull request per repo**, all cross-linked.
- Sets the ticket back to resolved with every PR URL in the comment.

## In the studio

Configuration for a server lives in the database and you edit it in the dashboard: open **Settings** from the profile menu (or go to `/config`) and work down the catalogs. The order matters, because each entry references the one before it: **Secrets** (each named exactly like the environment variable that holds its value, or given a stored value; see [which variable a secret reads](../configure-it/secrets.md#which-variable-a-secret-reads)), then **Agents**, then **Repositories**, then a **Tracker**, then a **Project** that wires them together. References are picked from dropdowns, so a project can't point at something that doesn't exist, and the drawer keeps **Create** disabled until every reference resolves.

For several repos, tick them all on the project drawer's **repos** tab. If they live under one org, group or Azure DevOps project, add a **Connection** instead and let the project pull repos from that scope. Pick the connection and the drawer lists what discovery found there, with a filter box and a count of how many matched. Tick individual repos, or type a wildcard like `TodoList.*` into the filter and add it as a rule: the rule shows how many repos it matches right now, and repos it covers show as covered instead of offering a second pick. A rule means a new sibling repo doesn't need a new catalog entry. Above the list the drawer shows the connection's last successful discovery with its repo count, the last failed attempt with its reason, and **Refresh now**; the **Repositories** page shows the same per connection.

The full tour is on [The Config studio](../configure-it/config-studio.md); what follows is the same wiring written as YAML, which is what the CLI reads directly and what `agent-smith config import` takes.

## The same thing as YAML


<!-- x-release-please-start-version -->
```yaml
# yaml-language-server: $schema=https://raw.githubusercontent.com/holgerleichsenring/agent-smith/main/config/agentsmith.schema.json

deployment:
  registry: holgerleichsenring
  version: 0.236.0

agents:
  azure-openai-default:
    type: azure_openai
    endpoint: https://oai-acme-dev.openai.azure.com
    api_version: 2025-01-01-preview
    cache: { is_enabled: true, strategy: automatic }
    models:
      scout:   { model: gpt-4.1-mini, deployment: gpt-4o-mini-deployment, max_tokens: 4096 }
      primary: { model: gpt-4.1,      deployment: gpt4-1-deployment,     max_tokens: 8192 }
      planning:      { model: gpt-4.1,      deployment: gpt4-1-deployment,     max_tokens: 4096 }
      summarization: { model: gpt-4.1-mini, deployment: gpt-4o-mini-deployment, max_tokens: 2048 }

connections:
  acme:
    type: azure_devops
    organization: acme-org             # azure_devops connections need organization + project
    project: Platform
    auth: azure_devops_token

trackers:
  acme-platform:
    type: azure_devops
    url: https://dev.azure.com/acme-org
    organization: acme-org
    project: Platform
    auth: azure_devops_token
    open_states: [New, Active]
    done_status: Resolved
    pipeline_from_label:
      agent-smith:bug:                code
      agent-smith:feature:            code

projects:
  azuredevops-todolist:
    agent: azure-openai-default
    tracker: acme-platform
    repos:
      - acme/TodoList.*                # discovered under the connection via the provider API
      - "!acme/TodoList.Legacy"        # exclusion glob
    resolution:
      tag: TodoList

secrets:
  azure_openai_api_key: ${AZURE_OPENAI_API_KEY}
  azure_devops_token:   ${AZURE_DEVOPS_TOKEN}
```
<!-- x-release-please-end -->

## How the parts wire

**`connections:`** is the catalog, and the recommended multi-repo shape. A connection holds host, org and auth exactly once, and repos are *discovered* under it via the provider API instead of being hand-listed. `azure_devops` connections need `organization` + `project`; `github` needs `owner`; `gitlab` needs `group` (a subgroup path such as `acme-org/team-platform` works too); `host` overrides the API host for GitHub Enterprise or self-managed GitLab.

On GitLab, a repo discovered under a group is named by its path relative to that group: a project in a subgroup is `team-platform/todolist-api`, one directly in the group keeps its short name. Two repos called `todolist-api` in different subgroups therefore stay two repos, and a wildcard matches against that relative path.

**`projects.azuredevops-todolist.repos:`** references discovered repos by glob: `acme/TodoList.*` pulls in every matching repo, and a `"!..."` entry excludes one from the match. An exact (non-glob) reference like `acme/TodoList.Api` resolves statically from the connection with no live discovery, which is why it also works offline and from the CLI. The wildcard is `*`. A list item may also be a mapping when one repo needs a setting of its own:

```yaml
    repos:
      - acme/TodoList.*
      - { repo: acme/TodoList.Web, default_branch: develop }
```

A branch set this way is a fallback. codeably reads each repository's own default branch from the platform and uses that; the configured `default_branch` (on the repo item, or on the connection) applies only when the platform has no answer, and `main` when neither does. When the configured value and the repository disagree, the run logs a warning naming both.

The classic top-level `repos:` catalog (one entry per repo, `type` + `url` + `auth`, referenced by key) stays available as the escape hatch for a single repo that isn't discoverable through a provider API — see [Repos: mono-repo](repos-mono.md) for that shape. A repo can appear in more than one project either way — handy if you have shared library repos.

**Path-prefix routing.** When the agent calls `read_file("TodoList.Api/src/Auth.cs")`, the framework parses the first path segment, finds that repo's sandbox, and forwards the read to its checkout at `/work/TodoList.Api`. Same logic for write, edit, find_files, grep_in_tree, etc. The run_command tool requires an explicit `repo` argument so there's no path-segment guessing.

**Per-repo bootstrap.** Each repo needs its own contexts, `.agentsmith/contexts/<name>/context.yaml` and `principles.md`, one directory per component, so codeably knows the toolchain and the rules for each. The `init-project` pipeline writes them into each repo and opens one bootstrap PR per repo, cross-linked. Run it once per project, for example with the **Initialize** button on the project card; it covers every repo in the project.

**`deployment`** is the optional registry + version pin for the sandbox-agent image, whose tag is otherwise derived from the running server's release. Skills need no block at all — they ship embedded in the release; a `skills:` block is only an override for skills development or air-gap mirrors (see [Skills catalog](../how-it-works/skills-catalog.md)).

## The run's workspace

A run gets one workspace, whatever the number of repos. There is no switch for it: it is the only layout.

### How it works

- **One place.** On Kubernetes the workspace is one pod; on Docker it is one volume set shared by the run's containers; in-process (the CLI) it is one directory on the host.
- **One container per toolchain image.** The run's contexts each resolve to an image (see [Toolchain images](#toolchain-images) below). Each distinct image gets one container. Repos whose contexts resolve to the same image share that container. Each container runs its own sandbox agent with its own job id and its own Redis credential. The containers share no process namespace.
- **One `/work`.** Every container mounts the same `/work`. Each repo is cloned once, to `/work/<repo>`. A command runs in its repo's directory unless it names another one.
- **A repo added mid-run.** When the master brings in a repo of the project that the run didn't start with (`ensure_repo_sandbox`), and its image is already in the workspace, the repo is cloned beside the others. If its image is missing, the workspace is restarted, because Kubernetes cannot add a container to a running pod. The restart waits for running steps to finish. It then pushes every repo's work to its branch, replaces the workspace with one that has the extra container, and clones every repo again at the commit it stood at. Feed credentials and the contexts' prerequisites are set up again. If a repo's work cannot be saved, the restart is refused and the workspace stays as it was. If something fails after the old workspace is gone, the run ends the way it ends when a sandbox vanishes. What git ignores (build output such as `obj/` and `node_modules`) is not carried over; the next build makes it again.

### When it matters

- A script or generator in one repo reads or writes a sibling: `../TodoList.Api/openapi.json`, a client generator that writes into `../TodoList.Web/src/api`. Both trees are on the same disk, so this works.
- A build in one repo restores packages that another repo of the project publishes to a private feed. Every command in the workspace gets the project's feed credentials, so that restore authenticates too.
- A repo needs two toolchains (a .NET backend and a Node frontend in one repo). It is still cloned once; the .NET container and the Node container work on the same tree.

### What you see

- On Kubernetes, one pod per run. Its containers are named `toolchain-0`, `toolchain-1`, …, one per image, beside the `agent-loader` init container. Read one container's log with `kubectl logs <pod> -c toolchain-1`. The pod's `agentsmith.io/job-ids` annotation lists every container's job id. See [Kubernetes](../host-it/kubernetes.md#sandbox-pods).
- On Docker, one container per image, named `agentsmith-sandbox-<slug>-<n>`, over one shared volume set that is removed with the workspace.
- The run's footprint is the workspace: the sum of its containers' limits, plus the browser pod when `sandbox.browser.enabled` is on. The server logs it before the run is admitted (`Footprint for <project>: 2 container(s), cpu …, memory …`). Kubernetes schedules the whole pod on one node, so a node must fit the sum.
- A single-repo sandbox (a read-only source scope of a design conversation, a probe) is still its own one-container pod and holds its tree at `/work`.

### Configure it

Everything below is per project, in YAML or on the project drawer's **sandbox** tab, except hardening, which is installation-wide.

#### Toolchain images

Each context gets a toolchain image automatically. When the defaults don't fit (an internal registry mirror, a newer SDK), pin per language:

```yaml
projects:
  azuredevops-todolist:
    sandbox:
      images:
        dotnet: my-mirror.azurecr.io/dotnet/sdk:9.0
        node:   my-mirror.azurecr.io/node:22
```

The image is picked in this order: a whole-project `sandbox.toolchain_image` wins outright, then the per-language `sandbox.images` map, then the `stack.image` a context declares in its `context.yaml` (only if it comes from a registry the installation trusts), then the built-in image for the language, then a generic image that has git and no language toolchain at all. The run log names which of these decided and why, and warns when a run lands on the generic image, because such a container can't build or test. Every image needs git, because each repo is cloned inside the workspace. Fewer distinct images means fewer containers: `toolchain_image` puts the whole project in one container.

#### Resources

Each container is sized on its own, then the pod is their sum:

- `projects.<name>.sandbox.resources` (cpu and memory requests and limits, all four or none) sizes every container of the project's runs, for every pipeline.
- Without it, a context's `stack.resources` sizes its container in the pipelines that build (`code`, `refresh-base` and the series check), clamped to the server's ceiling (2 CPU, 6Gi by default). Contexts that share an image share the container at the largest envelope among them.
- Otherwise those pipelines get the default (250m/1000m CPU, 1Gi/4Gi memory), and every other pipeline gets a light profile (100m/500m CPU, 256Mi/1Gi memory).

A container keeps the size it was created with. A repo that joins a container mid-run doesn't resize it; a workspace restart does.

#### Secrets for commands

`sandbox.secrets` mounts Kubernetes Secrets you own into the workspace; the value never passes through codeably. Two kinds of variables:

- `env` reaches every command of every repo in the run.
- `repo_env` reaches only the named repo's commands. Use it for a credential one repo must not hand to its siblings.

```yaml
projects:
  todolist:
    sandbox:
      secrets:
        env:
          FEED_TOKEN: "todolist-build:feed-token"     # secretName:key
        repo_env:
          todolist-api:
            DB_PASSWORD: "todolist-api:db-password"
```

`repo_env` needs sandbox agents of wire protocol 3; a workspace of a project that uses it refuses to start against an older agent image and names the image. It is a boundary for environment variables only: files under `secrets.files` and every repo's tree are readable by every command in the container. On the drawer the fields are **secret environment variables** and **secret variables for one repository**. Kubernetes only; Docker and in-process inject nothing and the preflight warns. Details: [Credentials inside the sandbox](../host-it/kubernetes.md#credentials-inside-the-sandbox).

#### Private package feeds

`projects.<name>.registries` lists the private feeds the project's runs sign in to (**private package feeds** on the sandbox tab):

```yaml
projects:
  todolist:
    registries:
      - host: pkgs.dev.azure.com
        username: any
        token: ${azure_feed_token}
```

After the checkout, codeably reads each repo's `nuget.config` and `.npmrc`, matches the declared sources against these hosts, and writes credentials into the user-level config of every container (`~/.nuget/NuGet/NuGet.Config`, `~/.npmrc`), never into a repo file. A feed config of another ecosystem gets its credentials through a model-assisted fallback. Every container gets every feed of the project, because a build in one repo may restore from a sibling's feed. Before a package command (`dotnet`, `nuget`, `msbuild`, `npm`, `npx`, `pnpm`, `yarn`, `make` or a `.sh` script) and before each declared `verify` stage, the NuGet and npm feeds are staged again, so a source the run added since the checkout gets its credential too. A failed re-stage is logged and the command runs anyway.

Feeds are staged in the `code`, `spec-derive`, `refresh-base`, series check, `security-scan` and `api-security-scan` pipelines, and in a design conversation's work clone. The top-level `registries:` key is retired: `database migrate` copied a stored list into every project that had none, and a file that still has one gets an advisory finding.

This is about package feeds. Where a toolchain image may come from is the installation's trusted image registries (`sandbox.allowed_registries`, see [Kubernetes](../host-it/kubernetes.md#which-registries-a-toolchain-image-may-come-from)), and pulling one from a private container registry is `sandbox.image_pull_secrets`.

#### Hardening

`sandbox.hardening_enabled` runs the agent loader and every toolchain container as uid 1000 with no capabilities; each toolchain container gets its own writable home. A project that installs system packages in its prerequisites opts back with `sandbox.run_as_root`. See [What a sandbox pod runs as](../host-it/kubernetes.md#what-a-sandbox-pod-runs-as).

#### What your namespace must allow

- A `LimitRange` with a per-**Pod** `max` must fit the sum of a run's toolchain containers, or the pod is refused at admission. A per-**Container** `max` must fit the largest container.
- A `ResourceQuota` must fit the whole workspace at once. The capacity probe queues a run that doesn't fit instead of starting it; see [Capacity quota](../host-it/kubernetes.md#capacity-quota-count-requests-not-limits) for how it counts.
- A run that needs many images makes a large pod. Give it fewer images (`toolchain_image`) or smaller containers (`sandbox.resources`) when a node can't hold it; a pod too large for any node stays Pending until the readiness wait runs out, and the error names the pod's last state and leaves the pod in place for `kubectl describe pod`.

The pod spec, the backends and the lifecycle are on [Sandbox architecture](../reference/concepts/sandbox-architecture.md).

## Branch coherence

Every repo in the run uses the same branch name: `agent-smith/{ticket}`. Reviewers see the same name across all sibling pull requests, which makes the multi-repo change set legible at a glance. If a repo had no actual changes after the agent run, the PR is skipped for that repo and the branch isn't pushed.

## What you get in the ticket comment

```
Resolved by Agent Smith (run 2026-05-22T14-03-11-9f2a).

Pull requests:
- TodoList.Api    https://dev.azure.com/.../pullrequest/4471
- TodoList.Worker https://dev.azure.com/.../pullrequest/4472
- TodoList.Web    https://dev.azure.com/.../pullrequest/4473
- TodoList.Docs   (no changes — skipped)

Cost: 1.40 USD. 47 tests passed across the changed repos.
```

## Next

- [Repos: mono-repo](repos-mono.md) — if you were here by mistake.
- [Methodology](../how-it-works/methodology.md) — what plan / review / verify do across repos.
- [Multi-repo, deeper](../how-it-works/multi-repo.md) — the conceptual deep-dive.
- [Trigger it](../trigger-it/webhooks.md) — wiring the tracker so the run starts on a ticket update.
