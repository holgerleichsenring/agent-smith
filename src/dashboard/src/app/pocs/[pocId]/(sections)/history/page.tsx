import { redirect } from "next/navigation";

// 2026-12-02-29a3a: History became Deployments; a bookmark still lands on the revisions.
export default async function PocHistoryRedirect({ params }: { params: Promise<{ pocId: string }> }) {
  const { pocId } = await params;
  redirect(`/pocs/${encodeURIComponent(decodeURIComponent(pocId))}/deployments`);
}
