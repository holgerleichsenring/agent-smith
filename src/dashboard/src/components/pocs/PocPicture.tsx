"use client";

import { useBlobUrl } from "@/hooks/useBlobUrl";
import { getPocImage } from "@/lib/pocsApi";
import { PocAppIcon } from "./PocAppIcon";

// 2026-12-01-b518c: a PoC's picture — the image its owner gave it, read with the bearer token by its version, or the
// built-in app icon: without a picture, while it loads and when it cannot be read. Never a placeholder that reads as loading.

export function PocPicture({ pocId, version, name, size = 48, className }: {
  pocId: number; version: string | null | undefined; name: string; size?: number; className?: string;
}) {
  const key = version ? `${pocId}:${version}` : null;
  const { url } = useBlobUrl(version ? () => getPocImage(pocId, version) : null, key);
  return (
    <div className={className} data-testid={`poc-picture-${pocId}`} data-picture={url ? "image" : "icon"}>
      {url ? <img src={url} alt={name} width={size} height={size} /> : <PocAppIcon size={size} />}
    </div>
  );
}
