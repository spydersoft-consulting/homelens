#!/bin/bash
# Sets the display mode and opens HomeLens full screen. For a wlroots compositor (labwc, cage).
set -euo pipefail

config="${HOMELENS_KIOSK_CONFIG:-$HOME/.config/homelens/kiosk.env}"
# shellcheck source=/dev/null
[ -f "$config" ] && . "$config"

base="${HOMELENS_URL:?set HOMELENS_URL, for example https://homelens.example}"
profile="${HOMELENS_PROFILE:-4k30}"
case "$profile" in
  1080p60) mode=1920x1080@60 scale=1 ;;
  4k30) mode=3840x2160@30 scale=2 ;;
  4k60) mode=3840x2160@60 scale=2 ;;
  *)
    echo "homelens-kiosk: unknown HOMELENS_PROFILE '$profile' (1080p60, 4k30 or 4k60)" >&2
    exit 1
    ;;
esac
url="${base%/}/kiosk/$profile"
output="${HOMELENS_OUTPUT:-$(wlr-randr | awk '/^[^ ]/ { print $1; exit }')}"

# An unsupported mode leaves the display as it is.
wlr-randr --output "$output" --mode "$mode" --scale "$scale" ||
  echo "homelens-kiosk: $output does not accept $mode; keeping the current mode" >&2

# At boot the network can come up after the desktop, and Chromium does not retry a failed load.
until curl -fsS -m 5 -o /dev/null "$url"; do sleep 2; done

# Presses the compositor's hide-cursor shortcut once the window is up. See the README.
if command -v wtype >/dev/null; then
  { sleep 10; wtype -M logo -k F12 -m logo; } &
fi

exec chromium --kiosk --no-first-run --noerrdialogs --disable-session-crashed-bubble \
  --password-store=basic --ozone-platform=wayland \
  --user-data-dir="$HOME/.config/homelens/chromium" "$url"
