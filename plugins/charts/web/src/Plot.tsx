import type { PointerEvent } from "react";
import type { ChartData, Series } from "./types";
import { runs } from "./values";

const WIDTH = 600;
const HEIGHT = 200;

interface Props {
  chart: ChartData;
  series: Series[];
  low: number;
  high: number;
  grid?: boolean;
  at?: number;
  onPoint?: (time: number | undefined) => void;
}

/** The lines themselves, stretched to whatever space there is. */
export function Plot({ chart, series, low, high, grid, at, onPoint }: Props) {
  const x = (time: number) => ((time - chart.from) / (chart.to - chart.from)) * WIDTH;
  const y = (value: number) => 4 + ((high - value) / (high - low)) * (HEIGHT - 8);
  const move = (event: PointerEvent<SVGSVGElement>) => {
    const box = event.currentTarget.getBoundingClientRect();
    const share = Math.min(1, Math.max(0, (event.clientX - box.left) / box.width));
    onPoint?.(chart.from + share * (chart.to - chart.from));
  };

  return (
    <svg
      viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
      preserveAspectRatio="none"
      className="absolute inset-0 h-full w-full"
      role="img"
      aria-label={chart.name}
      onPointerMove={onPoint && move}
      onPointerDown={onPoint && move}
      onPointerLeave={onPoint && (() => onPoint(undefined))}
    >
      {grid &&
        [high, (high + low) / 2, low].map((value, i) => (
          <line key={i} x1="0" x2={WIDTH} y1={y(value)} y2={y(value)} stroke="currentColor" opacity="0.15" />
        ))}
      {at !== undefined && <line x1={x(at)} x2={x(at)} y1="0" y2={HEIGHT} stroke="currentColor" opacity="0.4" />}
      {series.map((one, index) =>
        runs(one, chart.step).map((run) => (
          <polyline
            key={`${one.name} ${run[0][0]}`}
            points={(run.length === 1 ? [run[0], run[0]] : run).map(([t, v]) => `${x(t)},${y(v)}`).join(" ")}
            fill="none"
            stroke={`var(--series-${index + 1})`}
            strokeWidth="2"
            strokeLinejoin="round"
            strokeLinecap="round"
            vectorEffect="non-scaling-stroke"
          />
        )),
      )}
    </svg>
  );
}
