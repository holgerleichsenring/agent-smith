"use client";

import { useState, type ReactNode } from "react";
import { cn } from "@/lib/utils";
import type { SettingKey, SettingShapes, SettingValue, StudioEntity } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { InfoTip } from "./InfoTip";


// p0345: form field primitives for the studio drawer. RefSelect / MultiRefSelect
// are the load-bearing pieces — a reference is only ever CHOSEN from the catalog
// (a <select> or a pick set), never typed, so an unknown ref cannot be entered.
// p0343c (pixel identity): every field emits the config-studio.html form DOM —
// .field label+input/select, and the FK set as .picks of .pick buttons with the
// .pk check square.
// p0345c adds the capabilities-driven vocabulary: SelectField (a plain string
// dropdown fed from the capabilities descriptor), NumberField/CheckField for
// the full agent surface, and DrawerSection (collapsible drawer sections).

/** 2026-11-24-f965: a config field never holds a person's data, so neither the browser nor a password manager may
 *  fill it — a contact entry used to cover the PoC source repository. */
export const NO_AUTOFILL = {
  autoComplete: "off", "data-1p-ignore": "true", "data-lpignore": "true", "data-form-type": "other",
} as const;

export function TextField({
  label,
  value,
  onChange,
  placeholder,
  mono,
  testId,
  disabled,
  required,
  help,
  info,
}: {
  label: string;
  value: string;
  onChange: (v: string) => void;
  placeholder?: string;
  mono?: boolean;
  testId?: string;
  disabled?: boolean;
  required?: boolean;
  help?: string;
  /** 2026-11-30-4b84c: the (i) text beside the label. */
  info?: string;
}) {
  const t = useT();
  return (
    <div className="field">
      <label>
        {label}
        {info && <InfoTip text={info} label={label} />}
        {required && <span className="req">{t("config.required")}</span>}
        {help && <span className="help">{help}</span>}
      </label>
      <input
        type="text"
        data-testid={testId}
        name={testId}
        {...NO_AUTOFILL}
        value={value}
        disabled={disabled}
        placeholder={placeholder}
        onChange={(e) => onChange(e.target.value)}
        className={mono ? "mono" : undefined}
      />
    </div>
  );
}

// A single-FK picker. Options are the catalog entries of the target kind — the
// empty option forces an explicit choice and keeps the value resolvable.
export function RefSelect({
  label,
  value,
  options,
  onChange,
  placeholder,
  testId,
}: {
  label: string;
  value: string;
  options: StudioEntity[];
  onChange: (v: string) => void;
  placeholder?: string;
  testId?: string;
}) {
  const t = useT();
  return (
    <div className="field">
      <label>{label}</label>
      <select data-testid={testId} value={value} onChange={(e) => onChange(e.target.value)} className="mono">
        <option value="">{placeholder ?? t("config.pick")}</option>
        {options.map((o) => (
          <option key={o.id} value={o.id}>
            {o.id}
          </option>
        ))}
      </select>
    </div>
  );
}

// 2026-12-03-2ab4d: a picker over catalog names for a setting that stores a name (dialogue.admin_agent). The empty
// option stores nothing; a stored name no longer in the catalog stays selectable and says so, so opening the form
// never silently drops it.
export function NameSelect({
  label,
  help,
  value,
  names,
  onChange,
  placeholder,
  testId,
}: {
  label: string;
  help?: string;
  value: string;
  names: string[];
  onChange: (v: string) => void;
  placeholder: string;
  testId?: string;
}) {
  const t = useT();
  const stale = value !== "" && !names.includes(value);
  return (
    <div className="field">
      <label>
        {label}
        {help && <span className="help">{help}</span>}
      </label>
      <select data-testid={testId} value={value} onChange={(e) => onChange(e.target.value)} className="mono">
        <option value="">{placeholder}</option>
        {names.map((name) => (
          <option key={name} value={name}>
            {name}
          </option>
        ))}
        {stale && <option value={value}>{`${value} — ${t("config.notConfigured")}`}</option>}
      </select>
    </div>
  );
}

// A FK-set picker rendered as the mock's .picks toggle chips — a chosen id is
// added/removed from the set. No free-text path exists.
export function MultiRefSelect({
  label,
  values,
  options,
  onChange,
  testId,
}: {
  label: string;
  values: string[];
  options: StudioEntity[];
  onChange: (v: string[]) => void;
  testId?: string;
}) {
  const t = useT();
  return (
    <MultiPickField
      label={label}
      values={values}
      options={options.map((o) => o.id)}
      onChange={onChange}
      testId={testId}
      help={t("config.pickFromCatalog")}
      empty={t("config.noCatalogEntries")}
    />
  );
}

// 2026-08-25-1806: the pick set over a CLOSED list of plain names — the same DOM the
// catalog picker emits, without a catalog entity behind each option. It is what a role
// bundle is built with: the permission catalog is closed, so a bundle is chosen from it
// and a name that is not in it cannot be entered at all.
export function MultiPickField({
  label,
  values,
  options,
  onChange,
  testId,
  help,
  empty,
}: {
  label: string;
  values: string[];
  options: string[];
  onChange: (v: string[]) => void;
  testId?: string;
  help?: string;
  empty?: string;
}) {
  const t = useT();
  const toggle = (id: string) =>
    onChange(values.includes(id) ? values.filter((v) => v !== id) : [...values, id]);
  return (
    <div className="field" data-testid={testId}>
      <label>
        {label} <span className="help">{help ?? t("config.pickFromCatalog")}</span>
      </label>
      <div className="picks">
        {options.length === 0 && <span className="help">{empty ?? t("config.nothingToPick")}</span>}
        {options.map((option) => {
          const on = values.includes(option);
          return (
            <button
              key={option}
              type="button"
              data-testid={testId && `${testId}-option-${option}`}
              data-selected={on ? "true" : "false"}
              aria-pressed={on}
              onClick={() => toggle(option)}
              className={cn("pick", on && "on")}
            >
              <span className="pk">{on ? "✓" : ""}</span>
              {option}
            </button>
          );
        })}
      </div>
    </div>
  );
}

// p0345c: a plain string dropdown fed from the capabilities descriptor (tracker
// type, connection type, agent provider, pipeline, resolution strategy). The
// current value stays selectable even if capabilities do not list it (a stale
// entity must remain editable, never silently rewritten).
/**
 * 2026-09-15-9b3e: an option may carry a LABEL distinct from its value. A context name is
 * stored bare, but two repositories of one project may both declare it — so the option has
 * to say "default (api, web)" while still storing "default". Two options with the same
 * value would be a choice that is not one: the browser matches the first, and picking the
 * second would store what the first means.
 */
export type SelectOption = string | { value: string; label: string };

const optionValue = (o: SelectOption) => (typeof o === "string" ? o : o.value);
const optionLabel = (o: SelectOption) => (typeof o === "string" ? o : o.label);

export function SelectField({
  label,
  value,
  options,
  onChange,
  placeholder,
  testId,
  required,
  help,
  info,
}: {
  label: string;
  value: string;
  options: SelectOption[];
  onChange: (v: string) => void;
  placeholder?: string;
  testId?: string;
  required?: boolean;
  help?: string;
  /** 2026-11-30-4b84c: the (i) text beside the label. */
  info?: string;
}) {
  const t = useT();
  const opts: SelectOption[] =
    value && !options.some((o) => optionValue(o) === value) ? [value, ...options] : options;
  return (
    <div className="field">
      <label>
        {label}
        {info && <InfoTip text={info} label={label} />}
        {required && <span className="req">{t("config.required")}</span>}
        {help && <span className="help">{help}</span>}
      </label>
      <select data-testid={testId} value={value} onChange={(e) => onChange(e.target.value)} className="mono">
        <option value="">{placeholder ?? t("config.pick")}</option>
        {opts.map((o) => (
          <option key={optionValue(o)} value={optionValue(o)}>
            {optionLabel(o)}
          </option>
        ))}
      </select>
    </div>
  );
}

// p0345c: a numeric field for the agent surface — empty input honestly maps to
// `undefined` (the section field stays unset), never to a fake 0.
export function NumberField({
  label,
  value,
  onChange,
  placeholder,
  testId,
  help,
  step,
  info,
}: {
  label: string;
  value: number | undefined;
  onChange: (v: number | undefined) => void;
  placeholder?: string;
  testId?: string;
  help?: string;
  /** 2026-11-17-b34eb: a ratio field takes fractions (e.g. 0.05). */
  step?: number;
  /** 2026-11-30-4b84c: the (i) text beside the label. */
  info?: string;
}) {
  return (
    <div className="field">
      <label>
        {label}
        {info && <InfoTip text={info} label={label} />}
        {help && <span className="help">{help}</span>}
      </label>
      <input
        type="number"
        step={step}
        data-testid={testId}
        value={value ?? ""}
        placeholder={placeholder}
        className="mono"
        onChange={(e) => {
          const raw = e.target.value.trim();
          onChange(raw === "" ? undefined : Number(raw));
        }}
      />
    </div>
  );
}

// p0345c: a boolean toggle rendered as the mock's .pick chip (on/off).
export function CheckField({
  label,
  value,
  onChange,
  testId,
  help,
  info,
}: {
  label: string;
  value: boolean;
  onChange: (v: boolean) => void;
  testId?: string;
  /** 2026-11-17-b34eb: what turning it on does. */
  help?: string;
  /** 2026-11-30-c7d6: the (i) text beside the label. */
  info?: string;
}) {
  const t = useT();
  return (
    <div className="field">
      <label>
        {label}
        {info && <InfoTip text={info} label={label} />}
        {help && <span className="help">{help}</span>}
      </label>
      <div className="picks">
        <button
          type="button"
          data-testid={testId}
          data-selected={value ? "true" : "false"}
          aria-pressed={value}
          onClick={() => onChange(!value)}
          className={cn("pick", value && "on")}
        >
          <span className="pk">{value ? "✓" : ""}</span>
          {value ? t("config.enabled") : t("config.disabled")}
        </button>
      </div>
    </div>
  );
}

// p0499: the string->string map editor lives in its own file — it is a row list with
// its own state, not a primitive input. Re-exported so the field vocabulary stays in
// one import for every form.
export { MapField } from "./MapField";

// p0345c: one collapsible drawer section (the agent form's Provider & endpoint /
// Models / Pricing / Cache / Compaction / Retry). The header shows whether the
// section carries values; an empty optional section is simply not persisted.
export function DrawerSection({
  title,
  summary,
  defaultOpen,
  testId,
  children,
}: {
  title: string;
  summary?: string;
  defaultOpen?: boolean;
  testId?: string;
  children: ReactNode;
}) {
  const [open, setOpen] = useState(defaultOpen ?? false);
  return (
    <div className="dsec" data-testid={testId} data-open={open ? "true" : "false"}>
      <button type="button" className="dsec-h" onClick={() => setOpen((o) => !o)} data-testid={testId ? `${testId}-toggle` : undefined}>
        <span className="chev">{open ? "▾" : "▸"}</span>
        {title}
        {summary && <span className="dcount">{summary}</span>}
      </button>
      {open && <div className="dsec-b">{children}</div>}
    </div>
  );
}

// A comma-separated free-list (pipelines, trigger-like plain values) — this is
// NOT a reference, so free text is correct here.
export function ListField({
  label,
  values,
  onChange,
  placeholder,
  testId,
}: {
  label: string;
  values: string[];
  onChange: (v: string[]) => void;
  placeholder?: string;
  testId?: string;
}) {
  return (
    <div className="field">
      <label>{label}</label>
      <input
        type="text"
        data-testid={testId}
        value={values.join(", ")}
        placeholder={placeholder}
        onChange={(e) =>
          onChange(
            e.target.value
              .split(",")
              .map((s) => s.trim())
              .filter(Boolean),
          )
        }
      />
    </div>
  );
}

// A patcher bound to a settings shape — merges a partial into the current value.
export function patcher<T extends SettingShapes[SettingKey]>(value: T, onChange: (v: SettingValue) => void) {
  return (patch: Partial<T>) => onChange({ ...value, ...patch } as SettingValue);
}

// A required number that is momentarily emptied keeps its current value rather than
// collapsing to 0; the operator select-all-retypes and the loaded value stays visible.
export function keep(v: number | undefined, current: number): number {
  return v ?? current;
}
