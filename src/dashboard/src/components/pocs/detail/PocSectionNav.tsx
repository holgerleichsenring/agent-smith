"use client";

import { useT } from "@/hooks/useT";
import type { TextKey } from "@/lib/i18n/translate";
import { pocSectionPath, type PocSection } from "@/lib/pocRevisionPath";
import { SectionNav, SectionNavGroup } from "@/components/shell/SectionNav";
import { SectionNavItem } from "@/components/shell/SectionNavItem";

// 2026-12-02-765fd: the PoC page's tabs. 2026-12-02-29a3a: the shared section nav instead, as every page with sections
// has — the way back to all PoCs, the PoC's title over Overview and Deployments, then Settings: General, Variables,
// Readiness, People and, for who may delete, the Danger zone in red. Each entry is a link with its own address.

const LABEL: Record<PocSection, TextKey> = {
  overview: "pocs.sections.overview", deployments: "pocs.sections.deployments", general: "pocs.sections.general",
  variables: "pocs.sections.variables", readiness: "pocs.sections.readiness", people: "pocs.sections.people",
  danger: "pocs.sections.danger",
};

const WORK: PocSection[] = ["overview", "deployments"];
const SETTINGS: PocSection[] = ["general", "variables", "readiness", "people", "danger"];

export function PocSectionNav({ pocId, title, section, danger }: {
  pocId: number; title: string; section: PocSection;
  /** Whether the Danger zone is listed: who may delete a PoC whose delete is not pending. */
  danger: boolean;
}) {
  const t = useT();
  const item = (each: PocSection) => (
    <SectionNavItem key={each} label={t(LABEL[each])} href={pocSectionPath(pocId, each)} active={each === section} plain
      tone={each === "danger" ? "danger" : undefined} />
  );
  return (
    <SectionNav label={t("pocs.sections.label")} testId="poc-nav" strip back={{ href: "/pocs", label: t("pocs.sections.back") }}>
      <SectionNavGroup label={title} />
      {WORK.map(item)}
      <SectionNavGroup label={t("pocs.sections.settings")} />
      {SETTINGS.filter((each) => each !== "danger" || danger).map(item)}
    </SectionNav>
  );
}
