import { redirect } from "next/navigation";

// 2026-12-02-29a3a: Settings became a group of sections; a bookmark lands on its first, General.
export default async function PocSettingsRedirect({ params }: { params: Promise<{ pocId: string }> }) {
  const { pocId } = await params;
  redirect(`/pocs/${encodeURIComponent(decodeURIComponent(pocId))}/general`);
}
