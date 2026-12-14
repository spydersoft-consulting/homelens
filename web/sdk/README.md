# @spydersoft/homelens-sdk

The contract between [HomeLens](https://github.com/spydersoft-consulting/homelens) and a plugin's widgets.

| Import | What |
| --- | --- |
| `@spydersoft/homelens-sdk` | `WidgetProps` and `CONTRACT_VERSION` |
| `…/ui` | Building blocks: `Panel`, `Note`, `Dot`, `Stat`, `List`, `Item`, `Chip` |
| `…/format` | Times, dates, ages and money |
| `…/theme.css` | The Tailwind 4 theme names to style with |
| `…/themes.css`, `…/themes` | The theme values, for a development page |
| `…/federation` | The modules to share through Module Federation |

A layout has no margins or gaps, so a widget pads itself: wrap it in `Panel` unless it should reach its edges.
