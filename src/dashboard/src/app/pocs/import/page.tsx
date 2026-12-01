"use client";

import { use } from "react";
import { PocImport } from "@/components/pocs/import/PocImport";

// 2026-11-23-933db: importing a PoC ZIP, in the PoCs list's frame. 2026-12-01-7adea: ?poc={id} binds the import to that
// PoC — the ZIP becomes its next revision.

interface PageProps {
  searchParams?: Promise<{ poc?: string | string[] }>;
}

export default function PocImportPage({ searchParams }: PageProps) {
  const query = searchParams ? use(searchParams) : {};
  const raw = Array.isArray(query.poc) ? query.poc[0] : query.poc;
  const pocId = raw ? Number(raw) : NaN;
  return (
    <div className="mock-shell mock-tickets mock-pocs" data-testid="poc-import-page">
      <main className="main">
        <PocImport pocId={Number.isInteger(pocId) && pocId > 0 ? pocId : undefined} />
      </main>
    </div>
  );
}
