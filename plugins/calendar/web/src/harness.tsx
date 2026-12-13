import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = {
  events: [{ title: "Sample event", start: "2026-01-01", allDay: true, calendar: "Home" }],
};

createRoot(document.getElementById("root")!).render(<Widget data={data} />);
