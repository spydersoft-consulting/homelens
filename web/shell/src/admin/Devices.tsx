import { useState, type FormEvent } from "react";
import { send } from "../api";
import type { Device } from "../auth/types";
import { displayProfiles } from "../kiosk/profiles";
import { useResource } from "../useResource";

/** Pairing a new screen, and the screens already paired. */
export function Devices() {
  const { data: devices, reload } = useResource<Device[]>("/devices");
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [profile, setProfile] = useState("");
  const [message, setMessage] = useState<string>();

  const act = async (request: () => Promise<unknown>) => {
    try {
      await request();
      setMessage(undefined);
      return true;
    } catch (error) {
      setMessage((error as Error).message);
      return false;
    }
  };

  const approve = async (event: FormEvent) => {
    event.preventDefault();
    if (await act(() => send("POST", "/devices/approve", { code, name, profile: profile || null }))) {
      setCode("");
      setName("");
      setMessage("Approved. The screen appears here once it has collected the approval.");
      // It polls every few seconds.
      setTimeout(reload, 4_000);
    }
  };

  const revoke = async (device: Device) => {
    if (!confirm(`Revoke ${device.name}? It will need pairing again.`)) return;
    await act(() => send("DELETE", `/devices/${device.id}`));
    reload();
  };

  return (
    <section className="mt-8">
      <h2 className="text-2xl font-light">Screens</h2>
      <form className="mt-3 flex max-w-3xl flex-wrap items-end gap-3" onSubmit={approve}>
        <label>
          Code
          <input className="field uppercase" required value={code} onChange={(e) => setCode(e.target.value)} />
        </label>
        <label>
          Name
          <input className="field" required maxLength={60} value={name} onChange={(e) => setName(e.target.value)} />
        </label>
        <label>
          Display
          <select className="field" value={profile} onChange={(e) => setProfile(e.target.value)}>
            <option value="">As in its address</option>
            {Object.keys(displayProfiles).map((key) => (
              <option key={key}>{key}</option>
            ))}
          </select>
        </label>
        <button className="button">Pair</button>
      </form>
      {message && <p className="mt-2 text-amber-400">{message}</p>}
      <ul className="mt-4 space-y-3">
        {devices?.map((device) => (
          <li key={device.id} className="flex items-center justify-between gap-4 rounded-2xl bg-slate-900 p-4">
            <p>
              <strong>{device.name}</strong>{" "}
              <span className="text-slate-400">
                {device.profile} last seen {new Date(`${device.lastSeenAt.replace(/Z$/, "")}Z`).toLocaleString()}
              </span>
            </p>
            <button className="button" onClick={() => void revoke(device)}>
              Revoke
            </button>
          </li>
        ))}
      </ul>
      {devices?.length === 0 && <p className="mt-3 text-slate-400">No screens are paired.</p>}
    </section>
  );
}
