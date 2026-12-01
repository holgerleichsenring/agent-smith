"use client";

import { useState, type HTMLAttributes } from "react";
import type { ConfigEntityKind, PocTargetSetting, ProjectMachine, RegistryEntry, StudioEntity } from "@/lib/configApi";
import type {
  StudioAgent,
  StudioConnection,
  StudioDesignSource,
  StudioMcpServer,
  StudioProject,
  StudioRepo,
  StudioSecret,
  StudioTracker,
} from "@/lib/configApi";
import { ENTITY_BADGE, ENTITY_ICON } from "./entities";
import { FieldBlock } from "./primitives";
import type { ConfigCatalog } from "./useConfigCatalog";
import { resolves, resolveRepoRef, unfinishedTemplates } from "./integrity";
import { ProjectInitAction } from "@/components/system/ProjectInitAction";
import { ProjectGraph } from "./ProjectGraph";
import type { SecretValueState } from "@/lib/secretValuesApi";
import { useDateLocale, useT } from "@/hooks/useT";
import type { T } from "@/lib/i18n/translate";

// p0345/p0343c (pixel identity): one entity card in the config-studio.html
// .ecard DOM — .ec-top (icon block, mono id, sub line, type badge + "edit ›"),
// .fields field-block strips. Clicking anywhere opens the edit drawer.
// 2026-09-16-bedc: a project card has NO body. Its wiring is the graph behind its own
// control; the flat chip row that used to sit here was the second copy of it, left in
// place because 942a described an addition where a replacement was meant.

export function EntityCard({
  kind,
  entity,
  catalog,
  onEdit,
  registries = [],
  pocTargets = [],
  pocMachine = null,
  secretState = null,
}: {
  kind: ConfigEntityKind;
  entity: StudioEntity;
  catalog: ConfigCatalog;
  onEdit: () => void;
  /** 2026-11-18-dafc: the registries setting, so a secret card can name the feeds using it. */
  registries?: RegistryEntry[];
  /** 2026-11-23-933de: the PoC targets, so a secret card can name the targets whose Argo CD token it is (3515a). */
  pocTargets?: PocTargetSetting[];
  /** 2026-11-30-a950: the PoCs' machine identity, so a secret card can name it as a user. */
  pocMachine?: ProjectMachine | null;
  /** 2026-11-23-78d7: where this secret's value comes from; null while unknown or when the read failed. */
  secretState?: SecretValueState | null;
}) {
  // 2026-09-16-942a: a project card expands into the graph of what it is wired to.
  // 2026-09-16-d7c3: and the ROW is what expands it. The card used to be one big edit
  // button that also contained buttons — invalid for role=button, and it put editing on
  // the surface an operator hits by accident while the disclosure hid behind a control
  // labelled "wiring" that nobody would click. The row is a real button now, .ec-right is
  // its sibling, and Edit is the only route into the editor. The other six kinds keep the
  // whole-card click: their sub-line is prose, not a mark row, and nothing asked for it.
  const t = useT();
  const [expanded, setExpanded] = useState(false);
  const isProject = kind === "projects";
  const graphId = `config-card-graph-panel-${entity.id}`;
  // 2026-09-16-d7c3: the Enter handler never had a target guard, so it fired for any
  // descendant — Enter on a control inside the card ran the control AND opened the editor.
  const rootProps: HTMLAttributes<HTMLDivElement> = isProject
    ? {}
    : {
        role: "button",
        tabIndex: 0,
        onClick: onEdit,
        onKeyDown: (e) => {
          if (e.key === "Enter" && e.target === e.currentTarget) onEdit();
        },
      };
  return (
    <div
      data-testid={`config-card-${kind}-${entity.id}`}
      className={isProject ? "ecard inert" : "ecard"}
      data-expanded={expanded ? "true" : "false"}
      {...rootProps}
    >
      <div className="ec-top">
        {isProject ? (
          // The disclosure carries the icon, the id and the marks — one row, phrasing
          // content only, so a real <button> may host it. .ec-right stays OUTSIDE it.
          <button
            type="button"
            className="ec-disclosure"
            aria-expanded={expanded}
            aria-controls={graphId}
            data-testid={`config-card-disclosure-${entity.id}`}
            onClick={() => setExpanded((x) => !x)}
          >
            <span className="chev" aria-hidden="true">
              {expanded ? "▾" : "▸"}
            </span>
            <span className="ec-ic">{ENTITY_ICON[kind]}</span>
            <span className="ec-id row">
              <span className="ec-name">{entity.id}</span>
              <SubLine kind={kind} entity={entity} catalog={catalog} registries={registries} pocTargets={pocTargets} pocMachine={pocMachine} secretState={secretState} />
            </span>
          </button>
        ) : (
          <>
            <div className="ec-ic">{ENTITY_ICON[kind]}</div>
            <div className="ec-id">
              <div className="ec-name">{entity.id}</div>
              <SubLine kind={kind} entity={entity} catalog={catalog} registries={registries} pocTargets={pocTargets} pocMachine={pocMachine} secretState={secretState} />
            </div>
          </>
        )}
        <div className="ec-right">
          {/* p0489: a project can be asked to initialize itself right here. */}
          {isProject && <ProjectInitAction project={entity.id} />}
          {/* 2026-09-16-b706: a project card carries no badge. It showed the declared pipeline
              list joined, and the literal "project" when that list was empty — so on a page of
              nothing but projects it said nothing, and when it said anything it was the list
              2026-09-16-74a2 stopped asking an operator to author. The marks carry every fact
              this card has. Every other kind's badge names something its card does not
              otherwise carry. */}
          {!isProject && (
            <span className="tybadge" data-testid={`config-card-badge-${entity.id}`}>
              {typeBadge(t, kind, entity)}
            </span>
          )}
          <button
            type="button"
            className={isProject ? "pick" : "edit-hint"}
            data-testid={`config-card-edit-${entity.id}`}
            onClick={(e) => {
              e.stopPropagation();
              onEdit();
            }}
          >
            {isProject ? t("config.card.edit") : t("config.card.editHint")}
          </button>
        </div>
      </div>
      <CardBody kind={kind} entity={entity} catalog={catalog} />
      {isProject && expanded && (
        <div className="pgraph-wrap" id={graphId}>
          <ProjectGraph project={entity as StudioProject} catalog={catalog} />
        </div>
      )}
    </div>
  );
}

function typeBadge(t: T, kind: ConfigEntityKind, entity: StudioEntity): string {
  switch (kind) {
    case "agents":
      return (entity as StudioAgent).provider || t(ENTITY_BADGE.agents);
    case "trackers":
      return (entity as StudioTracker).type || t(ENTITY_BADGE.trackers);
    case "connections":
      return (entity as StudioConnection).type || t(ENTITY_BADGE.connections);
    case "repos": {
      const r = entity as StudioRepo;
      return r.branch ? t("config.branch", { branch: r.branch }) : t(ENTITY_BADGE.repos);
    }
    case "projects":
      return t(ENTITY_BADGE.projects); // unreachable: a project card renders no badge (b706)
    case "mcp-servers":
      return (entity as StudioMcpServer).transport || t(ENTITY_BADGE["mcp-servers"]);
    case "design-sources":
      return (entity as StudioDesignSource).vendor || t(ENTITY_BADGE["design-sources"]);
    case "secrets":
      return t("config.card.envName");
  }
}

function SubLine({
  kind,
  entity,
  catalog,
  registries,
  pocTargets,
  pocMachine,
  secretState,
}: {
  kind: ConfigEntityKind;
  entity: StudioEntity;
  catalog: ConfigCatalog;
  registries: RegistryEntry[];
  pocTargets: PocTargetSetting[];
  pocMachine: ProjectMachine | null;
  secretState: SecretValueState | null;
}) {
  const t = useT();
  const locale = useDateLocale();
  switch (kind) {
    case "agents": {
      const a = entity as StudioAgent;
      return <div className="ec-sub">{a.keySecret ? t("config.card.secret", { secret: a.keySecret }) : t("config.card.noKeySecret")}</div>;
    }
    case "trackers": {
      const tracker = entity as StudioTracker;
      return <div className="ec-sub">{t("config.card.auth", { secret: tracker.authSecret || "—" })}</div>;
    }
    case "connections": {
      const c = entity as StudioConnection;
      return <div className="ec-sub">{t("config.card.auth", { secret: c.authSecret || "—" })}</div>;
    }
    case "repos": {
      const r = entity as StudioRepo;
      return <div className="ec-sub">{r.name || "—"}</div>;
    }
    case "projects":
      return <ProjectSubLine project={entity as StudioProject} catalog={catalog} />;
    case "mcp-servers": {
      const m = entity as StudioMcpServer;
      return <div className="ec-sub">{m.url || "—"}</div>;
    }
    case "design-sources": {
      const d = entity as StudioDesignSource;
      return <div className="ec-sub">{d.displayName || "—"}</div>;
    }
    case "secrets": {
      const s = entity as StudioSecret;
      const used = secretUsers(t, catalog, registries, s.id, pocTargets, pocMachine);
      const source = secretState ? secretSource(t, locale, secretState) : null;
      return (
        <div className="ec-sub" data-testid={`config-secret-redaction-${s.id}`}>
          {used.length > 0 ? t("config.card.usedBy", { users: used.join(", ") }) : t("config.card.notReferenced")}
          {source && <span data-testid={`config-secret-source-${s.id}`}> · {source}</span>}
        </div>
      );
    }
  }
}

// 2026-11-23-78d7: the card says where the value comes from, read from the secret-values state. A set, non-empty
// environment variable wins over a stored value, the same rule the resolver applies.
export function secretSource(t: T, locale: string, state: SecretValueState): string {
  if (state.fromEnvironment) {
    return t(state.stored ? "config.secret.source.environmentWins" : "config.secret.source.environment", {
      variable: state.variable,
    });
  }
  if (state.stored) {
    if (!state.stored.readable) return t("config.secret.source.unreadable");
    return t("config.secret.source.stored", {
      by: state.stored.setBy,
      date: new Date(state.stored.setAt).toLocaleDateString(locale),
    });
  }
  return t("config.secret.source.none");
}

// Which catalog entries reference this secret's env-name — real, client-derived
// from the same catalog the pickers use — plus the registries whose token names it
// (2026-11-18-dafc), as ${id} or the bare id, the way the loader resolves it — plus the PoC targets whose container
// registry pull token it was (2026-11-23-933de) — 2026-12-01-3515a: whose Argo CD token it is — matched the way the
// server folds secret names, ignoring case.
// 2026-11-30-a950: plus a catalog repository's auth, each project's machine identity and the PoCs' one — those were
// missing, so a secret only they used read "not referenced yet".
export function secretUsers(
  t: T, catalog: ConfigCatalog, registries: RegistryEntry[], id: string, pocTargets: PocTargetSetting[] = [],
  pocMachine: ProjectMachine | null = null,
): string[] {
  const same = (name: string | null | undefined) => !!name && name.trim().toLowerCase() === id.toLowerCase();
  const used: string[] = [];
  for (const a of catalog.agents) if (a.keySecret === id) used.push(a.id);
  for (const tracker of catalog.trackers) if (tracker.authSecret === id) used.push(tracker.id);
  for (const c of catalog.connections) if (c.authSecret === id) used.push(c.id);
  for (const m of catalog["mcp-servers"]) if (m.authSecret === id) used.push(m.id);
  for (const d of catalog["design-sources"]) if (d.authSecret === id) used.push(d.id);
  for (const r of catalog.repos) if (same(r.authSecret)) used.push(r.id);
  for (const p of catalog.projects) {
    if (machineUses(p.machine, same)) used.push(t("config.card.machine", { project: p.id }));
  }
  if (machineUses(pocMachine, same)) used.push(t("config.card.pocMachine"));
  for (const r of registries) {
    const token = r.token.trim();
    if (token === id || token === `\${${id}}`) used.push(t("config.card.registry", { host: r.host }));
  }
  for (const target of pocTargets) {
    if (same(target.argo?.tokenSecret) || same(target.registry?.pushPassword) || same(target.gitopsPushSecret)) used.push(t("config.card.pocTarget", { name: target.name })); // ebf3b: + push password
  }
  return used;
}

/** 2026-11-30-a950: a machine identity names a secret per hoster. */
function machineUses(machine: ProjectMachine | null | undefined, same: (name: string | null | undefined) => boolean): boolean {
  return !!machine && [machine.github, machine.gitlab, machine.azureDevops].some((hoster) => same(hoster?.auth));
}

function CardBody({
  kind,
  entity,
  catalog,
}: {
  kind: ConfigEntityKind;
  entity: StudioEntity;
  catalog: ConfigCatalog;
}) {
  const t = useT();
  switch (kind) {
    case "agents": {
      const a = entity as StudioAgent;
      // p0343b: list the model roles ACTUALLY present on the entry.
      // 2026-09-30-62bab: a role names a catalog entry — show the entry's model and
      // deployment, or the bare name when the catalog does not declare it.
      const roles = Object.entries(a.models).filter(([, name]) => name);
      return (
        <div className="fields">
          {roles.map(([role, name], i) => {
            const entry = a.catalog?.[name];
            return (
              <div className="f" key={role} data-testid={`config-card-model-${a.id}-${role}`}>
                <span className="fl">{t("config.card.roleModel", { role })}</span>
                <span className={i === 0 ? "fv link" : "fv"}>
                  {entry ? entry.model : name}
                  {entry?.deployment ? ` (${entry.deployment})` : ""}
                </span>
              </div>
            );
          })}
          <div className="f" data-testid={`config-card-key-${a.id}`}
            data-resolved={!a.keySecret || resolves(catalog, "secrets", a.keySecret) ? "true" : "false"}
          >
            <span className="fl">{t("config.agent.keySecret")}</span>
            <span
              className="fv"
              style={
                a.keySecret && !resolves(catalog, "secrets", a.keySecret)
                  ? { color: "var(--bad)" }
                  : undefined
              }
            >
              {a.keySecret || "—"}
            </span>
          </div>
        </div>
      );
    }
    case "trackers": {
      const tracker = entity as StudioTracker;
      // p0345c: tracker fields are per-type — show what the entry carries.
      return (
        <div className="fields">
          <FieldBlock label={t("config.card.organisation")}>{tracker.organization || "—"}</FieldBlock>
          <FieldBlock label={t("config.card.project")}>{tracker.project || "—"}</FieldBlock>
          {tracker.url && <FieldBlock label={t("config.card.url")}>{tracker.url}</FieldBlock>}
          <div className="f" data-resolved={resolves(catalog, "secrets", tracker.authSecret) ? "true" : "false"}>
            <span className="fl">{t("config.card.authLabel")}</span>
            <span
              className="fv"
              style={!resolves(catalog, "secrets", tracker.authSecret) ? { color: "var(--bad)" } : undefined}
            >
              {tracker.authSecret || "—"}
            </span>
          </div>
        </div>
      );
    }
    case "connections": {
      const c = entity as StudioConnection;
      return (
        <div className="fields">
          <FieldBlock label={t("config.card.organisation")}>{c.organization || "—"}</FieldBlock>
          <FieldBlock label={t("config.card.project")}>{c.project || "—"}</FieldBlock>
          <FieldBlock label={t("config.card.defaultBranch")}>{c.defaultBranch || "—"}</FieldBlock>
          <div
            className="f"
            data-testid={`config-card-connection-auth-${c.id}`}
            data-resolved={resolves(catalog, "secrets", c.authSecret) ? "true" : "false"}
          >
            <span className="fl">{t("config.card.authLabel")}</span>
            <span
              className="fv"
              style={!resolves(catalog, "secrets", c.authSecret) ? { color: "var(--bad)" } : undefined}
            >
              {c.authSecret || "—"}
            </span>
          </div>
        </div>
      );
    }
    case "repos":
      return null; // the mock repo card is ec-top only (name in the sub line)
    case "projects":
      // 2026-09-16-bedc: the graph behind the card's own control is the wiring. This case
      // drew a second one, a flat chip row, unconditionally — the very shape 942a's graph
      // was built to replace, left beside it because that spec described an addition.
      return null;

    case "mcp-servers": {
      const m = entity as StudioMcpServer;
      return (
        <div className="fields">
          <FieldBlock label={t("config.card.transport")}>{m.transport || "—"}</FieldBlock>
          <div className="f" data-resolved={resolves(catalog, "secrets", m.authSecret) ? "true" : "false"}>
            <span className="fl">{t("config.card.authLabel")}</span>
            <span
              className="fv"
              style={!resolves(catalog, "secrets", m.authSecret) ? { color: "var(--bad)" } : undefined}
            >
              {m.authSecret || "—"}
            </span>
          </div>
        </div>
      );
    }
    case "design-sources": {
      // 2026-10-01-7f7aa: the secret's NAME — the token is never sent to this client.
      const d = entity as StudioDesignSource;
      return (
        <div className="fields">
          <FieldBlock label={t("config.card.vendor")}>{d.vendor || "—"}</FieldBlock>
          <div
            className="f"
            data-testid={`config-card-design-source-auth-${d.id}`}
            data-resolved={resolves(catalog, "secrets", d.authSecret) ? "true" : "false"}
          >
            <span className="fl">{t("config.card.authLabel")}</span>
            <span
              className="fv"
              style={!resolves(catalog, "secrets", d.authSecret) ? { color: "var(--bad)" } : undefined}
            >
              {d.authSecret || "—"}
            </span>
          </div>
        </div>
      );
    }
    case "secrets":
      return null; // the mock secret card is ec-top only (usage in the sub line)
  }
}

// p0345c truth-fix: the sub-line names the PIPELINE (once mislabeled "trigger") and, when
// set, the resolution strategy that routes tickets.
// 2026-09-15-9b3e: and what the project is built AFTER. A template was declarable and
// invisible on the card that summarises the project — its own function, because the switch
// above is long enough without a second clause inside one case.
/**
 * 2026-09-16-942a: the facts an operator scans. It said "0 pipelines" for a project that
 * runs perfectly well, because it counted a list that decides nothing about what a ticket
 * runs. It names the default pipeline — what actually answers when nothing routed — how a
 * ticket reaches the project, the repository count, and whether anything is unresolved.
 */
function ProjectSubLine({ project, catalog }: { project: StudioProject; catalog: ConfigCatalog }) {
  const t = useT();
  const templates = project.templates ?? [];
  const targets = [...new Set(templates.map((tpl) => tpl.project).filter(Boolean))];
  const pipeline = project.defaultPipeline || project.pipeline || "";
  const unresolved = unresolvedRefs(project, catalog);
  const unfinished = unfinishedTemplates(project).length;
  return (
    // 2026-09-16-bedc: one MARK per fact. It was four facts of different kinds separated by
    // the same character, so none could be found without reading all of them. The outer class
    // stays — it is shared by all seven kinds and a secret's summary is a sentence — and the
    // marks sit under one of their own.
    // 2026-09-16-d7c3: a span, not a div — the marks now sit inside the row's <button>,
    // whose content model is phrasing.
    <span className="ec-sub ec-marks">
      <span className="ec-mark" data-testid={`config-project-pipeline-${project.id}`}>
        {pipeline === "" ? t("config.card.noDefaultPipeline") : t("config.card.defaultPipeline", { pipeline })}
      </span>
      {project.resolution ? (
        <span className="ec-mark" data-testid={`config-project-resolution-${project.id}`}>
          {project.resolution.strategy} {project.resolution.value}
        </span>
      ) : null}
      <span className="ec-mark" data-testid={`config-project-repos-${project.id}`}>
        {t("config.card.repositories", { count: project.repos.length })}
      </span>
      {targets.length > 0 ? (
        <span className="ec-mark" data-testid={`config-project-templates-${project.id}`}>
          {t("config.card.builtAfter", { targets: targets.join(", ") })}
        </span>
      ) : null}
      {/* Two different problems with two different fixes: a reference names a catalog entry
          that does not exist; an unfinished binding is one nobody finished typing. Counted
          as one number, neither could be acted on. */}
      {unfinished > 0 ? (
        <span className="ec-mark warn" data-testid={`config-project-unfinished-${project.id}`}>
          {t("config.card.templatesUnfinished", { count: unfinished })}
        </span>
      ) : null}
      {unresolved > 0 ? (
        <span className="ec-mark bad" data-testid={`config-project-unresolved-${project.id}`}>
          {t("config.card.unresolved", { count: unresolved })}
        </span>
      ) : null}
    </span>
  );
}

/** Every reference the card can judge without a call. An unfinished binding is NOT one. */
function unresolvedRefs(project: StudioProject, catalog: ConfigCatalog): number {
  let count = 0;
  if (!resolves(catalog, "agents", project.agent)) count++;
  if (!resolves(catalog, "trackers", project.tracker)) count++;
  for (const ref of project.repos) if (!resolveRepoRef(catalog, ref).ok) count++;
  // 2026-09-16-bedc: a template naming a project that does not exist is a reference like any
  // other. It was counted in neither bucket.
  for (const t of project.templates ?? [])
    if (t.project && !resolves(catalog, "projects", t.project)) count++;
  return count;
}
