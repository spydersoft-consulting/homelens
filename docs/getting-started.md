# Getting started

From nothing to a screen showing a page, in about ten minutes.

## 1. Run HomeLens

Pick one.

**Container**

```sh
docker run -d --name homelens --restart unless-stopped \
  -p 8080:8080 -v homelens-data:/data \
  -e Admin__Password='choose-a-password' \
  ghcr.io/spydersoft-consulting/homelens:latest
```

`/data` holds the database, the key that encrypts stored secrets, and plugins added from the browser. Keep it on a volume. `--restart unless-stopped` matters because adding a plugin from the browser restarts the app.

**Kubernetes**: the [Helm chart](../charts/homelens/README.md).

**Home Assistant**: the [add-on](../addon/homelens/DOCS.md).

**From source**: see the [README](../README.md#run).

The image and the Helm chart are public: no registry sign-in is needed to pull them. Pin a version tag instead of `latest` for anything you depend on.

Leave `ASPNETCORE_ENVIRONMENT` unset. The image carries the development settings, and in `Development` the app turns off sign-in and pairing.

## 2. Sign in to the administration page

Open `http://<host>:8080/admin` and sign in with the password you set. With an OpenID Connect provider instead, see [sign-in](../README.md#sign-in-and-screens).

The administration page has five parts: **Layouts**, **Screens**, **Plugins**, **Connections** and **Events**.

## 3. Give a plugin something to show

Start with one that needs no account.

1. Open **Plugins** and pick **Weather**.
2. Enter a latitude, longitude and a name for the place, then save. Weather comes from Open-Meteo and needs no key.

The [plugin reference](plugins.md) lists every plugin's settings. Plugins that need an account (Google Tasks, Synology Photos, Home Assistant, Grafana) use a [connection](connections.md), which you make once on the **Connections** page and then pick in the plugin's settings.

## 4. Build a page

1. Open **Layouts** and choose **New layout**.
2. Add widgets with the buttons across the top, then drag and resize them on the 12 by 8 grid.
3. Tick **Default for every screen** in **Page settings**, and **Save layout**.

More in the [administration guide](admin-guide.md#layouts).

## 5. Pair a screen

1. On the display, open `http://<host>:8080/kiosk`. It shows a six-character code and a QR code.
2. On the administration page, open **Screens**, enter the code, name the screen and click **Pair**. Scanning the QR code with a phone opens the same page with the code filled in.
3. The screen now shows your default pages.

For a touch tablet, open `/tablet` instead and tick **Can interact** for that screen. For a Raspberry Pi, see the [kiosk launcher](../kiosk/README.md).

Revoke a screen on the same page to unpair it.

## Next

- [Administration guide](admin-guide.md): screens, pages, themes, backgrounds, night hours, phone control.
- [Connections](connections.md): Grafana, Google, Synology, Home Assistant.
- [Plugin reference](plugins.md).
- [Troubleshooting](troubleshooting.md).
- [Writing a plugin](writing-plugins.md).
