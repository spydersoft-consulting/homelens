import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Item, List, Note, Panel } from "@spydersoft/homelens-sdk/ui";
import "./styles.css";
import { when, type CalendarData, type CalendarOptions } from "./when";

const SYMBOLS: Record<string, string> = {
  dot: "M12 7a5 5 0 1 0 0 10 5 5 0 0 0 0-10Z",
  person: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm-8 9a8 7 0 0 1 16 0Z",
  people:
    "M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm8 1a3 3 0 1 0 0-6 3 3 0 0 0 0 6ZM1 21a8 7 0 0 1 16 0Zm18 0a10 9 0 0 0-3-7 6 6 0 0 1 7 7Z",
  ball: "M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20Zm0 5 4.8 3.5-1.9 5.6H9.1l-1.9-5.6Z",
  home: "M12 3 2 12h3v9h5v-6h4v6h5v-9h3Z",
  calendar: "M7 2h2v2h6V2h2v2h4v18H3V4h4Zm-2 8v10h14V10Z",
};

type Props = Pick<WidgetProps<CalendarData, CalendarOptions>, "data" | "settings">;

export default function Widget({ data, settings }: Props) {
  if (!data) return null;

  const wanted = (settings.calendars ?? []).map((name) => name.trim().toLowerCase()).filter(Boolean);
  const events = data.events
    .filter((event) => wanted.length === 0 || wanted.includes((event.calendar ?? "").toLowerCase()))
    .slice(0, data.max);

  return (
    <Panel>
      {events.length === 0 && <Note>Nothing coming up</Note>}
      <List>
        {events.map((event, index) => (
          <Item
            key={index}
            size="large"
            lead={
              <svg
                viewBox="0 0 24 24"
                className="mt-1 h-7 w-7 shrink-0"
                fill={event.color ?? "currentColor"}
                role="img"
                aria-label={event.calendar ?? "Calendar"}
              >
                <path d={SYMBOLS[event.symbol] ?? SYMBOLS.dot} />
              </svg>
            }
            title={<span className="block truncate">{event.title}</span>}
            detail={when(event)}
          />
        ))}
      </List>
    </Panel>
  );
}
