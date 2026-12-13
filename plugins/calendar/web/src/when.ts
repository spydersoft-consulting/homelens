export interface CalendarEvent {
  title: string;
  start: string;
  end: string;
  allDay: boolean;
  calendar: string | null;
  color: string | null;
  symbol: string;
}

export interface CalendarData {
  events: CalendarEvent[];
  max: number;
}

export interface CalendarOptions {
  calendars?: string[];
}

// A date without a time would otherwise be read as UTC, and show as the day before.
const parse = (value: string, allDay: boolean) => new Date(allDay ? `${value}T00:00` : value);

const daysFrom = (now: Date, date: Date) =>
  Math.round((new Date(date).setHours(0, 0, 0, 0) - new Date(now).setHours(0, 0, 0, 0)) / 86_400_000);

function day(now: Date, date: Date) {
  const days = daysFrom(now, date);
  if (days === 0) return "Today";
  if (days === 1) return "Tomorrow";
  return date.toLocaleDateString(undefined, { weekday: "short", month: "short", day: "numeric" });
}

const time = (date: Date) => date.toLocaleTimeString(undefined, { hour: "numeric", minute: "2-digit" });

export function when({ start, end, allDay }: CalendarEvent, now = new Date()) {
  const from = parse(start, allDay);
  const to = parse(end, allDay);
  const several = daysFrom(from, to) > 0;
  if (daysFrom(now, from) < 0) return `Until ${day(now, to)}`;
  if (allDay) return several ? `${day(now, from)} to ${day(now, to)}` : day(now, from);
  return several ? `${day(now, from)} ${time(from)}` : `${day(now, from)} ${time(from)} – ${time(to)}`;
}
