# HomeLens

A home display for a screen on the wall, run from Home Assistant.

## Install

1. In Home Assistant, open the app (add-on) store, and under *Repositories* add `https://github.com/spydersoft-consulting/homelens`.
2. Install **HomeLens**.
3. Under *Configuration*, set an administrator password, then start it.
4. Open `http://<your Home Assistant>:8080/admin` and sign in.
5. On the screen, open `http://<your Home Assistant>:8080/kiosk` and enter the code it shows under *Screens*.

Home Assistant is connected already; there is no token to copy.

## Data

Settings, secrets, paired screens and uploaded plugins are kept in the app's data folder and go into its backups.

## Security

The page is served over plain HTTP on your network, so put it behind your own TLS proxy if that matters. A plugin runs with full access to this app, and through it to Home Assistant.
