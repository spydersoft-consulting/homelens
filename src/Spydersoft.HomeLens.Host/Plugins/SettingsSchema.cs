using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spydersoft.HomeLens.Plugins;

namespace Spydersoft.HomeLens.Host.Plugins;

/// <param name="Kind">text, number, boolean, color, choice, entity, connection or list.</param>
/// <param name="Group">The section of the form it belongs to, from <c>Display.GroupName</c>.</param>
/// <param name="Items">For a list of objects, the fields of each; null for a list of text.</param>
public sealed record SettingField(
    string Name, string Kind, string Label, string? Help, bool Secret,
    IReadOnlyList<string>? Choices, IReadOnlyList<SettingField>? Items, object? Default,
    string? Group);

/// <summary>Describes a settings class well enough to draw a form for it.</summary>
public static partial class SettingsSchema
{
    public static IReadOnlyList<SettingField> Describe(Type settings)
    {
        var defaults = Activator.CreateInstance(settings);
        return [.. Properties(settings).Select(p => Field(p, IsSecret(p) ? null : p.GetValue(defaults)))];
    }

    /// <summary>Whether any part of the property has to be stored encrypted.</summary>
    public static bool HoldsSecret(PropertyInfo property) =>
        IsSecret(property) || (ItemType(property.PropertyType) is { } item && Properties(item).Any(IsSecret));

    public static bool IsSecret(PropertyInfo property) => property.IsDefined(typeof(SecretAttribute));

    /// <summary>The class of a list's items, when it is a list of objects.</summary>
    public static Type? ItemType(Type type) =>
        ElementType(type) is { IsClass: true } item && item != typeof(string) ? item : null;

    public static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p is { CanRead: true, CanWrite: true });

    private static Type? ElementType(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>) ? type.GetGenericArguments()[0] : null;

    private static SettingField Field(PropertyInfo property, object? initial)
    {
        var display = property.GetCustomAttribute<DisplayAttribute>();
        var choices = property.GetCustomAttribute<AllowedValuesAttribute>()?.Values.Select(v => $"{v}").ToList();
        var connection = property.GetCustomAttribute<ConnectionAttribute>();
        if (connection is not null)
            choices = [.. connection.Types];
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        var kind = connection is not null ? "connection"
            : choices is not null ? "choice"
            : ElementType(type) is not null ? "list"
            : type == typeof(bool) ? "boolean"
            : type == typeof(int) || type == typeof(double) ? "number"
            : property.GetCustomAttribute<DataTypeAttribute>()?.CustomDataType == "color" ? "color"
            : property.IsDefined(typeof(HomeAssistantEntityAttribute)) ? "entity"
            : "text";

        var label = display?.Name ?? Words().Replace(property.Name, " ");
        return new SettingField(JsonNamingPolicy.CamelCase.ConvertName(property.Name), kind, label,
            display?.Description, IsSecret(property), choices,
            ItemType(type) is { } item ? Describe(item) : null, initial, display?.GroupName);
    }

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex Words();
}
