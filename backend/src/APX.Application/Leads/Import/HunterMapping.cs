using System.Globalization;
using System.Text;
using APX.Domain.Leads;

namespace APX.Application.Leads.Import;

/// <summary>Campos del CRM a los que se puede mapear una columna del CSV. Viajan por la API en snake_case.</summary>
public enum ImportField
{
    Email, FirstName, LastName, FullName, JobTitle, Department, Seniority, LinkedinUrl, Phone, Confidence, VerificationStatus,
    CompanyName, Domain, Industry, CompanySize, City, Country, Website,
    // Columnas propias de la Hoja APX.
    CityCountry, Origin, EventName, LeadStatus, RegisteredAt, Notes,
}

/// <summary>Formato del archivo: export de Hunter u hoja de cálculo interna de APX. Viaja como hunter | apx_sheet.</summary>
public enum ImportProfile { Hunter, ApxSheet }

/// <summary>
/// Configuración del importador (sección Leads:HunterImport). <see cref="ColumnAliases"/> son los encabezados que se
/// reconocen para cada campo, en orden de preferencia; se comparan sin mayúsculas, tildes ni signos.
/// </summary>
public sealed record HunterImportOptions(
    IReadOnlyDictionary<ImportField, IReadOnlyList<string>> ColumnAliases,
    IReadOnlyDictionary<Industry, IReadOnlyList<string>> IndustryKeywords,
    int MaxFileBytes = 5 * 1024 * 1024, int MaxRows = 5000, int BatchSize = 50, int PreviewRows = 20)
{
    /// <summary>
    /// Encabezados típicos de los exports de Hunter (Domain Search, Leads y Bulk). Provisional hasta tener un CSV real;
    /// se ajusta en appsettings sin tocar código.
    /// </summary>
    public static readonly IReadOnlyDictionary<ImportField, IReadOnlyList<string>> DefaultColumns = new Dictionary<ImportField, IReadOnlyList<string>>
    {
        [ImportField.Email] = ["Email address", "Email", "E-mail", "Correo", "Correo electrónico"],
        [ImportField.FirstName] = ["First name", "Firstname", "Nombre"],
        [ImportField.LastName] = ["Last name", "Lastname", "Apellido", "Apellidos"],
        [ImportField.FullName] = ["Full name", "Name", "Nombre completo"],
        [ImportField.JobTitle] = ["Position", "Job title", "Title", "Cargo"],
        [ImportField.Department] = ["Department", "Departamento", "Área"],
        [ImportField.Seniority] = ["Seniority", "Seniority level", "Nivel"],
        [ImportField.LinkedinUrl] = ["LinkedIn URL", "LinkedIn", "Linkedin profile"],
        [ImportField.Phone] = ["Phone number", "Phone", "Teléfono", "Celular"],
        [ImportField.Confidence] = ["Confidence score", "Confidence", "Score", "Confianza"],
        [ImportField.VerificationStatus] = ["Verification status", "Status", "Email status", "Verification", "Estado de verificación"],
        [ImportField.CompanyName] = ["Organization", "Company", "Company name", "Organization name", "Empresa"],
        [ImportField.Domain] = ["Domain name", "Domain", "Company domain", "Dominio"],
        [ImportField.Industry] = ["Industry", "Industria", "Sector"],
        [ImportField.CompanySize] = ["Headcount", "Company size", "Size", "Employees", "Tamaño"],
        [ImportField.City] = ["City", "Ciudad"],
        [ImportField.Country] = ["Country", "País", "Country code"],
        [ImportField.Website] = ["Website", "Company website", "Sitio web"],
    };

    /// <summary>Palabras clave (en minúsculas) que llevan el texto libre de industria de Hunter a los valores del CRM.</summary>
    public static readonly IReadOnlyDictionary<Industry, IReadOnlyList<string>> DefaultIndustryKeywords = new Dictionary<Industry, IReadOnlyList<string>>
    {
        [Industry.Tourism] = ["touris", "travel", "hospitality", "hotel", "leisure", "turismo", "hotel", "viaje"],
        [Industry.Retail] = ["retail", "wholesale", "comercio", "minorista"],
        [Industry.BankingInsurance] = ["bank", "financ", "insurance", "banca", "seguro"],
        [Industry.BtlAgency] = ["marketing", "advertising", "public relations", "events services", "publicidad", "agencia"],
        [Industry.GovernmentGuild] = ["government", "public policy", "non-profit", "nonprofit", "association", "gobierno", "gremio"],
        [Industry.Education] = ["education", "e-learning", "universit", "educación", "educacion"],
        [Industry.Technology] = ["software", "information technology", "internet", "computer", "tecnolog"],
        [Industry.ConsumerGoods] = ["consumer goods", "consumo", "food", "beverage", "cosmetic", "alimento", "bebida"],
    };

    /// <summary>Encabezados de la Hoja APX (la hoja de trabajo de quien busca leads), en el orden de la plantilla.</summary>
    public static readonly IReadOnlyDictionary<ImportField, IReadOnlyList<string>> DefaultApxSheetColumns = new Dictionary<ImportField, IReadOnlyList<string>>
    {
        [ImportField.CompanyName] = ["Empresa"], [ImportField.Domain] = ["Dominio web", "Dominio"], [ImportField.Industry] = ["Sector"],
        [ImportField.CompanySize] = ["Tamaño"], [ImportField.CityCountry] = ["Ciudad / país", "Ciudad/país", "Ciudad y país"], [ImportField.FullName] = ["Nombre y apellido"],
        [ImportField.JobTitle] = ["Cargo"], [ImportField.Department] = ["Área"], [ImportField.Email] = ["Correo"], [ImportField.VerificationStatus] = ["Estado del correo"],
        [ImportField.Phone] = ["Celular", "Teléfono"], [ImportField.LinkedinUrl] = ["LinkedIn"], [ImportField.Origin] = ["Origen"], [ImportField.EventName] = ["Evento relacionado"],
        [ImportField.LeadStatus] = ["Estado"], [ImportField.RegisteredAt] = ["Fecha de registro"], [ImportField.Notes] = ["Notas"],
    };

    /// <summary>Alias de la Hoja APX (sección Leads:HunterImport:ApxSheetColumns).</summary>
    public IReadOnlyDictionary<ImportField, IReadOnlyList<string>> ApxSheetAliases { get; init; } = DefaultApxSheetColumns;

    public IReadOnlyDictionary<ImportField, IReadOnlyList<string>> Aliases(ImportProfile profile) => profile == ImportProfile.ApxSheet ? ApxSheetAliases : ColumnAliases;

    /// <summary>Hoja APX si el archivo trae sus columnas características; si no, Hunter.</summary>
    public static ImportProfile DetectProfile(CsvTable table)
    {
        var keys = table.Headers.Select(ColumnMapping.Key).ToHashSet();
        return keys.Contains("nombreyapellido") && (keys.Contains("ciudadpais") || keys.Contains("eventorelacionado")) ? ImportProfile.ApxSheet : ImportProfile.Hunter;
    }

    public static HunterImportOptions Default { get; } = new(DefaultColumns, DefaultIndustryKeywords);
}

/// <summary>Columna del CSV que alimenta cada campo. Un campo sin columna no se importa.</summary>
public sealed class ColumnMapping
{
    private readonly Dictionary<ImportField, int> _indexes;
    private ColumnMapping(Dictionary<ImportField, int> indexes, IReadOnlyList<string> headers) { _indexes = indexes; Headers = headers; }
    public IReadOnlyList<string> Headers { get; }

    public string? Get(CsvRow row, ImportField field) =>
        _indexes.TryGetValue(field, out var index) && row.Cells[index] is { Length: > 0 } value ? value : null;

    public bool Has(ImportField field) => _indexes.ContainsKey(field);

    /// <summary>Campo (snake_case) → encabezado del CSV, o null si no se mapeó. Incluye todos los campos.</summary>
    public IReadOnlyDictionary<string, string?> ToDto() =>
        Enum.GetValues<ImportField>().ToDictionary(LeadEnum.Text, field => _indexes.TryGetValue(field, out var i) ? Headers[i] : null);

    /// <summary>Detecta el mapeo con los alias configurados. Cada columna se usa una sola vez.</summary>
    public static ColumnMapping Detect(CsvTable table, HunterImportOptions options, ImportProfile profile = ImportProfile.Hunter)
    {
        var aliasesByField = options.Aliases(profile);
        var keys = table.Headers.Select(Key).ToList();
        var indexes = new Dictionary<ImportField, int>();
        var used = new HashSet<int>();
        foreach (var field in Enum.GetValues<ImportField>())
        {
            if (!aliasesByField.TryGetValue(field, out var aliases)) continue;
            foreach (var alias in aliases)
            {
                var index = keys.IndexOf(Key(alias));
                if (index >= 0 && used.Add(index)) { indexes[field] = index; break; }
            }
        }
        return new(indexes, table.Headers);
    }

    /// <summary>Mapeo corregido por el usuario (campo → encabezado). Valida que los campos y los encabezados existan.</summary>
    public static ColumnMapping FromUser(CsvTable table, IReadOnlyDictionary<string, string?> mapping, out IReadOnlyDictionary<string, string[]> errors)
    {
        var problems = new Dictionary<string, string[]>();
        var indexes = new Dictionary<ImportField, int>();
        foreach (var (name, header) in mapping)
        {
            if (!LeadEnum.TryParse<ImportField>(name, out var field)) { problems[$"mapping.{name}"] = [$"Campo desconocido. Usa uno de: {string.Join(", ", LeadEnum.Names<ImportField>())}."]; continue; }
            if (string.IsNullOrWhiteSpace(header)) continue;
            var index = table.IndexOf(header);
            if (index < 0) { problems[$"mapping.{name}"] = [$"El archivo no tiene la columna \"{header}\"."]; continue; }
            indexes[field] = index;
        }
        errors = problems;
        return new(indexes, table.Headers);
    }

    /// <summary>Clave de comparación: sin tildes, minúsculas y solo letras y números ("E-mail Address" → "emailaddress").</summary>
    internal static string Key(string value)
    {
        var builder = new StringBuilder();
        foreach (var ch in value.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch)) builder.Append(char.ToLowerInvariant(ch));
        return builder.ToString();
    }
}

/// <summary>Traduce los valores de texto de Hunter a los del CRM. Un valor no reconocido devuelve null (el campo se deja vacío).</summary>
public static class HunterValues
{
    public static EmailStatus? EmailStatus(string? value) => Key(value) switch
    {
        null => null,
        "valid" or "deliverable" or "valido" => Domain.Leads.EmailStatus.Valid,
        "acceptall" or "catchall" or "risky" => Domain.Leads.EmailStatus.AcceptAll,
        "invalid" or "undeliverable" or "disposable" or "invalido" => Domain.Leads.EmailStatus.Invalid,
        "unknown" or "webmail" or "desconocido" or "revisar" => Domain.Leads.EmailStatus.Unknown,
        "notverified" or "unverified" => Domain.Leads.EmailStatus.NotVerified,
        _ => null,
    };

    public static Department? Department(string? value) => Key(value) switch
    {
        null => null,
        "marketing" => Domain.Leads.Department.Marketing,
        "communication" or "communications" or "comunicaciones" or "pr" => Domain.Leads.Department.Communications,
        "executive" or "management" or "gerencia" or "direccion" => Domain.Leads.Department.Executive,
        "events" or "eventos" => Domain.Leads.Department.Events,
        "purchasing" or "procurement" or "compras" => Domain.Leads.Department.Purchasing,
        "it" or "engineering" or "tecnologia" or "sistemas" => Domain.Leads.Department.It,
        "otro" or "otra" or "other" => Domain.Leads.Department.Other,
        _ => Domain.Leads.Department.Other,
    };

    public static Seniority? Seniority(string? value) => Key(value) switch
    {
        null => null,
        "executive" or "csuite" or "owner" or "founder" or "partner" => Domain.Leads.Seniority.Executive,
        "director" or "vp" => Domain.Leads.Seniority.Director,
        "manager" or "gerente" => Domain.Leads.Seniority.Manager,
        "senior" => Domain.Leads.Seniority.Senior,
        "junior" or "entry" => Domain.Leads.Seniority.Junior,
        _ => null,
    };

    /// <summary>"95", "95%" o "0.95" → 95. Fuera de 0–100 devuelve null.</summary>
    public static int? Confidence(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim().TrimEnd('%').Replace(',', '.');
        if (!decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var number)) return null;
        if (number is > 0 and < 1 && text.Contains('.')) number *= 100;
        var rounded = (int)Math.Round(number);
        return rounded is >= 0 and <= 100 ? rounded : null;
    }

    /// <summary>Rangos de Hunter ("1-10", "201-500", "10001+", "51 - 200") o un número exacto, por el límite inferior.</summary>
    public static CompanySizeRange? CompanySize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (LeadEnum.TryParse<CompanySizeRange>(value.Trim(), out var direct)) return direct;
        var digits = new string(value.Replace(".", "").Replace(",", "").TakeWhile(ch => char.IsDigit(ch) || char.IsWhiteSpace(ch)).Where(char.IsDigit).ToArray());
        if (!int.TryParse(digits, out var low)) return null;
        // "1000+" significa más de 1000.
        if (value.Contains('+') && low >= 1000) return CompanySizeRange.Over1000;
        return low switch
        {
            <= 10 => CompanySizeRange.From1To10,
            <= 50 => CompanySizeRange.From11To50,
            <= 200 => CompanySizeRange.From51To200,
            <= 1000 => CompanySizeRange.From201To1000,
            _ => CompanySizeRange.Over1000,
        };
    }

    public static Industry? Industry(string? value, HunterImportOptions options)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (LeadEnum.TryParse<Industry>(value.Trim(), out var direct)) return direct;
        var text = value.Trim().ToLowerInvariant();
        foreach (var (industry, keywords) in options.IndustryKeywords)
            if (keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase))) return industry;
        return Domain.Leads.Industry.Other;
    }

    /// <summary>Estados de la Hoja APX (también acepta los valores del CRM en snake_case).</summary>
    public static LifecycleStatus? LeadStatus(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (LeadEnum.TryParse<LifecycleStatus>(value.Trim(), out var direct)) return direct;
        return Key(value) switch
        {
            "nuevo" => LifecycleStatus.New,
            "contactado" => LifecycleStatus.Contacted,
            "respondio" => LifecycleStatus.Replied,
            "interesado" => LifecycleStatus.Qualified,
            "descartado" => LifecycleStatus.Discarded,
            "nocontactar" => LifecycleStatus.DoNotContact,
            _ => null,
        };
    }

    private static string? Key(string? value) => string.IsNullOrWhiteSpace(value) ? null : ColumnMapping.Key(value);
}
