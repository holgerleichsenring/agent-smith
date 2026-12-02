---
title: Upgrading from Agent Smith names
description: The one-time checklist for moving an installation from the Agent Smith names to codeably, done together with the upgrade, and the names that stay as they are.
---

# Upgrading from Agent Smith names

<p class="cb-lead">The product is codeably.ai. codeably reads only its new names, so an installation changes every old name in one go, together with the upgrade. This page is that checklist.</p>

Nothing falls back to an old name and nothing warns about one: an old variable, file or header is simply not read. Go through the whole list before you start the new release.

## The checklist

1. **Images.** Pull every image from the GitHub Container Registry. Docker Hub gets no new versions; the `holgerleichsenring/*` images stay at their last version.

    | Old | New |
    |---|---|
    | `holgerleichsenring/agent-smith-server`, `holgerleichsenring/codeably-server` | `ghcr.io/codeably-ai/codeably-server` |
    | `holgerleichsenring/agentsmith-dashboard`, `holgerleichsenring/codeably-dashboard` | `ghcr.io/codeably-ai/codeably-dashboard` |
    | `holgerleichsenring/agent-smith-cli`, `holgerleichsenring/codeably-cli` | `ghcr.io/codeably-ai/codeably-cli` |
    | `holgerleichsenring/agent-smith-sandbox-agent` | `ghcr.io/codeably-ai/codeably-sandbox-agent` (the server pulls it) |
    | `holgerleichsenring/agent-smith-sandbox-browser` | `ghcr.io/codeably-ai/codeably-sandbox-browser` (the server pulls it) |
    | release file `agent-smith-<platform>` | `codeably-<platform>` |

    Change the image lines of your compose file or Kubernetes manifests. Upgrade to a release, not to a build of `main`: the server pulls the sandbox images at its own release's tag, and only a release publishes that tag.

2. **Sandbox registry setting.** Check the sandbox agent registry in the Settings studio, each project's sandbox section, and `deployment.registry` in a configuration file. Any `agent_registry` or `registry` that says `holgerleichsenring` becomes `ghcr.io/codeably-ai`, or is cleared so the default applies. The Settings studio may have stored `holgerleichsenring` even if nobody typed it. Left as it is, the server pulls `holgerleichsenring/codeably-sandbox-agent`, which does not exist.

3. **Registry mirror and firewall.** Let the server host, the cluster nodes and any registry mirror reach `ghcr.io`. If you mirror images, mirror the five `ghcr.io/codeably-ai/codeably-*` images. `ghcr.io/` is part of the built-in `sandbox.allowed_registries`; if you set your own list, keep `ghcr.io/codeably-ai/` in it.

4. **Configuration file.** Rename `agentsmith.yml` to `codeably.yml`. In Kubernetes that is the key of the ConfigMap mounted at `/app/config`; in Docker Compose it is the file in the directory you mount there. A migrate command with `--config /app/config/agentsmith.yml` must name the new file or leave `--config` out. `CONFIG_PATH`, when set, is used as given.

5. **Environment variables.** Rename every `AGENTSMITH_<NAME>` to `CODEABLY_<NAME>` in `.env`, compose files, Kubernetes manifests and secrets, and in `deploy/apply-k8s-secret.sh`'s input. An old name left behind is ignored. That matters most for these:

    | Old | New | If left behind |
    |---|---|---|
    | `AGENTSMITH_PERSISTENCE_PROVIDER`, `_CONNECTION` | `CODEABLY_PERSISTENCE_PROVIDER`, `_CONNECTION` | the server starts on the file's or the default database |
    | `AGENTSMITH_AUTH_ENFORCE`, `_AUTHORITY`, `_AUDIENCE` | `CODEABLY_AUTH_ENFORCE`, `_AUTHORITY`, `_AUDIENCE` | the API is not protected by sign-in |
    | `AGENTSMITH_SECRET_MASTER_KEY` and its `_FILE`, `_PREVIOUS`, `_WRAPPED` forms | `CODEABLY_SECRET_MASTER_KEY` and the same forms | stored secrets cannot be decrypted |
    | `AGENTSMITH_ADMIN_GRANT` | `CODEABLY_ADMIN_GRANT` | the grant does not apply |
    | `AGENTSMITH_BACKEND_URL`, `AGENTSMITH_AUTH_CLIENT_ID`, `_SCOPES`, `_REDIRECT_PATH` (dashboard) | `CODEABLY_BACKEND_URL`, `CODEABLY_AUTH_CLIENT_ID`, `_SCOPES`, `_REDIRECT_PATH` | the dashboard uses its defaults |

    The same applies to every other name: `_ROLE_CLAIM`, `_GROUP_CLAIM`, `_NAME_CLAIM`, `_SECRET_KEY_VAULT_KEY`, `_UI_API_ENABLED`, `_DASHBOARD_ORIGIN`, `_TRACE`, `_VALIDATE_DI`, `_CONFIG_DIR`, `_PROMPT_OVERRIDES`, `_SKILLS_REPOSITORY_URL`, `_SKILLS_DIR`, `_WORKER_CLI`, `_WORKER_CLI_ARGS`, `_WORKER_CWD`, `_WORKER_MODEL`, and `AGENTSMITH_VERSION` in the compose example, which is now `CODEABLY_VERSION`.

6. **Azure DevOps.** Change the reviewer-vote subscription's HTTP header to `X-Codeably-Change: review-vote`. A delivery that still sends `X-AgentSmith-Change` is ignored.

7. **CLI on your machine.** Move `~/.agentsmith/` to `~/.codeably/` if you keep a CLI config (`codeably.yml`) or the run store (`runs.db`) there. Rename a demo's `<workspace>.agentsmith.yml` to `<workspace>.codeably.yml`, or let the demo write a new one.

8. **Skills catalog.** From codeably-skills v5.51.0 a release carries `codeably-skills-<version>.tar.gz` and its `.sha256`, and that is the only file name the server and `codeably skills pull` download. A `skills.version` you pin must be v5.51.0 or later; an older one is refused at startup. A skills mirror behind `CODEABLY_SKILLS_REPOSITORY_URL` must serve the new file name. The catalog's principles markers say `codeably:principles-…` from the same release; codeably does not read them.

9. **Dashboard browser settings.** Nothing to do. The dashboard keeps language, sidebar, recent places and the other per-browser settings under `codeably.*` keys; a setting saved only under an `agentsmith.*` key is not read, so that browser starts with its defaults once.

## Markers in tickets, pull requests, files and manifests

codeably writes these under the new name and reads both forms for good, because they are data in tickets, pull requests, repositories and clusters that nobody migrates. Nothing to do.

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

Lifecycle labels, branch prefixes and comment headings in their `agent-smith:` and `agent-smith/` forms stay recognised too; see [Upgrading](upgrading.md).

## What keeps its name

- Redis keys (`agentsmith:*`) and token claims (`agentsmith_token_*`): renaming them would drop locks and invalidate issued tokens.
- Kubernetes namespaces, resource names and the PVC `agentsmith-persistence` in `deploy/`: applying renamed manifests would create new resources beside the old ones.
- The pod label `agent-smith.io/poc` (it sits in an immutable Deployment selector), Docker container labels `agent-smith.*` and the sandbox pod metadata `app=agentsmith-sandbox`, `agentsmith.io/job-ids`.
- The `agentsmith` user and `/var/lib/agentsmith`, `/tmp/agentsmith` inside the images.
- `config/agentsmith.schema.json`, so the `yaml-language-server` header in your file keeps working.
- The .NET project names.
