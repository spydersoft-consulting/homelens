import { useState, type FormEvent } from "react";
import { send } from "./api";
import type { Device, Session } from "./auth/types";
import { SignIn } from "./auth/SignIn";
import type { Layout } from "./layout/types";
import type { Notice } from "./screen/useScreenState";
import { useResource } from "./useResource";

const TIMERS = [5, 10, 20, 45];

/** Running the screens from a phone. */
export function ControlPage() {
  const { data: session, reload } = useResource<Session>("/session");

  return (
    <main className="mx-auto min-h-screen max-w-lg p-4">
      <h1 className="text-3xl font-semibold tracking-tight">Control</h1>
      {session?.admin && <Controls />}
      {session && !session.admin && <SignIn methods={session.signIn} onSignedIn={reload} />}
    </main>
  );
}

function Controls() {
  const { data: devices } = useResource<Device[]>("/devices");
  const { data: layouts } = useResource<Layout[]>("/layouts");
  const { data: notices, reload } = useResource<Notice[]>("/notices", 5_000);
  const [screen, setScreen] = useState("");
  const [title, setTitle] = useState("");
  const [message, setMessage] = useState("");
  const [status, setStatus] = useState<string>();

  const run = async (done: string, request: () => Promise<unknown>) => {
    try {
      await request();
      setStatus(done);
    } catch (error) {
      setStatus((error as Error).message);
    }
    reload();
  };

  const command = (action: string, page?: string) =>
    run("Done.", () => send("POST", "/screens/command", { action, screen: screen || null, page }));

  const post = (notice: object) => run("Sent.", () => send("POST", "/notices", { ...notice, screen: screen || null }));

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    await post({ title, message: message || null, seconds: 60 });
    setTitle("");
    setMessage("");
  };

  return (
    <div className="mt-4 space-y-4">
      <label className="block">
        Screen
        <select className="field" value={screen} onChange={(e) => setScreen(e.target.value)}>
          <option value="">All screens</option>
          {devices?.map((device) => (
            <option key={device.id} value={device.id}>
              {device.name}
            </option>
          ))}
        </select>
      </label>
      {status && <p className="text-warn">{status}</p>}
      <section className="card grid grid-cols-2 gap-3" aria-label="Pages">
        {layouts?.map((layout) => (
          <button key={layout.id} className="button" onClick={() => void command("show", layout.id)}>
            Show {layout.name}
          </button>
        ))}
        <button className="button" onClick={() => void command("schedule")}>
          Back to usual
        </button>
        <button className="button" onClick={() => void command("sleep")}>
          Screen off
        </button>
        <button className="button" onClick={() => void command("wake")}>
          Screen on
        </button>
      </section>
      <section className="card grid grid-cols-2 gap-3" aria-label="Timers">
        {TIMERS.map((minutes) => (
          <button key={minutes} className="button" onClick={() => void post({ title: "Timer", timer: minutes * 60 })}>
            {minutes} min timer
          </button>
        ))}
      </section>
      <form className="card space-y-3" onSubmit={(e) => void submit(e)}>
        <label className="block">
          Message
          <input className="field" required maxLength={120} value={title} onChange={(e) => setTitle(e.target.value)} />
        </label>
        <label className="block">
          More
          <textarea className="field" maxLength={1000} value={message} onChange={(e) => setMessage(e.target.value)} />
        </label>
        <button className="button button-primary w-full">Show for a minute</button>
      </form>
      {!!notices?.length && (
        <ul className="space-y-2" aria-label="On screen now">
          {notices.map((notice) => (
            <li key={notice.id} className="flex items-center justify-between gap-3">
              <span>{notice.title}</span>
              <button
                className="button"
                onClick={() => void run("Removed.", () => send("DELETE", `/notices/${notice.id}`))}
              >
                Remove
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
