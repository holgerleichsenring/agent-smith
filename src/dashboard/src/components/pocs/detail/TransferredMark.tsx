"use client";

import Link from "next/link";
import { useLanguage, useT } from "@/hooks/useT";
import { conversationHref } from "@/components/dialog/conversationHref";
import type { PocDetail } from "@/lib/pocsApi";
import { pocDate } from "../pocDate";

// 2026-12-01-bfd2b: every viewer sees that the PoC was handed over — the latest hand-over's project, who and when. The
// conversation link shows only when the detail carries it, which the server does for the admin who owns it; a maker
// sees no way into the project.

export function TransferredMark({ poc }: { poc: PocDetail }) {
  const t = useT();
  const language = useLanguage();
  const latest = poc.transfers?.[0];
  if (!latest) return null;
  return (
    <div className="poc-acted" role="status" data-testid="poc-transferred">
      {t("pocs.transfer.mark", { project: latest.project, by: latest.by, date: pocDate(latest.at, language) })}
      {latest.sessionId && (
        <>
          {" "}
          <Link href={conversationHref({ sessionId: latest.sessionId, openDialogId: latest.dialogId })} data-testid="poc-transferred-conversation">
            {t("pocs.transfer.openConversation")} →
          </Link>
        </>
      )}
    </div>
  );
}
