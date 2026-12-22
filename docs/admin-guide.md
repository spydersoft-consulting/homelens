# Administration guide

Everything here is on `/admin`.

## Screens

A screen is a display that has been paired. Each has its own pages, theme and hours. **Screens** lists them; open one to change its settings, which are saved as you change them.

| Setting | What it does |
|---|---|
| **Display** | The display profile used when it opens `/kiosk` without one: `4k30`, `1080p60` or `4k60`. They differ in how much animation they use. See [display profiles](../kiosk/README.md#display-profiles) |
| **Pages** | Which layouts this screen shows. None ticked means the default layouts |
| **Theme** | `dark`, `black`, `light`, `midnight`, `forest`, `autumn`, `festive`, `frost` or `paper` |
| **Background** | Moving backgrounds behind the widgets: `snow`, `lights`, `stars`, `fireflies`, `leaves`, `confetti`. Tick several to combine them |
| **Size** | Scales everything on the screen, 60% to 150% |
| **Tablet idle return** | On a tablet, how long without a touch before it goes back to the scheduled page (`Never` to stay put) |
| **Background off** | Hours when the moving background is switched off |
| **Dim overnight** | Hours when the screen is dimmed to 10, 25 or 50%, or switched off |
| **Can interact** | Allows taps, swipes and long presses. Needed for `/tablet` |
| **Revoke** | Unpairs the screen |

Hours are local to the server and may run past midnight, such as 23:00 to 07:00.

A paired screen holds a token that can read but not change anything.

## Layouts

A layout is a page: widgets placed on a grid of 12 columns and 8 rows. Screens show their pages in turn. **Layouts** lists them; open one to edit it, or choose **New layout**.

**Adding widgets.** The buttons along the top add one widget per plugin. Drag a widget to move it and its corner to resize. **Exact position** in the side panel takes numbers.

**Widget settings.** Select a widget to set its options, such as which calendars a calendar widget shows. These belong to that widget only. What a plugin fetches, and where from, is set once on **Plugins**. See the [plugin reference](plugins.md).

**Taking turns.** Several widgets can share one spot: drop one widget on another, or choose a widget under **Take turns with**. They rotate every *Turn seconds*. **Give it its own spot** separates one again.

**Size.** Scales one widget's contents.

**Page settings**

| Setting | What it does |
|---|---|
| **Layout name** | Shown in the lists |
| **Default for every screen** | Screens with no pages ticked show every default layout, in name order |
| **Only from / Until** | Shows the page only in these hours. A page with hours replaces the pages without hours while they are in effect |
| **Page seconds** | How long each page stays before the next |
| **Turn seconds** | How long each widget in a shared spot stays |

A layout is designed on a 1920 by 1080 canvas and scaled to the display.

## Plugins

**Plugins** lists what is installed, shows the state of each (a plugin that failed to load shows why), and holds each plugin's settings. A settings form with several groups has tabs; one button saves all of them. To add a plugin, see [adding a plugin from the browser](../README.md#adding-a-plugin-from-the-browser).

A value set in configuration (`Plugins:Settings:{id}:{name}`) replaces the one stored here.

## Connections

A connection is a service address plus its credential, kept once and shared by every plugin that needs it. See [Connections](connections.md).

## Tablets

Open `/tablet` on a screen with **Can interact** ticked. It looks like the kiosk, but nothing moves on a timer:

- Dots on a spot where widgets take turns, and dots for the pages, change what shows when tapped.
- A sideways swipe changes the page.
- Holding a widget down opens it full screen. A plugin should not use long presses itself.
- Tapping a sleeping tablet wakes it, and it returns to the scheduled page after the idle time.

## Phone control

`/control` runs the screens from a phone: show a page, go back to the usual schedule, switch screens off and on, start a timer, or put a message on the screens for a minute. It needs the administrator to be signed in on that phone.

## Notices from automations

On the **Events** page, create an event key. An automation can then post to `/api/v1/notices` with the header `X-HomeLens-Key`:

```sh
curl -X POST https://homelens.example.com/api/v1/notices \
  -H 'X-HomeLens-Key: <key>' -H 'Content-Type: application/json' \
  -d '{"title":"Front door","message":"Someone is here","level":"alert","seconds":60}'
```

| Field | |
|---|---|
| `title` | Required |
| `message` | More text |
| `level` | `info` (default) or `alert` |
| `seconds` | How long it stays. A minute by default |
| `timer` | Counts down this many seconds instead |
| `camera` | A Home Assistant camera entity, to show its picture |
| `screen` | The name or id of one screen. Every screen when empty |

The full API is described at `/api/openapi/v1.json`. Replacing the key stops automations that use the old one.
