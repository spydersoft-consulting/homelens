# Spydersoft.HomeLens.Plugins.Abstractions

The contract between [HomeLens](https://github.com/spydersoft-consulting/homelens) and a plugin's server part. Reference it with `ExcludeAssets="runtime"`: the host supplies it.

Implement `IHomeLensPlugin` once per plugin assembly. A widget of kind `list` or `stat` in `plugin.json` returns `ListData` or `StatData` and needs no web part. See the [countdown sample](https://github.com/spydersoft-consulting/homelens/tree/main/samples/countdown).
