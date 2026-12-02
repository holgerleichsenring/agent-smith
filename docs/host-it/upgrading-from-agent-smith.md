---
title: Upgrading from Agent Smith names
description: Every identifier that changed from agent smith to codeably, what still works under the old name, what you change in your installation and when the old names stop working.
---

# Upgrading from Agent Smith names

<p class="cb-lead">The product is codeably.ai. This page lists every name that changed in configuration files, environment variables, images, the CLI, markers and the browser, what still works under the old name and until when.</p>

Nothing breaks when you upgrade: every old name below is still read or still published. Where an old name is only a transition fallback, it ends with **the first release on or after 2027-03-01**. Until then the server, `database migrate`, the CLI and the dashboard container say on startup which old names they read, so the log tells you what is left to change.

## What you change

1. Rename the configuration file `agentsmith.yml` to `codeably.yml`. In Kubernetes that is the key of the ConfigMap mounted at `/app/config`; in Docker Compose the file in the directory you mount there. A migrate command with `--config /app/config/agentsmith.yml` keeps working while that file exists; the examples now leave `--config` out and find either name.
2. Rename every `AGENTSMITH_*` environment variable to `CODEABLY_*` (table below): in your `.env`, compose files, Kubernetes manifests and secrets.
3. Pull the images as `holgerleichsenring/codeably-*` (same tags) and download the CLI as `codeably-<platform>`.
4. On Azure DevOps, change the vote subscription's header to `X-Codeably-Change: review-vote`.
5. On your laptop, move `~/.agentsmith/` to `~/.codeably/` if you keep a CLI config or run store there.

Do all five before the first release on or after 2027-03-01.

## Configuration files and directories

| Old | New | Old name read until |
|---|---|---|
| `/app/config/agentsmith.yml` | `/app/config/codeably.yml` | 2027-03-01 |
| `config/agentsmith.yml` (CLI, working directory) | `config/codeably.yml` | 2027-03-01 |
| `.codeably/agentsmith.yml` (CLI, working directory) | `.codeably/codeably.yml` | 2027-03-01 |
| `~/.agentsmith/agentsmith.yml` | `~/.codeably/codeably.yml` | 2027-03-01 |
| `~/.agentsmith/runs.db` (CLI run store) | `~/.codeably/runs.db` | 2027-03-01 |
| `<workspace>.agentsmith.yml` (demo) | `<workspace>.codeably.yml` | 2027-03-01 |
| `config/agentsmith.example.yml` (this repository) | `config/codeably.example.yml` | renamed |
| `~/.agentsmith/copilot`, `~/.agentsmith/pkgcache` | `~/.codeably/copilot`, `~/.codeably/pkgcache` | caches, not read |

When both names exist, the new one is read and the startup line says the old one is ignored. `CONFIG_PATH`, when set, is used as given. The methodology directory `.agentsmith/` in a project repository is not read at all; init moves it to `.codeably/` (see [Upgrading](upgrading.md)).

## Environment variables

Each `CODEABLY_<NAME>` is read first; while it is unset or empty, `AGENTSMITH_<NAME>` is read instead, until 2027-03-01.

| Old | New |
|---|---|
| `AGENTSMITH_ADMIN_GRANT` | `CODEABLY_ADMIN_GRANT` |
| `AGENTSMITH_AUTH_AUTHORITY`, `_AUDIENCE`, `_ENFORCE`, `_ROLE_CLAIM`, `_GROUP_CLAIM`, `_NAME_CLAIM` | `CODEABLY_AUTH_AUTHORITY`, `_AUDIENCE`, `_ENFORCE`, `_ROLE_CLAIM`, `_GROUP_CLAIM`, `_NAME_CLAIM` |
| `AGENTSMITH_AUTH_CLIENT_ID`, `_SCOPES`, `_REDIRECT_PATH` (dashboard) | `CODEABLY_AUTH_CLIENT_ID`, `_SCOPES`, `_REDIRECT_PATH` |
| `AGENTSMITH_BACKEND_URL` (dashboard) | `CODEABLY_BACKEND_URL` |
| `AGENTSMITH_RUNTIME_SETTINGS_FILE`, `AGENTSMITH_ROUTES_MANIFEST_FILE` (dashboard) | `CODEABLY_RUNTIME_SETTINGS_FILE`, `CODEABLY_ROUTES_MANIFEST_FILE` |
| `AGENTSMITH_PERSISTENCE_PROVIDER`, `AGENTSMITH_PERSISTENCE_CONNECTION` | `CODEABLY_PERSISTENCE_PROVIDER`, `CODEABLY_PERSISTENCE_CONNECTION` |
| `AGENTSMITH_SECRET_MASTER_KEY` and its `_FILE`, `_PREVIOUS`, `_PREVIOUS_FILE`, `_WRAPPED`, `_WRAPPED_FILE`, `_WRAPPED_PREVIOUS`, `_WRAPPED_PREVIOUS_FILE` forms | `CODEABLY_SECRET_MASTER_KEY` and the same forms |
| `AGENTSMITH_SECRET_KEY_VAULT_KEY`, `_PREVIOUS` | `CODEABLY_SECRET_KEY_VAULT_KEY`, `_PREVIOUS` |
| `AGENTSMITH_UI_API_ENABLED`, `AGENTSMITH_DASHBOARD_ORIGIN` | `CODEABLY_UI_API_ENABLED`, `CODEABLY_DASHBOARD_ORIGIN` |
| `AGENTSMITH_TRACE`, `AGENTSMITH_VALIDATE_DI` | `CODEABLY_TRACE`, `CODEABLY_VALIDATE_DI` |
| `AGENTSMITH_CONFIG_DIR`, `AGENTSMITH_PROMPT_OVERRIDES`, `AGENTSMITH_SKILLS_REPOSITORY_URL`, `AGENTSMITH_SKILLS_DIR` | `CODEABLY_CONFIG_DIR`, `CODEABLY_PROMPT_OVERRIDES`, `CODEABLY_SKILLS_REPOSITORY_URL`, `CODEABLY_SKILLS_DIR` |
| `AGENTSMITH_WORKER_CLI`, `_CLI_ARGS`, `_CWD`, `_MODEL` | `CODEABLY_WORKER_CLI`, `_CLI_ARGS`, `_CWD`, `_MODEL` |
| `AGENTSMITH_SANDBOX_MAX_IDLE_CYCLES`, `AGENTSMITH_RUN_ID` (sandbox agent) | `CODEABLY_SANDBOX_MAX_IDLE_CYCLES`, `CODEABLY_RUN_ID` |
| `AGENTSMITH_BUILD_REVISION`, `AGENTSMITH_RELEASE_VERSION` (set by the images) | `CODEABLY_BUILD_REVISION`, `CODEABLY_RELEASE_VERSION` |
| `AGENTSMITH_VERSION` (compose example's image tag) | `CODEABLY_VERSION` |

## Images and CLI

Every image is published under both names, from one build with the same tags, until 2027-03-01. The Docker Hub namespace stays `holgerleichsenring`.

| Old | New |
|---|---|
| `agent-smith-server` | `codeably-server` |
| `agentsmith-dashboard` | `codeably-dashboard` |
| `agent-smith-cli` | `codeably-cli` |
| `agent-smith-sandbox-agent` | `codeably-sandbox-agent` |
| `agent-smith-sandbox-browser` | `codeably-sandbox-browser` |
| release file `agent-smith-<platform>` | `codeably-<platform>` |

The server still pulls the sandbox images under their old names until 2027-03-01: a pinned `agent_version` older than this release and a registry mirror hold only those. If you mirror images, mirror the `codeably-*` names before that date.

## Markers in tickets, pull requests, files and manifests

codeably now writes these under the new name and reads both forms **for good**, because tickets, pull requests and repository files are never migrated. Nothing to do.

| Old | New |
|---|---|
| `<!-- agentsmith:spec:begin/end -->` (ticket spec region) | `<!-- codeably:spec:begin/end -->` |
| `<!-- agentsmith:note:begin/end -->` (label note) | `<!-- codeably:note:begin/end -->` |
| `<!--agent-smith:open-questions-->` | `<!--codeably:open-questions-->` |
| `<!-- agentsmith:sibling-prs -->`, `pr-review:…`, `rework`, `handback`, `derived-spec`, `command` | `<!-- codeably:… -->` |
| `<!-- agent-smith:base-refresh -->` | `<!-- codeably:base-refresh -->` |
| `<!-- agentsmith:principles composed=… -->` in `principles.md` | `<!-- codeably:principles composed=… -->` |
| `# agent-smith: poc-build` (PoC build pipeline) | `# codeably: poc-build` |
| pod annotation `agent-smith.io/variables-checksum` | `codeably.ai/variables-checksum` (a PoC's pods restart once at its next deploy) |
| Azure DevOps header `X-AgentSmith-Change` | `X-Codeably-Change` (old one accepted until 2027-03-01) |

## Browser settings

The dashboard keeps language, sidebar, recent places and the other per-browser settings under `codeably.*` keys. A value still under its `agentsmith.*` key is copied over the first time it is read, until 2027-03-01.

## What keeps its name

- Redis keys (`agentsmith:*`) and token claims (`agentsmith_token_*`): renaming them would drop locks and invalidate issued tokens.
- Kubernetes namespaces, resource names and the PVC `agentsmith-persistence` in `deploy/`: applying renamed manifests would create new resources beside the old ones.
- The pod label `agent-smith.io/poc` (it sits in an immutable Deployment selector), Docker container labels `agent-smith.*` and the sandbox pod metadata `app=agentsmith-sandbox`, `agentsmith.io/job-ids`.
- The `agentsmith` user and `/var/lib/agentsmith`, `/tmp/agentsmith` inside the images.
- `config/agentsmith.schema.json`, so the `yaml-language-server` header in your file keeps working.
- `AGENTSMITH_SECRET_<HEX>__<NAME>` and `AGENTSMITH_MUSL_LIB` inside sandboxes: codeably sets them itself.
- The skills' own markers (`agentsmith:principles-core`, `-delta`, `-overlay`) and the .NET project names.
- Lifecycle labels, branch prefixes and comment headings: see [Upgrading](upgrading.md) for the `agent-smith:` and `agent-smith/` forms, which stay recognised.
