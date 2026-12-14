import "@spydersoft/homelens-sdk/themes.css";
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
  max: 10,
};

createRoot(document.getElementById("root")!).render(<Widget data={data} settings={{}} />);
