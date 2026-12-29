# Kiosk

`homelens-kiosk.sh` sets the display mode and opens Chromium on the kiosk page. Copy `kiosk.env.example` to `~/.config/homelens/kiosk.env`, edit it, and run the script from the compositor's autostart. With labwc on Raspberry Pi OS, add this to `~/.config/labwc/autostart`, which runs after the system's:

```sh
/usr/bin/lwrespawn /home/pi/.config/homelens/homelens-kiosk.sh &
```

The script waits until the server answers. `lwrespawn` restarts Chromium if it exits, and needs the script to be executable.

## Hiding the pointer

With labwc, install `wtype` and add a shortcut to `~/.config/labwc/rc.xml`, inside `<openbox_config>`. The launcher presses it after opening the page. Moving a mouse shows the pointer again.

```xml
<keyboard>
  <default />
  <keybind key="W-F12">
    <action name="HideCursor" />
  </keybind>
</keyboard>
```

## Display profiles

Set `HOMELENS_PROFILE`. The script sets the display mode and opens `/kiosk/{profile}`, so one server can drive displays of different kinds.

| Profile | Mode | Scale | Animation | On a Pi 4 |
|---|---|---|---|---|
| `4k30` | `3840x2160@30` | 2 | reduced | Default. Framed photo crossfades hold 29-30 fps |
| `1080p60` | `1920x1080@60` | 1 | full | Smoother, less sharp |
| `4k60` | `3840x2160@60` | 2 | reduced | Untested |

## 4K at 60 Hz on a Raspberry Pi 4

1. Connect the TV to HDMI0, the port next to USB-C power.
2. Add `hdmi_enable_4kp60=1` to `/boot/firmware/config.txt` and reboot.
3. If the mode is still missing from `wlr-randr`, enable the TV's high-bandwidth HDMI setting for that input (on LG, "HDMI Ultra Deep Colour").
4. Set `HOMELENS_PROFILE=4k60`.

The Pi runs warmer in this mode.

## Staying on the network

A Raspberry Pi 4 on Wi-Fi can drop off and not come back. On Raspberry Pi OS, copy the `network` folder to the Pi and run:

```sh
sudo bash network/install.sh
```

It turns Wi-Fi power saving off, keeps up to 200 MB of logs across reboots, and adds a watchdog that pings the router every minute. After three failures it logs the state of the link and turns Wi-Fi off and on, then tries again every five minutes. It never reboots the Pi. To see what it did:

```sh
journalctl -u net-watchdog -u NetworkManager --since yesterday
```

It assumes NetworkManager and `wlan0`; set `IFACE` when running the installer for another interface. A network cable avoids the need for it.
