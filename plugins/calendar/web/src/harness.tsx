import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = {
  events: [
    {
      title: "Sample event",
      start: "2026-01-01",
      end: "2026-01-02",
      allDay: true,
      calendar: "Home",
      color: "#1d7334",
      symbol: "home",
    },
  ],
};

createRoot(document.getElementById("root")!).render(<Widget data={data} />);
