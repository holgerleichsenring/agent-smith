"use client";

import { use, type ReactNode } from "react";
import { PocDetailPage } from "@/components/pocs/detail/PocDetailPage";

// 2026-11-23-c81ed: one PoC — its revisions, its acts, its variables and its audit — in the PoCs list's frame.
// 2026-12-02-765fd: the layout of the PoC's four tabs (/pocs/{id}, /history, /settings, /people). Mounted once for the
// group, so the page's reads, polling and the act under way live across a tab switch; the page takes its tab from the
// address. The revision and rollout pages sit outside the group and get no tab bar.

interface LayoutProps {
  params: Promise<{ pocId: string }>;
  children: ReactNode;
}

export default function PocTabsLayout({ params, children }: LayoutProps) {
  const { pocId } = use(params);
  const id = Number(decodeURIComponent(pocId));
  return (
    <div className="mock-shell mock-tickets mock-pocs" data-testid="poc-detail-page">
      <main className="main">
        <PocDetailPage key={id} pocId={id} />
        {children}
      </main>
    </div>
  );
}
