import type { WidgetProps } from "@spydersoft/homelens-sdk";
import "./styles.css";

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
const weekday = (date: string) => new Date(`${date}T00:00`).toLocaleDateString(undefined, { weekday: "short" });

export default function Widget({ data }: Pick<WidgetProps<WeatherData>, "data">) {
  if (!data) return null;

  return (
    <div>
      {data.location && <p className="text-2xl opacity-70">{data.location}</p>}
      <p className="text-8xl font-light tabular-nums">
        {Math.round(data.temperature)}
        {data.unit}
      </p>
      <p className="text-3xl">
        {describe(data.code)}, feels like {Math.round(data.feelsLike)}°
      </p>
      <ul className="mt-4 grid grid-cols-5 gap-2 text-center text-xl">
        {data.days.map((day) => (
          <li key={day.date}>
            <p>{weekday(day.date)}</p>
            <p className="text-sm opacity-70">{describe(day.code)}</p>
            <p className="tabular-nums">
              {Math.round(day.high)}° <span className="opacity-60">{Math.round(day.low)}°</span>
            </p>
          </li>
        ))}
      </ul>
    </div>
  );
}
