// p0266/p0270: READ client for the resolved codeably config. The /api/config
// payload is a redacted allow-list (no secret on the wire). p0270a enriches each
// project with its RESOLVED effective settings + provenance (where the value
// comes from) and the tracker trigger semantics — so the dashboard renders
// exactly what the runtime resolves, not a second computation.

import { ApiResponseError, apiFetch, getJson, readJson, refused, sendJson } from "@/lib/apiResponse";

// Where an effective value came from. "run-resolved" = not knowable at config
// time (e.g. the toolchain image is chosen per run from the repo's context.yaml).
export type ResolutionSource =
  | "global-default"
  | "override"
  | "run-resolved"
  /** 2026-09-22-6c46: a table in the CODE answered — the per-language toolchain images a
   *  project's image map is merged over. Not a setting anyone can go looking for. */
  | "code-default"
  /** 2026-09-23-2446: an ENVIRONMENT VARIABLE answered — the sandbox hold window's
   *  SANDBOX_HOLD_SECONDS leg. Named as itself because a settings form holds no value for
   *  it, so "global-default" would send an operator to an empty field. */
  | "environment-variable";

export interface ResolvedValue<T> {
  value: T | null;
  source: ResolutionSource;
}

export interface ResourceSummary {
  cpuRequest: string;
  cpuLimit: string;
  memoryRequest: string;
  memoryLimit: string;
}

export interface CostCap {
  usd: number;
  tokens: number;
}

export interface ResolvedSettings {
  stepTimeoutSeconds: ResolvedValue<number>;
  runCommandTimeoutSeconds: ResolvedValue<number>;
  sandboxResources: ResolvedValue<ResourceSummary>;
  agentImage: ResolvedValue<string>;
  toolchainImage: ResolvedValue<string>;
  costCap: ResolvedValue<CostCap>;
  resolutionError: string | null;
}

export interface TriggerSemantics {
  triggerStatuses: string[];
  doneStatus: string | null;
  failedStatus: string | null;
  pollingEnabled: boolean;
  pollingIntervalSeconds: number;
  commentKeyword: string | null;
}

export interface ConfigAgent {
  name: string;
  type: string;
  model: string;
  networkTimeoutSeconds: number;
  maxFixIterations: number;
  requestsPerMinute: number | null;
  inputTokensPerMinute: number | null;
  /** 2026-11-20-24bd: runs that may use the primary deployment at once; null is no limit. */
  maxConcurrentRuns?: number | null;
}

export interface ConfigRepo {
  name: string;
  type: string;
  url: string | null;
  organization: string | null;
  project: string | null;
  defaultBranch: string | null;
}

export interface ConfigTracker {
  name: string;
  type: string;
  url: string | null;
  project: string | null;
  openStates: string[];
  doneStatus: string | null;
}

export interface ConfigProject {
  name: string;
  pipeline: string;
  agentName: string;
  trackerName: string;
  repoNames: string[];
  pipelines: string[];
  resolved: ResolvedSettings;
  trigger: TriggerSemantics;
}

export type ConfigEdgeKind = "repo" | "tracker" | "agent" | "pipeline";

export interface ConfigEdge {
  from: string;
  to: string;
  kind: ConfigEdgeKind;
}

export interface ConfigSandbox {
  agentRegistry: string;
  agentVersion: string;
  stepTimeoutSeconds: number;
  runCommandTimeoutSeconds: number;
}

export interface ConfigOrchestrator {
  maxRunWallTimeSeconds: number;
}

export interface ConfigLimits {
  maxToolCallsPerSkill: number;
  maxSecondsPerSkillCall: number;
  maxSubAgentsPerRun: number;
}

export interface ConfigGlobals {
  sandbox: ConfigSandbox;
  orchestrator: ConfigOrchestrator;
  limits: ConfigLimits;
  costCap: CostCap;
  persistenceProvider: string;
}

export interface ConfigSnapshot {
  agents: ConfigAgent[];
  repos: ConfigRepo[];
  trackers: ConfigTracker[];
  projects: ConfigProject[];
  edges: ConfigEdge[];
  globals: ConfigGlobals;
  /** p0345c drift facts: where the runtime's codeably.yml lives, when the
   *  file last changed on disk, and when the runtime last actually READ it.
   *  fileModifiedAt > lastReadAt is the drift alarm. */
  configPath: string;
  fileModifiedAt: string | null;
  lastReadAt: string | null;
}

export async function fetchConfig(signal?: AbortSignal): Promise<ConfigSnapshot> {
  return getJson<ConfigSnapshot>(`/api/config`, signal);
}

/** 2026-09-22-6968: what ONE project's six scalar sandbox controls would inherit if the
 *  project declared nothing. Not the same question as `resolved` above: that one answers
 *  what a run of this project gets, which for a project that HAS an override is the
 *  override — a placeholder built from it would show the operator their own value back.
 *  A run-resolved value (the toolchain image) carries a null `value` on purpose. */
export interface InheritedSandbox {
  toolchainImage: ResolvedValue<string>;
  stepTimeoutSeconds: ResolvedValue<number>;
  runCommandTimeoutSeconds: ResolvedValue<number>;
  agentRegistry: ResolvedValue<string>;
  agentVersion: ResolvedValue<string>;
  /** 2026-09-23-2446: the hold window the NEXT reaper scan will use — read live through the
   *  configuration loader rather than from the composition-time options, because a reaper
   *  re-reads it every scan and the other five reach their consumers frozen. Its source may
   *  be "environment-variable" or the built-in "code-default" 180. */
  holdSeconds: ResolvedValue<number>;
  /** 2026-09-22-6c46: the cpu/memory group and the LAYER that would answer it. */
  resources: InheritedResources;
  /** 2026-09-22-6c46: the code-default image table, ONE ANSWER PER KEY — including keys
   *  the project has not named, because the merge is per key. The pod's secrets are
   *  deliberately not here: nothing process-wide holds any, so nothing is inherited. */
  images: Record<string, ResolvedValue<string>>;
}

/** 2026-09-22-6c46: which of the four layers answers a project's cpu/memory. The value
 *  alone cannot say it — the light profile a non-code-changing pipeline is held to and a
 *  configured global default can hold identical numbers. */
export type SandboxResourceLayer =
  | "project-override"
  | "light-profile"
  | "context-document"
  | "global-default";

/** 2026-10-12-006d: a project's runs choose their pipeline per run, so the answer is two —
 *  `values`/`layer` for a run that changes code, `noCodeValues` for a run that changes none. */
export interface InheritedResources {
  values: ResourceSummary;
  layer: SandboxResourceLayer;
  noCodeValues: ResourceSummary;
}

/** Keyed by the name of a project the RUNNING configuration holds, so a project being
 *  created — or renamed before its save — has no row; `processWide` is what it will
 *  inherit the moment it exists. */
export interface InheritedSandboxProjection {
  processWide: InheritedSandbox;
  projects: Record<string, InheritedSandbox>;
}

export async function fetchInheritedSandbox(
  signal?: AbortSignal,
): Promise<InheritedSandboxProjection> {
  return getJson<InheritedSandboxProjection>(`/api/config/inherited-sandbox`, signal);
}

// ---------------------------------------------------------------------------
// p0345: Config Studio — the DB-backed EDITABLE catalog. Distinct from the
// read-only resolved snapshot above: this is the CRUD surface the studio forms
// write against. Refs (agent/tracker/repos, and every *Secret) are catalog IDs,
// never free text — the forms pick them and the backend enforces the same FKs,
// so a broken reference is structurally impossible. Secrets carry env-NAMES
// only; a secret value never crosses this client.
// ---------------------------------------------------------------------------

export type ConfigEntityKind =
  | "agents"
  | "trackers"
  | "connections"
  | "repos"
  | "projects"
  | "mcp-servers"
  | "design-sources"
  | "secrets";

// p0353: the global settings singletons also record change rows, but they are not
// navigable catalog entities (no CRUD client) — they appear only in the Changes feed,
// keyed by their settings-type ("orchestrator", "limits", …).
export type ConfigChangeKind = ConfigEntityKind | "settings";

// --- p0345c: the CAPABILITIES descriptor — backend truth about which tracker/
// connection types exist (and their per-type field sets), which agent providers
// and resolution strategies are known, and the pipeline names. The forms render
// FROM this; no type knowledge is hardcoded client-side.

/** p0392: `kind` is the VALUE SHAPE, declared by the backend. It used to be client
 *  knowledge (a hardcoded "these keys are lists" set), so a backend field of any other
 *  shape could not be declared without editing this file too.
 *  2026-10-02-140d: `secret` holds the NAME of a secrets-catalog entry, never its value. */
export type CapabilityFieldKind = "text" | "list" | "bool" | "map" | "secret";

export interface CapabilityField {
  key: string;
  label: string;
  required: boolean;
  kind: CapabilityFieldKind;
  /** 2026-09-25-3c7ad: the values this field may take, when the set is ours and closed — the
   *  pipelines a ticket can route to, for instance. Absent means free text, which is what every
   *  field was before this existed. A stored value outside the list is still shown: the list is
   *  guidance, and a configuration written before the list existed must stay readable. */
  choices?: string[];
  /** 2026-10-06-cea8: what the field decides (connection, intake, outcome, transition, routing,
   *  filing) — where a form places it. Null or absent for a field no form groups. */
  group?: string | null;
}

export interface TrackerTypeDescriptor {
  type: string;
  fields: CapabilityField[];
}

export interface ConnectionTypeDescriptor {
  type: string;
  /** What this connection type calls its org scope (e.g. "organization" for
   *  Azure DevOps, "owner" for GitHub) — labels the org field in the form. */
  orgLabel: string;
  fields: CapabilityField[];
}

/** p0351: one fixed model-routing role (the TaskType roles; `primary` is the one
 *  required). 2026-09-30-62bab: `needsStrong` marks a role whose answer every later step
 *  builds on — the drawer warns when such a role resolves to an entry tiered fast. */
export interface ModelRoleCapability {
  key: string;
  optional: boolean;
  needsStrong: boolean;
}

export interface ConfigCapabilities {
  trackerTypes: TrackerTypeDescriptor[];
  connectionTypes: ConnectionTypeDescriptor[];
  agentProviders: string[];
  resolutionStrategies: string[];
  pipelines: string[];
  roles: ModelRoleCapability[];
  /** 2026-08-25-1806: the CLOSED permission catalog the server enforces. A role bundle
   *  is built by picking from it — the server drops a permission it does not contain and
   *  reports it, and a form that only offers what exists makes that hard to reach. */
  permissions: string[];
  /** The role names the product ships. A custom bundle under one of these is ignored. */
  builtInRoles: string[];
  /** 2026-10-12-6bfae: per lower-case agent type, the price-list providers whose ids that
   *  type's API accepts as written. Absent from an older server: nothing is ranked first. */
  agentProviderPriceLists?: Record<string, string[]>;
  /** 2026-10-14-dbced: per ComplexityTier name, the cost ceiling a tier left out of perTier
   *  keeps. Absent from an older server: an unset tier shows the Default cap. */
  tierCostCapDefaults?: Record<string, CostCapValues>;
  /** 2026-11-25-9992i: a project's review modes (end, each, none), from the server's enum. Absent from an older server. */
  review?: string[];
  /** 2026-11-17-b34eb: a project's requires_start modes, from the server's enum. Absent from an older server. */
  requiresStart?: string[];
}

export async function fetchCapabilities(signal?: AbortSignal): Promise<ConfigCapabilities> {
  return parseCapabilities(await getJson<ConfigCapabilities>(`/api/config/capabilities`, signal));
}

const FIELD_KINDS: CapabilityFieldKind[] = ["text", "list", "bool", "map", "secret"];

/** p0455: the server spells the field shape with its enum's own member names ("List",
 *  "Bool", "Map"); this union is lowercase. Every non-text field therefore fell through
 *  to the text branch of the form, which renders a non-string value as an empty box — a
 *  tracker's stored trigger statuses read back as "no trigger statuses". The descriptor
 *  enters the app HERE and nowhere else, so the two spellings are reconciled here and
 *  every form downstream reads one vocabulary. */
export function parseCapabilities(raw: ConfigCapabilities): ConfigCapabilities {
  return {
    ...raw,
    trackerTypes: raw.trackerTypes.map((d) => ({ ...d, fields: d.fields.map(parseCapabilityField) })),
    connectionTypes: raw.connectionTypes.map((d) => ({ ...d, fields: d.fields.map(parseCapabilityField) })),
  };
}

/** A shape this client does not know stays as the server said it — the forms fall back to
 *  a text box for it, which is the honest answer to "shape unknown". */
function parseCapabilityField(field: CapabilityField): CapabilityField {
  const kind = String(field.kind).toLowerCase() as CapabilityFieldKind;
  return FIELD_KINDS.includes(kind) ? { ...field, kind } : field;
}

// --- p0392: what the SERVER would say about a draft, before it is saved. p0391a made the
// server report what is missing once it is running; the editor that produced the
// configuration is a better place to hear it. The studio holds no rules of its own — it
// asks, and renders the answer.

export interface ConfigFinding {
  subsystem: string;
  /** 2026-11-30-a950: "info" names a working choice, not a fault (a project with no machine identity) — shown quietly. */
  severity: "blocking" | "advisory" | "info";
  reason: string;
  project?: string | null;
  trigger?: string | null;
  field?: string | null;
}

export async function validateProjectDraft(
  draft: StudioProject,
  signal?: AbortSignal,
): Promise<ConfigFinding[]> {
  return sendJson<ConfigFinding[]>("POST", `/api/config/projects/validate`, draft, signal);
}

export async function validateTrackerDraft(
  draft: StudioTracker,
  signal?: AbortSignal,
): Promise<ConfigFinding[]> {
  return sendJson<ConfigFinding[]>("POST", `/api/config/trackers/validate`, draft, signal);
}

// --- 2026-10-02-5f89b: the Test action — the unsaved draft checked against its host, step by
// step (secret, host, identity, scope, repos or open tickets). The steps stop at the first
// failure; a detail is the server's own sentence, never a token or a host's response body.

export interface DraftCheckStep {
  key: string;
  label: string;
  ok: boolean;
  detail: string;
}

export interface DraftCheckReport {
  steps: DraftCheckStep[];
  ok: boolean;
}

export async function checkConnectionDraft(
  draft: StudioConnection,
  signal?: AbortSignal,
): Promise<DraftCheckReport> {
  return sendJson<DraftCheckReport>("POST", `/api/config/connections/check`, draft, signal);
}

export async function checkTrackerDraft(
  draft: StudioTracker,
  signal?: AbortSignal,
): Promise<DraftCheckReport> {
  return sendJson<DraftCheckReport>("POST", `/api/config/trackers/check`, draft, signal);
}

/** 2026-11-23-c81ec: a PoC target's unsaved Argo block — values, token secret and expiry, host, scope
 *  (2026-12-01-f674: no ApplicationSet step; a transport line for http off the cluster). */
/** 2026-12-01-ebf3c: what Check template answers — the template filled for an example PoC, and the checklist. */
export interface PocTemplateCheckReport {
  files: { name: string; text: string }[];
  items: { key: string; ok: boolean; sentence: string }[];
}

/** 2026-12-01-ebf3c: fills the UNSAVED target's template (as the GitOps repo's default branch holds it) for an example PoC. */
export async function checkPocTemplate(target: PocTargetSetting, signal?: AbortSignal): Promise<PocTemplateCheckReport> {
  return sendJson<PocTemplateCheckReport>("POST", `/api/config/pocs/template/check`, { target }, signal);
}

/** 2026-12-01-ebf3b: the build section's read-only status of a SAVED PoC target. */
export async function checkPocBuild(target: string, signal?: AbortSignal): Promise<DraftCheckReport> {
  return sendJson<DraftCheckReport>("POST", `/api/config/pocs/build/check`, { target }, signal);
}

export async function checkPocArgoDraft(
  target: string,
  draft: PocArgoSetting,
  signal?: AbortSignal,
): Promise<DraftCheckReport> {
  return sendJson<DraftCheckReport>("POST", `/api/config/pocs/argo/check`, { target, argo: draft }, signal);
}

/** 2026-11-23-933dg: a Sealed Secrets controller certificate as the server read it. */
export interface SealedSecretsCert {
  pem: string;
  fingerprint: string;
  /** ISO timestamps. */
  notBefore: string;
  notAfter: string;
}

export const SEALED_SECRETS_CERT_PATH = "/api/config/pocs/sealed-secrets-cert/fetch";

/** 2026-11-23-933dg: `{ url }` fetches the certificate from that https URL; `{ pem }` only parses a pasted one. A refusal
 *  (400, or 502 when the URL did not answer) throws with the server's plain sentence as its reason. Nothing is saved. */
export async function fetchSealedSecretsCert(
  source: { url: string } | { pem: string },
  signal?: AbortSignal,
): Promise<SealedSecretsCert> {
  const res = await apiFetch(SEALED_SECRETS_CERT_PATH, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(source),
    signal,
  });
  if (res.ok) return readJson<SealedSecretsCert>(res, SEALED_SECRETS_CERT_PATH);
  if (res.status === 401 || res.status === 403) throw await refused(res, SEALED_SECRETS_CERT_PATH);
  const text = (await res.text().catch(() => "")).trim();
  throw new ApiResponseError(SEALED_SECRETS_CERT_PATH, res.status, `HTTP ${res.status}${text ? ` — ${text}` : ""}`, text || null);
}

/** p0345c: one repo the discovery cache knows inside a connection. */
export interface DiscoveredRepo {
  name: string;
  defaultBranch: string | null;
}

/** The discovery snapshot for one connection — discoveredAt null means no discovery has
 *  succeeded yet. 2026-10-02-5f89c: beside the last success, the last attempt and its error
 *  (a failure never erases the last success), the repo count of the last success, and
 *  `discovering` while a first discovery outlasts the server's wait. Every replica answers
 *  the same: the server reads one shared store. */
export interface ConnectionRepos {
  discoveredAt: string | null;
  repos: DiscoveredRepo[];
  lastAttemptAt?: string | null;
  lastError?: string | null;
  repoCount?: number | null;
  discovering?: boolean;
}

/** 2026-09-14-620e: the context names one repo of one project declares, read live
 *  through the source provider. `unreadableReason` non-null means the repository could
 *  not be read at all — a different answer from "it declares none", and the form keeps
 *  them apart. The list is the repository's DEFAULT BRANCH, not the template revision. */
export interface ProjectContexts {
  contexts: string[];
  unreadableReason: string | null;
}

export async function fetchProjectContexts(
  project: string,
  repoRef: string,
  signal?: AbortSignal,
): Promise<ProjectContexts> {
  return getJson<ProjectContexts>(
    `/api/config/projects/${encodeURIComponent(project)}/contexts` +
      `?repo=${encodeURIComponent(repoRef)}`,
    signal,
  );
}

export async function fetchConnectionRepos(
  connectionId: string,
  signal?: AbortSignal,
): Promise<ConnectionRepos> {
  return getJson<ConnectionRepos>(
    `/api/config/connections/${encodeURIComponent(connectionId)}/repos`, signal);
}

/** 2026-10-02-5f89c: discover now and answer the new state (needs diagnostics.probe). */
export async function refreshConnectionDiscovery(
  connectionId: string,
  signal?: AbortSignal,
): Promise<ConnectionRepos> {
  return sendJson<ConnectionRepos>(
    "POST", `/api/config/connections/${encodeURIComponent(connectionId)}/discovery/refresh`, {}, signal);
}

/** The operator's word on a catalog entry; null = untiered, never reported. */
export type ModelTier = "strong" | "fast";

/** 2026-09-30-62bab: one model of an agent's catalog, declared once by name — the model
 *  id the price list knows, the optional Azure deployment, the per-call output cap (null
 *  = 8192), the input window, and a provider/endpoint when it answers somewhere other
 *  than the agent's own. Every field the server sends is nullable on the wire. */
export interface AgentCatalogModel {
  model: string;
  deployment?: string | null;
  maxTokens?: number | null;
  contextWindowTokens?: number | null;
  providerType?: string | null;
  endpoint?: string | null;
  tier?: ModelTier | null;
  /** 2026-11-25-9992k: the wire the model is called on — "chat_completions" (null) or "responses". */
  api?: string | null;
  /** 2026-11-25-9992k: the reasoning effort sent as written; only with api "responses". */
  reasoningEffort?: string | null;
}

export interface AgentPricingEntry {
  inputPerMillion: number;
  outputPerMillion: number;
  cacheReadPerMillion?: number | null;
}

/** 2026-09-30-62baa: one model of the bundled public price list. */
export interface ListedModelPrice {
  id: string;
  provider: string;
  inputPerMillion: number;
  outputPerMillion: number;
  cacheReadPerMillion: number | null;
  contextWindowTokens: number | null;
}

/** The bundled price list the server prices from, and when it was taken. */
export interface ModelPriceList {
  source: string;
  fetchedAt: string;
  models: ListedModelPrice[];
}

export async function fetchModelPrices(signal?: AbortSignal): Promise<ModelPriceList> {
  return getJson<ModelPriceList>(`/api/config/model-prices`, signal);
}

export interface AgentCacheConfig {
  isEnabled: boolean;
  strategy: string;
}

export interface AgentCompactionConfig {
  isEnabled: boolean;
  maxContextTokens: number;
  keepRecentIterations: number;
  /** 2026-11-17-b34eb: absent leaves the stored ratio alone. */
  maxContextTokensTriggerRatio?: number | null;
  foldTargetRatio?: number | null;
  summaryBudgetRatio?: number | null;
}

export interface AgentRetryConfig {
  maxRetries: number;
  initialDelayMs: number;
  backoffMultiplier: number;
  maxDelayMs: number;
}

/** p0345c AgentEntity v2 — the FULL raw surface the loader deserializes:
 *  provider/endpoint, per-role model entries, and the optional pricing/cache/
 *  compaction/retry sections (absent sections stay absent — only non-empty
 *  sections are persisted). `keySecret` is honestly nullable. */
export interface StudioAgent {
  id: string;
  provider: string;
  keySecret: string | null;
  endpoint?: string;
  apiVersion?: string;
  networkTimeoutSeconds?: number;
  /** 2026-11-20-24bd: runs that may use the primary deployment at once (agent.max_concurrent_runs); absent or null
   *  is no limit, and a save without it lifts the limit. */
  maxConcurrentRuns?: number | null;
  /** 2026-11-22-66e4b: the per-deployment budget (agent.rate_limit); a null number is the provider default, and a
   *  save without the section restores the default. */
  rateLimit?: { requestsPerMinute: number | null; inputTokensPerMinute: number | null } | null;
  /** 2026-09-30-62bab: entry name → the model it declares. */
  catalog: Record<string, AgentCatalogModel>;
  /** Role key → catalog entry name; an absent role (or "") inherits. */
  models: Record<string, string>;
  /** Null/absent keeps what is stored; `{ models: {} }` clears it. */
  pricing?: { models: Record<string, AgentPricingEntry> } | null;
  cache?: AgentCacheConfig;
  compaction?: AgentCompactionConfig;
  retry?: AgentRetryConfig;
}

export interface TrackerPollingConfig {
  enabled: boolean;
  intervalSeconds: number;
}

/** p0345c TrackerEntity v2 — type + auth are the invariants; every other field
 *  is per-type and rendered from the capabilities descriptor. */
export interface StudioTracker {
  id: string;
  type: string;
  authSecret: string;
  url?: string;
  organization?: string;
  project?: string;
  openStates?: string[];
  doneStatus?: string;
  failedStatus?: string;
  triggerStatuses?: string[];
  pipelineFromLabel?: Record<string, string>;
  polling?: TrackerPollingConfig;
  // p0392: the rest of the tracker-owned workflow. needsClarificationStatus is the field
  // the 2026-07-31 outage was about — the server refused to boot without it and it could
  // not be set here, so the way out was a rollback and a hand-edited export.
  needsClarificationStatus?: string;
  notImplementableStatus?: string;
  closeTransitionName?: string;
  extraFields?: string[];
  zeroMatchComment?: boolean;
  lifecycleStatusNames?: Record<string, string>;
  // 2026-09-16-a4d7: what a ticket runs when no pipelineFromLabel entry matched. Absent
  // means the tracker declares none, and every ticket it routes runs the hardcoded
  // fallback — which is what the advisory finding on this field says.
  defaultPipeline?: string;
  // 2026-09-18-b4f0: Azure DevOps and Jira only — which native work-item/issue type each filed
  // role (work | bug | spec | chat; phase still read) is created as. Rendered from the capabilities
  // descriptor as a generic map, so the keys are free text until a capability field can declare
  // a key set. Absent means every role is created as what the provider created before.
  workItemKinds?: Record<string, string>;
  // Jira only: REST paths that differ from the Jira Cloud v3 defaults (search, issue,
  // comment, transitions, create). Absent means every default applies.
  endpoints?: Record<string, string>;
  // 2026-10-02-5f89a, Jira only: the account the API token belongs to.
  email?: string;
  // 2026-10-15-114fe, Jira and Azure DevOps: the status "also close on the tracker" moves a ticket
  // into. Absent means the done status.
  closedStatus?: string;
  // 2026-10-29-6bd3a: what a project's per-platform trigger block carried and no tracker field had.
  commentKeyword?: string;
  prTriggerLabel?: string;
  inProgressStatus?: string;
  assigneeName?: string;
  webhookSecret?: string;
}

/** p0345b: a repo-discovery connection (p0281a) — org/project scope + a FK to
 *  the secret holding the auth token. Project repo refs of the form
 *  "{connection}/{RepoName}" resolve against these instead of the repos
 *  catalog. p0345c: type + auth are the invariants; the scope fields are
 *  per-type (rendered from the capabilities descriptor, orgLabel names the
 *  org field). */
export interface StudioConnection {
  id: string;
  type: string;
  authSecret: string;
  organization?: string;
  project?: string;
  defaultBranch?: string;
  /** p0392: self-hosted base URL (GitHub Enterprise, self-hosted GitLab). */
  host?: string;
}

export interface StudioRepo {
  id: string;
  name: string;
  branch: string;
  /** 2026-11-30-a950: the secret the stored entry authenticates with; read only, a save keeps the stored value. */
  authSecret?: string | null;
}

/** p0345c: how a ticket resolves to THIS project — a strategy from the
 *  backend's resolver registry (tag / area_path / repo / to_address / …) plus
 *  the strategy's match value. */
export interface ProjectResolution {
  strategy: string;
  value: string;
}

/** 2026-09-13-5fa0: one template binding — a context of THIS project is built after
 *  (project, repo, context) of another, at a revision. 2026-09-14-620e: `project` and
 *  `repo` are picked from the catalog, both context names from the contexts endpoint,
 *  and `revision` is the one typed field — nothing in the product enumerates refs. */
export interface TemplateReference {
  context: string;
  /** 2026-09-16-4df5: which repo of THIS project `context` belongs to — the picker stores
   *  it on every pick. Null means "wherever that name is", as stored before it did. */
  contextRepo?: string | null;
  project: string;
  repo: string;
  templateContext: string;
  revision?: string | null;
  /** 2026-11-18-3863a: "code" (absent) or "deployment". */
  kind?: string | null;
  /** 2026-11-18-3863a: a deployment binding's environments. */
  environments?: DeploymentEnvironmentReference[] | null;
}

/** 2026-11-18-3863a: one environment of a deployment binding. `repo` is a repos-catalog ref holding the
 *  environment's manifest (absent: the context's own repository); `approval` absent reads as true. */
export interface DeploymentEnvironmentReference {
  name: string;
  repo?: string | null;
  approval?: boolean | null;
  parameters?: Record<string, string> | null;
}

/** 2026-09-22-6968: the six SCALAR per-project sandbox overrides. Each field is
 *  null-means-inherit, and the BLOCK is absent-means-leave-alone: a client that does not
 *  know it sends none and the stored block survives untouched, while a form that shows the
 *  block sends all six — so a field missing from a SENT block is a deliberate clear.
 *  The structured three (resources, the per-language image map, the pod's secrets) are not
 *  here and are never written through this block. */
export interface ProjectSandbox {
  toolchainImage?: string;
  stepTimeoutSeconds?: number;
  runCommandTimeoutSeconds?: number;
  agentRegistry?: string;
  agentVersion?: string;
  /** 2026-09-23-2446: seconds this project's design conversations hold their source
   *  sandboxes between turns. 0 holds nothing, and is a real override — not an empty box. */
  holdSeconds?: number;
  /** 2026-10-01-283df: whether this project's runs may render in a browser sandbox. It
   *  inherits nothing — off and absent are the same — and on, admission reserves a browser pod. */
  browserEnabled?: boolean;
  /** 2026-10-25-c5a7a: run this project's sandboxes as root. Off and absent are the same:
   *  uid 1000 with every capability dropped. */
  runAsRoot?: boolean;
  /** 2026-09-22-6c46: the structured three. ABSENT means "I do not render these", and the
   *  stored resources, image pins and secret references are left alone; a SENT block means
   *  every one of its three fields is written as given, so an undefined field inside it is
   *  a deliberate clear back to inherited. */
  structured?: ProjectSandboxStructured | null;
}

/** 2026-09-22-6c46: the structured half of a project's sandbox overrides. */
export interface ProjectSandboxStructured {
  /** All four quantities or none — the model refuses a partial override. */
  resources?: ResourceSummary | null;
  /** Per-language image pins, merged OVER the code-default table per KEY. */
  images?: Record<string, string> | null;
  /** NAMES only. There is no value field here and never will be. */
  secrets?: SandboxSecrets | null;
}

/** The pod's secret injection, as NAMES: env vars sourced from a Kubernetes Secret
 *  ("secretName:key" references) and secret keys mounted as files. The values live in the
 *  cluster and never enter this product. */
export interface SandboxSecrets {
  env?: Record<string, string> | null;
  /** 2026-11-25-9992d: repository -> NAME -> "secretName:key"; only that repository's commands receive them. */
  repoEnv?: Record<string, Record<string, string>> | null;
  files?: SandboxSecretFile[] | null;
}

export interface SandboxSecretFile {
  mount: string;
  secret: string;
  key: string;
}

/** The relational heart: agent + tracker are single FKs, repos a FK set.
 *  p0345c truth-fix: the field once mislabeled `trigger` IS the pipeline —
 *  renamed on the wire; `resolution` is a strategy choice, not freetext. */
export interface StudioProject {
  id: string;
  agent: string;
  tracker: string;
  repos: string[];
  pipeline: string;
  pipelines: string[];
  resolution: ProjectResolution | null;
  /** p0392: what runs when a ticket carries no routing label. */
  defaultPipeline?: string;
  /** 2026-09-13-5fa0: ABSENT means "nothing to say about templates", which is why a
   *  new project's blank draft omits it — the server writes the field only when it is
   *  present, so a client that does not know it cannot wipe a stored declaration. */
  templates?: TemplateReference[] | null;
  /** 2026-09-22-6968: ABSENT means "nothing to say about the sandbox", which is what keeps
   *  a client that never renders this tab from wiping a stored block. */
  sandbox?: ProjectSandbox | null;
  /** 2026-10-01-7f7aa: names from the design-sources catalog. ABSENT leaves the stored list
   *  alone, like templates and sandbox. */
  designSources?: string[] | null;
  /** 2026-11-17-9a39a: on_green_push or on_merge. ABSENT leaves the stored value alone. */
  requiresStart?: string | null;
  /** 2026-11-17-b34eb: the merge block's CI reading keys; null when the project declares none. ABSENT leaves it alone. */
  merge?: ProjectMerge | null;
  /** 2026-11-25-9992i: end, each or none — when a person looks. ABSENT leaves the stored value alone; blank clears it to end. */
  review?: string | null;
  /** 2026-11-25-9992d: the project's private package feeds. ABSENT leaves the stored list alone; [] clears it. */
  registries?: RegistryEntry[] | null;
  /** 2026-11-25-9992h: the machine identity; null when the project declares none. ABSENT leaves it alone. */
  machine?: ProjectMachine | null;
}

/** 2026-11-25-9992h: the project's machine: block — the actor name, the commit email and per hoster its secret. */
export interface ProjectMachine {
  name: string;
  email: string;
  github?: ProjectMachineHoster | null;
  gitlab?: ProjectMachineHoster | null;
  azureDevops?: ProjectMachineHoster | null;
}

/** 2026-11-25-9992h: one hoster's entry; appId and installationId make a GitHub entry a GitHub App. */
export interface ProjectMachineHoster {
  auth: string;
  appId?: string | null;
  installationId?: string | null;
  email?: string | null;
  /** 2026-11-25-d0e2: tenantId and clientId make an Azure DevOps entry a service principal; auth is then its client secret. */
  tenantId?: string | null;
  clientId?: string | null;
}

/** 2026-11-17-b34eb: the project's merge: block — 2026-11-25-9992i: the CI reading keys only. */
export interface ProjectMerge {
  /** 2026-11-17-3435d: the CI loop's keys; absent or null is the key's default. */
  ciPollSeconds?: number | null;
  ciSettleSeconds?: number | null;
  ciPendingSeconds?: number | null;
  ciFixAttempts?: number | null;
  ciExcerptChars?: number | null;
  ciFailedChecksRead?: number | null;
}

export interface StudioMcpServer {
  id: string;
  transport: string;
  url: string;
  authSecret: string;
}

/** 2026-10-01-7f7aa: a design tool a project reads designs from. `authSecret` is the NAME
 *  of a catalog secret holding the access token — the token itself never crosses this client. */
export interface StudioDesignSource {
  id: string;
  vendor: string;
  authSecret: string;
  displayName?: string | null;
}

/** A secret is nothing but its env-NAME. No value field exists, by design. */
export interface StudioSecret {
  id: string;
}

/** Union of every editable entity, keyed only by the shared `id`. */
export type StudioEntity =
  | StudioAgent
  | StudioTracker
  | StudioConnection
  | StudioRepo
  | StudioProject
  | StudioMcpServer
  | StudioDesignSource
  | StudioSecret;

export type ConfigChangeAction = "create" | "update" | "delete" | "revert";

export interface ConfigChangeField {
  field: string;
  before: string | null;
  after: string | null;
}

/** One attributed, revertible audit row — who/when/what-diff. */
export interface ConfigChange {
  id: string;
  actor: string;
  timestampUtc: string;
  entityKind: ConfigChangeKind;
  entityId: string;
  action: ConfigChangeAction;
  fields: ConfigChangeField[];
  reverted: boolean;
}

/** A typed CRUD client bound to one entity endpoint. */
export interface CrudClient<T extends { id: string }> {
  kind: ConfigEntityKind;
  list(signal?: AbortSignal): Promise<T[]>;
  create(body: T, signal?: AbortSignal): Promise<T>;
  update(id: string, body: T, signal?: AbortSignal): Promise<T>;
  remove(id: string, signal?: AbortSignal): Promise<void>;
}

export function crudClient<T extends { id: string }>(kind: ConfigEntityKind): CrudClient<T> {
  const base = `/api/config/${kind}`;
  return {
    kind,
    async list(signal) {
      return getJson<T[]>(base, signal);
    },
    async create(body, signal) {
      return sendJson<T>("POST", base, body, signal);
    },
    async update(id, body, signal) {
      return sendJson<T>("PUT", `${base}/${encodeURIComponent(id)}`, body, signal);
    },
    async remove(id, signal) {
      const path = `${base}/${encodeURIComponent(id)}`;
      const res = await apiFetch(path, { method: "DELETE", signal });
      if (!res.ok) throw await refused(res, path);
    },
  };
}

export const agentsApi = crudClient<StudioAgent>("agents");
export const trackersApi = crudClient<StudioTracker>("trackers");
export const connectionsApi = crudClient<StudioConnection>("connections");
export const reposApi = crudClient<StudioRepo>("repos");
export const projectsApi = crudClient<StudioProject>("projects");
export const mcpServersApi = crudClient<StudioMcpServer>("mcp-servers");
export const designSourcesApi = crudClient<StudioDesignSource>("design-sources");
export const secretsApi = crudClient<StudioSecret>("secrets");

/** p0343b: the catalog rendered as loader-round-trippable codeably.yml —
 *  GET /api/config/export.yml (text/yaml). */
export async function fetchConfigExportYml(signal?: AbortSignal): Promise<string> {
  const path = `/api/config/export.yml`;
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await refused(res, path);
  return await res.text();
}

/** Thrown by importConfigYml when the store is non-empty and force was not set —
 *  the caller confirms an overwrite and retries with force=true. */
export class ConfigStoreNotEmptyError extends Error {}

/** p0352: import a whole codeably.yml into the DB store — POST /api/config/import
 *  (text/yaml). 409 → ConfigStoreNotEmptyError so the UI can confirm-overwrite and
 *  retry with force=true. Returns the number of imported entities and every key of
 *  the file the store did not keep (retired, bootstrap-only, or no such setting). */
export interface DroppedConfigKey {
  path: string;
  reason: string;
}

export interface ConfigImportResult {
  imported: number;
  dropped: DroppedConfigKey[];
}

export async function importConfigYml(
  yaml: string,
  force: boolean,
  signal?: AbortSignal,
): Promise<ConfigImportResult> {
  const res = await apiFetch(`/api/config/import${force ? "?force=true" : ""}`, {
    method: "POST",
    headers: { "Content-Type": "text/yaml" },
    body: yaml,
    signal,
  });
  if (res.status === 409) {
    const body = (await res.json().catch(() => ({}))) as { error?: string };
    throw new ConfigStoreNotEmptyError(body.error ?? ""); // the studio words an empty one
  }
  if (!res.ok) {
    const body = (await res.json().catch(() => ({}))) as { error?: string };
    throw new Error(body.error ?? `HTTP ${res.status}`);
  }
  const body = (await res.json()) as { imported: number; dropped?: DroppedConfigKey[] };
  return { imported: body.imported, dropped: body.dropped ?? [] };
}

// ---------------------------------------------------------------------------
// p0353: Config Studio — the global SETTINGS singletons. The backend exposes each
// taxonomy singleton (orchestrator, limits, cost cap, skills, …) as one typed doc
// under /api/config/settings/{type}: GET the assembled value, PUT the edited doc.
// A save goes through the same attributed/versioned/epoch-signalled path as entity
// CRUD, so it applies live. `persistence` (bootstrap-only) and `secrets` (its own
// catalog kind) are intentionally not settings. Each shape below mirrors its C#
// model on the wire (camelCase); enum VALUES serialize as numbers (skills.source),
// enum-keyed maps as names (cost cap perTier).
// ---------------------------------------------------------------------------

export type SettingKey =
  | "orchestrator"
  | "limits"
  | "pipeline_cost_cap"
  | "skills"
  | "sandbox"
  | "queue"
  | "dialogue"
  | "deployment"
  | "primary_provider"
  | "pipeline_data_flow"
  | "trace"
  | "spec_review"
  | "series"
  | "preconditions"
  | "branch_cleanup"
  | "tickets"
  | "holds"
  | "pocs"
  | "theme";

export interface OrchestratorSetting {
  maxRunWallTimeSeconds: number;
}

export interface LimitsSetting {
  maxToolCallsPerSkill: number;
  maxSecondsPerSkillCall: number;
  maxConcurrentSubAgents: number;
  maxSubAgentsPerRun: number;
  maxSubAgentsPerDialogTurn: number;
}

export interface CostCapValues {
  usd: number;
  tokens: number;
}

/** perTier keys are the ComplexityTier names (Trivial/Small/Medium/Large/Xl); perPipeline
 *  keys are pipeline names. */
export interface PipelineCostCapSetting {
  default: CostCapValues;
  perPipeline: Record<string, CostCapValues>;
  perTier: Record<string, CostCapValues>;
}

/** source: 0=Default 1=Path 2=Url 3=Embedded (the C# SkillsSourceMode enum on the wire). */
export interface SkillsSetting {
  source: number;
  version: string | null;
  path: string | null;
  url: string | null;
  sha256: string | null;
  cacheDir: string;
}

export interface SandboxSetting {
  agentRegistry: string;
  agentVersion: string;
  stepTimeoutSeconds: number;
  runCommandTimeoutSeconds: number;
  /** 2026-09-18-0f27: the Docker concurrent-sandbox bound. NULL means nobody
   *  configured it, which is what keeps SANDBOX_MAX_CONCURRENT reachable as the
   *  fallback; 0 means unbounded. The read returns null, and clearing the field
   *  emits null so the fallback is restored rather than a zero being stored. */
  maxConcurrentSandboxes: number | null;
  /** 2026-09-22-2d11a: how long a design conversation holds its source sandboxes
   *  between turns, in seconds. NULL means nobody configured it, which keeps
   *  SANDBOX_HOLD_SECONDS reachable as the fallback and then the built-in 180;
   *  0 holds nothing. A held sandbox is released before any capacity probe. */
  holdSeconds: number | null;
  /** 2026-10-12-6bfab: the registries an LLM-named stack.image may come from, as reference
   *  prefixes. EMPTY means the built-in default (see ImageTrustBoundary.defaultRegistries);
   *  naming any replaces it. Older reads may omit it. */
  allowedRegistries?: string[];
  /** 2026-11-16-f3fbd: a ticket run adds the registry of an untrusted image to the list and
   *  records it. Off by default. Older reads may omit it. */
  allowNewRegistries?: boolean;
  /** 2026-10-25-ff3b: run sandboxes as uid 1000 with no capabilities. Off (the default) keeps
   *  the image's user. Older reads may omit it. */
  hardeningEnabled?: boolean;
}

/** 2026-10-12-6bfab: the sandbox image boundary in force — what the next stack.image
 *  decision is judged against, computed by the server so there is one answer. Registries
 *  are in the canonical form they are matched in (`sbtscala/` reads `docker.io/sbtscala/`). */
export interface ImageTrustBoundary {
  registries: string[];
  registriesAreDefault: boolean;
  defaultRegistries: string[];
  description: string;
}

export async function fetchImageTrust(signal?: AbortSignal): Promise<ImageTrustBoundary> {
  return getJson<ImageTrustBoundary>(`/api/config/sandbox/image-trust`, signal);
}

export interface QueueSetting {
  maxParallelJobs: number;
  shutdownGraceSeconds: number;
  redisRetryIntervalSeconds: number;
}

export interface DialogueSetting {
  hotWaitSeconds: number;
  approvalTimeoutSeconds: number;
  dashboardUrl?: string | null;
  // 2026-11-17-f3a8a: the agent the admin assistant runs on.
  adminAgent?: string | null;
  // 2026-11-17-f3a8b: what one admin assistant read may return.
  adminReadLimit?: number;
  adminResultMaxChars?: number;
  /** 2026-11-17-f9b0c: the design conversation's mock caps. */
  mockMaxChars: number;
  mockVersionsPerSpec: number;
  mockVersionsPerConversation: number;
  /** 2026-11-17-0207a/b/c: the series run's master budget, status cadence and question default. */
  seriesMasterBudgetUsd: number;
  /** 2026-11-25-9992g: at or below this much left the series asks to raise the budget or stop. */
  seriesMasterBudgetAskUsd?: number;
  /** 2026-11-25-433fb: past this many characters the series master's thread is compacted into its notes; the latest beats stay. */
  seriesMasterThreadMaxChars?: number;
  seriesMasterThreadKeepTurns?: number;
  /** 2026-11-25-96aec: how long the failed series master's events wait before it is tried again. */
  seriesStatusMinutes: number;
  /** 2026-11-25-96aec: how long the oldest event waits so events arriving together are one master turn; 0 wakes it at once. */
  seriesWakeSettleSeconds?: number;
  questionDefaultMinutes: number;
  /** 2026-11-28-d1ffb: whether a recommended series question is taken by default at all; absent reads as on. */
  questionDefaultEnabled?: boolean;
}

export interface DeploymentSetting {
  registry: string;
  version: string;
}

export interface RegistryEntry {
  host: string;
  username: string;
  token: string;
}


/** The root-level default provider — a single nullable scalar. */
export interface PrimaryProviderSetting {
  value: string | null;
}

export interface PipelineDataFlowSetting {
  enforce: boolean;
}

/** Whether a run records its conversation. The CODEABLY_TRACE environment variable,
 *  when set, wins over the stored value. */
export interface TraceSetting {
  enabled: boolean;
}

/** codeably.yml spec_review: — 2026-11-19-4176: no step reviews a spec, so only the entry re-ground is sized here.
 *  The server refuses a value the run would refuse. */
export interface SpecReviewSetting {
  /** 2026-11-17-f9b0b: the file reads one entered spec's citations are re-grounded against. */
  regroundReadBudget: number;
}

/** A ticket's spec series and its automatic continuation (codeably.yml series:). */
export interface SeriesSetting {
  maxSpecs: number;
  specsPerAttempt: number;
  secondsPerSpec: number;
  budgetUsd: number;
  wallClockHours: number;
  continueAfterWallTime: boolean;
  /** 2026-11-17-f9b0c: the characters of earlier specs' build notes the next spec is shown. */
  buildNoteMaxChars: number;
}

/** 2026-11-17-f9b0d: requires links, dependents wake and the pull-request re-read (codeably.yml tickets:). */
export interface TicketsSetting {
  requiresLinkDeadlineSeconds: number;
  dependentsWakeWindowHours: number;
  dependentsWakeCap: number;
  prRereadIntervalSeconds: number;
  prRereadStaleSeconds: number;
  prRereadOpenCap: number;
  prRereadMergedCap: number;
}

/** 2026-11-16-f3fbc: how often stuck-on-precondition tickets are rechecked (codeably.yml preconditions:). */
export interface PreconditionsSetting {
  recheckIntervalSeconds: number;
  /** 2026-11-22-747dc: minutes before the server started an interrupted attempt may have ended and still be restarted; 0 = off. */
  interruptedRestartWindowMinutes: number;
}

/** 2026-11-23-31dci: how long a wait on nobody lasts before it is reported to the admin (codeably.yml holds:); 0 = never. */
export interface HoldsSetting {
  escalateAfterMinutes: number;
}

/** 2026-11-23-933da: one PoC target (codeably.yml pocs.targets[]). domainPattern has no default, only a placeholder. */
export interface PocTargetSetting {
  name: string;
  sourceRepo: string;
  /** 2026-12-01-ebf3a: the repo of the app template and the PoCs' files (2026-12-01-f674); null or empty reads the source repo. */
  gitopsRepo?: string | null;
  /** 2026-12-01-d644b: the secrets-catalog entry the GitOps writes push with; null or empty pushes with the connection's token. */
  gitopsPushSecret?: string | null;
  /** 2026-12-01-86a1: the self-hosted agent pool every build job runs on; null or empty runs on Microsoft-hosted ubuntu-latest. */
  agentPool?: string | null;
  root: string;
  deployRoot: string;
  templatePath: string;
  domainPattern: string | null;
  lifetimeDays: number;
  reminderDays: number[];
  perPersonLimit: number;
  /** 2026-11-23-933de: the container registry PoC images are read from; required, null on a target saved before it. */
  registry: PocRegistrySetting | null;
  /** 2026-11-23-933dg: how a PoC's secret variables and pull secret are sealed; absent reads as the defaults. */
  secrets?: PocSecretsSetting | null;
  /** 2026-12-01-ebf3c: the Gateway the starter's HTTPRoute attaches to (the ingress, auth, network, quota and container
   *  blocks are retired). */
  gateway?: PocGatewaySetting | null;
  /** 2026-11-23-c81ec: the Argo CD that deploys its PoC folders. 2026-11-30-c7d6: optional — null when the form's Argo
   *  section is untouched; without it no rollout is followed. */
  argo?: PocArgoSetting | null;
}

/** 2026-11-23-c81ec: codeably.yml pocs.targets[].argo — the Argo CD, its AppProject and the role token's secret id.
 *  2026-12-01-f674: read-only status; the ApplicationSet keys are retired. */
export interface PocArgoSetting {
  url: string;
  tokenSecret: string;
  project: string;
  tokenWarnDays: number;
}

/** 2026-11-23-c81ec: codeably.yml pocs.rollout — how PocRolloutFollow reads Argo CD and how long it waits. */
export interface PocRolloutSetting {
  pollSeconds: number;
  deadlineSeconds: number;
  endMarginSeconds: number;
  commitAllowanceSeconds: number;
  /** 2026-12-02-d5ff: without Argo CD, how long a run waits for the PoC's address to answer; 0 checks nothing. */
  addressWaitSeconds: number;
}

/** 2026-12-01-b518c: codeably.yml pocs.display — the largest picture an owner may give a PoC, in KB. */
export interface PocDisplaySetting {
  imageMaxKb: number;
  /** 2026-12-01-b518d: the longest title of a PoC. */
  titleMaxChars: number;
}

/** 2026-11-23-c81ee: codeably.yml pocs.lifetime — how often the poc-lifetime pass runs, how many days one Extend
 *  adds, how many extensions an owner may make before an admin must. 2026-12-02-765fc: the unseen delete is retired. */
export interface PocLifetimeSetting {
  intervalSeconds: number;
  extendDays: number;
  maxOwnerExtensions: number;
}

/** 2026-12-01-ebf3c: codeably.yml pocs.targets[].gateway — the Gateway API Gateway, a DNS subdomain in a namespace. */
export interface PocGatewaySetting {
  name: string | null;
  namespace: string | null;
}

/** 2026-11-23-c81eb: codeably.yml pocs.gitops — how a PoC's manifests are committed. */
export interface PocGitOpsSetting {
  commitAttempts: number;
  maxFolderFiles: number;
}

/** 2026-11-23-933dg: codeably.yml pocs.targets[].secrets — the sealing provider (only sealed_secrets) and the Sealed
 *  Secrets controller's public certificate, pasted or fetched from a URL. The certificate is public, a plain field. */
export interface PocSecretsSetting {
  provider: string;
  sealedSecretsCert: string | null;
  sealedSecretsCertUrl: string | null;
  /** 2026-12-01-6f93: the Sealed Secrets scope — strict (default), namespace-wide or cluster-wide. */
  scope: string;
}

/** 2026-11-23-933dg: codeably.yml pocs.variables — how many variables one PoC holds and the largest value in KB. */
export interface PocVariablesSetting {
  maxNames: number;
  maxValueKb: number;
}

/** 2026-11-23-933de: codeably.yml pocs.targets[].registry — a container registry (not the package-feed registries).
 *  2026-12-01-3515a: where the images live, no credential. */
export interface PocRegistrySetting {
  loginServer: string;
  repository: string;
  /** 2026-12-01-ebf3b: the push user and the catalog secret Install hands an Azure DevOps pipeline; unused elsewhere. */
  pushUser?: string | null;
  pushPassword?: string | null;
}

/** 2026-11-23-933da: the PoCs feature (codeably.yml pocs:) — the switch, what every poc- project names, the targets. */
export interface PocsSetting {
  enabled: boolean;
  projectAgent: string | null;
  projectTracker: string | null;
  targets: PocTargetSetting[];
  /** 2026-11-23-933db: the bounds an imported ZIP is checked against, and when a replace asks first. */
  archive: PocArchiveSetting;
  /** 2026-11-23-933dc: the code scan gate an upload passes before it is committed. */
  scan: PocScanSetting;
  /** 2026-11-23-933dc: how many days a blocked upload is kept before it is purged. */
  blockedRetentionDays: number;
  /** 2026-11-23-933dg: the bounds a PoC's variables are checked against. */
  variables: PocVariablesSetting;
  /** 2026-11-23-c81eb: how a PoC's manifests are committed (2026-12-01-f674: to its one file). */
  gitops: PocGitOpsSetting;
  /** 2026-11-23-c81ec: how a rollout is followed on Argo CD. */
  rollout: PocRolloutSetting;
  /** 2026-11-23-c81ec: the wall-time budget of every PoC run, in seconds. */
  runWallTimeSeconds: number;
  /** 2026-11-23-c81ed: the longest readiness path an owner may set on a PoC's detail page. */
  readinessPathMaxChars: number;
  /** 2026-11-23-c81ee: the PoC lifetime pass and Extend. */
  lifetime: PocLifetimeSetting;
  /** 2026-12-01-b518c: how a PoC is shown — its picture's bound. */
  display?: PocDisplaySetting;
  /** 2026-11-25-0873: the identity every PoC act runs under, for a poc- project with no machine block of its own. */
  machine?: ProjectMachine | null;
}

/** 2026-11-23-933dc: codeably.yml pocs.scan — the OSV-Scanner image pinned by digest and what blocks. */
export interface PocScanSetting {
  osvImage: string;
  timeoutSeconds: number;
  unfixedCriticalBlock: boolean;
  /** 1..10: high or critical secret patterns at or above it block and cannot be overruled. */
  secretMinConfidence: number;
  /** 2026-11-23-933dd: the Trivy image the build pipeline's scan job runs, pinned by digest. */
  trivyImage?: string;
}

/** 2026-11-23-933db: codeably.yml pocs.archive — sizes in MB/KB as named, the ratio as n:1. */
export interface PocArchiveSetting {
  maxZipMb: number;
  maxUnpackedMb: number;
  maxEntries: number;
  maxRatio: number;
  maxPathChars: number;
  maxFileMb: number;
  maxBinaryMb: number;
  maxDockerfileKb: number;
  mismatchRatioPercent: number;
  mismatchFileLimit: number;
}

/** 2026-11-17-713ec: the branch-cleanup sweep (codeably.yml branch_cleanup:). */
export interface BranchCleanupSetting {
  enabled: boolean;
  intervalSeconds: number;
}

/** 2026-12-03-2ab4c: the installation theme (codeably.yml theme:, 2026-12-03-2ab4b). An empty designMd is no theme;
 *  logo is the image's bytes in base64. Edited on the Appearance page, not in the settings rail. */
export interface ThemeSetting {
  designMd: string;
  productName: string | null;
  subtitle: string | null;
  sidebar: string;
  logo: string | null;
  logoMaxKb: number;
}

/** 2026-12-03-2ab4c: what the theme rule finds in a draft, without saving it — the rule a save runs (config.read). */
export async function checkThemeDraft(draft: ThemeSetting, signal?: AbortSignal): Promise<string[]> {
  const answer = await sendJson<{ problems: string[] }>("POST", "/api/config/settings/theme/check", draft, signal);
  return answer.problems;
}

export const THEME_READ_PATH = "/api/config/theme/read";

/** 2026-12-03-2ab4d: screenshots of a target UI start a theme-read run on the installation (config.write). The answer
 *  is the run's id at once; the draft arrives as that run's ThemeDraftRead event. A refusal throws with the server's
 *  sentence as its reason. */
export async function readThemeFromScreenshots(files: File[], signal?: AbortSignal): Promise<string> {
  const form = new FormData();
  for (const file of files) form.append("images", file, file.name);
  const res = await apiFetch(THEME_READ_PATH, { method: "POST", body: form, signal });
  return (await readJson<{ runId: string }>(res, THEME_READ_PATH)).runId;
}

/** Maps each settings key to its wire shape. */
export interface SettingShapes {
  orchestrator: OrchestratorSetting;
  limits: LimitsSetting;
  pipeline_cost_cap: PipelineCostCapSetting;
  skills: SkillsSetting;
  sandbox: SandboxSetting;
  queue: QueueSetting;
  dialogue: DialogueSetting;
  deployment: DeploymentSetting;
  primary_provider: PrimaryProviderSetting;
  pipeline_data_flow: PipelineDataFlowSetting;
  trace: TraceSetting;
  spec_review: SpecReviewSetting;
  series: SeriesSetting;
  preconditions: PreconditionsSetting;
  branch_cleanup: BranchCleanupSetting;
  tickets: TicketsSetting;
  holds: HoldsSetting;
  pocs: PocsSetting;
  theme: ThemeSetting;
}

export type SettingValue = SettingShapes[SettingKey];

/** Read one settings singleton's current value. */
export async function fetchSetting<K extends SettingKey>(
  key: K,
  signal?: AbortSignal,
): Promise<SettingShapes[K]> {
  return getJson<SettingShapes[K]>(`/api/config/settings/${key}`, signal);
}

/** 2026-11-28-9bd1: what one settings singleton holds when nobody set it — a group page counts
 *  each section's differences from it. */
export async function fetchSettingDefault<K extends SettingKey>(
  key: K,
  signal?: AbortSignal,
): Promise<SettingShapes[K]> {
  return getJson<SettingShapes[K]>(`/api/config/settings/${key}/default`, signal);
}

/** Save one settings singleton. The backend records an attributed version and bumps
 *  the config epoch so the change applies live. Returns the persisted value. */
export async function saveSetting<K extends SettingKey>(
  key: K,
  value: SettingShapes[K],
  signal?: AbortSignal,
): Promise<SettingShapes[K]> {
  const res = await apiFetch(`/api/config/settings/${key}`, {
    method: "PUT",
    headers: { "content-type": "application/json" },
    body: JSON.stringify(value),
    signal,
  });
  if (!res.ok) {
    const body = (await res.json().catch(() => ({}))) as { error?: string };
    throw new Error(body.error ?? `HTTP ${res.status}`);
  }
  return (await res.json()) as SettingShapes[K];
}

export async function fetchChanges(signal?: AbortSignal): Promise<ConfigChange[]> {
  return getJson<ConfigChange[]>(`/api/config/changes`, signal);
}

export async function revertChange(id: string, signal?: AbortSignal): Promise<void> {
  const path = `/api/config/changes/${encodeURIComponent(id)}/revert`;
  const res = await apiFetch(path, { method: "POST", signal });
  if (!res.ok) throw await refused(res, path);
}

// 2026-11-30-9f35a/b: a project's own secrets. Write-only: a value goes to the server in the PUT's body and nothing the
// server answers carries one back — GET names the stored names (who set each, when) and every place of the project that
// references a secret, with where its value comes from. A write runs as a project-secrets run, whose line comes back.

export type ProjectSecretSource = "project" | "installation" | "unreadable" | "missing";

export interface ProjectSecretState {
  name: string;
  setBy: string;
  setAt: string;
  /** The running master keys can open the stored value. */
  readable: boolean;
}

export interface ProjectSecretReferenceView {
  field: string;
  name: string;
  source: ProjectSecretSource;
  /** A project value overrides an installation value of the same name. */
  shadows: boolean;
}

export interface ProjectSecretsView {
  secrets: ProjectSecretState[];
  references: ProjectSecretReferenceView[];
}

export interface ProjectSecretsChange {
  set?: { name: string; value: string }[];
  delete?: string[];
}

export interface ProjectSecretsWritten {
  runId: string;
  line: string;
}

function projectSecretsPath(project: string): string {
  return `/api/projects/${encodeURIComponent(project)}/secrets`;
}

/** The refusal the route words (text/plain) is kept as the error's reason, so the tab shows the server's sentence. */
async function projectSecretsRefusal(res: Response, path: string): Promise<Error> {
  if (res.status === 401 || res.status === 403) return refused(res, path);
  const text = (await res.text().catch(() => "")).trim();
  return new ApiResponseError(path, res.status, `HTTP ${res.status}${text ? ` — ${text}` : ""}`, text || null);
}

export async function getProjectSecrets(project: string, signal?: AbortSignal): Promise<ProjectSecretsView> {
  const path = projectSecretsPath(project);
  const res = await apiFetch(path, { signal });
  if (!res.ok) throw await projectSecretsRefusal(res, path);
  return readJson<ProjectSecretsView>(res, path);
}

export async function putProjectSecrets(
  project: string, change: ProjectSecretsChange, signal?: AbortSignal,
): Promise<ProjectSecretsWritten> {
  const path = projectSecretsPath(project);
  const res = await apiFetch(path, {
    method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(change), signal,
  });
  if (!res.ok) throw await projectSecretsRefusal(res, path);
  return readJson<ProjectSecretsWritten>(res, path);
}
