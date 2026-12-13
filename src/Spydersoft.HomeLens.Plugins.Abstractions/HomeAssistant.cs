using System.Text.Json;

namespace Spydersoft.HomeLens.Plugins;

/// <summary>The host's one connection to Home Assistant, shared by every plugin.</summary>
public interface IHomeAssistant
{
    Task<IReadOnlyList<HomeAssistantState>> StatesAsync(CancellationToken cancellationToken);

    /// <summary>Calls a service, as in <c>light</c>, <c>toggle</c>, for one entity.</summary>
    Task CallAsync(string domain, string service, string entityId, CancellationToken cancellationToken);
}

public sealed record HomeAssistantState(string EntityId, string State, JsonElement Attributes)
{
    public string Domain => EntityId.Split('.')[0];

    /// <summary>A text attribute, or null.</summary>
    public string? Text(string name) =>
        Attribute(name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;

    public double? Number(string name) =>
        Attribute(name) is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : null;

    private JsonElement? Attribute(string name) =>
        Attributes.ValueKind == JsonValueKind.Object && Attributes.TryGetProperty(name, out var value) ? value : null;
}

/// <summary>Marks a text setting that names a Home Assistant entity, so that the form offers a picker.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class HomeAssistantEntityAttribute : Attribute;
