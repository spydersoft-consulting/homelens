# Troubleshooting

## A widget shows an error or "Not up to date"

The widget shows the message the plugin gave. **Plugins** shows the same message under the plugin.

| Message | Cause |
|---|---|
| `add a …`, `choose a connection` | The plugin has no settings yet |
| `404 Not Found` from a Grafana or web API source | The address has the wrong path. For a **Grafana** connection use Grafana's own address with no path. For **Web API** use the address before the part the plugin adds. See [connections](connections.md) |
| `401` or `403` | The token is wrong, expired or lacks the role. Enter it again |
| `could not connect` | The server cannot reach the address from where HomeLens runs. A container needs to reach it, not just your browser |
| `timed out` | The service is slow or unreachable |
| `unexpected reply, check the address` | The address answers with something other than the API |
| "Not up to date" | The last fetch failed and the data shown is older |

A failing source does not stop the other sources of the same plugin.

## I changed a connection's address and it says to enter the secrets again

By design: a saved secret is never sent to a different address. Type the secrets again in the same save.

## A saved secret shows "Saved" and I cannot see it

Secrets are encrypted and never sent back to the browser. Type a new value to replace it.

## Secrets stopped working after a restart or move

The master key encrypts stored secrets. With SQLite it is generated in `/data`; with Postgres it is `HOMELENS_MASTER_KEY`. If the key is lost or differs, enter the secrets again. Keep `/data` on a volume, and set the key explicitly when using Postgres.

## I cannot sign in to `/admin`

- Without an OpenID Connect provider or `Admin:Password`, nobody can administer the app. Set one.
- Behind a proxy, pass `X-Forwarded-Proto`, or the sign-in redirect address will be wrong.
- With a provider, the redirect address is `https://<host>/signin-oidc`, and the administrator claim (`role` equal to `homelens.admin` by default) must be in the ID token.

## A screen shows a code and nothing else

It is not paired. Enter the code on **Screens**, or scan the QR code. If the code expires or the server restarts, a new one appears.

## A screen shows the wrong pages

With no pages ticked on **Screens**, a screen shows every layout marked **Default for every screen**. A page with **Only from / Until** hours replaces the others while in effect.

## A plugin I added does not appear

A change needs a restart. Restart from **Plugins**. If it still does not load, **Plugins** shows why: the usual reasons are a `contractVersion` that is not the host's, or a missing `server` assembly.

## Google sign-in fails

- `redirect_uri_mismatch`: the redirect URI in the Google client must equal the one shown on the connection form, exactly.
- "Google hasn't verified this app": expected for your own client. Continue, or add yourself as a test user.
- The account disconnects after a week: Google expires consent for apps left in testing. Publish the client in production, or connect again.

## Photos do not show

Check that the Synology account can open Synology Photos, that the tags or albums exist, and that **Shared space** is ticked for tags in the shared space.

## A tablet goes back to the first page

That is **Tablet idle return**. Change it per screen on **Screens**.

## The display runs hot

The 4K 60 Hz mode and moving backgrounds both add load. Use the `4k30` profile, turn backgrounds off, or add cooling. See the [kiosk notes](../kiosk/README.md).

## The container restarts after adding a plugin

Expected: adding or removing a plugin restarts the app. Run it under something that starts it again, such as `--restart unless-stopped` or a Kubernetes deployment.

## Where are the logs?

The app logs to its standard output: `docker logs homelens` or `kubectl logs`. The health checks are `/livez` and `/readyz`.
