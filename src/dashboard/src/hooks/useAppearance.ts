"use client";

import { useEffect, useSyncExternalStore } from "react";
import {
  applyAppearance,
  currentAppearanceChoice,
  pinnedAppearance,
  resolvedAppearance,
  subscribeAppearance,
  type Appearance,
  type AppearanceChoice,
} from "@/lib/appearance";

// 2026-12-03-2ab4a: the person's appearance choice and the variant in force. The prerendered shell has no storage
// and no media query, so the server snapshot is system resolved dark — the same dark the server-rendered <html> holds.

// 2026-12-03-2ab4c: `pinned` is the variant an installation theme with one variant fixed, null when the choice decides.
export function useAppearance(): { choice: AppearanceChoice; resolved: Appearance; pinned: Appearance | null } {
  const choice = useSyncExternalStore(subscribeAppearance, currentAppearanceChoice, () => "system" as const);
  const resolved = useSyncExternalStore(subscribeAppearance, resolvedAppearance, () => "dark" as const);
  const pinned = useSyncExternalStore(subscribeAppearance, pinnedAppearance, () => null);
  // The head script set <html> before the first paint; this keeps it right where it could not run.
  useEffect(() => applyAppearance(), [resolved]);
  return { choice, resolved, pinned };
}
