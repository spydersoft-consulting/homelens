import { Link, Route, Routes, useLocation } from "react-router-dom";
import { Connections } from "./admin/Connections";
import { DevicePage, Devices } from "./admin/Devices";
import { EventKey } from "./admin/EventKey";
import { LayoutPage, Layouts } from "./admin/Layouts";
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
  { path: "/admin/events", name: "Events" },
];

// Layouts are the front page, so their pages are not under its address as the others are.
const within = (path: string, at: string) =>
  path === "/admin" ? at === "/admin" || at.startsWith("/admin/layouts/") : at === path || at.startsWith(`${path}/`);

export function AdminPage() {
  const { pathname } = useLocation();
  const { data: session, unreachable, reload } = useResource<Session>("/session");
  // Refused until signed in, then retried.
  const { data: layouts, reload: reloadLayouts } = useResource<Layout[]>("/layouts");

  const signOut = async () => {
    await send("POST", "/auth/logout");
    reload();
  };

  return (
    <main className="min-h-screen md:flex">
      <div className="shrink-0 border-raised bg-surface/40 p-4 max-md:border-b md:flex md:w-56 md:flex-col md:border-r md:p-6">
        <h1 className="text-xl font-semibold tracking-tight">Administration</h1>
        {unreachable && <p className="mt-4 text-warn">server unreachable</p>}
        {session?.admin && (
          <>
            <nav className="mt-4 flex flex-wrap gap-1 md:flex-col" aria-label="Sections">
              {SECTIONS.map((section) => (
                <Link
                  key={section.path}
                  to={section.path}
                  aria-current={within(section.path, pathname.replace(/\/$/, "")) ? "page" : undefined}
                  className="rounded-lg px-3 py-2 text-muted hover:bg-surface hover:text-ink aria-[current=page]:bg-raised aria-[current=page]:font-medium aria-[current=page]:text-ink"
                >
                  {section.name}
                </Link>
              ))}
            </nav>
            <button className="button button-quiet mt-4 md:mt-auto" onClick={() => void signOut()}>
              Sign out
            </button>
          </>
        )}
      </div>
      <div className="min-w-0 flex-1 p-4 md:p-8">
        {session && !session.admin && <SignIn methods={session.signIn} onSignedIn={reload} />}
        {session?.admin && (
          <Routes>
            <Route index element={<Layouts />} />
            <Route path="layouts/:id" element={<LayoutPage onChanged={reloadLayouts} />} />
            <Route path="screens" element={<Devices layouts={layouts ?? []} />} />
            <Route path="screens/:id" element={<DevicePage layouts={layouts ?? []} />} />
            <Route path="plugins" element={<Plugins />} />
            <Route
              path="connections"
              element={
                <div className="max-w-3xl">
                  <Connections />
                </div>
              }
            />
            <Route path="events" element={<EventKey />} />
            <Route path="*" element={<p>Not found</p>} />
          </Routes>
        )}
      </div>
    </main>
  );
}
