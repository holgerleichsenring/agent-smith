// 2026-12-01-7d26: a settings save that changes what the shell offers (pocs.enabled adds or removes the PoCs area) is
// announced once, so the parts of the shell that read it at mount read it again instead of waiting for a reload.

const EVENT = "codeably:setting-saved";

/** Announces that the settings singleton `key` was saved. */
export function announceSettingSaved(key: string): void {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new CustomEvent<string>(EVENT, { detail: key }));
}

/** Calls `onSaved` whenever the settings singleton `key` is saved; returns the unsubscribe. */
export function onSettingSaved(key: string, onSaved: () => void): () => void {
  if (typeof window === "undefined") return () => {};
  const listener = (event: Event) => {
    if ((event as CustomEvent<string>).detail === key) onSaved();
  };
  window.addEventListener(EVENT, listener);
  return () => window.removeEventListener(EVENT, listener);
}
