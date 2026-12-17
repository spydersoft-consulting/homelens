import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Note } from "@spydersoft/homelens-sdk/ui";
import { Gauge } from "./Gauge";
import { Line } from "./Line";
import { Stat } from "./Stat";
import { States } from "./States";
import "./styles.css";
import type { ChartData, ChartsData } from "./types";

type Props = Pick<WidgetProps<ChartsData, { chart?: string }>, "data" | "settings" | "interactive">;

function Body({ chart, interactive }: { chart: ChartData; interactive: boolean }) {
  if (chart.problem) return <Note tone="warn">{chart.problem}</Note>;
  if (!chart.series.some((s) => s.points.some(([, value]) => value !== null))) return <Note>No data</Note>;
  if (chart.style === "stat") return <Stat chart={chart} />;
  if (chart.style === "gauge") return <Gauge chart={chart} />;
  if (chart.style === "states") return <States chart={chart} />;
  return <Line chart={chart} interactive={interactive} />;
}

export default function Widget({ data, settings, interactive }: Props) {
  if (!data) return null;
  const wanted = settings.chart?.trim().toLowerCase();
  const chart = wanted ? data.charts.find((c) => c.name.toLowerCase() === wanted) : data.charts[0];
  if (!chart) return <Note tone="warn">No chart called {settings.chart}</Note>;

  return (
    <div className="flex h-full flex-col gap-2 p-6">
      <h2 className="text-2xl text-muted">{chart.name}</h2>
      <Body chart={chart} interactive={interactive} />
      {chart.hidden > 0 && <p className="text-sm text-muted">and {chart.hidden} more</p>}
    </div>
  );
}
