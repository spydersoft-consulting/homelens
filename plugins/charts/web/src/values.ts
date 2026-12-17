import type { ChartData, Series } from "./types";

const compact = new Intl.NumberFormat("en-US", { notation: "compact", maximumFractionDigits: 1 });

function bytes(value: number) {
  const units = ["B", "KiB", "MiB", "GiB", "TiB", "PiB"];
  let at = 0;
  while (Math.abs(value) >= 1024 && at < units.length - 1) {
    value /= 1024;
    at++;
  }
  return `${compact.format(value)} ${units[at]}`;
}

function duration(value: number) {
  if (value !== 0 && Math.abs(value) < 1) return `${compact.format(value * 1000)} ms`;
  if (Math.abs(value) < 120) return `${compact.format(value)} s`;
  if (Math.abs(value) < 7200) return `${compact.format(value / 60)} min`;
  if (Math.abs(value) < 172_800) return `${compact.format(value / 3600)} h`;
  return `${compact.format(value / 86_400)} d`;
}

export function format(value: number | null, unit: string) {
  if (value === null) return "–";
  if (unit === "percent") return `${compact.format(value)}%`;
  if (unit === "fraction") return `${compact.format(value * 100)}%`;
  if (unit === "bytes") return bytes(value);
  if (unit === "bytes per second") return `${bytes(value)}/s`;
  if (unit === "seconds") return duration(value);
  if (unit === "celsius") return `${compact.format(value)}°C`;
  return compact.format(value);
}

export type Level = "good" | "warn" | "bad";

/** How a value stands against the chart's thresholds; null when it has none. */
export function level(value: number, { warn, critical }: ChartData): Level | null {
  if (warn === null && critical === null) return null;
  const lower = warn !== null && critical !== null && critical < warn;
  const past = (limit: number | null) => limit !== null && (lower ? value <= limit : value >= limit);
  return past(critical) ? "bad" : past(warn) ? "warn" : "good";
}

export const latest = (series: Series) => series.points.at(-1)?.[1] ?? null;

/** The span a chart's height covers. Amounts read from zero; a temperature does not. */
export function bounds(series: Series[], unit: string) {
  const values = series.flatMap((s) => s.points.flatMap(([, v]) => (v === null ? [] : [v])));
  const low = unit === "celsius" ? Math.min(...values) : Math.min(0, ...values);
  const high = Math.max(...values);
  return { low, high: high > low ? high : low + 1 };
}

/** Unbroken stretches of points, parted where nothing was recorded. */
export function runs(series: Series, step: number) {
  const found: [number, number][][] = [];
  let previous = -Infinity;
  for (const [time, value] of series.points) {
    if (value === null) continue;
    if (time - previous > step * 1.5) found.push([]);
    found[found.length - 1].push([time, value]);
    previous = time;
  }
  return found;
}
