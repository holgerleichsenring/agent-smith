"use client";

import { useEffect, useMemo, useState, type ChangeEvent } from "react";
import { checkThemeDraft, type ThemeSetting } from "@/lib/configApi";
import { refusalIn } from "@/lib/apiResponse";
import { previewAppearance, resolvedAppearance } from "@/lib/appearance";
import { writeStyle, type ThemeVariantName } from "@/lib/installationTheme";
import {
  BRAND_TOKENS, STATE_TOKENS, SURFACE_TOKENS, THEME_VARIANTS, brandNearState, colourEdit, editFrontmatter,
  previewStyleText, readDraft, readPalette, REQUIRED_TOKENS, shipsVariant, tokenKey, variantEdits, variantToEdit, type FrontmatterEdit,
} from "@/lib/themeDraft";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { useT } from "@/hooks/useT";
import { useSetting } from "./useSetting";
import { SETTING_ICON } from "./settings";
import { TOKEN_LABEL, VARIANT_LABEL, downloadDesignMd } from "./appearanceLabels";
import { storedThemeRead, ThemeFromScreenshots } from "./ThemeFromScreenshots";

// 2026-12-03-2ab4c: Config Studio → Appearance, under This installation. The installation's theme by hand: name,
// subtitle, logo, sidebar, and per variant the nine colours, the font and the radius. The pickers write only their own
// keys into the draft DESIGN.md; 'Edit DESIGN.md' shows the whole text. The draft previews live on this very page (its
// own style element, removed on leaving), the server checks it as a save would, and the browser adds one hint of its
// own: a brand that looks like a state colour. Save is the settings PUT; 'Back to codeably' saves an empty DESIGN.md.

export const PREVIEW_STYLE_ID = "theme-preview";
type AppearanceTab = "hand" | "shots";
const TABS: { key: AppearanceTab; label: "config.appearance.byHand" | "config.appearance.fromShots" }[] = [
  { key: "hand", label: "config.appearance.byHand" },
  { key: "shots", label: "config.appearance.fromShots" },
];
const CHECK_DELAY_MS = 400;

/** The logo's media type from its first base64 characters (PNG, JPEG, WebP — what the server accepts). */
function logoDataUrl(base64: string): string {
  const type = base64.startsWith("iVBOR") ? "image/png" : base64.startsWith("/9j/") ? "image/jpeg" : "image/webp";
  return `data:${type};base64,${base64}`;
}

export function AppearancePage() {
  const t = useT();
  const { value, loading, error, saving, saveError, save } = useSetting("theme");
  const [draft, setDraft] = useState<ThemeSetting | null>(null);
  const [variant, setVariant] = useState<ThemeVariantName>(() => resolvedAppearance());
  const [raw, setRaw] = useState(false);
  const [tab, setTab] = useState<AppearanceTab>("hand");
  const [shotsOpened, setShotsOpened] = useState(false);
  // A read started before leaving the page reopens on its own tab (storedThemeRead) — after mount, as storage is the
  // browser's and the first render must match the server's.
  useEffect(() => {
    if (storedThemeRead() === null) return;
    setTab("shots");
    setShotsOpened(true);
  }, []);
  const [problems, setProblems] = useState<string[] | null>(null);
  const [checkError, setCheckError] = useState<string | null>(null);
  const [states, setStates] = useState<Record<string, string>>({});

  useEffect(() => setDraft(value), [value]);

  const tokens = useMemo(() => readDraft(draft?.designMd ?? ""), [draft?.designMd]);
  const dirty = draft !== null && value !== null && JSON.stringify(draft) !== JSON.stringify(value);

  // The preview: the draft over everything while it differs from what is saved; gone on leaving or when it matches.
  useEffect(() => {
    writeStyle(PREVIEW_STYLE_ID, draft && dirty ? previewStyleText({ tokens, sidebar: draft.sidebar }) : "");
  }, [draft, dirty, tokens]);
  useEffect(() => () => writeStyle(PREVIEW_STYLE_ID, ""), []);

  // Previewing a variant shows it while the page is open — a preview, not a pin (review of 2ab4c): a theme re-read on
  // focus or save leaves it, and the profile menu's switch stays the person's. Leaving ends it.
  useEffect(() => () => previewAppearance(null), []);

  // The state colours are fixed: read from what the page shows for the variant being edited.
  useEffect(() => setStates(readPalette(variant, STATE_TOKENS)), [variant]);

  // The server's check, debounced: the rule a save runs, so the page and the save cannot disagree.
  useEffect(() => {
    if (!draft) return;
    if (!draft.designMd.trim()) {
      setProblems([]);
      setCheckError(null);
      return;
    }
    const controller = new AbortController();
    const timer = setTimeout(() => {
      checkThemeDraft(draft, controller.signal)
        .then((found) => {
          setProblems(found);
          setCheckError(null);
        })
        .catch((err: Error) => {
          if (err.name !== "AbortError") setCheckError(err.message);
        });
    }, CHECK_DELAY_MS);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [draft]);

  const loadRefusal = refusalIn(error);
  const header = (
    <div className="m-head">
      <div className="mt">
        <h1>
          <span aria-hidden="true" style={{ marginRight: 8 }}>{SETTING_ICON.theme}</span>
          {t("config.setting.theme")}
        </h1>
        <div className="msub">{t("config.setting.theme.sub")}</div>
      </div>
    </div>
  );

  if (loadRefusal || error || loading || !draft || !value) {
    return (
      <div className="mock-shell mock-config" data-testid="appearance-page">
        <main className="main">
          {header}
          {loadRefusal ? (
            <RefusalSurface refusal={loadRefusal} surface={t("config.settings.surface")} />
          ) : error ? (
            <p className="msub" style={{ color: "var(--bad)" }} data-testid="appearance-load-error">
              {t("config.settings.loadFailed", { message: error.message })}
            </p>
          ) : (
            <div className="empty">{t("config.loading")}</div>
          )}
        </main>
      </div>
    );
  }

  const patch = (next: Partial<ThemeSetting>) => setDraft({ ...draft, ...next });
  const edit = (edits: FrontmatterEdit[]) => patch({ designMd: editFrontmatter(draft.designMd, edits) });
  const ships = shipsVariant(tokens, variant);
  const near = ships ? brandNearState(tokens.colors[tokenKey("app-brand", variant)] ?? "", states) : null;
  const blocked = (problems?.length ?? 0) > 0;

  const chooseVariant = (next: ThemeVariantName) => {
    setVariant(next);
    previewAppearance(next);
  };

  const toggleVariant = (on: boolean) => edit(variantEdits(on, variant, on ? readPalette(variant, REQUIRED_TOKENS) : {}));

  const onLogo = (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => patch({ logo: String(reader.result).split(",")[1] ?? null });
    reader.readAsDataURL(file);
  };

  const download = () => downloadDesignMd(draft.designMd);

  // 2026-12-03-2ab4d: a draft read from screenshots replaces the form's DESIGN.md — no request; the operator saves it.
  const applyRead = (designMd: string) => {
    patch({ designMd });
    const next = variantToEdit(readDraft(designMd), variant);
    if (next !== variant) chooseVariant(next);
    setTab("hand");
  };

  const onSave = async (next: ThemeSetting) => {
    try {
      await save(next);
    } catch {
      /* saveError shows the server's sentence */
    }
  };

  const picker = (token: string) => {
    const hex = tokens.colors[tokenKey(token, variant)] ?? "";
    return (
      <label key={token} className="ap-field">
        {t(TOKEN_LABEL[token])}
        <span className="ap-col">
          <input
            type="color"
            value={/^#[0-9a-fA-F]{6}$/.test(hex) ? hex.toLowerCase() : "#000000"}
            onChange={(e) => edit([colourEdit(token, variant, e.target.value)])}
            data-testid={`appearance-colour-${token}`}
          />
          <code>{hex || "—"}</code>
        </span>
      </label>
    );
  };

  return (
    <div className="mock-shell mock-config" data-testid="appearance-page">
      <main className="main">
        {header}
        <div className="ap-grid">
          <section className="ap-card" aria-label={t(tab === "hand" ? "config.appearance.byHand" : "config.appearance.fromShots")}>
            <div className="dtabs ap-tabs" role="tablist" aria-label={t("config.appearance.tabs")}>
              {TABS.map(({ key, label }) => (
                <button
                  key={key} type="button" role="tab" aria-selected={tab === key}
                  className={tab === key ? "dtab on" : "dtab"}
                  onClick={() => {
                    setTab(key);
                    if (key === "shots") setShotsOpened(true);
                  }}
                  data-testid={`appearance-tab-${key}`}
                >
                  {t(label)}
                </button>
              ))}
            </div>
            {/* Review of 2ab4c: once opened, kept mounted and hidden on the other tab, so a read keeps its run. */}
            {shotsOpened && <div hidden={tab !== "shots"}><ThemeFromScreenshots onApply={applyRead} /></div>}
            {tab === "hand" && <>
            <div className="ap-fields">
              <label className="ap-field">
                {t("config.appearance.productName")}
                <input type="text" value={draft.productName ?? ""} onChange={(e) => patch({ productName: e.target.value || null })} data-testid="appearance-product-name" />
              </label>
              <label className="ap-field">
                {t("config.appearance.subtitle")}
                <input type="text" value={draft.subtitle ?? ""} onChange={(e) => patch({ subtitle: e.target.value || null })} data-testid="appearance-subtitle" />
              </label>
              <div className="ap-field">
                <label htmlFor="appearance-logo">{t("config.appearance.logo")}</label>
                <span className="ap-col">
                  {draft.logo ? <img className="ap-logo" src={logoDataUrl(draft.logo)} alt="" /> : <span className="ap-logo" aria-hidden="true" />}
                  <input id="appearance-logo" type="file" accept="image/png,image/jpeg,image/webp" onChange={onLogo} data-testid="appearance-logo" />
                  {draft.logo && (
                    <button type="button" className="btn" onClick={() => patch({ logo: null })} data-testid="appearance-logo-remove">
                      {t("config.appearance.logoRemove")}
                    </button>
                  )}
                </span>
              </div>
              <label className="ap-field">
                {t("config.appearance.editingVariant")}
                <select value={variant} onChange={(e) => chooseVariant(e.target.value as ThemeVariantName)} data-testid="appearance-variant">
                  {THEME_VARIANTS.map((v) => <option key={v} value={v}>{t(VARIANT_LABEL[v])}</option>)}
                </select>
              </label>
              <label className="ap-field">
                {t("config.appearance.sidebar")}
                <select value={draft.sidebar} onChange={(e) => patch({ sidebar: e.target.value })} data-testid="appearance-sidebar">
                  <option value="neutral">{t("config.appearance.sidebar.neutral")}</option>
                  <option value="brand">{t("config.appearance.sidebar.brand")}</option>
                </select>
              </label>
              <label className="ap-field">
                {t("config.appearance.radius")}
                <input
                  type="number" min={0} max={32}
                  value={tokens.radiusPx ?? ""}
                  onChange={(e) => edit([{ path: ["rounded", "md"], value: e.target.value === "" ? null : `${Number(e.target.value)}px` }])}
                  data-testid="appearance-radius"
                />
              </label>
              <label className="ap-field">
                {t("config.appearance.font")}
                <input
                  type="text"
                  value={tokens.fontFamily ?? ""}
                  onChange={(e) => edit([{ path: ["typography", "body-sm", "fontFamily"], value: e.target.value || null }])}
                  data-testid="appearance-font"
                />
              </label>
            </div>

            <label className="ap-ship">
              <input type="checkbox" checked={ships} onChange={(e) => toggleVariant(e.target.checked)} data-testid="appearance-ships" />
              {t("config.appearance.ships", { variant: t(VARIANT_LABEL[variant]) })}
            </label>
            {ships && <>
              <div className="ap-sub">{t("config.appearance.brand")}</div>
              <div className="ap-fields">{BRAND_TOKENS.map(picker)}</div>
              <div className="ap-sub">{t("config.appearance.surfaces")}</div>
              <div className="ap-fields">{SURFACE_TOKENS.map(picker)}</div>
            </>}
            <div className="ap-sub">{t("config.appearance.states")}</div>
            <div className="ap-fields locked" data-testid="appearance-states">
              {STATE_TOKENS.map((token) => (
                <div key={token} className="ap-field">
                  {t(TOKEN_LABEL[token])}
                  <span className="ap-col">
                    <span className="ap-swatch" style={{ background: `var(--color-${token})` }} aria-hidden="true" />
                    <code>{states[token] ?? ""}</code>
                  </span>
                </div>
              ))}
            </div>

            <div className="ap-actions">
              <button type="button" className="btn" aria-expanded={raw} onClick={() => setRaw(!raw)} data-testid="appearance-raw-toggle">
                {t("config.appearance.editRaw")}
              </button>
              <button type="button" className="btn" onClick={download} disabled={!draft.designMd} data-testid="appearance-download">
                {t("config.appearance.download")}
              </button>
            </div>
            {raw && (
              <textarea
                className="ap-raw"
                aria-label="DESIGN.md"
                spellCheck={false}
                value={draft.designMd}
                onChange={(e) => patch({ designMd: e.target.value })}
                data-testid="appearance-raw"
              />
            )}
            </>}
          </section>

          <section className="ap-card" aria-labelledby="appearance-checks">
            <h2 id="appearance-checks">{t("config.appearance.checks")}</h2>
            <ul className="ap-checks" data-testid="appearance-checks">
              {checkError ? (
                <li className="bad"><span className="ap-mark">✕</span><span>{t("config.appearance.checkFailed", { message: checkError })}</span></li>
              ) : problems === null ? (
                <li><span className="ap-mark">…</span><span>{t("config.appearance.checking")}</span></li>
              ) : problems.length === 0 ? (
                <li className="ok" data-testid="appearance-check-ok">
                  <span className="ap-mark">✓</span>
                  <span>{t("config.appearance.allPass")}<small>{t("config.appearance.allPass.detail")}</small></span>
                </li>
              ) : (
                problems.map((problem) => (
                  <li key={problem} className="bad" data-testid="appearance-problem">
                    <span className="ap-mark">✕</span><span>{problem}</span>
                  </li>
                ))
              )}
              {ships && (near ? (
                <li className="warn" data-testid="appearance-state-hint">
                  <span className="ap-mark">!</span>
                  <span>
                    {t("config.appearance.nearState", { state: t(TOKEN_LABEL[near.state]), deltaE: near.deltaE.toFixed(0) })}
                    <small>{t("config.appearance.nearState.detail")}</small>
                  </span>
                </li>
              ) : (
                <li className="ok">
                  <span className="ap-mark">✓</span>
                  <span>{t("config.appearance.distinct")}<small>{t("config.appearance.nearState.detail")}</small></span>
                </li>
              ))}
            </ul>
            <div className="ap-actions">
              <button
                type="button" className="btn primary"
                onClick={() => void onSave(draft)}
                disabled={!dirty || saving || blocked}
                data-testid="appearance-save"
              >
                {saving ? t("config.saving") : t("config.appearance.save")}
              </button>
              <button
                type="button" className="btn"
                onClick={() => void onSave({ ...value, designMd: "" })}
                disabled={saving || !value.designMd}
                data-testid="appearance-reset"
              >
                {t("config.appearance.reset")}
              </button>
            </div>
            <p className="ap-note">{t("config.appearance.saveNote")}</p>
            {saveError && (
              <p className="ap-error" role="alert" data-testid="appearance-save-error">{saveError.message}</p>
            )}
          </section>
        </div>
      </main>
    </div>
  );
}
