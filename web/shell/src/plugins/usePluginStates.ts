import { useEffect, useState } from "react";
import { API } from "../api";
import type { PluginState } from "./types";

const RETRY_MS = 10_000;

/** Every plugin's state, pushed by the server. While disconnected the last data stays, marked stale. */
export function usePluginStates(onRefused?: () => void) {
  const [states, setStates] = useState<Record<string, PluginState>>({});

  useEffect(() => {
    let source: EventSource;
    let timer: ReturnType<typeof setTimeout> | undefined;

    const connect = () => {
      source = new EventSource(`${API}/events`);
      source.addEventListener("plugin", (event) => {
        const state = JSON.parse((event as MessageEvent<string>).data) as PluginState;
        setStates((previous) => ({ ...previous, [state.id]: state }));
      });
      source.onerror = () => {
        setStates((previous) =>
          Object.fromEntries(Object.entries(previous).map(([id, state]) => [id, { ...state, stale: true }])),
        );
        // The browser reconnects by itself unless the server answered with an error.
        if (source.readyState === EventSource.CLOSED) {
          onRefused?.();
          timer = setTimeout(connect, RETRY_MS);
        }
      };
    };

    connect();
    return () => {
      clearTimeout(timer);
      source.close();
    };
  }, [onRefused]);

  return states;
}
