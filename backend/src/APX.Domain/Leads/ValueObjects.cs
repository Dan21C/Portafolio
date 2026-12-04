using System.Text.RegularExpressions;

namespace APX.Domain.Leads;

/// <summary>Normalización de datos de contacto (regla de negocio 1).</summary>
public static partial class Normalize
{
    /// <summary>Minúsculas y sin espacios. Devuelve null si no parece un correo.</summary>
    public static string? Email(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var email = WhitespaceRegex().Replace(value, string.Empty).ToLowerInvariant();
        return EmailRegex().IsMatch(email) ? email : null;
    }

    /// <summary>Dominio sin protocolo, sin www., sin ruta, puerto ni punto final. Acepta URL, dominio o correo.</summary>
    public static string? Domain(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var domain = value.Trim().ToLowerInvariant();
        var at = domain.LastIndexOf('@'); if (at >= 0) domain = domain[(at + 1)..];
        domain = ProtocolRegex().Replace(domain, string.Empty);
        var cut = domain.IndexOfAny(['/', '?', '#', ':']); if (cut >= 0) domain = domain[..cut];
        domain = domain.TrimEnd('.');
        if (domain.StartsWith("www.", StringComparison.Ordinal)) domain = domain[4..];
        return DomainRegex().IsMatch(domain) ? domain : null;
    }

    /// <summary>E.164 cuando es posible; por defecto Colombia (+57). Si no se puede interpretar, devuelve los dígitos con + o null.</summary>
    public static string? Phone(string? value, string defaultCountryCode = "57")
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        var digits = new string(trimmed.Where(char.IsDigit).ToArray());
        if (digits.Length == 0) return null;
        if (trimmed.StartsWith('+')) return digits.Length is >= 8 and <= 15 ? $"+{digits}" : null;
        if (digits.StartsWith("00", StringComparison.Ordinal)) { digits = digits[2..]; return digits.Length is >= 8 and <= 15 ? $"+{digits}" : null; }
        if (defaultCountryCode == "57")
        {
            if (digits.Length == 12 && digits.StartsWith("57", StringComparison.Ordinal)) return $"+{digits}";
            if (digits.Length == 10 && (digits[0] == '3' || digits[0] == '6')) return $"+57{digits}"; // celular o fijo con indicativo
        }
        return digits.Length is >= 8 and <= 15 ? $"+{defaultCountryCode}{digits}" : null;
    }

    /// <summary>Texto para comparar nombres (deduplicación de eventos y venues): minúsculas, sin tildes y con espacios simples.</summary>
    public static string Name(string value)
    {
        var decomposed = value.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var plain = new string(decomposed.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        return WhitespaceRegex().Replace(plain, " ").Normalize(System.Text.NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+")] private static partial Regex WhitespaceRegex();
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[a-z0-9-]{2,}$")] private static partial Regex EmailRegex();
    [GeneratedRegex(@"^[a-z][a-z0-9+.-]*://")] private static partial Regex ProtocolRegex();
    [GeneratedRegex(@"^(?=.{1,253}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9-]{2,63}$")] private static partial Regex DomainRegex();
}
