/** Formatting in the screen's own language and time zone. */

export const formatTime = (date: Date, hour24?: boolean) =>
  date.toLocaleTimeString(undefined, {
    hour: hour24 ? "2-digit" : "numeric",
    minute: "2-digit",
    hour12: hour24 === undefined ? undefined : !hour24,
  });

export const formatDate = (date: Date, options: Intl.DateTimeFormatOptions) =>
  date.toLocaleDateString(undefined, options);

/** How long ago, in the largest sensible unit. */
export function formatAge(since: string, now = Date.now()) {
  const minutes = Math.max(0, Math.round((now - Date.parse(since)) / 60_000));
  if (minutes < 60) return `${minutes} min`;
  if (minutes < 48 * 60) return `${Math.round(minutes / 60)} h`;
  return `${Math.round(minutes / 1440)} days`;
}

export const formatMoney = (value: number, currency: string | null) =>
  currency && /^[A-Z]{3}$/.test(currency)
    ? value.toLocaleString(undefined, { style: "currency", currency })
    : value.toFixed(2);
