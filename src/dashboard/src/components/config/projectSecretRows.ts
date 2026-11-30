import type { ProjectSecretSource, ProjectSecretsView } from "@/lib/configApi";

// 2026-11-30-9f35c: the secrets tab's rows — one per name, the referenced names first in the order the project names
// them (each with every field that references it), then stored names nothing references, marked unused. A name several
// fields reference takes the best answer any of them has (a registry token may also resolve from the environment).

const RANK: Record<ProjectSecretSource, number> = { project: 0, unreadable: 1, installation: 2, missing: 3 };

export interface ProjectSecretRow {
  name: string;
  fields: string[];
  source: ProjectSecretSource;
  shadows: boolean;
  setBy: string | null;
  setAt: string | null;
  unused: boolean;
}

export function projectSecretRows(view: ProjectSecretsView): ProjectSecretRow[] {
  const stored = new Map(view.secrets.map((s) => [s.name, s]));
  const rows = new Map<string, ProjectSecretRow>();
  for (const reference of view.references) {
    const key = reference.name.toUpperCase();
    const row = rows.get(key);
    if (row) {
      row.fields.push(reference.field);
      if (RANK[reference.source] < RANK[row.source]) row.source = reference.source;
      row.shadows ||= reference.shadows;
    } else {
      const state = stored.get(key) ?? null;
      rows.set(key, {
        name: state?.name ?? reference.name, fields: [reference.field], source: reference.source, shadows: reference.shadows,
        setBy: state?.setBy ?? null, setAt: state?.setAt ?? null, unused: false,
      });
    }
  }
  const unused = view.secrets.filter((s) => !rows.has(s.name.toUpperCase())).map((s): ProjectSecretRow => ({
    name: s.name, fields: [], source: s.readable ? "project" : "unreadable", shadows: false, setBy: s.setBy, setAt: s.setAt, unused: true,
  }));
  return [...rows.values(), ...unused];
}
