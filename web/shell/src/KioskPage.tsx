import { useParams } from "react-router-dom";
import { DEFAULT_PROFILE, displayProfiles } from "./kiosk/profiles";
import { WidgetPage } from "./WidgetPage";

export function KioskPage() {
  const { profile = DEFAULT_PROFILE } = useParams();

  if (!Object.hasOwn(displayProfiles, profile)) {
    const known = Object.keys(displayProfiles).join(", ");
    return (
      <p className="p-10">
        Unknown display profile "{profile}". Use one of: {known}.
      </p>
    );
  }

  return <WidgetPage title="Kiosk" animation={displayProfiles[profile].animation} />;
}
