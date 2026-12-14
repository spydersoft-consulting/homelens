import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const quote = {
  symbol: "ACME",
  name: "Acme Corporation",
  currency: "USD",
  price: 12.5,
  change: -0.25,
  changePercent: -2,
  value: 125,
  gain: 25,
  gainPercent: 25,
};

const points = Array.from({ length: 60 }, (_, i) => ({
  time: new Date(2026, 0, i + 1).toISOString(),
  close: 10 + Math.sin(i / 7) * 2,
}));

createRoot(document.getElementById("root")!).render(
  <Widget
    data={{ quotes: [quote], problems: [] }}
    interactive
    settings={{}}
    animation="full"
    detail={<T,>() => Promise.resolve({ symbol: "ACME", points } as T)}
  />,
);
