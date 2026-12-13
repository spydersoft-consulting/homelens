import { Route, Routes } from "react-router-dom";
import { AdminPage } from "./AdminPage";
import { WidgetPage } from "./WidgetPage";

export function App() {
  return (
    <Routes>
      <Route path="/" element={<WidgetPage title="Display" />} />
      <Route path="/kiosk" element={<WidgetPage title="Kiosk" />} />
      <Route path="/admin" element={<AdminPage />} />
      <Route path="*" element={<p className="p-10">Not found</p>} />
    </Routes>
  );
}
