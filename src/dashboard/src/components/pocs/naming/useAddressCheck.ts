"use client";

import { useEffect, useState } from "react";
import { checkPocAddress, type PocAddressCheck } from "@/lib/pocsApi";

// 2026-12-01-b518d: whether an address is free on a target, asked as the person types — once they paused for
// ADDRESS_CHECK_DELAY_MS — and asked again for every change. A PoC's own address is free for it (pocId). null while unknown.

export const ADDRESS_CHECK_DELAY_MS = 300;

export function useAddressCheck(target: string, address: string, pocId?: number): PocAddressCheck | null {
  const [answer, setAnswer] = useState<PocAddressCheck | null>(null);
  useEffect(() => {
    setAnswer(null);
    if (!target || address.trim() === "") return;
    const abort = new AbortController();
    const timer = setTimeout(() => {
      checkPocAddress(target, address.trim(), pocId, abort.signal)
        .then((read) => { if (!abort.signal.aborted) setAnswer(read); })
        .catch(() => undefined);
    }, ADDRESS_CHECK_DELAY_MS);
    return () => {
      abort.abort();
      clearTimeout(timer);
    };
  }, [target, address, pocId]);
  return answer;
}
