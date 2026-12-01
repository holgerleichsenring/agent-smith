// 2026-12-01-b518c: the picture of a PoC that has none of its own — a plain app icon drawn here (a rounded square holding a
// two-by-two grid of tiles, in the current text colour), so it needs no third-party file, no external URL and no attribution.

export function PocAppIcon({ size = 48 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 48 48" fill="none" aria-hidden="true" data-testid="poc-app-icon">
      <rect x="3" y="3" width="42" height="42" rx="11" stroke="currentColor" strokeWidth="2.5" opacity="0.55" />
      <rect x="13" y="13" width="9" height="9" rx="2.5" fill="currentColor" />
      <rect x="26" y="13" width="9" height="9" rx="2.5" fill="currentColor" opacity="0.7" />
      <rect x="13" y="26" width="9" height="9" rx="2.5" fill="currentColor" opacity="0.7" />
      <rect x="26" y="26" width="9" height="9" rx="2.5" fill="currentColor" opacity="0.45" />
    </svg>
  );
}
