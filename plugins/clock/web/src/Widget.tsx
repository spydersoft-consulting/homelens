import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { formatDate, formatTime } from "@spydersoft/homelens-sdk/format";
import { Panel, Stat } from "@spydersoft/homelens-sdk/ui";
import { useEffect, useState } from "react";
import "./styles.css";

export interface ClockData {
  hour24: boolean;
}

export interface ClockOptions {
  format?: "12-hour" | "24-hour";
}

export default function Widget({ data, settings }: Pick<WidgetProps<ClockData, ClockOptions>, "data" | "settings">) {
  const hour24 = settings.format ? settings.format === "24-hour" : (data?.hour24 ?? true);
  const [now, setNow] = useState(() => new Date());

  useEffect(() => {
    const timer = setInterval(() => setNow(new Date()), 1000);
    return () => clearInterval(timer);
  }, []);

  return (
    <Panel>
      <Stat
        value={<time>{formatTime(now, hour24)}</time>}
        detail={formatDate(now, { weekday: "long", month: "long", day: "numeric" })}
      />
    </Panel>
  );
}
