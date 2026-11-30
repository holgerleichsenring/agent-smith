"use client";

import type { ConfigFinding, StudioEntity, StudioProject } from "@/lib/configApi";
import { useT } from "@/hooks/useT";
import { MachineIdentityFields } from "./MachineIdentityFields";

// 2026-11-25-9992h: the project's machine: block on the project form. The block is written only once a control here is
// touched; clearing every field clears it. 2026-11-25-0873: the fields themselves are MachineIdentityFields, shared with
// pocs.machine. 2026-11-30-a950: the explanation a missing identity used to carry in the findings box lives here — who acts
// with which token, and what the server says is affected (its info findings on the machine field).

export function ProjectMachineSection({ project, onChange, secrets, missing = [] }: {
  project: StudioProject;
  onChange: (next: StudioProject) => void;
  secrets: StudioEntity[];
  /** The server's info findings on the machine field: one per hoster or tracker that acts with its own token. */
  missing?: ConfigFinding[];
}) {
  const t = useT();
  return (
    <>
      <p className="help">{t("config.machine.help")}</p>
      {missing.length > 0 && (
        <div className="machine-explain" data-testid="form-machine-explain">
          <p>{t("config.machine.without")}</p>
          <p>{t("config.machine.with")}</p>
          <div className="machine-affected">
            <span className="help">{t("config.machine.affected")}</span>
            <ul>
              {missing.map((f, i) => <li key={i} data-testid="form-machine-affected">{f.reason}</li>)}
            </ul>
          </div>
        </div>
      )}
      <MachineIdentityFields value={project.machine} secrets={secrets} testPrefix="form-field-machine"
        onChange={(machine) => onChange({ ...project, machine })} />
    </>
  );
}
