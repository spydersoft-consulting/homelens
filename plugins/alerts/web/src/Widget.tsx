import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { formatAge } from "@spydersoft/homelens-sdk/format";
import { Dot, Item, List, Note, Panel, type Tone } from "@spydersoft/homelens-sdk/ui";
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

const tone = (severity: string | null): Tone =>
  severity === "critical" ? "bad" : severity === "warning" ? "warn" : "info";

const statusTone = (indicator: string): Tone =>
  indicator === "none" ? "good" : indicator === "minor" ? "warn" : "bad";

export default function Widget({ data, interactive }: Pick<WidgetProps<AlertsData>, "data" | "interactive">) {
  const [open, setOpen] = useState<number>();
  if (!data) return null;

  return (
    <Panel className="space-y-4">
      {data.statuses.map((status) => (
        <div key={status.name}>
          <p className="flex items-center gap-3 text-2xl">
            <Dot tone={statusTone(status.indicator)} />
            {status.name}
          </p>
          {status.details.map((detail) => (
            <p key={detail} className="pl-7 text-xl text-muted">
              {detail}
            </p>
          ))}
        </div>
      ))}
      {data.alerts.length === 0 && <Note>No alerts</Note>}
      <List>
        {data.alerts.map((alert, index) => (
          <Item
            key={index}
            lead={<Dot tone={tone(alert.severity)} className="mt-2" />}
            title={alert.summary ?? alert.name}
            detail={
              <>
                {alert.description && (
                  <span className={open === index ? "block" : "line-clamp-2"}>{alert.description}</span>
                )}
                <span className="block text-base opacity-70">
                  {[alert.source, alert.state === "pending" && "pending", alert.since && formatAge(alert.since)]
                    .filter(Boolean)
                    .join(" · ")}
                </span>
              </>
            }
            expanded={interactive ? open === index : undefined}
            onPress={interactive ? () => setOpen(open === index ? undefined : index) : undefined}
          />
        ))}
      </List>
      {data.problems.map((problem) => (
        <Note key={problem} tone="warn">
          {problem}
        </Note>
      ))}
    </Panel>
  );
}
