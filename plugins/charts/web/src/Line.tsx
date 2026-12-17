import { useState } from "react";
import { Plot } from "./Plot";
import type { ChartData, Series } from "./types";
import { bounds, format, latest } from "./values";

const when = (time: number, span: number) =>
  new Date(time * 1000).toLocaleString("en-US", {
    ...(span > 86_400 ? { weekday: "short" as const } : {}),
    hour: "2-digit",
    minute: "2-digit",
    hourCycle: "h23",
  });

export function Line({ chart, interactive }: { chart: ChartData; interactive: boolean }) {
  const [at, setAt] = useState<number>();
  const { low, high } = bounds(chart.series, chart.unit);
  const span = chart.to - chart.from;
  const read = (series: Series) =>
    at === undefined
      ? latest(series)
      : (series.points.find(([time]) => Math.abs(time - at) <= chart.step / 2)?.[1] ?? null);

  return (
    <>
      <ul className="flex flex-wrap gap-x-5 text-lg">
        {chart.series.map((series, index) => (
          <li key={series.name} className="flex items-center gap-2">
            {chart.series.length > 1 && (
              <>
                <span className="h-1 w-5 rounded" style={{ background: `var(--series-${index + 1})` }} />
                <span className="text-muted">{series.name}</span>
              </>
            )}
            <strong className="tabular-nums">{format(read(series), chart.unit)}</strong>
          </li>
        ))}
      </ul>
      <div className="relative min-h-16 flex-1">
        <Plot
          chart={chart}
          series={chart.series}
          low={low}
          high={high}
          grid
          at={at}
          onPoint={interactive ? setAt : undefined}
        />
        <span className="pointer-events-none absolute top-0 left-0 text-sm text-muted">{format(high, chart.unit)}</span>
        <span className="pointer-events-none absolute bottom-0 left-0 text-sm text-muted">
          {format(low, chart.unit)}
        </span>
      </div>
      <p className="flex justify-between text-sm text-muted">
        <span>{when(at ?? chart.from, span)}</span>
        <span>{at === undefined ? "now" : ""}</span>
      </p>
    </>
  );
}
