# Spydersoft.HomeLens.Plugins.Abstractions

The contract between [HomeLens](https://github.com/spydersoft-consulting/homelens) and a plugin's server part. Reference it with `ExcludeAssets="runtime"`: the host supplies it.

Implement `IHomeLensPlugin` once per plugin assembly. A widget of kind `list` or `stat` in `plugin.json` returns `ListData` or `StatData` and needs no web part. See the [countdown sample](https://github.com/spydersoft-consulting/homelens/tree/main/samples/countdown).

## Plugin settings or widget options

A plugin names up to two classes. It has one of each at most, so all of its widgets share the same options class.

| | `SettingsType` | `WidgetOptionsType` |
| --- | --- | --- |
| Set | Once, on the Plugins page | On each placed widget, in the layout editor |
| Reaches | `FetchAsync` | The widget, as `settings` |
| Use for | What to fetch, and from where | How one widget shows it |
| Secrets and connections | Yes | No: screens see the values |

A widget option never reaches `FetchAsync`, so fetch whatever any placed widget might show. A plugin setting never reaches a widget unless `FetchAsync` puts it in the data. For a default that each widget can override, do that, and have the widget prefer its own option.

## Settings

`SettingsType` names a class with a parameterless constructor. The administration page builds its form from the class's public read and write properties, and the values the class starts with are the defaults.

```csharp
public sealed class FeedSettings
{
    [Display(GroupName = "Account", Name = "Address", Description = "Such as https://feeds.example.com.")]
    public string? Url { get; set; }

    [Secret]
    [Display(GroupName = "Account")]
    public string? Token { get; set; }

    [Display(GroupName = "Display", Name = "Items shown")]
    public int MaxItems { get; set; } = 10;

    [Display(GroupName = "Feeds")]
    public List<Feed> Feeds { get; set; } = [];
}

public sealed class Feed
{
    public string? Name { get; set; }

    [DataType("color")]
    public string? Color { get; set; }

    [AllowedValues("dot", "star")]
    public string Symbol { get; set; } = "dot";
}
```

| Property | Drawn as |
| --- | --- |
| `string` | Text box |
| `int`, `double` | Number box |
| `bool` | Check box |
| `[AllowedValues(…)]` | List of choices |
| `[DataType("color")]` | Color picker |
| `[HomeAssistantEntity]` | Entity picker |
| `[Connection("…")]` | Picker of shared connections |
| `List<string>` | One text box per entry |
| `List<T>` of a class | One folding panel per entry, with the fields of `T` |

`[Display]` sets the label (`Name`, otherwise the property name split into words) and the help text (`Description`).

`[Secret]` marks a value that is stored encrypted and never sent back to the browser.

### Sections

Give properties a `Display.GroupName` to split the form into tabs. Tabs follow the order in which the properties are declared. Properties without a group go under **General**, and a form with one group has no tabs. One button saves every tab.

`GroupName` applies to the settings class only, not to the classes of list entries or to widget options.

A panel in a list is titled by the entry's first filled-in text or choice field that is not a secret, so declare something like `Name` first.

## Connections

A connection is a service and its credential, kept once and shared by every plugin that asks for its type. Use one instead of settings for an address and a secret.

```csharp
[Connection(PluginConnection.WebApi)]
public string? Source { get; set; }
```

```csharp
var source = context.Connection(settings.Source)
    ?? throw new PluginConfigurationException("choose a connection");
using var request = new HttpRequestMessage(HttpMethod.Get, source.Address("api/items"));
source.Authorize(request);
```

The host has these types: `web-api` (address, and a token, user and password, or header), `grafana` (address and service account token), `home-assistant`, `google` and `oauth2` (sign-in to an OpenID Connect server: `url` for your API, and `AccessToken` once connected, asked for with the scopes in `[Connection(PluginConnection.OAuth2, Scopes = [...])]`). A plugin receives only the connections its own settings name.

A setting can accept more than one type, as in `[Connection(PluginConnection.Grafana, PluginConnection.WebApi)]`. The first is what **New connection** offers, and `Type` on the connection says which was chosen.

A plugin adds a type of its own with `ConnectionTypes`:

```csharp
public IReadOnlyList<ConnectionType> ConnectionTypes =>
[
    new("my-service", "My service", typeof(MyServiceConnection)) { Test = TestAsync }
];
```

Type ids are shared by all plugins, so make yours specific. Of two types with one id only the first is kept, the host's before any plugin's, and nothing warns about it. Another plugin's settings can name your type, which works only while yours is installed. The [Photos plugin](https://github.com/spydersoft-consulting/homelens/tree/main/plugins/photos/server) adds a type for Synology.

The class holds text properties, marked like settings. Mark the address `[DataType(DataType.Url)]`: changing it then requires the secrets to be entered again. Read values with `connection["account"]`. `Test` is optional and throws when the connection does not work.

To replace address and credential settings that a plugin already saves, give the connection type properties the same names, including an address. The host moves the saved values into a connection when it starts.

### Accounts

For a type that signs in, the administrator connects the account on the Connections page and the plugin receives a current access token. Name what the plugin needs to be allowed to do:

```csharp
[Connection(PluginConnection.Google, Scopes = ["https://www.googleapis.com/auth/tasks"])]
public string? Account { get; set; }
```

`context.Connection(settings.Account)?.AccessToken` is null until the account is connected. Consent covers the scopes of every installed plugin that uses the type, so installing one that needs more means connecting again.

A plugin adds another provider by setting `OAuth` on its `ConnectionType`; the type's class needs `ClientId` and a `[Secret]` `ClientSecret`.

## Widget options

`WidgetOptionsType` is described the same way. Its values belong to one placed widget, are set in the layout editor and reach the widget as its `settings` prop. Screens see them, so it holds no secrets.
