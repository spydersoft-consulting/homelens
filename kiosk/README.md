# Kiosk

`homelens-kiosk.sh` sets the display mode and opens Chromium on the kiosk page. Copy `kiosk.env.example` to `~/.config/homelens/kiosk.env`, edit it, and run `bash homelens-kiosk.sh` from the compositor's autostart.

## Display modes

| Mode | Scale | On a Pi 4 |
|---|---|---|
| `3840x2160@30` | 2 | Default. Framed photo crossfades hold 29-30 fps |
| `1920x1080@60` | 1 | Smoother, less sharp |
| `3840x2160@60` | 2 | Untested |

## 4K at 60 Hz on a Raspberry Pi 4

1. Connect the TV to HDMI0, the port next to USB-C power.
2. Add `hdmi_enable_4kp60=1` to `/boot/firmware/config.txt` and reboot.
3. If the mode is still missing from `wlr-randr`, enable the TV's high-bandwidth HDMI setting for that input (on LG, "HDMI Ultra Deep Colour").
4. Set `HOMELENS_MODE=3840x2160@60`.

The Pi runs warmer in this mode.
