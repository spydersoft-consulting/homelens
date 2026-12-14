import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Widget from "./Widget";

createRoot(document.getElementById("root")!).render(<Widget data={{ hour24: true }} settings={{}} />);
