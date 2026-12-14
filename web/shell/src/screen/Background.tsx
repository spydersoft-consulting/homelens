import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import type { CSSProperties, ReactNode } from "react";
import "./backgrounds.css";
import { BACKGROUNDS, type BackgroundName } from "./backgroundNames";

/** A number from 0 to 1 that looks random but is the same on every render. */
const spread = (index: number, salt: number) => {
  const value = Math.sin((index + 1) * salt) * 43758.5453;
  return value - Math.floor(value);
};

const between = (index: number, salt: number, low: number, high: number) => low + spread(index, salt) * (high - low);

const many = (count: number, draw: (index: number) => ReactNode) => Array.from({ length: count }, (_, i) => draw(i));

/** Where a falling thing starts, how fast it falls and how far it drifts. */
const falling = (index: number, fastest: number, slowest: number): CSSProperties =>
  ({
    left: `${between(index, 12.9898, 0, 100)}%`,
    "--drift": `${between(index, 4.1414, -8, 8)}vw`,
    animationDuration: `${between(index, 78.233, fastest, slowest)}s`,
    // Negative, so that the screen starts full.
    animationDelay: `${-between(index, 39.425, 0, slowest)}s`,
  }) as CSSProperties;

const LEAF_COLORS = ["#c2410c", "#d97706", "#b91c1c", "#a16207"];
const PARTY_COLORS = ["#f472b6", "#38bdf8", "#facc15", "#4ade80", "#c084fc", "#fb7185"];
const BULB_COLORS = ["#ef4444", "#22c55e", "#f59e0b", "#3b82f6", "#ec4899"];
const BULBS = 40;
const SWAGS = 8;

const scenes: Record<BackgroundName, () => ReactNode> = {
  snow: () =>
    many(70, (i) => {
      const size = between(i, 93.989, 4, 11);
      return (
        <span key={i} className="bg-fall snowflake" style={{ ...falling(i, 12, 30), width: size, height: size }} />
      );
    }),

  leaves: () =>
    many(24, (i) => (
      <svg
        key={i}
        viewBox="0 0 20 20"
        width={between(i, 93.989, 18, 34)}
        className="bg-fall bg-tumble"
        style={{ ...falling(i, 14, 28), color: LEAF_COLORS[i % LEAF_COLORS.length] }}
      >
        <path fill="currentColor" d="M10 1C15 4 18 9 15 14c-1 2-3 3-5 3s-4-1-5-3C2 9 5 4 10 1z" />
        <path stroke="currentColor" strokeWidth="1.2" d="M10 6v13" />
      </svg>
    )),

  confetti: () =>
    many(60, (i) => (
      <span
        key={i}
        className="bg-fall bg-tumble"
        style={{ ...falling(i, 7, 16), width: 8, height: 14, background: PARTY_COLORS[i % PARTY_COLORS.length] }}
      />
    )),

  stars: () =>
    many(90, (i) => {
      const size = between(i, 93.989, 2, 4);
      return (
        <span
          key={i}
          className="bg-star"
          style={{
            left: `${between(i, 12.9898, 0, 100)}%`,
            top: `${between(i, 4.1414, 0, 100)}%`,
            width: size,
            height: size,
            animationDuration: `${between(i, 78.233, 3, 9)}s`,
            animationDelay: `${-between(i, 39.425, 0, 9)}s`,
          }}
        />
      );
    }),

  fireflies: () =>
    many(25, (i) => (
      <span
        key={i}
        className="bg-firefly"
        style={
          {
            left: `${between(i, 12.9898, 2, 98)}%`,
            top: `${between(i, 4.1414, 30, 98)}%`,
            "--drift": `${between(i, 93.989, -9, 9)}vw`,
            "--rise": `${between(i, 27.17, -12, 6)}vh`,
            animationDuration: `${between(i, 78.233, 6, 14)}s`,
            animationDelay: `${-between(i, 39.425, 0, 14)}s`,
          } as CSSProperties
        }
      />
    )),

  // A strand along the top, sagging between its hooks.
  lights: () => (
    <>
      <svg className="absolute inset-x-0 top-0 h-6 w-full" viewBox={`0 0 ${SWAGS * 100} 24`} preserveAspectRatio="none">
        <path
          fill="none"
          stroke="#14532d"
          strokeWidth="2"
          vectorEffect="non-scaling-stroke"
          d={`M0 2 ${many(SWAGS, () => "q50 26 100 0").join(" ")}`}
        />
      </svg>
      {many(BULBS, (i) => {
        const along = (i + 0.5) / BULBS;
        const within = (along * SWAGS) % 1;
        const color = BULB_COLORS[i % BULB_COLORS.length];
        return (
          <span
            key={i}
            className="bg-bulb"
            style={{
              left: `${along * 100}%`,
              top: 2 + 52 * within * (1 - within),
              color,
              background: color,
              animationDelay: `${(i % 3) * -0.8}s`,
            }}
          />
        );
      })}
    </>
  ),
};

/** Things moving over the widgets, named with commas between them. It takes no input, and only transforms and opacity change, to spare a Pi. */
export function Background({ name, animation }: { name: string | null | undefined; animation: AnimationLevel }) {
  const asked = new URLSearchParams(location.search).get("background");
  const names = (asked ?? name ?? "").split(",");
  const chosen = BACKGROUNDS.filter((known) => names.includes(known));
  if (chosen.length === 0 || animation === "none") return null;

  return chosen.map((scene) => (
    <div
      key={scene}
      aria-hidden
      data-testid={`background-${scene}`}
      className="pointer-events-none fixed inset-0 z-10 overflow-hidden"
    >
      {scenes[scene]()}
    </div>
  ));
}
