import { useLayoutEffect, useRef, useState } from "react";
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

const arc = "M 10 100 A 90 90 0 0 1 190 100";
const narrowest = 110;
const caption = 28;

function Dial({ chart, series, max, name }: { chart: ChartData; series: Series; max: number; name?: string }) {
  const { value, share, fill, word } = read(chart, series, max);
  return (
    <figure className="flex min-h-0 min-w-0 flex-col">
      <div className="relative min-h-0 flex-1">
        <svg
          viewBox="0 0 200 130"
          className="absolute inset-0 h-full w-full"
          role="img"
          aria-label={name ?? chart.name}
        >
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
      {name && <figcaption className="truncate text-center text-lg text-muted">{name}</figcaption>}
    </figure>
  );
}

/** How many columns give the widest dials in a box, and how wide those are. */
function fit(count: number, width: number, height: number) {
  let best = { columns: 1, size: 0 };
  for (let columns = 1; columns <= count; columns++) {
    const rows = Math.ceil(count / columns);
    const size = Math.min(width / columns, ((height / rows - caption) * 200) / 130);
    if (size > best.size) best = { columns, size };
  }
  return best;
}

function Bars({ chart, max }: { chart: ChartData; max: number }) {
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

/** A dial for each series, or bars where the dials would be too small to read. */
export function Gauge({ chart }: { chart: ChartData }) {
  const max =
    chart.max ??
    (chart.unit === "percent"
      ? 100
      : chart.unit === "fraction"
        ? 1
        : Math.max(...chart.series.map((s) => latest(s) ?? 0)));
  const box = useRef<HTMLDivElement>(null);
  const [space, setSpace] = useState({ width: 0, height: 0 });
  const many = chart.series.length > 1;

  useLayoutEffect(() => {
    const element = box.current!;
    const measure = () => setSpace({ width: element.clientWidth, height: element.clientHeight });
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(element);
    return () => observer.disconnect();
  }, []);

  const { columns, size } = fit(chart.series.length, space.width, space.height);

  return (
    <div ref={box} className="flex min-h-0 flex-1 flex-col overflow-hidden">
      {many && size < narrowest ? (
        <Bars chart={chart} max={max} />
      ) : (
        <div
          className="grid min-h-0 flex-1 auto-rows-fr gap-2"
          style={{ gridTemplateColumns: `repeat(${columns}, minmax(0, 1fr))` }}
        >
          {chart.series.map((series) => (
            <Dial key={series.name} chart={chart} series={series} max={max} name={many ? series.name : undefined} />
          ))}
        </div>
      )}
    </div>
  );
}
