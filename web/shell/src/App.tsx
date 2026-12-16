import { ControlPage } from "./ControlPage";
import { Route, Routes } from "react-router-dom";
import { AdminPage } from "./AdminPage";
import { KioskPage } from "./KioskPage";
import { WidgetPage } from "./WidgetPage";

export function App() {
  return (
    <Routes>
      <Route path="/" element={<WidgetPage title="Display" animation="full" interactive />} />
      <Route path="/tablet" element={<WidgetPage title="Tablet" animation="full" interactive tablet />} />
      <Route path="/kiosk/:profile?" element={<KioskPage />} />
      <Route path="/control" element={<ControlPage />} />
      <Route path="/admin/*" element={<AdminPage />} />
      <Route path="*" element={<p className="p-10">Not found</p>} />
    </Routes>
  );
}
