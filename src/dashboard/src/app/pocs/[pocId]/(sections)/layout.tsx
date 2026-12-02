"use client";

import { use, type ReactNode } from "react";
import { PocDetailPage } from "@/components/pocs/detail/PocDetailPage";

// 2026-11-23-c81ed: one PoC — its revisions, its acts, its variables and its audit — in the PoCs list's frame.
// 2026-12-02-765fd: the layout of the PoC's tabs. Mounted once for the group, so the page's reads, polling and the act
// under way live across a switch; the page takes its part from the address. The revision and rollout pages sit outside
// the group.
// 2026-12-02-29a3a: the tabs became sections with the shared section nav beside them; the page draws the nav and its own
// frame, since the nav names the PoC it read.

interface LayoutProps {
  params: Promise<{ pocId: string }>;
  children: ReactNode;
}

export default function PocSectionsLayout({ params, children }: LayoutProps) {
  const { pocId } = use(params);
  const id = Number(decodeURIComponent(pocId));
  return (
    <div data-testid="poc-detail-page">
      <PocDetailPage key={id} pocId={id} />
      {children}
    </div>
  );
}
