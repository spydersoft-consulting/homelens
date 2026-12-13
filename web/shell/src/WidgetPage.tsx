import type { AnimationLevel } from "@spydersoft/homelens-sdk";
import { PairingScreen } from "./auth/PairingScreen";
import type { Session } from "./auth/types";
import { displayProfiles } from "./kiosk/profiles";
import { PluginWidget } from "./plugins/PluginWidget";
import { usePlugins } from "./plugins/usePlugins";
import { usePluginStates } from "./plugins/usePluginStates";
import { useResource } from "./useResource";

interface Props {
  title: string;
  animation: AnimationLevel;
}

/** The kiosk and display pages: the widgets for a paired screen or an administrator, else the pairing code. */
export function WidgetPage(props: Props) {
  const { data: session, unreachable, reload } = useResource<Session>("/session");

  if (!session) {
    return (
      <main className="min-h-screen p-10">{unreachable && <p className="text-amber-400">server unreachable</p>}</main>
    );
  }
  if (!session.admin && !session.device) return <PairingScreen onPaired={reload} />;

  const assigned = session.device?.profile;
  const animation =
    assigned && Object.hasOwn(displayProfiles, assigned) ? displayProfiles[assigned].animation : props.animation;
  return <Widgets title={props.title} animation={animation} onRefused={reload} />;
}

function Widgets({ title, animation, onRefused }: Props & { onRefused: () => void }) {
  const { plugins, unreachable } = usePlugins();
  const states = usePluginStates(onRefused);

  return (
    <main className="min-h-screen p-10">
      <h1 className="sr-only">{title}</h1>
      {unreachable && <p className="text-amber-400">server unreachable</p>}
      <div className="grid gap-8 md:grid-cols-2 xl:grid-cols-3">
        {plugins
          ?.filter((plugin) => plugin.status === "loaded")
          .flatMap((plugin) =>
            plugin.widgets.map((widget) => (
              <PluginWidget
                key={`${plugin.id}/${widget.id}`}
                plugin={plugin}
                expose={widget.expose}
                state={states[plugin.id]}
                animation={animation}
              />
            )),
          )}
      </div>
    </main>
  );
}
