using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace APX.Infrastructure.Persistence.Configurations;

/// <summary>
/// Enums del módulo de leads: se guardan como texto en snake_case (mismo valor que expone la API) y con un CHECK
/// que limita la columna a los valores válidos. Las tablas anteriores siguen guardando PascalCase.
/// </summary>
internal static class SnakeCaseEnum
{
    public static IReadOnlyDictionary<TEnum, string> Values<TEnum>() where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().ToDictionary(value => value, value =>
            typeof(TEnum).GetField(value.ToString())!.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name
            ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString()));

    public static ValueConverter<TEnum, string> Converter<TEnum>() where TEnum : struct, Enum
    {
        var toDb = Values<TEnum>(); var fromDb = toDb.ToDictionary(x => x.Value, x => x.Key);
        return new ValueConverter<TEnum, string>(value => toDb[value], value => fromDb[value]);
    }

    /// <summary>Mapea la propiedad enum a texto snake_case con su CHECK.</summary>
    public static void SnakeEnum<TEntity, TEnum>(this EntityTypeBuilder<TEntity> b, System.Linq.Expressions.Expression<Func<TEntity, TEnum>> property, string column, string table)
        where TEntity : class where TEnum : struct, Enum
    {
        b.Property(property).HasColumnName(column).HasMaxLength(40).HasConversion(Converter<TEnum>()).IsRequired();
        b.ToTable(t => t.HasCheckConstraint($"ck_{table}_{column}", $"{column} IN ({In<TEnum>()})"));
    }

    public static void SnakeEnum<TEntity, TEnum>(this EntityTypeBuilder<TEntity> b, System.Linq.Expressions.Expression<Func<TEntity, TEnum?>> property, string column, string table)
        where TEntity : class where TEnum : struct, Enum
    {
        var toDb = Values<TEnum>(); var fromDb = toDb.ToDictionary(x => x.Value, x => x.Key);
        b.Property(property).HasColumnName(column).HasMaxLength(40).HasConversion(new ValueConverter<TEnum?, string?>(value => value.HasValue ? toDb[value.Value] : null, value => value == null ? null : fromDb[value]));
        b.ToTable(t => t.HasCheckConstraint($"ck_{table}_{column}", $"{column} IS NULL OR {column} IN ({In<TEnum>()})"));
    }

    private static string In<TEnum>() where TEnum : struct, Enum => string.Join(", ", Values<TEnum>().Values.Select(x => $"'{x}'"));
}

/// <summary>List&lt;string&gt; guardada como jsonb (arreglo JSON).</summary>
internal static class JsonList
{
    public static readonly ValueConverter<List<string>, string> Converter = new(
        value => JsonSerializer.Serialize(value, (JsonSerializerOptions?)null),
        value => JsonSerializer.Deserialize<List<string>>(value, (JsonSerializerOptions?)null) ?? new List<string>());

    public static readonly Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<List<string>> Comparer = new(
        (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
        value => value.Aggregate(0, (hash, item) => HashCode.Combine(hash, item.GetHashCode())),
        value => value.ToList());
}
