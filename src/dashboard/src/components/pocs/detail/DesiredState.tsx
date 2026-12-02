// 2026-11-23-c81ed: what the PoC's file in the GitOps repo asks for. 2026-12-02-765fd: its card grew into the Running
// tab's facts (2026-12-02-29a3a: OverviewSection); what is left is how a digest is written there.

/** A digest cut to its algorithm and the first twelve characters of its hash: enough to tell two apart. */
export function shortDigest(digest: string): string {
  const at = digest.indexOf(":");
  const hash = at < 0 ? digest : digest.slice(at + 1);
  const prefix = at < 0 ? "" : digest.slice(0, at + 1);
  return hash.length > 12 ? `${prefix}${hash.slice(0, 12)}…` : digest;
}
