namespace Spydersoft.HomeLens.Plugins;

/// <summary>What a widget of kind <c>list</c> shows. The host draws it, so the plugin ships no web part.</summary>
/// <param name="Items">The rows, in order.</param>
/// <param name="Title">A heading, or null for none.</param>
/// <param name="Empty">What to say when there are no rows.</param>
public sealed record ListData(IReadOnlyList<ListRow> Items, string? Title = null, string? Empty = null);

/// <param name="Title">The main text.</param>
/// <param name="Detail">A second, quieter line.</param>
/// <param name="Value">Shown at the end of the row.</param>
/// <param name="Tone">A status light: <c>good</c>, <c>warn</c>, <c>bad</c>, <c>info</c> or <c>muted</c>.</param>
public sealed record ListRow(string Title, string? Detail = null, string? Value = null, string? Tone = null);

/// <summary>What a widget of kind <c>stat</c> shows: figures read from across the room.</summary>
/// <param name="Stats">The figures, in order.</param>
/// <param name="Title">A heading, or null for none.</param>
public sealed record StatData(IReadOnlyList<StatFigure> Stats, string? Title = null);

/// <param name="Value">The figure, with its unit.</param>
/// <param name="Label">What it is.</param>
/// <param name="Detail">A quieter line below.</param>
public sealed record StatFigure(string Value, string? Label = null, string? Detail = null);
