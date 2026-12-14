import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = {
  location: "Sample town",
  unit: "°F",
  temperature: 54.3,
  feelsLike: 51,
  code: 2,
  days: [{ date: "2026-01-01", code: 61, high: 56, low: 41 }],
};

createRoot(document.getElementById("root")!).render(<Widget data={data} settings={{}} animation="full" />);
