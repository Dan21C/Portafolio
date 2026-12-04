using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace APX.Domain.Leads;

/// <summary>Texto snake_case de los enums del módulo (el mismo valor en la base y en la API).</summary>
public static class LeadEnum
{
    private static class Cache<TEnum> where TEnum : struct, Enum
    {
        public static readonly IReadOnlyDictionary<TEnum, string> ToText = Enum.GetValues<TEnum>().ToDictionary(value => value, value =>
            typeof(TEnum).GetField(value.ToString())!.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name
            ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString()));
        public static readonly IReadOnlyDictionary<string, TEnum> FromText = ToText.ToDictionary(x => x.Value, x => x.Key, StringComparer.OrdinalIgnoreCase);
    }

    public static IReadOnlyDictionary<TEnum, string> Values<TEnum>() where TEnum : struct, Enum => Cache<TEnum>.ToText;
    public static string Text<TEnum>(TEnum value) where TEnum : struct, Enum => Cache<TEnum>.ToText[value];
    public static string? Text<TEnum>(TEnum? value) where TEnum : struct, Enum => value is { } v ? Cache<TEnum>.ToText[v] : null;
    public static bool TryParse<TEnum>(string? text, out TEnum value) where TEnum : struct, Enum
    {
        value = default;
        return text is not null && Cache<TEnum>.FromText.TryGetValue(text.Trim(), out value);
    }
    public static IReadOnlyList<string> Names<TEnum>() where TEnum : struct, Enum => Cache<TEnum>.ToText.Values.ToArray();
}
