import { useEffect, useState } from "react";
import { API } from "../api";
import type { Layout } from "../layout/types";

const RETRY_MS = 10_000;

export interface Notice {
  id: string;
  title: string;
  message: string | null;
  level: "info" | "alert";
  expiresAt: string;
  endsAt: string | null;
  camera: string | null;
}

export interface ScreenState {
  notices: Notice[];
  page: Layout | null;
  asleep: boolean;
}

/** What is being asked of this screen right now, pushed by the server. */
export function useScreenState() {
  const [state, setState] = useState<ScreenState>({ notices: [], page: null, asleep: false });

  useEffect(() => {
    let source: EventSource;
    let timer: ReturnType<typeof setTimeout> | undefined;

    const connect = () => {
      source = new EventSource(`${API}/screen/events`);
      source.addEventListener("state", (event) =>
        setState(JSON.parse((event as MessageEvent<string>).data) as ScreenState),
      );
      source.onerror = () => {
        // The browser reconnects by itself unless the server answered with an error.
        if (source.readyState === EventSource.CLOSED) timer = setTimeout(connect, RETRY_MS);
      };
    };

    connect();
    return () => {
      clearTimeout(timer);
      source.close();
    };
  }, []);

  return state;
}
