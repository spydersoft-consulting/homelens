#!/bin/bash
# Keeps a Raspberry Pi kiosk on Wi-Fi, and its logs across reboots. Run with sudo.
set -euo pipefail
cd "$(dirname "$0")"
iface="${IFACE:-wlan0}"

install -D -m 644 wifi-powersave-off.conf /etc/NetworkManager/conf.d/zz-wifi-powersave-off.conf
# The name sorts after Raspberry Pi OS's own drop-in, which keeps the journal in memory.
install -D -m 644 journald-persistent.conf /etc/systemd/journald.conf.d/50-persistent.conf
install -D -m 755 net-watchdog /usr/local/sbin/net-watchdog
install -m 644 net-watchdog.service net-watchdog.timer /etc/systemd/system/

systemctl restart systemd-journald
journalctl --flush
# NetworkManager applies its setting at the next connection; this covers the current one.
iw dev "$iface" set power_save off
[ "$iface" = wlan0 ] || printf '[Service]\nEnvironment=IFACE=%s\n' "$iface" |
  install -D -m 644 /dev/stdin /etc/systemd/system/net-watchdog.service.d/iface.conf
systemctl daemon-reload
systemctl enable --now net-watchdog.timer
