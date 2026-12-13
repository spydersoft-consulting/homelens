import type { WidgetProps } from "@spydersoft/homelens-sdk";
import "./styles.css";

export interface CalendarData {
  events: { title: string; start: string; allDay: boolean; calendar: string | null }[];
}

function when(start: string, allDay: boolean) {
  // A date without a time would otherwise be read as UTC, and show as the day before.
  const date = new Date(allDay ? `${start}T00:00` : start);
  const day = date.toLocaleDateString(undefined, { weekday: "short", month: "short", day: "numeric" });
  return allDay ? day : `${day}, ${date.toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" })}`;
}

export default function Widget({ data }: Pick<WidgetProps<CalendarData>, "data">) {
  if (!data) return null;

  return (
    <div>
      {data.events.length === 0 && <p className="text-2xl opacity-70">Nothing coming up</p>}
      <ul className="space-y-3">
        {data.events.map((event, index) => (
          <li key={index}>
            <p className="text-3xl">{event.title}</p>
            <p className="text-xl opacity-70">
              {when(event.start, event.allDay)}
              {event.calendar && ` · ${event.calendar}`}
            </p>
          </li>
        ))}
      </ul>
    </div>
  );
}
