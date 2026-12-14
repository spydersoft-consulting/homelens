import { useState, type PointerEvent } from "react";
import { formatMoney as money } from "@spydersoft/homelens-sdk/format";
import type { History } from "./types";

const WIDTH = 600;
const HEIGHT = 240;

/** One price over time, with a crosshair that follows the pointer. */
export function Chart({ points, currency }: { points: History["points"]; currency: string | null }) {
  const [at, setAt] = useState<number>();
  if (points.length < 2) return <p className="text-muted">No history</p>;

  const closes = points.map((p) => p.close);
  const low = Math.min(...closes);
  const high = Math.max(...closes);
  const x = (i: number) => (i / (points.length - 1)) * WIDTH;
  const y = (close: number) => (high === low ? HEIGHT / 2 : 8 + ((high - close) / (high - low)) * (HEIGHT - 16));
  const date = (time: string) =>
    new Date(time).toLocaleDateString(undefined, { month: "short", day: "numeric", year: "numeric" });

  const move = (event: PointerEvent<SVGSVGElement>) => {
    const box = event.currentTarget.getBoundingClientRect();
    const share = (event.clientX - box.left) / box.width;
    setAt(Math.min(points.length - 1, Math.max(0, Math.round(share * (points.length - 1)))));
  };
  const point = at === undefined ? points[points.length - 1] : points[at];

  return (
    <figure>
      <figcaption className="flex justify-between text-lg">
        <span className="text-muted">{date(point.time)}</span>
        <strong>{money(point.close, currency)}</strong>
      </figcaption>
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        preserveAspectRatio="none"
        className="h-48 w-full touch-none"
        role="img"
        aria-label={`Price from ${date(points[0].time)} to ${date(points[points.length - 1].time)}`}
        onPointerMove={move}
        onPointerDown={move}
        onPointerLeave={() => setAt(undefined)}
      >
        {[y(high), y(low)].map((line, i) => (
          <line key={i} x1="0" x2={WIDTH} y1={line} y2={line} stroke="currentColor" opacity="0.15" />
        ))}
        {at !== undefined && <line x1={x(at)} x2={x(at)} y1="0" y2={HEIGHT} stroke="currentColor" opacity="0.4" />}
        <polyline
          points={points.map((p, i) => `${x(i)},${y(p.close)}`).join(" ")}
          fill="none"
          className="stroke-chart"
          strokeWidth="2"
          strokeLinejoin="round"
          vectorEffect="non-scaling-stroke"
        />
      </svg>
      <p className="flex justify-between text-sm text-muted">
        <span>Low {money(low, currency)}</span>
        <span>High {money(high, currency)}</span>
      </p>
    </figure>
  );
}
