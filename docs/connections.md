# Connections

A connection is a service and its credential, kept once on **Connections** and shared by every plugin that uses that kind of service. Secrets are stored encrypted and never sent back to the browser: a saved secret shows as "Saved", and typing replaces it.

To make one, open **Connections**, choose **New connection**, pick the kind, fill in the form, save, and click **Test** where it is offered. Then pick it in the settings of each plugin that needs it. A plugin only receives the connections its own settings name.

**Changing a connection's address needs its secrets entered again** in the same save, so that a saved secret is never sent to an address it was not saved with.

| Kind | Used by | What you need |
|---|---|---|
| [Grafana](#grafana) | Alerts, Charts | Grafana's address and a service account token |
| [Web API](#web-api) | Alerts, Charts | A Prometheus-compatible address, and its credential if any |
| [OpenID Connect sign-in](#openid-connect-sign-in) | Plugins that call an API of yours | A client on your identity server, then sign in |
| [Google account](#google-account) | Tasks | An OAuth client, then sign in |
| [Synology](#synology) | Photos | NAS address, account and password |
| [Home Assistant](#home-assistant) | Home, notices with cameras | Its address and a long-lived token |

## Grafana

1. In Grafana, open **Administration, Users and access, Service accounts** and add a service account with the **Viewer** role.
2. Add a token to it and copy it. It is shown once.
3. In HomeLens, add a **Grafana** connection. The address is Grafana's own, with no path:

   ```text
   https://grafana.example.com
   ```

4. Paste the token, save, and click **Test**.

HomeLens adds the paths it needs. Alerts reads Grafana's alerts from `api/prometheus/grafana/api/v1/alerts`. Charts asks one of Grafana's data sources through its proxy, so a chart can name the data source it queries.

If Alerts shows **404 Not Found**, the address almost certainly has a path on the end. Remove it.

## Web API

For anything that answers as Prometheus does, such as a Prometheus server or Mimir. The address is the one before the part a plugin adds:

| Plugin | Adds | So the address is |
|---|---|---|
| Alerts | `/api/v1/alerts` | `https://prometheus.example.com` |
| Charts | `/api/v1/query_range` | the same |

Mimir is usually served under a prefix, so the address is `https://mimir.example.com/prometheus`.

Fill in whichever credential it needs: a **Token** (a bearer token, or a scheme and its value), an **Account** and **Password**, or a **Header name** and **Header value**. Give a **Tenant** for Mimir's `X-Scope-OrgID`.

Prefer **Grafana** when you have it. It needs one token for everything and lets Charts choose a data source.

## OpenID Connect sign-in

For an API protected by your own identity server, such as Duende IdentityServer or Keycloak, where a plugin asks for it.

1. On the identity server, add a client that uses the **authorization code** flow with **PKCE** and a secret. Allow it `offline_access` and the scopes the plugin's documentation names. Add the redirect URI HomeLens shows on the connection form, `https://<your host>/api/v1/oauth/callback`.
2. In HomeLens, add an **OpenID Connect sign-in** connection:

| Field | |
|---|---|
| **Address** | Of the API to call |
| **Sign-in server** | The issuer, such as `https://auth.example.com`. HomeLens reads its `/.well-known/openid-configuration`. It has to use https, unless it is on the same machine |
| **Client ID**, **Client secret** | Of the client above |
| **Extra scopes** | Any besides those the plugins ask for, separated by spaces |

3. Click **Connect account** and sign in. HomeLens keeps only the refresh token, encrypted, and saves the new one if the server replaces it.

Changing either address or the client ID signs the connection out.

## Google account

Used by Tasks. Google needs an OAuth client of your own.

1. In the [Google Cloud console](https://console.cloud.google.com/), create or pick a project, then **APIs and services, Library**, and enable the **Google Tasks API**.
2. Set up the **OAuth consent screen**. For personal use, choose External, keep it in testing, and add your own account as a test user. Google warns that the app is unverified when you sign in; that is expected for your own client.
3. **Credentials, Create credentials, OAuth client ID**, type **Web application**. Under **Authorized redirect URIs** add the address HomeLens shows on the connection form, which is `https://<your host>/api/v1/oauth/callback`. It must match exactly, and Google accepts plain `http` only for `localhost`.
4. Download the client's JSON file.
5. In HomeLens, add a **Google account** connection and choose the JSON file under **Client file from Google**. It fills in the client ID and secret. Save.
6. Click **Connect account** and sign in with Google.

The connection shows as connected once consent is given. Consent covers the scopes of every installed plugin that uses Google, so installing one that needs more means clicking **Connect again**.

If the host has more than one address, each needs its own redirect URI in the Google client.

## Synology

Used by Photos, which reads Synology Photos.

1. Use an account on the NAS that can see the photos. A dedicated account that can only see them is better.
2. Add a **Synology** connection: the NAS address with its port, such as `https://nas.example.com:5001`, the account and the password.
3. Save and click **Test**.

## Home Assistant

Inside the Home Assistant add-on this is connected already.

Elsewhere, in Home Assistant open your profile, **Security**, **Long-lived access tokens**, and create one. Add a **Home Assistant** connection with Home Assistant's address, such as `http://homeassistant.local:8123`, and the token. There can be only one.

Alternatively, set `HomeAssistant:Url` and `HomeAssistant:Token` in configuration.

## Connections of your own

A plugin can bring its own kind of connection. See [writing a plugin](writing-plugins.md#connections).
