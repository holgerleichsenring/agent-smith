# Settings

Below the catalogs in the studio rail sit the global settings. Each setting is a typed form over a top level block of `codeably.yml`, and each one applies to every project unless a project overrides it.

The rail lists eight entries, in this order:

| Rail entry | What it holds |
|---|---|
| **Runs & limits** | Orchestrator, Primary provider, Limits, Pipeline cost cap, Queue, Deployment |
| **Workflow** | Dialogue, Spec review, Preconditions, Holds, Branch cleanup |
| **Sandbox** | its own page |
| **Series** | its own page |
| **Ticket limits** | its own page |
| **PoCs** | its own page |
| **Skills** | its own page |
| **Diagnostics** | Pipeline data flow, Trace |

A group page (Runs & limits, Workflow, Diagnostics) shows each member as a section with its own title, one-line description and form. A section's header counts how many of its values differ from the default ("3 changed"), and a section with changes opens by itself. **Show only changed values** hides the sections that are all defaults; a section with an unsaved edit always stays visible. An old link to a member's own page (`/config/settings/limits`, say) opens its group with that section open.

Settings save the same way the catalogs do: one **Save changes**, a row in the change feed, and a live pickup by the running server, except where a field says it applies after a restart. On a group page, Save writes every section with an unsaved edit. A value the server would refuse at run time (a negative round count, a series cap above 26) is refused on save instead, and the reason shows under the Save button.

## Runs & limits

How long a run may take, what it may spend and call, the queue it waits in and the image it runs.

### Orchestrator

`MaxRunWallTimeSeconds`, the ceiling on how long one run may take before it gets cancelled. It defaults to 1800, so a run that is still going after thirty minutes is stopped. Raise it for a codebase where a legitimate run genuinely takes longer, and lower it if you would rather find out early. A design turn in a conversation is not stopped by it: only its cost cap or a person ends one, and every model call it makes is bounded by the agent's network timeout instead.

### Primary provider

The agent used when a project doesn't name one.

### Limits

The ceilings on one agentic loop: tool calls, tokens, sub agents, concurrent skill calls. These stop a confused loop from grinding, and they apply per skill rather than per run.

### Pipeline cost cap

The money one. A default cap in USD and tokens, five tier caps (trivial, small, medium, large, xl) applied by the estimated size of the work, and optional per pipeline overrides. A run that hits its cap stops and says so. A tier you never edited keeps its built-in default ($1, $2, $8, $25 and $40), and the form shows that value marked as the default; editing one stores only that tier. [Pipeline cost cap](../reference/configuration/pipeline-cost-cap.md) has the token halves and how a tier is picked.

### Queue

Consumer backpressure, and how often the queue retries against Redis.

### Deployment

A single registry plus version for the sandbox agent image, used when the Sandbox page leaves its own unset. Left empty, the tag is derived from the running server's release, so there is nothing to bump on upgrade; set it only to pin a tag on purpose.

Private package feeds are not a setting: each project names its own, on the sandbox tab of the project drawer (`projects.<name>.registries`). See [The Config studio](config-studio.md#the-project-drawer).

## Workflow

The waits, re-checks and sweeps around a ticket's work.

### Dialogue

How long a run waits for you. **Hot-wait window** (`hot_wait_seconds`, 600) is how long a run holds its sandbox open expecting a fast answer before it checkpoints and parks. **Approval timeout** (`approval_timeout_seconds`, 259200, three days) is how long a parked run's question stays open; when it runs out, the default answer stored with the question applies.

The same block carries:

- **Dashboard address** (`dashboard_url`): your dashboard's address, so the ticket comment that asks a question links to the run's page. Without it the comment carries no link.
- **Admin assistant agent** (`admin_agent`): the configured agent the admin assistant runs on (Work it out > codeably, admins only). **Admin read limit** (`admin_read_limit`, 50 rows) and **Admin result size** (`admin_result_max_chars`, 40000) bound what one of its reads returns.
- **Mock size** (`mock_max_chars`, 90000) and the mock versions kept per spec (20) and per conversation (100): the HTML mocks a design conversation keeps.
- The series master's own budget and thread. **Series master budget** (`series_master_budget_usd`, 20) is what a series master's own judging may spend over one series; the tickets' runs have their own caps. Once no more than **Ask about the budget below** (`series_master_budget_ask_usd`, 2) is left, the series asks in its chat whether to raise the budget or stop. **Series master thread limit** (`series_master_thread_max_chars`, 60000) is the size past which the master writes notes on its decisions, open questions, acts and plan in place of its older beats, keeping the latest **Series master beats kept verbatim** (`series_master_thread_keep_turns`, 4) word for word.
- **Retry a failed series master after** (`series_status_minutes`, 15): after a master turn failed, its events wait this long before it is tried again.
- **Gather series events for** (`series_wake_settle_seconds`, 60): the master wakes once the oldest event has waited this long, so events that arrive together cost one turn. `0` wakes it at once. Your own messages reach it at once either way.
- **Take recommended answers by default** (`question_default_enabled`, on) and **Question default after** (`question_default_minutes`, 120). On, a series question that names a recommendation is taken after the minutes, so a choice nobody answers does not hold the series up. Off, every series question waits for your answer. A question without a recommendation always waits, and so do merge questions, the series budget question and anything only a person or the environment can act on. See [Series run](../how-it-works/series-run.md#questions).

### Spec review

No step of a run reviews a spec any more: a coding run builds the spec it has, `revise_spec` writes the master's own text without a review (a second opinion is a reviewer the master briefs itself), and a proposal in [Work it out](../how-it-works/work-it-out.md) is not reviewed after its turn. The `spec_review:` block holds one setting:

- Re-ground read budget, 24: the file reads that re-check the citations of the spec a run enters; past it a citation is left unchecked.

The block is `spec_review:` (`reground_read_budget`), and every run reads it fresh. An invalid value is refused at validation: saving it, importing a file with it, and the startup check all name the problem (`spec_review.reground_read_budget is 0; it must be 1 or more`). `design_turn`, `rounds`, `reviewers`, `max_concurrent`, `budget_share_percent`, `attack_look_floor` and `series_contract_max_chars` are retired: a file or a stored setting that still names one gets an advisory, and saving the settings page once clears a stored one.

### Preconditions

- **Recheck interval** (`preconditions.recheck_interval_seconds`, 300, at least 60): the seconds between two passes over the tickets stuck on a precondition. Each pass probes their repositories over the host API, which rate-limits.
- **Restart interrupted runs** (`preconditions.interrupted_restart_window_minutes`, 60): an attempt a stopped server left unfinished is retried once by itself if it ended at most this many minutes before the server started. `0` turns it off.

### Holds

**Report a wait to the admin after** (`holds.escalate_after_minutes`, 60): a ticket that has waited this long for the model, sandbox capacity or a restart is listed under System > Needs attention. `0` turns it off. See [Tickets](../reference/operations/dashboard.md#tickets).

### Branch cleanup

**Run branch cleanup** (`branch_cleanup.enabled`, on) and its **Interval** (`branch_cleanup.interval_seconds`, 86400): the sweep that deletes finished codeably branches of a project, and the seconds between two runs of it. Each run spends host API calls.

## Sandbox

The sandbox agent image (registry and version) plus two timeouts, `StepTimeoutSeconds` at 900 and `RunCommandTimeoutSeconds` at 300. The two are one rule: a `run_command` gets the command timeout when it asks for none, may ask for more, and is killed at the step cap. So the step cap is the ceiling a command may request, and raising it raises what a command may ask for; the command timeout can't be set above it. A repo whose test suite runs longer than five minutes needs the command timeout raised, and the symptom when you haven't is a command that reports it timed out at the same second every time.

Leave the agent version empty and the sandbox agent tag is derived from the release the running server is, so the two can't drift apart by being forgotten. Set it only to pin a different published tag on purpose (an air-gapped mirror carrying one release, say); a pin is reported as an advisory finding, never refused.

The image pin and the two timeouts are read from an instance built at startup, so they need the server restarted; each of those fields says so. The rest of the group applies without one:

- `MaxConcurrentSandboxes`: the Docker capacity probe reads it each time it decides whether a run fits. It counts toolchain containers, not runs: a run whose repos need two images takes two. The field is optional (the same key is `max_concurrent_sandboxes` in `codeably.yml`), and left empty it falls back to the `SANDBOX_MAX_CONCURRENT` environment variable, then to the built-in default of 2. `0` means unbounded. It bounds the **Docker** backend only: a Kubernetes installation bounds sandboxes through its namespace `ResourceQuota` and the in-process backend is unbounded. The full story is on the [capacity page](../reference/operations/capacity.md#where-the-concurrent-sandbox-bound-is-set).
- Sandbox hold (seconds): how long a design conversation keeps the source sandboxes it opened after a turn, so the next question doesn't pay for the clone again. Empty falls back to `SANDBOX_HOLD_SECONDS`, then 180; `0` holds nothing. A project can override it on its own sandbox tab.
- **Trusted image registries**: where a context's `stack.image` may come from (`allowed_registries` in `codeably.yml`). Each entry is a prefix of the image reference as Docker reads it, so an image with no registry host counts as `docker.io`: `sbtscala/` and `docker.io/sbtscala/` are the same entry, `docker.io/library/` is the Docker Hub official images (`node:22-bookworm`), and `docker.io/` alone trusts all of Docker Hub. With no entry the built-in default applies (`mcr.microsoft.com/`, `ghcr.io/` and `docker.io/library/`), and adding the first entry starts from those three as visible, removable rows, so naming one registry doesn't silently drop the others. **Allow new registries** (`allow_new_registries`) lets a ticket's code run add the registry of an image the list refuses, as a change attributed to that run and recorded in its decisions; a pull-request review or a security scan never adds one. Below it, **In force now** shows the boundary the next decision is judged against, as the server reads it, and says when the form has unsaved changes. A save applies to the next image decision. The boundary judges the `stack.image` a context declares, and a refused one falls back to the language default. An image you name yourself in a project's sandbox tab is your choice and passes as written, and so do the built-in fallbacks.

**Harden sandboxes** (`hardening_enabled` in `codeably.yml`, off by default) runs Docker and Kubernetes sandboxes as uid 1000 with no Linux capabilities and no privilege escalation. It needs a server restart. Before turning it on, find the projects whose prerequisites install system packages (`apt-get`, `npm install -g`): they fail until their sandbox tab turns on **run sandboxes as root**, which then shows a warning on each of their runs. [Kubernetes](../host-it/kubernetes.md#what-a-sandbox-pod-runs-as) has the details.

Every one of these except `MaxConcurrentSandboxes`, hardening and the registry boundary can be overridden per project in the project drawer's sandbox tab (see [The Config studio](config-studio.md#the-project-drawer)). Image pull secrets and what the hold does to capacity live with the rest of the sandbox model on [Sandbox architecture](../reference/concepts/sandbox-architecture.md), and the registry boundary from the cluster side on [Kubernetes](../host-it/kubernetes.md#which-registries-a-toolchain-image-may-come-from).

## Series

How big a ticket's series of specs may get, how much of it one attempt runs, and how far a chain of attempts may go on by itself:

- Max specs, 24: the most specs one ticket's series holds, between 1 and 26 (one member letter each).
- Specs per attempt, 8: the most specs one attempt runs. It can't exceed max specs, nor 18, the most one run's step guard holds.
- Seconds per spec, 0: the measured time of one whole spec block (build, review, verify, record). With a value, an attempt runs fewer specs when the blocks left don't fit the run's wall clock, keeping one block for the commit and PR. `0` means not measured, and specs per attempt alone decides. The server refuses a value where two blocks exceed the Orchestrator's run wall time.
- Budget (USD), 150: what one chain of attempts may spend before the next attempt is held for a person. `0` turns automatic continuation off, so no attempt starts by itself.
- Wall clock (hours of run time), 12: the summed run time of one chain before the next attempt is held. Time spent waiting between attempts doesn't count.
- Continue after a wall-time cancel, on: whether an attempt the wall clock cancelled after a finished spec goes on with the next attempt.
- Build note characters, 8000: how much of the earlier specs' build notes the next spec's master and premise check are shown. Past it the oldest notes are dropped first and named.

The block is `series:` (`max_specs`, `specs_per_attempt`, `seconds_per_spec`, `budget_usd`, `wall_clock_hours`, `continue_after_wall_time`, `build_note_max_chars`), read fresh by every run.

## Ticket limits

The waits and caps around a ticket's links and pull requests. Every value is at least 1.

- **Requires link deadline** (`tickets.requires_link_deadline_seconds`, 60): how long one filing waits for its tracker to show the requires links it wrote.
- **Dependents wake window** (`tickets.dependents_wake_window_hours`, 24) and **Dependents wake cap** (`tickets.dependents_wake_cap`, 50): how far back the recovery looks for landings whose waiting tickets it wakes again, and the most waiting tickets one recovery pass reads.
- **Re-read interval** (`tickets.pr_reread_interval_seconds`, 300), **Re-read staleness** (`tickets.pr_reread_stale_seconds`, 900), **Re-read open cap** (`tickets.pr_reread_open_cap`, 50) and **Re-read merged cap** (`tickets.pr_reread_merged_cap`, 50): the pass that re-reads pull-request records. It runs at the interval, names a record that has gone unchecked longer than the staleness, and names at most the open cap of open or unread records and the merged cap of merged records without a landing per pass.

## PoCs

PoCs are small apps people upload to have them hosted. The feature is off until you switch it on. While it's off there is no PoCs item in the sidebar and every PoC route answers 404. What a PoC is and what its owner sees is on [PoCs](../how-it-works/pocs.md), and the setup in order is on [Set up the PoC platform](../host-it/pocs-platform.md); this section is the settings.

- On: the switch. The other fields can be filled in while it's off.
- Project agent and project tracker: every person gets their own `poc-<person>` project, and a project needs an agent and a tracker to resolve. Both are required while PoCs are on.
- Targets: where PoCs go. One for now. Each names two repositories, each one exact repository (a catalog name or `connection/name`, no `*`): the source repo, which holds the PoCs' code and the build pipeline, and the GitOps repo (`gitops_repo`), which holds the Kubernetes template and one file per PoC that your Argo CD app-of-apps reads. The two may live on different hosts and connections; leave the GitOps repo empty and the source repo serves as both. codeably reads and writes the GitOps repo over git only (a sparse clone and a push, never the host's API), so its tokens need no API scope: the connection's token reads (GitLab `read_repository`), and the GitOps push token (`gitops_push_secret`, a secrets-catalog entry) pushes each PoC's file, its removal and Install's template (GitLab `write_repository` on that one project). Install checks the push token with a dry-run push before it writes anything. Leave the push token empty and the connection's token pushes too. The folders are relative: the root for PoC sources (`pocs`, a PoC lives in `<root>/<key>/`; an older one in `<root>/<project>/<key>/`) lies in the source repo, the deploy location (`deploy_root`) and the template path (`poc-template`) in the GitOps repo. Each PoC is one file `<deploy_root>/<poc>.yaml`; an empty deploy location is the GitOps repo's root, which the settings form proposes for a new target (a configuration without the key reads `deploy`). Folders of one repo may not lie inside each other, except that the code folder and the template path may lie inside the deploy location, since a PoC file sits directly in it; two targets are compared per repo, so two targets' deploy locations on one GitOps repo may neither be equal (two empty ones included) nor nest. Changing the deploy location of a target with PoCs leaves their files where they are. Two refs written differently for one repository are compared as two repositories, so write them the same way. Also the host pattern with one `{app}` (for example `{app}.poc.example.internal`; its `{app}` is a PoC's address), the lifetime in days (90), the reminder days before expiry (14, 7, 1) and how many live PoCs one person may hold (3; an admin isn't bound by it).

- Archive: what an uploaded ZIP is held to. The ZIP itself (25 MB), what it unpacks to (100 MB), how many files (2000), how many times its compressed size one file or the whole archive may unpack to (100, which stops a ZIP bomb), the longest path (240 characters, the most the store holds), one file (10 MB), binary files together (20 MB, a file with a NUL byte in its first 8000 bytes counts as binary, checked when the import runs) and the Dockerfile (64 KB). Every refusal names the value and the key it went over.
- Different-app question: an update asks "is this really the same PoC?" when more than 50 percent of the files differ and more than 100 of them do, or when the exposed port or the entrypoint changed. A new base image alone doesn't ask. Both numbers are fields.
- Code scan: every upload is scanned before anything is committed, so a blocked upload never reaches git. A secret pattern of severity high or critical blocks when its catalog confidence is at least the minimum confidence (8); a blocking secret can never be overruled. Below that confidence, generic assignments, placeholders such as `CHANGE_ME` and publishable keys are notes. A dependency vulnerability blocks when its CVSS score is 9.0 or more (no score is a note); one with no fixed version blocks too while "block criticals without a fix" is on (the default). A vulnerability block can be lifted by someone holding `pocs.overrule` with a reason. The dependency scan runs OSV-Scanner (by default `ghcr.io/google/osv-scanner:v2.2.4`, pinned by its digest; set the image only to run your own mirror, pinned by digest, a tag is refused) in a sandbox, so the server needs Kubernetes or Docker; it fetches its databases from `osv-vulnerabilities.storage.googleapis.com`, which the shipped egress allowlist names. Its time limit is 300 seconds.
- Uploads are kept 7 days (a field). A daily purge run on the installation then deletes every stored PoC upload older than that, so a blocked revision can no longer be overruled (the overrule says so, naming the days and the field); a PoC blocked before it ever deployed is set Not deployed by the next lifetime pass; Delete PoC frees its name and its slot.
- Container registry (each target, required): where PoC images live, `<login server>/<repository>/<poc>`. This is a container registry, not the package feeds under Registries. Login server (any registry host, optionally with `:<port>`, for example `pocregistry.azurecr.io`) and repository prefix (`pocs`). codeably holds no pull credential: the build pipeline's push job signs in (see Image build), and the target cluster pulls the images by itself, for example an AKS cluster whose kubelet identity has AcrPull on the registry, or a pull secret your template or cluster already provides. codeably trusts the digest the green pipeline's push job reports and never reads the registry. Push user and push password (a secrets-catalog entry) are needed when the source repo is on Azure DevOps, a blocking finding while PoCs are on: Install writes them into the pipeline. To rotate the password, save the new value in the catalog and run Install again. On GitHub and GitLab the fields are unused and hidden.
- Branches: each PoC's code is committed to its own branch of the source repo, `poc/<target>/<key>`, cut from the default branch at the PoC's first commit and never merged by codeably; the branch is stored with the PoC, and one created earlier keeps `poc/<target>/<project>/<key>`. The folder inside is `<root>/<key>/` (an older PoC's `<root>/<project>/<key>/`), so you may merge PoC branches into a branch of your own for an overview without conflicts. Every commit on a PoC branch also carries the build pipeline file as the default branch holds it, so a new Install reaches a PoC at its next upload. Deleting a PoC (by hand or by its lifetime) deletes its branch; a host that refuses (a protected branch, a branch moved since codeably's last commit) keeps it, the delete run says so and stays green, and a later PoC with the same key would commit onto that branch, which a key carrying the PoC's id rules out. A branch or ref named `poc` or `poc/<target>` blocks the PoC branches. Folders committed to the default branch before PoC branches existed stay there; delete them by hand.
- Image build (each target): the image is built, scanned and pushed by a pipeline of the source repo's host, never where codeably runs, on the PoC's branch at the commit codeably made. Install (in the target's section, `pocs.admin`, PoCs on) starts a run that writes the pipeline into the source repo's default branch once: `.github/workflows/poc-build.yml` on GitHub, `<root>/azure-pipelines.poc-build.yml` on Azure DevOps, `.gitlab-ci.yml` at the root on GitLab. The pipeline never touches the GitOps repo and needs no credential for it: after a green build codeably itself commits the rendered manifests to the GitOps repo with that repo's own connection. It refuses to overwrite such a file it did not write, and writes nothing when the file is already current. The pipeline's names and job timeouts are fixed (the `build` block is retired; a stored one loads with an advisory finding and a save drops it), and the Trivy image is written into the pipeline, so install again after changing it. The build section of a target shows Install and Check build setup, a read-only status of the saved target: the pipeline file (written by Install and equal to what Install writes now) and, on Azure DevOps, the pipeline and its push variables. Agent pool (`agent_pool`, optional): the jobs run on Microsoft-hosted `ubuntu-latest`; name a self-hosted pool when the registry only admits your network (an ACR firewall, say), and every job (build, scan and push) runs on it, so its agents need Docker. On GitHub the name is the jobs' `runs-on` runner label; GitLab keeps its shared runners. Install again after changing it; Check build setup flags a pipeline file that differs from what Install would write now. The pipeline has three jobs: build (the folder at the commit, no registry credential, the image saved as a gzip artifact kept one day), scan (Trivy, by default `aquasec/trivy:0.76.2` pinned by its digest, or your own mirror pinned by digest under the scan settings, on that artifact; a vulnerability blocks at CVSS 9.0 or more by any source's v3 score, Trivy's own severity label decides nothing; a secret blocks when Trivy rates it high or critical and its rule maps to a catalog pattern of at least the minimum confidence; a vulnerability overruled at the code stage is ignored here too), and push (it signs in to the registry and reports the pushed digest, which codeably records as the image). A build is followed every 15 seconds up to queue + build + scan + push minutes (3 + 12 + 5 + 3); that sum times 60, plus the code scan's time limit, the rollout deadline and the commit allowance, must stay below the PoC run wall time (see Rollout below), or loading refuses it. A scan report larger than 1024 KB fails the build naming the bound.
  - GitHub: the repo token needs `actions: write` and the `workflow` scope (it writes a workflow file), and the host must answer a workflow dispatch with the run it started (`return_run_details`; github.com does, an older GitHub Enterprise Server answers 204 and every build fails saying so). Create the environment `poc-push` with the secrets `POC_REGISTRY_USER` and `POC_REGISTRY_PASSWORD` (an ACR token with push on `<repository>/*`); when the environment limits deployment branches, allow `poc/*`. Artifacts count against your plan's storage.
  - Azure DevOps: nothing to set up in Azure DevOps. Install creates the pipeline `poc-build-<target>` from the YAML it wrote (or repoints it when it ran an older file codeably wrote; a pipeline of that name that runs another file or another repository, or two of them, are refused naming it), and writes the registry's push user and password into it as the secret definition variables `POC_REGISTRY_USER` and `POC_REGISTRY_PASSWORD`; only the push step maps them. A definition variable is the pipeline's, not one job's or branch's: any YAML run under this pipeline could map it, unlike a GitHub environment or a GitLab protected variable. codeably's Azure DevOps identity needs Build read & execute and Edit build pipeline on the project. The build fetches the commit with the job's own access token. When a first run waits for a permit (a new pipeline's first use of the agent pool, say), the build ends after the queue time saying so with the run's link: approve it there and deploy again. Artifacts follow the build's retention.
  - GitLab: the token needs `api`, the token's role must be allowed to set pipeline variables (a project restricting them answers 400/403), and the push variables `POC_REGISTRY_USER` and `POC_REGISTRY_PASSWORD` are protected and scoped to the environment `poc-push`, which only the push job declares. Protected variables reach only protected branches: protect `poc/*` (a wildcard) and allow codeably's identity to delete those branches, or a PoC delete keeps its branch. Build and push use a `docker:dind` service, so the runner needs `privileged = true` (gitlab.com's hosted runners have it). Self-managed GitLab limits artifacts to 100 MB by default; a larger image tar fails the build job with GitLab's words.
  - The pipeline runs uploaded Dockerfiles, code nobody reviewed. It runs on the host's own agents unless the target names an agent pool (`pocs.targets[].agent_pool`; on GitHub a runner label). A registry behind a firewall usually needs a self-hosted pool inside your network: make it a dedicated pool for PoCs, never the one that builds your production software, and run Install again after changing it. See [Build agents](../host-it/pocs-platform.md#build-agents).
- Old images: codeably deletes nothing in the registry. Schedule a purge there yourself. On ACR that is an ACR Task running `acr purge --filter '<repository>/.*:.*' --ago <N>d` (add `--untagged` to drop untagged manifests too), see Microsoft's [acr purge](https://learn.microsoft.com/azure/container-registry/container-registry-auto-purge) page. ACR's [retention policy](https://learn.microsoft.com/azure/container-registry/container-registry-retention-policy) deletes untagged manifests only, and every PoC image is tagged `<poc>:<sha>`, so it would delete nothing. Make `<N>` longer than the longest PoC lifetime including extensions: a shorter purge removes a running PoC's image, so the next pod restart fails to pull, or the image a rollback needs. Try it with `--dry-run` first.
- Secrets (each target): how a PoC's secret variables reach the cluster. The provider is Sealed Secrets (Bitnami), the one so far. Paste the controller's public certificate, which `kubeseal --fetch-cert` prints (it is public, so it is a plain field), or name an http or https URL where the controller serves it (for example `http://sealed-secrets.sealed-secrets.svc:8080/v1/cert.pem`, or its `/v1/cert.pem` on an internal host name), and press Fetch. Over http the certificate is still public, but anyone on the network path could swap it, and the PoCs would then be sealed to their key: check the fingerprint the form shows against `kubeseal --fetch-cert`; the form then shows the certificate's SHA-256 fingerprint, when it expires and how old it is. codeably seals every value in process to that certificate, the way `kubeseal` does, so plaintext never lands in git and only the controller in that cluster can open it. The seal scope (`scope`) decides what a sealed value is bound to: `strict` (the default) to the namespace `poc-<name>` and the secret `poc-secrets`; `namespace-wide` to the namespace `poc-<name>` under any secret name; `cluster-wide` to nothing, so anyone who may create a SealedSecret anywhere in the cluster can decrypt a value copied from the GitOps repo. A template that places `{sealed_variables}` needs `namespace-wide` or `cluster-wide`, because the chart names its SealedSecret itself (see [The app template](#the-app-template)); with `strict` every deploy is refused, naming the key. Changing the scope seals each PoC again at its next deploy. A PoC with a secret variable needs the certificate before it deploys; the deploy run refuses without it, naming the field. When the controller's key is renewed, paste the new certificate: each PoC is sealed again at its next deploy.
- PoC variables: entered on the import page (and later on the PoC). A secret variable is stored encrypted in the secret store under the PoC's own scope (never in the catalog, never shown again, not even to its owner), must be at least 6 characters so it can be masked, and is masked in every run of the PoC's `poc-<person>` project — no other project's run sees it. A plain variable has no minimum, is shown back, and is committed in plain text as the ConfigMap `poc-config`, so never put a secret there. Names are environment-variable names (`^[A-Z_][A-Z0-9_]*$`, at most 200 characters); both kinds reach the container as environment variables, and a change applies at the PoC's next deploy, restarting the pod. A PoC holds at most 64 variables of at most 4 KB each (both fields), because a Kubernetes Secret or ConfigMap holds at most 1 MiB. A secret variable needs a master key; writing one without it is refused.
- Source repo: a passed upload is one commit into the PoC's folder (`<root>/<key>/`) on the PoC's branch of the source repo (see Branches). The repo's token needs to create, push and delete `poc/*` branches; a host that refuses names its reason in the run.
- Gateway (each target, optional): the Gateway API Gateway, name (a DNS subdomain) and namespace (a DNS label), set together. Install writes them into the starter template's HTTPRoute; it needs them only when it writes the starter into an empty template folder, and refuses before writing anything when they are missing then. The ingress, auth, network, quota and container settings are retired: the template carries routing, auth, the NetworkPolicy, the quota and the resources (see [The app template](#the-app-template)).
- Template (each target): Check template fills the template the GitOps repo's default branch holds, for an example PoC (key `1-example`, shaped like a real `<id>-<slug>` key, in `poc-1-example`, port 8080, a fixed image digest, one plain and one secret variable), with the render a deploy uses, and shows the one file a deploy would write (`<deploy_root>/1-example.yaml`, the example's sealed secret included), then the same file for the example without any variable, and a checklist: the image and the host reach the output, replicas follow the PoC, the plain and the secret variables reach the container (each by `{variables}` or `{sealed_variables}`, by a Deployment `app`, or by a reference to `poc-config` or an optional `poc-secrets`), a placed `{sealed_variables}` has a scope other than `strict`, the variables checksum is placed, a Namespace `poc-1-example` is rendered, an Application `poc-1-example` (in `argo.project` when that is set) whenever Argo CD is set, because the rollout follow reads it, no file is skipped, and the address and registry are set. A `dns_names` warning appears when a rendered name that must start with a letter starts with a digit: a Service's `metadata.name`, an Application's helm `releaseName`, or the values `app.name`, `deployments[].name`, `nameOverride` and `fullnameOverride` (a hint over these fields only; take such names from `{namespace}`). Each item says what breaks when it does not hold. It never refuses: a template that cannot be read or filled shows that one sentence. Nothing is written.
- GitOps commit: how often one commit is written again when other commits moved the branch in between (3), and the most files the app template, or a PoC's old deploy folder that its next commit deletes, may hold (500); a folder with more is refused rather than cleaned up in one huge commit.
- Argo CD (each target, optional): the Argo CD a PoC run follows its rollout on, read-only. Your own app-of-apps Application deploys each PoC's file (see [PoC targets on Argo CD](#poc-targets-on-argo-cd)); codeably writes nothing to Argo CD. Without it, or while its URL or token is empty, no rollout is followed: the run ends after the GitOps commit, saying so, the PoC takes the state it committed and reads 'Deployed, not followed', and codeably checks the PoC's address instead (https, then http; an answer that confirms the app within `rollout.address_wait_seconds`, 180 s, makes it Live: a 2xx or 3xx, or a 401/403 on `/` where an auth proxy or the app refuses an anonymous caller; on the PoC's readiness path only a 2xx or 3xx. A 404, which a gateway answers for a host with no route, does not confirm, nor does an http redirect to https on the same host; an auth proxy that answers 401 for every host would still confirm. Without a confirming answer the PoC reads 'Deployed, not followed' and Live says not confirmed, never failed). When Argo CD answers 401 or 403 (a refused token, or an Application that does not exist), the run warns instead of failing and checks the address the same way; a Degraded or failed sync still fails.
  - URL: the Argo CD server, http or https to any host, because the role token is sent to it. Over plain http to a host outside the cluster the token travels unencrypted, and anyone on that network path can read and reuse it; Test connection says so in a line of its own. A self-signed https certificate is not skipped: use http on an internal host name, or a certificate the server trusts.
  - Role token: the secret holding the JWT of a role on the AppProject. The dashboard never shows it; Test connection reads its expiry on the server.
  - AppProject (optional): set it when the role token is scoped to one project; with it, a delete's follow sees the Application gone (404) instead of a refusal.
  - Warn before the token expires (14 days): a role token expires silently and every PoC run then fails; two weeks leaves time to mint and store a new one.
  - Test connection checks the values in the form, PoCs on or off: the values, the token's secret, the token's expiry (no expiry, the date, or a warning inside the warning days), the host, whether Argo CD takes the token, and, for plain http to a host outside the cluster, that the token travels unencrypted.
- Rollout: how a PoC run follows Argo CD after the GitOps commit. Argo CD is read every 10 seconds (1 to 60); each reading is one line on the run's Rollout page (sync, health, template image, checksum, generation, replicas). A rollout that isn't healthy after 600 seconds (at least 60) fails the run. The end margin (60 seconds, at least 30) is kept free at the end of the run, because the step must write its failure and the PoC state before the wall-time cancel and its 30-second kill grace land. The commit allowance (120 seconds, at least 0) is the time sealing and the GitOps commit get between the build and the follow.
- Lifetime: a PoC expires its target's lifetime days (90) after it was created. From the largest reminder day (14) before that, its owner sees a banner on the PoC's page and an "expires in N days" badge on its card; there is no mail yet, so seeing that banner is the reminder. The owner may extend the PoC twice (`max_owner_extensions`, at least 0), each extension adding 90 days (`extend_days`, at least 1) to the later of now and the expiry; past that only someone holding `pocs.admin` extends it, because a PoC is not a product. Every hour (`interval_seconds`, at least 300) a lifetime pass, idle while PoCs are off, looks at every PoC: an expired PoC that is deployed gets its deployment deleted, whether its owner saw a reminder or not. That is a Delete deployment run with an `expired` entry in the PoC's audit trail. The PoC stays, expired and not deployed, with its revisions, variables, name and address; nothing deletes a whole PoC automatically, not even one that never deployed. An expired PoC cannot be started, deployed again or given a new version until it is extended. A delete that failed before its commit is retried once a day.
- Title, address and technical name: a PoC has three names. Its **title** is what people call it: free text of at most 80 characters (`display.title_max_chars`, from 1 to 200), asked at import and editable on its page; two PoCs may share one. Its **address** is the subdomain it is reached at: a lower-case DNS label of at most 40 characters, unique on the target, asked at import (the form says at once whether it is free) and editable on its page; a change of a deployed PoC starts an apply run that commits its file with the new host, and the old address is free again at once. Its **technical name** is fixed when it is created, `<id>-<slug of the title>`, and names its branch, its namespace `poc-<technical name>`, its Argo CD Application, its file in the GitOps repo and its image; a PoC created before this keeps its old name as its technical name, so nothing of it moves.
- Picture: the owner (or someone holding `pocs.admin`) may give a PoC a picture on its page — a PNG, JPEG or WebP of at most 512 KB (`display.image_max_kb`, from 1 to 5120). Its card and page show it; without one they show an app icon. It is stored in codeably's database and read only by those who may read the PoC; Delete PoC removes it with the PoC.
- Readiness path length (256 characters, at least 1): the longest readiness path an owner may set on a PoC's detail page — a probe path, not a payload.
- PoC run wall time (2700 seconds): every PoC run is held to it, by both wall-time enforcers, instead of `orchestrator.max_run_wall_time_seconds`. Loading checks that it fits the slowest run: (queue + build + scan + push minutes) × 60 + `scan.timeout_seconds` + `rollout.deadline_seconds` + `rollout.commit_allowance_seconds` must stay below it. With the defaults that is (3 + 12 + 5 + 3) × 60 + 300 + 600 + 120 = 2400, below 2700. A target that goes over is a blocking finding naming the keys.

The block is `pocs:` (`enabled`, `project_agent`, `project_tracker`, `targets` with their `gitops_repo`, `registry`, `secrets`, `gateway` and `argo`, `archive`, `scan`, `variables`, `gitops`, `rollout`, `lifetime`, `run_wall_time_seconds`, `blocked_retention_days`, `readiness_path_max_chars`). A value the rules refuse is named on save, on import and at startup; a source or GitOps repo, agent, tracker or Argo CD token secret that doesn't exist is a startup finding naming the key. The registry keys `type`, `pull_user`, `pull_auth` and `pull_mode` the whole `build`, `ingress`, `auth`, `network`, `quota` and `container` blocks, and the Argo CD keys `namespace`, `destination_server`, `repo_url`, `install_application_set`, `application_set` and `generator_requeue_seconds` are retired: a configuration that still carries them loads, with an advisory finding, and a save drops them. A target saved before the registry block existed is refused until it has one.

Who sees what: `pocs.read` opens the PoCs area, `pocs.write` imports and acts on the PoCs you own or co-make, `pocs.overrule` lifts a scan block and `pocs.admin` acts on every PoC. The built-in `poc` role holds `pocs.read` and `pocs.write`; operators get `pocs.read`. Which PoCs you see is decided on each PoC: the ones you own or were added to as a co-maker; someone reading runs across the installation sees every PoC. A binding of a `poc-` project lets nobody into its PoCs. A blocked revision's page and its overrule both need `runs.read` in the PoC's project, so someone who overrules holds `pocs.overrule` and `runs.read` there (globally, for example the reader role, or as admin); without it the PoC answers like a foreign one.

A PoC's detail page starts its lifecycle acts, each a run in the PoC's `poc-` project that changes only the desired state on the PoC's row and commits it to the PoC's file: Stop (0 replicas, from ready or failed), Start (1 replica, from stopped), Roll back (to an earlier revision that rolled out healthy; codeably does not look the image up, so one your registry purge removed ends the rollback's rollout unhealthy at the deadline, and goes unnoticed on a target without `argo`), Apply (the current state again, with a new readiness path or TCP), Delete deployment and Delete PoC. Delete deployment removes the PoC's file and Argo CD prunes the app; the PoC stays Not deployed with its revisions, variables, history, name, address and expiry, and Deploy revision N again (a rollback, refused while the PoC is expired) brings it back with one replica. Delete PoC removes the file the same way, waits until Argo CD pruned the app, then deletes the PoC's secret values, its source branch, its uploads, picture, audit and revisions, and the PoC itself, which frees its name and host for a new PoC; registry images stay until your registry's retention removes them. Both are confirmed by typing the PoC's title, and both need the owner or `pocs.admin`, not a co-maker. A namespace may still be terminating for a moment after a delete, which Argo CD's self-heal retries. A variable changed on a deployed PoC is applied at once by an Apply run. Acting needs `pocs.write` and `runs.read` by a binding of the PoC's project (or `pocs.admin`).

### The app template

Each PoC is deployed from one app template in the GitOps repo. The target's Install writes the Gateway API starter once, into `<template_path>/app/`: one file, `poc.yaml`, holding a Namespace, a Deployment (hardened, requests 50m/128Mi and limits 500m/512Mi, ephemeral storage 256Mi, `envFrom` `poc-config` and an optional `poc-secrets`, the checksum annotation), a Service and an HTTPRoute (`app` for `{host}` whose `parentRefs` are the target's gateway). It writes them only while that folder is empty, so from then on they are yours to edit, or to replace by any YAML your cluster deploys: one Argo CD Application over your platform chart is enough, and it is what the rollout follow reads (see [PoC targets on Argo CD](#poc-targets-on-argo-cd)). The Gateway's listener must admit routes from `poc-*` namespaces (`allowedRoutes.namespaces`) and its hostname must cover the target's domain pattern. Resources, a NetworkPolicy, a ResourceQuota or an Ingress are written into the files themselves; codeably fills no setting into them any more.

Every GitOps commit of a PoC reads the template at the branch head, fills it and commits the result as ONE file, `<deploy_root>/<poc>.yaml`, straight onto the GitOps repo's default branch, with no pull request. The file's first line is codeably's header (`# codeably: the deployment of PoC <name>; …`), then every document of the filled template (the template's files in path order), the ConfigMap `poc-config` and the sealed secrets, written the same way every time: a commit that would change nothing commits nothing. codeably recognises its own file by that header and never overwrites or deletes a file at that path without it; a deploy into such a path fails naming the file. A PoC deployed before as a folder `<deploy_root>/<poc>/` moves at its next GitOps commit: the file is written and the old folder deleted in the same commit, when that folder's `configmap.yaml` is codeably's `poc-config`. Only `*.yaml` and `*.yml` files are filled; anything else is skipped and the step says so. A file may hold several documents, each one resource; each file must still read as YAML once filled. A template edit reaches each PoC at its next GitOps commit; codeably does not re-render every PoC when the template changes.

The template is filled, not checked. Hardening, the namespace a resource lands in, a NetworkPolicy and a ResourceQuota are the template's and the cluster's business (for example a namespace label `pod-security.kubernetes.io/enforce`); codeably refuses nothing for them.

Placeholders are plain text substitution, made before the file is read:

| Placeholder | Becomes |
|---|---|
| `{app}` | the PoC's technical name (its key): fixed at creation, `<id>-<slug of the title>` for a new PoC, the old name for one created before. It may start with a digit: fit for labels, file names and images, not for a name that must be a DNS-1035 label (a Service, a Helm release a chart names its Service after) |
| `{namespace}` | `poc-<technical name>`; starts with a letter, so take names that must be DNS-1035 labels from it |
| `{host}` | the target's `domain_pattern` with the PoC's **address** for its `{app}` |
| `{port}` | the port of the revision being deployed (a rollback renders that revision's port) |
| `{image}` | the image by digest, `<login server>/<repository>/<technical name>:<commit>@sha256:…` |
| `{replicas}` | the desired replica count: 1, or 0 for a stopped PoC |
| `{variables_checksum}` | a checksum of the PoC's variables; put it into a pod annotation so a variable change restarts the pods |
| `{variables}` | the PoC's plain variables as a YAML map, `{"NAME": "value", …}`, every key and value double-quoted; when it has none, a line `<key>: {variables}` is left out, anywhere else it is `{}` |
| `{sealed_variables}` | the PoC's secret variables as a YAML map of ciphertexts, each what `kubeseal --raw` prints for the target's scope; when it has none, a line `<key>: {sealed_variables}` is left out, anywhere else it is `{}` |

`{variables}` and `{sealed_variables}` stand only as a whole value, such as `configMap: {variables}` or a list item; quoting them (`"{variables}"`) is allowed. Inside a longer value or as a key they are refused, naming the file. For a PoC without plain (secret) variables, a key whose whole value is `{variables}` (`{sealed_variables}`), on a line of its own in a block mapping, is left out with its key, so a chart whose values schema rejects an empty map (`minProperties: 1`) still deploys; as a list item or inside a `{ }` map the placeholder renders `{}`. A parent whose only key was left out renders as `{}`, so give it another key. `{variables_checksum}` is never empty.

The default template double-quotes the string placeholders (`"{app}"`), so a PoC named `123` stays a string. Leave `{replicas}` and `{port}` unquoted where the field takes an integer.

codeably sets some fields itself, whatever the template says, when the template holds the resource. On a Deployment named `app`:

- `replicas`, as an integer.
- pod labels `app.kubernetes.io/name: app` and `agent-smith.io/poc: <name>` (the Service selector matches them).
- the Deployment's annotation `argocd.argoproj.io/sync-wave: "1"`. Everything else, the sealed secrets included, stays in wave 0, so they are applied and healthy before the pod starts.
- container `app`: the image by digest; a readiness probe, `httpGet` on the PoC's readiness path or `tcpSocket` on the port when it has none; `envFrom` the ConfigMap `poc-config` unless the template places `{variables}`, plus the Secret `poc-secrets` only when the PoC has a secret variable and the template does not place `{sealed_variables}`. The template's other `envFrom` items are kept after these; its own references to `poc-config` or `poc-secrets` are replaced. Proxy variables are the template's own.
- the pod annotation `codeably.ai/variables-checksum` (a Deployment rendered before 2026-12-02 carries `agent-smith.io/variables-checksum`, still read), so a variable change restarts the pod.

On an Ingress named `app`: the host on every rule; its class, annotations and TLS are the template's own. An HTTPRoute gets its host from `{host}`. A template without them is filled as it is.

The variables reach the container one of two ways, and the template decides, for the plain and the secret ones separately:

- **As objects codeably writes.** Without `{variables}`, codeably writes the ConfigMap `poc-config` in `poc-<name>` with one entry per plain variable, after the template's documents. Without `{sealed_variables}`, it writes the SealedSecret `poc-secrets` after that, when the PoC has a secret variable. Take them with `envFrom` on `poc-config` and an optional `poc-secrets` (a Deployment `app` gets that set for it).
- **As values your chart turns into objects.** A chart that cannot reference an existing ConfigMap or Secret takes the variables inside its values: `{variables}` places the plain ones, and codeably then writes no `poc-config`; `{sealed_variables}` places the secret ones as ciphertexts, and codeably then writes no `poc-secrets`. The chart creates a ConfigMap and a SealedSecret of its own and mounts them. The SealedSecret must carry the annotation of the target's scope, `sealedsecrets.bitnami.com/namespace-wide: "true"` or `sealedsecrets.bitnami.com/cluster-wide: "true"`, because the controller opens each value only under the scope it was sealed for; with `namespace-wide` it must land in `{namespace}`. See the chart example in [PoC targets on Argo CD](#poc-targets-on-argo-cd).

A template may not hold a ConfigMap `poc-config` or a SealedSecret `poc-secrets` of its own. An unchanged seal keeps the ciphertexts the PoC's file already holds, so a deploy with unchanged variables commits nothing. When a template edit moves `{sealed_variables}`, or switches between it and `poc-secrets`, while the seal is unchanged, that deploy fails once, saying so, and clears the seal fingerprint; the retry seals again.

When neither a Deployment `app` nor `{variables_checksum}` carries the checksum, a variable change does not restart the pods, and each deploy's outcome says so. This holds for a chart without pod annotations too: a changed `configMap` or `sealedSecret` value changes the chart's objects, but pods read `envFrom` only when they start, so they keep the old values until something else restarts them.

Quoting: every string value codeably writes (labels, annotations, ConfigMap data, env values) is double-quoted whenever it would otherwise read as a number, a boolean or null. A variable `DEBUG=true` or `PORT=8080` reaches the pod as a string.

Auth, TLS and network policy are the template's: put the annotations your ingress controller or Gateway implementation reads for forward auth, a `tls` block or a Gateway listener certificate, and a NetworkPolicy into the files. A target upgraded from the six-file Ingress template keeps its files, but codeably no longer sets the Ingress class, the auth annotations, TLS or the proxy variables at each commit: write them into the template before the next deploy (see [Upgrading](../host-it/upgrading.md)). What the cluster needs: Kubernetes 1.22 or later, the Gateway API (or the routing your template uses), and the Sealed Secrets controller.

### PoC targets on Argo CD

Argo CD deploys every PoC through an app-of-apps Application of yours that watches the deploy location: each `<poc>.yaml` there is one PoC. codeably commits a PoC's file, then only reads Argo CD until the live Deployment matches that commit. It never calls Argo CD's sync, rollback or delete, and writes nothing to Argo CD.

The app-of-apps, for example with the deploy location at the GitOps repo's root:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: pocs
  namespace: argocd
spec:
  project: default
  source:
    repoURL: https://git.example.internal/platform/poc-gitops.git
    targetRevision: main
    path: .
    directory:
      recurse: false
      include: "*.yaml"
  destination:
    server: https://kubernetes.default.svc
    namespace: argocd
  syncPolicy:
    automated: { prune: true, selfHeal: true }
    retry:
      limit: 5
      backoff: { duration: 10s, factor: 2, maxDuration: 3m }
```

Keep it non-recursive, so the template folder and anything else below the root are never applied, and include only `*.yaml`: codeably writes every PoC file with that extension, and a `.gitlab-ci.yml` or other `*.yml` at the root of a shared repository stays out. Any other `*.yaml` at the deploy location is applied too, so keep the location for PoC files (a separate GitOps repo, or a folder, keeps that simple). The retry lets a sync that ran before a namespace existed settle.

For a rollout follow per PoC, make the template ONE Argo CD Application named `poc-{app}` over your chart; the follow reads that Application. With the Gateway starter's plain manifests there is no such Application, so with Argo CD set every follow waits out its deadline, and Check template warns. An example over a Helm chart in git:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: poc-{app}
  namespace: argocd
  finalizers:
    - resources-finalizer.argocd.argoproj.io
spec:
  project: pocs
  source:
    repoURL: https://git.example.internal/platform/charts.git
    path: platform-chart
    targetRevision: main
    helm:
      valuesObject:
        app:
          name: "{namespace}"
        deployments:
          - name: web
            image: "{image}"
            replicas: {replicas}
            podAnnotations:
              codeably.ai/variables-checksum: "{variables_checksum}"
            envFrom:
              - configMapRef: { name: poc-config }
              - secretRef: { name: poc-secrets, optional: true }
            service:
              ports: [{port}]
        route:
          enabled: true
          hostname: "{host}"
          parentRefs:
            - name: shared-gateway
              namespace: gateway
  destination:
    server: https://kubernetes.default.svc
    namespace: "{namespace}"
  syncPolicy:
    automated: { prune: true, selfHeal: true }
    syncOptions: [CreateNamespace=true]
    retry:
      limit: 5
      backoff: { duration: 10s, factor: 2, maxDuration: 3m }
```

A platform chart that creates its own ConfigMap and SealedSecret per deployment, and cannot reference `poc-config` or `poc-secrets`, takes the variables as maps instead, here with the target's `secrets.scope` set to `namespace-wide`:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: Application
metadata:
  name: poc-{app}
  namespace: argocd
  finalizers:
    - resources-finalizer.argocd.argoproj.io
spec:
  project: pocs
  source:
    repoURL: https://git.example.internal/platform/charts.git
    path: platform-chart
    targetRevision: main
    helm:
      valuesObject:
        deployments:
          - name: web
            image: "{image}"
            replicas: {replicas}
            configMap: {variables}
            sealedSecret: {sealed_variables}
            sealedSecretAnnotations:
              sealedsecrets.bitnami.com/namespace-wide: "true"
  destination:
    server: https://kubernetes.default.svc
    namespace: "{namespace}"
  syncPolicy:
    automated: { prune: true, selfHeal: true }
    syncOptions: [CreateNamespace=true]
```

In the PoC's file this becomes, for example, `configMap: {"LOG_LEVEL": "debug"}` and `sealedSecret: {"API_KEY": "AgB…"}`, and there is no `poc-config` or `poc-secrets` beside the Application. Whether the chart sets the scope annotation from a value, as `sealedSecretAnnotations` here, or always writes it, it must match the target's scope. Such a chart has no pod annotations, so a variable-only change does not restart the pods (see [The app template](#the-app-template)).

The value names are your chart's; codeably only fills the placeholders. The ConfigMap `poc-config` and the sealed `poc-secrets` land in `poc-<name>` beside the Application, applied by the app-of-apps, so the namespace must exist before them: here `CreateNamespace` creates it on the Application's first sync and the retry settles the rest; a Namespace document in the template does it at once. The resources finalizer makes a delete prune what the Application deployed.

What Argo CD needs:

- A repository credential for the GitOps repo, for the app-of-apps, and one for each chart repository.
- An AppProject (`argo.project`) for the PoC Applications that allows what the template holds, for example namespaces `poc-*` as destinations and the kinds your chart renders, plus `SealedSecret` (`bitnami.com`) and `ConfigMap` for what the app-of-apps applies.
- A role whose policy allows `applications, get, <project>/*`, codeably's only call.

For example:

```yaml
apiVersion: argoproj.io/v1alpha1
kind: AppProject
metadata:
  name: pocs
  namespace: argocd
spec:
  sourceRepos:
    - https://git.example.internal/platform/charts.git
  destinations:
    - server: https://kubernetes.default.svc
      namespace: "poc-*"
  clusterResourceWhitelist:
    - group: ""
      kind: Namespace
  roles:
    - name: codeably
      policies:
        - p, proj:pocs:codeably, applications, get, pocs/*, allow
```

Mint the role's token and store it as an installation secret (the encrypted store), then name that secret in `argo.token_secret`:

```sh
argocd proj role create-token pocs codeably --expires-in 90d
```

A token created without `--expires-in` never expires. With it, the studio warns `token_warn_days` (14) before the expiry, and Test connection shows the date.

A template with an Ingress needs an ingress controller that publishes Ingress status (`status.loadBalancer.ingress`); with ingress-nginx that is the `--publish-service` flag (`controller.publishService.enabled` in its Helm chart). Without it Argo CD keeps every Ingress Progressing and no PoC ever settles.

Two targets on one Argo CD (`argo.url`) are a blocking load finding, because both would follow the Applications `poc-<name>`, and PoC names are unique only per target.

The follow reads the Application `poc-<name>` and the Deployments it lists (its `status.resources`), and settles on the one whose pod template runs the built image in any container, at the desired replicas, Synced and Healthy. The checksum is compared only when the render placed it.

## Skills

Where the skill catalog is resolved from. Every release ships with its catalog embedded, so there is nothing to pin here. It exists as an override for skills development and for air gapped mirrors.

## Diagnostics

What a run records about itself.

### Pipeline data flow

Whether the data flow gate warns or enforces.

### Trace

Whether a run records its conversation (every prompt as sent, every answer, every tool result as the model received it), not only its numbers. Off by default, because a traced run's record grows fast. The `CODEABLY_TRACE` environment variable, when it is set, wins over this switch in both directions, so a deployment that sets it in its manifest keeps what the manifest says. See [Recording what the model was told](../connect-your-stuff/ai-providers.md#recording-what-the-model-was-told).

## What the settings rail leaves out

`persistence:` is absent on purpose. It's bootstrap only, read from the file before the server can talk to a database, so making it editable in a UI backed by that database would be a circle. Change it in `codeably.yml` and restart.

`auth:` and `tool_runner:` are bootstrap as well: the token authority is wired before the database is reachable, and the scanners' runner is built at start. Both stay in the server's own `codeably.yml`. An import doesn't store them and says so, as it does for every other key of the file it doesn't keep.

`secrets:` is absent because it has its own catalog. The studio holds names, and values stay in the environment.
