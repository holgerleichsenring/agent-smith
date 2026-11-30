# Connect your AI provider

codeably calls the AI provider directly from your infrastructure — no SaaS in between, no proxy. Pick the one you have an API key for (or run Ollama for fully local).

An agent is a provider, a catalog of the models it may call, and a pick from that catalog per role. It gets an id that projects reference. You can register several (a Claude one and a local Ollama one for cost sensitive runs, say) and pick per project.

Where you create it depends on how you run codeably. On a server it's the **Agents** catalog in the [Config studio](../configure-it/config-studio.md): New agent, pick the provider, and the form asks for exactly the fields that provider needs. The provider list comes from the server's own registry, so anything you can pick is something the runtime can actually construct.

For the CLI, and for `agent-smith config import`, the same thing is an entry under `agents:` in `agentsmith.yml`. Every block below is that YAML form. The drawer has four tabs, Models, Activities, Provider and Tuning; [The Config studio](../configure-it/config-studio.md#agents) walks through them.

## Model roles

codeably uses different models at different points in a run. Each agent block has a `models:` map with one entry per role:

| Role | What it does | Model size that makes sense |
|---|---|---|
| `scout` | Walks the codebase with tools, picks relevant files. High call volume. | Cheap. `gpt-4.1-mini`, `claude-haiku`, `gemini-flash`. |
| `primary` | Writes the code, reviews, makes the actual changes. | The good one. `gpt-4.1`, `claude-sonnet`, `gemini-pro`. |
| `planning` | The scope call: estimates the ticket's size and refuses what must not be done. | Usually same as `primary`. |
| `reasoning` | Judgement calls: accounting a delivery against its criteria, refuting scan findings, reviewing a spec diff, parsing a chat intent. Optional. | Same as `primary`. |
| `summarization` | Folds the older part of a long conversation into a summary (see [Context compaction](../reference/concepts/context-compaction.md)). | Cheap. `*-mini` / `*-haiku`. |
| `code_map_generation` | Drives the repository analyzer, which explores the repo with tools and writes the code map. Optional. | Cheap. |
| `context_generation` | Drives the two `init-project` rounds that read the repository through tools: discover its components, then write each `.agentsmith/contexts/<name>/context.yaml`. Optional. | The good one. Same as `primary`. |

No role has a built-in model. A role you leave out inherits:

- `primary` falls back to the agent's own `model` (and `deployment`).
- Every other role falls back to `primary`, output cap (`max_tokens`) included.
- `code_map_generation` falls back to `scout` first, then `primary`, so the repository sweep stays on the cheap model when you have named one.

So an agent needs only `model`; name a role under `models:` when you want it somewhere else, like a cheaper `scout`. A role left out of a Claude agent's `models:` block runs on its primary model, not on a cheaper Claude model; name `scout` and `summarization` when you want those on Haiku. The server's startup findings list, per agent, the roles that inherit.

A configuration imported or saved in the studio before this worked this way carries the old built-in Claude model names in its stored roles. For an agent of another provider the startup findings name those roles; clear them in the studio (an empty model) or remove them from the file, and they inherit again. Nothing rewrites them for you.

A run needs a provider `type` and a model, either as `model` or as `models.primary.model`. The run preflight refuses to start without them.

## API keys

Every provider reads its key from an environment variable. `api_key_secret` on the agent names that variable; without it each provider falls back to its usual one:

| `type` | Fallback variable |
|---|---|
| `claude` (alias `anthropic`) | `ANTHROPIC_API_KEY` |
| `openai` | `OPENAI_API_KEY`, but never with an `endpoint` (see [OpenAI-compatible servers](#openai-compatible-servers)) |
| `azure_openai` | `AZURE_OPENAI_API_KEY` |
| `gemini` (alias `google`) | `GEMINI_API_KEY`, then `GOOGLE_API_KEY` |
| `copilot` | `COPILOT_GITHUB_TOKEN`, then `GH_TOKEN`, then `GITHUB_TOKEN` |
| `ollama`, `external_worker` | none |

Two agents that name two different variables can use two different keys in one installation.

A key does not have to live in the environment. When the variable is empty, the server looks for a secret of the same name in the [Config studio](../configure-it/secrets.md#storing-a-value) and uses the value stored there. The match ignores case, so `api_key_secret: ANTHROPIC_API_KEY` finds a secret named `anthropic_api_key`. A variable that holds a value always wins. The same lookup serves the fallback variables in the table, the webhook secrets (`GITHUB_WEBHOOK_SECRET`, `GITLAB_WEBHOOK_TOKEN`, `AZDO_WEBHOOK_SECRET`), and the Slack and Teams credentials (`SLACK_BOT_TOKEN`, `SLACK_SIGNING_SECRET`, `TEAMS_APP_PASSWORD`).

## Anthropic Claude

Direct Anthropic API, with prompt caching on by default. Subscription OAuth tokens (`sk-ant-oat01-…`) work as the key too, which is handy if your Claude usage is subscription-funded rather than API-billed. Note the conservative default rate limits below.

```yaml
agents:
  default-claude:
    type: claude
    cache: { is_enabled: true, strategy: automatic }   # default, leave it on
    retry: { max_retries: 5, initial_delay_ms: 2000, backoff_multiplier: 2.0 }
    compaction: { is_enabled: true, keep_recent_iterations: 3 }
    models:
      scout:   { model: claude-haiku-4-5-20251001 }
      primary: { model: claude-sonnet-4-6 }
      planning:      { model: claude-sonnet-4-6 }
      summarization: { model: claude-haiku-4-5-20251001 }
```

Prompt caching marks the system prompt and the tool definitions, and on Claude it also marks the latest message, so the growing conversation history is read from cache on the next iteration instead of being paid for again. Setting `cache.is_enabled: false` sends no cache directive at all. The cached share is recorded per LLM call and visible in the dashboard's cost breakdown. A caching-enabled run showing 0% cached means the cache is dead; treat that as an alarm. See [Cost tracking](../reference/concepts/cost-tracking.md).

## Rate limits, retries and timeouts (all providers)

Three knobs on the agent block you'll want to know exist before they bite:

```yaml
agents:
  default-claude:
    # ...
    rate_limit:
      requests_per_minute: 50
      input_tokens_per_minute: 40000
    retry:
      max_retries: 5            # default 5
      initial_delay_ms: 2000    # default 2000
      backoff_multiplier: 2.0   # default 2.0
      max_delay_ms: 60000       # default 60000
    network_timeout_seconds: 300   # default; per-call timeout for OpenAI, Azure OpenAI, Ollama, Gemini and Copilot (a Copilot turn: per silence)
```

The framework rate-limits itself per model deployment (provider type, endpoint and the deployment on Azure, the model elsewhere), with one budget for requests and one for tokens per minute that every caller of the deployment shares: the master, its sub-agents, compaction and any other task. When `rate_limit` is unset, a default is picked from the agent type: 50 requests / 40k input tokens per minute for a Claude API key, 5 / 20k for a Claude subscription OAuth token, 60 / 60k for OpenAI, Azure OpenAI and Copilot. Set `rate_limit` to the deployment's real quota (on Azure, its TPM and RPM), in the YAML or on the agent's Provider tab in the dashboard. Each number may be left unset for the provider default; when several agents reach one deployment, the lowest number any of them sets applies. A change reaches the deployment when the next client for it is built (the next step or run), no restart. `agent-smith doctor` calls this out.

The budget counts what the provider counts. A call reserves an estimate (scaled by how far earlier estimates missed the provider's count) and is settled to the provider's own count when it answers. On Azure and OpenAI cached prompt tokens count in full; on Claude cache writes count in full, and cache reads, which Anthropic's limit doesn't count, count a tenth here as headroom. OpenAI counts the request's `max_tokens` at admission and keeps it, so the budget does too. Azure counts the tokens a call actually generated, so the budget settles an Azure call to its input plus its generated output, not to `max_tokens`. Azure and OpenAI also say on every response how much of the minute is left (`x-ratelimit-remaining-tokens`, `x-ratelimit-remaining-requests`), and the budget never believes more is left than that. The budget is per server process; the provider's remaining-quota headers are what a second replica's calls show up in. The dashboard's connection check shows each deployment's free quota in this process under Model quota.

When the provider still answers 429, the whole deployment pauses for the interval the server names: every caller waits, and the refused call is sent again when the interval has passed, for as long as the server keeps refusing. A 429 is not counted against `retry.max_retries`; cancelling the run or the run watchdog ends the wait. A `Retry-After` (or `retry-after-ms`) header is honoured up to 120 seconds per wait; a 429 without the header waits the backoff ladder, never less than 15 seconds. A 429 for a spent credit (`insufficient_quota`) is not waited for. A waiting run shows `Waiting N s for model quota on <deployment>` until its calls go on. A call that cannot fit a minute at all (what it reserves, its input plus `max_tokens` on OpenAI, is more than `input_tokens_per_minute`, or the provider asks for more than 120 seconds) is named once on the run and in the log with the numbers, and keeps waiting. A dropped connection, a 408 or a 5xx is retried within `retry.max_retries` on the plain ladder (`initial_delay_ms` times `backoff_multiplier` per attempt, up to `max_delay_ms`). Other 4xx errors are not retried; they cannot succeed on a second try.

### Runs at a time on one model

A rate limit shares one minute's quota between callers. It does not stop two runs from filling it together, each slowing the other. `max_concurrent_runs` bounds how many runs may use the agent's primary model deployment at once, across every server replica:

```yaml
agents:
  azure:
    type: azure_openai
    max_concurrent_runs: 1   # unset (the default): no limit; at least 1
```

In the studio it is **runs at a time on this model** on the agent's Provider tab; empty means no limit. A run takes its place with its first model call and holds it for the master and every sub-agent it starts, so a run never waits on itself. Another run waits until a place frees, and the longest waiter on that deployment gets it next. The run shows `Waiting for the model: <model> runs <n> at a time (agent.max_concurrent_runs)` while it waits, and the wait does not count against its wall time. When several agents reach one deployment, the lowest limit any of them sets applies. A change in the studio reaches a run that is already waiting.

Three pipelines take no place, so they never wait behind a coding run: a Work it out turn (`spec-dialog`), a series beat (`series-run`) and the series check (`series-verify`). Their calls still pass the rate limit, and a run a turn starts takes its own place. Every other pipeline counts.

## OpenAI

Direct OpenAI API. Supports the reasoning models (`o3`, `o4`, etc.) — set them under `primary` if you want them.

```yaml
agents:
  default-openai:
    type: openai
    retry: { max_retries: 5, initial_delay_ms: 2000, backoff_multiplier: 2.0 }
    models:
      scout:   { model: gpt-4.1-mini, max_tokens: 4096 }
      primary: { model: gpt-4.1,      max_tokens: 8192 }
      planning:      { model: gpt-4.1,      max_tokens: 4096 }
      summarization: { model: gpt-4.1-mini, max_tokens: 2048 }

```

### The Responses API and reasoning effort

An OpenAI or Azure OpenAI model is called on Chat Completions by default. A reasoning model that calls tools on the Responses API takes `api: responses` on its catalog entry, and optionally a `reasoning_effort`, sent to the provider as written (which values a model takes is the provider's word):

```yaml
agents:
  azure:
    type: azure_openai
    endpoint: https://my-resource.openai.azure.com/
    catalog:
      terra: { model: gpt-5.6, deployment: terra }
      sol:   { model: gpt-6-sol, deployment: sol, api: responses, reasoning_effort: medium }
    models:
      primary: { use: sol }
      scout:   { use: terra }
```

`api` is `chat_completions` (the default) or `responses`; any other value is refused by name. Both keys apply to `openai` and `azure_openai` only, and an entry on another provider that carries one is refused. On the Responses API the call is stateless and the model's reasoning is carried across its tool calls. The studio's model editor has both fields (**reasoning effort**). Reasoning tokens are recorded with each call. To compare two models on the same work, see [agents.catalog](../reference/configuration/agentsmith-yml.md#agentscatalog).

## OpenAI-compatible servers

vLLM, LM Studio, llama.cpp's server, LiteLLM and most internal gateways speak the OpenAI chat API. Point an `openai` agent at one with `endpoint`:

```yaml
agents:
  local-llm:
    type: openai
    endpoint: http://vllm.internal:8000/v1
    model: qwen2.5-coder-32b
    api_key_secret: LOCAL_LLM_KEY      # optional
    rate_limit:
      requests_per_minute: 60
      input_tokens_per_minute: 200000
    models:
      primary: { model: qwen2.5-coder-32b, context_window_tokens: 32768 }
    pricing:
      models:
        qwen2.5-coder-32b: { input_per_million: 0.0, output_per_million: 0.0 }
```

With an `endpoint`, the key comes only from the variable `api_key_secret` names. It never falls back to `OPENAI_API_KEY`, so an OpenAI key is not sent to someone else's host. If `api_key_secret` names a variable that is empty, the call fails and names the variable. With no `api_key_secret` at all, no real key is sent, which is what a server without authentication expects.

Three things are OpenAI's unless you say otherwise:

- `rate_limit` defaults to OpenAI's 60 requests and 60k input tokens per minute. Set your server's.
- `context_window_tokens` is unset, so nothing folds the history before the server refuses. State it per role.
- Prices come from the bundled public price list, which knows hosted models, not yours. A model it doesn't know is counted in tokens only, and a local model that shares a hosted name is charged the hosted rate. Add a `pricing` row, zero for a local model.

The endpoint belongs to the agent's provider. A role that runs on another provider through `provider_type` doesn't inherit it; give that role its own `endpoint`.

## Azure OpenAI

OpenAI through your Azure subscription. Same models, different routing. Per-model `deployment` names are required (those map to your Azure deployment slots).

```yaml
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
    pricing:
      models:
        gpt-4.1:      { input_per_million: 2.0,  output_per_million: 8.0,  cache_read_per_million: 0.50 }
        gpt-4.1-mini: { input_per_million: 0.40, output_per_million: 1.60, cache_read_per_million: 0.10 }

```

The `pricing` block is optional. Without it, dollar cost comes from the bundled price list, which knows these OpenAI models by name; the block overrides it where your Azure rate differs. A model neither knows is tracked in token counts only. See [Pricing](../reference/concepts/cost-tracking.md#pricing).

## Google Gemini

Direct Gemini API with a Google AI Studio key.

```yaml
agents:
  default-gemini:
    type: gemini
    models:
      scout:   { model: gemini-2.5-flash }
      primary: { model: gemini-2.5-pro }
      planning:      { model: gemini-2.5-pro }
      summarization: { model: gemini-2.5-flash }

```

## Ollama (local)

Local models running on your machine. No API key, no internet egress, no cloud cost.

```yaml
agents:
  local-ollama:
    type: ollama
    endpoint: http://localhost:11434   # the default
    models:
      scout:   { model: llama3.3:8b }
      primary: { model: llama3.3:70b }
      planning:      { model: llama3.3:70b }
      summarization: { model: llama3.3:8b }
```

No key needed, Ollama is unauthenticated by default. Bring up the Ollama daemon (`ollama serve`) and pull the models you reference (`ollama pull llama3.3:70b`). For Docker / k8s hosts, point `endpoint` at the Ollama service (e.g. `http://ollama.default.svc.cluster.local:11434`).

A 70B model on a 24GB GPU does the job. Smaller models (8B) work for scout / summarization but tend to produce shaky code on the primary role.

## GitHub Copilot

`type: copilot` answers model calls on a person's Copilot seat through the GitHub Copilot SDK, instead of a per-provider API key. It runs every role, the tool-bearing ones included: the Copilot runtime is told the tools by declaration only and hands each call back, so the tool loop, approvals and sandbox routing stay codeably's own.

```yaml
agents:
  copilot-seat:
    type: copilot
    model: gpt-5                        # every role inherits it
    api_key_secret: COPILOT_GITHUB_TOKEN
    pricing:
      models:
        gpt-5: { input_per_million: 0.0, output_per_million: 0.0 }
```

Three things differ from the providers above:

- The token has to belong to a person with a seat. Copilot rejects org-owned tokens, so two seats mean two agents naming two variables in `api_key_secret`.
- The Copilot runtime is not part of the default server image. Build the image with `--build-arg COPILOT_CLI_VERSION=<version>` (the version the bundled SDK expects) and it lands at the path `COPILOT_CLI_PATH` points to, `/opt/copilot/runtime/copilot-runtime`. Nothing downloads it at run time.
- A seat is billed in premium requests, not per token. The `pricing` rows are a proxy you declare; a flat-rate seat is honestly entered as zero, and the run's cost cap is then approximate for this agent. The provider's own premium-request meter goes into the run trace next to it.

The runtime's own context management and tool search are switched off, so compaction and cost accounting work as for any other provider. `agent-smith doctor` probes a Copilot agent with a real one-token call, which costs one premium request per run of the doctor.

## External worker (no provider key)

`type: external_worker` hands every model call to an agent CLI on the host instead of a provider API. The CLI gets the system prompt, the conversation and the tool schemas on stdin, answers with text or tool calls on stdout, and codeably executes the tools itself. The rest of the run is real: sandboxes, repos, gates, pull request. It exists to run a whole ticket end to end without a provider bill.

```yaml
agents:
  worker:
    type: external_worker
    model: sonnet                      # passed to the CLI as --model
    endpoint: /usr/local/bin/claude    # optional; default is `claude` on PATH
    network_timeout_seconds: 1800      # per-call wait
    worker_structured_result: true     # ask the CLI for its JSON result
```

Nothing falls into worker mode by accident: only an agent that declares this type uses it. `worker_structured_result` makes the CLI report the tokens it used; unset, it is on for the default `claude` binary and off for anything else, because an unknown binary handed an unknown flag exits non-zero. A Claude Code CLI (the default binary, or one with `worker_structured_result: true`) also runs without built-in tools, MCP servers or saved sessions, in its own empty directory under the temp directory. The reported figure is what each call records, so the run's cost shows the CLI's figure summed over its calls, and the run's `pipeline_cost_cap` counts it: a worker run over its cap stops like any other. The full wire format and the `AGENTSMITH_WORKER_CLI` overrides are in `WORKER-MODE.md` at the root of the [repository](https://github.com/holgerleichsenring/agent-smith).

## Picking models per project

You don't have to pick one provider for everything. Two patterns work:

**One agent per environment.** Cheap models for dev, good models for prod:

```yaml
agents:
  cheap-ollama:   { type: ollama, endpoint: http://localhost:11434, model: llama3.3:70b }
  premium-claude: { type: claude, model: claude-sonnet-4-6 }

projects:
  todolist-dev:    { agent: cheap-ollama,   tracker: acme-issues, repos: [todolist] }
  todolist-prod:   { agent: premium-claude, tracker: acme-issues, repos: [todolist] }
```

**Same agent, different model per role.** The default. Scout runs on the cheap model, primary on the good one — already shown in every example above.

## Cost transparency

Whichever provider you pick, every run records token usage and dollar cost (from the bundled price list or your `pricing` rows) in the run's result, shown on its run page. Long after the run you can answer "what did the auth refactor actually cost?" without guessing. See [Cost tracking](../reference/concepts/cost-tracking.md) in Reference for the detail of what gets recorded.

## Recording what the model was told

The numbers of a run are always recorded. The conversation itself is not, because it gets big fast. Switch it on under **Settings → Trace** in the Config studio (`trace.enabled: true` in `agentsmith.yml` for the CLI or an import), or with `AGENTSMITH_TRACE=true` in the environment. The environment wins over the stored setting in both directions (handy for a compose service or a k8s Job whose config is a read-only mount).

A traced run stores every model call's prompt as sent, the answer with its tool calls, and every tool result as the model received it. The entries go to the database next to the run's record, not to the container's filesystem, and every entry passes the secret masker first. Recording never fails a run.

## Next

- [First run](../get-it-running/first-run.md) — once one provider is wired up, `agent-smith demo` proves it in minutes.
- [Skills catalog](../how-it-works/skills-catalog.md) — the role definitions the agent runs come embedded with every release.
- [Host it](../host-it/docker-compose.md).
