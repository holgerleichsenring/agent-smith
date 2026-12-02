"use client";

import { useState } from "react";
import { useT } from "@/hooks/useT";
import {
  addPocMaker, changePocOwner, getPocMakerCandidates, removePocMaker, type PocCandidate, type PocMakers,
} from "@/lib/pocsApi";
import { actRefusal } from "./actRefusal";

// 2026-12-01-9351b: who works on the PoC — its owner and its co-makers. The owner and pocs.admin add someone from the people
// who may make PoCs and remove a co-maker; pocs.admin hands the PoC to someone else. A co-maker reads who else is on it.
// The picker loads when it is opened, so the page itself asks nobody's list.

type Picking = { mode: "add" | "owner"; people: PocCandidate[] } | null;

export function PeoplePanel({ pocId, makers, onChanged }: { pocId: number; makers: PocMakers; onChanged: () => void }) {
  const t = useT();
  const [current, setCurrent] = useState(makers);
  const [picking, setPicking] = useState<Picking>(null);
  const [chosen, setChosen] = useState("");
  const [busy, setBusy] = useState(false);
  const [refusal, setRefusal] = useState<string | null>(null);

  const run = async (work: () => Promise<PocMakers | void>) => {
    setBusy(true);
    setRefusal(null);
    try {
      const next = await work();
      if (next) {
        setCurrent(next);
        setPicking(null);
        onChanged();
      }
    } catch (err) {
      setRefusal(actRefusal(t, err));
    } finally {
      setBusy(false);
    }
  };

  const open = (mode: "add" | "owner") => run(async () => {
    const all = await getPocMakerCandidates(pocId);
    const people = mode === "add" ? all.filter((p) => !p.isCoMaker) : all;
    setChosen(people[0]?.subject ?? "");
    setPicking({ mode, people });
  });

  const submit = () => picking && chosen
    && run(() => (picking.mode === "add" ? addPocMaker(pocId, chosen) : changePocOwner(pocId, chosen)));

  return (
    <section className="poc-box poc-people" data-testid="poc-detail-people">
      <h2>{t("pocs.people.title")}</h2>
      <ul className="poc-people-list">
        <li data-testid="poc-people-owner">
          <span>{current.ownerName}</span>
          <span className="poc-meta">{current.youOwn ? t("pocs.people.ownerYou") : t("pocs.people.owner")}</span>
        </li>
        {current.coMakers.map((maker) => (
          <li key={maker.id} data-testid={`poc-people-maker-${maker.id}`}>
            <span>{maker.name}{maker.isYou && <span className="poc-meta">{t("pocs.people.you")}</span>}</span>
            {current.mayManage && (
              <button type="button" className="btn ghost sm" disabled={busy} data-testid={`poc-people-remove-${maker.id}`}
                aria-label={t("pocs.people.removeNamed", { name: maker.name })}
                onClick={() => void run(() => removePocMaker(pocId, maker.id))}>
                {t("pocs.people.remove")}
              </button>
            )}
          </li>
        ))}
      </ul>
      {current.coMakers.length === 0 && <p className="poc-meta">{t("pocs.people.alone", { owner: current.ownerName })}</p>}
      {!current.mayManage && current.coMakers.some((m) => m.isYou) && (
        <p className="poc-meta" data-testid="poc-people-co-maker-note">{t("pocs.people.coMakerNote", { owner: current.ownerName })}</p>
      )}
      {picking ? (
        <PeoplePicker picking={picking} chosen={chosen} busy={busy} onChoose={setChosen} onConfirm={() => void submit()}
          onCancel={() => setPicking(null)} />
      ) : (
        <div className="poc-bar">
          {current.mayManage && (
            <button type="button" className="btn" disabled={busy} data-testid="poc-people-add" onClick={() => void open("add")}>
              {t("pocs.people.add")}
            </button>
          )}
          {current.mayChangeOwner && (
            <button type="button" className="btn ghost" disabled={busy} data-testid="poc-people-change-owner"
              onClick={() => void open("owner")}>
              {t("pocs.people.changeOwner")}
            </button>
          )}
        </div>
      )}
      {refusal && <p className="poc-refusal" role="alert" data-testid="poc-people-refusal">{refusal}</p>}
    </section>
  );
}

function PeoplePicker({ picking, chosen, busy, onChoose, onConfirm, onCancel }: {
  picking: NonNullable<Picking>; chosen: string; busy: boolean; onChoose: (subject: string) => void; onConfirm: () => void;
  onCancel: () => void;
}) {
  const t = useT();
  if (picking.people.length === 0) {
    return (
      <div className="poc-bar" data-testid="poc-people-picker">
        <p className="poc-meta">{t("pocs.people.nobody")}</p>
        <button type="button" className="btn ghost" onClick={onCancel}>{t("pocs.people.cancel")}</button>
      </div>
    );
  }
  return (
    <div className="poc-bar" data-testid="poc-people-picker" data-mode={picking.mode}>
      <label className="poc-meta" htmlFor="poc-people-choice">
        {picking.mode === "add" ? t("pocs.people.pickAdd") : t("pocs.people.pickOwner")}
      </label>
      <select id="poc-people-choice" value={chosen} disabled={busy} data-testid="poc-people-choice"
        onChange={(e) => onChoose(e.target.value)}>
        {picking.people.map((p) => <option key={p.subject} value={p.subject}>{p.name}</option>)}
      </select>
      {picking.mode === "owner" && <p className="poc-meta" data-testid="poc-people-owner-moves">{t("pocs.people.ownerMoves")}</p>}
      <button type="button" className="btn primary" disabled={busy || !chosen} data-testid="poc-people-confirm" onClick={onConfirm}>
        {picking.mode === "add" ? t("pocs.people.confirmAdd") : t("pocs.people.confirmOwner")}
      </button>
      <button type="button" className="btn ghost" disabled={busy} onClick={onCancel}>{t("pocs.people.cancel")}</button>
    </div>
  );
}
