# HomeLens

A self-hosted home display: a kiosk for the wall and pages to run it, extended by plugins made of a .NET data provider and a React remote.

Built-in plugins cover alerts, calendar, charts, clock, Home Assistant, photos, stocks, tasks and weather. Screens are paired, given pages, a theme and animated backgrounds, and set up from the administration page, where plugins share connections for the services and accounts they use. See [the plugin guide](src/Spydersoft.HomeLens.Plugins.Abstractions/README.md) to write one.

## Charts

The Charts plugin draws PromQL queries as a line, a figure, a gauge or bars, or a state timeline. A chart's connection is either Grafana (its address and a service account token, with the chart naming a data source) or a web API whose address is the one before `/api/v1/query_range`, such as a Prometheus server or Mimir's `…/prometheus`. Add charts in the plugin's settings, then give each placed widget the name of the one it shows.

## Tablet

Open `/tablet` on a paired screen with "Can interact" ticked. It fills the screen like the kiosk, but nothing moves on a timer. Dots on a spot where widgets take turns, and dots for the pages, change what shows when tapped, and a sideways swipe changes the page. Holding a widget down opens it full screen, so a plugin should not use long presses itself.

## Prerequisites

- .NET 10 runtime and a .NET 10 or later SDK
- Node 24 with Corepack
- Access to the Spydersoft GitHub Packages NuGet feed (a GitHub token with `read:packages`)

## Run

```sh
dotnet run --project src/Spydersoft.HomeLens.AppHost
```

The shell is at http://localhost:5380 (`/`, `/kiosk/{profile}`, `/tablet`, `/admin`; [display profiles](kiosk/README.md#display-profiles)), the host at http://localhost:8580.

## Test

```sh
dotnet test --solution Spydersoft.HomeLens.slnx
yarn workspace homelens-shell test-ci
yarn lint
```

## Layout

| Path | What |
| --- | --- |
| `src/` | .NET host, Aspire AppHost, tests |
| `web/shell` | React shell and federation host |
| `web/sdk` | Contract between the shell and plugin remotes |
| `samples/` | Example plugins that are not part of the image |
| `plugins/` | Built-in plugins, each a `server` project, a `web` remote and a `plugin.json` |
| `kiosk/` | Launcher for the display device |
| `charts/homelens/` | [Helm chart](charts/homelens/README.md) |

## Plugins

The host loads every folder with a `plugin.json` under `Plugins:Directory` (`artifacts/plugins` in development, `plugins/` beside the app when published). A change needs a restart. `Plugins:Disabled` lists ids to skip. Plugins run with full access to the server, so install only ones you trust.

### Writing a plugin

A plugin is a folder with a `plugin.json`, a server assembly that implements `IHomeLensPlugin` once, and usually a `web` remote whose widgets take `WidgetProps`. A widget declared as `{ "id": "…", "kind": "list" }` or `"stat"` is drawn by the host from `ListData` or `StatData`, so the plugin needs no web part: see [samples/countdown](samples/countdown), which builds `artifacts/packages/countdown.zip`. A remote can copy any folder under `plugins/*/web`.

The contracts are [Spydersoft.HomeLens.Plugins.Abstractions](src/Spydersoft.HomeLens.Plugins.Abstractions) and [@spydersoft/homelens-sdk](web/sdk), published by the "Publish SDK" workflow. The host loads only plugins built for its own contract version, which changes when a change would break an existing plugin.

### Adding a plugin from the browser

Zip a plugin folder (`plugin.json`, `server/`, `web/`) and add it on `/admin`, then restart from the same page. It is kept in `Plugins:UploadDirectory` (`plugins` under `Data:Directory`), which has to outlive the container. `Plugins:AllowUpload=false` turns uploading off. Restarting stops the app, so run it under something that starts it again, such as `--restart unless-stopped`.

### A remote on its own address

A plugin's web part can be deployed without redeploying the host. Serve the output of its `yarn build` from any static host that sends `Access-Control-Allow-Origin` for the app's address, over HTTPS when the app is, and set

```
Plugins:Remotes:{id}=https://widgets.example.com/{id}/mf-manifest.json
```

The server part still comes from the plugin folder, and the remote must be built for the same contract version. Screens pick up a new build when they reload. The remote's code runs in the administrator's browser too, so point only at addresses you control.

## Home Assistant

Add this repository to the Home Assistant app (add-on) store and install HomeLens: see [its documentation](addon/homelens/DOCS.md). `version` in `addon/homelens/config.yaml` names the image it installs, so raise it to release an update.

## Sign-in and screens

Administration at `/admin` needs sign-in. Register the app with your provider as a confidential client using the authorization code flow with PKCE, with the redirect address `https://<your host>/signin-oidc`, and have it put the administrator claim in the ID token. Without a provider, set `Admin:Password`. Behind a proxy, pass `X-Forwarded-Proto`.

A screen shows a six-character code until an administrator enters it on `/admin`. It then holds a token that can read but not change anything, and that can be revoked there.

The API is under `/api/v1`, described at `/api/openapi/v1.json`. A client that is not a browser sends its device token as `Authorization: Bearer`.

## Settings and storage

| Configuration | Default | |
|---|---|---|
| `Data:Directory` | `data` | SQLite database and generated key. `/data` in the container; mount a volume there |
| `Database:Provider` | `sqlite` | or `postgres` |
| `Database:ConnectionString` | | Required for Postgres |
| `Plugins:Remotes:{id}` | | Address of a remote deployed on its own |
| `Plugins:AllowUpload` | `true` | Adding plugins from the administration page |
| `HOMELENS_MASTER_KEY` | generated with SQLite | 32 random bytes in base64, encrypts stored secrets. Required for Postgres |
| `Plugins:Settings:{id}:{name}` | | Replaces the stored setting |
| `Admin:Oidc:Authority`, `ClientId`, `ClientSecret` | | Sign-in through an OpenID Connect provider |
| `Admin:Oidc:AdminClaim`, `AdminValue` | `role`, `homelens.admin` | What makes a signed-in person an administrator |
| `Admin:Oidc:Scopes` | | Added to `openid profile`, space separated |
| `Admin:Password` | | A local administrator password, for installs without a provider |
| `Admin:AllowAnonymous` | `false` | No sign-in or pairing at all. On in development only |

Losing the master key means entering the secrets again.

In development, keep your own settings in user secrets:

```powershell
dotnet user-secrets --project src/Spydersoft.HomeLens.Host set "Plugins:Settings:weather:Latitude" "40.71"
```

| Plugin | Settings |
|---|---|
| `clock` | `Hour24` |
| `weather` | `Latitude`, `Longitude`, `LocationName`, `Units` (`imperial` or `metric`) |
| `calendar` | `Calendars` (`Name` and `Url` of each `.ics` address), `DaysAhead`, `MaxEvents`, `ExcludeTitles` |

Weather comes from [Open-Meteo](https://open-meteo.com/), which needs no API key and is free for non-commercial use.
