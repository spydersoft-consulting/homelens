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

export function AdminPage() {
  const { data: session, unreachable, reload } = useResource<Session>("/session");
  // Refused until signed in, then retried.
  const { data: layouts, reload: reloadLayouts } = useResource<Layout[]>("/layouts");

  const signOut = async () => {
    await send("POST", "/auth/logout");
    reload();
  };

  return (
    <main className="p-6 md:p-10">
      <h1 className="text-4xl font-light">Administration</h1>
      {unreachable && <p className="mt-4 text-amber-400">server unreachable</p>}
      {session && !session.admin && <SignIn methods={session.signIn} onSignedIn={reload} />}
      {session?.admin && (
        <>
          <Devices layouts={layouts ?? []} />
          <Layouts onChanged={reloadLayouts} />
          <EventKey />
          <HomeAssistant />
          <Plugins />
          <button className="button mt-8" onClick={() => void signOut()}>
            Sign out
          </button>
        </>
      )}
    </main>
  );
}
