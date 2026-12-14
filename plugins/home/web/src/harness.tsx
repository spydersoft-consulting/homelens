import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = {
  items: [
    { id: "lock.door", name: "Front door", group: "Security", value: "Locked", active: false, canToggle: false },
    { id: "light.hall", name: "Hall", group: "Other", value: "On", active: true, canToggle: true },
  ],
};

createRoot(document.getElementById("root")!).render(
  <Widget data={data} settings={{}} interactive act={() => Promise.resolve()} />,
);
