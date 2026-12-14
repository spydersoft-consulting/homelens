import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = {
  alerts: [
    {
      name: "Sample",
      source: "Prometheus",
      state: "firing" as const,
      severity: "warning",
      summary: "Sample alert",
      description: "Something to look at.",
      since: "2026-01-01T00:00:00Z",
    },
  ],
  statuses: [{ name: "Example status", indicator: "none", details: [] }],
  problems: [],
};

createRoot(document.getElementById("root")!).render(<Widget data={data} interactive />);
