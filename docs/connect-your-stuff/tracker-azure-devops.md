# Tracker: Azure DevOps Boards

Use this when your tickets live in Azure DevOps work items and your repos are in Azure DevOps Git. The example here is the fictional `TodoList` product in the `Platform` project on `acme-org`.

## What you're wiring

Five things, in this order, because each one references the one before it:

1. **Secrets**, the env var names for your Azure DevOps PAT and your AI provider key.
2. **An agent**, which LLM and which model per role.
3. **Repositories**, the Azure DevOps Git repos the pipelines clone and push to.
4. **A tracker**, the (organization, project) pair whose work items you read and write back.
5. **A project**, the wiring: this agent, this tracker, these repos, and how a work item routes here.

## In the studio

Open the dashboard, switch the rail to **Configuration**, and work down the catalogs.

**Secrets.** New secret, name it `AZURE_DEVOPS_TOKEN`, exactly like the environment variable that holds the PAT: a secret created in the studio reads the variable of its own name ([which variable a secret reads](../configure-it/secrets.md#which-variable-a-secret-reads)). You're registering the *name*. The value comes from the environment of the server process (or your k8s Secret), or an admin stores it in the secret's drawer, encrypted ([Secrets](../configure-it/secrets.md)). Do the same for your provider key, as `AZURE_OPENAI_API_KEY`.

**Agents.** New agent, id `azure-openai-default`, provider `azure_openai`. Fill the endpoint and api version, pick the key secret from the dropdown, then add your deployments on the **Models** tab (a cheap one tiered `fast`, the good one `strong`) and pick one per activity on **Activities**: the good one for Coding, the cheap one for Quick lookups. A model the bundled price list knows is priced already; one it doesn't needs a price override, or the save is refused.

**Repositories.** One entry per repo: the clone URL, and `AZURE_DEVOPS_TOKEN` as the auth. If you'd rather not list them one by one, add a **Connection** instead (organization plus project plus auth), and a project can then pull repos from that scope by name or wildcard rule.

**Trackers.** New tracker, type `azure_devops`. The form switches to the Azure fields once you pick the type: organization, project, URL, auth secret. Then the workflow, which the tracker owns for every project routed to it:

- **Open states**, the work item states codeably treats as eligible. Anything else is ignored.
- **Done status**, where a finished run moves the ticket.
- **Failed status**, where a failed run parks it. Leave it empty and the status stays put.
- **Needs-clarification status**, where a ticket goes when the agent has questions it won't guess at.
- **Pipeline by label** and **Default pipeline**, which label runs which pipeline, and what a work item runs when no label matched. Both are picked from the pipelines that exist.
- **Work item kind by filing role**, which work-item type a ticket codeably files is created as (see below).

**Projects.** New project. Pick the agent and the tracker on the identity tab, the repos on the repos tab, and set the resolution strategy on the routing tab. For Azure DevOps that's `tag`, `area_path`, or `repo`. Tag is the common one: tag a work item `TodoList` and it routes to this project. **Create** stays disabled until every reference resolves, and once saved, the project card expands into a graph of what you've wired.

That's the whole wiring. Two environment variables and codeably can claim a work item and open a pull request end to end.

## The same thing as YAML

The CLI reads this shape directly, and a server takes it through `agent-smith config import`. It's also what **Export agentsmith.yml** gives you back.

<details>
<summary>The full config for the example above</summary>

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
    cache:
      is_enabled: true
      strategy: automatic
    retry:
      max_retries: 5
      initial_delay_ms: 4000
      backoff_multiplier: 2.0
      max_delay_ms: 60000
    models:
      scout:   { model: gpt-4.1-mini, deployment: gpt-4o-mini-deployment, max_tokens: 4096 }
      primary: { model: gpt-4.1,      deployment: gpt4-1-deployment,     max_tokens: 8192 }
      planning:      { model: gpt-4.1,      deployment: gpt4-1-deployment,     max_tokens: 4096 }
      summarization: { model: gpt-4.1-mini, deployment: gpt-4o-mini-deployment, max_tokens: 2048 }

repos:
  todolist-api:
    type: azure_devops
    url: https://dev.azure.com/acme-org/Platform/_git/TodoList.Api
    auth: azure_devops_token
  todolist-worker:
    type: azure_devops
    url: https://dev.azure.com/acme-org/Platform/_git/TodoList.Worker
    auth: azure_devops_token
  todolist-web:
    type: azure_devops
    url: https://dev.azure.com/acme-org/Platform/_git/TodoList.Web
    auth: azure_devops_token
  todolist-docs:
    type: azure_devops
    url: https://dev.azure.com/acme-org/Platform/_git/TodoList.Docs
    auth: azure_devops_token

trackers:
  acme-platform:
    type: azure_devops
    url: https://dev.azure.com/acme-org
    organization: acme-org
    project: Platform
    auth: azure_devops_token
    open_states:  [New, Active]
    done_status:  Resolved
    needs_clarification_status: Blocked
    pipeline_from_label:
      agent-smith:bug:                code
      agent-smith:feature:            code
      agent-smith:security-scan:      security-scan
      agent-smith:api-security-scan:  api-security-scan
    work_item_kinds:
      work: User Story     # an approved cut's one work ticket
      spec: User Story     # a single spec filed from a design conversation (key phase still accepted)
      bug: Bug
      chat: Task           # "create a ticket" from chat
    polling:
      enabled: true
      interval_seconds: 60

projects:
  azuredevops-todolist:
    agent: azure-openai-default
    tracker: acme-platform
    repos:
      - todolist-api
      - todolist-worker
      - todolist-web
      - todolist-docs
    resolution:
      tag: TodoList

secrets:
  azure_openai_api_key: ${AZURE_OPENAI_API_KEY}
  azure_devops_token:   ${AZURE_DEVOPS_TOKEN}
```
<!-- x-release-please-end -->

</details>

Because the tracker carries the workflow, a project routed to it only has to declare how tickets match it:

```yaml
projects:
  azuredevops-todolist:
    agent: azure-openai-default
    tracker: acme-platform
    repos: [todolist-api, todolist-worker, todolist-web, todolist-docs]
    resolution:
      tag: TodoList                    # or: area_path: AcmeMain/Platform
```

The rest of the workflow (`trigger_statuses`, which falls back to `open_states`, `pipeline_from_label`, `default_pipeline`, `comment_keyword`, `in_progress_status`) sits on the tracker too and holds for every project routed to it.

`work_item_kinds` maps the roles codeably files tickets under to your process's work-item types: `work` (the one work ticket an approved cut files), `spec` (a single spec filed from a design conversation; the key `phase` is still accepted), `bug` and `chat` (a ticket a chat request asked for). A role you don't map keeps the type it would have had anyway, and the filing states which type it used. Whatever type you pick, its workflow has to contain your lifecycle statuses (`done_status`, `failed_status`, `needs_clarification_status`); a work item whose type doesn't know them can't be moved, and the refusal names the type as the usual cause.

## Authentication

Generate a Personal Access Token in Azure DevOps with these scopes:

- **Code** — Read & Write (clone, push, open PRs).
- **Work Items** — Read & Write (read tickets, update status, add comments, add/remove labels).

Set it in the environment:

```bash
export AZURE_DEVOPS_TOKEN=...
```

The tracker, the connections and the repos read it through the secret their `auth` names (`azure_devops_token: ${AZURE_DEVOPS_TOKEN}`), for API calls and for clone and push alike, so a second organization gets a secret and a variable of its own. That pairing is the file's. A secret created in the studio reads the variable of its own name, which is why the studio walkthrough above names it `AZURE_DEVOPS_TOKEN`.

After a rotation, a value in the environment takes effect when the server restarts with the new variable; a value stored in the studio takes effect on its next use. The studio holds the *name* of the secret, so there's nothing else to change there.

### Acting under a machine identity

Without more, codeably pushes, opens pull requests and comments with this PAT, so Azure DevOps records every act under the person who owns it. Give the project a machine identity instead: a bot user's PAT, or a Microsoft Entra service principal that needs no person's account (`machine.azure_devops` with `tenant_id` and `client_id`; codeably then sends Entra tokens as Bearer). Repository acts and the tracker's writes (comments, tags, state moves) then go out under the machine, and codeably never approves its own pull request. Polling and the change sweep keep reading with the tracker's own `auth`. Set it on the project drawer's **machine identity** tab. Keys, permissions and the service-principal steps: [projects.machine](../reference/configuration/agentsmith-yml.md#projectsmachine).

## How tickets reach codeably

Three ways, pick one:

- **Webhook** (preferred). Azure DevOps posts to codeably on work-item updates. The server listens on port 8081; point the service hook at `POST /webhook` (Azure DevOps sends no platform header, so the platform is recognised from the payload's `publisherId` and `eventType` — on `/webhook` only). Verification is a Basic-auth header checked against the `AZDO_WEBHOOK_SECRET` environment variable on the server process — there is no secret key in the config. Set up in [Webhooks: Azure DevOps](../trigger-it/webhooks.md#azure-devops). Leave polling off on the tracker.
- **Polling**. codeably asks the tracker every `interval_seconds` what's new. Use this when you can't set up a webhook (NAT, on-prem tracker, fast iteration). Turn it on in the tracker's polling section and set the interval there; the running server picks the change up without a restart.
- **Manual CLI**. `agent-smith code --ticket 54 --project azuredevops-todolist` — explicit, useful for testing the config. See [Trigger from CLI](../trigger-it/cli.md).

## What gets written back to the ticket

The database is the system of record; the work-item status and labels are a best-effort projection of it.

When a run finishes:

- Status transitions to `done_status` (in the example, `Resolved`).
- A new comment with the PR URLs and the run id (e.g. `2026-05-22T14-03-11-9f2a`).
- The `agent-smith:done` label gets added; `agent-smith:in-progress` removed.
- PRs whose verification came back red are opened as **drafts**, so nothing unreviewed looks mergeable.

When a run fails:

- Status moves to `failed_status` if configured; otherwise it stays where it is.
- The `agent-smith:failed` label gets added.
- A new comment with the failed-step name and the error message.

The run lifecycle is carried as `agent-smith:*` tags. A board with its own vocabulary can rename them with a `label_names:` map on the tracker (keys `pending`, `enqueued`, `in-progress`, `done`, `failed`, `waiting`, `shortfall`, `approved-set`); tags written under an older name are still recognised.

When a ticket is too thin to act on (title-only, or the run needs a decision), codeably doesn't guess: it posts its open questions as a work-item comment and parks the ticket in the tracker's `needs_clarification_status`. Without one, a project whose pipeline can park gets a blocking startup finding and its trigger stays off until you set it. Answering the questions resumes the run — see [Spec dialogue](../how-it-works/spec-dialogue.md).

## Next

- [Repos: multi-repo](repos-multi.md) — wire all four TodoList repos as one project (the config above is already multi-repo; the page explains the model).
- [Webhooks: Azure DevOps](../trigger-it/webhooks.md#azure-devops) — the URL shape, the payload, secret verification.
- [AI providers](ai-providers.md) — if you want Claude or local Ollama instead of Azure OpenAI.
- [Host it](../host-it/docker-compose.md) — moving from a CLI smoke test to a real deployment.
