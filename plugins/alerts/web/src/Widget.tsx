import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { useState } from "react";
import "./styles.css";

export interface AlertsData {
  alerts: {
    name: string;
    source: string;
    state: "firing" | "pending";
    severity: string | null;
    summary: string | null;
    description: string | null;
    since: string | null;
  }[];
  statuses: { name: string; indicator: string; details: string[] }[];
  problems: string[];
}

const colour = (severity: string | null) =>
  severity === "critical" ? "bg-red-500" : severity === "warning" ? "bg-amber-400" : "bg-sky-400";

function age(since: string, now = Date.now()) {
  const minutes = Math.max(0, Math.round((now - Date.parse(since)) / 60_000));
  if (minutes < 60) return `${minutes} min`;
  if (minutes < 48 * 60) return `${Math.round(minutes / 60)} h`;
  return `${Math.round(minutes / 1440)} days`;
}

export default function Widget({ data, interactive }: Pick<WidgetProps<AlertsData>, "data" | "interactive">) {
  const [open, setOpen] = useState<number>();
  if (!data) return null;

  return (
    <div className="space-y-4">
      {data.statuses.map((status) => (
        <div key={status.name}>
          <p className="flex items-center gap-3 text-2xl">
            <span
              className={`h-4 w-4 shrink-0 rounded-full ${status.indicator === "none" ? "bg-emerald-500" : status.indicator === "minor" ? "bg-amber-400" : "bg-red-500"}`}
            />
            {status.name}
          </p>
          {status.details.map((detail) => (
            <p key={detail} className="pl-7 text-xl opacity-70">
              {detail}
            </p>
          ))}
        </div>
      ))}
      {data.alerts.length === 0 && <p className="text-2xl opacity-70">No alerts</p>}
      <ul className="space-y-3">
        {data.alerts.map((alert, index) => {
          const content = (
            <>
              <span className={`mt-2 h-4 w-4 shrink-0 rounded-full ${colour(alert.severity)}`} />
              <span className="min-w-0">
                <span className="block text-2xl">{alert.summary ?? alert.name}</span>
                {alert.description && (
                  <span className={`text-lg opacity-70 ${open === index ? "block" : "line-clamp-2"}`}>
                    {alert.description}
                  </span>
                )}
                <span className="block text-base opacity-50">
                  {[alert.source, alert.state === "pending" && "pending", alert.since && age(alert.since)]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              </span>
            </>
          );
          return (
            <li key={index}>
              {interactive ? (
                <button
                  className="flex w-full gap-3 text-left"
                  aria-expanded={open === index}
                  onClick={() => setOpen(open === index ? undefined : index)}
                >
                  {content}
                </button>
              ) : (
                <div className="flex gap-3">{content}</div>
              )}
            </li>
          );
        })}
      </ul>
      {data.problems.map((problem) => (
        <p key={problem} className="text-lg text-amber-400">
          {problem}
        </p>
      ))}
    </div>
  );
}
