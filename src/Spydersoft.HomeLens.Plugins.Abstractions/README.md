# Spydersoft.HomeLens.Plugins.Abstractions

The contract between [HomeLens](https://github.com/spydersoft-consulting/homelens) and a plugin's server part. Reference it with `ExcludeAssets="runtime"`: the host supplies it.

Implement `IHomeLensPlugin` once per plugin assembly. A widget of kind `list` or `stat` in `plugin.json` returns `ListData` or `StatData` and needs no web part. See the [countdown sample](https://github.com/spydersoft-consulting/homelens/tree/main/samples/countdown).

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
| `List<string>` | One text box per entry |
| `List<T>` of a class | One folding panel per entry, with the fields of `T` |

`[Display]` sets the label (`Name`, otherwise the property name split into words) and the help text (`Description`).

`[Secret]` marks a value that is stored encrypted and never sent back to the browser.

### Sections

Give properties a `Display.GroupName` to split the form into tabs. Tabs follow the order in which the properties are declared. Properties without a group go under **General**, and a form with one group has no tabs. One button saves every tab.

`GroupName` applies to the settings class only, not to the classes of list entries or to widget options.

A panel in a list is titled by the entry's first filled-in text or choice field that is not a secret, so declare something like `Name` first.

For an `IPluginOAuth` plugin, the button that connects the account is on the first tab, so put the client settings there.

## Widget options

`WidgetOptionsType` is described the same way. Its values belong to one placed widget, are set in the layout editor and reach the widget as its `settings` prop. Screens see them, so it holds no secrets.
