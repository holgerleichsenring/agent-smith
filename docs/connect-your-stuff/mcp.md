# Connect an agent over MCP

The server speaks the Model Context Protocol at `/api/mcp`. An agent such as Claude Code adds it as an
HTTP server and reads what the dashboard shows: what is waiting on you, projects, series, tickets, runs and
Work it out conversations.

Every tool calls one of the dashboard's own routes, with your credential. What an agent sees is what you
would see in the dashboard: the same permissions, the same project scope, the same refusals.

## Add the server

With a personal access token (create one on **Your identity**, see
[personal access tokens](../reference/security/access-control.md#personal-access-tokens)):

```bash
claude mcp add --transport http codeably https://<server>/api/mcp \
  --header 'Authorization: Bearer codeably_pat_…'
```

`<server>` is the address the dashboard answers on. The ingress routes `/api` to the server, so the MCP
endpoint is under the same host. The token's scope narrows what the agent may do: `read` reaches the reader
bundle, which has no `dialog.write`, so a `read` token lists no conversation tool.

An OIDC bearer from the configured authority works the same way, in the same header.

### MCP OAuth

A client that signs in by itself over MCP OAuth finds the server's protected-resource document at
`GET /api/mcp/oauth-protected-resource`, which a `401` from `/api/mcp` names in its `resource_metadata`.
The document names the configured authority as the authorization server and
`{dialogue.dashboard_url}/api/mcp` as the resource.

The token the client brings back is validated like any bearer, against the configured `audience`. That works
where your identity provider issues that audience to the client. Where it does not, use a personal access
token. Without an authority, or without `dialogue.dashboard_url`, the document is not served and the challenge
names none.

### A service principal

A service principal reaches the server with its own token when the role mapping gives its app role a role,
as for a person (`group_roles` / `roles` in [access control](../reference/security/access-control.md)).

## The tools

| Tool | Reads |
|---|---|
| `needs_me` | The Needs-you page: tickets waiting on you. `include_admin_holds` adds the admin holds, as an admin's Your move reads them. |
| `find` | One list, by `kind`: `project`, `series`, `ticket`, `run`, `conversation`, `pull_request`, `deployment`, `delivery`, `tracker_ticket`. |
| `read_project` | A project by `aspect`: `init`, `bootstrap`, `memories`, `deployments`. |
| `read_series` | A series by `aspect`: `overview`, `changes`, `measurement`. |
| `read_ticket` | A ticket by `aspect`: `overview`, `text`, `series`, `requires`, `reviews`, `defaults`, `conversation`, `approval_preview`, `design_dialog`. |
| `read_run` | A run by `aspect`: its overview, trail, steps and step events, decisions, specs, passes, compute, acceptance, statistics, trace, prompts, deployment, measurement, dialog activity and documents. |
| `read_conversation` | An open Work it out conversation of yours by `aspect`: `view`, `series`, `filed_work`. |

Each enum value is bound to exactly one dashboard route. An argument the chosen value does not take is
refused, and the refusal names the ones it takes. `tools/list` shows a tool when you may use the route of at
least one of its values; the route still decides each call, and a refusal comes back as the route's own status
and text.

Results are the route's JSON, minified, with null and empty members left out. Lists the route pages itself
(`cursor`, `before`, `limit`) take those arguments; a list the route answers in one array is paged by `offset`
and `page_size` (25 unless you ask for another), with `total` and `next_offset`. Every row the route answered
can be reached by paging.

## How it runs

The endpoint is stateless Streamable HTTP. Any server replica answers any call, and no session is kept, so
there is no server-sent progress: read again to see what changed. The server offers tools only, no MCP
resources or prompts.

Without an authority configured, `/api/mcp`, like every route, answers anyone who can reach the server.
