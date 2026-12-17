import type { ChartData } from "./types";
import { format, latest, level, type Level } from "./values";

const color = { good: "var(--hl-good)", warn: "var(--hl-warn)", bad: "var(--hl-bad)" };
const tone = { good: "text-muted", warn: "text-warn", bad: "text-bad" };

/** One row a series, coloured by what it was over time. */
export function States({ chart }: { chart: ChartData }) {
  const thresholds = chart.warn !== null || chart.critical !== null;
  const stand = (value: number): Level => level(value, chart) ?? (value === 0 ? "bad" : "good");
  const say = (value: number | null) => {
    if (value === null) return "–";
    if (thresholds) return format(value, chart.unit);
    return value === 0 ? "down" : "up";
  };
  const span = chart.to - chart.from;

  return (
    <ul className="space-y-2">
      {chart.series.map((series) => {
        const now = latest(series);
        return (
          <li key={series.name} className="grid grid-cols-[minmax(0,1fr)_minmax(0,2fr)_auto] items-center gap-3">
            <span className="truncate text-lg">{series.name}</span>
            <svg
              viewBox={`0 0 ${span} 1`}
              preserveAspectRatio="none"
              shapeRendering="crispEdges"
              className="h-5 w-full rounded bg-raised"
              role="img"
              aria-label={`${series.name} over time`}
            >
              {series.points.map(
                ([time, value]) =>
                  value !== null && (
                    <rect
                      key={time}
                      x={time - chart.from - chart.step / 2}
                      width={chart.step * 1.05}
                      height="1"
                      fill={color[stand(value)]}
                    />
                  ),
              )}
            </svg>
            <span className={`min-w-14 text-right text-lg ${now === null ? "text-muted" : tone[stand(now)]}`}>
              {say(now)}
            </span>
          </li>
        );
      })}
    </ul>
  );
}
