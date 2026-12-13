# HomeLens

A self-hosted home display: a kiosk for the wall and pages to run it, extended by plugins made of a .NET data provider and a React remote.

Early scaffold. Plugins load from disk and the clock is the first one; there is no sign-in, scheduler or database yet.

## Prerequisites

- .NET 10 runtime and a .NET 10 or later SDK
- Node 24 with Corepack
- Access to the Spydersoft GitHub Packages NuGet feed (a GitHub token with `read:packages`)

## Run

```sh
dotnet run --project src/Spydersoft.HomeLens.AppHost
```

The shell is at http://localhost:5380 (`/`, `/kiosk`, `/admin`), the host at http://localhost:8580.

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

## Plugins

The host loads every folder with a `plugin.json` under `Plugins:Directory` (`artifacts/plugins` in development, `plugins/` beside the app when published). A change needs a restart. `Plugins:Disabled` lists ids to skip. Plugins run with full access to the server, so install only ones you trust.
