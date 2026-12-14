import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = { tasks: [{ id: "1", listId: "a", list: "Home", title: "Sample task", due: "2026-01-01" }], max: 15 };

createRoot(document.getElementById("root")!).render(
  <Widget data={data} settings={{}} interactive act={() => Promise.resolve()} />,
);
