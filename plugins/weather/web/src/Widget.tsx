import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { formatDate } from "@spydersoft/homelens-sdk/format";
import { Panel, Stat } from "@spydersoft/homelens-sdk/ui";
import { useEffect, useState } from "react";
import "./styles.css";

const DAY_SECONDS = 6;

export interface WeatherData {
  location: string | null;
  unit: string;
  temperature: number;
  feelsLike: number;
  code: number;
  days: { date: string; code: number; high: number; low: number }[];
}

/** WMO weather codes, grouped. */
function describe(code: number) {
  if (code === 0) return "Clear";
  if (code <= 2) return "Partly cloudy";
  if (code === 3) return "Overcast";
  if (code <= 48) return "Fog";
  if (code <= 57) return "Drizzle";
  if (code <= 67) return "Rain";
  if (code <= 77) return "Snow";
  if (code <= 82) return "Showers";
  if (code <= 86) return "Snow showers";
  return "Thunderstorm";
}

// A date without a time would otherwise be read as UTC, and show as the day before.
const weekday = (date: string) => formatDate(new Date(`${date}T00:00`), { weekday: "short" });

type Props = Pick<WidgetProps<WeatherData, { style?: "full" | "compact" }>, "data" | "settings" | "animation">;

/** Now, then each coming day, one at a time. */
function Compact({ data, fade }: { data: WeatherData; fade: boolean }) {
  const [turn, setTurn] = useState(0);
  useEffect(() => {
    const timer = setInterval(() => setTurn((previous) => previous + 1), DAY_SECONDS * 1000);
    return () => clearInterval(timer);
  }, []);

  // The first day is today, which "now" stands for.
  const today = data.days[0];
  const index = turn % Math.max(data.days.length, 1);
  const day = index ? data.days[index] : undefined;

  return (
    <Panel>
      <div key={index} className={fade ? "transition-opacity duration-700 starting:opacity-0" : undefined}>
        <Stat
          label={day ? formatDate(new Date(`${day.date}T00:00`), { weekday: "long" }) : data.location}
          value={`${Math.round(day ? day.high : data.temperature)}${data.unit}`}
          detail={
            <>
              <span className="block text-ink">
                {day ? describe(day.code) : `${describe(data.code)}, feels like ${Math.round(data.feelsLike)}°`}
              </span>
              {(day ?? today) && (
                <span className="block text-2xl">
                  {day ? "" : `High ${Math.round(today.high)}° · `}Low {Math.round((day ?? today).low)}°
                </span>
              )}
            </>
          }
        />
      </div>
    </Panel>
  );
}

export default function Widget({ data, settings, animation }: Props) {
  if (!data) return null;
  if (settings.style === "compact") return <Compact data={data} fade={animation !== "none"} />;

  return (
    <Panel>
      <Stat
        label={data.location}
        value={`${Math.round(data.temperature)}${data.unit}`}
        detail={
          <span className="text-ink">
            {describe(data.code)}, feels like {Math.round(data.feelsLike)}°
          </span>
        }
      />
      <ul className="mt-4 grid grid-cols-5 gap-2 text-center text-xl">
        {data.days.map((day) => (
          <li key={day.date}>
            <p>{weekday(day.date)}</p>
            <p className="text-sm text-muted">{describe(day.code)}</p>
            <p className="tabular-nums">
              {Math.round(day.high)}° <span className="text-muted">{Math.round(day.low)}°</span>
            </p>
          </li>
        ))}
      </ul>
    </Panel>
  );
}
