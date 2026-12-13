import type { WidgetProps } from "@spydersoft/homelens-sdk";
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
    <div>
      <time className="block text-8xl font-light tabular-nums">
        {now.toLocaleTimeString(undefined, { hour: "2-digit", minute: "2-digit", hour12: !hour24 })}
      </time>
      <p className="text-3xl opacity-70">
        {now.toLocaleDateString(undefined, { weekday: "long", month: "long", day: "numeric" })}
      </p>
    </div>
  );
}
