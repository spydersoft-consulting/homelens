import { useState, type FormEvent } from "react";
import { API, send } from "../api";
import type { Session } from "./types";

const errors: Record<string, string> = {
  "not-admin": "That account is not an administrator here.",
  "sign-in-failed": "Sign-in failed. Try again.",
};

/** Where to come back to after signing in elsewhere: the control page, or a screen being paired. */
function returnTo() {
  const back =
    location.pathname === "/control"
      ? "/control"
      : location.pathname === "/admin/screens" && location.search
        ? location.pathname + location.search
        : "";
  return back ? `?returnTo=${encodeURIComponent(back)}` : "";
}

export function SignIn({ methods, onSignedIn }: { methods: Session["signIn"]; onSignedIn: () => void }) {
  const [password, setPassword] = useState("");
  const [error, setError] = useState(() => errors[new URLSearchParams(location.search).get("error") ?? ""]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    try {
      await send("POST", "/auth/password", { password });
      onSignedIn();
    } catch {
      setError("Wrong password, or too many attempts.");
    }
  };

  return (
    <section className="card mt-6 max-w-sm space-y-4">
      {error && <p className="text-warn">{error}</p>}
      {methods.oidc && (
        <a className="button button-primary w-full" href={`${API}/auth/login${returnTo()}`}>
          Sign in
        </a>
      )}
      {methods.password && (
        <form className="space-y-2" onSubmit={submit}>
          <label className="block">
            Password
            <input
              className="field"
              type="password"
              autoComplete="current-password"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
            />
          </label>
          <button className="button button-primary w-full">Sign in with password</button>
        </form>
      )}
      {!methods.oidc && !methods.password && <p>No sign-in method is configured.</p>}
    </section>
  );
}
