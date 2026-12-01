"use client";

import Link from "next/link";
import { useKnownIdentity } from "@/hooks/useKnownIdentity";
import { useT } from "@/hooks/useT";

// 2026-12-01-7cfba: what a signed-in person sees before an administrator gave them anything — in plain words, with the
// name they signed in as (what an administrator grants against) and the way to what their sign-in sent.

export const IDENTITY_PATH = "/identity";

export function NoAccessYet() {
  const t = useT();
  const identity = useKnownIdentity();
  return (
    <div className="p-10" data-testid="no-access-yet">
      <div className="mx-auto max-w-md rounded-xl border border-slate-200 bg-slate-50 p-6 text-left">
        <p className="text-sm font-semibold text-slate-900">{t("shell.noAccess.title")}</p>
        <p className="mt-1 text-xs text-slate-700">{t("shell.noAccess.body")}</p>
        {identity?.subject && (
          <p className="mt-3 text-xs text-slate-700" data-testid="no-access-yet-name">
            {t("shell.noAccess.name", { name: identity.subject })}
          </p>
        )}
        <Link href={IDENTITY_PATH} className="mt-3 inline-block text-xs font-medium underline" data-testid="no-access-yet-identity">
          {t("shell.noAccess.identity")}
        </Link>
      </div>
    </div>
  );
}
