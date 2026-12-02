// 2026-12-02-ab71e: the dashboard keeps its per-browser settings under codeably.* keys. A browser that still holds a
// value under the old agentsmith.* key gets it copied over the first time it is read, and the old key removed, so
// nobody loses a language, a collapsed sidebar or a recent place at the rename. Blocked storage changes nothing.

const PREFIX = "codeably.";
const RETIRED_PREFIX = "agentsmith.";

/** The key a value was kept under before the rename; null for a key that is not codeably's. */
export function retiredKey(key: string): string | null {
  return key.startsWith(PREFIX) ? RETIRED_PREFIX + key.slice(PREFIX.length) : null;
}

/** getItem of `key`, or the value under its old name, copied over once. */
export function readRenamed(storage: Storage, key: string): string | null {
  const value = storage.getItem(key);
  if (value !== null) return value;
  const old = retiredKey(key);
  const kept = old === null ? null : storage.getItem(old);
  if (kept === null || old === null) return null;
  try {
    storage.setItem(key, kept);
    storage.removeItem(old);
  } catch {
    /* copied next time */
  }
  return kept;
}
