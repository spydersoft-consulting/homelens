import type { ChartData, Series } from "./types";
import { format, latest, level } from "./values";

const color = { good: "var(--hl-good)", warn: "var(--hl-warn)", bad: "var(--hl-bad)" };
const said = { good: "", warn: "warning", bad: "critical" };

function read(chart: ChartData, series: Series, max: number) {
  const value = latest(series);
  const found = value === null ? null : level(value, chart);
  return {
    value,
    share: value === null || max <= 0 ? 0 : Math.min(1, Math.max(0, value / max)),
    fill: found ? color[found] : "var(--series-1)",
    word: found ? said[found] : "",
  };
}

/** One series is a dial; several are bars against the same maximum. */
export function Gauge({ chart }: { chart: ChartData }) {
  const max =
    chart.max ??
    (chart.unit === "percent"
      ? 100
      : chart.unit === "fraction"
        ? 1
        : Math.max(...chart.series.map((s) => latest(s) ?? 0)));

  if (chart.series.length === 1) {
    const { value, share, fill, word } = read(chart, chart.series[0], max);
    const arc = "M 10 100 A 90 90 0 0 1 190 100";
    return (
      <div className="relative min-h-0 flex-1">
        <svg viewBox="0 0 200 130" className="absolute inset-0 h-full w-full" role="img" aria-label={chart.name}>
          <path d={arc} fill="none" stroke="var(--hl-raised)" strokeWidth="18" />
          <path d={arc} fill="none" stroke={fill} strokeWidth="18" pathLength="1" strokeDasharray={`${share} 1`} />
          <text x="100" y="98" textAnchor="middle" fill="currentColor" fontSize="34">
            {format(value, chart.unit)}
          </text>
          <text x="100" y="122" textAnchor="middle" fill="var(--hl-muted)" fontSize="14">
            {word || `of ${format(max, chart.unit)}`}
          </text>
        </svg>
      </div>
    );
  }

  return (
    <ul className="space-y-2">
      {chart.series.map((series) => {
        const { value, share, fill, word } = read(chart, series, max);
        return (
          <li key={series.name}>
            <p className="flex justify-between gap-3 text-lg">
              <span className="truncate text-muted">{series.name}</span>
              <span className="shrink-0 tabular-nums">
                {word} {format(value, chart.unit)}
              </span>
            </p>
            <div className="h-3 rounded-full bg-raised">
              <div className="h-full rounded-full" style={{ width: `${share * 100}%`, background: fill }} />
            </div>
          </li>
        );
      })}
    </ul>
  );
}
