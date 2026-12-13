import { createRoot } from "react-dom/client";
import Widget from "./Widget";

const data = { tasks: [{ id: "1", listId: "a", list: "Home", title: "Sample task", due: "2026-01-01" }] };

createRoot(document.getElementById("root")!).render(<Widget data={data} interactive act={() => Promise.resolve()} />);
