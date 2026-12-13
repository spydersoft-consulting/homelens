#!/bin/bash
# Sets the display mode and opens HomeLens full screen. For a wlroots compositor (labwc, cage).
set -euo pipefail

config="${HOMELENS_KIOSK_CONFIG:-$HOME/.config/homelens/kiosk.env}"
# shellcheck source=/dev/null
[ -f "$config" ] && . "$config"

url="${HOMELENS_URL:?set HOMELENS_URL, for example https://homelens.example/kiosk}"
mode="${HOMELENS_MODE:-3840x2160@30}"
scale="${HOMELENS_SCALE:-2}"
output="${HOMELENS_OUTPUT:-$(wlr-randr | awk '/^[^ ]/ { print $1; exit }')}"

# An unsupported mode leaves the display as it is.
wlr-randr --output "$output" --mode "$mode" --scale "$scale" ||
  echo "homelens-kiosk: $output does not accept $mode; keeping the current mode" >&2

exec chromium --kiosk --no-first-run --noerrdialogs --disable-session-crashed-bubble \
  --password-store=basic --ozone-platform=wayland \
  --user-data-dir="$HOME/.config/homelens/chromium" "$url"
