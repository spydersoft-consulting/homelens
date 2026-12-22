import { THEMES } from "@spydersoft/homelens-sdk/themes";
import { useState, type FormEvent, type ReactNode } from "react";
import { useSearchParams } from "react-router-dom";
import { send } from "../api";
import type { Device, Session } from "../auth/types";
import { displayProfiles } from "../kiosk/profiles";
import { SIZES, type Layout } from "../layout/types";
import { BACKGROUNDS } from "../screen/backgroundNames";
import { useResource } from "../useResource";

/** A daily stretch of time, saved once both times are given or both are cleared. */
function Hours({
  legend,
  label,
  from: savedFrom,
  to: savedTo,
  onSave,
  children,
}: {
  legend: string;
  label: string;
  from: string | null;
  to: string | null;
  onSave: (from: string | null, to: string | null) => void;
  children?: ReactNode;
}) {
  const [from, setFrom] = useState(savedFrom ?? "");
  const [to, setTo] = useState(savedTo ?? "");
  const change = (nextFrom: string, nextTo: string) => {
    setFrom(nextFrom);
    setTo(nextTo);
    if (!nextFrom === !nextTo) onSave(nextFrom || null, nextTo || null);
  };

  return (
    <fieldset className="flex flex-wrap items-center gap-2">
      <legend className="label mb-1">{legend}</legend>
      <input
        className="field mt-0 w-36"
        type="time"
        aria-label={`${label} from`}
        value={from}
        onChange={(e) => change(e.target.value, to)}
      />
      to
      <input
        className="field mt-0 w-36"
        type="time"
        aria-label={`${label} until`}
        value={to}
        onChange={(e) => change(from, e.target.value)}
      />
      {children}
    </fieldset>
  );
}

const IDLE_CHOICES: [number, string][] = [
  [30, "30 seconds"],
  [60, "1 minute"],
  [120, "2 minutes"],
  [300, "5 minutes"],
  [600, "10 minutes"],
  [1800, "30 minutes"],
  [0, "Never"],
];

/** Pairing a new screen, and the screens already paired. */
export function Devices({ layouts }: { layouts: Layout[] }) {
  const { data: devices, reload } = useResource<Device[]>("/devices");
  const [params] = useSearchParams();
  const { data: session, reload: reloadSession } = useResource<Session>("/session");
  const [code, setCode] = useState(() => params.get("code") ?? "");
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

  const pairHere = async () => {
    if (!name) return setMessage("Give this screen a name first.");
    await act(async () => {
      const started = (await (await send("POST", "/pairing")).json()) as { code: string; pollToken: string };
      await send("POST", "/devices/approve", { code: started.code, name, profile: profile || null });
      await send("POST", "/pairing/claim", { pollToken: started.pollToken });
    });
    setName("");
    reload();
    reloadSession();
  };

  const revoke = async (device: Device) => {
    if (!confirm(`Revoke ${device.name}? It will need pairing again.`)) return;
    await act(() => send("DELETE", `/devices/${device.id}`));
    reload();
  };

  const update = async (device: Device, change: Partial<Device>) => {
    const next = { ...device, ...change };
    await act(() =>
      send("PUT", `/devices/${device.id}`, {
        name: next.name,
        profile: next.profile,
        pages: next.pages,
        canInteract: next.canInteract,
        theme: next.theme,
        background: next.background,
        backgroundOffFrom: next.backgroundOffFrom,
        backgroundOffTo: next.backgroundOffTo,
        idleSeconds: next.idleSeconds,
        scale: next.scale,
        nightFrom: next.nightFrom,
        nightTo: next.nightTo,
        nightBrightness: next.nightBrightness,
      }),
    );
    reload();
  };

  return (
    <section className="max-w-5xl">
      <h2 className="page-title">Screens</h2>
      <form className="card mt-4 flex flex-wrap items-end gap-3" onSubmit={approve}>
        <p className="w-full text-muted">Pair a screen with the code it shows.</p>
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
        <button className="button button-primary">Pair</button>
        {!session?.device && (
          <button type="button" className="button button-quiet" onClick={() => void pairHere()}>
            Pair this screen
          </button>
        )}
      </form>
      {message && <p className="mt-2 text-warn">{message}</p>}
      <ul className="mt-6 space-y-4">
        {devices?.map((device) => (
          <li key={device.id} className="card relative grid gap-x-8 gap-y-5 lg:grid-cols-2">
            <p className="flex flex-wrap items-baseline gap-x-3 border-b border-raised pr-24 pb-3 lg:col-span-2">
              <strong className="card-title">{device.name}</strong>{" "}
              <span className="text-sm text-muted">
                {device.profile} last seen {new Date(`${device.lastSeenAt.replace(/Z$/, "")}Z`).toLocaleString()}
              </span>
            </p>
            <fieldset className="flex flex-wrap content-start gap-2">
              <legend className="label mb-2">Pages (none ticked: the default ones)</legend>
              {layouts.map((layout) => (
                <label key={layout.id} className="check">
                  <input
                    type="checkbox"
                    checked={device.pages.includes(layout.id)}
                    onChange={(e) =>
                      void update(device, {
                        pages: e.target.checked
                          ? [...device.pages, layout.id]
                          : device.pages.filter((page) => page !== layout.id),
                      })
                    }
                  />
                  {layout.name}
                </label>
              ))}
            </fieldset>
            <div className="grid gap-3 sm:grid-cols-3 lg:col-span-2">
              <label className="label">
                Theme
                <select
                  className="field"
                  value={device.theme ?? "dark"}
                  onChange={(e) => void update(device, { theme: e.target.value })}
                >
                  {THEMES.map((theme) => (
                    <option key={theme}>{theme}</option>
                  ))}
                </select>
              </label>
              <label className="label">
                Size
                <select
                  className="field"
                  value={device.scale ?? 100}
                  onChange={(e) => void update(device, { scale: Number(e.target.value) })}
                >
                  {SIZES.map((size) => (
                    <option key={size} value={size}>
                      {size}%
                    </option>
                  ))}
                </select>
              </label>
              <label className="label">
                Tablet idle return
                <select
                  className="field"
                  value={device.idleSeconds ?? 120}
                  onChange={(e) => void update(device, { idleSeconds: Number(e.target.value) })}
                >
                  {IDLE_CHOICES.map(([seconds, name]) => (
                    <option key={seconds} value={seconds}>
                      {name}
                    </option>
                  ))}
                </select>
              </label>
            </div>
            <fieldset className="flex flex-wrap content-start gap-2">
              <legend className="label mb-2">Background</legend>
              {BACKGROUNDS.map((background) => {
                const chosen = device.background?.split(",") ?? [];
                return (
                  <label key={background} className="check capitalize">
                    <input
                      type="checkbox"
                      checked={chosen.includes(background)}
                      onChange={(e) => {
                        const next = BACKGROUNDS.filter((known) =>
                          known === background ? e.target.checked : chosen.includes(known),
                        );
                        void update(device, { background: next.join(",") || null });
                      }}
                    />
                    {background}
                  </label>
                );
              })}
            </fieldset>
            <Hours
              legend="Background off"
              label="Background off"
              from={device.backgroundOffFrom}
              to={device.backgroundOffTo}
              onSave={(backgroundOffFrom, backgroundOffTo) =>
                void update(device, { backgroundOffFrom, backgroundOffTo })
              }
            />
            <Hours
              legend="Dim overnight"
              label="Dim"
              from={device.nightFrom}
              to={device.nightTo}
              onSave={(nightFrom, nightTo) => void update(device, { nightFrom, nightTo })}
            >
              <select
                className="field mt-0 w-28"
                aria-label="Night brightness"
                value={device.nightBrightness}
                onChange={(e) => void update(device, { nightBrightness: Number(e.target.value) })}
              >
                <option value={0}>Off</option>
                <option value={10}>10%</option>
                <option value={25}>25%</option>
                <option value={50}>50%</option>
              </select>
            </Hours>
            <label className="check self-end justify-self-start">
              <input
                type="checkbox"
                checked={device.canInteract}
                onChange={(e) => void update(device, { canInteract: e.target.checked })}
              />
              Can interact
            </label>
            <button className="button button-danger absolute top-4 right-4" onClick={() => void revoke(device)}>
              Revoke
            </button>
          </li>
        ))}
      </ul>
      {devices?.length === 0 && <p className="mt-3 text-muted">No screens are paired.</p>}
    </section>
  );
}
