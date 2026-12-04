using APX.Application.Common;
using APX.Domain.Leads;

namespace APX.Application.Leads;

/// <summary>Validación y aplicación de los datos de entrada sobre las entidades (compartido por los casos de uso).</summary>
internal sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = new();
    public bool Any => _errors.Count > 0;
    public void Add(string field, string message) { if (!_errors.TryGetValue(field, out var list)) _errors[field] = list = []; list.Add(message); }
    public void AddRange(IReadOnlyDictionary<string, string[]> errors) { foreach (var (field, messages) in errors) foreach (var message in messages) Add(field, message); }
    public AppError ToError(string detail = "Revisa los campos del formulario.") => Errors.Validation(detail, _errors.ToDictionary(x => x.Key, x => x.Value.ToArray()));

    public T? Enum<T>(string field, string? text) where T : struct, System.Enum
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (LeadEnum.TryParse<T>(text, out var value)) return value;
        Add(field, $"Valor no válido. Usa uno de: {string.Join(", ", LeadEnum.Names<T>())}.");
        return null;
    }

    public string? Text(string field, string? value, int max, bool required = false)
    {
        var trimmed = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (trimmed is null) { if (required) Add(field, "Obligatorio."); return null; }
        if (trimmed.Length > max) Add(field, $"Máximo {max} caracteres.");
        return trimmed;
    }
}

internal static class LeadErrors
{
    public static AppError Rule(LeadRuleException ex) => new(ErrorType.Validation, ex.Code, ex.Message);
    public static AppError Rule(string code, string detail) => new(ErrorType.Validation, code, detail);
    public static AppError ContactNotFound => Errors.NotFound("contact_not_found", "El contacto no existe.");
    public static AppError CompanyNotFound => Errors.NotFound("company_not_found", "La empresa no existe.");
    public static AppError Concurrency => Errors.Concurrency("El registro cambió en otra sesión. Recarga y vuelve a intentar.");
    public static AppError FromSave(SaveStatus status) => status switch
    {
        SaveStatus.Concurrency => Concurrency,
        SaveStatus.DuplicateEmail => Errors.Conflict("contact_email_exists", "Ya existe un contacto con ese correo."),
        SaveStatus.DuplicateDomain => Errors.Conflict("company_domain_exists", "Ya existe una empresa con ese dominio."),
        SaveStatus.DuplicateExternalMessage => Errors.Conflict("interaction_exists", "Ya existe una interacción con ese id externo en el canal."),
        _ => Errors.Conflict("constraint_violation", "Los datos no cumplen las reglas de la base de datos."),
    };
    public static bool TryVersion(string? rowVersion, out uint version) => uint.TryParse(rowVersion, out version);
}

internal static class FreeMailDomains
{
    // Correos personales: su dominio no identifica a una empresa.
    private static readonly HashSet<string> Domains = new(StringComparer.OrdinalIgnoreCase)
    {
        "gmail.com", "googlemail.com", "hotmail.com", "hotmail.es", "outlook.com", "outlook.es", "live.com", "live.com.mx", "msn.com",
        "yahoo.com", "yahoo.es", "yahoo.com.co", "ymail.com", "icloud.com", "me.com", "mac.com", "aol.com", "proton.me", "protonmail.com", "gmx.com", "zoho.com",
    };
    public static bool Contains(string? domain) => domain is not null && Domains.Contains(domain);
    /// <summary>Dominio de empresa a partir del correo, o null si es un correo personal.</summary>
    public static string? CompanyDomainFromEmail(string? email) => Normalize.Domain(email) is { } domain && !Contains(domain) ? domain : null;
}
