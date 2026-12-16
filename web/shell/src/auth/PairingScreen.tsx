import { useEffect, useState } from "react";
import QRCode from "qrcode";
import { send } from "../api";

const POLL_MS = 3_000;
const RETRY_MS = 10_000;

/** Shows a code until an administrator approves it. */
export function PairingScreen({ onPaired }: { onPaired: () => void }) {
  const [code, setCode] = useState<string>();
  const [qr, setQr] = useState<string>();

  useEffect(() => {
    if (!code) return;
    let current = true;
    void QRCode.toString(`${location.origin}/admin/screens?code=${code}`, { type: "svg", margin: 2 }).then(
      (svg) => current && setQr(`data:image/svg+xml;utf8,${encodeURIComponent(svg)}`),
    );
    return () => {
      current = false;
    };
  }, [code]);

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
      {qr && <img src={qr} alt="Scan to approve this screen" className="h-60 w-60 rounded-xl" />}
      <p className="max-w-xl text-xl text-muted">
        Scan the code with a phone, or enter it on the{" "}
        <a className="underline" href="/admin/screens">
          administration page
        </a>
        . To pair this screen itself, sign in there and choose "Pair this screen".
      </p>
    </main>
  );
}
