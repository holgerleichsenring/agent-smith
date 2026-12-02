---
title: Upgrading
description: What each release from 0.236.0 on changes for the person who upgrades an installation, such as migrations, permissions, configuration keys and changed defaults.
---

# Upgrading

<p class="cb-lead">This page lists, per release, what an upgrade changes for you: database migrations, new permissions, new configuration keys and changed defaults. A release that isn't listed changed none of these.</p>

How you upgrade depends on where the server runs: see Updating on [Docker Compose](docker-compose.md#updating) and [Kubernetes](kubernetes.md#updating). Migrations are applied by `database migrate`: the migrate service in Docker Compose, or the init-container on Kubernetes. The server never migrates its own database on startup. Releases before 0.236.0 are not covered here; their notes, where there are any, are in the Updating sections linked above and in the [changelog](https://github.com/codeably-ai/codeably/blob/main/CHANGELOG.md).

## Unreleased

**Rename to codeably.** This release renames the product. In each project repository the `.agentsmith/` directory becomes `.codeably/`. New work gets `codeably/<ticket>` branches and the git identity `codeably <codeably@noreply.local>`, and new trackers get `codeably:<state>` labels. Posted comments, pull request texts, Slack, the CLI and the dashboard say codeably, and the texts that name a comment command name `/codeably`. codeably composes a ticket's branch from the ticket every time it reads it and never stores it, so work started before the upgrade can't continue after it. Upgrade with nothing in flight.

**Before you upgrade.**

- Every run has finished, and none is parked waiting for an answer.
- Every series has finished or been cancelled, and its integration pull request is merged.
- Every open pull request codeably opened is merged or closed.
- Every filed ticket has been started and delivered. If you can't finish one in time, re-file it after the upgrade.
- An init pull request that is still open is closed.

**The upgrade.** Besides its migrations, `database migrate` rewrites two things in the stored configuration:

- The data migration `2026-11-30-de1ed-name-pins` keeps every existing tracker's words. It writes `agent-smith:<state>` into the tracker's `label_names` for each lifecycle state it does not name, and `assignee_name: Agent Smith` into every Jira trigger that sets none. The studio shows the pin, and you can change it. A tracker added afterwards gets `codeably:<state>` and the Jira assignee `codeably`. A configuration file exported before the upgrade and imported afterwards brings its trackers back without the pin.
- A `coding_principles_path` under `.agentsmith/`, on a project or one of its pipelines, now points to the same path under `.codeably/`.

**After the upgrade.**

- Re-run init on every project and merge its pull request. Init moves `.agentsmith/` to `.codeably/` in a commit of its own inside that pull request. Until you merge it, codeably refuses every run on the project with "This repository still uses .agentsmith/ — re-run init to move it to .codeably/." The lines of `.gitattributes` and `.gitignore` that name the directory move with it.
- codeably refuses a repository that carries both `.agentsmith/` and `.codeably/`: keep one, delete the other, then re-run init.
- A `skills.version` override must be v5.50.0 or later, the first skills release that reads `.codeably/`. An older one is refused at startup.
- Demo repositories seeded before this release need init too.
- GitHub code scanning closes the open alerts and opens them again, once, because the SARIF tool name is now `codeably Security`.

The CLI, the `AGENTSMITH_*` variables, `agentsmith.yml`, `~/.agentsmith`, the image names and the hidden markers in tickets and pull requests now carry the codeably name too, and the old names keep working until the first release on or after 2027-03-01: see [Upgrading from Agent Smith names](upgrading-from-agent-smith.md) for every old and new name and what to change. The Kubernetes namespaces and resource names stay as they are. Ticket comments with the old `Agent Smith —` heading still count as codeably's own. `/agent-smith`, `/agentsmith` and `/as` keep working beside the new `/codeably`. codeably still recognises and cleans up branches named `agent-smith/`, and commits under the old git email still count as its own.

**Migrations.** One, applied by `database migrate` like any other:

| Migration | What it adds |
|---|---|
| `AddProjectSecrets` | `StoredSecrets.ProjectEntityId`, a foreign key to the project's config row, so a project's own secret values are deleted with the project. Existing rows keep it empty and read as before. |

**Permissions.** `secrets.read` and `secrets.write` now apply inside a project. A project binding whose role carries them can read and write that project's own secrets (`GET` and `PUT /api/projects/{name}/secrets`) without any global grant. The built-in `admin` role carries both, so an existing binding with the `admin` role gains them in its project when you upgrade. The same goes for a custom role you gave them to. The installation's secret routes (`/api/config/secrets`, `/api/config/secret-values` and the config export, import and changes) still need the global permission. See [Access control](../reference/security/access-control.md#project-bindings).

**Configuration.** A `sandbox.secrets.env` or `repo_env` value may now be `"${NAME}"` next to the existing `"secretName:key"`. The command then gets the stored secret `NAME` in its environment: the project's own value if the project has one, otherwise the installation's. A project's registry tokens (`registries[].token: "${NAME}"`) and its machine identity's `auth` also use the project's own value first. A project that stores no secrets resolves exactly as before. Shared entities such as trackers, connections and agents only ever use installation secrets.

**PoC registry without a credential.** codeably holds no registry credential for PoCs any more (2026-12-01-3515a). `pocs.targets[].registry` keeps `login_server` and `repository`; `type`, `pull_user`, `pull_auth` and `pull_mode` are retired: a configuration that still carries them loads with an advisory finding, and the next save drops them. The registry Test connection and its route `POST /api/config/pocs/registry/check` are gone. Before the next deploy of a target that used `pull_mode: pull_secret`, let its cluster pull from the registry by itself (for example AcrPull for the AKS kubelet identity): that deploy removes `poc-pull.sealed.yaml` and sets no `imagePullSecrets`. A PoC with a secret variable is sealed again once at its next deploy, which restarts its pod. A rollback is no longer refused when the registry purged its image; keep the purge longer than any PoC lifetime. The pull-only token in the secrets catalog is no longer read; delete it when nothing else uses it.

**PoC source and GitOps repositories, a branch per PoC.** A PoC target names a GitOps repository (`pocs.targets[].gitops_repo`, 2026-12-01-ebf3a) beside its source repository: the app template, the deploy folders and the ApplicationSet's generator use it, and the build pipeline never touches it. A target without it uses its source repository, as before. Each PoC's code is now committed to its own branch `poc/<target>/<project>/<poc>` of the source repository, cut from the default branch and never merged; the build runs on that branch, and a delete deletes it. Folders committed to the default branch before this release stay there; delete them by hand when you no longer want them. A revision committed but not built before the upgrade needs a new upload. On GitHub, an environment that limits deployment branches must allow `poc/*`; on GitLab, protect `poc/*` so the protected push variables reach those branches, and let codeably delete them. A ref named `poc` or `poc/<target>` in the source repository blocks the PoC branches. On Azure DevOps the build YAML moves from `<template_path>/azure-pipelines.poc-build.yml` to `<root>/azure-pipelines.poc-build.yml`; Install points the pipeline at it (see the next note), then delete the old file.

**PoC push credential in codeably, pipeline created by Install.** `pocs.targets[].build` is retired (2026-12-01-ebf3b): every stored target carries the block, so each shows an advisory finding until one save drops it. The pipeline's names and timings are fixed: on Azure DevOps the pipeline is `poc-build-<target>`, on GitHub and GitLab the environment is `poc-push` with `POC_REGISTRY_USER` and `POC_REGISTRY_PASSWORD`; a target that had renamed them must rename them in the host. For an Azure DevOps source repo, `registry.push_user` and `registry.push_password` (a secrets-catalog entry) are required while PoCs are on, a blocking finding until saved. Run Install once per Azure DevOps target: it creates `poc-build-<target>` (or repoints the pipeline it finds of that name when that runs an older file codeably wrote) and writes the push credential into it as secret variables; codeably's Azure DevOps identity needs Edit build pipeline on the project. Afterwards delete the Docker registry service connection, its permit and a pipeline you created as `poc-build` by hand. A PoC branch keeps its old pipeline file until its next upload. To rotate the push password, save the new value and run Install again. New route `POST /api/config/pocs/build/check` (`config.write` + `diagnostics.probe`).

**PoC template settings retired, Gateway API starter, Check template.** `pocs.targets[].ingress`, `auth`, `network` (with `egress_proxy`), `quota` and `container` are retired (2026-12-01-ebf3c): every stored target carries them, so each shows an advisory finding until one save drops them. Before upgrading, write into your template what codeably set at every commit, because those values never lived in the template files: the Ingress class (`spec.ingressClassName`), the auth annotations (`metadata.annotations`), TLS (the `cert-manager.io/cluster-issuer` annotation and `spec.tls` with `secretName: app-tls`) on the Ingress `app`, and `HTTP_PROXY`, `HTTPS_PROXY`, `NO_PROXY` and their lower-case forms on the container `app`. Otherwise the next GitOps commit of each PoC (a deploy, stop, start, variable change or lifetime pass) drops them: a PoC behind sign-in becomes reachable without it, and one behind the old NetworkPolicy loses outbound HTTP. Quota, container resources and the NetworkPolicy values are already in an installed template. Install's starter is now `namespace.yaml`, `deployment.yaml`, `service.yaml` and `httproute.yaml`; it needs the new `pocs.targets[].gateway.name` and `namespace` only when it writes into an empty folder. **Check template** (new route `POST /api/config/pocs/template/check`, `config.write` + `diagnostics.probe`) shows the template filled for an example PoC and what a deploy needs from it.

**One file per PoC, the ApplicationSet retired.** A PoC is now ONE file in the GitOps repo, `<deploy_root>/<poc>.yaml` (2026-12-01-f674): the filled template's documents, the ConfigMap `poc-config` and the sealed `poc-secrets`, after a header line codeably recognises its own file by. Your own app-of-apps Application over the deploy location deploys every such file; codeably no longer writes or reads an ApplicationSet. `deploy_root` may be empty (the GitOps repo's root); a stored target keeps its value, an absent key still reads `deploy`, and the settings form proposes empty for a new target. Each PoC moves at its next GitOps commit (a deploy, stop, start, rollback, a variable change, or the lifetime pass): the file is written and the old folder `<deploy_root>/<poc>/` deleted in the same commit, when that folder's `configmap.yaml` is codeably's `poc-config`. A file at a PoC's path that codeably did not write is never overwritten: that PoC's deploys fail naming it.

Before you upgrade, hand the PoCs over without a teardown, in this order:

1. Delete the target's ApplicationSet (by default `pocs-<target>`) and each Application it made, without cascading: `argocd appset delete pocs-<target> --cascade=false`, then `argocd app delete poc-<name> --cascade=false` for each PoC. With cascading, or with the Applications left behind, the resources finalizer prunes a PoC's namespace as soon as its folder is gone.
2. Create an app-of-apps Application over the deploy location: non-recursive, include `*.yaml`, automated prune and selfHeal, a retry policy. See [PoC targets on Argo CD](../configure-it/settings.md#poc-targets-on-argo-cd).
3. For a rollout follow, make the template one Argo CD Application named `poc-{app}` over your chart (example in the same section). The Gateway starter's plain manifests have none, so with `argo` set every follow waits out its deadline; Check template warns.
4. Upgrade, then deploy or apply each PoC once, or let its next act move it.

The keys `pocs.targets[].argo.namespace`, `destination_server`, `repo_url`, `install_application_set`, `application_set` and `generator_requeue_seconds` are retired: a stored target carries them, so each shows an advisory finding until one save drops them. `argo` keeps `url`, `token_secret`, `project` (optional) and `token_warn_days`. Two targets on one `argo.url` are now a blocking load finding: before, a different `namespace` and `destination_server` kept them apart. `pocs.gitops.max_folder_files` now bounds the app template and a PoC's old folder only. Install's starter is one file, `<template_path>/app/poc.yaml`, written only into an empty template folder; an installed four-file template keeps working.

**PoC variables as chart values, seal scope.** The app template may place `{variables}` and `{sealed_variables}` (2026-12-01-6f93): the PoC's plain variables and its secret variables' ciphertexts as YAML maps, for a chart that creates its own ConfigMap and SealedSecret. With `{variables}` codeably writes no ConfigMap `poc-config`, with `{sealed_variables}` no SealedSecret `poc-secrets`, and a Deployment `app` gets no reference to the one left out. New key `pocs.targets[].secrets.scope`: `strict` (the default, as before), `namespace-wide` or `cluster-wide`; `{sealed_variables}` needs one of the two wider scopes, and the chart's SealedSecret must carry the matching annotation. A target that stays on `strict` keeps its seal, so nothing is sealed again at the upgrade; changing the scope seals each PoC again at its next deploy, which restarts its pod. A Deployment `app` now keeps the template's own `envFrom` items besides `poc-config` and `poc-secrets` (before, they were replaced), so such a PoC's file changes once at its next commit. A template document SealedSecret `poc-secrets` is now refused, like a ConfigMap `poc-config`. A chart without pod annotations does not restart its pods on a variable-only change.

**PoC service URLs over http.** `pocs.targets[].argo.url` and `secrets.sealed_secrets_cert_url` accept http to any host, not only to a `*.svc` cluster service (reverses part of 2026-11-30-4b84d): codeably may run in another cluster and reach Argo CD on an internal host name over plain http when the clusters hold self-signed certificates. Over http to a host outside the cluster the role token travels unencrypted, and Test connection says so; over http a certificate could be swapped on the way, so compare its fingerprint. Another scheme or a relative URL is still refused. There is no option to skip TLS verification.

**PoCs on the repository's own branch, failed imports, pictures.** Every PoC step now works on the source and GitOps repositories' own default branch as the host reports it, never a connection's or catalog's configured `default_branch` (2026-12-01-b518a): a PoC source repo on a connection configured `develop` that holds only `main` no longer fails its source commit. When the host names no default branch, the fallback is `main`. A PoC whose run failed before anything was deployed now reads Failed instead of Importing, and its card and page say the run's sentence; any PoC whose last run failed says so (2026-12-01-b518b). The lifetime pass removes such a PoC, like a blocked one, once its upload is purged (`pocs.blocked_retention_days`), so it stops holding its owner's slot and name. A PoC may have a picture (2026-12-01-b518c): new key `pocs.display.image_max_kb` (512), new routes `GET`, `PUT` and `DELETE /api/pocs/{pocId}/image`, and a migration that adds the nullable column `Pocs.ImageSetId`; existing PoCs show an app icon. A PoC's name is no longer its identity (2026-12-01-b518d): it has a title (free text, `pocs.display.title_max_chars`, 80), an address (the subdomain, unique on the target) and a fixed technical name. A migration adds the columns `Pocs.Title` and `Pocs.Address`, both filled with the PoC's name; existing PoCs keep their name as their technical name, so their branch, namespace, file, image and Argo CD Application stay. New PoCs get the technical name `<id>-<slug of the title>`. In templates `{app}` is the technical name and `{host}` is made from the address. The import takes `title` and `address` instead of `name`; reload an open import page after the upgrade. New routes `GET /api/pocs/address-check` (`pocs.write`), `PUT /api/pocs/{pocId}/title` and `PUT /api/pocs/{pocId}/address`.

**Defaults.** The server now masks sandbox output lines and a failed command's last lines before they reach the live drawer and the run trail. Before, only the trace and model calls were masked.

## 0.236.1

- **Migrations:** none.
- **Permissions, configuration, defaults:** no change. The release fixes how a finished series shows its last question.

## 0.236.0

**Migrations.** Three, applied by `database migrate` like any other:

| Migration | What it adds |
|---|---|
| `AddPersonalAccessTokens` | the table for personal access tokens |
| `AddSpecDialogTranscriptRead` | the record of each time an admin reads someone's Work it out transcript |
| `AddRunCancelledBy` | who cancelled a run, shown beside the reason on the run page |

**Permissions.** `admin.repair` is new. It allows the admin repairs and configuration changes (`/api/admin/repairs`, `/api/admin/config-changes`). The built-in `admin` role holds it. A custom role holds it only once you add it. It is global only, so a project binding can't grant it. See [Access control](../reference/security/access-control.md).

**Configuration.** `role_mapping.personal_token_max_days` (90) sets the longest lifetime of a personal access token. It is edited in the Access studio's **Tokens** pane. Creating a token needs the secret store's master key (`AGENTSMITH_SECRET_MASTER_KEY`), because the server keeps only a keyed hash of each token. See [Personal access tokens](../reference/security/access-control.md#personal-access-tokens).

**New endpoints.** The server speaks MCP at `/api/mcp` for operators and at `/api/mcp/admin` for admins. The admin endpoint needs `admin.assistant`, and its repairs need `admin.repair`. Both are under `/api`, which the ingress already routes to the server, so nothing changes in the deployment. MCP OAuth discovery needs an authority and `dialogue.dashboard_url`; without them, use a personal access token. See [Connect an agent over MCP](../connect-your-stuff/mcp.md).

**Defaults.** No changed default.
