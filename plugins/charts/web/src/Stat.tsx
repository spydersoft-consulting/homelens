import { Plot } from "./Plot";
import type { ChartData } from "./types";
import { bounds, format, latest, level } from "./values";

const tone = { good: "text-good", warn: "text-warn", bad: "text-bad" };

/** The newest value of each series, big, with where it has been underneath. */
export function Stat({ chart }: { chart: ChartData }) {
  return (
    <div className="grid min-h-0 flex-1 auto-cols-fr grid-flow-col grid-rows-1 gap-4">
      {chart.series.map((series) => {
        const value = latest(series);
        const found = value === null ? null : level(value, chart);
        const range = bounds([series], chart.unit);
        return (
          <div key={series.name} className="flex min-h-0 min-w-0 flex-col">
            {chart.series.length > 1 && <p className="truncate text-xl text-muted">{series.name}</p>}
            <p className={`text-6xl font-light tabular-nums ${found ? tone[found] : ""}`}>
              {format(value, chart.unit)}
            </p>
            {found && found !== "good" && (
              <p className={`text-lg ${tone[found]}`}>{found === "bad" ? "critical" : "warning"}</p>
            )}
            <div className="relative min-h-0 flex-1">
              <Plot chart={chart} series={[series]} low={range.low} high={range.high} />
            </div>
          </div>
        );
      })}
    </div>
  );
}
