import { Suspense } from "react";
import { PocsHome } from "@/components/pocs/PocsHome";

// 2026-11-23-933da: the PoCs list, in the ticket list's frame. 2026-12-02-7754: PocsHome reads ?deleted, so it renders
// inside Suspense.
export default function PocsPage() {
  return (
    <div className="mock-shell mock-tickets mock-pocs" data-testid="pocs-home">
      <main className="main">
        <Suspense>
          <PocsHome />
        </Suspense>
      </main>
    </div>
  );
}
