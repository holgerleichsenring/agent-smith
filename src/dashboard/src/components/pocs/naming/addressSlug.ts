// 2026-12-01-b518d: the address proposed for a title as the person types it — lower-cased, every run of other characters
// folded to one '-', at most ADDRESS_MAX_CHARS (the server's PoC address rule, PocNameProposal). The server decides.

export const ADDRESS_MAX_CHARS = 40;

export function addressSlug(title: string): string {
  const folded = title.toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-+|-+$/g, "");
  return folded.slice(0, ADDRESS_MAX_CHARS).replace(/-+$/g, "");
}
