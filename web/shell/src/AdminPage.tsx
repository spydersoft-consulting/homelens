import { NavLink, Route, Routes } from "react-router-dom";
import { Devices } from "./admin/Devices";
import { EventKey } from "./admin/EventKey";
import { HomeAssistant } from "./admin/HomeAssistant";
import { Layouts } from "./admin/Layouts";
import { Plugins } from "./admin/Plugins";
import { send } from "./api";
import { SignIn } from "./auth/SignIn";
import type { Session } from "./auth/types";
import type { Layout } from "./layout/types";
import { useResource } from "./useResource";

const SECTIONS = [
  { path: "/admin", name: "Layouts" },
  { path: "/admin/screens", name: "Screens" },
  { path: "/admin/plugins", name: "Plugins" },
  { path: "/admin/connections", name: "Connections" },
];

export function AdminPage() {
  const { data: session, unreachable, reload } = useResource<Session>("/session");
  // Refused until signed in, then retried.
  const { data: layouts, reload: reloadLayouts } = useResource<Layout[]>("/layouts");

  const signOut = async () => {
    await send("POST", "/auth/logout");
    reload();
  };

  return (
    <main className="p-4 md:flex md:gap-8 md:p-8">
      <div className="shrink-0 md:w-40">
        <h1 className="text-2xl font-light">Administration</h1>
        {unreachable && <p className="mt-4 text-warn">server unreachable</p>}
        {session?.admin && (
          <>
            <nav className="mt-4 flex flex-wrap gap-1 md:flex-col" aria-label="Sections">
              {SECTIONS.map((section) => (
                <NavLink
                  key={section.path}
                  to={section.path}
                  end
                  className="rounded-xl px-3 py-2 hover:bg-surface aria-[current=page]:bg-raised"
                >
                  {section.name}
                </NavLink>
              ))}
            </nav>
            <button className="button mt-4" onClick={() => void signOut()}>
              Sign out
            </button>
          </>
        )}
      </div>
      <div className="mt-6 min-w-0 flex-1 md:mt-0">
        {session && !session.admin && <SignIn methods={session.signIn} onSignedIn={reload} />}
        {session?.admin && (
          <Routes>
            <Route index element={<Layouts onChanged={reloadLayouts} />} />
            <Route path="screens" element={<Devices layouts={layouts ?? []} />} />
            <Route path="plugins" element={<Plugins />} />
            <Route
              path="connections"
              element={
                <div className="space-y-10">
                  <HomeAssistant />
                  <EventKey />
                </div>
              }
            />
            <Route path="*" element={<p>Not found</p>} />
          </Routes>
        )}
      </div>
    </main>
  );
}
