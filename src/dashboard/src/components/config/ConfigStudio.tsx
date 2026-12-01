"use client";

import { useEffect, useRef, useState } from "react";
import type { ConfigEntityKind, PocTargetSetting, ProjectMachine, StudioEntity } from "@/lib/configApi";
import { ConfigStoreNotEmptyError, fetchConfigExportYml, fetchSetting, importConfigYml } from "@/lib/configApi";
import { EntityCard } from "./EntityCard";
import { EntityDrawer } from "./EntityDrawer";
import { ChangesView } from "./ChangesView";
import { RepoInventory } from "./RepoInventory";
import { blankEntity, ENTITY_EMPTY_KEY, ENTITY_ICON, ENTITY_LABEL_KEY, ENTITY_SINGULAR_KEY, ENTITY_SUBTITLE } from "./entities";
import { useCapabilities } from "./useCapabilities";
import { useConfigCatalogContext } from "./ConfigCatalogProvider";
import { refusalIn } from "@/lib/apiResponse";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { ConfirmDialog, useConfirmDialog } from "@/components/dialog/ConfirmDialog";
import { fetchSecretValues, type SecretValueState } from "@/lib/secretValuesApi";
import { useT } from "@/hooks/useT";

// p0345: the Configuration studio — the catalog of the editable entity kinds
// plus the Changes audit view. It loads the whole catalog once (the FK pickers
// need every list), renders the active kind's cards with a New button, and
// drives the create/edit drawer. The section is supplied by the route.
// p0343c (pixel identity): emits the config-studio.html DOM verbatim — the
// .m-head title row with the green "New X" .btn, the dashed .yaml-note thesis
// with the working agentsmith.yml export, the .list of .ecard cards, and the
// mock .empty state.

export type StudioSection = ConfigEntityKind | "changes";

interface DrawerState {
  kind: ConfigEntityKind;
  initial: StudioEntity;
  isNew: boolean;
}

export function ConfigStudio({ section }: { section: StudioSection }) {
  // p0353: the SHARED catalog instance (provided in the shell layout) — reload()
  // here also refreshes the left rail's count badges, not just this pane.
  const t = useT();
  const { catalog, inheritedSandbox, loading, error, reload } = useConfigCatalogContext();
  // p0345c: the capabilities descriptor is loaded ONCE (module-cached) and
  // feeds every type/provider/strategy dropdown in the drawer forms.
  const { capabilities } = useCapabilities();
  const [drawer, setDrawer] = useState<DrawerState | null>(null);
  const refusal = refusalIn(error);

  const openNew = (kind: ConfigEntityKind) =>
    setDrawer({ kind, initial: blankEntity(kind), isNew: true });
  const openEdit = (kind: ConfigEntityKind, entity: StudioEntity) =>
    setDrawer({ kind, initial: entity, isNew: false });

  const onSaved = () => {
    setDrawer(null);
    void reload();
  };

  return (
    <div className="mock-shell mock-config" data-testid="config-studio">
      <main className="main">
        <div className="m-head">
          <div className="mt">
            <h1>{section === "changes" ? t("config.nav.changes") : t(ENTITY_LABEL_KEY[section])}</h1>
            <div className="msub">
              {section === "changes"
                ? t("config.changes.sub")
                : t(ENTITY_SUBTITLE[section])}
            </div>
          </div>
          {section !== "changes" && (
            <button
              type="button"
              className="btn primary"
              onClick={() => openNew(section)}
              data-testid={`config-new-${section}`}
            >
              <svg width="14" height="14" viewBox="0 0 16 16" fill="none" aria-hidden="true">
                <path d="M8 3v10M3 8h10" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
              </svg>
              {t("config.drawer.new", { kind: t(ENTITY_SINGULAR_KEY[section]) })}
            </button>
          )}
        </div>

        <ThesisNote reload={reload} />

        {refusal ? (
          <RefusalSurface refusal={refusal} surface={t("config.catalog.surface")} />
        ) : (
          error && (
            <p data-testid="config-load-error" className="msub" style={{ color: "var(--bad)" }}>
              {t("config.catalog.loadFailed", { message: error.message })}
            </p>
          )
        )}

        {section === "changes" ? (
          <ChangesView onReverted={reload} />
        ) : (
          <EntityCatalog
            kind={section}
            loading={loading}
            catalog={catalog}
            onEdit={(entity) => openEdit(section, entity)}
            drawerOpen={drawer !== null}
          />
        )}

        {drawer && (
          <EntityDrawer
            kind={drawer.kind}
            initial={drawer.initial}
            isNew={drawer.isNew}
            catalog={catalog}
            capabilities={capabilities}
            inheritedSandbox={inheritedSandbox}
            onClose={() => setDrawer(null)}
            onSaved={onSaved}
          />
        )}
      </main>
    </div>
  );
}

// p0343b: the mock's thesis note — the catalog IS the source of truth, and the
// export renders it as a loader-round-trippable agentsmith.yml on demand.
// p0352: the import is the inverse — upload an agentsmith.yml straight into the
// DB store (guarded: a non-empty store confirms an overwrite first).
function ThesisNote({ reload }: { reload: () => void | Promise<void> }) {
  const t = useT();
  const [exporting, setExporting] = useState(false);
  const [exportError, setExportError] = useState<Error | null>(null);
  const [importing, setImporting] = useState(false);
  const [importMsg, setImportMsg] = useState<string | null>(null);
  const [importError, setImportError] = useState<Error | null>(null);
  const fileRef = useRef<HTMLInputElement>(null);
  // 2026-10-08-e8b9i: the overwrite is asked in the page's own dialog, not the browser's.
  const confirmation = useConfirmDialog();

  const onExport = async () => {
    setExporting(true);
    setExportError(null);
    try {
      const yml = await fetchConfigExportYml();
      const url = URL.createObjectURL(new Blob([yml], { type: "text/yaml" }));
      const a = document.createElement("a");
      a.href = url;
      a.download = "agentsmith.yml";
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setExportError(err as Error);
    } finally {
      setExporting(false);
    }
  };

  const runImport = async (yaml: string, force: boolean) => {
    const { imported, dropped } = await importConfigYml(yaml, force);
    const notKept = dropped.map((d) => `${d.path} (${d.reason})`).join("; ");
    setImportMsg(
      dropped.length === 0
        ? t("config.import.done", { count: imported })
        : t("config.import.doneWithDropped", { count: imported, dropped: notKept }),
    );
    await reload();
  };

  const onFile = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    e.target.value = ""; // let the same file be picked again after an error
    if (!file) return;
    setImporting(true);
    setImportError(null);
    setImportMsg(null);
    try {
      const yaml = await file.text();
      try {
        await runImport(yaml, false);
      } catch (err) {
        if (err instanceof ConfigStoreNotEmptyError) {
          // Not busy while the person decides; busy again only once they chose to overwrite.
          setImporting(false);
          const overwrite = await confirmation.ask(t("config.import.overwriteQuestion", { message: err.message || t("config.import.notEmpty") }), {
            confirmLabel: t("config.import.overwrite"), cancelLabel: t("config.import.keep"),
          });
          if (!overwrite) return;
          setImporting(true);
          await runImport(yaml, true);
        } else {
          throw err;
        }
      }
    } catch (err) {
      setImportError(err as Error);
    } finally {
      setImporting(false);
    }
  };

  return (
    <div className="yaml-note" data-testid="config-thesis-note">
      <span>◇</span>
      <div>
        {t("config.thesis.text")} <b>{t("config.thesis.bold")}</b>
      </div>
      {exportError && (
        <span data-testid="config-export-error" style={{ color: "var(--bad)" }}>
          {t("config.export.failed", { message: exportError.message })}
        </span>
      )}
      {importError && (
        <span data-testid="config-import-error" style={{ color: "var(--bad)" }}>
          {t("config.import.failed", { message: importError.message })}
        </span>
      )}
      {importMsg && (
        <span data-testid="config-import-ok" style={{ color: "var(--ok)" }}>
          {importMsg}
        </span>
      )}
      <input
        ref={fileRef}
        type="file"
        accept=".yml,.yaml,text/yaml"
        style={{ display: "none" }}
        onChange={(e) => void onFile(e)}
        data-testid="config-import-file"
      />
      <button
        type="button"
        className="btn pull"
        onClick={() => fileRef.current?.click()}
        disabled={importing}
        data-testid="config-import-yml"
      >
        {importing ? t("config.import.running") : t("config.import.button")}
      </button>
      <button
        type="button"
        className="btn"
        onClick={() => void onExport()}
        disabled={exporting}
        data-testid="config-export-yml"
      >
        {exporting ? t("config.export.running") : t("config.export.button")}
      </button>
      <ConfirmDialog {...confirmation.dialog} />
    </div>
  );
}

function EntityCatalog({
  kind,
  loading,
  catalog,
  onEdit,
  drawerOpen,
}: {
  kind: ConfigEntityKind;
  loading: boolean;
  catalog: ReturnType<typeof useConfigCatalogContext>["catalog"];
  onEdit: (entity: StudioEntity) => void;
  drawerOpen: boolean;
}) {
  const t = useT();
  const items = catalog[kind];
  const { targets: pocTargets, machine: pocMachine } = useSecretPocs(kind === "secrets");
  // 2026-11-25-9992d: the feeds live on the projects, so a secret card reads them from the catalog.
  const registries = catalog.projects.flatMap((p) => p.registries ?? []);
  const secretStates = useSecretValueStates(kind === "secrets", catalog.secrets, drawerOpen);
  const cards = loading ? (
    <div className="empty">{t("config.loading")}</div>
  ) : items.length === 0 ? (
    <div className="empty" data-testid={`config-empty-${kind}`}>
      <div className="ei">{ENTITY_ICON[kind]}</div>
      {t(ENTITY_EMPTY_KEY[kind])}
    </div>
  ) : (
    items.map((entity) => (
      <EntityCard
        key={entity.id}
        kind={kind}
        entity={entity}
        catalog={catalog}
        onEdit={() => onEdit(entity)}
        registries={registries}
        pocTargets={pocTargets}
        pocMachine={pocMachine}
        secretState={kind === "secrets" ? stateOf(secretStates, entity.id) : null}
      />
    ))
  );

  // p0345c: the Repositories page shows BOTH worlds — the per-connection
  // DISCOVERED inventory (read-only, referenced-by badges) above the legacy
  // standalone catalog under its own section rule.
  if (kind === "repos") {
    return (
      <div data-testid="config-catalog-repos">
        <section>
          <div className="section-head">
            <h2>{t("config.repos.discovered.title")}</h2>
            <span className="sh-sub">{t("config.repos.discovered.sub")}</span>
          </div>
          {loading ? (
            <div className="empty">{t("config.loading")}</div>
          ) : (
            <RepoInventory connections={catalog.connections} projects={catalog.projects} />
          )}
        </section>
        <section>
          <div className="section-head">
            <h2>{t("config.repos.standalone.title")}</h2>
            <span className="sh-sub">{t("config.repos.standalone.sub")}</span>
          </div>
          <div className="list">{cards}</div>
        </section>
      </div>
    );
  }

  return (
    <div className="list" data-testid={`config-catalog-${kind}`}>
      {cards}
    </div>
  );
}

// 2026-11-18-dafc: a registry token references a secret too, so each card can say which feed uses it.
// 2026-11-23-78d7: the secrets list reads where each value comes from once, not per card, and again when the
// catalog reloads or the drawer closes (a value set in the drawer changes it). A failed read leaves the source out.
function useSecretValueStates(active: boolean, secrets: unknown, drawerOpen: boolean): SecretValueState[] {
  const [states, setStates] = useState<SecretValueState[]>([]);
  useEffect(() => {
    if (!active || drawerOpen) return;
    const ctl = new AbortController();
    fetchSecretValues(ctl.signal)
      .then((view) => setStates(view.secrets))
      .catch(() => {});
    return () => ctl.abort();
  }, [active, secrets, drawerOpen]);
  return states;
}

function stateOf(states: SecretValueState[], id: string): SecretValueState | null {
  return states.find((s) => s.name.toLowerCase() === id.toLowerCase()) ?? null;
}

// 2026-11-23-933de: the pocs setting, whose targets' Argo CD tokens are secrets too (3515a). A failed read leaves them out.
// 2026-11-30-a950: and its machine identity's secrets.
function useSecretPocs(active: boolean): { targets: PocTargetSetting[]; machine: ProjectMachine | null } {
  const [pocs, setPocs] = useState<{ targets: PocTargetSetting[]; machine: ProjectMachine | null }>({ targets: [], machine: null });
  useEffect(() => {
    if (!active) return;
    const ctl = new AbortController();
    fetchSetting("pocs", ctl.signal)
      .then((p) => setPocs({ targets: p?.targets ?? [], machine: p?.machine ?? null }))
      .catch(() => {});
    return () => ctl.abort();
  }, [active]);
  return pocs;
}
