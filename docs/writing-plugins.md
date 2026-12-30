# Writing a plugin

A plugin is a folder the host loads:

```text
my-plugin/
  plugin.json          what it is and which widgets it offers
  server/              the .NET assembly (and its dependencies, except the contract)
  web/                 optional: the built React remote
```

The server part fetches data on a schedule and the web part draws it. A plugin with simple needs can skip the web part, and the host draws a list or figures for it.

This page is the tutorial. The references are the [server contract](../src/Spydersoft.HomeLens.Plugins.Abstractions/README.md) (settings, connections, options) and the [SDK](../web/sdk/README.md) (widget props and UI).

Plugins run with full access to the server. Install only ones you trust.

## 1. A plugin without a web part

The [countdown sample](../samples/countdown) is a complete plugin. Its `plugin.json`:

```json
{
  "id": "countdown",
  "name": "Countdown",
  "version": "0.1.0",
  "contractVersion": 1,
  "assembly": "server/Spydersoft.HomeLens.Sample.Countdown.dll",
  "widgets": [{ "id": "countdown", "kind": "list" }]
}
```

| Field | |
|---|---|
| `id` | Unique, lower case. Names the settings and the remote |
| `name` | Shown to administrators |
| `version` | Yours |
| `contractVersion` | The contract the plugin was built for. The host loads only plugins built for its own version, which changes when a change would break existing plugins. The current value is `CONTRACT_VERSION` in the SDK |
| `assembly` | The server assembly, relative to the folder |
| `widgets[].id` | A widget the layout editor offers |
| `widgets[].name` | Optional. With more than one widget, the editor shows it after the plugin's name; without it, the `id` |
| `widgets[].description` | Optional. A short line shown under the widget where it is picked, and matched by the search there |
| `widgets[].kind` | `list` or `stat`: the host draws it from `ListData` or `StatData` |
| `widgets[].expose` | For a widget with a web part: the module the remote exposes, `widget` |

The server part implements `IHomeLensPlugin` once:

```csharp
public sealed class CountdownPlugin : IHomeLensPlugin
{
    public Type SettingsType => typeof(CountdownSettings);

    public TimeSpan RefreshInterval => TimeSpan.FromMinutes(15);

    public Task<object?> FetchAsync(PluginContext context, CancellationToken cancellationToken)
    {
        var settings = context.SettingsAs<CountdownSettings>();
        if (settings.Dates.Count == 0)
            throw new PluginConfigurationException("add a date");

        // Work out the rows, then:
        return Task.FromResult<object?>(new ListData(rows, "Coming up", "no dates ahead"));
    }
}
```

- The host calls `FetchAsync` every `RefreshInterval` and sends the result to every screen showing the plugin's widgets. Fetch whatever any placed widget might show. If widget options say what to fetch, `context.WidgetOptions` holds those of every placed widget.
- `PluginConfigurationException` shows its message to the administrator, in place of the widget.
- `SettingsType` makes the settings form. See [settings](../src/Spydersoft.HomeLens.Plugins.Abstractions/README.md#settings).
- The project needs `EnableDynamicLoading` and a reference to the contract with `ExcludeAssets="runtime"`, because the host supplies it.

Building the sample writes `artifacts/packages/countdown.zip`. Upload that on **Plugins** and restart from the same page.

## 2. A plugin with a web part

A widget is a React component. Look at [`plugins/clock`](../plugins/clock) for the smallest one:

```tsx
import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Panel, Stat } from "@spydersoft/homelens-sdk/ui";

export default function Widget({ data, settings }: Pick<WidgetProps<ClockData, ClockOptions>, "data" | "settings">) {
  return (
    <Panel>
      <Stat value={...} detail={...} />
    </Panel>
  );
}
```

The component is the default export of `src/Widget.tsx`, and receives:

| Prop | |
|---|---|
| `data` | What `FetchAsync` returned, or undefined before the first fetch |
| `stale` | The last fetch failed and `data` is older |
| `settings` | This widget's options (`WidgetOptionsType`) |
| `size` | Its width and height in pixels |
| `animation` | `full` or `reduced`: how much movement the display can afford |
| `interactive` | A person at this screen may tap. Never take input when false |
| `act(action, args)` | Asks the plugin to do something (`IPluginActions`) |
| `detail(key)` | More about one item than `data` holds (`IPluginDetails`) |
| `fileUrl(key)` | The address of a file the plugin serves (`IPluginFiles`) |

Style with the Tailwind 4 theme names in `@spydersoft/homelens-sdk/theme.css`, so the widget follows every theme. A layout has no margins, so wrap the widget in `Panel` unless it should reach its edges. `@spydersoft/homelens-sdk/ui` has `Panel`, `Note`, `Dot`, `Stat`, `List`, `Item` and `Chip`, and `…/format` formats times, dates, ages and money.

Do not use long presses yourself: holding a widget opens it full screen.

### Build setup

A remote is a Vite project that exposes `./widget` through Module Federation and shares React with the shell. The built-in ones use a small shared config:

```js
// vite.config.mts
import { defineConfig } from "vite";
import { remoteConfig } from "../../vite.remote.mjs";

export default defineConfig(remoteConfig("clock", 5381));
```

[`plugins/vite.remote.mjs`](../plugins/vite.remote.mjs) is that config: the federation plugin (`name`, `filename: "remoteEntry.js"`, `manifest: true`, `exposes: { "./widget": "./src/Widget.tsx" }`, `shared` from `@spydersoft/homelens-sdk/federation`), React and Tailwind. Copy it into your own project. The name must equal the plugin's `id`.

Dependencies are those in [`plugins/clock/web/package.json`](../plugins/clock/web/package.json), with `@spydersoft/homelens-sdk` from npm. React is shared and a singleton, so use the version the SDK asks for.

### Developing a widget alone

Each built-in plugin has a `harness.tsx` that renders the widget with fixed data, so it can be worked on without the host:

```sh
yarn workspace homelens-plugin-clock dev
```

The harness imports `@spydersoft/homelens-sdk/themes.css`, so colours resolve. It does not load the shell's base styles, so a few things (such as list bullets) look different there.

### Packaging

`yarn build` writes `web/dist`. Put that output in the plugin folder as `web/`, beside `plugin.json` and `server/`, and zip the folder. In this repository, building the server project does it: `dotnet build plugins/{id}/server` assembles `artifacts/plugins/{id}` with both parts.

### Publishing to a feed

A `.nupkg` holds the same folder under `homelens/`: `homelens/plugin.json`, `homelens/server/`, `homelens/web/`. It can be uploaded as it is, or pushed to a NuGet v3 feed and installed from there.

- The package's version replaces the one in `plugin.json`.
- Tag it `homelens-plugin`, or the feed listing will not show it.
- HomeLens does not fetch NuGet dependencies, so put every DLL the plugin needs in `server/`.

The [countdown sample](../samples/countdown/server) shows the project settings; `dotnet pack` then builds the package.

## Developing inside this repository

1. Copy a built-in plugin from [`plugins/`](../plugins) as a starting point. The folder holds `plugin.json`, `server/` and `web/`.
2. `dotnet run --project src/Spydersoft.HomeLens.AppHost` starts the host, with `artifacts/plugins` as the plugin folder, and the shell. Rebuild the plugin and restart to pick up server changes.
3. Add tests beside the built-in ones in `src/Spydersoft.HomeLens.Host.UnitTests`.

## Developing outside it

Reference the contract as the `Spydersoft.HomeLens.Plugins.Abstractions` package, with `ExcludeAssets="runtime"`, and the widgets as `@spydersoft/homelens-sdk`. Both are published by the repository's [Publish SDK](../.github/workflows/publish-sdk.yml) workflow. Until a release has been published, reference the contract project from a clone instead.

To work on the web part without redeploying the host, serve its build from any static host and point the host at it with `Plugins:Remotes:{id}`. See [a remote on its own address](../README.md#a-remote-on-its-own-address).

## Connections

A plugin that needs an address and a secret should use a connection, not settings, so the administrator enters it once and every plugin can share it. See [connections](../src/Spydersoft.HomeLens.Plugins.Abstractions/README.md#connections) for using the host's kinds and for adding a kind of your own, and the [Photos plugin](../plugins/photos/server) for an example.

## Checklist

- `id` is unique and equal to the remote's name.
- `contractVersion` equals the host's.
- Errors a person can fix are `PluginConfigurationException`s with a message that says what to do.
- Nothing secret is in widget options, in `data`, or in `detail`: screens can read them.
- The server fetches everything any placed widget might show.
- The widget copes with `data` being undefined and `stale` being true.
- The widget does nothing on tap unless `interactive`.
