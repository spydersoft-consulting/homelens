import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { formatDate } from "@spydersoft/homelens-sdk/format";
import { Panel, Stat } from "@spydersoft/homelens-sdk/ui";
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
const weekday = (date: string) => formatDate(new Date(`${date}T00:00`), { weekday: "short" });

export default function Widget({ data }: Pick<WidgetProps<WeatherData>, "data">) {
  if (!data) return null;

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
