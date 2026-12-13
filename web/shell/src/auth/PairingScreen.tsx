import { useEffect, useState } from "react";
import { send } from "../api";

const POLL_MS = 3_000;
const RETRY_MS = 10_000;

/** Shows a code until an administrator approves it. */
export function PairingScreen({ onPaired }: { onPaired: () => void }) {
  const [code, setCode] = useState<string>();

  useEffect(() => {
    let cancelled = false;
    let timer: ReturnType<typeof setTimeout>;

    const start = async () => {
      try {
        const response = await send("POST", "/pairing");
        const request = (await response.json()) as { code: string; pollToken: string };
        if (cancelled) return;
        setCode(request.code);
        timer = setTimeout(() => void poll(request.pollToken), POLL_MS);
      } catch {
        if (!cancelled) timer = setTimeout(start, RETRY_MS);
      }
    };

    const poll = async (pollToken: string) => {
      try {
        const response = await send("POST", "/pairing/claim", { pollToken });
        if (cancelled) return;
        if (response.status === 200) return onPaired();
        timer = setTimeout(() => void poll(pollToken), POLL_MS);
      } catch {
        // The code expired or the server restarted.
        if (!cancelled) timer = setTimeout(start, POLL_MS);
      }
    };

    void start();
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [onPaired]);

  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-6 p-10 text-center">
      <h1 className="text-4xl font-light">Pair this screen</h1>
      <p className="font-mono text-8xl tracking-widest" aria-label="Pairing code">
        {code ?? "......"}
      </p>
      <p className="text-xl text-slate-400">
        Enter this code on the{" "}
        <a className="underline" href="/admin">
          administration page
        </a>
        .
      </p>
    </main>
  );
}
