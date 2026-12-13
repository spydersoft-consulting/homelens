import { useEffect, useState } from "react";
import type { Layout, Tile } from "./types";

/** Whether the time is within "HH:mm" hours, which may run over midnight. */
export function within(from: string, to: string, now: Date) {
  const time = `${String(now.getHours()).padStart(2, "0")}:${String(now.getMinutes()).padStart(2, "0")}`;
  return from <= to ? time >= from && time < to : time >= from || time < to;
}

/** Pages whose hours these are replace the pages without hours; with neither, every page. */
export function current(pages: Layout[], now: Date) {
  const timed = pages.filter((page) => page.from && page.to && within(page.from, page.to, now));
  const always = pages.filter((page) => !page.from);
  return timed.length ? timed : always.length ? always : pages;
}

/** Tiles on the same spot, which take turns. */
export const spot = (tile: Tile) => `${tile.column},${tile.row},${tile.width},${tile.height}`;

/** The time, looked at again every so often. */
export function useNow(everyMs: number) {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const timer = setInterval(() => setNow(new Date()), everyMs);
    return () => clearInterval(timer);
  }, [everyMs]);
  return now;
}

/** Counts up once every period. */
export function useTurns(seconds: number) {
  const [turn, setTurn] = useState(0);
  useEffect(() => {
    const timer = setInterval(() => setTurn((previous) => previous + 1), seconds * 1000);
    return () => clearInterval(timer);
  }, [seconds]);
  return turn;
}
