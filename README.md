# HomeLens

A self-hosted home display: a kiosk for the wall and pages to run it, extended by plugins made of a .NET data provider and a React remote.

Early scaffold. Clock, weather and calendar plugins update the screen; there is no sign-in or administration forms yet.

## Prerequisites

- .NET 10 runtime and a .NET 10 or later SDK
- Node 24 with Corepack
- Access to the Spydersoft GitHub Packages NuGet feed (a GitHub token with `read:packages`)

## Run

```sh
dotnet run --project src/Spydersoft.HomeLens.AppHost
```

The shell is at http://localhost:5380 (`/`, `/kiosk/{profile}`, `/admin`; [display profiles](kiosk/README.md#display-profiles)), the host at http://localhost:8580.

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
| `plugins/` | Built-in plugins, each a `server` project, a `web` remote and a `plugin.json` |
| `kiosk/` | Launcher for the display device |
| `charts/homelens/` | [Helm chart](charts/homelens/README.md) |

## Plugins

The host loads every folder with a `plugin.json` under `Plugins:Directory` (`artifacts/plugins` in development, `plugins/` beside the app when published). A change needs a restart. `Plugins:Disabled` lists ids to skip. Plugins run with full access to the server, so install only ones you trust.

## Settings and storage

| Configuration | Default | |
|---|---|---|
| `Data:Directory` | `data` | SQLite database and generated key. `/data` in the container; mount a volume there |
| `Database:Provider` | `sqlite` | or `postgres` |
| `Database:ConnectionString` | | Required for Postgres |
| `HOMELENS_MASTER_KEY` | generated with SQLite | 32 random bytes in base64, encrypts stored secrets. Required for Postgres |
| `Plugins:Settings:{id}:{name}` | | Replaces the stored setting |
| `Admin:AllowAnonymous` | `false` | Opens the settings API to anyone who can reach the app. On in development, until sign-in exists |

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
