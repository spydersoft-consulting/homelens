import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const picture =
  "data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' width='800' height='600'><rect width='800' height='600' fill='steelblue'/></svg>";

createRoot(document.getElementById("root")!).render(
  <Widget
    data={{ photos: [{ key: "a", takenAt: "2026-01-01T00:00:00Z" }], seconds: 60, fit: "contain" }}
    animation="full"
    interactive
    fileUrl={() => picture}
  />,
);
