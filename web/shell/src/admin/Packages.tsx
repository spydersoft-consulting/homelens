import { useState } from "react";
import { API, send } from "../api";
import { useResource } from "../useResource";

interface PackageList {
  uploadAllowed: boolean;
  packages: { id: string; version: string | null; state: "installed" | "pending-install" | "pending-removal" }[];
}

const states = {
  installed: "installed",
  "pending-install": "waiting for a restart",
  "pending-removal": "removed at the next restart",
};

/** Plugins added from the browser. */
export function Packages() {
  const { data, reload } = useResource<PackageList>("/plugins/packages");
  const [message, setMessage] = useState<string>();
  if (!data) return null;

  const upload = async (file: File) => {
    setMessage(undefined);
    const response = await fetch(`${API}/plugins/packages`, {
      method: "POST",
      headers: { "Content-Type": "application/zip" },
      body: file,
    });
    if (!response.ok) {
      const problem = (await response.json().catch(() => null)) as { error?: string } | null;
      setMessage(problem?.error ?? `${response.status} ${response.statusText}`);
    }
    reload();
  };

  const remove = async (id: string) => {
    if (!confirm(`Remove ${id}?`)) return;
    await send("DELETE", `/plugins/packages/${id}`);
    reload();
  };

  const restart = async () => {
    if (!confirm("Restart HomeLens? The screens reconnect by themselves once it is back.")) return;
    await send("POST", "/restart", {});
    setMessage("Restarting. Reload this page in a minute.");
  };

  return (
    <div className="card mt-4 space-y-3 p-4">
      {data.uploadAllowed && (
        <label className="block">
          Add a plugin (.zip)
          <input
            type="file"
            accept=".zip"
            className="field"
            onChange={(event) => {
              const file = event.target.files?.[0];
              event.target.value = "";
              if (file) void upload(file);
            }}
          />
          <span className="hint">A plugin runs with full access to the server. Add only ones you trust.</span>
        </label>
      )}
      {data.packages.length > 0 && (
        <ul className="space-y-2">
          {data.packages.map((item) => (
            <li key={item.id} className="flex flex-wrap items-center justify-between gap-3">
              <span>
                <strong>{item.id}</strong> {item.version} <span className="text-muted">{states[item.state]}</span>
              </span>
              {item.state !== "pending-removal" && (
                <button className="button button-danger" onClick={() => void remove(item.id)}>
                  Remove {item.id}
                </button>
              )}
            </li>
          ))}
        </ul>
      )}
      {data.packages.some((item) => item.state !== "installed") && (
        <button className="button button-primary" onClick={() => void restart()}>
          Restart now
        </button>
      )}
      {message && <p className="text-warn">{message}</p>}
    </div>
  );
}
