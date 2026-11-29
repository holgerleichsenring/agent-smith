"use client";

import { useAuthRequirements } from "@/hooks/useAuthRequirements";
import { useState, type ReactNode } from "react";
import { useCallerIdentity } from "@/hooks/useCallerIdentity";
import { resetSharedCallerIdentity } from "@/lib/sharedIdentityRead";
import { useRuntimeSettings } from "@/lib/runtimeSettings/RuntimeSettingsProvider";
import { FailedSurface } from "@/components/shell/FailedSurface";
import { RefusalSurface } from "@/components/shell/RefusalSurface";
import { PageHead } from "@/components/system/PageHead";
import { ClaimFacts } from "./ClaimFacts";
import { ScopeRemark } from "./ScopeRemark";
import { TokenRefused } from "./TokenRefused";
import { useT } from "@/hooks/useT";

// 2026-08-25-4530: the surface p0503d built its endpoint for. The case it exists
// for is a caller with NO roles — the first login of an installation that has
// just configured an authority, where nothing is mapped yet and the operator
// cannot write a mapping until they can read what their directory actually sent.
//
// There is no screen here for granting anybody a role. The directory decides who
// holds one; this page shows what arrived and what the installation made of it.
//
// 2026-08-25-1806: a token the server REFUSED comes first and alone. It used to read
// as an accepted token with nothing mapped — the same empty lists, the wrong remedy.

// 2026-11-29-6a82: `children` render below the facts of a signed-in caller — the page passes the token section.
export function IdentityView({ children }: { children?: ReactNode } = {}) {
  const t = useT();
  const { auth } = useRuntimeSettings();
  // With no authority configured nothing signs in, so the read is not attempted:
  // a refused request is a poor way to learn that there is nobody to describe.
  // 2026-11-22-9719c: this page shows what the server makes of the token now — after a mapping edit, not 30 s later.
  useState(() => resetSharedCallerIdentity());
  const { identity, refusal, failure, loading } = useCallerIdentity(Boolean(auth.authority));
  // The anonymous route, because an enforcing server answers /api/identity 401 to exactly
  // the caller whose token it rejected — so the refusal cannot be read off the identity.
  const requirements = useAuthRequirements();

  return (
    <div className="mock-shell mock-runs" data-testid="identity-view">
      <main className="main">
        <PageHead
          title={t("identity.title")}
          sub={t("identity.sub")}
        />
        {/* 2026-09-14-d4e8: before the chain, because it is the one thing that speaks when
            nothing else has anything to say yet. It renders nothing at all unless an
            authority is configured, no token was refused, and none is held. */}
        {auth.authority && <ScopeRemark requirements={requirements} />}
        {!auth.authority ? (
          <Unconfigured />
        ) : requirements?.tokenRefusal ? (
          <TokenRefused requirements={requirements} />
        ) : refusal ? (
          <RefusalSurface refusal={refusal} surface={t("identity.surface")} />
        ) : failure ? (
          <FailedSurface surface={t("identity.failedSurface")} error={failure} />
        ) : identity ? (
          <>
            <ClaimFacts identity={identity} />
            {identity.authenticated && children}
          </>
        ) : (
          <p className="text-sm text-[var(--color-ink-mid)]">
            {loading ? t("identity.reading") : t("identity.nothingRead")}
          </p>
        )}
      </main>
    </div>
  );
}

// No authority configured is not a fault and not a refusal: this dashboard signs
// nobody in, so there is no token to describe. Whether the server accepts an
// anonymous caller is the server's half, and the banner above says so.
function Unconfigured() {
  const t = useT();
  return (
    <p data-testid="identity-unconfigured" className="text-sm text-[var(--color-ink-mid)]">
      {t("identity.unconfigured")}
    </p>
  );
}