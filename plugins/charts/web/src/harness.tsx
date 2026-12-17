import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import type { ChartData } from "./types";
import Widget from "./Widget";

const from = 1_800_000_000;
const wave = (base: number, swing: number, phase = 0) =>
  Array.from({ length: 72 }, (_, i): [number, number] => [from + i * 300, base + Math.sin(i / 8 + phase) * swing]);

const chart = (name: string, style: ChartData["style"], change: Partial<ChartData>): ChartData => ({
  name,
  style,
  unit: "percent",
  warn: 70,
  critical: 90,
  max: null,
  from,
  to: from + 71 * 300,
  step: 300,
  series: [],
  hidden: 0,
  problem: null,
  ...change,
});

const data = {
  charts: [
    chart("CPU", "line", {
      series: [
        { name: "node-a", points: wave(40, 20) },
        { name: "node-b", points: wave(60, 15, 2) },
      ],
    }),
    chart("UPS load", "stat", { series: [{ name: "ups", points: wave(75, 8) }] }),
    chart("Disk", "gauge", { series: [{ name: "disk", points: wave(62, 4) }] }),
    chart("Volumes", "gauge", {
      series: [
        { name: "media", points: wave(92, 2) },
        { name: "backup", points: wave(48, 2) },
      ],
    }),
    chart("Cores", "gauge", {
      series: Array.from({ length: 8 }, (_, i) => ({ name: `core ${i}`, points: wave(20 + i * 10, 2) })),
    }),
    chart("Hosts", "states", {
      unit: "number",
      warn: null,
      critical: null,
      series: [
        { name: "nas", points: wave(1, 0) },
        { name: "pi", points: wave(1, 0).map(([t, v], i) => [t, i > 30 && i < 40 ? 0 : v]) },
      ],
    }),
  ],
};

createRoot(document.getElementById("root")!).render(
  <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
    {data.charts.map((c) => (
      <div key={c.name} style={{ height: 300, background: "var(--hl-surface)", color: "var(--hl-ink)" }}>
        <Widget data={data} settings={{ chart: c.name }} interactive />
      </div>
    ))}
  </div>,
);
