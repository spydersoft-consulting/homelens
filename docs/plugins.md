# Plugin reference

Each plugin has **settings**, set once on **Plugins** and used by every widget of that plugin, and some have **widget options**, set on each widget in the layout editor. Settings say what to fetch and from where. Options say how one widget shows it. Options are visible to screens, so they hold no secrets.

"Refreshes" is how often the server fetches again.

| Plugin | Shows | Needs |
|---|---|---|
| [Alerts](#alerts) | Firing alerts and status page incidents | Grafana or a Prometheus-compatible connection, and/or status page addresses |
| [Calendar](#calendar) | Upcoming events | `.ics` addresses |
| [Charts](#charts) | Line, gauge, figure, bar and state charts | Grafana or a Prometheus-compatible connection |
| [Clock](#clock) | Time and date | Nothing |
| [Home](#home) | Home Assistant entities | Home Assistant connection |
| [Photos](#photos) | A photo frame | Synology connection |
| [Stocks](#stocks) | Prices of holdings | Nothing |
| [Tasks](#tasks) | Google Tasks | Google account connection |
| [Weather](#weather) | Now and the coming days | Nothing |

## Alerts

Refreshes every minute. A widget has no options.

| Setting | |
|---|---|
| **Alert sources** | Each has a **Name** and a **Connection**: Grafana, or a web API such as Prometheus or Mimir. See [connections](connections.md) |
| **Show pending alerts** | Alerts that have not fired yet |
| **Hidden alerts** | Alert names that are never shown. `Watchdog` and `InfoInhibitor` by default |
| **Take over the screen** | Put a notice over the screens when a new critical alert starts firing |
| **Status pages** | Each has a **Name** and an **Address**: a Statuspage page such as `https://status.example.com` |
| **Ignored components** | Status page components, by id or name, that do not count |

A source that cannot be reached shows its name and the reason (for example `Grafana: 404 Not Found`) on the widget while the others carry on.

## Calendar

Refreshes every five minutes.

| Setting | |
|---|---|
| **Calendars** | Each has a **Name**, an **Address** (an iCal `.ics` or `webcal` address, stored encrypted), a **Color** and a **Symbol** (`dot`, `people`, `person`, `ball`, `home` or `calendar`) |
| **Days ahead** | How far to look. 10 |
| **Most events shown** | 10 |
| **Hidden titles** | Events whose title contains one of these are left out |
| **Title replacements** | Replace text in titles |

| Widget option | |
|---|---|
| **Only these calendars** | Calendar names. Empty shows all |

Most calendar services give a private `.ics` address in the calendar's settings. Treat it as a password.

## Charts

Refreshes every minute. Draws PromQL queries, so it needs Prometheus, Mimir or anything that answers like them, directly or through Grafana. Add charts under settings, then give each placed widget the name of the chart it shows.

| Setting | |
|---|---|
| **Name** | The chart's title, and what a widget asks for |
| **Connection** | Grafana, or a web API whose address is the one before `/api/v1/query_range` |
| **Data source** | For Grafana: a data source's name or uid. Empty uses the default Prometheus one, or the only one |
| **Query** | PromQL, as in a Grafana panel's query |
| **Style** | `line`, `stat`, `gauge` or `states` |
| **Range** | `1h`, `6h`, `24h` or `7d` |
| **Unit** | `number`, `percent` (0 to 100), `fraction` (0 to 1), `bytes`, `bytes per second`, `seconds` or `celsius` |
| **Legend** | How each series is named, such as `{{instance}}` |
| **Warn at**, **Critical at** | Colour changes. Set critical below warn when low values are the bad ones |
| **Gauge maximum** | The top of a gauge's scale |

| Widget option | |
|---|---|
| **Chart** | The name of a chart from settings. Empty shows the first |

Styles:

- **line**: one line per series, up to five. Extra series are left out.
- **stat**: a large figure with a small trend line, up to four series.
- **gauge**: a dial for each series, up to eight, in a grid that fits the widget. A small widget with many series falls back to bars.
- **states**: up to twelve rows, each a timeline in which 0 is down and anything else is up. Set thresholds for other meanings.

A query that returns one series per host is the usual shape, and `Legend` names them. To name series that carry no labels, join several queries with `or` and use `label_replace`:

```promql
label_replace(max(node_hwmon_temp_celsius{instance="server1"}), "name", "Server 1", "", "")
or
label_replace(max(node_hwmon_temp_celsius{instance="server2"}), "name", "Server 2", "", "")
```

with `Legend` set to `{{name}}`.

## Clock

| Setting | |
|---|---|
| **24-hour clock** | The default for every clock widget. On |

| Widget option | |
|---|---|
| **Clock format** | `12-hour` or `24-hour`, for this widget |

## Home

Shows chosen Home Assistant entities, grouped as Climate, Security, Energy, Presence, Media and Other. On a screen that takes input, tapping toggles what can be toggled. Refreshes every 15 seconds. Needs a [Home Assistant connection](connections.md#home-assistant).

| Setting | |
|---|---|
| **Entities** | Each has an **Entity**, chosen from Home Assistant, and an optional **Name**. Empty uses Home Assistant's name |

| Widget option | |
|---|---|
| **Entities** | This widget's own entities. Empty shows the ones in the setting above |
| **Only these groups** | Empty shows all |

**Browse Home Assistant**, under either list, opens a picker grouped by Home Assistant room, with search and filters for room and kind: tick to add, untick to remove. Diagnostic and hidden entities are left out unless asked for. A widget with its own entities needs none in the setting.

## Photos

A photo frame of pictures from Synology Photos, not a full-screen slideshow. Refreshes the list every 30 minutes. Needs a [Synology connection](connections.md#synology).

| Setting | |
|---|---|
| **Synology connection** | |
| **Tags**, **Albums** | Photos with any of these tags, or in any of these albums |
| **Shared space** | Look for tags in the shared space too |
| **Photos in rotation** | At most this many. 200 |
| **Seconds per photo** | 60 |
| **Fit** | `contain` shows the whole photo, `cover` fills the frame |
| **Frame** | `thin`, `wide` or `none` |
| **Show the date** | The month each photo was taken |

## Stocks

Prices from Yahoo Finance, every five minutes, with no key.

| Setting | |
|---|---|
| **Holdings** | Each has a **Symbol** as Yahoo Finance spells it (`AAPL`, `VOD.L`), an optional **Name**, and optional **Shares** and **Cost per share**. Without shares only the price shows |

| Widget option | |
|---|---|
| **Style** | `list`, or `ticker`, one moving line for the top or bottom of a page |
| **Scroll speed** | `slow`, `normal` or `fast`, on a screen nobody touches |

A list taller than its widget scrolls and wraps round.

## Tasks

Google Tasks, every five minutes. Needs a [Google account connection](connections.md#google-account). On a screen that takes input, tapping completes a task.

| Setting | |
|---|---|
| **Google account** | |
| **Lists** | List names. Empty is every list |
| **Days ahead** | Later tasks are left out. 21 |
| **Show tasks without a date** | On |
| **Most tasks shown** | 15 |

| Widget option | |
|---|---|
| **Only these lists** | Empty shows all |

## Weather

From [Open-Meteo](https://open-meteo.com/), free for non-commercial use, with no key. Refreshes every ten minutes.

| Setting | |
|---|---|
| **Latitude**, **Longitude** | Where |
| **Location name** | Shown as the heading |
| **Units** | `imperial` or `metric` |

| Widget option | |
|---|---|
| **Style** | `full`, or `compact`, which shows now and then each coming day in turn, in less room |

## Setting values without the page

In configuration, `Plugins:Settings:{id}:{name}` replaces a stored setting. In development, keep them in user secrets:

```powershell
dotnet user-secrets --project src/Spydersoft.HomeLens.Host set "Plugins:Settings:weather:Latitude" "40.71"
```

## Disabling a plugin

`Plugins:Disabled` is a list of plugin ids the host skips.
